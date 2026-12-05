using UnityEngine;

namespace MiniGames.NightmareEscape
{
    /// <summary>
    /// Kâbustaki "Canavar Sultan": oyunun yaratık diliyle (örümcek-ağabey, karabasan) uyumlu, düz gölgeli low-poly siluet.
    /// Uzun, kambur, yerde sürünen yırtık kaftan; çok uzun ince kollar ve yere değen uzun parmaklar; yüzsüz soluk maske
    /// (oyuk gözler, dikey yarık); kirli kavuk üstünde sönük altın taç halkası ve sorguç. Arkasında soğuk bir hale ışığı,
    /// kendi 3B nefes/hırıltı sesi. Hareket ve oyun mantığı manager'dadır; bu bileşen yalnızca pozu canlandırır.
    /// Yerel eksen: +Z ileri, kök zeminde.
    /// </summary>
    public class NightmareEscapeSultan : MonoBehaviour
    {
        public Transform Body { get; private set; }
        public Transform Torso { get; private set; }
        public Transform Head { get; private set; }
        public Transform ShoulderL { get; private set; }
        public Transform ShoulderR { get; private set; }
        public Transform ElbowL { get; private set; }
        public Transform ElbowR { get; private set; }
        public AudioSource VoiceSource { get; private set; }
        public AudioSource StepSource { get; private set; }

        /// <summary>Yatay hız (m/s); yürüyüş salınımını sürer.</summary>
        public float Speed;
        /// <summary>0 = kollar sarkık, 1 = kollar oyuncuya uzanmış.</summary>
        public float Reach;
        /// <summary>0..1: kolları başın üstüne kaldırma (taht salonundaki hamle).</summary>
        public float Raise;
        /// <summary>Baş bu noktaya döner (boşsa ileri).</summary>
        [System.NonSerialized] public Vector3? LookTarget;

        private Light _aura;
        private float _auraBase = 1.1f;
        private float _auraScale = 1f;
        private float _phase;
        private float _moveBlend;
        private float _reachNow;
        private float _raiseNow;
        private float _flinch;
        private float _twitchTimer = 2f;
        private Quaternion _twitch = Quaternion.identity;
        private Quaternion _twitchNow = Quaternion.identity;
        private float _twitchHold;

        public static NightmareEscapeSultan Create(Transform parent)
        {
            GameObject go = new GameObject("SultanMonster");
            go.transform.SetParent(parent, false);
            NightmareEscapeSultan s = go.AddComponent<NightmareEscapeSultan>();
            s.Build();
            return s;
        }

