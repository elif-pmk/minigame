using Game.Core;
using UnityEngine;

namespace MiniGames.SageTea
{
    /// <summary>
    /// Sedirde yarı uzanmış anne: diğer NPC'lerle aynı low-poly stil (kapsül gövde, küre baş), yemeni + hotoz.
    /// Kollar iki parçalı (üst kol + ön kol, basit iki kemik IK) olduğundan el şakağa, öne ya da ağza doğal gider.
    /// Pozlar: başı ağrıyor (eli şakakta, gözleri kapalı, geriye yaslanmış) → uzanıp fincanı alır → içer →
    /// fincan kucağında, rahatlamış. Başını yavaşça oyuncuya çevirir.
    /// </summary>
    public class SageTeaMotherFigure : MonoBehaviour
    {
        public enum Pose
        {
            Aching,
            Reaching,
            Drinking,
            HoldingCup,
            Resting
        }

        private const float UpperArm = 0.23f;
        private const float ForeArm = 0.22f;
        private const float ArmWidth = 0.085f;

        private Transform _torso;
        private Transform _headPivot;
        private Transform _eyeL, _eyeR;
        private Transform _upperR, _foreR, _handR;
        private Transform _upperL, _foreL, _handL;
        private Transform _cupSocket;

        private readonly Vector3 _shoulderR = new Vector3(0.155f, 0.50f, 0f);
        private readonly Vector3 _shoulderL = new Vector3(-0.155f, 0.50f, 0f);

        private Pose _pose = Pose.Aching;
        private Vector3 _handRLocal;
        private Vector3 _handLLocal;
        private float _recline = 24f;
        private float _eyeOpen;
        private float _headTilt;
        private float _blinkTimer = 3f;
        private float _blink;
        private float _nodTimer;
        private float _seed;

        private bool _hasLook;
        private Vector3 _lookPoint;
        private Quaternion _headRot = Quaternion.identity;

        public Transform CupSocket => _cupSocket;
        public Pose CurrentPose => _pose;

        public Vector3 HeadWorldPosition =>
            _headPivot != null ? _headPivot.TransformPoint(new Vector3(0f, 0.12f, 0.02f)) : transform.position + Vector3.up * 0.8f;

        public static SageTeaMotherFigure Create(Transform parent, Vector3 seatPosition, Vector3 facePoint)
        {
            GameObject go = new GameObject("Annen");
            go.transform.SetParent(parent, true);
            go.transform.position = seatPosition;
            Vector3 d = facePoint - seatPosition;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) go.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);

