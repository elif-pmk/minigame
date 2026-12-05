using Game.Core;
using Game.Locations;
using UnityEngine;

namespace MiniGames.Stable
{
    /// <summary>
    /// "Stable" mekânı (FBX) bulunamazsa oyunun yine baştan sona oynanabilmesi için basit yedek dünya:
    /// çimen + avlu toprağı, kutu hayvanlar ve StableManager'ın okuduğu aynı isimli MK_ işaretçileri.
    /// Görsel kalite hedeflenmez; yalnızca akışın kırılmaması için vardır.
    /// </summary>
    public static class StableFallback
    {
        public static LoadedLocation Build(Transform parent)
        {
            GameObject rootGo = new GameObject("Location_Stable_Fallback");
            rootGo.transform.SetParent(parent, false);
            Transform root = rootGo.transform;

            Material grass = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.52f, 0.26f), 0.1f);
            Material dirt = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.43f, 0.30f), 0.08f);
            Material brown = TrainingVisualUtils.CreateMaterial(new Color(0.45f, 0.28f, 0.16f), 0.2f);
            Material white = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.86f, 0.82f), 0.2f);
            Material black = TrainingVisualUtils.CreateMaterial(new Color(0.12f, 0.11f, 0.10f), 0.2f);

            TrainingVisualUtils.CreatePart("Ground", PrimitiveType.Cube, root, new Vector3(0f, -0.1f, 0f), Vector3.zero, new Vector3(70f, 0.2f, 70f), grass);
            TrainingVisualUtils.CreatePart("Yard", PrimitiveType.Cube, root, new Vector3(0f, -0.005f, -6f), Vector3.zero, new Vector3(24f, 0.02f, 22f), dirt);

            // Ahır koridoru: z = 4..20, atlar iki yanda (x = ±3), koridora (x = 0) bakar.
            Animal(root, "Horse_01", new Vector3(-3f, 0f, 6f), Vector3.right, new Vector3(1.6f, 1.5f, 0.6f), brown);
            Animal(root, "Foal_01", new Vector3(-3f, 0f, 9f), Vector3.right, new Vector3(1.0f, 0.9f, 0.4f), white);
            Animal(root, "Horse_02", new Vector3(-3f, 0f, 15f), Vector3.right, new Vector3(1.6f, 1.5f, 0.6f), black);
            Animal(root, "Horse_03", new Vector3(3f, 0f, 6f), Vector3.left, new Vector3(1.6f, 1.5f, 0.6f), white);
            Animal(root, "Horse_04", new Vector3(3f, 0f, 9f), Vector3.left, new Vector3(1.6f, 1.5f, 0.6f), brown);
            Animal(root, "Foal_02", new Vector3(3f, 0f, 12f), Vector3.left, new Vector3(1.0f, 0.9f, 0.4f), black);
            GameObject dying = Animal(root, "Horse_Dying", new Vector3(-3.3f, 0f, 12f), Vector3.right, new Vector3(0.7f, 0.6f, 1.6f), white);
            dying.transform.position = new Vector3(-3.3f, 0f, 12f);
            Marker(root, "MK_View_Horse_Dying", new Vector3(-0.75f, 0f, 12f));

            Animal(root, "Goat_01", new Vector3(-8f, 0f, -9f), Vector3.right, new Vector3(0.7f, 0.6f, 0.3f), white);
            Animal(root, "Goat_02", new Vector3(-5.6f, 0f, -10.6f), Vector3.right, new Vector3(0.7f, 0.6f, 0.3f), black);
            Animal(root, "Goat_03", new Vector3(-9.4f, 0f, -12.4f), Vector3.right, new Vector3(0.7f, 0.6f, 0.3f), brown);
            Animal(root, "Dog_01", new Vector3(2.8f, 0f, -5.5f), Vector3.left, new Vector3(0.6f, 0.5f, 0.25f), brown);
            Animal(root, "Dog_02", new Vector3(-2.6f, 0f, -13.5f), Vector3.right, new Vector3(0.6f, 0.5f, 0.25f), black);

            TrainingVisualUtils.CreatePart("FeedSacks", PrimitiveType.Cube, root, new Vector3(-3.7f, 0.4f, 19.8f), Vector3.zero, new Vector3(1.0f, 0.8f, 1.6f), white);

            Marker(root, "MK_PlayerSpawn", new Vector3(0f, 0f, 20.5f));
            Marker(root, "MK_FeedSack", new Vector3(-2.4f, 0f, 19.5f));
            Marker(root, "MK_NPC_Farmer", new Vector3(-3.2f, 0f, -2.6f));
            Marker(root, "MK_NPC_Father", new Vector3(0f, 0f, -9f));
            Marker(root, "MK_NPC_BrotherElder", new Vector3(-1.6f, 0f, -10f));
            Marker(root, "MK_NPC_BrotherMiddle", new Vector3(1.6f, 0f, -10f));
            Marker(root, "MK_Exit_Palace", new Vector3(0f, 0f, -22.5f));
            Marker(root, "MK_Light_01", new Vector3(0f, 3f, 2.5f));
            Marker(root, "MK_Light_02", new Vector3(0f, 3f, 7.5f));
            Marker(root, "MK_Light_03", new Vector3(0f, 3f, 12f));
            Marker(root, "MK_Light_04", new Vector3(0f, 3f, 16.5f));

            return new LoadedLocation(rootGo);
        }

        private static GameObject Animal(Transform root, string name, Vector3 pos, Vector3 forward, Vector3 size, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(Vector3.Cross(forward, Vector3.up), Vector3.up);
            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Cube, go.transform,
                new Vector3(0f, size.y * 0.6f, 0f), Vector3.zero, size, mat);
            Marker(root, "MK_Feed_" + name, pos + forward * (size.x * 0.5f + 1.1f));
            return go;
        }

        private static void Marker(Transform root, string name, Vector3 pos)
        {
            GameObject m = new GameObject(name);
            m.transform.SetParent(root, false);
            m.transform.position = pos;
        }
    }
}
