using System.Collections;
using Game.Core;
using UnityEngine;

namespace MiniGames.PrinceRoom
{
    /// <summary>
    /// Kapıda "hayırlı geceler" diyen Lala: birkaç primitive'den basit low-poly figür (kaftan, kuşak, sakal, kavuk).
    /// Collider'ı yoktur. Konuşurken hafifçe başını sallar, giderken adım ritminde iner kalkar.
    /// </summary>
    public class PrinceRoomLala : MonoBehaviour
    {
        private Transform _body;
        private Transform _head;
        private bool _talking;
        private float _talkTime;

        public static PrinceRoomLala Create(Transform parent, Vector3 position, Vector3 lookAt)
        {
            GameObject root = new GameObject("Lala");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            PrinceRoomLala lala = root.AddComponent<PrinceRoomLala>();
            lala.BuildVisual(false);
            lala.FacePoint(lookAt);
            return lala;
        }

        /// <summary>
        /// Chapter II sabahı kapıda duran büyük ağabey: aynı iskelet, genç (sakalsız, ince bıyık), koyu kırmızı kaftan,
        /// kuşağında kılıç kabzası, biraz daha uzun.
        /// </summary>
        public static PrinceRoomLala CreateBrother(Transform parent, Vector3 position, Vector3 lookAt)
        {
            GameObject root = new GameObject("Agabey");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            root.transform.localScale = Vector3.one * 1.07f;
            PrinceRoomLala brother = root.AddComponent<PrinceRoomLala>();
            brother.BuildVisual(true);
            brother.FacePoint(lookAt);
            return brother;
        }

        private void BuildVisual(bool brother)
        {
            Material robe = TrainingVisualUtils.CreateMaterial(brother ? new Color(0.42f, 0.08f, 0.09f) : new Color(0.20f, 0.30f, 0.22f), 0.08f);
            Material inner = TrainingVisualUtils.CreateMaterial(brother ? new Color(0.80f, 0.62f, 0.28f) : new Color(0.78f, 0.70f, 0.52f), 0.08f);
            Material sash = TrainingVisualUtils.CreateMaterial(brother ? new Color(0.12f, 0.10f, 0.10f) : new Color(0.55f, 0.14f, 0.12f), 0.1f);
            Material skin = TrainingVisualUtils.CreateMaterial(new Color(0.74f, 0.56f, 0.44f), 0.15f);
            Material beard = TrainingVisualUtils.CreateMaterial(brother ? new Color(0.16f, 0.11f, 0.08f) : new Color(0.78f, 0.76f, 0.72f), 0.05f);
            Material turban = TrainingVisualUtils.CreateMaterial(new Color(0.93f, 0.91f, 0.86f), 0.05f);
            Material shoe = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.10f, 0.08f), 0.2f);

            GameObject bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(transform, false);
            _body = bodyGo.transform;

            // kaftan: altta geniş, üstte dar
            TrainingVisualUtils.CreatePart("RobeLow", PrimitiveType.Cylinder, _body, new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(0.62f, 0.45f, 0.5f), robe);
            TrainingVisualUtils.CreatePart("RobeHigh", PrimitiveType.Cylinder, _body, new Vector3(0f, 1.12f, 0f), Vector3.zero, new Vector3(0.5f, 0.3f, 0.38f), robe);
            TrainingVisualUtils.CreatePart("InnerFront", PrimitiveType.Cube, _body, new Vector3(0f, 0.78f, 0.2f), Vector3.zero, new Vector3(0.16f, 1.2f, 0.06f), inner);
            TrainingVisualUtils.CreatePart("Sash", PrimitiveType.Cylinder, _body, new Vector3(0f, 0.95f, 0f), Vector3.zero, new Vector3(0.52f, 0.06f, 0.42f), sash);
            TrainingVisualUtils.CreatePart("Shoulders", PrimitiveType.Sphere, _body, new Vector3(0f, 1.38f, 0f), Vector3.zero, new Vector3(0.58f, 0.22f, 0.38f), robe);
            for (int s = -1; s <= 1; s += 2)
            {
                TrainingVisualUtils.CreatePart("Arm", PrimitiveType.Capsule, _body, new Vector3(s * 0.3f, 1.08f, 0.05f), new Vector3(-12f, 0f, s * 8f), new Vector3(0.15f, 0.32f, 0.15f), robe);
                TrainingVisualUtils.CreatePart("Hand", PrimitiveType.Sphere, _body, new Vector3(s * 0.32f, 0.74f, 0.13f), Vector3.zero, new Vector3(0.08f, 0.1f, 0.08f), skin);
                TrainingVisualUtils.CreatePart("Shoe", PrimitiveType.Cube, _body, new Vector3(s * 0.12f, 0.03f, 0.16f), Vector3.zero, new Vector3(0.12f, 0.06f, 0.26f), shoe);
            }

