using Game.Core;
using UnityEngine;

namespace MiniGames.HideAndSeek
{
    /// <summary>
    /// Prosedürel figür (kapsül gövde + küre kafa). Kardeş için çömelme / zıplama,
    /// cariyeler için oturma pozu ve oyuncuya doğru başını (gövdesini) çevirme desteği.
    /// </summary>
    public class HideAndSeekFigure : MonoBehaviour
    {
        private Transform _visual;
        private Transform _headPivot;
        private float _height = 1.05f;
        private bool _seated;

        private float _joy;
        private float _joyTarget;
        private float _crouch;
        private float _crouchTarget;
        private float _crouchY = DefaultCrouchY;
        private float _pulse;
        private const float DefaultCrouchY = 0.62f;
        private float _phase;
        private float _phaseOffset;

        private float _restYaw;
        private bool _look;
        private Vector3 _lookPoint;

        public float Height => _height;
        public bool IsCrouched => _crouchTarget > 0.5f;

        /// <summary>Ayaktayken şapkanın tepesi (kökten yukarı, metre).</summary>
        public float TopHeight => _height * ((_seated ? 0.55f : 0.78f) * 0.97f + 0.21f * 1.04f);

        /// <summary>Kollar dahil yatay yarı genişlik (ayakta).</summary>
        public float HalfWidth => _height * (_seated ? 0.26f : 0.30f) * (0.58f + 0.13f);

        /// <summary>Gövdenin yatay yarıçapı (ayakta).</summary>
        public float Radius => _height * (_seated ? 0.26f : 0.30f) * 0.5f;

        /// <summary>
        /// Çömelince en fazla bu yüksekliğe sığsın (sedir / sofra altı). Varsayılan çömelme (%62) zaten sığıyorsa değişmez.
        /// Alçak tavan altındayken kıkırdama zıplaması da kapanır (baş tahtadan / minderden çıkmasın).
        /// float.PositiveInfinity = sınır yok.
        /// </summary>
        public bool LowCrouch => _crouchY < DefaultCrouchY - 0.001f;

        public void SetCrouchLimit(float maxHeight)
        {
            float top = Mathf.Max(0.1f, TopHeight);
            _crouchY = float.IsInfinity(maxHeight) ? DefaultCrouchY : Mathf.Clamp(maxHeight / top, 0.25f, DefaultCrouchY);
        }

        public static HideAndSeekFigure Create(
            string objectName,
            Vector3 groundPosition,
            float height,
            Color clothColor,
            Color skinColor,
            Color hatColor,
            bool seated,
            Transform parent)
        {
            GameObject root = new GameObject(objectName);
            if (parent != null) root.transform.SetParent(parent, true);
            root.transform.position = groundPosition;

            HideAndSeekFigure fig = root.AddComponent<HideAndSeekFigure>();
            fig._height = height;
            fig._seated = seated;
            fig._phaseOffset = Random.Range(0f, 6.28f);
            fig._restYaw = 0f;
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

            float bodyH = _height * (_seated ? 0.55f : 0.78f);
            float w = _height * (_seated ? 0.26f : 0.30f);
            float headD = _height * 0.21f;

            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Capsule, _visual,
                new Vector3(0f, bodyH * 0.5f, 0f), Vector3.zero, new Vector3(w, bodyH * 0.5f, w), clothMat);

            float armX = w * 0.58f;
            float armH = bodyH * 0.32f;
            TrainingVisualUtils.CreatePart("Arm_L", PrimitiveType.Capsule, _visual,
                new Vector3(-armX, bodyH * 0.66f, 0f), Vector3.zero, new Vector3(w * 0.26f, armH, w * 0.26f), clothMat);
            TrainingVisualUtils.CreatePart("Arm_R", PrimitiveType.Capsule, _visual,
                new Vector3(armX, bodyH * 0.66f, 0f), Vector3.zero, new Vector3(w * 0.26f, armH, w * 0.26f), clothMat);

            if (_seated)
            {
                // Oturan figür: kalçadan öne doğru uzanan uyluklar.
                TrainingVisualUtils.CreatePart("Thighs", PrimitiveType.Capsule, _visual,
                    new Vector3(0f, _height * 0.07f, _height * 0.22f), new Vector3(90f, 0f, 0f),
                    new Vector3(w * 0.95f, _height * 0.21f, w * 0.5f), clothMat);
            }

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

        /// <summary>Yatay düzlemde verilen noktaya hemen döner ve bu yönü dinlenme yönü yapar.</summary>
        public void FacePoint(Vector3 worldPoint)
        {
            Vector3 d = worldPoint - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f)
            {
                _restYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, _restYaw, 0f);
            }
        }

        /// <summary>Dinlenme yönünü (Y ekseni, derece) verir ve hemen uygular.</summary>
        public void SetRestYaw(float yawDegrees)
        {
            _restYaw = yawDegrees;
            transform.rotation = Quaternion.Euler(0f, _restYaw, 0f);
        }

        public float RestYaw => _restYaw;

        /// <summary>True ise figür yavaşça verilen noktaya döner; false ise dinlenme yönüne geri döner.</summary>
        public void SetLooking(bool on, Vector3 point)
        {
            _look = on;
            _lookPoint = point;
        }

        public void SetJoy(bool on)
        {
            _joyTarget = on ? 1f : 0f;
        }

        public void SetCrouch(bool on, bool immediate = false)
        {
            _crouchTarget = on ? 1f : 0f;
            if (immediate) _crouch = _crouchTarget;
        }

        /// <summary>Kısa tek seferlik hoplama (kıkırdama).</summary>
        public void Pulse()
        {
            _pulse = 1f;
        }

        private void Update()
        {
            if (_visual == null) return;
            float dt = Time.deltaTime;

            _phase += dt * 9f;
            _joy = Mathf.MoveTowards(_joy, _joyTarget, dt * 3f);
            _crouch = Mathf.MoveTowards(_crouch, _crouchTarget, dt * 4f);
            _pulse = Mathf.MoveTowards(_pulse, 0f, dt * 4f);

            float hop = 0f;
            if (_joy > 0.01f)
            {
                hop += Mathf.Abs(Mathf.Sin(_phase + _phaseOffset)) * 0.18f * _joy;
            }
            hop += Mathf.Sin(_pulse * Mathf.PI) * 0.08f;
            if (_crouchY < DefaultCrouchY - 0.001f) hop *= 1f - _crouch;

            float sy = Mathf.Lerp(1f, _crouchY, _crouch);
            float sxz = Mathf.Lerp(1f, 1.12f, _crouch);
            _visual.localScale = new Vector3(sxz, sy, sxz);
            _visual.localPosition = new Vector3(0f, hop, 0f);

            if (_headPivot != null)
            {
                float tilt = _seated ? Mathf.Sin(_phase * 0.12f + _phaseOffset) * 3f : Mathf.Sin(_phase * 0.5f + _phaseOffset) * 5f * _joy;
                _headPivot.localRotation = Quaternion.Euler(0f, 0f, tilt);
            }

            float targetYaw = _restYaw;
            if (_look)
            {
                Vector3 d = _lookPoint - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f)
                {
                    targetYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                }
            }
            Quaternion target = Quaternion.Euler(0f, targetYaw, 0f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, 160f * dt);
        }
    }
}
