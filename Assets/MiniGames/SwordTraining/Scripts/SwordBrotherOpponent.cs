using Game.Core;
using UnityEngine;

namespace MiniGames.SwordTraining
{
    /// <summary>
    /// Kılıç İdmanı (hikâye modu): kuklanın yerine geçen ağabey. Basit low-poly figür (PrinceRoomLala.CreateBrother
    /// görünümünün yerel kopyası) + sağ elinde tahta talim kılıcı. Kılıç kolu prosedürel: el konumu ve namlu yönü
    /// pozlar arasında yumuşakça kayar, kol omuzdan ele uzatılır.
    /// Pozlar: gard (bir yanını açık bırakır, açık yer parlar), karşılama (oyuncunun ıskaladığı darbeyi keser),
    /// sendeleme (isabet alınca geri yaylanır), hamle hazırlığı (telgraflı, kılıç geriye kalkar, namlu kızarır) ve vuruş.
    /// Yerel eksen: +Z oyuncuya bakar, +X ağabeyin sağı = oyuncunun SOL'u.
    /// </summary>
    public class SwordBrotherOpponent : MonoBehaviour
    {
        private Transform _body;
        private Transform _head;
        private Transform _arm;
        private Transform _sword;
        private Transform _marker;
        private Renderer _bladeRenderer;
        private Material _bladeMat;
        private Material _bladeHotMat;
        private Material _markerMat;

        private static readonly Vector3 Shoulder = new Vector3(0.29f, 1.36f, 0.04f);

        private Vector3 _hand = new Vector3(0.12f, 1.05f, 0.38f);
        private Vector3 _blade = new Vector3(-0.15f, 0.75f, 0.65f);
        private Vector3 _handTarget;
        private Vector3 _bladeTarget;
        private float _poseSpeed = 10f;

        // sendeleme yayı
        private Vector3 _staggerPos, _staggerVel;
        private Vector3 _staggerRot, _staggerRotVel;

        private bool _markerOn;
        private float _glowTarget = 0.35f;
        private float _glow;
        private Transform _lookTarget;
        private float _talkTimer;

        public Vector3 ChestWorld => transform.TransformPoint(new Vector3(0f, 1.35f, 0f));

        public static SwordBrotherOpponent Create(Transform parent, Vector3 position, Vector3 lookAt)
        {
            GameObject root = new GameObject("Agabey_Rakip");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            root.transform.localScale = Vector3.one * 1.03f; // ~1.78 m
            SwordBrotherOpponent b = root.AddComponent<SwordBrotherOpponent>();
            b.BuildVisual();
            b.FacePoint(lookAt);
            b.Guard();
            b._hand = b._handTarget;
            b._blade = b._bladeTarget;
            return b;
        }

