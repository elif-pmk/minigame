using Game.Core;
using UnityEngine;

namespace MiniGames.SageTea
{
    /// <summary>
    /// Low-poly buhar: küçük, soluk, ışıksız (Unlit) küreler yükselir, şişer, sağa sola salınır ve küçülerek kaybolur.
    /// Parçacık sistemi kullanılmaz (çalışma zamanı malzemesi URP'de pembe görünebilir). Intensity 0 iken yeni bulut çıkmaz.
    /// </summary>
    public class SageTeaSteam : MonoBehaviour
    {
        private const int PoolSize = 12;

        public float Intensity;          // 0..1
        public float PuffsPerSecond = 4f;
        public float RiseSpeed = 0.22f;
        public float MaxSize = 0.06f;
        public float Life = 1.6f;

        private Transform[] _puffs;
        private float[] _age;
        private Vector3[] _drift;
        private float _spawnAcc;
        private int _next;

        public static SageTeaSteam Create(string name, Transform source, Vector3 localOffset, float maxSize)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(source, false);
            go.transform.localPosition = localOffset;
            SageTeaSteam s = go.AddComponent<SageTeaSteam>();
            s.MaxSize = maxSize;
            s.Build();
            return s;
        }

        private void Build()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Material mat;
            Color c = new Color(0.86f, 0.84f, 0.80f, 1f);
            if (unlit != null)
            {
                mat = new Material(unlit);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            }
            else
            {
                mat = TrainingVisualUtils.CreateMaterial(c, 0.1f, 0f, c * 0.6f);
            }

            // Bulutlar dünya uzayında serbest yükselir (ibrik / fincan hareket edince geride kalmaz diye her karede kaynaktan doğar).
            Transform pool = new GameObject(name + "_Pool").transform;
            pool.SetParent(null, false);
            _puffs = new Transform[PoolSize];
            _age = new float[PoolSize];
            _drift = new Vector3[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                GameObject p = TrainingVisualUtils.CreatePart("Puff_" + i, PrimitiveType.Sphere, pool,
                    Vector3.zero, Vector3.zero, Vector3.one * 0.01f, mat);
                Renderer r = p.GetComponent<Renderer>();
                if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                p.SetActive(false);
                _puffs[i] = p.transform;
                _age[i] = -1f;
            }
        }

        private void OnDestroy()
        {
            if (_puffs != null && _puffs.Length > 0 && _puffs[0] != null && _puffs[0].parent != null)
            {
                Destroy(_puffs[0].parent.gameObject);
            }
        }

        private void Update()
        {
            if (_puffs == null) return;
            float dt = Time.deltaTime;

            if (Intensity > 0.01f)
            {
                _spawnAcc += dt * PuffsPerSecond * Intensity;
                while (_spawnAcc >= 1f)
                {
                    _spawnAcc -= 1f;
                    Spawn();
                }
            }

            for (int i = 0; i < _puffs.Length; i++)
            {
                if (_age[i] < 0f) continue;
                _age[i] += dt;
                float u = _age[i] / Life;
                if (u >= 1f)
                {
                    _age[i] = -1f;
                    _puffs[i].gameObject.SetActive(false);
                    continue;
                }
                Transform p = _puffs[i];
                p.position += (Vector3.up * RiseSpeed + _drift[i]) * dt;
                float size = MaxSize * Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.6f)) * (0.6f + 0.4f * Mathf.Max(0.3f, Intensity));
                p.localScale = new Vector3(size, size * 0.8f, size);
            }
        }

        private void Spawn()
        {
            int i = _next;
            _next = (_next + 1) % _puffs.Length;
            _age[i] = 0f;
            Vector2 r = Random.insideUnitCircle * 0.015f;
            _puffs[i].position = transform.position + new Vector3(r.x, 0f, r.y);
            _drift[i] = new Vector3(Random.Range(-0.04f, 0.04f), 0f, Random.Range(-0.04f, 0.04f));
            _puffs[i].localScale = Vector3.one * 0.005f;
            _puffs[i].gameObject.SetActive(true);
        }
    }
}
