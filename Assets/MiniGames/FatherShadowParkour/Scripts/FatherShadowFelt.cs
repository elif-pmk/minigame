using System.Collections.Generic;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniGames.FatherShadowParkour
{
    /// <summary>
    /// Babanın izinde (rüya parkuru + sabah odası) keçe diorama görünümü:
    ///  - Rüya bölgeleri, yüklenen mekânlar (ahır, talimhane, divan, şehzadenin odası) ve enkaz <see cref="FeltWorld"/> ile
    ///    mat, lifli keçe. Blender ayrıntı dokuları sökülür (rüya paletine çekilmiş renkler kalır).
    ///  - Oyun sırasında boyanan malzemeler (düşen kirişin gölge diski / uyarı halkası) ve babanın gölgesi olduğu gibi kalır.
    ///  - Sağlam platformların üst kenarı soluk iplikle dikili: atlanacak kenar karanlıkta daha iyi okunur.
    ///  - Işık / post-process: rüya karanlık kalır ama keçe lifleri seçilir; sabah sıcak ve yumuşak (bkz. yöneticideki
    ///    ApplyNightAtmosphere / ApplyMorningAtmosphere ve <see cref="TunePostFx"/>).
    /// Çarpışma kutuları, konumlar ve akış değişmez.
    /// </summary>
    public static class FatherShadowFelt
    {
        public static void Begin()
        {
            FeltWorld.BeginScene();
        }

        public static void Apply(FatherShadowParkourEnvironment env)
        {
            if (env == null) return;
            StripLocationDetail(env.transform);

            HashSet<Material> animated = new HashSet<Material>();
            foreach (FallingHazard h in env.Hazards)
            {
                if (h.RimMat != null) animated.Add(h.RimMat);
                if (h.ShadowMat != null) animated.Add(h.ShadowMat);
            }
            Transform father = env.FatherTransform;

            FeltWorld.Options opt = new FeltWorld.Options
            {
                tint = new Color(0.98f, 0.97f, 1f, 1f),
                extraDesaturate = 0.03f
            };
            opt.filter = (r, m) =>
            {
                if (animated.Contains(m)) return false;
                if (father != null && r.transform.IsChildOf(father)) return false;
                return true;
            };
            FeltWorld.FeltifyHierarchy(env.transform, opt);
            ScaleLocationFiber(env.transform);
            StitchPlatformEdges(env);

            FeltWorld.SoftenLights(0.55f, 0.08f);
        }

        /// <summary>Yöneticinin her PostFx kuruluşundan sonra: keçe değerleri (rüya karanlık, sabah yumuşak).</summary>
        public static void TunePostFx(Volume v, bool warm)
        {
            if (v == null || v.sharedProfile == null) return;
            VolumeProfile p = v.sharedProfile;
            float sat = warm ? -6f : -10f;
            float con = warm ? 3f : 6f;
            float vig = warm ? 0.26f : 0.32f;
            float bloom = warm ? 0.3f : 0.5f;
            ColorAdjustments ca;
            if (p.TryGet(out ca))
            {
                ca.saturation.Override(sat);
                ca.contrast.Override(con);
            }
            Vignette vg;
            if (!p.TryGet(out vg))
            {
                vg = p.Add<Vignette>();
                vg.smoothness.Override(0.45f);
            }
            vg.intensity.Override(vig);
            Bloom b;
            if (p.TryGet(out b)) b.intensity.Override(bloom);
        }

        private static void StitchPlatformEdges(FatherShadowParkourEnvironment env)
        {
            GameObject holder = new GameObject("FSP_PlatformStitches");
            holder.transform.SetParent(env.transform, false);
            FeltWorld.StitchBuilder s = new FeltWorld.StitchBuilder(0.07f, 0.045f, 0.018f);
            foreach (ParkourPlatform p in env.Platforms)
            {
                if (p == null || p.Kind != PlatformKind.Solid || p.Visual == null || !p.Visual.gameObject.activeInHierarchy) continue;
                Renderer[] rs = p.Visual.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                // Yalnızca görüntünün üstü çarpışma kutusunun üstüyle örtüşüyorsa (düz döşeme / taş) dik.
                if (Mathf.Abs(b.max.y - p.TopY) > 0.04f) continue;
                float hx = Mathf.Min(p.HalfExtents.x, b.extents.x) - 0.1f;
                float hz = Mathf.Min(p.HalfExtents.z, b.extents.z) - 0.1f;
                if (hx < 0.25f || hz < 0.25f) continue;
                Vector3 c = env.transform.InverseTransformPoint(new Vector3(p.Center.x, b.max.y, p.Center.z));
                s.Rect(c, Vector3.right, Vector3.forward, Vector3.up, hx * 2f + 0.2f, hz * 2f + 0.2f, 0.1f);
            }
            if (s.Count == 0) { Object.Destroy(holder); return; }
            s.Build("EdgeStitches", holder.transform, new Color(0.62f, 0.58f, 0.70f));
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
