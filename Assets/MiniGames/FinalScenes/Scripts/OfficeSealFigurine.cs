using System.Collections;
using Game.Core;
using UnityEngine;

namespace MiniGames.FinalScenes
{
    /// <summary>
    /// Çalışma masasının üzerindeki sevimli beyaz fok biblosu.
    /// Yuvarlak ceviz kaide + minyatür yeşil çimen ve toprak taban üzerinde oturan,
    /// parlak seramik görünümlü sevimli beyaz yavru fok figürü (siyah gözler, :3 gülümseme,
    /// yanak allığı, kıvrık kuyruk ve ön yüzgeçler). Etkileşimde mutlu bir şekilde zıplar.
    /// </summary>
    public class OfficeSealFigurine : MonoBehaviour
    {
        private Transform _sealBody;
        private Vector3 _sealBaseLocalPos;
        private Quaternion _sealBaseLocalRot;
        private bool _wiggling;

        public static OfficeSealFigurine Create(Transform parent, Vector3 localPosition, float yawDegrees)
        {
            GameObject root = new GameObject("Desk_SealFigurine");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            root.transform.localEulerAngles = new Vector3(0f, yawDegrees, 0f);

            OfficeSealFigurine fig = root.AddComponent<OfficeSealFigurine>();
            fig.BuildVisual();
            return fig;
        }