            GameObject headGo = new GameObject("Head");
            headGo.transform.SetParent(_body, false);
            headGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            _head = headGo.transform;
            TrainingVisualUtils.CreatePart("Face", PrimitiveType.Sphere, _head, Vector3.zero, Vector3.zero, new Vector3(0.22f, 0.26f, 0.23f), skin);
            if (brother)
            {
                // ince bıyık, küçük sarık + kırmızı tepe; kuşakta kılıç kabzası
                TrainingVisualUtils.CreatePart("Mustache", PrimitiveType.Cube, _head, new Vector3(0f, -0.04f, 0.11f), Vector3.zero, new Vector3(0.12f, 0.022f, 0.03f), beard);
                TrainingVisualUtils.CreatePart("Turban", PrimitiveType.Sphere, _head, new Vector3(0f, 0.14f, -0.01f), Vector3.zero, new Vector3(0.3f, 0.18f, 0.3f), turban);
                TrainingVisualUtils.CreatePart("TurbanTop", PrimitiveType.Cylinder, _head, new Vector3(0f, 0.24f, -0.01f), Vector3.zero, new Vector3(0.12f, 0.07f, 0.12f), robe);
                Material steel = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.56f, 0.6f), 0.6f, 0.7f);
                TrainingVisualUtils.CreatePart("SwordGrip", PrimitiveType.Cylinder, _body, new Vector3(-0.27f, 1.0f, 0.12f), new Vector3(0f, 0f, 35f), new Vector3(0.035f, 0.1f, 0.035f), sash);
                TrainingVisualUtils.CreatePart("SwordGuard", PrimitiveType.Cube, _body, new Vector3(-0.22f, 0.93f, 0.12f), new Vector3(0f, 0f, 35f), new Vector3(0.12f, 0.02f, 0.03f), steel);
                TrainingVisualUtils.CreatePart("Scabbard", PrimitiveType.Cube, _body, new Vector3(-0.08f, 0.66f, 0.13f), new Vector3(0f, 0f, 35f), new Vector3(0.05f, 0.55f, 0.03f), sash);
            }
            else
            {
                TrainingVisualUtils.CreatePart("Beard", PrimitiveType.Sphere, _head, new Vector3(0f, -0.11f, 0.07f), new Vector3(15f, 0f, 0f), new Vector3(0.2f, 0.22f, 0.14f), beard);
                TrainingVisualUtils.CreatePart("Turban", PrimitiveType.Sphere, _head, new Vector3(0f, 0.15f, -0.01f), Vector3.zero, new Vector3(0.34f, 0.22f, 0.34f), turban);
                TrainingVisualUtils.CreatePart("TurbanTop", PrimitiveType.Cylinder, _head, new Vector3(0f, 0.26f, -0.01f), Vector3.zero, new Vector3(0.14f, 0.06f, 0.14f), sash);
            }
        }

        public void FacePoint(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        public void SetTalking(bool talking)
        {
            _talking = talking;
        }

        /// <summary>Hedefe yürür (adım ritminde iner kalkar), varınca durur.</summary>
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
                if (dist < 0.03f) break;
                float step = Mathf.Min(dist, speed * Time.deltaTime);
                transform.position = p + to / dist * step;
                phase += Time.deltaTime * 7.5f;
                if (_body != null) _body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(phase)) * 0.035f, 0f);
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
                float nod = Mathf.Sin(_talkTime * 5.2f) * 3.5f + Mathf.Sin(_talkTime * 1.7f) * 2f;
                _head.localRotation = Quaternion.Euler(6f + nod, Mathf.Sin(_talkTime * 0.9f) * 6f, 0f);
            }
            else
            {
                _head.localRotation = Quaternion.Slerp(_head.localRotation, Quaternion.Euler(4f, 0f, 0f), Time.deltaTime * 3f);
            }
        }
    }
}
