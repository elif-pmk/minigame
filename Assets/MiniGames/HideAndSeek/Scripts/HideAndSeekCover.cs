using System.Collections;
using Game.Core;
using UnityEngine;

namespace MiniGames.HideAndSeek
{
    /// <summary>
    /// Kapalı saklanma yerlerinin (dolap gözü, yüklük, sofra/sedir altı) önündeki kapak.
    /// Door: menteşesinden yana açılan ahşap kapak. Cloth: üst kenarından yukarı kalkan saçaklı örtü.
    /// Oyuncu baktığında açılır (içi boşsa görür ve kapanır; kardeş oradaysa kardeş sürünerek çıkar).
    /// </summary>
    public class HideAndSeekCover : MonoBehaviour
    {
        public enum Kind
        {
            Door,
            Cloth
        }

        /// <summary>
        /// Kapalı saklanma yerinin ağzı (mekândaki MK_HideCover_XX_L / _R işaretçilerinden). BottomCenter: ağzın alt-orta
        /// noktası, kapağın arka yüzünün oturduğu düzlemde. Outward: düzlemin dışarı (odaya) bakan yatay normali.
        /// </summary>
        public struct Mouth
        {
            public Vector3 BottomCenter;
            public Vector3 Outward;
            public float Width;
            public float Height;
        }

        private const float DoorThickness = 0.03f;
        private const float ClothThickness = 0.02f;
        private const float DoorOpenDeg = 90f;   // mekândaki açık kapak kanatları gibi duvara dik
        // Örtü yukarı katlanır (dik durur, ağzın 2 cm önünde): 82°'de yatay kalıp dışarı 0.5 m taşıyordu; çıkan kardeş
        // onun içinde kalıyordu.
        private const float ClothOpenDeg = 180f;
        private const float ProbeShrink = 0.004f;   // sınama kutusu her yönden 4 mm küçük (kapalıyken panellere değmesin)

        private Kind _kind;
        private Transform _pivot;
        private Transform[] _leaves;      // ölçülü kapakta kanat / örtü pivotları
        private float[] _leafSign;        // +1: menteşe sağda, -1: solda (kapağa dışarıdan bakana göre değil, kapak yerel x'ine göre)
        private float[] _leafMax;         // her kanadın çarpmadan açılabildiği en büyük açı
        private float _open;
        private float _target;
        private float _speed = 2.2f;
        private AudioSource _audio;
        private static AudioClip _creakClip;
        private static AudioClip _ruffleClip;

        public Vector3 Outward { get; private set; }
        public bool IsBusy { get; set; }

        /// <summary>Ölçülü kapakta ağzın alt-orta noktası (kapağın arka yüzü düzlemi); eski kapakta kök konumu.</summary>
        public Vector3 MouthCenter { get; private set; }

        /// <summary>Kapağın dış yüzü ile ağız düzlemi arası (ölçülü kapakta kalınlık).</summary>
        public float Thickness { get; private set; }

        public bool IsFitted => _leaves != null;

        public Kind CoverKind => _kind;

        /// <summary>Açıkken kapağın ağız düzleminin önünde kapladığı derinlik (yukarı katlanan örtü iki kat kalınlık).</summary>
        public float FrontDepthOpen => IsFitted && _kind == Kind.Cloth ? Thickness * 2f : Thickness;

        /// <summary>
        /// Eski davranış (mekânda MK_HideCover işaretçisi yoksa): saklanma noktasının 0.42 m önünde sabit ölçülü kapak.
        /// </summary>
        public static HideAndSeekCover Create(Vector3 spot, Vector3 outward, Kind kind, Transform parent)
        {
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector3.forward;

            GameObject root = new GameObject("HS_Cover_" + kind);
            root.transform.SetParent(parent, true);
            root.transform.position = new Vector3(spot.x, spot.y, spot.z) + outward * 0.42f;
            root.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);

            HideAndSeekCover cover = root.AddComponent<HideAndSeekCover>();
            cover._kind = kind;
            cover.Outward = outward;
            cover.MouthCenter = root.transform.position;
            cover.Thickness = kind == Kind.Door ? 0.035f : 0.02f;
            cover.Build();
            cover.AddAudio();
            return cover;
        }

