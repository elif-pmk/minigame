using System.Collections;
using Game.Core;
using UnityEngine;

namespace MiniGames.FinalScenes
{
    /// <summary>
    /// Ofise gelip oyuncuya iş kitleyen plaza müdürü.
    /// Oyunun geri kalanındaki figürlerle (HaremWalkFigure, DivanFigure) aynı dil: kapsül gövde + küre kafa,
    /// düz (dokusuz, az parlak) renkler, büyükçe baş. Ama bu sefer entari yerine takım elbise:
    /// antrasit-lacivert ceket, açık mavi-gri gömlek, soluk bordo kravat, boynunda kart askısı, gözlük,
    /// sağ elinde kupa, sol elinde tablet. Kalçadan dönen bacaklar ve omuzdan dönen kollarla yürür; konuşurken
    /// başını sallar ve sağ eliyle hafif jest yapar.
    /// </summary>
    public class OfficeManagerFigure : MonoBehaviour
    {
        private const float HipY = 0.78f;
        private const float ShoulderY = 1.38f;

        private Transform _visual;
        private Transform _head;
        private Transform _rightArm;
        private Transform _leftArm;
        private Transform _rightLeg;
        private Transform _leftLeg;

        private bool _talking;
        private float _talkBlend;
        private float _talkTime;
        private float _walkBlend;
        private float _phase;
        private float _lastStepSign;
        private bool _walking;

