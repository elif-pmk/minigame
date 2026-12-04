using System.Collections;
using Game.Core;
using UnityEngine;

namespace MiniGames.HideAndSeek
{
    /// <summary>
    /// Kapalı saklanma yerlerinin (dolap gözü, yüklük, sofra/sedir altı) önündeki kapak.
    /// Door: menteşesinden yana açılan ahşap kapak. Cloth: üst kenarından yukarı kalkan saçaklı örtü.
    /// Oyuncu baktığında açılır (içi boşsa görür ve kapanır; kardeş oradaysa kardeş sürünerek çıkar).
    /// </summary>
    public class HideAndSeekCover : MonoBehaviour
    {
        public enum Kind
        {
            Door,
            Cloth
        }

        private Kind _kind;
        private Transform _pivot;
        private float _open;
        private float _target;
        private float _speed = 2.2f;
        private AudioSource _audio;
        private static AudioClip _creakClip;
        private static AudioClip _ruffleClip;

        public Vector3 Outward { get; private set; }
        public bool IsBusy { get; set; }

        public static HideAndSeekCover Create(Vector3 spot, Vector3 outward, Kind kind, Transform parent)
        {
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector3.forward;

            GameObject root = new GameObject("HS_Cover_" + kind);
            root.transform.SetParent(parent, true);
            root.transform.position = new Vector3(spot.x, spot.y, spot.z) + outward * 0.42f;
            root.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);

            HideAndSeekCover cover = root.AddComponent<HideAndSeekCover>();
            cover._kind = kind;
            cover.Outward = outward;
            cover.Build();

            cover._audio = root.AddComponent<AudioSource>();
            cover._audio.playOnAwake = false;
            cover._audio.spatialBlend = 1f;
            cover._audio.minDistance = 1.2f;
            cover._audio.maxDistance = 14f;
            cover._audio.rolloffMode = AudioRolloffMode.Linear;
            return cover;
        }

