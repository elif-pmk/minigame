using TrainingMiniGames.Core;
using UnityEngine;

namespace TrainingMiniGames.Archery
{
    public class ArcheryBowVisual : MonoBehaviour
    {
        private Transform _bowPivot;
        private Transform _nockedArrow;
        private Transform _topTip;
        private Transform _bottomTip;
        private LineRenderer _stringLine;

        private Vector3 _restLocalPos = new Vector3(0.32f, -0.22f, 0.72f);
        private Vector3 _drawLocalPos = new Vector3(0.20f, -0.14f, 0.62f);

        private float _drawAmount;
        private float _twitchTimer;
        private Vector2 _twitchDirection;
        private bool _arrowVisible = true;

        public Vector3 ArrowSpawnWorldPos => _nockedArrow != null
            ? _nockedArrow.TransformPoint(new Vector3(0f, 0f, 0.35f))
            : transform.position + transform.forward * 0.8f;

        public void BuildVisuals(Transform cameraTransform)
        {
            if (_bowPivot != null) return;

            transform.SetParent(cameraTransform, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;

            GameObject pivotGo = new GameObject("BowPivot");
            pivotGo.transform.SetParent(transform, false);
            pivotGo.transform.localPosition = _restLocalPos;
            pivotGo.transform.localRotation = Quaternion.Euler(0f, -6f, 12f);
            _bowPivot = pivotGo.transform;

            Material bowWood = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.24f, 0.11f), 0.30f);
            Material leatherMat = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.11f, 0.08f), 0.18f);
            Material metalMat = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.78f, 0.82f), 0.65f, 0.8f);
            Material arrowWood = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.42f, 0.20f), 0.22f);
            Material fletchMat = TrainingVisualUtils.CreateMaterial(new Color(0.86f, 0.18f, 0.18f), 0.2f);

            // Kabza
            TrainingVisualUtils.CreatePart("Grip", PrimitiveType.Cylinder, _bowPivot,
                Vector3.zero, Vector3.zero, new Vector3(0.042f, 0.11f, 0.042f), leatherMat);

            // Üst ve Alt Yay Kolları (Kavisli)
            TrainingVisualUtils.CreatePart("UpperLimb_A", PrimitiveType.Cube, _bowPivot,
                new Vector3(0f, 0.22f, 0.03f), new Vector3(-14f, 0f, 0f), new Vector3(0.028f, 0.28f, 0.036f), bowWood);
            TrainingVisualUtils.CreatePart("UpperLimb_B", PrimitiveType.Cube, _bowPivot,
                new Vector3(0f, 0.45f, -0.04f), new Vector3(-34f, 0f, 0f), new Vector3(0.022f, 0.26f, 0.028f), bowWood);

            TrainingVisualUtils.CreatePart("LowerLimb_A", PrimitiveType.Cube, _bowPivot,
                new Vector3(0f, -0.22f, 0.03f), new Vector3(14f, 0f, 0f), new Vector3(0.028f, 0.28f, 0.036f), bowWood);
            TrainingVisualUtils.CreatePart("LowerLimb_B", PrimitiveType.Cube, _bowPivot,
                new Vector3(0f, -0.45f, -0.04f), new Vector3(34f, 0f, 0f), new Vector3(0.022f, 0.26f, 0.028f), bowWood);

            // Kiriş Bağlantı Uçları
            GameObject topTipGo = new GameObject("TopTip");
            topTipGo.transform.SetParent(_bowPivot, false);
            topTipGo.transform.localPosition = new Vector3(0f, 0.56f, -0.11f);
            _topTip = topTipGo.transform;

            GameObject botTipGo = new GameObject("BottomTip");
            botTipGo.transform.SetParent(_bowPivot, false);
            botTipGo.transform.localPosition = new Vector3(0f, -0.56f, -0.11f);
            _bottomTip = botTipGo.transform;

            // Kiriş (LineRenderer)
            GameObject stringGo = new GameObject("BowString");
            stringGo.transform.SetParent(_bowPivot, false);
            _stringLine = stringGo.AddComponent<LineRenderer>();
            _stringLine.useWorldSpace = false;
            _stringLine.positionCount = 3;
            _stringLine.startWidth = 0.008f;
            _stringLine.endWidth = 0.008f;
            _stringLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            Material strMat = new Material(unlit);
            if (strMat.HasProperty("_BaseColor")) strMat.SetColor("_BaseColor", new Color(0.92f, 0.90f, 0.84f));
            if (strMat.HasProperty("_Color")) strMat.SetColor("_Color", new Color(0.92f, 0.90f, 0.84f));
            _stringLine.sharedMaterial = strMat;

            // Yaya Takılı Ok
            GameObject arrowGo = new GameObject("NockedArrow");
            arrowGo.transform.SetParent(_bowPivot, false);
            arrowGo.transform.localPosition = new Vector3(-0.03f, 0.03f, 0.08f);
            _nockedArrow = arrowGo.transform;

            TrainingVisualUtils.CreatePart("NockedShaft", PrimitiveType.Cylinder, _nockedArrow,
                new Vector3(0f, 0f, 0.14f), new Vector3(90f, 0f, 0f), new Vector3(0.016f, 0.34f, 0.016f), arrowWood);
            TrainingVisualUtils.CreatePart("NockedTip", PrimitiveType.Cube, _nockedArrow,
                new Vector3(0f, 0f, 0.48f), new Vector3(0f, 0f, 45f), new Vector3(0.032f, 0.032f, 0.08f), metalMat);
            TrainingVisualUtils.CreatePart("NockedFletch", PrimitiveType.Cube, _nockedArrow,
                new Vector3(0f, 0f, -0.15f), Vector3.zero, new Vector3(0.07f, 0.006f, 0.11f), fletchMat);

            UpdateBowState(0f, true, Vector3.zero);
        }

        public void SetDrawState(float drawAmount, bool showArrow, Vector3 aimWorldPoint)
        {
            _drawAmount = Mathf.Clamp01(drawAmount);
            _arrowVisible = showArrow;
            UpdateBowState(_drawAmount, _arrowVisible, aimWorldPoint);
        }

        public void TriggerSabotageTwitch(Vector2 direction)
        {
            _twitchDirection = direction.sqrMagnitude > 0.01f ? direction.normalized : Vector2.right;
            _twitchTimer = 0.24f;
        }

        private void UpdateBowState(float draw, bool showArrow, Vector3 aimWorldPoint)
        {
            if (_bowPivot == null) return;

            Vector3 basePos = Vector3.Lerp(_restLocalPos, _drawLocalPos, draw);

            // Tam gerilmede hafif kas titremesi
            if (draw > 0.75f)
            {
                float shake = (draw - 0.75f) * 0.016f;
                basePos.x += Mathf.Sin(Time.time * 28f) * shake;
                basePos.y += Mathf.Cos(Time.time * 34f) * shake;
            }

            // Kasıtlı ıskalama anında belirgin bilek kayması
            Vector3 twitchEuler = Vector3.zero;
            if (_twitchTimer > 0f)
            {
                _twitchTimer = Mathf.Max(0f, _twitchTimer - Time.deltaTime);
                float t = _twitchTimer / 0.24f;
                float kick = Mathf.Sin(t * Mathf.PI);
                twitchEuler = new Vector3(-_twitchDirection.y * 14f * kick, _twitchDirection.x * 16f * kick, -12f * kick);
            }

            _bowPivot.localPosition = basePos;

            Quaternion targetRot = Quaternion.Euler(0f, Mathf.Lerp(-6f, -1f, draw), Mathf.Lerp(12f, 4f, draw));
            if (aimWorldPoint != Vector3.zero && transform.parent != null)
            {
                Vector3 localAimDir = transform.parent.InverseTransformDirection((aimWorldPoint - _bowPivot.position).normalized);
                if (localAimDir.sqrMagnitude > 0.001f)
                {
                    targetRot = Quaternion.LookRotation(localAimDir, Vector3.up) * Quaternion.Euler(0f, 0f, Mathf.Lerp(10f, 3f, draw));
                }
            }
            _bowPivot.localRotation = targetRot * Quaternion.Euler(twitchEuler);

            // Kiriş çekişi
            float pullBack = Mathf.Lerp(0f, 0.34f, draw);
            Vector3 nockPoint = new Vector3(0f, 0f, -0.11f - pullBack);

            if (_stringLine != null && _topTip != null && _bottomTip != null)
            {
                _stringLine.SetPosition(0, _topTip.localPosition);
                _stringLine.SetPosition(1, nockPoint);
                _stringLine.SetPosition(2, _bottomTip.localPosition);
            }

            if (_nockedArrow != null)
            {
                _nockedArrow.gameObject.SetActive(showArrow);
                _nockedArrow.localPosition = new Vector3(-0.028f, 0.02f, 0.08f - pullBack);
            }
        }
    }
}
