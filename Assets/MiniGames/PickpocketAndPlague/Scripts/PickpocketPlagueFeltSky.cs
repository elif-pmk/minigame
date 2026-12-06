using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniGames.PickpocketAndPlague
{
    /// <summary>
    /// Keçe diorama gökyüzü: katmanlı keçe dokulu (makasla kesilmiş tepeler, bulut şeritleri) küçük bir iç küre.
    /// Kamerayla birlikte gezer (her kamera çizilmeden hemen önce konumlanır) ve opak geçişin EN BAŞINDA derinlik yazmadan
    /// çizilir: sahnedeki her şey üstüne çizilir, yani gökyüzü kutusu gibi davranır (sis çok az etkiler, uzak kırpmaya takılmaz).
    /// Ayrıca keçe sahnesi için küçük ışık / post-process yardımcıları.
    /// </summary>
    public class PickpocketPlagueFeltSky : MonoBehaviour
    {
        private Material _mat;

        public static PickpocketPlagueFeltSky Create(Transform parent, Texture2D tex, float radius = 10f)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null || tex == null) return null;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "PP_FeltSky";
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * (radius * 2f);

            Material m = new Material(sh);
            m.name = "PP_FeltSky_Mat";
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Front);   // içten görünür
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)RenderQueue.Background;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("DepthNormals", false);
            m.SetShaderPassEnabled("DepthNormalsOnly", false);
            m.SetShaderPassEnabled("MotionVectors", false);

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            mr.allowOcclusionWhenDynamic = false;

            PickpocketPlagueFeltSky s = go.AddComponent<PickpocketPlagueFeltSky>();
            s._mat = m;
            return s;
        }

        public void SetTexture(Texture2D tex)
        {
            if (_mat == null || tex == null) return;
            if (_mat.HasProperty("_BaseMap")) _mat.SetTexture("_BaseMap", tex);
            if (_mat.HasProperty("_MainTex")) _mat.SetTexture("_MainTex", tex);
        }

        public void SetTint(Color c)
        {
            if (_mat != null && _mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", c);
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Follow;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Follow;
        }

        private void Follow(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == null || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            transform.position = cam.transform.position;
            transform.rotation = Quaternion.identity;
        }

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------

        /// <summary>Katman tanımı: renk, başladığı v (0.5 = ufuk), tırtıl yüksekliği, tırtıl sıklığı.</summary>
        public static Texture2D Layers(Color[] colors, float[] starts, float[] amps, float[] freqs, int seed)
        {
            return FeltWorld.CreateLayeredFeltTexture(colors, starts, amps, freqs, 512, 256, seed);
        }

        /// <summary>Keçe post-process: doygunluk / kontrast hafif, vinyet "kutudaki diorama", bloom yumuşak.</summary>
        public static void TunePost(Volume v, float saturation, float contrast, float vignette, float bloom, float bloomThreshold)
        {
            if (v == null || v.sharedProfile == null) return;
            VolumeProfile p = v.sharedProfile;
            ColorAdjustments ca;
            if (!p.TryGet(out ca)) ca = p.Add<ColorAdjustments>();
            ca.saturation.Override(saturation);
            ca.contrast.Override(contrast);
            Vignette vg;
            if (!p.TryGet(out vg)) vg = p.Add<Vignette>();
            vg.intensity.Override(vignette);
            vg.smoothness.Override(0.45f);
            Bloom b;
            if (!p.TryGet(out b))
            {
                b = p.Add<Bloom>();
                b.scatter.Override(0.62f);
                b.highQualityFiltering.Override(false);
            }
            b.intensity.Override(bloom);
            b.threshold.Override(bloomThreshold);
        }

        /// <summary>Üç tonlu ortamı keçeye göre hafif ısıtır ve kaldırır (keçe lifleri gölgede de okunsun).</summary>
        public static void WarmAmbient(float warm, float lift)
        {
            RenderSettings.ambientSkyColor = Warm(RenderSettings.ambientSkyColor, warm) * lift;
            RenderSettings.ambientEquatorColor = Warm(RenderSettings.ambientEquatorColor, warm) * lift;
            RenderSettings.ambientGroundColor = Warm(RenderSettings.ambientGroundColor, warm) * lift;
        }

        private static Color Warm(Color c, float k)
        {
            float g = c.grayscale;
            Color w = new Color(g * 1.10f, g * 1.0f, g * 0.86f, 1f);
            Color r = Color.Lerp(c, w, k);
            r.a = 1f;
            return r;
        }
    }
}