        private void Build()
        {
            GameObject pivotGo = new GameObject("Pivot");
            pivotGo.transform.SetParent(transform, false);
            _pivot = pivotGo.transform;

            if (_kind == Kind.Door)
            {
                const float w = 0.86f;
                const float h = 0.92f;
                Material wood = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.27f, 0.16f), 0.18f);
                Material trim = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.19f, 0.11f), 0.15f);
                Material brass = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.62f, 0.28f), 0.6f, 0.7f);

                // Menteşe solda (dışarıdan bakan için); kapak sağa doğru uzanır.
                _pivot.localPosition = new Vector3(-w * 0.5f, 0f, 0f);
                TrainingVisualUtils.CreatePart("Panel", PrimitiveType.Cube, _pivot,
                    new Vector3(w * 0.5f, h * 0.5f + 0.02f, 0f), Vector3.zero, new Vector3(w, h, 0.035f), wood);
                TrainingVisualUtils.CreatePart("FrameTop", PrimitiveType.Cube, _pivot,
                    new Vector3(w * 0.5f, h * 0.78f, 0.022f), Vector3.zero, new Vector3(w * 0.8f, 0.05f, 0.012f), trim);
                TrainingVisualUtils.CreatePart("FrameBottom", PrimitiveType.Cube, _pivot,
                    new Vector3(w * 0.5f, h * 0.26f, 0.022f), Vector3.zero, new Vector3(w * 0.8f, 0.05f, 0.012f), trim);
                TrainingVisualUtils.CreatePart("Knob", PrimitiveType.Sphere, _pivot,
                    new Vector3(w * 0.88f, h * 0.52f, 0.04f), Vector3.zero, Vector3.one * 0.05f, brass);
            }
            else
            {
                const float w = 1.15f;
                const float h = 0.62f;
                Material cloth = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.16f, 0.18f), 0.08f);
                Material fringe = TrainingVisualUtils.CreateMaterial(new Color(0.86f, 0.70f, 0.34f), 0.2f);

                // Menteşe üst kenarda; örtü aşağı sarkar.
                _pivot.localPosition = new Vector3(0f, h + 0.02f, 0f);
                TrainingVisualUtils.CreatePart("Cloth", PrimitiveType.Cube, _pivot,
                    new Vector3(0f, -h * 0.5f, 0f), Vector3.zero, new Vector3(w, h, 0.02f), cloth);
                TrainingVisualUtils.CreatePart("Fringe", PrimitiveType.Cube, _pivot,
                    new Vector3(0f, -h + 0.03f, 0.012f), Vector3.zero, new Vector3(w, 0.06f, 0.012f), fringe);
            }
        }

        public bool IsOpen => _open > 0.85f;

        public void SetOpen(bool open, bool immediate = false)
        {
            float prev = _target;
            _target = open ? 1f : 0f;
            if (immediate)
            {
                _open = _target;
                Apply();
                return;
            }
            if (!Mathf.Approximately(prev, _target)) PlaySound(open);
        }

        /// <summary>Açar, bekler ve hepsi bitince döner.</summary>
        public IEnumerator OpenRoutine()
        {
            SetOpen(true);
            while (_open < 0.98f) yield return null;
        }

        public IEnumerator CloseRoutine()
        {
            SetOpen(false);
            while (_open > 0.02f) yield return null;
        }

        private void Update()
        {
            if (Mathf.Approximately(_open, _target)) return;
            _open = Mathf.MoveTowards(_open, _target, Time.deltaTime * _speed);
            Apply();
        }

        private void Apply()
        {
            if (_pivot == null) return;
            // Hafif "taşma" ile canlı bir açılış.
            float e = _target > 0.5f ? EaseOutBack(_open) : Mathf.SmoothStep(0f, 1f, _open);
            if (_kind == Kind.Door)
            {
                _pivot.localRotation = Quaternion.Euler(0f, -105f * e, 0f);
            }
            else
            {
                // Örtü dışarı ve yukarı kalkar.
                _pivot.localRotation = Quaternion.Euler(-82f * e, 0f, 0f);
            }
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.4f;
            const float c3 = c1 + 1f;
            float x = t - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        private void PlaySound(bool opening)
        {
            if (_audio == null) return;
            AudioClip clip = _kind == Kind.Door ? GetCreak() : GetRuffle();
            _audio.pitch = opening ? 1f : 0.85f;
            _audio.PlayOneShot(clip, 0.7f);
        }

        private static AudioClip GetCreak()
        {
            if (_creakClip != null) return _creakClip;
            const int rate = 44100;
            const float dur = 0.55f;
            int n = Mathf.FloorToInt(rate * dur);
            float[] d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float u = t / dur;
                float f = 150f + 70f * Mathf.Sin(u * 7f) + 40f * u;
                phase += f / rate;
                float saw = (phase % 1f) * 2f - 1f;
                float grain = Mathf.Sin(2f * Mathf.PI * 31f * t) > 0.2f ? 1f : 0.45f;
                float env = Mathf.Sin(Mathf.PI * u);
                d[i] = saw * grain * env * 0.28f;
            }
            _creakClip = AudioClip.Create("SFX_HS_Creak", n, 1, rate, false);
            _creakClip.SetData(d, 0);
            return _creakClip;
        }

        private static AudioClip GetRuffle()
        {
            if (_ruffleClip != null) return _ruffleClip;
            const int rate = 44100;
            const float dur = 0.4f;
            int n = Mathf.FloorToInt(rate * dur);
            float[] d = new float[n];
            System.Random rng = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.18f;
                float env = Mathf.Sin(Mathf.PI * u) * (0.7f + 0.3f * Mathf.Sin(u * 40f));
                d[i] = lp * env * 0.6f;
            }
            _ruffleClip = AudioClip.Create("SFX_HS_Ruffle", n, 1, rate, false);
            _ruffleClip.SetData(d, 0);
            return _ruffleClip;
        }
    }
}
