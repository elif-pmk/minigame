using System.Collections;
using Game.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.DivanCall
{
    /// <summary>
    /// Ağabeyin gölgesi: o uzaklaşırken yerde ayaklarından oyuncuya doğru bir an sekiz eklemli, ince "bacak" uzanır ve
    /// geri çekilir (Kabus 2'deki örümcek = ağabey motifi). Çok kısa ve belli belirsiz olsun diye: saydam koyu şeritler,
    /// yumuşak kenarlı, 1.5 sn'den kısa. Saydam shader yoksa koyu opak şeritlerle aynı hareket.
    /// </summary>
    public class DivanShadowLegs : MonoBehaviour
    {
        private const int LegCount = 8;
        private Transform[] _seg1 = new Transform[LegCount];
        private Transform[] _seg2 = new Transform[LegCount];
        private Transform[] _knee = new Transform[LegCount];
        private float[] _angle = new float[LegCount];
        private float[] _bend = new float[LegCount];
        private float[] _len1 = new float[LegCount];
        private float[] _len2 = new float[LegCount];
        private Material _mat;
        private Transform _pool;
        private bool _transparent;

        public static DivanShadowLegs Create(Transform parent)
        {
            GameObject go = new GameObject("ShadowLegs");
            go.transform.SetParent(parent, false);
            DivanShadowLegs legs = go.AddComponent<DivanShadowLegs>();
            legs.Build();
            go.SetActive(false);
            return legs;
        }

        private void Build()
        {
            _mat = DivanCallEnvironment.CreateTransparentMaterial(false, DivanCallEnvironment.SoftTexture());
            _transparent = _mat != null;
            if (_mat == null) _mat = TrainingVisualUtils.CreateMaterial(new Color(0.02f, 0.015f, 0.015f), 0f);

            _pool = MakeQuad("Pool", transform);
            for (int i = 0; i < LegCount; i++)
            {
                // Dördü sola, dördü sağa açılır; uçtakiler daha yana, ortadakiler oyuncuya daha dönük.
                int side = i < LegCount / 2 ? -1 : 1;
                int k = i % (LegCount / 2);
                _angle[i] = side * (10f + k * 15f);
                _bend[i] = side * (22f + k * 7f);
                _len1[i] = 1.1f + (k == 1 || k == 2 ? 0.45f : 0.1f);
                _len2[i] = 1.0f + (k == 1 || k == 2 ? 0.55f : 0.2f);

                Transform hip = new GameObject("Leg" + i).transform;
                hip.SetParent(transform, false);
                hip.localRotation = Quaternion.Euler(0f, _angle[i], 0f);
                _seg1[i] = MakeQuad("Seg1", hip);
                Transform knee = new GameObject("Knee").transform;
                knee.SetParent(hip, false);
                knee.localRotation = Quaternion.Euler(0f, _bend[i], 0f);
                _knee[i] = knee;
                _seg2[i] = MakeQuad("Seg2", knee);
            }
        }

        private Transform MakeQuad(string name, Transform parent)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // yüzü yukarı, zemine yatık
            MeshRenderer mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return q.transform;
        }

        /// <summary>Gölgeyi oynatır. owner: gölgenin bağlı olduğu figür (yürürken izlenir), toward: uzanılan nokta (oyuncu).</summary>
        public IEnumerator Play(Transform owner, Vector3 toward, float grow, float hold, float shrink)
        {
            gameObject.SetActive(true);
            float total = grow + hold + shrink;
            float t = 0f;
            while (t < total && owner != null)
            {
                t += Time.deltaTime;
                float k;
                if (t < grow) k = Mathf.SmoothStep(0f, 1f, t / grow);
                else if (t < grow + hold) k = 1f;
                else k = 1f - Mathf.SmoothStep(0f, 1f, (t - grow - hold) / shrink);
                Apply(owner, toward, k, t);
                yield return null;
            }
            gameObject.SetActive(false);
        }

        private void Apply(Transform owner, Vector3 toward, float k, float time)
        {
            Vector3 root = owner.position;
            Vector3 dir = toward - root;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = -owner.forward;
            transform.position = new Vector3(root.x, toward.y + 0.04f, root.z);
            transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            // Ağabeyin ayağının dibindeki koyu gölge havuzu
            _pool.localPosition = new Vector3(0f, 0f, 0.35f);
            _pool.localScale = new Vector3(0.75f, 1.3f * (0.6f + 0.4f * k), 1f);

            for (int i = 0; i < LegCount; i++)
            {
                // Bacaklar sırayla ve biraz titreyerek uzanır
                float delay = (i % 4) * 0.08f;
                float kk = Mathf.Clamp01((k - delay) / Mathf.Max(0.01f, 1f - delay));
                float twitch = Mathf.Sin(time * 11f + i * 1.7f) * 3f * kk;
                float l1 = _len1[i] * kk;
                float l2 = _len2[i] * Mathf.Clamp01(kk * 1.4f - 0.4f);
                Transform hip = _seg1[i].parent;
                hip.localRotation = Quaternion.Euler(0f, _angle[i] * (0.4f + 0.6f * kk) + twitch, 0f);
                _seg1[i].localPosition = new Vector3(0f, 0f, l1 * 0.5f);
                _seg1[i].localScale = new Vector3(0.07f, Mathf.Max(0.001f, l1), 1f);
                _knee[i].localPosition = new Vector3(0f, 0f, l1);
                _knee[i].localRotation = Quaternion.Euler(0f, _bend[i] - twitch * 0.5f, 0f);
                _seg2[i].localPosition = new Vector3(0f, 0f, l2 * 0.5f);
                _seg2[i].localScale = new Vector3(0.045f, Mathf.Max(0.001f, l2), 1f);
            }

            if (_transparent)
            {
                _mat.SetColor("_BaseColor", new Color(0.02f, 0.012f, 0.012f, 0.62f * Mathf.Clamp01(k * 1.5f)));
            }
        }
    }
}
