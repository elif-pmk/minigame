using System;
using System.Collections;
using System.Collections.Generic;
using MiniGames.Karakterler;
using MiniGames.Stable;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.MainMenu
{
    public enum MenuPetKind
    {
        Horse,
        Foal
    }

    /// <summary>
    /// Ana menüdeki sevilebilen at / tay. Yandan çizilmiş keçe rig'i (FeltCharacters.AttachSideways) taşıyan kök nesnede
    /// durur ve sevilince sevinçle tepki verir:
    ///   Zıplama (tay daha yükseğe, iki kez), dil çıkarıp sallama ("pırrr"), şahlanma (at), baş sallayıp kişneme,
    ///   çok sevilince tayın kendi etrafında döne döne hoplaması.
    /// Her sevmede başın üstünden keçe kalpler uçar. Üst üste sevdikçe coşkusu artar. Biri sevilince yanındaki de
    /// küçük bir tepki verir (tay "ben de!" diye hoplar, anne at başını taya eğer). Ara ara kendiliğinden kıpırdar.
    /// Hareketler kökün konum/dönüş/ölçeğine ve gövde kemiğinin eğimine uygulanır; rig'in kendi animatörü
    /// (FeltQuadrupedAnimator) bekleme / sevinme bacak hareketlerini oynamaya devam eder.
    /// </summary>
    public class MenuPetAnimal : MonoBehaviour
    {
        public string Label { get; private set; }
        public MenuPetKind Kind { get; private set; }
        public FeltCharacterView View { get; private set; }
        public int PetCount { get; private set; }

        /// <summary>Yanındaki hayvan: biri sevilince diğeri de küçük bir tepki verir.</summary>
        public MenuPetAnimal Buddy { get; set; }

        /// <summary>Fare üstünde mi (biraz parlar ve başını kaldırır).</summary>
        public bool Hovered { get; set; }

        /// <summary>Kalp sayısı ve ses için 0..1 arası coşku.</summary>
        public float Excitement => _excite;

        // Gövde sprite'ında ağız ve baş noktaları (sprite kutusuna göre 0..1; baş solda). Keçe at/tay çizimleri aynı kalıpta.
        private const float MuzzleU = 0.035f;
        private const float MuzzleV = 0.62f;
        private const float HeadU = 0.17f;
        private const float HeadV = 0.9f;

        private Vector3 _basePos;
        private Vector3 _headDir;
        private Vector3 _rearAxis;
        private float _length;
        private float _brightness = 1f;
        private float _appliedBrightness = -1f;
        private Transform _bodyT;
        private Quaternion _bodyRest;
        private SpriteRenderer _bodySr;
        private SpriteRenderer[] _sprites;
        private Material _spriteMat;
        private Transform _tongue;
        private SpriteRenderer _tongueSr;
        private float _tongueLen;
        private AudioSource _audio;

        // Hareket kanalları (eylemler yazar, LateUpdate uygular)
        private float _hop;          // m, yukarı
        private float _rear;         // derece, şahlanma (burun yukarı)
        private float _pitch;        // derece, gövde kemiği (+ = burun aşağı)
        private float _squashY = 1f; // ezilip uzama
        private float _tongueOut;    // 0..1
        private float _tongueWiggle; // 0..1
        private float _hoverLean;

        private float _excite;
        private bool _busy;
        private int _queued;
        private Reaction _last = Reaction.None;
        private float _idleTimer;
        private float _idleBlocked;

        private struct Heart
        {
            public Transform T;
            public SpriteRenderer Sr;
            public Vector3 Start;
            public float Age;
            public float Life;
            public float Delay;
            public float Size;
            public float Drift;
            public float Phase;
        }

        private readonly List<Heart> _hearts = new List<Heart>();

        private enum Reaction
        {
            None,
            Hop,
            Tongue,
            Rear,
            Shake,
            Spin,
            Nuzzle,
            LittleHop,
            Blep
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        /// <summary>
        /// Yeni bir kök nesne oluşturup keçe at/tayı yanı izleyiciye dönük takar.
        /// </summary>
        /// <param name="viewerDir">Hayvanın yanının bakacağı yön (kameraya doğru), dünya.</param>
        /// <param name="headAlong">Başın göstereceği yön (ör. ekranın solu), dünya.</param>
        /// <param name="diagonal">Başın kameraya doğru dönme açısı (derece).</param>
        public static MenuPetAnimal Create(Transform parent, string name, MenuPetKind kind, string label, FeltCharacterId id,
            float headTop, Vector3 position, Vector3 viewerDir, Vector3 headAlong, float diagonal, float brightness)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.identity);
            FeltCharacterView view = FeltCharacters.AttachSideways(go.transform, id, headTop, viewerDir, headAlong, diagonal);
            if (view == null)
            {
                Destroy(go);
                return null;
            }
            view.autoWalk = false;
            MenuPetAnimal a = go.AddComponent<MenuPetAnimal>();
            a.Init(kind, label, view, brightness);
            return a;
        }

        private void Init(MenuPetKind kind, string label, FeltCharacterView view, float brightness)
        {
            Kind = kind;
            Label = label;
            View = view;
            _brightness = brightness;
            _basePos = transform.position;
            _sprites = view.GetComponentsInChildren<SpriteRenderer>(true);

            FeltCharacterRig rig = view.GetComponent<FeltCharacterRig>();
            _bodyT = rig != null ? rig.body : null;
            if (_bodyT != null) _bodySr = _bodyT.GetComponent<SpriteRenderer>();
            if (_bodySr == null) _bodySr = LargestSprite(_sprites);
            if (_bodyT == null && _bodySr != null) _bodyT = _bodySr.transform;
            if (_bodyT != null) _bodyRest = _bodyT.localRotation;
            _spriteMat = _bodySr != null ? _bodySr.sharedMaterial : null;

            RecomputeDirections();
            _length = _bodySr != null && _bodySr.sprite != null
                ? _bodySr.sprite.bounds.size.x * Mathf.Abs(_bodySr.transform.lossyScale.x)
                : (kind == MenuPetKind.Horse ? 2.3f : 1.5f);

            BuildTongue();

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0.35f;
            _audio.dopplerLevel = 0f;

            _idleTimer = Random.Range(3f, 7f);
            ApplyBrightness(1f);
        }

        private static SpriteRenderer LargestSprite(SpriteRenderer[] srs)
        {
            SpriteRenderer best = null;
            float bestArea = -1f;
            foreach (SpriteRenderer sr in srs)
            {
                if (sr == null || sr.sprite == null) continue;
                Vector3 s = sr.sprite.bounds.size;
                if (s.x * s.y > bestArea)
                {
                    bestArea = s.x * s.y;
                    best = sr;
                }
            }
            return best;
        }

        /// <summary>Başın baktığı yatay yön ve şahlanma ekseni (rig aynalanınca yeniden hesaplanır).</summary>
        private void RecomputeDirections()
        {
            Vector3 h = View != null ? View.transform.TransformVector(Vector3.left) : Vector3.left;
            h.y = 0f;
            _headDir = h.sqrMagnitude > 1e-6f ? h.normalized : Vector3.left;
            _rearAxis = Vector3.Cross(_headDir, Vector3.up).normalized;
            // Pozitif açı burnu yukarı kaldırsın.
            if ((Quaternion.AngleAxis(10f, _rearAxis) * _headDir).y < 0f) _rearAxis = -_rearAxis;
        }

        private void BuildTongue()
        {
            if (_bodySr == null || _bodySr.sprite == null) return;
            Bounds b = _bodySr.sprite.bounds;
            GameObject go = new GameObject("Dil");
            _tongue = go.transform;
            _tongue.SetParent(_bodySr.transform, false);
            _tongue.localPosition = new Vector3(b.min.x + b.size.x * MuzzleU, b.min.y + b.size.y * MuzzleV, 0f);
            _tongueSr = go.AddComponent<SpriteRenderer>();
            _tongueSr.sprite = MenuPetFx.Tongue;
            if (_spriteMat != null) _tongueSr.sharedMaterial = _spriteMat;
            _tongueSr.sortingLayerID = _bodySr.sortingLayerID;
            // Gövdenin hemen arkasında: kökü başın içinde kalır, yalnızca ağızdan dışarı uzanan kısmı görünür.
            _tongueSr.sortingOrder = _bodySr.sortingOrder - 1;
            _tongueLen = b.size.x * (Kind == MenuPetKind.Foal ? 0.11f : 0.095f);
            go.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Dış arayüz
        // ------------------------------------------------------------------

        /// <summary>Başın üstü (kalplerin çıktığı, ad etiketinin durduğu nokta), dünya.</summary>
        public Vector3 HeadPoint
        {
            get
            {
                if (_bodySr == null || _bodySr.sprite == null) return transform.position + Vector3.up * 2f;
                Bounds b = _bodySr.sprite.bounds;
                return _bodySr.transform.TransformPoint(new Vector3(b.min.x + b.size.x * HeadU, b.min.y + b.size.y * HeadV, 0f));
            }
        }

        /// <summary>Işın, rig'in sprite'larından birinin kutusuna çarpıyor mu (en yakın mesafe).</summary>
        public bool Raycast(Ray ray, out float distance)
        {
            distance = float.MaxValue;
            bool hit = false;
            if (_sprites == null) return false;
            foreach (SpriteRenderer sr in _sprites)
            {
                if (sr == null || sr.sprite == null || !sr.enabled) continue;
                Transform t = sr.transform;
                Plane plane = new Plane(t.forward, t.position);
                float d;
                if (!plane.Raycast(ray, out d)) continue;
                Vector3 local = t.InverseTransformPoint(ray.GetPoint(d));
                Bounds b = sr.sprite.bounds;
                // Sprite kutusunun köşeleri boş: kenarlardan biraz içeride say.
                float padX = b.size.x * 0.06f;
                float padY = b.size.y * 0.04f;
                if (local.x < b.min.x + padX || local.x > b.max.x - padX) continue;
                if (local.y < b.min.y + padY || local.y > b.max.y - padY) continue;
                if (d < distance)
                {
                    distance = d;
                    hit = true;
                }
            }
            return hit;
        }

        /// <summary>Sev: kalpler, ses ve bir sevinç tepkisi. Tepki sürerken gelen bir sevme sıraya alınır.</summary>
        public void Pet()
        {
            PetCount++;
            _excite = Mathf.Min(1f, _excite + 0.28f);
            SpawnHearts(1 + Mathf.RoundToInt(_excite * 3f));
            if (Buddy != null) Buddy.Sympathize();

            if (_busy)
            {
                _queued = Mathf.Min(_queued + 1, 1);
                return;
            }
            StartCoroutine(Run(Choose()));
        }

        /// <summary>Yanındaki sevilince: kısa bir gecikmeyle küçük bir tepki (meşgulse atla).</summary>
        public void Sympathize()
        {
            if (_busy || _idleBlocked > 0f) return;
            _idleBlocked = 2.5f;
            StartCoroutine(SympathyAfter(Random.Range(0.3f, 0.55f)));
        }

        private IEnumerator SympathyAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (_busy) yield break;
            yield return Run(Kind == MenuPetKind.Foal ? Reaction.LittleHop : Reaction.Nuzzle);
        }

        // ------------------------------------------------------------------
        // Tepki seçimi
        // ------------------------------------------------------------------

        private Reaction Choose()
        {
            // İlk sevme hemen akılda kalsın: tay zıplar, at dilini çıkarır.
            if (PetCount == 1) return Kind == MenuPetKind.Foal ? Reaction.Hop : Reaction.Tongue;

            Reaction[] options;
            float[] weights;
            if (Kind == MenuPetKind.Foal)
            {
                options = new[] { Reaction.Hop, Reaction.Tongue, Reaction.Shake, Reaction.Spin };
                weights = new[] { 3f, 2.6f, 1.4f, _excite > 0.65f ? 3.5f : 0.4f };
            }
            else
            {
                options = new[] { Reaction.Hop, Reaction.Tongue, Reaction.Shake, Reaction.Rear };
                weights = new[] { 1.6f, 2.6f, 1.8f, _excite > 0.45f ? 3.2f : 1f };
            }

            float total = 0f;
            for (int i = 0; i < options.Length; i++)
            {
                if (options[i] == _last) weights[i] = 0f;
                total += weights[i];
            }
            float r = Random.value * total;
            for (int i = 0; i < options.Length; i++)
            {
                r -= weights[i];
                if (r <= 0f && weights[i] > 0f) return options[i];
            }
            return options[0];
        }

        private IEnumerator Run(Reaction r)
        {
            _busy = true;
            if (r != Reaction.LittleHop && r != Reaction.Nuzzle && r != Reaction.Blep) _last = r;
            switch (r)
            {
                case Reaction.Hop: yield return DoHop(); break;
                case Reaction.Tongue: yield return DoTongue(); break;
                case Reaction.Rear: yield return DoRear(); break;
                case Reaction.Shake: yield return DoShake(1f); break;
                case Reaction.Spin: yield return DoSpin(); break;
                case Reaction.Nuzzle: yield return DoNuzzle(); break;
                case Reaction.LittleHop: yield return HopOnce(Kind == MenuPetKind.Foal ? 0.16f : 0.1f, 0.38f, false, 0.6f); break;
                case Reaction.Blep: yield return DoBlep(); break;
            }
            ResetChannels();
            _busy = false;
            _idleTimer = Random.Range(5f, 10f);
            if (_queued > 0)
            {
                _queued--;
                StartCoroutine(Run(Choose()));
            }
        }

        private void ResetChannels()
        {
            _hop = 0f;
            _rear = 0f;
            _pitch = 0f;
            _squashY = 1f;
            _tongueOut = 0f;
            _tongueWiggle = 0f;
        }

        // ------------------------------------------------------------------
        // Tepkiler
        // ------------------------------------------------------------------

        private IEnumerator DoHop()
        {
            bool foal = Kind == MenuPetKind.Foal;
            Happy(foal ? 1.6f : 1.1f);
            PlayClip(StableAudio.Nicker, foal ? 0.6f : 0.55f, foal ? Random.Range(1.35f, 1.5f) : Random.Range(0.95f, 1.05f));
            float boost = 1f + _excite * 0.35f;
            yield return HopOnce((foal ? 0.42f : 0.26f) * boost, foal ? 0.52f : 0.58f, false, 1f);
            if (foal) yield return HopOnce(0.3f * boost, 0.44f, false, 0.8f);
        }

        /// <summary>Tek zıplama: çömelme, havada uzama (burun önce yukarı sonra aşağı), konma ve ezilme.</summary>
        private IEnumerator HopOnce(float height, float airTime, bool flipAtTop, float volume)
        {
            yield return Tween(0.11f, k =>
            {
                _squashY = Mathf.Lerp(1f, 0.88f, Smooth(k));
                _pitch = Mathf.Lerp(0f, 3f, k);
            });
            PlayClip(MenuPetFx.Boing, 0.22f * volume, Kind == MenuPetKind.Foal ? Random.Range(1.15f, 1.3f) : Random.Range(0.85f, 0.95f));
            bool flipped = false;
            yield return Tween(airTime, k =>
            {
                _hop = 4f * k * (1f - k) * height;
                _squashY = 1f + 0.07f * Mathf.Sin(k * Mathf.PI);
                _pitch = Mathf.Lerp(-7f, 6f, k);
                if (flipAtTop && !flipped && k >= 0.5f)
                {
                    flipped = true;
                    Flip();
                }
            });
            _hop = 0f;
            PlayClip(MenuPetFx.Thump, 0.5f * volume, Kind == MenuPetKind.Foal ? 1.25f : 0.9f);
            yield return Tween(0.17f, k =>
            {
                _squashY = Mathf.Lerp(0.86f, 1f, Smooth(k));
                _pitch = Mathf.Lerp(5f, 0f, k);
            });
        }

        /// <summary>Dil çıkarma: "blep" ile dil fırlar, başını yana yatırıp dilini sallar ("pırrr"), sonra geri çeker.</summary>
        private IEnumerator DoTongue()
        {
            PlayClip(MenuPetFx.Blep, 0.75f, Kind == MenuPetKind.Foal ? 1.25f : 1f);
            yield return Tween(0.16f, k =>
            {
                _tongueOut = BackOut(k);
                _pitch = Mathf.Lerp(0f, -3f, k);
            });
            PlayClip(MenuPetFx.Raspberry, 0.6f, Kind == MenuPetKind.Foal ? Random.Range(1.2f, 1.35f) : Random.Range(0.9f, 1.0f));
            yield return Tween(1.0f, k =>
            {
                _tongueOut = 1f;
                _tongueWiggle = Mathf.Sin(Mathf.Min(1f, k * 6f) * Mathf.PI * 0.5f) * (1f - Mathf.Max(0f, k - 0.8f) * 5f);
                _pitch = -3f + Mathf.Sin(k * Mathf.PI * 6f) * 2.2f;
            });
            yield return Tween(0.18f, k =>
            {
                _tongueOut = 1f - Smooth(k);
                _tongueWiggle = 0f;
                _pitch = Mathf.Lerp(-3f, 0f, k);
            });
            PlayClip(MenuPetFx.Blep, 0.35f, 1.5f);
        }

        /// <summary>Kendiliğinden kısa "blep": dil bir an görünüp kaybolur.</summary>
        private IEnumerator DoBlep()
        {
            PlayClip(MenuPetFx.Blep, 0.4f, Kind == MenuPetKind.Foal ? 1.35f : 1.1f);
            yield return Tween(0.12f, k => _tongueOut = BackOut(k) * 0.7f);
            yield return new WaitForSeconds(0.45f);
            yield return Tween(0.12f, k => _tongueOut = 0.7f * (1f - k));
        }

        /// <summary>Şahlanma (at): arka ayaklar üstünde kalkar, ön ayaklarını sallar, sonra iner.</summary>
        private IEnumerator DoRear()
        {
            Happy(1.5f);
            PlayClip(StableAudio.Nicker, 0.85f, Random.Range(1.05f, 1.15f));
            float top = 15f + _excite * 5f;
            yield return Tween(0.42f, k =>
            {
                _rear = top * EaseOut(k);
                _pitch = -4f * k;
            });
            yield return Tween(0.75f, k =>
            {
                _rear = top + Mathf.Sin(k * Mathf.PI * 3f) * 2f;
                _pitch = -4f + Mathf.Sin(k * Mathf.PI * 4f) * 2.5f;
            });
            yield return Tween(0.32f, k =>
            {
                _rear = top * (1f - k * k);
                _pitch = Mathf.Lerp(-4f, 3f, k);
            });
            _rear = 0f;
            PlayClip(MenuPetFx.Thump, 0.7f, 0.8f);
            yield return Tween(0.18f, k =>
            {
                _squashY = Mathf.Lerp(0.9f, 1f, Smooth(k));
                _pitch = Mathf.Lerp(3f, 0f, k);
            });
            PlayClip(StableAudio.Snort, 0.45f, Random.Range(0.9f, 1.0f));
        }

        /// <summary>Başını sallayıp burnundan solur; strength 1 = sevinç, küçük = kendiliğinden kıpırtı.</summary>
        private IEnumerator DoShake(float strength)
        {
            if (strength > 0.6f) Happy(1f);
            PlayClip(StableAudio.Snort, 0.55f * strength + 0.1f, Kind == MenuPetKind.Foal ? Random.Range(1.25f, 1.4f) : Random.Range(0.85f, 1.0f));
            float dur = 0.7f + 0.3f * strength;
            yield return Tween(dur, k =>
            {
                _pitch = Mathf.Sin(k * Mathf.PI * 5f) * 7f * strength * (1f - k);
                _squashY = 1f + Mathf.Sin(k * Mathf.PI * 5f) * 0.015f * strength;
            });
            if (strength > 0.6f && Random.value < 0.6f)
            {
                PlayClip(StableAudio.Nicker, 0.4f, Kind == MenuPetKind.Foal ? 1.45f : 1f);
            }
        }

        /// <summary>Çok sevilen tay: havada dönüp (yön değiştirip) üst üste hoplar.</summary>
        private IEnumerator DoSpin()
        {
            Happy(2.2f);
            PlayClip(StableAudio.Nicker, 0.7f, Random.Range(1.45f, 1.6f));
            SpawnHearts(3);
            yield return HopOnce(0.36f, 0.46f, true, 0.9f);
            yield return HopOnce(0.36f, 0.46f, true, 0.9f);
            yield return HopOnce(0.48f, 0.55f, false, 1f);
        }

        /// <summary>Anne at başını yavrusuna doğru eğip yumuşakça kişner.</summary>
        private IEnumerator DoNuzzle()
        {
            PlayClip(StableAudio.Nicker, 0.35f, Random.Range(0.85f, 0.92f));
            yield return Tween(0.45f, k => _pitch = 9f * Smooth(k));
            yield return Tween(0.7f, k => _pitch = 9f + Mathf.Sin(k * Mathf.PI * 3f) * 1.5f);
            yield return Tween(0.45f, k => _pitch = 9f * (1f - Smooth(k)));
        }

        private void Happy(float seconds)
        {
            if (View != null) View.PlayAnimal(FeltAnimalMode.Happy, seconds);
        }

        /// <summary>Rig'i yatayda aynala: hayvan öbür yöne döner.</summary>
        private void Flip()
        {
            if (View == null) return;
            Vector3 s = View.transform.localScale;
            s.x = -s.x;
            View.transform.localScale = s;
            RecomputeDirections();
        }

        // ------------------------------------------------------------------
        // Kalpler
        // ------------------------------------------------------------------

        private void SpawnHearts(int count)
        {
            Vector3 head = HeadPoint;
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject("Kalp");
                go.transform.SetParent(transform.parent, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = MenuPetFx.Heart;
                if (_spriteMat != null) sr.sharedMaterial = _spriteMat;
                sr.sortingOrder = 40;
                sr.color = new Color(1f, 1f, 1f, 0f);
                Heart h = new Heart
                {
                    T = go.transform,
                    Sr = sr,
                    Start = head + _headDir * Random.Range(-0.15f, 0.25f) + Vector3.up * Random.Range(0f, 0.12f),
                    Age = 0f,
                    Life = Random.Range(1.2f, 1.6f),
                    Delay = i * 0.12f,
                    Size = Random.Range(0.17f, 0.26f) * (Kind == MenuPetKind.Foal ? 0.85f : 1f),
                    Drift = Random.Range(-0.35f, 0.35f),
                    Phase = Random.Range(0f, 6.28f)
                };
                go.transform.position = h.Start;
                go.transform.localScale = Vector3.zero;
                _hearts.Add(h);
            }
        }

        private void UpdateHearts(float dt)
        {
            Camera cam = Camera.main;
            for (int i = _hearts.Count - 1; i >= 0; i--)
            {
                Heart h = _hearts[i];
                if (h.T == null)
                {
                    _hearts.RemoveAt(i);
                    continue;
                }
                if (h.Delay > 0f)
                {
                    h.Delay -= dt;
                    _hearts[i] = h;
                    continue;
                }
                h.Age += dt;
                float k = h.Age / h.Life;
                if (k >= 1f)
                {
                    Destroy(h.T.gameObject);
                    _hearts.RemoveAt(i);
                    continue;
                }
                Vector3 side = cam != null ? cam.transform.right : Vector3.right;
                h.T.position = h.Start + Vector3.up * (k * 0.9f)
                                       + side * (Mathf.Sin(h.Phase + k * 7f) * 0.07f + h.Drift * k);
                float pop = k < 0.18f ? BackOut(k / 0.18f) : 1f;
                h.T.localScale = Vector3.one * (h.Size * pop * (1f + Mathf.Sin(h.Age * 9f) * 0.05f));
                if (cam != null) h.T.rotation = Quaternion.LookRotation(h.T.position - cam.transform.position, Vector3.up);
                float a = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
                h.Sr.color = new Color(_brightness * 1.05f, _brightness * 1.05f, _brightness * 1.05f, a);
                _hearts[i] = h;
            }
        }

        // ------------------------------------------------------------------
        // Kare güncellemesi
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            _excite = Mathf.MoveTowards(_excite, 0f, dt * 0.12f);
            _idleBlocked = Mathf.Max(0f, _idleBlocked - dt);
            _hoverLean = Mathf.MoveTowards(_hoverLean, Hovered ? 1f : 0f, dt * 4f);

            if (!_busy && _idleBlocked <= 0f)
            {
                _idleTimer -= dt;
                if (_idleTimer <= 0f)
                {
                    _idleTimer = Random.Range(6f, 12f);
                    StartCoroutine(Run(ChooseIdle()));
                }
            }
        }

        private Reaction ChooseIdle()
        {
            float r = Random.value;
            if (Kind == MenuPetKind.Foal)
            {
                if (r < 0.35f) return Reaction.LittleHop;
                if (r < 0.55f) return Reaction.Blep;
                return Reaction.Shake;
            }
            if (r < 0.15f) return Reaction.Blep;
            if (r < 0.35f && Buddy != null) return Reaction.Nuzzle;
            return Reaction.Shake;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;

            // Şahlanma: arka toynakların hizası çevresinde döner; zıplama yukarı taşır.
            Vector3 pivot = _basePos - _headDir * (_length * 0.36f);
            Quaternion rot = Quaternion.AngleAxis(_rear, _rearAxis);
            transform.SetPositionAndRotation(pivot + rot * (_basePos - pivot) + Vector3.up * _hop, rot);
            float sx = 1f / Mathf.Sqrt(Mathf.Max(0.5f, _squashY));
            transform.localScale = new Vector3(sx, _squashY, sx);

            // Gövde eğimi rig animatörünün o karedeki pozunun üstüne eklenir (animatör her kare dinlenme pozundan yazar).
            if (_bodyT != null)
            {
                Quaternion animated = View != null && View.Quadruped != null && View.Quadruped.isActiveAndEnabled
                    ? _bodyT.localRotation
                    : _bodyRest;
                _bodyT.localRotation = animated * Quaternion.Euler(0f, 0f, _pitch - _hoverLean * 2f);
            }

            UpdateTongue();
            UpdateHearts(dt);
            ApplyBrightness(1f + 0.12f * _hoverLean);
        }

        private void UpdateTongue()
        {
            if (_tongue == null) return;
            bool show = _tongueOut > 0.01f;
            if (_tongue.gameObject.activeSelf != show) _tongue.gameObject.SetActive(show);
            if (!show) return;
            float t = Time.time;
            float wob = Mathf.Sin(t * 23f) * _tongueWiggle;
            _tongue.localScale = new Vector3(_tongueLen * _tongueOut * (1f + 0.08f * Mathf.Sin(t * 17f) * _tongueWiggle),
                _tongueLen * (0.55f + 0.35f * _tongueOut), 1f);
            // + açı ucu aşağı indirir (baş -X'te): sarkık, sallanan dil.
            _tongue.localRotation = Quaternion.Euler(0f, 0f, 24f + wob * 16f);
            _tongueSr.color = new Color(_brightness, _brightness, _brightness, 1f);
        }

        private void ApplyBrightness(float hoverBoost)
        {
            float b = _brightness * hoverBoost;
            if (Mathf.Abs(b - _appliedBrightness) < 0.002f) return;
            _appliedBrightness = b;
            if (View != null) View.SetBrightness(b);
        }

        private void PlayClip(AudioClip clip, float volume, float pitch)
        {
            if (_audio == null || clip == null) return;
            _audio.pitch = pitch;
            _audio.PlayOneShot(clip, volume);
        }

        // ------------------------------------------------------------------
        // Yardımcılar
        // ------------------------------------------------------------------

        private static IEnumerator Tween(float duration, Action<float> step)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                step(Mathf.Clamp01(t / duration));
                yield return null;
            }
            step(1f);
        }

        private static float Smooth(float k) { return k * k * (3f - 2f * k); }

        private static float EaseOut(float k) { return 1f - (1f - k) * (1f - k); }

        private static float BackOut(float k)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float x = k - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _hearts.Count; i++)
            {
                if (_hearts[i].T != null) Destroy(_hearts[i].T.gameObject);
            }
            _hearts.Clear();
        }
    }
}
