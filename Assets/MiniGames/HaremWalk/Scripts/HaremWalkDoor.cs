using Game.Core;
using UnityEngine;

namespace MiniGames.HaremWalk
{
    /// <summary>
    /// Düz bir duvara "takılan" açılabilir kapı (mekânda kapı nesnesi olmayan yerler için: bahçe kapısı,
    /// şehzadenin odası kapısı). Duvar yüzünün 2.5 cm önüne kurulur; çini kuşaklar 2 cm taştığı için hiçbir yüz
    /// duvarla aynı düzlemde kalmaz (z-fighting yok). Kapının arkasında, açılınca görünen ışıklı bir "iç" yüzey vardır
    /// (bahçe için gün ışığı, oda için kandil ışığı). Collider'ı yoktur; duvar zaten geçişi kapatır.
    /// </summary>
    public class HaremWalkDoor : MonoBehaviour
    {
        public const float Width = 1.2f;
        public const float Height = 2.36f;

        private Transform _hinge;
        private Light _spill;
        private float _angle;
        private float _target;
        private float _speed = 90f;
        private float _spillMax = 2.2f;

        /// <summary>Kapının ortasının biraz önündeki nokta (zemin hizası, dünya).</summary>
        public Vector3 FrontPoint(float distance)
        {
            return transform.position + transform.forward * distance;
        }

        public Vector3 Center => transform.position + Vector3.up * (Height * 0.5f) + transform.forward * 0.06f;

        /// <param name="wallPoint">Duvar yüzündeki nokta (zemin hizasında).</param>
        /// <param name="outward">Duvardan koridora doğru yatay normal.</param>
        public static HaremWalkDoor Create(string name, Vector3 wallPoint, Vector3 outward, Material wood, Material frame,
            Material metal, Color insideColor, Color spillColor, float spillIntensity, Transform parent)
        {
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector3.forward;

            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = wallPoint;
            root.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);

            HaremWalkDoor door = root.AddComponent<HaremWalkDoor>();
            door._spillMax = spillIntensity;
            insideColor = Naturalize(insideColor);
            spillColor = Naturalize(spillColor);
            door.Build(wood, frame, metal, insideColor, spillColor);
            return door;
        }

