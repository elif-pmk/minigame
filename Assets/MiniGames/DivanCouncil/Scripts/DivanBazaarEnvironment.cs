using Game.Core;
using UnityEngine;

namespace MiniGames.DivanCouncil
{
    public class DivanBazaarEnvironment : MonoBehaviour
    {
        public static readonly Vector3 DivanSeatCameraPos = new Vector3(0f, 1.72f, -2.55f);
        public static readonly Vector3 DivanSeatLookTarget = new Vector3(0f, 1.38f, 1.5f);

        public static readonly Vector3 BazaarCenter = new Vector3(0f, 0f, 120f);
        public static readonly Vector3 BazaarPlayerSpawn = new Vector3(0f, 0f, 107.5f);
        public static readonly Vector3 IncidentAnchor = new Vector3(0f, 0f, 126.5f);

        public Vector3[] ConversationPositions { get; private set; }
        public Transform[] ConversationMarkers { get; private set; }
        public Transform IncidentMarker { get; private set; }
        public Transform ElderlyManTransform { get; private set; }
        public Transform[] PickpocketTransforms { get; private set; }
        public Renderer[] PickpocketCloakRenderers { get; private set; }
        public Transform[] VizierHeads { get; private set; }
        public Transform WaxSealMesh { get; private set; }

        private Vector3[] _pickpocketBasePositions;
        private float _sealStampAnim;
        private float _vizierNodTimer;

        public void BuildIfNeeded()
        {
            if (transform.Find("DivanBazaar_Root") != null) return;

            GameObject rootGo = new GameObject("DivanBazaar_Root");
            rootGo.transform.SetParent(transform, false);
            Transform root = rootGo.transform;

            BuildDivanChamber(root);
            BuildBazaarSquare(root);
        }

