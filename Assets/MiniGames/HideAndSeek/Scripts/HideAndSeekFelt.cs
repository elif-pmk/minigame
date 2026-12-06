using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniGames.HideAndSeek
{
    /// <summary>
    /// Sahneye özel KEÇE DİORAMA yardımcıları (ortak FeltWorld kütüphanesinin üstünde).
    ///  - Blender mekânlarının ayrıntı dokuları (wood_albedo, stone_albedo…) çıkarılır; parça düz renkli keçe olur.
    ///    Mekân mesh'leri okunamaz (Read/Write kapalı) ama UV'leri dünya ölçeğindedir (1 UV = 1 m): lif dokusu
    ///    tiling ile keçe ölçeğine (0.42 m) getirilir.
    ///  - Yeşiller hafifçe zeytin/adaçayı yününe çekilir (sahne yeşile kaçmasın).
    ///  - Post-process (Volume) keçe değerlerine ayarlanır, katmanlı keçe gökyüzü "davulu" kurulur, dikiş izleri eklenir.
    /// </summary>
    public static class HideAndSeekFelt
    {
        private static readonly Dictionary<Material, Material> Stripped = new Dictionary<Material, Material>();
        private static readonly HashSet<Material> Harmonized = new HashSet<Material>();

        public static void BeginScene()
        {
            Stripped.Clear();
            Harmonized.Clear();
            FeltWorld.BeginScene();
        }

        // ------------------------------------------------------------------
        // Toptan keçeye çevirme
        // ------------------------------------------------------------------

        public static void FeltifyScene(FeltWorld.Options opt, float greenCalm)
        {
            UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (GameObject go in s.GetRootGameObjects()) Feltify(go.transform, opt, greenCalm);
        }

        public static void Feltify(Transform root, FeltWorld.Options opt, float greenCalm)
        {
            if (root == null) return;
            if (opt == null) opt = new FeltWorld.Options();
            StripLocationDetail(root, opt);
            FeltWorld.FeltifyHierarchy(root, opt);
            PostProcessMaterials(root, greenCalm);
        }

        private static void StripLocationDetail(Transform root, FeltWorld.Options opt)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (Skipped(r.transform, opt)) continue;
                Material[] ms = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null || NameSkipped(ms[i], opt)) continue;
                    Material s = StripDetail(ms[i]);
                    if (s != ms[i]) { ms[i] = s; changed = true; }
                }
                if (changed) r.sharedMaterials = ms;
            }
        }

        private static bool Skipped(Transform t, FeltWorld.Options opt)
        {
            for (int i = 0; i < opt.skipRoots.Count; i++)
                if (opt.skipRoots[i] != null && t.IsChildOf(opt.skipRoots[i])) return true;
            return false;
        }

        private static bool NameSkipped(Material m, FeltWorld.Options opt)
        {
            string n = m.name.ToLowerInvariant();
            for (int i = 0; i < opt.skipMaterialNames.Count; i++)
                if (!string.IsNullOrEmpty(opt.skipMaterialNames[i]) && n.Contains(opt.skipMaterialNames[i].ToLowerInvariant())) return true;
            return false;
        }

        /// <summary>Mekân ayrıntı dokusu (…_albedo) taşıyan malzemenin dokusuz kopyası: FeltWorld onu lifli keçe yapar.</summary>
        private static Material StripDetail(Material src)
        {
            if (FeltWorld.IsFelt(src)) return src;
            Material cached;
            if (Stripped.TryGetValue(src, out cached)) return cached;
            Material result = src;
            Texture t = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
            if (t != null && t.name.EndsWith("_albedo"))
            {
                result = new Material(src);
                result.name = src.name;
                result.SetTexture("_BaseMap", null);
                result.SetTextureScale("_BaseMap", Vector2.one);
                if (result.HasProperty("_MainTex")) result.SetTexture("_MainTex", null);
                if (result.HasProperty("_BumpMap"))
                {
                    result.SetTexture("_BumpMap", null);
                    result.DisableKeyword("_NORMALMAP");
                }
            }
            Stripped[src] = result;
            return result;
        }

        private static void PostProcessMaterials(Transform root, float greenCalm)
        {
            HashSet<Material> boxed = new HashSet<Material>();
            HashSet<Material> meter = new HashSet<Material>();
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                bool box = mf.sharedMesh.name.EndsWith("_FeltUV") || mf.sharedMesh.isReadable;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || !FeltWorld.IsFelt(m)) continue;
                    if (Harmonized.Add(m)) Harmonize(m, greenCalm);
                    if (!m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") != FeltWorld.FiberAlbedo) continue;
                    if (box) boxed.Add(m); else meter.Add(m);
                }
            }
            Vector2 k = Vector2.one / FeltWorld.TileWorldSize;
            foreach (Material m in meter)
                if (!boxed.Contains(m)) m.SetTextureScale("_BaseMap", k);
        }

        /// <summary>Yeşilleri biraz zeytin/adaçayı yününe çeker ve doygunluğunu kırar.</summary>
        private static void Harmonize(Material m, float greenCalm)
        {
            if (greenCalm <= 0f) return;
            string prop = m.HasProperty("_BaseColor") ? "_BaseColor" : (m.HasProperty("_Color") ? "_Color" : null);
            if (prop == null) return;
            Color c = m.GetColor(prop);
            float h, s, v;
            Color.RGBToHSV(c, out h, out s, out v);
            if (h < 0.18f || h > 0.48f || s < 0.1f) return;
            float w = Mathf.InverseLerp(0.18f, 0.23f, h) * (1f - Mathf.InverseLerp(0.43f, 0.48f, h));
            h = Mathf.Lerp(h, 0.22f, 0.3f * greenCalm * w);
            s *= 1f - 0.2f * greenCalm * w;
            Color o = Color.HSVToRGB(h, s, v);
            o.a = c.a;
            m.SetColor(prop, o);
        }

        // ------------------------------------------------------------------
        // Işık / post-process
        // ------------------------------------------------------------------

        /// <summary>Üç tonlu ortam (alt yüzler keçede çok kararmasın diye zemin payı biraz yüksek).</summary>
        public static void Ambient(Color mid, float skyBoost, float groundScale)
        {
            LocationAtmosphere.SetAmbient(mid, skyBoost, groundScale);
        }

        public static void TunePostFx(Volume v, float saturation, float contrast, float vignette, float bloom, Color tint)
        {
            if (v == null || v.sharedProfile == null) return;
            VolumeProfile p = v.sharedProfile;
            ColorAdjustments ca;
            if (!p.TryGet(out ca)) ca = p.Add<ColorAdjustments>();
            ca.saturation.Override(saturation);
            ca.contrast.Override(contrast);
            if (tint.a > 0f && tint != Color.white) ca.colorFilter.Override(tint);
            Vignette vg;
            if (!p.TryGet(out vg)) vg = p.Add<Vignette>();
            vg.intensity.Override(vignette);
            vg.smoothness.Override(0.45f);
            Bloom b;
            if (!p.TryGet(out b))
            {
                b = p.Add<Bloom>();
                b.threshold.Override(1f);
                b.scatter.Override(0.62f);
            }
            b.intensity.Override(bloom);
        }

        /// <summary>Keçe dokusunun düz (lifsiz) karşılığı: kamera arka planı / ışıyan renkler için.</summary>
        public static Color FlatTone(Color c)
        {
            float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
            Color k = Color.Lerp(c, new Color(lum, lum, lum), 0.06f);
            return new Color(0.070f + k.r * 0.86f, 0.064f + k.g * 0.86f, 0.058f + k.b * 0.86f, 1f);
        }

        private static float Lum(Color c) { return c.r * 0.299f + c.g * 0.587f + c.b * 0.114f; }

        // ------------------------------------------------------------------
        // Katmanlı keçe gökyüzü davulu
        // ------------------------------------------------------------------

        /// <summary>Renderer'ların birleşik sınırı (gökyüzü davulunun boyu için).</summary>
        public static Bounds AreaBounds(Transform root)
        {
            Bounds b = new Bounds(root != null ? root.position : Vector3.zero, Vector3.one * 10f);
            if (root == null) return b;
            bool any = false;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer)) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>
        /// Sahneyi saran katmanlı keçe gökyüzü: alttan yakın tepeler, uzak tepeler, ufuk pusu, gök, keçe bulut şeridi, üst gök.
        /// Renkler gün saati ön ayarından; ışıksız (yalnızca ışıma) olduğu için akşam/gece kendiliğinden koyulaşır.
        /// Üst ve alt kapak var: kamera arka planı görünmez. Kamera arka planı yine de üst renge ayarlanır.
        /// </summary>
        public static GameObject BuildSkyDrum(Bounds area, StoryTimeOfDay.Preset p, Camera cam, float maxRadius, int seed,
            float hillHeight = 1f, float brightness = 1f)
        {
            float light = Mathf.Clamp01(Lum(p.Ambient) / 0.46f);
            Color sky = p.SkyColor;
            Color haze = Color.Lerp(p.FogColor, sky, 0.25f);
            float hk = Mathf.Lerp(0.3f, 1f, light);
            Color grass = new Color(0.50f, 0.56f, 0.36f);
            Color hillNear = Mul(Color.Lerp(grass, haze, 0.15f), hk);
            Color hillFar = Color.Lerp(hillNear, haze, 0.5f);
            Color horizon = Color.Lerp(haze, sky, 0.3f);
            Color low = Color.Lerp(sky, haze, 0.35f);
            Color cloudBase = Color.Lerp(new Color(0.97f, 0.94f, 0.88f), haze, 0.35f);
            Color cloud = Color.Lerp(sky, cloudBase, Mathf.Lerp(0.18f, 0.55f, light));
            Color high = Mul(sky, 0.94f);

            Color[] cols = { hillNear, hillFar, horizon, low, cloud, high };
            float[] starts = { 0f, 0.05f, 0.10f, 0.16f, 0.50f, 0.56f };
            float[] amps = { 0f, 0.045f * hillHeight, 0.04f * hillHeight, 0.012f, 0.025f, 0.03f };
            float[] freqs = { 1f, 5f, 3f, 2f, 6f, 4f };
            Texture2D tex = FeltWorld.CreateLayeredFeltTexture(cols, starts, amps, freqs, 1024, 320, seed);
            tex.wrapModeU = TextureWrapMode.Repeat;
            tex.wrapModeV = TextureWrapMode.Clamp;
            if (p.BelowHorizon) AddStars(tex, 0.6f, 0.98f, 90, seed);

            float r = Mathf.Max(area.extents.x, area.extents.z) * 1.15f + 20f;
            r = Mathf.Clamp(r, 25f, Mathf.Max(25f, maxRadius));
            float h = r * 0.5f;
            Vector3 c = new Vector3(area.center.x, area.min.y - 0.5f, area.center.z);

            Mesh mesh = BuildDrumMesh(r, h, 72, 2f);
            GameObject go = new GameObject("Kece_Gokyuzu");
            go.transform.position = c;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            Color em = new Color(brightness, brightness, brightness, 1f);
            Material m = TrainingVisualUtils.CreateMaterial(Color.black, 0f, 0f, em);
            m.name = "Kece_Gokyuzu_Mat";
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
            if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", tex);
            m.SetTextureScale("_BaseMap", Vector2.one);
            if (m.HasProperty("_EnvironmentReflections")) { m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }
            if (m.HasProperty("_SpecularHighlights")) { m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); }
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            mr.sharedMaterial = m;

            RenderSettings.skybox = null;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Mul(FlatTone(high), brightness);
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, r * 1.25f + 10f);
            }
            // Uzaktaki her şey keçe ufka karışsın
            RenderSettings.fogColor = Mul(FlatTone(Color.Lerp(horizon, low, 0.5f)), brightness);
            return go;
        }

        private static Color Mul(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, 1f); }

        private static Mesh BuildDrumMesh(float r, float h, int seg, float uRepeat)
        {
            List<Vector3> v = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<Vector3> n = new List<Vector3>();
            List<int> t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float u = (float)i / seg * uRepeat;
                v.Add(d * r); uv.Add(new Vector2(u, 0.004f)); n.Add(-d);
                v.Add(d * r + Vector3.up * h); uv.Add(new Vector2(u, 0.996f)); n.Add(-d);
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = i * 2 + 1, c = i * 2 + 2, d = i * 2 + 3;
                AddQuadBothSides(t, a, b, d, c);
            }
            // üst kapak (üst gök rengi) ve alt kapak (yakın tepe rengi)
            AddCap(v, uv, n, t, r, h, seg, 0.996f, Vector3.down);
            AddCap(v, uv, n, t, r, 0f, seg, 0.004f, Vector3.up);

            Mesh m = new Mesh();
            m.name = "Kece_Gokyuzu_Mesh";
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        private static void AddCap(List<Vector3> v, List<Vector2> uv, List<Vector3> n, List<int> t, float r, float y,
            int seg, float vCoord, Vector3 normal)
        {
            int c = v.Count;
            v.Add(new Vector3(0f, y, 0f)); uv.Add(new Vector2(0.5f, vCoord)); n.Add(normal);
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                uv.Add(new Vector2((float)i / seg, vCoord));
                n.Add(normal);
            }
            for (int i = 0; i < seg; i++)
            {
                t.Add(c); t.Add(c + 1 + i); t.Add(c + 2 + i);
                t.Add(c); t.Add(c + 2 + i); t.Add(c + 1 + i);
            }
        }

        private static void AddQuadBothSides(List<int> t, int a, int b, int c, int d)
        {
            t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d);
            t.Add(a); t.Add(c); t.Add(b); t.Add(a); t.Add(d); t.Add(c);
        }

        /// <summary>Gece gökyüzüne küçük krem keçe yıldız benekleri.</summary>
        private static void AddStars(Texture2D tex, float vMin, float vMax, int count, int seed)
        {
            if (tex == null || !tex.isReadable) return;
            System.Random rng = new System.Random(seed * 31 + 5);
            Color star = new Color(0.86f, 0.83f, 0.70f, 1f);
            for (int i = 0; i < count; i++)
            {
                int x = rng.Next(1, tex.width - 2);
                int y = Mathf.RoundToInt(Mathf.Lerp(vMin, vMax, (float)rng.NextDouble()) * (tex.height - 1));
                int s = rng.NextDouble() < 0.25 ? 2 : 1;
                for (int dx = -s + 1; dx < s; dx++)
                    for (int dy = -s + 1; dy < s; dy++)
                        if (Mathf.Abs(dx) + Mathf.Abs(dy) < s + 0.5f)
                            tex.SetPixel(Mathf.Clamp(x + dx, 0, tex.width - 1), Mathf.Clamp(y + dy, 0, tex.height - 1), star);
            }
            tex.Apply(true, false);
        }

        // ------------------------------------------------------------------
        // Dikiş izleri
        // ------------------------------------------------------------------

        /// <summary>Dünya koordinatında dikiş biriktirir; ölçeksiz bir "space" altında tek mesh olarak kurulur.</summary>
        public class Stitches
        {
            private readonly FeltWorld.StitchBuilder _sb;
            private readonly Transform _space;

            /// <param name="host">Dikişin bağlı olacağı nesne (dönen kapı vb.); null = sahne kökü (dünya).</param>
            public Stitches(Transform host, float dash = 0.03f, float gap = 0.022f, float width = 0.007f)
            {
                _sb = new FeltWorld.StitchBuilder(dash, gap, width);
                GameObject s = new GameObject("Kece_Dikis_Alani");
                if (host != null)
                {
                    s.transform.SetParent(host, false);
                    Vector3 ls = host.lossyScale;
                    s.transform.localScale = new Vector3(1f / Mathf.Max(1e-4f, Mathf.Abs(ls.x)),
                        1f / Mathf.Max(1e-4f, Mathf.Abs(ls.y)), 1f / Mathf.Max(1e-4f, Mathf.Abs(ls.z)));
                }
                _space = s.transform;
            }

            public int Count { get { return _sb.Count; } }

            public void Line(Vector3 a, Vector3 b, Vector3 normal)
            {
                _sb.Line(_space.InverseTransformPoint(a), _space.InverseTransformPoint(b), _space.InverseTransformDirection(normal));
            }

            public GameObject Build(string name, Color thread)
            {
                if (_sb.Count == 0)
                {
                    Object.Destroy(_space.gameObject);
                    return null;
                }
                return _sb.Build(name, _space, thread);
            }
        }

        private static bool Frame(Transform obj, out Vector3 center, out Vector3[] axes)
        {
            center = Vector3.zero;
            axes = null;
            if (obj == null) return false;
            MeshFilter mf = obj.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return false;
            Bounds lb = mf.sharedMesh.bounds;
            center = obj.TransformPoint(lb.center);
            axes = new[]
            {
                obj.TransformVector(new Vector3(lb.size.x, 0f, 0f)),
                obj.TransformVector(new Vector3(0f, lb.size.y, 0f)),
                obj.TransformVector(new Vector3(0f, 0f, lb.size.z))
            };
            return true;
        }

        /// <summary>
        /// Nesnenin üst yüzünün kenarından içeride, yüzeyi takip eden çevre dikişi. Yüzey yüksekliği aşağı ışınla
        /// (yalnızca nesnenin kendi collider'ı) bulunur; basamak/boşlukta dikiş kesilir. Collider yoksa ve nesne yassıysa
        /// düz üst yüze dikilir.
        /// </summary>
        public static void TopRect(Stitches st, Transform obj, float inset, float step = 0.1f)
        {
            Vector3 c;
            Vector3[] ax;
            if (!Frame(obj, out c, out ax)) return;
            int ui = 0;
            float best = -1f;
            for (int i = 0; i < 3; i++)
            {
                if (ax[i].sqrMagnitude < 1e-8f) continue;
                float d = Mathf.Abs(Vector3.Dot(ax[i].normalized, Vector3.up));
                if (d > best) { best = d; ui = i; }
            }
            Vector3 up = ax[ui];
            if (Vector3.Dot(up, Vector3.up) < 0f) up = -up;
            Vector3 ra = ax[(ui + 1) % 3], fa = ax[(ui + 2) % 3];
            float w = ra.magnitude, d2 = fa.magnitude, h = up.magnitude;
            if (w < inset * 3f || d2 < inset * 3f) return;
            Vector3 right = ra / w, fwd = fa / d2;
            Vector3 top = c + up * 0.5f;
            float hw = w * 0.5f - inset, hd = d2 * 0.5f - inset;
            Vector3[] corners =
            {
                top - right * hw - fwd * hd, top + right * hw - fwd * hd,
                top + right * hw + fwd * hd, top - right * hw + fwd * hd
            };
            bool hasCollider = obj.GetComponentInChildren<Collider>() != null;
            bool flat = h < 0.35f * Mathf.Min(w, d2);
            if (!hasCollider && !flat) return;
            for (int e = 0; e < 4; e++)
                Edge(st, obj, corners[e], corners[(e + 1) % 4], top.y, h, step, hasCollider);
        }

        /// <summary>Yuvarlak nesnenin (havuz, kuyu, tepsi) üst kenarından içeride dairesel dikiş.</summary>
        public static void TopCircle(Stitches st, Transform obj, float inset, int segments = 48)
        {
            Vector3 c;
            Vector3[] ax;
            if (!Frame(obj, out c, out ax)) return;
            int ui = 0;
            float best = -1f;
            for (int i = 0; i < 3; i++)
            {
                if (ax[i].sqrMagnitude < 1e-8f) continue;
                float d = Mathf.Abs(Vector3.Dot(ax[i].normalized, Vector3.up));
                if (d > best) { best = d; ui = i; }
            }
            Vector3 up = ax[ui];
            if (Vector3.Dot(up, Vector3.up) < 0f) up = -up;
            float rad = Mathf.Min(ax[(ui + 1) % 3].magnitude, ax[(ui + 2) % 3].magnitude) * 0.5f - inset;
            if (rad < 0.1f) return;
            Vector3 top = c + up * 0.5f;
            bool hasCollider = obj.GetComponentInChildren<Collider>() != null;
            Vector3 prevP = Vector3.zero, prevN = Vector3.up;
            bool prevOk = false;
            Vector3 firstP = Vector3.zero, firstN = Vector3.up;
            bool firstOk = false;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                Vector3 q = top + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rad;
                Vector3 p, n;
                bool ok = Sample(obj, q, top.y, up.magnitude, hasCollider, out p, out n);
                if (i == 0) { firstP = p; firstN = n; firstOk = ok; }
                if (i == segments) { p = firstP; n = firstN; ok = firstOk; }
                if (ok && prevOk && Mathf.Abs(p.y - prevP.y) < 0.04f) st.Line(prevP, p, (n + prevN).normalized);
                prevP = p; prevN = n; prevOk = ok;
            }
        }

        private static void Edge(Stitches st, Transform obj, Vector3 a, Vector3 b, float topY, float h, float step, bool ray)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / step));
            Vector3 prevP = Vector3.zero, prevN = Vector3.up;
            bool prevOk = false;
            for (int i = 0; i <= n; i++)
            {
                Vector3 q = Vector3.Lerp(a, b, (float)i / n);
                Vector3 p, nn;
                bool ok = Sample(obj, q, topY, h, ray, out p, out nn);
                if (ok && prevOk && Mathf.Abs(p.y - prevP.y) < 0.04f) st.Line(prevP, p, (nn + prevN).normalized);
                prevP = p; prevN = nn; prevOk = ok;
            }
        }

        private static bool Sample(Transform obj, Vector3 q, float topY, float h, bool ray, out Vector3 p, out Vector3 n)
        {
            p = new Vector3(q.x, topY, q.z);
            n = Vector3.up;
            if (!ray) return true;
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(q.x, topY + 0.25f, q.z), Vector3.down, h + 0.5f, ~0,
                QueryTriggerInteraction.Ignore);
            float bestY = float.NegativeInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null || !hits[i].collider.transform.IsChildOf(obj)) continue;
                if (hits[i].normal.y < 0.6f) continue;
                if (hits[i].point.y > bestY)
                {
                    bestY = hits[i].point.y;
                    p = hits[i].point;
                    n = hits[i].normal;
                }
            }
            return !float.IsNegativeInfinity(bestY);
        }

        /// <summary>Dikiş ipliği: açık keçeye koyu ton, koyu keçeye krem.</summary>
        public static Color ThreadFor(Transform obj, Color fallback)
        {
            Renderer r = obj != null ? obj.GetComponent<Renderer>() : null;
            Material m = r != null ? r.sharedMaterial : null;
            if (m == null) return fallback;
            Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : fallback;
            if (Lum(c) > 0.5f) return new Color(c.r * 0.5f, c.g * 0.46f, c.b * 0.42f, 1f);
            return Color.Lerp(c, new Color(0.94f, 0.89f, 0.77f), 0.72f);
        }
    }
}
