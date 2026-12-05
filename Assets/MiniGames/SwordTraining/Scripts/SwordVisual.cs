using System;
using Game.Core;
using UnityEngine;

namespace MiniGames.SwordTraining
{
    public enum SwordSwingOutcome
    {
        CleanHit,
        GrazeSlip,
        DeliberatePullBackMiss,
        NaturalMiss
    }

    /// <summary>
    /// Birinci şahıs tahta talim kılıcı (hafif kavisli, deri sargılı kabza) ve onu tutan el / kaftan yeni.
    /// Savuruş ağırlıklıdır: geriye kalkış (hazırlık) → hızlanan vuruş → temas anında kısa duraksama (isabette) →
    /// savrulma (hafif taşma) → yavaşça gard'a dönüş. Temasta kamera küçük bir tepme yapar.
    /// Genel API (PlaySwing / IsSwinging / BuildVisuals) Elif'in sürümüyle aynı; PlayParry hikâyedeki karşılamalar için.
    /// </summary>
    public class SwordVisual : MonoBehaviour
    {
        private Transform _swordPivot;
        private Transform _cam;
        private TrailRenderer _bladeTrail;

        private static readonly Vector3 IdlePos = new Vector3(0.40f, -0.36f, 0.74f);
        private static readonly Vector3 IdleEuler = new Vector3(14f, -16f, 22f);

        // Savuruş evreleri (normalleştirilmiş zaman)
        private const float WindEnd = 0.36f;    // hazırlık biter
        private const float ImpactT = 0.47f;    // temas
        private const float FollowEnd = 0.68f;  // savrulma biter

        private bool _isSwinging;
        private bool _isParry;
        private float _swingTimer;
        private float _swingDuration = 0.6f;
        private float _hitStop;
        private bool _impactTriggered;
        private SwordStrikeDirection _currentDir;
        private SwordSwingOutcome _currentOutcome;
        private Action _onImpactMoment;
        private Action _onSwingFinished;

        // kamera tepmesi (yaylı)
        private Quaternion _camBaseRot;
        private bool _kickActive;
        private Vector3 _kick, _kickVel;

        public bool IsSwinging => _isSwinging;

