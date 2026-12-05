using System.Collections;
using Game.Core;
using UnityEngine;

namespace MiniGames.FinalScenes
{
    /// <summary>
    /// Ofise gelip oyuncuya iş kitleyen plaza müdürü.
    /// Projedeki diğer karakter figürleriyle (PrinceRoomLala vb.) aynı sade low-poly dilde kurulur:
    /// lacivert takım elbise, beyaz gömlek, bordo kravat, gözlük, elinde kupa ve dosya altlığı.
    /// </summary>
    public class OfficeManagerFigure : MonoBehaviour
    {
        private Transform _body;
        private Transform _head;
        private Transform _rightArm;
        private Transform _leftArm;
        private bool _talking;
        private float _talkTime;

        public static OfficeManagerFigure Create(Transform parent, Vector3 position, Vector3 lookAt)
        {
            GameObject root = new GameObject("OfficeManager");
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            OfficeManagerFigure mgr = root.AddComponent<OfficeManagerFigure>();
            mgr.BuildVisual();
            mgr.FacePoint(lookAt);
            return mgr;
        }

        private void BuildVisual()
        {
            Material suit = TrainingVisualUtils.CreateMaterial(new Color(0.13f, 0.16f, 0.23f), 0.14f);
            Material pants = TrainingVisualUtils.CreateMaterial(new Color(0.11f, 0.13f, 0.18f), 0.12f);
            Material shirt = TrainingVisualUtils.CreateMaterial(new Color(0.92f, 0.93f, 0.96f), 0.08f);
            Material tie = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.12f, 0.16f), 0.25f);
            Material skin = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.63f, 0.50f), 0.16f);
            Material hair = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.14f, 0.13f), 0.22f);
            Material shoe = TrainingVisualUtils.CreateMaterial(new Color(0.08f, 0.08f, 0.09f), 0.45f);
            Material glasses = TrainingVisualUtils.CreateMaterial(new Color(0.09f, 0.10f, 0.12f), 0.7f, 0.6f);
            Material mugMat = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.89f, 0.92f), 0.65f);
            Material coffeeMat = TrainingVisualUtils.CreateMaterial(new Color(0.15f, 0.09f, 0.05f), 0.5f);
            Material clipboardMat = TrainingVisualUtils.CreateMaterial(new Color(0.32f, 0.24f, 0.16f), 0.3f);
            Material paperMat = TrainingVisualUtils.CreateMaterial(new Color(0.95f, 0.95f, 0.93f), 0.08f);

            GameObject bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            _body = bodyGo.transform;

            // Bacaklar & ayakkabılar
            for (int side = -1; side <= 1; side += 2)
            {
                TrainingVisualUtils.CreatePart("Leg_" + side, PrimitiveType.Cylinder, _body,
                    new Vector3(side * 0.11f, 0.44f, 0f), Vector3.zero, new Vector3(0.16f, 0.44f, 0.17f), pants);
                TrainingVisualUtils.CreatePart("Shoe_" + side, PrimitiveType.Cube, _body,
                    new Vector3(side * 0.11f, 0.035f, 0.06f), Vector3.zero, new Vector3(0.11f, 0.07f, 0.26f), shoe);
            }

            // Ceket gövdesi, omuzlar, gömlek & kravat
            TrainingVisualUtils.CreatePart("Jacket", PrimitiveType.Cube, _body,
                new Vector3(0f, 1.15f, 0f), Vector3.zero, new Vector3(0.46f, 0.62f, 0.26f), suit);
            TrainingVisualUtils.CreatePart("Shoulders", PrimitiveType.Sphere, _body,
                new Vector3(0f, 1.44f, 0f), Vector3.zero, new Vector3(0.56f, 0.18f, 0.30f), suit);
            TrainingVisualUtils.CreatePart("ShirtFront", PrimitiveType.Cube, _body,
                new Vector3(0f, 1.24f, 0.125f), Vector3.zero, new Vector3(0.16f, 0.42f, 0.03f), shirt);
            TrainingVisualUtils.CreatePart("Tie", PrimitiveType.Cube, _body,
                new Vector3(0f, 1.22f, 0.145f), Vector3.zero, new Vector3(0.055f, 0.36f, 0.015f), tie);

            // Sağ kol (elinde kahve kupası — konuşurken hafif jest yapar)
            GameObject rArmGo = new GameObject("RightArm");
            rArmGo.transform.SetParent(_body, false);
            rArmGo.transform.localPosition = new Vector3(0.28f, 1.40f, 0.02f);
            _rightArm = rArmGo.transform;
            TrainingVisualUtils.CreatePart("SleeveR", PrimitiveType.Capsule, _rightArm,
                new Vector3(0.02f, -0.22f, 0.06f), new Vector3(-24f, 0f, -6f), new Vector3(0.13f, 0.28f, 0.13f), suit);
            TrainingVisualUtils.CreatePart("HandR", PrimitiveType.Sphere, _rightArm,
                new Vector3(0.03f, -0.44f, 0.16f), Vector3.zero, new Vector3(0.08f, 0.09f, 0.08f), skin);
            // Kahve kupası
            TrainingVisualUtils.CreatePart("Mug", PrimitiveType.Cylinder, _rightArm,
                new Vector3(0.03f, -0.43f, 0.22f), Vector3.zero, new Vector3(0.085f, 0.055f, 0.085f), mugMat);
            TrainingVisualUtils.CreatePart("MugCoffee", PrimitiveType.Cylinder, _rightArm,
                new Vector3(0.03f, -0.382f, 0.22f), Vector3.zero, new Vector3(0.072f, 0.006f, 0.072f), coffeeMat);

            // Sol kol (elinde dosya altlığı / rapor)
            GameObject lArmGo = new GameObject("LeftArm");
            lArmGo.transform.SetParent(_body, false);
            lArmGo.transform.localPosition = new Vector3(-0.28f, 1.40f, 0.02f);
            _leftArm = lArmGo.transform;
            TrainingVisualUtils.CreatePart("SleeveL", PrimitiveType.Capsule, _leftArm,
                new Vector3(-0.02f, -0.22f, 0.08f), new Vector3(-34f, 0f, 8f), new Vector3(0.13f, 0.28f, 0.13f), suit);
            TrainingVisualUtils.CreatePart("HandL", PrimitiveType.Sphere, _leftArm,
                new Vector3(-0.02f, -0.42f, 0.20f), Vector3.zero, new Vector3(0.08f, 0.09f, 0.08f), skin);
            TrainingVisualUtils.CreatePart("Clipboard", PrimitiveType.Cube, _leftArm,
                new Vector3(0.02f, -0.36f, 0.26f), new Vector3(-25f, 12f, 0f), new Vector3(0.22f, 0.30f, 0.015f), clipboardMat);
            TrainingVisualUtils.CreatePart("ReportPaper", PrimitiveType.Cube, _leftArm,
                new Vector3(0.02f, -0.36f, 0.27f), new Vector3(-25f, 12f, 0f), new Vector3(0.19f, 0.26f, 0.008f), paperMat);

            // Boyun & kafa
            TrainingVisualUtils.CreatePart("Neck", PrimitiveType.Cylinder, _body,
                new Vector3(0f, 1.52f, 0f), Vector3.zero, new Vector3(0.10f, 0.07f, 0.10f), skin);

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(_body, false);
            headGo.transform.localPosition = new Vector3(0f, 1.66f, 0.01f);
            _head = headGo.transform;

            TrainingVisualUtils.CreatePart("Face", PrimitiveType.Sphere, _head,
                Vector3.zero, Vector3.zero, new Vector3(0.21f, 0.25f, 0.22f), skin);
            TrainingVisualUtils.CreatePart("HairTop", PrimitiveType.Sphere, _head,
                new Vector3(0f, 0.06f, -0.02f), Vector3.zero, new Vector3(0.22f, 0.16f, 0.23f), hair);
            // Gözlük çerçevesi
            TrainingVisualUtils.CreatePart("GlassesBridge", PrimitiveType.Cube, _head,
                new Vector3(0f, 0.015f, 0.105f), Vector3.zero, new Vector3(0.15f, 0.014f, 0.015f), glasses);
            for (int side = -1; side <= 1; side += 2)
            {
                TrainingVisualUtils.CreatePart("Lens_" + side, PrimitiveType.Cube, _head,
                    new Vector3(side * 0.045f, 0.012f, 0.104f), Vector3.zero, new Vector3(0.055f, 0.036f, 0.012f), glasses);
            }
        }

        public void FacePoint(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
        }

        public IEnumerator TurnToPoint(Vector3 point, float seconds)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) yield break;
            Quaternion from = transform.rotation;
            Quaternion to = Quaternion.LookRotation(d.normalized, Vector3.up);
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
                transform.rotation = Quaternion.Slerp(from, to, k);
                yield return null;
            }
            transform.rotation = to;
        }

        public void SetTalking(bool talking)
        {
            _talking = talking;
        }

        public IEnumerator WalkTo(Vector3 target, float speed)
        {
            target.y = transform.position.y;
            FacePoint(target);
            float phase = 0f;
            while (true)
            {
                Vector3 p = transform.position;
                Vector3 to = target - p;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist < 0.04f) break;
                float step = Mathf.Min(dist, speed * Time.deltaTime);
                transform.position = p + to / dist * step;
                phase += Time.deltaTime * 8.2f;
                if (_body != null)
                {
                    _body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(phase)) * 0.03f, 0f);
                }
                yield return null;
            }
            if (_body != null) _body.localPosition = Vector3.zero;
        }

        private void Update()
        {
            if (_head == null) return;
            if (_talking)
            {
                _talkTime += Time.deltaTime;
                float nod = Mathf.Sin(_talkTime * 5.0f) * 3.8f + Mathf.Sin(_talkTime * 1.9f) * 2.2f;
                float yaw = Mathf.Sin(_talkTime * 1.1f) * 5.5f;
                _head.localRotation = Quaternion.Euler(7f + nod, yaw, 0f);
                if (_rightArm != null)
                {
                    float gesture = Mathf.Sin(_talkTime * 3.1f) * 7f;
                    _rightArm.localRotation = Quaternion.Euler(-8f + gesture, 0f, 0f);
                }
                if (_leftArm != null)
                {
                    float lift = Mathf.Sin(_talkTime * 2.2f + 1f) * 4f;
                    _leftArm.localRotation = Quaternion.Euler(-6f + lift, 0f, 0f);
                }
            }
            else
            {
                _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(5f, 0f, 0f), Time.deltaTime * 3.5f);
                if (_rightArm != null)
                {
                    _rightArm.localRotation = Quaternion.Slerp(_rightArm.localRotation, Quaternion.identity, Time.deltaTime * 3.5f);
                }
                if (_leftArm != null)
                {
                    _leftArm.localRotation = Quaternion.Slerp(_leftArm.localRotation, Quaternion.identity, Time.deltaTime * 3.5f);
                }
            }
        }
    }
}
