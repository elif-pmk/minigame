using System;
using TrainingMiniGames.Core;
using UnityEngine;

namespace TrainingMiniGames.Sword
{
    public enum SwordSwingOutcome
    {
        CleanHit,
        GrazeSlip,
        DeliberatePullBackMiss,
        NaturalMiss
    }

    public class SwordVisual : MonoBehaviour
    {
        private Transform _swordPivot;
        private TrailRenderer _bladeTrail;

        private readonly Vector3 _idlePos = new Vector3(0.46f, -0.34f, 0.78f);
        private readonly Vector3 _idleEuler = new Vector3(12f, -18f, 16f);

        private bool _isSwinging;
        private float _swingTimer;
        private float _swingDuration = 0.42f;
        private bool _impactTriggered;
        private SwordStrikeDirection _currentDir;
        private SwordSwingOutcome _currentOutcome;
        private Action _onImpactMoment;
        private Action _onSwingFinished;

        public bool IsSwinging => _isSwinging;

        public void BuildVisuals(Transform cameraTransform)
        {
            if (_swordPivot != null) return;

            transform.SetParent(cameraTransform, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;

            GameObject pivotGo = new GameObject("SwordPivot");
            pivotGo.transform.SetParent(transform, false);
            pivotGo.transform.localPosition = _idlePos;
            pivotGo.transform.localRotation = Quaternion.Euler(_idleEuler);
            _swordPivot = pivotGo.transform;

            Material steelMat = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.83f, 0.88f), 0.78f, 0.88f);
            Material fullerMat = TrainingVisualUtils.CreateMaterial(new Color(0.48f, 0.52f, 0.58f), 0.60f, 0.85f);
            Material brassMat = TrainingVisualUtils.CreateMaterial(new Color(0.82f, 0.64f, 0.24f), 0.62f, 0.82f);
            Material gripMat = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.12f, 0.08f), 0.22f);

            // Kabza & Topuz
            TrainingVisualUtils.CreatePart("Pommel", PrimitiveType.Sphere, _swordPivot,
                new Vector3(0f, -0.22f, 0f), Vector3.zero, new Vector3(0.068f, 0.068f, 0.068f), brassMat);
            TrainingVisualUtils.CreatePart("Grip", PrimitiveType.Cylinder, _swordPivot,
                new Vector3(0f, -0.10f, 0f), Vector3.zero, new Vector3(0.036f, 0.11f, 0.036f), gripMat);
            TrainingVisualUtils.CreatePart("Crossguard", PrimitiveType.Cube, _swordPivot,
                new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.24f, 0.032f, 0.042f), brassMat);

            // Namlu ve Oluk
            TrainingVisualUtils.CreatePart("Blade", PrimitiveType.Cube, _swordPivot,
                new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(0.062f, 0.82f, 0.016f), steelMat);
            TrainingVisualUtils.CreatePart("BladeFuller", PrimitiveType.Cube, _swordPivot,
                new Vector3(0f, 0.38f, 0f), Vector3.zero, new Vector3(0.020f, 0.64f, 0.020f), fullerMat);
            TrainingVisualUtils.CreatePart("BladeTip", PrimitiveType.Cube, _swordPivot,
                new Vector3(0f, 0.88f, 0f), new Vector3(0f, 0f, 45f), new Vector3(0.044f, 0.044f, 0.014f), steelMat);

            // Kılıç Savurma İzi
            GameObject tipGo = new GameObject("BladeTrailAnchor");
            tipGo.transform.SetParent(_swordPivot, false);
            tipGo.transform.localPosition = new Vector3(0f, 0.78f, 0f);
            _bladeTrail = tipGo.AddComponent<TrailRenderer>();
            _bladeTrail.time = 0.16f;
            _bladeTrail.startWidth = 0.12f;
            _bladeTrail.endWidth = 0.01f;
            _bladeTrail.minVertexDistance = 0.03f;
            _bladeTrail.emitting = false;
            _bladeTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            Material trailMat = new Material(unlit);
            Color trailCol = new Color(0.95f, 0.96f, 1f, 0.72f);
            if (trailMat.HasProperty("_BaseColor")) trailMat.SetColor("_BaseColor", trailCol);
            if (trailMat.HasProperty("_Color")) trailMat.SetColor("_Color", trailCol);
            _bladeTrail.sharedMaterial = trailMat;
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
            _swingDuration = outcome == SwordSwingOutcome.DeliberatePullBackMiss ? 0.50f : 0.42f;
            _impactTriggered = false;
            _isSwinging = true;

            if (_bladeTrail != null)
            {
                _bladeTrail.Clear();
                _bladeTrail.emitting = true;
            }
        }

        private void Update()
        {
            if (_swordPivot == null) return;

            if (!_isSwinging)
            {
                // Hafif nefes alma hareketi
                Vector3 breathe = new Vector3(
                    Mathf.Sin(Time.time * 1.8f) * 0.010f,
                    Mathf.Cos(Time.time * 2.4f) * 0.012f,
                    0f);
                _swordPivot.localPosition = Vector3.Lerp(_swordPivot.localPosition, _idlePos + breathe, Time.deltaTime * 10f);
                _swordPivot.localRotation = Quaternion.Slerp(_swordPivot.localRotation, Quaternion.Euler(_idleEuler), Time.deltaTime * 10f);
                return;
            }

            _swingTimer += Time.deltaTime;
            float t = Mathf.Clamp01(_swingTimer / _swingDuration);

            EvaluateSwingPose(t, out Vector3 pos, out Vector3 euler);
            _swordPivot.localPosition = pos;
            _swordPivot.localRotation = Quaternion.Euler(euler);

            if (!_impactTriggered && t >= 0.44f)
            {
                _impactTriggered = true;
                _onImpactMoment?.Invoke();
            }

            if (t >= 0.75f && _bladeTrail != null)
            {
                _bladeTrail.emitting = false;
            }

            if (t >= 1f)
            {
                _isSwinging = false;
                if (_bladeTrail != null) _bladeTrail.emitting = false;
                _onSwingFinished?.Invoke();
            }
        }

        private void EvaluateSwingPose(float t, out Vector3 pos, out Vector3 euler)
        {
            Vector3 windupPos;
            Vector3 windupEuler;
            Vector3 strikePos;
            Vector3 strikeEuler;
            Vector3 followPos;
            Vector3 followEuler;

            switch (_currentDir)
            {
                case SwordStrikeDirection.Left:
                    windupPos = new Vector3(-0.56f, -0.18f, 0.66f);
                    windupEuler = new Vector3(24f, 48f, 68f);
                    strikePos = new Vector3(-0.08f, -0.12f, 0.96f);
                    strikeEuler = new Vector3(42f, 18f, -15f);
                    followPos = new Vector3(0.54f, -0.26f, 0.72f);
                    followEuler = new Vector3(36f, -44f, -72f);
                    break;
                case SwordStrikeDirection.Right:
                    windupPos = new Vector3(0.62f, -0.14f, 0.66f);
                    windupEuler = new Vector3(24f, -52f, -68f);
                    strikePos = new Vector3(0.08f, -0.12f, 0.96f);
                    strikeEuler = new Vector3(42f, -18f, 15f);
                    followPos = new Vector3(-0.52f, -0.26f, 0.72f);
                    followEuler = new Vector3(36f, 44f, 72f);
                    break;
                default: // Overhead
                    windupPos = new Vector3(0.18f, 0.42f, 0.56f);
                    windupEuler = new Vector3(-42f, -8f, 6f);
                    strikePos = new Vector3(0.02f, -0.04f, 0.98f);
                    strikeEuler = new Vector3(62f, -4f, 4f);
                    followPos = new Vector3(-0.10f, -0.44f, 0.74f);
                    followEuler = new Vector3(95f, 8f, 12f);
                    break;
            }

            // Kasıtlı geri çekme (DeliberatePullBackMiss): Tam temas anında kılıç geriye/yana kaçar!
            if (_currentOutcome == SwordSwingOutcome.DeliberatePullBackMiss)
            {
                strikePos = new Vector3(strikePos.x + (_currentDir == SwordStrikeDirection.Left ? -0.34f : 0.34f), strikePos.y + 0.16f, 0.58f);
                strikeEuler += new Vector3(-28f, _currentDir == SwordStrikeDirection.Left ? 38f : -38f, 32f);
                followPos = new Vector3(0.58f, -0.12f, 0.60f);
                followEuler = new Vector3(-12f, -42f, 46f);
            }
            else if (_currentOutcome == SwordSwingOutcome.GrazeSlip)
            {
                // Hafif sıyırma / kabza kayması tepmesi
                strikePos += new Vector3(0.12f, -0.06f, -0.08f);
                followPos += new Vector3(0.16f, 0.10f, -0.16f);
                followEuler += new Vector3(-24f, 22f, -26f);
            }
            else if (_currentOutcome == SwordSwingOutcome.NaturalMiss)
            {
                strikePos += new Vector3(0.28f, -0.14f, -0.12f);
            }

            if (t < 0.24f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.24f);
                pos = Vector3.Lerp(_idlePos, windupPos, k);
                euler = Vector3.Lerp(_idleEuler, windupEuler, k);
            }
            else if (t < 0.52f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.24f) / 0.28f);
                pos = Vector3.Lerp(windupPos, strikePos, k);
                euler = Vector3.Lerp(windupEuler, strikeEuler, k);
            }
            else if (t < 0.78f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.52f) / 0.26f);
                pos = Vector3.Lerp(strikePos, followPos, k);
                euler = Vector3.Lerp(strikeEuler, followEuler, k);
            }
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.78f) / 0.22f);
                pos = Vector3.Lerp(followPos, _idlePos, k);
                euler = Vector3.Lerp(followEuler, _idleEuler, k);
            }
        }
    }
}
