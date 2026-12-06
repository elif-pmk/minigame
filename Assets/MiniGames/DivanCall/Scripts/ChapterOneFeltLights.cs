using UnityEngine;

namespace MiniGames.DivanCall
{
    /// <summary>
    /// Keçe diorama ışık bekçisi: gün saati kodu (StoryTimeOfDay) güneşin gölgesini ve yansıma yoğunluğunu her geçişte
    /// yeniden ayarlar; keçe sert gölge ve parlama kaldırmadığı için her karenin sonunda gölgeleri yumuşak ve yarı saydam,
    /// yansımayı düşük tutar. Işık listesi birkaç saniyede bir yenilenir (sonradan eklenen ışıklar için).
    /// </summary>
    public class ChapterOneFeltLights : MonoBehaviour
    {
        public float shadowStrength = 0.55f;
        public float reflectionIntensity = 0.08f;

        private Light[] _lights;
        private float _nextScan;

        public void ApplyNow()
        {
            _nextScan = 0f;
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (_lights == null || Time.unscaledTime >= _nextScan)
            {
                _lights = FindObjectsByType<Light>(FindObjectsInactive.Include);
                _nextScan = Time.unscaledTime + 2f;
            }
            for (int i = 0; i < _lights.Length; i++)
            {
                Light l = _lights[i];
                if (l == null || l.shadows == LightShadows.None) continue;
                if (l.shadows == LightShadows.Hard) l.shadows = LightShadows.Soft;
                if (l.shadowStrength > shadowStrength) l.shadowStrength = shadowStrength;
            }
            if (RenderSettings.reflectionIntensity > reflectionIntensity) RenderSettings.reflectionIntensity = reflectionIntensity;
        }
    }
}
