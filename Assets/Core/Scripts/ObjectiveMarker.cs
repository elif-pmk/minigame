using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Tüm hikâye sahnelerinde ortak, altın renkli, dönen "görev işaretçisi" (Adaçayı'ndaki işaretçinin ortak hâli).
    /// Duvarların ve eşyaların ARKASINDA KAYBOLMAZ (ZTest Always gölgelendirici); uzaklaştıkça ekranda okunur kalacak
    /// kadar büyür. Sahneye özeldir: sahne değişince kendiliğinden yok olur, bir sonraki çağrıda yeniden kurulur.
    /// Kullanım:
    ///   ObjectiveMarker.Show(kapiNoktasi + Vector3.up * 1.2f);   // sabit nokta
    ///   ObjectiveMarker.Follow(anne.transform, Vector3.up * 1.9f); // hareket eden hedef (offset dünya ekseninde)
    ///   ObjectiveMarker.Urgency = 1f;                              // takılınca büyür, daha belirgin zıplar (0..1)
    ///   ObjectiveMarker.Hide();                                    // diyalog / ara sahne / görev yokken
    /// </summary>
    public static class ObjectiveMarker
    {
        public static readonly Color DefaultColor = new Color(1f, 0.82f, 0.38f, 0.95f);

        private static ObjectiveMarkerView _view;

        /// <summary>0..1: takılma vurgusu. Her Show/Follow çağrısında hedef değiştiyse 0'a döner.</summary>
        public static float Urgency
        {
            get => _view != null ? _view.urgency : 0f;
            set { if (Ensure()) _view.urgency = Mathf.Clamp01(value); }
        }

        public static bool Visible => _view != null && _view.gameObject.activeSelf;

        /// <summary>İşaretçiyi sabit bir dünya noktasında gösterir.</summary>
        public static void Show(Vector3 worldPosition)
        {
            if (!Ensure()) return;
            if (_view.target != null || (_view.point - worldPosition).sqrMagnitude > 0.25f) _view.urgency = 0f;
            _view.target = null;
            _view.point = worldPosition;
            _view.gameObject.SetActive(true);
        }

        /// <summary>İşaretçiyi hareket eden bir hedefin üstünde gösterir (offset dünya ekseninde, ör. Vector3.up * 1.9f).</summary>
        public static void Follow(Transform target, Vector3 worldOffset = default)
        {
            if (target == null) { Hide(); return; }
            if (!Ensure()) return;
            if (_view.target != target) _view.urgency = 0f;
            _view.target = target;
            _view.offset = worldOffset;
            _view.gameObject.SetActive(true);
        }

        public static void Hide()
        {
            if (_view != null) _view.gameObject.SetActive(false);
        }

        /// <summary>İsteğe bağlı renk (varsayılan altın).</summary>
        public static void SetColor(Color c)
        {
            if (Ensure()) _view.SetColor(c);
        }

        private static bool Ensure()
        {
            if (_view != null) return true;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "ObjectiveMarker";
            Object.Destroy(go.GetComponent<Collider>());
            Renderer r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            Shader sh = Resources.Load<Shader>("ObjectiveMarkerOverlay");
            if (sh == null || !sh.isSupported) sh = Shader.Find("Universal Render Pipeline/Unlit");
            Material m = new Material(sh) { name = "ObjectiveMarker_Mat", renderQueue = 4000 };
            r.sharedMaterial = m;
            _view = go.AddComponent<ObjectiveMarkerView>();
            _view.Init(r, m);
            _view.SetColor(DefaultColor);
            go.SetActive(false);
            return true;
        }
    }

    [AddComponentMenu("")]
    public class ObjectiveMarkerView : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset;
        public Vector3 point;
        public float urgency;

        private Renderer _renderer;
        private Material _mat;
        private float _phase;

        internal void Init(Renderer r, Material m) { _renderer = r; _mat = m; }

        internal void SetColor(Color c)
        {
            if (_mat == null) return;
            if (_mat.HasProperty("_Color")) _mat.SetColor("_Color", c);
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", c);
        }

        private void LateUpdate()
        {
            Vector3 p = target != null ? target.position + offset : point;
            float t = Time.time;
            _phase += Time.deltaTime;

            // Uzaklaştıkça büyü: ekranda yaklaşık sabit boyda okunur kalsın (yakında Adaçayı'ndaki boyut).
            Camera cam = Camera.main;
            float dist = cam != null ? Vector3.Distance(cam.transform.position, p) : 3f;
            float baseSize = Mathf.Lerp(0.05f, 0.085f, urgency);
            float size = Mathf.Max(baseSize, dist * Mathf.Lerp(0.016f, 0.024f, urgency));
            size *= 1f + 0.12f * Mathf.Sin(t * 4f);

            float bob = Mathf.Sin(t * 2.4f) * Mathf.Lerp(0.02f, 0.05f, urgency) * Mathf.Max(1f, dist * 0.25f);
            transform.position = p + Vector3.up * bob;
            transform.rotation = Quaternion.Euler(45f, t * 90f, 45f);
            transform.localScale = Vector3.one * size;
        }

        private void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }
    }
}
