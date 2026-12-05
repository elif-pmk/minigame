using UnityEngine;

namespace MiniGames.Karakterler
{
    public enum FeltAnimMode
    {
        [InspectorName("Dur (Rest Pozu)")] None = 0,
        [InspectorName("Bekleme")] Idle = 1,
        [InspectorName("Yürüme")] Walk = 2,
        [InspectorName("El Sallama")] Wave = 3,
        [InspectorName("Konuşma / Jest")] Talk = 4,
    }

    /// <summary>
    /// Keçe karakter rig'i için basit prosedürel hareketler (bekleme, yürüme, el sallama, konuşma).
    /// Sadece kemiklerin Z dönüşünü rest pozuna göre değiştirir; uzuvlar hiyerarşik olduğu için
    /// üst kol dönünce ön kol, uyluk dönünce baldır/ayak da birlikte hareket eder.
    ///
    /// Kod ile: <c>GetComponent&lt;FeltCharacterAnimator&gt;().Play(FeltAnimMode.Wave);</c>
    /// Animation penceresiyle kendi klibini yapmak istersen bu bileşeni devre dışı bırak.
    /// </summary>
    [RequireComponent(typeof(FeltCharacterRig))]
    [DisallowMultipleComponent]
    public class FeltCharacterAnimator : MonoBehaviour
    {
        private enum Slot
        {
            Body, Head,
            UpperArmR, LowerArmR, UpperArmL, LowerArmL,
            ThighR, ShinR, FootR, ThighL, ShinL, FootL,
            Count
        }

        [Tooltip("Oynatılan hareket.")]
        public FeltAnimMode mode = FeltAnimMode.Idle;

        [Range(0f, 3f)] public float speed = 1f;
        [Range(0f, 2f)] public float amplitude = 1f;

        [Tooltip("El sallarken sağ eli (karakterin kendi sağı) kullan.")]
        public bool waveWithRightHand = true;

        [Tooltip("Aynı sahnedeki karakterler senkron hareket etmesin diye başlangıç fazını rastgele seç.")]
        public bool randomizePhase = true;

        [Tooltip("Hareketler arası geçiş süresi (sn).")]
        [Range(0.01f, 1.5f)] public float transitionTime = 0.35f;

        private FeltCharacterRig rig;
        private readonly Transform[] bones = new Transform[(int)Slot.Count];
        private readonly Quaternion[] restRotations = new Quaternion[(int)Slot.Count];
        private readonly float[] target = new float[(int)Slot.Count];
        private readonly float[] applied = new float[(int)Slot.Count];
        private readonly float[] blendFrom = new float[(int)Slot.Count];
        private Vector3 hipsRestPosition;
        private float appliedBob, blendFromBob;
        private FeltAnimMode activeMode;
        private float blend = 1f;
        private float time;
        private bool bound;

        public void Play(FeltAnimMode newMode)
        {
            mode = newMode;
        }

        private void Awake()
        {
            Bind();
            if (randomizePhase) time = Random.value * 20f;
            activeMode = mode;
        }

        private void OnDisable()
        {
            RestorePose();
        }

        private void Bind()
        {
            if (bound) return;
            rig = GetComponent<FeltCharacterRig>();
            bones[(int)Slot.Body] = rig.body;
            bones[(int)Slot.Head] = rig.head;
            bones[(int)Slot.UpperArmR] = rig.armRight.upper;
            bones[(int)Slot.LowerArmR] = rig.armRight.lower;
            bones[(int)Slot.UpperArmL] = rig.armLeft.upper;
            bones[(int)Slot.LowerArmL] = rig.armLeft.lower;
            bones[(int)Slot.ThighR] = rig.legRight.upper;
            bones[(int)Slot.ShinR] = rig.legRight.lower;
            bones[(int)Slot.FootR] = rig.legRight.end;
            bones[(int)Slot.ThighL] = rig.legLeft.upper;
            bones[(int)Slot.ShinL] = rig.legLeft.lower;
            bones[(int)Slot.FootL] = rig.legLeft.end;
            for (int i = 0; i < bones.Length; i++)
            {
                restRotations[i] = bones[i] != null ? bones[i].localRotation : Quaternion.identity;
            }
            if (rig.hips != null) hipsRestPosition = rig.hips.localPosition;
            bound = true;
        }

