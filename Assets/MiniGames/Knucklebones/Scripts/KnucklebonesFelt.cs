using Game.Locations;
using MiniGames.DivanCall;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.Knucklebones
{
    /// <summary>
    /// Saray bahçesini keçe dioramaya çevirir (Final ofisindeki keçe dünyasıyla aynı dil):
    ///  - Bütün sahne (Blender bahçesi, aşık kemikleri şablonu → sonradan atılan her kemik, nişan işareti) boyalı yün
    ///    keçesine döner; yeşiller bir parça soldurulur, genel ton hafif sıcak.
    ///  - Skybox yerine, duvarların üstünden görünen katmanlı keçe gökyüzü silindiri (tepeler, ufuk pusu, krem bulut
    ///    tümsekleri, yumuşak mavi gök). Gün saati (ikindi → altın saat, Ch2 sabah) gökyüzünü renk çarpanıyla ısıtır.
    ///  - Lala'nın kilimi ve oyun halkası çevresinde el dikişleri.
    /// Işık: gölgeler yumuşak/yarı saydam, yansıma düşük (ChapterOneFeltLights).
    /// </summary>
    public partial class KnucklebonesManager
    {
        private static readonly Color FeltSkyTop = new Color(0.56f, 0.67f, 0.82f);
        private MeshRenderer _feltSky;

        private void ApplyFeltDiorama()
        {
            if (_feltSky == null) BuildFeltSky();
            ChapterOneFelt.FeltifyScene(ChapterOneFelt.Options(new Color(1f, 0.99f, 0.965f), 0.05f));
            BuildFeltStitches();
            ChapterOneFelt.KeepLightsSoft(gameObject, 0.55f, 0.08f);
            UpdateFeltSky(_tod);
            if (mainCamera != null) mainCamera.backgroundColor = FeltSkyBackground(_tod);
        }

        /// <summary>Gün saatine göre gökyüzü çarpanı: sabah serin, ikindi hafif sıcak, altın saat kayısı.</summary>
        private static Color FeltSkyTint(StoryTimeOfDay.Preset p)
        {
            float w = Mathf.InverseLerp(0f, 0.75f, p.Warmth);
            return Color.Lerp(new Color(0.97f, 1f, 1.03f), new Color(1.05f, 0.86f, 0.72f), w);
        }

        private Color FeltSkyBackground(StoryTimeOfDay.Preset p)
        {
            Color t = FeltSkyTint(p);
            Color c = ChapterOneFelt.Wool(FeltSkyTop);
            return new Color(Mathf.Clamp01(c.r * t.r), Mathf.Clamp01(c.g * t.g), Mathf.Clamp01(c.b * t.b), 1f);
        }

        private void UpdateFeltSky(StoryTimeOfDay.Preset p)
        {
            if (_feltSky == null || _feltSky.sharedMaterial == null) return;
            Color t = FeltSkyTint(p);
            if (_feltSky.sharedMaterial.HasProperty("_BaseColor"))
                _feltSky.sharedMaterial.SetColor("_BaseColor", new Color(Mathf.Min(t.r, 1.05f), t.g, t.b, 1f));
        }

        private void BuildFeltSky()
        {
            Vector3 c = new Vector3(_center.x, _groundY, _center.z);
            float radius = 34f;
            if (_hasLocation && _loc != null && _loc.Root != null)
            {
                Renderer[] rs = _loc.Root.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                    c = new Vector3(b.center.x, _groundY, b.center.z);
                    radius = Mathf.Clamp(new Vector2(b.extents.x, b.extents.z).magnitude + 10f, 28f, 90f);
                }
            }

            Color[] layers =
            {
                new Color(0.42f, 0.52f, 0.40f),   // yakın tepeler (adaçayı yeşili)
                new Color(0.58f, 0.64f, 0.55f),   // uzak tepeler (puslu)
                new Color(0.88f, 0.82f, 0.70f),   // ufuk pusu (sıcak krem)
                new Color(0.92f, 0.89f, 0.81f),   // bulut bandı
                new Color(0.62f, 0.72f, 0.84f),   // gök (yumuşak mavi) — krem bulut tümsekleri buna taşar
                FeltSkyTop                         // üst gök
            };
            float[] starts = { 0f, 0.14f, 0.24f, 0.36f, 0.48f, 0.80f };
            float[] amps = { 0f, 0.06f, 0.05f, 0.012f, 0.07f, 0.02f };
            float[] freqs = { 4f, 5f, 7f, 12f, 9f, 3f };
            Texture2D tex = FeltWorld.CreateLayeredFeltTexture(layers, starts, amps, freqs, 1024, 256, 23);
            _feltSky = ChapterOneFelt.BuildFeltSky("KB_FeltSky", c, radius, _groundY - 1f, _groundY + 45f, tex);
            if (_feltSky != null) _feltSky.transform.SetParent(transform, true);
        }

        private void BuildFeltStitches()
        {
            if (!_hasLocation || _loc == null) return;
            Transform holder = ChapterOneFelt.WorldHolder("KB_FeltStitches", transform);

            // Lala'nın gölgedeki kilimi: kırmızı keçe + altın kenar, ikisine de krem dikiş
            FeltWorld.StitchBuilder rug = new FeltWorld.StitchBuilder(0.03f, 0.02f, 0.007f);
            Renderer rugR = FindRenderer("NC_Rug");
            Renderer border = FindRenderer("NC_RugBorder");
            if (rugR != null) ChapterOneFelt.RectOnTop(rug, rugR.bounds, 0.07f);
            if (border != null) ChapterOneFelt.RectOnTop(rug, border.bounds, 0.06f);
            rug.Build("RugStitches", holder, new Color(0.94f, 0.88f, 0.74f));

            // Oyun halkası: krem keçe halkanın ortasından ve hemen dışından geçen iki sıra koşu dikişi
            Renderer ring = FindRenderer("NC_PlayCircle");
            if (ring != null)
            {
                Bounds b = ring.bounds;
                float r = (b.extents.x + b.extents.z) * 0.5f;
                Vector3 c = new Vector3(b.center.x, b.max.y, b.center.z);
                FeltWorld.StitchBuilder circle = new FeltWorld.StitchBuilder(0.03f, 0.022f, 0.0065f);
                circle.Circle(c, Vector3.right, Vector3.forward, Vector3.up, r - 0.05f, 40);
                circle.Build("PlayCircleStitches", holder, new Color(0.55f, 0.36f, 0.22f));
                FeltWorld.StitchBuilder outer = new FeltWorld.StitchBuilder(0.03f, 0.022f, 0.0065f);
                outer.Circle(new Vector3(c.x, b.min.y, c.z), Vector3.right, Vector3.forward, Vector3.up, r + 0.12f, 44);
                outer.Build("PlayCircleOuterStitches", holder, new Color(0.90f, 0.84f, 0.70f));
            }
        }

        private Renderer FindRenderer(string objectName)
        {
            Transform t = _loc.Find(objectName);
            if (t == null) return null;
            Renderer r = t.GetComponent<Renderer>();
            return r != null ? r : t.GetComponentInChildren<Renderer>();
        }
    }
}
