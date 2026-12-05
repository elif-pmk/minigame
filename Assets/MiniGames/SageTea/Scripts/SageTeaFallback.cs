using Game.Core;
using Game.Locations;
using UnityEngine;

namespace MiniGames.SageTea
{
    /// <summary>
    /// MotherRoom.fbx yüklenemezse aynı isimli nesne ve işaretçilerle basit bir annenin odası kurar; böylece manager
    /// tek bir kod yoluyla (LoadedLocation) çalışır. Ölçüler tools/locations/MotherRoom.py ile aynı
    /// (Blender (x, y, z) → Unity (x, z, y)).
    /// </summary>
    public static class SageTeaFallback
    {
        public static LoadedLocation Build(Transform parent)
        {
            GameObject rootGo = new GameObject("Location_MotherRoom_Fallback");
            rootGo.transform.SetParent(parent, false);
            Transform root = rootGo.transform;

            Material floor = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.25f, 0.15f), 0.2f);
            Material wall = TrainingVisualUtils.CreateMaterial(new Color(0.74f, 0.62f, 0.47f), 0.08f);
            Material wood = TrainingVisualUtils.CreateMaterial(new Color(0.25f, 0.15f, 0.09f), 0.25f);
            Material woodLight = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.40f, 0.24f), 0.25f);
            Material clothCream = TrainingVisualUtils.CreateMaterial(new Color(0.90f, 0.85f, 0.72f), 0.05f);
            Material clothRed = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.14f, 0.12f), 0.05f);
            Material clothGreen = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.38f, 0.26f), 0.05f);
            Material iron = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.17f, 0.16f), 0.4f, 0.3f);
            Material ember = TrainingVisualUtils.CreateMaterial(new Color(0.95f, 0.35f, 0.10f), 0.2f, 0f, new Color(1.6f, 0.5f, 0.12f));
            ember.name = "ember";
            Material stone = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.28f, 0.26f), 0.3f);
            Material sage = TrainingVisualUtils.CreateMaterial(new Color(0.52f, 0.60f, 0.48f), 0.1f);
            Material gold = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.62f, 0.28f), 0.5f, 0.3f);
            Material porcelain = TrainingVisualUtils.CreateMaterial(new Color(0.94f, 0.93f, 0.90f), 0.6f);

            // Kabuk (oda x[-3.5,3.5], z[0,7.5], tavan 3.5)
            Box("Floor", root, new Vector3(0f, -0.1f, 3.75f), new Vector3(7.6f, 0.2f, 8.1f), floor, true);
            Box("Ceiling", root, new Vector3(0f, 3.6f, 3.75f), new Vector3(7.6f, 0.2f, 8.1f), wood, true);
            Box("Wall_L", root, new Vector3(-3.65f, 1.75f, 3.75f), new Vector3(0.3f, 3.5f, 8.1f), wall, true);
            Box("Wall_R", root, new Vector3(3.65f, 1.75f, 3.75f), new Vector3(0.3f, 3.5f, 8.1f), wall, true);
            Box("Wall_Back", root, new Vector3(0f, 1.75f, 7.65f), new Vector3(7.6f, 3.5f, 0.3f), wall, true);
            Box("Wall_Front_L", root, new Vector3(-2.25f, 1.75f, -0.15f), new Vector3(3.1f, 3.5f, 0.3f), wall, true);
            Box("Wall_Front_R", root, new Vector3(2.25f, 1.75f, -0.15f), new Vector3(3.1f, 3.5f, 0.3f), wall, true);
            Box("Wall_Front_Top", root, new Vector3(0f, 2.9f, -0.15f), new Vector3(1.4f, 1.2f, 0.3f), wall, true);

            // Sedir
            Transform sedir = Group("Sedir", root);
            Box("Base", sedir, new Vector3(0f, 0.2f, 6.775f), new Vector3(2.7f, 0.4f, 1.45f), wood, true);
            Box("Mat", sedir, new Vector3(0f, 0.46f, 6.78f), new Vector3(2.6f, 0.12f, 1.35f), clothCream, true);
            Box("Pillow", sedir, new Vector3(-0.95f, 0.6f, 7.05f), new Vector3(0.65f, 0.16f, 0.4f), clothRed, false);

            // Raf ve kavanoz
            Box("Shelf", root, new Vector3(2.8f, 1.5f, 5.82f), new Vector3(1.4f, 0.05f, 0.3f), wood, true);
            Transform jar = Group("Jar_Sage", root);
            Part("Body", PrimitiveType.Cylinder, jar, new Vector3(2.96f, 1.635f, 5.82f), Vector3.zero, new Vector3(0.17f, 0.11f, 0.17f), sage, true);
            Part("Lid", PrimitiveType.Cylinder, jar, new Vector3(2.96f, 1.765f, 5.82f), Vector3.zero, new Vector3(0.14f, 0.02f, 0.14f), clothCream, true);

            // Mangal ve ibrik
            Transform brazier = Group("Brazier", root);
            Part("Bowl", PrimitiveType.Cylinder, brazier, new Vector3(3.0f, 0.5f, 5.35f), Vector3.zero, new Vector3(0.6f, 0.1f, 0.6f), iron, true);
            Part("Coals", PrimitiveType.Cylinder, brazier, new Vector3(3.0f, 0.6f, 5.35f), Vector3.zero, new Vector3(0.58f, 0.01f, 0.58f), ember, false);
            Part("Leg", PrimitiveType.Cylinder, brazier, new Vector3(3.0f, 0.22f, 5.35f), Vector3.zero, new Vector3(0.08f, 0.22f, 0.08f), iron, true);
            Transform kettle = Group("Kettle", root);
            Part("Body", PrimitiveType.Sphere, kettle, new Vector3(3.0f, 0.77f, 5.35f), Vector3.zero, new Vector3(0.34f, 0.29f, 0.34f), stone, true);
            Part("Spout", PrimitiveType.Cylinder, kettle, new Vector3(2.8f, 0.83f, 5.35f), new Vector3(0f, 0f, 50f), new Vector3(0.04f, 0.12f, 0.04f), stone, false);
            Part("Knob", PrimitiveType.Sphere, kettle, new Vector3(3.0f, 0.95f, 5.35f), Vector3.zero, Vector3.one * 0.05f, gold, false);

            // Sehpa, tepsi, fincan
            Box("LowTable", root, new Vector3(2.1f, 0.4f, 5.1f), new Vector3(0.9f, 0.05f, 0.6f), woodLight, true);
            Box("LowTableLegs", root, new Vector3(2.1f, 0.19f, 5.1f), new Vector3(0.8f, 0.38f, 0.5f), wood, true);
            Part("Tray", PrimitiveType.Cylinder, root, new Vector3(2.1f, 0.4375f, 5.1f), Vector3.zero, new Vector3(0.46f, 0.0125f, 0.46f), gold, true);
            Transform cup = Group("Cup", root);
            Part("Body", PrimitiveType.Cylinder, cup, new Vector3(2.15f, 0.485f, 5.1f), Vector3.zero, new Vector3(0.085f, 0.035f, 0.085f), porcelain, true);

            // Minderler (içinden geçilebilir)
            Transform cushions = Group("NC_Cushions", root);
            Part("C1", PrimitiveType.Cube, cushions, new Vector3(-2.6f, 0.1f, 3.0f), new Vector3(0f, 12f, 0f), new Vector3(0.65f, 0.2f, 0.65f), clothGreen, false);
            Part("C2", PrimitiveType.Cube, cushions, new Vector3(-2.55f, 0.09f, 3.8f), new Vector3(0f, -8f, 0f), new Vector3(0.6f, 0.18f, 0.6f), clothRed, false);
            Part("Rug", PrimitiveType.Cube, root, new Vector3(0f, 0.015f, 3.0f), Vector3.zero, new Vector3(3.4f, 0.03f, 2.6f), clothRed, false);

            // İşaretçiler (MotherRoom.py ile aynı)
            Marker("MK_PlayerSpawn", root, new Vector3(0f, 0f, 0.9f));
            Marker("MK_NPC_Mother", root, new Vector3(0f, 0.52f, 6.8f));
            Marker("MK_TeaStation", root, new Vector3(2.3f, 0f, 3.95f));
            Marker("MK_ServePoint", root, new Vector3(0f, 0f, 5.45f));
            Marker("MK_Exit", root, new Vector3(0f, 0f, -0.2f));
            Marker("MK_Light_Lamp", root, new Vector3(0f, 2.5f, 3.6f));
            Marker("MK_Light_Brazier", root, new Vector3(3.0f, 1.0f, 5.35f));
            Marker("MK_Light_Candle", root, new Vector3(-2.4f, 1.3f, 5.4f));
            Marker("MK_Light_WindowL1", root, new Vector3(-3.2f, 2.0f, 1.7f));
            Marker("MK_Light_WindowL2", root, new Vector3(-3.2f, 2.0f, 4.2f));
            Marker("MK_Light_WindowR1", root, new Vector3(3.2f, 2.0f, 3.0f));

            return new LoadedLocation(rootGo);
        }

        private static Transform Group(string name, Transform parent)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            return g.transform;
        }

        private static void Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m, bool collider)
        {
            Part(name, PrimitiveType.Cube, parent, pos, Vector3.zero, size, m, collider);
        }

        private static void Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 euler,
            Vector3 scale, Material m, bool collider)
        {
            TrainingVisualUtils.CreatePart(name, type, parent, pos, euler, scale, m, !collider);
        }

        private static void Marker(string name, Transform parent, Vector3 pos)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
        }
    }
}
