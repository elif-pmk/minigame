using Game.Core;
using UnityEngine;

namespace MiniGames.HaremWalk
{
    /// <summary>
    /// Ayaklı pirinç kandil (akşam rotasında kandilcinin yaktığı). Söndürülmüş başlar; Ignite() ile alev büyür,
    /// gölgesiz sıcak nokta ışığı açılır ve hafifçe titrer.
    /// </summary>
    public class HaremWalkLamp : MonoBehaviour
    {
        private Transform _flame;
        private Light _light;
        private float _lit;
        private float _litTarget;
        private float _seed;
        private float _maxIntensity = 1.5f;

        public bool IsLit => _litTarget > 0.5f;
        public Vector3 FlamePosition => _flame != null ? _flame.position : transform.position + Vector3.up * 1.5f;

        public static HaremWalkLamp Create(string name, Vector3 groundPos, Material brass, Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = groundPos;
            HaremWalkLamp lamp = root.AddComponent<HaremWalkLamp>();
            lamp._seed = Random.Range(0f, 10f);
            lamp.Build(brass);
            return lamp;
        }

        private void Build(Material brass)
        {
            Transform t = transform;
            TrainingVisualUtils.CreatePart("Foot", PrimitiveType.Cylinder, t,
                new Vector3(0f, 0.03f, 0f), Vector3.zero, new Vector3(0.34f, 0.03f, 0.34f), brass);
            TrainingVisualUtils.CreatePart("Pole", PrimitiveType.Cylinder, t,
                new Vector3(0f, 0.75f, 0f), Vector3.zero, new Vector3(0.045f, 0.72f, 0.045f), brass);
            TrainingVisualUtils.CreatePart("Knob", PrimitiveType.Sphere, t,
                new Vector3(0f, 0.95f, 0f), Vector3.zero, new Vector3(0.1f, 0.08f, 0.1f), brass);
            TrainingVisualUtils.CreatePart("Dish", PrimitiveType.Cylinder, t,
                new Vector3(0f, 1.48f, 0f), Vector3.zero, new Vector3(0.26f, 0.02f, 0.26f), brass);
            TrainingVisualUtils.CreatePart("OilBowl", PrimitiveType.Sphere, t,
                new Vector3(0f, 1.53f, 0f), Vector3.zero, new Vector3(0.16f, 0.08f, 0.16f), brass);

            Material flameMat = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.75f, 0.35f), 0.1f, 0f,
                new Color(3.2f, 1.8f, 0.6f));
            GameObject flame = TrainingVisualUtils.CreatePart("Flame", PrimitiveType.Sphere, t,
                new Vector3(0f, 1.63f, 0f), Vector3.zero, new Vector3(0.05f, 0.09f, 0.05f), flameMat);
            _flame = flame.transform;
            _flame.localScale = Vector3.zero;

            GameObject lightGo = new GameObject("LampLight");
            lightGo.transform.SetParent(t, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.75f, 0f);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.70f, 0.38f, 1f);
            _light.range = 4.8f;
            _light.intensity = 0f;
            _light.shadows = LightShadows.None;
        }

        public void Ignite(bool immediate = false)
        {
            _litTarget = 1f;
            if (immediate) _lit = 1f;
        }

        private void Update()
        {
            _lit = Mathf.MoveTowards(_lit, _litTarget, Time.deltaTime * 0.9f);
            float flicker = 0.88f + 0.12f * Mathf.PerlinNoise(Time.time * 7f, _seed);
            if (_light != null) _light.intensity = _maxIntensity * _lit * flicker;
            if (_flame != null)
            {
                float s = Mathf.SmoothStep(0f, 1f, _lit);
                _flame.localScale = new Vector3(0.05f, 0.09f * (0.9f + 0.2f * flicker), 0.05f) * s;
            }
        }
    }
}
