using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.NightmarePalace
{
    /// <summary>
    /// NightmarePalace mekânı (FBX) ya da işaretçileri yoksa kullanılan basit dünya:
    /// L şeklinde koridor + 2 oda (kutulardan, collider'lı) ve küp parçalı yaratık.
    /// Gerçek mekândaki isimlerin aynısını kullanır ki manager aynı kod yolunu izlesin.
    /// </summary>
    public static class NightmarePalaceFallback
    {
        public class World
        {
            public Vector3 Spawn;
            public Vector3 Safe;
            public Vector3 Exit;
            public Vector3 SpiderStart;
            public Vector3[] Patrol;
            public Vector3[] Siblings;
            public List<Vector3> Hides = new List<Vector3>();
            public List<Vector3> Lamps = new List<Vector3>();
            public List<KeyValuePair<string, Vector3>> Rooms = new List<KeyValuePair<string, Vector3>>();
        }

        private const float WallH = 3.6f;
        private const float WallT = 0.3f;

        public static World Build(Transform parent)
        {
            Transform root = new GameObject("NP_FallbackWorld").transform;
            root.SetParent(parent, false);

            Material floor = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.12f, 0.14f), 0.1f);
            Material wall = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.38f, 0.40f), 0.05f);
            Material ceil = TrainingVisualUtils.CreateMaterial(new Color(0.08f, 0.06f, 0.07f), 0.05f);

            // Kol A: x [-1.5, 1.5], z [0, 21.5]; kol B: x [-1.5, 14], z [18.5, 21.5]; köşe (0, 20).
            Box(root, "Floor", new Vector3(3f, -0.25f, 13f), new Vector3(26f, 0.5f, 34f), floor);
            Box(root, "Ceiling", new Vector3(3f, WallH + 0.1f, 13f), new Vector3(26f, 0.2f, 34f), ceil);

            Box(root, "Wall_South", new Vector3(0f, WallH / 2f, -0.15f), new Vector3(3.6f, WallH, WallT), wall);
            // Kol A batı duvarı (Oda A kapısı z = 8)
            WallZ(root, "Wall_A_West", -1.65f, -0.3f, 21.8f, 8f, wall);
            // Kol A doğu duvarı
            WallZ(root, "Wall_A_East", 1.65f, -0.3f, 18.35f, float.NaN, wall);
            // Kol B güney duvarı
            WallX(root, "Wall_B_South", 18.35f, 1.5f, 14.3f, float.NaN, wall);
            // Kuzey duvarı (Oda B kapısı x = 7)
            WallX(root, "Wall_North", 21.65f, -1.8f, 14.3f, 7f, wall);
            // Doğu uç
            WallZ(root, "Wall_B_East", 14.15f, 18.2f, 21.8f, float.NaN, wall);

            // Oda A: x [-7.3, -1.8], z [5.2, 10.8]
            WallZ(root, "RoomA_West", -7.45f, 5.05f, 10.95f, float.NaN, wall);
            WallX(root, "RoomA_South", 5.05f, -7.6f, -1.65f, float.NaN, wall);
            WallX(root, "RoomA_North", 10.95f, -7.6f, -1.65f, float.NaN, wall);
            // Oda B: x [4.2, 9.8], z [21.8, 27.4]
            WallZ(root, "RoomB_West", 4.05f, 21.5f, 27.7f, float.NaN, wall);
            WallZ(root, "RoomB_East", 9.95f, 21.5f, 27.7f, float.NaN, wall);
            WallX(root, "RoomB_North", 27.55f, 3.9f, 10.1f, float.NaN, wall);

            // Saklanma yerlerine birkaç alçak sandık
            Material chest = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.14f, 0.10f), 0.1f);
            Box(root, "Chest_A", new Vector3(-6.6f, 0.35f, 9.6f), new Vector3(0.8f, 0.7f, 0.6f), chest);
            Box(root, "Chest_B", new Vector3(8.9f, 0.35f, 26.4f), new Vector3(0.6f, 0.7f, 0.8f), chest);

            World w = new World
            {
                Spawn = new Vector3(0f, 0f, 1.0f),
                Safe = new Vector3(0f, 0f, 1.6f),
                Exit = new Vector3(13.4f, 0f, 20f),
                SpiderStart = new Vector3(0f, 0f, 20f),
                Patrol = new[]
                {
                    new Vector3(0f, 0f, 6f), new Vector3(0f, 0f, 11f), new Vector3(0f, 0f, 16f),
                    new Vector3(4f, 0f, 20f), new Vector3(8f, 0f, 20f), new Vector3(12f, 0f, 20f)
                },
                Siblings = new[]
                {
                    new Vector3(-6.6f, 0f, 6.0f), new Vector3(-6.0f, 0f, 9.0f), new Vector3(5.0f, 0f, 26.6f),
                    new Vector3(8.0f, 0f, 26.0f), new Vector3(-2.6f, 0f, 6.0f)
                }
            };
            w.Hides.AddRange(w.Siblings);
            w.Hides.Add(new Vector3(-4.5f, 0f, 10.2f));
            w.Hides.Add(new Vector3(9.2f, 0f, 23.0f));
            w.Hides.Add(new Vector3(4.8f, 0f, 22.6f));
            w.Lamps.Add(new Vector3(0f, 2.8f, 5f));
            w.Lamps.Add(new Vector3(0f, 2.8f, 13f));
            w.Lamps.Add(new Vector3(6f, 2.8f, 20f));
            w.Lamps.Add(new Vector3(-4.5f, 2.8f, 8f));
            w.Lamps.Add(new Vector3(7f, 2.8f, 24.6f));
            w.Rooms.Add(new KeyValuePair<string, Vector3>("Room_A", new Vector3(-4.55f, 0f, 8f)));
            w.Rooms.Add(new KeyValuePair<string, Vector3>("Room_B", new Vector3(7f, 0f, 24.6f)));
            return w;
        }

        private static void Box(Transform root, string name, Vector3 pos, Vector3 size, Material mat)
        {
            TrainingVisualUtils.CreatePart(name, PrimitiveType.Cube, root, pos, Vector3.zero, size, mat, false);
        }

        /// <summary>Z boyunca uzanan duvar (x sabit); gap = kapı merkezi (NaN = kapısız), kapı 1.5 m.</summary>
        private static void WallZ(Transform root, string name, float x, float z0, float z1, float gap, Material mat)
        {
            if (float.IsNaN(gap))
            {
                Box(root, name, new Vector3(x, WallH / 2f, (z0 + z1) / 2f), new Vector3(WallT, WallH, z1 - z0), mat);
                return;
            }
            float g0 = gap - 0.75f;
            float g1 = gap + 0.75f;
            Box(root, name + "_1", new Vector3(x, WallH / 2f, (z0 + g0) / 2f), new Vector3(WallT, WallH, g0 - z0), mat);
            Box(root, name + "_2", new Vector3(x, WallH / 2f, (g1 + z1) / 2f), new Vector3(WallT, WallH, z1 - g1), mat);
            Box(root, name + "_Lintel", new Vector3(x, (2.4f + WallH) / 2f, gap), new Vector3(WallT, WallH - 2.4f, 1.5f), mat);
        }

        /// <summary>X boyunca uzanan duvar (z sabit); gap = kapı merkezi (NaN = kapısız), kapı 1.5 m.</summary>
        private static void WallX(Transform root, string name, float z, float x0, float x1, float gap, Material mat)
        {
            if (float.IsNaN(gap))
            {
                Box(root, name, new Vector3((x0 + x1) / 2f, WallH / 2f, z), new Vector3(x1 - x0, WallH, WallT), mat);
                return;
            }
            float g0 = gap - 0.75f;
            float g1 = gap + 0.75f;
            Box(root, name + "_1", new Vector3((x0 + g0) / 2f, WallH / 2f, z), new Vector3(g0 - x0, WallH, WallT), mat);
            Box(root, name + "_2", new Vector3((g1 + x1) / 2f, WallH / 2f, z), new Vector3(x1 - g1, WallH, WallT), mat);
            Box(root, name + "_Lintel", new Vector3(gap, (2.4f + WallH) / 2f, z), new Vector3(1.5f, WallH - 2.4f, WallT), mat);
        }

        /// <summary>
        /// Küp parçalı yedek yaratık. Gerçek modelle aynı hiyerarşi: Spider_Root > Spider_Body, Spider_Head,
        /// Spider_Leg_01..08 (pivot kalçada; 01-04 sağ, 05-08 sol, önden arkaya), Spider_Forward.
        /// </summary>
        public static Transform BuildCubeSpider(Vector3 position, Vector3 faceDir, Transform parent)
        {
            Material flesh = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.36f, 0.33f), 0.2f);
            Material dark = TrainingVisualUtils.CreateMaterial(new Color(0.12f, 0.06f, 0.06f), 0.1f);
            Material cloth = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.74f, 0.66f), 0.05f);

            Transform root = new GameObject("Spider_Root").transform;
            root.SetParent(parent, false);
            root.position = position;

            Transform body = new GameObject("Spider_Body").transform;
            body.SetParent(root, false);
            body.localPosition = new Vector3(0f, 1.3f, 0f);
            TrainingVisualUtils.CreatePart("BodyMesh", PrimitiveType.Cube, body, new Vector3(0f, 0f, -0.25f),
                Vector3.zero, new Vector3(1.0f, 0.8f, 1.4f), flesh);

            Transform head = new GameObject("Spider_Head").transform;
            head.SetParent(root, false);
            head.localPosition = new Vector3(0f, 1.4f, 0.75f);
            TrainingVisualUtils.CreatePart("Neck", PrimitiveType.Cube, head, new Vector3(0f, 0.05f, 0.12f),
                Vector3.zero, new Vector3(0.22f, 0.22f, 0.3f), flesh);
            TrainingVisualUtils.CreatePart("Face", PrimitiveType.Cube, head, new Vector3(0f, 0.15f, 0.32f),
                Vector3.zero, new Vector3(0.38f, 0.45f, 0.38f), flesh);
            TrainingVisualUtils.CreatePart("Turban", PrimitiveType.Cube, head, new Vector3(0f, 0.44f, 0.3f),
                Vector3.zero, new Vector3(0.44f, 0.2f, 0.44f), cloth);
            TrainingVisualUtils.CreatePart("Mouth", PrimitiveType.Cube, head, new Vector3(0f, 0.04f, 0.5f),
                Vector3.zero, new Vector3(0.14f, 0.1f, 0.04f), dark);

            float[] hipZ = { 0.6f, 0.35f, 0.05f, -0.3f };
            float[] ankleX = { 1.0f, 1.1f, 1.1f, 0.95f };
            float[] ankleZ = { 1.15f, 0.5f, -0.35f, -1.05f };
            int index = 1;
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? 1f : -1f;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 hip = new Vector3(s * 0.35f, 1.25f, hipZ[i]);
                    Vector3 ankle = new Vector3(s * ankleX[i], 0.1f, ankleZ[i]);
                    Transform leg = new GameObject("Spider_Leg_" + index.ToString("00")).transform;
                    leg.SetParent(root, false);
                    leg.localPosition = hip;
                    Vector3 knee = hip + (ankle - hip) * 0.4f;
                    knee.y = 1.9f;
                    AddSegment(leg, hip, knee, 0.2f, flesh);
                    AddSegment(leg, knee, ankle, 0.16f, flesh);
                    index++;
                }
            }

            Transform fwd = new GameObject("Spider_Forward").transform;
            fwd.SetParent(root, false);
            fwd.localPosition = new Vector3(0f, 1.0f, 1.6f);

            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.0001f) root.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
            return root;
        }

        /// <summary>Bacak pivotunun (kalça) yerel uzayında a'dan b'ye uzanan kutu parça.</summary>
        private static void AddSegment(Transform leg, Vector3 aRootLocal, Vector3 bRootLocal, float thickness, Material mat)
        {
            Vector3 hip = leg.localPosition;
            Vector3 a = aRootLocal - hip;
            Vector3 b = bRootLocal - hip;
            Vector3 d = b - a;
            GameObject seg = TrainingVisualUtils.CreatePart("Seg", PrimitiveType.Cube, leg, (a + b) * 0.5f,
                Vector3.zero, new Vector3(thickness, thickness, d.magnitude), mat);
            seg.transform.localRotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }
    }
}