        private void BuildVisual()
        {
            // Kaide ve minyatür zemin materyalleri (referanstaki çimen + toprak zeminle uyumlu)
            Material walnutWood = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.15f, 0.09f), 0.55f, 0.05f);
            Material brassRim = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.62f, 0.30f), 0.72f, 0.82f);
            Material earthMat = TrainingVisualUtils.CreateMaterial(new Color(0.56f, 0.33f, 0.16f), 0.12f);
            Material grassMat = TrainingVisualUtils.CreateMaterial(new Color(0.45f, 0.64f, 0.27f), 0.18f);

            // Seramik fok materyalleri
            Material sealWhite = TrainingVisualUtils.CreateMaterial(new Color(0.96f, 0.95f, 0.90f), 0.68f, 0.02f);
            Material sealShadow = TrainingVisualUtils.CreateMaterial(new Color(0.86f, 0.86f, 0.82f), 0.62f, 0.02f);
            Material outlineDark = TrainingVisualUtils.CreateMaterial(new Color(0.11f, 0.10f, 0.10f), 0.85f, 0.05f);
            Material eyeShine = TrainingVisualUtils.CreateMaterial(Color.white, 0.95f, 0f, Color.white * 0.7f);
            Material blushMat = TrainingVisualUtils.CreateMaterial(new Color(0.72f, 0.71f, 0.74f), 0.5f);

            // 1) Yuvarlak ahşap biblo kaidesi + ince pirinç şerit
            TrainingVisualUtils.CreatePart("WoodBase", PrimitiveType.Cylinder, transform,
                new Vector3(0f, 0.009f, 0f), Vector3.zero, new Vector3(0.145f, 0.009f, 0.145f), walnutWood);
            TrainingVisualUtils.CreatePart("BrassRing", PrimitiveType.Cylinder, transform,
                new Vector3(0f, 0.017f, 0f), Vector3.zero, new Vector3(0.136f, 0.002f, 0.136f), brassRim);

            // 2) Referans görseldeki kahverengi toprak + yeşil çimen minyatür taban
            TrainingVisualUtils.CreatePart("DioramaDirt", PrimitiveType.Cylinder, transform,
                new Vector3(0f, 0.024f, 0f), Vector3.zero, new Vector3(0.124f, 0.008f, 0.124f), earthMat);
            TrainingVisualUtils.CreatePart("DioramaGrass", PrimitiveType.Cylinder, transform,
                new Vector3(0f, 0.033f, 0f), Vector3.zero, new Vector3(0.126f, 0.0035f, 0.126f), grassMat);

            // 3) Oturan yavru beyaz fok figürü (+Z öne / yüze bakar, -Z arkaya / kuyruğa uzanır)
            GameObject sealGo = new GameObject("SealBody");
            sealGo.transform.SetParent(transform, false);
            sealGo.transform.localPosition = new Vector3(0f, 0.036f, 0.008f);
            _sealBody = sealGo.transform;
            _sealBaseLocalPos = _sealBody.localPosition;
            _sealBaseLocalRot = _sealBody.localRotation;

            // Alt oturma gövdesi (tombul karın)
            TrainingVisualUtils.CreatePart("Belly", PrimitiveType.Sphere, _sealBody,
                new Vector3(0f, 0.032f, 0.004f), Vector3.zero, new Vector3(0.068f, 0.064f, 0.072f), sealWhite);

            // Dik duran üst gövde / göğüs
            TrainingVisualUtils.CreatePart("Torso", PrimitiveType.Capsule, _sealBody,
                new Vector3(0f, 0.058f, 0.010f), new Vector3(6f, 0f, 0f), new Vector3(0.056f, 0.044f, 0.058f), sealWhite);

            // Yuvarlak sevimli kafa
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, _sealBody,
                new Vector3(0f, 0.094f, 0.015f), Vector3.zero, new Vector3(0.062f, 0.056f, 0.060f), sealWhite);

            // Hafif çıkık yanak / burun bölgesi (tombul surat)
            TrainingVisualUtils.CreatePart("Snout", PrimitiveType.Sphere, _sealBody,
                new Vector3(0f, 0.088f, 0.038f), Vector3.zero, new Vector3(0.036f, 0.024f, 0.024f), sealWhite);

            // Arkaya doğru incelip uzanan kuyruk gövdesi (oturan fok silüeti)
            TrainingVisualUtils.CreatePart("TailMid", PrimitiveType.Sphere, _sealBody,
                new Vector3(0f, 0.022f, -0.028f), new Vector3(-22f, 0f, 0f), new Vector3(0.052f, 0.042f, 0.062f), sealShadow);
            TrainingVisualUtils.CreatePart("TailTip", PrimitiveType.Sphere, _sealBody,
                new Vector3(0f, 0.013f, -0.054f), new Vector3(-8f, 0f, 0f), new Vector3(0.038f, 0.024f, 0.044f), sealShadow);

            // Çatallı arka kuyruk yüzgeçleri
            for (int side = -1; side <= 1; side += 2)
            {
                TrainingVisualUtils.CreatePart("RearFlipper_" + side, PrimitiveType.Sphere, _sealBody,
                    new Vector3(side * 0.014f, 0.011f, -0.072f),
                    new Vector3(0f, side * 24f, 0f),
                    new Vector3(0.018f, 0.012f, 0.030f),
                    sealShadow);
            }

            // İki yanda yere dayalı sevimli ön yüzgeçler
            for (int side = -1; side <= 1; side += 2)
            {
                TrainingVisualUtils.CreatePart("FrontFlipper_" + side, PrimitiveType.Sphere, _sealBody,
                    new Vector3(side * 0.032f, 0.014f, 0.014f),
                    new Vector3(14f, side * 26f, side * -32f),
                    new Vector3(0.022f, 0.014f, 0.038f),
                    sealWhite);
            }

            // Yüz detayları — referans görseldeki sevimli siyah gözler, T/Y burun, :3 gülümseme ve yanak lekeleri
            for (int side = -1; side <= 1; side += 2)
            {
                // Gözler
                TrainingVisualUtils.CreatePart("Eye_" + side, PrimitiveType.Sphere, _sealBody,
                    new Vector3(side * 0.016f, 0.098f, 0.041f), Vector3.zero,
                    new Vector3(0.0085f, 0.0095f, 0.0065f), outlineDark);

                // Göz içi minik beyaz parlama
                TrainingVisualUtils.CreatePart("EyeGlint_" + side, PrimitiveType.Sphere, _sealBody,
                    new Vector3(side * 0.015f + 0.0018f, 0.1005f, 0.0442f), Vector3.zero,
                    new Vector3(0.0026f, 0.0026f, 0.002f), eyeShine);

                // Yanak allık noktası (görseldeki sevimli yumuşak gri-pembe benek)
                TrainingVisualUtils.CreatePart("Cheek_" + side, PrimitiveType.Sphere, _sealBody,
                    new Vector3(side * 0.023f, 0.088f, 0.039f), Vector3.zero,
                    new Vector3(0.008f, 0.006f, 0.003f), blushMat);
            }

            // Siyah burun (T şekli üstü)
            TrainingVisualUtils.CreatePart("NoseTop", PrimitiveType.Sphere, _sealBody,
                new Vector3(0f, 0.091f, 0.0485f), Vector3.zero,
                new Vector3(0.011f, 0.0065f, 0.005f), outlineDark);
            TrainingVisualUtils.CreatePart("NoseStem", PrimitiveType.Cube, _sealBody,
                new Vector3(0f, 0.0865f, 0.0485f), Vector3.zero,
                new Vector3(0.0032f, 0.0075f, 0.0035f), outlineDark);

            // Sevimli ":3" / "w" ağız kıvrımları
            for (int side = -1; side <= 1; side += 2)
            {
                TrainingVisualUtils.CreatePart("MouthCurveA_" + side, PrimitiveType.Cube, _sealBody,
                    new Vector3(side * 0.0045f, 0.0835f, 0.048f),
                    new Vector3(0f, side * -12f, side * 26f),
                    new Vector3(0.0065f, 0.0026f, 0.003f), outlineDark);

                TrainingVisualUtils.CreatePart("MouthCurveB_" + side, PrimitiveType.Cube, _sealBody,
                    new Vector3(side * 0.0095f, 0.0848f, 0.0468f),
                    new Vector3(0f, side * -22f, side * -32f),
                    new Vector3(0.0055f, 0.0026f, 0.003f), outlineDark);
            }

            // İnce etkileşim için görünmez ama tutarlı bir bakış merkezi (collider kapalı: oyuncuyu engellemez)
        }

        public Vector3 GetLookCenter()
        {
            return transform.TransformPoint(new Vector3(0f, 0.085f, 0f));
        }

        public void PlayHappyWiggle()
        {
            if (_wiggling || _sealBody == null) return;
            StartCoroutine(WiggleRoutine());
        }

        private IEnumerator WiggleRoutine()
        {
            _wiggling = true;
            float dur = 0.95f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                float damp = 1f - k;
                float hop = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 2.5f)) * 0.022f * damp;
                float tilt = Mathf.Sin(k * Mathf.PI * 5f) * 11f * damp;
                _sealBody.localPosition = _sealBaseLocalPos + Vector3.up * hop;
                _sealBody.localRotation = _sealBaseLocalRot * Quaternion.Euler(0f, tilt * 0.6f, tilt);
                yield return null;
            }
            _sealBody.localPosition = _sealBaseLocalPos;
            _sealBody.localRotation = _sealBaseLocalRot;
            _wiggling = false;
        }
    }
}
