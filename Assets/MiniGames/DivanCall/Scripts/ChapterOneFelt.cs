using System.Collections.Generic;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniGames.DivanCall
{
    /// <summary>
    /// Chapter I sahnelerinin (Aşık Kemiği bahçesi, Divan, Divan Kararları &amp; Çarşı, Şehzadenin odası, Kâbus ahırı)
    /// KEÇE DİORAMA ortak yardımcıları. Asıl dönüşüm Karakterler/FeltWorld'dedir; burası yalnızca bu sahnelerin ortak
    /// ihtiyaçlarını toplar:
    ///  - Blender mekânlarının (LocationLoader FBX) ahşap/taş/sıva ayrıntı dokularını sökme: o dokular keçede tahta /
    ///    taş gibi görünür. Sökülen malzeme düz renkli kalır, FeltWorld onu lifli keçeye çevirir. FBX mesh'leri okunamaz
    ///    (kutu-UV verilemez) ama Blender'da UV'ler dünya ölçeğinde (1 UV = 1 m) yazıldığı için lif tekrarı malzeme
    ///    ölçeğiyle aynı boya getirilir.
    ///  - Sahnede zamanla değişen saydam efektler (güneş huzmesi, gölge lekesi) hiç çevrilmez.
    ///  - Keçe ışık bekçisi (<see cref="ChapterOneFeltLights"/>): gün saati kodu gölge/yansımayı her kare yeniden
    ///    sertleştirse de keçeye uygun yumuşaklıkta tutar.
    ///  - Post-process ayarı, katmanlı keçe gökyüzü silindiri, kutu üstü dikişleri.
    /// </summary>
    public static class ChapterOneFelt
    {
        private const string FamilyTextureSuffix = "_albedo";

        private static readonly Dictionary<Material, Material> Stripped = new Dictionary<Material, Material>();
        private static readonly HashSet<Material> StrippedSet = new HashSet<Material>();
        private static readonly HashSet<Material> Retiled = new HashSet<Material>();
        private static readonly List<Transform> AlwaysSkip = new List<Transform>();

        /// <summary>Sahne kurulumunun başında (FeltWorld önbelleklerini de boşaltır).</summary>
        public static void BeginScene()
        {
            FeltWorld.BeginScene();
            Stripped.Clear();
            StrippedSet.Clear();
            Retiled.Clear();
            AlwaysSkip.Clear();
        }

        /// <summary>Bu Transform altındakiler hiçbir çevirmede keçeleştirilmez (gökyüzü silindiri gibi).</summary>
        public static void RegisterSkip(Transform t)
        {
            if (t != null && !AlwaysSkip.Contains(t)) AlwaysSkip.Add(t);
        }

        /// <summary>
        /// Sahne paleti: tint = genel yün tonu çarpanı, extraDesaturate = ek soldurma. Saydam malzemeler ve
        /// skipNames'i içeren malzemeler çevrilmez; skip altındaki nesnelere dokunulmaz.
        /// </summary>
        public static FeltWorld.Options Options(Color tint, float extraDesaturate, string[] skipNames = null, params Transform[] skip)
        {
            FeltWorld.Options o = new FeltWorld.Options();
            o.tint = tint;
            o.extraDesaturate = extraDesaturate;
            o.filter = KeepOpaqueOnly;
            if (skip != null)
            {
                for (int i = 0; i < skip.Length; i++) if (skip[i] != null) o.skipRoots.Add(skip[i]);
            }
            if (skipNames != null) o.skipMaterialNames.AddRange(skipNames);
            return o;
        }

        private static bool KeepOpaqueOnly(Renderer r, Material m)
        {
            // Saydam efektler (huzme, gölge lekesi, sis perdesi) her kare renk/alfa değiştirir: kendi malzemeleri kalsın.
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return false;
            if (m.renderQueue >= (int)RenderQueue.Transparent) return false;
            return true;
        }

        /// <summary>root altını keçeye çevirir (birden çok kez çağrılabilir; sonradan doğanlar için de).</summary>
        public static void Feltify(Transform root, FeltWorld.Options opt)
        {
            if (root == null) return;
            if (opt == null) opt = Options(Color.white, 0f);
            for (int i = 0; i < AlwaysSkip.Count; i++)
                if (AlwaysSkip[i] != null && !opt.skipRoots.Contains(AlwaysSkip[i])) opt.skipRoots.Add(AlwaysSkip[i]);

            StripLocationTextures(root, opt);
            FeltWorld.FeltifyHierarchy(root, opt);
            RetileRawMeshes(root);
        }

        /// <summary>Etkin sahnenin bütün kök nesnelerini çevirir.</summary>
        public static void FeltifyScene(FeltWorld.Options opt)
        {
            UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (GameObject go in s.GetRootGameObjects()) Feltify(go.transform, opt);
        }

        private static bool IsSkipped(Transform t, FeltWorld.Options opt)
        {
            for (int i = 0; i < opt.skipRoots.Count; i++)
                if (opt.skipRoots[i] != null && t.IsChildOf(opt.skipRoots[i])) return true;
            return false;
        }

        private static bool NameSkipped(Material m, FeltWorld.Options opt)
        {
            string n = m.name.ToLowerInvariant();
            for (int i = 0; i < opt.skipMaterialNames.Count; i++)
            {
                string k = opt.skipMaterialNames[i];
                if (!string.IsNullOrEmpty(k) && n.Contains(k.ToLowerInvariant())) return true;
            }
            return false;
        }

        private static bool HasFamilyTexture(Material m)
        {
            if (!m.HasProperty("_BaseMap")) return false;
            Texture t = m.GetTexture("_BaseMap");
            if (t == null || !t.name.EndsWith(FamilyTextureSuffix)) return false;
            Texture2D t2 = t as Texture2D;
            return t2 == null || !t2.isReadable;
        }

        /// <summary>Mekân malzemelerinden ahşap/taş/sıva ayrıntı dokusunu ve normalini söker (renk kalır).</summary>
        private static void StripLocationTextures(Transform root, FeltWorld.Options opt)
        {
            Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null || (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer))) continue;
                if (IsSkipped(r.transform, opt)) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int k = 0; k < mats.Length; k++)
                {
                    Material m = mats[k];
                    if (m == null || FeltWorld.IsFelt(m) || StrippedSet.Contains(m)) continue;
                    if (!HasFamilyTexture(m)) continue;
                    if (opt.filter != null && !opt.filter(r, m)) continue;
                    if (NameSkipped(m, opt)) continue;
                    Material s;
                    if (!Stripped.TryGetValue(m, out s) || s == null)
                    {
                        s = new Material(m);
                        s.name = m.name;
                        if (s.HasProperty("_BaseMap")) { s.SetTexture("_BaseMap", null); s.SetTextureScale("_BaseMap", Vector2.one); }
                        if (s.HasProperty("_MainTex")) { s.SetTexture("_MainTex", null); s.SetTextureScale("_MainTex", Vector2.one); }
                        if (s.HasProperty("_BumpMap")) { s.SetTexture("_BumpMap", null); s.DisableKeyword("_NORMALMAP"); }
                        Stripped[m] = s;
                        StrippedSet.Add(s);
                    }
                    mats[k] = s;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// Okunamayan (FBX) mesh'lerde kutu-UV yok; Blender UV'si 1 birim = 1 m. Yalnızca bu mesh'lerde kullanılan keçe
        /// malzemelerinin lif tekrarını FeltWorld'ün dünya ölçeğine (0.42 m) getirir.
        /// </summary>
        private static void RetileRawMeshes(Transform root)
        {
            HashSet<Material> raw = new HashSet<Material>();
            HashSet<Material> boxed = new HashSet<Material>();
            MeshRenderer[] rs = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                MeshRenderer r = rs[i];
                if (r == null) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                bool isRaw = !mf.sharedMesh.isReadable;
                Material[] ms = r.sharedMaterials;
                for (int k = 0; k < ms.Length; k++)
                {
                    Material m = ms[k];
                    if (m == null || !FeltWorld.IsFelt(m)) continue;
                    if (isRaw) raw.Add(m); else boxed.Add(m);
                }
            }
            Texture fiber = FeltWorld.FiberAlbedo;
            foreach (Material m in raw)
            {
                if (boxed.Contains(m) || Retiled.Contains(m)) continue;
                if (!m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") != fiber) continue;
                m.SetTextureScale("_BaseMap", Vector2.one / FeltWorld.TileWorldSize);
                Retiled.Add(m);
            }
        }

        /// <summary>
        /// Çalışma zamanında rengi değişen ışıklı cam (pencere) malzemesini yerinde keçe pano yapar: mat, lifli taban ve
        /// lifli ışıma (FBX UV'si metre ölçeğinde).
        /// </summary>
        public static void MakeFeltPane(Material m)
        {
            if (m == null) return;
            Texture fiber = FeltWorld.FiberAlbedo;
            Vector2 tiling = Vector2.one / FeltWorld.TileWorldSize;
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", fiber); m.SetTextureScale("_BaseMap", tiling); }
            if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", fiber);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_EnvironmentReflections"))
            {
                m.SetFloat("_EnvironmentReflections", 0f);
                m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            if (m.HasProperty("_SpecularHighlights"))
            {
                m.SetFloat("_SpecularHighlights", 0f);
                m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
        }

        /// <summary>Renk → boyalı yün tonu (ekran rengi için: lif çarpanı yok). Kamera arka planı, gökyüzü vb.</summary>
        public static Color Wool(Color c)
        {
            Color t = FeltWorld.Tone(c);
            return new Color(t.r * 0.88f, t.g * 0.88f, t.b * 0.88f, c.a);
        }

        // ------------------------------------------------------------------
        // Işık / post-process
        // ------------------------------------------------------------------

        /// <summary>Sahneye keçe ışık bekçisini ekler (yumuşak gölge, düşük yansıma — gün saati değişse de).</summary>
        public static ChapterOneFeltLights KeepLightsSoft(GameObject host, float shadowStrength, float reflectionIntensity)
        {
            if (host == null) return null;
            ChapterOneFeltLights k = host.GetComponent<ChapterOneFeltLights>();
            if (k == null) k = host.AddComponent<ChapterOneFeltLights>();
            k.shadowStrength = shadowStrength;
            k.reflectionIntensity = reflectionIntensity;
            k.ApplyNow();
            return k;
        }

        /// <summary>Var olan konum Volume'unun keçe değerleri (pozlama ve renk filtresine dokunmaz; gün saati onları sürer).</summary>
        public static void TunePostFx(Volume v, float saturation, float contrast, float vignette, float bloom)
        {
            if (v == null || v.sharedProfile == null) return;
            VolumeProfile p = v.sharedProfile;
            ColorAdjustments ca;
            if (!p.TryGet(out ca)) ca = p.Add<ColorAdjustments>();
            ca.saturation.Override(saturation);
            ca.contrast.Override(contrast);

            Vignette vg;
            if (!p.TryGet(out vg))
            {
                vg = p.Add<Vignette>();
                vg.smoothness.Override(0.45f);
            }
            vg.intensity.Override(vignette);

            Bloom b;
            if (!p.TryGet(out b))
            {
                if (bloom <= 0f) return;
                b = p.Add<Bloom>();
                b.threshold.Override(1.0f);
                b.scatter.Override(0.62f);
            }
            b.intensity.Override(bloom);
        }

        // ------------------------------------------------------------------
        // Katmanlı keçe gökyüzü
        // ------------------------------------------------------------------

        /// <summary>
        /// İçten görülen, ışıksız (Unlit), iki yüzlü bir silindir: üstüne katmanlı keçe gökyüzü dokusu. Gölge almaz/atmaz,
        /// çarpışması yoktur ve keçe çevirmesinden muaftır. Malzemenin _BaseColor'ı gün saati tonu için kullanılabilir.
        /// </summary>
        public static MeshRenderer BuildFeltSky(string name, Vector3 center, float radius, float bottomY, float topY, Texture2D tex)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null || tex == null) return null;

            const int seg = 96;
            Vector3[] v = new Vector3[(seg + 1) * 2];
            Vector2[] uv = new Vector2[v.Length];
            Vector3[] n = new Vector3[v.Length];
            int[] tris = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = dir * radius + Vector3.up * (bottomY - center.y);
                v[i * 2 + 1] = dir * radius + Vector3.up * (topY - center.y);
                uv[i * 2] = new Vector2((float)i / seg, 0f);
                uv[i * 2 + 1] = new Vector2((float)i / seg, 1f);
                n[i * 2] = -dir;
                n[i * 2 + 1] = -dir;
            }
            for (int i = 0; i < seg; i++)
            {
                int b0 = i * 2, t0 = i * 2 + 1, b1 = i * 2 + 2, t1 = i * 2 + 3;
                int o = i * 6;
                tris[o] = b0; tris[o + 1] = b1; tris[o + 2] = t1;
                tris[o + 3] = b0; tris[o + 4] = t1; tris[o + 5] = t0;
            }
            Mesh mesh = new Mesh();
            mesh.name = name + "_Mesh";
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.normals = n;
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            Material m = new Material(sh);
            m.name = name + "_Mat";
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);   // iki yüzlü: sarım yönünden bağımsız görünsün

            GameObject go = new GameObject(name);
            go.transform.position = center;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            RegisterSkip(go.transform);
            return mr;
        }

        /// <summary>Dokuyu u'ya (silindirin çevresi) göre renk çarpanıyla boyar (ör. güneşin karşı yanını karartmak).</summary>
        public static void ShadeAlongU(Texture2D tex, System.Func<float, Color> mul)
        {
            if (tex == null || !tex.isReadable || mul == null) return;
            int w = tex.width, h = tex.height;
            Color[] px = tex.GetPixels();
            for (int x = 0; x < w; x++)
            {
                Color k = mul((x + 0.5f) / w);
                for (int y = 0; y < h; y++)
                {
                    Color c = px[y * w + x];
                    px[y * w + x] = new Color(c.r * k.r, c.g * k.g, c.b * k.b, c.a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
        }

        // ------------------------------------------------------------------
        // Dikişler
        // ------------------------------------------------------------------

        /// <summary>Dünya koordinatında dikiş çizmek için parent altında dünya-kimlikli bir tutucu.</summary>
        public static Transform WorldHolder(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, true);
            return go.transform;
        }

        /// <summary>Eksene hizalı düz kutunun (halı, kilim) üst yüzüne kenardan inset içeride çevre dikişi (dünya AABB'si).</summary>
        public static void RectOnTop(FeltWorld.StitchBuilder st, Bounds b, float inset, float yOffset = 0f)
        {
            Vector3 c = new Vector3(b.center.x, b.max.y + yOffset, b.center.z);
            st.Rect(c, Vector3.right, Vector3.forward, Vector3.up, b.size.x, b.size.z, inset);
        }

        /// <summary>
        /// Blender'da kat kat yapılmış dikdörtgen halı (dıştan içe: uzun x kısa ölçüler, her katın tabana göre üst kotu):
        /// her katın kenar bandına çevre dikişi. Ölçüler mesh sınırlarıyla tutmazsa (model değişmişse) hiçbir şey yapmaz.
        /// </summary>
        public static bool StitchLayeredRug(FeltWorld.StitchBuilder st, Renderer rug, float[] longSides, float[] shortSides,
            float[] tops, float inset)
        {
            if (rug == null || longSides == null || longSides.Length == 0) return false;
            Bounds b = rug.bounds;
            bool xLong = b.size.x >= b.size.z;
            float L = xLong ? b.size.x : b.size.z;
            float S = xLong ? b.size.z : b.size.x;
            float k = L / longSides[0];
            if (k < 0.5f || k > 2f || Mathf.Abs(S / (shortSides[0] * k) - 1f) > 0.06f) return false;
            for (int i = 0; i < longSides.Length; i++)
            {
                float lw = longSides[i] * k, sw = shortSides[i] * k;
                Vector3 c = new Vector3(b.center.x, b.min.y + tops[i] * k, b.center.z);
                if (xLong) st.Rect(c, Vector3.right, Vector3.forward, Vector3.up, lw, sw, inset * k);
                else st.Rect(c, Vector3.right, Vector3.forward, Vector3.up, sw, lw, inset * k);
            }
            return true;
        }

        /// <summary>
        /// Divan salonu (DivanRoom.py ölçüleri, Blender koordinatıyla): ana halının altın şeridinin içinde iki uzun dikiş,
        /// platform halısının çevresi ve altı vezir sedirinin minderleri. B = Blender→Unity dönüşümü.
        /// </summary>
        public static void StitchDivanRoom(Transform parent, System.Func<float, float, float, Vector3> B, Vector3 right, Vector3 fwd, float scale)
        {
            Transform holder = WorldHolder("FeltStitches_Divan", parent);
            const float step0Y = 18.4f;

            FeltWorld.StitchBuilder carpet = new FeltWorld.StitchBuilder(0.034f, 0.024f, 0.0065f);
            float zTop = 0.03f;
            for (int s = -1; s <= 1; s += 2)
            {
                carpet.Line(B(s * 0.84f, 0.55f, zTop), B(s * 0.84f, step0Y - 0.12f, zTop), Vector3.up);
            }
            carpet.Line(B(-0.84f, 0.55f, zTop), B(0.84f, 0.55f, zTop), Vector3.up);
            // Platform halısı (taht önü): 2.2 x 2.0, üst kotu 0.83
            carpet.Rect(B(0f, 20.8f, 0.83f), right, fwd, Vector3.up, 2.2f * scale, 2.0f * scale, 0.09f * scale);
            carpet.Build("CarpetStitches", holder, new Color(0.93f, 0.80f, 0.50f));

            FeltWorld.StitchBuilder sedir = new FeltWorld.StitchBuilder();
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float[] ys = { 6f, 10f, 14f };
                for (int i = 0; i < ys.Length; i++)
                {
                    sedir.Rect(B(sx * 6.55f, ys[i], 0.48f), right, fwd, Vector3.up, 0.86f * scale, 2.96f * scale, 0.055f * scale);
                }
            }
            sedir.Build("SedirStitches", holder, new Color(0.92f, 0.88f, 0.78f));
        }
    }
}
