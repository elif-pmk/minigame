using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.BoarChase
{
    /// <summary>
    /// Av ormanı için düz gölgeli (flat-shaded) low-poly ağlar — Unity'nin pürüzsüz küre / silindir / kapsül
    /// primitive'leri yerine, Yalın'ın mekânlarındaki gibi yüzeyleri belli, dönem renkli basit biçimler.
    /// Boyutlar Unity primitive'leriyle aynıdır (eski ölçek değerleri aynen kullanılabilsin):
    ///  Blob/Rock = çap 1 (küre gibi), Prism/Trunk/Capsule = yükseklik 2 (-1..1), çap 1, Cone/Pyramid = taban y=0 çap 1, tepe y=1.
    /// Ağlar türe ve varyanta göre önbelleğe alınır (aynı ağ yüzlerce ağaçta paylaşılır).
    /// </summary>
    public static class ForestLowPoly
    {
        public enum Shape
        {
            Blob,      // küre yerine: hafif pürüzlü, 8 yüzlü
            Rock,      // daha pürüzlü, altı düz kaya
            Prism,     // silindir yerine: 7 yüzlü
            Trunk,     // dibi hafif genişleyen, yukarı incelen gövde
            Capsule,   // kapsül yerine
            Cone,      // çam katmanı / kulak / diş
            Pyramid    // dört yüzlü çatı
        }

        public const int Variants = 4;

        private static readonly Dictionary<int, Mesh> Cache = new Dictionary<int, Mesh>();

        /// <summary>Unity primitive'i yerine low-poly parça (çarpıştırıcı yok, gölge açık).</summary>
        public static GameObject Part(string name, Shape shape, int variant, Transform parent,
            Vector3 localPosition, Vector3 localEulerAngles, Vector3 localScale, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localEulerAngles = localEulerAngles;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = Get(shape, variant);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        public static Mesh Get(Shape shape, int variant)
        {
            variant = Mathf.Abs(variant) % Variants;
            int key = (int)shape * 16 + variant;
            if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            Mesh m;
            switch (shape)
            {
                case Shape.Rock: m = BuildRock(variant); break;
                case Shape.Prism: m = Lathe("LP_Prism", new[] { V(0f, -1f), V(0.5f, -1f), V(0.5f, 1f), V(0f, 1f) }, 7, 0f, variant); break;
                case Shape.Trunk:
                    m = Lathe("LP_Trunk", new[] { V(0f, -1f), V(0.62f, -1f), V(0.5f, -0.82f), V(0.42f, 0.2f), V(0.3f, 1f), V(0f, 1f) }, 7, 0.025f, variant);
                    break;
                case Shape.Capsule:
                    m = Lathe("LP_Capsule", new[]
                    {
                        V(0f, -1f), V(0.35f, -0.85f), V(0.5f, -0.5f), V(0.5f, 0.5f), V(0.35f, 0.85f), V(0f, 1f)
                    }, 8, 0f, variant);
                    break;
                case Shape.Cone: m = Lathe("LP_Cone", new[] { V(0f, 0f), V(0.5f, 0f), V(0f, 1f) }, 7, 0.04f, variant); break;
                case Shape.Pyramid: m = Lathe("LP_Pyramid", new[] { V(0f, 0f), V(0.707f, 0f), V(0f, 1f) }, 4, 0f, variant, 45f); break;
                default: m = Lathe("LP_Blob", SphereProfile(), 8, 0.05f, variant); break;
            }
            Cache[key] = m;
            return m;
        }

        private static Vector2 V(float r, float y)
        {
            return new Vector2(r, y);
        }

        private static Vector2[] SphereProfile()
        {
            float[] lat = { -90f, -52f, -16f, 20f, 56f, 90f };
            Vector2[] p = new Vector2[lat.Length];
            for (int i = 0; i < lat.Length; i++)
            {
                float a = lat[i] * Mathf.Deg2Rad;
                p[i] = new Vector2(Mathf.Abs(lat[i]) >= 89f ? 0f : 0.5f * Mathf.Cos(a), 0.5f * Mathf.Sin(a));
            }
            return p;
        }

        private static Mesh BuildRock(int variant)
        {
            Mesh m = Lathe("LP_Rock", SphereProfile(), 7, 0.11f, variant + 11);
            // Altı düz (zemine oturur)
            Vector3[] v = m.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                if (v[i].y < -0.28f) v[i].y = -0.28f;
            }
            m.vertices = v;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Profil (r, y) çizgisini Y ekseni etrafında döndürür; her üçgen kendi köşelerine sahiptir (düz gölge).
        /// jitter: halka köşelerine tohumlu küçük sapma (organik yüzler; aynı köşe iki yüzde de aynı kayar, çatlak olmaz).
        /// </summary>
        private static Mesh Lathe(string name, Vector2[] profile, int sides, float jitter, int seed, float angleOffsetDeg = 0f)
        {
            System.Random rng = new System.Random(1000 + seed * 7919 + sides * 31 + profile.Length);
            int rings = profile.Length;
            Vector3[,] grid = new Vector3[rings, sides];
            float off = angleOffsetDeg * Mathf.Deg2Rad;
            for (int i = 0; i < rings; i++)
            {
                float r = profile[i].x;
                float y = profile[i].y;
                if (r <= 0.0001f)
                {
                    Vector3 pole = new Vector3(0f, y, 0f);
                    if (jitter > 0f && i > 0 && i < rings - 1) pole += RandomVec(rng) * jitter;
                    if (jitter > 0f && i == rings - 1 && profile[0].x > 0f) pole += new Vector3(RandomSigned(rng), 0f, RandomSigned(rng)) * jitter;
                    for (int j = 0; j < sides; j++) grid[i, j] = pole;
                    continue;
                }
                for (int j = 0; j < sides; j++)
                {
                    float a = off + j * Mathf.PI * 2f / sides;
                    Vector3 p = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    if (jitter > 0f)
                    {
                        Vector3 j3 = RandomVec(rng) * jitter;
                        // Düz taban/kapak halkaları yüksekliğini korur
                        bool flatCap = (i > 0 && Mathf.Approximately(profile[i - 1].y, y) && profile[i - 1].x <= 0.0001f)
                                       || (i < rings - 1 && Mathf.Approximately(profile[i + 1].y, y) && profile[i + 1].x <= 0.0001f);
                        if (flatCap) j3.y = 0f;
                        p += j3;
                    }
                    grid[i, j] = p;
                }
            }

            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();
            for (int i = 0; i < rings - 1; i++)
            {
                Vector2 p0 = profile[i];
                Vector2 p1 = profile[i + 1];
                Vector2 n2 = new Vector2(p1.y - p0.y, -(p1.x - p0.x)); // profilin dışa bakan normali (r, y)
                for (int j = 0; j < sides; j++)
                {
                    int jn = (j + 1) % sides;
                    Vector3 a = grid[i, j];
                    Vector3 b = grid[i, jn];
                    Vector3 c = grid[i + 1, jn];
                    Vector3 d = grid[i + 1, j];
                    float am = off + (j + 0.5f) * Mathf.PI * 2f / sides;
                    Vector3 expected = new Vector3(n2.x * Mathf.Cos(am), n2.y, n2.x * Mathf.Sin(am));
                    if (p0.x > 0.0001f) AddTri(verts, tris, a, b, c, expected);
                    if (p1.x > 0.0001f) AddTri(verts, tris, a, c, d, expected);
                }
            }

            Mesh m = new Mesh();
            m.name = name;
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static void AddTri(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 expected)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) return;
            if (Vector3.Dot(n, expected) < 0f)
            {
                Vector3 t = b;
                b = c;
                c = t;
            }
            int s = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            tris.Add(s);
            tris.Add(s + 1);
            tris.Add(s + 2);
        }

        private static float RandomSigned(System.Random rng)
        {
            return (float)rng.NextDouble() * 2f - 1f;
        }

        private static Vector3 RandomVec(System.Random rng)
        {
            return new Vector3(RandomSigned(rng), RandomSigned(rng), RandomSigned(rng));
        }
    }
}
