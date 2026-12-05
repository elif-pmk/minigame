using UnityEngine;

namespace MiniGames.Karakterler
{
    public enum FeltAnimalMode
    {
        [InspectorName("Dur (Rest Pozu)")] None = 0,
        [InspectorName("Bekleme")] Idle = 1,
        [InspectorName("Yürüme")] Walk = 2,
        [InspectorName("Yem Yeme")] Eat = 3,
        [InspectorName("Sevinme")] Happy = 4,
        [InspectorName("Yatma")] Lying = 5,
        [InspectorName("Bitkin (baş yerde)")] Droop = 6,
    }

    /// <summary>
    /// Keçe at / tay rig'i (yandan görünüş: Body + ön bacak + arka bacak) için prosedürel hareketler.
    /// Rig'de baş solda (-X). Unity'de +Z dönüşü önden bakınca saat yönünün tersi: Body'ye + açı = burun aşağı.
    /// Bacaklar Hips'in çocuğu, gövde dönünce yerinde kalır; kalça inince (yatma) hepsi iner.
    ///
    /// Kod ile: <c>GetComponent&lt;FeltQuadrupedAnimator&gt;().Play(FeltAnimalMode.Eat);</c>
    /// </summary>
    [RequireComponent(typeof(FeltCharacterRig))]
    [DisallowMultipleComponent]
    public class FeltQuadrupedAnimator : MonoBehaviour
    {
        private const int Body = 0, Front = 1, Back = 2, Tail = 3, Count = 4;

        public FeltAnimalMode mode = FeltAnimalMode.Idle;
        [Range(0f, 3f)] public float speed = 1f;
        [Range(0f, 2f)] public float amplitude = 1f;
        public bool randomizePhase = true;
        [Range(0.01f, 1.5f)] public float transitionTime = 0.4f;

        [Tooltip("Yatma pozunda kalçanın inme miktarı (rig birimi). Rig aracı doldurur.")]
        public float lyingDrop = 0.6f;

        private FeltCharacterRig rig;
        private readonly Transform[] bones = new Transform[Count];
        private readonly Quaternion[] rest = new Quaternion[Count];
        private readonly float[] target = new float[Count];
        private readonly float[] applied = new float[Count];
        private readonly float[] from = new float[Count];
        private Vector3 hipsRest;
        private float bob, bobApplied, bobFrom;
        private FeltAnimalMode active;
        private float blend = 1f;
        private float time;
        private bool bound;

        public void Play(FeltAnimalMode m)
        {
            mode = m;
        }

        private void Awake()
        {
            Bind();
            if (randomizePhase) time = Random.value * 20f;
            active = mode;
        }

        private void OnDisable()
        {
            if (!bound) return;
            for (int i = 0; i < Count; i++)
            {
                if (bones[i] != null) bones[i].localRotation = rest[i];
                applied[i] = 0f;
            }
            if (rig != null && rig.hips != null) rig.hips.localPosition = hipsRest;
            bobApplied = 0f;
        }

        private void Bind()
        {
            if (bound) return;
            rig = GetComponent<FeltCharacterRig>();
            bones[Body] = rig.body;
            bones[Front] = rig.legRight.upper;   // legR = ön bacak
            bones[Back] = rig.legLeft.upper;     // legL = arka bacak
            bones[Tail] = FindChild(transform, "Tail");   // köpek: ayrı kuyruk parçası (yoksa boş)
            for (int i = 0; i < Count; i++) rest[i] = bones[i] != null ? bones[i].localRotation : Quaternion.identity;
            if (rig.hips != null) hipsRest = rig.hips.localPosition;
            bound = true;
        }

        private static Transform FindChild(Transform t, string name)
        {
            foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
            return null;
        }

