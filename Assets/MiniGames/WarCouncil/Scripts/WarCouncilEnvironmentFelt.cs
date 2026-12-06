using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.WarCouncil
{
    /// <summary>
    /// Ordugâh + otağın keçe diorama hâli: bütün prosedürel parçalar keçeye çevrilir (FeltWorld), çadır kuşaklarına,
    /// kilimlere, kapı perdesine ve sancağa dikiş izleri, gökyüzüne katmanlı keçe (akşamüstü / şafak), ışıkta yumuşak
    /// gölge ve hafif sıcak ortam, post-process keçe ayarı. Keçe karakterler (WarFigure rig'leri) bu çevirmenin dışında.
    /// </summary>
    public partial class WarCouncilEnvironment
    {
        private WarCouncilFeltSky _feltSky;
        private Texture2D _skyDusk, _skyDawn;

        private static readonly Color ThreadCream = new Color(0.88f, 0.80f, 0.62f);
        private static readonly Color ThreadBrown = new Color(0.40f, 0.28f, 0.18f);

        private static FeltWorld.Options FeltOptions()
        {
            FeltWorld.Options o = new FeltWorld.Options();
            o.extraDesaturate = 0.03f;
            return o;
        }

        /// <summary>Build sonunda: sahneyi keçeye çevir, dikişler, gök, post-process.</summary>
        private void FeltFinish()
        {
            BuildFeltStitches();
            FeltWorld.FeltifyHierarchy(transform, FeltOptions());

            // Sonradan takas edilen / yeni notlarda kullanılan malzemeler de keçe olsun
            _frameMat = FeltWorld.ConvertMaterial(_frameMat) ?? _frameMat;
            _frameBadMat = FeltWorld.ConvertMaterial(_frameBadMat) ?? _frameBadMat;
            _noteMat = FeltWorld.ConvertMaterial(_noteMat) ?? _noteMat;
            _noteReadMat = FeltWorld.ConvertMaterial(_noteReadMat) ?? _noteReadMat;

            _skyDusk = WarCouncilFeltSky.Layers(
                new[]
                {
                    new Color(0.36f, 0.27f, 0.30f), new Color(0.25f, 0.21f, 0.31f), new Color(0.37f, 0.29f, 0.39f),
                    new Color(0.86f, 0.53f, 0.37f), new Color(0.70f, 0.41f, 0.42f), new Color(0.52f, 0.35f, 0.45f),
                    new Color(0.38f, 0.30f, 0.48f), new Color(0.47f, 0.36f, 0.52f), new Color(0.24f, 0.21f, 0.38f),
                    new Color(0.16f, 0.15f, 0.28f)
                },
                new[] { 0f, 0.47f, 0.515f, 0.54f, 0.575f, 0.61f, 0.64f, 0.70f, 0.73f, 0.84f },
                new[] { 0f, 0f, 0.02f, 0.035f, 0.012f, 0.02f, 0.018f, 0.025f, 0.02f, 0.015f },
                new[] { 1f, 1f, 7f, 3f, 9f, 6f, 5f, 4f, 5f, 8f }, 41);
            _skyDawn = WarCouncilFeltSky.Layers(
                new[]
                {
                    new Color(0.50f, 0.53f, 0.62f), new Color(0.33f, 0.37f, 0.49f), new Color(0.46f, 0.48f, 0.62f),
                    new Color(0.92f, 0.76f, 0.60f), new Color(0.80f, 0.74f, 0.72f), new Color(0.70f, 0.70f, 0.80f),
                    new Color(0.52f, 0.60f, 0.78f), new Color(0.66f, 0.70f, 0.84f), new Color(0.42f, 0.50f, 0.72f),
                    new Color(0.34f, 0.42f, 0.64f)
                },
                new[] { 0f, 0.47f, 0.515f, 0.54f, 0.57f, 0.60f, 0.635f, 0.70f, 0.73f, 0.84f },
                new[] { 0f, 0f, 0.02f, 0.03f, 0.012f, 0.02f, 0.018f, 0.025f, 0.02f, 0.015f },
                new[] { 1f, 1f, 7f, 3f, 9f, 6f, 5f, 4f, 5f, 8f }, 43);
            _feltSky = WarCouncilFeltSky.Create(transform, _skyDusk);

            // Keçe post-process: doygunluk hafif kısık, kontrast düşük, belirgin vinyet, yumuşak bloom (kandiller)
            WarCouncilFeltSky.TunePost(_postFx, -6f, 3f, 0.26f, 0.28f, 1.0f);
            FeltWorld.SoftenLights(0.55f, 0.08f);
        }

        /// <summary>Her ışık değişiminin (akşamüstü / iç mekân / şafak) sonunda keçeye uygun ince ayar.</summary>
        private void FeltLight(int mode)
        {
            // mode: 0 akşamüstü (dış), 1 otağın içi (gece), 2 şafak
            if (mode == 1)
            {
                // Kandil ışığının keçe üstünde sektiği sıcak, alçak bir ortam: lifler gölgede de seçilsin
                LocationAtmosphere.SetAmbient(new Color(0.085f, 0.072f, 0.068f), 1.3f, 0.55f);
            }
            else
            {
                WarCouncilFeltSky.WarmAmbient(mode == 0 ? 0.2f : 0.25f, 1.08f);
                Texture2D sky = mode == 0 ? _skyDusk : _skyDawn;
                if (_feltSky != null) _feltSky.SetTexture(sky);
                // Sis: keçe gökle aynı tonda ve daha hafif (diorama okunsun)
                RenderSettings.fogDensity *= 0.6f;
                RenderSettings.fogColor = FeltWorld.Tone(mode == 0 ? new Color(0.36f, 0.27f, 0.30f) : new Color(0.50f, 0.53f, 0.62f));
            }
            if (_sun != null) _sun.shadowStrength = Mathf.Min(_sun.shadowStrength, 0.55f);
            FeltWorld.SoftenLights(0.55f, 0.08f);
        }

        // ------------------------------------------------------------------
        // Dikiş izleri
        // ------------------------------------------------------------------

        private void BuildFeltStitches()
        {
            // Otağ: kuşağın alt ve üst dikişi (içte ve dışta), köşelerde dikey dikiş
            Transform otag = transform.Find("Otag");
            if (otag != null)
            {
                StitchTent(otag, Vector3.zero, TentRadius, WallHeight, true, true,
                    new FeltWorld.StitchBuilder(0.03f, 0.022f, 0.007f), new FeltWorld.StitchBuilder(0.03f, 0.022f, 0.007f));
            }

            // Ordugâh çadırları (uzaktan da seçilsin diye kalın iplik)
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("CampTent")) continue;
                float r = TentRadiusOf(t);
                if (r <= 0f) continue;
                StitchTent(t, Vector3.zero, r, 1.4f, false, false,
                    new FeltWorld.StitchBuilder(0.07f, 0.05f, 0.016f), new FeltWorld.StitchBuilder(0.07f, 0.05f, 0.016f));
            }

            // Kilimler: ana halının kenarı, iç halı ve bordürü
            Transform interior = transform.Find("Interior");
            if (interior != null)
            {
                FeltWorld.StitchBuilder rug = new FeltWorld.StitchBuilder(0.035f, 0.025f, 0.008f);
                rug.Rect(new Vector3(0f, 0.0205f, 0f), Vector3.right, Vector3.forward, Vector3.up, 8.6f, 8.6f, 0.22f);
                rug.Rect(new Vector3(0f, 0.0235f, -1.3f), Vector3.right, Vector3.forward, Vector3.up, 4.5f, 3.9f, 0.07f);
                rug.Build("Stitch_Rugs", interior, ThreadCream);
                FeltWorld.StitchBuilder inner = new FeltWorld.StitchBuilder(0.03f, 0.022f, 0.007f);
                inner.Rect(new Vector3(0f, 0.0275f, -1.3f), Vector3.right, Vector3.forward, Vector3.up, 4.2f, 3.6f, 0.1f);
                inner.Build("Stitch_RugInner", interior, new Color(0.82f, 0.64f, 0.30f));

                // Sancak: iç kumaşın çevresi (ön) ve bezin kenarı (arka)
                Transform banner = interior.Find("Sancak");
                if (banner != null)
                {
                    Quaternion q = Quaternion.Euler(0f, 0f, -4f);
                    FeltWorld.StitchBuilder bs = new FeltWorld.StitchBuilder(0.022f, 0.016f, 0.005f);
                    bs.Rect(new Vector3(0.36f, 2.35f, -0.0186f), q * Vector3.right, q * Vector3.up, Vector3.back, 0.54f, 0.76f, 0.035f);
                    bs.Rect(new Vector3(0.36f, 2.35f, 0.0101f), q * Vector3.right, q * Vector3.up, Vector3.forward, 0.68f, 0.9f, 0.06f);
                    bs.Build("Stitch_Sancak", banner, ThreadCream);
                }
            }

            // Kapı perdesi kanatları (kanatla birlikte döner)
            Transform[] flaps = { _flapL, _flapR };
            for (int i = 0; i < flaps.Length; i++)
            {
                if (flaps[i] == null) continue;
                float s = i == 0 ? -1f : 1f;
                Vector3 c = new Vector3(-s * DoorWidth * 0.25f, DoorHeight * 0.5f, 0f);
                FeltWorld.StitchBuilder fb = new FeltWorld.StitchBuilder(0.03f, 0.022f, 0.007f);
                fb.Rect(c + Vector3.back * 0.0151f, Vector3.right, Vector3.up, Vector3.back, DoorWidth * 0.5f, DoorHeight, 0.07f);
                fb.Rect(c + Vector3.forward * 0.0151f, Vector3.right, Vector3.up, Vector3.forward, DoorWidth * 0.5f, DoorHeight, 0.07f);
                fb.Build("Stitch_Flap", flaps[i], ThreadCream);
            }
        }

        private static float TentRadiusOf(Transform tent)
        {
            CapsuleCollider c = tent.GetComponent<CapsuleCollider>();
            return c != null ? c.radius / 0.93f : 0f;
        }

        /// <summary>Sekizgen çadırın kuşak dikişleri (kuşak = duvarın üstündeki 0.38 m renkli şerit) ve köşe dikişleri.</summary>
        private static void StitchTent(Transform parent, Vector3 center, float r, float wallH, bool door, bool inside,
            FeltWorld.StitchBuilder band, FeltWorld.StitchBuilder seams)
        {
            const float bandH = 0.38f;
            float wallTop = wallH - bandH;
            for (int side = 0; side < (inside ? 2 : 1); side++)
            {
                bool inner = side == 1;
                float rr = inner ? r - 0.014f : r + 0.014f;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 a = center + Oct(rr, k, 0f);
                    Vector3 b = center + Oct(rr, k + 1, 0f);
                    Vector3 mid = (a + b) * 0.5f - center;
                    Vector3 n = new Vector3(mid.x, 0f, mid.z).normalized * (inner ? -1f : 1f);
                    Vector3 y1 = Vector3.up * (wallTop + 0.07f);
                    Vector3 y2 = Vector3.up * (wallH - 0.07f);
                    band.Line(a + y1, b + y1, n);
                    band.Line(a + y2, b + y2, n);
                    // köşe dikişi
                    Vector3 cn = (a - center);
                    cn.y = 0f;
                    cn = cn.normalized * (inner ? -1f : 1f);
                    seams.Line(a + Vector3.up * 0.12f, a + Vector3.up * (wallTop - 0.08f), cn);
                }
            }
            band.Build("Stitch_TentBand", parent, ThreadCream);
            seams.Build("Stitch_TentSeams", parent, ThreadBrown);
        }
    }
}
