using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.BoarChase
{
    public enum ForestObstacleType
    {
        FallenLog,      // Zıplanarak aşılır (Space)
        MudPuddle       // İçinden geçilirse yavaşlatır
    }

    public class ForestObstacleData
    {
        public ForestObstacleType Type;
        public Vector3 WorldPos;
        public Vector3 Forward;
        public Vector3 Right;
        public float HalfWidth;
        public float HalfDepth;
        public float JumpClearHeight;
        public float CooldownTimer;
        public GameObject VisualObject;
    }

    public struct ForestTreeCollider
    {
        public Vector2 PosXZ;
        public float Radius;
    }

    /// <summary>
    /// Yol veya ray olmadan, 360 derece serbestçe koşulabilen av ormanı (kızılçam + meşe korusu, eski av kulesi).
    /// Görünüm: düz gölgeli low-poly biçimler (<see cref="ForestLowPoly"/>), dönem renkleri; ışığı yönetici kurar
    /// (StoryTimeOfDay). Hiçbir yapay ışık içermez. Oynanış verisi (ağaç/kaya çarpışma yarıçapları, kütükler) değişmedi.
    /// </summary>
    public class ForestChaseTrack : MonoBehaviour
    {
        [Header("Açık Orman Ayarları")]
        public float forestRadius = 72f;
        public int pineTreeCount = 240;
        public int bushClusterCount = 150;
        public int boulderCount = 46;
        public int fallenLogCount = 24;
        public Vector3 safeShelterPosition = new Vector3(26f, 0f, 56f);

        private readonly List<ForestObstacleData> _obstacles = new List<ForestObstacleData>();
        private readonly List<ForestTreeCollider> _treeColliders = new List<ForestTreeCollider>();

        public IReadOnlyList<ForestObstacleData> Obstacles => _obstacles;
        public IReadOnlyList<ForestTreeCollider> TreeColliders => _treeColliders;
        public Vector3 SafeShelterPosition => safeShelterPosition;

        public void BuildForestIfNeeded(int seed = 42)
        {
            Transform existingRoot = transform.Find("ForestTrack_Root");
            if (existingRoot != null)
            {
                if (existingRoot.Find("OpenWildForestMarker") == null)
                {
                    if (Application.isPlaying) Destroy(existingRoot.gameObject);
                    else DestroyImmediate(existingRoot.gameObject);
                }
                else
                {
                    if (_treeColliders.Count == 0)
                    {
                        RebuildColliderCaches(existingRoot);
                    }
                    return;
                }
            }

            _treeColliders.Clear();
            _obstacles.Clear();

            GameObject rootGo = new GameObject("ForestTrack_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            GameObject marker = new GameObject("OpenWildForestMarker");
            marker.transform.SetParent(root, false);

            System.Random rng = new System.Random(seed);

            // Anadolu korusu: kızılçam + meşe karışık, öğleden sonra ışığında. Düz, dönem renkleri (yeşiller zeytin/hardal
            // tarafına çekik, toprak sıcak), low-poly yüzlü biçimler (ForestLowPoly). Yol yok, yapay ışık yok.
            Material groundMat = TrainingVisualUtils.CreateMaterial(new Color(0.29f, 0.30f, 0.17f), 0.04f);
            Material mossPatchMat = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.29f, 0.13f), 0.04f);
            Material earthPatchMat = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.27f, 0.17f), 0.04f);
            Material leafLitterMat = TrainingVisualUtils.CreateMaterial(new Color(0.45f, 0.33f, 0.17f), 0.04f);
            Material barkDarkMat = TrainingVisualUtils.CreateMaterial(new Color(0.25f, 0.18f, 0.13f), 0.06f);
            Material barkLightMat = TrainingVisualUtils.CreateMaterial(new Color(0.40f, 0.25f, 0.16f), 0.06f); // kızılçam kabuğu
            Material oakBarkMat = TrainingVisualUtils.CreateMaterial(new Color(0.31f, 0.27f, 0.22f), 0.06f);
            Material pineDarkMat = TrainingVisualUtils.CreateMaterial(new Color(0.13f, 0.23f, 0.15f), 0.05f);
            Material pineMidMat = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.29f, 0.16f), 0.05f);
            Material pineSunMat = TrainingVisualUtils.CreateMaterial(new Color(0.25f, 0.34f, 0.17f), 0.05f);
            Material oakLeafMat = TrainingVisualUtils.CreateMaterial(new Color(0.27f, 0.35f, 0.15f), 0.05f);
            Material oakLeafWarmMat = TrainingVisualUtils.CreateMaterial(new Color(0.38f, 0.38f, 0.16f), 0.05f);
            Material bushMat = TrainingVisualUtils.CreateMaterial(new Color(0.21f, 0.30f, 0.14f), 0.05f);
            Material fernMat = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.39f, 0.17f), 0.05f);
            Material grassMat = TrainingVisualUtils.CreateMaterial(new Color(0.40f, 0.42f, 0.20f), 0.04f);
            Material rockMat = TrainingVisualUtils.CreateMaterial(new Color(0.47f, 0.45f, 0.40f), 0.08f);
            Material cabinWoodMat = TrainingVisualUtils.CreateMaterial(new Color(0.45f, 0.32f, 0.19f), 0.08f);
            Material roofMat = TrainingVisualUtils.CreateMaterial(new Color(0.34f, 0.23f, 0.15f), 0.06f);

            // Geniş doğal orman tabanı (hiçbir yol/patika yok)
            float floorSize = (forestRadius + 40f) * 2f;
            TrainingVisualUtils.CreatePart("WildForestGround", PrimitiveType.Cube, root,
                new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(floorSize, 0.5f, floorSize), groundMat);

            // Zemin çeşitliliği: düzensiz kenarlı yosun, toprak ve kuru yaprak lekeleri
            for (int i = 0; i < 80; i++)
            {
                Vector2 p = RandomPointInDisk(rng, forestRadius - 4f);
                float sx = 3.5f + (float)rng.NextDouble() * 7.5f;
                float sz = 3.5f + (float)rng.NextDouble() * 7.5f;
                double pick = rng.NextDouble();
                Material patchMat = pick < 0.45 ? mossPatchMat : (pick < 0.75 ? leafLitterMat : earthPatchMat);
                GameObject patch = ForestLowPoly.Part("FloorPatch_" + i, ForestLowPoly.Shape.Blob, i, root,
                    new Vector3(p.x, 0.0f, p.y), new Vector3(0f, (float)rng.NextDouble() * 360f, 0f), new Vector3(sx, 0.05f, sz), patchMat);
                patch.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Domuzun fırladığı başlangıç çalı kümesi (oyuncunun arkası)
            BuildBushCluster(root, new Vector3(-2.4f, 0f, -9.5f), bushMat, fernMat, 1.45f);
            BuildBushCluster(root, new Vector3(2.2f, 0f, -10.2f), bushMat, fernMat, 1.55f);
            BuildBushCluster(root, new Vector3(0f, 0f, -12.0f), pineDarkMat, bushMat, 1.85f);

            // Orman içindeki eski av kulesi (sığınak): kütük direkler, kiremitsi tahta çatı
            BuildWoodenWatchtowerShelter(root, safeShelterPosition, cabinWoodMat, barkDarkMat, roofMat);

            // Dış sınır boyunca sık orman çemberi (doğal sınır); iki sıra, aralarda meşe
            int perimeterCount = 84;
            for (int i = 0; i < perimeterCount; i++)
            {
                float angle = (i / (float)perimeterCount) * Mathf.PI * 2f;
                float r = forestRadius + 2.5f + (float)rng.NextDouble() * 5.5f;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                float scale = 1.25f + (float)rng.NextDouble() * 0.65f;
                if (i % 5 == 2)
                {
                    BuildOakTree(root, pos, scale, oakBarkMat, oakLeafMat, oakLeafWarmMat, rng, registerCollider: false);
                }
                else
                {
                    BuildWildPineTree(root, pos, scale, barkDarkMat, i % 2 == 0 ? pineDarkMat : pineMidMat, pineSunMat, rng, registerCollider: false);
                }
            }

            // 360° açık ormanda organik dağılmış çam ve meşeler (aralarından koşup sıyrılınır)
            int placedTrees = 0;
            int attempts = 0;
            while (placedTrees < pineTreeCount && attempts < pineTreeCount * 6)
            {
                attempts++;
                Vector2 p = RandomPointInDisk(rng, forestRadius - 2f);
                if (IsInsideReservedClearing(p, 5.2f)) continue;
                if (IsTooCloseToExistingSolid(p, 3.4f)) continue;

                float scale = 0.85f + (float)rng.NextDouble() * 0.85f;
                if (rng.NextDouble() < 0.3)
                {
                    BuildOakTree(root, new Vector3(p.x, 0f, p.y), scale, oakBarkMat, oakLeafMat, oakLeafWarmMat, rng, registerCollider: true);
                }
                else
                {
                    Material foliage = rng.NextDouble() < 0.55 ? pineDarkMat : pineMidMat;
                    Material bark = rng.NextDouble() < 0.6 ? barkLightMat : barkDarkMat;
                    BuildWildPineTree(root, new Vector3(p.x, 0f, p.y), scale, bark, foliage, pineSunMat, rng, registerCollider: true);
                }
                placedTrees++;
            }

            // Ot öbekleri (açıklıklarda; ağaç gövdelerinin dibinde değil)
            GameObject grassRoot = new GameObject("GrassTufts");
            grassRoot.transform.SetParent(root, false);
            for (int i = 0; i < 170; i++)
            {
                Vector2 p = RandomPointInDisk(rng, forestRadius - 2f);
                if (IsTooCloseToExistingSolid(p, 1.2f)) continue;
                BuildGrassTuft(grassRoot.transform, new Vector3(p.x, 0f, p.y), 0.7f + (float)rng.NextDouble() * 0.7f, grassMat, i);
            }

            // Yosunlu büyük kayalar (fiziksel engel — etrafından dolaşılır)
            int placedRocks = 0;
            attempts = 0;
            while (placedRocks < boulderCount && attempts < boulderCount * 6)
            {
                attempts++;
                Vector2 p = RandomPointInDisk(rng, forestRadius - 4f);
                if (IsInsideReservedClearing(p, 6.0f)) continue;
                if (IsTooCloseToExistingSolid(p, 2.8f)) continue;

                float scale = 0.85f + (float)rng.NextDouble() * 0.95f;
                BuildMossyBoulder(root, new Vector3(p.x, 0f, p.y), scale, (float)rng.NextDouble() * 360f, rockMat, mossPatchMat, placedRocks);
                placedRocks++;
            }

            // Devrilmiş ağaç kütükleri (Space ile üstünden zıplanabilir!)
            GameObject logsContainer = new GameObject("FallenLogs_Container");
            logsContainer.transform.SetParent(root, false);
            int placedLogs = 0;
            attempts = 0;
            while (placedLogs < fallenLogCount && attempts < fallenLogCount * 6)
            {
                attempts++;
                Vector2 p = RandomPointInDisk(rng, forestRadius - 6f);
                if (IsInsideReservedClearing(p, 7.0f)) continue;
                if (IsTooCloseToExistingSolid(p, 2.6f)) continue;

                float yaw = (float)rng.NextDouble() * 360f;
                BuildFallenLog(logsContainer.transform, new Vector3(p.x, 0f, p.y), yaw, placedLogs, oakBarkMat, mossPatchMat, earthPatchMat);
                placedLogs++;
            }

            // Çalılıklar, eğrelti otları ve kütük dipleri
            for (int i = 0; i < bushClusterCount; i++)
            {
                Vector2 p = RandomPointInDisk(rng, forestRadius - 3f);
                if (IsInsideReservedClearing(p, 4.2f)) continue;
                float scale = 0.65f + (float)rng.NextDouble() * 0.85f;
                BuildBushCluster(root, new Vector3(p.x, 0f, p.y), bushMat, fernMat, scale);
            }
        }

        public void ResetRunObstacles()
        {
            for (int i = 0; i < _obstacles.Count; i++)
            {
                _obstacles[i].CooldownTimer = 0f;
            }
        }

        private bool IsInsideReservedClearing(Vector2 p, float clearance)
        {
            // Oyuncu başlangıç alanı (0,0)
            if (p.sqrMagnitude < clearance * clearance) return true;
            // Domuz başlangıç alanı (0, -10)
            if ((p - new Vector2(0f, -10f)).sqrMagnitude < (clearance + 1f) * (clearance + 1f)) return true;
            // Orman sığınak kulesi çevresi
            Vector2 shelterXZ = new Vector2(safeShelterPosition.x, safeShelterPosition.z);
            if ((p - shelterXZ).sqrMagnitude < (clearance + 4.5f) * (clearance + 4.5f)) return true;
            return false;
        }

        private bool IsTooCloseToExistingSolid(Vector2 p, float minDist)
        {
            float minSq = minDist * minDist;
            for (int i = 0; i < _treeColliders.Count; i++)
            {
                if ((_treeColliders[i].PosXZ - p).sqrMagnitude < minSq) return true;
            }
            return false;
        }

        private static Vector2 RandomPointInDisk(System.Random rng, float radius)
        {
            float angle = (float)(rng.NextDouble() * Mathf.PI * 2.0);
            float r = Mathf.Sqrt((float)rng.NextDouble()) * radius;
            return new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);
        }

        private void BuildWildPineTree(Transform parent, Vector3 pos, float scale, Material barkMat, Material foliageMat,
            Material sunMat, System.Random rng, bool registerCollider)
        {
            GameObject tree = new GameObject(registerCollider ? "SolidPineTree" : "PerimeterPineTree");
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            tree.transform.localScale = Vector3.one * scale;
            int v = rng.Next(ForestLowPoly.Variants);

            // Hafif eğik gövde (kızılçam), katman katman yüzlü koni taç; en üst katman güneş alan açık ton
            float lean = ((float)rng.NextDouble() - 0.5f) * 5f;
            ForestLowPoly.Part("Trunk", ForestLowPoly.Shape.Trunk, v, tree.transform,
                new Vector3(0f, 2.9f, 0f), new Vector3(lean, 0f, lean * 0.6f), new Vector3(0.5f, 2.9f, 0.5f), barkMat);

            float[] baseY = { 2.3f, 3.7f, 5.0f, 6.2f };
            float[] width = { 3.7f, 3.0f, 2.3f, 1.5f };
            float[] height = { 2.6f, 2.3f, 2.0f, 1.9f };
            for (int i = 0; i < baseY.Length; i++)
            {
                float w = width[i] * (0.9f + (float)rng.NextDouble() * 0.2f);
                Material m = i == baseY.Length - 1 ? sunMat : foliageMat;
                ForestLowPoly.Part("Canopy_" + i, ForestLowPoly.Shape.Cone, v + i, tree.transform,
                    new Vector3(lean * 0.02f * i, baseY[i], 0f), new Vector3(0f, (float)rng.NextDouble() * 360f, 0f),
                    new Vector3(w, height[i], w), m);
            }

            if (registerCollider)
            {
                _treeColliders.Add(new ForestTreeCollider
                {
                    PosXZ = new Vector2(pos.x, pos.z),
                    Radius = 0.44f * scale
                });
            }
        }

        private void BuildOakTree(Transform parent, Vector3 pos, float scale, Material barkMat, Material leafMat, Material warmLeafMat,
            System.Random rng, bool registerCollider)
        {
            GameObject tree = new GameObject(registerCollider ? "SolidOakTree" : "PerimeterOakTree");
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            tree.transform.localScale = Vector3.one * scale;
            int v = rng.Next(ForestLowPoly.Variants);

            // Kalın, kısa meşe gövdesi + iki kalın dal, üstünde yüzlü yaprak öbekleri
            ForestLowPoly.Part("Trunk", ForestLowPoly.Shape.Trunk, v, tree.transform,
                new Vector3(0f, 1.8f, 0f), Vector3.zero, new Vector3(0.72f, 1.8f, 0.72f), barkMat);
            ForestLowPoly.Part("Bough_A", ForestLowPoly.Shape.Prism, 0, tree.transform,
                new Vector3(0.55f, 3.6f, 0.1f), new Vector3(0f, 0f, -38f), new Vector3(0.28f, 1.0f, 0.28f), barkMat);
            ForestLowPoly.Part("Bough_B", ForestLowPoly.Shape.Prism, 0, tree.transform,
                new Vector3(-0.5f, 3.8f, -0.2f), new Vector3(10f, 0f, 34f), new Vector3(0.24f, 0.9f, 0.24f), barkMat);

            Vector3[] clumps =
            {
                new Vector3(0f, 5.0f, 0f), new Vector3(1.5f, 4.6f, 0.4f), new Vector3(-1.4f, 4.7f, -0.3f),
                new Vector3(0.3f, 4.5f, 1.4f), new Vector3(-0.2f, 4.4f, -1.4f), new Vector3(0.2f, 6.0f, 0.1f)
            };
            for (int i = 0; i < clumps.Length; i++)
            {
                float s = (i == 0 ? 3.6f : (i == clumps.Length - 1 ? 2.4f : 2.6f)) * (0.88f + (float)rng.NextDouble() * 0.24f);
                Material m = (i == clumps.Length - 1 || rng.NextDouble() < 0.2) ? warmLeafMat : leafMat;
                ForestLowPoly.Part("Leaves_" + i, ForestLowPoly.Shape.Blob, v + i, tree.transform, clumps[i],
                    new Vector3(0f, (float)rng.NextDouble() * 360f, 0f), new Vector3(s, s * 0.78f, s), m);
            }

            if (registerCollider)
            {
                _treeColliders.Add(new ForestTreeCollider
                {
                    PosXZ = new Vector2(pos.x, pos.z),
                    Radius = 0.44f * scale
                });
            }
        }

        private static void BuildGrassTuft(Transform parent, Vector3 pos, float scale, Material grassMat, int idx)
        {
            GameObject tuft = new GameObject("Grass");
            tuft.transform.SetParent(parent, false);
            tuft.transform.position = pos;
            tuft.transform.localScale = Vector3.one * scale;
            for (int k = 0; k < 3; k++)
            {
                float a = (idx * 47 + k * 120) % 360;
                Vector3 off = Quaternion.Euler(0f, a, 0f) * new Vector3(0.12f, 0f, 0f);
                GameObject blade = ForestLowPoly.Part("Blade_" + k, ForestLowPoly.Shape.Cone, idx + k, tuft.transform, off,
                    new Vector3((k - 1) * 9f, a, (k - 1) * -7f), new Vector3(0.16f, 0.42f + 0.1f * k, 0.16f), grassMat);
                blade.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void BuildMossyBoulder(Transform parent, Vector3 pos, float scale, float yaw, Material rockMat, Material mossMat, int idx)
        {
            GameObject rock = new GameObject("SolidBoulder");
            rock.transform.SetParent(parent, false);
            rock.transform.position = pos;
            rock.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            rock.transform.localScale = Vector3.one * scale;

            ForestLowPoly.Part("RockMain", ForestLowPoly.Shape.Rock, idx, rock.transform,
                new Vector3(0f, 0.5f, 0f), new Vector3(6f, 18f, 4f), new Vector3(1.9f, 1.4f, 1.7f), rockMat);
            ForestLowPoly.Part("RockSide", ForestLowPoly.Shape.Rock, idx + 1, rock.transform,
                new Vector3(0.62f, 0.28f, -0.3f), new Vector3(0f, 70f, 0f), new Vector3(1.05f, 0.85f, 0.95f), rockMat);
            ForestLowPoly.Part("RockMoss", ForestLowPoly.Shape.Blob, idx + 2, rock.transform,
                new Vector3(-0.12f, 1.05f, 0.05f), Vector3.zero, new Vector3(1.15f, 0.26f, 0.95f), mossMat);

            _treeColliders.Add(new ForestTreeCollider
            {
                PosXZ = new Vector2(pos.x, pos.z),
                Radius = 0.92f * scale
            });
        }

        private void BuildFallenLog(Transform parent, Vector3 pos, float yaw, int idx, Material barkMat, Material mossMat, Material earthMat)
        {
            GameObject logGo = new GameObject("FallenLog_" + idx);
            logGo.transform.SetParent(parent, false);
            logGo.transform.position = pos;
            logGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Yüzlü kütük, bir ucunda kırık kök (toprak öbeği), üstünde yosun, iki dal kökü
            ForestLowPoly.Part("LogTrunk", ForestLowPoly.Shape.Prism, idx, logGo.transform,
                new Vector3(0f, 0.32f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.6f, 2.2f, 0.6f), barkMat);
            ForestLowPoly.Part("LogRoot", ForestLowPoly.Shape.Rock, idx, logGo.transform,
                new Vector3(2.25f, 0.42f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.95f, 0.5f, 1.05f), earthMat);
            ForestLowPoly.Part("LogMoss", ForestLowPoly.Shape.Blob, idx + 1, logGo.transform,
                new Vector3(0.3f, 0.6f, 0f), new Vector3(0f, 6f, 0f), new Vector3(1.5f, 0.12f, 0.4f), mossMat);
            ForestLowPoly.Part("Stub_A", ForestLowPoly.Shape.Cone, idx, logGo.transform,
                new Vector3(-0.7f, 0.5f, 0.15f), new Vector3(-30f, 0f, 20f), new Vector3(0.16f, 0.55f, 0.16f), barkMat);
            ForestLowPoly.Part("Stub_B", ForestLowPoly.Shape.Cone, idx + 1, logGo.transform,
                new Vector3(0.9f, 0.45f, -0.18f), new Vector3(40f, 0f, -15f), new Vector3(0.14f, 0.45f, 0.14f), barkMat);

            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            _obstacles.Add(new ForestObstacleData
            {
                Type = ForestObstacleType.FallenLog,
                WorldPos = pos,
                Forward = rot * Vector3.forward,
                Right = rot * Vector3.right,
                HalfWidth = 2.2f,
                HalfDepth = 0.42f,
                JumpClearHeight = 0.52f,
                VisualObject = logGo
            });
        }

        private void BuildBushCluster(Transform parent, Vector3 pos, Material matA, Material matB, float scale)
        {
            GameObject bush = new GameObject("Bush");
            bush.transform.SetParent(parent, false);
            bush.transform.position = pos;
            bush.transform.localScale = Vector3.one * scale;
            int v = Mathf.Abs(Mathf.RoundToInt(pos.x * 3.1f + pos.z * 1.7f));

            ForestLowPoly.Part("B1", ForestLowPoly.Shape.Blob, v, bush.transform,
                new Vector3(0f, 0.4f, 0f), new Vector3(0f, v * 37f, 0f), new Vector3(1.35f, 0.95f, 1.2f), matA);
            ForestLowPoly.Part("B2", ForestLowPoly.Shape.Blob, v + 1, bush.transform,
                new Vector3(0.58f, 0.3f, 0.25f), Vector3.zero, new Vector3(0.95f, 0.7f, 0.95f), matB);
            ForestLowPoly.Part("B3", ForestLowPoly.Shape.Blob, v + 2, bush.transform,
                new Vector3(-0.5f, 0.32f, -0.22f), Vector3.zero, new Vector3(0.9f, 0.74f, 0.9f), matA);
        }

        private static void BuildWoodenWatchtowerShelter(Transform parent, Vector3 pos, Material woodMat, Material darkWoodMat, Material roofMat)
        {
            GameObject tower = new GameObject("ForestShelterTower");
            tower.transform.SetParent(parent, false);
            tower.transform.position = pos;
            Transform t = tower.transform;

            // 4 kütük direk (ağaç tepelerinin arasından seçilebilen eski av kulesi)
            float d = 1.9f;
            for (int i = 0; i < 4; i++)
            {
                float sx = (i % 2 == 0) ? -d : d;
                float sz = (i < 2) ? -d : d;
                ForestLowPoly.Part("Post_" + i, ForestLowPoly.Shape.Prism, i, t,
                    new Vector3(sx, 4.5f, sz), new Vector3(0f, i * 23f, 0f), new Vector3(0.34f, 4.5f, 0.34f), darkWoodMat);
            }

            // Çapraz payandalar (iki yan)
            ForestLowPoly.Part("Brace_L", ForestLowPoly.Shape.Prism, 0, t,
                new Vector3(-d, 3.2f, 0f), new Vector3(52f, 0f, 0f), new Vector3(0.16f, 2.5f, 0.16f), darkWoodMat);
            ForestLowPoly.Part("Brace_R", ForestLowPoly.Shape.Prism, 0, t,
                new Vector3(d, 3.2f, 0f), new Vector3(-52f, 0f, 0f), new Vector3(0.16f, 2.5f, 0.16f), darkWoodMat);

            // Alt döşeme, üst gözetleme platformu, korkuluk ve dört yüzlü tahta çatı
            TrainingVisualUtils.CreatePart("LowerDeck", PrimitiveType.Cube, t,
                new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(4.6f, 0.28f, 4.6f), woodMat);
            TrainingVisualUtils.CreatePart("UpperDeck", PrimitiveType.Cube, t,
                new Vector3(0f, 5.2f, 0f), Vector3.zero, new Vector3(4.8f, 0.3f, 4.8f), woodMat);
            for (int i = 0; i < 4; i++)
            {
                Vector3 side = Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0f, 0f, 2.3f);
                TrainingVisualUtils.CreatePart("Rail_" + i, PrimitiveType.Cube, t,
                    side + Vector3.up * 6.15f, new Vector3(0f, i * 90f, 0f), new Vector3(4.6f, 0.12f, 0.12f), darkWoodMat);
            }
            ForestLowPoly.Part("Roof", ForestLowPoly.Shape.Pyramid, 0, t,
                new Vector3(0f, 8.5f, 0f), Vector3.zero, new Vector3(6.2f, 2.1f, 6.2f), roofMat);
            ForestLowPoly.Part("RoofCap", ForestLowPoly.Shape.Cone, 0, t,
                new Vector3(0f, 10.45f, 0f), Vector3.zero, new Vector3(0.24f, 0.5f, 0.24f), darkWoodMat);

            // Merdiven (önden platforma)
            for (int i = 0; i < 2; i++)
            {
                TrainingVisualUtils.CreatePart("LadderRail_" + i, PrimitiveType.Cube, t,
                    new Vector3(-0.35f + i * 0.7f, 2.7f, -d - 0.55f), new Vector3(12f, 0f, 0f), new Vector3(0.08f, 5.4f, 0.08f), darkWoodMat);
            }
            for (int r = 0; r < 9; r++)
            {
                float y = 0.5f + r * 0.55f;
                float z = -d - 0.55f + (y - 2.7f) * Mathf.Tan(12f * Mathf.Deg2Rad);
                TrainingVisualUtils.CreatePart("Rung_" + r, PrimitiveType.Cube, t,
                    new Vector3(0f, y, z), Vector3.zero, new Vector3(0.7f, 0.06f, 0.08f), woodMat);
            }

            // Arka ve yan tahta perde (önü açık — oyuncu içine sığınabilir)
            TrainingVisualUtils.CreatePart("BackWall", PrimitiveType.Cube, t,
                new Vector3(0f, 1.3f, d), Vector3.zero, new Vector3(4.0f, 2.4f, 0.22f), woodMat);
            TrainingVisualUtils.CreatePart("SideWall_L", PrimitiveType.Cube, t,
                new Vector3(-d, 1.3f, 0f), Vector3.zero, new Vector3(0.22f, 2.4f, 4.0f), woodMat);
            TrainingVisualUtils.CreatePart("SideWall_R", PrimitiveType.Cube, t,
                new Vector3(d, 1.3f, 0f), Vector3.zero, new Vector3(0.22f, 2.4f, 4.0f), woodMat);
            for (int i = 0; i < 3; i++)
            {
                // Tahta perdenin üstünde yatay bant (tahta tahta görünsün)
                TrainingVisualUtils.CreatePart("Plank_" + i, PrimitiveType.Cube, t,
                    new Vector3(0f, 0.55f + i * 0.75f, d - 0.13f), Vector3.zero, new Vector3(4.0f, 0.06f, 0.04f), darkWoodMat);
            }
        }

        private void RebuildColliderCaches(Transform root)
        {
            _treeColliders.Clear();
            _obstacles.Clear();

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == "SolidPineTree" || child.name == "SolidOakTree")
                {
                    _treeColliders.Add(new ForestTreeCollider
                    {
                        PosXZ = new Vector2(child.position.x, child.position.z),
                        Radius = 0.44f * child.localScale.x
                    });
                }
                else if (child.name == "SolidBoulder")
                {
                    _treeColliders.Add(new ForestTreeCollider
                    {
                        PosXZ = new Vector2(child.position.x, child.position.z),
                        Radius = 0.92f * child.localScale.x
                    });
                }
                else if (child.name == "FallenLogs_Container")
                {
                    for (int j = 0; j < child.childCount; j++)
                    {
                        Transform log = child.GetChild(j);
                        _obstacles.Add(new ForestObstacleData
                        {
                            Type = ForestObstacleType.FallenLog,
                            WorldPos = log.position,
                            Forward = log.forward,
                            Right = log.right,
                            HalfWidth = 2.2f,
                            HalfDepth = 0.42f,
                            JumpClearHeight = 0.52f,
                            VisualObject = log.gameObject
                        });
                    }
                }
            }
        }
    }
}
