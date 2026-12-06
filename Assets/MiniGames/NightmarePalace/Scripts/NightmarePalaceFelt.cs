using System.Collections.Generic;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniGames.NightmarePalace
{
    /// <summary>
    /// Saraydaki kâbusun keçe diorama görünümü. Kâbus karanlık kalır; yalnızca keçe kuralları uygulanır:
    ///  - Mekân, kozalar ve örümcek <see cref="FeltWorld"/> ile mat, lifli keçe (Blender ayrıntı dokuları sökülür).
    ///  - Saf siyah yok: sis ve arka plan çok koyu mürdüm-lacivert yün; ortam yalnızca keçe lifleri seçilecek kadar açık.
    ///  - Fenerlerin hasta yeşili neon değil, soluk yün yeşili; ay gölgesi yumuşak.
    ///  - Post-process: bloom ve kontrast keçeye göre kısılır, vinyet biraz koyulaşır (kutudaki karanlık diorama).
    ///  - "Ev" dairesinin (güvenli alan) kenarı krem iplikle dikili: sıcak ışığın sınırı daha net okunur.
    /// Kardeşlerin 3D yer tutucuları ve güvenli alanın ışıyan diski olduğu gibi kalır. Oynanış değişmez.
    /// </summary>
    public static class NightmarePalaceFelt
    {
        public static readonly Color FeltFog = new Color(0.062f, 0.045f, 0.078f, 1f);

        public static void Begin()
        {
            FeltWorld.BeginScene();
        }

        public static void Apply(Camera cam, GameObject locationRoot, Vector3 safePos, float safeRadius)
        {
            if (locationRoot != null) StripLocationDetail(locationRoot.transform);

            FeltWorld.Options opt = new FeltWorld.Options
            {
                tint = new Color(0.97f, 0.96f, 1f, 1f),   // gece: çok hafif soğuk
                extraDesaturate = 0.04f
            };
            opt.filter = (r, m) =>
            {
                if (r.GetComponentInParent<NightmarePalaceChild>() != null) return false;
                if (r.name == "NP_SafeGlow") return false;
                return true;
            };
            FeltWorld.FeltifyScene(opt);
            if (locationRoot != null) ScaleLocationFiber(locationRoot.transform);

            // Işık: karanlık ama keçe lifleri seçilsin (saf siyah yok).
            FeltWorld.SoftenLights(0.55f, 0.08f);
            RenderSettings.reflectionIntensity = 0.06f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.050f, 0.041f, 0.064f, 1f);
            RenderSettings.fogColor = FeltFog;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = FeltFog;
            }
            foreach (Light l in Object.FindObjectsByType<Light>())
            {
                if (l != null && l.name.StartsWith("NP_Lamp_")) l.color = new Color(0.55f, 0.86f, 0.58f, 1f);
            }

            TunePostFx(-10f, 6f, 0.33f, 0.5f);
            StitchSafeCircle(safePos, safeRadius);
        }

        private static void StitchSafeCircle(Vector3 safe, float safeRadius)
        {
            GameObject holder = new GameObject("NP_SafeStitches");
            holder.transform.position = safe + Vector3.up * 0.056f;
            FeltWorld.StitchBuilder s = new FeltWorld.StitchBuilder(0.05f, 0.032f, 0.014f);
            // Işıyan disk çapı 2.1 m (yönetici); dikiş onun hemen içinde, ikinci halka güvenli yarıçapta.
            s.Circle(Vector3.zero, Vector3.right, Vector3.forward, Vector3.up, 0.98f, 48);
            if (safeRadius > 1.2f && safeRadius < 4f)
                s.Circle(Vector3.zero, Vector3.right, Vector3.forward, Vector3.up, safeRadius, 72);
            s.Build("SafeCircleStitch", holder.transform, new Color(0.95f, 0.82f, 0.60f));
        }

        private static void TunePostFx(float saturation, float contrast, float vignette, float bloom)
        {
            foreach (Volume v in Object.FindObjectsByType<Volume>())
            {
                if (v == null || v.sharedProfile == null || v.sharedProfile.name != "Location_PostFx_Profile") continue;
                VolumeProfile p = v.sharedProfile;
                ColorAdjustments ca;
                if (p.TryGet(out ca))
                {
                    ca.saturation.Override(saturation);
                    ca.contrast.Override(contrast);
                }
                Vignette vg;
                if (!p.TryGet(out vg))
                {
                    vg = p.Add<Vignette>();
                    vg.smoothness.Override(0.45f);
                }
                vg.intensity.Override(vignette);
                Bloom b;
                if (p.TryGet(out b)) b.intensity.Override(bloom);
            }
        }

        private static void StripLocationDetail(Transform root)
        {
            Dictionary<Material, Material> map = new Dictionary<Material, Material>();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material src = mats[i];
                    if (src == null || !src.HasProperty("_BaseMap")) continue;
                    Texture t = src.GetTexture("_BaseMap");
                    if (t == null || !t.name.EndsWith("_albedo")) continue;
                    Material dst;
                    if (!map.TryGetValue(src, out dst))
                    {
                        dst = new Material(src);
                        dst.name = src.name;
                        dst.SetTexture("_BaseMap", null);
                        if (dst.HasProperty("_MainTex")) dst.SetTexture("_MainTex", null);
                        if (dst.HasProperty("_BumpMap")) dst.SetTexture("_BumpMap", null);
                        dst.DisableKeyword("_NORMALMAP");
                        map[src] = dst;
                    }
                    mats[i] = dst;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static void ScaleLocationFiber(Transform root)
        {
            HashSet<Material> done = new HashSet<Material>();
            Vector2 scale = Vector2.one / FeltWorld.TileWorldSize;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.isReadable) continue;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || done.Contains(m) || !FeltWorld.IsFelt(m) || !m.HasProperty("_BaseMap")) continue;
                    if (m.GetTexture("_BaseMap") != FeltWorld.FiberAlbedo) continue;
                    m.SetTextureScale("_BaseMap", scale);
                    done.Add(m);
                }
            }
        }
    }
}
