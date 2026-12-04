using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Game.Locations.Editor
{
    /// <summary>
    /// Assets/Locations/ altındaki Blender FBX mekân modellerine import ayarlarını otomatik uygular:
    /// mesh collider üretir, kamera/ışık import etmez, statik işaretler.
    /// "NC_" ile başlayan nesnelerin collider'ı kaldırılır (çim, sarmaşık, örümcek ağı gibi içinden geçilebilen dekor).
    /// "MK_" ile başlayan boş nesneler script'lerin bulacağı işaretçilerdir (ör. MK_PlayerSpawn).
    ///
    /// Malzemeler: palet rengi korunur; adına göre bir doku ailesi seçilir (ahşap, taş, sıva, kumaş, çini…) ve
    /// Assets/Locations/_Textures/ altındaki döşenebilir ayrıntı + normal haritası eklenir. Bu dokular
    /// tools/locations/textures.py ile üretilir; UV'ler Blender'da dünya ölçeğinde (1 UV = 1 m) yazılır.
    /// </summary>
    public class LocationModelPostprocessor : AssetPostprocessor
    {
        private const string TextureDir = "Assets/Locations/_Textures/";

        private bool IsLocationModel => assetPath.Replace("\\", "/").StartsWith("Assets/Locations/");

        // URP'nin kendi FBX malzeme hazırlayıcısından sonra çalışsın (rengi o ayarlıyor, biz dokuyu ekliyoruz).
        public override int GetPostprocessOrder() => 1000;

        public override uint GetVersion() => 2;

        private struct Family
        {
            public string Name;      // doku dosyası öneki
            public float Meters;     // doku kaç metreyi kaplıyor (textures.py ile aynı)
            public float Bump;       // normal haritası şiddeti
            public float Smoothness;
            public float Metallic;

            public Family(string name, float meters, float bump, float smoothness, float metallic = 0f)
            {
                Name = name; Meters = meters; Bump = bump; Smoothness = smoothness; Metallic = metallic;
            }
        }

        /// <summary>Malzeme adından (M_wood_dark, M_nm_rug…) doku ailesi. Işık yayan / özel malzemelerde null.</summary>
        private static Family? ResolveFamily(string materialName)
        {
            string n = materialName.ToLowerInvariant();
            if (n.StartsWith("m_")) n = n.Substring(2);

            // ışık yayan, cam, su, canlı: dokusuz kalsın
            if (Has(n, "flame", "glow", "ember", "candle", "window", "glass", "mirror", "water", "portal",
                    "safe", "web", "spider", "skin", "horse", "animal", "foal", "goat", "ink", "light_floor"))
            {
                return null;
            }

            if (Has(n, "roof")) return new Family("rooftile", 2f, 1.0f, 0.22f);
            if (Has(n, "tile", "cini")) return new Family("tile", 1f, 0.6f, 0.68f);
            if (Has(n, "wood", "beam", "plank", "timber", "door", "lattice")) return new Family("wood", 2f, 0.7f, 0.28f);
            if (Has(n, "stone", "marble", "cobble", "brick", "dais", "step")) return new Family("stone", 2f, 0.9f, n.Contains("marble") ? 0.45f : 0.16f);
            if (Has(n, "plaster", "wall", "ceiling", "tymp", "bone", "pale", "flesh", "paper")) return new Family("plaster", 2f, 0.5f, 0.08f);
            if (Has(n, "cloth", "rug", "carpet", "cush", "felt", "valance", "backdrop", "curtain", "pillow", "sedir")) return new Family("cloth", 0.5f, 0.8f, 0.04f);
            if (Has(n, "straw", "hay")) return new Family("straw", 1f, 1.0f, 0.05f);
            if (Has(n, "grass")) return new Family("grass", 2f, 0.8f, 0.05f);
            if (Has(n, "leaf", "sage", "flower", "hedge")) return new Family("leaf", 1f, 0.8f, 0.18f);
            if (Has(n, "dirt", "mud", "earth", "ground", "rot", "sand")) return new Family("dirt", 2f, 1.0f, 0.04f);
            // iç mekânlarda gökyüzü yansıması yok: yüksek metaliklik altını kapkara gösterir, ölçülü tut
            if (Has(n, "gold", "brass", "iron", "metal", "copper", "bronze")) return new Family("metal", 0.5f, 0.4f, 0.5f, 0.35f);
            if (n.StartsWith("nm_")) return new Family("plaster", 2f, 0.7f, 0.12f); // kâbus yüzeyleri: lekeli sıva
            return null;
        }

        private static bool Has(string n, params string[] words)
        {
            foreach (string w in words)
            {
                if (n.Contains(w)) return true;
            }
            return false;
        }

        private void OnPreprocessModel()
        {
            if (!IsLocationModel) return;
            ModelImporter importer = (ModelImporter)assetImporter;
            importer.addCollider = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            // Normal haritaları için tangent gerekir
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.optimizeMeshPolygons = true;
            importer.optimizeMeshVertices = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
        }

        private void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] animations)
        {
            if (!IsLocationModel) return;
            Family? fam = ResolveFamily(description.materialName ?? material.name);
            if (!fam.HasValue) return;
            Family f = fam.Value;

            string albedoPath = TextureDir + f.Name + "_albedo.png";
            string normalPath = TextureDir + f.Name + "_normal.png";
            context.DependsOnArtifact(albedoPath);
            context.DependsOnArtifact(normalPath);
            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null && material.shader != lit)
            {
                Color keep = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
                material.shader = lit;
                material.SetColor("_BaseColor", keep);
            }

            Vector2 tiling = Vector2.one / Mathf.Max(0.05f, f.Meters);
            if (albedo != null)
            {
                material.SetTexture("_BaseMap", albedo);
                material.SetTextureScale("_BaseMap", tiling);
                if (material.HasProperty("_MainTex"))
                {
                    material.SetTexture("_MainTex", albedo);
                    material.SetTextureScale("_MainTex", tiling);
                }
            }
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", f.Bump);
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetFloat("_Smoothness", f.Smoothness);
            material.SetFloat("_Metallic", f.Metallic);
            material.enableInstancing = true;
        }

        private void OnPreprocessTexture()
        {
            string p = assetPath.Replace("\\", "/");
            if (!p.StartsWith(TextureDir)) return;
            TextureImporter ti = (TextureImporter)assetImporter;
            bool isNormal = p.EndsWith("_normal.png");
            ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !isNormal;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.filterMode = FilterMode.Trilinear;
            ti.maxTextureSize = 512;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.alphaSource = TextureImporterAlphaSource.None;
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!IsLocationModel) return;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("NC_"))
                {
                    foreach (Collider c in t.GetComponents<Collider>())
                    {
                        Object.DestroyImmediate(c);
                    }
                }
            }
        }
    }
}
