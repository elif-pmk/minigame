using System.Collections.Generic;
using Game.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Düz renkli, düz gölgeli (flat-shaded) low-poly ağ kurucusu. Her üçgen kendi köşelerini taşır; normaller yüzeyden
    /// hesaplanır ve verilen merkezden dışarı bakacak şekilde sarım kendiliğinden düzeltilir (sarım hatası olmasın).
    /// Alt ağlar (submesh) ayrı malzemelerle çizilir: asker = cüppe / ten / koyu / süs / teçhizat / at.
    /// </summary>
    public class LowPolyBuilder
    {
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector3> _n = new List<Vector3>();
        private readonly List<int>[] _sub;

        public int VertexCount => _v.Count;

        public LowPolyBuilder(int submeshCount)
        {
            _sub = new List<int>[Mathf.Max(1, submeshCount)];
            for (int i = 0; i < _sub.Length; i++) _sub[i] = new List<int>();
        }

        /// <summary>Üçgen; normal "outward" yönüne bakacak şekilde sarım çevrilir.</summary>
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

        /// <summary>Üçgen; dışarı yön = yüz merkezi − cismin merkezi.</summary>
        public void TriC(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 solidCenter)
        {
            Vector3 fc = (a + b + c) / 3f;
            Tri(sub, a, b, c, fc - solidCenter);
        }

        public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Tri(sub, a, b, c, outward);
            Tri(sub, a, c, d, outward);
        }

        public void QuadC(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 solidCenter)
        {
            Vector3 fc = (a + b + c + d) * 0.25f;
            Quad(sub, a, b, c, d, fc - solidCenter);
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
            // indeks: x(-)=0..3, x(+)=4..7 ; y(-)= 0,1,4,5 ; z(-)= 0,2,4,6
            QuadC(sub, p[0], p[1], p[3], p[2], center); // -x
            QuadC(sub, p[4], p[5], p[7], p[6], center); // +x
            QuadC(sub, p[0], p[1], p[5], p[4], center); // -y
            QuadC(sub, p[2], p[3], p[7], p[6], center); // +y
            QuadC(sub, p[0], p[2], p[6], p[4], center); // -z
            QuadC(sub, p[1], p[3], p[7], p[5], center); // +z
        }

        public void Box(int sub, Vector3 center, Vector3 size)
        {
            Box(sub, center, size, Quaternion.identity);
        }

        /// <summary>
        /// Kesik koni / silindir / koni (rTop = 0). baseCenter: alt yüzün merkezi, eksen rot*up yönünde.
        /// </summary>
        public void Prism(int sub, Vector3 baseCenter, float rBottom, float rTop, float height, int sides, Quaternion rot,
            float yawOffsetDeg = 0f)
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
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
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

        public void Prism(int sub, Vector3 baseCenter, float rBottom, float rTop, float height, int sides)
        {
            Prism(sub, baseCenter, rBottom, rTop, height, sides, Quaternion.identity);
        }

        /// <summary>Sekiz yüzlü "taş" (baş, yaprak topağı): yarıçaplar eksen başına.</summary>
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
            // Keçe lif dokusu için kutu-izdüşümlü UV (dünya ölçekli; GPU instancing ile çizilen askerler de lifli görünsün)
            Vector2[] uv = new Vector2[_v.Count];
            float inv = 1f / Karakterler.FeltWorld.TileWorldSize;
            for (int i = 0; i < _v.Count; i++)
            {
                Vector3 p = _v[i];
                Vector3 n = _n[i];
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                Vector2 t = ax >= ay && ax >= az ? new Vector2(p.z, p.y) : (ay >= az ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y));
                uv[i] = t * inv;
            }
            m.uv = uv;
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>Malzeme önbelleği: aynı renge tek malzeme (GPU instancing açık; SRP Batcher da toplar).</summary>
    public static class BattlefieldMaterials
    {
        private static readonly Dictionary<long, Material> Cache = new Dictionary<long, Material>();
        private static Texture2D _softTex;

        public static Material Get(Color c, float smoothness = 0.15f, float metallic = 0f)
        {
            Color32 k = c;
            long key = ((long)k.r << 32) | ((long)k.g << 24) | ((long)k.b << 16)
                       | ((long)Mathf.RoundToInt(smoothness * 100f) << 8) | (long)Mathf.RoundToInt(metallic * 100f);
            Material m;
            if (Cache.TryGetValue(key, out m) && m != null) return m;
            m = Felt(TrainingVisualUtils.CreateMaterial(c, smoothness, metallic));
            Cache[key] = m;
            return m;
        }

        public static Material Emissive(Color c, Color emission)
        {
            return Felt(TrainingVisualUtils.CreateMaterial(c, 0.2f, 0f, emission));
        }

        /// <summary>
        /// Keçe diorama: her opak malzeme keçe kopyasıyla döner (mat, lifli, boyalı yün rengi). Instanced çizim (asker,
        /// ok, örtülü ölü) de aynı malzemeyi kullandığı için ek iş yok; instancing açık kalır.
        /// </summary>
        private static Material Felt(Material src)
        {
            Material f = Karakterler.FeltWorld.ConvertMaterial(src);
            if (f == null) f = src;
            f.enableInstancing = true;
            return f;
        }

        /// <summary>Sahne başında: önceki oturumun malzemelerini bırak, keçe önbelleğini sıfırla.</summary>
        public static void ResetForFeltScene()
        {
            Cache.Clear();
            Karakterler.FeltWorld.BeginScene();
        }

        /// <summary>Saydam, ışıksız malzeme (sis, duman): yumuşak yuvarlak doku ile.</summary>
        public static Material Soft(Color tint)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;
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
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            }
            _softTex.SetPixels(px);
            _softTex.Apply(false, true);
            return _softTex;
        }
    }
}