        private void Update()
        {
            Bind();
            float dt = Time.deltaTime;
            time += dt * speed;

            if (mode != active)
            {
                System.Array.Copy(applied, from, Count);
                bobFrom = bobApplied;
                active = mode;
                blend = 0f;
            }

            Evaluate(active, time);
            blend = Mathf.MoveTowards(blend, 1f, dt / Mathf.Max(0.01f, transitionTime));
            float w = blend * blend * (3f - 2f * blend);
            float amp = active == FeltAnimalMode.Lying ? 1f : amplitude;   // yatma pozu tam uygulanır

            for (int i = 0; i < Count; i++)
            {
                applied[i] = Mathf.Lerp(from[i], target[i] * amp, w);
                if (bones[i] != null) bones[i].localRotation = rest[i] * Quaternion.Euler(0f, 0f, applied[i]);
            }
            bobApplied = Mathf.Lerp(bobFrom, bob * amp, w);
            if (rig.hips != null) rig.hips.localPosition = hipsRest + Vector3.up * bobApplied;
        }

        private void Evaluate(FeltAnimalMode m, float t)
        {
            System.Array.Clear(target, 0, Count);
            bob = 0f;
            // Kuyruk (varsa): bekleme ağır, yürürken orta, sevinçte hızlı sallanır; yatarken durgun
            float wag = m == FeltAnimalMode.Happy ? 16f : m == FeltAnimalMode.Walk ? 7f : m == FeltAnimalMode.Lying || m == FeltAnimalMode.None ? 0f : 2.2f;
            float amp = m == FeltAnimalMode.Happy ? 22f : m == FeltAnimalMode.Walk ? 12f : 8f;
            target[Tail] = Mathf.Sin(t * wag) * amp;
            switch (m)
            {
                case FeltAnimalMode.Idle:
                    // Hafif nefes ve ara sıra kuyruk/baş kıpırtısı hissi
                    target[Body] = Mathf.Sin(t * 0.9f) * 0.6f + Mathf.Max(0f, Mathf.Sin(t * 0.37f)) * 0.8f;
                    break;

                case FeltAnimalMode.Walk:
                {
                    // Yalnızca iki bacak görünüyor: ters fazda ama kaydırılmış salınım — bir uçta açılır,
                    // diğer uçta neredeyse paralel kalır (bacaklar V çizip çaprazlanmaz).
                    float ph = t * Mathf.PI * 2f * 0.85f;
                    float s = Mathf.Sin(ph);
                    target[Front] = -(8f + 14f * s);   // - = ön bacak başa doğru
                    target[Back] = 8f + 14f * s;       // + = arka bacak kuyruğa doğru
                    target[Body] = Mathf.Sin(ph * 2f) * 1.2f;
                    bob = Mathf.Abs(Mathf.Sin(ph)) * 0.025f;
                    break;
                }

                case FeltAnimalMode.Eat:
                    // Başını eğer ve çiğner
                    target[Body] = 7f + Mathf.Sin(t * 13f) * 0.8f;
                    break;

                case FeltAnimalMode.Happy:
                    // Sıçrar gibi zıplar ve başını sallar
                    target[Body] = Mathf.Sin(t * Mathf.PI * 4f) * 3.5f - 2f;
                    target[Front] = -Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 3f)) * 12f;
                    bob = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)) * 0.06f;
                    break;

                case FeltAnimalMode.Droop:
                    // Kâbus: başı yere eğik, ağır ve düzensiz nefes, ön bacak hafif bükük
                    target[Body] = 9f + Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1.5f)), 1.6f) * 1.4f;
                    target[Front] = -3f;
                    target[Back] = 2f;
                    bob = -0.03f;
                    break;

                case FeltAnimalMode.Lying:
                    // Bacaklar gövdenin altına kıvrılır, gövde samana iner
                    target[Front] = 88f;
                    target[Back] = 88f;
                    target[Body] = 1.5f + Mathf.Sin(t * 1.85f) * 0.4f;
                    bob = -lyingDrop;
                    break;
            }
        }
    }
}
