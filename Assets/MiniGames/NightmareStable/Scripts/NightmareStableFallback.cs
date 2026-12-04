using Game.Core;
using Game.Locations;
using UnityEngine;

namespace MiniGames.NightmareStable
{
    /// <summary>
    /// NightmareStable mekânı (FBX) yoksa ya da gerekli işaretçiler eksikse kurulan basit yedek dünya.
    /// FBX ile AYNI nesne/işaretçi isimlerini üretir (MK_PlayerSpawn, Horse_01, Spider_Root, Filth_01 …);
    /// böylece manager aynı kod yolunu kullanır. Düz zemin, yarım bölme duvarları, 4 kutu "at", küp yaratık.
    /// Koridor +Z boyunca uzanır; oyuncu arka uçta (z≈20.5) başlar, kara delik z≈32.6'daki uç duvardadır.
    /// </summary>
    public static class NightmareStableFallback
    {
        public static LoadedLocation Build(Transform parent)
        {
            Transform root = new GameObject("Location_NightmareStable_Fallback").transform;
            root.SetParent(parent, false);

            Material floorMat = TrainingVisualUtils.CreateMaterial(new Color(0.10f, 0.08f, 0.11f), 0.05f);
            Material wallMat = TrainingVisualUtils.CreateMaterial(new Color(0.13f, 0.10f, 0.10f), 0.05f);
            Material darkMat = TrainingVisualUtils.CreateMaterial(new Color(0.02f, 0.015f, 0.03f), 0f);
            Material paleMat = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.60f, 0.58f), 0.1f);
            Material fleshMat = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.36f, 0.36f), 0.2f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.72f, 0.56f, 0.48f), 0.15f);
            Material ironMat = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.18f, 0.2f), 0.3f, 0.6f);
            Material woodMat = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.22f, 0.15f), 0.1f);
            Material creamMat = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.74f, 0.66f), 0.1f);
            Material filthMat = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.12f, 0.22f), 0.4f);
            Material flameMat = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.6f, 0.25f), 0.2f, 0f, new Color(2.5f, 1.2f, 0.4f));

            // ---------------- Yapı ----------------
            Box("Floor", root, new Vector3(0f, -0.25f, 16f), new Vector3(10f, 0.5f, 36f), floorMat, true);
            Box("Ceiling", root, new Vector3(0f, 3.8f, 16f), new Vector3(10f, 0.2f, 36f), wallMat, true);
            Box("Wall_W", root, new Vector3(-4.8f, 1.8f, 16f), new Vector3(0.4f, 3.6f, 36f), wallMat, true);
            Box("Wall_E", root, new Vector3(4.8f, 1.8f, 16f), new Vector3(0.4f, 3.6f, 36f), wallMat, true);
            Box("Wall_Front", root, new Vector3(0f, 1.8f, -1.8f), new Vector3(10f, 3.6f, 0.4f), wallMat, true);
            Box("Wall_End", root, new Vector3(0f, 1.8f, 33.0f), new Vector3(10f, 3.6f, 0.4f), darkMat, true);
            Box("NC_Hole", root, new Vector3(0f, 2.0f, 32.78f), new Vector3(1.8f, 1.2f, 0.06f), darkMat, false);

            // Bölme ön yarım duvarları (x = ±1.6) ve ara duvarlar; annenin bölmesi (sağ, z 10.5-13.5) açık.
            float[] bounds = { 4.5f, 7.5f, 10.5f, 13.5f, 16.5f };
            for (int s = -1; s <= 1; s += 2)
            {
                for (int b = 0; b < bounds.Length - 1; b++)
                {
                    bool motherStall = s > 0 && b == 2;
                    if (!motherStall)
                    {
                        Box("StallFront_" + s + "_" + b, root, new Vector3(s * 1.6f, 0.65f, (bounds[b] + bounds[b + 1]) * 0.5f),
                            new Vector3(0.12f, 1.3f, 2.9f), woodMat, true);
                    }
                }
                for (int b = 0; b < bounds.Length; b++)
                {
                    Box("StallDivider_" + s + "_" + b, root, new Vector3(s * 3.1f, 0.9f, bounds[b]),
                        new Vector3(3.0f, 1.8f, 0.12f), woodMat, true);
                }
            }

            // Bağ kirişleri (collider'sız).
            float[] beamZ = { 7.5f, 13.5f, 19.8f };
            for (int i = 0; i < beamZ.Length; i++)
            {
                Box("NC_TieBeam_" + i, root, new Vector3(0f, 3.45f, beamZ[i]), new Vector3(9.2f, 0.24f, 0.22f), woodMat, false);
            }

            // Arka depo rafı (fener üstünde)
            Box("Crate", root, new Vector3(3.6f, 0.45f, 19.5f), new Vector3(0.9f, 0.9f, 0.9f), woodMat, true);

            // ---------------- İşaretçiler ----------------
            Marker("MK_PlayerSpawn", root, new Vector3(0f, 0f, 20.5f));
            float[] lightZ = { 2.5f, 7.5f, 12f, 16.5f, 20f };
            for (int i = 0; i < lightZ.Length; i++)
            {
                Marker("MK_Light_" + (i + 1).ToString("00"), root, new Vector3(0f, 3.0f, lightZ[i]));
            }
            Marker("MK_Perch_Beam_01", root, new Vector3(1.5f, 3.57f, 7.5f));
            Marker("MK_Perch_Beam_02", root, new Vector3(-1.5f, 3.57f, 13.5f));
            Marker("MK_Perch_Beam_03", root, new Vector3(1.5f, 3.57f, 19.8f));
            Marker("MK_SpiderExit", root, new Vector3(0f, 1.4f, 32.4f));
            Marker("MK_View_Mother", root, new Vector3(0.75f, 0f, 12.0f));
            Marker("MK_LanternPickup", root, new Vector3(3.6f, 0.9f, 19.5f));
            Marker("MK_PitchforkPickup", root, new Vector3(-2.4f, 0.755f, 21.3f));

            // ---------------- Atlar ----------------
            Vector3[] horsePos =
            {
                new Vector3(-3.05f, 0f, 6f), new Vector3(-3.05f, 0f, 15f),
                new Vector3(3.05f, 0f, 6f), new Vector3(3.05f, 0f, 9f)
            };
            for (int i = 0; i < horsePos.Length; i++)
            {
                string id = (i + 1).ToString("00");
                float side = horsePos[i].x < 0f ? -1f : 1f;
                BuildHorse("Horse_" + id, root, horsePos[i], -side, paleMat, darkMat);
                Marker("MK_Perch_Horse_" + id, root, horsePos[i] + new Vector3(0f, 1.4f, 0f));
                Marker("MK_Feed_Horse_" + id, root, new Vector3(side * 0.75f, 0f, horsePos[i].z));
            }

            // ---------------- Anne ----------------
            Transform mother = new GameObject("Mother_Stalled").transform;
            mother.SetParent(root, false);
            mother.localPosition = new Vector3(3.55f, 0f, 12.55f);
            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Capsule, mother, new Vector3(0f, 0.75f, 0f), Vector3.zero,
                new Vector3(0.6f, 0.75f, 0.5f), creamMat, false);
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, mother, new Vector3(0.08f, 1.55f, 0f), Vector3.zero,
                new Vector3(0.26f, 0.3f, 0.26f), paleMat);

            // ---------------- Aletler ----------------
            Transform lantern = new GameObject("Lantern").transform;
            lantern.SetParent(root, false);
            lantern.localPosition = new Vector3(3.6f, 0.9f, 19.5f);
            TrainingVisualUtils.CreatePart("Base", PrimitiveType.Cube, lantern, new Vector3(0f, 0.02f, 0f), Vector3.zero,
                new Vector3(0.2f, 0.04f, 0.2f), ironMat);
            TrainingVisualUtils.CreatePart("Flame", PrimitiveType.Sphere, lantern, new Vector3(0f, 0.12f, 0f), Vector3.zero,
                new Vector3(0.09f, 0.14f, 0.09f), flameMat);
            TrainingVisualUtils.CreatePart("Cap", PrimitiveType.Cylinder, lantern, new Vector3(0f, 0.34f, 0f), Vector3.zero,
                new Vector3(0.24f, 0.05f, 0.24f), ironMat);
            for (int i = 0; i < 4; i++)
            {
                float dx = (i % 2 == 0) ? -0.085f : 0.085f;
                float dz = (i < 2) ? -0.085f : 0.085f;
                TrainingVisualUtils.CreatePart("Bar_" + i, PrimitiveType.Cube, lantern, new Vector3(dx, 0.17f, dz), Vector3.zero,
                    new Vector3(0.02f, 0.27f, 0.02f), ironMat);
            }

            Transform fork = new GameObject("Pitchfork").transform;
            fork.SetParent(root, false);
            fork.localPosition = new Vector3(-2.4f, 0.755f, 21.3f);
            TrainingVisualUtils.CreatePart("Shaft", PrimitiveType.Cylinder, fork, Vector3.zero, Vector3.zero,
                new Vector3(0.044f, 0.75f, 0.044f), woodMat);
            TrainingVisualUtils.CreatePart("Cross", PrimitiveType.Cube, fork, new Vector3(0f, 0.78f, 0f), Vector3.zero,
                new Vector3(0.3f, 0.05f, 0.04f), ironMat);
            for (int i = -1; i <= 1; i++)
            {
                TrainingVisualUtils.CreatePart("Tine_" + (i + 1), PrimitiveType.Cylinder, fork, new Vector3(i * 0.13f, 0.97f, 0f),
                    Vector3.zero, new Vector3(0.025f, 0.18f, 0.025f), ironMat);
            }

            // ---------------- Pislik öbekleri ----------------
            Vector2[] filth =
            {
                new Vector2(-1.15f, 6.3f), new Vector2(1.2f, 6.5f), new Vector2(-0.3f, 8.0f), new Vector2(1.15f, 9.3f),
                new Vector2(0.5f, 11.2f), new Vector2(-1.2f, 15.1f), new Vector2(0.7f, 17.4f), new Vector2(-0.5f, 19.0f)
            };
            for (int i = 0; i < filth.Length; i++)
            {
                Transform f = new GameObject("Filth_" + (i + 1).ToString("00")).transform;
                f.SetParent(root, false);
                f.localPosition = new Vector3(filth[i].x, 0f, filth[i].y);
                TrainingVisualUtils.CreatePart("Blob_A", PrimitiveType.Sphere, f, new Vector3(0f, 0.03f, 0f), Vector3.zero,
                    new Vector3(0.55f, 0.08f, 0.45f), filthMat);
                TrainingVisualUtils.CreatePart("Blob_B", PrimitiveType.Sphere, f, new Vector3(0.12f, 0.05f, 0.1f), Vector3.zero,
                    new Vector3(0.3f, 0.07f, 0.3f), darkMat);
                TrainingVisualUtils.CreatePart("Web", PrimitiveType.Sphere, f, new Vector3(-0.1f, 0.06f, -0.05f), Vector3.zero,
                    new Vector3(0.32f, 0.04f, 0.28f), paleMat);
            }

            // ---------------- Yaratık (küp) ----------------
            BuildCreature(root, horsePos[0] + new Vector3(0f, 1.4f, 0f), darkMat, fleshMat, skinMat, paleMat);

            return new LoadedLocation(root.gameObject);
        }

        private static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider)
        {
            return TrainingVisualUtils.CreatePart(name, PrimitiveType.Cube, parent, pos, Vector3.zero, size, mat, !collider);
        }

        private static Transform Marker(string name, Transform parent, Vector3 pos)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        /// <summary>Kutulardan at: kök ayak hizasında, baş koridora (faceX yönüne) bakar.</summary>
        private static void BuildHorse(string name, Transform parent, Vector3 pos, float faceX, Material body, Material dark)
        {
            Transform h = new GameObject(name).transform;
            h.SetParent(parent, false);
            h.localPosition = pos;
            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Cube, h, new Vector3(0f, 1.15f, 0f), Vector3.zero,
                new Vector3(1.7f, 0.55f, 0.55f), body);
            TrainingVisualUtils.CreatePart("Neck", PrimitiveType.Cube, h, new Vector3(faceX * 1.0f, 1.45f, 0f), new Vector3(0f, 0f, faceX * -35f),
                new Vector3(0.6f, 0.26f, 0.26f), body);
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Cube, h, new Vector3(faceX * 1.35f, 1.3f, 0f), Vector3.zero,
                new Vector3(0.5f, 0.24f, 0.24f), body);
            for (int i = 0; i < 4; i++)
            {
                float lx = (i < 2) ? -0.65f : 0.65f;
                float lz = (i % 2 == 0) ? -0.2f : 0.2f;
                TrainingVisualUtils.CreatePart("Leg_" + i, PrimitiveType.Cube, h, new Vector3(lx, 0.45f, lz), Vector3.zero,
                    new Vector3(0.14f, 0.9f, 0.14f), dark);
            }
        }

        private static void BuildCreature(Transform parent, Vector3 pos, Material dark, Material flesh, Material skin, Material pale)
        {
            Transform root = new GameObject("Spider_Root").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, 90f, 0f); // koridora (+X) bakar

            Transform body = new GameObject("Spider_Body").transform;
            body.SetParent(root, false);
            TrainingVisualUtils.CreatePart("Thorax", PrimitiveType.Cube, body, new Vector3(0f, 0.3f, 0.2f), Vector3.zero,
                new Vector3(0.6f, 0.5f, 0.6f), dark);
            TrainingVisualUtils.CreatePart("Abdomen", PrimitiveType.Cube, body, new Vector3(0f, 0.5f, -0.45f), Vector3.zero,
                new Vector3(0.85f, 0.75f, 0.95f), flesh);

            Transform head = new GameObject("Spider_Head").transform;
            head.SetParent(root, false);
            head.localPosition = new Vector3(0f, 0.35f, 0.5f);
            TrainingVisualUtils.CreatePart("Face", PrimitiveType.Sphere, head, new Vector3(0f, 0.12f, 0.16f), Vector3.zero,
                new Vector3(0.38f, 0.48f, 0.42f), pale);
            TrainingVisualUtils.CreatePart("Eye_L", PrimitiveType.Sphere, head, new Vector3(-0.075f, 0.17f, 0.34f), Vector3.zero,
                new Vector3(0.1f, 0.06f, 0.05f), dark);
            TrainingVisualUtils.CreatePart("Eye_R", PrimitiveType.Sphere, head, new Vector3(0.075f, 0.17f, 0.34f), Vector3.zero,
                new Vector3(0.1f, 0.06f, 0.05f), dark);
            TrainingVisualUtils.CreatePart("Mouth", PrimitiveType.Cube, head, new Vector3(0f, 0.0f, 0.335f), Vector3.zero,
                new Vector3(0.1f, 0.04f, 0.03f), dark);

            float[] angles = { 35f, 72f, 108f, 148f };
            float[] hipZ = { 0.40f, 0.25f, 0.10f, -0.05f };
            int idx = 1;
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    float t = angles[i] * Mathf.Deg2Rad;
                    float dx = s * Mathf.Sin(t);
                    float dz = Mathf.Cos(t);
                    float yaw = Mathf.Atan2(-dz, dx) * Mathf.Rad2Deg; // yerel +X bu yöne bakar

                    Transform leg = new GameObject("Spider_Leg_" + idx.ToString("00")).transform;
                    leg.SetParent(root, false);
                    leg.localPosition = new Vector3(s * 0.26f, 0.35f, hipZ[i]);
                    leg.localRotation = Quaternion.Euler(0f, yaw, 0f);

                    Vector3 knee = new Vector3(0.45f, 1.2f, 0f);
                    Vector3 ankle = new Vector3(0.85f, -0.6f, 0f);
                    Segment("Thigh", leg, Vector3.zero, knee, 0.17f, skin);
                    Segment("Shin", leg, knee, ankle, 0.13f, skin);
                    TrainingVisualUtils.CreatePart("Foot", PrimitiveType.Cube, leg, ankle + new Vector3(0.1f, -0.06f, 0f), Vector3.zero,
                        new Vector3(0.26f, 0.06f, 0.11f), skin);
                    idx++;
                }
            }

            Transform fwd = new GameObject("Spider_Forward").transform;
            fwd.SetParent(root, false);
            fwd.localPosition = new Vector3(0f, 0f, 1f);
        }

        private static void Segment(string name, Transform parent, Vector3 a, Vector3 b, float thickness, Material mat)
        {
            Vector3 d = b - a;
            GameObject go = TrainingVisualUtils.CreatePart(name, PrimitiveType.Cube, parent, (a + b) * 0.5f, Vector3.zero,
                new Vector3(thickness, d.magnitude, thickness), mat);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        }
    }
}