        /// <summary>Her adımda (ayak yere bastığında) çağrılır; ses için.</summary>
        public System.Action<Vector3> Footstep;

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
            // Düz, hafif soluk (floresan altında) renkler; parlaklık düşük: oyunun düz renk dili
            Material suit = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.23f, 0.30f), 0.12f);
            Material trousers = TrainingVisualUtils.CreateMaterial(new Color(0.17f, 0.19f, 0.25f), 0.10f);
            Material shirt = TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.85f, 0.90f), 0.10f);
            Material tie = TrainingVisualUtils.CreateMaterial(new Color(0.50f, 0.22f, 0.25f), 0.15f);
            Material skin = TrainingVisualUtils.CreateMaterial(new Color(0.84f, 0.67f, 0.54f), 0.18f);
            Material hair = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.20f, 0.19f), 0.12f);
            Material shoe = TrainingVisualUtils.CreateMaterial(new Color(0.11f, 0.10f, 0.10f), 0.30f);
            Material frame = TrainingVisualUtils.CreateMaterial(new Color(0.10f, 0.10f, 0.12f), 0.25f);
            Material lanyard = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.44f, 0.52f), 0.12f);
            Material badge = TrainingVisualUtils.CreateMaterial(new Color(0.93f, 0.93f, 0.90f), 0.15f);
            Material mug = TrainingVisualUtils.CreateMaterial(new Color(0.90f, 0.90f, 0.88f), 0.30f);
            Material mugBand = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.44f, 0.52f), 0.20f);
            Material tabletBody = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.17f, 0.19f), 0.30f);
            Material tabletScreen = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.72f, 0.84f), 0.4f, 0f,
                new Color(0.38f, 0.48f, 0.60f));

            GameObject visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(transform, false);
            _visual = visualGo.transform;

            // Bacaklar: kalçadan dönen pivotlar (yürürken öne-arkaya)
            _leftLeg = MakeLeg("Leg_L", -0.11f, trousers, shoe);
            _rightLeg = MakeLeg("Leg_R", 0.11f, trousers, shoe);

            // Ceket gövdesi (kapsül) + ceket eteği
            TrainingVisualUtils.CreatePart("Jacket", PrimitiveType.Capsule, _visual,
                new Vector3(0f, 1.08f, 0f), Vector3.zero, new Vector3(0.44f, 0.36f, 0.32f), suit);
            TrainingVisualUtils.CreatePart("JacketHem", PrimitiveType.Cylinder, _visual,
                new Vector3(0f, 0.82f, 0f), Vector3.zero, new Vector3(0.42f, 0.06f, 0.30f), suit);

            // Gömlek göğsü, kravat ve iki yaka (V kesimi)
            TrainingVisualUtils.CreatePart("ShirtFront", PrimitiveType.Cube, _visual,
                new Vector3(0f, 1.27f, 0.145f), Vector3.zero, new Vector3(0.13f, 0.26f, 0.04f), shirt);
            TrainingVisualUtils.CreatePart("Tie", PrimitiveType.Cube, _visual,
                new Vector3(0f, 1.24f, 0.170f), Vector3.zero, new Vector3(0.045f, 0.25f, 0.012f), tie);
            TrainingVisualUtils.CreatePart("TieKnot", PrimitiveType.Cube, _visual,
                new Vector3(0f, 1.37f, 0.162f), Vector3.zero, new Vector3(0.05f, 0.04f, 0.02f), tie);
            for (int side = -1; side <= 1; side += 2)
            {
                TrainingVisualUtils.CreatePart("Lapel_" + side, PrimitiveType.Cube, _visual,
                    new Vector3(side * 0.075f, 1.27f, 0.162f), new Vector3(0f, 0f, side * -16f),
                    new Vector3(0.05f, 0.28f, 0.02f), suit);
            }

            // Kart askısı ve şirket kartı (ismi/logosu yok)
            for (int side = -1; side <= 1; side += 2)
            {
                TrainingVisualUtils.CreatePart("Lanyard_" + side, PrimitiveType.Cube, _visual,
                    new Vector3(side * 0.04f, 1.20f, 0.176f), new Vector3(0f, 0f, side * -10f),
                    new Vector3(0.012f, 0.30f, 0.006f), lanyard);
            }
            TrainingVisualUtils.CreatePart("Badge", PrimitiveType.Cube, _visual,
                new Vector3(0f, 1.04f, 0.170f), Vector3.zero, new Vector3(0.07f, 0.095f, 0.008f), badge);

            // Kollar: omuzdan sarkar
            _rightArm = MakeArm("Arm_R", 0.25f, suit, skin);
            _leftArm = MakeArm("Arm_L", -0.25f, suit, skin);

            // Sağ el: kupa
            GameObject mugGo = new GameObject("Mug");
            mugGo.transform.SetParent(_rightArm, false);
            mugGo.transform.localPosition = new Vector3(0f, -0.64f, 0.07f);
            TrainingVisualUtils.CreatePart("MugBody", PrimitiveType.Cylinder, mugGo.transform,
                Vector3.zero, Vector3.zero, new Vector3(0.085f, 0.055f, 0.085f), mug);
            TrainingVisualUtils.CreatePart("MugBand", PrimitiveType.Cylinder, mugGo.transform,
                new Vector3(0f, 0.01f, 0f), Vector3.zero, new Vector3(0.088f, 0.014f, 0.088f), mugBand);

            // Sol el: tablet (ekranı içe dönük, göğse yakın tutulur)
            GameObject tabGo = new GameObject("Tablet");
            tabGo.transform.SetParent(_leftArm, false);
            tabGo.transform.localPosition = new Vector3(0.03f, -0.58f, 0.07f);
            tabGo.transform.localEulerAngles = new Vector3(-12f, 12f, 0f);
            TrainingVisualUtils.CreatePart("TabletBody", PrimitiveType.Cube, tabGo.transform,
                Vector3.zero, Vector3.zero, new Vector3(0.18f, 0.25f, 0.014f), tabletBody);
            TrainingVisualUtils.CreatePart("TabletScreen", PrimitiveType.Cube, tabGo.transform,
                new Vector3(0f, 0f, 0.008f), Vector3.zero, new Vector3(0.16f, 0.22f, 0.002f), tabletScreen);

            // Boyun + kafa (büyükçe küre baş, küçük burun, saç kapağı, ince gözlük çerçevesi)
            TrainingVisualUtils.CreatePart("Collar", PrimitiveType.Cylinder, _visual,
                new Vector3(0f, 1.43f, 0f), Vector3.zero, new Vector3(0.15f, 0.03f, 0.15f), shirt);
            TrainingVisualUtils.CreatePart("Neck", PrimitiveType.Cylinder, _visual,
                new Vector3(0f, 1.47f, 0f), Vector3.zero, new Vector3(0.11f, 0.04f, 0.11f), skin);

            GameObject headGo = new GameObject("HeadPivot");
            headGo.transform.SetParent(_visual, false);
            headGo.transform.localPosition = new Vector3(0f, 1.49f, 0f);
            _head = headGo.transform;

            const float hd = 0.30f;
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _head,
                new Vector3(0f, hd * 0.5f, 0f), Vector3.zero, Vector3.one * hd, skin);
            TrainingVisualUtils.CreatePart("Nose", PrimitiveType.Sphere, _head,
                new Vector3(0f, hd * 0.46f, hd * 0.5f), Vector3.zero, Vector3.one * (hd * 0.17f), skin);
            TrainingVisualUtils.CreatePart("Hair", PrimitiveType.Sphere, _head,
                new Vector3(0f, hd * 0.70f, -hd * 0.06f), Vector3.zero,
                new Vector3(hd * 1.05f, hd * 0.62f, hd * 1.04f), hair);
            for (int side = -1; side <= 1; side += 2)
            {
                TrainingVisualUtils.CreatePart("Ear_" + side, PrimitiveType.Sphere, _head,
                    new Vector3(side * hd * 0.49f, hd * 0.47f, 0f), Vector3.zero,
                    new Vector3(hd * 0.10f, hd * 0.2f, hd * 0.14f), skin);
                TrainingVisualUtils.CreatePart("GlassRim_" + side, PrimitiveType.Cube, _head,
                    new Vector3(side * hd * 0.17f, hd * 0.56f, hd * 0.47f), new Vector3(0f, side * -8f, 0f),
                    new Vector3(hd * 0.24f, hd * 0.13f, 0.008f), frame);
            }
            TrainingVisualUtils.CreatePart("GlassBridge", PrimitiveType.Cube, _head,
                new Vector3(0f, hd * 0.58f, hd * 0.50f), Vector3.zero, new Vector3(hd * 0.12f, 0.012f, 0.01f), frame);
        }

        private Transform MakeLeg(string objName, float x, Material trousers, Material shoe)
        {
            GameObject pivot = new GameObject(objName);
            pivot.transform.SetParent(_visual, false);
            pivot.transform.localPosition = new Vector3(x, HipY, 0f);
            TrainingVisualUtils.CreatePart("Trouser", PrimitiveType.Capsule, pivot.transform,
                new Vector3(0f, -0.38f, 0f), Vector3.zero, new Vector3(0.15f, 0.39f, 0.16f), trousers);
            TrainingVisualUtils.CreatePart("Shoe", PrimitiveType.Cube, pivot.transform,
                new Vector3(0f, -0.745f, 0.05f), Vector3.zero, new Vector3(0.11f, 0.07f, 0.25f), shoe);
            return pivot.transform;
        }

        private Transform MakeArm(string objName, float x, Material suit, Material skin)
        {
            GameObject pivot = new GameObject(objName);
            pivot.transform.SetParent(_visual, false);
            pivot.transform.localPosition = new Vector3(x, ShoulderY, 0f);
            TrainingVisualUtils.CreatePart("Sleeve", PrimitiveType.Capsule, pivot.transform,
                new Vector3(0f, -0.30f, 0f), Vector3.zero, new Vector3(0.12f, 0.31f, 0.12f), suit);
            TrainingVisualUtils.CreatePart("Cuff", PrimitiveType.Cylinder, pivot.transform,
                new Vector3(0f, -0.575f, 0f), Vector3.zero, new Vector3(0.095f, 0.015f, 0.095f), TrainingVisualUtils.CreateMaterial(new Color(0.80f, 0.85f, 0.90f), 0.1f));
            TrainingVisualUtils.CreatePart("Hand", PrimitiveType.Sphere, pivot.transform,
                new Vector3(0f, -0.63f, 0f), Vector3.zero, Vector3.one * 0.095f, skin);
            return pivot.transform;
        }

        // ------------------------------------------------------------------
        // Komutlar (FinalOfficeManager kullanır)
        // ------------------------------------------------------------------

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

        /// <summary>Hedefe yürür; yöne yumuşakça döner (birden dönmez).</summary>
        public IEnumerator WalkTo(Vector3 target, float speed)
        {
            target.y = transform.position.y;
            _walking = true;
            while (true)
            {
                Vector3 p = transform.position;
                Vector3 to = target - p;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist < 0.03f) break;
                // varışa yakın yavaşla
                float v = speed * Mathf.Clamp(dist / 0.45f, 0.45f, 1f);
                float step = Mathf.Min(dist, v * Time.deltaTime);
                Vector3 dir = to / dist;
                transform.position = p + dir * step;
                Quaternion want = Quaternion.LookRotation(dir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 420f * Time.deltaTime);
                yield return null;
            }
            transform.position = new Vector3(target.x, transform.position.y, target.z);
            _walking = false;
        }

        // ------------------------------------------------------------------
        // Animasyon
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_visual == null) return;
            float dt = Time.deltaTime;

            _walkBlend = Mathf.MoveTowards(_walkBlend, _walking ? 1f : 0f, dt * 4f);
            _talkBlend = Mathf.MoveTowards(_talkBlend, _talking ? 1f : 0f, dt * 3f);
            _phase += dt * (_walking ? 7.2f : 0f);
            _talkTime += dt;

            float s = Mathf.Sin(_phase);

            // Adım sesi: bacak salınımı her yön değiştirdiğinde bir ayak basar
            if (_walking)
            {
                float sign = Mathf.Sign(s);
                if (sign != _lastStepSign && _lastStepSign != 0f && Footstep != null)
                {
                    Footstep(transform.position);
                }
                _lastStepSign = sign;
            }
            else
            {
                _lastStepSign = 0f;
            }

            // Gövde: adımda inip kalkma + çok hafif yalpalama; dururken yavaş nefes
            float bob = Mathf.Abs(s) * 0.03f * _walkBlend;
            float breathe = Mathf.Sin(Time.time * 1.3f) * 0.004f * (1f - _walkBlend);
            _visual.localPosition = new Vector3(0f, bob + breathe, 0f);
            _visual.localRotation = Quaternion.Euler(2f * _walkBlend, 0f, s * 1.4f * _walkBlend);

            // Bacaklar
            float legSwing = s * 22f * _walkBlend;
            if (_leftLeg != null) _leftLeg.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
            if (_rightLeg != null) _rightLeg.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);

            // Kollar: sağ elde kupa (hafif önde), sol elde tablet (göğse yakın). Yürürken zıt sallanır.
            float armSwing = s * 12f * _walkBlend;
            float gesture = (Mathf.Sin(_talkTime * 3.1f) * 9f + Mathf.Sin(_talkTime * 1.3f) * 6f) * _talkBlend;
            if (_rightArm != null)
            {
                _rightArm.localRotation = Quaternion.Euler(-22f + armSwing - 18f * _talkBlend + gesture, 0f, 6f);
            }
            if (_leftArm != null)
            {
                _leftArm.localRotation = Quaternion.Euler(-48f - armSwing * 0.4f, 0f, -16f);
            }

            // Baş: konuşurken ağır ağır sallanır ve yana yatar; susunca hafif önde durur
            if (_head != null)
            {
                float nod = (Mathf.Sin(_talkTime * 4.6f) * 3.5f + Mathf.Sin(_talkTime * 1.7f) * 2f) * _talkBlend;
                float tilt = Mathf.Sin(_talkTime * 1.1f) * 5f * _talkBlend;
                float idle = Mathf.Sin(Time.time * 0.6f) * 1.5f;
                _head.localRotation = Quaternion.Euler(4f + nod, tilt * 0.6f, idle + tilt);
            }
        }
    }
}