        public void BuildVisuals(Transform cameraTransform)
        {
            if (_swordPivot != null) return;

            _cam = cameraTransform;
            transform.SetParent(cameraTransform, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;

            GameObject pivotGo = new GameObject("SwordPivot");
            pivotGo.transform.SetParent(transform, false);
            pivotGo.transform.localPosition = IdlePos;
            pivotGo.transform.localRotation = Quaternion.Euler(IdleEuler);
            _swordPivot = pivotGo.transform;

            Material woodBlade = TrainingVisualUtils.CreateMaterial(new Color(0.63f, 0.47f, 0.30f), 0.28f);
            Material woodDark = TrainingVisualUtils.CreateMaterial(new Color(0.33f, 0.22f, 0.13f), 0.22f);
            Material leather = TrainingVisualUtils.CreateMaterial(new Color(0.26f, 0.15f, 0.09f), 0.18f);
            Material cord = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.70f, 0.52f), 0.1f);
            Material skin = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.58f, 0.45f), 0.15f);
            Material sleeve = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.30f, 0.22f), 0.1f);
            Material cuff = TrainingVisualUtils.CreateMaterial(new Color(0.86f, 0.78f, 0.58f), 0.12f);

            // Kabza: topuz, deri sargı, sicim bilezikler, küçük tahta balçak
            TrainingVisualUtils.CreatePart("Pommel", PrimitiveType.Sphere, _swordPivot,
                new Vector3(0f, -0.2f, 0f), Vector3.zero, new Vector3(0.05f, 0.045f, 0.05f), woodDark);
            TrainingVisualUtils.CreatePart("Grip", PrimitiveType.Cylinder, _swordPivot,
                new Vector3(0f, -0.09f, 0f), Vector3.zero, new Vector3(0.034f, 0.1f, 0.034f), leather);
            for (int i = 0; i < 2; i++)
            {
                TrainingVisualUtils.CreatePart("GripCord", PrimitiveType.Cylinder, _swordPivot,
                    new Vector3(0f, -0.17f + i * 0.15f, 0f), Vector3.zero, new Vector3(0.038f, 0.008f, 0.038f), cord);
            }
            TrainingVisualUtils.CreatePart("Guard", PrimitiveType.Cube, _swordPivot,
                new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.15f, 0.026f, 0.04f), woodDark);

            // Namlu: üç parçalı, hafifçe kavisli tahta kılıç (kılıç/pala çizgisi)
            Vector3 start = new Vector3(0f, 0.035f, 0f);
            float[] seg = { 0.3f, 0.28f, 0.22f };
            float[] angle = { 2f, 7f, 13f };
            float[] width = { 0.05f, 0.048f, 0.044f };
            for (int i = 0; i < seg.Length; i++)
            {
                float a = angle[i] * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                TrainingVisualUtils.CreatePart("Blade_" + i, PrimitiveType.Cube, _swordPivot,
                    start + dir * (seg[i] * 0.5f), new Vector3(0f, 0f, -angle[i]), new Vector3(width[i], seg[i] + 0.01f, 0.02f), woodBlade);
                start += dir * seg[i];
            }
            TrainingVisualUtils.CreatePart("BladeTip", PrimitiveType.Cube, _swordPivot,
                start + new Vector3(0.004f, -0.004f, 0f), new Vector3(0f, 0f, 32f), new Vector3(0.032f, 0.032f, 0.019f), woodBlade);

            // Tutan el ve kaftan yeni (kabzadan kameraya doğru)
            TrainingVisualUtils.CreatePart("Fist", PrimitiveType.Sphere, _swordPivot,
                new Vector3(0.004f, -0.09f, -0.008f), Vector3.zero, new Vector3(0.085f, 0.105f, 0.09f), skin);
            Vector3 armDir = new Vector3(0.12f, -0.42f, -0.9f).normalized;
            Quaternion armRot = Quaternion.FromToRotation(Vector3.up, armDir);
            GameObject cuffGo = TrainingVisualUtils.CreatePart("Cuff", PrimitiveType.Cylinder, _swordPivot,
                new Vector3(0f, -0.09f, 0f) + armDir * 0.07f, Vector3.zero, new Vector3(0.095f, 0.022f, 0.095f), cuff);
            cuffGo.transform.localRotation = armRot;
            GameObject armGo = TrainingVisualUtils.CreatePart("Sleeve", PrimitiveType.Capsule, _swordPivot,
                new Vector3(0f, -0.09f, 0f) + armDir * 0.27f, Vector3.zero, new Vector3(0.1f, 0.2f, 0.1f), sleeve);
            armGo.transform.localRotation = armRot;

            // Savuruş izi: kısa, soluk, toz rengi (parlak beyaz iz yerine)
            GameObject tipGo = new GameObject("BladeTrailAnchor");
            tipGo.transform.SetParent(_swordPivot, false);
            tipGo.transform.localPosition = start - new Vector3(0.02f, 0.06f, 0f);
            _bladeTrail = tipGo.AddComponent<TrailRenderer>();
            _bladeTrail.time = 0.1f;
            _bladeTrail.startWidth = 0.07f;
            _bladeTrail.endWidth = 0.0f;
            _bladeTrail.minVertexDistance = 0.02f;
            _bladeTrail.emitting = false;
            _bladeTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _bladeTrail.receiveShadows = false;

            Shader trailShader = Shader.Find("Sprites/Default");
            if (trailShader == null) trailShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (trailShader != null)
            {
                Material trailMat = new Material(trailShader);
                Color c = new Color(0.96f, 0.90f, 0.78f, 1f);
                if (trailMat.HasProperty("_BaseColor")) trailMat.SetColor("_BaseColor", c);
                if (trailMat.HasProperty("_Color")) trailMat.SetColor("_Color", c);
                _bladeTrail.sharedMaterial = trailMat;
            }
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.96f, 0.90f, 0.78f), 0f), new GradientColorKey(new Color(0.85f, 0.78f, 0.64f), 1f) },
                new[] { new GradientAlphaKey(0.22f, 0f), new GradientAlphaKey(0f, 1f) });
            _bladeTrail.colorGradient = g;
        }

        public void PlaySwing(
            SwordStrikeDirection direction,
            SwordSwingOutcome outcome,
            Action onImpactMoment,
            Action onSwingFinished)
        {
            _currentDir = direction;
            _currentOutcome = outcome;
            _onImpactMoment = onImpactMoment;
            _onSwingFinished = onSwingFinished;
            _swingTimer = 0f;
            _hitStop = 0f;
            _isParry = false;
            _swingDuration = outcome == SwordSwingOutcome.DeliberatePullBackMiss ? 0.68f : 0.6f;
            _impactTriggered = false;
            _isSwinging = true;

            if (_bladeTrail != null)
            {
                _bladeTrail.Clear();
                _bladeTrail.emitting = false; // hazırlıkta iz yok; vuruşta açılır
            }
        }

        /// <summary>Hikâye: ağabeyin hamlesini karşılama — kılıç o yana hızla kalkar, tahta tahtaya çarpar, geri iner.</summary>
        public void PlayParry(SwordStrikeDirection direction)
        {
            _currentDir = direction;
            _currentOutcome = SwordSwingOutcome.CleanHit;
            _onImpactMoment = null;
            _onSwingFinished = null;
            _swingTimer = 0f;
            _hitStop = 0f;
            _isParry = true;
            _swingDuration = 0.55f;
            _impactTriggered = false;
            _isSwinging = true;
            if (_bladeTrail != null)
            {
                _bladeTrail.Clear();
                _bladeTrail.emitting = false;
            }
        }

        /// <summary>Kameraya küçük bir tepme (derece). Yaylı söner; hikâyenin konum sarsıntısıyla çakışmaz.</summary>
        public void Kick(Vector3 eulerImpulse)
        {
            if (_cam == null) return;
            if (!_kickActive)
            {
                _camBaseRot = _cam.localRotation;
                _kick = Vector3.zero;
                _kickVel = Vector3.zero;
                _kickActive = true;
            }
            _kickVel += eulerImpulse * 40f;
        }

        private void Update()
        {
            if (_swordPivot == null) return;

            if (!_isSwinging)
            {
                // Gard: nefes ve hafif ağırlık salınımı
                Vector3 breathe = new Vector3(
                    Mathf.Sin(Time.time * 1.3f) * 0.006f,
                    Mathf.Sin(Time.time * 2.1f) * 0.008f,
                    0f);
                Vector3 sway = new Vector3(Mathf.Sin(Time.time * 0.9f) * 1.2f, 0f, Mathf.Sin(Time.time * 1.1f) * 1.5f);
                float k = 1f - Mathf.Exp(-8f * Time.deltaTime);
                _swordPivot.localPosition = Vector3.Lerp(_swordPivot.localPosition, IdlePos + breathe, k);
                _swordPivot.localRotation = Quaternion.Slerp(_swordPivot.localRotation, Quaternion.Euler(IdleEuler + sway), k);
                return;
            }

            if (_hitStop > 0f)
            {
                _hitStop -= Time.deltaTime; // temas anında kısa duraksama: ağırlık hissi
                return;
            }

            _swingTimer += Time.deltaTime;
            float t = Mathf.Clamp01(_swingTimer / _swingDuration);

            Vector3 pos;
            Quaternion rot;
            if (_isParry) EvaluateParryPose(t, out pos, out rot);
            else EvaluateSwingPose(t, out pos, out rot);
            _swordPivot.localPosition = pos;
            _swordPivot.localRotation = rot;

            if (_bladeTrail != null && !_isParry)
            {
                _bladeTrail.emitting = t > WindEnd - 0.02f && t < FollowEnd - 0.06f;
            }

            float impactAt = _isParry ? 0.22f : ImpactT;
            if (!_impactTriggered && t >= impactAt)
            {
                _impactTriggered = true;
                OnImpactFeel();
                _onImpactMoment?.Invoke();
            }

            if (t >= 1f)
            {
                _isSwinging = false;
                if (_bladeTrail != null) _bladeTrail.emitting = false;
                Action done = _onSwingFinished;
                _onSwingFinished = null;
                done?.Invoke();
            }
        }

        private void OnImpactFeel()
        {
            float side = _currentDir == SwordStrikeDirection.Left ? -1f : (_currentDir == SwordStrikeDirection.Right ? 1f : 0f);
            if (_isParry)
            {
                _hitStop = 0.05f;
                Kick(new Vector3(-1.1f, -side * 0.6f, side * 0.8f));
                return;
            }
            switch (_currentOutcome)
            {
                case SwordSwingOutcome.CleanHit:
                    _hitStop = 0.065f;
                    Kick(new Vector3(1.4f, side * 0.9f, -side * 1.1f));
                    break;
                case SwordSwingOutcome.GrazeSlip:
                    _hitStop = 0.03f;
                    Kick(new Vector3(0.6f, side * 0.5f, -side * 0.5f));
                    break;
                default:
                    // boşa savurma: gövde savruluşu kadar küçük bir yatış
                    Kick(new Vector3(0.25f, side * 0.6f, -side * 0.6f));
                    break;
            }
        }

        private void LateUpdate()
        {
            if (!_kickActive || _cam == null) return;
            float dt = Time.deltaTime;
            _kickVel += (-_kick * 260f - _kickVel * 22f) * dt;
            _kick += _kickVel * dt;
            if (_kick.sqrMagnitude < 0.0004f && _kickVel.sqrMagnitude < 0.01f)
            {
                _cam.localRotation = _camBaseRot;
                _kickActive = false;
                return;
            }
            _cam.localRotation = _camBaseRot * Quaternion.Euler(_kick);
        }

        private static float EaseInOut(float x) { return x * x * (3f - 2f * x); }
        private static float EaseIn(float x) { return x * x * x; }
        private static float EaseOutBack(float x)
        {
            const float c1 = 1.3f;
            const float c3 = c1 + 1f;
            float m = x - 1f;
            return 1f + c3 * m * m * m + c1 * m * m;
        }

        private void EvaluateSwingPose(float t, out Vector3 pos, out Quaternion rot)
        {
            Vector3 windupPos, windupEuler, strikePos, strikeEuler, followPos, followEuler;

            switch (_currentDir)
            {
                case SwordStrikeDirection.Left:
                    windupPos = new Vector3(-0.50f, -0.10f, 0.58f);
                    windupEuler = new Vector3(18f, 52f, 74f);
                    strikePos = new Vector3(-0.06f, -0.10f, 0.98f);
                    strikeEuler = new Vector3(48f, 16f, -12f);
                    followPos = new Vector3(0.52f, -0.30f, 0.70f);
                    followEuler = new Vector3(40f, -46f, -78f);
                    break;
                case SwordStrikeDirection.Right:
                    windupPos = new Vector3(0.60f, -0.06f, 0.56f);
                    windupEuler = new Vector3(18f, -56f, -74f);
                    strikePos = new Vector3(0.06f, -0.10f, 0.98f);
                    strikeEuler = new Vector3(48f, -16f, 12f);
                    followPos = new Vector3(-0.50f, -0.30f, 0.70f);
                    followEuler = new Vector3(40f, 46f, 78f);
                    break;
                default: // Overhead
                    windupPos = new Vector3(0.16f, 0.36f, 0.44f);
                    windupEuler = new Vector3(-58f, -8f, 8f);
                    strikePos = new Vector3(0.02f, -0.02f, 1.0f);
                    strikeEuler = new Vector3(66f, -4f, 4f);
                    followPos = new Vector3(-0.06f, -0.48f, 0.72f);
                    followEuler = new Vector3(98f, 6f, 10f);
                    break;
            }

            if (_currentOutcome == SwordSwingOutcome.DeliberatePullBackMiss)
            {
                // Son anda kılıç geri çekilir: temas yerine gövdeye doğru kıvrılır
                float s = _currentDir == SwordStrikeDirection.Left ? -1f : 1f;
                strikePos = new Vector3(strikePos.x + s * 0.30f, strikePos.y + 0.14f, 0.6f);
                strikeEuler += new Vector3(-30f, -s * 36f, s * 28f);
                followPos = new Vector3(0.5f, -0.16f, 0.6f);
                followEuler = new Vector3(-8f, -38f, 44f);
            }
            else if (_currentOutcome == SwordSwingOutcome.GrazeSlip)
            {
                strikePos += new Vector3(0.10f, -0.05f, -0.06f);
                followPos += new Vector3(0.14f, 0.10f, -0.14f);
                followEuler += new Vector3(-20f, 20f, -24f);
            }
            else if (_currentOutcome == SwordSwingOutcome.NaturalMiss)
            {
                strikePos += new Vector3(0.24f, -0.12f, -0.1f);
                followPos += new Vector3(0.1f, -0.1f, 0.04f);
            }

            // Hazırlıkta biraz daha geri kalkıp (taşma) sonra vuruşa geçer
            Vector3 cockPos = windupPos + (windupPos - IdlePos) * 0.08f;

            if (t < WindEnd)
            {
                float k = EaseInOut(t / WindEnd);
                pos = Vector3.Lerp(IdlePos, cockPos, k);
                rot = Quaternion.Slerp(Quaternion.Euler(IdleEuler), Quaternion.Euler(windupEuler), k);
            }
            else if (t < ImpactT)
            {
                float k = EaseIn((t - WindEnd) / (ImpactT - WindEnd));
                pos = Vector3.Lerp(cockPos, strikePos, k);
                rot = Quaternion.Slerp(Quaternion.Euler(windupEuler), Quaternion.Euler(strikeEuler), k);
            }
            else if (t < FollowEnd)
            {
                float k = EaseOutBack((t - ImpactT) / (FollowEnd - ImpactT));
                pos = Vector3.LerpUnclamped(strikePos, followPos, k);
                rot = Quaternion.SlerpUnclamped(Quaternion.Euler(strikeEuler), Quaternion.Euler(followEuler), k);
            }
            else
            {
                float k = EaseInOut((t - FollowEnd) / (1f - FollowEnd));
                pos = Vector3.Lerp(followPos, IdlePos, k);
                rot = Quaternion.Slerp(Quaternion.Euler(followEuler), Quaternion.Euler(IdleEuler), k);
            }
        }

        private void EvaluateParryPose(float t, out Vector3 pos, out Quaternion rot)
        {
            Vector3 blockPos;
            Vector3 blockEuler;
            switch (_currentDir)
            {
                case SwordStrikeDirection.Left:
                    blockPos = new Vector3(-0.26f, -0.02f, 0.66f);
                    blockEuler = new Vector3(6f, 20f, 14f);
                    break;
                case SwordStrikeDirection.Right:
                    blockPos = new Vector3(0.30f, -0.02f, 0.66f);
                    blockEuler = new Vector3(6f, -20f, -14f);
                    break;
                default:
                    blockPos = new Vector3(0.02f, 0.18f, 0.66f);
                    blockEuler = new Vector3(8f, 0f, 84f); // namlu yatay, başın üstünde
                    break;
            }

            if (t < 0.22f)
            {
                float k = EaseOutBack(t / 0.22f);
                pos = Vector3.LerpUnclamped(IdlePos, blockPos, k);
                rot = Quaternion.SlerpUnclamped(Quaternion.Euler(IdleEuler), Quaternion.Euler(blockEuler), k);
            }
            else if (t < 0.55f)
            {
                // darbeyi yer: biraz geri itilir
                float k = Mathf.Sin(Mathf.Clamp01((t - 0.22f) / 0.33f) * Mathf.PI);
                pos = blockPos + new Vector3(0f, -0.02f, -0.06f) * k;
                rot = Quaternion.Euler(blockEuler);
            }
            else
            {
                float k = EaseInOut((t - 0.55f) / 0.45f);
                pos = Vector3.Lerp(blockPos, IdlePos, k);
                rot = Quaternion.Slerp(Quaternion.Euler(blockEuler), Quaternion.Euler(IdleEuler), k);
            }
        }
    }
}
