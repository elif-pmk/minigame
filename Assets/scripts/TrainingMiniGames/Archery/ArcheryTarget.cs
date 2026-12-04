using System.Collections.Generic;
using TrainingMiniGames.Core;
using UnityEngine;

namespace TrainingMiniGames.Archery
{
    public class ArcheryTarget : MonoBehaviour
    {
        [Header("Hedef Halka Yarıçapları (Metre)")]
        public float bullseyeRadius = 0.22f;   // 10 Puan (Altın — kasıtlı ıskalama ile erişilemez)
        public float redRadius = 0.44f;        // 8 Puan
        public float blueRadius = 0.66f;       // 6 Puan
        public float blackRadius = 0.88f;      // 4 Puan
        public float outerRadius = 1.10f;      // 2 Puan

        [Header("Opsiyonel Hareket")]
        public bool enableGentleSway = false;
        public float swayAmplitude = 0.55f;
        public float swaySpeed = 1.15f;

        private Transform _boardPivot;
        private Vector3 _basePosition;
        private float _recoilAngle;
        private float _recoilVelocity;
        private readonly List<GameObject> _stuckArrows = new List<GameObject>();

        public Vector3 TargetFaceCenter => _boardPivot != null
            ? _boardPivot.TransformPoint(new Vector3(0f, 0f, -0.14f))
            : transform.position + new Vector3(0f, 1.85f, -0.14f);

        public Transform BoardTransform => _boardPivot != null ? _boardPivot : transform;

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

            Material woodDark = TrainingVisualUtils.CreateMaterial(new Color(0.32f, 0.20f, 0.11f), 0.18f);
            Material strawMat = TrainingVisualUtils.CreateMaterial(new Color(0.76f, 0.64f, 0.36f), 0.12f);
            Material whiteMat = TrainingVisualUtils.CreateMaterial(new Color(0.95f, 0.94f, 0.90f), 0.20f);
            Material blackMat = TrainingVisualUtils.CreateMaterial(new Color(0.12f, 0.13f, 0.16f), 0.22f);
            Material blueMat = TrainingVisualUtils.CreateMaterial(new Color(0.14f, 0.44f, 0.82f), 0.25f);
            Material redMat = TrainingVisualUtils.CreateMaterial(new Color(0.84f, 0.18f, 0.18f), 0.28f);
            Material goldMat = TrainingVisualUtils.CreateMaterial(
                new Color(0.98f, 0.78f, 0.12f),
                0.55f,
                0.25f,
                new Color(0.28f, 0.20f, 0.02f));

            // Ahşap Sehpa Ayakları
            TrainingVisualUtils.CreatePart("Leg_Left", PrimitiveType.Cube, transform,
                new Vector3(-0.62f, 1.05f, 0.05f), new Vector3(0f, 0f, -14f), new Vector3(0.11f, 2.3f, 0.11f), woodDark);
            TrainingVisualUtils.CreatePart("Leg_Right", PrimitiveType.Cube, transform,
                new Vector3(0.62f, 1.05f, 0.05f), new Vector3(0f, 0f, 14f), new Vector3(0.11f, 2.3f, 0.11f), woodDark);
            TrainingVisualUtils.CreatePart("Leg_Back", PrimitiveType.Cube, transform,
                new Vector3(0f, 1.02f, 0.65f), new Vector3(-24f, 0f, 0f), new Vector3(0.11f, 2.35f, 0.11f), woodDark);
            TrainingVisualUtils.CreatePart("Crossbar", PrimitiveType.Cube, transform,
                new Vector3(0f, 0.72f, 0.06f), Vector3.zero, new Vector3(1.55f, 0.12f, 0.12f), woodDark);

            // Hedef Tahtası Pivotu
            GameObject pivotGo = new GameObject("TargetBoardPivot");
            pivotGo.transform.SetParent(transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            _boardPivot = pivotGo.transform;

            // Saman Gövde
            TrainingVisualUtils.CreatePart("StrawBacking", PrimitiveType.Cylinder, _boardPivot,
                new Vector3(0f, 0f, 0.02f), new Vector3(90f, 0f, 0f),
                new Vector3(outerRadius * 2.12f, 0.12f, outerRadius * 2.12f), strawMat);

            // 5 Eş Merkezli Puan Halkası (Z ekseninde önden arkaya kademeli)
            CreateRing("Ring_White_2pts", outerRadius, -0.105f, whiteMat);
            CreateRing("Ring_Black_4pts", blackRadius, -0.112f, blackMat);
            CreateRing("Ring_Blue_6pts", blueRadius, -0.119f, blueMat);
            CreateRing("Ring_Red_8pts", redRadius, -0.126f, redMat);
            CreateRing("Ring_Gold_10pts", bullseyeRadius, -0.134f, goldMat);
        }

        private void CreateRing(string ringName, float radius, float zOffset, Material mat)
        {
            TrainingVisualUtils.CreatePart(
                ringName,
                PrimitiveType.Cylinder,
                _boardPivot,
                new Vector3(0f, 0f, zOffset),
                new Vector3(90f, 0f, 0f),
                new Vector3(radius * 2f, 0.008f, radius * 2f),
                mat);
        }

        private void Update()
        {
            if (enableGentleSway)
            {
                float xOffset = Mathf.Sin(Time.time * swaySpeed) * swayAmplitude;
                transform.position = _basePosition + new Vector3(xOffset, 0f, 0f);
            }

            if (_boardPivot != null && (Mathf.Abs(_recoilAngle) > 0.01f || Mathf.Abs(_recoilVelocity) > 0.01f))
            {
                float springForce = -_recoilAngle * 95f;
                float dampingForce = -_recoilVelocity * 11f;
                _recoilVelocity += (springForce + dampingForce) * Time.deltaTime;
                _recoilAngle += _recoilVelocity * Time.deltaTime;
                _boardPivot.localRotation = Quaternion.Euler(_recoilAngle, 0f, 0f);
            }
        }

        public void TriggerImpactRecoil(float strength = 1f)
        {
            _recoilVelocity += 55f * strength;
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

        public static string GetScoreLabel(int score)
        {
            switch (score)
            {
                case 10: return "TAM İSABET (10 Puan)";
                case 8: return "Kırmızı Halka (8 Puan)";
                case 6: return "Mavi Halka (6 Puan)";
                case 4: return "Siyah Halka (4 Puan)";
                case 2: return "Beyaz Halka (2 Puan)";
                default: return "ISKA (0 Puan)";
            }
        }
    }
}
