using UnityEditor;
using UnityEngine;

namespace Game.Locations.Editor
{
    /// <summary>
    /// Assets/Locations/ altındaki Blender FBX mekân modellerine import ayarlarını otomatik uygular:
    /// mesh collider üretir, kamera/ışık import etmez, statik işaretler.
    /// "NC_" ile başlayan nesnelerin collider'ı kaldırılır (çim, sarmaşık, örümcek ağı gibi içinden geçilebilen dekor).
    /// "MK_" ile başlayan boş nesneler script'lerin bulacağı işaretçilerdir (ör. MK_PlayerSpawn).
    /// </summary>
    public class LocationModelPostprocessor : AssetPostprocessor
    {
        private bool IsLocationModel => assetPath.Replace("\\", "/").StartsWith("Assets/Locations/");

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
