using System.Collections.Generic;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniGames.SwordTraining
{
    /// <summary>
    /// Kılıç idmanı (Talimhane kum halkası, öğleye doğru) keçe diorama görünümü:
    ///  - Bütün sahne <see cref="FeltWorld"/> ile mat, lifli keçe; Talimhane mekânının Blender ayrıntı dokuları sökülür.
    ///  - Talim kuklasının vuruş yamaları (Zone_*) ve ağabeyin parlayan işaretçisi olduğu gibi kalır: oyuncu hangi yere
    ///    vuracağını bunların parıltısından okur (malzemeleri çalışma zamanında yönetici tarafından boyanır).
    ///  - Yumuşak gölge, düşük yansıma, açık/sıcak ortam; keçe katmanlı uzak manzara; kuklada dikişli orta dikiş.
    /// Oyun mantığı, konumlar ve çarpıştırıcılar değişmez.
    /// </summary>
    public static class SwordFelt
    {
        // Öğle keçe gökyüzü (alttan üste): ağaç sırası, yakın tepe, uzak tepe, ufuk, bulut, gök, bulut, gök
        private static readonly Color[] SkyLayers =
        {
            new Color(0.30f, 0.41f, 0.27f),
            new Color(0.49f, 0.60f, 0.42f),
            new Color(0.60f, 0.68f, 0.70f),
            new Color(0.78f, 0.84f, 0.87f),
            new Color(0.95f, 0.93f, 0.87f),
            new Color(0.66f, 0.77f, 0.88f),
            new Color(0.94f, 0.92f, 0.87f),
            new Color(0.57f, 0.70f, 0.86f)
        };

        private const float BackdropRadius = 150f;
        private const float BackdropBottom = -20f;
        private const float BackdropTop = 120f;

        public static void Begin()
        {
            FeltWorld.BeginScene();
        }

        /// <summary>Sahne, kukla / ağabey ve kamera kurulduktan sonra çağrılır.</summary>
        public static void Apply(SwordMiniGameManager manager, Camera cam, SwordTalimhaneStage stage)
        {
            GameObject locGo = stage != null && stage.UsesLocation ? stage.Root : null;
            if (locGo != null) StripLocationDetail(locGo.transform);

            FeltWorld.FeltifyScene(SceneOptions());
            if (locGo != null) ScaleLocationFiber(locGo.transform);

            if (manager != null)
            {
                if (manager.dummy != null) StitchDummy(manager.dummy.transform);
                Transform arena = manager.transform.Find("SwordArena_Root");
                if (arena != null) StitchArena(arena);
            }

            TuneDaylight(SwordTalimhaneStage.TimeOfDay);
            TunePostFx(-6f, 3f, 0.26f, 0.25f);

            if (cam != null)
            {
                Vector3 c = cam.transform.position;
                c.y = stage != null ? stage.PlayerPos.y : 0f;
                BuildFeltSky(cam, c);
            }
        }

        private static FeltWorld.Options SceneOptions()
        {
            FeltWorld.Options opt = new FeltWorld.Options
            {
                tint = new Color(1f, 0.99f, 0.965f, 1f),
                extraDesaturate = 0.03f
            };
            opt.filter = (r, m) =>
            {
                // Ağabey (3D yer tutucu; görünen keçe rig'i sprite) ve parıldayan vuruş yerleri olduğu gibi kalır.
                if (r.GetComponentInParent<SwordBrotherOpponent>() != null) return false;
                if (r.name.StartsWith("Zone_")) return false;
                return true;
            };
            return opt;
        }

        // ------------------------------------------------------------------
        // Mekân ayrıntı dokuları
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
                    if (t == null || !t.name.EndsWith("_albedo")) continue;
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

            Color amb = tod.Ambient * 1.08f;
            amb = new Color(amb.r * 1.02f, amb.g, amb.b * 0.97f, 1f);
            LocationAtmosphere.SetAmbient(amb, 1.3f, 0.56f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = tod.FogDensity * 0.6f;
            RenderSettings.fogColor = FeltSkyTone(SkyLayers[3]);
        }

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
        // Keçe gökyüzü
        // ------------------------------------------------------------------

        private static Color FeltSkyTone(Color c)
        {
            Color t = FeltWorld.Tone(c) * 0.88f;
            t.a = 1f;
            return t;
        }

        private static void BuildFeltSky(Camera cam, Vector3 center)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return;

            float[] starts = { 0f, 0.255f, 0.292f, 0.355f, 0.55f, 0.61f, 0.76f, 0.80f };
            float[] amps = { 0f, 0.035f, 0.06f, 0.075f, 0.03f, 0.04f, 0.025f, 0.035f };
            float[] freqs = { 1f, 30f, 5f, 2f, 8f, 10f, 5f, 7f };
            Texture2D tex = FeltWorld.CreateLayeredFeltTexture(SkyLayers, starts, amps, freqs, 1024, 512, 517);
            tex.wrapModeU = TextureWrapMode.Repeat;
            tex.wrapModeV = TextureWrapMode.Clamp;

            Material mat = new Material(unlit);
            mat.name = "Sword_FeltSky";
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);

            GameObject go = new GameObject("Sword_FeltSky");
            go.transform.position = center;
            go.AddComponent<MeshFilter>().sharedMesh = BuildCylinder(BackdropRadius, BackdropBottom, BackdropTop, 96, 2f);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            Color top = FeltSkyTone(SkyLayers[SkyLayers.Length - 1]);
            if (RenderSettings.fog)
            {
                float d = Mathf.Sqrt(BackdropRadius * BackdropRadius + BackdropTop * BackdropTop);
                top = Color.Lerp(RenderSettings.fogColor, top, Mathf.Exp(-RenderSettings.fogDensity * d));
                top.a = 1f;
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = top;
            if (cam.farClipPlane < 215f) cam.farClipPlane = 215f;
        }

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

        /// <summary>Kuklanın saman gövdesinin önüne dikey bir dikiş + kısa çapraz teyeller (vuruş yamalarına değmez).</summary>
        private static void StitchDummy(Transform dummy)
        {
            Transform pivot = dummy.Find("DummyPivot");
            if (pivot == null || pivot.Find("DummySeam") != null) return;
            // Gövde: silindir, merkez y 1.3, yarıçap x 0.25 / z 0.19; ön (+Z) yüzü z = 0.19
            FeltWorld.StitchBuilder seam = new FeltWorld.StitchBuilder(0.03f, 0.02f, 0.008f);
            seam.Line(new Vector3(0f, 0.98f, 0.192f), new Vector3(0f, 1.40f, 0.192f), Vector3.forward);
            for (float y = 1.30f; y <= 1.41f; y += 0.05f)
                seam.Line(new Vector3(-0.035f, y, 0.191f), new Vector3(0.035f, y, 0.191f), Vector3.forward);
            for (float y = 0.99f; y <= 1.10f; y += 0.05f)
                seam.Line(new Vector3(-0.035f, y, 0.191f), new Vector3(0.035f, y, 0.191f), Vector3.forward);
            seam.Build("DummySeam", pivot, new Color(0.38f, 0.25f, 0.13f));
        }

        /// <summary>Elif'in eski arenası (mekân yüklenemezse): kum halkasının kenarı ve sancak bezi dikişli.</summary>
        private static void StitchArena(Transform arena)
        {
            FeltWorld.StitchBuilder ring = new FeltWorld.StitchBuilder(0.09f, 0.06f, 0.022f);
            // SandPit: silindir, çap 9.6, üst yüz y = 0.05
            ring.Circle(new Vector3(0f, 0.05f, 0f), Vector3.right, Vector3.forward, Vector3.up, 4.62f, 72);
            ring.Circle(new Vector3(0f, 0.05f, 0f), Vector3.right, Vector3.forward, Vector3.up, 1.1f, 24);
            ring.Build("SandRingStitches", arena, new Color(0.92f, 0.86f, 0.70f));

            Transform cloth = arena.Find("BannerCloth");
            if (cloth != null)
            {
                FeltWorld.StitchBuilder banner = new FeltWorld.StitchBuilder(0.05f, 0.032f, 0.014f);
                // Bez (0.75 x 1.6, kalınlık 0.04), oyuncuya (-Z) bakar
                Vector3 c = cloth.localPosition + new Vector3(0f, 0f, -0.021f);
                banner.Rect(c, Vector3.right, Vector3.up, Vector3.back, 0.75f, 1.6f, 0.06f);
                banner.Build("BannerStitches", arena, new Color(0.90f, 0.76f, 0.44f));
            }
        }
    }
}