        private void BuildDivanChamber(Transform root)
        {
            GameObject divan = new GameObject("DivanChamber");
            divan.transform.SetParent(root, false);

            Material stoneFloor = TrainingVisualUtils.CreateMaterial(new Color(0.56f, 0.52f, 0.45f), 0.24f);
            Material carpetRed = TrainingVisualUtils.CreateMaterial(new Color(0.58f, 0.12f, 0.14f), 0.12f);
            Material goldTrim = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.68f, 0.22f), 0.55f, 0.45f);
            Material wallPlaster = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.70f, 0.58f), 0.14f);
            Material cedarWood = TrainingVisualUtils.CreateMaterial(new Color(0.32f, 0.19f, 0.10f), 0.26f);
            Material parchment = TrainingVisualUtils.CreateMaterial(new Color(0.93f, 0.86f, 0.68f), 0.15f);
            Material waxRed = TrainingVisualUtils.CreateMaterial(new Color(0.74f, 0.10f, 0.10f), 0.45f);
            Material marbleMat = TrainingVisualUtils.CreateMaterial(new Color(0.84f, 0.82f, 0.77f), 0.35f);

            // Zemin ve Saray Halısı
            TrainingVisualUtils.CreatePart("DivanFloor", PrimitiveType.Cube, divan.transform,
                new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(16f, 0.5f, 16f), stoneFloor);
            TrainingVisualUtils.CreatePart("RoyalCarpet", PrimitiveType.Cube, divan.transform,
                new Vector3(0f, 0.02f, 0.5f), Vector3.zero, new Vector3(8.5f, 0.04f, 9.5f), carpetRed);
            TrainingVisualUtils.CreatePart("CarpetBorder", PrimitiveType.Cube, divan.transform,
                new Vector3(0f, 0.015f, 0.5f), Vector3.zero, new Vector3(9.0f, 0.03f, 10.0f), goldTrim);

            // Duvarlar ve Sütunlar
            TrainingVisualUtils.CreatePart("BackWall", PrimitiveType.Cube, divan.transform,
                new Vector3(0f, 3.2f, 6.2f), Vector3.zero, new Vector3(15f, 6.4f, 0.5f), wallPlaster);
            TrainingVisualUtils.CreatePart("LeftWall", PrimitiveType.Cube, divan.transform,
                new Vector3(-7.2f, 3.2f, 0f), Vector3.zero, new Vector3(0.5f, 6.4f, 14f), wallPlaster);
            TrainingVisualUtils.CreatePart("RightWall", PrimitiveType.Cube, divan.transform,
                new Vector3(7.2f, 3.2f, 0f), Vector3.zero, new Vector3(0.5f, 6.4f, 14f), wallPlaster);

            Vector3[] pillarCoords =
            {
                new Vector3(-4.5f, 3.0f, 4.8f),
                new Vector3(4.5f, 3.0f, 4.8f),
                new Vector3(-4.5f, 3.0f, -2.5f),
                new Vector3(4.5f, 3.0f, -2.5f)
            };
            for (int i = 0; i < pillarCoords.Length; i++)
            {
                TrainingVisualUtils.CreatePart("Pillar_" + i, PrimitiveType.Cylinder, divan.transform,
                    pillarCoords[i], Vector3.zero, new Vector3(0.55f, 3.0f, 0.55f), marbleMat);
            }

            // Oymalı Divan Masası (FPS oyuncunun tam önünde)
            TrainingVisualUtils.CreatePart("DivanDeskTop", PrimitiveType.Cube, divan.transform,
                new Vector3(0f, 0.92f, -1.35f), Vector3.zero, new Vector3(2.4f, 0.12f, 1.15f), cedarWood);
            TrainingVisualUtils.CreatePart("DeskLeg_L", PrimitiveType.Cube, divan.transform,
                new Vector3(-1.0f, 0.45f, -1.35f), Vector3.zero, new Vector3(0.18f, 0.9f, 0.9f), cedarWood);
            TrainingVisualUtils.CreatePart("DeskLeg_R", PrimitiveType.Cube, divan.transform,
                new Vector3(1.0f, 0.45f, -1.35f), Vector3.zero, new Vector3(0.18f, 0.9f, 0.9f), cedarWood);

            // Masa üstü Ferman Parşömeni, Mühür ve Hokka
            TrainingVisualUtils.CreatePart("ParchmentSheet", PrimitiveType.Cube, divan.transform,
                new Vector3(0f, 0.99f, -1.38f), new Vector3(0f, 3f, 0f), new Vector3(0.68f, 0.015f, 0.48f), parchment);
            GameObject sealGo = TrainingVisualUtils.CreatePart("WaxSealStamp", PrimitiveType.Cylinder, divan.transform,
                new Vector3(0.52f, 1.04f, -1.30f), Vector3.zero, new Vector3(0.12f, 0.08f, 0.12f), waxRed);
            WaxSealMesh = sealGo.transform;
            TrainingVisualUtils.CreatePart("Inkwell", PrimitiveType.Cylinder, divan.transform,
                new Vector3(-0.56f, 1.04f, -1.28f), Vector3.zero, new Vector3(0.12f, 0.09f, 0.12f), goldTrim);

            // Karşıda Oturan 3 Divan Veziri (Halk/Kadı, Asker/Ağa, Hazine/Defterdar)
            VizierHeads = new Transform[3];
            Color[] robeColors =
            {
                new Color(0.16f, 0.44f, 0.28f), // Kadı (Halk)
                new Color(0.20f, 0.28f, 0.52f), // Yeniçeri Ağası (Asker)
                new Color(0.64f, 0.44f, 0.14f)  // Defterdar (Hazine)
            };
            Vector3[] vizierPos =
            {
                new Vector3(-2.3f, 0f, 2.2f),
                new Vector3(0f, 0f, 2.8f),
                new Vector3(2.3f, 0f, 2.2f)
            };

            for (int i = 0; i < 3; i++)
            {
                VizierHeads[i] = BuildStylizedPerson(
                    divan.transform,
                    "DivanVizier_" + i,
                    vizierPos[i],
                    180f,
                    robeColors[i],
                    new Color(0.95f, 0.92f, 0.85f),
                    hasTurban: true);
            }
        }

        private void BuildBazaarSquare(Transform root)
        {
            GameObject bazaar = new GameObject("BazaarSquare");
            bazaar.transform.SetParent(root, false);
            bazaar.transform.position = BazaarCenter;

            Material cobbleMat = TrainingVisualUtils.CreateMaterial(new Color(0.54f, 0.50f, 0.44f), 0.16f);
            Material wallMat = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.72f, 0.60f), 0.12f);
            Material woodMat = TrainingVisualUtils.CreateMaterial(new Color(0.38f, 0.24f, 0.13f), 0.18f);
            Material fountainStone = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.62f, 0.60f), 0.24f);
            Material waterMat = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.58f, 0.74f), 0.75f);
            Material markerGold = TrainingVisualUtils.CreateMaterial(
                new Color(0.98f, 0.82f, 0.22f), 0.5f, 0.2f, new Color(0.45f, 0.34f, 0.05f));
            Material markerAlert = TrainingVisualUtils.CreateMaterial(
                new Color(0.96f, 0.26f, 0.20f), 0.5f, 0.2f, new Color(0.55f, 0.10f, 0.08f));

            // Arnavut Kaldırımı Çarşı Meydanı
            TrainingVisualUtils.CreatePart("BazaarGround", PrimitiveType.Cube, bazaar.transform,
                new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(44f, 0.5f, 44f), cobbleMat);

            // Çarşı Çevre Duvarları
            TrainingVisualUtils.CreatePart("Wall_North", PrimitiveType.Cube, bazaar.transform,
                new Vector3(0f, 2.4f, 18f), Vector3.zero, new Vector3(38f, 4.8f, 0.8f), wallMat);
            TrainingVisualUtils.CreatePart("Wall_South", PrimitiveType.Cube, bazaar.transform,
                new Vector3(0f, 2.4f, -18f), Vector3.zero, new Vector3(38f, 4.8f, 0.8f), wallMat);
            TrainingVisualUtils.CreatePart("Wall_West", PrimitiveType.Cube, bazaar.transform,
                new Vector3(-18f, 2.4f, 0f), Vector3.zero, new Vector3(0.8f, 4.8f, 38f), wallMat);
            TrainingVisualUtils.CreatePart("Wall_East", PrimitiveType.Cube, bazaar.transform,
                new Vector3(18f, 2.4f, 0f), Vector3.zero, new Vector3(0.8f, 4.8f, 38f), wallMat);

            // Merkez Taş Çeşme
            TrainingVisualUtils.CreatePart("FountainBasin", PrimitiveType.Cylinder, bazaar.transform,
                new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(3.6f, 0.45f, 3.6f), fountainStone);
            TrainingVisualUtils.CreatePart("FountainWater", PrimitiveType.Cylinder, bazaar.transform,
                new Vector3(0f, 0.82f, 0f), Vector3.zero, new Vector3(3.1f, 0.10f, 3.1f), waterMat);
            TrainingVisualUtils.CreatePart("FountainColumn", PrimitiveType.Cylinder, bazaar.transform,
                new Vector3(0f, 1.55f, 0f), Vector3.zero, new Vector3(0.65f, 1.2f, 0.65f), fountainStone);

            // 5 Renkli Osmanlı Çarşı Tezgâhı
            BuildMarketStall(bazaar.transform, "Stall_Bakery", new Vector3(-11.5f, 0f, -4.5f), 90f, woodMat, new Color(0.84f, 0.42f, 0.16f));
            BuildMarketStall(bazaar.transform, "Stall_Fabric", new Vector3(11.5f, 0f, -4.5f), -90f, woodMat, new Color(0.74f, 0.18f, 0.24f));
            BuildMarketStall(bazaar.transform, "Stall_Spices", new Vector3(-11.5f, 0f, 6.5f), 90f, woodMat, new Color(0.86f, 0.68f, 0.18f));
            BuildMarketStall(bazaar.transform, "Stall_Pottery", new Vector3(11.5f, 0f, 6.5f), -90f, woodMat, new Color(0.20f, 0.48f, 0.66f));
            BuildMarketStall(bazaar.transform, "Stall_Tea", new Vector3(0f, 0f, 13.5f), 180f, woodMat, new Color(0.22f, 0.56f, 0.32f));

            // 3 Dinlenebilir Esnaf & Halk Konuşma Grubu
            Vector3[] localConvPos =
            {
                new Vector3(-7.6f, 0f, -4.5f), // Fırıncı & Müşteri
                new Vector3(7.6f, 0f, -4.5f),  // Kumaşçı & Baharatçı
                new Vector3(-3.2f, 0f, 2.2f)   // Emekli Asker & İhtiyar (Çeşme başı)
            };

            ConversationPositions = new Vector3[3];
            ConversationMarkers = new Transform[3];

            Color[] npcColorsA = { new Color(0.68f, 0.52f, 0.34f), new Color(0.56f, 0.22f, 0.32f), new Color(0.28f, 0.34f, 0.44f) };
            Color[] npcColorsB = { new Color(0.32f, 0.46f, 0.30f), new Color(0.72f, 0.54f, 0.18f), new Color(0.46f, 0.42f, 0.36f) };

            for (int i = 0; i < 3; i++)
            {
                Vector3 lp = localConvPos[i];
                ConversationPositions[i] = BazaarCenter + lp;

                BuildStylizedPerson(bazaar.transform, "MerchantA_" + i, lp + new Vector3(-0.65f, 0f, 0f), 85f, npcColorsA[i], new Color(0.90f, 0.86f, 0.78f), true);
                BuildStylizedPerson(bazaar.transform, "MerchantB_" + i, lp + new Vector3(0.65f, 0f, 0.15f), -95f, npcColorsB[i], new Color(0.75f, 0.68f, 0.58f), false);

                GameObject mark = TrainingVisualUtils.CreatePart("ConvMarker_" + i, PrimitiveType.Sphere, bazaar.transform,
                    lp + new Vector3(0f, 2.55f, 0f), Vector3.zero, new Vector3(0.34f, 0.34f, 0.34f), new Material(markerGold));
                ConversationMarkers[i] = mark.transform;
            }

            // 3. Perde: Yaşlı Adam & 3 Kapüşonlu Yankesici (Meydanın kuzey tarafında)
            Vector3 incLocal = IncidentAnchor - BazaarCenter;

            GameObject elderGo = new GameObject("ElderlyManRoot");
            elderGo.transform.SetParent(bazaar.transform, false);
            elderGo.transform.localPosition = incLocal + new Vector3(0f, 0f, 2.4f);
            BuildStylizedPerson(elderGo.transform, "ElderlyBody", Vector3.zero, 180f, new Color(0.45f, 0.42f, 0.38f), new Color(0.92f, 0.92f, 0.92f), true);
            ElderlyManTransform = elderGo.transform;

            GameObject alertMark = TrainingVisualUtils.CreatePart("IncidentAlertMarker", PrimitiveType.Sphere, bazaar.transform,
                incLocal + new Vector3(0f, 2.9f, 2.4f), Vector3.zero, new Vector3(0.48f, 0.48f, 0.48f), markerAlert);
            IncidentMarker = alertMark.transform;
            IncidentMarker.gameObject.SetActive(false);

            // 3 Yankesici (Sol, Ön, Sağ)
            PickpocketTransforms = new Transform[3];
            PickpocketCloakRenderers = new Renderer[3];
            _pickpocketBasePositions = new Vector3[3];

            Vector3[] thiefOffsets =
            {
                new Vector3(-2.6f, 0f, 3.4f), // Sol Yankesici
                new Vector3(0f, 0f, 3.8f),    // Orta (Lider) Yankesici
                new Vector3(2.6f, 0f, 3.4f)   // Sağ Yankesici
            };

            for (int i = 0; i < 3; i++)
            {
                GameObject tRoot = new GameObject("Pickpocket_" + i);
                tRoot.transform.SetParent(bazaar.transform, false);
                tRoot.transform.localPosition = incLocal + thiefOffsets[i];
                _pickpocketBasePositions[i] = tRoot.transform.position;

                Material cloakMat = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.14f, 0.18f), 0.15f);
                Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.82f, 0.68f, 0.54f), 0.2f);
                Material scarfMat = TrainingVisualUtils.CreateMaterial(new Color(0.48f, 0.14f, 0.14f), 0.2f);

                GameObject torso = TrainingVisualUtils.CreatePart("Cloak", PrimitiveType.Cylinder, tRoot.transform,
                    new Vector3(0f, 0.85f, 0f), Vector3.zero, new Vector3(0.62f, 0.85f, 0.52f), cloakMat);
                TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, tRoot.transform,
                    new Vector3(0f, 1.82f, 0f), Vector3.zero, new Vector3(0.36f, 0.38f, 0.36f), skinMat);
                TrainingVisualUtils.CreatePart("Hood", PrimitiveType.Sphere, tRoot.transform,
                    new Vector3(0f, 1.90f, 0.04f), Vector3.zero, new Vector3(0.42f, 0.34f, 0.42f), cloakMat);
                TrainingVisualUtils.CreatePart("Scarf", PrimitiveType.Cylinder, tRoot.transform,
                    new Vector3(0f, 1.54f, 0f), Vector3.zero, new Vector3(0.46f, 0.10f, 0.44f), scarfMat);

                PickpocketTransforms[i] = tRoot.transform;
                PickpocketCloakRenderers[i] = torso.GetComponent<Renderer>();
                // Başlangıçta sadece ortadaki yankesici yaşlı adamın yanında görünür; müdahale edince diğer 2'si çıkar!
                tRoot.SetActive(i == 1);
            }
        }

        private void BuildMarketStall(Transform parent, string name, Vector3 localPos, float yaw, Material woodMat, Color canopyColor)
        {
            GameObject stall = new GameObject(name);
            stall.transform.SetParent(parent, false);
            stall.transform.localPosition = localPos;
            stall.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Material canopyMat = TrainingVisualUtils.CreateMaterial(canopyColor, 0.15f);
            Material crateMat = TrainingVisualUtils.CreateMaterial(new Color(0.56f, 0.42f, 0.24f), 0.16f);

            // Tezgâh Masası
            TrainingVisualUtils.CreatePart("Counter", PrimitiveType.Cube, stall.transform,
                new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(4.2f, 1.1f, 1.35f), woodMat);
            // 4 Direk & Tente
            TrainingVisualUtils.CreatePart("Post_FL", PrimitiveType.Cylinder, stall.transform,
                new Vector3(-1.95f, 1.55f, -0.55f), Vector3.zero, new Vector3(0.12f, 1.55f, 0.12f), woodMat);
            TrainingVisualUtils.CreatePart("Post_FR", PrimitiveType.Cylinder, stall.transform,
                new Vector3(1.95f, 1.55f, -0.55f), Vector3.zero, new Vector3(0.12f, 1.55f, 0.12f), woodMat);
            TrainingVisualUtils.CreatePart("Post_BL", PrimitiveType.Cylinder, stall.transform,
                new Vector3(-1.95f, 1.75f, 0.55f), Vector3.zero, new Vector3(0.12f, 1.75f, 0.12f), woodMat);
            TrainingVisualUtils.CreatePart("Post_BR", PrimitiveType.Cylinder, stall.transform,
                new Vector3(1.95f, 1.75f, 0.55f), Vector3.zero, new Vector3(0.12f, 1.75f, 0.12f), woodMat);
            TrainingVisualUtils.CreatePart("Canopy", PrimitiveType.Cube, stall.transform,
                new Vector3(0f, 3.15f, 0f), new Vector3(-10f, 0f, 0f), new Vector3(4.6f, 0.14f, 2.2f), canopyMat);
            // Sandıklar
            TrainingVisualUtils.CreatePart("Crate_A", PrimitiveType.Cube, stall.transform,
                new Vector3(-1.2f, 1.32f, 0f), new Vector3(0f, 12f, 0f), new Vector3(0.7f, 0.46f, 0.65f), crateMat);
            TrainingVisualUtils.CreatePart("Crate_B", PrimitiveType.Cube, stall.transform,
                new Vector3(0.9f, 1.28f, -0.1f), new Vector3(0f, -8f, 0f), new Vector3(0.85f, 0.38f, 0.6f), crateMat);
        }

        private Transform BuildStylizedPerson(
            Transform parent,
            string name,
            Vector3 localPos,
            float yaw,
            Color robeColor,
            Color headwearColor,
            bool hasTurban)
        {
            GameObject p = new GameObject(name);
            p.transform.SetParent(parent, false);
            p.transform.localPosition = localPos;
            p.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Material robeMat = TrainingVisualUtils.CreateMaterial(robeColor, 0.18f);
            Material skinMat = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.74f, 0.60f), 0.18f);
            Material headMat = TrainingVisualUtils.CreateMaterial(headwearColor, 0.22f);

            TrainingVisualUtils.CreatePart("Robe", PrimitiveType.Cylinder, p.transform,
                new Vector3(0f, 0.82f, 0f), Vector3.zero, new Vector3(0.64f, 0.82f, 0.54f), robeMat);

            GameObject headPivot = new GameObject("HeadPivot");
            headPivot.transform.SetParent(p.transform, false);
            headPivot.transform.localPosition = new Vector3(0f, 1.68f, 0f);

            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, headPivot.transform,
                new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.36f, 0.38f, 0.36f), skinMat);

            if (hasTurban)
            {
                TrainingVisualUtils.CreatePart("Turban", PrimitiveType.Sphere, headPivot.transform,
                    new Vector3(0f, 0.32f, 0f), Vector3.zero, new Vector3(0.48f, 0.30f, 0.48f), headMat);
            }
            else
            {
                TrainingVisualUtils.CreatePart("Cap", PrimitiveType.Cylinder, headPivot.transform,
                    new Vector3(0f, 0.30f, 0f), Vector3.zero, new Vector3(0.34f, 0.14f, 0.34f), headMat);
            }

            return headPivot.transform;
        }

        public void PlaySealStampReaction()
        {
            _sealStampAnim = 0.28f;
            _vizierNodTimer = 0.55f;
        }

        public void MarkConversationListened(int index)
        {
            if (ConversationMarkers == null || index < 0 || index >= ConversationMarkers.Length) return;
            Renderer r = ConversationMarkers[index].GetComponent<Renderer>();
            if (r != null)
            {
                Color doneCol = new Color(0.28f, 0.85f, 0.42f);
                if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", doneCol);
                if (r.material.HasProperty("_EmissionColor")) r.material.SetColor("_EmissionColor", doneCol * 0.4f);
            }
        }

        public void RevealAllPickpockets(bool visible)
        {
            if (PickpocketTransforms == null) return;
            for (int i = 0; i < PickpocketTransforms.Length; i++)
            {
                PickpocketTransforms[i].gameObject.SetActive(visible);
                PickpocketTransforms[i].position = _pickpocketBasePositions[i];
                PickpocketTransforms[i].LookAt(IncidentAnchor);
            }
        }

        public void SetPickpocketLungeProgress(int thiefIndex, float lunge01, bool highlightTelegraph)
        {
            if (PickpocketTransforms == null || thiefIndex < 0 || thiefIndex >= PickpocketTransforms.Length) return;

            Vector3 start = _pickpocketBasePositions[thiefIndex];
            Vector3 target = IncidentAnchor + new Vector3(0f, 0f, 1.05f);
            PickpocketTransforms[thiefIndex].position = Vector3.Lerp(start, target, Mathf.Clamp01(lunge01));
            PickpocketTransforms[thiefIndex].LookAt(new Vector3(IncidentAnchor.x, 0f, IncidentAnchor.z));

            Renderer r = PickpocketCloakRenderers[thiefIndex];
            if (r != null)
            {
                Color c = highlightTelegraph ? new Color(0.85f, 0.22f, 0.16f) : new Color(0.16f, 0.14f, 0.18f);
                if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", c);
            }
        }

        public void ResetAllPickpocketPoses()
        {
            if (PickpocketTransforms == null) return;
            for (int i = 0; i < PickpocketTransforms.Length; i++)
            {
                SetPickpocketLungeProgress(i, 0f, false);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // Mühür basma animasyonu
            if (WaxSealMesh != null)
            {
                if (_sealStampAnim > 0f)
                {
                    _sealStampAnim = Mathf.Max(0f, _sealStampAnim - dt);
                    float k = Mathf.Sin((_sealStampAnim / 0.28f) * Mathf.PI);
                    WaxSealMesh.localPosition = Vector3.Lerp(new Vector3(0.52f, 1.04f, -1.30f), new Vector3(0.14f, 1.02f, -1.36f), k);
                }
                else
                {
                    WaxSealMesh.localPosition = new Vector3(0.52f, 1.04f, -1.30f);
                }
            }

            // Vezir baş sallama tepkisi
            if (_vizierNodTimer > 0f && VizierHeads != null)
            {
                _vizierNodTimer = Mathf.Max(0f, _vizierNodTimer - dt);
                float nod = Mathf.Sin((_vizierNodTimer / 0.55f) * Mathf.PI * 2f) * 14f;
                for (int i = 0; i < VizierHeads.Length; i++)
                {
                    if (VizierHeads[i] != null) VizierHeads[i].localRotation = Quaternion.Euler(nod, 0f, 0f);
                }
            }

            // Çarşı konuşma ve olay işaretçilerinin yumuşak süzülmesi
            if (ConversationMarkers != null)
            {
                for (int i = 0; i < ConversationMarkers.Length; i++)
                {
                    if (ConversationMarkers[i] == null) continue;
                    Vector3 p = ConversationMarkers[i].localPosition;
                    p.y = 2.55f + Mathf.Sin(Time.time * 3f + i) * 0.14f;
                    ConversationMarkers[i].localPosition = p;
                }
            }
            if (IncidentMarker != null && IncidentMarker.gameObject.activeSelf)
            {
                Vector3 p = IncidentMarker.localPosition;
                p.y = 2.9f + Mathf.Sin(Time.time * 5.5f) * 0.18f;
                IncidentMarker.localPosition = p;
            }
        }
    }
}
