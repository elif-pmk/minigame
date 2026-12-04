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
    /// Yol veya ray olmadan, 360 derece serbestçe koşulabilen vahşi sabah ormanı (The Forest tarzı açık orman hissi).
    /// Hiçbir yapay ışık içermez.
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

            // Doğal sabah ormanı materyalleri — yol yok, yapay ışık yok
            Material groundGrassMat = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.29f, 0.14f), 0.08f);
            Material mossPatchMat = TrainingVisualUtils.CreateMaterial(new Color(0.14f, 0.24f, 0.11f), 0.06f);
            Material earthPatchMat = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.21f, 0.14f), 0.08f);
            Material barkDarkMat = TrainingVisualUtils.CreateMaterial(new Color(0.27f, 0.18f, 0.11f), 0.12f);
            Material barkLightMat = TrainingVisualUtils.CreateMaterial(new Color(0.35f, 0.24f, 0.14f), 0.12f);
            Material pineDarkMat = TrainingVisualUtils.CreateMaterial(new Color(0.09f, 0.24f, 0.12f), 0.10f);
            Material pineMidMat = TrainingVisualUtils.CreateMaterial(new Color(0.14f, 0.33f, 0.15f), 0.12f);
            Material bushMat = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.31f, 0.13f), 0.12f);
            Material fernMat = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.39f, 0.16f), 0.14f);
            Material rockMat = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.44f, 0.43f), 0.16f);
            Material cabinWoodMat = TrainingVisualUtils.CreateMaterial(new Color(0.38f, 0.25f, 0.14f), 0.16f);

            // Geniş doğal orman tabanı (hiçbir yol/patika yok)
            float floorSize = (forestRadius + 40f) * 2f;
            TrainingVisualUtils.CreatePart("WildForestGround", PrimitiveType.Cube, root,
                new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(floorSize, 0.5f, floorSize), groundGrassMat);

            // Doğal orman zemini çeşitliliği (yosun ve yaprak/toprak lekeleri)
            for (int i = 0; i < 65; i++)
            {
                Vector2 p = RandomPointInDisk(rng, forestRadius - 4f);
                float sx = 3.5f + (float)rng.NextDouble() * 7.5f;
                float sz = 3.5f + (float)rng.NextDouble() * 7.5f;
                Material patchMat = rng.NextDouble() < 0.6 ? mossPatchMat : earthPatchMat;
                TrainingVisualUtils.CreatePart("FloorPatch_" + i, PrimitiveType.Cylinder, root,
                    new Vector3(p.x, 0.01f, p.y), Vector3.zero, new Vector3(sx, 0.02f, sz), patchMat);
            }

            // Domuzun fırladığı başlangıç çalı kümesi (oyuncunun arkası)
            BuildBushCluster(root, new Vector3(-2.4f, 0f, -9.5f), bushMat, fernMat, 1.45f);
            BuildBushCluster(root, new Vector3(2.2f, 0f, -10.2f), bushMat, fernMat, 1.55f);
            BuildBushCluster(root, new Vector3(0f, 0f, -12.0f), pineDarkMat, bushMat, 1.85f);

            // Orman içi ahşap gözetleme kulesi / sığınak (The Forest hissi için doğal bir hedef nokta, ışık yok)
            BuildWoodenWatchtowerShelter(root, safeShelterPosition, cabinWoodMat, barkDarkMat);

            // Dış sınır boyunca çok sık orman çemberi (doğal sınır)
            int perimeterCount = 72;
            for (int i = 0; i < perimeterCount; i++)
            {
                float angle = (i / (float)perimeterCount) * Mathf.PI * 2f;
                float r = forestRadius + 2.5f + (float)rng.NextDouble() * 4.5f;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                float scale = 1.25f + (float)rng.NextDouble() * 0.65f;
                BuildWildPineTree(root, pos, scale, barkDarkMat, i % 2 == 0 ? pineDarkMat : pineMidMat, registerCollider: false);
            }

            // 360° açık ormanda organik dağılmış çam ağaçları (aralarından koşup sıyrılınır!)
            int placedTrees = 0;
            int attempts = 0;
            while (placedTrees < pineTreeCount && attempts < pineTreeCount * 6)
            {
                attempts++;
                Vector2 p = RandomPointInDisk(rng, forestRadius - 2f);
                if (IsInsideReservedClearing(p, 5.2f)) continue;
                if (IsTooCloseToExistingSolid(p, 3.4f)) continue;

                float scale = 0.85f + (float)rng.NextDouble() * 0.85f;
                Material foliage = rng.NextDouble() < 0.55 ? pineDarkMat : pineMidMat;
                Material bark = rng.NextDouble() < 0.6 ? barkDarkMat : barkLightMat;
                BuildWildPineTree(root, new Vector3(p.x, 0f, p.y), scale, bark, foliage, registerCollider: true);
                placedTrees++;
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
                BuildMossyBoulder(root, new Vector3(p.x, 0f, p.y), scale, (float)rng.NextDouble() * 360f, rockMat, mossPatchMat);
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
                BuildFallenLog(logsContainer.transform, new Vector3(p.x, 0f, p.y), yaw, placedLogs, barkLightMat, mossPatchMat);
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

        private void BuildWildPineTree(Transform parent, Vector3 pos, float scale, Material barkMat, Material foliageMat, bool registerCollider)
        {
            GameObject tree = new GameObject(registerCollider ? "SolidPineTree" : "PerimeterPineTree");
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.localScale = Vector3.one * scale;

            TrainingVisualUtils.CreatePart("Trunk", PrimitiveType.Cylinder, tree.transform,
                new Vector3(0f, 2.8f, 0f), Vector3.zero, new Vector3(0.56f, 2.8f, 0.56f), barkMat);
            TrainingVisualUtils.CreatePart("Canopy_Low", PrimitiveType.Sphere, tree.transform,
                new Vector3(0f, 4.7f, 0f), Vector3.zero, new Vector3(3.6f, 2.7f, 3.6f), foliageMat);
            TrainingVisualUtils.CreatePart("Canopy_Mid", PrimitiveType.Sphere, tree.transform,
                new Vector3(0f, 6.5f, 0f), Vector3.zero, new Vector3(2.8f, 2.4f, 2.8f), foliageMat);
            TrainingVisualUtils.CreatePart("Canopy_Top", PrimitiveType.Sphere, tree.transform,
                new Vector3(0f, 8.1f, 0f), Vector3.zero, new Vector3(1.7f, 1.9f, 1.7f), foliageMat);

            if (registerCollider)
            {
                _treeColliders.Add(new ForestTreeCollider
                {
                    PosXZ = new Vector2(pos.x, pos.z),
                    Radius = 0.44f * scale
                });
            }
        }

        private void BuildMossyBoulder(Transform parent, Vector3 pos, float scale, float yaw, Material rockMat, Material mossMat)
        {
            GameObject rock = new GameObject("SolidBoulder");
            rock.transform.SetParent(parent, false);
            rock.transform.position = pos;
            rock.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            rock.transform.localScale = Vector3.one * scale;

            TrainingVisualUtils.CreatePart("RockMain", PrimitiveType.Sphere, rock.transform,
                new Vector3(0f, 0.55f, 0f), new Vector3(12f, 18f, 8f), new Vector3(1.8f, 1.35f, 1.6f), rockMat);
            TrainingVisualUtils.CreatePart("RockSide", PrimitiveType.Sphere, rock.transform,
                new Vector3(0.55f, 0.34f, -0.25f), Vector3.zero, new Vector3(1.05f, 0.82f, 0.95f), rockMat);
            TrainingVisualUtils.CreatePart("RockMoss", PrimitiveType.Sphere, rock.transform,
                new Vector3(-0.10f, 1.05f, 0.05f), Vector3.zero, new Vector3(1.05f, 0.30f, 0.90f), mossMat);

            _treeColliders.Add(new ForestTreeCollider
            {
                PosXZ = new Vector2(pos.x, pos.z),
                Radius = 0.92f * scale
            });
        }

        private void BuildFallenLog(Transform parent, Vector3 pos, float yaw, int idx, Material barkMat, Material mossMat)
        {
            GameObject logGo = new GameObject("FallenLog_" + idx);
            logGo.transform.SetParent(parent, false);
            logGo.transform.position = pos;
            logGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            TrainingVisualUtils.CreatePart("LogTrunk", PrimitiveType.Cylinder, logGo.transform,
                new Vector3(0f, 0.34f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.58f, 2.2f, 0.58f), barkMat);
            TrainingVisualUtils.CreatePart("LogMoss", PrimitiveType.Cube, logGo.transform,
                new Vector3(0.3f, 0.58f, 0f), new Vector3(0f, 6f, 0f), new Vector3(1.2f, 0.12f, 0.34f), mossMat);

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

            TrainingVisualUtils.CreatePart("B1", PrimitiveType.Sphere, bush.transform,
                new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(1.3f, 0.95f, 1.2f), matA);
            TrainingVisualUtils.CreatePart("B2", PrimitiveType.Sphere, bush.transform,
                new Vector3(0.55f, 0.35f, 0.25f), Vector3.zero, new Vector3(0.95f, 0.72f, 0.95f), matB);
            TrainingVisualUtils.CreatePart("B3", PrimitiveType.Sphere, bush.transform,
                new Vector3(-0.48f, 0.38f, -0.2f), Vector3.zero, new Vector3(0.9f, 0.78f, 0.9f), matA);
        }

        private void BuildWoodenWatchtowerShelter(Transform parent, Vector3 pos, Material woodMat, Material darkWoodMat)
        {
            GameObject tower = new GameObject("ForestShelterTower");
            tower.transform.SetParent(parent, false);
            tower.transform.position = pos;

            // 4 Yüksek Kütük Direk (Ağaç tepelerinin arasından seçilebilen rustik orman kulesi)
            float d = 1.9f;
            TrainingVisualUtils.CreatePart("Post_FL", PrimitiveType.Cylinder, tower.transform,
                new Vector3(-d, 4.5f, -d), Vector3.zero, new Vector3(0.32f, 4.5f, 0.32f), darkWoodMat);
            TrainingVisualUtils.CreatePart("Post_FR", PrimitiveType.Cylinder, tower.transform,
                new Vector3(d, 4.5f, -d), Vector3.zero, new Vector3(0.32f, 4.5f, 0.32f), darkWoodMat);
            TrainingVisualUtils.CreatePart("Post_BL", PrimitiveType.Cylinder, tower.transform,
                new Vector3(-d, 4.5f, d), Vector3.zero, new Vector3(0.32f, 4.5f, 0.32f), darkWoodMat);
            TrainingVisualUtils.CreatePart("Post_BR", PrimitiveType.Cylinder, tower.transform,
                new Vector3(d, 4.5f, d), Vector3.zero, new Vector3(0.32f, 4.5f, 0.32f), darkWoodMat);

            // Alt Ahşap Zemin & Üst Gözetleme Platformu + Çatı
            TrainingVisualUtils.CreatePart("LowerDeck", PrimitiveType.Cube, tower.transform,
                new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(4.6f, 0.28f, 4.6f), woodMat);
            TrainingVisualUtils.CreatePart("UpperDeck", PrimitiveType.Cube, tower.transform,
                new Vector3(0f, 5.2f, 0f), Vector3.zero, new Vector3(4.8f, 0.32f, 4.8f), woodMat);
            TrainingVisualUtils.CreatePart("Roof", PrimitiveType.Cube, tower.transform,
                new Vector3(0f, 9.1f, 0f), new Vector3(0f, 45f, 0f), new Vector3(5.6f, 0.38f, 5.6f), darkWoodMat);

            // Arka ve yan korkuluk duvarları (önü açık — oyuncu içine sığınabilir)
            TrainingVisualUtils.CreatePart("BackWall", PrimitiveType.Cube, tower.transform,
                new Vector3(0f, 1.3f, d), Vector3.zero, new Vector3(4.0f, 2.4f, 0.24f), woodMat);
            TrainingVisualUtils.CreatePart("SideWall_L", PrimitiveType.Cube, tower.transform,
                new Vector3(-d, 1.3f, 0f), Vector3.zero, new Vector3(0.24f, 2.4f, 4.0f), woodMat);
            TrainingVisualUtils.CreatePart("SideWall_R", PrimitiveType.Cube, tower.transform,
                new Vector3(d, 1.3f, 0f), Vector3.zero, new Vector3(0.24f, 2.4f, 4.0f), woodMat);
        }

        private void RebuildColliderCaches(Transform root)
        {
            _treeColliders.Clear();
            _obstacles.Clear();

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child.name == "SolidPineTree")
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
