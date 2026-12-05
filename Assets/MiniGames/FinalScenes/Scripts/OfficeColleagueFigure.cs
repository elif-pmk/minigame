using Game.Core;
using UnityEngine;

namespace MiniGames.FinalScenes
{
    /// <summary>
    /// Mesai bitmiş ama kalkmayan iş arkadaşları: masasında oturan, ekrana dönük, düz renkli low-poly figür
    /// (oyunun HaremWalkFigure dilinde: kapsül gövde, büyükçe küre baş, dokusuz renk).
    /// Hepsi ekranına bakar; kimse oyuncuya dönmez. Biri yazar, biri telefonda dinler, biri sadece ekrana bakar.
    /// </summary>
    public class OfficeColleagueFigure : MonoBehaviour
    {
        public enum Activity
        {
            Typing,
            Phone,
            Staring
        }

        private Transform _visual;
        private Transform _head;
        private Transform _armL;
        private Transform _armR;
        private Activity _activity;
        private float _seed;

        /// <summary>localSeatPos: sandalyenin oturma noktası (zemin seviyesinde), +Z ekrana bakar.</summary>
        public static OfficeColleagueFigure Create(Transform parent, Vector3 localSeatPos, float yaw,
            Color shirtColor, Color hairColor, Color skinColor, Activity activity)
        {
            GameObject root = new GameObject("Colleague_" + activity);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localSeatPos;
            root.transform.localEulerAngles = new Vector3(0f, yaw, 0f);

            OfficeColleagueFigure fig = root.AddComponent<OfficeColleagueFigure>();
            fig._activity = activity;
            fig._seed = Random.Range(0f, 10f);
            fig.Build(shirtColor, hairColor, skinColor);

            // Oyuncu oturan iş arkadaşının içinden geçmesin (manager'ın küre çarpışma testi bunu görür)
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.65f, 0.05f);
            col.size = new Vector3(0.62f, 1.3f, 0.7f);
            return fig;
        }