        private void Build(Material wood, Material frame, Material metal, Color insideColor, Color spillColor)
        {
            Transform t = transform;
            const float w = Width;
            const float h = Height;

            // Açılınca görünen iç (ışık yayan, gölgesiz) — duvar yüzünden 2.5–3 cm önde, kuşakların da önünde
            Material inside = MakeGlow(insideColor);
            TrainingVisualUtils.CreatePart("Inside", PrimitiveType.Cube, t,
                new Vector3(0f, h * 0.5f + 0.02f, 0.0275f), Vector3.zero, new Vector3(w + 0.02f, h + 0.04f, 0.005f), inside);

            // Söve (taş çerçeve): 2.5–11.5 cm
            float jambX = w * 0.5f + 0.07f;
            TrainingVisualUtils.CreatePart("Jamb_L", PrimitiveType.Cube, t,
                new Vector3(-jambX, (h + 0.12f) * 0.5f, 0.07f), Vector3.zero, new Vector3(0.12f, h + 0.12f, 0.09f), frame);
            TrainingVisualUtils.CreatePart("Jamb_R", PrimitiveType.Cube, t,
                new Vector3(jambX, (h + 0.12f) * 0.5f, 0.07f), Vector3.zero, new Vector3(0.12f, h + 0.12f, 0.09f), frame);
            TrainingVisualUtils.CreatePart("Lintel", PrimitiveType.Cube, t,
                new Vector3(0f, h + 0.12f, 0.072f), Vector3.zero, new Vector3(w + 0.38f, 0.16f, 0.094f), frame);
            // Kemer alınlığı: üstte sivri hatlı iki eğik taş + ortada maden süs
            TrainingVisualUtils.CreatePart("Arch_L", PrimitiveType.Cube, t,
                new Vector3(-0.34f, h + 0.36f, 0.06f), new Vector3(0f, 0f, -28f), new Vector3(0.78f, 0.11f, 0.07f), frame);
            TrainingVisualUtils.CreatePart("Arch_R", PrimitiveType.Cube, t,
                new Vector3(0.34f, h + 0.36f, 0.06f), new Vector3(0f, 0f, 28f), new Vector3(0.78f, 0.11f, 0.07f), frame);
            TrainingVisualUtils.CreatePart("Finial", PrimitiveType.Sphere, t,
                new Vector3(0f, h + 0.58f, 0.07f), Vector3.zero, new Vector3(0.1f, 0.1f, 0.06f), metal);
            // Eşik taşı
            TrainingVisualUtils.CreatePart("Threshold", PrimitiveType.Cube, t,
                new Vector3(0f, 0.04f, 0.2f), Vector3.zero, new Vector3(w + 0.36f, 0.06f, 0.36f), frame);

            // Kanat: sol kenardaki menteşe pivotundan döner (3.5–9.5 cm)
            GameObject hinge = new GameObject("Hinge");
            hinge.transform.SetParent(t, false);
            hinge.transform.localPosition = new Vector3(-w * 0.5f, 0f, 0.065f);
            _hinge = hinge.transform;

            TrainingVisualUtils.CreatePart("Leaf", PrimitiveType.Cube, _hinge,
                new Vector3(w * 0.5f, 0.08f + (h - 0.06f) * 0.5f, 0f), Vector3.zero, new Vector3(w - 0.02f, h - 0.06f, 0.06f), wood);
            // Keçe kanat: iki yüzde kenardan içeride krem iplikle çevre dikişi (menteşeyle birlikte döner)
            MiniGames.Karakterler.FeltWorld.StitchBuilder seam = new MiniGames.Karakterler.FeltWorld.StitchBuilder(0.03f, 0.022f, 0.007f);
            Vector3 leafC = new Vector3(w * 0.5f, 0.08f + (h - 0.06f) * 0.5f, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 n = new Vector3(0f, 0f, side);
                seam.Rect(leafC + n * 0.031f, Vector3.right, Vector3.up, n, w - 0.02f, h - 0.06f, 0.07f);
            }
            seam.Build("Kece_Dikis_Kanat", _hinge, new Color(0.93f, 0.87f, 0.74f));
            // Çakma demir kuşaklar, çiviler, halka tokmak (kanadın ön yüzünde, 0.6 cm önde)
            for (int i = 0; i < 3; i++)
            {
                float y = 0.42f + i * 0.78f;
                TrainingVisualUtils.CreatePart("Strap_" + i, PrimitiveType.Cube, _hinge,
                    new Vector3(w * 0.5f, y, 0.037f), Vector3.zero, new Vector3(w - 0.12f, 0.05f, 0.012f), metal);
                for (int k = 0; k < 4; k++)
                {
                    TrainingVisualUtils.CreatePart("Stud", PrimitiveType.Sphere, _hinge,
                        new Vector3(0.14f + k * (w - 0.28f) / 3f, y, 0.045f), Vector3.zero, Vector3.one * 0.032f, metal);
                }
            }
            TrainingVisualUtils.CreatePart("RingPlate", PrimitiveType.Cylinder, _hinge,
                new Vector3(w - 0.16f, 1.05f, 0.037f), new Vector3(90f, 0f, 0f), new Vector3(0.11f, 0.006f, 0.11f), metal);
            TrainingVisualUtils.CreatePart("Ring", PrimitiveType.Sphere, _hinge,
                new Vector3(w - 0.16f, 0.98f, 0.055f), Vector3.zero, new Vector3(0.09f, 0.11f, 0.03f), metal);

            // Açılınca dışarı vuran ışık (gölgesiz)
            GameObject lightGo = new GameObject("Spill");
            lightGo.transform.SetParent(t, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.4f, 0.55f);
            _spill = lightGo.AddComponent<Light>();
            _spill.type = LightType.Point;
            _spill.color = spillColor;
            _spill.range = 4.5f;
            _spill.intensity = 0f;
            _spill.shadows = LightShadows.None;
        }