        private void BuildVisual()
        {
            // Chapter I'in küçük ağabeyi, altı yıl sonra (Divan / Ahır / Şehzadenin Odası ile aynı): lacivert kaftan,
            // kırmızı börk, kuşakta hançer, kısa sakal.
            Material robe = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.22f, 0.45f), 0.08f);
            Material inner = TrainingVisualUtils.CreateMaterial(new Color(0.85f, 0.75f, 0.50f), 0.08f);
            Material sash = TrainingVisualUtils.CreateMaterial(new Color(0.72f, 0.60f, 0.34f), 0.3f, 0.2f);
            Material skin = TrainingVisualUtils.CreateMaterial(new Color(0.74f, 0.56f, 0.44f), 0.15f);
            Material beard = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.14f, 0.10f), 0.05f);
            Material bork = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.12f, 0.12f), 0.15f);
            Material shoe = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.10f, 0.07f), 0.2f);
            Material steel = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.56f, 0.6f), 0.6f, 0.7f);
            Material woodDark = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.19f, 0.10f), 0.2f);
            _bladeMat = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.46f, 0.28f), 0.3f);
            // Hamle telgrafı: namlu koyu kızıla döner, hafif kor gibi (okunur ama neon değil)
            _bladeHotMat = TrainingVisualUtils.CreateMaterial(new Color(0.70f, 0.32f, 0.20f), 0.3f, 0f, new Color(0.9f, 0.22f, 0.07f));
            // Açık yer: yumuşak, sıcak bir parıltı; parlaklığı zamanlamayla değişir (SetOpeningGlow)
            _markerMat = TrainingVisualUtils.CreateMaterial(new Color(0.95f, 0.74f, 0.42f), 0.3f, 0f, new Color(0.3f, 0.17f, 0.05f));

            GameObject bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            _body = bodyGo.transform;

            TrainingVisualUtils.CreatePart("RobeLow", PrimitiveType.Cylinder, _body, new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(0.62f, 0.45f, 0.5f), robe);
            TrainingVisualUtils.CreatePart("RobeHigh", PrimitiveType.Cylinder, _body, new Vector3(0f, 1.12f, 0f), Vector3.zero, new Vector3(0.5f, 0.3f, 0.38f), robe);
            TrainingVisualUtils.CreatePart("InnerFront", PrimitiveType.Cube, _body, new Vector3(0f, 0.78f, 0.2f), Vector3.zero, new Vector3(0.16f, 1.2f, 0.06f), inner);
            TrainingVisualUtils.CreatePart("Sash", PrimitiveType.Cylinder, _body, new Vector3(0f, 0.95f, 0f), Vector3.zero, new Vector3(0.52f, 0.06f, 0.42f), sash);
            TrainingVisualUtils.CreatePart("Shoulders", PrimitiveType.Sphere, _body, new Vector3(0f, 1.38f, 0f), Vector3.zero, new Vector3(0.58f, 0.22f, 0.38f), robe);
            // sol kol: yumruk kalçada
            TrainingVisualUtils.CreatePart("ArmL", PrimitiveType.Capsule, _body, new Vector3(-0.33f, 1.12f, 0.0f), new Vector3(0f, 0f, -22f), new Vector3(0.14f, 0.3f, 0.14f), robe);
            TrainingVisualUtils.CreatePart("HandL", PrimitiveType.Sphere, _body, new Vector3(-0.33f, 0.92f, 0.06f), Vector3.zero, new Vector3(0.08f, 0.09f, 0.08f), skin);
            for (int s = -1; s <= 1; s += 2)
            {
                TrainingVisualUtils.CreatePart("Shoe", PrimitiveType.Cube, _body, new Vector3(s * 0.14f, 0.03f, 0.16f + s * 0.06f), Vector3.zero, new Vector3(0.12f, 0.06f, 0.26f), shoe);
            }

            // kuşakta hançer
            TrainingVisualUtils.CreatePart("DaggerHilt", PrimitiveType.Cube, _body, new Vector3(-0.1f, 1.0f, 0.22f), new Vector3(0f, 0f, -25f), new Vector3(0.035f, 0.12f, 0.035f), sash);
            TrainingVisualUtils.CreatePart("DaggerSheath", PrimitiveType.Cube, _body, new Vector3(-0.13f, 0.88f, 0.22f), new Vector3(0f, 0f, -25f), new Vector3(0.045f, 0.16f, 0.03f), steel);

            // sağ (kılıç) kolu: omuzdan ele her karede uzatılır
            GameObject armGo = TrainingVisualUtils.CreatePart("ArmR", PrimitiveType.Capsule, _body, Shoulder, Vector3.zero, new Vector3(0.14f, 0.3f, 0.14f), robe);
            _arm = armGo.transform;

            GameObject swordGo = new GameObject("PracticeSword");
            swordGo.transform.SetParent(_body, false);
            _sword = swordGo.transform;
            TrainingVisualUtils.CreatePart("Fist", PrimitiveType.Sphere, _sword, Vector3.zero, Vector3.zero, new Vector3(0.09f, 0.09f, 0.1f), skin);
            TrainingVisualUtils.CreatePart("Grip", PrimitiveType.Cylinder, _sword, new Vector3(0f, 0f, 0.02f), new Vector3(90f, 0f, 0f), new Vector3(0.035f, 0.09f, 0.035f), woodDark);
            TrainingVisualUtils.CreatePart("Guard", PrimitiveType.Cube, _sword, new Vector3(0f, 0f, 0.13f), Vector3.zero, new Vector3(0.22f, 0.04f, 0.04f), woodDark);
            GameObject blade = TrainingVisualUtils.CreatePart("Blade", PrimitiveType.Cube, _sword, new Vector3(0f, 0f, 0.56f), Vector3.zero, new Vector3(0.055f, 0.018f, 0.82f), _bladeMat);
            _bladeRenderer = blade.GetComponent<Renderer>();

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(_body, false);
            headGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            _head = headGo.transform;
            TrainingVisualUtils.CreatePart("Face", PrimitiveType.Sphere, _head, Vector3.zero, Vector3.zero, new Vector3(0.22f, 0.26f, 0.23f), skin);
            TrainingVisualUtils.CreatePart("Mustache", PrimitiveType.Cube, _head, new Vector3(0f, -0.04f, 0.11f), Vector3.zero, new Vector3(0.12f, 0.022f, 0.03f), beard);
            TrainingVisualUtils.CreatePart("Brow", PrimitiveType.Cube, _head, new Vector3(0f, 0.05f, 0.105f), new Vector3(0f, 0f, 0f), new Vector3(0.14f, 0.018f, 0.025f), beard);
            TrainingVisualUtils.CreatePart("Beard", PrimitiveType.Sphere, _head, new Vector3(0f, -0.1f, 0.07f), new Vector3(10f, 0f, 0f), new Vector3(0.17f, 0.12f, 0.12f), beard);
            TrainingVisualUtils.CreatePart("Bork", PrimitiveType.Cylinder, _head, new Vector3(0f, 0.15f, -0.01f), new Vector3(-6f, 0f, 0f), new Vector3(0.24f, 0.09f, 0.24f), bork);
            TrainingVisualUtils.CreatePart("BorkBand", PrimitiveType.Cylinder, _head, new Vector3(0f, 0.075f, 0f), Vector3.zero, new Vector3(0.25f, 0.02f, 0.25f), sash);

            GameObject markerGo = TrainingVisualUtils.CreatePart("OpeningMarker", PrimitiveType.Sphere, _body, Vector3.zero, Vector3.zero, Vector3.one * 0.16f, _markerMat);
            _marker = markerGo.transform;
            _marker.gameObject.SetActive(false);

            // Kukla yerine geçtiği için basit bir gövde çarpıştırıcısı (ışın / ileride isabet testi için)
            CapsuleCollider col = gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.95f, 0f);
            col.height = 1.9f;
            col.radius = 0.32f;
        }

        public void FacePoint(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        public void SetLookTarget(Transform t) { _lookTarget = t; }

        /// <summary>Açık yerin parlaklığı (0..1): en parlak an, vurmanın en iyi anı.</summary>
        public void SetOpeningGlow(float glow01) { _glowTarget = Mathf.Clamp01(glow01); }
        public void Talk(float seconds) { _talkTimer = seconds; }

        private static float Side(SwordStrikeDirection dir)
        {
            return dir == SwordStrikeDirection.Left ? 1f : -1f; // oyuncunun SOL'u = ağabeyin sağı (+X)
        }

        private void SetPose(Vector3 hand, Vector3 blade, float speed)
        {
            _handTarget = hand;
            _bladeTarget = blade.normalized;
            _poseSpeed = speed;
        }

        // ------------------------------------------------------------------
        // Pozlar
        // ------------------------------------------------------------------
        public void Guard()
        {
            SetHot(false);
            HideOpening();
            SetPose(new Vector3(0.12f, 1.05f, 0.38f), new Vector3(-0.15f, 0.75f, 0.65f), 9f);
        }

        /// <summary>Darbe sırası: bir yanını açık bırakır (kılıcı öbür yana alır), açık yer parlar.</summary>
        public void OpenGuard(SwordStrikeDirection dir)
        {
            SetHot(false);
            if (dir == SwordStrikeDirection.Overhead)
            {
                SetPose(new Vector3(0.16f, 0.86f, 0.36f), new Vector3(-0.1f, 0.25f, 1f), 9f);
                ShowOpening(new Vector3(0f, 1.9f, 0.06f));
            }
            else
            {
                float s = Side(dir);
                SetPose(new Vector3(-s * 0.2f + 0.05f, 1.12f, 0.34f), new Vector3(-s * 0.35f, 0.9f, 0.25f), 9f);
                ShowOpening(new Vector3(s * 0.27f, 1.28f, 0.2f));
            }
        }

        public void HideOpening()
        {
            _markerOn = false;
            if (_marker != null) _marker.gameObject.SetActive(false);
        }

        private void ShowOpening(Vector3 local)
        {
            _markerOn = true;
            _glow = 0f;
            _marker.localPosition = local;
            _marker.gameObject.SetActive(true);
        }

        /// <summary>Oyuncunun ıskaladığı / kaçırdığı darbeyi keser.</summary>
        public void Block(SwordStrikeDirection dir)
        {
            HideOpening();
            if (dir == SwordStrikeDirection.Overhead)
            {
                SetPose(new Vector3(0.32f, 1.74f, 0.38f), new Vector3(-1f, 0.12f, 0.05f), 24f);
            }
            else
            {
                float s = Side(dir);
                SetPose(new Vector3(s * 0.3f, 1.15f, 0.5f), new Vector3(s * 0.05f, 1f, 0.12f), 24f);
            }
            AddStagger(new Vector3(0f, 0f, -0.05f), new Vector3(-3f, 0f, 0f));
        }

        /// <summary>İsabet aldı: darbenin yönüne göre geri sendeler.</summary>
        public void Stagger(SwordStrikeDirection dir, float strength)
        {
            HideOpening();
            float s = dir == SwordStrikeDirection.Overhead ? 0f : Side(dir);
            AddStagger(new Vector3(-s * 0.06f, 0f, -0.22f) * strength, new Vector3(-12f, s * 10f, -s * 8f) * strength);
            SetPose(new Vector3(0.25f, 0.95f, 0.25f), new Vector3(0.3f, 0.5f, 0.6f), 14f);
        }

        /// <summary>Hamle hazırlığı (telgraf): kılıç o yana, geriye kalkar; namlu kızarır.</summary>
        public void WindUp(SwordStrikeDirection dir)
        {
            HideOpening();
            SetHot(true);
            if (dir == SwordStrikeDirection.Overhead)
            {
                SetPose(new Vector3(0.12f, 2.0f, -0.05f), new Vector3(0f, 0.35f, -1f), 7f);
            }
            else
            {
                float s = Side(dir);
                SetPose(new Vector3(s * 0.45f, 1.62f, -0.12f), new Vector3(s * 0.5f, 0.55f, -0.65f), 7f);
            }
        }

        public void Strike(SwordStrikeDirection dir)
        {
            if (dir == SwordStrikeDirection.Overhead)
            {
                SetPose(new Vector3(0.08f, 1.28f, 0.75f), new Vector3(0f, -0.35f, 1f), 30f);
            }
            else
            {
                float s = Side(dir);
                SetPose(new Vector3(-s * 0.15f, 1.2f, 0.72f), new Vector3(-s * 0.9f, 0.05f, 0.42f), 30f);
            }
            AddStagger(new Vector3(0f, 0f, 0.12f), new Vector3(6f, 0f, 0f));
        }

        /// <summary>Hamlesi karşılandı: kılıcı geri seker.</summary>
        public void Parried()
        {
            SetHot(false);
            AddStagger(new Vector3(0f, 0f, -0.12f), new Vector3(-6f, 0f, 0f));
            SetPose(new Vector3(0.3f, 1.3f, 0.3f), new Vector3(0.6f, 0.8f, 0.1f), 18f);
        }

        /// <summary>Tur sonu: kılıcı indirir.</summary>
        public void Rest()
        {
            SetHot(false);
            HideOpening();
            SetPose(new Vector3(0.32f, 0.8f, 0.14f), new Vector3(0.1f, -1f, 0.15f), 6f);
        }

        private void SetHot(bool hot)
        {
            if (_bladeRenderer != null) _bladeRenderer.sharedMaterial = hot ? _bladeHotMat : _bladeMat;
        }

        private void AddStagger(Vector3 pos, Vector3 rot)
        {
            _staggerVel += pos * 9f;
            _staggerRotVel += rot * 9f;
        }

        // ------------------------------------------------------------------
        private void Update()
        {
            float k = 1f - Mathf.Exp(-_poseSpeed * Time.deltaTime);
            _hand = Vector3.Lerp(_hand, _handTarget, k);
            _blade = Vector3.Slerp(_blade, _bladeTarget, k);

            // yay: konum ve eğim
            _staggerVel += (-_staggerPos * 70f - _staggerVel * 9f) * Time.deltaTime;
            _staggerPos += _staggerVel * Time.deltaTime;
            _staggerRotVel += (-_staggerRot * 70f - _staggerRotVel * 9f) * Time.deltaTime;
            _staggerRot += _staggerRotVel * Time.deltaTime;

            float breathe = Mathf.Sin(Time.time * 1.7f) * 0.008f;
            float sway = Mathf.Sin(Time.time * 0.9f) * 0.012f;
            _body.localPosition = _staggerPos + new Vector3(sway, breathe, 0f);
            _body.localRotation = Quaternion.Euler(_staggerRot);

            // kılıç ve kol
            _sword.localPosition = _hand;
            Vector3 hint = Mathf.Abs(Vector3.Dot(_blade.normalized, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
            _sword.localRotation = Quaternion.LookRotation(_blade.normalized, hint);
            Vector3 d = _hand - Shoulder;
            float len = Mathf.Max(0.1f, d.magnitude);
            _arm.localPosition = Shoulder + d * 0.5f;
            _arm.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
            _arm.localScale = new Vector3(0.14f, len * 0.5f + 0.05f, 0.14f);

            if (_markerOn && _marker != null)
            {
                _glow = Mathf.MoveTowards(_glow, _glowTarget, Time.deltaTime * 5f);
                float g = _glow * (0.94f + 0.06f * Mathf.Sin(Time.time * 5f));
                _marker.localScale = new Vector3(0.1f + 0.05f * g, 0.1f + 0.05f * g, 0.05f + 0.02f * g);
                if (_markerMat != null && _markerMat.HasProperty("_EmissionColor"))
                {
                    _markerMat.SetColor("_EmissionColor", new Color(1f, 0.58f, 0.2f) * (0.12f + 1.0f * g));
                }
            }
        }

        private void LateUpdate()
        {
            if (_head == null) return;
            float pitch = 0f;
            float yaw = 0f;
            if (_lookTarget != null)
            {
                Vector3 dir = _lookTarget.position - _head.position;
                Quaternion local = Quaternion.Inverse(_body.rotation) * Quaternion.LookRotation(dir.normalized, Vector3.up);
                Vector3 e = local.eulerAngles;
                yaw = Mathf.Clamp(Mathf.DeltaAngle(0f, e.y), -60f, 60f);
                pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -20f, 25f);
            }
            if (_talkTimer > 0f)
            {
                _talkTimer -= Time.deltaTime;
                pitch += Mathf.Sin(Time.time * 11f) * 2f;
            }
            _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(pitch, yaw, 0f), Time.deltaTime * 8f);
        }
    }
}