        private void Build(Color shirtColor, Color hairColor, Color skinColor)
        {
            Material shirt = TrainingVisualUtils.CreateMaterial(shirtColor, 0.1f);
            Material trousers = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.21f, 0.24f), 0.1f);
            Material skin = TrainingVisualUtils.CreateMaterial(skinColor, 0.18f);
            Material hair = TrainingVisualUtils.CreateMaterial(hairColor, 0.12f);
            Material phone = TrainingVisualUtils.CreateMaterial(new Color(0.12f, 0.12f, 0.14f), 0.3f);

            GameObject v = new GameObject("Visual");
            v.transform.SetParent(transform, false);
            _visual = v.transform;

            // Gövde (hafif öne eğik), uyluklar öne uzanır, baldırlar aşağı
            TrainingVisualUtils.CreatePart("Torso", PrimitiveType.Capsule, _visual,
                new Vector3(0f, 0.86f, -0.02f), new Vector3(8f, 0f, 0f), new Vector3(0.40f, 0.30f, 0.30f), shirt);
            TrainingVisualUtils.CreatePart("Thighs", PrimitiveType.Capsule, _visual,
                new Vector3(0f, 0.56f, 0.18f), new Vector3(90f, 0f, 0f), new Vector3(0.36f, 0.22f, 0.17f), trousers);
            for (int side = -1; side <= 1; side += 2)
            {
                TrainingVisualUtils.CreatePart("Shin_" + side, PrimitiveType.Capsule, _visual,
                    new Vector3(side * 0.09f, 0.27f, 0.38f), Vector3.zero, new Vector3(0.13f, 0.24f, 0.13f), trousers);
            }

            _armR = MakeArm("Arm_R", 0.22f, shirt, skin);
            if (_activity == Activity.Phone)
            {
                // Dirsekten bükülü sol kol: telefon kulakta (tek parça kol başa yetişmediği için iki parça)
                Vector3 shoulder = new Vector3(-0.22f, 1.05f, 0f);
                Vector3 elbow = new Vector3(-0.30f, 0.84f, 0.13f);
                Vector3 hand = new Vector3(-0.19f, 1.20f, 0.05f);
                Limb("UpperArm_L", shoulder, elbow, 0.11f, shirt);
                Limb("Forearm_L", elbow, hand, 0.10f, shirt);
                TrainingVisualUtils.CreatePart("Hand_L", PrimitiveType.Sphere, _visual,
                    hand, Vector3.zero, Vector3.one * 0.085f, skin);
                TrainingVisualUtils.CreatePart("Phone", PrimitiveType.Cube, _visual,
                    hand + new Vector3(0.035f, 0.04f, 0f), new Vector3(0f, 0f, -12f), new Vector3(0.03f, 0.14f, 0.07f), phone);
            }
            else
            {
                _armL = MakeArm("Arm_L", -0.22f, shirt, skin);
            }

            GameObject hp = new GameObject("HeadPivot");
            hp.transform.SetParent(_visual, false);
            hp.transform.localPosition = new Vector3(0f, 1.13f, 0.02f);
            _head = hp.transform;
            const float hd = 0.28f;
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _head,
                new Vector3(0f, hd * 0.5f, 0f), Vector3.zero, Vector3.one * hd, skin);
            TrainingVisualUtils.CreatePart("Nose", PrimitiveType.Sphere, _head,
                new Vector3(0f, hd * 0.46f, hd * 0.5f), Vector3.zero, Vector3.one * (hd * 0.17f), skin);
            TrainingVisualUtils.CreatePart("Hair", PrimitiveType.Sphere, _head,
                new Vector3(0f, hd * 0.66f, -hd * 0.08f), Vector3.zero,
                new Vector3(hd * 1.06f, hd * 0.72f, hd * 1.06f), hair);
        }

        private void Limb(string objName, Vector3 a, Vector3 b, float thickness, Material mat)
        {
            Vector3 d = b - a;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, d.normalized);
            GameObject part = TrainingVisualUtils.CreatePart(objName, PrimitiveType.Capsule, _visual,
                (a + b) * 0.5f, Vector3.zero, new Vector3(thickness, d.magnitude * 0.5f + thickness * 0.25f, thickness), mat);
            part.transform.localRotation = rot;
        }

        private Transform MakeArm(string objName, float x, Material sleeve, Material skin)
        {
            GameObject pivot = new GameObject(objName);
            pivot.transform.SetParent(_visual, false);
            pivot.transform.localPosition = new Vector3(x, 1.05f, 0f);
            TrainingVisualUtils.CreatePart("Sleeve", PrimitiveType.Capsule, pivot.transform,
                new Vector3(0f, -0.27f, 0f), Vector3.zero, new Vector3(0.11f, 0.28f, 0.11f), sleeve);
            TrainingVisualUtils.CreatePart("Hand", PrimitiveType.Sphere, pivot.transform,
                new Vector3(0f, -0.56f, 0f), Vector3.zero, Vector3.one * 0.085f, skin);
            return pivot.transform;
        }

        private void Update()
        {
            if (_visual == null) return;
            float t = Time.time + _seed;

            // Yavaş nefes; arada bir sandalyede kıpırdanma
            _visual.localPosition = new Vector3(0f, Mathf.Sin(t * 1.2f) * 0.004f, 0f);

            switch (_activity)
            {
                case Activity.Typing:
                {
                    // Klavyeye uzanan kollar; düzensiz küçük vuruşlar, ara ara durur
                    float burst = Mathf.Clamp01(Mathf.Sin(t * 0.45f) * 2f + 0.6f);
                    float l = Mathf.Abs(Mathf.Sin(t * 13f)) * 3f * burst;
                    float r = Mathf.Abs(Mathf.Sin(t * 11f + 1.3f)) * 3f * burst;
                    if (_armL != null) _armL.localRotation = Quaternion.Euler(-62f + l, 0f, -8f);
                    if (_armR != null) _armR.localRotation = Quaternion.Euler(-62f + r, 0f, 8f);
                    if (_head != null) _head.localRotation = Quaternion.Euler(6f + Mathf.Sin(t * 0.3f) * 2f, Mathf.Sin(t * 0.21f) * 6f, 0f);
                    break;
                }
                case Activity.Phone:
                {
                    // Sol el telefonu kulağa tutar (sabit), sağ el farede; baş yana yatık, arada bir onaylar gibi sallanır
                    if (_armR != null) _armR.localRotation = Quaternion.Euler(-58f + Mathf.Sin(t * 0.8f) * 2f, 0f, 10f);
                    float nod = Mathf.Max(0f, Mathf.Sin(t * 0.9f)) * 6f;
                    if (_head != null) _head.localRotation = Quaternion.Euler(4f + nod, 0f, 9f);
                    break;
                }
                default:
                {
                    // Elleri masada, yalnızca ekrana bakıyor; çok seyrek fare hareketi
                    if (_armL != null) _armL.localRotation = Quaternion.Euler(-55f, 0f, -12f);
                    if (_armR != null) _armR.localRotation = Quaternion.Euler(-58f + Mathf.Max(0f, Mathf.Sin(t * 0.37f)) * 2f, 0f, 10f);
                    if (_head != null) _head.localRotation = Quaternion.Euler(10f, 0f, Mathf.Sin(t * 0.17f) * 3f);
                    break;
                }
            }
        }
    }
}
