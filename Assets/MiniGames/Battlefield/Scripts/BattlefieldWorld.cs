using System.Collections.Generic;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Cenk meydanının coğrafyası (kuzey = +Z). Güneyde komuta tepesi; önünde düz ova (bizim yaka); kuzeyde batı-doğu
    /// akan sınır ırmağı ve iki sığ geçit (batı / doğu); doğu geçidinin güneyinde alçak bir tepe; batıda koru (korunun
    /// ardında, gözden uzak üçüncü bir sığlık); güneydoğuda köy; ırmağın ötesinde Karaca Bey'in kampı. Kenarlarda vadiyi
    /// kapatan yamaçlar. Yükseklik tek bir fonksiyondan gelir (askerler, atlar, kamera aynı zemini kullanır).
    /// Yürüyüş bölgesi (x -16..16, z 6..48) tam düzdür (y = 0): ortak FirstPersonController düz zemin varsayar.
    /// </summary>
    public static class BattlefieldWorld
    {
        public const float WaterLevel = -0.55f;
        public const float FordWestX = -48f;
        public const float FordEastX = 48f;
        public const float HiddenFordX = -104f;

        public static readonly Vector2 HillCenter = new Vector2(0f, -30f);
        public const float HillHeight = 10f, HillPlateau = 7f, HillRadius = 34f;
        public static readonly Vector2 TepeCenter = new Vector2(34f, 22f);
        public const float TepeHeight = 6f, TepePlateau = 4f, TepeRadius = 17f;

        public static readonly Vector3 CampCenter = new Vector3(0f, 0f, 102f);
        public static readonly Vector3 VillageCenter = new Vector3(74f, 0f, -12f);
        public static readonly Vector3 KoruCenter = new Vector3(-82f, 0f, 24f);

        /// <summary>Komuta tepesinde beyin atının durduğu yer (kuzeye bakar).</summary>
        public static Vector3 CommandSpot => Ground(0f, -24f);

        public static float RiverZ(float x)
        {
            return 58f + 3f * Mathf.Sin(x * 0.035f);
        }

        private static float Smooth(float a, float b, float t)
        {
            float k = Mathf.Clamp01((t - a) / (b - a));
            return k * k * (3f - 2f * k);
        }

        public static float FordMask(float x)
        {
            float m = 1f - Smooth(6f, 11f, Mathf.Abs(x - FordWestX));
            m = Mathf.Max(m, 1f - Smooth(6f, 11f, Mathf.Abs(x - FordEastX)));
            m = Mathf.Max(m, 1f - Smooth(5f, 9f, Mathf.Abs(x - HiddenFordX)));
            return m;
        }

        public static float Height(float x, float z)
        {
            float h = 0f;

            // komuta tepesi (düz tepeli)
            float dh = Vector2.Distance(new Vector2(x, z), HillCenter);
            h += HillHeight * (1f - Smooth(HillPlateau, HillRadius, dh));
            // doğudaki alçak tepe
            float dt = Vector2.Distance(new Vector2(x, z), TepeCenter);
            h += TepeHeight * (1f - Smooth(TepePlateau, TepeRadius, dt));

            // ırmak yatağı
            float dz = Mathf.Abs(z - RiverZ(x));
            float bank = 1f - Smooth(5f, 9.5f, dz);
            if (bank > 0f)
            {
                float depth = Mathf.Lerp(1.9f, 0.82f, FordMask(x));
                h -= depth * bank;
            }

            // vadiyi kapatan yamaçlar
            float r = Vector2.Distance(new Vector2(x * 0.85f, z), new Vector2(0f, 36f));
            float rim = Smooth(135f, 215f, r);
            if (rim > 0f)
            {
                h += rim * 30f;
                h += Smooth(110f, 160f, r) * (Mathf.Sin(x * 0.045f) * Mathf.Sin(z * 0.05f) * 3.5f + Mathf.Sin(x * 0.11f + z * 0.07f) * 1.2f);
            }

            // komuta tepesinin arkası (güney) yavaşça yükselir
            if (z < -40f) h += Smooth(-40f, -120f, z) * 6f * (1f - Smooth(60f, 120f, Mathf.Abs(x)));
            return h;
        }

        public static Vector3 Ground(float x, float z)
        {
            return new Vector3(x, Height(x, z), z);
        }

        public static Vector3 Ground(Vector3 p)
        {
            return new Vector3(p.x, Height(p.x, p.z), p.z);
        }

        /// <summary>Su derinliği (0 = kuru). Geçitlerde ~0.3 m, derin yatakta ~1.3 m.</summary>
        public static float WaterDepth(float x, float z)
        {
            return Mathf.Max(0f, WaterLevel - Height(x, z));
        }

        // ------------------------------------------------------------------
        // Bölge noktaları (bizim yaka)
        // ------------------------------------------------------------------

        public static Vector3 RegionAnchor(string region)
        {
            switch (region)
            {
                case BattlefieldPlan.GecitBati: return Ground(-46f, 36f);
                case BattlefieldPlan.GecitDogu: return Ground(46f, 36f);
                case BattlefieldPlan.Tepe: return Ground(TepeCenter.x, TepeCenter.y);
                case BattlefieldPlan.Koru: return Ground(-60f, 22f);
                case BattlefieldPlan.Kamp: return CampCenter;
                default: return Ground(0f, 8f); // yedek: tepenin eteği
            }
        }

        // ------------------------------------------------------------------
        // Sahne kurulumu
        // ------------------------------------------------------------------

        public class Built
        {
            public Light Sun;
            public Volume PostFx;
            public Transform Root;
            public readonly List<Transform> Mist = new List<Transform>();
            public Material MistMat;
            public readonly List<Transform> FarBanners = new List<Transform>();
            public BattlefieldFeltSky Sky;
        }

        // ------------------------------------------------------------------
        // Keçe diorama
        // ------------------------------------------------------------------

        /// <summary>Gök dokusunun ufuk pusu (erken sabah tonunda; gün saatine göre SetTint ile koyulaşır).</summary>
        private static readonly Color FeltHaze = new Color(0.80f, 0.84f, 0.86f);
        private static readonly Color FeltSkyRef = new Color(0.62f, 0.76f, 0.90f);   // EarlyMorning gök rengi

        /// <summary>Opak malzemeler (sis/duman gibi saydamlar olduğu gibi kalır).</summary>
        public static FeltWorld.Options FeltOptions()
        {
            FeltWorld.Options o = new FeltWorld.Options();
            o.filter = (r, m) => m.renderQueue < 2900 && !(m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f);
            return o;
        }

        /// <summary>Dünya kurulduktan sonra: keçe UV'leri, katmanlı keçe gök (ova pusu, uzak tepeler, bulut şeritleri).</summary>
        public static void FinishFelt(Built w)
        {
            FeltWorld.FeltifyHierarchy(w.Root, FeltOptions());
            Texture2D sky = BattlefieldFeltSky.Layers(
                new[]
                {
                    FeltHaze, new Color(0.50f, 0.60f, 0.53f), new Color(0.66f, 0.72f, 0.78f), new Color(0.90f, 0.88f, 0.80f),
                    new Color(0.76f, 0.84f, 0.90f), new Color(0.92f, 0.92f, 0.90f), new Color(0.62f, 0.76f, 0.90f),
                    new Color(0.88f, 0.90f, 0.92f), new Color(0.54f, 0.70f, 0.88f), new Color(0.46f, 0.62f, 0.84f)
                },
                new[] { 0f, 0.47f, 0.512f, 0.54f, 0.565f, 0.60f, 0.625f, 0.69f, 0.72f, 0.84f },
                new[] { 0f, 0f, 0.022f, 0.035f, 0.012f, 0.025f, 0.02f, 0.03f, 0.02f, 0.015f },
                new[] { 1f, 1f, 6f, 3f, 9f, 5f, 6f, 4f, 5f, 8f }, 1453);
            w.Sky = BattlefieldFeltSky.Create(w.Root, sky);
            FeltWorld.SoftenLights(0.55f, 0.08f);
        }

        /// <summary>Gün saati her uygulandığında keçe ince ayarı (her karede çağrılabilir: hafif).</summary>
        private static void ApplyFeltTime(Built w, StoryTimeOfDay.Preset p)
        {
            if (w.Sun != null) w.Sun.shadowStrength = Mathf.Min(p.ShadowStrength, 0.55f);
            RenderSettings.reflectionIntensity = 0.08f;
            BattlefieldFeltSky.WarmAmbient(0.18f, 1.06f);
            if (RenderSettings.fog) RenderSettings.fogDensity *= 0.85f;   // ApplyFog her çağrıda yoğunluğu baştan kurar

            // Gök tonu: ön ayarın gök rengi / erken sabah gök rengi (şafakta koyu-mavimsi, sonra açılır), biraz grileştirilmiş
            Color t = new Color(Mathf.Clamp(p.SkyColor.r / FeltSkyRef.r, 0.3f, 1.1f), Mathf.Clamp(p.SkyColor.g / FeltSkyRef.g, 0.3f, 1.1f),
                Mathf.Clamp(p.SkyColor.b / FeltSkyRef.b, 0.3f, 1.1f), 1f);
            float g = t.grayscale;
            t = Color.Lerp(t, new Color(g, g, g, 1f), 0.3f);
            t.a = 1f;
            if (w.Sky != null) w.Sky.SetTint(t);
            // Sis = gök dokusunun ufuk pusu: uzaktaki ova keçe göğe dikişsiz karışır
            Color haze = FeltWorld.Tone(FeltHaze);
            RenderSettings.fogColor = new Color(haze.r * t.r, haze.g * t.g, haze.b * t.b, 1f);
        }

        public static Built Build(Transform parent, Camera cam)
        {
            Built w = new Built();
            GameObject root = new GameObject("BF_World");
            root.transform.SetParent(parent, false);
            w.Root = root.transform;

            BuildTerrain(w.Root);
            BuildWater(w.Root);
            BuildTrees(w.Root);
            BuildVillage(w.Root);
            BuildCamps(w.Root, w);
            BuildMist(w.Root, w);

            GameObject sunGo = new GameObject("BF_Sun");
            sunGo.transform.SetParent(w.Root, false);
            w.Sun = sunGo.AddComponent<Light>();
            w.Sun.type = LightType.Directional;
            return w;
        }

        private static void AddRenderer(Transform parent, string name, Mesh mesh, Material[] mats, bool shadows)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static void BuildTerrain(Transform parent)
        {
            // Düzensiz ızgara: ırmak bandında sık, uzakta seyrek.
            List<float> xs = new List<float>();
            for (float x = -240f; x <= 240.01f; x += 4f) xs.Add(x);
            List<float> zs = new List<float>();
            for (float z = -180f; z < 42f; z += 5f) zs.Add(z);
            for (float z = 42f; z < 76f; z += 2f) zs.Add(z);
            for (float z = 76f; z <= 260.01f; z += 5f) zs.Add(z);

            // 0 çimen A, 1 çimen B, 2 toprak (yamaç), 3 ırmak yatağı, 4 çakıl (geçit)
            LowPolyBuilder b = new LowPolyBuilder(5);
            for (int j = 0; j < zs.Count - 1; j++)
            {
                for (int i = 0; i < xs.Count - 1; i++)
                {
                    float x0 = xs[i], x1 = xs[i + 1], z0 = zs[j], z1 = zs[j + 1];
                    Vector3 a = Ground(x0, z0), bb = Ground(x1, z0), c = Ground(x1, z1), d = Ground(x0, z1);
                    bool flip = ((i + j) & 1) == 0;
                    if (flip)
                    {
                        AddTerrainTri(b, a, bb, c, i, j, 0);
                        AddTerrainTri(b, a, c, d, i, j, 1);
                    }
                    else
                    {
                        AddTerrainTri(b, a, bb, d, i, j, 0);
                        AddTerrainTri(b, bb, c, d, i, j, 1);
                    }
                }
            }
            Mesh m = b.Build("BF_Terrain");
            Material[] mats =
            {
                BattlefieldMaterials.Get(new Color(0.34f, 0.44f, 0.23f), 0.05f),
                BattlefieldMaterials.Get(new Color(0.39f, 0.48f, 0.26f), 0.05f),
                BattlefieldMaterials.Get(new Color(0.46f, 0.39f, 0.28f), 0.05f),
                BattlefieldMaterials.Get(new Color(0.29f, 0.26f, 0.21f), 0.1f),
                BattlefieldMaterials.Get(new Color(0.56f, 0.53f, 0.46f), 0.1f)
            };
            AddRenderer(parent, "BF_Terrain", m, mats, false);
        }

        private static void AddTerrainTri(LowPolyBuilder b, Vector3 a, Vector3 c1, Vector3 c2, int i, int j, int half)
        {
            Vector3 n = Vector3.Cross(c1 - a, c2 - a);
            if (n.y < 0f) n = -n;
            n.Normalize();
            float h = (a.y + c1.y + c2.y) / 3f;
            float cx = (a.x + c1.x + c2.x) / 3f;
            float cz = (a.z + c1.z + c2.z) / 3f;
            int sub;
            if (h < -0.25f) sub = FordMask(cx) > 0.45f ? 4 : 3;
            else if (Mathf.Abs(cz - RiverZ(cx)) < 9.5f && h < 0.05f) sub = FordMask(cx) > 0.45f ? 4 : 2;
            else if (n.y < 0.9f) sub = 2;
            else
            {
                // alacalı çimen: düşük frekanslı gürültüyle iki ton
                float k = Mathf.Sin(cx * 0.07f + cz * 0.031f) + Mathf.Sin(cz * 0.09f - cx * 0.02f) * 0.7f + ((i * 7 + j * 13 + half) % 5) * 0.12f;
                sub = k > 0.3f ? 1 : 0;
            }
            b.Tri(sub, a, c1, c2, Vector3.up);
        }

        private static void BuildWater(Transform parent)
        {
            LowPolyBuilder b = new LowPolyBuilder(1);
            for (float x = -240f; x < 240f; x += 6f)
            {
                float x1 = x + 6f;
                Vector3 a = new Vector3(x, WaterLevel, RiverZ(x) - 9.5f);
                Vector3 c = new Vector3(x1, WaterLevel, RiverZ(x1) - 9.5f);
                Vector3 d = new Vector3(x1, WaterLevel, RiverZ(x1) + 9.5f);
                Vector3 e = new Vector3(x, WaterLevel, RiverZ(x) + 9.5f);
                b.Quad(0, a, c, d, e, Vector3.up);
            }
            Mesh m = b.Build("BF_River");
            AddRenderer(parent, "BF_River", m, new[] { BattlefieldMaterials.Get(new Color(0.30f, 0.40f, 0.47f), 0.88f) }, false);
        }

        private static void BuildTrees(Transform parent)
        {
            LowPolyBuilder b = new LowPolyBuilder(3);
            System.Random rng = new System.Random(1453);
            // Koru: batıda yoğun ağaçlık, ırmağa kadar uzanır (gizli sığlığı örter)
            for (int i = 0; i < 120; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rad = Mathf.Sqrt((float)rng.NextDouble());
                float x = KoruCenter.x + Mathf.Cos(ang) * rad * 30f;
                float z = KoruCenter.z + Mathf.Sin(ang) * rad * 24f + 8f;
                if (Mathf.Abs(z - RiverZ(x)) < 10f) continue;
                if (x > -56f) continue; // korunun doğu kenarı açık kalsın (çıkış yolu)
                b.Tree(new Vector3(x, Height(x, z), z), 0.9f + (float)rng.NextDouble() * 0.5f, i * 1.37f);
            }
            // ırmak boyunca batıda ağaç perdesi
            for (int i = 0; i < 40; i++)
            {
                float x = -150f + (float)rng.NextDouble() * 92f;
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                float z = RiverZ(x) + side * (11f + (float)rng.NextDouble() * 6f);
                b.Tree(new Vector3(x, Height(x, z), z), 0.9f + (float)rng.NextDouble() * 0.4f, 100f + i);
            }
            // dağınık ağaçlar (yamaçlar, köy çevresi, kamp ardı)
            for (int i = 0; i < 90; i++)
            {
                float x = -200f + (float)rng.NextDouble() * 400f;
                float z = -120f + (float)rng.NextDouble() * 330f;
                if (Mathf.Abs(z - RiverZ(x)) < 12f) continue;
                if (Mathf.Abs(x) < 70f && z > -50f && z < 52f) continue; // ova açık kalsın
                if (Mathf.Abs(x) < 40f && z > 80f && z < 130f) continue; // kamp alanı
                b.Tree(new Vector3(x, Height(x, z), z), 0.8f + (float)rng.NextDouble() * 0.6f, 200f + i);
            }
            Mesh m = b.Build("BF_Trees");
            Material[] mats =
            {
                BattlefieldMaterials.Get(new Color(0.30f, 0.21f, 0.13f)),
                BattlefieldMaterials.Get(new Color(0.20f, 0.33f, 0.18f)),
                BattlefieldMaterials.Get(new Color(0.27f, 0.40f, 0.21f))
            };
            AddRenderer(parent, "BF_Trees", m, mats, true);
        }

        private static void Tree(this LowPolyBuilder b, Vector3 g, float s, float seed)
        {
            BattlefieldMeshes.AddTree(b, g, s, seed);
        }

        private static void BuildVillage(Transform parent)
        {
            LowPolyBuilder b = new LowPolyBuilder(3);
            Vector3 c = VillageCenter;
            float[,] houses =
            {
                { -8f, -4f, 10f, 5f, 4f, 2.6f }, { 2f, -7f, -6f, 6f, 4.5f, 2.8f }, { 10f, 2f, 20f, 4.5f, 4f, 2.5f },
                { -4f, 7f, -14f, 5.5f, 4f, 2.6f }, { 8f, 11f, 4f, 5f, 4f, 2.4f }, { -14f, 6f, 30f, 4f, 3.6f, 2.4f },
                { 16f, -6f, -20f, 5f, 4f, 2.7f }
            };
            for (int i = 0; i < houses.GetLength(0); i++)
            {
                float x = c.x + houses[i, 0], z = c.z + houses[i, 1];
                BattlefieldMeshes.AddHouse(b, Ground(x, z), houses[i, 2], houses[i, 3], houses[i, 4], houses[i, 5]);
            }
            // mescit ve minaresi (uzaktan siluet)
            Vector3 mg = Ground(c.x + 2f, c.z + 1.5f);
            b.Box(0, mg + Vector3.up * 2f, new Vector3(6f, 4f, 6f));
            b.Prism(1, mg + Vector3.up * 4f, 3.4f, 0f, 2f, 8);
            b.Prism(0, mg + new Vector3(3.6f, 0f, 3.2f), 0.6f, 0.55f, 11f, 8);
            b.Prism(1, mg + new Vector3(3.6f, 11f, 3.2f), 0.62f, 0f, 2.4f, 8);
            Mesh m = b.Build("BF_Village");
            Material[] mats =
            {
                BattlefieldMaterials.Get(new Color(0.78f, 0.72f, 0.62f)),
                BattlefieldMaterials.Get(new Color(0.55f, 0.30f, 0.20f)),
                BattlefieldMaterials.Get(new Color(0.32f, 0.22f, 0.14f))
            };
            AddRenderer(parent, "BF_Village", m, mats, true);
        }

        private static void BuildCamps(Transform parent, Built w)
        {
            // Karaca Bey'in kampı (ırmağın ötesi): koyu çadırlar
            LowPolyBuilder enemy = new LowPolyBuilder(3);
            System.Random rng = new System.Random(77);
            for (int i = 0; i < 16; i++)
            {
                float x = CampCenter.x - 30f + (i % 6) * 12f + (float)rng.NextDouble() * 4f;
                float z = CampCenter.z - 4f + (i / 6) * 11f + (float)rng.NextDouble() * 3f;
                float s = i == 8 ? 1.6f : 0.9f + (float)rng.NextDouble() * 0.3f;
                BattlefieldMeshes.AddTent(enemy, Ground(x, z), s, (float)rng.NextDouble() * 360f);
            }
            AddRenderer(parent, "BF_EnemyCamp", enemy.Build("BF_EnemyCamp"), new[]
            {
                BattlefieldMaterials.Get(new Color(0.42f, 0.36f, 0.30f)),
                BattlefieldMaterials.Get(new Color(0.16f, 0.17f, 0.28f)),
                BattlefieldMaterials.Get(new Color(0.25f, 0.18f, 0.12f))
            }, true);

            // Bizim ordugâh (komuta tepesinin arkası): ak çadırlar, beyin otağı kırmızı şeritli
            LowPolyBuilder ours = new LowPolyBuilder(3);
            for (int i = 0; i < 9; i++)
            {
                float x = -26f + (i % 5) * 13f;
                float z = -74f - (i / 5) * 12f;
                BattlefieldMeshes.AddTent(ours, Ground(x, z), i == 2 ? 1.7f : 1.0f, i * 31f);
            }
            AddRenderer(parent, "BF_OurCamp", ours.Build("BF_OurCamp"), new[]
            {
                BattlefieldMaterials.Get(new Color(0.88f, 0.85f, 0.78f)),
                BattlefieldMaterials.Get(new Color(0.62f, 0.12f, 0.10f)),
                BattlefieldMaterials.Get(new Color(0.30f, 0.20f, 0.12f))
            }, true);

            // Karaca'nın kamp sancakları (uzakta, ırmağın ötesinde dalgalanır)
            Color karaca = new Color(0.12f, 0.13f, 0.24f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = Ground(CampCenter.x - 22f + i * 15f, CampCenter.z - 9f);
                BattlefieldBanner bn = BattlefieldBanner.Create("KaracaBanner_" + i, parent, karaca, new Color(0.55f, 0.48f, 0.30f), 5.5f);
                bn.transform.position = p;
                w.FarBanners.Add(bn.transform);
            }
        }

        private static void BuildMist(Transform parent, Built w)
        {
            w.MistMat = BattlefieldMaterials.Soft(new Color(0.86f, 0.88f, 0.92f, 0.16f));
            if (w.MistMat == null) return;
            Mesh quad = BuildQuad();
            System.Random rng = new System.Random(11);
            for (int i = 0; i < 34; i++)
            {
                float x = -150f + (float)rng.NextDouble() * 300f;
                float z = -10f + (float)rng.NextDouble() * 120f;
                if (i < 12) z = RiverZ(x) + ((float)rng.NextDouble() - 0.5f) * 16f; // ırmağın üstünde daha yoğun
                GameObject go = new GameObject("Mist_" + i);
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(x, Mathf.Max(Height(x, z), WaterLevel) + 1.2f + (float)rng.NextDouble() * 2.2f, z);
                go.transform.localScale = new Vector3(34f + (float)rng.NextDouble() * 26f, 7f + (float)rng.NextDouble() * 4f, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = w.MistMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                w.Mist.Add(go.transform);
            }
        }

        public static Mesh BuildQuad()
        {
            Mesh m = new Mesh { name = "BF_SoftQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Sis katmanlarını kameraya döndürür, yavaşça sürükler; alpha 0..1 ile söner.</summary>
        public static void TickMist(Built w, Camera cam, float time, float alpha)
        {
            if (w.MistMat == null || cam == null) return;
            Color c = w.MistMat.GetColor("_BaseColor");
            c.a = 0.16f * Mathf.Clamp01(alpha);
            w.MistMat.SetColor("_BaseColor", c);
            Vector3 cp = cam.transform.position;
            for (int i = 0; i < w.Mist.Count; i++)
            {
                Transform t = w.Mist[i];
                Vector3 p = t.position;
                p.x += Mathf.Sin(time * 0.05f + i) * 0.01f + 0.012f;
                if (p.x > 160f) p.x = -160f;
                t.position = p;
                Vector3 d = p - cp;
                d.y = 0f;
                if (d.sqrMagnitude > 0.01f) t.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
        }

        /// <summary>Gün saati: StoryTimeOfDay ön ayarı (kuzey = +Z) + PostFx + gök rengi.</summary>
        public static void ApplyTime(Built w, Camera cam, StoryTimeOfDay.Preset p, float fogScale)
        {
            StoryTimeOfDay.ApplySun(w.Sun, p, StoryTimeOfDay.SunRotation(p, 0f));
            StoryTimeOfDay.ApplyAmbient(p, 1f);
            StoryTimeOfDay.ApplyFog(p, fogScale);
            StoryTimeOfDay.ApplyBackground(cam, p);
            if (w.PostFx == null)
            {
                w.PostFx = StoryTimeOfDay.ApplyPostFx(cam, p);
                // keçe: doygunluk hafif kısık, kontrast düşük, kutudaki diorama vinyeti, yumuşak bloom
                BattlefieldFeltSky.TunePost(w.PostFx, -6f, 3f, 0.24f, 0.25f, 1.05f);
            }
            else StoryTimeOfDay.UpdatePostFx(w.PostFx, p);
            ApplyFeltTime(w, p);
        }
    }
}
