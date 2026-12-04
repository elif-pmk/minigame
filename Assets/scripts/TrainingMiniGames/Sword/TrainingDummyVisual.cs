using TrainingMiniGames.Core;
using UnityEngine;

namespace TrainingMiniGames.Sword
{
    public enum SwordStrikeDirection
    {
        Left = 0,
        Overhead = 1,
        Right = 2
    }

    public class TrainingDummyVisual : MonoBehaviour
    {
        private Transform _dummyPivot;
        private Renderer _leftZoneRenderer;
        private Renderer _overheadZoneRenderer;
        private Renderer _rightZoneRenderer;

        private Material _leftZoneMat;
        private Material _overheadZoneMat;
        private Material _rightZoneMat;

        private SwordStrikeDirection _activeDirection = SwordStrikeDirection.Overhead;
        private bool _highlightEnabled = true;

        // Yaylı tepki fiziği
        private Vector3 _recoilAngles;
        private Vector3 _recoilVelocity;
        private float _hitFlashTimer;
        private SwordStrikeDirection _flashedDirection;

        public Vector3 DummyCenterWorld => _dummyPivot != null
            ? _dummyPivot.TransformPoint(new Vector3(0f, 1.45f, 0f))
            : transform.position + new Vector3(0f, 1.45f, 0f);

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