        private void Build()
        {
            Material robe = EscapeMaterials.Lit(new Color(0.045f, 0.032f, 0.055f), 0.18f);
            Material robeEdge = EscapeMaterials.Lit(new Color(0.16f, 0.05f, 0.07f), 0.12f);
            Material skin = EscapeMaterials.Lit(new Color(0.11f, 0.10f, 0.12f), 0.30f);
            Material mask = EscapeMaterials.Lit(new Color(0.70f, 0.66f, 0.58f), 0.22f);
            Material linen = EscapeMaterials.Lit(new Color(0.34f, 0.31f, 0.28f), 0.08f);
            Material gold = EscapeMaterials.Lit(new Color(0.46f, 0.36f, 0.14f), 0.45f, 0.6f);
            Material hollow = EscapeMaterials.Unlit(new Color(0.008f, 0.004f, 0.01f));
            Material ember = EscapeMaterials.Glow(new Color(0.5f, 0.08f, 0.05f), new Color(0.9f, 0.12f, 0.06f));

            // --- Gövde: yerde sürünen, yırtık etekli kaftan ---
            Body = new GameObject("Body").transform;
            Body.SetParent(transform, false);
            EscapeMeshBuilder b = new EscapeMeshBuilder(2);
            b.Prism(0, new Vector3(0f, 0.12f, 0f), 0.95f, 0.42f, 2.35f, 9, Quaternion.identity, 8f, 0.8f);
            b.Prism(1, new Vector3(0f, 1.30f, 0f), 0.71f, 0.69f, 0.12f, 9, Quaternion.identity, 8f, 0.8f); // sönük kuşak
            System.Random rng = new System.Random(77);
            for (int i = 0; i < 13; i++)
            {
                float a = i / 13f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.2f;
                Vector3 rim = new Vector3(Mathf.Cos(a) * 0.93f, 0.2f, Mathf.Sin(a) * 0.74f);
                Vector3 tip = rim * 1.08f;
                tip.y = 0.01f + (float)rng.NextDouble() * 0.06f;
                b.Limb(0, rim + Vector3.up * 0.25f, tip, 0.16f, 0.01f, 3);
            }
            b.Spawn("RobeMesh", Body, robe, robeEdge);

            // --- Gövdenin üstü: kambur göğüs ve omuzlar ---
            Torso = new GameObject("Torso").transform;
            Torso.SetParent(Body, false);
            Torso.localPosition = new Vector3(0f, 1.55f, 0f);
            EscapeMeshBuilder t = new EscapeMeshBuilder(2);
            t.Prism(0, Vector3.zero, 0.46f, 0.6f, 1.0f, 6, Quaternion.identity, 0f, 0.6f);
            t.Box(0, new Vector3(0f, 1.0f, 0f), new Vector3(1.38f, 0.22f, 0.48f), Quaternion.Euler(0f, 0f, 0f));
            t.Prism(1, new Vector3(0f, 0.92f, -0.05f), 0.5f, 0.2f, 0.3f, 6, Quaternion.identity, 0f, 0.7f); // yaka
            t.Spawn("TorsoMesh", Torso, robe, robeEdge);

            // --- Baş: uzun boyun, yüzsüz soluk maske, kavuk + taç halkası ---
            Head = new GameObject("Head").transform;
            Head.SetParent(Torso, false);
            Head.localPosition = new Vector3(0f, 1.12f, 0.12f);
            EscapeMeshBuilder h = new EscapeMeshBuilder(5);
            h.Limb(0, new Vector3(0f, -0.1f, 0f), new Vector3(0f, 0.32f, 0.2f), 0.12f, 0.09f, 5);
            h.Prism(1, new Vector3(0f, 0.25f, 0.28f), 0.22f, 0.16f, 0.62f, 6, Quaternion.Euler(-8f, 0f, 0f), 90f, 0.55f);
            // oyuk gözler, dikey yarık
            h.Box(2, new Vector3(-0.085f, 0.70f, 0.44f), new Vector3(0.09f, 0.05f, 0.05f), Quaternion.Euler(-8f, 0f, -12f));
            h.Box(2, new Vector3(0.085f, 0.70f, 0.44f), new Vector3(0.09f, 0.05f, 0.05f), Quaternion.Euler(-8f, 0f, 12f));
            h.Box(2, new Vector3(0f, 0.44f, 0.42f), new Vector3(0.028f, 0.17f, 0.05f), Quaternion.Euler(-8f, 0f, 0f));
            // kirli kavuk
            h.Prism(3, new Vector3(0f, 0.80f, 0.25f), 0.27f, 0.34f, 0.42f, 8, Quaternion.Euler(-6f, 0f, 7f));
            h.Prism(3, new Vector3(0.02f, 1.21f, 0.2f), 0.34f, 0.12f, 0.13f, 8, Quaternion.Euler(-6f, 0f, 7f));
            // sönük altın taç halkası + dişler + sorguç
            h.Prism(4, new Vector3(0f, 0.82f, 0.25f), 0.295f, 0.295f, 0.08f, 8, Quaternion.Euler(-6f, 0f, 7f));
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 0.29f, 0.9f, 0.25f + Mathf.Sin(a) * 0.29f);
                h.Prism(4, p, 0.05f, 0f, 0.17f + (i % 2) * 0.06f, 4, Quaternion.Euler(-6f, 0f, 7f));
            }
            h.Limb(2, new Vector3(0.1f, 1.18f, 0.36f), new Vector3(0.26f, 1.7f, 0.12f), 0.035f, 0.004f, 4);
            h.Octa(4, new Vector3(0.1f, 1.12f, 0.4f), new Vector3(0.05f, 0.06f, 0.04f));
            h.Spawn("HeadMesh", Head, skin, mask, hollow, linen, gold);

            // göz çukurlarının en dibinde iki kor noktası
            GameObject emberGo = new GameObject("EyeEmbers");
            emberGo.transform.SetParent(Head, false);
            EscapeMeshBuilder e = new EscapeMeshBuilder(1);
            e.Octa(0, new Vector3(-0.085f, 0.70f, 0.415f), Vector3.one * 0.012f);
            e.Octa(0, new Vector3(0.085f, 0.70f, 0.415f), Vector3.one * 0.012f);
            e.Spawn("EmberMesh", emberGo.transform, ember);

            // --- Kollar: geniş yen, çok uzun ince önkol, uzun parmaklar ---
            ShoulderL = BuildArm("ArmL", -1f, robe, skin, out Transform elbowL);
            ShoulderR = BuildArm("ArmR", 1f, robe, skin, out Transform elbowR);
            ElbowL = elbowL;
            ElbowR = elbowR;