            SageTeaMotherFigure m = go.AddComponent<SageTeaMotherFigure>();
            m.Build();
            return m;
        }

        private void Build()
        {
            _seed = Random.value * 10f;

            Material dress = TrainingVisualUtils.CreateMaterial(new Color(0.52f, 0.22f, 0.31f), 0.12f);
            Material dressDark = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.14f, 0.21f), 0.10f);
            Material vest = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.30f, 0.38f), 0.15f);
            Material sash = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.60f, 0.26f), 0.45f, 0.25f);
            Material skin = TrainingVisualUtils.CreateMaterial(new Color(0.84f, 0.66f, 0.54f), 0.25f);
            Material scarf = TrainingVisualUtils.CreateMaterial(new Color(0.93f, 0.89f, 0.80f), 0.10f);
            Material hotoz = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.16f, 0.15f), 0.25f);
            Material eye = TrainingVisualUtils.CreateMaterial(new Color(0.07f, 0.05f, 0.05f), 0.6f);

            Transform root = transform;

            // Sedirin üstünde öne uzanan bacaklar (entari eteği altında) ve ayaklar
            TrainingVisualUtils.CreatePart("Skirt", PrimitiveType.Capsule, root,
                new Vector3(0f, 0.10f, 0.26f), new Vector3(90f, 0f, 0f), new Vector3(0.40f, 0.32f, 0.20f), dressDark);
            TrainingVisualUtils.CreatePart("Foot_L", PrimitiveType.Sphere, root,
                new Vector3(-0.08f, 0.07f, 0.58f), Vector3.zero, new Vector3(0.08f, 0.08f, 0.12f), skin);
            TrainingVisualUtils.CreatePart("Foot_R", PrimitiveType.Sphere, root,
                new Vector3(0.08f, 0.07f, 0.58f), Vector3.zero, new Vector3(0.08f, 0.08f, 0.12f), skin);

            // Gövde: kalçadan geriye yaslanan pivot
            GameObject torsoGo = new GameObject("Torso");
            torsoGo.transform.SetParent(root, false);
            torsoGo.transform.localPosition = new Vector3(0f, 0.10f, -0.08f);
            _torso = torsoGo.transform;

            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Capsule, _torso,
                new Vector3(0f, 0.29f, 0f), Vector3.zero, new Vector3(0.36f, 0.30f, 0.26f), dress);
            TrainingVisualUtils.CreatePart("Vest", PrimitiveType.Capsule, _torso,
                new Vector3(0f, 0.36f, -0.005f), Vector3.zero, new Vector3(0.375f, 0.19f, 0.265f), vest);
            TrainingVisualUtils.CreatePart("Sash", PrimitiveType.Cylinder, _torso,
                new Vector3(0f, 0.18f, 0f), Vector3.zero, new Vector3(0.37f, 0.03f, 0.27f), sash);

            // Baş
            GameObject headGo = new GameObject("HeadPivot");
            headGo.transform.SetParent(_torso, false);
            headGo.transform.localPosition = new Vector3(0f, 0.60f, 0f);
            _headPivot = headGo.transform;

            TrainingVisualUtils.CreatePart("Neck", PrimitiveType.Cylinder, _headPivot,
                new Vector3(0f, 0.01f, 0f), Vector3.zero, new Vector3(0.09f, 0.05f, 0.09f), skin);
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, 0.12f, 0.01f), Vector3.zero, new Vector3(0.19f, 0.21f, 0.19f), skin);
            TrainingVisualUtils.CreatePart("Nose", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, 0.115f, 0.105f), Vector3.zero, new Vector3(0.03f, 0.04f, 0.03f), skin);
            _eyeL = TrainingVisualUtils.CreatePart("Eye_L", PrimitiveType.Sphere, _headPivot,
                new Vector3(-0.04f, 0.14f, 0.092f), Vector3.zero, new Vector3(0.024f, 0.02f, 0.016f), eye).transform;
            _eyeR = TrainingVisualUtils.CreatePart("Eye_R", PrimitiveType.Sphere, _headPivot,
                new Vector3(0.04f, 0.14f, 0.092f), Vector3.zero, new Vector3(0.024f, 0.02f, 0.016f), eye).transform;
            // Yemeni (başörtüsü): başın arkasını ve yanlarını sarar, yüz açıkta
            TrainingVisualUtils.CreatePart("Scarf", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, 0.135f, -0.03f), Vector3.zero, new Vector3(0.23f, 0.245f, 0.22f), scarf);
            TrainingVisualUtils.CreatePart("ScarfTail", PrimitiveType.Cube, _headPivot,
                new Vector3(0f, -0.02f, -0.10f), new Vector3(-12f, 0f, 0f), new Vector3(0.20f, 0.26f, 0.03f), scarf);
            TrainingVisualUtils.CreatePart("Hotoz", PrimitiveType.Cylinder, _headPivot,
                new Vector3(0f, 0.255f, -0.015f), Vector3.zero, new Vector3(0.16f, 0.035f, 0.16f), hotoz);
            TrainingVisualUtils.CreatePart("HotozPin", PrimitiveType.Sphere, _headPivot,
                new Vector3(0.05f, 0.25f, 0.06f), Vector3.zero, Vector3.one * 0.03f, sash);

            // Kollar (iki parça + el)
            _upperR = Limb("UpperArm_R", dress);
            _foreR = Limb("ForeArm_R", dress);
            _handR = TrainingVisualUtils.CreatePart("Hand_R", PrimitiveType.Sphere, _torso,
                Vector3.zero, Vector3.zero, new Vector3(0.07f, 0.06f, 0.08f), skin).transform;
            _upperL = Limb("UpperArm_L", dress);
            _foreL = Limb("ForeArm_L", dress);
            _handL = TrainingVisualUtils.CreatePart("Hand_L", PrimitiveType.Sphere, _torso,
                Vector3.zero, Vector3.zero, new Vector3(0.07f, 0.06f, 0.08f), skin).transform;

            // Fincan yuvası: elin ölçeğini almasın diye gövdenin çocuğu; konumu her karede ele göre güncellenir.
            GameObject socket = new GameObject("CupSocket");
            socket.transform.SetParent(_torso, false);
            _cupSocket = socket.transform;

            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            ApplyPoseImmediate(Pose.Aching);
        }

        private Transform Limb(string name, Material mat)
        {
            return TrainingVisualUtils.CreatePart(name, PrimitiveType.Capsule, _torso,
                Vector3.zero, Vector3.zero, new Vector3(ArmWidth, 0.1f, ArmWidth), mat).transform;
        }

        // ------------------------------------------------------------------
        // Dış arayüz
        // ------------------------------------------------------------------

        public void SetPose(Pose pose)
        {
            _pose = pose;
        }

        public void ApplyPoseImmediate(Pose pose)
        {
            _pose = pose;
            _recline = TargetRecline();
            _handRLocal = TargetHandR(0f);
            _handLLocal = TargetHandL();
            _torso.localRotation = Quaternion.Euler(-_recline, 0f, 0f);
            SolveArms();
        }

        /// <summary>null olmayan noktaya başını (sınırlı açıyla) çevirir.</summary>
        public void LookAt(Vector3? worldPoint)
        {
            _hasLook = worldPoint.HasValue;
            if (_hasLook) _lookPoint = worldPoint.Value;
        }

        public void Nod()
        {
            _nodTimer = 0.9f;
        }

        // ------------------------------------------------------------------
        // Poz hedefleri
        // ------------------------------------------------------------------

        private float TargetRecline()
        {
            switch (_pose)
            {
                case Pose.Aching: return 24f;
                case Pose.Reaching: return 8f;
                case Pose.Drinking: return 6f;
                case Pose.HoldingCup: return 12f;
                default: return 16f;
            }
        }

        /// <summary>Kök (figür) uzayındaki noktayı gövde uzayına çevirir: kucak gibi gövdeyle eğilmeyen hedefler için.</summary>
        private Vector3 RootToTorso(Vector3 rootLocal)
        {
            return _torso.InverseTransformPoint(transform.TransformPoint(rootLocal));
        }

        private Vector3 TargetHandR(float time)
        {
            switch (_pose)
            {
                case Pose.Aching:
                    // Şakağı ovuşturur
                    return new Vector3(0.105f, 0.72f + Mathf.Sin(time * 2.3f) * 0.012f, 0.065f + Mathf.Sin(time * 4.6f) * 0.008f);
                case Pose.Reaching:
                    return RootToTorso(new Vector3(0.12f, 0.42f, 0.36f));
                case Pose.Drinking:
                    return new Vector3(0.035f, 0.63f, 0.17f);
                case Pose.HoldingCup:
                    return RootToTorso(new Vector3(0.06f, 0.26f, 0.22f));
                default:
                    return RootToTorso(new Vector3(0.09f, 0.16f, 0.20f));
            }
        }

        private Vector3 TargetHandL()
        {
            switch (_pose)
            {
                case Pose.Drinking:
                case Pose.HoldingCup:
                    // Fincanın altını destekler
                    return RootToTorso(new Vector3(-0.03f, 0.24f, 0.22f));
                default:
                    return RootToTorso(new Vector3(-0.10f, 0.15f, 0.20f));
            }
        }

        // ------------------------------------------------------------------
        // Güncelleme
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_torso == null) return;
            float dt = Time.deltaTime;
            float time = Time.time + _seed;

            // Yaslanma + nefes
            _recline = Mathf.Lerp(_recline, TargetRecline(), dt * 2.2f);
            float breath = Mathf.Sin(time * 1.4f) * 1.2f;
            _torso.localRotation = Quaternion.Euler(-_recline + breath, 0f, 0f);

            // Eller
            float handSpeed = _pose == Pose.Drinking ? 3.2f : 4.0f;
            _handRLocal = Vector3.Lerp(_handRLocal, TargetHandR(time), dt * handSpeed);
            _handLLocal = Vector3.Lerp(_handLLocal, TargetHandL(), dt * 3.2f);
            SolveArms();

            // Gözler: ağrıda kapalı, sonra açık (ara sıra kırpar)
            float eyeTarget = _pose == Pose.Aching ? 0.15f : 1f;
            _eyeOpen = Mathf.MoveTowards(_eyeOpen, eyeTarget, dt * 1.5f);
            _blinkTimer -= dt;
            if (_blinkTimer <= 0f)
            {
                _blinkTimer = Random.Range(2.5f, 5.5f);
                _blink = 1f;
            }
            _blink = Mathf.MoveTowards(_blink, 0f, dt * 7f);
            float open = _eyeOpen * (1f - _blink);
            Vector3 eyeScale = new Vector3(0.024f, Mathf.Lerp(0.004f, 0.02f, open), 0.016f);
            if (_eyeL != null) _eyeL.localScale = eyeScale;
            if (_eyeR != null) _eyeR.localScale = eyeScale;

            // Baş: ağrıda yana eğik; oyuncuya döner; konuşurken başını sallar
            float tiltTarget = _pose == Pose.Aching ? 9f : 0f;
            _headTilt = Mathf.Lerp(_headTilt, tiltTarget, dt * 2f);
            float yaw = 0f, pitch = 0f;
            if (_hasLook && _headPivot != null)
            {
                Vector3 local = _torso.InverseTransformDirection(_lookPoint - _headPivot.position);
                float flat = new Vector2(local.x, local.z).magnitude;
                yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -55f, 55f);
                pitch = Mathf.Clamp(-Mathf.Atan2(local.y, Mathf.Max(0.05f, flat)) * Mathf.Rad2Deg, -25f, 25f);
            }
            if (_pose == Pose.Drinking)
            {
                yaw = 0f;
                pitch = -14f;
            }
            if (_nodTimer > 0f)
            {
                _nodTimer -= dt;
                pitch += Mathf.Sin((1f - _nodTimer / 0.9f) * Mathf.PI * 2f) * 8f;
            }
            Quaternion target = Quaternion.Euler(pitch, yaw, -_headTilt);
            _headRot = Quaternion.Slerp(_headRot, target, dt * 3f);
            if (_headPivot != null) _headPivot.localRotation = _headRot;
        }

        private void SolveArms()
        {
            SolveArm(_shoulderR, _handRLocal, new Vector3(0.6f, -0.8f, -0.2f), _upperR, _foreR, _handR);
            SolveArm(_shoulderL, _handLLocal, new Vector3(-0.6f, -0.8f, -0.2f), _upperL, _foreL, _handL);

            if (_cupSocket != null && _handR != null)
            {
                // Fincan avucun üstünde, dünyada dik durur; içerken ağza doğru eğilir.
                _cupSocket.localPosition = _handR.localPosition + new Vector3(-0.01f, 0.045f, 0.015f);
                float tilt = _pose == Pose.Drinking ? -38f : 0f;
                Quaternion upright = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                _cupSocket.rotation = Quaternion.Slerp(_cupSocket.rotation, upright * Quaternion.Euler(tilt, 0f, 0f),
                    Application.isPlaying ? Mathf.Clamp01(Time.deltaTime * 4f) : 1f);
            }
        }

        /// <summary>Gövde uzayında basit iki kemik çözümü: dirsek, bendHint yönüne doğru kırılır.</summary>
        private static void SolveArm(Vector3 shoulder, Vector3 hand, Vector3 bendHint,
            Transform upper, Transform fore, Transform handT)
        {
            if (upper == null || fore == null || handT == null) return;
            Vector3 toHand = hand - shoulder;
            float maxReach = UpperArm + ForeArm - 0.005f;
            float d = toHand.magnitude;
            if (d < 0.0001f)
            {
                toHand = Vector3.down * 0.1f;
                d = 0.1f;
            }
            if (d > maxReach)
            {
                toHand = toHand / d * maxReach;
                d = maxReach;
                hand = shoulder + toHand;
            }
            Vector3 dir = toHand / d;

            // Dirsek: omuzdan a kadar ilerle, dik yönde h kadar kırıl (kosinüs teoremi)
            float a = (UpperArm * UpperArm - ForeArm * ForeArm + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, UpperArm * UpperArm - a * a));
            Vector3 perp = bendHint - Vector3.Dot(bendHint, dir) * dir;
            if (perp.sqrMagnitude < 0.0001f) perp = Vector3.Cross(dir, Vector3.right);
            perp.Normalize();
            Vector3 elbow = shoulder + dir * a + perp * h;

            PlaceSegment(upper, shoulder, elbow);
            PlaceSegment(fore, elbow, hand);
            handT.localPosition = hand;
            handT.localRotation = Quaternion.LookRotation((hand - elbow).normalized, Vector3.up);
        }

        private static void PlaceSegment(Transform seg, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            seg.localPosition = (a + b) * 0.5f;
            seg.localRotation = len > 0.0001f ? Quaternion.FromToRotation(Vector3.up, d / len) : Quaternion.identity;
            // Kapsül 2 birim boyunda: y ölçeği = uzunluğun yarısı (uçlar yuvarlak, eklemde üst üste biner)
            seg.localScale = new Vector3(ArmWidth, Mathf.Max(ArmWidth * 0.5f, len * 0.5f + ArmWidth * 0.25f), ArmWidth);
        }
    }
}
