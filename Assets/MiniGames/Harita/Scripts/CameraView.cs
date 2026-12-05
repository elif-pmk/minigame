using UnityEngine;

namespace MiniGames.Harita
{
    /// <summary>
    /// Harita sahnesinin kuş bakışı kamera açısı: Orthographic, Size 31.5, X ekseninde 60° eğim.
    /// Main Camera'ya eklenir. Değerler oyun başlarken (Awake) ve Inspector'da değiştirildiğinde (OnValidate)
    /// kameraya uygulanır. Y ve Z dönüşüne dokunmaz (Y = 180 kameranın haritaya bakmasını sağlar).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public class CameraView : MonoBehaviour
    {
        [Tooltip("Orthographic kameranın görüş yüksekliğinin yarısı (Unity birimi).")]
        [Min(0.01f)]
        public float orthographicSize = 31.5f;

        [Tooltip("Kameranın aşağı eğim açısı (derece). 0 = yatay, 90 = tam tepeden.")]
        [Range(0f, 90f)]
        public float rotationX = 60f;

        private void Awake()
        {
            Apply();
        }

        private void OnValidate()
        {
            Apply();
        }

        /// <summary>Kamera ayarlarını uygular; başka script'ler de çağırabilir.</summary>
        public void Apply()
        {
            Camera cam = GetComponent<Camera>();
            if (cam == null)
            {
                return;
            }

            cam.orthographic = true;
            cam.orthographicSize = orthographicSize;

            Vector3 euler = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(rotationX, euler.y, euler.z);
        }
    }
}
