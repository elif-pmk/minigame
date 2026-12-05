using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.HaremWalk
{
    /// <summary>Avludaki çamaşır ipi: iki direk, ip, rüzgârda hafifçe sallanan çarşaflar ve yerde bir sepet.</summary>
    public static class HaremWalkProps
    {
        /// <param name="a">Birinci direğin zemin noktası.</param>
        /// <param name="b">İkinci direğin zemin noktası.</param>
        public static Transform BuildLaundryLine(Vector3 a, Vector3 b, Material wood, Material rope, Transform parent)
        {
            Transform root = new GameObject("HW_LaundryLine").transform;
            root.SetParent(parent, false);
            root.position = Vector3.zero;     // aşağıdaki konumlar dünya koordinatı
            root.rotation = Quaternion.identity;
            const float poleH = 2.05f;

            Vector3 along = b - a;
            along.y = 0f;
            float len = along.magnitude;
            Vector3 dir = len > 0.01f ? along / len : Vector3.right;
            Quaternion rot = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up);

            foreach (Vector3 p in new[] { a, b })
            {
                TrainingVisualUtils.CreatePart("Pole", PrimitiveType.Cylinder, root,
                    p + Vector3.up * (poleH * 0.5f), Vector3.zero, new Vector3(0.07f, poleH * 0.5f, 0.07f), wood);
                TrainingVisualUtils.CreatePart("PoleFoot", PrimitiveType.Cylinder, root,
                    p + Vector3.up * 0.05f, Vector3.zero, new Vector3(0.22f, 0.05f, 0.22f), wood);
            }

            Vector3 mid = (a + b) * 0.5f + Vector3.up * (poleH - 0.08f);
            GameObject ropeGo = TrainingVisualUtils.CreatePart("Rope", PrimitiveType.Cube, root,
                mid, Vector3.zero, new Vector3(0.015f, 0.015f, len), rope);
            ropeGo.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            Color[] cols =
            {
                new Color(0.93f, 0.90f, 0.82f), new Color(0.55f, 0.66f, 0.80f), new Color(0.93f, 0.90f, 0.82f),
                new Color(0.80f, 0.48f, 0.46f)
            };
            float[] widths = { 0.9f, 0.75f, 0.95f, 0.6f };
            float[] drops = { 1.05f, 0.85f, 1.15f, 0.7f };
            float x = 0.35f;
            for (int i = 0; i < cols.Length && x + widths[i] < len - 0.2f; i++)
            {
                Material m = TrainingVisualUtils.CreateMaterial(cols[i], 0.04f);
                GameObject pivot = new GameObject("Sheet_" + i);
                pivot.transform.SetParent(root, false);
                pivot.transform.position = a + dir * (x + widths[i] * 0.5f) + Vector3.up * (poleH - 0.09f);
                pivot.transform.rotation = rot;
                TrainingVisualUtils.CreatePart("Cloth", PrimitiveType.Cube, pivot.transform,
                    new Vector3(0f, -drops[i] * 0.5f, 0f), Vector3.zero, new Vector3(widths[i], drops[i], 0.02f), m);
                HaremWalkSway sway = pivot.AddComponent<HaremWalkSway>();
                sway.amplitude = 5f + i;
                sway.speed = 1.1f + i * 0.17f;
                x += widths[i] + 0.18f;
            }

            // Sepet ve içinde katlı çamaşır
            Vector3 basketPos = a + dir * (len * 0.62f) - Vector3.Cross(dir, Vector3.up) * 0.75f;
            TrainingVisualUtils.CreatePart("Basket", PrimitiveType.Cylinder, root,
                basketPos + Vector3.up * 0.2f, Vector3.zero, new Vector3(0.62f, 0.2f, 0.62f), wood);
            TrainingVisualUtils.CreatePart("BasketCloth", PrimitiveType.Cube, root,
                basketPos + Vector3.up * 0.43f, new Vector3(0f, 25f, 0f), new Vector3(0.45f, 0.08f, 0.35f),
                TrainingVisualUtils.CreateMaterial(new Color(0.93f, 0.90f, 0.82f), 0.04f));
            return root;
        }
    }

    /// <summary>Asılı kumaşın üst kenarından hafifçe sallanması.</summary>
    public class HaremWalkSway : MonoBehaviour
    {
        public float amplitude = 6f;
        public float speed = 1.2f;
        private Quaternion _base;
        private float _seed;

        private void Start()
        {
            _base = transform.localRotation;
            _seed = Random.Range(0f, 10f);
        }

        private void Update()
        {
            float a = Mathf.Sin(Time.time * speed + _seed) * amplitude + Mathf.Sin(Time.time * speed * 2.7f + _seed) * amplitude * 0.3f;
            transform.localRotation = _base * Quaternion.Euler(a, 0f, 0f);
        }
    }
}
