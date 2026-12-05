using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.PickpocketAndPlague
{
    public class CrowdPerson
    {
        public Transform Transform;
        public Vector3 HomePos;
        public Vector3 TargetPos;
        public float WalkSpeed;
        public float WaitTimer;
    }

    public class PickpocketPlagueEnvironment : MonoBehaviour
    {
        public static readonly Vector3 MarketCenter = Vector3.zero;
        public static readonly Vector3 MarketPlayerSpawn = new Vector3(0f, 0f, -13.5f);
        public static readonly Vector3 VerdictAnchor = new Vector3(0f, 0f, -2.5f);

        public static readonly Vector3 PlagueCenter = new Vector3(0f, 0f, 120f);
        public static readonly Vector3 PlagueDoctorCamPos = new Vector3(0f, 1.72f, 114.2f);
        public static readonly Vector3 PlagueDoctorLookTarget = new Vector3(0f, 1.48f, 120.5f);
        public static readonly Vector3 PlaguePlayerSpawn = new Vector3(0f, 0f, 108.5f);

        public Transform ThiefTransform { get; private set; }
        public Transform ThiefMarker { get; private set; }
        public List<CrowdPerson> Crowd { get; private set; } = new List<CrowdPerson>();

        public Vector3[] ReliefStationPositions { get; private set; }
        public string[] ReliefStationNames { get; private set; }
        public Transform[] ReliefStationMarkers { get; private set; }

        private Vector3[] _thiefWaypoints;
        private int _thiefWpIndex;
        private bool _thiefRunning;
        private bool _crowdWandering = true;
        private System.Random _rng = new System.Random(303);

        public void BuildIfNeeded()
        {
            if (transform.Find("PickpocketPlague_Root") != null) return;

            GameObject rootGo = new GameObject("PickpocketPlague_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            BuildCrowdedMarket(root);
            BuildPlagueCourtyard(root);
        }

        private void BuildCrowdedMarket(Transform root)
        {
            GameObject market = new GameObject("CrowdedMarket");
            market.transform.SetParent(root, false);

            Material cobbleMat = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.51f, 0.45f), 0.16f);
            Material wallMat = TrainingVisualUtils.CreateMaterial(new Color(0.77f, 0.71f, 0.59f), 0.12f);
            Material woodMat = TrainingVisualUtils.CreateMaterial(new Color(0.38f, 0.24f, 0.13f), 0.18f);
            Material stoneMat = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.62f, 0.60f), 0.22f);
            Material goldMat = TrainingVisualUtils.CreateMaterial(
                new Color(1f, 0.84f, 0.20f), 0.65f, 0.55f, new Color(0.50f, 0.36f, 0.04f));

            // Zemin ve Çevre Duvarları
            TrainingVisualUtils.CreatePart("MarketGround", PrimitiveType.Cube, market.transform,
                new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(44f, 0.5f, 44f), cobbleMat);
            TrainingVisualUtils.CreatePart("Wall_N", PrimitiveType.Cube, market.transform,
                new Vector3(0f, 2.4f, 18.5f), Vector3.zero, new Vector3(39f, 4.8f, 0.8f), wallMat);
            TrainingVisualUtils.CreatePart("Wall_S", PrimitiveType.Cube, market.transform,
                new Vector3(0f, 2.4f, -18.5f), Vector3.zero, new Vector3(39f, 4.8f, 0.8f), wallMat);
            TrainingVisualUtils.CreatePart("Wall_W", PrimitiveType.Cube, market.transform,
                new Vector3(-18.5f, 2.4f, 0f), Vector3.zero, new Vector3(0.8f, 4.8f, 39f), wallMat);
            TrainingVisualUtils.CreatePart("Wall_E", PrimitiveType.Cube, market.transform,
                new Vector3(18.5f, 2.4f, 0f), Vector3.zero, new Vector3(0.8f, 4.8f, 39f), wallMat);

            // Merkez Çeşme (Hüküm meydanı)
            TrainingVisualUtils.CreatePart("CenterFountain", PrimitiveType.Cylinder, market.transform,
                new Vector3(0f, 0.55f, 3.5f), Vector3.zero, new Vector3(3.4f, 0.55f, 3.4f), stoneMat);
            TrainingVisualUtils.CreatePart("FountainPillar", PrimitiveType.Cylinder, market.transform,
                new Vector3(0f, 1.6f, 3.5f), Vector3.zero, new Vector3(0.6f, 1.1f, 0.6f), stoneMat);

            // Çarşı Tezgâhları
            BuildStall(market.transform, "Stall_1", new Vector3(-13f, 0f, -7f), 90f, woodMat, new Color(0.82f, 0.36f, 0.16f));
            BuildStall(market.transform, "Stall_2", new Vector3(13f, 0f, -7f), -90f, woodMat, new Color(0.72f, 0.18f, 0.24f));
            BuildStall(market.transform, "Stall_3", new Vector3(-13f, 0f, 6f), 90f, woodMat, new Color(0.86f, 0.68f, 0.18f));
            BuildStall(market.transform, "Stall_4", new Vector3(13f, 0f, 6f), -90f, woodMat, new Color(0.22f, 0.48f, 0.66f));
            BuildStall(market.transform, "Stall_5", new Vector3(0f, 0f, 14f), 180f, woodMat, new Color(0.22f, 0.54f, 0.30f));

            // 18 Hareketli Kalabalık NPC'si
            Crowd.Clear();
            Color[] citizenPalette =
            {
                new Color(0.52f, 0.38f, 0.26f),
                new Color(0.28f, 0.42f, 0.32f),
                new Color(0.46f, 0.24f, 0.28f),
                new Color(0.32f, 0.36f, 0.48f),
                new Color(0.62f, 0.50f, 0.26f)
            };

            for (int i = 0; i < 18; i++)
            {
                float x = ((float)_rng.NextDouble() * 2f - 1f) * 10.5f;
                float z = ((float)_rng.NextDouble() * 2f - 1f) * 10.5f;
                if (new Vector2(x, z - 3.5f).magnitude < 3.0f) x += 4.2f;
                if (new Vector2(x, z + 13.5f).magnitude < 4.0f) z += 5.0f;

                Transform npc = BuildPerson(
                    market.transform,
                    "CrowdNPC_" + i,
                    new Vector3(x, 0f, z),
                    citizenPalette[i % citizenPalette.Length],
                    new Color(0.86f, 0.82f, 0.74f),
                    hasHood: false);

                Crowd.Add(new CrowdPerson
                {
                    Transform = npc,
                    HomePos = new Vector3(x, 0f, z),
                    TargetPos = new Vector3(x, 0f, z),
                    WalkSpeed = 1.6f + (float)_rng.NextDouble() * 1.4f,
                    WaitTimer = (float)_rng.NextDouble() * 1.5f
                });
            }

            // Kaçan Kapüşonlu Yankesici (Elinde çaldığı altın kese + üstünde takip işareti)
            Transform thief = BuildPerson(
                market.transform,
                "FleeingPickpocket",
                new Vector3(0f, 0f, -2.5f),
                new Color(0.14f, 0.13f, 0.17f),
                new Color(0.58f, 0.14f, 0.14f),
                hasHood: true);
            ThiefTransform = thief;

            // Çalınan Altın Kese
            TrainingVisualUtils.CreatePart("StolenGoldPouch", PrimitiveType.Sphere, thief,
                new Vector3(0.36f, 0.92f, 0.28f), Vector3.zero, new Vector3(0.24f, 0.28f, 0.24f), goldMat);

            GameObject mark = TrainingVisualUtils.CreatePart("ThiefTrackMarker", PrimitiveType.Sphere, thief,
                new Vector3(0f, 2.55f, 0f), Vector3.zero, new Vector3(0.36f, 0.36f, 0.36f), goldMat);
            ThiefMarker = mark.transform;

            _thiefWaypoints = new Vector3[]
            {
                new Vector3(-8.5f, 0f, -2.0f),
                new Vector3(-9.0f, 0f, 9.5f),
                new Vector3(1.5f, 0f, 10.2f),
                new Vector3(9.5f, 0f, 6.5f),
                new Vector3(8.5f, 0f, -6.5f),
                new Vector3(-2.5f, 0f, -8.5f)
            };
        }

        private void BuildPlagueCourtyard(Transform root)
        {
            GameObject plague = new GameObject("PlagueCourtyard");
            plague.transform.SetParent(root, false);
            plague.transform.position = PlagueCenter;

            Material stoneFloor = TrainingVisualUtils.CreateMaterial(new Color(0.38f, 0.40f, 0.36f), 0.18f);
            Material palaceWall = TrainingVisualUtils.CreateMaterial(new Color(0.56f, 0.54f, 0.48f), 0.14f);
            Material woodMat = TrainingVisualUtils.CreateMaterial(new Color(0.32f, 0.21f, 0.12f), 0.18f);
            Material tentCloth = TrainingVisualUtils.CreateMaterial(new Color(0.84f, 0.82f, 0.74f), 0.14f);
            Material herbCrate = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.56f, 0.30f), 0.20f);
            Material breadCrate = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.54f, 0.22f), 0.18f);
            Material markerAmber = TrainingVisualUtils.CreateMaterial(
                new Color(0.98f, 0.76f, 0.20f), 0.5f, 0.2f, new Color(0.45f, 0.32f, 0.04f));

            // Karantina Avlusu Zemini & Duvarları
            TrainingVisualUtils.CreatePart("PlagueGround", PrimitiveType.Cube, plague.transform,
                new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(40f, 0.5f, 40f), stoneFloor);
            TrainingVisualUtils.CreatePart("PWall_N", PrimitiveType.Cube, plague.transform,
                new Vector3(0f, 2.8f, 16.5f), Vector3.zero, new Vector3(35f, 5.6f, 0.8f), palaceWall);
            TrainingVisualUtils.CreatePart("PWall_S", PrimitiveType.Cube, plague.transform,
                new Vector3(0f, 2.8f, -16.5f), Vector3.zero, new Vector3(35f, 5.6f, 0.8f), palaceWall);
            TrainingVisualUtils.CreatePart("PWall_W", PrimitiveType.Cube, plague.transform,
                new Vector3(-16.5f, 2.8f, 0f), Vector3.zero, new Vector3(0.8f, 5.6f, 35f), palaceWall);
            TrainingVisualUtils.CreatePart("PWall_E", PrimitiveType.Cube, plague.transform,
                new Vector3(16.5f, 2.8f, 0f), Vector3.zero, new Vector3(0.8f, 5.6f, 35f), palaceWall);

            // 3 Saray Hekimi (Hekimbaşı, Eczacıbaşı, Karantina Tabibi)
            BuildPerson(plague.transform, "Doctor_Head", new Vector3(0f, 0f, 0.8f), new Color(0.18f, 0.32f, 0.34f), new Color(0.92f, 0.90f, 0.84f), false);
            BuildPerson(plague.transform, "Doctor_Apothecary", new Vector3(-2.2f, 0f, 0.3f), new Color(0.22f, 0.38f, 0.26f), new Color(0.90f, 0.88f, 0.82f), false);
            BuildPerson(plague.transform, "Doctor_Quarantine", new Vector3(2.2f, 0f, 0.3f), new Color(0.26f, 0.24f, 0.34f), new Color(0.90f, 0.88f, 0.82f), false);

            // 3 Yardım ve Dağıtım Noktası (Yiyecek, İlaç, Karantina Ekibi)
            Vector3[] localStations =
            {
                new Vector3(-9.5f, 0f, -2.5f), // Yiyecek & Ekmek Dağıtım Noktası
                new Vector3(9.5f, 0f, -2.5f),  // Şifa & İlaç Çadırı
                new Vector3(0f, 0f, 9.5f)      // Karantina & Hekim Masası
            };

            ReliefStationNames = new string[]
            {
                "Yiyecek & Ekmek Erzak Sandıkları",
                "Şifa & İlaç Dağıtım Çadırı",
                "Karantina & Hekim Emir Masası"
            };
            ReliefStationPositions = new Vector3[3];
            ReliefStationMarkers = new Transform[3];

            for (int i = 0; i < 3; i++)
            {
                Vector3 lp = localStations[i];
                ReliefStationPositions[i] = PlagueCenter + lp;

                GameObject st = new GameObject("ReliefStation_" + i);
                st.transform.SetParent(plague.transform, false);
                st.transform.localPosition = lp;

                TrainingVisualUtils.CreatePart("Table", PrimitiveType.Cube, st.transform,
                    new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(3.4f, 1.1f, 1.5f), woodMat);
                TrainingVisualUtils.CreatePart("Canopy", PrimitiveType.Cube, st.transform,
                    new Vector3(0f, 2.8f, 0f), Vector3.zero, new Vector3(3.8f, 0.14f, 2.2f), tentCloth);
                TrainingVisualUtils.CreatePart("SupplyA", PrimitiveType.Cube, st.transform,
                    new Vector3(-0.7f, 1.32f, 0f), Vector3.zero, new Vector3(0.8f, 0.5f, 0.7f), i == 0 ? breadCrate : herbCrate);
                TrainingVisualUtils.CreatePart("SupplyB", PrimitiveType.Cube, st.transform,
                    new Vector3(0.7f, 1.28f, 0.1f), Vector3.zero, new Vector3(0.75f, 0.45f, 0.65f), i == 1 ? herbCrate : breadCrate);

                GameObject m = TrainingVisualUtils.CreatePart("StationMarker_" + i, PrimitiveType.Sphere, st.transform,
                    new Vector3(0f, 3.55f, 0f), Vector3.zero, new Vector3(0.42f, 0.42f, 0.42f), new Material(markerAmber));
                ReliefStationMarkers[i] = m.transform;
            }
        }

        private void BuildStall(Transform parent, string name, Vector3 localPos, float yaw, Material woodMat, Color canopyColor)
        {
            GameObject stall = new GameObject(name);
            stall.transform.SetParent(parent, false);
            stall.transform.localPosition = localPos;
            stall.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Material canopyMat = TrainingVisualUtils.CreateMaterial(canopyColor, 0.15f);

            TrainingVisualUtils.CreatePart("Counter", PrimitiveType.Cube, stall.transform,
                new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(4.2f, 1.1f, 1.3f), woodMat);
            TrainingVisualUtils.CreatePart("Canopy", PrimitiveType.Cube, stall.transform,
                new Vector3(0f, 3.1f, 0f), new Vector3(-8f, 0f, 0f), new Vector3(4.5f, 0.14f, 2.1f), canopyMat);
            TrainingVisualUtils.CreatePart("PostL", PrimitiveType.Cylinder, stall.transform,
                new Vector3(-1.9f, 1.55f, 0f), Vector3.zero, new Vector3(0.12f, 1.55f, 0.12f), woodMat);
            TrainingVisualUtils.CreatePart("PostR", PrimitiveType.Cylinder, stall.transform,
                new Vector3(1.9f, 1.55f, 0f), Vector3.zero, new Vector3(0.12f, 1.55f, 0.12f), woodMat);
        }

        private Transform BuildPerson(Transform parent, string name, Vector3 localPos, Color robeColor, Color headColor, bool hasHood)
        {
            GameObject p = new GameObject(name);
            p.transform.SetParent(parent, false);
            p.transform.localPosition = localPos;

            Material robeMat = TrainingVisualUtils.CreateMaterial(robeColor, 0.18f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.86f, 0.72f, 0.58f), 0.18f);
            Material capMat = TrainingVisualUtils.CreateMaterial(headColor, 0.22f);

            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Cylinder, p.transform,
                new Vector3(0f, 0.84f, 0f), Vector3.zero, new Vector3(0.60f, 0.84f, 0.52f), robeMat);
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, p.transform,
                new Vector3(0f, 1.82f, 0f), Vector3.zero, new Vector3(0.35f, 0.38f, 0.35f), skinMat);

            if (hasHood)
            {
                TrainingVisualUtils.CreatePart("Hood", PrimitiveType.Sphere, p.transform,
                    new Vector3(0f, 1.90f, 0.04f), Vector3.zero, new Vector3(0.42f, 0.34f, 0.42f), robeMat);
                TrainingVisualUtils.CreatePart("Scarf", PrimitiveType.Cylinder, p.transform,
                    new Vector3(0f, 1.55f, 0f), Vector3.zero, new Vector3(0.45f, 0.10f, 0.44f), capMat);
            }
            else
            {
                TrainingVisualUtils.CreatePart("Turban", PrimitiveType.Sphere, p.transform,
                    new Vector3(0f, 2.00f, 0f), Vector3.zero, new Vector3(0.42f, 0.26f, 0.42f), capMat);
            }

            return p.transform;
        }

        public void ResetMarketChase()
        {
            _thiefRunning = true;
            _crowdWandering = true;
            _thiefWpIndex = 0;

            if (ThiefTransform != null)
            {
                ThiefTransform.position = new Vector3(0f, 0f, -2.5f);
                ThiefTransform.localScale = Vector3.one;
            }
            if (ThiefMarker != null) ThiefMarker.gameObject.SetActive(true);
        }

        public void GatherCrowdForVerdict()
        {
            _thiefRunning = false;
            _crowdWandering = false;

            if (ThiefTransform != null)
            {
                ThiefTransform.position = new Vector3(0f, -0.30f, 0.8f); // Diz çökmüş halde
                ThiefTransform.LookAt(VerdictAnchor);
            }
            if (ThiefMarker != null) ThiefMarker.gameObject.SetActive(false);

            // Kalabalığı hüküm için yarım daire şeklinde topla
            for (int i = 0; i < Crowd.Count; i++)
            {
                float angle = Mathf.Lerp(-1.25f, 1.25f, i / Mathf.Max(1f, Crowd.Count - 1f));
                float radius = (i % 2 == 0) ? 4.8f : 6.4f;
                Vector3 pos = new Vector3(Mathf.Sin(angle) * radius, 0f, 0.8f + Mathf.Cos(angle) * radius);
                Crowd[i].Transform.position = pos;
                Crowd[i].Transform.LookAt(VerdictAnchor);
            }
        }

        public void MarkReliefStationDone(int idx)
        {
            if (ReliefStationMarkers == null || idx < 0 || idx >= ReliefStationMarkers.Length) return;
            Renderer r = ReliefStationMarkers[idx].GetComponent<Renderer>();
            if (r != null)
            {
                Color c = new Color(0.24f, 0.88f, 0.42f);
                if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", c);
                if (r.material.HasProperty("_EmissionColor")) r.material.SetColor("_EmissionColor", c * 0.45f);
            }
        }

        public void ResetReliefMarkers()
        {
            if (ReliefStationMarkers == null) return;
            Color amber = new Color(0.98f, 0.76f, 0.20f);
            for (int i = 0; i < ReliefStationMarkers.Length; i++)
            {
                Renderer r = ReliefStationMarkers[i].GetComponent<Renderer>();
                if (r != null)
                {
                    if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", amber);
                    if (r.material.HasProperty("_EmissionColor")) r.material.SetColor("_EmissionColor", amber * 0.45f);
                }
            }
        }

        public void UpdateMarketActors(float dt, Vector3 playerPos)
        {
            // Yankesici kalabalığın arasından kaçar (oyuncu yaklaştıkça en uzak noktaya kırar, ama yakalanabilir hızda!)
            if (_thiefRunning && ThiefTransform != null && _thiefWaypoints != null)
            {
                Vector3 target = _thiefWaypoints[_thiefWpIndex];
                Vector3 toTarget = target - ThiefTransform.position;
                toTarget.y = 0f;

                if (toTarget.magnitude < 1.3f)
                {
                    _thiefWpIndex = (_thiefWpIndex + 1) % _thiefWaypoints.Length;
                }
                else
                {
                    Vector3 dir = toTarget.normalized;
                    float thiefSpeed = 6.2f; // Oyuncu Shift deparıyla (8.8f) yetişebilir!
                    ThiefTransform.position += dir * (thiefSpeed * dt);
                    ThiefTransform.rotation = Quaternion.Slerp(ThiefTransform.rotation, Quaternion.LookRotation(dir), dt * 9f);
                }
            }

            // Kalabalık dolaşımı
            if (_crowdWandering)
            {
                for (int i = 0; i < Crowd.Count; i++)
                {
                    CrowdPerson c = Crowd[i];
                    if (c.WaitTimer > 0f)
                    {
                        c.WaitTimer -= dt;
                        continue;
                    }

                    Vector3 toT = c.TargetPos - c.Transform.position;
                    toT.y = 0f;
                    if (toT.magnitude < 0.6f)
                    {
                        c.WaitTimer = 0.6f + (float)_rng.NextDouble() * 1.4f;
                        float nx = Mathf.Clamp(c.HomePos.x + ((float)_rng.NextDouble() * 2f - 1f) * 4.5f, -10.5f, 10.5f);
                        float nz = Mathf.Clamp(c.HomePos.z + ((float)_rng.NextDouble() * 2f - 1f) * 4.5f, -10.5f, 10.5f);
                        c.TargetPos = new Vector3(nx, 0f, nz);
                    }
                    else
                    {
                        Vector3 d = toT.normalized;
                        c.Transform.position += d * (c.WalkSpeed * dt);
                        c.Transform.rotation = Quaternion.Slerp(c.Transform.rotation, Quaternion.LookRotation(d), dt * 6f);
                    }
                }
            }

            // Süzülen işaretçiler
            if (ThiefMarker != null && ThiefMarker.gameObject.activeSelf)
            {
                ThiefMarker.localPosition = new Vector3(0f, 2.55f + Mathf.Sin(Time.time * 5f) * 0.16f, 0f);
            }
            if (ReliefStationMarkers != null)
            {
                for (int i = 0; i < ReliefStationMarkers.Length; i++)
                {
                    ReliefStationMarkers[i].localPosition = new Vector3(0f, 3.55f + Mathf.Sin(Time.time * 3f + i) * 0.16f, 0f);
                }
            }
        }
    }
}
