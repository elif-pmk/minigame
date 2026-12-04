using System;
using TrainingMiniGames.Core;
using UnityEngine;

namespace TrainingMiniGames.Archery
{
    public class ArcheryArrow : MonoBehaviour
    {
        private Vector3 _startPos;
        private Vector3 _initialAimEndPos;
        private Vector3 _finalEndPos;
        private float _flightDuration;
        private float _arcHeight;
        private float _elapsed;
        private bool _isFlying;
        private bool _hasSabotageCurve;
        private Action<ArcheryArrow> _onLanded;

        // Saplanma titreşimi
        private bool _isWobbling;
        private float _wobbleTimer;
        private Quaternion _impactRotation;

        public bool WasMiss { get; private set; }

        public static ArcheryArrow Spawn(
            Vector3 startPos,
            Vector3 initialAimTargetPos,
            Vector3 finalLandingPos,
            float flightDuration,
            bool hasSabotageCurve,
            bool wasMiss,
            Action<ArcheryArrow> onLanded)
        {
            GameObject go = new GameObject("ArcheryArrow");
            go.transform.position = startPos;
            ArcheryArrow arrow = go.AddComponent<ArcheryArrow>();
            arrow.BuildVisuals(hasSabotageCurve);
            arrow.Launch(startPos, initialAimTargetPos, finalLandingPos, flightDuration, hasSabotageCurve, wasMiss, onLanded);
            return arrow;
        }

        private void BuildVisuals(bool highlightTrail)
        {
            Material woodMat = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.36f, 0.18f), 0.2f);
            Material metalMat = TrainingVisualUtils.CreateMaterial(new Color(0.75f, 0.78f, 0.84f), 0.65f, 0.8f);
            Material fletchMat = TrainingVisualUtils.CreateMaterial(
                highlightTrail ? new Color(0.95f, 0.36f, 0.22f) : new Color(0.86f, 0.18f, 0.18f),
                0.2f);
            Material nockMat = TrainingVisualUtils.CreateMaterial(new Color(0.95f, 0.92f, 0.82f), 0.3f);

            // Gövde (Z ekseni boyunca ileri uzanır, uç Z = 0 noktasında olacak şekilde geriye uzatılır)
            TrainingVisualUtils.CreatePart("Shaft", PrimitiveType.Cylinder, transform,
                new Vector3(0f, 0f, -0.45f), new Vector3(90f, 0f, 0f), new Vector3(0.022f, 0.45f, 0.022f), woodMat);

            // Metal Ok Ucu
            TrainingVisualUtils.CreatePart("Arrowhead", PrimitiveType.Cube, transform,
                new Vector3(0f, 0f, -0.02f), new Vector3(0f, 0f, 45f), new Vector3(0.042f, 0.042f, 0.11f), metalMat);

            // Arka Tüy Kanatları (Fletching)
            TrainingVisualUtils.CreatePart("Fletch_H", PrimitiveType.Cube, transform,
                new Vector3(0f, 0f, -0.82f), Vector3.zero, new Vector3(0.11f, 0.008f, 0.16f), fletchMat);
            TrainingVisualUtils.CreatePart("Fletch_V", PrimitiveType.Cube, transform,
                new Vector3(0f, 0f, -0.82f), Vector3.zero, new Vector3(0.008f, 0.11f, 0.16f), fletchMat);

            // Kiriş Yeri (Nock)
            TrainingVisualUtils.CreatePart("Nock", PrimitiveType.Sphere, transform,
                new Vector3(0f, 0f, -0.90f), Vector3.zero, new Vector3(0.032f, 0.032f, 0.04f), nockMat);

            // Uçuş İzi (TrailRenderer)
            TrailRenderer trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.28f;
            trail.startWidth = 0.032f;
            trail.endWidth = 0.004f;
            trail.minVertexDistance = 0.05f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
            Material trailMat = new Material(unlitShader);
            Color trailColor = highlightTrail
                ? new Color(1f, 0.55f, 0.35f, 0.85f)
                : new Color(0.96f, 0.94f, 0.82f, 0.72f);
            if (trailMat.HasProperty("_BaseColor")) trailMat.SetColor("_BaseColor", trailColor);
            if (trailMat.HasProperty("_Color")) trailMat.SetColor("_Color", trailColor);
            trail.sharedMaterial = trailMat;
        }

        private void Launch(
            Vector3 startPos,
            Vector3 initialAimTargetPos,
            Vector3 finalLandingPos,
            float flightDuration,
            bool hasSabotageCurve,
            bool wasMiss,
            Action<ArcheryArrow> onLanded)
        {
            _startPos = startPos;
            _initialAimEndPos = initialAimTargetPos;
            _finalEndPos = finalLandingPos;
            _flightDuration = Mathf.Max(0.18f, flightDuration);
            _arcHeight = Mathf.Clamp(Vector3.Distance(startPos, finalLandingPos) * 0.032f, 0.18f, 0.75f);
            _hasSabotageCurve = hasSabotageCurve;
            WasMiss = wasMiss;
            _onLanded = onLanded;
            _elapsed = 0f;
            _isFlying = true;

            Vector3 initDir = (EvaluatePosition(0.05f) - _startPos).normalized;
            if (initDir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(initDir);
            }
        }

        private void Update()
        {
            if (_isFlying)
            {
                _elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_elapsed / _flightDuration);

                Vector3 prevPos = transform.position;
                Vector3 nextPos = EvaluatePosition(t);
                transform.position = nextPos;

                Vector3 velocity = nextPos - prevPos;
                if (velocity.sqrMagnitude > 0.000001f)
                {
                    transform.rotation = Quaternion.LookRotation(velocity.normalized);
                }

                if (t >= 1f)
                {
                    _isFlying = false;
                    _impactRotation = transform.rotation;
                    _isWobbling = true;
                    _wobbleTimer = 0f;
                    _onLanded?.Invoke(this);
                }
            }
            else if (_isWobbling)
            {
                _wobbleTimer += Time.deltaTime;
                float damp = Mathf.Exp(-_wobbleTimer * 9f);
                float angle = Mathf.Sin(_wobbleTimer * 52f) * 4.5f * damp;
                transform.rotation = _impactRotation * Quaternion.Euler(angle, angle * 0.4f, 0f);
                if (_wobbleTimer > 0.45f)
                {
                    transform.rotation = _impactRotation;
                    _isWobbling = false;
                }
            }
        }

        private Vector3 EvaluatePosition(float t)
        {
            // İlk %40 boyunca oyuncunun nişan aldığı yola yakın uçar, sonra kasıtlı sapma belirginleşir
            float sabotageBlend = _hasSabotageCurve ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.92f, t)) : 1f;
            Vector3 blendedTarget = Vector3.Lerp(_initialAimEndPos, _finalEndPos, sabotageBlend);
            Vector3 linear = Vector3.Lerp(_startPos, blendedTarget, t);

            // Doğal yerçekimi parabolü
            float arc = 4f * _arcHeight * t * (1f - t);
            linear.y += arc;
            return linear;
        }
    }
}
