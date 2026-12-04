using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace TrainingMiniGames.Core
{
    public static class TrainingVisualUtils
    {
        private static Material _urpLitTemplate;
        private static TMP_FontAsset _turkishFallbackFont;
        private static readonly Dictionary<string, AudioClip> _sfxCache = new Dictionary<string, AudioClip>();

        public static Material CreateMaterial(
            Color baseColor,
            float smoothness = 0.25f,
            float metallic = 0f,
            Color? emissionColor = null)
        {
            Material mat = CreateBaseUrpMaterial();
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", baseColor);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", baseColor);
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", smoothness);
            }
            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", metallic);
            }

            if (emissionColor.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", emissionColor.Value);
                }
            }

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                mat = PersistEditorMaterial(mat, baseColor, smoothness, metallic, emissionColor);
            }
#endif

            return mat;
        }

#if UNITY_EDITOR
        private static Material PersistEditorMaterial(
            Material mat,
            Color baseColor,
            float smoothness,
            float metallic,
            Color? emissionColor)
        {
            const string folderPath = "Assets/Materials/TrainingMiniGames";
            if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Materials"))
            {
                UnityEditor.AssetDatabase.CreateFolder("Assets", "Materials");
            }
            if (!UnityEditor.AssetDatabase.IsValidFolder(folderPath))
            {
                UnityEditor.AssetDatabase.CreateFolder("Assets/Materials", "TrainingMiniGames");
            }

            Color32 c = baseColor;
            string emTag = emissionColor.HasValue ? "_E" + ((Color32)emissionColor.Value).r + "_" + ((Color32)emissionColor.Value).g : "";
            string matName = $"TMG_{c.r:X2}{c.g:X2}{c.b:X2}_S{Mathf.RoundToInt(smoothness * 100)}_M{Mathf.RoundToInt(metallic * 100)}{emTag}.mat";
            string assetPath = folderPath + "/" + matName;

            Material existing = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                Object.DestroyImmediate(mat);
                return existing;
            }

            UnityEditor.AssetDatabase.CreateAsset(mat, assetPath);
            return mat;
        }
