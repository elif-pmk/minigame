using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.PickpocketAndPlague
{
    /// <summary>
    /// Çarşı ve veba mahallesinin keçe diorama hâli: bütün prosedürel parçalar keçeye çevrilir (FeltWorld; kalabalığın
    /// keçe rig'leri ve 3D yer tutucuları dışarıda), tezgâh saçaklarına / sundurma bezlerine dikiş izleri, katmanlı keçe gök
    /// (çarşıda kuşluk vakti, vebada bulutlu, solgun), keçeye uygun ışık ve post-process.
    /// </summary>
    public partial class PickpocketPlagueEnvironment
    {
        private PickpocketPlagueFeltSky _feltSky;
        private Texture2D _skyMarket, _skyPlague;

        private static readonly Color MarketHaze = new Color(0.84f, 0.82f, 0.74f);
        private static readonly Color PlagueHaze = new Color(0.52f, 0.53f, 0.47f);

        private void FeltFinish(Transform root)
        {
            FeltWorld.Options o = new FeltWorld.Options();
            o.extraDesaturate = 0.02f;
            o.filter = (r, m) => r.GetComponentInParent<PickpocketPlagueFigure>(true) == null;
            FeltWorld.FeltifyHierarchy(root, o);

            _skyMarket = PickpocketPlagueFeltSky.Layers(
                new[]
                {
                    MarketHaze, new Color(0.58f, 0.62f, 0.50f), new Color(0.70f, 0.72f, 0.74f), new Color(0.92f, 0.86f, 0.70f),
                    new Color(0.74f, 0.82f, 0.88f), new Color(0.94f, 0.92f, 0.86f), new Color(0.60f, 0.74f, 0.90f),
                    new Color(0.90f, 0.90f, 0.88f), new Color(0.52f, 0.68f, 0.88f), new Color(0.44f, 0.60f, 0.84f)
                },
                new[] { 0f, 0.47f, 0.512f, 0.535f, 0.56f, 0.60f, 0.625f, 0.69f, 0.72f, 0.84f },
                new[] { 0f, 0f, 0.02f, 0.03f, 0.012f, 0.025f, 0.02f, 0.03f, 0.02f, 0.015f },
                new[] { 1f, 1f, 6f, 3f, 9f, 5f, 6f, 4f, 5f, 8f }, 303);
            _skyPlague = PickpocketPlagueFeltSky.Layers(
                new[]
                {
                    PlagueHaze, new Color(0.40f, 0.42f, 0.36f), new Color(0.48f, 0.49f, 0.45f), new Color(0.58f, 0.58f, 0.53f),
                    new Color(0.50f, 0.51f, 0.48f), new Color(0.60f, 0.60f, 0.56f), new Color(0.46f, 0.47f, 0.45f),
                    new Color(0.54f, 0.54f, 0.51f), new Color(0.44f, 0.45f, 0.43f)
                },
                new[] { 0f, 0.47f, 0.512f, 0.535f, 0.58f, 0.63f, 0.69f, 0.76f, 0.86f },
                new[] { 0f, 0f, 0.02f, 0.03f, 0.02f, 0.03f, 0.025f, 0.02f, 0.015f },
                new[] { 1f, 1f, 6f, 3f, 7f, 4f, 5f, 6f, 8f }, 304);
            _feltSky = PickpocketPlagueFeltSky.Create(root, _skyMarket);
        }

        /// <summary>Yönetici atmosferi kurduktan sonra çağırır: gök, sis, ortam, gölge ve post-process keçe ayarı.</summary>
        public void ApplyFeltAtmosphere(bool plague, Volume postFx, Light sun)
        {
            if (_feltSky != null) _feltSky.SetTexture(plague ? _skyPlague : _skyMarket);
            RenderSettings.fogColor = FeltWorld.Tone(plague ? PlagueHaze : MarketHaze);
            RenderSettings.fogDensity *= plague ? 0.85f : 0.8f;
            PickpocketPlagueFeltSky.WarmAmbient(plague ? 0.05f : 0.2f, 1.05f);
            if (sun != null) sun.shadowStrength = Mathf.Min(sun.shadowStrength, plague ? 0.45f : 0.55f);
            FeltWorld.SoftenLights(0.55f, 0.08f);
            RenderSettings.reflectionIntensity = 0.08f;
            if (plague) PickpocketPlagueFeltSky.TunePost(postFx, -30f, 4f, 0.34f, 0.3f, 1.0f);   // veba: solgun, ağır
            else PickpocketPlagueFeltSky.TunePost(postFx, -6f, 3f, 0.26f, 0.25f, 1.0f);
        }

        /// <summary>Yatık bez panel (saçak, sundurma) üstüne ve altına kenar dikişi. pos/euler: panelin yerel pozu.</summary>
        private static void StitchPanel(Transform parent, Vector3 localPos, Vector3 euler, float width, float depth, float thickness,
            float inset, Color thread)
        {
            Transform pivot = new GameObject("StitchPivot").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPos;
            pivot.localRotation = Quaternion.Euler(euler);
            FeltWorld.StitchBuilder sb = new FeltWorld.StitchBuilder(0.04f, 0.03f, 0.009f);
            float h = thickness * 0.5f + 0.0004f;
            sb.Rect(new Vector3(0f, h, 0f), Vector3.right, Vector3.forward, Vector3.up, width, depth, inset);
            sb.Rect(new Vector3(0f, -h, 0f), Vector3.right, Vector3.forward, Vector3.down, width, depth, inset);
            sb.Build("Stitch_Panel", pivot, thread);
        }

        private static Color ThreadFor(Color cloth)
        {
            return cloth.grayscale > 0.5f ? new Color(0.42f, 0.28f, 0.18f) : new Color(0.90f, 0.84f, 0.68f);
        }

        /// <summary>Tezgâh saçağı ve önündeki sarkan saçak (valans) dikişleri.</summary>
        private static void StitchStall(Transform st, Color canopy)
        {
            Color thread = ThreadFor(canopy);
            StitchPanel(st, new Vector3(0f, 2.75f, 0.05f), new Vector3(-12f, 0f, 0f), 4.5f, 1.9f, 0.05f, 0.1f, thread);
            FeltWorld.StitchBuilder v = new FeltWorld.StitchBuilder(0.04f, 0.03f, 0.009f);
            v.Line(new Vector3(-2.15f, 2.38f, 0.9952f), new Vector3(2.15f, 2.38f, 0.9952f), Vector3.forward);
            v.Line(new Vector3(-2.15f, 2.58f, 0.9952f), new Vector3(2.15f, 2.58f, 0.9952f), Vector3.forward);
            v.Build("Stitch_Valance", st, thread);
        }
    }
}
