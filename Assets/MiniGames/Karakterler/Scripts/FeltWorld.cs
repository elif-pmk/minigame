using System.Collections.Generic;
using Game.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Karakterler
{
    /// <summary>
    /// Bütün bölümler için ortak KEÇE DİORAMA kütüphanesi (Final ofisinde denenen FinalOfficeFelt'in genel hâli).
    ///
    /// Keçe kuralları (fotoğraflanan keçe karakterlerden):
    ///  - Tamamen mat: parlama / yansıma / metal yok; ışık lif yüzeyinde yumuşakça dağılır.
    ///  - Yüzeyde kısa kıvrık lifler + hafif benek (açık lifler koyulardan biraz daha belirgin).
    ///  - Renkler boyalı yün rengi: saf siyah/beyaz yok (siyah = kömür grisi, beyaz = krem), hafif tebeşirimsi, hafif sıcak.
    ///  - Parçalar kesilip üst üste konmuş düz katmanlar; dikiş izleri el işi hissi verir.
    ///
    /// İki kullanım yolu:
    ///  1) Yeni malzeme: <see cref="CreateMaterial"/> (TrainingVisualUtils.CreateMaterial ile aynı imza).
    ///  2) Hazır sahneyi toptan çevirme: sahne kurulduktan SONRA <see cref="FeltifyHierarchy"/> /
    ///     <see cref="FeltifyScene"/>. Her Renderer'ın malzemeleri keçe kopyalarıyla değiştirilir (asset malzemeleri
    ///     asla yerinde değiştirilmez), sonra parçalara dünya ölçekli UV verilir (lifler her parçada aynı boyda).
    ///
    /// Sahneye özel ayar (renk paleti, ışık, gökyüzü, post-process, dikişler) her bölümün kendi klasöründe yapılır.
    /// Bu dosya ortak: değiştirmeden önce Yağmur'la konuşun.
    /// </summary>
    public static class FeltWorld
    {
        /// <summary>Lif dokusunun bir tekrarının dünya boyu (m).</summary>
        public const float TileWorldSize = 0.42f;

        private const int TexSize = 256;
        private const float AlbedoMean = 0.88f;

        private static Texture2D _fiberAlbedo;
        private static Texture2D _fiberNormal;
        private static float[] _fiberHeight;

        private static readonly HashSet<Material> FeltMaterials = new HashSet<Material>();     // lif dokulu, kutu-UV alacak
        private static readonly HashSet<Material> Converted = new HashSet<Material>();         // FeltWorld'ün ürettiği her şey
        private static readonly Dictionary<Material, Material> ConvertCache = new Dictionary<Material, Material>();
        private static readonly Dictionary<Texture2D, Texture2D> FeltifiedCache = new Dictionary<Texture2D, Texture2D>();
        private static readonly Dictionary<(Mesh, int, int, int), Mesh> UvMeshCache = new Dictionary<(Mesh, int, int, int), Mesh>();

        /// <summary>Toptan çevirme ayarları.</summary>
        public class Options
        {
            /// <summary>Ek doygunluk azaltma (0 = Tone'un kendi %6'sı, 0.1 = biraz daha soluk).</summary>
            public float extraDesaturate = 0f;
            /// <summary>Renk çarpanı (sahnenin genel tonu, ör. gece için hafif mavi).</summary>
            public Color tint = Color.white;
            /// <summary>Saydam malzemelere (su, cam, sis) dokunma (yalnızca rengini yumuşat).</summary>
            public bool keepTransparent = true;
            /// <summary>Dokulu malzemelerin resmini keçe aplikeye çevir (okunabilir dokular).</summary>
            public bool feltifyTextures = true;
            /// <summary>Lif normal haritası kabartı gücü.</summary>
            public float bumpScale = 0.85f;
            /// <summary>Bu Transform'ların altındakilere dokunma (ör. HUD dünyası, el silahı, özel efekt).</summary>
            public List<Transform> skipRoots = new List<Transform>();
            /// <summary>Adı bu parçalardan birini içeren malzemelere dokunma (büyük/küçük harf duyarsız).</summary>
            public List<string> skipMaterialNames = new List<string>();
            /// <summary>Malzeme bazlı karar: false dönerse malzeme olduğu gibi kalır.</summary>
            public System.Func<Renderer, Material, bool> filter;
        }

        /// <summary>Sahne kurulumunun başında çağrılabilir (önceki sahneden kalan önbellekleri boşaltır).</summary>
        public static void BeginScene()
        {
            FeltMaterials.Clear();
            Converted.Clear();
            ConvertCache.Clear();
            UvMeshCache.Clear();
            EnsureFiber();
        }

        public static Texture2D FiberAlbedo { get { EnsureFiber(); return _fiberAlbedo; } }
        public static Texture2D FiberNormal { get { EnsureFiber(); return _fiberNormal; } }

        // ------------------------------------------------------------------
        // Malzeme
        // ------------------------------------------------------------------

        /// <summary>TrainingVisualUtils.CreateMaterial'ın keçe karşılığı (metal hep 0, parlaklık yalnızca hafif tüy ışıltısı).</summary>
        public static Material CreateMaterial(Color baseColor, float smoothness = 0.25f, float metallic = 0f,
            Color? emissionColor = null)
        {
            EnsureFiber();
            Material mat = TrainingVisualUtils.CreateMaterial(Tone(baseColor), Sheen(smoothness), 0f, emissionColor);
            ApplyFeltSurface(mat, emissionColor.HasValue, 0.85f);
            FeltMaterials.Add(mat);
            Converted.Add(mat);
            return mat;
        }

        /// <summary>Kendi resmi olan (tablo, harita, yazı) malzemeyi kutu-UV'den çıkarır ve lif kabartısını kaldırır.</summary>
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

        public static bool IsFelt(Material mat) { return mat != null && Converted.Contains(mat); }

        /// <summary>Renk → boyalı yün rengi: saf siyah/beyaz yok, çok hafif tebeşirimsi, doğal yün sıcaklığı.</summary>
        public static Color Tone(Color c) { return Tone(c, 0f, true); }

        private static Color Tone(Color c, float extraDesat, bool forFiber)
        {
            float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
            Color k = Color.Lerp(c, new Color(lum, lum, lum), 0.06f + extraDesat);
            k = new Color(0.070f + k.r * 0.86f, 0.064f + k.g * 0.86f, 0.058f + k.b * 0.86f);
            float div = forFiber ? AlbedoMean : 1f;
            return new Color(Mathf.Clamp01(k.r / div), Mathf.Clamp01(k.g / div), Mathf.Clamp01(k.b / div), c.a);
        }

        private static float Sheen(float smoothness) { return 0.03f + Mathf.Clamp01(smoothness) * 0.07f; }

        private static void ApplyFeltSurface(Material mat, bool emissive, float bumpScale)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _fiberAlbedo);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", _fiberAlbedo);
            if (mat.HasProperty("_BaseMap")) { mat.SetTextureScale("_BaseMap", Vector2.one); mat.SetTextureOffset("_BaseMap", Vector2.zero); }
            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", _fiberNormal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            Matte(mat);
            if (emissive && mat.HasProperty("_EmissionMap") && mat.GetTexture("_EmissionMap") == null)
                mat.SetTexture("_EmissionMap", _fiberAlbedo);
        }

        private static void Matte(Material mat)
        {
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_MetallicGlossMap")) { mat.SetTexture("_MetallicGlossMap", null); mat.DisableKeyword("_METALLICSPECGLOSSMAP"); }
            if (mat.HasProperty("_EnvironmentReflections"))
            {
                mat.SetFloat("_EnvironmentReflections", 0f);
                mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            if (mat.HasProperty("_SpecularHighlights"))
            {
                mat.SetFloat("_SpecularHighlights", 0f);
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
        }

        // ------------------------------------------------------------------
        // Hazır sahneyi toptan keçeye çevirme
        // ------------------------------------------------------------------

        /// <summary>Etkin sahnedeki bütün kök nesneleri keçeye çevirir (sahne kurulduktan sonra çağır).</summary>
        public static void FeltifyScene(Options opt = null)
        {
            UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (GameObject go in s.GetRootGameObjects()) FeltifyHierarchy(go.transform, opt);
        }

        /// <summary>
        /// root altındaki MeshRenderer / SkinnedMeshRenderer'ların malzemelerini keçe kopyalarıyla değiştirir ve
        /// lif dokulu parçalara dünya ölçekli UV verir. Sprite'lar (keçe karakterler), parçacıklar, çizgiler, TMP yazıları
        /// ve zaten keçe olan malzemeler atlanır. Birden çok kez çağrılabilir (sonradan doğan nesneler için).
        /// </summary>
        public static void FeltifyHierarchy(Transform root, Options opt = null)
        {
            if (root == null) return;
            if (opt == null) opt = new Options();
            EnsureFiber();
            Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null) continue;
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (IsSkipped(r.transform, opt)) continue;
                if (r.GetComponent("TMP_Text") != null || r.GetComponent("TextMeshPro") != null) continue;

                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null || Converted.Contains(src)) continue;
                    if (opt.filter != null && !opt.filter(r, src)) continue;
                    if (NameSkipped(src, opt)) continue;
                    Material felt = ConvertMaterial(src, opt);
                    if (felt != null && felt != src) { mats[m] = felt; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
            ApplyFeltUVs(root);
        }

        private static bool IsSkipped(Transform t, Options opt)
        {
            for (int i = 0; i < opt.skipRoots.Count; i++)
                if (opt.skipRoots[i] != null && t.IsChildOf(opt.skipRoots[i])) return true;
            return false;
        }

        private static bool NameSkipped(Material m, Options opt)
        {
            if (opt.skipMaterialNames.Count == 0) return false;
            string n = m.name.ToLowerInvariant();
            for (int i = 0; i < opt.skipMaterialNames.Count; i++)
                if (!string.IsNullOrEmpty(opt.skipMaterialNames[i]) && n.Contains(opt.skipMaterialNames[i].ToLowerInvariant())) return true;
            return false;
        }

        /// <summary>Tek malzemenin keçe kopyası (önbellekli). Desteklenmeyen shader'larda null döner.</summary>
        public static Material ConvertMaterial(Material src, Options opt = null)
        {
            if (src == null) return null;
            if (Converted.Contains(src)) return src;
            Material cached;
            if (ConvertCache.TryGetValue(src, out cached) && cached != null) return cached;
            if (opt == null) opt = new Options();
            EnsureFiber();

            string shader = src.shader != null ? src.shader.name : string.Empty;
            bool lit = shader.Contains("Universal Render Pipeline/Lit") || shader.Contains("Universal Render Pipeline/Simple Lit")
                       || shader.Contains("Universal Render Pipeline/Complex Lit") || shader == "Standard";
            bool unlit = shader.Contains("Universal Render Pipeline/Unlit");
            if (!lit && !unlit) { ConvertCache[src] = src; return src; }   // özel shader (su, sis, skybox, UI...) olduğu gibi

            bool transparent = (src.HasProperty("_Surface") && src.GetFloat("_Surface") > 0.5f)
                               || src.renderQueue >= (int)RenderQueue.Transparent;

            Material mat = new Material(src);
            mat.name = src.name + "_Kece";
            Color baseCol = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor")
                : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
            baseCol = new Color(baseCol.r * opt.tint.r, baseCol.g * opt.tint.g, baseCol.b * opt.tint.b, baseCol.a);
            Texture tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap")
                : (src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null);

            if (transparent && opt.keepTransparent)
            {
                SetBase(mat, Tone(baseCol, opt.extraDesaturate, false));
                Matte(mat);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Min(mat.GetFloat("_Smoothness"), 0.3f));
            }
            else if (tex == null)
            {
                // düz renkli parça → lifli keçe
                SetBase(mat, Tone(baseCol, opt.extraDesaturate, true));
                if (lit)
                {
                    float sm = mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0.25f;
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Sheen(sm));
                    bool emissive = mat.IsKeywordEnabled("_EMISSION");
                    ApplyFeltSurface(mat, emissive, opt.bumpScale);
                }
                else
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _fiberAlbedo);
                }
                FeltMaterials.Add(mat);
            }
            else
            {
                // resimli parça → keçe aplike (kendi UV'si korunur)
                SetBase(mat, Tone(baseCol, opt.extraDesaturate, false));
                Texture2D t2 = tex as Texture2D;
                if (opt.feltifyTextures && t2 != null && t2.isReadable)
                {
                    Texture2D ft = Feltify(t2);
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", ft);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", ft);
                    if (mat.HasProperty("_EmissionMap") && mat.GetTexture("_EmissionMap") == tex) mat.SetTexture("_EmissionMap", ft);
                }
                if (lit)
                {
                    float sm = mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0.25f;
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Sheen(sm));
                    Matte(mat);
                    // kendi normal haritası yoksa lif kabartısı (resmin UV ölçeğinde) ver
                    if (mat.HasProperty("_BumpMap") && mat.GetTexture("_BumpMap") == null)
                    {
                        mat.SetTexture("_BumpMap", _fiberNormal);
                        if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", opt.bumpScale * 0.5f);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                }
            }

            Converted.Add(mat);
            ConvertCache[src] = mat;
            return mat;
        }

        private static void SetBase(Material mat, Color c)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        }

        // ------------------------------------------------------------------
        // Resimli dokular → keçe aplike
        // ------------------------------------------------------------------

        /// <summary>Prosedürel resmi keçe aplike gibi gösterir: küçük resim net kenarlı büyütülür, üstüne lif deseni işlenir.</summary>
        public static Texture2D Feltify(Texture2D src, float strength = 1f)
        {
            if (src == null || !src.isReadable) return src;
            Texture2D cached;
            if (FeltifiedCache.TryGetValue(src, out cached) && cached != null) return cached;
            EnsureFiber();

            int maxSide = Mathf.Max(src.width, src.height);
            if (maxSide > 1024) { FeltifiedCache[src] = src; return src; }   // büyük resimler (fotoğraf/atlas) olduğu gibi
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
                    d[y * w + x] = new Color(Mathf.Clamp01(c.r * f), Mathf.Clamp01(c.g * f), Mathf.Clamp01(c.b * f), c.a);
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

        /// <summary>
        /// Katmanlı keçe gökyüzü / uzak manzara dokusu: alttan üste düz renk katmanları, makasla kesilmiş tırtıllı (yarım daire)
        /// kenarlar ve her katmanın altına düşen ince kalınlık gölgesi. layerColors[0] en alttaki (ufuk/tepeler) katman.
        /// </summary>
        /// <param name="layerColors">Alttan üste katman renkleri.</param>
        /// <param name="layerStart">Her katmanın başladığı v (0..1), artan sırada; ilk değer 0.</param>
        /// <param name="scallopAmp">Kenar tırtıl yüksekliği (v cinsinden, ör. 0.03). 0 = düz kesim.</param>
        /// <param name="scallopFreq">Kenar boyunca yarım daire sayısı/2.</param>
        public static Texture2D CreateLayeredFeltTexture(Color[] layerColors, float[] layerStart, float[] scallopAmp,
            float[] scallopFreq, int width = 512, int height = 256, int seed = 7)
        {
            int n = layerColors.Length;
            Color[] px = new Color[width * height];
            float[] edge = new float[n];
            float shadowV = 3f / height;
            System.Random rng = new System.Random(seed);
            float[] phase = new float[n];
            for (int i = 0; i < n; i++) phase[i] = (float)rng.NextDouble() * 6.28f;
            for (int x = 0; x < width; x++)
            {
                float u = (float)x / width;
                for (int i = 0; i < n; i++)
                {
                    float amp = scallopAmp != null && i < scallopAmp.Length ? scallopAmp[i] : 0f;
                    float fr = scallopFreq != null && i < scallopFreq.Length ? scallopFreq[i] : 4f;
                    float sc = Mathf.Abs(Mathf.Sin(u * Mathf.PI * fr * 2f + phase[i]));
                    float wob = Mathf.Sin(u * 61f + i * 3.7f) * 0.004f;
                    edge[i] = layerStart[i] + sc * amp + (i > 0 ? wob : 0f);
                }
                for (int y = 0; y < height; y++)
                {
                    float v = (float)y / (height - 1);
                    int layer = 0;
                    for (int i = n - 1; i >= 0; i--) if (v >= edge[i]) { layer = i; break; }
                    Color c = Tone(layerColors[layer], 0f, false);
                    if (layer + 1 < n)
                    {
                        float dd = edge[layer + 1] - v;
                        if (dd >= 0f && dd < shadowV) c *= Mathf.Lerp(0.78f, 0.95f, dd / shadowV);
                    }
                    c.a = 1f;
                    px[y * width + x] = c;
                }
            }
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.name = "FeltLayers";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels(px);
            tex.Apply();
            return Feltify(tex, 0.8f);
        }

        // ------------------------------------------------------------------
        // Dünya ölçekli UV
        // ------------------------------------------------------------------

        /// <summary>root altındaki lif dokulu (keçe) MeshRenderer'lara parçanın gerçek boyutuna göre kutu-izdüşümlü UV verir.</summary>
        public static void ApplyFeltUVs(Transform root)
        {
            if (root == null) return;
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (r == null) continue;
                Material[] ms = r.sharedMaterials;
                if (ms.Length == 0) continue;
                bool all = true;
                for (int k = 0; k < ms.Length; k++) if (ms[k] == null || !FeltMaterials.Contains(ms[k])) { all = false; break; }
                if (!all) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                if (mf.sharedMesh.name.EndsWith("_FeltUV")) continue;

                Vector3 s = r.transform.lossyScale;
                s = new Vector3(Mathf.Max(Mathf.Abs(s.x), 1e-4f), Mathf.Max(Mathf.Abs(s.y), 1e-4f), Mathf.Max(Mathf.Abs(s.z), 1e-4f));
                var key = (mf.sharedMesh, Mathf.RoundToInt(s.x * 200f), Mathf.RoundToInt(s.y * 200f), Mathf.RoundToInt(s.z * 200f));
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
            if (n.Length == v.Length) m.RecalculateTangents();
            return m;
        }

        // ------------------------------------------------------------------
        // Işık / atmosfer yardımcıları
        // ------------------------------------------------------------------

        /// <summary>
        /// Keçe diorama ışığı: sahnedeki ışıkların gölgesini yumuşatır (keçe sert gölge vermez), yansıma yoğunluğunu
        /// düşürür. Yoğunluk/renk sahneye özeldir; burada yalnızca keçeye uymayan sert değerler törpülenir.
        /// </summary>
        public static void SoftenLights(float shadowStrength = 0.55f, float reflectionIntensity = 0.08f)
        {
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (l == null || l.shadows == LightShadows.None) continue;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = Mathf.Min(l.shadowStrength, shadowStrength);
            }
            RenderSettings.reflectionIntensity = Mathf.Min(RenderSettings.reflectionIntensity, reflectionIntensity);
        }

        // ------------------------------------------------------------------
        // Dikiş izleri
        // ------------------------------------------------------------------

        /// <summary>Bir parent'ın yerel uzayında yüzeyin üstüne düz koşu dikişi (running stitch) biriktirir; tek mesh.</summary>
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

            public int Count { get { return _verts.Count / 4; } }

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
                    float jitter = Mathf.Sin(i * 12.9898f + a.x * 78.233f) * 0.5f;
                    float d0 = start + i * step;
                    Vector3 p0 = a + dir * d0 + lift;
                    Vector3 p1 = a + dir * (d0 + _dash * (0.9f + 0.2f * jitter)) + lift;
                    Vector3 wob = side * (0.25f * jitter);
                    AddQuad(p0 - side + wob, p0 + side + wob, p1 + side - wob, p1 - side - wob, normal);
                }
            }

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

            /// <summary>Daire çevresi dikişi (ör. yuvarlak kilim, kalkan).</summary>
            public void Circle(Vector3 center, Vector3 right, Vector3 up, Vector3 normal, float radius, int segments = 32)
            {
                right = right.normalized;
                up = up.normalized;
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segments;
                    float a1 = (i + 1) * Mathf.PI * 2f / segments;
                    Line(center + (right * Mathf.Cos(a0) + up * Mathf.Sin(a0)) * radius,
                        center + (right * Mathf.Cos(a1) + up * Mathf.Sin(a1)) * radius, normal);
                }
            }

            private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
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
                if (_verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_verts);
                mesh.SetNormals(_normals);
                mesh.SetTriangles(_tris, 0);
                mesh.RecalculateBounds();

                GameObject go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                Material threadMat = TrainingVisualUtils.CreateMaterial(Tone(thread, 0f, false), 0.12f);
                Matte(threadMat);
                Converted.Add(threadMat);
                mr.sharedMaterial = threadMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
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
            AddTileableNoise(h, n, 6, 0.55f, rng);
            AddTileableNoise(h, n, 24, 0.35f, rng);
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
            double sum = 0;
            for (int i = 0; i < h.Length; i++) sum += h[i];
            float mean = (float)(sum / h.Length);
            double var = 0;
            for (int i = 0; i < h.Length; i++) { float dv = h[i] - mean; var += dv * dv; }
            float std = Mathf.Max(1e-4f, Mathf.Sqrt((float)(var / h.Length)));
            for (int i = 0; i < h.Length; i++) h[i] = Mathf.Clamp((h[i] - mean) / std, -3.2f, 3.2f);
            _fiberHeight = h;

            Color[] alb = new Color[n * n];
            for (int i = 0; i < h.Length; i++)
            {
                float a = Mathf.Clamp(AlbedoMean + h[i] * 0.062f, 0.64f, 1f);
                alb[i] = new Color(a, a, a, 1f);
            }
            _fiberAlbedo = new Texture2D(n, n, TextureFormat.RGBA32, true);
            _fiberAlbedo.name = "FeltWorld_FiberAlbedo";
            _fiberAlbedo.wrapMode = TextureWrapMode.Repeat;
            _fiberAlbedo.filterMode = FilterMode.Trilinear;
            _fiberAlbedo.anisoLevel = 4;
            _fiberAlbedo.SetPixels(alb);
            _fiberAlbedo.Apply(true, false);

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
            _fiberNormal.name = "FeltWorld_FiberNormal";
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
