using System.Collections.Generic;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniGames.Archery
{
    /// <summary>
    /// Okçuluk talimhanesini keçe dioramaya çevirir (Final ofisindeki keçe denemesinin aynısı, açık hava için).
    ///  - Bütün sahne <see cref="FeltWorld"/> ile mat, lifli keçeye çevrilir. Talimhane mekânının (Blender) ayrıntı
    ///    dokuları (taş, ahşap, çim desenleri) sökülür: palet rengi kalır, üstüne keçe lifi gelir.
    ///  - Işık: yumuşak, yarı saydam gölge; yansıma yok denecek kadar az; ortam biraz açık ve sıcak (keçe ışığı emer).
    ///  - Gökyüzü: düz gök rengi yerine kesilmiş keçe katmanlarından uzak manzara (ağaç sırası, tepeler, bulut şeritleri).
    ///  - Hedef: deri halkaların kenarları iri, okunaklı dikişlerle işlenir (puan halkaları daha net seçilir).
    /// Hedefin puan yarıçapları, çarpıştırıcılar ve oyun mantığı değişmez.
    /// </summary>
    public static class ArcheryFelt
    {
        // Kuşluk keçe gökyüzü (alttan üste): ağaç sırası, yakın tepe, uzak mavi tepe, ufuk, bulut, gök, bulut, gök
        private static readonly Color[] SkyLayers =
        {
            new Color(0.29f, 0.40f, 0.27f),
            new Color(0.47f, 0.58f, 0.41f),
            new Color(0.58f, 0.66f, 0.67f),
            new Color(0.77f, 0.83f, 0.85f),
            new Color(0.94f, 0.92f, 0.86f),
            new Color(0.67f, 0.77f, 0.86f),
            new Color(0.93f, 0.91f, 0.86f),
            new Color(0.59f, 0.71f, 0.84f)
        };

        private const float BackdropRadius = 150f;
        private const float BackdropBottom = -20f;
        private const float BackdropTop = 120f;

        /// <summary>Sahne kurulumundan önce (önceki sahnenin keçe önbelleklerini boşaltır).</summary>
        public static void Begin()
        {
            FeltWorld.BeginScene();
        }

        /// <summary>Sahne ve kamera kurulduktan sonra: keçeye çevir, ışık / sis / post-process / gökyüzü / dikişler.</summary>
        public static void Apply(ArcheryMiniGameManager manager, Camera cam, ArcheryTalimhaneStory talimhane)
        {
            bool usesLocation = talimhane != null && talimhane.UsesLocation;
            GameObject locGo = usesLocation ? GameObject.Find("Location_" + ArcheryTalimhaneStory.LocationName) : null;
            if (locGo != null) StripLocationDetail(locGo.transform);

            FeltWorld.FeltifyScene(SceneOptions());
            if (locGo != null) ScaleLocationFiber(locGo.transform);

            if (manager != null && manager.target != null) StitchTarget(manager.target);
            Transform arena = manager != null ? manager.transform.Find("ArcheryArena_Root") : null;
            if (arena != null) StitchArena(arena, manager.targetDistance);

            if (talimhane != null)
            {
                TuneDaylight(ArcheryTalimhaneStory.TimeOfDay);
            }
            else
            {
                // Elif'in eski arenası (hub, mekân yok): sahnenin kendi ışığı + keçe post-process
                FeltWorld.SoftenLights(0.52f, 0.08f);
                if (cam != null)
                {
                    LocationAtmosphere.ApplyPostFx(cam, new LocationAtmosphere.PostFx
                    {
                        Bloom = 0.25f, BloomThreshold = 1.05f, Vignette = 0.26f, Exposure = 0.08f,
                        Contrast = 3f, Saturation = -6f, Tint = new Color(1f, 0.985f, 0.96f, 1f)
                    });
                }
            }
            TunePostFx(-6f, 3f, 0.26f, 0.25f);

            if (cam != null && manager != null && manager.target != null)
            {
                Vector3 c = cam.transform.position;
                c.y = manager.target.transform.position.y;
                BuildFeltSky(cam, c);
            }
        }

        /// <summary>Sonradan doğan nesneler (uçan oklar) için.</summary>
        public static void FeltifyLate(Transform root)
        {
            if (root == null) return;
            FeltWorld.FeltifyHierarchy(root, SceneOptions());
        }

        private static FeltWorld.Options SceneOptions()
        {
            FeltWorld.Options opt = new FeltWorld.Options
            {
                tint = new Color(1f, 0.99f, 0.965f, 1f),   // hafif sıcak yün
                extraDesaturate = 0.03f                     // yeşiller neon değil, yün yeşili
            };
            // Ağabeyin 3D yer tutucusu (görünen keçe rig'i zaten sprite) olduğu gibi kalır.
            opt.filter = (r, m) => r.GetComponentInParent<ArcheryStoryBrother>() == null;
            return opt;
        }

        // ------------------------------------------------------------------
        // Mekân: Blender ayrıntı dokularını sök (keçe lifi palet renginin üstüne gelsin)
        // ------------------------------------------------------------------

        private static void StripLocationDetail(Transform root)
        {
            Dictionary<Material, Material> map = new Dictionary<Material, Material>();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material src = mats[i];
                    if (src == null || !src.HasProperty("_BaseMap")) continue;
                    Texture t = src.GetTexture("_BaseMap");
                    if (t == null || !t.name.EndsWith("_albedo")) continue;   // yalnızca Locations/_Textures ayrıntıları
                    Material dst;
                    if (!map.TryGetValue(src, out dst))
                    {
                        dst = new Material(src);
                        dst.name = src.name;
                        dst.SetTexture("_BaseMap", null);
                        if (dst.HasProperty("_MainTex")) dst.SetTexture("_MainTex", null);
                        if (dst.HasProperty("_BumpMap")) dst.SetTexture("_BumpMap", null);
                        dst.DisableKeyword("_NORMALMAP");
                        map[src] = dst;
                    }
                    mats[i] = dst;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>Mekân ağları okunamaz (kutu-UV verilemez); UV'leri 1 UV = 1 m olduğundan lif ölçeği malzemeden ayarlanır.</summary>
        private static void ScaleLocationFiber(Transform root)
        {
            HashSet<Material> done = new HashSet<Material>();
            Vector2 scale = Vector2.one / FeltWorld.TileWorldSize;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.isReadable) continue;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || done.Contains(m) || !FeltWorld.IsFelt(m) || !m.HasProperty("_BaseMap")) continue;
                    if (m.GetTexture("_BaseMap") != FeltWorld.FiberAlbedo) continue;
                    m.SetTextureScale("_BaseMap", scale);
                    done.Add(m);
                }
            }
        }

        // ------------------------------------------------------------------
        // Işık, sis, post-process
        // ------------------------------------------------------------------

        private static void TuneDaylight(StoryTimeOfDay.Stage stage)
        {
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(stage);
            FeltWorld.SoftenLights(0.52f, 0.08f);
            RenderSettings.reflectionIntensity = 0.08f;

            // Keçe ışığı emer: ortam biraz açık ve sıcak, gölge tarafı (yer tonu) çamurlaşmasın diye kaldırıldı.
            Color amb = tod.Ambient * 1.08f;
            amb = new Color(amb.r * 1.02f, amb.g, amb.b * 0.97f, 1f);
            LocationAtmosphere.SetAmbient(amb, 1.3f, 0.56f);

            // Diorama: yakın plan net, uzak keçe katmanları hafif puslu (sis rengi ufuk keçesinden).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = tod.FogDensity * 0.6f;
            RenderSettings.fogColor = FeltSkyTone(SkyLayers[3]);
        }

        /// <summary>Bu sahnenin çalışma zamanı Volume'unu (Location_PostFx) keçe değerlerine çeker.</summary>
        private static void TunePostFx(float saturation, float contrast, float vignette, float bloom)
        {
            foreach (Volume v in Object.FindObjectsByType<Volume>())
            {
                if (v == null || v.sharedProfile == null || v.sharedProfile.name != "Location_PostFx_Profile") continue;
                VolumeProfile p = v.sharedProfile;
                ColorAdjustments ca;
                if (p.TryGet(out ca))
                {
                    ca.saturation.Override(saturation);
                    ca.contrast.Override(contrast);
                }
                Vignette vg;
                if (!p.TryGet(out vg))
                {
                    vg = p.Add<Vignette>();
                    vg.smoothness.Override(0.45f);
                }
                vg.intensity.Override(vignette);
                Bloom b;
                if (p.TryGet(out b)) b.intensity.Override(bloom);
            }
        }

        // ------------------------------------------------------------------
        // Keçe gökyüzü: kesilmiş katmanlardan uzak manzara (silindir perde)
        // ------------------------------------------------------------------

        private static Color FeltSkyTone(Color c)
        {
            // CreateLayeredFeltTexture'ın katman tonu (lifsiz Tone): FeltWorld.Tone lif ortalamasına bölünmüş hâlidir.
            Color t = FeltWorld.Tone(c) * 0.88f;
            t.a = 1f;
            return t;
        }

        private static void BuildFeltSky(Camera cam, Vector3 center)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return;

            float[] starts = { 0f, 0.255f, 0.292f, 0.355f, 0.54f, 0.60f, 0.75f, 0.79f };
            float[] amps = { 0f, 0.035f, 0.06f, 0.075f, 0.03f, 0.04f, 0.025f, 0.035f };
            float[] freqs = { 1f, 34f, 4f, 3f, 7f, 9f, 6f, 8f };
            Texture2D tex = FeltWorld.CreateLayeredFeltTexture(SkyLayers, starts, amps, freqs, 1024, 512, 311);
            tex.wrapModeU = TextureWrapMode.Repeat;
            tex.wrapModeV = TextureWrapMode.Clamp;

            Material mat = new Material(unlit);
            mat.name = "Archery_FeltSky";
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);

            GameObject go = new GameObject("Archery_FeltSky");
            go.transform.position = center;
            go.AddComponent<MeshFilter>().sharedMesh = BuildCylinder(BackdropRadius, BackdropBottom, BackdropTop, 96, 2f);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            // Perdenin üstünde kalan gök: en üst katmanın (sisle karışmış) rengi, ek yeri görünmesin.
            Color top = FeltSkyTone(SkyLayers[SkyLayers.Length - 1]);
            if (RenderSettings.fog)
            {
                float d = Mathf.Sqrt(BackdropRadius * BackdropRadius + BackdropTop * BackdropTop);
                float f = Mathf.Exp(-RenderSettings.fogDensity * d);
                top = Color.Lerp(RenderSettings.fogColor, top, f);
                top.a = 1f;
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = top;
            if (cam.farClipPlane < 215f) cam.farClipPlane = 215f;
        }

        /// <summary>İçeri bakan açık silindir (u: çevre boyunca uRepeat kez, v: alttan üste).</summary>
        private static Mesh BuildCylinder(float radius, float bottom, float top, int seg, float uRepeat)
        {
            Vector3[] v = new Vector3[(seg + 1) * 2];
            Vector3[] n = new Vector3[v.Length];
            Vector2[] uv = new Vector2[v.Length];
            int[] tris = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v[i * 2] = dir * radius + Vector3.up * bottom;
                v[i * 2 + 1] = dir * radius + Vector3.up * top;
                n[i * 2] = -dir;
                n[i * 2 + 1] = -dir;
                float u = (float)i / seg * uRepeat;
                uv[i * 2] = new Vector2(u, 0f);
                uv[i * 2 + 1] = new Vector2(u, 1f);
            }
            for (int i = 0; i < seg; i++)
            {
                int b = i * 2;
                int k = i * 6;
                tris[k] = b; tris[k + 1] = b + 1; tris[k + 2] = b + 3;
                tris[k + 3] = b; tris[k + 4] = b + 3; tris[k + 5] = b + 2;
            }
            Mesh m = new Mesh();
            m.name = "FeltSkyCylinder";
            m.vertices = v;
            m.normals = n;
            m.uv = uv;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------
        // El işi ayrıntılar
        // ------------------------------------------------------------------

        /// <summary>Hedefin deri halkalarına iri koşu dikişi (14 m'den seçilsin diye kalın iplik). Denk sallanınca birlikte sallanır.</summary>
        private static void StitchTarget(ArcheryTarget target)
        {
            Transform board = target.BoardTransform;
            if (board == null || board.Find("TargetStitches_Light") != null) return;
            FeltWorld.StitchBuilder dark = new FeltWorld.StitchBuilder(0.065f, 0.040f, 0.020f);
            FeltWorld.StitchBuilder light = new FeltWorld.StitchBuilder(0.060f, 0.038f, 0.019f);

            // Halkalar CreateRing ile: yerel z = zOffset, kalınlık ±0.004; ön yüz atıcıya (-Z) bakar.
            dark.Circle(new Vector3(0f, 0f, -0.110f - 0.004f), Vector3.right, Vector3.up, Vector3.back, target.blackRadius - 0.035f, 40);
            light.Circle(new Vector3(0f, 0f, -0.116f - 0.004f), Vector3.right, Vector3.up, Vector3.back, target.blueRadius - 0.032f, 34);
            light.Circle(new Vector3(0f, 0f, -0.126f - 0.004f), Vector3.right, Vector3.up, Vector3.back, target.redRadius - 0.030f, 26);
            light.Circle(new Vector3(0f, 0f, -0.134f - 0.004f), Vector3.right, Vector3.up, Vector3.back, target.bullseyeRadius - 0.035f, 16);

            dark.Build("TargetStitches_Dark", board, new Color(0.30f, 0.19f, 0.11f));
            light.Build("TargetStitches_Light", board, new Color(0.93f, 0.87f, 0.72f));
        }

        /// <summary>Elif'in eski arenası (mekân yüklenemezse): atış koridoru kenarları ve sancak bezleri dikişli.</summary>
        private static void StitchArena(Transform arena, float targetDistance)
        {
            FeltWorld.StitchBuilder lane = new FeltWorld.StitchBuilder(0.09f, 0.06f, 0.024f);
            // ShootingLane: merkez (0, 0.01, -6.5), boyut (4.6, 0.04, 22) → üst yüz y = 0.03
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (2.3f - 0.12f);
                lane.Line(new Vector3(x, 0.03f, -17.3f), new Vector3(x, 0.03f, 4.3f), Vector3.up);
            }
            // Atış çizgisi taşının iki yanı
            float lz = -targetDistance + 1.2f;
            lane.Line(new Vector3(-2.3f, 0.06f, lz - 0.1f), new Vector3(2.3f, 0.06f, lz - 0.1f), Vector3.up);
            lane.Line(new Vector3(-2.3f, 0.06f, lz + 0.1f), new Vector3(2.3f, 0.06f, lz + 0.1f), Vector3.up);
            lane.Build("LaneStitches", arena, new Color(0.92f, 0.86f, 0.70f));

            FeltWorld.StitchBuilder banners = new FeltWorld.StitchBuilder(0.05f, 0.032f, 0.014f);
            foreach (Transform b in arena)
            {
                if (b.name != "Banner") continue;
                Transform cloth = b.Find("Cloth");
                if (cloth == null) continue;
                // Bez (0.75 x 1.6, kalınlık 0.05); ön yüz atıcıya (-Z) bakar
                Vector3 c = arena.InverseTransformPoint(cloth.position) + new Vector3(0f, 0f, -0.026f);
                banners.Rect(c, Vector3.right, Vector3.up, Vector3.back, 0.75f, 1.6f, 0.06f);
                banners.Line(c + new Vector3(-0.3f, -0.45f, 0f), c + new Vector3(0f, -0.66f, 0f), Vector3.back);
                banners.Line(c + new Vector3(0f, -0.66f, 0f), c + new Vector3(0.3f, -0.45f, 0f), Vector3.back);
            }
            banners.Build("BannerStitches", arena, new Color(0.90f, 0.76f, 0.44f));
        }
    }
}
