using System.Collections.Generic;
using UnityEngine;

namespace Game.Locations
{
    /// <summary>
    /// Blender'da üretilmiş mekân modellerini (Assets/Locations/&lt;Mekan&gt;/Resources/Locations/&lt;Mekan&gt;.fbx)
    /// çalışma zamanında yükler ve içindeki "MK_" işaretçilerine / isimli nesnelere erişim sağlar.
    /// Kullanım:
    ///   LoadedLocation loc = LocationLoader.Load("Stable");
    ///   Vector3 spawn = loc.MarkerPosition("PlayerSpawn");
    ///   Transform horse = loc.Find("Horse_01");
    /// </summary>
    public static class LocationLoader
    {
        public static LoadedLocation Load(string locationName, Transform parent = null)
        {
            GameObject prefab = Resources.Load<GameObject>("Locations/" + locationName);
            if (prefab == null)
            {
                Debug.LogError("[LocationLoader] Mekân bulunamadı: Resources/Locations/" + locationName);
                GameObject fallback = new GameObject("Location_" + locationName + "_MISSING");
                return new LoadedLocation(fallback);
            }

            GameObject instance = Object.Instantiate(prefab, parent);
            instance.name = "Location_" + locationName;
            instance.transform.localPosition = Vector3.zero;
            return new LoadedLocation(instance);
        }
    }

    public class LoadedLocation
    {
        public readonly GameObject Root;
        private readonly Dictionary<string, Transform> _byName = new Dictionary<string, Transform>();

        public LoadedLocation(GameObject root)
        {
            Root = root;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!_byName.ContainsKey(t.name))
                {
                    _byName.Add(t.name, t);
                }
            }
        }

        /// <summary>Tam isimle nesne bulur (ör. "Horse_01", "MK_PlayerSpawn"). Yoksa null.</summary>
        public Transform Find(string objectName)
        {
            _byName.TryGetValue(objectName, out Transform t);
            return t;
        }

        /// <summary>"MK_" öneki olmadan işaretçi bulur (ör. Marker("PlayerSpawn")). Yoksa null.</summary>
        public Transform Marker(string markerName)
        {
            return Find(markerName.StartsWith("MK_") ? markerName : "MK_" + markerName);
        }

        public Vector3 MarkerPosition(string markerName, Vector3 fallback = default)
        {
            Transform t = Marker(markerName);
            return t != null ? t.position : fallback;
        }

        public Quaternion MarkerRotation(string markerName)
        {
            Transform t = Marker(markerName);
            return t != null ? t.rotation : Quaternion.identity;
        }

        /// <summary>İsmi verilen önekle başlayan tüm nesneler (ör. "MK_Hide_", "Horse_").</summary>
        public List<Transform> FindAllWithPrefix(string prefix)
        {
            List<Transform> result = new List<Transform>();
            foreach (KeyValuePair<string, Transform> kv in _byName)
            {
                if (kv.Key.StartsWith(prefix))
                {
                    result.Add(kv.Value);
                }
            }
            result.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return result;
        }
    }
}