        private void RestorePose()
        {
            if (!bound) return;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null) bones[i].localRotation = restRotations[i];
                applied[i] = 0f;
            }
            if (rig != null && rig.hips != null) rig.hips.localPosition = hipsRestPosition;
            appliedBob = 0f;
        }

        private void Update()
        {
            Bind();
            float dt = Time.deltaTime;
            time += dt * speed;

            if (mode != activeMode)
            {
                // anlık pozdan yeni harekete yumuşak geçiş
                System.Array.Copy(applied, blendFrom, applied.Length);
                blendFromBob = appliedBob;
                activeMode = mode;
                blend = 0f;
            }

            float bob = Evaluate(activeMode, time, target);
            blend = Mathf.MoveTowards(blend, 1f, dt / Mathf.Max(0.01f, transitionTime));
            float w = blend * blend * (3f - 2f * blend);

            for (int i = 0; i < bones.Length; i++)
            {
                applied[i] = Mathf.Lerp(blendFrom[i], target[i] * amplitude, w);
                if (bones[i] != null)
                {
                    bones[i].localRotation = restRotations[i] * Quaternion.Euler(0f, 0f, applied[i]);
                }
            }

            appliedBob = Mathf.Lerp(blendFromBob, bob * amplitude, w);
            if (rig.hips != null) rig.hips.localPosition = hipsRestPosition + Vector3.up * appliedBob;
        }

        /// <summary>Verilen hareket için hedef açıları (derece) doldurur, kalça zıplama miktarını (m) döndürür.</summary>
        private float Evaluate(FeltAnimMode m, float t, float[] a)
        {
            System.Array.Clear(a, 0, a.Length);
            switch (m)
            {
                case FeltAnimMode.Idle:
                    Idle(t, a);
                    return 0f;
                case FeltAnimMode.Walk:
                    return Walk(t, a);
                case FeltAnimMode.Wave:
                    Idle(t, a);
                    Wave(t, a);
                    return 0f;
                case FeltAnimMode.Talk:
                    Talk(t, a);
                    return 0f;
                default:
                    return 0f;
            }
        }

        private static float Out(bool right)
        {
            return FeltCharacterRig.OutwardSign(right);
        }

        private void Idle(float t, float[] a)
        {
            a[(int)Slot.Body] = Mathf.Sin(t * 1.1f) * 1.2f;
            a[(int)Slot.Head] = Mathf.Sin(t * 0.9f + 1f) * 2f;
            for (int s = 0; s < 2; s++)
            {
                bool right = s == 0;
                float ph = right ? 0f : Mathf.PI;
                SetArm(right, a,
                    Out(right) * (3f + Mathf.Sin(t * 1.3f + ph) * 2.5f),
                    -Out(right) * (4f + Mathf.Sin(t * 1.3f + ph + 0.7f) * 3f));
            }
        }

        private float Walk(float t, float[] a)
        {
            float ph = t * Mathf.PI * 2f * 0.9f;
            for (int s = 0; s < 2; s++)
            {
                bool right = s == 0;
                float o = Out(right);

                // Önden görünüşte "uygun adım": kaldırılan bacak dışa açılır, diz içe kırılır, ayak düz kalır.
                float lift = Mathf.Max(0f, Mathf.Sin(ph + (right ? Mathf.PI : 0f)));
                FeltCharacterRig.Limb leg = rig.GetLeg(right);
                int thigh = (int)(right ? Slot.ThighR : Slot.ThighL);
                int shin = (int)(right ? Slot.ShinR : Slot.ShinL);
                int foot = (int)(right ? Slot.FootR : Slot.FootL);
                if (leg.lower != null)
                {
                    a[thigh] = o * lift * 18f;
                    a[shin] = -o * lift * 34f;
                    a[foot] = o * lift * 16f;
                }
                else
                {
                    a[thigh] = o * lift * 12f;
                    a[foot] = -o * lift * 12f;
                }

                // kollar bacaklara ters fazda sallanır
                float swing = Mathf.Sin(ph + (right ? 0f : Mathf.PI));
                SetArm(right, a, o * (4f + swing * 7f), -o * (8f + swing * 6f));
            }

            a[(int)Slot.Body] = Mathf.Sin(ph) * 2.5f;
            a[(int)Slot.Head] = -Mathf.Sin(ph) * 1.5f;
            float bobHeight = rig.HasLegs ? 0.02f : 0.012f;
            return Mathf.Abs(Mathf.Sin(ph)) * bobHeight;
        }

        private void Wave(float t, float[] a)
        {
            bool right = waveWithRightHand;
            float o = Out(right);
            FeltCharacterRig.Limb arm = rig.GetArm(right);
            if (arm.lower != null)
            {
                SetArm(right, a,
                    o * (135f + Mathf.Sin(t * Mathf.PI * 2f * 0.5f) * 4f),
                    o * (25f + Mathf.Sin(t * Mathf.PI * 2f * 2f) * 22f));
            }
            else
            {
                // sadece el parçası olan kol (ör. Baba): eli kaldırıp salla
                SetArm(right, a, o * (150f + Mathf.Sin(t * Mathf.PI * 2f * 2f) * 18f), 0f);
            }
            a[(int)Slot.Head] = -o * 4f + Mathf.Sin(t * 1.7f) * 1.5f;
            a[(int)Slot.Body] = o * 1.5f;
        }

        private void Talk(float t, float[] a)
        {
            for (int s = 0; s < 2; s++)
            {
                bool right = s == 0;
                float o = Out(right);
                float g = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f * 0.55f + (right ? 0f : 2.1f));
                g = g * g * (3f - 2f * g);
                SetArm(right, a, o * (5f + g * 12f), o * (8f + g * 38f));
            }
            a[(int)Slot.Head] = Mathf.Sin(t * Mathf.PI * 2f * 0.9f) * 3f;
            a[(int)Slot.Body] = Mathf.Sin(t * 1.2f) * 1.5f;
        }

        private static void SetArm(bool right, float[] a, float upper, float lower)
        {
            a[(int)(right ? Slot.UpperArmR : Slot.UpperArmL)] = upper;
            a[(int)(right ? Slot.LowerArmR : Slot.LowerArmL)] = lower;
        }
    }
}
