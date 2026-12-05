using System.Collections.Generic;
using Game.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.NightmareEscape
{
    /// <summary>
    /// Kâbus için küçük, düz gölgeli (flat-shaded) low-poly ağ kurucusu ve malzeme yardımcıları.
    /// Her üçgen kendi köşelerini taşır; sarım verilen "dışarı" yönüne göre kendiliğinden düzeltilir.
    /// Kaba küp/küre ilkelleri yerine kesik koni, prizma ve sivri kemer parçalarıyla daha bilinçli siluetler kurulur.
    /// </summary>
    public class EscapeMeshBuilder
    {
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector3> _n = new List<Vector3>();
        private readonly List<int>[] _sub;

        public EscapeMeshBuilder(int submeshCount = 1)
        {
            _sub = new List<int>[Mathf.Max(1, submeshCount)];
            for (int i = 0; i < _sub.Length; i++) _sub[i] = new List<int>();
        }

        public void Tri(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(n, outward) < 0f)
            {
                Vector3 t = b;
                b = c;
                c = t;
                n = -n;
            }
            n.Normalize();
            int i0 = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c);
            _n.Add(n); _n.Add(n); _n.Add(n);
            List<int> s = _sub[Mathf.Clamp(sub, 0, _sub.Length - 1)];
            s.Add(i0); s.Add(i0 + 1); s.Add(i0 + 2);
        }

        public void TriC(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 solidCenter)
        {
            Tri(sub, a, b, c, (a + b + c) / 3f - solidCenter);
        }

        public void QuadC(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 solidCenter)
        {
            Vector3 fc = (a + b + c + d) * 0.25f;
            Tri(sub, a, b, c, fc - solidCenter);
            Tri(sub, a, c, d, fc - solidCenter);
        }

        public void Box(int sub, Vector3 center, Vector3 size, Quaternion rot)
        {
            Vector3 h = size * 0.5f;
            Vector3[] p = new Vector3[8];
            int k = 0;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        p[k++] = center + rot * new Vector3(h.x * x, h.y * y, h.z * z);
            QuadC(sub, p[0], p[1], p[3], p[2], center);
            QuadC(sub, p[4], p[5], p[7], p[6], center);
            QuadC(sub, p[0], p[1], p[5], p[4], center);
            QuadC(sub, p[2], p[3], p[7], p[6], center);
            QuadC(sub, p[0], p[2], p[6], p[4], center);
            QuadC(sub, p[1], p[3], p[7], p[5], center);
        }

        public void Box(int sub, Vector3 center, Vector3 size)
        {
            Box(sub, center, size, Quaternion.identity);
        }

        /// <summary>Kesik koni / prizma / koni (rTop = 0). Eksen rot * up yönünde, baseCenter alt yüzün merkezi.</summary>
        public void Prism(int sub, Vector3 baseCenter, float rBottom, float rTop, float height, int sides, Quaternion rot,
            float yawOffsetDeg = 0f, float squashZ = 1f)
        {
            sides = Mathf.Max(3, sides);
            Vector3 up = rot * Vector3.up;
            Vector3 topCenter = baseCenter + up * height;
            Vector3 mid = (baseCenter + topCenter) * 0.5f;
            Vector3[] bot = new Vector3[sides];
            Vector3[] top = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f + yawOffsetDeg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a) * squashZ);
                bot[i] = baseCenter + rot * (dir * rBottom);
                top[i] = topCenter + rot * (dir * rTop);
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                if (rTop < 0.0001f)
                {
                    TriC(sub, bot[i], bot[j], topCenter, mid);
                }
                else
                {
                    QuadC(sub, bot[i], bot[j], top[j], top[i], mid);
                    Tri(sub, top[i], top[j], topCenter, up);
                }
                if (rBottom > 0.0001f) Tri(sub, bot[i], bot[j], baseCenter, -up);
            }
        }

        /// <summary>İki nokta arasında uzanan, uçlara doğru incelen uzuv (kol, parmak, kemik).</summary>
        public void Limb(int sub, Vector3 from, Vector3 to, float rFrom, float rTo, int sides = 5)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.0001f) return;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, d / len);
            Prism(sub, from, rFrom, rTo, len, sides, rot);
        }

        /// <summary>Sekiz yüzlü taş / maske çekirdeği.</summary>
        public void Octa(int sub, Vector3 c, Vector3 r)
        {
            Vector3 px = c + new Vector3(r.x, 0f, 0f), nx = c - new Vector3(r.x, 0f, 0f);
            Vector3 py = c + new Vector3(0f, r.y, 0f), ny = c - new Vector3(0f, r.y, 0f);
            Vector3 pz = c + new Vector3(0f, 0f, r.z), nz = c - new Vector3(0f, 0f, r.z);
            TriC(sub, px, py, pz, c); TriC(sub, pz, py, nx, c); TriC(sub, nx, py, nz, c); TriC(sub, nz, py, px, c);
            TriC(sub, px, pz, ny, c); TriC(sub, pz, nx, ny, c); TriC(sub, nx, nz, ny, c); TriC(sub, nz, px, ny, c);
        }

        public Mesh Build(string name)
        {
            Mesh m = new Mesh { name = name };
            if (_v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.subMeshCount = _sub.Length;
            for (int i = 0; i < _sub.Length; i++) m.SetTriangles(_sub[i], i, false);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Ağı kurup verilen ebeveynin altına (yerel uzayda) bir nesne olarak ekler.</summary>
        public GameObject Spawn(string name, Transform parent, params Material[] mats)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Build(name + "_Mesh");
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            return go;
        }
    }

    /// <summary>Malzeme önbelleği ve saydam/ışıksız yardımcılar.</summary>
    public static class EscapeMaterials
    {
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static Texture2D _softTex;

        public static Material Lit(Color c, float smoothness = 0.12f, float metallic = 0f)
        {
            string key = "L" + ColorUtility.ToHtmlStringRGB(c) + "_" + Mathf.RoundToInt(smoothness * 100f) + "_" + Mathf.RoundToInt(metallic * 100f);
            if (Cache.TryGetValue(key, out Material m) && m != null) return m;
            m = TrainingVisualUtils.CreateMaterial(c, smoothness, metallic);
            Cache[key] = m;
            return m;
        }

        public static Material Glow(Color c, Color emission)
        {
            string key = "G" + ColorUtility.ToHtmlStringRGB(c) + "_" + emission.r.ToString("F2") + "_" + emission.g.ToString("F2") + "_" + emission.b.ToString("F2");
            if (Cache.TryGetValue(key, out Material m) && m != null) return m;
            m = TrainingVisualUtils.CreateMaterial(c, 0.2f, 0f, emission);
            Cache[key] = m;
            return m;
        }

        /// <summary>Işıksız, opak (göz boşlukları, kör karanlık). Yoksa çok koyu Lit.</summary>
        public static Material Unlit(Color c)
        {
            string key = "U" + ColorUtility.ToHtmlStringRGB(c);
            if (Cache.TryGetValue(key, out Material m) && m != null) return m;
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh != null)
            {
                m = new Material(sh);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            }
            else
            {
                m = TrainingVisualUtils.CreateMaterial(c, 0f);
            }
            Cache[key] = m;
            return m;
        }

        /// <summary>Saydam, ışıksız yumuşak leke (toz, kül, gölge). Her çağrıda yeni malzeme (renk ayrı ayrı solabilsin).</summary>
        public static Material Soft(Color tint)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return TrainingVisualUtils.CreateMaterial(new Color(tint.r, tint.g, tint.b, 1f), 0f);
            Material m = new Material(sh);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", SoftTexture());
            m.SetColor("_BaseColor", tint);
            return m;
        }

        public static Texture2D SoftTexture()
        {
            if (_softTex != null) return _softTex;
            const int s = 64;
            _softTex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            _softTex.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x + 0.5f) / s * 2f - 1f;
                    float dy = (y + 0.5f) / s * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            }
            _softTex.SetPixels(px);
            _softTex.Apply(false, true);
            return _softTex;
        }

        /// <summary>Gölge atmayan, sadece görüntü olan bir parça (ışık sızıntısı, toz).</summary>
        public static void NoShadows(GameObject go)
        {
            if (go == null) return;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }
    }
}
