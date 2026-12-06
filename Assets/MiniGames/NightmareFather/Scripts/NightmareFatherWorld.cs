using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.NightmareFather
{
    /// <summary>
    /// Kâbus 3'ün tek mekânı: babanın divanı, gece, kâbus hali. Blender mekânı <c>DivanRoom</c> yüklenir (yüklenemezse basit
    /// bir yedek salon kurulur); salon ekseni işaretçilerden çıkarılır ve bütün noktalar Blender koordinatıyla verilir
    /// (<see cref="B"/>: x sağ, y kapıdan tahta, z yukarı; DivanCallEnvironment ile aynı yöntem).
    /// Üstüne: ağır perdeler, sedir önüne yığılmış minderler, kapı boşluğunda kapkara boşluk, tahtın ardındaki duvarda kavuklu
    /// gölge, sönük asma kandil. Saklanma yerleri (<see cref="Spots"/>): kapı kanatlarının ardı, sütunların ardı, minderlerin
    /// arası, perdelerin ardı, tahtın ardı.
    /// Işık okunaklı tutulur: üç tonlu mor-lacivert ortam, batı pencerelerinden ay huzmeleri, kubbe gözünden soğuk ışık,
    /// birkaç alçak kandil. Taht platformu yürünebilir: <see cref="FloorHeight"/> basamak yüksekliğini verir.
    /// </summary>
    public class NightmareFatherWorld
    {
        public const string LocationName = "DivanRoom";

        // Blender ölçüleri (tools/locations/DivanRoom.py)
        private const float HalfWidth = 7f;
        private const float Length = 24f;
        private const float Step0Y = 18.4f;
        private const float StepHalfWidth = 5.2f;

        private static readonly Color FlameColor = new Color(1f, 0.62f, 0.32f, 1f);
        private static readonly Color MoonColor = new Color(0.56f, 0.62f, 1f, 1f);

        public class HideSpot
        {
            public string Name;
            public Vector3 Pos;        // oyuncunun saklandığı yer (zemin)
            public Vector3 Approach;   // istemin çıktığı / ruhun bakmak için durduğu yer (zemin)
            public float Eye;          // saklanırken göz yüksekliği (dünya zemininden)
            public Vector3 LookAt;     // saklanınca bakılan yer (salona açılan aralık)
            public Vector3 Look => LookAt - Pos;
        }

        private class Flicker
        {
            public Light Light;
            public float Base;
            public float Seed;
        }

        private Vector3 _origin;
        private Vector3 _right = Vector3.right;
        private Vector3 _fwd = Vector3.forward;
        private float _scale = 1f;
        private Transform _root;

        private readonly List<Flicker> _flames = new List<Flicker>();
        private readonly List<Material> _shadowMats = new List<Material>();
        private float _shadowAlpha;
        private float _shadowTarget;
        private float _shadowSpeed = 1f;

        public Vector3 Forward => _fwd;
        public Vector3 Right => _right;
        public float GroundY => _origin.y;
        public bool UsingFallback { get; private set; }

        public readonly List<HideSpot> Spots = new List<HideSpot>();
        public readonly List<Vector3> Patrol = new List<Vector3>();
        public Vector3 PlayerStart { get; private set; }
        public Vector3 ThroneFront { get; private set; }
        public Vector3 SpiritRise { get; private set; }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        public static NightmareFatherWorld Build(Transform parent)
        {
            NightmareFatherWorld w = new NightmareFatherWorld();
            FeltWorld.BeginScene();
            GameObject rootGo = new GameObject("NF_Divan");
            rootGo.transform.SetParent(parent, false);
            w._root = rootGo.transform;

            if (!w.TryLoadLocation()) w.BuildFallbackHall();
            w.BuildNightmareProps();
            w.BuildBarrier();
            w.BuildLights();
            w.DefinePoints();
            w.FinishFelt();
            return w;
        }

        // ------------------------------------------------------------------
        // Keçe diorama
        // ------------------------------------------------------------------

        /// <summary>
        /// Divanı keçeye çevirir (kâbus koyuluğu korunur): saydam ay huzmeleri / duvar gölgesi ve kapkara boşluk
        /// (kapı ardı) olduğu gibi kalır. Perdelere ve minderlere loş altın sırma dikiş.
        /// </summary>
        private void FinishFelt()
        {
            FeltWorld.StitchBuilder sb = new FeltWorld.StitchBuilder(0.035f, 0.026f, 0.008f);
            for (int s = -1; s <= 1; s += 2)
            {
                float[] ys = { 16.35f, 17.45f };
                foreach (float y in ys)
                {
                    StitchW(sb, B(s * 6.12f - s * 0.0412f, y, 2.3f), _fwd, Vector3.up, -s * _right, 0.62f * _scale, 4.6f * _scale, 0.05f);
                }
                StitchW(sb, B(s * 5.95f, 9.55f, 0.4804f), _right, _fwd, Vector3.up, 0.62f * _scale, 0.82f * _scale, 0.045f);
                StitchW(sb, B(s * 5.95f, 10.45f, 0.4804f), _right, _fwd, Vector3.up, 0.62f * _scale, 0.82f * _scale, 0.045f);
            }
            sb.Build("NF_Stitches", _root, new Color(0.62f, 0.50f, 0.28f));

            FeltWorld.Options o = new FeltWorld.Options();
            o.extraDesaturate = 0.04f;
            o.filter = (r, m) =>
            {
                if (m.renderQueue >= 2900 || (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f)) return false;
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                return c.grayscale > 0.015f;   // kapkara boşluk kalsın
            };
            FeltWorld.FeltifyHierarchy(_root, o);
        }

        private void StitchW(FeltWorld.StitchBuilder sb, Vector3 worldCenter, Vector3 right, Vector3 up, Vector3 normal,
            float w, float h, float inset)
        {
            Vector3 c = _root.InverseTransformPoint(worldCenter);
            sb.Rect(c, _root.InverseTransformDirection(right), _root.InverseTransformDirection(up), _root.InverseTransformDirection(normal),
                w, h, inset);
        }

        /// <summary>Blender koordinatı (x sağ, y kapıdan tahta, z yukarı; metre) → Unity dünya konumu.</summary>
        public Vector3 B(float x, float y, float z = 0f)
        {
            return _origin + _right * (x * _scale) + _fwd * (y * _scale) + Vector3.up * (z * _scale);
        }

        private Vector2 ToB(Vector3 p)
        {
            Vector3 d = p - _origin;
            return new Vector2(Vector3.Dot(d, _right) / _scale, Vector3.Dot(d, _fwd) / _scale);
        }

        private bool TryLoadLocation()
        {
            LoadedLocation loc = LocationLoader.Load(LocationName, _root);
            if (loc == null || loc.Root == null) return false;

            Transform spawn = loc.Marker("PlayerSpawn");
            Transform kneel = loc.Marker("KneelPoint");
            if (spawn == null || kneel == null)
            {
                Object.Destroy(loc.Root);
                return false;
            }

            Vector3 sp = spawn.position;
            Vector3 axis = kneel.position - sp;
            axis.y = 0f;
            if (axis.sqrMagnitude < 1f)
            {
                Object.Destroy(loc.Root);
                return false;
            }
            _scale = axis.magnitude / 16.2f;            // Blender'da spawn y=1.4, diz çökme y=17.6
            _fwd = axis.normalized;
            _right = Vector3.Cross(Vector3.up, _fwd);
            Transform g1 = loc.Marker("NPC_Guard_01");
            Transform g2 = loc.Marker("NPC_Guard_02");
            if (g1 != null && g2 != null && Vector3.Dot(g2.position - g1.position, _right) < 0f) _right = -_right;
            _origin = sp - _fwd * (1.4f * _scale);

            // Pencere camları ay ışığıyla soğuk; mumların alevi kısık (gece, kâbus).
            foreach (Renderer r in loc.Root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.materials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name.ToLowerInvariant() : string.Empty;
                    if (n.Contains("window"))
                    {
                        Tint(mats[i], new Color(0.42f, 0.48f, 0.82f), new Color(0.30f, 0.36f, 0.78f) * 1.6f);
                        changed = true;
                    }
                    else if (n.Contains("candle"))
                    {
                        Tint(mats[i], new Color(0.9f, 0.75f, 0.55f), new Color(1f, 0.55f, 0.25f) * 0.9f);
                        changed = true;
                    }
                }
                if (changed) r.materials = mats;
            }

            UsingFallback = false;
            return true;
        }

        private static void Tint(Material m, Color baseColor, Color emission)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
        }

        /// <summary>Mekân yüklenemezse: aynı ölçülerde kutulardan salon (sütun, sedir, basamak, taht, kapı kanatları).</summary>
        private void BuildFallbackHall()
        {
            UsingFallback = true;
            _origin = Vector3.zero;
            _right = Vector3.right;
            _fwd = Vector3.forward;
            _scale = 1f;

            Material marble = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.42f, 0.48f), 0.4f);
            Material plaster = TrainingVisualUtils.CreateMaterial(new Color(0.52f, 0.48f, 0.50f), 0.08f);
            Material stone = TrainingVisualUtils.CreateMaterial(new Color(0.50f, 0.48f, 0.50f), 0.15f);
            Material wood = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.13f, 0.08f), 0.3f);
            Material red = TrainingVisualUtils.CreateMaterial(new Color(0.40f, 0.08f, 0.10f), 0.05f);
            Material blue = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.20f, 0.42f), 0.05f);
            Material tile = TrainingVisualUtils.CreateMaterial(new Color(0.12f, 0.22f, 0.48f), 0.6f);

            Box("Floor", B(0f, 12f, -0.15f), new Vector3(15.2f, 0.3f, 25.2f), marble);
            Box("Ceiling", B(0f, 12f, 8.2f), new Vector3(15.2f, 0.4f, 25.2f), plaster);
            Box("WallL", B(-7.3f, 12f, 4f), new Vector3(0.6f, 8f, 25.2f), plaster);
            Box("WallR", B(7.3f, 12f, 4f), new Vector3(0.6f, 8f, 25.2f), plaster);
            Box("WallBack", B(0f, 24.3f, 4f), new Vector3(14f, 8f, 0.6f), tile);
            Box("WallFrontL", B(-4.3f, -0.3f, 4f), new Vector3(5.4f, 8f, 0.6f), plaster);
            Box("WallFrontR", B(4.3f, -0.3f, 4f), new Vector3(5.4f, 8f, 0.6f), plaster);
            Box("Lintel", B(0f, -0.3f, 6.1f), new Vector3(3.2f, 3.8f, 0.6f), plaster);
            for (int k = 0; k < 4; k++)
            {
                float y0 = Step0Y + 0.4f * k;
                float len = Length - y0;
                Box("Step" + k, B(0f, y0 + len / 2f, 0.2f * k + 0.1f), new Vector3(10.4f, 0.2f, len), stone);
            }
            Box("Throne", B(0f, 22.6f, 1.2f), new Vector3(3f, 0.8f, 1.5f), red);
            Box("ThroneBack", B(0f, 23.28f, 1.9f), new Vector3(3f, 1.2f, 0.14f), wood);
            for (int s = -1; s <= 1; s += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    GameObject col = TrainingVisualUtils.CreatePart("Column", PrimitiveType.Cylinder, _root, Vector3.zero, Vector3.zero,
                        new Vector3(0.84f, 3.9f, 0.84f) * _scale, stone, false);
                    col.transform.position = B(s * 4f, 4f + 4f * i, 3.9f);
                }
                for (int i = 0; i < 3; i++)
                {
                    Box("Sedir", B(s * 6.55f, 6f + 4f * i, 0.24f), new Vector3(0.9f, 0.48f, 3f), blue);
                }
                // Kapı kanatları içe açık (modeldeki gibi ~85°): kanadın ardı saklanma yeri.
                Box("DoorLeaf", B(s * 1.5f, 0.9f, 2.1f), new Vector3(0.14f, 4.2f, 1.54f), wood);
                Box("DoorJamb", B(s * 1.8f, 0.25f, 2.6f), new Vector3(0.4f, 5.2f, 0.5f), stone);
            }
        }

        private GameObject Box(string name, Vector3 pos, Vector3 size, Material mat, bool collider = true)
        {
            GameObject go = TrainingVisualUtils.CreatePart(name, PrimitiveType.Cube, _root, Vector3.zero, Vector3.zero,
                size * _scale, mat, !collider);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(_fwd, Vector3.up);
            return go;
        }

        // ------------------------------------------------------------------
        // Kâbus eşyaları
        // ------------------------------------------------------------------

        private void BuildNightmareProps()
        {
            Material velvet = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.08f, 0.24f), 0.12f);
            Material velvetDark = TrainingVisualUtils.CreateMaterial(new Color(0.13f, 0.05f, 0.17f), 0.1f);
            Material brass = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.44f, 0.22f), 0.5f, 0.4f);
            Material cushionA = TrainingVisualUtils.CreateMaterial(new Color(0.18f, 0.20f, 0.40f), 0.08f);
            Material cushionB = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.12f, 0.14f), 0.08f);
            Material cream = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.50f, 0.44f), 0.08f);
            Material voidMat = TrainingVisualUtils.CreateMaterial(Color.black, 0f);
            Material iron = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.16f, 0.18f), 0.4f, 0.6f);
            Material clay = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.24f, 0.14f), 0.2f);

            for (int s = -1; s <= 1; s += 2)
            {
                // Ağır perde: son sedirle pencere arasında, duvarın önünde, yerden 4.6 m'ye. Üç kanat; ortadakinin iki
                // yanında el genişliği aralık kalır (ardındaki oyuncu oradan salonu gözetler).
                Part(PrimitiveType.Cube, B(s * 6.12f, 16.35f, 2.3f), new Vector3(0.08f, 0.62f, 4.6f), velvet, true);
                Part(PrimitiveType.Cube, B(s * 6.14f, 16.9f, 2.3f), new Vector3(0.08f, 0.28f, 4.6f), velvetDark, true);
                Part(PrimitiveType.Cube, B(s * 6.12f, 17.45f, 2.3f), new Vector3(0.08f, 0.62f, 4.6f), velvet, true);
                Part(PrimitiveType.Cube, B(s * 6.1f, 16.9f, 4.65f), new Vector3(0.06f, 2.0f, 0.06f), brass, false);

                // Sedirin önüne yığılmış minderler (y=10).
                Part(PrimitiveType.Cube, B(s * 5.95f, 9.55f, 0.24f), new Vector3(0.62f, 0.82f, 0.48f), cushionA, true);
                Part(PrimitiveType.Cube, B(s * 5.95f, 10.45f, 0.24f), new Vector3(0.62f, 0.82f, 0.48f), cushionB, true);
                GameObject lean = Part(PrimitiveType.Cube, B(s * 5.9f, 10.0f, 0.55f), new Vector3(0.22f, 0.62f, 0.85f), cream, true);
                lean.transform.rotation = Quaternion.AngleAxis(s * 14f, _fwd) * lean.transform.rotation;
            }

            // Kapı boşluğunun ardı kapkara: rüyada divanın dışı yok.
            Part(PrimitiveType.Cube, B(0f, -0.9f, 2.2f), new Vector3(3.4f, 0.05f, 4.6f), voidMat, false);

            // Tahtın üstünde sönük asma kandil.
            Vector3 lampPos = B(0f, 21.6f, 4.4f);
            Part(PrimitiveType.Cube, lampPos + Vector3.up * 1.6f * _scale, new Vector3(0.03f, 0.03f, 3.2f), iron, false);
            Part(PrimitiveType.Sphere, lampPos, new Vector3(0.36f, 0.36f, 0.24f), brass, false);
            Part(PrimitiveType.Cylinder, lampPos + Vector3.down * 0.14f * _scale, new Vector3(0.2f, 0.2f, 0.04f), brass, false);

            // Yer kandilleri (yanan, alçak): kil kandil + küçük alev. Işıkları BuildLights'ta.
            Material flame = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.7f, 0.35f), 0f, 0f, new Color(1f, 0.55f, 0.2f) * 3f);
            foreach (Vector3 p in FloorLampPoints())
            {
                Part(PrimitiveType.Sphere, p + Vector3.up * 0.06f * _scale, new Vector3(0.22f, 0.16f, 0.1f), clay, false);
                Part(PrimitiveType.Sphere, p + Vector3.up * 0.15f * _scale, new Vector3(0.04f, 0.04f, 0.08f), flame, false);
            }

            BuildWallShadow();
        }

        private Vector3[] FloorLampPoints()
        {
            return new[]
            {
                B(-2.3f, 2.6f), B(2.3f, 2.6f),
                B(-3.0f, 12.0f), B(3.0f, 12.0f),
                B(-3.4f, 17.6f), B(3.4f, 17.6f)
            };
        }

        private GameObject Part(PrimitiveType type, Vector3 pos, Vector3 blenderSize, Material mat, bool collider)
        {
            // blenderSize: (x sağ, y kapıdan tahta, z yukarı) → yerel ölçek (x, z→yukarı, y→ileri)
            Vector3 scale = new Vector3(blenderSize.x, blenderSize.z, blenderSize.y) * _scale;
            if (type == PrimitiveType.Cylinder) scale.y *= 0.5f;
            GameObject go = TrainingVisualUtils.CreatePart("NF_Prop", type, _root, Vector3.zero, Vector3.zero, scale, mat, !collider);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(_fwd, Vector3.up);
            return go;
        }

        /// <summary>Tahtın ardındaki kemere düşen dev gölge: kavuklu, dimdik, yüzsüz (saydam, yumuşak kenarlı üç leke).</summary>
        private void BuildWallShadow()
        {
            Texture2D tex = SoftTexture();
            AddShadowBlob(B(0f, 23.72f, 3.3f), 2.0f, 3.9f, tex);    // gövde + omuzlar
            AddShadowBlob(B(0f, 23.72f, 5.55f), 0.78f, 0.95f, tex); // baş
            AddShadowBlob(B(0f, 23.72f, 6.25f), 1.05f, 0.95f, tex); // kavuk
            SetWallShadow(0f, 0f);
        }

        private void AddShadowBlob(Vector3 pos, float width, float height, Texture2D tex)
        {
            Material m = CreateTransparentMaterial(false, tex);
            if (m == null) return;
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "NF_WallShadow";
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(_root, false);
            q.transform.position = pos;
            q.transform.rotation = Quaternion.LookRotation(_fwd, Vector3.up);
            q.transform.localScale = new Vector3(width, height, 1f) * _scale;
            MeshRenderer mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _shadowMats.Add(m);
        }

        /// <summary>Duvar gölgesini seconds içinde alpha'ya getirir (0 = yok, 1 = tam).</summary>
        public void SetWallShadow(float alpha, float seconds)
        {
            _shadowTarget = Mathf.Clamp01(alpha);
            if (seconds <= 0f)
            {
                _shadowAlpha = _shadowTarget;
                ApplyShadow();
                return;
            }
            _shadowSpeed = Mathf.Abs(_shadowTarget - _shadowAlpha) / seconds;
        }

        private void ApplyShadow()
        {
            for (int i = 0; i < _shadowMats.Count; i++)
            {
                if (_shadowMats[i] != null) _shadowMats[i].SetColor("_BaseColor", new Color(0.01f, 0f, 0.03f, 0.88f * _shadowAlpha));
            }
        }

        private void BuildBarrier()
        {
            // Kapıdan dışarı çıkılmaz; taht basamaklarına önden ve yandan çıkılır.
            GameObject go = new GameObject("NF_DoorBarrier");
            go.transform.SetParent(_root, false);
            go.transform.position = B(0f, -0.25f, 2f);
            go.transform.rotation = Quaternion.LookRotation(_fwd, Vector3.up);
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(3.6f, 4.2f, 0.3f) * _scale;
        }

        // ------------------------------------------------------------------
        // Işık
        // ------------------------------------------------------------------

        private void BuildLights()
        {
            // Batı (+x) pencerelerinden ay huzmeleri: salonun ortasına ve karşı sütunlara soğuk ışık havuzları.
            float[] ys = { 4f, 9f, 14f, 19.5f };
            Texture2D beamTex = BeamTexture();
            for (int i = 0; i < ys.Length; i++)
            {
                Vector3 from = B(6.4f, ys[i], 5.8f);
                Vector3 to = B(-1.6f, ys[i] - 1.2f, 0f);
                Vector3 dir = (to - from).normalized;
                GameObject go = new GameObject("NF_MoonShaft_" + i);
                go.transform.SetParent(_root, false);
                go.transform.position = from;
                go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = MoonColor;
                l.intensity = 5.5f;
                l.range = 16f * _scale;
                l.spotAngle = 44f;
                l.innerSpotAngle = 18f;
                l.shadows = i == 1 ? LightShadows.Soft : LightShadows.None;

                Material beam = CreateTransparentMaterial(true, beamTex);
                if (beam != null)
                {
                    float len = Vector3.Distance(from, to);
                    GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    b.name = "NF_MoonBeam_" + i;
                    Object.Destroy(b.GetComponent<Collider>());
                    b.transform.SetParent(_root, false);
                    b.transform.position = from + dir * (len * 0.5f);
                    b.transform.rotation = Quaternion.LookRotation(dir, _fwd);
                    b.transform.localScale = new Vector3(1.4f * _scale, 1.1f * _scale, len);
                    MeshRenderer mr = b.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = beam;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    beam.SetColor("_BaseColor", new Color(MoonColor.r, MoonColor.g, MoonColor.b, 0.05f));
                }
            }

            // Kubbe gözünden inen soğuk ışık: salonun ortası hep okunur.
            AddPoint("NF_Oculus", B(0f, 12f, 7.2f), new Color(0.62f, 0.58f, 0.95f), 2.2f, 13f, false);
            // Taht kemeri hafifçe seçilsin (gölge burada belirir).
            AddPoint("NF_ArchFill", B(0f, 20.2f, 5.2f), new Color(0.50f, 0.48f, 0.85f), 1.3f, 8f, false);

            // Alçak yer kandilleri (sıcak, titrek).
            foreach (Vector3 p in FloorLampPoints())
            {
                AddPoint("NF_Kandil", p + Vector3.up * 0.35f * _scale, FlameColor, 1.25f, 5f, true);
            }
        }

        private void AddPoint(string name, Vector3 pos, Color color, float intensity, float range, bool flicker)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range * _scale;
            l.shadows = LightShadows.None;
            if (flicker) _flames.Add(new Flicker { Light = l, Base = intensity, Seed = Random.value * 100f });
        }

        public void Tick(float time, float dt)
        {
            for (int i = 0; i < _flames.Count; i++)
            {
                Flicker f = _flames[i];
                if (f.Light == null) continue;
                float n = Mathf.PerlinNoise(f.Seed, time * 2.2f) * 0.6f + Mathf.PerlinNoise(f.Seed + 7.1f, time * 7.3f) * 0.4f;
                f.Light.intensity = f.Base * Mathf.Lerp(0.7f, 1.12f, n);
            }
            if (!Mathf.Approximately(_shadowAlpha, _shadowTarget))
            {
                _shadowAlpha = Mathf.MoveTowards(_shadowAlpha, _shadowTarget, _shadowSpeed * dt);
                ApplyShadow();
            }
        }

        // ------------------------------------------------------------------
        // Noktalar ve saklanma yerleri
        // ------------------------------------------------------------------

        private void DefinePoints()
        {
            PlayerStart = B(0f, 2.4f);
            ThroneFront = B(0f, 20.9f);
            SpiritRise = B(0f, 20.6f);

            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "sol" : "sağ";
                AddSpot("Kapı kanadının ardı (" + side + ")", B(s * 2.15f, 0.95f), B(s * 2.7f, 2.2f), 1.5f);
                AddSpot("Sütunun ardı (" + side + ")", B(s * 4.75f, 8.95f), B(s * 3.2f, 9.4f), 1.45f);
                AddSpot("Minderlerin arası (" + side + ")", B(s * 6.5f, 10.0f), B(s * 5.1f, 10.0f), 1.05f);
                AddSpot("Perdenin ardı (" + side + ")", B(s * 6.62f, 16.9f), B(s * 5.3f, 16.9f), 1.55f);
            }
            // Tahtın ardı: arkalığın sağ ucunun gerisi; kolun ucundan basamaklara doğru bakılır.
            AddSpot("Tahtın ardı", B(1.3f, 23.62f), B(0.6f, 20.9f), 0.8f + 0.95f, B(3.4f, 20.2f));

            Patrol.Add(B(0f, 4.5f));
            Patrol.Add(B(0f, 10f));
            Patrol.Add(B(0f, 15.5f));
            Patrol.Add(B(-2.4f, 7f));
            Patrol.Add(B(2.4f, 7f));
            Patrol.Add(B(-2.4f, 13.5f));
            Patrol.Add(B(2.4f, 13.5f));
            Patrol.Add(B(-5.4f, 6f));
            Patrol.Add(B(5.4f, 13.8f));
            Patrol.Add(B(0f, 20.6f));
        }

        private void AddSpot(string name, Vector3 pos, Vector3 approach, float eye, Vector3? lookAt = null)
        {
            Spots.Add(new HideSpot
            {
                Name = name, Pos = pos, Approach = approach, Eye = eye * _scale, LookAt = lookAt ?? approach
            });
        }

        /// <summary>Zeminin yüksekliği (taht platformu basamakları; başka her yer 0). Dünya Y'sine göre ofset.</summary>
        public float FloorHeight(Vector3 p)
        {
            Vector2 b = ToB(p);
            if (Mathf.Abs(b.x) > StepHalfWidth || b.y < Step0Y) return 0f;
            int k = Mathf.Clamp(Mathf.FloorToInt((b.y - Step0Y) / 0.4f) + 1, 1, 4);
            return 0.2f * k * _scale;
        }

        /// <summary>Noktayı salonun içine sıkıştırır (ruh duvardan çıkmasın).</summary>
        public Vector3 ClampInside(Vector3 p, float margin)
        {
            Vector2 b = ToB(p);
            b.x = Mathf.Clamp(b.x, -HalfWidth + margin, HalfWidth - margin);
            b.y = Mathf.Clamp(b.y, 0.3f + margin, Length - margin);
            Vector3 r = B(b.x, b.y);
            r.y = p.y;
            return r;
        }

        // ------------------------------------------------------------------
        // Saydam malzeme ve dokular
        // ------------------------------------------------------------------

        private static Texture2D _beamTex;
        private static Texture2D _softTex;

        private static Texture2D BeamTexture()
        {
            if (_beamTex != null) return _beamTex;
            const int n = 64;
            _beamTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            _beamTex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f;
                    float v = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u)), 1.6f) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 0.7f);
                    _beamTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            _beamTex.Apply();
            return _beamTex;
        }

        private static Texture2D SoftTexture()
        {
            if (_softTex != null) return _softTex;
            const int n = 64;
            _softTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            _softTex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f;
                    float v = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.55f, d));
                    _softTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            _softTex.Apply();
            return _softTex;
        }

        /// <summary>URP Unlit'ten saydam malzeme (additive = ışık sütunu, değilse alfa karışımlı gölge). Shader yoksa null.</summary>
        private static Material CreateTransparentMaterial(bool additive, Texture2D tex)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;
            Material m = new Material(sh);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0f));
            return m;
        }
    }
}
