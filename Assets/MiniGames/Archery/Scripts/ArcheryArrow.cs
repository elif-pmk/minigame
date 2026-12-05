using System;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.Archery
{
    /// <summary>
    /// Uçan ok: Osmanlı talim oku görünümü (açık renkli çam/kamış gövde, küçük demir temren, üç tüy, kemik gez).
    /// Uçuş yolu ve kasıtlı sapma eğrisi eskisi gibi; saplanınca biraz gömülür ve titrer.
    /// </summary>
    public class ArcheryArrow : MonoBehaviour
    {
        public const float ArrowLength = 0.78f;

        private Vector3 _startPos;
        private Vector3 _initialAimEndPos;
        private Vector3 _finalEndPos;
        private float _flightDuration;
        private float _arcHeight;
        private float _elapsed;
        private bool _isFlying;
        private bool _hasSabotageCurve;
        private Action<ArcheryArrow> _onLanded;

        // Saplanma titreşimi
        private bool _isWobbling;
        private float _wobbleTimer;
        private Quaternion _impactRotation;

        public bool WasMiss { get; private set; }

        public static ArcheryArrow Spawn(
            Vector3 startPos,
            Vector3 initialAimTargetPos,
            Vector3 finalLandingPos,
            float flightDuration,
            bool hasSabotageCurve,
            bool wasMiss,
            Action<ArcheryArrow> onLanded)
        {
            GameObject go = new GameObject("ArcheryArrow");
            go.transform.position = startPos;
            ArcheryArrow arrow = go.AddComponent<ArcheryArrow>();
            arrow.BuildVisuals();
            arrow.Launch(startPos, initialAimTargetPos, finalLandingPos, flightDuration, hasSabotageCurve, wasMiss, onLanded);
            return arrow;
        }

        // ------------------------------------------------------------------
        // Ok modeli (yaydaki takılı ok da aynı modeli kullanır)
        // ------------------------------------------------------------------
        private static Material _shaftMat;
        private static Material _headMat;
        private static Material _featherMat;
        private static Material _cockFeatherMat;
        private static Material _nockMat;
        private static Material _bindingMat;

        private static void EnsureMaterials()
        {
            if (_shaftMat != null) return;
            _shaftMat = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.63f, 0.42f), 0.28f);
            _headMat = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.19f, 0.18f), 0.45f, 0.6f);
            _featherMat = TrainingVisualUtils.CreateMaterial(new Color(0.50f, 0.44f, 0.37f), 0.08f);
            _cockFeatherMat = TrainingVisualUtils.CreateMaterial(new Color(0.86f, 0.82f, 0.72f), 0.08f);
            _nockMat = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.84f, 0.74f), 0.35f);
            _bindingMat = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.16f, 0.11f), 0.2f);
        }

        /// <summary>
        /// Ok modelini parent'ın altına kurar: temren ucu yerel z = 0'da, gez (kirişe takılan uç) z = -ArrowLength'te.
        /// </summary>
        public static void BuildModel(Transform parent)
        {
            EnsureMaterials();
            float half = ArrowLength * 0.5f;

            // Gövde
            TrainingVisualUtils.CreatePart("Shaft", PrimitiveType.Cylinder, parent,
                new Vector3(0f, 0f, -half), new Vector3(90f, 0f, 0f), new Vector3(0.0105f, half - 0.03f, 0.0105f), _shaftMat);

            // Demir temren (yassı, yaprak biçimli)
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Cube, parent,
                new Vector3(0f, 0f, -0.032f), new Vector3(0f, 0f, 0f), new Vector3(0.018f, 0.0045f, 0.064f), _headMat);
            TrainingVisualUtils.CreatePart("HeadSocket", PrimitiveType.Cylinder, parent,
                new Vector3(0f, 0f, -0.072f), new Vector3(90f, 0f, 0f), new Vector3(0.0125f, 0.014f, 0.0125f), _headMat);

            // Tüyler: üç kanat (biri açık renkli "horoz tüyü"), önünde ve arkasında sinir/ipek sargı
            float vaneZ = -ArrowLength + 0.115f;
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f;
                float rad = a * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Sin(rad), Mathf.Cos(rad), 0f) * 0.016f;
                TrainingVisualUtils.CreatePart("Vane" + i, PrimitiveType.Cube, parent,
                    new Vector3(radial.x, radial.y, vaneZ), new Vector3(0f, 0f, -a), new Vector3(0.0025f, 0.024f, 0.13f),
                    i == 0 ? _cockFeatherMat : _featherMat);
            }
            TrainingVisualUtils.CreatePart("BindFront", PrimitiveType.Cylinder, parent,
                new Vector3(0f, 0f, vaneZ + 0.075f), new Vector3(90f, 0f, 0f), new Vector3(0.0125f, 0.007f, 0.0125f), _bindingMat);
            TrainingVisualUtils.CreatePart("BindBack", PrimitiveType.Cylinder, parent,
                new Vector3(0f, 0f, vaneZ - 0.075f), new Vector3(90f, 0f, 0f), new Vector3(0.0125f, 0.007f, 0.0125f), _bindingMat);

            // Kemik gez
            TrainingVisualUtils.CreatePart("Nock", PrimitiveType.Cylinder, parent,
                new Vector3(0f, 0f, -ArrowLength + 0.012f), new Vector3(90f, 0f, 0f), new Vector3(0.013f, 0.014f, 0.013f), _nockMat);
        }

        private void BuildVisuals()
        {
            BuildModel(transform);

            // Çok silik, kısa uçuş izi (okun yolu okunur ama "arcade" ışık çizgisi olmaz)
            TrailRenderer trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.12f;
            trail.startWidth = 0.014f;
            trail.endWidth = 0.0f;
            trail.minVertexDistance = 0.05f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
            Material trailMat = new Material(unlitShader);
            Color trailColor = new Color(0.95f, 0.92f, 0.84f, 0.22f);
            if (trailMat.HasProperty("_Surface"))
            {
                trailMat.SetFloat("_Surface", 1f); // saydam
                trailMat.SetFloat("_Blend", 0f);
                trailMat.SetOverrideTag("RenderType", "Transparent");
                trailMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                trailMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                trailMat.SetInt("_ZWrite", 0);
                trailMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                trailMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            if (trailMat.HasProperty("_BaseColor")) trailMat.SetColor("_BaseColor", trailColor);
            if (trailMat.HasProperty("_Color")) trailMat.SetColor("_Color", trailColor);
            trail.sharedMaterial = trailMat;
        }

        private void Launch(
            Vector3 startPos,
            Vector3 initialAimTargetPos,
            Vector3 finalLandingPos,
            float flightDuration,
            bool hasSabotageCurve,
            bool wasMiss,
            Action<ArcheryArrow> onLanded)
        {
            _startPos = startPos;
            _initialAimEndPos = initialAimTargetPos;
            _finalEndPos = finalLandingPos;
            _flightDuration = Mathf.Max(0.18f, flightDuration);
            _arcHeight = Mathf.Clamp(Vector3.Distance(startPos, finalLandingPos) * 0.032f, 0.18f, 0.75f);
            _hasSabotageCurve = hasSabotageCurve;
            WasMiss = wasMiss;
            _onLanded = onLanded;
            _elapsed = 0f;
            _isFlying = true;

            Vector3 initDir = (EvaluatePosition(0.05f) - _startPos).normalized;
            if (initDir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(initDir);
            }
        }

        private void Update()
        {
            if (_isFlying)
            {
                _elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_elapsed / _flightDuration);

                Vector3 prevPos = transform.position;
                Vector3 nextPos = EvaluatePosition(t);
                transform.position = nextPos;

                Vector3 velocity = nextPos - prevPos;
                if (velocity.sqrMagnitude > 0.000001f)
                {
                    // Okun kendi ekseninde hafif dönüşü (tüyler)
                    transform.rotation = Quaternion.LookRotation(velocity.normalized) * Quaternion.Euler(0f, 0f, _elapsed * 540f);
                }

                if (t >= 1f)
                {
                    _isFlying = false;
                    // Samana / toprağa biraz gömülür
                    transform.position += transform.forward * (WasMiss ? 0.24f : 0.13f);
                    _impactRotation = transform.rotation;
                    _isWobbling = true;
                    _wobbleTimer = 0f;
                    TrailRenderer trail = GetComponent<TrailRenderer>();
                    if (trail != null) trail.emitting = false;
                    _onLanded?.Invoke(this);
                }
            }
            else if (_isWobbling)
            {
                _wobbleTimer += Time.deltaTime;
                float damp = Mathf.Exp(-_wobbleTimer * 7f);
                float angle = Mathf.Sin(_wobbleTimer * 46f) * 3.2f * damp;
                transform.rotation = _impactRotation * Quaternion.Euler(angle, angle * 0.4f, 0f);
                if (_wobbleTimer > 0.6f)
                {
                    transform.rotation = _impactRotation;
                    _isWobbling = false;
                }
            }
        }

        private Vector3 EvaluatePosition(float t)
        {
            // İlk %40 boyunca oyuncunun nişan aldığı yola yakın uçar, sonra kasıtlı sapma belirginleşir
            float sabotageBlend = _hasSabotageCurve ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.92f, t)) : 1f;
            Vector3 blendedTarget = Vector3.Lerp(_initialAimEndPos, _finalEndPos, sabotageBlend);
            Vector3 linear = Vector3.Lerp(_startPos, blendedTarget, t);

            // Doğal yerçekimi parabolü
            float arc = 4f * _arcHeight * t * (1f - t);
            linear.y += arc;
            return linear;
        }
    }

    /// <summary>İsabette saman tozu / ıskada toprak serpintisi: birkaç küçük kırıntı saçılır, düşer ve söner.</summary>
    public class ArcheryDebrisPuff : MonoBehaviour
    {
        private struct Bit
        {
            public Transform T;
            public Vector3 Vel;
            public Vector3 Spin;
            public Vector3 Scale;
        }

        private readonly List<Bit> _bits = new List<Bit>();
        private float _age;
        private float _life = 0.9f;
        private Material _mat;

        public static void Spawn(Vector3 position, Vector3 outward, Color color, int count, float speed)
        {
            GameObject go = new GameObject("ArcheryDebrisPuff");
            go.transform.position = position;
            ArcheryDebrisPuff puff = go.AddComponent<ArcheryDebrisPuff>();
            puff.Build(outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector3.up, color, count, speed);
        }

        private void Build(Vector3 outward, Color color, int count, float speed)
        {
            _mat = TrainingVisualUtils.CreateMaterial(color, 0.05f);
            for (int i = 0; i < count; i++)
            {
                bool sliver = (i % 2) == 0;
                Vector3 scale = sliver
                    ? new Vector3(0.006f, 0.006f, UnityEngine.Random.Range(0.035f, 0.07f))   // saman çöpü
                    : Vector3.one * UnityEngine.Random.Range(0.012f, 0.024f);                // toz topağı
                GameObject b = TrainingVisualUtils.CreatePart("Bit", PrimitiveType.Cube, transform,
                    UnityEngine.Random.insideUnitSphere * 0.04f, UnityEngine.Random.rotation.eulerAngles, scale, _mat);
                Renderer r = b.GetComponent<Renderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Vector3 dir = (outward + UnityEngine.Random.insideUnitSphere * 0.85f + Vector3.up * 0.35f).normalized;
                _bits.Add(new Bit
                {
                    T = b.transform,
                    Vel = dir * speed * UnityEngine.Random.Range(0.45f, 1.0f),
                    Spin = UnityEngine.Random.insideUnitSphere * 720f,
                    Scale = scale
                });
            }
            _life = UnityEngine.Random.Range(0.75f, 1.0f);
        }

        private void Update()
        {
            _age += Time.deltaTime;
            float k = Mathf.Clamp01(_age / _life);
            for (int i = 0; i < _bits.Count; i++)
            {
                Bit b = _bits[i];
                if (b.T == null) continue;
                b.Vel += Vector3.down * (4.5f * Time.deltaTime);
                b.Vel *= 1f - 2.2f * Time.deltaTime; // hava direnci: saman yavaşça süzülür
                b.T.position += b.Vel * Time.deltaTime;
                b.T.Rotate(b.Spin * Time.deltaTime, Space.Self);
                b.T.localScale = b.Scale * (1f - k * k);
                _bits[i] = b;
            }
            if (_age >= _life)
            {
                if (_mat != null) Destroy(_mat);
                Destroy(gameObject);
            }
        }
    }

    /// <summary>
    /// Okçuluğa özel yumuşak, yordamsal sesler (Core'daki keskin "arcade" sesleri yerine): boğuk kiriş sesi, samana tok
    /// saplanma, toprağa düşük gümleme, yay gerilirken hafif gıcırtı.
    /// </summary>
    public static class ArcherySounds
    {
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();
        private const int Rate = 44100;

        public static AudioClip Get(string key)
        {
            if (Cache.TryGetValue(key, out AudioClip c) && c != null) return c;
            switch (key)
            {
                case "release": c = Release(); break;
                case "straw": c = Thud("Archery_Straw", 0.22f, 92f, 48f, 0.7f, 5); break;
                case "ground": c = Thud("Archery_Ground", 0.18f, 70f, 40f, 0.45f, 9); break;
                case "creak": c = Creak(); break;
                case "flutter": c = Flutter(); break;
            }
            if (c != null) Cache[key] = c;
            return c;
        }

        /// <summary>Kirişin boğuk "tok" sesi + kısa tüy hışırtısı.</summary>
        private static AudioClip Release()
        {
            float dur = 0.32f;
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random rng = new System.Random(3);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float freq = Mathf.Lerp(128f, 82f, t / dur);
                phase += 2f * Mathf.PI * freq / Rate;
                float body = (Mathf.Sin(phase) + 0.3f * Mathf.Sin(phase * 2.01f)) * Mathf.Exp(-t * 26f);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.12f * (raw - lp);
                float hiss = lp * Mathf.Exp(-t * 14f) * 0.9f;
                d[i] = (body * 0.55f + hiss) * 0.7f;
            }
            AudioClip clip = AudioClip.Create("Archery_Release", n, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        private static AudioClip Thud(string name, float dur, float f0, float f1, float noiseAmt, int seed)
        {
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random rng = new System.Random(seed);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = t / dur;
                phase += 2f * Mathf.PI * Mathf.Lerp(f0, f1, u) / Rate;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.18f * (raw - lp);
                float env = Mathf.Exp(-t * 22f);
                d[i] = (Mathf.Sin(phase) * 0.8f + lp * noiseAmt * Mathf.Exp(-t * 30f) * 1.6f) * env * 0.85f;
            }
            AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        /// <summary>Boynuz-sinir yayın gerilirken çıkardığı alçak, kesik gıcırtı.</summary>
        private static AudioClip Creak()
        {
            float dur = 0.55f;
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random rng = new System.Random(11);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = t / dur;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.05f * (raw - lp);
                float grain = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(38f, 24f, u) * t);
                float env = Mathf.Sin(u * Mathf.PI) * 0.8f;
                d[i] = lp * grain * env * 1.6f;
            }
            AudioClip clip = AudioClip.Create("Archery_Creak", n, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        /// <summary>Okun yanından geçerken kısa tüy hışırtısı (ıskada).</summary>
        private static AudioClip Flutter()
        {
            float dur = 0.26f;
            int n = Mathf.FloorToInt(Rate * dur);
            float[] d = new float[n];
            System.Random rng = new System.Random(23);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float u = t / dur;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.09f * (raw - lp);
                float flap = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 60f * t);
                d[i] = lp * flap * Mathf.Sin(u * Mathf.PI) * 0.8f;
            }
            AudioClip clip = AudioClip.Create("Archery_Flutter", n, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
