using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.Archery
{
    /// <summary>
    /// Talimhane hedefi: ahşap darağacı biçimli sehpaya iple asılı, kalın saman denk; önünde dikişli deri yüz.
    /// Halkalar boyalı deriyle (ham deri, ceviz boyası, kök boya kırmızısı, ortada kara nokta) — modern renkli
    /// halkalar yok. Puan yarıçapları eskisiyle aynı (2/4/6/8/10), yalnızca görünüm değişti.
    /// </summary>
    public class ArcheryTarget : MonoBehaviour
    {
        [Header("Hedef Halka Yarıçapları (Metre)")]
        public float bullseyeRadius = 0.22f;   // 10 Puan (kara nokta — kasıtlı ıskalama ile erişilemez)
        public float redRadius = 0.44f;        // 8 Puan (kök boya kırmızısı)
        public float blueRadius = 0.66f;       // 6 Puan (ceviz boyalı deri)
        public float blackRadius = 0.88f;      // 4 Puan (ham deri)
        public float outerRadius = 1.10f;      // 2 Puan (saman)

        [Header("Opsiyonel Hareket")]
        public bool enableGentleSway = false;
        public float swayAmplitude = 0.55f;
        public float swaySpeed = 1.15f;

        private Transform _boardPivot;
        private Vector3 _basePosition;
        private float _recoilAngle;
        private float _recoilVelocity;
        private float _swingAngle;
        private float _swingVelocity;
        private readonly List<GameObject> _stuckArrows = new List<GameObject>();

        public Vector3 TargetFaceCenter => _boardPivot != null
            ? _boardPivot.TransformPoint(new Vector3(0f, 0f, -0.14f))
            : transform.position + new Vector3(0f, 1.85f, -0.14f);

        public Transform BoardTransform => _boardPivot != null ? _boardPivot : transform;

        /// <summary>Samanın rengi (isabette saçılan kırıntılar için).</summary>
        public static readonly Color StrawColor = new Color(0.78f, 0.66f, 0.40f);

        public void BuildVisualsIfNeeded()
        {
            if (_boardPivot != null) return;

            Transform existing = transform.Find("TargetBoardPivot");
            if (existing != null)
            {
                _boardPivot = existing;
                _basePosition = transform.position;
                return;
            }

            _basePosition = transform.position;

            Material pole = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.25f, 0.16f), 0.12f);
            Material poleDark = TrainingVisualUtils.CreateMaterial(new Color(0.27f, 0.19f, 0.12f), 0.1f);
            Material rope = TrainingVisualUtils.CreateMaterial(new Color(0.52f, 0.43f, 0.29f), 0.05f);
            Material straw = TrainingVisualUtils.CreateMaterial(StrawColor, 0.06f);
            Material strawDark = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.50f, 0.28f), 0.05f);
            Material leatherRaw = TrainingVisualUtils.CreateMaterial(new Color(0.71f, 0.56f, 0.38f), 0.22f);
            Material leatherWalnut = TrainingVisualUtils.CreateMaterial(new Color(0.40f, 0.26f, 0.15f), 0.24f);
            Material leatherMadder = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.18f, 0.12f), 0.24f);
            Material kara = TrainingVisualUtils.CreateMaterial(new Color(0.10f, 0.08f, 0.07f), 0.2f);
            Material stitch = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.15f, 0.09f), 0.15f);

            float baleR = outerRadius * 1.06f;

            // --- Sehpa: iki dikme, üst kiriş, alt dayanak, arkada payandalar ---
            float postX = baleR + 0.18f;
            for (int s = -1; s <= 1; s += 2)
            {
                Pole("Post" + (s < 0 ? "L" : "R"), transform, new Vector3(s * postX, 0f, 0.28f), new Vector3(s * (postX - 0.05f), 3.25f, 0.28f), 0.055f, pole);
                Pole("Brace" + (s < 0 ? "L" : "R"), transform, new Vector3(s * (postX + 0.05f), 0f, 1.35f), new Vector3(s * (postX - 0.02f), 2.6f, 0.34f), 0.042f, poleDark);
                // Dikmenin dibinde toprak yığını ve saman
                TrainingVisualUtils.CreatePart("PostFoot", PrimitiveType.Sphere, transform,
                    new Vector3(s * postX, 0.02f, 0.28f), Vector3.zero, new Vector3(0.32f, 0.1f, 0.32f), strawDark);
                // Kirişe iple bağ
                TrainingVisualUtils.CreatePart("Lashing", PrimitiveType.Cylinder, transform,
                    new Vector3(s * (postX - 0.05f), 3.15f, 0.28f), Vector3.zero, new Vector3(0.13f, 0.05f, 0.13f), rope);
            }
            Pole("TopBeam", transform, new Vector3(-postX - 0.25f, 3.18f, 0.28f), new Vector3(postX + 0.25f, 3.18f, 0.28f), 0.06f, pole);
            Pole("RestBar", transform, new Vector3(-postX, 0.62f, 0.18f), new Vector3(postX, 0.62f, 0.18f), 0.05f, poleDark);

            // --- Hedef pivotu (sendeleme bunun etrafında) ---
            GameObject pivotGo = new GameObject("TargetBoardPivot");
            pivotGo.transform.SetParent(transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            _boardPivot = pivotGo.transform;

            // Asma ipleri (kirişten dengin üstüne)
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 top = new Vector3(s * 0.42f, 3.18f - 1.85f, 0.28f);
                Vector3 bottom = new Vector3(s * 0.42f, Mathf.Sqrt(baleR * baleR - 0.42f * 0.42f) - 0.05f, 0.16f);
                Pole("HangRope", _boardPivot, bottom, top, 0.012f, rope);
            }

            // Saman denk (kalın silindir; ön yüzü z = -0.10)
            TrainingVisualUtils.CreatePart("StrawBale", PrimitiveType.Cylinder, _boardPivot,
                new Vector3(0f, 0f, 0.15f), new Vector3(90f, 0f, 0f), new Vector3(baleR * 2f, 0.25f, baleR * 2f), straw);
            // Dengi saran iki ip kuşak
            TrainingVisualUtils.CreatePart("Band_Front", PrimitiveType.Cylinder, _boardPivot,
                new Vector3(0f, 0f, -0.02f), new Vector3(90f, 0f, 0f), new Vector3(baleR * 2f + 0.03f, 0.022f, baleR * 2f + 0.03f), rope);
            TrainingVisualUtils.CreatePart("Band_Back", PrimitiveType.Cylinder, _boardPivot,
                new Vector3(0f, 0f, 0.3f), new Vector3(90f, 0f, 0f), new Vector3(baleR * 2f + 0.03f, 0.022f, baleR * 2f + 0.03f), rope);

            // Kenardan taşan saman çöpleri (çiğ kenarı yumuşatır)
            System.Random rng = new System.Random(7);
            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.2f;
                float r = baleR - 0.02f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -0.04f + (float)rng.NextDouble() * 0.36f);
                float ang = a * Mathf.Rad2Deg - 90f + ((float)rng.NextDouble() - 0.5f) * 50f;
                TrainingVisualUtils.CreatePart("Tuft", PrimitiveType.Cube, _boardPivot,
                    p, new Vector3(((float)rng.NextDouble() - 0.5f) * 40f, 0f, ang),
                    new Vector3(0.012f, 0.09f + (float)rng.NextDouble() * 0.08f, 0.012f), i % 3 == 0 ? strawDark : straw);
            }

            // Deri yüz: dikişli kenar + boyalı halkalar (önden arkaya kademeli)
            CreateRing("Leather_Stitch", blackRadius + 0.025f, -0.104f, stitch);
            CreateRing("Ring_Leather_4pts", blackRadius, -0.110f, leatherRaw);
            CreateRing("Ring_Walnut_6pts", blueRadius, -0.116f, leatherWalnut);
            CreateRing("Ring_RawInner", redRadius + 0.012f, -0.121f, leatherRaw);
            CreateRing("Ring_Madder_8pts", redRadius, -0.126f, leatherMadder);
            CreateRing("Ring_Kara_10pts", bullseyeRadius, -0.134f, kara);

            // Deriyi samana tutturan dört ahşap çivi
            for (int i = 0; i < 4; i++)
            {
                float a = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (blackRadius - 0.06f);
                TrainingVisualUtils.CreatePart("Peg", PrimitiveType.Cylinder, _boardPivot,
                    new Vector3(p.x, p.y, -0.13f), new Vector3(90f, 0f, 0f), new Vector3(0.035f, 0.012f, 0.035f), poleDark);
            }

            // Sehpanın dibinde dağınık saman
            for (int i = 0; i < 9; i++)
            {
                float x = ((float)rng.NextDouble() - 0.5f) * 2.6f;
                float z = ((float)rng.NextDouble() - 0.3f) * 1.2f;
                TrainingVisualUtils.CreatePart("GroundStraw", PrimitiveType.Cube, transform,
                    new Vector3(x, 0.012f, z), new Vector3(0f, (float)rng.NextDouble() * 180f, 0f),
                    new Vector3(0.012f, 0.012f, 0.14f + (float)rng.NextDouble() * 0.12f), i % 2 == 0 ? straw : strawDark);
            }
        }

        private static void Pole(string name, Transform parent, Vector3 a, Vector3 b, float radius, Material mat)
        {
            Vector3 d = b - a;
            GameObject go = TrainingVisualUtils.CreatePart(name, PrimitiveType.Cylinder, parent,
                (a + b) * 0.5f, Vector3.zero, new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f), mat);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        }

        private void CreateRing(string ringName, float radius, float zOffset, Material mat)
        {
            TrainingVisualUtils.CreatePart(
                ringName,
                PrimitiveType.Cylinder,
                _boardPivot,
                new Vector3(0f, 0f, zOffset),
                new Vector3(90f, 0f, 0f),
                new Vector3(radius * 2f, 0.004f, radius * 2f),
                mat);
        }

        private void Update()
        {
            if (enableGentleSway)
            {
                float xOffset = Mathf.Sin(Time.time * swaySpeed) * swayAmplitude;
                transform.position = _basePosition + new Vector3(xOffset, 0f, 0f);
            }

            if (_boardPivot == null) return;
            bool active = Mathf.Abs(_recoilAngle) > 0.01f || Mathf.Abs(_recoilVelocity) > 0.01f
                          || Mathf.Abs(_swingAngle) > 0.01f || Mathf.Abs(_swingVelocity) > 0.01f;
            if (!active) return;

            // Geriye itilme (yay gibi) + asılı dengin yavaş, sönümlü salınımı
            float dt = Time.deltaTime;
            _recoilVelocity += (-_recoilAngle * 70f - _recoilVelocity * 9f) * dt;
            _recoilAngle += _recoilVelocity * dt;
            _swingVelocity += (-_swingAngle * 18f - _swingVelocity * 2.4f) * dt;
            _swingAngle += _swingVelocity * dt;
            _boardPivot.localRotation = Quaternion.Euler(_recoilAngle, _swingAngle, 0f);
        }

        public void TriggerImpactRecoil(float strength = 1f)
        {
            _recoilVelocity += 34f * strength;
            _swingVelocity += (Random.value - 0.5f) * 10f * strength;
        }

        public int EvaluateLocalHitScore(Vector2 localHitXY)
        {
            float dist = localHitXY.magnitude;
            if (dist <= bullseyeRadius) return 10;
            if (dist <= redRadius) return 8;
            if (dist <= blueRadius) return 6;
            if (dist <= blackRadius) return 4;
            if (dist <= outerRadius) return 2;
            return 0;
        }

        public Vector3 LocalToTargetFaceWorld(Vector2 localHitXY)
        {
            if (_boardPivot == null)
            {
                return TargetFaceCenter + new Vector3(localHitXY.x, localHitXY.y, 0f);
            }
            return _boardPivot.TransformPoint(new Vector3(localHitXY.x, localHitXY.y, -0.14f));
        }

        public Vector2 WorldToTargetFaceLocal(Vector3 worldPoint)
        {
            if (_boardPivot == null)
            {
                Vector3 delta = worldPoint - TargetFaceCenter;
                return new Vector2(delta.x, delta.y);
            }
            Vector3 local = _boardPivot.InverseTransformPoint(worldPoint);
            return new Vector2(local.x, local.y);
        }

        public void RegisterStuckArrow(GameObject arrowGo, bool attachToBoard)
        {
            if (arrowGo == null) return;
            if (attachToBoard && _boardPivot != null)
            {
                arrowGo.transform.SetParent(_boardPivot, true);
            }
            _stuckArrows.Add(arrowGo);
        }

        public void ClearStuckArrows()
        {
            for (int i = 0; i < _stuckArrows.Count; i++)
            {
                if (_stuckArrows[i] != null)
                {
                    Destroy(_stuckArrows[i]);
                }
            }
            _stuckArrows.Clear();
        }

        /// <summary>Eski puan etiketi (geriye uyumluluk için duruyor; arayüz artık <see cref="GetQuietHitLine"/> kullanır).</summary>
        public static string GetScoreLabel(int score)
        {
            switch (score)
            {
                case 10: return "Tam ortada";
                case 8: return "Ortaya çok yakın";
                case 6: return "İyi oturdu";
                case 4: return "Derinin üstünde";
                case 2: return "Samanın kenarında";
                default: return "Iska";
            }
        }

        /// <summary>Atıştan sonra ekranda bir an görünen kısa, sakin söz (sayı yok).</summary>
        public static string GetQuietHitLine(int score)
        {
            switch (score)
            {
                case 10: return "Tam ortada.";
                case 8: return "Ortaya çok yakın.";
                case 6: return "İyi oturdu.";
                case 4: return "Deriye saplandı.";
                case 2: return "Samanın kenarını buldu.";
                default: return "Iska.";
            }
        }
    }
}