        /// <summary>
        /// Çağıranların verdiği soğuk/mavimsi değerleri sıcak, sıva-ahşap tonuna çeker: mavi kanal kırmızının
        /// altına indirilir, renk sıcak bir sıva tonuna doğru karıştırılır (gökyüzü mavisi duvar olmaz).
        /// </summary>
        private static Color Naturalize(Color c)
        {
            c.b = Mathf.Min(c.b, c.r * 0.82f);
            c.g = Mathf.Min(c.g, c.r * 0.97f);
            Color warm = new Color(0.86f, 0.66f, 0.44f, 1f);
            Color o = Color.Lerp(c, warm, 0.3f);
            o.a = 1f;
            return o;
        }

        /// <summary>
        /// Kapının ardındaki loş geçit: perspektifli kısa koridor görüntüsü (sıva duvarlar, ahşap tavan, taş zemin;
        /// ortada uzaktaki sıcak ışıklı ucu, kenarlara ve uzağa doğru karanlığa söner).
        /// </summary>
        private static Texture2D MakePassageTexture(Color light)
        {
            const int W = 48, H = 96;
            Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color plaster = new Color(0.62f, 0.50f, 0.37f);
            Color wood = new Color(0.34f, 0.22f, 0.13f);
            Color stone = new Color(0.42f, 0.36f, 0.29f);
            Color back = Color.Lerp(light, new Color(0.7f, 0.5f, 0.32f), 0.35f) * 0.62f;
            const float bx0 = 0.31f, bx1 = 0.69f, by0 = 0.26f, by1 = 0.74f;
            Color[] px = new Color[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    Color c;
                    float depth;   // 0 = kapıya yakın, 1 = en uzak
                    if (u >= bx0 && u <= bx1 && v >= by0 && v <= by1)
                    {
                        float ru = (u - 0.5f) / (bx1 - bx0) * 2f, rv = (v - 0.5f) / (by1 - by0) * 2f;
                        float glow = Mathf.Clamp01(1f - (ru * ru + rv * rv) * 0.45f);
                        c = back * (0.45f + 0.55f * glow);
                    }
                    else
                    {
                        // Dış çerçeveden iç dikdörtgene: hangi yüzeyde olduğunu köşegenler belirler
                        float dx = u < bx0 ? (bx0 - u) / bx0 : (u > bx1 ? (u - bx1) / (1f - bx1) : 0f);
                        float dy = v < by0 ? (by0 - v) / by0 : (v > by1 ? (v - by1) / (1f - by1) : 0f);
                        bool side = dx > dy;
                        float edge = Mathf.Max(dx, dy);   // 1 = kapı ağzı, 0 = uzak uç
                        depth = 1f - edge;
                        Color baseC = side ? plaster : (v > 0.5f ? wood : stone);
                        if (!side && v < 0.5f) baseC = stone;
                        float fall = Mathf.Lerp(0.95f, 0.18f, depth * depth);
                        c = baseC * fall + light * (0.10f * (1f - depth));
                    }
                    c.a = 1f;
                    px[y * W + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Material MakeGlow(Color c)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return TrainingVisualUtils.CreateMaterial(c, 0.1f, 0f, c);
            Material m = new Material(unlit);
            Texture2D tex = MakePassageTexture(c);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            return m;
        }

        /// <summary>Kanadı hemen verilen açıya getirir (0 = kapalı, pozitif = koridora doğru açık).</summary>
        public void SetOpenImmediate(float degrees)
        {
            _angle = _target = degrees;
            Apply();
        }

        /// <summary>Kanadı verilen açıya yumuşakça döndürür.</summary>
        public void SwingTo(float degrees, float seconds)
        {
            _target = degrees;
            _speed = Mathf.Abs(_target - _angle) / Mathf.Max(0.05f, seconds);
        }

        public bool IsMoving => !Mathf.Approximately(_angle, _target);

        private void Update()
        {
            if (Mathf.Approximately(_angle, _target)) return;
            _angle = Mathf.MoveTowards(_angle, _target, _speed * Time.deltaTime);
            Apply();
        }

        private void Apply()
        {
            // Unity'de Y ekseninde negatif dönüş kanadın serbest ucunu +z'ye (koridora) getirir.
            if (_hinge != null) _hinge.localRotation = Quaternion.Euler(0f, -_angle, 0f);
            if (_spill != null) _spill.intensity = _spillMax * Mathf.Clamp01(_angle / 60f);
        }
    }
}
