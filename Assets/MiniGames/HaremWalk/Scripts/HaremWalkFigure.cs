using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.HaremWalk
{
    /// <summary>
    /// Yürüyüş sahnesinin prosedürel figürü (Saklambaç'taki HideAndSeekFigure'dan uyarlandı: kapsül gövde + küre kafa).
    /// Eklenenler: omuzdan dönen kollar (kol kaldırma, yürürken sallanma), yol boyunca yürüme, selam (eğilme),
    /// baş sallama, uykulu baş eğme, diz çökmüş (dua eden) poz ve sağ ele nesne bağlama.
    /// </summary>
    public class HaremWalkFigure : MonoBehaviour
    {
        public enum Pose
        {
            Standing,
            Seated,
            Kneeling
        }

        public enum Headwear
        {
            Cap,      // yuvarlak takke / başlık
            Veil,     // başörtüsü: başı ve ensesi örter
            TallHat   // harem ağasının uzun külahı
        }

        private Transform _visual;
        private Transform _headPivot;
        private Transform _armL;
        private Transform _armR;
        private Transform _handR;
        private float _height = 1.6f;
        private Pose _pose;

        private float _phase;
        private float _phaseOffset;
        private float _bow;
        private float _bowTarget;
        private float _nod;
        private float _raiseL, _raiseLTarget;
        private float _raiseR, _raiseRTarget;
        private float _sleepy;
        private float _talk;
        private float _talkTimer;
        private float _pray;

        private float _restYaw;
        private bool _look;
        private Vector3 _lookPoint;

        private float _tiltPivotY;        // diz çöken figürde gövde kalçadan (alt yarıküre merkezi) eğilir

        /// <summary>Yürürken zemin yüksekliğini veren işlev (halı / taş yol geçişleri). Null ise yükseklik sabit kalır.</summary>
        public System.Func<Vector3, float> GroundSampler;

        private readonly List<Vector3> _path = new List<Vector3>();
        private float _walkSpeed = 1.3f;
        private float _walkBlend;

        public float Height => _height;
        public bool IsWalking => _path.Count > 0;
        public Transform RightHand => _handR;

        public static HaremWalkFigure Create(string objectName, Vector3 groundPosition, float height, Color clothColor,
            Color skinColor, Color hatColor, Pose pose, Headwear headwear, Transform parent)
        {
            GameObject root = new GameObject(objectName);
            if (parent != null) root.transform.SetParent(parent, true);
            root.transform.position = groundPosition;

            HaremWalkFigure fig = root.AddComponent<HaremWalkFigure>();
            fig._height = height;
            fig._pose = pose;
            fig._phaseOffset = Random.Range(0f, 6.28f);
            fig.BuildBody(clothColor, skinColor, hatColor, headwear);
            return fig;
        }

        private void BuildBody(Color clothColor, Color skinColor, Color hatColor, Headwear headwear)
        {
            GameObject visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(transform, false);
            _visual = visualGo.transform;

            Material clothMat = TrainingVisualUtils.CreateMaterial(clothColor, 0.12f);
            Material sashMat = TrainingVisualUtils.CreateMaterial(Color.Lerp(clothColor, new Color(0.85f, 0.70f, 0.35f), 0.55f), 0.3f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(skinColor, 0.2f);
            Material hatMat = TrainingVisualUtils.CreateMaterial(hatColor, 0.15f);

            bool low = _pose != Pose.Standing;
            float bodyH = _height * (low ? 0.55f : 0.78f);
            float w = _height * (low ? 0.26f : 0.28f);
            float headD = _height * 0.21f;
            float baseY = _pose == Pose.Kneeling ? 0.02f : 0f;
            _tiltPivotY = _pose == Pose.Kneeling ? baseY + w * 0.5f : 0f;

            // Gövde (uzun entari) + bel kuşağı
            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Capsule, _visual,
                new Vector3(0f, baseY + bodyH * 0.5f, 0f), Vector3.zero, new Vector3(w, bodyH * 0.5f, w), clothMat);
            TrainingVisualUtils.CreatePart("Sash", PrimitiveType.Cylinder, _visual,
                new Vector3(0f, baseY + bodyH * 0.56f, 0f), Vector3.zero, new Vector3(w * 1.04f, bodyH * 0.035f, w * 1.04f), sashMat);

            if (_pose == Pose.Seated || _pose == Pose.Kneeling)
            {
                // Öne uzanan uyluklar (oturan) ya da altına alınmış bacaklar (diz çöken). Diz çökende bacaklar gövdeyle
                // birlikte eğilmez (dua eğiliminde zemine girmesin diye köke bağlı).
                float thighLen = _pose == Pose.Seated ? _height * 0.21f : _height * 0.16f;
                TrainingVisualUtils.CreatePart("Thighs", PrimitiveType.Capsule, _pose == Pose.Kneeling ? transform : _visual,
                    new Vector3(0f, _height * 0.07f, _height * (_pose == Pose.Seated ? 0.22f : 0.12f)), new Vector3(90f, 0f, 0f),
                    new Vector3(w * 0.95f, thighLen, w * 0.5f), clothMat);
            }

            // Kollar: omuzdaki pivottan aşağı sarkar
            float armX = w * 0.58f;
            float armLen = bodyH * 0.34f;
            float shoulderY = baseY + bodyH * 0.84f;
            _armL = MakeArm("Arm_L", -armX, shoulderY, armLen, w, clothMat, skinMat, out _);
            _armR = MakeArm("Arm_R", armX, shoulderY, armLen, w, clothMat, skinMat, out _handR);

            GameObject pivotGo = new GameObject("HeadPivot");
            pivotGo.transform.SetParent(_visual, false);
            pivotGo.transform.localPosition = new Vector3(0f, baseY + bodyH * 0.97f, 0f);
            _headPivot = pivotGo.transform;

            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, headD * 0.5f, 0f), Vector3.zero, Vector3.one * headD, skinMat);
            TrainingVisualUtils.CreatePart("Nose", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, headD * 0.48f, headD * 0.5f), Vector3.zero, Vector3.one * (headD * 0.18f), skinMat);

            switch (headwear)
            {
                case Headwear.Veil:
                    TrainingVisualUtils.CreatePart("Veil", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, headD * 0.62f, -headD * 0.1f), Vector3.zero,
                        new Vector3(headD * 1.14f, headD * 0.92f, headD * 1.12f), hatMat);
                    TrainingVisualUtils.CreatePart("VeilBack", PrimitiveType.Capsule, _headPivot,
                        new Vector3(0f, headD * 0.05f, -headD * 0.42f), new Vector3(12f, 0f, 0f),
                        new Vector3(headD * 0.95f, headD * 0.6f, headD * 0.35f), hatMat);
                    break;
                case Headwear.TallHat:
                    TrainingVisualUtils.CreatePart("HatBand", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, headD * 0.85f, 0f), Vector3.zero,
                        new Vector3(headD * 1.08f, headD * 0.12f, headD * 1.08f), sashMat);
                    TrainingVisualUtils.CreatePart("HatTall", PrimitiveType.Cylinder, _headPivot,
                        new Vector3(0f, headD * 1.35f, -headD * 0.04f), new Vector3(-6f, 0f, 0f),
                        new Vector3(headD * 0.92f, headD * 0.5f, headD * 0.92f), hatMat);
                    break;
                default:
                    TrainingVisualUtils.CreatePart("Hat", PrimitiveType.Sphere, _headPivot,
                        new Vector3(0f, headD * 0.74f, -headD * 0.04f), Vector3.zero,
                        new Vector3(headD * 1.06f, headD * 0.6f, headD * 1.06f), hatMat);
                    break;
            }
        }

        private Transform MakeArm(string name, float x, float shoulderY, float armLen, float w, Material cloth, Material skin,
            out Transform hand)
        {
            GameObject pivot = new GameObject(name);
            pivot.transform.SetParent(_visual, false);
            pivot.transform.localPosition = new Vector3(x, shoulderY, 0f);
            TrainingVisualUtils.CreatePart("Sleeve", PrimitiveType.Capsule, pivot.transform,
                new Vector3(0f, -armLen, 0f), Vector3.zero, new Vector3(w * 0.26f, armLen, w * 0.26f), cloth);
            TrainingVisualUtils.CreatePart("Hand", PrimitiveType.Sphere, pivot.transform,
                new Vector3(0f, -armLen * 2f, 0f), Vector3.zero, Vector3.one * (w * 0.24f), skin);
            GameObject h = new GameObject("HandAnchor");
            h.transform.SetParent(pivot.transform, false);
            h.transform.localPosition = new Vector3(0f, -armLen * 2f, 0f);
            hand = h.transform;
            return pivot.transform;
        }

        // ------------------------------------------------------------------
        // Komutlar
        // ------------------------------------------------------------------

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

        /// <summary>Dinlenme yönünü değiştirir; figür oraya yavaşça döner (anında değil).</summary>
        public void TurnToward(Vector3 worldPoint)
        {
            Vector3 d = worldPoint - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) _restYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        public void SetLooking(bool on, Vector3 point)
        {
            _look = on;
            _lookPoint = point;
        }

        /// <summary>Selam: baş ve gövde öne eğilir, sağ el göğse gelir.</summary>
        public void SetBow(bool on)
        {
            _bowTarget = on ? 1f : 0f;
        }

        public void Nod()
        {
            _nod = 1f;
        }

        /// <summary>0..1: kol öne-yukarı kalkar (1 = baş hizasının üstünde).</summary>
        public void SetArmRaise(float left01, float right01)
        {
            _raiseLTarget = Mathf.Clamp01(left01);
            _raiseRTarget = Mathf.Clamp01(right01);
        }

        public void SetSleepy(bool on)
        {
            _sleepy = on ? 1f : 0f;
        }

        /// <summary>Konuşma: birkaç saniye boyunca baş hafifçe sallanır.</summary>
        public void Talk(float seconds)
        {
            _talkTimer = Mathf.Max(_talkTimer, seconds);
        }

        /// <summary>Dua eden (diz çöken) figür için yavaş eğilip doğrulma.</summary>
        public void SetPraying(bool on)
        {
            _pray = on ? 1f : 0f;
        }

        /// <summary>Verilen noktalardan geçerek yürür (zemin yüksekliği korunur).</summary>
        public void WalkPath(float speed, params Vector3[] points)
        {
            _path.Clear();
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                p.y = transform.position.y;
                _path.Add(p);
            }
            _walkSpeed = Mathf.Max(0.2f, speed);
        }

        public void StopWalking()
        {
            _path.Clear();
        }

        /// <summary>Nesneyi sağ ele bağlar (yerel konum/açı el çapasına göre).</summary>
        public void AttachToRightHand(Transform prop, Vector3 localPos, Vector3 localEuler)
        {
            if (prop == null || _handR == null) return;
            prop.SetParent(_handR, false);
            prop.localPosition = localPos;
            prop.localEulerAngles = localEuler;
        }

        // ------------------------------------------------------------------
        // Animasyon
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_visual == null) return;
            float dt = Time.deltaTime;

            // Yürüme
            bool moving = false;
            if (_path.Count > 0)
            {
                Vector3 pos = transform.position;
                Vector3 target = _path[0];
                Vector3 to = target - pos;
                to.y = 0f;
                float dist = to.magnitude;
                float step = _walkSpeed * dt;
                if (dist <= step || dist < 0.02f)
                {
                    transform.position = new Vector3(target.x, pos.y, target.z);
                    _path.RemoveAt(0);
                }
                else
                {
                    Vector3 dir = to / dist;
                    transform.position = pos + dir * step;
                    _restYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    moving = true;
                }
                if (GroundSampler != null)
                {
                    // Halı kenarlarında birden zıplamasın: yüksekliği yumuşakça izle.
                    Vector3 p = transform.position;
                    p.y = Mathf.MoveTowards(p.y, GroundSampler(p), dt * 0.5f);
                    transform.position = p;
                }
            }
            _walkBlend = Mathf.MoveTowards(_walkBlend, moving ? 1f : 0f, dt * 5f);

            _phase += dt * (moving ? 7.5f * Mathf.Clamp(_walkSpeed / 1.3f, 0.7f, 1.6f) : 2.2f);
            _bow = Mathf.MoveTowards(_bow, _bowTarget, dt * 2.6f);
            _nod = Mathf.MoveTowards(_nod, 0f, dt * 2.2f);
            _raiseL = Mathf.MoveTowards(_raiseL, _raiseLTarget, dt * 2.5f);
            _raiseR = Mathf.MoveTowards(_raiseR, _raiseRTarget, dt * 2.5f);
            if (_talkTimer > 0f) _talkTimer -= dt;
            _talk = Mathf.MoveTowards(_talk, _talkTimer > 0f ? 1f : 0f, dt * 3f);

            // Gövde: yürürken hafif inip kalkma, selamda öne eğilme, duada yavaş secde benzeri eğilme
            float bob = Mathf.Abs(Mathf.Sin(_phase)) * 0.035f * _walkBlend;
            float prayTilt = _pray > 0f ? (0.5f - 0.5f * Mathf.Cos(Time.time * 0.55f + _phaseOffset)) * 22f * _pray : 0f;
            Quaternion bodyRot = Quaternion.Euler(_bow * 10f + prayTilt, 0f, Mathf.Sin(_phase) * 1.6f * _walkBlend);
            // Eğilme pivotu: ayakta ayak tabanı, diz çökende kalça (gövdenin alt ucu yerinde kalır, zemine girmez).
            Vector3 pivot = new Vector3(0f, _tiltPivotY, 0f);
            _visual.localPosition = new Vector3(0f, bob, 0f) + pivot - bodyRot * pivot;
            _visual.localRotation = bodyRot;

            if (_headPivot != null)
            {
                float idle = _pose == Pose.Standing ? Mathf.Sin(Time.time * 0.6f + _phaseOffset) * 2f : Mathf.Sin(Time.time * 0.4f + _phaseOffset) * 3f;
                float talkTilt = Mathf.Sin(Time.time * 5.5f + _phaseOffset) * 5f * _talk;
                float nodPitch = Mathf.Sin(_nod * Mathf.PI) * 18f;
                float sleepyRoll = _sleepy * (10f + Mathf.Sin(Time.time * 0.9f) * 4f);
                _headPivot.localRotation = Quaternion.Euler(_bow * 26f + nodPitch + _sleepy * 12f + talkTilt * 0.4f, 0f,
                    idle + talkTilt + sleepyRoll);
            }

            // Kollar: yürürken zıt sallanma; kaldırma öne-yukarı; selamda sağ el göğse
            float swing = Mathf.Sin(_phase) * 22f * _walkBlend;
            if (_armL != null)
            {
                _armL.localRotation = Quaternion.Euler(-swing - _raiseL * 155f, 0f, -4f - _raiseL * 8f);
            }
            if (_armR != null)
            {
                float bowHand = _bow * (1f - _raiseR);
                _armR.localRotation = Quaternion.Euler(swing - _raiseR * 155f - bowHand * 70f, 0f, 4f + _raiseR * 8f - bowHand * 35f);
            }

            // Yön
            float targetYaw = _restYaw;
            if (_look && !moving)
            {
                Vector3 d = _lookPoint - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f) targetYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, targetYaw, 0f),
                (moving ? 260f : 150f) * dt);
        }
    }
}