        /// <summary>
        /// Ağzın gerçek ölçüsüne göre kapak. Door: genişlik 1.1 m'yi aşarsa iki kanat (menteşeler dış kenarlarda), değilse
        /// tek kanat. Cloth: üst kenarından dışarı-yukarı kalkan örtü. Her kanadın açılma açısı, mekânın collider'larına
        /// (locationRoot altındakiler) çarpmayacak şekilde 5°'lik adımlarla sınanıp sınırlanır.
        /// </summary>
        /// <param name="replaced">Bu kapağın yerini aldığı statik mekân nesnesi (açık dolap kanatları / saçaklı örtü).
        /// Kapatılır; örtüyse kapak dışında kalan kısmı aynı malzemeyle yeniden kurulur. Null olabilir.</param>
        public static HideAndSeekCover CreateFitted(Mouth mouth, Kind kind, Transform parent, Transform locationRoot,
            GameObject replaced, Material wood, Material metal)
        {
            Vector3 outward = mouth.Outward;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector3.forward;

            Renderer replacedRenderer = replaced != null ? replaced.GetComponent<Renderer>() : null;
            Bounds replacedBounds = replacedRenderer != null ? replacedRenderer.bounds : new Bounds();
            Material replacedMat = replacedRenderer != null ? replacedRenderer.sharedMaterial : null;
            if (replaced != null)
            {
                replaced.SetActive(false);
                Physics.SyncTransforms();
            }

            GameObject root = new GameObject("HS_Cover_" + kind + "_Fitted");
            root.transform.SetParent(parent, true);
            root.transform.position = mouth.BottomCenter;
            root.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);

            HideAndSeekCover cover = root.AddComponent<HideAndSeekCover>();
            cover._kind = kind;
            cover.Outward = outward;
            cover.MouthCenter = mouth.BottomCenter;
            cover.Thickness = kind == Kind.Door ? DoorThickness : ClothThickness;

            int n = kind == Kind.Door && mouth.Width > 1.1f ? 2 : 1;
            cover._leaves = new Transform[n];
            cover._leafSign = new float[n];
            cover._leafMax = new float[n];
            for (int i = 0; i < n; i++)
            {
                cover._leafSign[i] = n == 2 && i == 1 ? 1f : -1f;
                cover._leafMax[i] = cover.ProbeMaxAngle(i, n, mouth.Width, mouth.Height, locationRoot);
            }

