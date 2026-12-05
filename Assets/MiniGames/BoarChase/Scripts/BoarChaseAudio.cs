using System.Collections.Generic;
using UnityEngine;

namespace MiniGames.BoarChase
{
    public static class BoarChaseAudio
    {
        private static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();

        public static AudioClip GetClip(string key)
        {
            if (Cache.TryGetValue(key, out AudioClip cached) && cached != null)
            {
                return cached;
            }

            AudioClip clip = null;
            switch (key)
            {
                case "boar_grunt":
                    clip = CreateBoarGruntClip("SFX_BoarGrunt", 0.48f, 76f, 48f);
                    break;
                case "boar_charge":
                    clip = CreateBoarGruntClip("SFX_BoarCharge", 0.68f, 112f, 52f);
                    break;
                case "boar_near_miss":
                    clip = CreateBoarGruntClip("SFX_BoarNearMiss", 0.55f, 134f, 44f);
                    break;
                case "footstep":
                    clip = CreateImpactClip("SFX_Footstep", 0.09f, 105f, 0.52f);
                    break;
                case "hoofbeat":
                    clip = CreateImpactClip("SFX_Hoofbeat", 0.12f, 68f, 0.85f);
                    break;
                case "jump":
                    // Eskiden yükselen sinüs ("boing"); artık ayak altında yaprak/çalı hışırtısı
                    clip = CreateLeafRustleClip("SFX_Jump", 0.22f, 404);
                    break;
                case "stumble":
                    clip = CreateImpactClip("SFX_Stumble", 0.26f, 62f, 0.95f);
                    break;
                case "mud":
                    clip = CreateNoiseBurstClip("SFX_Mud", 0.24f, 0.16f);
                    break;
                case "twig_snap":
                    clip = CreateTwigSnapClip("SFX_TwigSnap", 0.14f);
                    break;
                case "heartbeat":
                    clip = CreateHeartbeatClip("SFX_Heartbeat", 0.44f);
                    break;
                case "breath":
                    clip = CreateBreathClip("SFX_HeavyBreath", 0.46f);
                    break;
                case "flashlight_flicker":
                    clip = CreateTwigSnapClip("SFX_FlashlightClick", 0.06f);
                    break;
                case "victory":
                    // Kuleye varış: kapı çarpması + akor yerine kulenin tahta döşemesine iki tok adım
                    clip = CreateDeckStepsClip("SFX_SafeHaven", 0.7f);
                    break;
                case "forest_wind":
                    // Gündüz ormanı: yapraklarda yumuşak rüzgâr + uzakta seyrek kuş (eski 55 Hz gerilim uğultusu kaldırıldı)
                    clip = CreateDaytimeForestClip("AMB_Forest", 9f);
                    break;
                case "arrow_thunk":
                    // Okun toprağa / ağaca saplandığı kısa, tok ses
                    clip = CreateImpactClip("SFX_ArrowThunk", 0.16f, 210f, 0.75f);
                    break;
                case "boar_death":
                    // Domuzun uzun, alçalan son böğürtüsü
                    clip = CreateBoarGruntClip("SFX_BoarDeath", 1.35f, 128f, 30f);
                    break;
            }

            if (clip != null)
            {
                Cache[key] = clip;
            }
            return clip;
        }

        private static AudioClip CreateBoarGruntClip(string name, float duration, float startFreq, float endFreq)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(101);
            float phase = 0f;
            float lpNoise = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(Mathf.Clamp01(t * 1.12f) * Mathf.PI) * Mathf.Exp(-t * 1.55f);
                float growlMod = 1f + 0.24f * Mathf.Sin(t * 58f * Mathf.PI);
                float freq = Mathf.Lerp(startFreq, endFreq, t) * growlMod;
                phase += (2f * Mathf.PI * freq) / sr;

                float voice = Mathf.Sin(phase) * 0.50f
                            + Mathf.Sin(phase * 1.51f) * 0.28f
                            + Mathf.Sign(Mathf.Sin(phase * 0.5f)) * 0.22f;

                float rawNoise = (float)rng.NextDouble() * 2f - 1f;
                lpNoise += 0.09f * (rawNoise - lpNoise);

                data[i] = Mathf.Clamp((voice * 0.75f + lpNoise * 0.62f) * env * 0.95f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateHeartbeatClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                // Çift vuruşlu kalp atışı: lub (t=0.0) + dub (t=0.16)
                float lub = 0f;
                if (t < 0.14f)
                {
                    float u = t / 0.14f;
                    lub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(66f, 34f, u) * t) * Mathf.Exp(-u * 6.5f);
                }

                float dub = 0f;
                if (t >= 0.16f && t < 0.36f)
                {
                    float dt2 = t - 0.16f;
                    float u = dt2 / 0.20f;
                    dub = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(54f, 28f, u) * dt2) * Mathf.Exp(-u * 7.5f) * 0.78f;
                }