#endif

        private static Material CreateBaseUrpMaterial()
        {
            if (_urpLitTemplate == null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
                if (urpLit != null)
                {
                    _urpLitTemplate = new Material(urpLit);
                }
                else
                {
                    // URP projelerinde primitive varsayılan materyalini kopyalamak pembe shader riskini sıfırlar
                    GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Renderer rend = temp.GetComponent<Renderer>();
                    if (rend != null && rend.sharedMaterial != null)
                    {
                        _urpLitTemplate = new Material(rend.sharedMaterial);
                    }
                    else
                    {
                        _urpLitTemplate = new Material(Shader.Find("Standard"));
                    }

                    if (Application.isPlaying)
                    {
                        Object.Destroy(temp);
                    }
                    else
                    {
                        Object.DestroyImmediate(temp);
                    }
                }
            }

            return new Material(_urpLitTemplate);
        }

        public static GameObject CreatePart(
            string name,
            PrimitiveType primitiveType,
            Transform parent,
            Vector3 localPosition,
            Vector3 localEulerAngles,
            Vector3 localScale,
            Material material,
            bool removeCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(primitiveType);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localEulerAngles = localEulerAngles;
            go.transform.localScale = localScale;

            if (removeCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Object.Destroy(col);
                    else Object.DestroyImmediate(col);
                }
            }

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }

            return go;
        }

        public static void EnsureTurkishFontSupport(TextMeshProUGUI tmp)
        {
            if (tmp == null) return;

            if (_turkishFallbackFont == null)
            {
                string[] preferredOsFonts = { "Helvetica Neue", "Arial", "Helvetica", "Segoe UI", "DejaVu Sans" };
                Font osFont = Font.CreateDynamicFontFromOSFont(preferredOsFonts, 42);
                if (osFont != null)
                {
                    _turkishFallbackFont = TMP_FontAsset.CreateFontAsset(osFont);
                    if (_turkishFallbackFont != null)
                    {
                        _turkishFallbackFont.name = "Runtime_Turkish_Fallback_SDF";
                    }
                }
            }

            if (tmp.font == null && TMP_Settings.defaultFontAsset != null)
            {
                tmp.font = TMP_Settings.defaultFontAsset;
            }

            if (_turkishFallbackFont != null)
            {
                if (tmp.font == null)
                {
                    tmp.font = _turkishFallbackFont;
                }
                else
                {
                    if (tmp.font.fallbackFontAssetTable == null)
                    {
                        tmp.font.fallbackFontAssetTable = new List<TMP_FontAsset>();
                    }
                    if (!tmp.font.fallbackFontAssetTable.Contains(_turkishFallbackFont))
                    {
                        tmp.font.fallbackFontAssetTable.Add(_turkishFallbackFont);
                    }
                }
            }
        }

        public static AudioClip GetProceduralSfx(string key)
        {
            if (_sfxCache.TryGetValue(key, out AudioClip cached) && cached != null)
            {
                return cached;
            }

            AudioClip clip = null;
            switch (key)
            {
                case "bow_release":
                    clip = CreateTwangClip("SFX_BowRelease", 0.24f, 195f, 95f);
                    break;
                case "arrow_hit":
                    clip = CreateThudClip("SFX_ArrowHit", 0.16f, 130f, 52f);
                    break;
                case "arrow_miss":
                    clip = CreateWhooshClip("SFX_ArrowMiss", 0.30f, 0.55f);
                    break;
                case "sabotage_slip":
                    clip = CreateSlideClip("SFX_SabotageSlip", 0.26f, 440f, 220f);
                    break;
                case "sword_swing":
                    clip = CreateWhooshClip("SFX_SwordSwing", 0.20f, 0.85f);
                    break;
                case "sword_hit":
                    clip = CreateThudClip("SFX_SwordHit", 0.18f, 165f, 65f);
                    break;
                case "sword_graze":
                    clip = CreateClangClip("SFX_SwordGraze", 0.26f, 780f, 1180f);
                    break;
                case "sword_whiff":
                    clip = CreateWhooshClip("SFX_SwordWhiff", 0.28f, 0.45f);
                    break;
                case "round_complete":
                    clip = CreateChimeClip("SFX_RoundComplete", 0.55f);
                    break;
            }

            if (clip != null)
            {
                _sfxCache[key] = clip;
            }
            return clip;
        }

        private static AudioClip CreateTwangClip(string name, float duration, float startFreq, float endFreq)
        {
            int sampleRate = 44100;
            int samples = Mathf.Max(1, Mathf.FloorToInt(sampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float env = Mathf.Exp(-t * 9f);
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += (2f * Mathf.PI * freq) / sampleRate;
                float wave = Mathf.Sin(phase) * 0.65f + Mathf.Sin(phase * 2.02f) * 0.25f + Mathf.Sin(phase * 3.1f) * 0.1f;
                data[i] = wave * env * 0.65f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateThudClip(string name, float duration, float startFreq, float endFreq)
        {
            int sampleRate = 44100;
            int samples = Mathf.Max(1, Mathf.FloorToInt(sampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;
            System.Random rng = new System.Random(17);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float env = Mathf.Exp(-t * 16f);
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += (2f * Mathf.PI * freq) / sampleRate;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 32f) * 0.45f;
                data[i] = (Mathf.Sin(phase) * 0.8f + noise) * env * 0.8f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateWhooshClip(string name, float duration, float brightness)
        {
            int sampleRate = 44100;
            int samples = Mathf.Max(1, Mathf.FloorToInt(sampleRate * duration));
            float[] data = new float[samples];
            System.Random rng = new System.Random(42);
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float env = Mathf.Sin(t * Mathf.PI);
                float raw = (float)rng.NextDouble() * 2f - 1f;
                float alpha = Mathf.Lerp(0.05f, 0.28f * brightness, env);
                lp += alpha * (raw - lp);
                data[i] = lp * env * 0.7f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSlideClip(string name, float duration, float startFreq, float endFreq)
        {
            int sampleRate = 44100;
            int samples = Mathf.Max(1, Mathf.FloorToInt(sampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float env = Mathf.Sin(t * Mathf.PI) * Mathf.Exp(-t * 2.5f);
                float freq = Mathf.Lerp(startFreq, endFreq, t * t);
                phase += (2f * Mathf.PI * freq) / sampleRate;
                data[i] = Mathf.Sin(phase) * env * 0.45f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateClangClip(string name, float duration, float f1, float f2)
        {
            int sampleRate = 44100;
            int samples = Mathf.Max(1, Mathf.FloorToInt(sampleRate * duration));
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float time = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 10f);
                float wave = Mathf.Sin(2f * Mathf.PI * f1 * time) * 0.45f
                           + Mathf.Sin(2f * Mathf.PI * f2 * time) * 0.35f
                           + Mathf.Sin(2f * Mathf.PI * (f2 * 1.47f) * time) * 0.20f;
                data[i] = wave * env * 0.5f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateChimeClip(string name, float duration)
        {
            int sampleRate = 44100;
            int samples = Mathf.Max(1, Mathf.FloorToInt(sampleRate * duration));
            float[] data = new float[samples];
            float[] freqs = { 392f, 493.88f, 440f };

            for (int i = 0; i < samples; i++)
            {
                float time = (float)i / sampleRate;
                float t = (float)i / samples;
                int noteIdx = Mathf.Clamp(Mathf.FloorToInt(t * freqs.Length), 0, freqs.Length - 1);
                float localT = (t * freqs.Length) - noteIdx;
                float env = Mathf.Exp(-localT * 5f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freqs[noteIdx] * time) * env * 0.45f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
