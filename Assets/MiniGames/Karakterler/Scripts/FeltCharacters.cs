using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.Karakterler
{
    /// <summary>Hazır keçe karakter rig'leri (Resources/KeceKarakterler/&lt;ad&gt;_Rig.prefab).</summary>
    public enum FeltCharacterId
    {
        Baba,       // bey baba (taçlı)
        Anne,       // anne (taçlı, elbiseli)
        Lala,       // Lala — OTURAN rig (belden yukarısı)
        Abi1,       // büyük abi (kahverengi saç)
        Abi2,       // küçük abi (siyah topuzlu saç)
        Abi1Zirh,   // büyük abi, zırhlı
        Abi2Zirh,   // küçük abi, zırhlı
        Buyuk,      // önemsiz herhangi bir yetişkin (çiftçi, saray görevlisi, cariye...)
        Cocuk,      // oyun oynayan küçük çocuklar, kardeşler
        Genc,       // önemsiz herhangi bir genç erkek (muhafız, iç oğlanı...)
        Ofis,       // modern ofis çalışanı (final)
        Base,       // boş kalıp
        At1,        // at: açık kahve (yandan görünüş, dört ayaklı rig)
        At2,        // at: kahve
        At3,        // at: beyaz-kır
        At4,        // at: koyu (yağız)
        Tay1,       // tay: açık kahve
        Tay2,       // tay: kahve
        Tay3,       // tay: beyaz
        Tay4,       // tay: koyu
        Cariye,     // kadınlar için genel (cariye, kalfa, dadı, hatunlar, çarşı kadını)
        LalaAyakta, // Lala, ayakta tam boy (oturan Lala için: Lala)
        KirEgerli,  // eğerli Kır at (ordugâh)
        Kopek,      // köpek (yandan; kuyruk sallar)
        Keci,       // keçi (yandan, tek parça)
        Koyun,      // koyun (yandan, tek parça)
        Kus         // kuş / kumru (yandan, tek parça)
    }

    /// <summary>
    /// 2D keçe rig'lerini 3D sahnelerdeki yer tutucu figürlere takar.
    ///
    /// Kullanım (figürü oluşturduktan hemen sonra):
    /// <code>
    /// var view = FeltCharacters.Attach(figure.transform, FeltCharacterId.Baba, 1.86f);
    /// </code>
    /// Rig yer tutucunun ÇOCUĞU olur: yer tutucu yürüdükçe/dönüp durdukça rig onu izler, kendisi her kareye
    /// kameraya döner (billboard), yer tutucu hareket ederken yürüme animasyonu kendiliğinden oynar.
    /// Varsayılan olarak yer tutucunun 3D görselleri (Renderer'ları) gizlenir; mantığı, yolu, collider'ları aynen çalışır.
    /// </summary>
    public static class FeltCharacters
    {
        public const string ResourceFolder = "KeceKarakterler";

        private static readonly Dictionary<FeltCharacterId, GameObject> Cache = new Dictionary<FeltCharacterId, GameObject>();
        private static readonly Dictionary<FeltCharacterId, Vector2> Extents = new Dictionary<FeltCharacterId, Vector2>();

        public static string PrefabName(FeltCharacterId id)
        {
            switch (id)
            {
                case FeltCharacterId.Baba: return "baba_Rig";
                case FeltCharacterId.Anne: return "anne_Rig";
                case FeltCharacterId.Lala: return "lala_Rig";
                case FeltCharacterId.Abi1: return "abi1_Rig";
                case FeltCharacterId.Abi2: return "abi2_Rig";
                case FeltCharacterId.Abi1Zirh: return "abi1-zirh_Rig";
                case FeltCharacterId.Abi2Zirh: return "abi2-zirh_Rig";
                case FeltCharacterId.Buyuk: return "buyuk_Rig";
                case FeltCharacterId.Cocuk: return "cocuk_Rig";
                case FeltCharacterId.Genc: return "genc_Rig";
                case FeltCharacterId.Ofis: return "ofis_Rig";
                case FeltCharacterId.At1: return "at1_Rig";
                case FeltCharacterId.At2: return "at2_Rig";
                case FeltCharacterId.At3: return "at3_Rig";
                case FeltCharacterId.At4: return "at4_Rig";
                case FeltCharacterId.Tay1: return "tay1_Rig";
                case FeltCharacterId.Tay2: return "tay2_Rig";
                case FeltCharacterId.Tay3: return "tay3_Rig";
                case FeltCharacterId.Tay4: return "tay4_Rig";
                case FeltCharacterId.Cariye: return "cariye_Rig";
                case FeltCharacterId.LalaAyakta: return "lala-ayakta_Rig";
                case FeltCharacterId.KirEgerli: return "kir-egerli_Rig";
                case FeltCharacterId.Kopek: return "kopek_Rig";
                case FeltCharacterId.Keci: return "keci_Rig";
                case FeltCharacterId.Koyun: return "koyun_Rig";
                case FeltCharacterId.Kus: return "kus_Rig";
                default: return "base_Rig";
            }
        }

        /// <summary>Rig oturan bir karakter mi (Lala: belden yukarısı, kök noktası oturduğu yer).</summary>
        public static bool IsSeatedRig(FeltCharacterId id)
        {
            return id == FeltCharacterId.Lala;
        }

        /// <summary>At / tay gibi yandan çizilmiş dört ayaklı rig mi.</summary>
        public static bool IsQuadruped(FeltCharacterId id)
        {
            switch (id)
            {
                case FeltCharacterId.At1: case FeltCharacterId.At2: case FeltCharacterId.At3: case FeltCharacterId.At4:
                case FeltCharacterId.Tay1: case FeltCharacterId.Tay2: case FeltCharacterId.Tay3: case FeltCharacterId.Tay4:
                case FeltCharacterId.KirEgerli: case FeltCharacterId.Kopek: case FeltCharacterId.Keci:
                case FeltCharacterId.Koyun: case FeltCharacterId.Kus:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Yandan çizilmiş bir hayvanı (at/tay) kameraya DÖNMEDEN, yanını izleyiciye gösterecek şekilde takar.
        /// Hayvan host'un çocuğu olur; host dönerse / eğilirse (ör. StableAnimal'ın bakış ve nefes hareketi) onu izler.
        /// </summary>
        /// <param name="host">Yer tutucu hayvanın kökü (ayak hizası).</param>
        /// <param name="headTop">Kulak ucunun zeminden yüksekliği (m).</param>
        /// <param name="viewerDir">Hayvanın yanının bakacağı yön (izleyicinin, ör. koridorun olduğu taraf), dünya.</param>
        /// <param name="headAlong">Başın göstereceği yön (viewerDir'e dik bileşeni kullanılır), dünya.</param>
        /// <param name="diagonal">Başın izleyiciye doğru ne kadar döneceği (derece). 0 = tam yandan, 25-35 = çapraz.</param>
        /// <param name="forwardOffset">Hayvanın merkezinin host'tan viewerDir yönünde kaydırılması (m).</param>
        /// <param name="alongOffset">Hayvanın merkezinin headAlong yönünde kaydırılması (m).</param>
        public static FeltCharacterView AttachSideways(Transform host, FeltCharacterId id, float headTop, Vector3 viewerDir,
            Vector3 headAlong, float diagonal = 25f, float forwardOffset = 0f, float alongOffset = 0f, bool hideHostRenderers = true)
        {
            FeltCharacterView view = Attach(host, id, headTop, 0f, hideHostRenderers);
            if (view == null) return null;
            view.billboard = false;

            Vector3 f = viewerDir; f.y = 0f;
            f = f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
            Vector3 s = headAlong - Vector3.Dot(headAlong, f) * f; s.y = 0f;
            if (s.sqrMagnitude < 1e-6f) s = Vector3.Cross(Vector3.up, f);
            s.Normalize();

            float a = diagonal * Mathf.Deg2Rad;
            Vector3 headDir = (s * Mathf.Cos(a) + f * Mathf.Sin(a)).normalized;
            // Rig'in ön yüzü (-Z) izleyiciye baksın: +Z izleyiciden uzağa. Düzlem headDir boyunca uzanır.
            Vector3 away = Vector3.Cross(headDir, Vector3.up);
            if (Vector3.Dot(away, f) > 0f) away = -away;
            Transform t = view.transform;
            t.rotation = Quaternion.LookRotation(away, Vector3.up);
            // Rig'de baş -X tarafında. Bu dönüşte -X başın gideceği yönde değilse yatay aynala.
            if (Vector3.Dot(-t.right, headDir) < 0f)
            {
                Vector3 sc = t.localScale; sc.x = -sc.x; t.localScale = sc;
            }
            t.position += f * forwardOffset + s * alongOffset;
            return view;
        }

        /// <summary>
        /// Serbest dolaşan, her yönden görülebilen hayvanlar için (köpek, keçi, kuş): kameraya döner (billboard) ama başı
        /// host'un gittiği/baktığı yöne çevrilir. Bölmede duran atlar için AttachSideways daha doğal.
        /// </summary>
        public static FeltCharacterView AttachAnimal(Transform host, FeltCharacterId id, float headTop, bool hideHostRenderers = true)
        {
            FeltCharacterView view = Attach(host, id, headTop, 0f, hideHostRenderers);
            if (view != null) view.headFollowsHost = true;
            return view;
        }

        public static GameObject LoadPrefab(FeltCharacterId id)
        {
            GameObject p;
            if (Cache.TryGetValue(id, out p) && p != null) return p;
            p = Resources.Load<GameObject>(ResourceFolder + "/" + PrefabName(id));
            if (p == null) Debug.LogError("[Karakterler] Rig prefab'ı bulunamadı: Resources/" + ResourceFolder + "/" + PrefabName(id));
            Cache[id] = p;
            return p;
        }

        /// <summary>
        /// Yer tutucuya rig takar.
        /// </summary>
        /// <param name="host">3D yer tutucu figürün kökü (ayak hizası, figürle birlikte hareket eden Transform).</param>
        /// <param name="id">Takılacak karakter.</param>
        /// <param name="headTop">Başın en üstünün host'un ayak noktasından yüksekliği (m). Yer tutucunun boyunu ver.</param>
        /// <param name="bottom">Görselin alt ucunun yüksekliği (m). Ayakta karakter: 0. Oturan yer tutucu için minder/oturak
        /// yüksekliği. Lala (oturan rig) ayakta duran bir yer tutucuya takılırsa bırakılan değer (0) yerine otomatik bel hizası kullanılır.</param>
        /// <param name="hideHostRenderers">Yer tutucunun 3D görsellerini gizle.</param>
        /// <param name="keepVisible">Gizlenmeyecek parçalar (ör. elde tutulan fincan, fener). Bunların altındaki Renderer'lar açık kalır.</param>
        public static FeltCharacterView Attach(Transform host, FeltCharacterId id, float headTop, float bottom = 0f,
            bool hideHostRenderers = true, params Transform[] keepVisible)
        {
            if (host == null) return null;
            // Ayakta duran bir yer tutucuya Lala takılırsa (bottom = 0) tam boy ayakta Lala çizimi kullanılır;
            // oturan Lala (bottom > 0, ör. minder) oturan rig'te kalır.
            if (id == FeltCharacterId.Lala && bottom <= 0f) id = FeltCharacterId.LalaAyakta;
            GameObject prefab = LoadPrefab(id);
            if (prefab == null) return null;

            Vector2 ext = MeasureExtents(id, prefab);   // x = alt uç (köke göre), y = üst uç (köke göre), birim: m, ölçek 1
            if (IsSeatedRig(id) && bottom <= 0f) bottom = headTop * 0.5f;   // ayakta duran Lala: belden yukarısı görünür
            float visualH = Mathf.Max(0.01f, ext.y - ext.x);
            float scale = Mathf.Max(0.01f, headTop - bottom) / visualH;

            GameObject go = Object.Instantiate(prefab);
            go.name = "Kece_" + PrefabName(id);
            Transform t = go.transform;
            t.SetParent(host, false);
            Vector3 hostScale = host.lossyScale;
            float hs = Mathf.Approximately(hostScale.y, 0f) ? 1f : hostScale.y;
            t.localScale = Vector3.one * (scale / hs);
            // kök yüksekliği: görselin alt ucu 'bottom' hizasına gelsin (dünya birimi → host yerel birimi)
            t.localPosition = new Vector3(0f, (bottom - ext.x * scale) / hs, 0f);
            t.localRotation = Quaternion.identity;

            FeltCharacterView view = go.AddComponent<FeltCharacterView>();
            view.Init(host, id, hideHostRenderers, keepVisible);
            return view;
        }

        /// <summary>Rig'in dinlenme pozundaki dikey kapsamı (köke göre alt/üst, ölçek 1).</summary>
        public static Vector2 MeasureExtents(FeltCharacterId id, GameObject prefab)
        {
            Vector2 e;
            if (Extents.TryGetValue(id, out e)) return e;
            float lo = float.MaxValue, hi = float.MinValue;
            SpriteRenderer[] srs = prefab.GetComponentsInChildren<SpriteRenderer>(true);
            Transform root = prefab.transform;
            foreach (SpriteRenderer sr in srs)
            {
                if (sr.sprite == null) continue;
                Bounds b = sr.sprite.bounds; // sprite yerel uzayı
                // prefab dinlenme pozunda kemiklerin dönüşü yok, sadece konum ofseti var
                Vector3 p = root.InverseTransformPoint(sr.transform.position);
                float y0 = p.y + b.min.y * sr.transform.localScale.y;
                float y1 = p.y + b.max.y * sr.transform.localScale.y;
                if (y0 < lo) lo = y0;
                if (y1 > hi) hi = y1;
            }
            if (lo > hi) { lo = 0f; hi = 1.6f; }
            e = new Vector2(lo, hi);
            Extents[id] = e;
            return e;
        }
    }

    /// <summary>
    /// Yer tutucuya takılmış keçe rig'in çalışma zamanı davranışı: kameraya dönme, yürüyüş algılama,
    /// konuşma/el sallama, parlaklık ve yer tutucu görsellerini gizleme.
    /// </summary>
    [DisallowMultipleComponent]
    public class FeltCharacterView : MonoBehaviour
    {
        [Tooltip("Her kare kameraya dön (sadece Y ekseni).")]
        public bool billboard = true;

        [Tooltip("Yer tutucu hareket ederken yürüme animasyonunu kendiliğinden oynat.")]
        public bool autoWalk = true;

        [Tooltip("Bu hızın (m/sn) üstünde yürüyor sayılır.")]
        public float walkThreshold = 0.15f;

        public Transform Host { get; private set; }
        public FeltCharacterId Character { get; private set; }
        public FeltCharacterAnimator Animator { get; private set; }

        /// <summary>At / tay rig'lerinde insan animatörü yerine bu çalışır.</summary>
        public FeltQuadrupedAnimator Quadruped { get; private set; }

        private FeltAnimalMode _animalBase = FeltAnimalMode.Idle;
        private bool _animalForced;
        private FeltAnimalMode _animalForcedMode;
        private float _animalForcedUntil = -1f;

        private bool _talking;
        private bool _forced;
        private FeltAnimMode _forcedMode;
        private float _forcedUntil = -1f;
        private Vector3 _lastHostPos;
        private float _speed;
        private bool _hideHost;
        private readonly List<Transform> _keep = new List<Transform>();
        private float _rescanTimer;
        private float _brightness = 1f;
        private float _alpha = 1f;
        private SpriteRenderer[] _sprites;

        internal void Init(Transform host, FeltCharacterId id, bool hideHost, Transform[] keepVisible)
        {
            Host = host;
            Character = id;
            Animator = GetComponent<FeltCharacterAnimator>();
            Quadruped = GetComponent<FeltQuadrupedAnimator>();
            if (Quadruped != null) Quadruped.Play(FeltAnimalMode.Idle);
            _sprites = GetComponentsInChildren<SpriteRenderer>(true);
            _hideHost = hideHost;
            if (keepVisible != null) foreach (Transform k in keepVisible) if (k != null) _keep.Add(k);
            _lastHostPos = host.position;
            if (Animator != null) Animator.Play(FeltAnimMode.Idle);
            if (_hideHost) HideHostRenderers();
            BuildMouth();
            FaceCamera();
        }

        /// <summary>Konuşurken el/kol jestleri ve baş sallama (yürümüyorsa); yüzde ağız açılıp kapanır.</summary>
        public void SetTalking(bool talking)
        {
            _talking = talking;
            _talkUntil = -1f;
        }

        /// <summary>Belirli bir süre konuş (ağız + jest), sonra kendiliğinden sus. SetTalking çağrısı bunu iptal eder.</summary>
        public void TalkFor(float seconds)
        {
            if (seconds <= 0f) { SetTalking(false); return; }
            _talking = true;
            _talkUntil = Time.time + seconds;
        }

        /// <summary>Şu an konuşuyor mu (SetTalking / TalkFor).</summary>
        public bool IsTalking => _talking;

        // ------------------------------------------------------------------ ağız
        // Keçe yüzlerde ağız çizili değil: konuşurken başın (Anne/Cariye'de gövde çiziminin) yüzüne yumuşak, koyu bordo
        // bir keçe oval takılır; hece ritminde (7-10 Hz, rastgele kısa duraklarla) açılıp kapanır, susunca kapanıp gizlenir.

        private struct MouthSpot
        {
            public float u, v, w;   // sprite dikdörtgeninde ağız merkezi (0..1, sol-alt kökenli) ve genişliği (sprite eninin oranı)
            public bool onBody;     // baş parçası yok, yüz gövde çiziminde
            public MouthSpot(float u, float v, float w, bool onBody = false) { this.u = u; this.v = v; this.w = w; this.onBody = onBody; }
        }

        // Parcalar/<ad>/Head.png (Anne, Cariye: Body.png) piksellerinden ölçüldü: yüzün (bej keçe) çenesinden yüz eninin
        // ~%30'u yukarıda, yüz ortasında; genişlik yüz eninin ~%26'sı.
        private static MouthSpot GetMouthSpot(FeltCharacterId id)
        {
            switch (id)
            {
                case FeltCharacterId.Abi1: return new MouthSpot(0.531f, 0.240f, 0.231f);
                case FeltCharacterId.Abi1Zirh: return new MouthSpot(0.534f, 0.240f, 0.231f);
                case FeltCharacterId.Abi2: return new MouthSpot(0.511f, 0.226f, 0.218f);
                case FeltCharacterId.Abi2Zirh: return new MouthSpot(0.500f, 0.231f, 0.219f);
                case FeltCharacterId.Baba: return new MouthSpot(0.533f, 0.227f, 0.197f);
                case FeltCharacterId.Base: return new MouthSpot(0.515f, 0.276f, 0.243f);
                case FeltCharacterId.Buyuk: return new MouthSpot(0.483f, 0.182f, 0.215f);
                case FeltCharacterId.Cocuk: return new MouthSpot(0.510f, 0.279f, 0.245f);
                case FeltCharacterId.Genc: return new MouthSpot(0.510f, 0.279f, 0.245f);
                case FeltCharacterId.LalaAyakta: return new MouthSpot(0.514f, 0.185f, 0.206f);
                case FeltCharacterId.Lala: return new MouthSpot(0.513f, 0.182f, 0.208f);
                case FeltCharacterId.Ofis: return new MouthSpot(0.502f, 0.272f, 0.234f);
                case FeltCharacterId.Anne: return new MouthSpot(0.471f, 0.697f, 0.126f, true);
                case FeltCharacterId.Cariye: return new MouthSpot(0.448f, 0.751f, 0.120f, true);
                default: return new MouthSpot(0.510f, 0.260f, 0.230f);
            }
        }

        private static readonly Color MouthBaseColor = new Color(0.40f, 0.12f, 0.11f, 1f);
        private static Sprite _mouthSprite;

        private SpriteRenderer _mouth;
        private float _mouthWidth;        // parent (baş kemiği) yerel biriminde
        private float _mouthOpen;         // 0 kapalı .. 1 tam açık
        private float _syllableT, _syllableDur, _syllablePeak;
        private float _phraseLeft;        // sonraki kelime arası boşluğa kalan süre
        private float _talkUntil = -1f;
        private bool _visible = true;

        private static Sprite MouthSprite()
        {
            if (_mouthSprite != null) return _mouthSprite;
            const int W = 64, H = 32;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.name = "KeceAgiz";
            var px = new Color[W * H];
            var rng = new System.Random(7);
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float nx = (x + 0.5f) / W * 2f - 1f;
                    float ny = (y + 0.5f) / H * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);            // elips (sprite en/boy oranıyla)
                    float a = 1f - Mathf.SmoothStep(0.80f, 1f, d);        // yumuşak kenar
                    float felt = (float)rng.NextDouble() * 0.10f - 0.05f; // keçe lifi dokusu
                    float shade = Mathf.Lerp(0.62f, 1f, Mathf.SmoothStep(0.15f, 0.95f, d)) + felt; // içi daha koyu (gırtlak)
                    shade = Mathf.Clamp01(shade);
                    px[y * W + x] = new Color(shade, shade, shade, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            _mouthSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), W); // 1 birim genişlik, 0.5 yükseklik
            _mouthSprite.name = "KeceAgiz";
            return _mouthSprite;
        }

        private void BuildMouth()
        {
            if (Quadruped != null || FeltCharacters.IsQuadruped(Character)) return;
            FeltCharacterRig rig = GetComponent<FeltCharacterRig>();
            MouthSpot spot = GetMouthSpot(Character);
            Transform bone = null;
            if (rig != null) bone = spot.onBody ? rig.body : rig.head;
            SpriteRenderer face = bone != null ? bone.GetComponent<SpriteRenderer>() : null;
            if (face == null || face.sprite == null)
            {
                // yedek: baş yoksa gövdeye, ikisi de yoksa ağız yok
                if (rig != null && rig.body != null) { bone = rig.body; face = bone.GetComponent<SpriteRenderer>(); }
                if (face == null || face.sprite == null) return;
            }

            Sprite s = face.sprite;
            Rect r = s.rect;
            float ppu = Mathf.Max(1f, s.pixelsPerUnit);
            Vector2 piv = s.pivot; // piksel, rect'in sol-altına göre
            Vector3 local = new Vector3((spot.u * r.width - piv.x) / ppu, (spot.v * r.height - piv.y) / ppu, -0.0005f);
            _mouthWidth = spot.w * r.width / ppu;

            var go = new GameObject("Agiz");
            go.transform.SetParent(bone, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(_mouthWidth, 0.0001f, 1f);
            _mouth = go.AddComponent<SpriteRenderer>();
            _mouth.sprite = MouthSprite();
            _mouth.sharedMaterial = face.sharedMaterial;
            _mouth.sortingLayerID = face.sortingLayerID;
            _mouth.sortingOrder = face.sortingOrder + 1;
            _mouth.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _mouth.receiveShadows = false;
            _mouth.enabled = false;
            ApplyMouthColor();
        }

        private void ApplyMouthColor()
        {
            if (_mouth == null) return;
            _mouth.color = new Color(MouthBaseColor.r * _tint.r * _brightness, MouthBaseColor.g * _tint.g * _brightness,
                MouthBaseColor.b * _tint.b * _brightness, _alpha);
        }

        private void NextSyllable()
        {
            _syllableT = 0f;
            _syllableDur = 1f / Random.Range(7f, 10f);
            _phraseLeft -= _syllableDur;
            if (_phraseLeft <= 0f)
            {
                // kelime / nefes arası: kısa sessizlik
                _phraseLeft = Random.Range(0.9f, 2.4f);
                _syllablePeak = 0f;
                _syllableDur = Random.Range(0.14f, 0.32f);
            }
            else if (Random.value < 0.12f)
            {
                _syllablePeak = 0f;                         // yutulan hece
            }
            else
            {
                _syllablePeak = Random.Range(0.40f, 1f);
            }
        }

        private void UpdateMouth(float dt)
        {
            if (_mouth == null) return;
            float target;
            if (_talking)
            {
                _syllableT += dt;
                if (_syllableDur <= 0f || _syllableT >= _syllableDur) NextSyllable();
                float ph = Mathf.Clamp01(_syllableT / _syllableDur);
                target = _syllablePeak * Mathf.Pow(Mathf.Sin(ph * Mathf.PI), 0.7f);
                _mouthOpen = Mathf.Lerp(_mouthOpen, target, 1f - Mathf.Exp(-dt * 40f));
            }
            else
            {
                _syllableDur = 0f;
                _phraseLeft = Random.Range(0.6f, 2f);
                _mouthOpen = Mathf.Lerp(_mouthOpen, 0f, 1f - Mathf.Exp(-dt * 12f)); // yumuşakça kapan
            }

            bool show = _visible && (_talking || _mouthOpen > 0.02f);
            if (_mouth.enabled != show) _mouth.enabled = show;
            if (!show) { _mouthOpen = _talking ? _mouthOpen : 0f; return; }

            // kapalıyken ince bir çizgi, açıldıkça yuvarlaklaşan oval (açılınca biraz daralır)
            float o = _mouthOpen;
            float wx = _mouthWidth * Mathf.Lerp(0.85f, 0.72f, o);
            float hy = _mouthWidth * Mathf.Lerp(0.10f, 0.95f, o); // sprite yüksekliği 0.5 birim → görünen boy = hy * 0.5
            _mouth.transform.localScale = new Vector3(wx, Mathf.Max(0.0001f, hy), 1f);
        }

        /// <summary>Belirli bir hareketi zorla (süre &lt;= 0 ise ClearForced çağrılana kadar).</summary>
        public void Play(FeltAnimMode mode, float duration = 0f)
        {
            _forced = true;
            _forcedMode = mode;
            _forcedUntil = duration > 0f ? Time.time + duration : -1f;
        }

        public void ClearForced() { _forced = false; _animalForced = false; }

        /// <summary>At / tay: kısa bir hareket oynat (ör. Eat 2.6 sn, Happy 1.6 sn); süre &lt;= 0 ise kalıcı.</summary>
        public void PlayAnimal(FeltAnimalMode mode, float duration = 0f)
        {
            _animalForced = true;
            _animalForcedMode = mode;
            _animalForcedUntil = duration > 0f ? Time.time + duration : -1f;
        }

        /// <summary>At / tay: hareket yokken dönülen temel poz (Idle ya da Lying gibi).</summary>
        public void SetAnimalBase(FeltAnimalMode mode) { _animalBase = mode; }

        private bool _frozen;
        private Vector3 _frozenPos;
        private Quaternion _frozenRot;

        /// <summary>
        /// Rig'i şu anki dünya konum/dönüşünde sabitle: host bundan sonra dönse/kaysa da rig yerinde kalır.
        /// Ör. 3D atı yana devirerek "yığılma" yapan kod çalışırken 2D at devrilmek yerine yerinde yatsın.
        /// </summary>
        public void FreezeWorldPose()
        {
            _frozen = true;
            _frozenPos = transform.position;
            _frozenRot = transform.rotation;
        }

        public void UnfreezeWorldPose() { _frozen = false; }

        /// <summary>El salla (varsayılan 2.5 sn).</summary>
        public void Wave(float duration = 2.5f) { Play(FeltAnimMode.Wave, duration); }

        /// <summary>Gece/loş sahnelerde rig'i karart (1 = normal, 0.4 = loş).</summary>
        private Color _tint = Color.white;

        /// <summary>Renk tonu (parlaklıkla çarpılır). Ör. tek keçi çiziminden kara keçi: (0.3, 0.28, 0.27).</summary>
        public void SetTint(Color tint)
        {
            _tint = tint;
            ApplyColor();
        }

        [Tooltip("Billboard açıkken: yandan çizilmiş hayvanın başı, host'un ileri yönü ekranda hangi taraftaysa oraya baksın (aynalanır).")]
        public bool headFollowsHost;
        private bool _mirrored;

        public void SetBrightness(float brightness)
        {
            _brightness = Mathf.Clamp(brightness, 0f, 2f);
            ApplyColor();
        }

        /// <summary>Saydamlık (sisli rüya, kaybolma).</summary>
        public void SetAlpha(float alpha)
        {
            _alpha = Mathf.Clamp01(alpha);
            ApplyColor();
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_mouth != null && !visible) _mouth.enabled = false;
            if (_sprites == null) return;
            foreach (SpriteRenderer sr in _sprites) if (sr != null) sr.enabled = visible;
        }

        /// <summary>Gizlenmeyecek bir yer tutucu parçası ekle (ör. sonradan ele verilen fincan).</summary>
        public void KeepHostPartVisible(Transform part)
        {
            if (part == null) return;
            _keep.Add(part);
            foreach (Renderer r in part.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
        }

        /// <summary>Yer tutucunun (sonradan eklenenler dahil) 3D Renderer'larını kapatır; rig ve keepVisible hariç.</summary>
        public void HideHostRenderers()
        {
            if (Host == null) return;
            foreach (Renderer r in Host.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.transform.IsChildOf(transform)) continue;
                if (IsKept(r.transform)) continue;
                r.enabled = false;
            }
        }

        private bool IsKept(Transform t)
        {
            for (int i = 0; i < _keep.Count; i++) if (_keep[i] != null && t.IsChildOf(_keep[i])) return true;
            return false;
        }

        private void ApplyColor()
        {
            if (_sprites == null) return;
            Color c = new Color(_tint.r * _brightness, _tint.g * _brightness, _tint.b * _brightness, _alpha);
            foreach (SpriteRenderer sr in _sprites) if (sr != null) sr.color = c;
            ApplyMouthColor();
        }

        private void Update()
        {
            if (Host == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 p = Host.position;
            Vector3 d = p - _lastHostPos; d.y = 0f;
            _lastHostPos = p;
            float inst = d.magnitude / dt;
            if (inst > 20f) inst = 0f; // ışınlama / ilk kare
            _speed = Mathf.Lerp(_speed, inst, 1f - Mathf.Exp(-dt * 10f));

            if (_forced && _forcedUntil > 0f && Time.time >= _forcedUntil) _forced = false;
            if (_talkUntil > 0f && Time.time >= _talkUntil) { _talking = false; _talkUntil = -1f; }
            UpdateMouth(Time.deltaTime);

            if (Quadruped != null)
            {
                if (_animalForced && _animalForcedUntil > 0f && Time.time >= _animalForcedUntil) _animalForced = false;
                FeltAnimalMode am;
                if (_animalForced) am = _animalForcedMode;
                else if (autoWalk && _speed > walkThreshold && _animalBase != FeltAnimalMode.Lying) am = FeltAnimalMode.Walk;
                else am = _animalBase;
                Quadruped.mode = am;
                Quadruped.speed = am == FeltAnimalMode.Walk ? Mathf.Clamp(_speed / 1.4f, 0.6f, 1.8f) : 1f;
            }

            if (Animator != null)
            {
                FeltAnimMode m;
                if (_forced) m = _forcedMode;
                else if (autoWalk && _speed > walkThreshold) m = FeltAnimMode.Walk;
                else m = _talking ? FeltAnimMode.Talk : FeltAnimMode.Idle;
                Animator.mode = m;
                Animator.speed = m == FeltAnimMode.Walk ? Mathf.Clamp(_speed / 1.2f, 0.6f, 1.8f) : 1f;
            }

            if (_hideHost)
            {
                _rescanTimer -= Time.deltaTime;
                if (_rescanTimer <= 0f)
                {
                    _rescanTimer = 0.5f;
                    HideHostRenderers();
                }
            }
        }

        private void LateUpdate()
        {
            if (_frozen)
            {
                transform.SetPositionAndRotation(_frozenPos, _frozenRot);
                return;
            }
            if (billboard) FaceCamera();
        }

        private void FaceCamera()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 dir = transform.position - cam.transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) return;
            // rig'in önü -Z: +Z'yi kameradan uzağa çevir → yüz kameraya bakar
            transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            if (headFollowsHost && Host != null)
            {
                // Rig'de baş -X (ekranın solu). Host ekranda sağa bakıyorsa yatay aynala (küçük bir eşikle titremesin).
                float side = Vector3.Dot(Host.forward, cam.transform.right);
                bool wantMirror = _mirrored ? side > -0.15f : side > 0.15f;
                if (wantMirror != _mirrored)
                {
                    _mirrored = wantMirror;
                    Vector3 sc = transform.localScale; sc.x = -sc.x; transform.localScale = sc;
                }
            }
        }
    }
}
