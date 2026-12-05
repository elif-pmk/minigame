using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Locations
{
    /// <summary>
    /// Hikâye zinciri boyunca TEK, sürekli gün saati. Her sahne kendi güneşini/ortamını elle kurmak yerine zincirdeki
    /// yerine karşılık gelen <see cref="Stage"/>'i uygular; böylece sahneler arası kesmelerde ışık sıçramaz, her oyunda
    /// biraz daha geç / alçak / sıcak olur ve Chapter I'de İmparator divana geldiğinde gün batar.
    ///
    /// Bir ön ayar (<see cref="Preset"/>): güneş yüksekliği + pusulası, renk, şiddet, gölge, ortam (üç tonlu; orta ton
    /// <see cref="LocationAtmosphere.SetAmbient"/>), dolgu ışığı, sis, gök/arka plan rengi, PostFx ipuçları (pozlama,
    /// sıcaklık) ve iç mekân kandil çarpanı (gündüz 0 → akşam/gece 1).
    ///
    /// Pusula: <c>Azimuth</c> güneşin bulunduğu yön (90 = doğu, 180 = güney, 270 = batı), sahnenin "kuzey" eksenine
    /// göre. Kuzey verilmezse dünya +Z kuzeydir. Işığın gittiği yön güneşin tam tersidir.
    /// Güneş ufkun altındayken (alacakaranlık / gece) yönlü ışık gökyüzü yansıması / ay ışığı olarak kalır (çok zayıf,
    /// soğuk); asıl aydınlığı kandiller verir.
    /// İç mekânlar: <see cref="ApplyInterior"/> (sis kapalı, ortam ölçekli) ve pencere ışığı için
    /// <see cref="WindowRotation"/>.
    /// </summary>
    public static class StoryTimeOfDay
    {
        /// <summary>Zincirdeki sıra: her biri bir öncekinden biraz daha geç (Dawn / gece hariç).</summary>
        public enum Stage
        {
            Dawn,               // şafak (Ch2 sonu)
            EarlyMorning,       // ~20°  Ahır, Ch2 oda sabahı
            Morning,            // ~30°  Mabeyn (dış→lala), Ch2 harem/bahçe
            MidMorning,         // ~35°  Ch2 Okçuluk (talimhane)
            LateMorning,        // ~40°  Tambur ve Gazel (Lala'nın odası)
            Midday,             // ~48°  Mabeyn (lala→harem), Ch2 Kılıç
            Noon,               // ~55°  Saklambaç
            EarlyAfternoon,     // ~48°  Adaçayı (annenin odası)
            Afternoon,          // ~38°  Harem yürüyüşü (bahçeye)
            LateAfternoon,      // ~25°  Aşık Kemiği
            LateAfternoonLow,   // ~18°  Ch2 Mabeyn (dış→divan)
            GoldenHour,         // ~13°  Aşık Kemiği sonu, Ch2 Divan girişi
            GoldenLow,          // ~9°   Harem yürüyüşü (harem ana kapısına)
            PreSunset,          // ~5°   Mabeyn (harem→divan), Ch1 Divan girişi
            Sunset,             // ~1°   Divan: İmparator ayakta
            Dusk,               // ufkun altı  Divan çıkışı, Mabeyn (divan→harem)
            EarlyNight,         // gece başı  Harem yürüyüşü (ana kapı→oda)
            Night               // gece  Şehzadenin odası
        }

        public struct Preset
        {
            public float Elevation;       // derece (yönlü ışığın yüksekliği)
            public float Azimuth;         // güneşin bulunduğu yön (kuzeye göre, derece)
            public Color SunColor;
            public float SunIntensity;
            public float ShadowStrength;
            public Color Ambient;         // üç tonlu ortamın orta tonu (dış mekân)
            public float SkyBoost;
            public float GroundScale;
            public Color FillColor;       // gölgesiz karşı ışık (sahnede varsa)
            public float FillIntensity;
            public Color FogColor;
            public float FogDensity;      // dış mekân sisi (0 = yok)
            public Color SkyColor;        // kamera arka planı / pencere camı
            public float Exposure;        // PostFx pozlama (EV)
            public float Warmth;          // 0 = nötr gün, 1 = sıcak akşam (PostFx tonu)
            public float Lamps;           // iç mekân kandil/fener çarpanı (0 gündüz, 1 gece)
            public bool BelowHorizon;     // güneş batmış: yönlü ışık = gök / ay
        }

        private static Color C(float r, float g, float b)
        {
            return new Color(r, g, b, 1f);
        }

        private static readonly Preset[] Table =
        {
            // Dawn: soluk, mavimsi ilk ışık; kandiller sönük
            new Preset { Elevation = 3f, Azimuth = 92f, SunColor = C(0.74f, 0.76f, 0.98f), SunIntensity = 0.35f, ShadowStrength = 0.5f,
                Ambient = C(0.28f, 0.32f, 0.45f), SkyBoost = 1.2f, GroundScale = 0.5f, FillColor = C(0.62f, 0.70f, 1f), FillIntensity = 0.2f,
                FogColor = C(0.42f, 0.48f, 0.62f), FogDensity = 0.009f, SkyColor = C(0.30f, 0.38f, 0.56f), Exposure = 0.1f, Warmth = 0.2f, Lamps = 0f },
            // EarlyMorning ~20°: taze, hafif serin beyaz
            new Preset { Elevation = 20f, Azimuth = 105f, SunColor = C(0.98f, 0.94f, 0.86f), SunIntensity = 1.15f, ShadowStrength = 0.65f,
                Ambient = C(0.46f, 0.47f, 0.48f), SkyBoost = 1.4f, GroundScale = 0.5f, FillColor = C(0.75f, 0.84f, 1f), FillIntensity = 0.32f,
                FogColor = C(0.80f, 0.85f, 0.88f), FogDensity = 0.0055f, SkyColor = C(0.62f, 0.76f, 0.90f), Exposure = 0.1f, Warmth = 0f, Lamps = 0f },
            // Morning ~30°
            new Preset { Elevation = 30f, Azimuth = 120f, SunColor = C(1f, 0.95f, 0.86f), SunIntensity = 1.25f, ShadowStrength = 0.7f,
                Ambient = C(0.47f, 0.46f, 0.43f), SkyBoost = 1.38f, GroundScale = 0.48f, FillColor = C(0.76f, 0.84f, 1f), FillIntensity = 0.3f,
                FogColor = C(0.82f, 0.84f, 0.85f), FogDensity = 0.005f, SkyColor = C(0.60f, 0.75f, 0.92f), Exposure = 0.1f, Warmth = 0.05f, Lamps = 0f },
            // MidMorning ~35°
            new Preset { Elevation = 35f, Azimuth = 132f, SunColor = C(1f, 0.95f, 0.87f), SunIntensity = 1.3f, ShadowStrength = 0.7f,
                Ambient = C(0.48f, 0.46f, 0.42f), SkyBoost = 1.38f, GroundScale = 0.48f, FillColor = C(0.77f, 0.84f, 1f), FillIntensity = 0.3f,
                FogColor = C(0.83f, 0.84f, 0.84f), FogDensity = 0.0048f, SkyColor = C(0.59f, 0.75f, 0.93f), Exposure = 0.09f, Warmth = 0.05f, Lamps = 0f },
            // LateMorning ~40°
            new Preset { Elevation = 40f, Azimuth = 142f, SunColor = C(1f, 0.96f, 0.88f), SunIntensity = 1.32f, ShadowStrength = 0.72f,
                Ambient = C(0.48f, 0.46f, 0.42f), SkyBoost = 1.36f, GroundScale = 0.46f, FillColor = C(0.78f, 0.85f, 1f), FillIntensity = 0.28f,
                FogColor = C(0.84f, 0.84f, 0.83f), FogDensity = 0.0045f, SkyColor = C(0.58f, 0.74f, 0.93f), Exposure = 0.08f, Warmth = 0.05f, Lamps = 0f },
            // Midday ~48°
            new Preset { Elevation = 48f, Azimuth = 160f, SunColor = C(1f, 0.97f, 0.91f), SunIntensity = 1.38f, ShadowStrength = 0.75f,
                Ambient = C(0.48f, 0.46f, 0.43f), SkyBoost = 1.35f, GroundScale = 0.45f, FillColor = C(0.78f, 0.85f, 1f), FillIntensity = 0.27f,
                FogColor = C(0.84f, 0.85f, 0.84f), FogDensity = 0.004f, SkyColor = C(0.57f, 0.73f, 0.94f), Exposure = 0.07f, Warmth = 0.02f, Lamps = 0f },
            // Noon ~55°: nötr
            new Preset { Elevation = 55f, Azimuth = 180f, SunColor = C(1f, 0.98f, 0.94f), SunIntensity = 1.4f, ShadowStrength = 0.75f,
                Ambient = C(0.48f, 0.47f, 0.44f), SkyBoost = 1.35f, GroundScale = 0.45f, FillColor = C(0.78f, 0.85f, 1f), FillIntensity = 0.26f,
                FogColor = C(0.84f, 0.86f, 0.86f), FogDensity = 0.004f, SkyColor = C(0.56f, 0.73f, 0.94f), Exposure = 0.06f, Warmth = 0f, Lamps = 0f },
            // EarlyAfternoon ~48°
            new Preset { Elevation = 48f, Azimuth = 205f, SunColor = C(1f, 0.95f, 0.86f), SunIntensity = 1.35f, ShadowStrength = 0.75f,
                Ambient = C(0.48f, 0.45f, 0.41f), SkyBoost = 1.35f, GroundScale = 0.45f, FillColor = C(0.77f, 0.84f, 1f), FillIntensity = 0.27f,
                FogColor = C(0.85f, 0.84f, 0.81f), FogDensity = 0.0045f, SkyColor = C(0.58f, 0.73f, 0.92f), Exposure = 0.08f, Warmth = 0.1f, Lamps = 0f },
            // Afternoon ~38°
            new Preset { Elevation = 38f, Azimuth = 225f, SunColor = C(1f, 0.92f, 0.78f), SunIntensity = 1.3f, ShadowStrength = 0.75f,
                Ambient = C(0.48f, 0.44f, 0.38f), SkyBoost = 1.35f, GroundScale = 0.45f, FillColor = C(0.75f, 0.82f, 1f), FillIntensity = 0.27f,
                FogColor = C(0.86f, 0.82f, 0.76f), FogDensity = 0.005f, SkyColor = C(0.62f, 0.73f, 0.88f), Exposure = 0.1f, Warmth = 0.2f, Lamps = 0f },
            // LateAfternoon ~25°: sıcak
            new Preset { Elevation = 25f, Azimuth = 240f, SunColor = C(1f, 0.86f, 0.66f), SunIntensity = 1.22f, ShadowStrength = 0.78f,
                Ambient = C(0.47f, 0.42f, 0.35f), SkyBoost = 1.35f, GroundScale = 0.45f, FillColor = C(0.72f, 0.78f, 0.98f), FillIntensity = 0.26f,
                FogColor = C(0.86f, 0.80f, 0.70f), FogDensity = 0.006f, SkyColor = C(0.70f, 0.72f, 0.80f), Exposure = 0.12f, Warmth = 0.4f, Lamps = 0f },
            // LateAfternoonLow ~18°
            new Preset { Elevation = 18f, Azimuth = 248f, SunColor = C(1f, 0.80f, 0.58f), SunIntensity = 1.12f, ShadowStrength = 0.8f,
                Ambient = C(0.44f, 0.38f, 0.32f), SkyBoost = 1.35f, GroundScale = 0.43f, FillColor = C(0.69f, 0.74f, 0.96f), FillIntensity = 0.24f,
                FogColor = C(0.87f, 0.76f, 0.63f), FogDensity = 0.0065f, SkyColor = C(0.78f, 0.70f, 0.66f), Exposure = 0.13f, Warmth = 0.55f, Lamps = 0.15f },
            // GoldenHour ~13°
            new Preset { Elevation = 13f, Azimuth = 255f, SunColor = C(1f, 0.74f, 0.46f), SunIntensity = 1.05f, ShadowStrength = 0.82f,
                Ambient = C(0.42f, 0.35f, 0.29f), SkyBoost = 1.38f, GroundScale = 0.42f, FillColor = C(0.66f, 0.70f, 0.95f), FillIntensity = 0.22f,
                FogColor = C(0.88f, 0.72f, 0.56f), FogDensity = 0.007f, SkyColor = C(0.90f, 0.68f, 0.48f), Exposure = 0.15f, Warmth = 0.7f, Lamps = 0.3f },
            // GoldenLow ~9°: turuncu, uzun gölgeler, fenerler yanmaya başlar
            new Preset { Elevation = 9f, Azimuth = 262f, SunColor = C(1f, 0.66f, 0.38f), SunIntensity = 0.95f, ShadowStrength = 0.85f,
                Ambient = C(0.36f, 0.29f, 0.26f), SkyBoost = 1.42f, GroundScale = 0.4f, FillColor = C(0.60f, 0.62f, 0.92f), FillIntensity = 0.2f,
                FogColor = C(0.80f, 0.58f, 0.44f), FogDensity = 0.008f, SkyColor = C(0.92f, 0.58f, 0.38f), Exposure = 0.15f, Warmth = 0.8f, Lamps = 0.5f },
            // PreSunset ~5°
            new Preset { Elevation = 5f, Azimuth = 268f, SunColor = C(1f, 0.56f, 0.30f), SunIntensity = 0.85f, ShadowStrength = 0.85f,
                Ambient = C(0.29f, 0.23f, 0.23f), SkyBoost = 1.45f, GroundScale = 0.38f, FillColor = C(0.55f, 0.55f, 0.88f), FillIntensity = 0.18f,
                FogColor = C(0.62f, 0.42f, 0.36f), FogDensity = 0.009f, SkyColor = C(0.85f, 0.45f, 0.30f), Exposure = 0.15f, Warmth = 0.9f, Lamps = 0.65f },
            // Sunset ~1°: kızıl-turuncu
            new Preset { Elevation = 1.5f, Azimuth = 272f, SunColor = C(1f, 0.44f, 0.22f), SunIntensity = 0.7f, ShadowStrength = 0.8f,
                Ambient = C(0.22f, 0.18f, 0.20f), SkyBoost = 1.5f, GroundScale = 0.36f, FillColor = C(0.50f, 0.48f, 0.82f), FillIntensity = 0.16f,
                FogColor = C(0.45f, 0.30f, 0.30f), FogDensity = 0.01f, SkyColor = C(0.70f, 0.32f, 0.24f), Exposure = 0.15f, Warmth = 1f, Lamps = 0.8f },
            // Dusk: güneş battı; mavi-mor ortam, kandiller baskın (yönlü ışık = batıdaki gök yansıması)
            new Preset { Elevation = 4f, Azimuth = 276f, SunColor = C(0.55f, 0.45f, 0.75f), SunIntensity = 0.14f, ShadowStrength = 0.6f,
                Ambient = C(0.14f, 0.14f, 0.21f), SkyBoost = 1.5f, GroundScale = 0.35f, FillColor = C(0.45f, 0.50f, 0.82f), FillIntensity = 0.1f,
                FogColor = C(0.20f, 0.16f, 0.22f), FogDensity = 0.011f, SkyColor = C(0.20f, 0.15f, 0.28f), Exposure = 0.12f, Warmth = 0.65f, Lamps = 1f, BelowHorizon = true },
            // EarlyNight: doğudan yükselen ay, fenerler
            new Preset { Elevation = 25f, Azimuth = 120f, SunColor = C(0.55f, 0.62f, 0.85f), SunIntensity = 0.12f, ShadowStrength = 0.55f,
                Ambient = C(0.10f, 0.10f, 0.16f), SkyBoost = 1.5f, GroundScale = 0.35f, FillColor = C(0.42f, 0.48f, 0.80f), FillIntensity = 0.06f,
                FogColor = C(0.10f, 0.10f, 0.15f), FogDensity = 0.012f, SkyColor = C(0.06f, 0.07f, 0.13f), Exposure = 0.13f, Warmth = 0.55f, Lamps = 1f, BelowHorizon = true },
            // Night: ay ışığı, kandiller
            new Preset { Elevation = 40f, Azimuth = 150f, SunColor = C(0.52f, 0.60f, 0.88f), SunIntensity = 0.09f, ShadowStrength = 0.5f,
                Ambient = C(0.07f, 0.07f, 0.12f), SkyBoost = 1.45f, GroundScale = 0.4f, FillColor = C(0.40f, 0.46f, 0.78f), FillIntensity = 0.04f,
                FogColor = C(0.06f, 0.06f, 0.10f), FogDensity = 0.012f, SkyColor = C(0.025f, 0.03f, 0.065f), Exposure = 0.15f, Warmth = 0.5f, Lamps = 1f, BelowHorizon = true },
        };

        public static Preset Get(Stage stage)
        {
            int i = Mathf.Clamp((int)stage, 0, Table.Length - 1);
            return Table[i];
        }

        public static Preset Lerp(Stage a, Stage b, float t)
        {
            return Lerp(Get(a), Get(b), t);
        }

        public static Preset Lerp(Preset a, Preset b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Preset
            {
                Elevation = Mathf.Lerp(a.Elevation, b.Elevation, t),
                Azimuth = Mathf.LerpAngle(a.Azimuth, b.Azimuth, t),
                SunColor = Color.Lerp(a.SunColor, b.SunColor, t),
                SunIntensity = Mathf.Lerp(a.SunIntensity, b.SunIntensity, t),
                ShadowStrength = Mathf.Lerp(a.ShadowStrength, b.ShadowStrength, t),
                Ambient = Color.Lerp(a.Ambient, b.Ambient, t),
                SkyBoost = Mathf.Lerp(a.SkyBoost, b.SkyBoost, t),
                GroundScale = Mathf.Lerp(a.GroundScale, b.GroundScale, t),
                FillColor = Color.Lerp(a.FillColor, b.FillColor, t),
                FillIntensity = Mathf.Lerp(a.FillIntensity, b.FillIntensity, t),
                FogColor = Color.Lerp(a.FogColor, b.FogColor, t),
                FogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, t),
                SkyColor = Color.Lerp(a.SkyColor, b.SkyColor, t),
                Exposure = Mathf.Lerp(a.Exposure, b.Exposure, t),
                Warmth = Mathf.Lerp(a.Warmth, b.Warmth, t),
                Lamps = Mathf.Lerp(a.Lamps, b.Lamps, t),
                BelowHorizon = t < 0.5f ? a.BelowHorizon : b.BelowHorizon
            };
        }

        /// <summary>Sahne kuzeyinin dünya yaw'ı (derece). null → 0 (dünya +Z).</summary>
        public static float NorthYaw(Transform northRef)
        {
            return northRef != null ? YawOf(northRef.forward) : 0f;
        }

        public static float YawOf(Vector3 dir)
        {
            dir.y = 0f;
            return dir.sqrMagnitude > 0.0001f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : 0f;
        }

        /// <summary>Güneşin (ışığın) dönüşü: güneş Azimuth yönünde, ışık tersine gider.</summary>
        public static Quaternion SunRotation(Preset p, float northYaw)
        {
            return Quaternion.Euler(Mathf.Max(0.5f, p.Elevation), northYaw + p.Azimuth + 180f, 0f);
        }

        /// <summary>Pencereden içeri giren ışığın dönüşü (pencere → oda yönünde, ön ayarın yüksekliğiyle; [minElev, maxElev] arası).</summary>
        public static Quaternion WindowRotation(Preset p, Vector3 inward, float minElev = 8f, float maxElev = 60f)
        {
            float e = Mathf.Clamp(p.Elevation, minElev, maxElev);
            return Quaternion.Euler(e, YawOf(inward), 0f);
        }

        /// <summary>Dış mekân: güneş + ortam + sis. northRef: sahnenin kuzeyini gösteren nesne (forward = kuzey).</summary>
        public static Preset Apply(Light sun, Stage stage, Transform northRef = null)
        {
            Preset p = Get(stage);
            Apply(sun, p, NorthYaw(northRef));
            return p;
        }

        /// <summary>Dış mekân: güneş (northYaw'a göre) + ortam + sis.</summary>
        public static void Apply(Light sun, Preset p, float northYaw)
        {
            ApplySun(sun, p, SunRotation(p, northYaw));
            ApplyAmbient(p, 1f);
            ApplyFog(p, 1f);
        }

        /// <summary>
        /// İç mekân: ortam (ambientScale ile kısılmış), sis kapalı. sun verilirse pencere yönünde (inward) içeri girer;
        /// verilmezse sahnedeki yönlü ışıklara dokunmaz.
        /// </summary>
        public static void ApplyInterior(Preset p, float ambientScale, Light sun = null, Vector3 inward = default(Vector3), float sunScale = 1f)
        {
            ApplyAmbient(p, ambientScale);
            RenderSettings.fog = false;
            if (sun != null)
            {
                Vector3 dir = inward.sqrMagnitude > 0.0001f ? inward : Vector3.forward;
                ApplySun(sun, p, WindowRotation(p, dir));
                sun.intensity = p.SunIntensity * sunScale;
            }
        }

        public static void ApplySun(Light sun, Preset p, Quaternion rotation)
        {
            if (sun == null) return;
            sun.type = LightType.Directional;
            sun.enabled = true;
            sun.transform.rotation = rotation;
            sun.color = p.SunColor;
            sun.intensity = p.SunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = p.ShadowStrength;
            RenderSettings.sun = sun;
        }

        public static void ApplyAmbient(Preset p, float scale)
        {
            Color mid = new Color(p.Ambient.r * scale, p.Ambient.g * scale, p.Ambient.b * scale, 1f);
            LocationAtmosphere.SetAmbient(mid, p.SkyBoost, p.GroundScale);
        }

        public static void ApplyFog(Preset p, float densityScale)
        {
            float d = p.FogDensity * densityScale;
            RenderSettings.fog = d > 0.0001f;
            if (!RenderSettings.fog) return;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = p.FogColor;
            RenderSettings.fogDensity = d;
        }

        /// <summary>Gölgesiz dolgu ışığı (rengi ve şiddeti; yönü sahnenin).</summary>
        public static void ApplyFill(Light fill, Preset p, float scale = 1f)
        {
            if (fill == null) return;
            fill.color = p.FillColor;
            fill.intensity = p.FillIntensity * scale;
        }

        /// <summary>Kandil/fener şiddet çarpanı: gündüz dayFloor, gece 1.</summary>
        public static float LampFactor(Preset p, float dayFloor = 0f)
        {
            return Mathf.Lerp(dayFloor, 1f, Mathf.Clamp01(p.Lamps));
        }

        /// <summary>Ön ayara uygun PostFx: gündüz Day, akşam/gece Warm'a kayar; pozlama ve ton ön ayardan.</summary>
        public static LocationAtmosphere.PostFx PostFxFor(Preset p)
        {
            LocationAtmosphere.PostFx day = LocationAtmosphere.PostFx.Day;
            LocationAtmosphere.PostFx warm = LocationAtmosphere.PostFx.Warm;
            float w = p.BelowHorizon ? 1f : Mathf.Clamp01(p.Warmth);
            return new LocationAtmosphere.PostFx
            {
                Bloom = Mathf.Lerp(day.Bloom, warm.Bloom, w),
                BloomThreshold = Mathf.Lerp(day.BloomThreshold, warm.BloomThreshold, w),
                Vignette = Mathf.Lerp(day.Vignette, warm.Vignette, w),
                Exposure = p.Exposure,
                Contrast = Mathf.Lerp(day.Contrast, warm.Contrast, w),
                Saturation = Mathf.Lerp(day.Saturation, warm.Saturation, w),
                Tint = Tint(p)
            };
        }

        public static Volume ApplyPostFx(Camera cam, Preset p)
        {
            return LocationAtmosphere.ApplyPostFx(cam, PostFxFor(p));
        }

        /// <summary>Sahne içi geçişte (gün batımı) var olan Volume'un pozlama ve tonunu günceller.</summary>
        public static void UpdatePostFx(Volume v, Preset p)
        {
            if (v == null || v.sharedProfile == null) return;
            ColorAdjustments ca;
            if (v.sharedProfile.TryGet(out ca))
            {
                ca.postExposure.Override(p.Exposure);
                ca.colorFilter.Override(Tint(p));
            }
        }

        private static Color Tint(Preset p)
        {
            float w = Mathf.Clamp01(p.Warmth);
            return Color.Lerp(Color.white, new Color(1f, 0.94f, 0.86f, 1f), w);
        }

        /// <summary>Kamera arka planı (skybox yoksa) ön ayarın gök rengi.</summary>
        public static void ApplyBackground(Camera cam, Preset p)
        {
            if (cam == null) return;
            if (RenderSettings.skybox == null || cam.clearFlags == CameraClearFlags.SolidColor)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = p.SkyColor;
            }
        }
    }
}
