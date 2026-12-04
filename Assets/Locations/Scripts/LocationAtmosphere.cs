using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Locations
{
    /// <summary>
    /// Blender mekânlarının "karton" görünmemesi için sahne atmosferi yardımcıları.
    ///  - SetAmbient: düz (Flat) ortam ışığı yerine üç tonlu ortam ışığı. Tavana/göğe bakan yüzler aydınlık, aşağı bakanlar
    ///    koyu kalır; böylece kutunun her yüzü farklı tonda görünür ve hacim hissi gelir.
    ///  - ApplyPostFx: kameraya post-process açar ve küçük bir global Volume kurar (Neutral tonemapping: kandil/mum
    ///    ışığı beyaza patlamaz; hafif bloom: alevler parlar; hafif vinyet ve kontrast).
    /// Sadece kendi sahnesinde yaşar (sahne değişince Volume da yok olur), paylaşılan URP ayarlarına dokunmaz.
    /// </summary>
    public static class LocationAtmosphere
    {
        public struct PostFx
        {
            public float Bloom;        // 0 = kapalı
            public float BloomThreshold;
            public float Vignette;     // 0 = kapalı
            public float Exposure;     // EV
            public float Contrast;     // -100..100
            public float Saturation;   // -100..100
            public Color Tint;         // beyaz = nötr

            public static PostFx Warm => new PostFx
            {
                Bloom = 0.55f, BloomThreshold = 1.0f, Vignette = 0.22f, Exposure = 0.15f,
                Contrast = 10f, Saturation = 6f, Tint = new Color(1f, 0.97f, 0.92f, 1f)
            };

            public static PostFx Day => new PostFx
            {
                Bloom = 0.3f, BloomThreshold = 1.1f, Vignette = 0.16f, Exposure = 0.1f,
                Contrast = 8f, Saturation = 8f, Tint = Color.white
            };

            public static PostFx Nightmare => new PostFx
            {
                Bloom = 0.9f, BloomThreshold = 0.8f, Vignette = 0.3f, Exposure = 0.1f,
                Contrast = 14f, Saturation = -8f, Tint = new Color(0.94f, 0.94f, 1f, 1f)
            };
        }

        /// <summary>Düz ortam rengini üç tona açar (orta ton = verilen renk).</summary>
        public static void SetAmbient(Color mid, float skyBoost = 1.35f, float groundScale = 0.42f)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Scale(mid, skyBoost);
            RenderSettings.ambientEquatorColor = Scale(mid, 1f);
            RenderSettings.ambientGroundColor = Scale(mid, groundScale);
            RenderSettings.ambientIntensity = 1f;
        }

        /// <summary>Kameraya post-process açar ve sahneye global bir Volume ekler. Dönen Volume ile sonradan oynanabilir.</summary>
        public static Volume ApplyPostFx(Camera cam, PostFx p)
        {
            if (cam != null)
            {
                UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.renderPostProcessing = true;
                    data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                }
            }

            GameObject go = new GameObject("Location_PostFx");
            Volume v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 10f;
            VolumeProfile prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.name = "Location_PostFx_Profile";
            v.sharedProfile = prof;

            Tonemapping tm = prof.Add<Tonemapping>();
            tm.mode.Override(TonemappingMode.Neutral);

            if (p.Bloom > 0f)
            {
                Bloom b = prof.Add<Bloom>();
                b.intensity.Override(p.Bloom);
                b.threshold.Override(p.BloomThreshold);
                b.scatter.Override(0.62f);
                b.highQualityFiltering.Override(false);
                b.maxIterations.Override(5);
            }

            if (p.Vignette > 0f)
            {
                Vignette vg = prof.Add<Vignette>();
                vg.intensity.Override(p.Vignette);
                vg.smoothness.Override(0.45f);
            }

            ColorAdjustments ca = prof.Add<ColorAdjustments>();
            ca.postExposure.Override(p.Exposure);
            ca.contrast.Override(p.Contrast);
            ca.saturation.Override(p.Saturation);
            if (p.Tint.a > 0f && p.Tint != Color.white)
            {
                ca.colorFilter.Override(p.Tint);
            }
            return v;
        }

        private static Color Scale(Color c, float k)
        {
            return new Color(c.r * k, c.g * k, c.b * k, 1f);
        }
    }
}