            Material woodDark = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.19f, 0.10f), 0.20f);
            Material woodLight = TrainingVisualUtils.CreateMaterial(new Color(0.52f, 0.36f, 0.20f), 0.18f);
            Material linenMat = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.68f, 0.50f), 0.12f);
            Material leatherMat = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.14f, 0.09f), 0.25f);
            Material ironMat = TrainingVisualUtils.CreateMaterial(new Color(0.48f, 0.51f, 0.56f), 0.62f, 0.78f);

            // Sabit Ahşap Taban
            TrainingVisualUtils.CreatePart("BaseCross_X", PrimitiveType.Cube, transform,
                new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(1.55f, 0.16f, 0.26f), woodDark);
            TrainingVisualUtils.CreatePart("BaseCross_Z", PrimitiveType.Cube, transform,
                new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.26f, 0.16f, 1.55f), woodDark);
            TrainingVisualUtils.CreatePart("BaseSocket", PrimitiveType.Cylinder, transform,
                new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(0.32f, 0.16f, 0.32f), ironMat);

            // Hareketli Kukla Gövde Pivotu
            GameObject pivotGo = new GameObject("DummyPivot");
            pivotGo.transform.SetParent(transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            _dummyPivot = pivotGo.transform;

            // Ana Direk
            TrainingVisualUtils.CreatePart("CenterPost", PrimitiveType.Cylinder, _dummyPivot,
                new Vector3(0f, 0.85f, 0f), Vector3.zero, new Vector3(0.18f, 0.85f, 0.18f), woodDark);

            // Dolgulu Gövde
            TrainingVisualUtils.CreatePart("Torso", PrimitiveType.Cylinder, _dummyPivot,
                new Vector3(0f, 1.32f, 0f), Vector3.zero, new Vector3(0.58f, 0.44f, 0.46f), linenMat);

            // Deri Kemer ve Çapraz Kayış
            TrainingVisualUtils.CreatePart("Belt", PrimitiveType.Cylinder, _dummyPivot,
                new Vector3(0f, 1.08f, 0f), Vector3.zero, new Vector3(0.61f, 0.07f, 0.49f), leatherMat);
            TrainingVisualUtils.CreatePart("ChestStrap", PrimitiveType.Cube, _dummyPivot,
                new Vector3(0f, 1.36f, -0.22f), new Vector3(0f, 0f, 32f), new Vector3(0.10f, 0.78f, 0.05f), leatherMat);

            // Omuz Direği ve Kollar
            TrainingVisualUtils.CreatePart("ShoulderBar", PrimitiveType.Cylinder, _dummyPivot,
                new Vector3(0f, 1.62f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.14f, 0.76f, 0.14f), woodLight);
            TrainingVisualUtils.CreatePart("LeftGuardBoard", PrimitiveType.Cube, _dummyPivot,
                new Vector3(-0.74f, 1.54f, -0.05f), new Vector3(0f, 12f, 0f), new Vector3(0.18f, 0.56f, 0.14f), woodDark);
            TrainingVisualUtils.CreatePart("RightGuardBoard", PrimitiveType.Cube, _dummyPivot,
                new Vector3(0.74f, 1.54f, -0.05f), new Vector3(0f, -12f, 0f), new Vector3(0.18f, 0.56f, 0.14f), woodDark);

            // Baş ve Miğfer
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _dummyPivot,
                new Vector3(0f, 1.98f, 0f), Vector3.zero, new Vector3(0.38f, 0.42f, 0.38f), linenMat);
            TrainingVisualUtils.CreatePart("HelmetDome", PrimitiveType.Sphere, _dummyPivot,
                new Vector3(0f, 2.08f, 0f), Vector3.zero, new Vector3(0.42f, 0.30f, 0.42f), ironMat);
            TrainingVisualUtils.CreatePart("HelmetRim", PrimitiveType.Cylinder, _dummyPivot,
                new Vector3(0f, 2.02f, 0f), Vector3.zero, new Vector3(0.45f, 0.04f, 0.45f), ironMat);

            // 3 Yönlü Vuruş Hedef Bölgeleri (Sol / Üst / Sağ)
            _leftZoneMat = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.30f, 0.35f), 0.4f);
            _overheadZoneMat = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.30f, 0.35f), 0.4f);
            _rightZoneMat = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.30f, 0.35f), 0.4f);

            GameObject leftZone = TrainingVisualUtils.CreatePart("Zone_Left", PrimitiveType.Sphere, _dummyPivot,
                new Vector3(-0.42f, 1.44f, -0.25f), Vector3.zero, new Vector3(0.30f, 0.36f, 0.14f), _leftZoneMat);
            GameObject topZone = TrainingVisualUtils.CreatePart("Zone_Overhead", PrimitiveType.Sphere, _dummyPivot,
                new Vector3(0f, 2.06f, -0.22f), Vector3.zero, new Vector3(0.34f, 0.28f, 0.14f), _overheadZoneMat);
            GameObject rightZone = TrainingVisualUtils.CreatePart("Zone_Right", PrimitiveType.Sphere, _dummyPivot,
                new Vector3(0.42f, 1.44f, -0.25f), Vector3.zero, new Vector3(0.30f, 0.36f, 0.14f), _rightZoneMat);

            _leftZoneRenderer = leftZone.GetComponent<Renderer>();
            _overheadZoneRenderer = topZone.GetComponent<Renderer>();
            _rightZoneRenderer = rightZone.GetComponent<Renderer>();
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
        }

        public void TriggerHitRecoil(SwordStrikeDirection direction, float strength)
        {
            _flashedDirection = direction;
            _hitFlashTimer = 0.22f;

            switch (direction)
            {
                case SwordStrikeDirection.Left:
                    _recoilVelocity += new Vector3(95f, -155f, -70f) * strength;
                    break;
                case SwordStrikeDirection.Right:
                    _recoilVelocity += new Vector3(95f, 155f, 70f) * strength;
                    break;
                default:
                    _recoilVelocity += new Vector3(165f, 0f, 0f) * strength;
                    break;
            }
        }

        private void Update()
        {
            if (_dummyPivot == null) return;

            // Yay-sönümleme kukla geri tepmesi
            Vector3 spring = -_recoilAngles * 85f;
            Vector3 damping = -_recoilVelocity * 9.5f;
            _recoilVelocity += (spring + damping) * Time.deltaTime;
            _recoilAngles += _recoilVelocity * Time.deltaTime;
            _dummyPivot.localRotation = Quaternion.Euler(_recoilAngles);

            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - Time.deltaTime);
            }

            UpdateZoneColor(_leftZoneMat, SwordStrikeDirection.Left);
            UpdateZoneColor(_overheadZoneMat, SwordStrikeDirection.Overhead);
            UpdateZoneColor(_rightZoneMat, SwordStrikeDirection.Right);
        }

        private void UpdateZoneColor(Material mat, SwordStrikeDirection dir)
        {
            if (mat == null) return;

            Color baseCol;
            Color emissiveCol;

            if (_hitFlashTimer > 0f && _flashedDirection == dir)
            {
                baseCol = new Color(1f, 0.96f, 0.80f);
                emissiveCol = new Color(1.4f, 0.95f, 0.35f);
            }
            else if (_highlightEnabled && _activeDirection == dir)
            {
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 7.5f);
                baseCol = Color.Lerp(new Color(0.92f, 0.55f, 0.14f), new Color(1f, 0.85f, 0.24f), pulse);
                emissiveCol = baseCol * (0.65f + 0.45f * pulse);
            }
            else
            {
                baseCol = new Color(0.24f, 0.26f, 0.30f);
                emissiveCol = Color.black;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseCol);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissiveCol);
        }

        public static string GetDirectionLabel(SwordStrikeDirection dir)
        {
            switch (dir)
            {
                case SwordStrikeDirection.Left: return "SOL [A]";
                case SwordStrikeDirection.Right: return "SAĞ [D]";
                default: return "ÜST [W]";
            }
        }
    }
}