            // Zemindeki koyu leke (yaratık zemine değmeden süzülüyor gibi)
            GameObject shadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadow.name = "GroundStain";
            Object.Destroy(shadow.GetComponent<Collider>());
            shadow.transform.SetParent(transform, false);
            shadow.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadow.transform.localScale = new Vector3(3.2f, 3.2f, 1f);
            shadow.GetComponent<Renderer>().sharedMaterial = EscapeMaterials.Soft(new Color(0f, 0f, 0f, 0.75f));
            EscapeMaterials.NoShadows(shadow);

            // Arkadan soğuk hale: sisli koridorda siluet belli olsun
            GameObject auraGo = new GameObject("Aura");
            auraGo.transform.SetParent(transform, false);
            auraGo.transform.localPosition = new Vector3(0f, 2.6f, -1.0f);
            _aura = auraGo.AddComponent<Light>();
            _aura.type = LightType.Point;
            _aura.color = new Color(0.42f, 0.36f, 0.78f);
            _aura.intensity = _auraBase;
            _aura.range = 4.5f;
            _aura.shadows = LightShadows.None;

            // 3B sesler
            VoiceSource = gameObject.AddComponent<AudioSource>();
            Setup3D(VoiceSource, 2f, 26f);
            VoiceSource.loop = true;
            VoiceSource.clip = NightmareEscapeAudio.GetClip("monster_breath");
            VoiceSource.volume = 0.75f;
            if (VoiceSource.clip != null) VoiceSource.Play();

