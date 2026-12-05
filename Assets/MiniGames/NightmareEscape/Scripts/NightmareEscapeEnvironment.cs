using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.NightmareEscape
{
    public enum PalaceObstacleKind
    {
        JumpOver,      // Space ile üstünden atla (devrilmiş sütun, gölge yarığı)
        DuckUnder,     // C / Ctrl ile altından eğilerek geç (düşük kırık kiriş / avize)
        SideBlock,     // Yanından sıyrıl (devrilmiş masa, kitaplık, mangal)
        SwingingHazard // Koridor boyunca sallanan kırık avize (zamanlayarak geç)
    }

    public class CorridorDoor
    {
        public Vector3 Position;
        public Vector3 AxisForward; // Kapıdan geçiş yönü (+Z veya +X)
        public Transform LeftPivot;
        public Transform RightPivot;
        public bool IsOpen;
        public float OpenBlend;
    }

    public class CorridorObstacle
    {
        public PalaceObstacleKind Kind;
        public Vector3 Position;
        public Vector3 Forward;
        public Vector3 Right;
        public float HalfWidth;
        public float HalfDepth;
        public float RequiredJumpHeight;
        public float MaxDuckEyeHeight;
        public float Cooldown;
        public Transform AnimatedTransform;
        public float SwingPhaseOffset;
    }

    public class NightmareEscapeEnvironment : MonoBehaviour
    {
        // 3 Kanatlı Kıvrımlı Saray (90 derece dönüşlü!)
        // Kanat 1: (0,0,0) -> (0,0,36) [+Z]
        // Kanat 2: (0,0,36) -> (38,0,36) [+X]
        // Kanat 3: (38,0,36) -> (38,0,84) [+Z]
        // Taht Salonu: (38,0,84) -> (38,0,110)
        public static readonly Vector3 CorridorSpawn = new Vector3(0f, 0f, 3f);
        public static readonly Vector3 Corner1 = new Vector3(0f, 0f, 36f);
        public static readonly Vector3 Corner2 = new Vector3(38f, 0f, 36f);
        public static readonly Vector3 ThroneEntry = new Vector3(38f, 0f, 84f);
        public static readonly Vector3 SwordPedestalPos = new Vector3(38f, 0f, 94f);
        public static readonly Vector3 MorningRoomCenter = new Vector3(0f, 0f, 220f);
        public static readonly Vector3 MorningBedSpawn = new Vector3(-2.2f, 0f, 217.5f);
        public static readonly Vector3 MorningWindowPos = new Vector3(0f, 0f, 224.2f);

        public List<CorridorDoor> Doors { get; private set; } = new List<CorridorDoor>();
        public List<CorridorObstacle> Obstacles { get; private set; } = new List<CorridorObstacle>();
        public Vector3[] MonsterRouteWaypoints { get; private set; }

        public Transform MonsterTransform { get; private set; }
        public Transform MonsterLeftArm { get; private set; }
        public Transform MonsterRightArm { get; private set; }
        public GameObject PedestalSwordObject { get; private set; }
        public Transform FirstPersonSwordPivot { get; private set; }

        private readonly List<Light> _flickerTorches = new List<Light>();
        private float _monsterHoverPhase;
        private float _swordSwingTimer;

        public void BuildIfNeeded()
        {
            Transform existing = transform.Find("NightmareEscape_Root");
            if (existing != null)
            {
                if (existing.Find("MultiWingMarker") == null)
                {
                    if (Application.isPlaying) Destroy(existing.gameObject);
                    else DestroyImmediate(existing.gameObject);
                }
                else return;
            }

            GameObject rootGo = new GameObject("NightmareEscape_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            GameObject marker = new GameObject("MultiWingMarker");
            marker.transform.SetParent(root, false);

            MonsterRouteWaypoints = new Vector3[]
            {
                new Vector3(0f, 0f, 36f),
                new Vector3(38f, 0f, 36f),
                new Vector3(38f, 0f, 84f)
            };

            BuildMultiWingNightmarePalace(root);
            BuildSultanMonster(root);
            BuildMorningChamberAndCityView(root);
        }

        private void BuildMultiWingNightmarePalace(Transform root)
        {
            GameObject palace = new GameObject("NightmarePalace");
            palace.transform.SetParent(root, false);

            Material darkStone = TrainingVisualUtils.CreateMaterial(new Color(0.14f, 0.12f, 0.16f), 0.22f);
            Material darkWall = TrainingVisualUtils.CreateMaterial(new Color(0.19f, 0.14f, 0.19f), 0.14f);
            Material crimsonCarpet = TrainingVisualUtils.CreateMaterial(new Color(0.45f, 0.07f, 0.10f), 0.12f);
            Material tapestryMat = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.09f, 0.14f), 0.15f);
            Material pillarMat = TrainingVisualUtils.CreateMaterial(new Color(0.25f, 0.21f, 0.26f), 0.26f);
            Material woodDark = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.16f, 0.10f), 0.20f);
            Material goldTrim = TrainingVisualUtils.CreateMaterial(
                new Color(0.95f, 0.76f, 0.26f), 0.65f, 0.55f, new Color(0.42f, 0.30f, 0.05f));
            Material emberMat = TrainingVisualUtils.CreateMaterial(
                new Color(1f, 0.42f, 0.12f), 0.4f, 0f, new Color(1.9f, 0.52f, 0.10f));
            Material riftGlow = TrainingVisualUtils.CreateMaterial(
                new Color(0.88f, 0.12f, 0.18f), 0.4f, 0f, new Color(1.6f, 0.18f, 0.22f));
            Material rubbleMat = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.26f, 0.28f), 0.16f);
            Material silverBlade = TrainingVisualUtils.CreateMaterial(
                new Color(0.86f, 0.90f, 0.96f), 0.85f, 0.90f, new Color(0.28f, 0.36f, 0.52f));

            Doors.Clear();
            Obstacles.Clear();
            _flickerTorches.Clear();

            // ============================================================
            // KANAT 1: Z = -10 .. 40, X = 0 (+Z yönünde)
            // ============================================================
            BuildCorridorSegment(palace.transform, "Wing1",
                new Vector3(0f, 0f, 15f), new Vector3(8.6f, 6.0f, 50f), Vector3.forward,
                darkStone, darkWall, crimsonCarpet, pillarMat, tapestryMat, emberMat,
                hasLeftWall: true, hasRightWall: true, rightOpeningZMin: 31.8f, rightOpeningZMax: 40.2f);

            // Kanat 1 Engelleri:
            // 1) Devrilmiş mermer sütun (Space ile atla)
            AddJumpObstacle(palace.transform, new Vector3(0f, 0f, 13f), Vector3.forward, rubbleMat, isRift: false);
            // 2) Devrilmiş ziyafet masası (Sol tarafı kapatır -> Sağdan sıyrıl!)
            AddSideBlockObstacle(palace.transform, new Vector3(-1.65f, 0f, 20.5f), Vector3.forward, woodDark, goldTrim, "OverturnedTable");
            // 3) Kırık alçak kiriş (Ctrl / C ile eğilerek geç!)
            AddDuckObstacle(palace.transform, new Vector3(0f, 0f, 27.5f), Vector3.forward, woodDark, goldTrim);
            // 4) Kapı #1 (Z = 33.5) — hemen ardında sağa 90° dönüş!
            Doors.Add(BuildCorridorDoor(palace.transform, new Vector3(0f, 0f, 33.5f), Vector3.forward, woodDark, goldTrim, 0));

            // Köşe 1 yönlendirme kemeri (Sağa dön!)
            TrainingVisualUtils.CreatePart("Corner1_BackWall", PrimitiveType.Cube, palace.transform,
                new Vector3(0f, 3.0f, 40.4f), Vector3.zero, new Vector3(9.2f, 6.0f, 0.6f), darkWall);
            AddWallTorch(palace.transform, new Vector3(3.2f, 2.8f, 39.8f), emberMat);

            // ============================================================
            // KANAT 2: X = 4 .. 42, Z = 36 (+X yönünde, Doğu Galerisi)
            // ============================================================
            BuildCorridorSegment(palace.transform, "Wing2",
                new Vector3(21f, 0f, 36f), new Vector3(44f, 6.0f, 8.6f), Vector3.right,
                darkStone, darkWall, crimsonCarpet, pillarMat, tapestryMat, emberMat,
                hasLeftWall: true, hasRightWall: true, rightOpeningZMin: 33.8f, rightOpeningZMax: 42.2f);

            // Kanat 2 Engelleri:
            // 1) Devrilmiş kitaplık (Sağ tarafı kapatır -> Soldan geç!)
            AddSideBlockObstacle(palace.transform, new Vector3(11.5f, 0f, 34.4f), Vector3.right, woodDark, tapestryMat, "FallenBookcase");
            // 2) Kırmızı gölge yarığı (Space ile atla!)
            AddJumpObstacle(palace.transform, new Vector3(19.5f, 0f, 36f), Vector3.right, riftGlow, isRift: true);
            // 3) Sallanan kırık pirinç avize (Zamanlayarak yanından geç!)
            AddSwingingChandelier(palace.transform, new Vector3(27.0f, 0f, 36f), Vector3.right, goldTrim, emberMat, 0.4f);
            // 4) Kapı #2 (X = 33.5, Z = 36) — hemen ardında sola (+Z) 90° dönüş!
            Doors.Add(BuildCorridorDoor(palace.transform, new Vector3(33.5f, 0f, 36f), Vector3.right, woodDark, goldTrim, 1));

            TrainingVisualUtils.CreatePart("Corner2_RightWall", PrimitiveType.Cube, palace.transform,
                new Vector3(42.4f, 3.0f, 36f), Vector3.zero, new Vector3(0.6f, 6.0f, 9.2f), darkWall);
            AddWallTorch(palace.transform, new Vector3(41.8f, 2.8f, 38.8f), emberMat);

            // ============================================================
            // KANAT 3: Z = 40 .. 84, X = 38 (+Z yönünde, Taht Salonu Girişi)
            // ============================================================
            BuildCorridorSegment(palace.transform, "Wing3",
                new Vector3(38f, 0f, 62f), new Vector3(8.6f, 6.0f, 46f), Vector3.forward,
                darkStone, darkWall, crimsonCarpet, pillarMat, tapestryMat, emberMat,
                hasLeftWall: true, hasRightWall: true, rightOpeningZMin: -999f, rightOpeningZMax: -999f);

            // Kanat 3 Engelleri (Hızlı S-slalom + eğil + atla!):
            // 1) Sol sandık barikatı
            AddSideBlockObstacle(palace.transform, new Vector3(36.4f, 0f, 47.5f), Vector3.forward, woodDark, goldTrim, "ChestBarricade_L");
            // 2) Sağ sandık barikatı
            AddSideBlockObstacle(palace.transform, new Vector3(39.6f, 0f, 54.0f), Vector3.forward, woodDark, goldTrim, "ChestBarricade_R");
            // 3) Alçak düşmüş avize kirişi (Ctrl / C ile eğil!)
            AddDuckObstacle(palace.transform, new Vector3(38f, 0f, 61.5f), Vector3.forward, woodDark, goldTrim);
            // 4) Sallanan avize
            AddSwingingChandelier(palace.transform, new Vector3(38f, 0f, 69.0f), Vector3.forward, goldTrim, emberMat, 2.1f);
            // 5) Son gölge yarığı (Space ile atla!)
            AddJumpObstacle(palace.transform, new Vector3(38f, 0f, 75.5f), Vector3.forward, riftGlow, isRift: true);
            // 6) Büyük Taht Salonu Kapısı #3 (X = 38, Z = 82.0)
            Doors.Add(BuildCorridorDoor(palace.transform, new Vector3(38f, 0f, 82.0f), Vector3.forward, woodDark, goldTrim, 2));

            // ============================================================
            // TAHT SALONU (X = 38, Z = 84 .. 110)
            // ============================================================
            TrainingVisualUtils.CreatePart("ThroneFloor", PrimitiveType.Cube, palace.transform,
                new Vector3(38f, -0.25f, 97f), Vector3.zero, new Vector3(22f, 0.5f, 26f), darkStone);
            TrainingVisualUtils.CreatePart("ThroneCarpet", PrimitiveType.Cube, palace.transform,
                new Vector3(38f, 0.02f, 97f), Vector3.zero, new Vector3(6.5f, 0.04f, 22f), crimsonCarpet);
            TrainingVisualUtils.CreatePart("ThroneWall_N", PrimitiveType.Cube, palace.transform,
                new Vector3(38f, 4.0f, 109.5f), Vector3.zero, new Vector3(22f, 8.0f, 0.8f), darkWall);
            TrainingVisualUtils.CreatePart("ThroneWall_W", PrimitiveType.Cube, palace.transform,
                new Vector3(27.4f, 4.0f, 97f), Vector3.zero, new Vector3(0.8f, 8.0f, 26f), darkWall);
            TrainingVisualUtils.CreatePart("ThroneWall_E", PrimitiveType.Cube, palace.transform,
                new Vector3(48.6f, 4.0f, 97f), Vector3.zero, new Vector3(0.8f, 8.0f, 26f), darkWall);
            TrainingVisualUtils.CreatePart("ThroneCeiling", PrimitiveType.Cube, palace.transform,
                new Vector3(38f, 8.0f, 97f), Vector3.zero, new Vector3(22f, 0.6f, 26f), darkStone);

            AddWallTorch(palace.transform, new Vector3(30f, 3.4f, 94f), emberMat);
            AddWallTorch(palace.transform, new Vector3(46f, 3.4f, 94f), emberMat);

            // Karanlık Taht
            TrainingVisualUtils.CreatePart("ThroneDais", PrimitiveType.Cube, palace.transform,
                new Vector3(38f, 0.35f, 105.5f), Vector3.zero, new Vector3(5.6f, 0.7f, 4.2f), pillarMat);
            TrainingVisualUtils.CreatePart("ThroneSeat", PrimitiveType.Cube, palace.transform,
                new Vector3(38f, 1.35f, 106.2f), Vector3.zero, new Vector3(2.0f, 1.4f, 1.4f), goldTrim);
            TrainingVisualUtils.CreatePart("ThroneBack", PrimitiveType.Cube, palace.transform,
                new Vector3(38f, 2.75f, 106.8f), Vector3.zero, new Vector3(2.2f, 2.8f, 0.35f), goldTrim);

            // İlk Abinin Kılıcı Kaidesi
            TrainingVisualUtils.CreatePart("SwordPedestal", PrimitiveType.Cylinder, palace.transform,
                SwordPedestalPos + new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(0.85f, 0.55f, 0.85f), pillarMat);

            GameObject swordObj = new GameObject("EldestBrotherSword");
            swordObj.transform.SetParent(palace.transform, false);
            swordObj.transform.position = SwordPedestalPos + new Vector3(0f, 1.55f, 0f);
            TrainingVisualUtils.CreatePart("Blade", PrimitiveType.Cube, swordObj.transform,
                new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(0.09f, 1.25f, 0.025f), silverBlade);
            TrainingVisualUtils.CreatePart("Guard", PrimitiveType.Cube, swordObj.transform,
                new Vector3(0f, -0.35f, 0f), Vector3.zero, new Vector3(0.36f, 0.06f, 0.07f), goldTrim);
            TrainingVisualUtils.CreatePart("Grip", PrimitiveType.Cylinder, swordObj.transform,
                new Vector3(0f, -0.52f, 0f), Vector3.zero, new Vector3(0.055f, 0.16f, 0.055f), woodDark);
            PedestalSwordObject = swordObj;
        }

        private void BuildCorridorSegment(
            Transform parent, string name, Vector3 center, Vector3 size, Vector3 axisForward,
            Material floorMat, Material wallMat, Material carpetMat, Material pillarMat, Material tapestryMat, Material emberMat,
            bool hasLeftWall, bool hasRightWall, float rightOpeningZMin, float rightOpeningZMax)
        {
            GameObject seg = new GameObject(name);
            seg.transform.SetParent(parent, false);

            bool alongZ = Mathf.Abs(axisForward.z) > 0.5f;
            TrainingVisualUtils.CreatePart("Floor", PrimitiveType.Cube, seg.transform,
                new Vector3(center.x, -0.25f, center.z), Vector3.zero, new Vector3(size.x, 0.5f, size.z), floorMat);
            TrainingVisualUtils.CreatePart("Ceiling", PrimitiveType.Cube, seg.transform,
                new Vector3(center.x, size.y + 0.1f, center.z), Vector3.zero, new Vector3(size.x + 0.6f, 0.5f, size.z + 0.6f), floorMat);

            Vector3 carpetSize = alongZ ? new Vector3(3.4f, 0.04f, size.z - 2f) : new Vector3(size.x - 2f, 0.04f, 3.4f);
            TrainingVisualUtils.CreatePart("Carpet", PrimitiveType.Cube, seg.transform,
                new Vector3(center.x, 0.02f, center.z), Vector3.zero, carpetSize, carpetMat);

            if (alongZ)
            {
                if (hasLeftWall)
                {
                    TrainingVisualUtils.CreatePart("Wall_L", PrimitiveType.Cube, seg.transform,
                        new Vector3(center.x - 4.3f, size.y * 0.5f, center.z), Vector3.zero, new Vector3(0.6f, size.y, size.z), wallMat);
                }
                if (hasRightWall)
                {
                    // Eğer sağda köşe açılışı varsa duvarı açılıştan önce kes
                    float zMin = center.z - size.z * 0.5f;
                    float zMax = center.z + size.z * 0.5f;
                    if (rightOpeningZMin > zMin && rightOpeningZMin < zMax)
                    {
                        float len = rightOpeningZMin - zMin;
                        TrainingVisualUtils.CreatePart("Wall_R_Part", PrimitiveType.Cube, seg.transform,
                            new Vector3(center.x + 4.3f, size.y * 0.5f, zMin + len * 0.5f), Vector3.zero, new Vector3(0.6f, size.y, len), wallMat);
                    }
                    else
                    {
                        TrainingVisualUtils.CreatePart("Wall_R", PrimitiveType.Cube, seg.transform,
                            new Vector3(center.x + 4.3f, size.y * 0.5f, center.z), Vector3.zero, new Vector3(0.6f, size.y, size.z), wallMat);
                    }
                }

                // Sütunlar, duvar halıları ve titreyen meşaleler
                for (float z = center.z - size.z * 0.42f; z <= center.z + size.z * 0.42f; z += 9f)
                {
                    TrainingVisualUtils.CreatePart("PillarL", PrimitiveType.Cylinder, seg.transform,
                        new Vector3(center.x - 3.65f, 3.0f, z), Vector3.zero, new Vector3(0.52f, 3.0f, 0.52f), pillarMat);
                    if (z < rightOpeningZMin - 1f || z > rightOpeningZMax + 1f)
                    {
                        TrainingVisualUtils.CreatePart("PillarR", PrimitiveType.Cylinder, seg.transform,
                            new Vector3(center.x + 3.65f, 3.0f, z), Vector3.zero, new Vector3(0.52f, 3.0f, 0.52f), pillarMat);
                    }
                    TrainingVisualUtils.CreatePart("TapestryL", PrimitiveType.Cube, seg.transform,
                        new Vector3(center.x - 3.92f, 3.2f, z + 4.5f), Vector3.zero, new Vector3(0.08f, 2.8f, 1.5f), tapestryMat);
                    if (Mathf.RoundToInt(z) % 18 == 0)
                    {
                        AddWallTorch(seg.transform, new Vector3(center.x - 3.7f, 2.7f, z + 2.2f), emberMat);
                    }
                }
            }
            else
            {
                // +X boyunca giden Doğu Galerisi:
                // Güney duvarı Kanat 1'in (X <= 4.3) çıkışını kapatmamak için X = 4.3'ten başlar!
                float xMin = center.x - size.x * 0.5f;
                float xMax = center.x + size.x * 0.5f;
                float southStart = 4.3f;
                float southLen = Mathf.Max(2f, xMax - southStart);
                TrainingVisualUtils.CreatePart("Wall_S_Part", PrimitiveType.Cube, seg.transform,
                    new Vector3(southStart + southLen * 0.5f, size.y * 0.5f, center.z - 4.3f), Vector3.zero, new Vector3(southLen, size.y, 0.6f), wallMat);

                float northLen = Mathf.Max(2f, rightOpeningZMin - xMin);
                TrainingVisualUtils.CreatePart("Wall_N_Part", PrimitiveType.Cube, seg.transform,
                    new Vector3(xMin + northLen * 0.5f, size.y * 0.5f, center.z + 4.3f), Vector3.zero, new Vector3(northLen, size.y, 0.6f), wallMat);

                for (float x = southStart + 3.5f; x <= center.x + size.x * 0.42f; x += 9f)
                {
                    TrainingVisualUtils.CreatePart("PillarS", PrimitiveType.Cylinder, seg.transform,
                        new Vector3(x, 3.0f, center.z - 3.65f), Vector3.zero, new Vector3(0.52f, 3.0f, 0.52f), pillarMat);
                    if (x < rightOpeningZMin - 1f)
                    {
                        TrainingVisualUtils.CreatePart("PillarN", PrimitiveType.Cylinder, seg.transform,
                            new Vector3(x, 3.0f, center.z + 3.65f), Vector3.zero, new Vector3(0.52f, 3.0f, 0.52f), pillarMat);
                    }
                    if (Mathf.RoundToInt(x) % 18 == 0)
                    {
                        AddWallTorch(seg.transform, new Vector3(x + 2f, 2.7f, center.z - 3.7f), emberMat);
                    }
                }
            }
        }

        private void AddWallTorch(Transform parent, Vector3 pos, Material emberMat)
        {
            GameObject t = TrainingVisualUtils.CreatePart("WallTorch", PrimitiveType.Sphere, parent,
                pos, Vector3.zero, new Vector3(0.28f, 0.34f, 0.28f), emberMat);
            Light l = t.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.42f, 0.16f);
            l.intensity = 6.5f;
            l.range = 14f;
            l.shadows = LightShadows.None;
            _flickerTorches.Add(l);
        }

        private void AddJumpObstacle(Transform parent, Vector3 pos, Vector3 forward, Material mat, bool isRift)
        {
            Vector3 right = new Vector3(forward.z, 0f, -forward.x).normalized;
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

            GameObject go = new GameObject(isRift ? "ShadowRift" : "FallenPillar");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (isRift)
            {
                TrainingVisualUtils.CreatePart("RiftGlow", PrimitiveType.Cube, go.transform,
                    new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(6.8f, 0.14f, 1.35f), mat);
            }
            else
            {
                TrainingVisualUtils.CreatePart("FallenColumn", PrimitiveType.Cylinder, go.transform,
                    new Vector3(0f, 0.38f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.66f, 3.3f, 0.66f), mat);
            }

            Obstacles.Add(new CorridorObstacle
            {
                Kind = PalaceObstacleKind.JumpOver,
                Position = pos,
                Forward = forward,
                Right = right,
                HalfWidth = 3.5f,
                HalfDepth = isRift ? 0.68f : 0.45f,
                RequiredJumpHeight = 0.50f
            });
        }

        private void AddDuckObstacle(Transform parent, Vector3 pos, Vector3 forward, Material woodMat, Material goldMat)
        {
            Vector3 right = new Vector3(forward.z, 0f, -forward.x).normalized;
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

            GameObject go = new GameObject("LowFallenBeam");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Yerden 1.28m yüksekte kalın düşmüş ahşap kiriş (eğilerek altından geçilir!)
            TrainingVisualUtils.CreatePart("Beam", PrimitiveType.Cube, go.transform,
                new Vector3(0f, 1.68f, 0f), Vector3.zero, new Vector3(7.6f, 0.72f, 0.65f), woodMat);
            TrainingVisualUtils.CreatePart("GoldBand", PrimitiveType.Cube, go.transform,
                new Vector3(0f, 1.32f, 0f), Vector3.zero, new Vector3(7.6f, 0.08f, 0.70f), goldMat);

            Obstacles.Add(new CorridorObstacle
            {
                Kind = PalaceObstacleKind.DuckUnder,
                Position = pos,
                Forward = forward,
                Right = right,
                HalfWidth = 3.8f,
                HalfDepth = 0.50f,
                MaxDuckEyeHeight = 1.22f
            });
        }

        private void AddSideBlockObstacle(Transform parent, Vector3 pos, Vector3 forward, Material mainMat, Material trimMat, string name)
        {
            Vector3 right = new Vector3(forward.z, 0f, -forward.x).normalized;
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            TrainingVisualUtils.CreatePart("BlockBody", PrimitiveType.Cube, go.transform,
                new Vector3(0f, 0.95f, 0f), new Vector3(0f, 8f, 10f), new Vector3(3.2f, 1.9f, 1.25f), mainMat);
            TrainingVisualUtils.CreatePart("BlockTrim", PrimitiveType.Cube, go.transform,
                new Vector3(0f, 1.85f, 0f), Vector3.zero, new Vector3(3.3f, 0.16f, 1.3f), trimMat);

            Obstacles.Add(new CorridorObstacle
            {
                Kind = PalaceObstacleKind.SideBlock,
                Position = pos,
                Forward = forward,
                Right = right,
                HalfWidth = 1.70f,
                HalfDepth = 0.72f
            });
        }

        private void AddSwingingChandelier(Transform parent, Vector3 pos, Vector3 forward, Material goldMat, Material emberMat, float phaseOffset)
        {
            Vector3 right = new Vector3(forward.z, 0f, -forward.x).normalized;
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

            GameObject pivot = new GameObject("SwingingChandelierPivot");
            pivot.transform.SetParent(parent, false);
            pivot.transform.position = pos + new Vector3(0f, 5.8f, 0f);
            pivot.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            TrainingVisualUtils.CreatePart("Chain", PrimitiveType.Cylinder, pivot.transform,
                new Vector3(0f, -2.1f, 0f), Vector3.zero, new Vector3(0.08f, 2.1f, 0.08f), goldMat);
            TrainingVisualUtils.CreatePart("Ring", PrimitiveType.Cylinder, pivot.transform,
                new Vector3(0f, -4.35f, 0f), Vector3.zero, new Vector3(1.65f, 0.18f, 1.65f), goldMat);
            TrainingVisualUtils.CreatePart("CoreFlame", PrimitiveType.Sphere, pivot.transform,
                new Vector3(0f, -4.15f, 0f), Vector3.zero, new Vector3(0.55f, 0.55f, 0.55f), emberMat);

            Obstacles.Add(new CorridorObstacle
            {
                Kind = PalaceObstacleKind.SwingingHazard,
                Position = pos,
                Forward = forward,
                Right = right,
                HalfWidth = 0.95f,
                HalfDepth = 0.85f,
                AnimatedTransform = pivot.transform,
                SwingPhaseOffset = phaseOffset
            });
        }

        private CorridorDoor BuildCorridorDoor(Transform parent, Vector3 pos, Vector3 forward, Material woodMat, Material goldMat, int idx)
        {
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            GameObject frame = new GameObject("PalaceDoor_" + idx);
            frame.transform.SetParent(parent, false);
            frame.transform.position = pos;
            frame.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            TrainingVisualUtils.CreatePart("Header", PrimitiveType.Cube, frame.transform,
                new Vector3(0f, 4.9f, 0f), Vector3.zero, new Vector3(8.2f, 2.2f, 0.6f), woodMat);

            GameObject leftP = new GameObject("LeftPivot");
            leftP.transform.SetParent(frame.transform, false);
            leftP.transform.localPosition = new Vector3(-3.6f, 0f, 0f);
            TrainingVisualUtils.CreatePart("LeafL", PrimitiveType.Cube, leftP.transform,
                new Vector3(1.8f, 2.0f, 0f), Vector3.zero, new Vector3(3.6f, 4.0f, 0.28f), woodMat);
            TrainingVisualUtils.CreatePart("RingL", PrimitiveType.Sphere, leftP.transform,
                new Vector3(3.15f, 1.65f, -0.20f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.16f), goldMat);

            GameObject rightP = new GameObject("RightPivot");
            rightP.transform.SetParent(frame.transform, false);
            rightP.transform.localPosition = new Vector3(3.6f, 0f, 0f);
            TrainingVisualUtils.CreatePart("LeafR", PrimitiveType.Cube, rightP.transform,
                new Vector3(-1.8f, 2.0f, 0f), Vector3.zero, new Vector3(3.6f, 4.0f, 0.28f), woodMat);
            TrainingVisualUtils.CreatePart("RingR", PrimitiveType.Sphere, rightP.transform,
                new Vector3(-3.15f, 1.65f, -0.20f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.16f), goldMat);

            return new CorridorDoor
            {
                Position = pos,
                AxisForward = forward.normalized,
                LeftPivot = leftP.transform,
                RightPivot = rightP.transform
            };
        }

        private void BuildSultanMonster(Transform root)
        {
            GameObject monster = new GameObject("SultanMonster");
            monster.transform.SetParent(root, false);
            monster.transform.position = new Vector3(0f, 0f, -8f);
            MonsterTransform = monster.transform;

            Material shadowMat = TrainingVisualUtils.CreateMaterial(new Color(0.05f, 0.03f, 0.06f), 0.15f);
            Material cloakMat = TrainingVisualUtils.CreateMaterial(new Color(0.32f, 0.04f, 0.06f), 0.12f);
            Material crownGold = TrainingVisualUtils.CreateMaterial(
                new Color(0.98f, 0.76f, 0.22f), 0.65f, 0.55f, new Color(0.55f, 0.34f, 0.04f));
            Material eyeRed = TrainingVisualUtils.CreateMaterial(
                new Color(1f, 0.22f, 0.12f), 0.5f, 0f, new Color(2.0f, 0.35f, 0.10f));

            TrainingVisualUtils.CreatePart("ShadowTorso", PrimitiveType.Cylinder, monster.transform,
                new Vector3(0f, 1.55f, 0f), Vector3.zero, new Vector3(1.55f, 1.55f, 1.15f), shadowMat);
            TrainingVisualUtils.CreatePart("RoyalCloak", PrimitiveType.Cube, monster.transform,
                new Vector3(0f, 1.65f, -0.62f), new Vector3(10f, 0f, 0f), new Vector3(1.9f, 2.8f, 0.18f), cloakMat);
            TrainingVisualUtils.CreatePart("MonsterHead", PrimitiveType.Sphere, monster.transform,
                new Vector3(0f, 3.15f, 0.12f), Vector3.zero, new Vector3(0.86f, 0.96f, 0.86f), shadowMat);
            TrainingVisualUtils.CreatePart("SultanCrown", PrimitiveType.Cylinder, monster.transform,
                new Vector3(0f, 3.72f, 0.10f), new Vector3(0f, 0f, 8f), new Vector3(0.74f, 0.30f, 0.74f), crownGold);
            TrainingVisualUtils.CreatePart("EyeL", PrimitiveType.Sphere, monster.transform,
                new Vector3(-0.22f, 3.22f, 0.52f), Vector3.zero, new Vector3(0.16f, 0.12f, 0.10f), eyeRed);
            TrainingVisualUtils.CreatePart("EyeR", PrimitiveType.Sphere, monster.transform,
                new Vector3(0.22f, 3.22f, 0.52f), Vector3.zero, new Vector3(0.16f, 0.12f, 0.10f), eyeRed);

            GameObject lArm = new GameObject("MonsterArmL");
            lArm.transform.SetParent(monster.transform, false);
            lArm.transform.localPosition = new Vector3(-0.98f, 2.55f, 0.25f);
            TrainingVisualUtils.CreatePart("ArmMesh", PrimitiveType.Cube, lArm.transform,
                new Vector3(0f, -0.2f, 0.75f), new Vector3(16f, 10f, 0f), new Vector3(0.32f, 0.32f, 1.65f), shadowMat);
            MonsterLeftArm = lArm.transform;

            GameObject rArm = new GameObject("MonsterArmR");
            rArm.transform.SetParent(monster.transform, false);
            rArm.transform.localPosition = new Vector3(0.98f, 2.55f, 0.25f);
            TrainingVisualUtils.CreatePart("ArmMesh", PrimitiveType.Cube, rArm.transform,
                new Vector3(0f, -0.2f, 0.75f), new Vector3(16f, -10f, 0f), new Vector3(0.32f, 0.32f, 1.65f), shadowMat);
            MonsterRightArm = rArm.transform;
        }

        private void BuildMorningChamberAndCityView(Transform root)
        {
            GameObject morning = new GameObject("MorningPalaceChamber");
            morning.transform.SetParent(root, false);
            morning.transform.position = MorningRoomCenter;

            Material woodFloor = TrainingVisualUtils.CreateMaterial(new Color(0.46f, 0.32f, 0.20f), 0.22f);
            Material warmPlaster = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.83f, 0.72f), 0.14f);
            Material carpetWarm = TrainingVisualUtils.CreateMaterial(new Color(0.64f, 0.18f, 0.18f), 0.12f);
            Material bedCloth = TrainingVisualUtils.CreateMaterial(new Color(0.90f, 0.88f, 0.82f), 0.12f);
            Material cityStone = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.72f, 0.64f), 0.16f);
            Material roofClay = TrainingVisualUtils.CreateMaterial(new Color(0.68f, 0.32f, 0.20f), 0.18f);
            Material domeLead = TrainingVisualUtils.CreateMaterial(new Color(0.46f, 0.50f, 0.54f), 0.38f, 0.35f);
            Material hillGreen = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.44f, 0.28f), 0.10f);

            TrainingVisualUtils.CreatePart("RoomFloor", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(11f, 0.5f, 11f), woodFloor);
            TrainingVisualUtils.CreatePart("RoomCarpet", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(6.5f, 0.04f, 6.5f), carpetWarm);
            TrainingVisualUtils.CreatePart("Wall_S", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, 2.6f, -5.2f), Vector3.zero, new Vector3(11f, 5.2f, 0.5f), warmPlaster);
            TrainingVisualUtils.CreatePart("Wall_W", PrimitiveType.Cube, morning.transform,
                new Vector3(-5.2f, 2.6f, 0f), Vector3.zero, new Vector3(0.5f, 5.2f, 11f), warmPlaster);
            TrainingVisualUtils.CreatePart("Wall_E", PrimitiveType.Cube, morning.transform,
                new Vector3(5.2f, 2.6f, 0f), Vector3.zero, new Vector3(0.5f, 5.2f, 11f), warmPlaster);
            TrainingVisualUtils.CreatePart("Ceiling", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, 5.2f, 0f), Vector3.zero, new Vector3(11f, 0.4f, 11f), woodFloor);

            TrainingVisualUtils.CreatePart("WindowSill", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, 0.55f, 5.2f), Vector3.zero, new Vector3(11f, 1.1f, 0.6f), warmPlaster);
            TrainingVisualUtils.CreatePart("WindowTop", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, 4.45f, 5.2f), Vector3.zero, new Vector3(11f, 1.5f, 0.6f), warmPlaster);
            TrainingVisualUtils.CreatePart("WindowPillarL", PrimitiveType.Cube, morning.transform,
                new Vector3(-4.1f, 2.6f, 5.2f), Vector3.zero, new Vector3(2.2f, 4.0f, 0.6f), warmPlaster);
            TrainingVisualUtils.CreatePart("WindowPillarR", PrimitiveType.Cube, morning.transform,
                new Vector3(4.1f, 2.6f, 5.2f), Vector3.zero, new Vector3(2.2f, 4.0f, 0.6f), warmPlaster);

            TrainingVisualUtils.CreatePart("BedFrame", PrimitiveType.Cube, morning.transform,
                new Vector3(-3.3f, 0.35f, -2.5f), Vector3.zero, new Vector3(2.4f, 0.7f, 3.0f), woodFloor);
            TrainingVisualUtils.CreatePart("BedSheet", PrimitiveType.Cube, morning.transform,
                new Vector3(-3.3f, 0.74f, -2.5f), Vector3.zero, new Vector3(2.2f, 0.16f, 2.8f), bedCloth);
            TrainingVisualUtils.CreatePart("StudyDesk", PrimitiveType.Cube, morning.transform,
                new Vector3(3.4f, 0.45f, -1.5f), Vector3.zero, new Vector3(1.6f, 0.9f, 2.4f), woodFloor);

            TrainingVisualUtils.CreatePart("CityBaseHills", PrimitiveType.Cube, morning.transform,
                new Vector3(0f, -6.5f, 48f), Vector3.zero, new Vector3(110f, 6f, 80f), hillGreen);

            System.Random rng = new System.Random(505);
            for (int i = 0; i < 30; i++)
            {
                float x = ((float)rng.NextDouble() * 2f - 1f) * 34f;
                float z = 18f + (float)rng.NextDouble() * 38f;
                float h = 2.6f + (float)rng.NextDouble() * 4.2f;
                float w = 2.4f + (float)rng.NextDouble() * 3.0f;
                TrainingVisualUtils.CreatePart("House_" + i, PrimitiveType.Cube, morning.transform,
                    new Vector3(x, -3.5f + h * 0.5f, z), Vector3.zero, new Vector3(w, h, w), cityStone);
                TrainingVisualUtils.CreatePart("Roof_" + i, PrimitiveType.Cube, morning.transform,
                    new Vector3(x, -3.5f + h + 0.3f, z), Vector3.zero, new Vector3(w + 0.3f, 0.55f, w + 0.3f), roofClay);
            }

            TrainingVisualUtils.CreatePart("GrandMosqueBase", PrimitiveType.Cube, morning.transform,
                new Vector3(4f, -0.5f, 36f), Vector3.zero, new Vector3(11f, 6.5f, 11f), cityStone);
            TrainingVisualUtils.CreatePart("GrandDome", PrimitiveType.Sphere, morning.transform,
                new Vector3(4f, 3.2f, 36f), Vector3.zero, new Vector3(9.5f, 6.8f, 9.5f), domeLead);
            TrainingVisualUtils.CreatePart("Minaret_L", PrimitiveType.Cylinder, morning.transform,
                new Vector3(-2.5f, 4.2f, 35f), Vector3.zero, new Vector3(0.75f, 7.5f, 0.75f), cityStone);
            TrainingVisualUtils.CreatePart("Minaret_R", PrimitiveType.Cylinder, morning.transform,
                new Vector3(10.5f, 4.2f, 35f), Vector3.zero, new Vector3(0.75f, 7.5f, 0.75f), cityStone);
        }

        public void AttachFirstPersonSword(Transform cameraTransform)
        {
            if (FirstPersonSwordPivot != null)
            {
                FirstPersonSwordPivot.gameObject.SetActive(true);
                return;
            }

            GameObject pivot = new GameObject("FP_BrotherSword");
            pivot.transform.SetParent(cameraTransform, false);
            pivot.transform.localPosition = new Vector3(0.42f, -0.32f, 0.74f);
            pivot.transform.localRotation = Quaternion.Euler(12f, -16f, 14f);
            FirstPersonSwordPivot = pivot.transform;

            Material bladeMat = TrainingVisualUtils.CreateMaterial(
                new Color(0.88f, 0.92f, 0.98f), 0.85f, 0.90f, new Color(0.24f, 0.32f, 0.48f));
            Material goldMat = TrainingVisualUtils.CreateMaterial(new Color(0.92f, 0.72f, 0.24f), 0.65f, 0.75f);
            Material gripMat = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.14f, 0.09f), 0.2f);

            TrainingVisualUtils.CreatePart("Blade", PrimitiveType.Cube, pivot.transform,
                new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(0.06f, 0.82f, 0.016f), bladeMat);
            TrainingVisualUtils.CreatePart("Guard", PrimitiveType.Cube, pivot.transform,
                new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.24f, 0.032f, 0.042f), goldMat);
            TrainingVisualUtils.CreatePart("Grip", PrimitiveType.Cylinder, pivot.transform,
                new Vector3(0f, -0.10f, 0f), Vector3.zero, new Vector3(0.036f, 0.11f, 0.036f), gripMat);
        }

        public void TriggerSwordSlashVisual()
        {
            _swordSwingTimer = 0.30f;
        }

        public void ResetDoorsAndSword()
        {
            for (int i = 0; i < Doors.Count; i++)
            {
                Doors[i].IsOpen = false;
                Doors[i].OpenBlend = 0f;
                Doors[i].LeftPivot.localRotation = Quaternion.identity;
                Doors[i].RightPivot.localRotation = Quaternion.identity;
            }
            if (PedestalSwordObject != null) PedestalSwordObject.SetActive(true);
            if (FirstPersonSwordPivot != null) FirstPersonSwordPivot.gameObject.SetActive(false);
            if (MonsterTransform != null)
            {
                MonsterTransform.gameObject.SetActive(true);
                MonsterTransform.localScale = Vector3.one;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Kapı açılma animasyonları
            for (int i = 0; i < Doors.Count; i++)
            {
                CorridorDoor d = Doors[i];
                if (d.IsOpen && d.OpenBlend < 1f)
                {
                    d.OpenBlend = Mathf.Min(1f, d.OpenBlend + dt * 4.5f);
                    float a = Mathf.Lerp(0f, 86f, Mathf.SmoothStep(0f, 1f, d.OpenBlend));
                    d.LeftPivot.localRotation = Quaternion.Euler(0f, -a, 0f);
                    d.RightPivot.localRotation = Quaternion.Euler(0f, a, 0f);
                }
            }

            // Sallanan avize engelleri
            for (int i = 0; i < Obstacles.Count; i++)
            {
                CorridorObstacle o = Obstacles[i];
                if (o.Kind == PalaceObstacleKind.SwingingHazard && o.AnimatedTransform != null)
                {
                    float swingAngle = Mathf.Sin(Time.time * 2.1f + o.SwingPhaseOffset) * 32f;
                    float baseYaw = Mathf.Atan2(o.Forward.x, o.Forward.z) * Mathf.Rad2Deg;
                    o.AnimatedTransform.rotation = Quaternion.Euler(0f, baseYaw, swingAngle);
                }
            }

            // Titreyen koridor meşaleleri
            for (int i = 0; i < _flickerTorches.Count; i++)
            {
                if (_flickerTorches[i] != null)
                {
                    _flickerTorches[i].intensity = 5.8f + Mathf.PerlinNoise(Time.time * 6f, i * 1.7f) * 2.4f;
                }
            }

            if (PedestalSwordObject != null && PedestalSwordObject.activeSelf)
            {
                PedestalSwordObject.transform.Rotate(Vector3.up, 36f * dt, Space.World);
            }

            if (MonsterTransform != null && MonsterTransform.gameObject.activeSelf)
            {
                _monsterHoverPhase += dt * 4.5f;
                float armWave = Mathf.Sin(_monsterHoverPhase) * 14f;
                if (MonsterLeftArm != null) MonsterLeftArm.localRotation = Quaternion.Euler(armWave, 0f, 0f);
                if (MonsterRightArm != null) MonsterRightArm.localRotation = Quaternion.Euler(-armWave, 0f, 0f);
            }

            if (FirstPersonSwordPivot != null && FirstPersonSwordPivot.gameObject.activeSelf)
            {
                if (_swordSwingTimer > 0f)
                {
                    _swordSwingTimer = Mathf.Max(0f, _swordSwingTimer - dt);
                    float k = Mathf.Sin((_swordSwingTimer / 0.30f) * Mathf.PI);
                    FirstPersonSwordPivot.localPosition = Vector3.Lerp(new Vector3(0.42f, -0.32f, 0.74f), new Vector3(-0.18f, -0.10f, 0.92f), k);
                    FirstPersonSwordPivot.localRotation = Quaternion.Euler(Mathf.Lerp(12f, 58f, k), Mathf.Lerp(-16f, 44f, k), Mathf.Lerp(14f, -55f, k));
                }
                else
                {
                    FirstPersonSwordPivot.localPosition = new Vector3(0.42f, -0.32f, 0.74f);
                    FirstPersonSwordPivot.localRotation = Quaternion.Euler(12f, -16f, 14f);
                }
            }
        }
    }
}
