using Game.Core;
using UnityEngine;

namespace MiniGames.SageTea
{
    /// <summary>
    /// Küçük kardeş: Saklambaç / Aşık Kemiği'ndeki kardeşle aynı görünüm (mavi entari, kırmızı külah).
    /// Hedef noktaya koşar (adım hoplaması), sevinçle zıplar, istenen noktaya döner.
    /// </summary>
    public class SageTeaChildFigure : MonoBehaviour
    {
        private Transform _visual;
        private Transform _headPivot;
        private float _height = 1.05f;
        private float _joy;
        private float _joyTarget;
        private float _phase;

        private bool _walking;
        private Vector3 _walkTarget;
        private float _walkSpeed = 2.2f;
        private float _yaw;
        private float _targetYaw;

        public bool IsWalking => _walking;

        public static SageTeaChildFigure Create(string name, Vector3 groundPos, float height,
            Color cloth, Color skin, Color hat, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = groundPos;
            SageTeaChildFigure f = go.AddComponent<SageTeaChildFigure>();
            f._height = height;
            f.Build(cloth, skin, hat);
            return f;
        }

        private void Build(Color cloth, Color skin, Color hat)
        {
            GameObject v = new GameObject("Visual");
            v.transform.SetParent(transform, false);
            _visual = v.transform;

            Material clothMat = TrainingVisualUtils.CreateMaterial(cloth, 0.12f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(skin, 0.2f);
            Material hatMat = TrainingVisualUtils.CreateMaterial(hat, 0.15f);

            float bodyH = _height * 0.78f;
            float w = _height * 0.30f;
            float headD = _height * 0.21f;

            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Capsule, _visual,
                new Vector3(0f, bodyH * 0.5f, 0f), Vector3.zero, new Vector3(w, bodyH * 0.5f, w), clothMat);
            TrainingVisualUtils.CreatePart("Arm_L", PrimitiveType.Capsule, _visual,
                new Vector3(-w * 0.58f, bodyH * 0.66f, 0f), Vector3.zero, new Vector3(w * 0.26f, bodyH * 0.32f, w * 0.26f), clothMat);
            TrainingVisualUtils.CreatePart("Arm_R", PrimitiveType.Capsule, _visual,
                new Vector3(w * 0.58f, bodyH * 0.66f, 0f), Vector3.zero, new Vector3(w * 0.26f, bodyH * 0.32f, w * 0.26f), clothMat);

            GameObject hp = new GameObject("HeadPivot");
            hp.transform.SetParent(_visual, false);
            hp.transform.localPosition = new Vector3(0f, bodyH * 0.97f, 0f);
            _headPivot = hp.transform;
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, headD * 0.5f, 0f), Vector3.zero, Vector3.one * headD, skinMat);
            TrainingVisualUtils.CreatePart("Nose", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, headD * 0.48f, headD * 0.5f), Vector3.zero, Vector3.one * (headD * 0.18f), skinMat);
            TrainingVisualUtils.CreatePart("Hat", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, headD * 0.74f, -headD * 0.04f), Vector3.zero,
                new Vector3(headD * 1.06f, headD * 0.6f, headD * 1.06f), hatMat);
        }

        public void FacePoint(Vector3 p, bool instant = false)
        {
            Vector3 d = p - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return;
            _targetYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            if (instant)
            {
                _yaw = _targetYaw;
                transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            }
        }

        public void WalkTo(Vector3 target, float speed)
        {
            _walkTarget = target;
            _walkTarget.y = transform.position.y;
            _walkSpeed = speed;
            _walking = true;
        }

        public void SetJoy(bool on)
        {
            _joyTarget = on ? 1f : 0f;
        }

        private void Update()
        {
            if (_visual == null) return;
            float dt = Time.deltaTime;

            if (_walking)
            {
                Vector3 pos = transform.position;
                Vector3 to = _walkTarget - pos;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist < 0.03f)
                {
                    _walking = false;
                }
                else
                {
                    FacePoint(_walkTarget);
                    transform.position = pos + to / dist * Mathf.Min(dist, _walkSpeed * dt);
                }
            }

            _yaw = Mathf.MoveTowardsAngle(_yaw, _targetYaw, 300f * dt);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            _joy = Mathf.MoveTowards(_joy, _joyTarget, dt * 3f);
            _phase += dt * (_walking ? 14f : 9f);
            float hop = _walking
                ? Mathf.Abs(Mathf.Sin(_phase)) * 0.06f
                : Mathf.Abs(Mathf.Sin(_phase)) * 0.16f * _joy;
            _visual.localPosition = new Vector3(0f, hop, 0f);
            _visual.localRotation = Quaternion.Euler(_walking ? 6f : 0f, 0f, _walking ? Mathf.Sin(_phase) * 4f : 0f);
            if (_headPivot != null)
            {
                _headPivot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_phase * 0.5f) * 5f * _joy);
            }
        }
    }
}
