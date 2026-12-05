using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.FinalScenes
{
    /// <summary>
    /// Final ofisini karakterlerle aynı malzemeden, KEÇEDEN yapılmış bir dioramaya çevirir.
    ///
    /// Fotoğraflanan keçe karakterlerden çıkan kurallar:
    ///  - Tamamen mat: parlama / yansıma yok, ışık lif yüzeyinde yumuşakça dağılır.
    ///  - Yüzeyde kısa, kıvrık lifler ve hafif benek (açık lifler koyulardan biraz daha belirgin).
    ///  - Renkler boyalı yün rengi: hiç saf siyah ya da saf beyaz yok (siyah = kömür grisi, beyaz = krem),
    ///    tonlar hafif tebeşirimsi ve doğal yünden gelen çok hafif sıcaklıkta.
    ///  - Parçalar kesilip üst üste konmuş düz katmanlar; dikiş izleri el işi hissini verir.
    ///
    /// Kullanım: <see cref="CreateMaterial"/> TrainingVisualUtils.CreateMaterial ile aynı imzadadır. Sahne kurulduktan sonra
    /// <see cref="ApplyFeltUVs"/> her parçaya dünya ölçeğinde kutu-izdüşümlü UV verir; böylece 10 m'lik zeminde de 4 cm'lik
    /// fokta da lifler aynı boyda görünür (karakterlerin ~8.5x büyütülmüş keçesiyle aynı ölçek).
    /// </summary>
    public static class FinalOfficeFelt
    {
        /// <summary>Lif dokusunun bir tekrarının dünya boyu (m).</summary>
        public const float TileWorldSize = 0.42f;

        private const int TexSize = 256;
        // Lif dokusunun ortalama parlaklığı; taban renk bununla bölünür ki keçe genel tonu değişmesin.
        private const float AlbedoMean = 0.88f;

        private static Texture2D _fiberAlbedo;
        private static Texture2D _fiberNormal;
        private static float[] _fiberHeight; // normalize (ortalama 0, sapma 1)

        private static readonly HashSet<Material> FeltMaterials = new HashSet<Material>();
        private static readonly Dictionary<Texture2D, Texture2D> FeltifiedCache = new Dictionary<Texture2D, Texture2D>();
        private static readonly Dictionary<(Mesh, int, int, int), Mesh> UvMeshCache = new Dictionary<(Mesh, int, int, int), Mesh>();

        /// <summary>Sahne kurulumunun başında çağrılır (önceki oturumdan kalan malzeme listesini temizler).</summary>
        public static void BeginScene()
        {
            FeltMaterials.Clear();
            EnsureFiber();
        }

        // ------------------------------------------------------------------
        // Malzeme
        // ------------------------------------------------------------------

        /// <summary>
        /// TrainingVisualUtils.CreateMaterial'ın keçe karşılığı. Parlaklık/metal değerleri keçede anlamsızdır: parlak
        /// nesneler yalnızca çok hafif, geniş bir "tüy" ışıltısı alır; metal her zaman 0'dır. Işıma (ekran, lamba) korunur.
        /// </summary>
        public static Material CreateMaterial(
            Color baseColor,
            float smoothness = 0.25f,
            float metallic = 0f,
            Color? emissionColor = null)
        {
            EnsureFiber();
            float sheen = 0.03f + Mathf.Clamp01(smoothness) * 0.07f;
            Material mat = TrainingVisualUtils.CreateMaterial(Tone(baseColor), sheen, 0f, emissionColor);
            ApplyFeltSurface(mat, emissionColor.HasValue);
            FeltMaterials.Add(mat);
            return mat;
        }

        /// <summary>Kendi resmi olan (ekran, fotoğraf, şiir kâğıdı...) malzemeyi kutu-izdüşüm UV'sinden çıkarır.</summary>
        public static void MarkAsPicture(Material mat)
        {
            if (mat == null) return;
            FeltMaterials.Remove(mat);
            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }
        }

        /// <summary>Renk → boyalı yün rengi: saf siyah/beyaz yok, çok hafif tebeşirimsi, doğal yün sıcaklığı.</summary>
        public static Color Tone(Color c)
        {
            float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
            Color k = Color.Lerp(c, new Color(lum, lum, lum), 0.06f);
            k = new Color(0.070f + k.r * 0.86f, 0.064f + k.g * 0.86f, 0.058f + k.b * 0.86f);
            return new Color(
                Mathf.Clamp01(k.r / AlbedoMean),
                Mathf.Clamp01(k.g / AlbedoMean),
                Mathf.Clamp01(k.b / AlbedoMean),
                c.a);
        }

        private static void ApplyFeltSurface(Material mat, bool emissive)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _fiberAlbedo);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", _fiberAlbedo);
            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", _fiberNormal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.85f);
                mat.EnableKeyword("_NORMALMAP");
            }
            // Keçe çevreyi yansıtmaz
            if (mat.HasProperty("_EnvironmentReflections"))
            {
                mat.SetFloat("_EnvironmentReflections", 0f);
                mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            // Işıyan keçe (tavan paneli, uzak pencereler): ışıma da lifli görünsün
            if (emissive && mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", _fiberAlbedo);
        }

        // ------------------------------------------------------------------
        // Resimli dokuları keçe aplikesine çevirme
        // ------------------------------------------------------------------

        /// <summary>
        /// Prosedürel bir resmi (ekran, fotoğraf, çizim...) keçe aplike gibi gösterir: küçük resimler net kenarlı
        /// büyütülür (kesilmiş parçalar), sonra üzerine lif deseni işlenir. Sonuç önbelleğe alınır.
        /// </summary>
        public static Texture2D Feltify(Texture2D src, float strength = 1f)
        {
            if (src == null || !src.isReadable) return src;
            Texture2D cached;
            if (FeltifiedCache.TryGetValue(src, out cached) && cached != null) return cached;
            EnsureFiber();

            int maxSide = Mathf.Max(src.width, src.height);
            int up = Mathf.Clamp(Mathf.CeilToInt(256f / maxSide), 1, 8);
            int w = src.width * up;
            int h = src.height * up;
            Color[] s = src.GetPixels();
            Color[] d = new Color[w * h];
            float amp = 0.07f * strength;
            for (int y = 0; y < h; y++)
            {
                int sy = y / up;
                for (int x = 0; x < w; x++)
                {
                    Color c = s[sy * src.width + x / up];
                    float f = 1f + _fiberHeight[(y % TexSize) * TexSize + (x % TexSize)] * amp;
                    // Lifler rengi hafifçe tebeşirleştirir (açık lif = biraz daha soluk)
                    d[y * w + x] = new Color(
                        Mathf.Clamp01(c.r * f), Mathf.Clamp01(c.g * f), Mathf.Clamp01(c.b * f), c.a);
                }
            }

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.name = src.name + "_Felt";
            tex.wrapMode = src.wrapMode;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            tex.SetPixels(d);
            tex.Apply(true, false);
            FeltifiedCache[src] = tex;
            return tex;
        }

        // ------------------------------------------------------------------
        // Dünya ölçekli UV (lifler her parçada aynı boyda)
        // ------------------------------------------------------------------

        /// <summary>
        /// root altındaki keçe malzemeli her MeshRenderer'a, parçanın gerçek boyutuna göre kutu-izdüşümlü UV'li bir mesh verir.
        /// Aynı mesh + aynı ölçek bir kez üretilir ve paylaşılır.
        /// </summary>
        public static void ApplyFeltUVs(Transform root)
        {
            if (root == null) return;
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (r == null || !FeltMaterials.Contains(r.sharedMaterial)) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;

                Vector3 s = r.transform.lossyScale;
                s = new Vector3(Mathf.Max(Mathf.Abs(s.x), 1e-4f), Mathf.Max(Mathf.Abs(s.y), 1e-4f), Mathf.Max(Mathf.Abs(s.z), 1e-4f));
                var key = (mf.sharedMesh,
                    Mathf.RoundToInt(s.x * 200f), Mathf.RoundToInt(s.y * 200f), Mathf.RoundToInt(s.z * 200f));

                Mesh m;
                if (!UvMeshCache.TryGetValue(key, out m) || m == null)
                {
                    m = BuildBoxProjected(mf.sharedMesh, s);
                    UvMeshCache[key] = m;
                }
                mf.sharedMesh = m;
            }
        }

        private static Mesh BuildBoxProjected(Mesh src, Vector3 scale)
        {
            Vector3[] v = src.vertices;
            Vector3[] n = src.normals;
            Vector2[] uv = new Vector2[v.Length];
            float inv = 1f / TileWorldSize;
            // Her ölçek farklı bir lif bölgesinden başlasın (yan yana parçalar aynı deseni tekrar etmesin)
            float ox = Mathf.Repeat(scale.x * 7.31f + scale.z * 3.17f, 1f);
            float oy = Mathf.Repeat(scale.y * 5.73f + scale.z * 1.91f, 1f);
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = Vector3.Scale(v[i], scale);
                Vector3 nn = n.Length == v.Length
                    ? new Vector3(Mathf.Abs(n[i].x / scale.x), Mathf.Abs(n[i].y / scale.y), Mathf.Abs(n[i].z / scale.z))
                    : Vector3.up;
                Vector2 t;
                if (nn.x >= nn.y && nn.x >= nn.z) t = new Vector2(p.z, p.y);
                else if (nn.y >= nn.z) t = new Vector2(p.x, p.z);
                else t = new Vector2(p.x, p.y);
                uv[i] = t * inv + new Vector2(ox, oy);
            }

            Mesh m = Object.Instantiate(src);
            m.name = src.name + "_FeltUV";
            m.uv = uv;
            m.RecalculateTangents();
            return m;
        }

        // ------------------------------------------------------------------
        // Dikiş izleri (tek mesh'te toplanan kısa iplik parçaları)
        // ------------------------------------------------------------------

        /// <summary>Bir parent'ın yerel uzayında, yüzeyin üstüne düz koşu dikişi (running stitch) çizgileri biriktirir.</summary>
        public class StitchBuilder
        {
            private readonly List<Vector3> _verts = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<int> _tris = new List<int>();
            private readonly float _dash;
            private readonly float _gap;
            private readonly float _width;

            public StitchBuilder(float dash = 0.028f, float gap = 0.020f, float width = 0.0055f)
            {
                _dash = dash;
                _gap = gap;
                _width = width;
            }

            /// <summary>a→b doğrusu boyunca, normal yönündeki yüzeyin hemen üstünde dikiş.</summary>
            public void Line(Vector3 a, Vector3 b, Vector3 normal)
            {
                Vector3 dir = b - a;
                float len = dir.magnitude;
                if (len < 1e-4f) return;
                dir /= len;
                normal = normal.normalized;
                Vector3 side = Vector3.Cross(normal, dir).normalized * (_width * 0.5f);
                Vector3 lift = normal * 0.0025f;
                float step = _dash + _gap;
                int count = Mathf.Max(1, Mathf.FloorToInt((len + _gap) / step));
                float start = (len - (count * step - _gap)) * 0.5f;
                for (int i = 0; i < count; i++)
                {
                    // İplik elle atılmış gibi: boy ve açıda çok küçük oynamalar
                    float jitter = Mathf.Sin(i * 12.9898f + a.x * 78.233f) * 0.5f;
                    float d0 = start + i * step;
                    Vector3 p0 = a + dir * d0 + lift;
                    Vector3 p1 = a + dir * (d0 + _dash * (0.9f + 0.2f * jitter)) + lift;
                    Vector3 wob = side * (0.25f * jitter);
                    AddQuad(p0 - side + wob, p0 + side + wob, p1 + side - wob, p1 - side - wob, normal);
                }
            }

            /// <summary>Dikdörtgen bir yüzeyin kenarından içe doğru inset kadar girerek çevre dikişi.</summary>
            public void Rect(Vector3 center, Vector3 right, Vector3 up, Vector3 normal, float width, float height, float inset)
            {
                right = right.normalized;
                up = up.normalized;
                float hw = width * 0.5f - inset;
                float hh = height * 0.5f - inset;
                Vector3 bl = center - right * hw - up * hh;
                Vector3 br = center + right * hw - up * hh;
                Vector3 tr = center + right * hw + up * hh;
                Vector3 tl = center - right * hw + up * hh;
                Line(bl, br, normal);
                Line(br, tr, normal);
                Line(tr, tl, normal);
                Line(tl, bl, normal);
            }

            private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                // Ön yüz normal yönüne baksın
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f)
                {
                    Vector3 t = b; b = d; d = t;
                }
                int i0 = _verts.Count;
                _verts.Add(a); _verts.Add(b); _verts.Add(c); _verts.Add(d);
                for (int k = 0; k < 4; k++) _normals.Add(normal);
                _tris.Add(i0); _tris.Add(i0 + 1); _tris.Add(i0 + 2);
                _tris.Add(i0); _tris.Add(i0 + 2); _tris.Add(i0 + 3);
            }

            public GameObject Build(string name, Transform parent, Color thread)
            {
                if (_verts.Count == 0) return null;
                Mesh mesh = new Mesh();
                mesh.name = name;
                if (_verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(_verts);
                mesh.SetNormals(_normals);
                mesh.SetTriangles(_tris, 0);
                mesh.RecalculateBounds();

                GameObject go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                Material threadMat = TrainingVisualUtils.CreateMaterial(Tone(thread), 0.12f);
                mr.sharedMaterial = threadMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return go;
            }
        }

        // ------------------------------------------------------------------
        // Lif dokusu üretimi (döşenebilir, 256x256)
        // ------------------------------------------------------------------

        private static void EnsureFiber()
        {
            if (_fiberAlbedo != null && _fiberNormal != null && _fiberHeight != null) return;

            const int n = TexSize;
            float[] h = new float[n * n];
            System.Random rng = new System.Random(1203);

            // 1) Keçenin yoğun/seyrek bölgeleri: iki oktav döşenebilir benek
            AddTileableNoise(h, n, 6, 0.55f, rng);
            AddTileableNoise(h, n, 24, 0.35f, rng);

            // 2) Kısa, kıvrık lifler. Açık lifler (yüzeye çıkan tüyler) koyulardan biraz daha uzun ve belirgin.
            for (int i = 0; i < 6400; i++)
            {
                float x = (float)rng.NextDouble() * n;
                float y = (float)rng.NextDouble() * n;
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float curve = ((float)rng.NextDouble() - 0.5f) * 0.32f;
                bool light = rng.NextDouble() < 0.58;
                float len = light ? 6f + (float)rng.NextDouble() * 16f : 4f + (float)rng.NextDouble() * 9f;
                float v = (light ? 1f : -0.8f) * (0.45f + (float)rng.NextDouble() * 0.75f);
                int steps = Mathf.CeilToInt(len * 1.6f);
                for (int s = 0; s < steps; s++)
                {
                    x += Mathf.Cos(ang) * 0.62f;
                    y += Mathf.Sin(ang) * 0.62f;
                    ang += curve;
                    Plot(h, n, x, y, v);
                }
            }

            // 3) Normalize (ortalama 0, sapma 1)
            double sum = 0;
            for (int i = 0; i < h.Length; i++) sum += h[i];
            float mean = (float)(sum / h.Length);
            double var = 0;
            for (int i = 0; i < h.Length; i++) { float dv = h[i] - mean; var += dv * dv; }
            float std = Mathf.Max(1e-4f, Mathf.Sqrt((float)(var / h.Length)));
            for (int i = 0; i < h.Length; i++) h[i] = Mathf.Clamp((h[i] - mean) / std, -3.2f, 3.2f);
            _fiberHeight = h;

            // 4) Albedo: gri çarpan (renk malzemenin _BaseColor'ından gelir)
            Color[] alb = new Color[n * n];
            for (int i = 0; i < h.Length; i++)
            {
                float a = Mathf.Clamp(AlbedoMean + h[i] * 0.062f, 0.64f, 1f);
                alb[i] = new Color(a, a, a, 1f);
            }
            _fiberAlbedo = new Texture2D(n, n, TextureFormat.RGBA32, true);
            _fiberAlbedo.name = "FeltFiber_Albedo";
            _fiberAlbedo.wrapMode = TextureWrapMode.Repeat;
            _fiberAlbedo.filterMode = FilterMode.Trilinear;
            _fiberAlbedo.anisoLevel = 4;
            _fiberAlbedo.SetPixels(alb);
            _fiberAlbedo.Apply(true, false);

            // 5) Normal: lif kabartısı (yükseklikten Sobel türevi). Doğrusal (linear) doku, RG = XY.
            Color[] nor = new Color[n * n];
            const float bump = 0.22f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float l = h[y * n + (x + n - 1) % n];
                    float r = h[y * n + (x + 1) % n];
                    float dn = h[((y + n - 1) % n) * n + x];
                    float up = h[((y + 1) % n) * n + x];
                    Vector3 nv = new Vector3((l - r) * bump, (dn - up) * bump, 1f).normalized;
                    nor[y * n + x] = new Color(nv.x * 0.5f + 0.5f, nv.y * 0.5f + 0.5f, nv.z * 0.5f + 0.5f, 1f);
                }
            }
            _fiberNormal = new Texture2D(n, n, TextureFormat.RGBA32, true, true);
            _fiberNormal.name = "FeltFiber_Normal";
            _fiberNormal.wrapMode = TextureWrapMode.Repeat;
            _fiberNormal.filterMode = FilterMode.Trilinear;
            _fiberNormal.anisoLevel = 4;
            _fiberNormal.SetPixels(nor);
            _fiberNormal.Apply(true, false);
        }

        private static void Plot(float[] h, int n, float x, float y, float v)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            Add(h, n, ix, iy, v * (1f - fx) * (1f - fy));
            Add(h, n, ix + 1, iy, v * fx * (1f - fy));
            Add(h, n, ix, iy + 1, v * (1f - fx) * fy);
            Add(h, n, ix + 1, iy + 1, v * fx * fy);
        }

        private static void Add(float[] h, int n, int x, int y, float v)
        {
            x = ((x % n) + n) % n;
            y = ((y % n) + n) % n;
            h[y * n + x] += v;
        }

        private static void AddTileableNoise(float[] h, int n, int cells, float amp, System.Random rng)
        {
            float[] g = new float[cells * cells];
            for (int i = 0; i < g.Length; i++) g[i] = (float)rng.NextDouble() * 2f - 1f;
            float cellSize = (float)n / cells;
            for (int y = 0; y < n; y++)
            {
                float gy = y / cellSize;
                int y0 = Mathf.FloorToInt(gy);
                float ty = gy - y0;
                ty = ty * ty * (3f - 2f * ty);
                int ya = y0 % cells;
                int yb = (y0 + 1) % cells;
                for (int x = 0; x < n; x++)
                {
                    float gx = x / cellSize;
                    int x0 = Mathf.FloorToInt(gx);
                    float tx = gx - x0;
                    tx = tx * tx * (3f - 2f * tx);
                    int xa = x0 % cells;
                    int xb = (x0 + 1) % cells;
                    float top = Mathf.Lerp(g[ya * cells + xa], g[ya * cells + xb], tx);
                    float bot = Mathf.Lerp(g[yb * cells + xa], g[yb * cells + xb], tx);
                    h[y * n + x] += Mathf.Lerp(top, bot, ty) * amp;
                }
            }
        }
    }
}
