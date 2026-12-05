using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.SwordTraining
{
    public enum SwordStrikeDirection
    {
        Left = 0,
        Overhead = 1,
        Right = 2
    }

    /// <summary>
    /// Talimhanenin talim kuklası (Blender'daki Dummy_0x ile aynı çizgi): çapraz ayaklı tahta kaide, yaylı direk,
    /// sicimle bağlanmış saman gövde, kırmızı kuşak, kol kirişi, saman eller, bez sarılı saman baş.
    /// Üç vuruş yeri (sol omuz / baş / sağ omuz) deri yamadır; istenen yer hafifçe, sıcak bir ışıkla parlar.
    /// Parlaklık zamanlamayı da taşır (<see cref="SetOpeningGlow"/>): en parlak an, vurmanın en iyi anıdır.
    /// İsabette kukla direğiyle yaylanır ve yamadan saman savrulur.
    /// Yerel eksen: +Z oyuncuya bakar; +X kuklanın sağı = oyuncunun SOL'u (ağabey figürüyle aynı kural).
    /// </summary>
    public class TrainingDummyVisual : MonoBehaviour
    {
        private Transform _dummyPivot;
        private Renderer _leftZoneRenderer;
        private Renderer _overheadZoneRenderer;
        private Renderer _rightZoneRenderer;

        private Material _leftZoneMat;
        private Material _overheadZoneMat;
        private Material _rightZoneMat;
        private Material _strawMat;

        private SwordStrikeDirection _activeDirection = SwordStrikeDirection.Overhead;
        private bool _highlightEnabled;
        private float _glowTarget = 0.35f;
        private float _glow;

        // Yaylı tepki
        private Vector3 _recoilAngles;
        private Vector3 _recoilVelocity;
        private float _hitFlashTimer;
        private SwordStrikeDirection _flashedDirection;

        private struct Straw
        {
            public Transform T;
            public Vector3 Vel;
            public Vector3 Spin;
            public float Life;
            public float MaxLife;
            public float Size;
        }
        private readonly List<Straw> _straws = new List<Straw>();

        private static readonly Color PadColor = new Color(0.47f, 0.33f, 0.20f);
        private static readonly Color PadLitColor = new Color(0.95f, 0.74f, 0.42f);
        private static readonly Color GlowColor = new Color(1.0f, 0.58f, 0.2f);

        public Vector3 DummyCenterWorld => _dummyPivot != null
            ? _dummyPivot.TransformPoint(new Vector3(0f, 1.38f, 0f))
            : transform.position + new Vector3(0f, 1.5f, 0f);

        /// <summary>Kuklanın önünü (yerel +Z) verilen noktaya çevirir.</summary>
        public void FacePoint(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        public void BuildVisualsIfNeeded()
        {
            if (_dummyPivot != null) return;

            Transform existing = transform.Find("DummyPivot");
            if (existing != null)
            {
                _dummyPivot = existing;
                CacheZoneRenderers();
                return;
            }

            Material woodDark = TrainingVisualUtils.CreateMaterial(new Color(0.33f, 0.22f, 0.13f), 0.18f);
            Material woodLight = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.45f, 0.28f), 0.2f);
            _strawMat = TrainingVisualUtils.CreateMaterial(new Color(0.82f, 0.70f, 0.36f), 0.06f);
            Material rope = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.43f, 0.26f), 0.08f);
            Material red = TrainingVisualUtils.CreateMaterial(new Color(0.58f, 0.13f, 0.13f), 0.1f);
            Material cream = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.82f, 0.68f), 0.08f);
            Material iron = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.22f, 0.24f), 0.4f, 0.6f);

            // Sabit kaide: çapraz ayaklar, kazıklar, demir bilezik
            TrainingVisualUtils.CreatePart("Foot_A", PrimitiveType.Cube, transform,
                new Vector3(0f, 0.06f, 0f), new Vector3(0f, 45f, 0f), new Vector3(1.1f, 0.12f, 0.16f), woodDark);
            TrainingVisualUtils.CreatePart("Foot_B", PrimitiveType.Cube, transform,
                new Vector3(0f, 0.06f, 0f), new Vector3(0f, -45f, 0f), new Vector3(1.1f, 0.12f, 0.16f), woodDark);
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                TrainingVisualUtils.CreatePart("Stake_" + i, PrimitiveType.Cube, transform,
                    new Vector3(Mathf.Sin(a) * 0.5f, 0.08f, Mathf.Cos(a) * 0.5f), new Vector3(0f, i * 90f + 45f, 0f),
                    new Vector3(0.07f, 0.18f, 0.07f), woodDark);
            }
            TrainingVisualUtils.CreatePart("Socket", PrimitiveType.Cylinder, transform,
                new Vector3(0f, 0.18f, 0f), Vector3.zero, new Vector3(0.24f, 0.08f, 0.24f), iron);

            // Yaylanan gövde
            GameObject pivotGo = new GameObject("DummyPivot");
            pivotGo.transform.SetParent(transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            _dummyPivot = pivotGo.transform;

            TrainingVisualUtils.CreatePart("Post", PrimitiveType.Cylinder, _dummyPivot,
                new Vector3(0f, 0.6f, 0f), Vector3.zero, new Vector3(0.16f, 0.62f, 0.16f), woodLight);

            // Saman gövde + sicim bağları + kırmızı kuşak
            TrainingVisualUtils.CreatePart("Torso", PrimitiveType.Cylinder, _dummyPivot,
                new Vector3(0f, 1.3f, 0f), Vector3.zero, new Vector3(0.5f, 0.36f, 0.38f), _strawMat);
            TrainingVisualUtils.CreatePart("TorsoTop", PrimitiveType.Sphere, _dummyPivot,
                new Vector3(0f, 1.62f, 0f), Vector3.zero, new Vector3(0.5f, 0.16f, 0.38f), _strawMat);
            TrainingVisualUtils.CreatePart("TorsoBottom", PrimitiveType.Sphere, _dummyPivot,
                new Vector3(0f, 0.95f, 0f), Vector3.zero, new Vector3(0.44f, 0.14f, 0.34f), _strawMat);
            float[] bands = { 1.02f, 1.48f };
            for (int i = 0; i < bands.Length; i++)
            {
                TrainingVisualUtils.CreatePart("RopeBand_" + i, PrimitiveType.Cylinder, _dummyPivot,
                    new Vector3(0f, bands[i], 0f), Vector3.zero, new Vector3(0.515f, 0.018f, 0.395f), rope);
            }
            TrainingVisualUtils.CreatePart("Sash", PrimitiveType.Cylinder, _dummyPivot,
                new Vector3(0f, 1.2f, 0f), Vector3.zero, new Vector3(0.53f, 0.055f, 0.41f), red);
            TrainingVisualUtils.CreatePart("SashTail", PrimitiveType.Cube, _dummyPivot,
                new Vector3(0.17f, 1.08f, 0.17f), new Vector3(0f, 30f, -8f), new Vector3(0.08f, 0.22f, 0.02f), red);

            // Kol kirişi ve saman eller
            TrainingVisualUtils.CreatePart("ArmBar", PrimitiveType.Cube, _dummyPivot,
                new Vector3(0f, 1.6f, -0.02f), Vector3.zero, new Vector3(1.3f, 0.11f, 0.12f), woodDark);
            for (int s = -1; s <= 1; s += 2)
            {
                TrainingVisualUtils.CreatePart("StrawHand", PrimitiveType.Sphere, _dummyPivot,
                    new Vector3(s * 0.7f, 1.6f, -0.02f), Vector3.zero, new Vector3(0.18f, 0.2f, 0.18f), _strawMat);
                TrainingVisualUtils.CreatePart("HandTie", PrimitiveType.Cylinder, _dummyPivot,
                    new Vector3(s * 0.6f, 1.6f, -0.02f), new Vector3(0f, 0f, 90f), new Vector3(0.13f, 0.015f, 0.13f), rope);
            }

            // Boyun, saman baş, bez sargı
            TrainingVisualUtils.CreatePart("Neck", PrimitiveType.Cylinder, _dummyPivot,
                new Vector3(0f, 1.78f, 0f), Vector3.zero, new Vector3(0.1f, 0.08f, 0.1f), woodDark);
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _dummyPivot,
                new Vector3(0f, 1.98f, 0f), Vector3.zero, new Vector3(0.36f, 0.4f, 0.36f), _strawMat);
            TrainingVisualUtils.CreatePart("HeadWrap", PrimitiveType.Cylinder, _dummyPivot,
                new Vector3(0f, 2.04f, 0f), new Vector3(-6f, 0f, 0f), new Vector3(0.375f, 0.05f, 0.375f), cream);
            TrainingVisualUtils.CreatePart("HeadWrapKnot", PrimitiveType.Cube, _dummyPivot,
                new Vector3(0f, 2.0f, -0.2f), new Vector3(20f, 0f, 0f), new Vector3(0.07f, 0.14f, 0.02f), cream);

            // Üç vuruş yeri: deri yamalar (yalnızca istenen yer parlar)
            _leftZoneMat = TrainingVisualUtils.CreateMaterial(PadColor, 0.22f);
            _overheadZoneMat = TrainingVisualUtils.CreateMaterial(PadColor, 0.22f);
            _rightZoneMat = TrainingVisualUtils.CreateMaterial(PadColor, 0.22f);

            GameObject leftZone = TrainingVisualUtils.CreatePart("Zone_Left", PrimitiveType.Sphere, _dummyPivot,
                new Vector3(0.2f, 1.44f, 0.15f), new Vector3(0f, 40f, 0f), new Vector3(0.22f, 0.26f, 0.08f), _leftZoneMat);
            GameObject topZone = TrainingVisualUtils.CreatePart("Zone_Overhead", PrimitiveType.Sphere, _dummyPivot,
                new Vector3(0f, 2.15f, 0.02f), new Vector3(-12f, 0f, 0f), new Vector3(0.24f, 0.07f, 0.22f), _overheadZoneMat);
            GameObject rightZone = TrainingVisualUtils.CreatePart("Zone_Right", PrimitiveType.Sphere, _dummyPivot,
                new Vector3(-0.2f, 1.44f, 0.15f), new Vector3(0f, -40f, 0f), new Vector3(0.22f, 0.26f, 0.08f), _rightZoneMat);

            _leftZoneRenderer = leftZone.GetComponent<Renderer>();
            _overheadZoneRenderer = topZone.GetComponent<Renderer>();
            _rightZoneRenderer = rightZone.GetComponent<Renderer>();

            foreach (Material m in new[] { _leftZoneMat, _overheadZoneMat, _rightZoneMat })
            {
                m.EnableKeyword("_EMISSION");
            }
        }

        private void CacheZoneRenderers()
        {
            if (_dummyPivot == null) return;
            Transform l = _dummyPivot.Find("Zone_Left");
            Transform o = _dummyPivot.Find("Zone_Overhead");
            Transform r = _dummyPivot.Find("Zone_Right");
            if (l != null)
            {
                _leftZoneRenderer = l.GetComponent<Renderer>();
                _leftZoneMat = _leftZoneRenderer != null ? _leftZoneRenderer.material : null;
            }
            if (o != null)
            {
                _overheadZoneRenderer = o.GetComponent<Renderer>();
                _overheadZoneMat = _overheadZoneRenderer != null ? _overheadZoneRenderer.material : null;
            }
            if (r != null)
            {
                _rightZoneRenderer = r.GetComponent<Renderer>();
                _rightZoneMat = _rightZoneRenderer != null ? _rightZoneRenderer.material : null;
            }
        }

        public void SetActiveZone(SwordStrikeDirection direction, bool enabled)
        {
            _activeDirection = direction;
            _highlightEnabled = enabled;
            if (!enabled) _glowTarget = 0f;
        }

        /// <summary>Açık yerin parlaklığı (0..1): yönetici zamanlamaya göre her karede verir.</summary>
        public void SetOpeningGlow(float glow01)
        {
            _glowTarget = Mathf.Clamp01(glow01);
        }

        /// <summary>Vuruş yerinin dünya konumu (saman savrulması / ileride hedefleme için).</summary>
        public Vector3 ZoneWorld(SwordStrikeDirection dir)
        {
            Renderer r = dir == SwordStrikeDirection.Left ? _leftZoneRenderer
                : (dir == SwordStrikeDirection.Right ? _rightZoneRenderer : _overheadZoneRenderer);
            return r != null ? r.transform.position : DummyCenterWorld;
        }

        public void TriggerHitRecoil(SwordStrikeDirection direction, float strength)
        {
            _flashedDirection = direction;
            _hitFlashTimer = 0.18f;

            // +X = oyuncunun SOL'u; darbe gövdeyi geriye (-Z) ve darbenin geldiği yönün tersine iter.
            switch (direction)
            {
                case SwordStrikeDirection.Left:
                    _recoilVelocity += new Vector3(-80f, 120f, 110f) * strength;
                    break;
                case SwordStrikeDirection.Right:
                    _recoilVelocity += new Vector3(-80f, -120f, -110f) * strength;
                    break;
                default:
                    _recoilVelocity += new Vector3(-150f, 0f, 0f) * strength;
                    break;
            }

            SpawnStrawPuff(direction, Mathf.RoundToInt(Mathf.Lerp(5f, 14f, Mathf.Clamp01(strength - 0.4f))));
        }

        private void SpawnStrawPuff(SwordStrikeDirection dir, int count)
        {
            if (_strawMat == null) return;
            Vector3 origin = ZoneWorld(dir);
            Vector3 toPlayer = transform.forward;
            Vector3 side = dir == SwordStrikeDirection.Left ? transform.right
                : (dir == SwordStrikeDirection.Right ? -transform.right : Vector3.up);
            for (int i = 0; i < count; i++)
            {
                float size = Random.Range(0.018f, 0.04f);
                GameObject go = TrainingVisualUtils.CreatePart("Straw", PrimitiveType.Cube, null,
                    origin + Random.insideUnitSphere * 0.06f, Random.insideUnitSphere * 180f,
                    new Vector3(size * 0.35f, size * 2.6f, size * 0.35f), _strawMat);
                Renderer rend = go.GetComponent<Renderer>();
                if (rend != null) rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Vector3 v = side * Random.Range(0.5f, 1.4f) + toPlayer * Random.Range(-0.2f, 0.6f)
                    + Vector3.up * Random.Range(0.6f, 1.5f) + Random.insideUnitSphere * 0.5f;
                float life = Random.Range(0.6f, 1.1f);
                _straws.Add(new Straw
                {
                    T = go.transform,
                    Vel = v,
                    Spin = Random.insideUnitSphere * 540f,
                    Life = life,
                    MaxLife = life,
                    Size = size
                });
            }
        }

        private void Update()
        {
            if (_dummyPivot == null) return;
            float dt = Time.deltaTime;

            // Yay-sönümleme: direk üstünde ağır, birkaç kez sallanıp durur
            Vector3 spring = -_recoilAngles * 70f;
            Vector3 damping = -_recoilVelocity * 6.5f;
            _recoilVelocity += (spring + damping) * dt;
            _recoilAngles += _recoilVelocity * dt;
            _dummyPivot.localRotation = Quaternion.Euler(_recoilAngles);

            if (_hitFlashTimer > 0f) _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);

            float target = _highlightEnabled ? _glowTarget : 0f;
            _glow = Mathf.MoveTowards(_glow, target, dt * 5f);

            UpdateZoneColor(_leftZoneMat, SwordStrikeDirection.Left);
            UpdateZoneColor(_overheadZoneMat, SwordStrikeDirection.Overhead);
            UpdateZoneColor(_rightZoneMat, SwordStrikeDirection.Right);

            for (int i = _straws.Count - 1; i >= 0; i--)
            {
                Straw s = _straws[i];
                s.Life -= dt;
                if (s.T == null || s.Life <= 0f)
                {
                    if (s.T != null) Destroy(s.T.gameObject);
                    _straws.RemoveAt(i);
                    continue;
                }
                s.Vel += Vector3.down * 3.2f * dt;          // saman hafif: yavaş düşer
                s.Vel *= 1f - Mathf.Min(1f, 2.2f * dt);     // hava direnci
                s.T.position += s.Vel * dt;
                s.T.Rotate(s.Spin * dt, Space.Self);
                float k = Mathf.Clamp01(s.Life / (s.MaxLife * 0.4f));
                s.T.localScale = new Vector3(s.Size * 0.35f, s.Size * 2.6f, s.Size * 0.35f) * k;
                _straws[i] = s;
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _straws.Count; i++)
            {
                if (_straws[i].T != null) Destroy(_straws[i].T.gameObject);
            }
            _straws.Clear();
        }

        private void UpdateZoneColor(Material mat, SwordStrikeDirection dir)
        {
            if (mat == null) return;

            Color baseCol = PadColor;
            Color emissive = Color.black;

            if (_hitFlashTimer > 0f && _flashedDirection == dir)
            {
                float f = _hitFlashTimer / 0.18f;
                baseCol = Color.Lerp(PadColor, PadLitColor, f);
                emissive = GlowColor * (0.9f * f);
            }
            else if (_highlightEnabled && _activeDirection == dir)
            {
                // Sakin bir "nefes": zamanlama parlaklığı + çok hafif titreşim
                float g = _glow * (0.94f + 0.06f * Mathf.Sin(Time.time * 5f));
                baseCol = Color.Lerp(PadColor, PadLitColor, 0.25f + 0.55f * g);
                emissive = GlowColor * (0.12f + 0.95f * g);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseCol);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissive);
        }

        public static string GetDirectionLabel(SwordStrikeDirection dir)
        {
            switch (dir)
            {
                case SwordStrikeDirection.Left: return "SOL " + GameInput.Hint("[A]", "[X]");
                case SwordStrikeDirection.Right: return "SAĞ " + GameInput.Hint("[D]", "[B]");
                default: return "ÜST " + GameInput.Hint("[W]", "[Y]");
            }
        }
    }
}