            if (kind == Kind.Cloth && replacedMat != null)
            {
                cover.RebuildClothRemainder(replacedBounds, replacedMat, mouth.Width);
            }
            cover.BuildFitted(mouth.Width, mouth.Height, kind == Kind.Cloth && replacedMat != null ? replacedMat : null,
                wood, metal);
            cover.AddAudio();
            return cover;
        }

        private void AddAudio()
        {
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 1f;
            _audio.minDistance = 1.2f;
            _audio.maxDistance = 14f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
        }

        // ------------------------------------------------------------------ ölçülü kapak

        /// <summary>i. kanadın (ya da örtünün) verilen açıdaki pivot yerel konum/dönüşü ve panel merkez/ölçüsü.</summary>
        private void LeafPose(int i, int n, float width, float height, float angle, out Vector3 pivotPos,
            out Quaternion pivotRot, out Vector3 panelLocal, out Vector3 size)
        {
            if (_kind == Kind.Door)
            {
                float s = _leafSign[i];
                float lw = width / n - 0.004f;
                // Menteşe kanadın dış-ön köşesinde; kapalıyken arka yüz ağız düzleminde (z = 0).
                pivotPos = new Vector3(s * width * 0.5f, 0f, DoorThickness);
                pivotRot = Quaternion.Euler(0f, s * angle, 0f);   // serbest uç dışarı (+z) döner
                panelLocal = new Vector3(-s * lw * 0.5f, height * 0.5f, -DoorThickness * 0.5f);
                size = new Vector3(lw, height, DoorThickness);
            }
            else
            {
                pivotPos = new Vector3(0f, height, ClothThickness);
                pivotRot = Quaternion.Euler(-angle, 0f, 0f);      // alt kenar dışarı ve yukarı kalkar
                panelLocal = new Vector3(0f, -height * 0.5f, -ClothThickness * 0.5f);
                size = new Vector3(width, height, ClothThickness);
            }
        }

        /// <summary>Kanadın 5°'lik adımlarla süpürdüğü alanda mekân collider'ına çarpmadan varılan en büyük açı.</summary>
        private float ProbeMaxAngle(int i, int n, float width, float height, Transform locationRoot)
        {
            float want = _kind == Kind.Door ? DoorOpenDeg : ClothOpenDeg;
            if (locationRoot == null) return want;
            float limit = want * 1.1f;
            float clear = 0f;
            Transform t = transform;
            for (float a = 5f; a <= limit + 0.001f; a += 5f)
            {
                LeafPose(i, n, width, height, a, out Vector3 pp, out Quaternion pr, out Vector3 pl, out Vector3 size);
                Quaternion rot = t.rotation * pr;
                Vector3 center = t.TransformPoint(pp) + rot * pl;
                Vector3 half = new Vector3(Mathf.Max(0.001f, size.x * 0.5f - ProbeShrink),
                    Mathf.Max(0.001f, size.y * 0.5f - ProbeShrink), Mathf.Max(0.001f, size.z * 0.5f - ProbeShrink));
                bool hit = false;
                Collider[] cols = Physics.OverlapBox(center, half, rot, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < cols.Length; k++)
                {
                    if (cols[k] != null && cols[k].transform.IsChildOf(locationRoot))
                    {
                        hit = true;
                        break;
                    }
                }
                if (hit) break;
                clear = a;
            }
            // EaseOutBack ~%7 taşar: taşma dahil çarpmasın.
            return Mathf.Min(want, clear / 1.075f);
        }

        private void BuildFitted(float width, float height, Material clothMat, Material wood, Material metal)
        {
            int n = _leaves.Length;
            if (wood == null) wood = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.19f, 0.11f), 0.2f);
            if (metal == null) metal = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.62f, 0.28f), 0.6f, 0.7f);
            for (int i = 0; i < n; i++)
            {
                LeafPose(i, n, width, height, 0f, out Vector3 pp, out Quaternion pr, out Vector3 pl, out Vector3 size);
                GameObject pivotGo = new GameObject(n == 1 ? "Pivot" : "Pivot_" + i);
                pivotGo.transform.SetParent(transform, false);
                pivotGo.transform.localPosition = pp;
                pivotGo.transform.localRotation = pr;
                _leaves[i] = pivotGo.transform;

                if (_kind == Kind.Door)
                {
                    float s = _leafSign[i];
                    TrainingVisualUtils.CreatePart("Panel", PrimitiveType.Cube, _leaves[i], pl, Vector3.zero, size,
                        Tiled(wood, size.x, size.y));
                    // Tutamak: serbest kenara yakın, ön yüzün 0.6 cm önünde (yüzle aynı düzlemde değil)
                    TrainingVisualUtils.CreatePart("Knob", PrimitiveType.Cube, _leaves[i],
                        new Vector3(-s * (size.x - 0.07f), height * 0.55f, 0.012f), Vector3.zero,
                        new Vector3(0.03f, 0.05f, 0.024f), metal);
                }
                else
                {
                    Material cm = clothMat != null ? Tiled(clothMat, size.x, size.y)
                        : TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.16f, 0.18f), 0.08f);
                    TrainingVisualUtils.CreatePart("Cloth", PrimitiveType.Cube, _leaves[i], pl, Vector3.zero, size, cm);
                    // Saçak: alt kenarda, ön yüzün önünde
                    TrainingVisualUtils.CreatePart("Fringe", PrimitiveType.Cube, _leaves[i],
                        new Vector3(0f, -height + 0.03f, 0.006f), Vector3.zero, new Vector3(width, 0.06f, 0.012f), metal);
                }
            }
        }

        /// <summary>
        /// Saçaklı örtünün (statik, kapatıldı) kapak dışında kalan kısımlarını aynı yerde yeniden kurar. Örtü eksenlere
        /// hizalı ince kutu(lar)dan oluşur: sınır kutusu kapağın sağında ve solunda kalan dilimlere bölünür (sedir altında
        /// iki uzun parça, sofrada iki yan etek).
        /// </summary>
        private void RebuildClothRemainder(Bounds b, Material mat, float width)
        {
            Transform t = transform;
            Vector3 right = t.right;
            Vector3 fwd = t.forward;
            float rMin = float.MaxValue, rMax = float.MinValue, fMin = float.MaxValue, fMax = float.MinValue;
            for (int k = 0; k < 8; k++)
            {
                Vector3 c = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, b.center.y, (k & 2) == 0 ? b.min.z : b.max.z);
                Vector3 d = c - t.position;
                float r = Vector3.Dot(d, right);
                float f = Vector3.Dot(d, fwd);
                rMin = Mathf.Min(rMin, r);
                rMax = Mathf.Max(rMax, r);
                fMin = Mathf.Min(fMin, f);
                fMax = Mathf.Max(fMax, f);
            }
            float yMin = b.min.y - t.position.y, yMax = b.max.y - t.position.y;
            float half = width * 0.5f;
            Transform holder = new GameObject("ClothRemainder").transform;
            holder.SetParent(t, false);
            MakeSlab(holder, "Remainder_L", rMin, -half - 0.001f, fMin, fMax, yMin, yMax, mat);
            MakeSlab(holder, "Remainder_R", half + 0.001f, rMax, fMin, fMax, yMin, yMax, mat);
        }

        private static void MakeSlab(Transform holder, string name, float r0, float r1, float f0, float f1, float y0, float y1,
            Material mat)
        {
            if (r1 - r0 < 0.004f || f1 - f0 < 0.002f || y1 - y0 < 0.01f) return;
            Vector3 size = new Vector3(r1 - r0, y1 - y0, f1 - f0);
            TrainingVisualUtils.CreatePart(name, PrimitiveType.Cube, holder,
                new Vector3((r0 + r1) * 0.5f, (y0 + y1) * 0.5f, (f0 + f1) * 0.5f), Vector3.zero, size,
                Tiled(mat, size.x, size.y));
        }

        /// <summary>Mekân malzemesinin kopyası; doku yoğunluğu mekândaki (1 UV = 1 m) gibi kalsın diye ölçeklenir.</summary>
        private static Material Tiled(Material src, float sx, float sy)
        {
            if (src == null) return null;
            Material m = new Material(src);
            string prop = m.HasProperty("_BaseMap") ? "_BaseMap" : (m.HasProperty("_MainTex") ? "_MainTex" : null);
            if (prop != null)
            {
                Vector2 s = m.GetTextureScale(prop);
                m.SetTextureScale(prop, new Vector2(s.x * Mathf.Max(0.05f, sx), s.y * Mathf.Max(0.05f, sy)));
            }
            return m;
        }

        private void Build()
        {
            GameObject pivotGo = new GameObject("Pivot");
            pivotGo.transform.SetParent(transform, false);
            _pivot = pivotGo.transform;

            if (_kind == Kind.Door)
            {
                const float w = 0.86f;
                const float h = 0.92f;
                Material wood = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.27f, 0.16f), 0.18f);
                Material trim = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.19f, 0.11f), 0.15f);
                Material brass = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.62f, 0.28f), 0.6f, 0.7f);

                // Menteşe solda (dışarıdan bakan için); kapak sağa doğru uzanır.
                _pivot.localPosition = new Vector3(-w * 0.5f, 0f, 0f);
                TrainingVisualUtils.CreatePart("Panel", PrimitiveType.Cube, _pivot,
                    new Vector3(w * 0.5f, h * 0.5f + 0.02f, 0f), Vector3.zero, new Vector3(w, h, 0.035f), wood);
                TrainingVisualUtils.CreatePart("FrameTop", PrimitiveType.Cube, _pivot,
                    new Vector3(w * 0.5f, h * 0.78f, 0.022f), Vector3.zero, new Vector3(w * 0.8f, 0.05f, 0.012f), trim);
                TrainingVisualUtils.CreatePart("FrameBottom", PrimitiveType.Cube, _pivot,
                    new Vector3(w * 0.5f, h * 0.26f, 0.022f), Vector3.zero, new Vector3(w * 0.8f, 0.05f, 0.012f), trim);
                TrainingVisualUtils.CreatePart("Knob", PrimitiveType.Sphere, _pivot,
                    new Vector3(w * 0.88f, h * 0.52f, 0.04f), Vector3.zero, Vector3.one * 0.05f, brass);
            }
            else
            {
                const float w = 1.15f;
                const float h = 0.62f;
                Material cloth = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.16f, 0.18f), 0.08f);
                Material fringe = TrainingVisualUtils.CreateMaterial(new Color(0.86f, 0.70f, 0.34f), 0.2f);

                // Menteşe üst kenarda; örtü aşağı sarkar.
                _pivot.localPosition = new Vector3(0f, h + 0.02f, 0f);
                TrainingVisualUtils.CreatePart("Cloth", PrimitiveType.Cube, _pivot,
                    new Vector3(0f, -h * 0.5f, 0f), Vector3.zero, new Vector3(w, h, 0.02f), cloth);
                TrainingVisualUtils.CreatePart("Fringe", PrimitiveType.Cube, _pivot,
                    new Vector3(0f, -h + 0.03f, 0.012f), Vector3.zero, new Vector3(w, 0.06f, 0.012f), fringe);
            }
        }

        public bool IsOpen => _open > 0.85f;

        public void SetOpen(bool open, bool immediate = false)
        {
            float prev = _target;
            _target = open ? 1f : 0f;
            if (immediate)
            {
                _open = _target;
                Apply();
                return;
            }
            if (!Mathf.Approximately(prev, _target)) PlaySound(open);
        }

        /// <summary>Açar, bekler ve hepsi bitince döner.</summary>
        public IEnumerator OpenRoutine()
        {
            SetOpen(true);
            while (_open < 0.98f) yield return null;
        }

        public IEnumerator CloseRoutine()
        {
            SetOpen(false);
            while (_open > 0.02f) yield return null;
        }

        private void Update()
        {
            if (Mathf.Approximately(_open, _target)) return;
            _open = Mathf.MoveTowards(_open, _target, Time.deltaTime * _speed);
            Apply();
        }

        private void Apply()
        {
            // Hafif "taşma" ile canlı bir açılış.
            float e = _target > 0.5f ? EaseOutBack(_open) : Mathf.SmoothStep(0f, 1f, _open);
            if (_leaves != null)
            {
                for (int i = 0; i < _leaves.Length; i++)
                {
                    if (_leaves[i] == null) continue;
                    float a = _leafMax[i] * e;
                    _leaves[i].localRotation = _kind == Kind.Door
                        ? Quaternion.Euler(0f, _leafSign[i] * a, 0f)
                        : Quaternion.Euler(-a, 0f, 0f);
                }
                return;
            }
            if (_pivot == null) return;
            if (_kind == Kind.Door)
            {
                _pivot.localRotation = Quaternion.Euler(0f, -105f * e, 0f);
            }
            else
            {
                // Örtü dışarı ve yukarı kalkar.
                _pivot.localRotation = Quaternion.Euler(-82f * e, 0f, 0f);
            }
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.4f;
            const float c3 = c1 + 1f;
            float x = t - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        private void PlaySound(bool opening)
        {
            if (_audio == null) return;
            AudioClip clip = _kind == Kind.Door ? GetCreak() : GetRuffle();
            _audio.pitch = opening ? 1f : 0.85f;
            _audio.PlayOneShot(clip, 0.7f);
        }

        private static AudioClip GetCreak()
        {
            if (_creakClip != null) return _creakClip;
            const int rate = 44100;
            const float dur = 0.55f;
            int n = Mathf.FloorToInt(rate * dur);
            float[] d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float u = t / dur;
                float f = 150f + 70f * Mathf.Sin(u * 7f) + 40f * u;
                phase += f / rate;
                float saw = (phase % 1f) * 2f - 1f;
                float grain = Mathf.Sin(2f * Mathf.PI * 31f * t) > 0.2f ? 1f : 0.45f;
                float env = Mathf.Sin(Mathf.PI * u);
                d[i] = saw * grain * env * 0.28f;
            }
            _creakClip = AudioClip.Create("SFX_HS_Creak", n, 1, rate, false);
            _creakClip.SetData(d, 0);
            return _creakClip;
        }

        private static AudioClip GetRuffle()
        {
            if (_ruffleClip != null) return _ruffleClip;
            const int rate = 44100;
            const float dur = 0.4f;
            int n = Mathf.FloorToInt(rate * dur);
            float[] d = new float[n];
            System.Random rng = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.18f;
                float env = Mathf.Sin(Mathf.PI * u) * (0.7f + 0.3f * Mathf.Sin(u * 40f));
                d[i] = lp * env * 0.6f;
            }
            _ruffleClip = AudioClip.Create("SFX_HS_Ruffle", n, 1, rate, false);
            _ruffleClip.SetData(d, 0);
            return _ruffleClip;
        }
    }
}
