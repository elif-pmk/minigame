using System.Collections.Generic;
using TrainingMiniGames.Core;
using UnityEngine;

namespace TrainingMiniGames.BoarChase
{
    public enum ForestObstacleType
    {
        FallenLog,      // Zıplanarak aşılır (Space / W)
        MossyBoulder,   // Sağa veya sola kaçılarak aşılır (A / D)
        MudPuddle       // İçinden geçilirse yavaşlatır
    }

    public class ForestObstacleData
    {
        public ForestObstacleType Type;
        public float X;
        public float Z;
        public float HalfWidth;
        public float HalfDepth;
        public float JumpClearHeight;
        public bool Triggered;
        public GameObject VisualObject;
    }

    public class ForestChaseTrack : MonoBehaviour
    {
        [Header("Parkur Ayarları")]
        public float escapeDistance = 180f;
        public float trailHalfWidth = 3.8f;

        private readonly List<ForestObstacleData> _obstacles = new List<ForestObstacleData>();
        private Transform _gateDoorLeft;
        private Transform _gateDoorRight;
        private bool _gateClosed;
        private float _gateCloseAnim;

        public IReadOnlyList<ForestObstacleData> Obstacles => _obstacles;

        public void BuildForestIfNeeded(int seed = 42)
        {
            Transform existingRoot = transform.Find("ForestTrack_Root");
            if (existingRoot != null)
            {
                CacheGateDoors(existingRoot);
                if (_obstacles.Count == 0)
                {
                    RebuildObstacles(existingRoot, seed);
                }
                return;
            }

            GameObject rootGo = new GameObject("ForestTrack_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            System.Random rng = new System.Random(seed);

            // URP Materyaller
            Material forestFloorMat = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.27f, 0.14f), 0.08f);
            Material dirtTrailMat = TrainingVisualUtils.CreateMaterial(new Color(0.37f, 0.27f, 0.18f), 0.08f);
            Material barkMat = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.18f, 0.10f), 0.12f);
            Material pineDarkMat = TrainingVisualUtils.CreateMaterial(new Color(0.11f, 0.28f, 0.14f), 0.10f);
            Material pineMidMat = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.36f, 0.17f), 0.12f);
            Material bushMat = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.34f, 0.15f), 0.12f);
            Material fernMat = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.42f, 0.17f), 0.14f);
            Material woodGateMat = TrainingVisualUtils.CreateMaterial(new Color(0.35f, 0.23f, 0.12f), 0.18f);
            Material lanternGlowMat = TrainingVisualUtils.CreateMaterial(
                new Color(1f, 0.80f, 0.32f),
                0.4f,
                0f,
                new Color(1.8f, 1.15f, 0.30f));

            float totalLen = escapeDistance + 64f;
            float centerZ = (escapeDistance * 0.5f) + 6f;

            // Geniş Orman Zemini
            TrainingVisualUtils.CreatePart("ForestFloor", PrimitiveType.Cube, root,
                new Vector3(0f, -0.25f, centerZ), Vector3.zero, new Vector3(72f, 0.5f, totalLen), forestFloorMat);

            // Toprak Orman Patikası
            TrainingVisualUtils.CreatePart("DirtTrail", PrimitiveType.Cube, root,
                new Vector3(0f, 0.01f, centerZ), Vector3.zero, new Vector3(trailHalfWidth * 2.15f, 0.04f, totalLen), dirtTrailMat);

            // Başlangıç Çalılıkları (Domuzun fırladığı nokta!)
            BuildBushCluster(root, new Vector3(-2.6f, 0f, -6.5f), bushMat, fernMat, 1.4f);
            BuildBushCluster(root, new Vector3(2.4f, 0f, -7.2f), bushMat, fernMat, 1.5f);
            BuildBushCluster(root, new Vector3(0f, 0f, -9.2f), pineDarkMat, bushMat, 1.8f);

            // İki Yan Boyunca Yoğun Çam & Orman Ağaçları + Çalılıklar
            for (float z = -16f; z <= escapeDistance + 28f; z += 4.2f)
            {
                // Sol ve sağ koridor boyunca 3 derinlik katmanı ağaç
                for (int side = -1; side <= 1; side += 2)
                {
                    // Yakın ağaç
                    float xNear = side * (trailHalfWidth + 1.8f + (float)rng.NextDouble() * 2.6f);
                    float zJitter = ((float)rng.NextDouble() - 0.5f) * 2.2f;
                    float scaleNear = 0.85f + (float)rng.NextDouble() * 0.55f;
                    BuildPineTree(root, new Vector3(xNear, 0f, z + zJitter), scaleNear, barkMat,
                        rng.NextDouble() < 0.5 ? pineDarkMat : pineMidMat);

                    // Orta katman ağaç
                    float xMid = side * (trailHalfWidth + 6.5f + (float)rng.NextDouble() * 6.5f);
                    float scaleMid = 1.05f + (float)rng.NextDouble() * 0.65f;
                    BuildPineTree(root, new Vector3(xMid, 0f, z + ((float)rng.NextDouble() - 0.5f) * 3.5f), scaleMid, barkMat, pineDarkMat);

                    // Kenar çalı ve eğrelti otları
                    if (rng.NextDouble() < 0.72)
                    {
                        float bx = side * (trailHalfWidth + 0.55f + (float)rng.NextDouble() * 1.4f);
                        BuildBushCluster(root, new Vector3(bx, 0f, z + ((float)rng.NextDouble() - 0.5f) * 2f),
                            bushMat, fernMat, 0.7f + (float)rng.NextDouble() * 0.55f);
                    }
                }

                // Her 30 metrede ahşap mesafe direği
                int zInt = Mathf.RoundToInt(z);
                if (zInt > 10 && zInt < escapeDistance - 15 && zInt % 30 < 5)
                {
                    TrainingVisualUtils.CreatePart("TrailPost_" + zInt, PrimitiveType.Cylinder, root,
                        new Vector3(trailHalfWidth + 0.7f, 0.65f, z), Vector3.zero, new Vector3(0.14f, 0.65f, 0.14f), woodGateMat);
                }
            }

            // Güvenli Sığınak Kapısı & Gözetleme Kulesi (Bitiş Noktası)
            BuildSafeHavenGate(root, escapeDistance, woodGateMat, barkMat, lanternGlowMat);

            // Engelleri Yerleştir
            RebuildObstacles(root, seed);
        }

        public void ResetObstaclesAndGate(int seed = 42)
        {
            _gateClosed = false;
            _gateCloseAnim = 0f;
            if (_gateDoorLeft != null) _gateDoorLeft.localRotation = Quaternion.Euler(0f, -82f, 0f);
            if (_gateDoorRight != null) _gateDoorRight.localRotation = Quaternion.Euler(0f, 82f, 0f);

            Transform root = transform.Find("ForestTrack_Root");
            if (root != null)
            {
                RebuildObstacles(root, seed);
            }
        }

        private void RebuildObstacles(Transform root, int seed)
        {
            Transform existingObs = root.Find("Obstacles_Container");
            if (existingObs != null)
            {
                if (Application.isPlaying) Destroy(existingObs.gameObject);
                else DestroyImmediate(existingObs.gameObject);
            }
            _obstacles.Clear();

            GameObject containerGo = new GameObject("Obstacles_Container");
            containerGo.transform.SetParent(root, false);
            Transform container = containerGo.transform;

            Material logBarkMat = TrainingVisualUtils.CreateMaterial(new Color(0.34f, 0.22f, 0.12f), 0.15f);
            Material mossMat = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.40f, 0.16f), 0.15f);
            Material boulderMat = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.44f, 0.43f), 0.18f);
            Material mudMat = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.13f, 0.08f), 0.68f);

            System.Random rng = new System.Random(seed + 77);
            float[] lanes = { -2.2f, 0f, 2.2f };
            int lastLane = 1;
            int idx = 0;

            for (float z = 18f; z <= escapeDistance - 14f; z += 12.5f + (float)rng.NextDouble() * 4.5f)
            {
                double roll = rng.NextDouble();
                ForestObstacleType obsType;
                if (idx == 0)
                {
                    obsType = ForestObstacleType.MossyBoulder; // İlk engel kaçış hissi için kaya
                }
                else if (idx == 1)
                {
                    obsType = ForestObstacleType.FallenLog; // İkinci engel zıplama öğretisi için kütük
                }
                else if (roll < 0.36)
                {
                    obsType = ForestObstacleType.FallenLog;
                }
                else if (roll < 0.74)
                {
                    obsType = ForestObstacleType.MossyBoulder;
                }
                else
                {
                    obsType = ForestObstacleType.MudPuddle;
                }

                if (obsType == ForestObstacleType.FallenLog)
                {
                    // Kütük patikanın büyük kısmını kaplar ama zıplanabilir!
                    float x = ((float)rng.NextDouble() - 0.5f) * 1.4f;
                    GameObject logGo = new GameObject("Obs_FallenLog_" + idx);
                    logGo.transform.SetParent(container, false);
                    logGo.transform.position = new Vector3(x, 0f, z);

                    TrainingVisualUtils.CreatePart("LogTrunk", PrimitiveType.Cylinder, logGo.transform,
                        new Vector3(0f, 0.38f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.66f, 2.65f, 0.66f), logBarkMat);
                    TrainingVisualUtils.CreatePart("LogMoss", PrimitiveType.Cube, logGo.transform,
                        new Vector3(0.4f, 0.66f, 0f), new Vector3(0f, 8f, 0f), new Vector3(1.4f, 0.14f, 0.42f), mossMat);

                    _obstacles.Add(new ForestObstacleData
                    {
                        Type = ForestObstacleType.FallenLog,
                        X = x,
                        Z = z,
                        HalfWidth = 2.65f,
                        HalfDepth = 0.48f,
                        JumpClearHeight = 0.62f,
                        VisualObject = logGo
                    });
                }
                else if (obsType == ForestObstacleType.MossyBoulder)
                {
                    int laneIdx = rng.Next(0, lanes.Length);
                    if (laneIdx == lastLane) laneIdx = (laneIdx + 1) % lanes.Length;
                    lastLane = laneIdx;
                    float x = lanes[laneIdx];

                    GameObject rockGo = new GameObject("Obs_Boulder_" + idx);
                    rockGo.transform.SetParent(container, false);
                    rockGo.transform.position = new Vector3(x, 0f, z);

                    TrainingVisualUtils.CreatePart("RockMain", PrimitiveType.Sphere, rockGo.transform,
                        new Vector3(0f, 0.58f, 0f), new Vector3(12f, 25f, 8f), new Vector3(1.65f, 1.25f, 1.45f), boulderMat);
                    TrainingVisualUtils.CreatePart("RockSide", PrimitiveType.Sphere, rockGo.transform,
                        new Vector3(0.55f, 0.35f, -0.25f), Vector3.zero, new Vector3(0.95f, 0.78f, 0.85f), boulderMat);
                    TrainingVisualUtils.CreatePart("RockMoss", PrimitiveType.Sphere, rockGo.transform,
                        new Vector3(-0.15f, 1.05f, 0.05f), Vector3.zero, new Vector3(0.95f, 0.30f, 0.82f), mossMat);

                    _obstacles.Add(new ForestObstacleData
                    {
                        Type = ForestObstacleType.MossyBoulder,
                        X = x,
                        Z = z,
                        HalfWidth = 1.02f,
                        HalfDepth = 0.82f,
                        JumpClearHeight = 1.35f,
                        VisualObject = rockGo
                    });
                }
                else
                {
                    int laneIdx = rng.Next(0, lanes.Length);
                    float x = lanes[laneIdx] * 0.85f;

                    GameObject mudGo = new GameObject("Obs_Mud_" + idx);
                    mudGo.transform.SetParent(container, false);
                    mudGo.transform.position = new Vector3(x, 0f, z);

                    TrainingVisualUtils.CreatePart("MudPatch", PrimitiveType.Cylinder, mudGo.transform,
                        new Vector3(0f, 0.03f, 0f), Vector3.zero, new Vector3(2.8f, 0.03f, 2.5f), mudMat);

                    _obstacles.Add(new ForestObstacleData
                    {
                        Type = ForestObstacleType.MudPuddle,
                        X = x,
                        Z = z,
                        HalfWidth = 1.35f,
                        HalfDepth = 1.20f,
                        JumpClearHeight = 0.25f,
                        VisualObject = mudGo
                    });
                }

                idx++;
            }
        }

        private void BuildPineTree(Transform parent, Vector3 pos, float scale, Material barkMat, Material foliageMat)
        {
            GameObject tree = new GameObject("PineTree");
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.localScale = Vector3.one * scale;

            TrainingVisualUtils.CreatePart("Trunk", PrimitiveType.Cylinder, tree.transform,
                new Vector3(0f, 2.2f, 0f), Vector3.zero, new Vector3(0.55f, 2.2f, 0.55f), barkMat);
            TrainingVisualUtils.CreatePart("Canopy_Low", PrimitiveType.Sphere, tree.transform,
                new Vector3(0f, 4.1f, 0f), Vector3.zero, new Vector3(3.4f, 2.6f, 3.4f), foliageMat);
            TrainingVisualUtils.CreatePart("Canopy_Mid", PrimitiveType.Sphere, tree.transform,
                new Vector3(0f, 5.8f, 0f), Vector3.zero, new Vector3(2.6f, 2.3f, 2.6f), foliageMat);
            TrainingVisualUtils.CreatePart("Canopy_Top", PrimitiveType.Sphere, tree.transform,
                new Vector3(0f, 7.2f, 0f), Vector3.zero, new Vector3(1.6f, 1.8f, 1.6f), foliageMat);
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

        private void BuildSafeHavenGate(Transform parent, float gateZ, Material woodMat, Material darkWoodMat, Material lanternMat)
        {
            GameObject gateRoot = new GameObject("SafeHavenGate");
            gateRoot.transform.SetParent(parent, false);
            gateRoot.transform.position = new Vector3(0f, 0f, gateZ);

            // Sol & Sağ Kütük Kazıklar (Palisade)
            for (int i = 0; i < 6; i++)
            {
                float x = 3.8f + i * 0.72f;
                TrainingVisualUtils.CreatePart("Palisade_L_" + i, PrimitiveType.Cylinder, gateRoot.transform,
                    new Vector3(-x, 2.1f, 0f), Vector3.zero, new Vector3(0.62f, 2.1f, 0.62f), darkWoodMat);
                TrainingVisualUtils.CreatePart("Palisade_R_" + i, PrimitiveType.Cylinder, gateRoot.transform,
                    new Vector3(x, 2.1f, 0f), Vector3.zero, new Vector3(0.62f, 2.1f, 0.62f), darkWoodMat);
            }

            // Ana Kapı Sütunları & Üst Kemer
            TrainingVisualUtils.CreatePart("GatePost_L", PrimitiveType.Cube, gateRoot.transform,
                new Vector3(-3.3f, 2.6f, 0f), Vector3.zero, new Vector3(0.65f, 5.2f, 0.65f), woodMat);
            TrainingVisualUtils.CreatePart("GatePost_R", PrimitiveType.Cube, gateRoot.transform,
                new Vector3(3.3f, 2.6f, 0f), Vector3.zero, new Vector3(0.65f, 5.2f, 0.65f), woodMat);
            TrainingVisualUtils.CreatePart("GateLintle", PrimitiveType.Cube, gateRoot.transform,
                new Vector3(0f, 4.9f, 0f), Vector3.zero, new Vector3(7.6f, 0.65f, 0.85f), woodMat);

            // Sıcak Parlayan Fenerler
            TrainingVisualUtils.CreatePart("Lantern_L", PrimitiveType.Sphere, gateRoot.transform,
                new Vector3(-3.3f, 4.0f, -0.55f), Vector3.zero, new Vector3(0.45f, 0.55f, 0.45f), lanternMat);
            TrainingVisualUtils.CreatePart("Lantern_R", PrimitiveType.Sphere, gateRoot.transform,
                new Vector3(3.3f, 4.0f, -0.55f), Vector3.zero, new Vector3(0.45f, 0.55f, 0.45f), lanternMat);

            // Açılır / Kapanır Kapı Kanatları
            GameObject leftPivot = new GameObject("GateDoor_LeftPivot");
            leftPivot.transform.SetParent(gateRoot.transform, false);
            leftPivot.transform.localPosition = new Vector3(-3.0f, 0f, 0f);
            leftPivot.transform.localRotation = Quaternion.Euler(0f, -82f, 0f);
            TrainingVisualUtils.CreatePart("DoorLeaf_L", PrimitiveType.Cube, leftPivot.transform,
                new Vector3(1.5f, 2.1f, 0f), Vector3.zero, new Vector3(3.0f, 4.2f, 0.25f), woodMat);
            _gateDoorLeft = leftPivot.transform;

            GameObject rightPivot = new GameObject("GateDoor_RightPivot");
            rightPivot.transform.SetParent(gateRoot.transform, false);
            rightPivot.transform.localPosition = new Vector3(3.0f, 0f, 0f);
            rightPivot.transform.localRotation = Quaternion.Euler(0f, 82f, 0f);
            TrainingVisualUtils.CreatePart("DoorLeaf_R", PrimitiveType.Cube, rightPivot.transform,
                new Vector3(-1.5f, 2.1f, 0f), Vector3.zero, new Vector3(3.0f, 4.2f, 0.25f), woodMat);
            _gateDoorRight = rightPivot.transform;
        }

        private void CacheGateDoors(Transform root)
        {
            Transform gate = root.Find("SafeHavenGate");
            if (gate != null)
            {
                _gateDoorLeft = gate.Find("GateDoor_LeftPivot");
                _gateDoorRight = gate.Find("GateDoor_RightPivot");
            }
        }

        public void SlamGateShut()
        {
            _gateClosed = true;
        }

        private void Update()
        {
            if (_gateClosed && _gateCloseAnim < 1f)
            {
                _gateCloseAnim = Mathf.Min(1f, _gateCloseAnim + Time.deltaTime * 4.5f);
                float angle = Mathf.Lerp(82f, 0f, Mathf.SmoothStep(0f, 1f, _gateCloseAnim));
                if (_gateDoorLeft != null) _gateDoorLeft.localRotation = Quaternion.Euler(0f, -angle, 0f);
                if (_gateDoorRight != null) _gateDoorRight.localRotation = Quaternion.Euler(0f, angle, 0f);
            }
        }
    }
}