            StepSource = gameObject.AddComponent<AudioSource>();
            Setup3D(StepSource, 3f, 34f);
        }

        private static void Setup3D(AudioSource s, float min, float max)
        {
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = min;
            s.maxDistance = max;
            s.dopplerLevel = 0f;
        }

        private Transform BuildArm(string name, float side, Material sleeve, Material skin, out Transform elbow)
        {
            Transform shoulder = new GameObject(name).transform;
            shoulder.SetParent(Torso, false);
            shoulder.localPosition = new Vector3(side * 0.66f, 0.98f, 0.04f);

            EscapeMeshBuilder u = new EscapeMeshBuilder(2);
            u.Prism(0, new Vector3(0f, 0.05f, 0f), 0.15f, 0.27f, 0.8f, 6, Quaternion.Euler(180f, 0f, 0f)); // aşağı açılan yen
            u.Limb(1, Vector3.zero, new Vector3(side * 0.04f, -1.12f, 0.16f), 0.1f, 0.07f, 5);
            u.Spawn(name + "_Upper", shoulder, sleeve, skin);

            elbow = new GameObject(name + "_Elbow").transform;
            elbow.SetParent(shoulder, false);
            elbow.localPosition = new Vector3(side * 0.04f, -1.12f, 0.16f);

            EscapeMeshBuilder f = new EscapeMeshBuilder(1);
            Vector3 wrist = new Vector3(side * 0.02f, -1.02f, 0.28f);
            f.Limb(0, Vector3.zero, wrist, 0.07f, 0.045f, 5);
            f.Box(0, wrist + new Vector3(0f, -0.06f, 0.02f), new Vector3(0.12f, 0.14f, 0.05f), Quaternion.Euler(-14f, 0f, 0f));
            for (int i = 0; i < 4; i++)
            {
                float k = (i - 1.5f) / 1.5f;
                Vector3 root = wrist + new Vector3(k * 0.05f, -0.12f, 0.03f);
                Vector3 tip = root + new Vector3(k * 0.11f, -0.48f - (1f - Mathf.Abs(k)) * 0.08f, 0.14f);
                Vector3 knuckle = Vector3.Lerp(root, tip, 0.55f) + new Vector3(0f, 0f, 0.05f);
                f.Limb(0, root, knuckle, 0.018f, 0.014f, 4);
                f.Limb(0, knuckle, tip, 0.014f, 0.003f, 4);
            }
            Vector3 thumb = wrist + new Vector3(-side * 0.06f, -0.08f, 0.06f);
            f.Limb(0, thumb, thumb + new Vector3(-side * 0.12f, -0.28f, 0.12f), 0.018f, 0.003f, 4);
            f.Spawn(name + "_Fore", elbow, skin);
            return shoulder;
        }

        /// <summary>Kılıçla karşılanınca geri savrulma (0..1 şiddet).</summary>
        public void Flinch(float amount)
        {
            _flinch = Mathf.Max(_flinch, Mathf.Clamp01(amount));
            _twitch = Quaternion.Euler(-18f, Random.Range(-25f, 25f), Random.Range(-30f, 30f));
            _twitchHold = 0.25f;
        }

        public void PlayStep(AudioClip clip, float volume)
        {
            if (StepSource != null && clip != null)
            {
                StepSource.pitch = Random.Range(0.86f, 1.02f);
                StepSource.PlayOneShot(clip, volume);
            }
        }

        public void SetAuraScale(float k)
        {
            _auraScale = Mathf.Max(0f, k);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float moving = Mathf.Clamp01(Speed / 4f);
            _moveBlend = Mathf.MoveTowards(_moveBlend, moving, dt * 3f);
            _reachNow = Mathf.MoveTowards(_reachNow, Mathf.Clamp01(Reach), dt * 2.2f);
            _raiseNow = Mathf.MoveTowards(_raiseNow, Mathf.Clamp01(Raise), dt * 3.5f);
            _flinch = Mathf.MoveTowards(_flinch, 0f, dt * 2.2f);
            _phase += dt * (1.4f + Speed * 0.55f);

            float s1 = Mathf.Sin(_phase);
            float s2 = Mathf.Sin(_phase * 2f);

            // Kaftan sallanır, gövde süzülür
            if (Body != null)
            {
                Body.localPosition = new Vector3(0f, 0.04f + s2 * 0.045f * (0.4f + _moveBlend), 0f);
                Body.localRotation = Quaternion.Euler(0f, 0f, s1 * 3.2f * (0.3f + _moveBlend));
            }

            // Kambur: koşarken ve uzanırken daha çok öne eğilir; darbe yiyince geri savrulur
            if (Torso != null)
            {
                float lean = 16f + 9f * _moveBlend + 8f * _reachNow - 22f * _raiseNow - 26f * _flinch;
                Torso.localRotation = Quaternion.Euler(lean, s1 * 5f * _moveBlend, -s1 * 2.5f);
            }

            // Kollar: sarkık salınım → uzanma → başın üstüne kalkma
            float swing = 16f * _moveBlend;
            float reachPitch = Mathf.Lerp(-6f, -78f, _reachNow);
            float raisePitch = -165f;
            float pitchL = Mathf.Lerp(reachPitch - s1 * swing, raisePitch, _raiseNow) + 30f * _flinch;
            float pitchR = Mathf.Lerp(reachPitch + s1 * swing, raisePitch, _raiseNow) + 30f * _flinch;
            float spread = Mathf.Lerp(6f, 22f, Mathf.Max(_reachNow, _raiseNow));
            if (ShoulderL != null) ShoulderL.localRotation = Quaternion.Euler(pitchL, 0f, -spread);
            if (ShoulderR != null) ShoulderR.localRotation = Quaternion.Euler(pitchR, 0f, spread);
            float elbowBend = Mathf.Lerp(-10f, -28f, _reachNow) - 25f * _raiseNow;
            if (ElbowL != null) ElbowL.localRotation = Quaternion.Euler(elbowBend + Mathf.Sin(_phase * 1.3f) * 6f, 0f, 0f);
            if (ElbowR != null) ElbowR.localRotation = Quaternion.Euler(elbowBend + Mathf.Sin(_phase * 1.3f + 1.7f) * 6f, 0f, 0f);

            // Baş: ara sıra ani, yanlış açıyla seğirir; yakındaysa oyuncuya döner
            _twitchTimer -= dt;
            if (_twitchHold > 0f) _twitchHold -= dt;
            if (_twitchTimer <= 0f)
            {
                _twitchTimer = Random.Range(1.4f, 3.8f);
                _twitch = Quaternion.Euler(Random.Range(-10f, 14f), Random.Range(-22f, 22f), Random.Range(-28f, 28f));
                _twitchHold = Random.Range(0.25f, 0.8f);
            }
            if (_twitchHold <= 0f) _twitch = Quaternion.Slerp(_twitch, Quaternion.identity, dt * 1.5f);
            _twitchNow = Quaternion.Slerp(_twitchNow, _twitch, dt * (_twitchHold > 0f ? 16f : 3f));

            if (Head != null)
            {
                Quaternion look = Quaternion.identity;
                if (LookTarget.HasValue && Torso != null)
                {
                    Vector3 local = Torso.InverseTransformPoint(LookTarget.Value) - Head.localPosition;
                    if (local.sqrMagnitude > 0.01f)
                    {
                        Quaternion want = Quaternion.LookRotation(local.normalized, Vector3.up);
                        look = Quaternion.Slerp(Quaternion.identity, want, 0.75f);
                    }
                }
                Head.localRotation = look * _twitchNow;
            }

            if (_aura != null)
            {
                _aura.intensity = _auraBase * _auraScale * (0.8f + 0.25f * Mathf.PerlinNoise(Time.time * 1.7f, 3.3f));
            }
        }
    }
}
