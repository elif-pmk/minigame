using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Sancak: direk + dalgalanan bez + alem. Bölüğün morali sayıyla değil sancakla görünür: moral düştükçe direk
    /// sallanır ve eğilir, bölük bozulunca sancak yere düşer. Sancaktar işaret verirken bez rengini değiştirip sallar.
    /// </summary>
    public class BattlefieldBanner : MonoBehaviour
    {
        public float Morale = 1f;
        public bool Fallen;
        public bool Alive = true;
        public bool Lying;           // savaş sonrası yerde yatan sancak

        private Transform _pivot;
        private Transform _clothPivot;
        private Renderer _cloth;
        private Renderer _tail;
        private Material _baseMat;
        private float _seed;
        private float _tilt;
        private float _fall;
        private float _waveTimer;
        private float _dipTimer;
        private float _height;

        public static BattlefieldBanner Create(string name, Transform parent, Color cloth, Color accent, float height)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            BattlefieldBanner b = go.AddComponent<BattlefieldBanner>();
            b._seed = Random.Range(0f, 20f);
            b._height = height;
            b._pivot = new GameObject("Pivot").transform;
            b._pivot.SetParent(go.transform, false);

            Material wood = BattlefieldMaterials.Get(new Color(0.30f, 0.21f, 0.12f));
            Material gold = BattlefieldMaterials.Get(new Color(0.85f, 0.68f, 0.28f), 0.6f, 0.7f);
            TrainingVisualUtils.CreatePart("Pole", PrimitiveType.Cylinder, b._pivot, new Vector3(0f, height * 0.5f, 0f),
                Vector3.zero, new Vector3(0.07f, height * 0.5f, 0.07f), wood);
            TrainingVisualUtils.CreatePart("Alem", PrimitiveType.Sphere, b._pivot, new Vector3(0f, height + 0.08f, 0f),
                Vector3.zero, new Vector3(0.18f, 0.24f, 0.18f), gold);

            b._clothPivot = new GameObject("ClothPivot").transform;
            b._clothPivot.SetParent(b._pivot, false);
            b._clothPivot.localPosition = new Vector3(0f, height - 0.25f, 0f);
            b._baseMat = BattlefieldMaterials.Get(cloth, 0.1f);
            GameObject c = TrainingVisualUtils.CreatePart("Cloth", PrimitiveType.Cube, b._clothPivot, new Vector3(0f, -0.55f, -0.78f),
                Vector3.zero, new Vector3(0.03f, 1.1f, 1.5f), b._baseMat);
            b._cloth = c.GetComponent<Renderer>();
            GameObject t = TrainingVisualUtils.CreatePart("Tail", PrimitiveType.Cube, b._clothPivot, new Vector3(0f, -0.35f, -1.85f),
                new Vector3(8f, 0f, 0f), new Vector3(0.03f, 0.45f, 0.75f), b._baseMat);
            b._tail = t.GetComponent<Renderer>();
            TrainingVisualUtils.CreatePart("Band", PrimitiveType.Cube, b._clothPivot, new Vector3(0f, -0.08f, -0.78f),
                Vector3.zero, new Vector3(0.035f, 0.12f, 1.5f), BattlefieldMaterials.Get(accent, 0.3f));

            // keçe: bezin iki yüzünde kenar dikişi (uzaktan da seçilsin diye kalın iplik; bezle birlikte dalgalanır)
            Karakterler.FeltWorld.StitchBuilder st = new Karakterler.FeltWorld.StitchBuilder(0.06f, 0.045f, 0.013f);
            Vector3 cc = new Vector3(0f, -0.55f, -0.78f);
            st.Rect(cc + Vector3.right * 0.0152f, Vector3.forward, Vector3.up, Vector3.right, 1.5f, 1.1f, 0.08f);
            st.Rect(cc + Vector3.left * 0.0152f, Vector3.forward, Vector3.up, Vector3.left, 1.5f, 1.1f, 0.08f);
            st.Build("Stitch_Banner", b._clothPivot, Color.Lerp(accent, new Color(0.92f, 0.86f, 0.70f), 0.5f));
            return b;
        }

        /// <summary>Bezi geçici olarak verilen renge çevirip sallar (sancaktarın işareti). null → asıl renk.</summary>
        public void Signal(Color? color, float seconds)
        {
            Material m = color.HasValue ? BattlefieldMaterials.Get(color.Value, 0.1f) : _baseMat;
            if (_cloth != null) _cloth.sharedMaterial = m;
            if (_tail != null) _tail.sharedMaterial = m;
            _waveTimer = seconds;
        }

        public void ResetColor()
        {
            if (_cloth != null) _cloth.sharedMaterial = _baseMat;
            if (_tail != null) _tail.sharedMaterial = _baseMat;
        }

        /// <summary>Emri aldım: sancak bir kez öne eğilip kalkar.</summary>
        public void Dip()
        {
            _dipTimer = 1.2f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time + _seed;
            float waver = Mathf.Clamp01(1f - Morale);

            if (_clothPivot != null)
            {
                float wave = Mathf.Sin(t * 2.1f) * 14f + Mathf.Sin(t * 5.3f) * 5f;
                _clothPivot.localRotation = Quaternion.Euler(0f, wave, Mathf.Sin(t * 3.1f) * 3f);
            }

            float targetTilt = Mathf.Pow(waver, 1.4f) * 26f * (0.6f + 0.4f * Mathf.Sin(t * (0.8f + waver * 2.4f)));
            float sideways = Mathf.Sin(t * (0.6f + waver * 3f)) * (2f + waver * 9f);
            if (_waveTimer > 0f)
            {
                _waveTimer -= dt;
                targetTilt = Mathf.Sin(t * 7f) * 30f;
                sideways = Mathf.Cos(t * 7f) * 10f;
                if (_waveTimer <= 0f) ResetColor();
            }
            if (_dipTimer > 0f)
            {
                _dipTimer -= dt;
                targetTilt += Mathf.Sin((1.2f - _dipTimer) / 1.2f * Mathf.PI) * 35f;
            }
            bool down = Fallen || !Alive || Lying;
            _fall = Mathf.MoveTowards(_fall, down ? 1f : 0f, dt * (Lying ? 100f : 0.8f));
            _tilt = Mathf.Lerp(_tilt, targetTilt, 1f - Mathf.Exp(-dt * 4f));
            float fallEase = _fall * _fall * (3f - 2f * _fall);
            if (_pivot != null)
            {
                _pivot.localRotation = Quaternion.Euler(Mathf.Lerp(_tilt, 86f, fallEase), 0f, sideways * (1f - fallEase));
                _pivot.localPosition = new Vector3(0f, 0.05f * fallEase, 0f);
            }
        }
    }
}
