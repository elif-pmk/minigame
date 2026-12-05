using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Karakterler.EditorTools
{
    /// <summary>
    /// Parcalar/&lt;karakter&gt;/&lt;karakter&gt;_rig.json dosyalarından rig'li karakter prefab'ları üretir.
    /// JSON ve parça PNG'leri Kaynak~/felt_rig_tool.js aracıyla üretilir (bkz. docs/team/yagmur.md).
    /// Prefab eksikse editör açılışında otomatik oluşturulur; mevcut prefab'lara dokunulmaz.
    /// </summary>
    [InitializeOnLoad]
    public static class FeltCharacterRigBuilder
    {
        public const string PartsRoot = "Assets/MiniGames/Karakterler/Parcalar";
        public const string PrefabRoot = "Assets/MiniGames/Karakterler/Resources/KeceKarakterler";

#pragma warning disable 0649 // JsonUtility tarafından doldurulur
        [Serializable]
        private class BoneData
        {
            public string name;
            public string parent;
            public string sprite;
            public int order;
            public float[] position;
            public float[] tip;
            public float[] pivot;
        }

        [Serializable]
        private class ChainData
        {
            public string[] armR;
            public string[] armL;
            public string[] legR;
            public string[] legL;
        }

        [Serializable]
        private class RigData
        {
            public string character;
            public string displayName;
            public float pixelsPerUnit;
            public bool seated;
            public string kind;        // "human" (varsayılan) ya da "quadruped" (at/tay)
            public float lyingDrop;    // dört ayaklı: yatma pozunda kalçanın inme miktarı (m, ölçek 1)
            public BoneData[] bones;
            public ChainData chains;
        }
#pragma warning restore 0649

        static FeltCharacterRigBuilder()
        {
            EditorApplication.delayCall += BuildMissingPrefabs;
        }

        [MenuItem("Karakterler/Rig Prefab'larını Yeniden Oluştur", false, 1)]
        public static void RebuildAll()
        {
            int built = 0;
            foreach (string json in FindRigFiles())
            {
                if (Build(json)) built++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Karakterler] " + built + " rig prefab'ı oluşturuldu → " + PrefabRoot);
        }

        /// <summary>
        /// Komut satırından (batchmode) sadece eksik prefab'ları üretir:
        /// Unity.exe -batchmode -quit -projectPath . -executeMethod MiniGames.Karakterler.EditorTools.FeltCharacterRigBuilder.BuildMissingBatch
        /// </summary>
        public static void BuildMissingBatch()
        {
            int built = 0;
            foreach (string json in FindRigFiles())
            {
                string id = Path.GetFileName(json).Replace("_rig.json", string.Empty);
                if (File.Exists(PrefabPath(id))) continue;
                if (Build(json)) built++;
                else Debug.LogError("[Karakterler] Prefab üretilemedi: " + id);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Karakterler] Batch: " + built + " eksik rig prefab'ı oluşturuldu → " + PrefabRoot);
        }

        private static void BuildMissingPrefabs()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += BuildMissingPrefabs;
                return;
            }

            int built = 0;
            foreach (string json in FindRigFiles())
            {
                string id = Path.GetFileName(json).Replace("_rig.json", string.Empty);
                if (File.Exists(PrefabPath(id))) continue;
                if (Build(json)) built++;
            }
            if (built > 0)
            {
                AssetDatabase.SaveAssets();
                Debug.Log("[Karakterler] Eksik " + built + " rig prefab'ı oluşturuldu → " + PrefabRoot);
            }
        }

        private static IEnumerable<string> FindRigFiles()
        {
            if (!Directory.Exists(PartsRoot)) yield break;
            string[] files = Directory.GetFiles(PartsRoot, "*_rig.json", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string f in files) yield return f.Replace('\\', '/');
        }

        private static string PrefabPath(string id)
        {
            return PrefabRoot + "/" + id + "_Rig.prefab";
        }

        private static bool Build(string jsonPath)
        {
            RigData rig;
            try
            {
                rig = JsonUtility.FromJson<RigData>(File.ReadAllText(jsonPath));
            }
            catch (Exception e)
            {
                Debug.LogError("[Karakterler] Rig JSON okunamadı: " + jsonPath + "\n" + e);
                return false;
            }
            if (rig == null || rig.bones == null || rig.bones.Length == 0)
            {
                Debug.LogError("[Karakterler] Rig JSON boş: " + jsonPath);
                return false;
            }

            string dir = Path.GetDirectoryName(jsonPath).Replace('\\', '/');
            foreach (BoneData b in rig.bones)
            {
                if (!string.IsNullOrEmpty(b.sprite)) EnsureSpriteImport(dir + "/" + b.sprite, rig.pixelsPerUnit, ToV2(b.pivot));
            }

            GameObject root = new GameObject(rig.character + "_Rig");
            try
            {
                root.AddComponent<SortingGroup>();

                Dictionary<string, Transform> map = new Dictionary<string, Transform>();
                Dictionary<string, Vector2> restPos = new Dictionary<string, Vector2>();
                List<BoneData> pending = new List<BoneData>(rig.bones);
                int guard = 0;
                while (pending.Count > 0 && guard++ < 64)
                {
                    for (int i = 0; i < pending.Count; i++)
                    {
                        BoneData b = pending[i];
                        bool isRootBone = string.IsNullOrEmpty(b.parent);
                        if (!isRootBone && !map.ContainsKey(b.parent)) continue;

                        Transform parent = isRootBone ? root.transform : map[b.parent];
                        Vector2 parentPos = isRootBone ? Vector2.zero : restPos[b.parent];
                        Vector2 pos = ToV2(b.position);

                        GameObject go = new GameObject(b.name);
                        go.transform.SetParent(parent, false);
                        go.transform.localPosition = pos - parentPos;

                        if (!string.IsNullOrEmpty(b.sprite))
                        {
                            string spritePath = dir + "/" + b.sprite;
                            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                            if (sprite == null) Debug.LogWarning("[Karakterler] Sprite bulunamadı: " + spritePath);
                            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                            sr.sprite = sprite;
                            sr.sortingOrder = b.order;
                        }

                        map[b.name] = go.transform;
                        restPos[b.name] = pos;
                        pending.RemoveAt(i);
                        i--;
                    }
                }
                if (pending.Count > 0)
                {
                    Debug.LogError("[Karakterler] Ebeveyni bulunamayan kemikler var (" + rig.character + "): " + pending[0].name);
                    return false;
                }

                FeltCharacterRig rigComp = root.AddComponent<FeltCharacterRig>();
                rigComp.characterId = rig.character;
                rigComp.seated = rig.seated;
                rigComp.hips = Find(map, "Hips");
                rigComp.body = Find(map, "Body");
                rigComp.head = Find(map, "Head");
                if (rig.chains != null)
                {
                    rigComp.armRight = ArmFrom(map, rig.chains.armR);
                    rigComp.armLeft = ArmFrom(map, rig.chains.armL);
                    rigComp.legRight = LegFrom(map, rig.chains.legR);
                    rigComp.legLeft = LegFrom(map, rig.chains.legL);
                }

                List<FeltCharacterRig.BoneGizmo> gizmos = new List<FeltCharacterRig.BoneGizmo>();
                foreach (BoneData b in rig.bones)
                {
                    Vector2 tip = ToV2(b.tip) - ToV2(b.position);
                    gizmos.Add(new FeltCharacterRig.BoneGizmo { bone = map[b.name], localTip = tip });
                }
                rigComp.SetBoneGizmos(gizmos);

                if (rig.kind == "quadruped")
                {
                    FeltQuadrupedAnimator qa = root.AddComponent<FeltQuadrupedAnimator>();
                    qa.lyingDrop = rig.lyingDrop;
                }
                else
                {
                    root.AddComponent<FeltCharacterAnimator>();
                }

                Directory.CreateDirectory(PrefabRoot);
                bool ok;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(rig.character), out ok);
                if (!ok) Debug.LogError("[Karakterler] Prefab kaydedilemedi: " + PrefabPath(rig.character));
                return ok;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void EnsureSpriteImport(string path, float ppu, Vector2 pivot)
        {
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null)
                {
                    Debug.LogWarning("[Karakterler] Parça bulunamadı: " + path);
                    return;
                }
            }

            bool dirty = false;
            if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
            if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
            if (Mathf.Abs(ti.spritePixelsPerUnit - ppu) > 0.01f) { ti.spritePixelsPerUnit = ppu; dirty = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
            if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }

            TextureImporterSettings settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            if (settings.spriteAlignment != (int)SpriteAlignment.Custom || (settings.spritePivot - pivot).sqrMagnitude > 1e-8f)
            {
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                ti.SetTextureSettings(settings);
                dirty = true;
            }

            if (dirty) ti.SaveAndReimport();
        }

        private static FeltCharacterRig.Limb ArmFrom(Dictionary<string, Transform> map, string[] chain)
        {
            FeltCharacterRig.Limb limb = new FeltCharacterRig.Limb();
            if (chain == null) return limb;
            if (chain.Length > 0) limb.upper = Find(map, chain[0]);
            if (chain.Length > 1) limb.lower = Find(map, chain[1]);
            return limb;
        }

        private static FeltCharacterRig.Limb LegFrom(Dictionary<string, Transform> map, string[] chain)
        {
            FeltCharacterRig.Limb limb = new FeltCharacterRig.Limb();
            if (chain == null) return limb;
            for (int i = 0; i < chain.Length; i++)
            {
                Transform t = Find(map, chain[i]);
                if (i == 0) limb.upper = t;
                else if (chain[i].StartsWith("Foot", StringComparison.Ordinal)) limb.end = t;
                else limb.lower = t;
            }
            return limb;
        }

        private static Transform Find(Dictionary<string, Transform> map, string name)
        {
            Transform t;
            return name != null && map.TryGetValue(name, out t) ? t : null;
        }

        private static Vector2 ToV2(float[] v)
        {
            return v != null && v.Length >= 2 ? new Vector2(v[0], v[1]) : Vector2.zero;
        }
    }
}
