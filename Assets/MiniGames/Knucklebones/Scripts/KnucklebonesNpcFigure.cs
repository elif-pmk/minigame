using Game.Core;
using UnityEngine;

namespace MiniGames.Knucklebones
{
    /// <summary>
    /// Basit prosedürel figür (kapsül gövde + küre kafa). Sevinç zıplaması, başını eğme / geri çekilme ve
    /// atış hamlesi (lunge) animasyonlarını destekler.
    /// </summary>
    public class KnucklebonesNpcFigure : MonoBehaviour
    {
        private Transform _visual;
        private Transform _headPivot;
        private float _height = 1.1f;
        private float _joy;
        private float _joyTarget;
        private float _bow;
        private float _bowTarget;
        private float _lunge;
        private float _phase;
        private float _phaseOffset;

        public float Height => _height;

        public Vector3 HandPosition
        {
            get { return transform.position + Vector3.up * (_height * 0.62f) + transform.forward * 0.28f; }
        }

        public static KnucklebonesNpcFigure Create(
            string objectName,
            Vector3 groundPosition,
            Vector3 lookAtPoint,
            float height,
            Color clothColor,
            Color skinColor,
            Color hatColor,
            Transform parent)
        {
            GameObject root = new GameObject(objectName);
            if (parent != null) root.transform.SetParent(parent, true);
            root.transform.position = groundPosition;

            KnucklebonesNpcFigure fig = root.AddComponent<KnucklebonesNpcFigure>();
            fig._height = height;
            fig._phaseOffset = Random.Range(0f, 6.28f);
            fig.FacePoint(lookAtPoint);
            fig.BuildBody(clothColor, skinColor, hatColor);
            return fig;
        }

        private void BuildBody(Color clothColor, Color skinColor, Color hatColor)
        {
            GameObject visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(transform, false);
            _visual = visualGo.transform;

            Material clothMat = TrainingVisualUtils.CreateMaterial(clothColor, 0.12f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(skinColor, 0.2f);
            Material hatMat = TrainingVisualUtils.CreateMaterial(hatColor, 0.15f);

            float bodyH = _height * 0.78f;
            float w = _height * 0.30f;
            float headD = _height * 0.21f;

            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Capsule, _visual,
                new Vector3(0f, bodyH * 0.5f, 0f), Vector3.zero, new Vector3(w, bodyH * 0.5f, w), clothMat);

            float armX = w * 0.58f;
            float armH = bodyH * 0.32f;
            TrainingVisualUtils.CreatePart("Arm_L", PrimitiveType.Capsule, _visual,
                new Vector3(-armX, bodyH * 0.66f, 0f), Vector3.zero, new Vector3(w * 0.26f, armH, w * 0.26f), clothMat);
            TrainingVisualUtils.CreatePart("Arm_R", PrimitiveType.Capsule, _visual,
                new Vector3(armX, bodyH * 0.66f, 0f), Vector3.zero, new Vector3(w * 0.26f, armH, w * 0.26f), clothMat);

            GameObject pivotGo = new GameObject("HeadPivot");
            pivotGo.transform.SetParent(_visual, false);
            pivotGo.transform.localPosition = new Vector3(0f, bodyH * 0.97f, 0f);
            _headPivot = pivotGo.transform;

            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, headD * 0.5f, 0f), Vector3.zero, Vector3.one * headD, skinMat);
            TrainingVisualUtils.CreatePart("Nose", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, headD * 0.48f, headD * 0.5f), Vector3.zero, Vector3.one * (headD * 0.18f), skinMat);
            TrainingVisualUtils.CreatePart("Hat", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, headD * 0.74f, -headD * 0.04f), Vector3.zero,
                new Vector3(headD * 1.06f, headD * 0.6f, headD * 1.06f), hatMat);
        }

        /// <summary>Yalnızca yatay düzlemde verilen noktaya döner.</summary>
        public void FacePoint(Vector3 worldPoint)
        {
            Vector3 d = worldPoint - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
        }

        public void SetJoy(bool on)
        {
            _joyTarget = on ? 1f : 0f;
        }

        /// <summary>Başı öne eğer ve hafifçe geri çekilir (sevinç söner).</summary>
        public void SetBow(bool on)
        {
            _bowTarget = on ? 1f : 0f;
        }

        public void PlayLunge()
        {
            _lunge = 1f;
        }

        private void Update()
        {
            if (_visual == null) return;
            float dt = Time.deltaTime;

            _joy = Mathf.MoveTowards(_joy, _joyTarget, dt * 2.5f);
            _bow = Mathf.MoveTowards(_bow, _bowTarget, dt * 0.7f);
            _lunge = Mathf.MoveTowards(_lunge, 0f, dt * 3.5f);
            _phase += dt * 9f;

            float hop = 0f;
            if (_joy > 0.01f)
            {
                hop = Mathf.Abs(Mathf.Sin(_phase + _phaseOffset)) * 0.14f * _joy;
            }

            float z = -0.20f * _bow + Mathf.Sin(_lunge * Mathf.PI) * 0.22f;
            _visual.localPosition = new Vector3(0f, hop, z);

            if (_headPivot != null)
            {
                _headPivot.localRotation = Quaternion.Euler(38f * _bow, 0f, Mathf.Sin(_phase * 0.5f + _phaseOffset) * 5f * _joy);
            }
        }
    }
}
