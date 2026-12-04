using Game.Core;
using UnityEngine;

namespace MiniGames.TamburGazel
{
    /// <summary>
    /// Lala: minderde bağdaş kurmuş oturan basit prosedürel figür (kapsül gövde, küre baş, silindir kavuk).
    /// Konuşurken başını hafifçe sallar; istenen noktaya doğru yavaşça döner.
    /// </summary>
    public class LalaFigure : MonoBehaviour
    {
        private Transform _headPivot;
        private Quaternion _targetRotation;
        private float _nodTimer;
        private float _nodDuration;
        private float _breathSeed;

        public Vector3 HeadWorldPosition => _headPivot != null ? _headPivot.position + Vector3.up * 0.10f : transform.position + Vector3.up * 0.9f;

        public static LalaFigure Create(Transform parent, Vector3 seatPosition, Vector3 lookAtPoint)
        {
            GameObject go = new GameObject("Lala");
            go.transform.SetParent(parent, false);
            go.transform.position = seatPosition;

            LalaFigure lala = go.AddComponent<LalaFigure>();
            lala.Build();
            lala.FaceTowards(lookAtPoint, true);
            return lala;
        }

        private void Build()
        {
            Material robe = TrainingVisualUtils.CreateMaterial(new Color(0.15f, 0.25f, 0.19f), 0.15f);
            Material robeDark = TrainingVisualUtils.CreateMaterial(new Color(0.10f, 0.16f, 0.12f), 0.12f);
            Material sash = TrainingVisualUtils.CreateMaterial(new Color(0.72f, 0.55f, 0.22f), 0.45f, 0.3f);
            Material skin = TrainingVisualUtils.CreateMaterial(new Color(0.78f, 0.60f, 0.47f), 0.30f);
            Material beard = TrainingVisualUtils.CreateMaterial(new Color(0.74f, 0.73f, 0.70f), 0.10f);
            Material kavuk = TrainingVisualUtils.CreateMaterial(new Color(0.94f, 0.92f, 0.86f), 0.20f);
            Material kavukTop = TrainingVisualUtils.CreateMaterial(new Color(0.52f, 0.12f, 0.10f), 0.25f);
            Material eye = TrainingVisualUtils.CreateMaterial(new Color(0.06f, 0.05f, 0.05f), 0.6f);

            Transform root = transform;

            // Bağdaş kurmuş bacaklar
            TrainingVisualUtils.CreatePart("Legs", PrimitiveType.Cube, root,
                new Vector3(0f, 0.08f, 0.14f), Vector3.zero, new Vector3(0.64f, 0.16f, 0.46f), robeDark);
            TrainingVisualUtils.CreatePart("Knee_L", PrimitiveType.Sphere, root,
                new Vector3(-0.24f, 0.10f, 0.30f), Vector3.zero, new Vector3(0.20f, 0.17f, 0.22f), robeDark);
            TrainingVisualUtils.CreatePart("Knee_R", PrimitiveType.Sphere, root,
                new Vector3(0.24f, 0.10f, 0.30f), Vector3.zero, new Vector3(0.20f, 0.17f, 0.22f), robeDark);

            // Gövde (kaftan)
            TrainingVisualUtils.CreatePart("Body", PrimitiveType.Capsule, root,
                new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(0.46f, 0.34f, 0.36f), robe);
            TrainingVisualUtils.CreatePart("Sash", PrimitiveType.Cylinder, root,
                new Vector3(0f, 0.40f, 0f), Vector3.zero, new Vector3(0.47f, 0.035f, 0.37f), sash);

            // Kollar (dizlere uzanır)
            TrainingVisualUtils.CreatePart("Arm_L", PrimitiveType.Capsule, root,
                new Vector3(-0.25f, 0.42f, 0.10f), new Vector3(35f, 0f, 8f), new Vector3(0.12f, 0.20f, 0.12f), robe);
            TrainingVisualUtils.CreatePart("Arm_R", PrimitiveType.Capsule, root,
                new Vector3(0.25f, 0.42f, 0.10f), new Vector3(35f, 0f, -8f), new Vector3(0.12f, 0.20f, 0.12f), robe);
            TrainingVisualUtils.CreatePart("Hand_L", PrimitiveType.Sphere, root,
                new Vector3(-0.24f, 0.24f, 0.28f), Vector3.zero, new Vector3(0.08f, 0.07f, 0.09f), skin);
            TrainingVisualUtils.CreatePart("Hand_R", PrimitiveType.Sphere, root,
                new Vector3(0.24f, 0.24f, 0.28f), Vector3.zero, new Vector3(0.08f, 0.07f, 0.09f), skin);

            // Baş (ayrı pivot: baş sallama için)
            GameObject pivotGo = new GameObject("HeadPivot");
            pivotGo.transform.SetParent(root, false);
            pivotGo.transform.localPosition = new Vector3(0f, 0.80f, 0f);
            _headPivot = pivotGo.transform;

            TrainingVisualUtils.CreatePart("Neck", PrimitiveType.Cylinder, _headPivot,
                new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(0.10f, 0.05f, 0.10f), skin);
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, 0.11f, 0f), Vector3.zero, new Vector3(0.21f, 0.23f, 0.21f), skin);
            TrainingVisualUtils.CreatePart("Beard", PrimitiveType.Sphere, _headPivot,
                new Vector3(0f, 0.03f, 0.07f), Vector3.zero, new Vector3(0.16f, 0.15f, 0.10f), beard);
            TrainingVisualUtils.CreatePart("Eye_L", PrimitiveType.Sphere, _headPivot,
                new Vector3(-0.045f, 0.14f, 0.095f), Vector3.zero, new Vector3(0.025f, 0.02f, 0.02f), eye);
            TrainingVisualUtils.CreatePart("Eye_R", PrimitiveType.Sphere, _headPivot,
                new Vector3(0.045f, 0.14f, 0.095f), Vector3.zero, new Vector3(0.025f, 0.02f, 0.02f), eye);