                data[i] = Mathf.Clamp((lub + dub) * 0.95f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBreathClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(212);
            float lp = 0f;
            float hp = 0f;
            float prev = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * Mathf.PI);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += 0.14f * (raw - lp);
                hp = 0.85f * (hp + lp - prev);
                prev = lp;
                data[i] = Mathf.Clamp(hp * env * 1.15f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateTwigSnapClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(515);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float snap1 = Mathf.Exp(-t * 42f);
                float snap2 = t > 0.28f ? Mathf.Exp(-(t - 0.28f) * 55f) * 0.65f : 0f;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                data[i] = raw * (snap1 + snap2) * 0.75f;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateImpactClip(string name, float duration, float baseFreq, float gain)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(33);
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Exp(-t * 16f);
                float freq = Mathf.Lerp(baseFreq, baseFreq * 0.38f, t);
                phase += (2f * Mathf.PI * freq) / sr;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 26f) * 0.55f;
                data[i] = (Mathf.Sin(phase) * 0.72f + noise) * env * gain;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseBurstClip(string name, float duration, float cutoff)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(77);
            float lp = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = Mathf.Sin(t * Mathf.PI) * 0.65f;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp += cutoff * (raw - lp);
                data[i] = lp * env;
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateLeafRustleClip(string name, float duration, int seed)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(seed);
            float lp = 0f;
            float hpPrev = 0f;
            float hp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float env = t < 0.15f ? t / 0.15f : Mathf.Pow(1f - (t - 0.15f) / 0.85f, 2f);
                // Kırık kırık hışırtı: gürültüye seyrek tıkırtılar
                float raw = (float)rng.NextDouble() * 2f - 1f;
                if (rng.NextDouble() < 0.004) raw *= 3f;
                lp += 0.35f * (raw - lp);
                hp = 0.9f * (hp + lp - hpPrev);
                hpPrev = lp;
                data[i] = Mathf.Clamp(hp * env * 0.55f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDeckStepsClip(string name, float duration)
        {
            int sr = 44100;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(88);
            float[] starts = { 0f, 0.32f };
            for (int i = 0; i < n; i++)
            {
                float time = (float)i / sr;
                float v = 0f;
                for (int s = 0; s < starts.Length; s++)
                {
                    float lt = time - starts[s];
                    if (lt < 0f) continue;
                    float e = Mathf.Exp(-lt * 26f);
                    // Tahta döşemenin tok gümbürtüsü + kısa tahta tıkırtısı
                    v += e * (Mathf.Sin(2f * Mathf.PI * 118f * lt) * 0.55f + Mathf.Sin(2f * Mathf.PI * 262f * lt) * 0.18f) * (s == 0 ? 1f : 0.8f);
                    v += ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-lt * 90f) * 0.18f;
                }
                data[i] = Mathf.Clamp(v * 0.8f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDaytimeForestClip(string name, float duration)
        {
            int sr = 22050;
            int n = Mathf.Max(1, Mathf.FloorToInt(sr * duration));
            float[] data = new float[n];
            System.Random rng = new System.Random(909);
            float lp1 = 0f;
            float lp2 = 0f;
            float leafLp = 0f;
            float leafPrev = 0f;
            float leafHp = 0f;

            // Uzakta seyrek kuş: iki kısa ötüş (konumlar sabit; döngü 9 sn, tekrar belli olmasın diye düzensiz)
            float[] birdAt = { 1.3f, 1.55f, 5.2f, 6.9f, 7.08f };
            float[] birdFreq = { 2950f, 3350f, 2500f, 3700f, 3500f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float time = (float)i / sr;
                float raw = (float)rng.NextDouble() * 2f - 1f;
                lp1 += 0.03f * (raw - lp1);
                lp2 += 0.02f * (lp1 - lp2);

                // Yapraklarda hışırdayan rüzgâr (yüksek geçirgen, yavaş kabaran); döngü uçlarında eşit
                leafLp += 0.25f * (raw - leafLp);
                leafHp = 0.97f * (leafHp + leafLp - leafPrev);
                leafPrev = leafLp;
                float swell = 0.55f + 0.30f * Mathf.Sin(t * Mathf.PI * 2f) + 0.15f * Mathf.Sin(t * Mathf.PI * 6f + 1.1f);

                float birds = 0f;
                for (int b = 0; b < birdAt.Length; b++)
                {
                    float bt = time - birdAt[b];
                    if (bt < 0f || bt > 0.16f) continue;
                    float be = Mathf.Sin(bt / 0.16f * Mathf.PI);
                    float f = birdFreq[b] * (1f + 0.12f * Mathf.Sin(bt * 70f));
                    birds += Mathf.Sin(2f * Mathf.PI * f * bt) * be * be * 0.06f;
                }

                // Döngü sınırında çıt olmasın: ilk/son 0.2 sn yumuşak geçiş
                float edge = Mathf.Clamp01(Mathf.Min(time, duration - time) / 0.2f);
                data[i] = Mathf.Clamp((lp2 * 0.9f + leafHp * 0.10f) * swell * (0.85f + 0.15f * edge) + birds, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
