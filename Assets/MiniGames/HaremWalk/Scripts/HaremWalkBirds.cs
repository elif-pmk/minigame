using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.HaremWalk
{
    /// <summary>
    /// Şadırvanın kenarında gagalanan kumrular. Oyuncu yaklaşınca Scatter() ile kanat çırpıp havalanır,
    /// avlu duvarının üstünden uçup gider.
    /// </summary>
    public class HaremWalkBirds : MonoBehaviour
    {
        private class Bird
        {
            public Transform Root;
            public Transform Head;
            public Transform WingL;
            public Transform WingR;
            public float Seed;
            public Vector3 Velocity;
            public float FlyTime;
        }

        private readonly List<Bird> _birds = new List<Bird>();
        private bool _scattered;
        private float _scatterTime;
        private AudioSource _audio;
        private float _chirpTimer = 1.5f;

        public bool Scattered => _scattered;

        /// <summary>center: şadırvan merkezi (zemin), rimRadius: kenar yarıçapı, rimHeight: kenar üst yüksekliği.</summary>
        public static HaremWalkBirds Create(Vector3 center, float rimRadius, float rimHeight, int count, Transform parent)
        {
            GameObject root = new GameObject("HW_Birds");
            root.transform.SetParent(parent, false);
            root.transform.position = center;
            HaremWalkBirds flock = root.AddComponent<HaremWalkBirds>();
            flock.Build(rimRadius, rimHeight, count);
            return flock;
        }

        private void Build(float rimRadius, float rimHeight, int count)
        {
            Material body = TrainingVisualUtils.CreateMaterial(new Color(0.66f, 0.60f, 0.54f), 0.2f);
            Material head = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.52f, 0.52f), 0.2f);
            Material wing = TrainingVisualUtils.CreateMaterial(new Color(0.52f, 0.45f, 0.40f), 0.15f);
            Material beak = TrainingVisualUtils.CreateMaterial(new Color(0.30f, 0.22f, 0.20f), 0.3f);

            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * 300f + Random.Range(-12f, 12f) + 20f;
                bool onGround = i >= count - 2;
                float r = onGround ? rimRadius + 0.9f + Random.Range(0f, 0.5f) : rimRadius;
                Vector3 local = Quaternion.Euler(0f, ang, 0f) * Vector3.forward * r;
                local.y = onGround ? 0.04f : rimHeight;

                GameObject b = new GameObject("Bird_" + i);
                b.transform.SetParent(transform, false);
                b.transform.localPosition = local;
                b.transform.localRotation = Quaternion.Euler(0f, ang + 90f + Random.Range(-40f, 40f), 0f);

                TrainingVisualUtils.CreatePart("Body", PrimitiveType.Sphere, b.transform,
                    new Vector3(0f, 0.07f, 0f), new Vector3(-10f, 0f, 0f), new Vector3(0.11f, 0.1f, 0.19f), body);
                TrainingVisualUtils.CreatePart("Tail", PrimitiveType.Cube, b.transform,
                    new Vector3(0f, 0.08f, -0.12f), new Vector3(-15f, 0f, 0f), new Vector3(0.06f, 0.012f, 0.1f), wing);

                GameObject hp = new GameObject("HeadPivot");
                hp.transform.SetParent(b.transform, false);
                hp.transform.localPosition = new Vector3(0f, 0.11f, 0.07f);
                TrainingVisualUtils.CreatePart("Head", PrimitiveType.Sphere, hp.transform,
                    new Vector3(0f, 0.025f, 0.02f), Vector3.zero, Vector3.one * 0.065f, head);
                TrainingVisualUtils.CreatePart("Beak", PrimitiveType.Cube, hp.transform,
                    new Vector3(0f, 0.02f, 0.06f), Vector3.zero, new Vector3(0.012f, 0.012f, 0.03f), beak);

                Transform wl = MakeWing(b.transform, -1f, wing);
                Transform wr = MakeWing(b.transform, 1f, wing);

                _birds.Add(new Bird
                {
                    Root = b.transform, Head = hp.transform, WingL = wl, WingR = wr, Seed = Random.Range(0f, 20f)
                });
            }

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 1f;
            _audio.rolloffMode = AudioRolloffMode.Linear;
            _audio.minDistance = 2f;
            _audio.maxDistance = 22f;
            _audio.volume = 0.7f;
        }

        private static Transform MakeWing(Transform bird, float side, Material mat)
        {
            GameObject pivot = new GameObject(side < 0f ? "Wing_L" : "Wing_R");
            pivot.transform.SetParent(bird, false);
            pivot.transform.localPosition = new Vector3(0.045f * side, 0.1f, 0f);
            TrainingVisualUtils.CreatePart("Feathers", PrimitiveType.Cube, pivot.transform,
                new Vector3(0.07f * side, 0f, -0.01f), Vector3.zero, new Vector3(0.14f, 0.01f, 0.11f), mat);
            pivot.transform.localRotation = Quaternion.Euler(0f, 0f, -75f * side);
            return pivot.transform;
        }

        /// <summary>Kuşlar "from" noktasından uzağa, yukarı doğru havalanır.</summary>
        public void Scatter(Vector3 from)
        {
            if (_scattered) return;
            _scattered = true;
            _scatterTime = 0f;
            for (int i = 0; i < _birds.Count; i++)
            {
                Bird b = _birds[i];
                Vector3 away = b.Root.position - from;
                away.y = 0f;
                away = away.sqrMagnitude > 0.01f ? away.normalized : Random.insideUnitSphere;
                away = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * away;
                b.Velocity = away * Random.Range(2.2f, 3.4f) + Vector3.up * Random.Range(3.2f, 4.4f);
                b.FlyTime = -Random.Range(0f, 0.25f);
            }
            if (_audio != null)
            {
                _audio.PlayOneShot(HaremWalkAudio.Flutter, 1f);
                _audio.PlayOneShot(HaremWalkAudio.Chirp, 0.6f);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float time = Time.time;

            if (!_scattered)
            {
                _chirpTimer -= dt;
                if (_chirpTimer <= 0f && _audio != null)
                {
                    _chirpTimer = Random.Range(3.5f, 7f);
                    _audio.pitch = Random.Range(0.92f, 1.1f);
                    _audio.PlayOneShot(HaremWalkAudio.Chirp, 0.5f);
                }
                for (int i = 0; i < _birds.Count; i++)
                {
                    Bird b = _birds[i];
                    // Gagalama: ara ara başı aşağı iner
                    float peck = Mathf.Max(0f, Mathf.Sin(time * 2.3f + b.Seed * 3f));
                    peck = Mathf.Pow(peck, 6f);
                    b.Head.localRotation = Quaternion.Euler(peck * 55f, Mathf.Sin(time * 0.7f + b.Seed) * 25f, 0f);
                }
                return;
            }

            _scatterTime += dt;
            for (int i = 0; i < _birds.Count; i++)
            {
                Bird b = _birds[i];
                if (b.Root == null || !b.Root.gameObject.activeSelf) continue;
                b.FlyTime += dt;
                if (b.FlyTime < 0f) continue;

                b.Root.position += b.Velocity * dt;
                b.Velocity += Vector3.up * (0.8f * dt);   // süzülerek yükselir
                Vector3 flat = new Vector3(b.Velocity.x, 0f, b.Velocity.z);
                if (flat.sqrMagnitude > 0.01f)
                {
                    Quaternion look = Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Euler(-25f, 0f, 0f);
                    b.Root.rotation = Quaternion.RotateTowards(b.Root.rotation, look, 540f * dt);
                }
                float flap = Mathf.Sin((b.FlyTime + b.Seed) * 38f) * 60f;
                b.WingL.localRotation = Quaternion.Euler(0f, 0f, flap);
                b.WingR.localRotation = Quaternion.Euler(0f, 0f, -flap);
                b.Head.localRotation = Quaternion.identity;
                if (b.FlyTime > 3.2f) b.Root.gameObject.SetActive(false);
            }
        }
    }
}
