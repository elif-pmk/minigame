using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.WarCouncil
{
    public enum WarInteractKind
    {
        Region,
        Piece,
        Note,
        Seal,
        Cup,
        Flap,
        Enter,  // otağın kapısı, dışarıdan (ordugâh girişi)
        Talk,   // ordugâhta konuşulabilen kişi (Id: konuşma anahtarı)
        Horse   // şafakta beyin atı Kır
    }

    /// <summary>Bakılıp E ile kullanılan her şeyin üstündeki işaret (collider'ı tetikleyici; oyuncu çarpışmasına girmez).</summary>
    public class WarInteractable : MonoBehaviour
    {
        public WarInteractKind Kind;
        public string Id;
        public int Index;
    }

    /// <summary>Harita üstündeki bölge: merkez (masa yüzeyinde), yarı boyut, vurgulama çerçevesi.</summary>
    public class MapRegion
    {
        public string Id;
        public Vector3 Center;
        public Vector2 Half;
        public GameObject Frame;
        public readonly List<int> Notes = new List<int>();
    }

    /// <summary>Tahta birlik taşı ya da sancak işareti.</summary>
    public class WarPiece
    {
        public string Key;
        public string Name;
        public bool IsMarker;
        public Transform T;
        public Collider Col;
        public string Region = WarRegions.Yedek;
        public int HomeSlot;
    }

    /// <summary>
    /// Otağ (savaş çadırı), alçak savaş masası, boyalı vadi haritası, tahta taşlar, mühür, su kâsesi, kandiller ve dışarıdaki
    /// ordugâh. Hepsi prosedürel (URP Lit, TrainingVisualUtils). Çadır sekizgen; kapı kuzeyde, vadiye bakar: harita da
    /// dünyayla aynı yöne dönüktür (düşman kuzeyde, ırmağın ötesinde). Işık: gece, kandil ışığı; sonda şafak.
    /// </summary>
    public partial class WarCouncilEnvironment : MonoBehaviour
    {
        public const float TentRadius = 5.4f;
        public const float WallHeight = 2.5f;
        public const float ApexHeight = 5.3f;
        public const float DoorWidth = 1.5f;
        public const float DoorHeight = 2.15f;

        public const float TableTop = 0.78f;
        public const float TableCenterZ = -1.3f;
        public const float TableHalfX = 1.3f;
        public const float TableHalfZ = 1.05f;
        public const float MapCenterZ = -1.1f;
        public const float MapHalfX = 1.2f;
        public const float MapHalfZ = 0.75f;
        private const float MapY = TableTop + 0.012f;

        private static readonly Color FlameColor = new Color(1f, 0.64f, 0.32f, 1f);

        public readonly Dictionary<string, MapRegion> Regions = new Dictionary<string, MapRegion>();
        public readonly List<WarPiece> Pieces = new List<WarPiece>();
        private readonly List<Transform> _notes = new List<Transform>();
        private readonly List<Renderer> _noteRenderers = new List<Renderer>();

        public Vector3 Spawn => new Vector3(0f, 0f, -3.35f);
        public float SpawnYaw => 0f;
        public Vector3 DoorInside => new Vector3(0f, 0f, DoorZ - 0.7f);
        public Vector3 DoorOutside => new Vector3(0f, 0f, DoorZ + 1.4f);
        public float DoorZ => TentRadius * Mathf.Cos(22.5f * Mathf.Deg2Rad);
        public Vector3 AlpPos => new Vector3(-1.75f, 0f, -1.35f);
        public Vector3 TurgutPos => new Vector3(1.75f, 0f, -1.05f);
        public Vector3 LalaPos => new Vector3(-1.05f, 0f, -3.15f);
        public Vector3 ScoutIdle => new Vector3(1.35f, 0f, 1.7f);
        public Vector3 ScoutDeliver => new Vector3(1.6f, 0f, -0.25f);
        public Vector3 ServantPour => new Vector3(-1.45f, 0f, -2.75f);
        public Vector3 MapCenter => new Vector3(0f, MapY, MapCenterZ);

        public Transform Seal { get; private set; }
        public Transform Cup { get; private set; }
        public Transform Flap { get; private set; }
        public Vector3 CupHome { get; private set; }
        public Collider CupCollider { get; private set; }

        private GameObject _cupWater;
        private Transform _flapL, _flapR;
        private Light _sun;
        private Volume _postFx;
        private Camera _cam;
        private readonly List<Light> _lamps = new List<Light>();
        private readonly List<float> _lampBase = new List<float>();
        private readonly List<Light> _fires = new List<Light>();
        private float _lampScale = 1f;
        private float _flapOpen, _flapOpenTarget;
        private Material _frameMat, _frameBadMat, _noteMat, _noteReadMat;

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        public void Build(Camera cam)
        {
            _cam = cam;
            FeltWorld.BeginScene();
            _frameMat = TrainingVisualUtils.CreateMaterial(new Color(0.95f, 0.78f, 0.32f), 0.5f, 0f, new Color(0.9f, 0.62f, 0.18f));
            _frameBadMat = TrainingVisualUtils.CreateMaterial(new Color(0.35f, 0.32f, 0.30f), 0.2f);
            _noteMat = TrainingVisualUtils.CreateMaterial(new Color(0.98f, 0.96f, 0.88f), 0.1f, 0f, new Color(0.22f, 0.19f, 0.12f));
            _noteReadMat = TrainingVisualUtils.CreateMaterial(new Color(0.70f, 0.64f, 0.50f), 0.1f);

            BuildLighting();
            BuildGround();
            BuildTent();
            BuildInterior();
            BuildTable();
            BuildMap();
            BuildPieces();
            BuildCamp();
            BuildCampPrologue();
            FeltFinish();
        }

        private Transform Group(string name)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        private static Material M(float r, float g, float b, float smooth = 0.2f, float metal = 0f)
        {
            return TrainingVisualUtils.CreateMaterial(new Color(r, g, b), smooth, metal);
        }

        private static GameObject Part(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
        {
            return TrainingVisualUtils.CreatePart(name, type, parent, pos, euler, scale, mat);
        }

        private void BuildLighting()
        {
            StoryTimeOfDay.Preset night = StoryTimeOfDay.Get(StoryTimeOfDay.Stage.Night);
            StoryTimeOfDay.ApplyInterior(night, 0.45f);
            RenderSettings.reflectionIntensity = 0.25f;
            StoryTimeOfDay.ApplyBackground(_cam, night);
            _postFx = StoryTimeOfDay.ApplyPostFx(_cam, night);

            GameObject sunGo = new GameObject("Sun_Dawn");
            sunGo.transform.SetParent(transform, false);
            _sun = sunGo.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.enabled = false; // içeride gece: yalnızca kandiller

            // Direğe asılı büyük fener (gölgeli), masadaki mum, kapı yanındaki ayaklı fener, mangal
            AddLamp("Lantern_Pole", new Vector3(0f, 2.05f, -0.55f), 2.4f, 7.0f, true);
            AddLamp("Candle_Table", new Vector3(-0.78f, TableTop + 0.2f, -2.15f), 0.6f, 2.4f, false);
            AddLamp("Lantern_Door", new Vector3(-1.1f, 1.45f, DoorZ - 0.6f), 1.0f, 4.0f, false);
            Light brazier = AddLamp("Brazier", new Vector3(3.3f, 0.6f, 1.3f), 0.9f, 3.4f, false);
            brazier.color = new Color(1f, 0.42f, 0.18f, 1f);
        }

        private Light AddLamp(string name, Vector3 pos, float intensity, float range, bool shadows)
        {
            GameObject go = new GameObject("Light_" + name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = FlameColor;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            _lamps.Add(l);
            _lampBase.Add(intensity);
            return l;
        }

        private void BuildGround()
        {
            Transform g = Group("Ground");
            Part("Earth", PrimitiveType.Cube, g, new Vector3(0f, -0.05f, 0f), Vector3.zero, new Vector3(200f, 0.1f, 200f), M(0.26f, 0.29f, 0.17f, 0.05f));
        }

        // ------------------------------------------------------------------
        // Çadır (sekizgen otağ)
        // ------------------------------------------------------------------

        private static Vector3 Oct(float r, int k, float y)
        {
            float a = (22.5f + 45f * k) * Mathf.Deg2Rad;
            return new Vector3(r * Mathf.Sin(a), y, r * Mathf.Cos(a));
        }

        private void BuildTent()
        {
            Transform t = Group("Otag");
            BuildTentShell(t, Vector3.zero, TentRadius, WallHeight, ApexHeight, true,
                M(0.80f, 0.72f, 0.56f, 0.08f), M(0.55f, 0.12f, 0.10f, 0.1f), M(0.80f, 0.72f, 0.56f, 0.08f), M(0.52f, 0.11f, 0.09f, 0.1f));

            // Orta direk ve tepedeki tepelik
            Material wood = M(0.32f, 0.20f, 0.11f, 0.25f);
            GameObject pole = Part("CenterPole", PrimitiveType.Cylinder, t, new Vector3(0f, ApexHeight * 0.5f, 0f), Vector3.zero,
                new Vector3(0.16f, ApexHeight * 0.5f, 0.16f), wood);
            pole.AddComponent<CapsuleCollider>();
            Part("PoleFinial", PrimitiveType.Sphere, t, new Vector3(0f, ApexHeight + 0.15f, 0f), Vector3.zero, Vector3.one * 0.3f,
                M(0.78f, 0.60f, 0.24f, 0.6f, 0.7f));

            // Duvar çarpışması: 7 kesit + kapı kesitinin iki yanı + kapı boşluğunu kapatan görünmez engel
            for (int k = 0; k < 8; k++)
            {
                Vector3 a = Oct(TentRadius, k, 0f);
                Vector3 b = Oct(TentRadius, k + 1, 0f);
                Vector3 dir = (b - a);
                float len = dir.magnitude;
                Quaternion rot = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir.normalized));
                if (k == 7)
                {
                    // Kapı kesiti: iki yan parça; boşluğu açılıp kapanan DoorBlocker tutar (ordugâhtan yürüyerek girilir)
                    float side = (len - DoorWidth) * 0.5f;
                    for (int s = 0; s < 2; s++)
                    {
                        Vector3 centerSide = s == 0 ? a + dir.normalized * (side * 0.5f) : b - dir.normalized * (side * 0.5f);
                        GameObject cs = new GameObject("WallCollider_7_" + s);
                        cs.transform.SetParent(t, false);
                        cs.transform.position = centerSide + Vector3.up * (WallHeight * 0.5f);
                        cs.transform.rotation = rot;
                        cs.AddComponent<BoxCollider>().size = new Vector3(side, WallHeight, 0.2f);
                    }
                    continue;
                }
                GameObject c = new GameObject("WallCollider_" + k);
                c.transform.SetParent(t, false);
                c.transform.position = (a + b) * 0.5f + Vector3.up * (WallHeight * 0.5f);
                c.transform.rotation = rot;
                BoxCollider bc = c.AddComponent<BoxCollider>();
                bc.size = new Vector3(len, WallHeight, 0.2f);
            }
            GameObject blocker = new GameObject("DoorBlocker");
            blocker.transform.SetParent(t, false);
            blocker.transform.position = new Vector3(0f, WallHeight * 0.5f, DoorZ);
            _doorBlocker = blocker.AddComponent<BoxCollider>();
            _doorBlocker.size = new Vector3(DoorWidth + 0.1f, WallHeight, 0.2f);

            // Kapı perdesi (iki kanat, kapalı)
            Transform flap = new GameObject("DoorFlap").transform;
            flap.SetParent(t, false);
            flap.position = new Vector3(0f, 0f, DoorZ - 0.06f);
            Flap = flap;
            Material flapMat = M(0.50f, 0.12f, 0.10f, 0.1f);
            Material trim = M(0.80f, 0.62f, 0.26f, 0.4f, 0.3f);
            for (int s = -1; s <= 1; s += 2)
            {
                Transform pivot = new GameObject(s < 0 ? "Flap_L" : "Flap_R").transform;
                pivot.SetParent(flap, false);
                pivot.localPosition = new Vector3(s * DoorWidth * 0.5f, 0f, 0f);
                Part("Cloth", PrimitiveType.Cube, pivot, new Vector3(-s * DoorWidth * 0.25f, DoorHeight * 0.5f, 0f), Vector3.zero,
                    new Vector3(DoorWidth * 0.5f, DoorHeight, 0.03f), flapMat);
                Part("Trim", PrimitiveType.Cube, pivot, new Vector3(-s * DoorWidth * 0.48f, DoorHeight * 0.5f, -0.02f), Vector3.zero,
                    new Vector3(0.04f, DoorHeight, 0.01f), trim);
                if (s < 0) _flapL = pivot; else _flapR = pivot;
            }
            GameObject flapTrigger = new GameObject("FlapInteract");
            flapTrigger.transform.SetParent(flap, false);
            flapTrigger.transform.localPosition = new Vector3(0f, 1.1f, -0.1f);
            BoxCollider ft = flapTrigger.AddComponent<BoxCollider>();
            ft.isTrigger = true;
            ft.size = new Vector3(DoorWidth, 2.1f, 0.3f);
            WarInteractable fi = flapTrigger.AddComponent<WarInteractable>();
            fi.Kind = WarInteractKind.Flap;
            fi.Id = "flap";
            flapTrigger.SetActive(false);
        }

        public void SetFlapInteractable(bool on)
        {
            Transform tr = Flap != null ? Flap.Find("FlapInteract") : null;
            if (tr != null) tr.gameObject.SetActive(on);
        }

        public void OpenFlap()
        {
            _flapOpenTarget = 1f;
        }

        /// <summary>Sekizgen çadır kabuğu: duvar (kapı boşluklu), üstte renkli kuşak, çizgili sivri dam. İki yüzlü mesh.</summary>
        private static void BuildTentShell(Transform parent, Vector3 center, float r, float wallH, float apexH, bool door,
            Material wallMat, Material bandMat, Material roofA, Material roofB)
        {
            const float band = 0.38f;
            List<Vector3> wall = new List<Vector3>();
            List<Vector3> bandTris = new List<Vector3>();
            List<Vector3> roof0 = new List<Vector3>();
            List<Vector3> roof1 = new List<Vector3>();
            float wallTop = wallH - band;
            for (int k = 0; k < 8; k++)
            {
                Vector3 a = Oct(r, k, 0f);
                Vector3 b = Oct(r, k + 1, 0f);
                if (door && k == 7)
                {
                    Vector3 mid = (a + b) * 0.5f;
                    Vector3 dir = (b - a).normalized;
                    Vector3 d1 = mid - dir * (DoorWidth * 0.5f);
                    Vector3 d2 = mid + dir * (DoorWidth * 0.5f);
                    Quad(wall, a, d1, 0f, wallTop);
                    Quad(wall, d2, b, 0f, wallTop);
                    Quad(wall, d1, d2, DoorHeight, wallTop);
                }
                else
                {
                    Quad(wall, a, b, 0f, wallTop);
                }
                Quad(bandTris, a, b, wallTop, wallH);
                List<Vector3> roof = (k % 2 == 0) ? roof0 : roof1;
                roof.Add(new Vector3(a.x, wallH, a.z));
                roof.Add(new Vector3(b.x, wallH, b.z));
                roof.Add(new Vector3(0f, apexH, 0f));
            }
            MeshPart("TentWall", parent, center, wall, wallMat);
            MeshPart("TentBand", parent, center, bandTris, bandMat);
            MeshPart("TentRoofA", parent, center, roof0, roofA);
            MeshPart("TentRoofB", parent, center, roof1, roofB);
        }

        private static void Quad(List<Vector3> tris, Vector3 a, Vector3 b, float y0, float y1)
        {
            Vector3 a0 = new Vector3(a.x, y0, a.z), b0 = new Vector3(b.x, y0, b.z);
            Vector3 a1 = new Vector3(a.x, y1, a.z), b1 = new Vector3(b.x, y1, b.z);
            tris.Add(a0); tris.Add(b0); tris.Add(b1);
            tris.Add(a0); tris.Add(b1); tris.Add(a1);
        }

        private static void MeshPart(string name, Transform parent, Vector3 pos, List<Vector3> tris, Material mat)
        {
            List<Vector3> v = new List<Vector3>(tris.Count * 2);
            List<int> idx = new List<int>(tris.Count * 2);
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                int n = v.Count;
                v.Add(tris[i]); v.Add(tris[i + 1]); v.Add(tris[i + 2]);
                idx.Add(n); idx.Add(n + 1); idx.Add(n + 2);
                n = v.Count;
                v.Add(tris[i]); v.Add(tris[i + 2]); v.Add(tris[i + 1]);
                idx.Add(n); idx.Add(n + 1); idx.Add(n + 2);
            }
            Mesh mesh = new Mesh { name = name };
            mesh.SetVertices(v);
            mesh.SetTriangles(idx, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // ------------------------------------------------------------------
        // İç mekân
        // ------------------------------------------------------------------

        private void BuildInterior()
        {
            Transform t = Group("Interior");
            Material wood = M(0.32f, 0.20f, 0.11f, 0.25f);
            Material brass = M(0.78f, 0.58f, 0.24f, 0.65f, 0.75f);

            // Halılar
            Part("Rug_Main", PrimitiveType.Cube, t, new Vector3(0f, 0.01f, 0f), Vector3.zero, new Vector3(8.6f, 0.02f, 8.6f), M(0.42f, 0.12f, 0.10f, 0.05f));
            Part("Rug_Inner", PrimitiveType.Cube, t, new Vector3(0f, 0.022f, -1.3f), Vector3.zero, new Vector3(4.2f, 0.01f, 3.6f), M(0.16f, 0.20f, 0.34f, 0.05f));
            Part("Rug_Border", PrimitiveType.Cube, t, new Vector3(0f, 0.018f, -1.3f), Vector3.zero, new Vector3(4.5f, 0.01f, 3.9f), M(0.74f, 0.58f, 0.28f, 0.05f));

            // Kuzeydoğu / kuzeybatı duvar dibinde minderler (sedir)
            Material cushion = M(0.58f, 0.16f, 0.12f, 0.1f);
            Material cushion2 = M(0.20f, 0.34f, 0.26f, 0.1f);
            for (int k = 0; k < 8; k++)
            {
                if (k == 7 || k == 3) continue; // kapı ve masanın arkası (güney) boş
                Vector3 a = Oct(TentRadius - 0.5f, k, 0f);
                Vector3 b = Oct(TentRadius - 0.5f, k + 1, 0f);
                Vector3 mid = (a + b) * 0.5f;
                Quaternion rot = Quaternion.LookRotation(Vector3.Cross(Vector3.up, (b - a).normalized));
                GameObject c = Part("Minder_" + k, PrimitiveType.Cube, t, mid + Vector3.up * 0.13f, rot.eulerAngles,
                    new Vector3((b - a).magnitude * 0.85f, 0.24f, 0.75f), k % 2 == 0 ? cushion : cushion2);
                c.AddComponent<BoxCollider>();
                Part("Yastik_" + k, PrimitiveType.Cube, t, mid - mid.normalized * -0.32f + Vector3.up * 0.45f, rot.eulerAngles,
                    new Vector3((b - a).magnitude * 0.8f, 0.4f, 0.16f), k % 2 == 0 ? cushion2 : cushion);
            }

            // Sandıklar
            for (int i = 0; i < 2; i++)
            {
                Vector3 p = new Vector3(i == 0 ? -3.4f : 3.6f, 0.25f, i == 0 ? -2.9f : -2.6f);
                GameObject chest = Part("Sandik_" + i, PrimitiveType.Cube, t, p, new Vector3(0f, i == 0 ? 40f : -35f, 0f), new Vector3(0.9f, 0.5f, 0.55f), wood);
                chest.AddComponent<BoxCollider>();
                Part("SandikBand", PrimitiveType.Cube, t, p + Vector3.up * 0.1f, new Vector3(0f, i == 0 ? 40f : -35f, 0f), new Vector3(0.92f, 0.06f, 0.57f), brass);
            }

            // Mızrak sehpası (batı duvarı)
            Transform rack = new GameObject("MizrakSehpasi").transform;
            rack.SetParent(t, false);
            rack.position = new Vector3(-4.1f, 0f, 0.6f);
            rack.rotation = Quaternion.Euler(0f, 90f, 0f);
            Part("RackBar", PrimitiveType.Cube, rack, new Vector3(0f, 1.2f, 0f), Vector3.zero, new Vector3(1.4f, 0.06f, 0.08f), wood);
            Material steel = M(0.66f, 0.67f, 0.70f, 0.7f, 0.8f);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.55f + i * 0.36f;
                Part("Spear", PrimitiveType.Cylinder, rack, new Vector3(x, 1.2f, 0.05f), new Vector3(-6f, 0f, 0f), new Vector3(0.035f, 1.2f, 0.035f), wood);
                Part("SpearTip", PrimitiveType.Cube, rack, new Vector3(x, 2.42f, 0.18f), new Vector3(-6f, 0f, 45f), new Vector3(0.05f, 0.05f, 0.02f), steel);
            }
            GameObject rackCol = new GameObject("RackCollider");
            rackCol.transform.SetParent(rack, false);
            rackCol.transform.localPosition = new Vector3(0f, 1f, 0f);
            rackCol.AddComponent<BoxCollider>().size = new Vector3(1.5f, 2f, 0.5f);

            // Sancak (direğin yanında)
            Transform banner = new GameObject("Sancak").transform;
            banner.SetParent(t, false);
            banner.position = new Vector3(-0.9f, 0f, 1.2f);
            GameObject bp = Part("BannerPole", PrimitiveType.Cylinder, banner, new Vector3(0f, 1.45f, 0f), Vector3.zero, new Vector3(0.05f, 1.45f, 0.05f), wood);
            bp.AddComponent<CapsuleCollider>();
            Part("BannerTop", PrimitiveType.Sphere, banner, new Vector3(0f, 2.95f, 0f), Vector3.zero, Vector3.one * 0.1f, brass);
            Part("BannerCloth", PrimitiveType.Cube, banner, new Vector3(0.36f, 2.35f, 0f), new Vector3(0f, 0f, -4f), new Vector3(0.68f, 0.9f, 0.02f), M(0.55f, 0.10f, 0.09f, 0.15f));
            Part("BannerBorder", PrimitiveType.Cube, banner, new Vector3(0.36f, 2.35f, -0.012f), new Vector3(0f, 0f, -4f), new Vector3(0.6f, 0.82f, 0.005f), M(0.80f, 0.62f, 0.26f, 0.3f));
            Part("BannerInner", PrimitiveType.Cube, banner, new Vector3(0.36f, 2.35f, -0.016f), new Vector3(0f, 0f, -4f), new Vector3(0.54f, 0.76f, 0.005f), M(0.55f, 0.10f, 0.09f, 0.15f));

            // Mangal (doğu)
            Transform br = new GameObject("Mangal").transform;
            br.SetParent(t, false);
            br.position = new Vector3(3.3f, 0f, 1.3f);
            Part("MangalBowl", PrimitiveType.Cylinder, br, new Vector3(0f, 0.42f, 0f), Vector3.zero, new Vector3(0.6f, 0.1f, 0.6f), M(0.55f, 0.32f, 0.16f, 0.6f, 0.6f));
            Part("MangalLeg", PrimitiveType.Cylinder, br, new Vector3(0f, 0.2f, 0f), Vector3.zero, new Vector3(0.12f, 0.2f, 0.12f), M(0.40f, 0.24f, 0.12f, 0.5f, 0.6f));
            Part("Embers", PrimitiveType.Sphere, br, new Vector3(0f, 0.5f, 0f), Vector3.zero, new Vector3(0.48f, 0.08f, 0.48f),
                TrainingVisualUtils.CreateMaterial(new Color(0.5f, 0.12f, 0.04f), 0.2f, 0f, new Color(1.6f, 0.45f, 0.1f)));
            GameObject brCol = new GameObject("MangalCollider");
            brCol.transform.SetParent(br, false);
            brCol.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            brCol.AddComponent<CapsuleCollider>().radius = 0.35f;

            // Direğe asılı fener
            Material glow = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.75f, 0.4f), 0.5f, 0f, new Color(1.8f, 1.05f, 0.45f));
            Part("LanternChain", PrimitiveType.Cylinder, t, new Vector3(0f, 2.55f, -0.3f), new Vector3(-30f, 0f, 0f), new Vector3(0.015f, 0.35f, 0.015f), brass);
            Part("LanternBody", PrimitiveType.Cylinder, t, new Vector3(0f, 2.08f, -0.55f), Vector3.zero, new Vector3(0.18f, 0.14f, 0.18f), glow);
            Part("LanternCap", PrimitiveType.Sphere, t, new Vector3(0f, 2.24f, -0.55f), Vector3.zero, new Vector3(0.22f, 0.1f, 0.22f), brass);
            Part("LanternBase", PrimitiveType.Cylinder, t, new Vector3(0f, 1.93f, -0.55f), Vector3.zero, new Vector3(0.2f, 0.02f, 0.2f), brass);

            // Kapı yanındaki ayaklı fener
            Part("StandPole", PrimitiveType.Cylinder, t, new Vector3(-1.1f, 0.65f, DoorZ - 0.6f), Vector3.zero, new Vector3(0.05f, 0.65f, 0.05f), wood);
            Part("StandLantern", PrimitiveType.Cylinder, t, new Vector3(-1.1f, 1.42f, DoorZ - 0.6f), Vector3.zero, new Vector3(0.14f, 0.11f, 0.14f), glow);
        }

        // ------------------------------------------------------------------
        // Masa
        // ------------------------------------------------------------------

        private void BuildTable()
        {
            Transform t = Group("Table");
            Material wood = M(0.36f, 0.22f, 0.12f, 0.3f);
            Material woodDark = M(0.24f, 0.15f, 0.08f, 0.3f);
            GameObject top = Part("TableTop", PrimitiveType.Cube, t, new Vector3(0f, TableTop - 0.03f, TableCenterZ), Vector3.zero,
                new Vector3(TableHalfX * 2f, 0.06f, TableHalfZ * 2f), wood);
            Part("TableApron", PrimitiveType.Cube, t, new Vector3(0f, TableTop - 0.1f, TableCenterZ), Vector3.zero,
                new Vector3(TableHalfX * 2f - 0.1f, 0.1f, TableHalfZ * 2f - 0.1f), woodDark);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Part("Leg", PrimitiveType.Cube, t, new Vector3(sx * (TableHalfX - 0.12f), (TableTop - 0.06f) * 0.5f, TableCenterZ + sz * (TableHalfZ - 0.12f)),
                        Vector3.zero, new Vector3(0.12f, TableTop - 0.06f, 0.12f), woodDark);
                }
            }
            // Oyuncu çarpışması için tek kutu
            GameObject col = new GameObject("TableCollider");
            col.transform.SetParent(t, false);
            col.transform.position = new Vector3(0f, TableTop * 0.5f, TableCenterZ);
            col.AddComponent<BoxCollider>().size = new Vector3(TableHalfX * 2f, TableTop, TableHalfZ * 2f);

            // Güney şeridi: yedek tablası, mühür + ferman, su kâsesi, mum
            float stripZ = TableCenterZ - TableHalfZ + 0.25f;
            Material tray = M(0.46f, 0.30f, 0.16f, 0.3f);
            Part("YedekTray", PrimitiveType.Cube, t, new Vector3(0.52f, TableTop + 0.01f, stripZ), Vector3.zero, new Vector3(0.92f, 0.02f, 0.3f), tray);
            Part("YedekRim", PrimitiveType.Cube, t, new Vector3(0.52f, TableTop + 0.02f, stripZ - 0.14f), Vector3.zero, new Vector3(0.92f, 0.03f, 0.02f), woodDark);
            Part("YedekRim2", PrimitiveType.Cube, t, new Vector3(0.52f, TableTop + 0.02f, stripZ + 0.14f), Vector3.zero, new Vector3(0.92f, 0.03f, 0.02f), woodDark);
            AddRegion(WarRegions.Yedek, new Vector3(0.52f, TableTop + 0.02f, stripZ), new Vector2(0.46f, 0.15f));

            // Ferman kâğıdı ve mühür
            Part("Ferman", PrimitiveType.Cube, t, new Vector3(-0.42f, TableTop + 0.003f, stripZ), new Vector3(0f, 6f, 0f), new Vector3(0.32f, 0.004f, 0.22f), M(0.93f, 0.89f, 0.76f, 0.1f));
            Seal = new GameObject("Muhur").transform;
            Seal.SetParent(t, false);
            Seal.position = new Vector3(-0.36f, TableTop + 0.005f, stripZ - 0.02f);
            Material gold = M(0.80f, 0.62f, 0.26f, 0.7f, 0.85f);
            Part("SealBase", PrimitiveType.Cylinder, Seal, new Vector3(0f, 0.012f, 0f), Vector3.zero, new Vector3(0.06f, 0.012f, 0.06f), gold);
            Part("SealNeck", PrimitiveType.Cylinder, Seal, new Vector3(0f, 0.05f, 0f), Vector3.zero, new Vector3(0.025f, 0.03f, 0.025f), gold);
            Part("SealKnob", PrimitiveType.Sphere, Seal, new Vector3(0f, 0.09f, 0f), Vector3.zero, Vector3.one * 0.045f, gold);
            Part("WaxDish", PrimitiveType.Cylinder, t, new Vector3(-0.2f, TableTop + 0.01f, stripZ + 0.06f), Vector3.zero, new Vector3(0.06f, 0.008f, 0.06f), M(0.55f, 0.08f, 0.07f, 0.4f));
            AddInteract(Seal, WarInteractKind.Seal, "seal", 0, new Vector3(0f, 0.06f, 0f), new Vector3(0.2f, 0.16f, 0.2f));

            // Kâhya topuzu (süs)
            Part("TopuzShaft", PrimitiveType.Cylinder, t, new Vector3(-0.15f, TableTop + 0.02f, stripZ - 0.07f), new Vector3(0f, 0f, 90f), new Vector3(0.02f, 0.16f, 0.02f), woodDark);
            Part("TopuzHead", PrimitiveType.Sphere, t, new Vector3(0.02f, TableTop + 0.03f, stripZ - 0.07f), Vector3.zero, Vector3.one * 0.055f, M(0.60f, 0.60f, 0.62f, 0.6f, 0.8f));

            // Su kâsesi
            Cup = new GameObject("SuKasesi").transform;
            Cup.SetParent(t, false);
            CupHome = new Vector3(-0.98f, TableTop, stripZ - 0.02f);
            Cup.position = CupHome;
            Material copper = M(0.66f, 0.38f, 0.20f, 0.7f, 0.7f);
            Part("CupBody", PrimitiveType.Cylinder, Cup, new Vector3(0f, 0.035f, 0f), Vector3.zero, new Vector3(0.075f, 0.035f, 0.075f), copper);
            _cupWater = Part("CupWater", PrimitiveType.Cylinder, Cup, new Vector3(0f, 0.066f, 0f), Vector3.zero, new Vector3(0.066f, 0.002f, 0.066f), M(0.30f, 0.42f, 0.48f, 0.9f));
            _cupWater.SetActive(false);
            AddInteract(Cup, WarInteractKind.Cup, "cup", 0, new Vector3(0f, 0.05f, 0f), new Vector3(0.16f, 0.14f, 0.16f));
            // Not: CreatePart ilkel collider'ları Destroy ile (kare sonunda) siler; etkileşim kutusunu adıyla al.
            Transform cupInteract = Cup.Find("Interact_cup");
            CupCollider = cupInteract != null ? cupInteract.GetComponent<Collider>() : null;
            if (CupCollider != null) CupCollider.enabled = false;

            // Mum
            Part("Candle", PrimitiveType.Cylinder, t, new Vector3(-0.78f, TableTop + 0.06f, stripZ + 0.05f), Vector3.zero, new Vector3(0.04f, 0.06f, 0.04f), M(0.92f, 0.88f, 0.76f, 0.2f));
            Part("CandleFlame", PrimitiveType.Sphere, t, new Vector3(-0.78f, TableTop + 0.14f, stripZ + 0.05f), Vector3.zero, new Vector3(0.02f, 0.04f, 0.02f),
                TrainingVisualUtils.CreateMaterial(new Color(1f, 0.8f, 0.4f), 0.5f, 0f, new Color(2.2f, 1.3f, 0.5f)));
        }

        public void SetCupFilled(bool filled)
        {
            if (_cupWater != null) _cupWater.SetActive(filled);
        }

        private static void AddInteract(Transform host, WarInteractKind kind, string id, int index, Vector3 center, Vector3 size)
        {
            GameObject go = new GameObject("Interact_" + id);
            go.transform.SetParent(host, false);
            go.transform.localPosition = center;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = size;
            WarInteractable wi = go.AddComponent<WarInteractable>();
            wi.Kind = kind;
            wi.Id = id;
            wi.Index = index;
        }

        // ------------------------------------------------------------------
        // Harita
        // ------------------------------------------------------------------

        /// <summary>Harita koordinatı (x: -1.2..1.2 batı→doğu, z: -0.75..0.75 güney→kuzey) → dünya.</summary>
        public static Vector3 MapPoint(float xm, float zm, float up = 0f)
        {
            return new Vector3(xm, MapY + up, MapCenterZ + zm);
        }

        private static float RiverZ(float xm)
        {
            return 0.1f + 0.06f * Mathf.Sin(xm * 2.6f);
        }

        private void BuildMap()
        {
            Transform t = Group("Map");
            Material parchment = M(0.80f, 0.71f, 0.52f, 0.08f);
            Material ink = M(0.30f, 0.20f, 0.12f, 0.1f);
            Part("MapBoard", PrimitiveType.Cube, t, new Vector3(0f, TableTop + 0.006f, MapCenterZ), Vector3.zero,
                new Vector3(MapHalfX * 2f, 0.012f, MapHalfZ * 2f), parchment);
            // Kenar çizgisi
            Part("EdgeN", PrimitiveType.Cube, t, MapPoint(0f, MapHalfZ - 0.02f, 0.001f), Vector3.zero, new Vector3(MapHalfX * 2f - 0.04f, 0.002f, 0.008f), ink);
            Part("EdgeS", PrimitiveType.Cube, t, MapPoint(0f, -MapHalfZ + 0.02f, 0.001f), Vector3.zero, new Vector3(MapHalfX * 2f - 0.04f, 0.002f, 0.008f), ink);
            Part("EdgeW", PrimitiveType.Cube, t, MapPoint(-MapHalfX + 0.02f, 0f, 0.001f), Vector3.zero, new Vector3(0.008f, 0.002f, MapHalfZ * 2f - 0.04f), ink);
            Part("EdgeE", PrimitiveType.Cube, t, MapPoint(MapHalfX - 0.02f, 0f, 0.001f), Vector3.zero, new Vector3(0.008f, 0.002f, MapHalfZ * 2f - 0.04f), ink);

            // Irmak (batıdan doğuya kıvrılan)
            Material water = M(0.24f, 0.40f, 0.50f, 0.5f);
            int seg = 28;
            float x0 = -MapHalfX + 0.03f, x1 = MapHalfX - 0.03f;
            for (int i = 0; i < seg; i++)
            {
                float xa = Mathf.Lerp(x0, x1, i / (float)seg);
                float xb = Mathf.Lerp(x0, x1, (i + 1) / (float)seg);
                Vector3 a = MapPoint(xa, RiverZ(xa), 0.001f);
                Vector3 b = MapPoint(xb, RiverZ(xb), 0.001f);
                Vector3 d = b - a;
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                Part("River_" + i, PrimitiveType.Cube, t, (a + b) * 0.5f, new Vector3(0f, yaw, 0f), new Vector3(0.085f, 0.002f, d.magnitude + 0.01f), water);
            }

            // Geçitler: kum rengi sığlık + basamak taşları
            Material sand = M(0.76f, 0.66f, 0.46f, 0.1f);
            Material stone = M(0.55f, 0.52f, 0.48f, 0.2f);
            foreach (float fx in new[] { -0.62f, 0.58f })
            {
                Part("Ford", PrimitiveType.Cube, t, MapPoint(fx, RiverZ(fx), 0.0025f), Vector3.zero, new Vector3(0.12f, 0.002f, 0.1f), sand);
                for (int s = 0; s < 4; s++)
                {
                    Part("FordStone", PrimitiveType.Sphere, t, MapPoint(fx - 0.04f + s * 0.027f, RiverZ(fx) - 0.03f + s * 0.02f, 0.004f), Vector3.zero,
                        new Vector3(0.016f, 0.006f, 0.014f), stone);
                }
            }

            // Tepe (kuzeydoğu, ırmağın ötesi): üst üste basık küreler + eş yükselti halkaları
            Material hill = M(0.50f, 0.47f, 0.28f, 0.1f);
            Material hill2 = M(0.44f, 0.42f, 0.24f, 0.1f);
            Part("Hill_0", PrimitiveType.Sphere, t, MapPoint(0.74f, 0.49f, 0.0f), Vector3.zero, new Vector3(0.42f, 0.04f, 0.3f), hill);
            Part("Hill_1", PrimitiveType.Sphere, t, MapPoint(0.75f, 0.5f, 0.012f), Vector3.zero, new Vector3(0.28f, 0.05f, 0.2f), hill2);
            Part("Hill_2", PrimitiveType.Sphere, t, MapPoint(0.76f, 0.51f, 0.026f), Vector3.zero, new Vector3(0.14f, 0.04f, 0.1f), hill);
            // Tepenin ardındaki ateşler (boyalı kırmızı noktalar)
            Material fire = TrainingVisualUtils.CreateMaterial(new Color(0.75f, 0.22f, 0.08f), 0.3f, 0f, new Color(0.5f, 0.12f, 0.03f));
            for (int i = 0; i < 9; i++)
            {
                Part("FireDot", PrimitiveType.Cylinder, t, MapPoint(0.6f + (i % 5) * 0.07f, 0.66f + (i / 5) * 0.035f, 0.001f), Vector3.zero,
                    new Vector3(0.016f, 0.0015f, 0.016f), fire);
            }

            // Koru (güneybatı, bizim yakamızda)
            Material leaf = M(0.20f, 0.34f, 0.17f, 0.1f);
            Material leaf2 = M(0.26f, 0.40f, 0.20f, 0.1f);
            Material trunk = M(0.30f, 0.20f, 0.12f, 0.1f);
            Random.State saved = Random.state;
            Random.InitState(1907);
            for (int i = 0; i < 16; i++)
            {
                float x = -0.70f + Random.Range(-0.2f, 0.2f);
                float z = -0.33f + Random.Range(-0.14f, 0.14f);
                float s = Random.Range(0.045f, 0.07f);
                Part("TreeTrunk", PrimitiveType.Cylinder, t, MapPoint(x, z, s * 0.3f), Vector3.zero, new Vector3(0.008f, s * 0.3f, 0.008f), trunk);
                Part("TreeCrown", PrimitiveType.Sphere, t, MapPoint(x, z, s * 0.75f), Vector3.zero, new Vector3(s, s * 0.9f, s), i % 2 == 0 ? leaf : leaf2);
            }
            Random.state = saved;

            // Köy (güney ortası): küçük evler
            Material wall = M(0.82f, 0.76f, 0.62f, 0.1f);
            Material roofM = M(0.52f, 0.24f, 0.14f, 0.1f);
            Vector2[] houses = { new Vector2(0.06f, -0.36f), new Vector2(0.14f, -0.41f), new Vector2(0.2f, -0.34f), new Vector2(0.1f, -0.29f), new Vector2(0.2f, -0.44f) };
            foreach (Vector2 h in houses)
            {
                Part("House", PrimitiveType.Cube, t, MapPoint(h.x, h.y, 0.012f), new Vector3(0f, h.x * 90f, 0f), new Vector3(0.04f, 0.024f, 0.03f), wall);
                Part("Roof", PrimitiveType.Cube, t, MapPoint(h.x, h.y, 0.028f), new Vector3(0f, h.x * 90f, 45f), new Vector3(0.024f, 0.024f, 0.034f), roofM);
            }

            // Düşman ordugâhı (kuzey ortası): kara-kırmızı küçük çadırlar
            Material enemyTent = M(0.18f, 0.14f, 0.13f, 0.15f);
            Material enemyTent2 = M(0.42f, 0.10f, 0.09f, 0.15f);
            for (int i = 0; i < 8; i++)
            {
                float x = -0.25f + (i % 4) * 0.13f;
                float z = 0.47f + (i / 4) * 0.1f + (i % 2) * 0.02f;
                Part("EnemyTent", PrimitiveType.Cylinder, t, MapPoint(x, z, 0.01f), Vector3.zero, new Vector3(0.05f, 0.01f, 0.05f), i % 3 == 0 ? enemyTent2 : enemyTent);
                Part("EnemyTentTop", PrimitiveType.Sphere, t, MapPoint(x, z, 0.022f), Vector3.zero, new Vector3(0.05f, 0.035f, 0.05f), i % 3 == 0 ? enemyTent2 : enemyTent);
            }

            // Bizim ordugâh (güney kenarı) + otağ
            Material ourTent = M(0.84f, 0.78f, 0.62f, 0.1f);
            Material ourTent2 = M(0.55f, 0.12f, 0.10f, 0.1f);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.22f + i * 0.11f;
                float z = -0.64f + (i % 2) * 0.03f;
                bool otag = i == 2;
                float s = otag ? 0.065f : 0.045f;
                Part("OurTent", PrimitiveType.Cylinder, t, MapPoint(x, z, 0.01f), Vector3.zero, new Vector3(s, 0.01f, s), ourTent);
                Part("OurTentTop", PrimitiveType.Sphere, t, MapPoint(x, z, 0.022f), Vector3.zero, new Vector3(s, s * 0.7f, s), otag ? ourTent2 : ourTent);
            }

            // Yollar (ince toprak çizgileri): ordugâh → köy → iki geçit
            Material road = M(0.56f, 0.42f, 0.26f, 0.05f);
            Road(t, road, new Vector2(0.0f, -0.6f), new Vector2(0.12f, -0.42f));
            Road(t, road, new Vector2(0.06f, -0.32f), new Vector2(-0.6f, RiverZ(-0.62f) - 0.06f));
            Road(t, road, new Vector2(0.2f, -0.32f), new Vector2(0.56f, RiverZ(0.58f) - 0.06f));
            Road(t, road, new Vector2(-0.62f, RiverZ(-0.62f) + 0.06f), new Vector2(-0.24f, 0.46f));
            Road(t, road, new Vector2(0.58f, RiverZ(0.58f) + 0.06f), new Vector2(0.28f, 0.48f));

            // Bölgeler (tetikleyici kutu + vurgulama çerçevesi)
            AddRegion(WarRegions.GecitBati, MapPoint(-0.62f, RiverZ(-0.62f)), new Vector2(0.17f, 0.12f));
            AddRegion(WarRegions.GecitDogu, MapPoint(0.58f, RiverZ(0.58f)), new Vector2(0.17f, 0.12f));
            AddRegion(WarRegions.Tepe, MapPoint(0.74f, 0.47f), new Vector2(0.22f, 0.17f));
            AddRegion(WarRegions.Koru, MapPoint(-0.70f, -0.33f), new Vector2(0.24f, 0.17f));
            AddRegion(WarRegions.Kamp, MapPoint(-0.06f, 0.53f), new Vector2(0.28f, 0.15f));
            AddRegion(WarRegions.Koy, MapPoint(0.13f, -0.37f), new Vector2(0.17f, 0.13f));

            BuildLabels(t);
        }

        private static void Road(Transform t, Material mat, Vector2 a, Vector2 b)
        {
            Vector3 pa = MapPoint(a.x, a.y, 0.0008f);
            Vector3 pb = MapPoint(b.x, b.y, 0.0008f);
            Vector3 d = pb - pa;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            Part("Road", PrimitiveType.Cube, t, (pa + pb) * 0.5f, new Vector3(0f, yaw, 0f), new Vector3(0.012f, 0.0015f, d.magnitude), mat);
        }

        private void AddRegion(string id, Vector3 center, Vector2 half)
        {
            MapRegion r = new MapRegion { Id = id, Center = center, Half = half };
            GameObject go = new GameObject("Region_" + id);
            go.transform.SetParent(transform, false);
            go.transform.position = center + Vector3.up * 0.03f;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(half.x * 2f, 0.06f, half.y * 2f);
            WarInteractable wi = go.AddComponent<WarInteractable>();
            wi.Kind = WarInteractKind.Region;
            wi.Id = id;

            // Çerçeve: dört ince altın şerit
            GameObject frame = new GameObject("Frame");
            frame.transform.SetParent(go.transform, false);
            frame.transform.position = center + Vector3.up * 0.004f;
            float w = 0.008f;
            Part("F_N", PrimitiveType.Cube, frame.transform, new Vector3(0f, 0f, half.y), Vector3.zero, new Vector3(half.x * 2f, 0.003f, w), _frameMat);
            Part("F_S", PrimitiveType.Cube, frame.transform, new Vector3(0f, 0f, -half.y), Vector3.zero, new Vector3(half.x * 2f, 0.003f, w), _frameMat);
            Part("F_W", PrimitiveType.Cube, frame.transform, new Vector3(-half.x, 0f, 0f), Vector3.zero, new Vector3(w, 0.003f, half.y * 2f), _frameMat);
            Part("F_E", PrimitiveType.Cube, frame.transform, new Vector3(half.x, 0f, 0f), Vector3.zero, new Vector3(w, 0.003f, half.y * 2f), _frameMat);
            frame.SetActive(false);
            r.Frame = frame;
            Regions[id] = r;
        }

        /// <summary>Bakılan bölgenin çerçevesini yakar (geçersizse gri). id null: hepsi söner.</summary>
        public void HighlightRegion(string id, bool valid)
        {
            foreach (KeyValuePair<string, MapRegion> kv in Regions)
            {
                bool on = kv.Key == id;
                if (kv.Value.Frame.activeSelf != on) kv.Value.Frame.SetActive(on);
                if (on)
                {
                    Material m = valid ? _frameMat : _frameBadMat;
                    foreach (Renderer rd in kv.Value.Frame.GetComponentsInChildren<Renderer>())
                    {
                        if (rd.sharedMaterial != m) rd.sharedMaterial = m;
                    }
                }
            }
        }

        private void BuildLabels(Transform parent)
        {
            GameObject canvasGo = new GameObject("MapLabels");
            canvasGo.transform.SetParent(parent, false);
            canvasGo.transform.position = MapPoint(0f, 0f, 0.0035f);
            canvasGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            canvasGo.transform.localScale = Vector3.one * 0.001f;
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(MapHalfX * 2000f, MapHalfZ * 2000f);

            Color inkC = new Color(0.24f, 0.15f, 0.08f, 1f);
            Label(rt, "Batı Geçidi", new Vector2(-0.62f, RiverZ(-0.62f) - 0.1f), 30f, inkC);
            Label(rt, "Doğu Geçidi", new Vector2(0.58f, RiverZ(0.58f) - 0.1f), 30f, inkC);
            Label(rt, "Tepe", new Vector2(0.74f, 0.3f), 32f, inkC);
            Label(rt, "Koru", new Vector2(-0.7f, -0.52f), 32f, inkC);
            Label(rt, "Köy", new Vector2(0.13f, -0.53f), 28f, inkC);
            Label(rt, "Karaca'nın Ordugâhı", new Vector2(-0.06f, 0.69f), 28f, new Color(0.40f, 0.08f, 0.06f, 1f));
            Label(rt, "Otağ", new Vector2(-0.24f, -0.7f), 24f, inkC);
            Label(rt, "Kuzey", new Vector2(-1.08f, 0.68f), 22f, inkC);
            Label(rt, "ırmak", new Vector2(0.0f, RiverZ(0f) + 0.06f), 24f, new Color(0.16f, 0.30f, 0.40f, 1f));
        }

        private static void Label(RectTransform canvas, string text, Vector2 mapPos, float size, Color color)
        {
            TextMeshProUGUI tmp = TrainingHUDBuilder.CreateText("Label_" + text, canvas, text, size, FontStyles.Bold | FontStyles.Italic, color,
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(mapPos.x * 1000f, mapPos.y * 1000f), new Vector2(420f, 60f));
            TrainingVisualUtils.EnsureTurkishFontSupport(tmp);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // ------------------------------------------------------------------
        // Taşlar ve notlar
        // ------------------------------------------------------------------

        private void BuildPieces()
        {
            Transform t = Group("Pieces");
            Material baseWood = M(0.62f, 0.46f, 0.28f, 0.35f);
            AddPiece(t, "sipahi", "Sipahiler", false, new Color(0.62f, 0.12f, 0.10f), baseWood, 0);
            AddPiece(t, "okcu", "Okçular", false, new Color(0.20f, 0.42f, 0.22f), baseWood, 1);
            AddPiece(t, "azap", "Azaplar (yaya)", false, new Color(0.72f, 0.54f, 0.20f), baseWood, 2);
            AddPiece(t, "akinci", "Akıncılar", false, new Color(0.14f, 0.16f, 0.28f), baseWood, 3);
            AddPiece(t, "hucum", "Hücum sancağı", true, new Color(0.70f, 0.08f, 0.07f), baseWood, 4);
            AddPiece(t, "dusman", "Düşman ana gücü işareti", true, new Color(0.08f, 0.07f, 0.07f), baseWood, 5);
            for (int i = 0; i < Pieces.Count; i++) Pieces[i].T.position = HomeSlot(i);
        }

        private void AddPiece(Transform parent, string key, string name, bool marker, Color paint, Material baseWood, int home)
        {
            Transform p = new GameObject("Piece_" + key).transform;
            p.SetParent(parent, false);
            Material paintMat = TrainingVisualUtils.CreateMaterial(paint, 0.35f);
            Material dark = M(0.20f, 0.13f, 0.08f, 0.3f);
            Part("Base", PrimitiveType.Cylinder, p, new Vector3(0f, 0.005f, 0f), Vector3.zero, new Vector3(0.06f, 0.005f, 0.06f), baseWood);
            if (marker)
            {
                Part("Pin", PrimitiveType.Cylinder, p, new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.008f, 0.075f, 0.008f), dark);
                Part("Pennant", PrimitiveType.Cube, p, new Vector3(0.035f, 0.13f, 0f), Vector3.zero, new Vector3(0.065f, 0.042f, 0.004f), paintMat);
                Part("PennantTail", PrimitiveType.Cube, p, new Vector3(0.072f, 0.13f, 0f), new Vector3(0f, 0f, 45f), new Vector3(0.022f, 0.022f, 0.004f), paintMat);
                Part("PinTop", PrimitiveType.Sphere, p, new Vector3(0f, 0.158f, 0f), Vector3.zero, Vector3.one * 0.014f, M(0.80f, 0.62f, 0.26f, 0.6f, 0.7f));
            }
            else
            {
                Part("Body", PrimitiveType.Cylinder, p, new Vector3(0f, 0.03f, 0f), Vector3.zero, new Vector3(0.042f, 0.022f, 0.042f), paintMat);
                Part("Head", PrimitiveType.Sphere, p, new Vector3(0f, 0.062f, 0f), Vector3.zero, Vector3.one * 0.03f, paintMat);
                switch (key)
                {
                    case "sipahi":
                        // Mızrak + küçük flama, at başı
                        Part("Lance", PrimitiveType.Cylinder, p, new Vector3(0.022f, 0.07f, 0f), Vector3.zero, new Vector3(0.005f, 0.06f, 0.005f), dark);
                        Part("LanceFlag", PrimitiveType.Cube, p, new Vector3(0.034f, 0.12f, 0f), Vector3.zero, new Vector3(0.022f, 0.014f, 0.003f), paintMat);
                        Part("HorseHead", PrimitiveType.Cube, p, new Vector3(0f, 0.045f, 0.03f), new Vector3(-35f, 0f, 0f), new Vector3(0.016f, 0.03f, 0.02f), baseWood);
                        break;
                    case "akinci":
                        // At başı, kısa yay
                        Part("HorseHead", PrimitiveType.Cube, p, new Vector3(0f, 0.045f, 0.03f), new Vector3(-35f, 0f, 0f), new Vector3(0.016f, 0.03f, 0.02f), baseWood);
                        Part("Tug", PrimitiveType.Cylinder, p, new Vector3(-0.02f, 0.075f, 0f), Vector3.zero, new Vector3(0.004f, 0.04f, 0.004f), dark);
                        Part("TugHair", PrimitiveType.Sphere, p, new Vector3(-0.02f, 0.11f, 0f), Vector3.zero, new Vector3(0.016f, 0.024f, 0.016f), M(0.85f, 0.82f, 0.74f, 0.1f));
                        break;
                    case "okcu":
                        // Yay: üç küçük parça yay biçiminde
                        Part("Bow_0", PrimitiveType.Cube, p, new Vector3(0.026f, 0.045f, 0.012f), new Vector3(0f, 0f, 0f), new Vector3(0.004f, 0.03f, 0.004f), dark);
                        Part("Bow_1", PrimitiveType.Cube, p, new Vector3(0.022f, 0.072f, 0.008f), new Vector3(0f, 0f, 25f), new Vector3(0.004f, 0.026f, 0.004f), dark);
                        Part("Bow_2", PrimitiveType.Cube, p, new Vector3(0.022f, 0.018f, 0.008f), new Vector3(0f, 0f, -25f), new Vector3(0.004f, 0.026f, 0.004f), dark);
                        break;
                    default:
                        // Azap: kalkan
                        Part("Shield", PrimitiveType.Cylinder, p, new Vector3(0f, 0.035f, 0.024f), new Vector3(90f, 0f, 0f), new Vector3(0.036f, 0.004f, 0.036f), baseWood);
                        Part("ShieldBoss", PrimitiveType.Sphere, p, new Vector3(0f, 0.035f, 0.028f), Vector3.zero, Vector3.one * 0.01f, M(0.66f, 0.67f, 0.70f, 0.7f, 0.8f));
                        break;
                }
            }
            GameObject ig = new GameObject("Interact_" + key);
            ig.transform.SetParent(p, false);
            ig.transform.localPosition = new Vector3(0f, 0.07f, 0f);
            BoxCollider bc = ig.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(0.09f, 0.15f, 0.09f);
            WarInteractable wi = ig.AddComponent<WarInteractable>();
            wi.Kind = WarInteractKind.Piece;
            wi.Id = key;
            wi.Index = Pieces.Count;
            Pieces.Add(new WarPiece { Key = key, Name = name, IsMarker = marker, T = p, Col = bc, HomeSlot = home });
        }

        public Vector3 HomeSlot(int home)
        {
            MapRegion r = Regions[WarRegions.Yedek];
            float x = -0.38f + home * 0.152f;
            return r.Center + new Vector3(x, 0f, 0f);
        }

        /// <summary>Bölgedeki k'ıncı birliğin yeri; işaretler kendi köşelerinde.</summary>
        public Vector3 SlotFor(string regionId, WarPiece piece, int unitIndex)
        {
            if (regionId == WarRegions.Yedek) return HomeSlot(piece.HomeSlot);
            MapRegion r = Regions[regionId];
            Vector2 f;
            if (piece.IsMarker)
            {
                f = piece.Key == "hucum" ? new Vector2(-0.6f, -0.55f) : new Vector2(-0.22f, -0.6f);
            }
            else
            {
                Vector2[] slots = { new Vector2(0.05f, -0.35f), new Vector2(0.55f, -0.35f), new Vector2(0.05f, 0.4f), new Vector2(0.55f, 0.4f) };
                f = slots[Mathf.Clamp(unitIndex, 0, slots.Length - 1)];
            }
            return r.Center + new Vector3(f.x * r.Half.x, 0f, f.y * r.Half.y);
        }

        /// <summary>Bölgeye bir rapor kâğıdı koyar (bölgenin sol üst köşesi; aynı bölgede ikincisi biraz kayık).</summary>
        public int AddNote(string regionId)
        {
            MapRegion r = Regions[regionId];
            int k = r.Notes.Count;
            Vector3 pos = r.Center + new Vector3((-0.55f + k * 0.18f) * r.Half.x, 0.008f + k * 0.002f, (0.45f - k * 0.3f) * r.Half.y);
            // Varsayılan köşe, Tepe'de tepe kabartmasının (tabak gibi basık kürelerin) içinde, Kamp/Köy/Koru'da çadır, ev ve
            // ağaçların altında kalıyordu: bu bölgelerde kâğıt haritanın boş, açık bir yerine konur.
            Vector2 open;
            if (r.Id == WarRegions.Tepe) open = new Vector2(0.60f + k * 0.12f, 0.29f);
            else if (r.Id == WarRegions.Kamp) open = new Vector2(-0.10f + k * 0.16f, 0.675f);
            else if (r.Id == WarRegions.Koy) open = new Vector2(-0.04f, -0.33f + k * 0.1f);
            else if (r.Id == WarRegions.Koru) open = new Vector2(-0.42f, -0.33f + k * 0.1f);
            else open = new Vector2(float.NaN, 0f);
            if (!float.IsNaN(open.x)) pos = MapPoint(open.x, open.y, 0.008f + k * 0.002f);
            Transform n = new GameObject("Note_" + _notes.Count).transform;
            n.SetParent(transform, false);
            n.position = pos;
            n.rotation = Quaternion.Euler(0f, Random.Range(-14f, 14f), 0f);
            // Okunması kolay: daha büyük, parlak kâğıt + kalın kırmızı mühür
            GameObject paper = Part("Paper", PrimitiveType.Cube, n, Vector3.zero, Vector3.zero, new Vector3(0.14f, 0.004f, 0.10f), _noteMat);
            Part("Wax", PrimitiveType.Cylinder, n, new Vector3(0.04f, 0.004f, -0.025f), Vector3.zero, new Vector3(0.024f, 0.002f, 0.024f), M(0.70f, 0.08f, 0.07f, 0.4f));
            Part("Fold", PrimitiveType.Cube, n, new Vector3(0f, 0.0023f, 0f), Vector3.zero, new Vector3(0.14f, 0.0005f, 0.004f), M(0.70f, 0.64f, 0.50f, 0.1f));
            int index = _notes.Count;
            GameObject ig = new GameObject("Interact_Note");
            ig.transform.SetParent(n, false);
            ig.transform.localPosition = new Vector3(0f, 0.015f, 0f);
            BoxCollider bc = ig.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(0.17f, 0.05f, 0.13f);
            WarInteractable wi = ig.AddComponent<WarInteractable>();
            wi.Kind = WarInteractKind.Note;
            wi.Id = regionId;
            wi.Index = index;
            r.Notes.Add(index);
            _notes.Add(n);
            _noteRenderers.Add(paper.GetComponent<Renderer>());
            FeltWorld.FeltifyHierarchy(n, FeltOptions());
            return index;
        }

        public Transform NoteTransform(int index)
        {
            return index >= 0 && index < _notes.Count ? _notes[index] : null;
        }

        public void SetNoteRead(int index)
        {
            if (index >= 0 && index < _noteRenderers.Count && _noteRenderers[index] != null) _noteRenderers[index].sharedMaterial = _noteReadMat;
        }

        // ------------------------------------------------------------------
        // Dışarısı: ordugâh
        // ------------------------------------------------------------------

        private void BuildCamp()
        {
            Transform t = Group("Camp");
            Material canvasA = M(0.82f, 0.76f, 0.62f, 0.08f);
            Material canvasB = M(0.62f, 0.52f, 0.38f, 0.08f);
            Material red = M(0.52f, 0.11f, 0.09f, 0.1f);
            Vector3[] tents =
            {
                new Vector3(-9f, 0f, 9f), new Vector3(9.5f, 0f, 10f), new Vector3(-13f, 0f, 2f), new Vector3(13f, 0f, -1f),
                new Vector3(-7f, 0f, 17f), new Vector3(8f, 0f, 19f), new Vector3(-16f, 0f, 14f), new Vector3(17f, 0f, 15f),
                new Vector3(-3f, 0f, 24f), new Vector3(4f, 0f, 28f), new Vector3(-11f, 0f, -9f), new Vector3(11f, 0f, -10f)
            };
            for (int i = 0; i < tents.Length; i++)
            {
                float r = 1.6f + (i % 3) * 0.35f;
                Transform tt = new GameObject("CampTent_" + i).transform;
                tt.SetParent(t, false);
                tt.position = tents[i];
                BuildTentShell(tt, tents[i], r, 1.4f, 3.0f + (i % 2) * 0.4f, false, i % 2 == 0 ? canvasA : canvasB, red, canvasA, i % 3 == 0 ? red : canvasB);
                AddTentCollider(tt, r);
            }

            // Ateşler (şafakta közlenmiş)
            Material log = M(0.22f, 0.14f, 0.08f, 0.2f);
            Material ember = TrainingVisualUtils.CreateMaterial(new Color(0.5f, 0.12f, 0.04f), 0.2f, 0f, new Color(1.4f, 0.4f, 0.08f));
            Vector3[] fires = { new Vector3(-4.5f, 0f, 9.5f), new Vector3(5f, 0f, 12f), new Vector3(-2f, 0f, 17f), new Vector3(10f, 0f, 4f) };
            foreach (Vector3 f in fires)
            {
                Part("Log", PrimitiveType.Cylinder, t, f + Vector3.up * 0.08f, new Vector3(90f, 30f, 0f), new Vector3(0.12f, 0.45f, 0.12f), log);
                Part("Log", PrimitiveType.Cylinder, t, f + Vector3.up * 0.1f, new Vector3(90f, -40f, 0f), new Vector3(0.12f, 0.45f, 0.12f), log);
                Part("Embers", PrimitiveType.Sphere, t, f + Vector3.up * 0.1f, Vector3.zero, new Vector3(0.5f, 0.12f, 0.5f), ember);
                GameObject lg = new GameObject("FireLight");
                lg.transform.SetParent(t, false);
                lg.transform.position = f + Vector3.up * 0.6f;
                Light l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.5f, 0.2f);
                l.intensity = 1.2f;
                l.range = 5f;
                l.enabled = false;
                _fires.Add(l);
            }

            // Kazık sırasına bağlı atlar
            Material[] horse = { M(0.36f, 0.22f, 0.13f, 0.2f), M(0.16f, 0.12f, 0.10f, 0.2f), M(0.62f, 0.58f, 0.52f, 0.2f) };
            Part("PicketRope", PrimitiveType.Cylinder, t, new Vector3(-6f, 0.95f, 13f), new Vector3(0f, 0f, 90f), new Vector3(0.02f, 3.2f, 0.02f), log);
            GameObject picketCol = new GameObject("PicketCollider");
            picketCol.transform.SetParent(t, false);
            picketCol.transform.position = new Vector3(-5.9f, 1f, 13.6f);
            picketCol.AddComponent<BoxCollider>().size = new Vector3(6.8f, 2f, 2.6f);
            foreach (Vector3 f in fires)
            {
                GameObject fc = new GameObject("FireCollider");
                fc.transform.SetParent(t, false);
                fc.transform.position = f + Vector3.up * 0.3f;
                CapsuleCollider cc = fc.AddComponent<CapsuleCollider>();
                cc.radius = 0.55f;
                cc.height = 0.6f;
            }
            for (int i = 0; i < 6; i++)
            {
                Vector3 hp = new Vector3(-8.6f + i * 1.05f, 0f, 13.9f);
                Transform h = new GameObject("Horse_" + i).transform;
                h.SetParent(t, false);
                h.position = hp;
                h.rotation = Quaternion.Euler(0f, 180f + (i % 2 == 0 ? 6f : -8f), 0f);
                Material hm = horse[i % horse.Length];
                Part("Body", PrimitiveType.Capsule, h, new Vector3(0f, 1.15f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.5f, 0.75f, 0.55f), hm);
                Part("Neck", PrimitiveType.Capsule, h, new Vector3(0f, 1.55f, 0.65f), new Vector3(35f, 0f, 0f), new Vector3(0.24f, 0.38f, 0.3f), hm);
                Part("Head", PrimitiveType.Capsule, h, new Vector3(0f, 1.72f, 0.95f), new Vector3(100f, 0f, 0f), new Vector3(0.2f, 0.3f, 0.22f), hm);
                for (int l = 0; l < 4; l++)
                {
                    float lx = l % 2 == 0 ? -0.15f : 0.15f;
                    float lz = l < 2 ? 0.5f : -0.5f;
                    Part("Leg", PrimitiveType.Cylinder, h, new Vector3(lx, 0.45f, lz), Vector3.zero, new Vector3(0.1f, 0.45f, 0.1f), hm);
                }
                // 3D yer tutucu yerine 2D keçe at: kazığa bakan yüzü izleyiciye (h.forward tarafına) dönük, yanı görünsün
                // diye 50° çapraz (yan yana sıkı dizildikleri için tam yandan dursalar üst üste binerdi). Gece, kandil ışığı.
                FeltCharacterId[] coats = { FeltCharacterId.At2, FeltCharacterId.At4, FeltCharacterId.At3, FeltCharacterId.At1 };
                FeltCharacterView fv = FeltCharacters.AttachSideways(h, coats[i % coats.Length], 2.1f, h.forward,
                    Vector3.Cross(Vector3.up, h.forward), 50f, 0f, 0f);
                if (fv != null)
                {
                    fv.autoWalk = false;
                    fv.SetBrightness(0.6f);
                }
            }

            // Sancaklar
            for (int i = 0; i < 3; i++)
            {
                Vector3 bp = new Vector3(-3.5f + i * 3.5f, 0f, 7.5f + (i == 1 ? 1f : 0f));
                Part("BannerPole", PrimitiveType.Cylinder, t, bp + Vector3.up * 2f, Vector3.zero, new Vector3(0.07f, 2f, 0.07f), log);
                Part("BannerCloth", PrimitiveType.Cube, t, bp + new Vector3(0.45f, 3.4f, 0f), new Vector3(0f, 0f, -5f), new Vector3(0.85f, 1.0f, 0.02f), red);
            }

            // Vadinin öbür yanı: ırmak ve tepeler (sabah sisinde)
            Part("RiverFar", PrimitiveType.Cube, t, new Vector3(0f, 0.01f, 62f), new Vector3(0f, 4f, 0f), new Vector3(160f, 0.02f, 5f), M(0.32f, 0.42f, 0.50f, 0.7f));
            Material hillM = M(0.24f, 0.28f, 0.18f, 0.05f);
            Part("HillFar_0", PrimitiveType.Sphere, t, new Vector3(30f, -6f, 90f), Vector3.zero, new Vector3(70f, 26f, 40f), hillM);
            Part("HillFar_1", PrimitiveType.Sphere, t, new Vector3(-40f, -8f, 100f), Vector3.zero, new Vector3(90f, 30f, 45f), hillM);
            Part("HillFar_2", PrimitiveType.Sphere, t, new Vector3(-5f, -10f, 120f), Vector3.zero, new Vector3(120f, 34f, 50f), M(0.20f, 0.23f, 0.17f, 0.05f));
            Part("Woods", PrimitiveType.Sphere, t, new Vector3(-28f, -1f, 40f), Vector3.zero, new Vector3(26f, 6f, 14f), M(0.16f, 0.24f, 0.13f, 0.05f));
        }

        // ------------------------------------------------------------------
        // Şafak
        // ------------------------------------------------------------------

        public void GoDawn()
        {
            StoryTimeOfDay.Preset dawn = StoryTimeOfDay.Get(StoryTimeOfDay.Stage.Dawn);
            _sun.enabled = true;
            StoryTimeOfDay.Apply(_sun, dawn, 0f);
            StoryTimeOfDay.ApplyBackground(_cam, dawn);
            StoryTimeOfDay.UpdatePostFx(_postFx, dawn);
            if (_cam != null) _cam.farClipPlane = 220f;
            _lampScale = 0.35f;
            for (int i = 0; i < _fires.Count; i++) _fires[i].enabled = true;
            SetCampLights(true);
            _flapOpenTarget = 1f;
            _flapOpen = 1f;
            SetDoorBlocked(false);
            SetKirVisible(true);
            FeltLight(2);
        }

        // ------------------------------------------------------------------
        // Güncelleme: kandil titremesi, perde
        // ------------------------------------------------------------------

        private void Update()
        {
            float t = Time.time;
            for (int i = 0; i < _lamps.Count; i++)
            {
                if (_lamps[i] == null) continue;
                float n = Mathf.PerlinNoise(i * 3.1f, t * 2.3f) * 0.6f + Mathf.PerlinNoise(i * 7.7f + 2f, t * 7.1f) * 0.4f;
                _lamps[i].intensity = _lampBase[i] * _lampScale * Mathf.Lerp(0.78f, 1.1f, n);
            }
            for (int i = 0; i < _fires.Count; i++)
            {
                if (_fires[i] == null || !_fires[i].enabled) continue;
                _fires[i].intensity = 0.8f + Mathf.PerlinNoise(i * 5f, t * 3f) * 0.6f;
            }
            _flapOpen = Mathf.MoveTowards(_flapOpen, _flapOpenTarget, Time.deltaTime * 1.2f);
            if (_flapL != null) _flapL.localRotation = Quaternion.Euler(0f, -80f * _flapOpen, 0f);
            if (_flapR != null) _flapR.localRotation = Quaternion.Euler(0f, 80f * _flapOpen, 0f);
        }
    }
}
