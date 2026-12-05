using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.NightmareFather
{
    /// <summary>
    /// Kâbus 3'ün kayan mekânı: sarayın, haremin, ahırın, selamlığın ve mabeynin birbirine açılan bozulmuş parçaları.
    /// Her parça ayrı bir oda olarak (birbirinden uzakta) kurulur; bir kapıdan geçmek, kısa bir kararmayla öbür
    /// parçaya çıkmaktır (rüya mantığı). Her odada kapılar sırayla yanar: yanan kapıya varınca kapı mühürlenir ve
    /// başka bir kapı yanar; son kapı bir sonraki parçaya açılır. Son kapı her zaman divana döner.
    /// Bütün geometri prosedüreldir (kutu / silindir, URP Lit), collider'lıdır.
    /// </summary>
    public static class NightmareFatherWorld
    {
        public enum DoorState
        {
            Closed,
            Open,
            Sealed
        }

        public class Door
        {
            public Vector3 Center;      // eşiğin ortası (zemin)
            public Vector3 Inward;      // odanın içine bakan birim yön
            public float Width;
            public GameObject Panel;    // kapalıyken kanat (collider'lı)
            public GameObject Seal;     // mühürlüyken kırmızı ipler
            public GameObject Glow;     // açıkken yanan çerçeve
            public Light Light;
            public DoorState State;

            public bool Contains(Vector3 p)
            {
                Vector3 d = p - Center;
                d.y = 0f;
                float depth = Vector3.Dot(d, Inward);
                Vector3 right = Vector3.Cross(Vector3.up, Inward);
                float lateral = Mathf.Abs(Vector3.Dot(d, right));
                return depth < 0.75f && depth > -2.5f && lateral < Width * 0.5f + 0.15f;
            }

            public void SetState(DoorState s)
            {
                State = s;
                if (Panel != null) Panel.SetActive(s != DoorState.Open);
                if (Seal != null) Seal.SetActive(s == DoorState.Sealed);
                if (Glow != null) Glow.SetActive(s == DoorState.Open);
                if (Light != null) Light.enabled = s == DoorState.Open;
            }
        }

        public class Zone
        {
            public string Name;
            public Vector3 Origin;
            public Vector3 Min;
            public Vector3 Max;
            public Vector3 Spawn;
            public float SpawnYaw;
            public Vector3 Emerge;
            public readonly List<Door> Exits = new List<Door>();   // yanma sırasıyla; sonuncusu bir sonraki parçaya açılır
            public Door Entry;                                      // içeri girilen kapı (arkanda mühürlü)
            public readonly List<Light> Lamps = new List<Light>();
            public readonly List<Transform> Ropes = new List<Transform>();

            // Yalnızca divan
            public GameObject WallShadow;
            public Vector3 ThroneFront;
            public Vector3 ThroneSeat;
            public Vector3 FinalSpawn;
            public Door BigDoor;

            public Vector3 Clamp(Vector3 p, float margin)
            {
                p.x = Mathf.Clamp(p.x, Min.x + margin, Max.x - margin);
                p.z = Mathf.Clamp(p.z, Min.z + margin, Max.z - margin);
                p.y = 0f;
                return p;
            }

            public bool Inside(Vector3 p)
            {
                return p.x > Min.x && p.x < Max.x && p.z > Min.z && p.z < Max.z;
            }
        }

        private class Gap
        {
            public float Center;
            public float Width;
            public float Height;
        }

        private class Palette
        {
            public Material Floor;
            public Material Wall;
            public Material Ceiling;
            public Material Wood;
            public Material DarkWood;
            public Material Carpet;
            public Material Gold;
            public Material Seal;
            public Material Void;
            public Material Hay;
            public Material Tile;
            public Material Cloth;
            public Material Silver;
            public Material Copper;
            public Material Shadow;
            public Material Kandil;
            public Material Rope;
            public Material Stone;
        }

        private static Palette _p;

        public const int ZoneDivan = 0;
        public const int ZoneHarem = 1;
        public const int ZoneStable = 2;
        public const int ZoneFeast = 3;
        public const int ZoneMabeyn = 4;

        public static Zone[] Build(Transform parent)
        {
            Transform root = new GameObject("NF_World").transform;
            root.SetParent(parent, false);
            BuildPalette();

            Zone[] zones = new Zone[5];
            zones[ZoneDivan] = BuildDivan(root, new Vector3(0f, 0f, 0f));
            zones[ZoneHarem] = BuildHarem(root, new Vector3(100f, 0f, 0f));
            zones[ZoneStable] = BuildStable(root, new Vector3(200f, 0f, 0f));
            zones[ZoneFeast] = BuildFeast(root, new Vector3(300f, 0f, 0f));
            zones[ZoneMabeyn] = BuildMabeyn(root, new Vector3(400f, 0f, 0f));
            return zones;
        }

        private static void BuildPalette()
        {
            _p = new Palette
            {
                Floor = TrainingVisualUtils.CreateMaterial(new Color(0.13f, 0.11f, 0.15f), 0.18f),
                Wall = TrainingVisualUtils.CreateMaterial(new Color(0.33f, 0.30f, 0.38f), 0.05f),
                Ceiling = TrainingVisualUtils.CreateMaterial(new Color(0.06f, 0.05f, 0.08f), 0.05f),
                Wood = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.15f, 0.11f), 0.15f),
                DarkWood = TrainingVisualUtils.CreateMaterial(new Color(0.11f, 0.07f, 0.06f), 0.15f),
                Carpet = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.06f, 0.08f), 0.05f),
                Gold = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.42f, 0.2f), 0.5f, 0.6f,
                    new Color(0.55f, 0.34f, 0.10f)),
                Seal = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.04f, 0.06f), 0.3f, 0f,
                    new Color(0.30f, 0.01f, 0.02f)),
                Void = TrainingVisualUtils.CreateMaterial(new Color(0f, 0f, 0f), 0f),
                Hay = TrainingVisualUtils.CreateMaterial(new Color(0.38f, 0.32f, 0.17f), 0.05f),
                Tile = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.30f, 0.40f), 0.35f),
                Cloth = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.12f, 0.26f), 0.05f),
                Silver = TrainingVisualUtils.CreateMaterial(new Color(0.75f, 0.76f, 0.80f), 0.85f, 0.9f,
                    new Color(0.10f, 0.10f, 0.13f)),
                Copper = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.34f, 0.20f), 0.7f, 0.85f,
                    new Color(0.12f, 0.05f, 0.02f)),
                Shadow = TrainingVisualUtils.CreateMaterial(new Color(0.005f, 0.003f, 0.01f), 0f),
                Kandil = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.17f, 0.12f), 0.6f, 0.4f),
                Rope = TrainingVisualUtils.CreateMaterial(new Color(0.50f, 0.04f, 0.05f), 0.2f, 0f,
                    new Color(0.16f, 0.01f, 0.01f)),
                Stone = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.27f, 0.31f), 0.1f)
            };
        }

        // ------------------------------------------------------------------
        // Parça 0 — Divan (başlangıç ve son)
        // ------------------------------------------------------------------

        private static Zone BuildDivan(Transform root, Vector3 o)
        {
            const float W = 14f;
            const float L = 27f;
            const float H = 6f;
            Transform z = Group(root, "Zone_Divan", o);
            Zone zone = NewZone("Divan", o, W, L);

            // Kapılar: önce batı duvarındaki yan kapı yanar (mühürlenir), sonra güneydeki büyük kapı.
            Door side = AddDoorW(z, zone, o, W, 11f, 1.6f, 2.6f);
            Door big = AddDoorS(z, zone, o, 0f, 2.8f, 3.4f);
            zone.Exits.Add(side);
            zone.Exits.Add(big);
            zone.BigDoor = big;

            BuildRoomShell(z, o, W, L, H, _p.Floor, _p.Wall,
                S(Gp(0f, 2.8f, 3.4f)), N(), Ea(), Wa(Gp(11f, 1.6f, 2.6f)));

            // Halı: kapıdan tahta.
            Deco(z, "Carpet", o + new Vector3(0f, 0.01f, 12f), new Vector3(2.6f, 0.02f, 22f), _p.Carpet);

            // İki sıra sütun.
            float[] cz = { 4.5f, 9.5f, 14.5f, 19.5f };
            for (int i = 0; i < cz.Length; i++)
            {
                Column(z, o + new Vector3(-3.6f, 0f, cz[i]), 0.95f, H, _p.Stone);
                Column(z, o + new Vector3(3.6f, 0f, cz[i]), 0.95f, H, _p.Stone);
            }

            // Kürsü ve boş taht.
            Solid(z, "Dais", o + new Vector3(0f, 0.22f, 25.6f), new Vector3(6f, 0.44f, 2.8f), _p.Wood);
            Solid(z, "DaisStep", o + new Vector3(0f, 0.11f, 23.9f), new Vector3(4f, 0.22f, 0.6f), _p.Wood);
            Vector3 seat = o + new Vector3(0f, 0.44f, 25.9f);
            Deco(z, "Throne_Seat", seat + new Vector3(0f, 0.3f, 0f), new Vector3(1.6f, 0.6f, 1.1f), _p.DarkWood);
            Deco(z, "Throne_Back", seat + new Vector3(0f, 1.3f, 0.5f), new Vector3(1.6f, 1.6f, 0.18f), _p.DarkWood);
            Deco(z, "Throne_Cushion", seat + new Vector3(0f, 0.64f, -0.05f), new Vector3(1.4f, 0.1f, 0.9f), _p.Carpet);
            Deco(z, "Throne_ArmL", seat + new Vector3(-0.78f, 0.8f, 0f), new Vector3(0.14f, 0.4f, 1.0f), _p.Gold);
            Deco(z, "Throne_ArmR", seat + new Vector3(0.78f, 0.8f, 0f), new Vector3(0.14f, 0.4f, 1.0f), _p.Gold);
            zone.ThroneSeat = seat;
            zone.ThroneFront = o + new Vector3(0f, 0f, 22.9f);

            // Sivri kemer (tahtın üstünde, arka duvarda iki eğik kol).
            Deco(z, "Arch_L", o + new Vector3(-1.25f, 3.75f, 26.8f), new Vector3(0.35f, 3.2f, 0.2f), _p.Gold)
                .transform.localRotation = Quaternion.Euler(0f, 0f, -24f);
            Deco(z, "Arch_R", o + new Vector3(1.25f, 3.75f, 26.8f), new Vector3(0.35f, 3.2f, 0.2f), _p.Gold)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 24f);
            Deco(z, "Arch_PostL", o + new Vector3(-1.95f, 1.2f, 26.8f), new Vector3(0.35f, 2.4f, 0.2f), _p.Gold);
            Deco(z, "Arch_PostR", o + new Vector3(1.95f, 1.2f, 26.8f), new Vector3(0.35f, 2.4f, 0.2f), _p.Gold);

            // Sönük kandil (zincirle sarkar; hiç yanmaz).
            Deco(z, "Kandil_Chain", o + new Vector3(0f, 4.8f, 24.6f), new Vector3(0.03f, 2.4f, 0.03f), _p.Kandil);
            GameObject kandil = TrainingVisualUtils.CreatePart("Kandil", PrimitiveType.Sphere, z,
                o + new Vector3(0f, 3.5f, 24.6f) - z.position, Vector3.zero, new Vector3(0.6f, 0.38f, 0.6f), _p.Kandil);
            kandil.name = "Kandil_Sonuk";

            // Duvardaki gölge: kavuklu, dik, kımıltısız bir adam (tahttan büyük).
            zone.WallShadow = BuildWallShadow(z, o + new Vector3(0f, 0f, 26.82f));

            // Tahtın dibinden duvara vuran soğuk ışık (gölgeyi okutan tek ışık).
            Lamp(zone, z, o + new Vector3(0f, 0.6f, 23.6f), new Color(0.55f, 0.48f, 0.9f), 1.4f, 7f);
            Lamp(zone, z, o + new Vector3(-6f, 2.6f, 6f), new Color(0.45f, 0.95f, 0.55f), 0.7f, 4.5f);
            Lamp(zone, z, o + new Vector3(6f, 2.6f, 16f), new Color(0.45f, 0.95f, 0.55f), 0.7f, 4.5f);

            zone.Spawn = o + new Vector3(0f, 0f, 20.2f);
            zone.SpawnYaw = 0f;
            zone.Emerge = zone.ThroneFront;
            zone.FinalSpawn = o + new Vector3(0f, 0f, 1.6f);
            return zone;
        }

        private static GameObject BuildWallShadow(Transform z, Vector3 wallBase)
        {
            GameObject g = new GameObject("WallShadow");
            g.transform.SetParent(z, false);
            g.transform.position = wallBase;
            Transform t = g.transform;
            // Duvara yapışık ince kutular; ~4.6 m boyunda.
            Part(t, "Robe", new Vector3(0f, 1.45f, 0f), new Vector3(2.1f, 2.9f, 0.02f));
            Part(t, "Torso", new Vector3(0f, 3.15f, 0f), new Vector3(1.55f, 1.0f, 0.02f));
            Part(t, "Shoulders", new Vector3(0f, 3.62f, 0f), new Vector3(1.9f, 0.3f, 0.02f));
            Part(t, "Head", new Vector3(0f, 4.05f, 0f), new Vector3(0.6f, 0.6f, 0.02f));
            Part(t, "Kavuk", new Vector3(0f, 4.55f, 0f), new Vector3(0.95f, 0.75f, 0.02f));
            Part(t, "KavukTop", new Vector3(0f, 5.0f, 0f), new Vector3(0.6f, 0.3f, 0.02f));
            Part(t, "Sleeve_L", new Vector3(-1.05f, 2.6f, 0f), new Vector3(0.38f, 1.8f, 0.02f));
            Part(t, "Sleeve_R", new Vector3(1.05f, 2.6f, 0f), new Vector3(0.38f, 1.8f, 0.02f));
            return g;
        }

        private static void Part(Transform parent, string name, Vector3 local, Vector3 size)
        {
            TrainingVisualUtils.CreatePart(name, PrimitiveType.Cube, parent, local, Vector3.zero, size, _p.Shadow);
        }

        // ------------------------------------------------------------------
        // Parça 1 — Harem koridoru (yılan gibi kıvrılan bölmeler)
        // ------------------------------------------------------------------

        private static Zone BuildHarem(Transform root, Vector3 o)
        {
            const float W = 9f;
            const float L = 36f;
            const float H = 3.4f;
            Transform z = Group(root, "Zone_Harem", o);
            Zone zone = NewZone("Harem", o, W, L);

            zone.Entry = AddDoorS(z, zone, o, -2.5f, 1.6f, 2.6f);
            // Önce koridorun ucundaki kapı yanar ve mühürlenir; sonra ortadaki batı kapısı (geri dönmek zorundasın).
            Door end = AddDoorN(z, zone, o, L, 2.6f, 1.6f, 2.6f);
            Door mid = AddDoorW(z, zone, o, W, 17.5f, 1.6f, 2.6f);
            zone.Exits.Add(end);
            zone.Exits.Add(mid);

            BuildRoomShell(z, o, W, L, H, _p.Tile, _p.Wall,
                S(Gp(-2.5f, 1.6f, 2.6f)), N(Gp(2.6f, 1.6f, 2.6f)), Ea(), Wa(Gp(17.5f, 1.6f, 2.6f)));

            // Yılan bölmeler: soldan / sağdan dönüşümlü; aralar 2.2 m.
            Partition(z, o, 7f, -W / 2f, 2.3f, H, _p.Wall);
            Partition(z, o, 14f, -2.3f, W / 2f, H, _p.Wall);
            Partition(z, o, 21f, -W / 2f, 2.3f, H, _p.Wall);
            Partition(z, o, 28f, -2.3f, W / 2f, H, _p.Wall);

            // Yol halıları ve kapalı oda kapıları (süs).
            float[] rz = { 3.5f, 10.5f, 17.5f, 24.5f, 32f };
            for (int i = 0; i < rz.Length; i++)
            {
                Deco(z, "Runner_" + i, o + new Vector3(0f, 0.01f, rz[i]), new Vector3(6.5f, 0.02f, 1.4f), _p.Carpet);
            }
            float[] dz = { 4f, 11f, 25f, 31.5f };
            for (int i = 0; i < dz.Length; i++)
            {
                float x = i % 2 == 0 ? W / 2f - 0.08f : -W / 2f + 0.08f;
                Deco(z, "ClosedDoor_" + i, o + new Vector3(x, 1.2f, dz[i]), new Vector3(0.1f, 2.4f, 1.3f), _p.DarkWood);
            }

            Lamp(zone, z, o + new Vector3(3.6f, 2.6f, 3.5f), new Color(0.45f, 0.95f, 0.55f), 0.8f, 4.2f);
            Lamp(zone, z, o + new Vector3(-3.6f, 2.6f, 10.5f), new Color(0.45f, 0.95f, 0.55f), 0.8f, 4.2f);
            Lamp(zone, z, o + new Vector3(3.6f, 2.6f, 17.5f), new Color(0.45f, 0.95f, 0.55f), 0.8f, 4.2f);
            Lamp(zone, z, o + new Vector3(-3.6f, 2.6f, 24.5f), new Color(0.45f, 0.95f, 0.55f), 0.8f, 4.2f);
            Lamp(zone, z, o + new Vector3(0f, 2.6f, 32f), new Color(0.45f, 0.95f, 0.55f), 0.8f, 4.2f);

            zone.Spawn = o + new Vector3(-2.5f, 0f, 1.5f);
            zone.SpawnYaw = 0f;
            zone.Emerge = o + new Vector3(-2.5f, 0f, 0.6f);
            return zone;
        }

        // ------------------------------------------------------------------
        // Parça 2 — Ahır (bölmeler, saman yığınları, açık ambar kapısı)
        // ------------------------------------------------------------------

        private static Zone BuildStable(Transform root, Vector3 o)
        {
            const float W = 13f;
            const float L = 32f;
            const float H = 4f;
            Transform z = Group(root, "Zone_Stable", o);
            Zone zone = NewZone("Ahir", o, W, L);

            zone.Entry = AddDoorS(z, zone, o, 0f, 1.6f, 2.6f);
            Door end = AddDoorN(z, zone, o, L, -3f, 1.6f, 2.6f);
            // İkinci kapı: doğu duvarındaki ambar kapısı (aralık kalmış olan).
            Door ambar = AddDoorE(z, zone, o, W, 9f, 1.8f, 2.6f);
            zone.Exits.Add(end);
            zone.Exits.Add(ambar);

            BuildRoomShell(z, o, W, L, H, _p.Hay, _p.Wood,
                S(Gp(0f, 1.6f, 2.6f)), N(Gp(-3f, 1.6f, 2.6f)), Ea(Gp(9f, 1.8f, 2.6f)), Wa());

            // Bölme duvarları (2.2 m), iki yanda.
            float[] sz = { 4f, 7.5f, 11f, 14.5f, 18f, 21.5f, 25f, 28.5f };
            for (int i = 0; i < sz.Length; i++)
            {
                if (Mathf.Abs(sz[i] - 9f) < 1.6f) continue; // ambar kapısının önü boş
                Solid(z, "StallL_" + i, o + new Vector3(-W / 2f + 1.45f, 1.1f, sz[i]), new Vector3(2.9f, 2.2f, 0.2f), _p.Wood);
                Solid(z, "StallR_" + i, o + new Vector3(W / 2f - 1.45f, 1.1f, sz[i]), new Vector3(2.9f, 2.2f, 0.2f), _p.Wood);
            }

            // Ortadaki koridorda kademeli saman yığınları ve direkler (görüşü keser).
            Solid(z, "Hay_1", o + new Vector3(-1.4f, 1.0f, 8.5f), new Vector3(1.8f, 2.0f, 1.4f), _p.Hay);
            Solid(z, "Hay_2", o + new Vector3(1.6f, 1.0f, 13.5f), new Vector3(1.8f, 2.0f, 1.4f), _p.Hay);
            Solid(z, "Hay_3", o + new Vector3(-1.2f, 1.0f, 19f), new Vector3(2.0f, 2.0f, 1.4f), _p.Hay);
            Solid(z, "Hay_4", o + new Vector3(1.7f, 1.0f, 24f), new Vector3(1.8f, 2.0f, 1.4f), _p.Hay);
            Solid(z, "Hay_5", o + new Vector3(-0.6f, 0.55f, 28.8f), new Vector3(1.4f, 1.1f, 1.2f), _p.Hay);
            float[] pz = { 3f, 10.5f, 17f, 22f, 27f };
            for (int i = 0; i < pz.Length; i++)
            {
                Solid(z, "PostL_" + i, o + new Vector3(-3.5f, H / 2f, pz[i]), new Vector3(0.3f, H, 0.3f), _p.DarkWood);
                Solid(z, "PostR_" + i, o + new Vector3(3.5f, H / 2f, pz[i]), new Vector3(0.3f, H, 0.3f), _p.DarkWood);
            }

            // Akça'nın boş bölmesi: yere devrilmiş yem kovası.
            GameObject bucket = TrainingVisualUtils.CreatePart("FeedBucket", PrimitiveType.Cylinder, z,
                o + new Vector3(-W / 2f + 1.2f, 0.2f, 16.2f), new Vector3(90f, 0f, 20f), new Vector3(0.45f, 0.25f, 0.45f), _p.Wood);
            bucket.name = "Akca_FeedBucket";

            // Tavan kirişleri.
            for (int i = 0; i < 6; i++)
            {
                Deco(z, "Beam_" + i, o + new Vector3(0f, H - 0.25f, 3f + i * 5.2f), new Vector3(W, 0.25f, 0.3f), _p.DarkWood);
            }

            Lamp(zone, z, o + new Vector3(0f, 3f, 5f), new Color(1f, 0.62f, 0.32f), 0.7f, 4.5f);
            Lamp(zone, z, o + new Vector3(0f, 3f, 16f), new Color(1f, 0.62f, 0.32f), 0.6f, 4.5f);
            Lamp(zone, z, o + new Vector3(0f, 3f, 26f), new Color(1f, 0.62f, 0.32f), 0.7f, 4.5f);

            zone.Spawn = o + new Vector3(0f, 0f, 1.5f);
            zone.SpawnYaw = 0f;
            zone.Emerge = o + new Vector3(0f, 0f, 0.6f);
            return zone;
        }

        // ------------------------------------------------------------------
        // Parça 3 — Selamlık, ziyafet sofrası (iki kadeh yan yana)
        // ------------------------------------------------------------------

        private static Zone BuildFeast(Transform root, Vector3 o)
        {
            const float W = 15f;
            const float L = 30f;
            const float H = 4.4f;
            Transform z = Group(root, "Zone_Feast", o);
            Zone zone = NewZone("Ziyafet", o, W, L);

            zone.Entry = AddDoorS(z, zone, o, 0f, 1.6f, 2.6f);
            Door end = AddDoorN(z, zone, o, L, 4.5f, 1.6f, 2.6f);
            Door west = AddDoorW(z, zone, o, W, 7f, 1.6f, 2.6f);
            zone.Exits.Add(end);
            zone.Exits.Add(west);

            BuildRoomShell(z, o, W, L, H, _p.Floor, _p.Wall,
                S(Gp(0f, 1.6f, 2.6f)), N(Gp(4.5f, 1.6f, 2.6f)), Ea(), Wa(Gp(7f, 1.6f, 2.6f)));

            // Uzun, alçak sofra (geçit vermez ama görüşü kesmez) ve minderler.
            Solid(z, "Sofra", o + new Vector3(0f, 0.22f, 14.5f), new Vector3(2.0f, 0.44f, 16f), _p.DarkWood);
            Deco(z, "SofraCloth", o + new Vector3(0f, 0.45f, 14.5f), new Vector3(2.2f, 0.02f, 16.2f), _p.Carpet);
            for (int i = 0; i < 7; i++)
            {
                float cz = 7.5f + i * 2.3f;
                Deco(z, "CushionL_" + i, o + new Vector3(-1.6f, 0.12f, cz), new Vector3(0.9f, 0.24f, 0.9f), _p.Cloth);
                Deco(z, "CushionR_" + i, o + new Vector3(1.6f, 0.12f, cz), new Vector3(0.9f, 0.24f, 0.9f), _p.Cloth);
                Deco(z, "Plate_" + i, o + new Vector3(i % 2 == 0 ? -0.5f : 0.5f, 0.47f, cz), new Vector3(0.4f, 0.02f, 0.4f), _p.Copper);
            }
            // İki kadeh yan yana: gümüş (veliahdın) ve bakır (seninki).
            Cup(z, o + new Vector3(-0.28f, 0.46f, 14.6f), _p.Silver, "Kadeh_Gumus");
            Cup(z, o + new Vector3(0.28f, 0.46f, 14.6f), _p.Copper, "Kadeh_Bakir");
            GameObject spotGo = new GameObject("CupLight");
            spotGo.transform.SetParent(z, false);
            spotGo.transform.position = o + new Vector3(0f, 3.4f, 14.6f);
            spotGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Light spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.spotAngle = 22f;
            spot.range = 5f;
            spot.intensity = 3.2f;
            spot.color = new Color(0.75f, 0.78f, 1f);
            spot.shadows = LightShadows.None;
            // Baş köşede boş sedye.
            Solid(z, "Sedye", o + new Vector3(0f, 0.35f, 24.2f), new Vector3(1.0f, 0.3f, 2.1f), _p.Wood);
            Deco(z, "Sedye_Pole_L", o + new Vector3(-0.55f, 0.45f, 24.2f), new Vector3(0.08f, 0.08f, 3.0f), _p.DarkWood);
            Deco(z, "Sedye_Pole_R", o + new Vector3(0.55f, 0.45f, 24.2f), new Vector3(0.08f, 0.08f, 3.0f), _p.DarkWood);

            // Sütunlar ve paravanlar.
            float[] cz2 = { 5f, 10f, 15f, 20f, 25f };
            for (int i = 0; i < cz2.Length; i++)
            {
                Column(z, o + new Vector3(-4.6f, 0f, cz2[i]), 1.0f, H, _p.Stone);
                Column(z, o + new Vector3(4.6f, 0f, cz2[i]), 1.0f, H, _p.Stone);
            }
            Solid(z, "Screen_1", o + new Vector3(-6.2f, 1.1f, 12.5f), new Vector3(0.15f, 2.2f, 2.2f), _p.Cloth)
                .transform.localRotation = Quaternion.Euler(0f, 25f, 0f);
            Solid(z, "Screen_2", o + new Vector3(6.2f, 1.1f, 17.5f), new Vector3(0.15f, 2.2f, 2.2f), _p.Cloth)
                .transform.localRotation = Quaternion.Euler(0f, -25f, 0f);
            Solid(z, "Screen_3", o + new Vector3(-6.0f, 1.1f, 22.5f), new Vector3(0.15f, 2.2f, 2.2f), _p.Cloth)
                .transform.localRotation = Quaternion.Euler(0f, -20f, 0f);
            // Haremin perdesi (doğu duvarı boyunca, sarkan kumaş).
            for (int i = 0; i < 6; i++)
            {
                Deco(z, "Curtain_" + i, o + new Vector3(W / 2f - 0.35f, 2.1f, 4f + i * 4.2f), new Vector3(0.08f, 4.2f, 1.6f), _p.Cloth);
            }

            Lamp(zone, z, o + new Vector3(-4.6f, 3f, 7.5f), new Color(1f, 0.62f, 0.32f), 0.6f, 4.5f);
            Lamp(zone, z, o + new Vector3(4.6f, 3f, 12.5f), new Color(1f, 0.62f, 0.32f), 0.6f, 4.5f);
            Lamp(zone, z, o + new Vector3(-4.6f, 3f, 20f), new Color(1f, 0.62f, 0.32f), 0.6f, 4.5f);

            zone.Spawn = o + new Vector3(0f, 0f, 1.5f);
            zone.SpawnYaw = 0f;
            zone.Emerge = o + new Vector3(0f, 0f, 0.6f);
            return zone;
        }

        private static void Cup(Transform z, Vector3 pos, Material m, string name)
        {
            GameObject cup = new GameObject(name);
            cup.transform.SetParent(z, false);
            cup.transform.position = pos;
            TrainingVisualUtils.CreatePart("Foot", PrimitiveType.Cylinder, cup.transform, new Vector3(0f, 0.01f, 0f),
                Vector3.zero, new Vector3(0.1f, 0.01f, 0.1f), m);
            TrainingVisualUtils.CreatePart("Stem", PrimitiveType.Cylinder, cup.transform, new Vector3(0f, 0.06f, 0f),
                Vector3.zero, new Vector3(0.025f, 0.05f, 0.025f), m);
            TrainingVisualUtils.CreatePart("Bowl", PrimitiveType.Cylinder, cup.transform, new Vector3(0f, 0.15f, 0f),
                Vector3.zero, new Vector3(0.12f, 0.05f, 0.12f), m);
        }

        // ------------------------------------------------------------------
        // Parça 4 — Mabeyn: sütun ormanı ve sarkan mühür ipleri
        // ------------------------------------------------------------------

        private static Zone BuildMabeyn(Transform root, Vector3 o)
        {
            const float W = 17f;
            const float L = 30f;
            const float H = 5.2f;
            Transform z = Group(root, "Zone_Mabeyn", o);
            Zone zone = NewZone("Mabeyn", o, W, L);

            zone.Entry = AddDoorS(z, zone, o, 0f, 1.6f, 2.6f);
            Door east = AddDoorE(z, zone, o, W, 24f, 1.6f, 2.6f);
            Door west = AddDoorW(z, zone, o, W, 13f, 1.6f, 2.6f);
            Door crown = AddDoorN(z, zone, o, L, 0f, 2.4f, 3.4f);  // taç kapı: divana açılır
            zone.Exits.Add(east);
            zone.Exits.Add(west);
            zone.Exits.Add(crown);

            // Mabeyn açık bir avlu: tavan yok, yalnızca sis.
            BuildRoomShell(z, o, W, L, H, _p.Stone, _p.Wall,
                S(Gp(0f, 1.6f, 2.6f)), N(Gp(0f, 2.4f, 3.4f)), Ea(Gp(24f, 1.6f, 2.6f)), Wa(Gp(13f, 1.6f, 2.6f)), false);

            // Kaydırmalı sütun ızgarası.
            float[] rows = { 5f, 10f, 20f, 25f };
            for (int r = 0; r < rows.Length; r++)
            {
                float shift = r % 2 == 0 ? 0f : 1.0f;
                float[] xs = { -5.6f + shift, -1.9f + shift, 1.9f - shift, 5.6f - shift };
                for (int i = 0; i < xs.Length; i++) Column(z, o + new Vector3(xs[i], 0f, rows[r]), 1.1f, 4.4f, _p.Stone);
            }
            // Ortada şadırvan.
            GameObject fount = TrainingVisualUtils.CreatePart("Sadirvan", PrimitiveType.Cylinder, z,
                o + new Vector3(0f, 0.35f, 15f), Vector3.zero, new Vector3(2.6f, 0.35f, 2.6f), _p.Stone, false);
            fount.name = "Sadirvan";
            TrainingVisualUtils.CreatePart("Sadirvan_Water", PrimitiveType.Cylinder, z,
                o + new Vector3(0f, 0.71f, 15f), Vector3.zero, new Vector3(2.3f, 0.01f, 2.3f), _p.Void);

            // Sarkan mühür ipleri (çarpışmasız; hafifçe sallanır). Her biri bir karar.
            System.Random rng = new System.Random(1453);
            for (int i = 0; i < 46; i++)
            {
                float x = (float)rng.NextDouble() * (W - 2f) - (W / 2f - 1f);
                float zz = 2.5f + (float)rng.NextDouble() * (L - 5f);
                float len = 2.6f + (float)rng.NextDouble() * 2.0f;
                GameObject pivot = new GameObject("Rope_" + i);
                pivot.transform.SetParent(z, false);
                pivot.transform.localPosition = o + new Vector3(x, H + 0.4f, zz);
                TrainingVisualUtils.CreatePart("Strand", PrimitiveType.Cylinder, pivot.transform,
                    new Vector3(0f, -len / 2f, 0f), Vector3.zero, new Vector3(0.035f, len / 2f, 0.035f), _p.Rope);
                TrainingVisualUtils.CreatePart("SealWax", PrimitiveType.Sphere, pivot.transform,
                    new Vector3(0f, -len, 0f), Vector3.zero, new Vector3(0.16f, 0.1f, 0.16f), _p.Seal);
                zone.Ropes.Add(pivot.transform);
            }

            Lamp(zone, z, o + new Vector3(-6.5f, 3.2f, 8f), new Color(0.45f, 0.95f, 0.55f), 0.7f, 5f);
            Lamp(zone, z, o + new Vector3(6.5f, 3.2f, 18f), new Color(0.45f, 0.95f, 0.55f), 0.7f, 5f);
            Lamp(zone, z, o + new Vector3(0f, 1.4f, 15f), new Color(0.55f, 0.48f, 0.9f), 0.9f, 5f);

            zone.Spawn = o + new Vector3(0f, 0f, 1.5f);
            zone.SpawnYaw = 0f;
            zone.Emerge = o + new Vector3(0f, 0f, 0.6f);
            return zone;
        }

        // ------------------------------------------------------------------
        // Oda kabuğu ve kapılar
        // ------------------------------------------------------------------

        private const float WallT = 0.3f;

        private static Zone NewZone(string name, Vector3 o, float w, float l)
        {
            return new Zone
            {
                Name = name,
                Origin = o,
                Min = o + new Vector3(-w / 2f, 0f, 0f),
                Max = o + new Vector3(w / 2f, 0f, l)
            };
        }

        private static Transform Group(Transform root, string name, Vector3 o)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.position = Vector3.zero; // parçalar dünya koordinatıyla yerleştirilir
            return t;
        }

        private static Gap Gp(float center, float width, float height)
        {
            return new Gap { Center = center, Width = width, Height = height };
        }

        private static Gap[] S(params Gap[] g) { return g; }
        private static Gap[] N(params Gap[] g) { return g; }
        private static Gap[] Ea(params Gap[] g) { return g; }
        private static Gap[] Wa(params Gap[] g) { return g; }

        /// <summary>Zemin, (isteğe bağlı) tavan ve kapı boşluklu dört duvar. Güney z=0, kuzey z=L, doğu x=+W/2, batı x=-W/2.</summary>
        private static void BuildRoomShell(Transform z, Vector3 o, float w, float l, float h, Material floor, Material wall,
            Gap[] south, Gap[] north, Gap[] east, Gap[] west, bool ceiling = true)
        {
            Solid(z, "Floor", o + new Vector3(0f, -0.25f, l / 2f), new Vector3(w + 1f, 0.5f, l + 1f), floor);
            if (ceiling) Deco(z, "Ceiling", o + new Vector3(0f, h + 0.1f, l / 2f), new Vector3(w + 1f, 0.2f, l + 1f), _p.Ceiling);

            WallAlongX(z, "Wall_S", o, -WallT / 2f, -w / 2f - WallT, w / 2f + WallT, h, south, wall);
            WallAlongX(z, "Wall_N", o, l + WallT / 2f, -w / 2f - WallT, w / 2f + WallT, h, north, wall);
            WallAlongZ(z, "Wall_E", o, w / 2f + WallT / 2f, 0f, l, h, east, wall);
            WallAlongZ(z, "Wall_W", o, -w / 2f - WallT / 2f, 0f, l, h, west, wall);
        }

        private static void WallAlongX(Transform z, string name, Vector3 o, float zPos, float x0, float x1, float h,
            Gap[] gaps, Material mat)
        {
            List<Gap> gs = new List<Gap>(gaps);
            gs.Sort((a, b) => a.Center.CompareTo(b.Center));
            float cur = x0;
            for (int i = 0; i < gs.Count; i++)
            {
                float g0 = gs[i].Center - gs[i].Width / 2f;
                float g1 = gs[i].Center + gs[i].Width / 2f;
                if (g0 > cur) Solid(z, name + "_" + i, o + new Vector3((cur + g0) / 2f, h / 2f, zPos), new Vector3(g0 - cur, h, WallT), mat);
                Solid(z, name + "_Lintel_" + i, o + new Vector3(gs[i].Center, (gs[i].Height + h) / 2f, zPos),
                    new Vector3(gs[i].Width, h - gs[i].Height, WallT), mat);
                cur = g1;
            }
            if (x1 > cur) Solid(z, name + "_End", o + new Vector3((cur + x1) / 2f, h / 2f, zPos), new Vector3(x1 - cur, h, WallT), mat);
        }

        private static void WallAlongZ(Transform z, string name, Vector3 o, float xPos, float z0, float z1, float h,
            Gap[] gaps, Material mat)
        {
            List<Gap> gs = new List<Gap>(gaps);
            gs.Sort((a, b) => a.Center.CompareTo(b.Center));
            float cur = z0;
            for (int i = 0; i < gs.Count; i++)
            {
                float g0 = gs[i].Center - gs[i].Width / 2f;
                float g1 = gs[i].Center + gs[i].Width / 2f;
                if (g0 > cur) Solid(z, name + "_" + i, o + new Vector3(xPos, h / 2f, (cur + g0) / 2f), new Vector3(WallT, h, g0 - cur), mat);
                Solid(z, name + "_Lintel_" + i, o + new Vector3(xPos, (gs[i].Height + h) / 2f, gs[i].Center),
                    new Vector3(WallT, h - gs[i].Height, gs[i].Width), mat);
                cur = g1;
            }
            if (z1 > cur) Solid(z, name + "_End", o + new Vector3(xPos, h / 2f, (cur + z1) / 2f), new Vector3(WallT, h, z1 - cur), mat);
        }

        private static void Partition(Transform z, Vector3 o, float zPos, float x0, float x1, float h, Material mat)
        {
            Solid(z, "Partition_" + zPos, o + new Vector3((x0 + x1) / 2f, h / 2f, zPos), new Vector3(x1 - x0, h, 0.3f), mat);
        }

        private static Door AddDoorS(Transform z, Zone zone, Vector3 o, float x, float width, float height)
        {
            return MakeDoor(z, o + new Vector3(x, 0f, 0f), Vector3.forward, width, height);
        }

        private static Door AddDoorN(Transform z, Zone zone, Vector3 o, float l, float x, float width, float height)
        {
            return MakeDoor(z, o + new Vector3(x, 0f, l), Vector3.back, width, height);
        }

        private static Door AddDoorE(Transform z, Zone zone, Vector3 o, float w, float zPos, float width, float height)
        {
            return MakeDoor(z, o + new Vector3(w / 2f, 0f, zPos), Vector3.left, width, height);
        }

        private static Door AddDoorW(Transform z, Zone zone, Vector3 o, float w, float zPos, float width, float height)
        {
            return MakeDoor(z, o + new Vector3(-w / 2f, 0f, zPos), Vector3.right, width, height);
        }

        private static Door MakeDoor(Transform z, Vector3 center, Vector3 inward, float width, float height)
        {
            Door d = new Door { Center = center, Inward = inward, Width = width };
            Quaternion rot = Quaternion.LookRotation(inward, Vector3.up);
            Vector3 right = rot * Vector3.right;

            Transform t = new GameObject("Door").transform;
            t.SetParent(z, false);
            t.position = center;
            t.rotation = rot;

            // Kapının ardı: kör karanlık (çarpışmasız) + oyuncuyu tutan görünmez set.
            TrainingVisualUtils.CreatePart("Beyond", PrimitiveType.Cube, t, new Vector3(0f, height / 2f, -1.2f),
                Vector3.zero, new Vector3(width + 0.6f, height + 0.4f, 0.1f), _p.Void);
            GameObject stop = new GameObject("Stop");
            stop.transform.SetParent(t, false);
            stop.transform.localPosition = new Vector3(0f, height / 2f, -1.0f);
            BoxCollider bc = stop.AddComponent<BoxCollider>();
            bc.size = new Vector3(width + 0.6f, height, 0.2f);
            // Kapının iki yanı (eşik derinliğinde)
            GameObject sideL = new GameObject("StopL");
            sideL.transform.SetParent(t, false);
            sideL.transform.localPosition = new Vector3(-width / 2f - 0.15f, height / 2f, -0.6f);
            sideL.AddComponent<BoxCollider>().size = new Vector3(0.3f, height, 1.0f);
            GameObject sideR = new GameObject("StopR");
            sideR.transform.SetParent(t, false);
            sideR.transform.localPosition = new Vector3(width / 2f + 0.15f, height / 2f, -0.6f);
            sideR.AddComponent<BoxCollider>().size = new Vector3(0.3f, height, 1.0f);

            // Kanat (kapalı / mühürlü)
            d.Panel = TrainingVisualUtils.CreatePart("Panel", PrimitiveType.Cube, t, new Vector3(0f, height / 2f, -0.05f),
                Vector3.zero, new Vector3(width, height, 0.12f), _p.DarkWood, false);
            TrainingVisualUtils.CreatePart("PanelSplit", PrimitiveType.Cube, d.Panel.transform, new Vector3(0f, 0f, -0.6f),
                Vector3.zero, new Vector3(0.03f, 0.96f, 0.4f), _p.Wood);

            // Mühür: çapraz kırmızı ipler ve ortada mühür mumu.
            d.Seal = new GameObject("Seal");
            d.Seal.transform.SetParent(t, false);
            float diag = Mathf.Sqrt(width * width + height * height);
            float ang = Mathf.Atan2(height, width) * Mathf.Rad2Deg;
            TrainingVisualUtils.CreatePart("RopeA", PrimitiveType.Cube, d.Seal.transform, new Vector3(0f, height / 2f, 0.06f),
                new Vector3(0f, 0f, ang), new Vector3(diag, 0.05f, 0.04f), _p.Rope);
            TrainingVisualUtils.CreatePart("RopeB", PrimitiveType.Cube, d.Seal.transform, new Vector3(0f, height / 2f, 0.06f),
                new Vector3(0f, 0f, -ang), new Vector3(diag, 0.05f, 0.04f), _p.Rope);
            TrainingVisualUtils.CreatePart("Wax", PrimitiveType.Cylinder, d.Seal.transform, new Vector3(0f, height / 2f, 0.1f),
                new Vector3(90f, 0f, 0f), new Vector3(0.32f, 0.03f, 0.32f), _p.Seal);

            // Yanan çerçeve (açıkken).
            d.Glow = new GameObject("Glow");
            d.Glow.transform.SetParent(t, false);
            TrainingVisualUtils.CreatePart("PostL", PrimitiveType.Cube, d.Glow.transform, new Vector3(-width / 2f - 0.05f, height / 2f, 0.1f),
                Vector3.zero, new Vector3(0.1f, height, 0.08f), _p.Gold);
            TrainingVisualUtils.CreatePart("PostR", PrimitiveType.Cube, d.Glow.transform, new Vector3(width / 2f + 0.05f, height / 2f, 0.1f),
                Vector3.zero, new Vector3(0.1f, height, 0.08f), _p.Gold);
            TrainingVisualUtils.CreatePart("Top", PrimitiveType.Cube, d.Glow.transform, new Vector3(0f, height + 0.05f, 0.1f),
                Vector3.zero, new Vector3(width + 0.2f, 0.1f, 0.08f), _p.Gold);
            TrainingVisualUtils.CreatePart("Sill", PrimitiveType.Cube, d.Glow.transform, new Vector3(0f, 0.01f, 0.3f),
                Vector3.zero, new Vector3(width, 0.02f, 0.6f), _p.Gold);

            GameObject lightGo = new GameObject("DoorLight");
            lightGo.transform.SetParent(t, false);
            lightGo.transform.localPosition = new Vector3(0f, height * 0.8f, 0.9f);
            d.Light = lightGo.AddComponent<Light>();
            d.Light.type = LightType.Point;
            d.Light.color = new Color(1f, 0.68f, 0.38f, 1f);
            d.Light.intensity = 2.0f;
            d.Light.range = 6f;
            d.Light.shadows = LightShadows.None;

            _ = right;
            d.SetState(DoorState.Closed);
            return d;
        }

        // ------------------------------------------------------------------
        // Küçük yardımcılar
        // ------------------------------------------------------------------

        private static GameObject Solid(Transform z, string name, Vector3 worldPos, Vector3 size, Material m)
        {
            GameObject g = TrainingVisualUtils.CreatePart(name, PrimitiveType.Cube, z, worldPos, Vector3.zero, size, m, false);
            return g;
        }

        private static GameObject Deco(Transform z, string name, Vector3 worldPos, Vector3 size, Material m)
        {
            return TrainingVisualUtils.CreatePart(name, PrimitiveType.Cube, z, worldPos, Vector3.zero, size, m);
        }

        private static void Column(Transform z, Vector3 groundPos, float thickness, float h, Material m)
        {
            TrainingVisualUtils.CreatePart("Column", PrimitiveType.Cylinder, z, groundPos + new Vector3(0f, h / 2f, 0f),
                Vector3.zero, new Vector3(thickness, h / 2f, thickness), m, false);
            TrainingVisualUtils.CreatePart("ColumnBase", PrimitiveType.Cube, z, groundPos + new Vector3(0f, 0.15f, 0f),
                Vector3.zero, new Vector3(thickness + 0.25f, 0.3f, thickness + 0.25f), m);
            TrainingVisualUtils.CreatePart("ColumnCap", PrimitiveType.Cube, z, groundPos + new Vector3(0f, h - 0.15f, 0f),
                Vector3.zero, new Vector3(thickness + 0.3f, 0.3f, thickness + 0.3f), m);
        }

        private static void Lamp(Zone zone, Transform z, Vector3 pos, Color c, float intensity, float range)
        {
            GameObject go = new GameObject("Lamp");
            go.transform.SetParent(z, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            zone.Lamps.Add(l);
        }
    }
}