            // Kavuk
            TrainingVisualUtils.CreatePart("Kavuk", PrimitiveType.Cylinder, _headPivot,
                new Vector3(0f, 0.27f, 0f), Vector3.zero, new Vector3(0.27f, 0.10f, 0.27f), kavuk);
            TrainingVisualUtils.CreatePart("KavukBand", PrimitiveType.Cylinder, _headPivot,
                new Vector3(0f, 0.21f, 0f), Vector3.zero, new Vector3(0.285f, 0.025f, 0.285f), sash);
            TrainingVisualUtils.CreatePart("KavukTop", PrimitiveType.Cylinder, _headPivot,
                new Vector3(0f, 0.385f, 0f), Vector3.zero, new Vector3(0.13f, 0.03f, 0.13f), kavukTop);

            _breathSeed = Random.value * 10f;
        }

        public void FaceTowards(Vector3 worldPoint, bool instant)
        {
            Vector3 dir = worldPoint - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            _targetRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            if (instant)
            {
                transform.rotation = _targetRotation;
            }
        }

        /// <summary>Konuşurken/onaylarken kısa baş sallama.</summary>
        public void Nod(float duration = 0.9f)
        {
            _nodDuration = Mathf.Max(0.2f, duration);
            _nodTimer = _nodDuration;
        }

        private void Update()
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, _targetRotation, Time.deltaTime * 2.2f);

            if (_headPivot == null) return;

            float pitch = Mathf.Sin(Time.time * 0.9f + _breathSeed) * 1.5f;
            if (_nodTimer > 0f)
            {
                _nodTimer -= Time.deltaTime;
                float k = 1f - Mathf.Clamp01(_nodTimer / _nodDuration);
                pitch += Mathf.Sin(k * Mathf.PI * 2f) * 9f;
            }
            _headPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }
}
