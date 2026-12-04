using Game.Core;
using UnityEngine;

namespace MiniGames.Knucklebones
{
    /// <summary>
    /// "Knucklebone" modelinden (PalaceGarden FBX) aşık kemiği klonları üretir. Model yoksa prosedürel
    /// bir yedek kemik kullanır. Fizikli (Rigidbody + BoxCollider) ve yalnızca görsel klonlar üretebilir.
    /// </summary>
    public class KnucklebonesBoneFactory
    {
        private readonly GameObject _template;
        private readonly bool _useModel;
        private readonly Bounds _fallbackBounds = new Bounds(Vector3.zero, new Vector3(0.1f, 0.05f, 0.045f));

        public Quaternion RestRotation { get; private set; }
        public PhysicsMaterial BoneMaterial { get; private set; }
        public PhysicsMaterial GroundMaterial { get; private set; }

        public KnucklebonesBoneFactory(Transform source, float scaleMultiplier, Transform container)
        {
            BoneMaterial = new PhysicsMaterial("KB_Bone");
            BoneMaterial.dynamicFriction = 0.6f;
            BoneMaterial.staticFriction = 0.7f;
            BoneMaterial.bounciness = 0.15f;
            BoneMaterial.frictionCombine = PhysicsMaterialCombine.Average;
            BoneMaterial.bounceCombine = PhysicsMaterialCombine.Average;

            GroundMaterial = new PhysicsMaterial("KB_Ground");
            GroundMaterial.dynamicFriction = 0.6f;
            GroundMaterial.staticFriction = 0.7f;
            GroundMaterial.bounciness = 0.1f;
            GroundMaterial.frictionCombine = PhysicsMaterialCombine.Average;
            GroundMaterial.bounceCombine = PhysicsMaterialCombine.Average;

            if (source != null)
            {
                Quaternion rest = source.rotation;
                Vector3 scale = source.lossyScale * scaleMultiplier;

                _template = Object.Instantiate(source.gameObject);
                _template.name = "KnucklebonesTemplate";
                _template.transform.SetParent(null, false);
                _template.transform.rotation = rest;
                _template.transform.localScale = scale;

                foreach (Collider c in _template.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(c);
                }

                _useModel = _template.GetComponentInChildren<MeshFilter>(true) != null;
                RestRotation = rest;
                source.gameObject.SetActive(false);
            }

            if (!_useModel)
            {
                if (_template != null) Object.Destroy(_template);
                _template = BuildFallbackTemplate(scaleMultiplier);
                RestRotation = Quaternion.identity;
            }

            _template.SetActive(false);
            if (container != null) _template.transform.SetParent(container, true);
        }

        private GameObject BuildFallbackTemplate(float scaleMultiplier)
        {
            GameObject root = new GameObject("KnucklebonesTemplate");
            Material mat = TrainingVisualUtils.CreateMaterial(new Color(0.93f, 0.88f, 0.76f), 0.2f);
            TrainingVisualUtils.CreatePart("Waist", PrimitiveType.Cube, root.transform,
                Vector3.zero, Vector3.zero, new Vector3(0.05f, 0.035f, 0.03f), mat);
            TrainingVisualUtils.CreatePart("End1", PrimitiveType.Cube, root.transform,
                new Vector3(-0.035f, 0f, 0f), Vector3.zero, new Vector3(0.03f, 0.05f, 0.045f), mat);
            TrainingVisualUtils.CreatePart("End2", PrimitiveType.Cube, root.transform,
                new Vector3(0.035f, 0f, 0f), Vector3.zero, new Vector3(0.03f, 0.05f, 0.045f), mat);
            TrainingVisualUtils.CreatePart("Ridge", PrimitiveType.Cube, root.transform,
                new Vector3(0f, 0f, 0.02f), Vector3.zero, new Vector3(0.06f, 0.02f, 0.012f), mat);
            root.transform.localScale = Vector3.one * scaleMultiplier;
            return root;
        }

        /// <summary>Fizik içermeyen görsel klon (elde tutulan kemik için).</summary>
        public GameObject CreateVisualOnly()
        {
            GameObject go = Object.Instantiate(_template);
            go.name = "KnucklebonesVisual";
            go.SetActive(true);
            return go;
        }

        /// <summary>Rigidbody + BoxCollider'lı fizikli kemik. Pozisyon / dönüş çağıran tarafından ayarlanır.</summary>
        public Rigidbody CreatePhysicsBone(float mass, bool continuous)
        {
            GameObject go = Object.Instantiate(_template);
            go.name = "Knucklebone";
            go.SetActive(true);

            GameObject host = go;
            Bounds b = _fallbackBounds;
            if (_useModel)
            {
                MeshFilter mf = go.GetComponentInChildren<MeshFilter>(true);
                if (mf != null && mf.sharedMesh != null)
                {
                    host = mf.gameObject;
                    b = mf.sharedMesh.bounds;
                }
            }

            BoxCollider box = host.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = new Vector3(
                Mathf.Max(0.004f, b.size.x),
                Mathf.Max(0.004f, b.size.y),
                Mathf.Max(0.004f, b.size.z));
            box.sharedMaterial = BoneMaterial;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.25f;
            rb.angularDamping = 1.5f;
            rb.collisionDetectionMode = continuous
                ? CollisionDetectionMode.ContinuousDynamic
                : CollisionDetectionMode.Discrete;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.maxAngularVelocity = 30f;
            return rb;
        }
    }
}
