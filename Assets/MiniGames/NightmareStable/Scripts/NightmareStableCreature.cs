using System.Collections;
using UnityEngine;

namespace MiniGames.NightmareStable
{
    /// <summary>
    /// Karabasan yaratığının hareket ve prosedürel animasyonu (oyun mantığı manager'dadır).
    /// - Kök (Spider_Root) dünya uzayında taşınır: anlık yerleştirme, yay çizen sıçrama, zeminde sürünme, deliğe çekilme.
    /// - Bacaklar (Spider_Leg_XX, pivot kalçada) faz kaydırmalı sinüs rotasyonlarıyla canlandırılır:
    ///   Rest = yavaş nefes, Grip = at sırtını kavrar gibi içe kapanma, Scurry = hızlı tırmalama, Leap = havada toplanma.
    /// - Baş (Spider_Head) her zaman yavaşça bakış hedefine (oyuncu kamerası) döner.
    /// FBX eksen dönüşümlerinden bağımsız olsun diye tüm yönler başlangıçta dünya uzayından ölçülür
    /// (ileri = Spider_Forward - Spider_Root, yukarı = dünya yukarısı).
    /// </summary>
    public class NightmareStableCreature : MonoBehaviour
    {
        public enum LegMode
        {
            Rest,
            Grip,
            Scurry,
            Leap
        }

        [Header("Baş")]
        public float headTurnSpeed = 1.6f;
        public float maxHeadTurnDegrees = 135f;

        private Transform _head;
        private Transform[] _legs;
        private Quaternion[] _legRest;
        private Vector3[] _liftAxis;   // bacağın parent uzayında
        private Vector3[] _upAxis;     // bacağın parent uzayında
        private float[] _phase;
        private float[] _curLift;
        private float[] _curSwing;

        private Vector3 _rootFwdLocal;
        private Vector3 _rootUpLocal;
        private Vector3 _headFaceLocal;
        private Vector3 _headUpLocal;
        private Quaternion _rootAlign;
        private Quaternion _headAlign;

        private Renderer[] _renderers;
        private Transform _lookTarget;
        private LegMode _mode = LegMode.Rest;
        private float _time;
        private float _flinch;
        private Vector3 _baseScale = Vector3.one;
        private bool _visible = true;

        private Transform _followHorse;
        private Vector3 _followLocal;

        private Coroutine _moveRoutine;

        public bool IsMoving { get; private set; }
        public bool IsVisible => _visible;
        public LegMode Mode => _mode;
        public AudioSource BreathSource { get; private set; }
        public AudioSource VoiceSource { get; private set; }

        /// <summary>Gövdenin yaklaşık merkezi (isabet testi için).</summary>
        public Vector3 BodyCenter => transform.position + Vector3.up * 0.45f + Forward * 0.1f;

        /// <summary>Gövdenin şu anki dünya ileri yönü (yatay).</summary>
        public Vector3 Forward
        {
            get
            {
                Vector3 f = transform.TransformDirection(_rootFwdLocal);
                f.y = 0f;
                return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward;
            }
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------

        public void Init(Transform head, Transform forwardMarker, Transform[] legs, Transform lookTarget)
        {
            _lookTarget = lookTarget;
            _head = head;
            _baseScale = transform.localScale;

            Vector3 fwd = forwardMarker != null ? forwardMarker.position - transform.position : transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();

            _rootFwdLocal = transform.InverseTransformDirection(fwd).normalized;
            _rootUpLocal = transform.InverseTransformDirection(Vector3.up).normalized;
            _rootAlign = Quaternion.Inverse(Quaternion.LookRotation(_rootFwdLocal, _rootUpLocal));

            if (_head != null)
            {
                _headFaceLocal = _head.InverseTransformDirection(fwd).normalized;
                _headUpLocal = _head.InverseTransformDirection(Vector3.up).normalized;
                _headAlign = Quaternion.Inverse(Quaternion.LookRotation(_headFaceLocal, _headUpLocal));
            }

            Vector3 rightW = Vector3.Cross(Vector3.up, fwd).normalized;

            int n = legs != null ? legs.Length : 0;
            _legs = new Transform[n];
            _legRest = new Quaternion[n];
            _liftAxis = new Vector3[n];
            _upAxis = new Vector3[n];
            _phase = new float[n];
            _curLift = new float[n];
            _curSwing = new float[n];

            for (int i = 0; i < n; i++)
            {
                Transform leg = legs[i];
                _legs[i] = leg;
                if (leg == null) continue;

                _legRest[i] = leg.localRotation;

                Vector3 hip = leg.position;
                Vector3 outward = MeshCenterWorld(leg) - hip;
                outward.y = 0f;
                if (outward.sqrMagnitude < 0.0004f)
                {
                    outward = hip - transform.position;
                    outward.y = 0f;
                }
                if (outward.sqrMagnitude < 0.0004f) outward = i < n / 2 ? -rightW : rightW;
                outward.Normalize();

                // AngleAxis(+açı, Cross(dışa, yukarı)) bacağı dışa yönden yukarıya doğru kaldırır.
                Vector3 liftW = Vector3.Cross(outward, Vector3.up).normalized;
                Transform parent = leg.parent;
                _liftAxis[i] = parent != null ? parent.InverseTransformDirection(liftW).normalized : liftW;
                _upAxis[i] = parent != null ? parent.InverseTransformDirection(Vector3.up).normalized : Vector3.up;

                // Tetrapod yürüyüş: 01-04 sol, 05-08 sağ (önden arkaya); çapraz bacaklar aynı fazda.
                int side = i < 4 ? 0 : 1;
                int order = i % 4;
                _phase[i] = ((side + order) % 2) * Mathf.PI + order * 0.35f;
            }

            _renderers = GetComponentsInChildren<Renderer>(true);
            foreach (Collider c in GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
            }

            BreathSource = gameObject.AddComponent<AudioSource>();
            BreathSource.playOnAwake = false;
            BreathSource.loop = true;
            BreathSource.spatialBlend = 1f;
            BreathSource.rolloffMode = AudioRolloffMode.Linear;
            BreathSource.minDistance = 1.5f;
            BreathSource.maxDistance = 22f;
            BreathSource.volume = 0.85f;

            VoiceSource = gameObject.AddComponent<AudioSource>();
            VoiceSource.playOnAwake = false;
            VoiceSource.spatialBlend = 0.65f;
            VoiceSource.rolloffMode = AudioRolloffMode.Linear;
            VoiceSource.minDistance = 3f;
            VoiceSource.maxDistance = 40f;
            VoiceSource.volume = 1f;
        }

        private static Vector3 MeshCenterWorld(Transform t)
        {
            MeshFilter mf = t.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                return mf.transform.TransformPoint(mf.sharedMesh.bounds.center);
            }
            Renderer r = t.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }

        // ------------------------------------------------------------------
        // Dış API
        // ------------------------------------------------------------------

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null) _renderers[i].enabled = visible;
            }
        }

        public void SetMode(LegMode mode)
        {
            _mode = mode;
        }

        public void SetLookTarget(Transform target)
        {
            _lookTarget = target;
        }

        public void Flinch()
        {
            _flinch = 1f;
        }

        /// <summary>Gövdenin ileri yönünü verilen dünya yönüne çeviren kök rotasyonu.</summary>
        public Quaternion FacingRotation(Vector3 worldDir)
        {
            worldDir.y = 0f;
            if (worldDir.sqrMagnitude < 0.0001f) return transform.rotation;
            return Quaternion.LookRotation(worldDir.normalized, Vector3.up) * _rootAlign;
        }

        public void PlaceAt(Vector3 position, Vector3 faceDir)
        {
            StopMove();
            transform.position = position;
            transform.rotation = FacingRotation(faceDir);
        }

        /// <summary>Kök bu atın yerel noktasını izler (at titrerse/yığılırsa yaratık da onunla hareket eder).</summary>
        public void SetPerchFollow(Transform horse, Vector3 localPoint)
        {
            _followHorse = horse;
            _followLocal = localPoint;
        }

        public void ClearPerchFollow()
        {
            _followHorse = null;
        }

        public Coroutine LeapTo(Vector3 target, Vector3 faceDir, float duration, float arcHeight, LegMode endMode)
        {
            StopMove();
            _moveRoutine = StartCoroutine(LeapRoutine(target, faceDir, duration, arcHeight, endMode));
            return _moveRoutine;
        }

        public Coroutine CrawlTo(Vector3 target, float speed, LegMode endMode)
        {
            StopMove();
            _moveRoutine = StartCoroutine(CrawlRoutine(target, speed, endMode));
            return _moveRoutine;
        }

        public Coroutine TurnTo(Vector3 faceDir, float duration)
        {
            StopMove();
            _moveRoutine = StartCoroutine(TurnRoutine(faceDir, duration));
            return _moveRoutine;
        }

        /// <summary>Hedefe doğru çekilip küçülerek kaybolur (kara deliğe kaçış).</summary>
        public Coroutine ShrinkInto(Vector3 target, float duration)
        {
            StopMove();
            _moveRoutine = StartCoroutine(ShrinkRoutine(target, duration));
            return _moveRoutine;
        }

        private void StopMove()
        {
            if (_moveRoutine != null)
            {
                StopCoroutine(_moveRoutine);
                _moveRoutine = null;
            }
            IsMoving = false;
        }

        // ------------------------------------------------------------------
        // Hareket rutinleri
        // ------------------------------------------------------------------

        private IEnumerator LeapRoutine(Vector3 target, Vector3 faceDir, float duration, float arcHeight, LegMode endMode)
        {
            IsMoving = true;
            ClearPerchFollow();

            // Kısa çömelme (sıçrama öncesi gerilme).
            _mode = LegMode.Grip;
            Vector3 start = transform.position;
            float crouch = 0.16f;
            for (float t = 0f; t < crouch; t += Time.deltaTime)
            {
                transform.position = start - Vector3.up * (0.08f * Mathf.Sin(Mathf.PI * 0.5f * t / crouch));
                yield return null;
            }
            start = transform.position;

            _mode = LegMode.Leap;
            Quaternion r0 = transform.rotation;
            Quaternion r1 = FacingRotation(faceDir);
            float dur = Mathf.Max(0.1f, duration);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = t / dur;
                float e = u * u * (3f - 2f * u);
                Vector3 p = Vector3.Lerp(start, target, e) + Vector3.up * (arcHeight * Mathf.Sin(Mathf.PI * u));
                transform.position = p;
                transform.rotation = Quaternion.Slerp(r0, r1, Mathf.Clamp01(u * 1.8f));
                yield return null;
            }

            transform.position = target;
            transform.rotation = r1;
            _mode = endMode;
            _flinch = 0.6f; // iniş sarsıntısı
            IsMoving = false;
            _moveRoutine = null;
        }

        private IEnumerator CrawlRoutine(Vector3 target, float speed, LegMode endMode)
        {
            IsMoving = true;
            ClearPerchFollow();
            _mode = LegMode.Scurry;

            Vector3 start = transform.position;
            Vector3 dir = target - start;
            Quaternion r1 = FacingRotation(dir);
            float dist = dir.magnitude;
            float dur = Mathf.Max(0.1f, dist / Mathf.Max(0.1f, speed));
            Quaternion r0 = transform.rotation;

            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = t / dur;
                transform.position = Vector3.Lerp(start, target, u) + Vector3.up * (0.03f * Mathf.Abs(Mathf.Sin(_time * 15f)));
                transform.rotation = Quaternion.Slerp(r0, r1, Mathf.Clamp01(t / 0.35f));
                yield return null;
            }

            transform.position = target;
            transform.rotation = r1;
            _mode = endMode;
            IsMoving = false;
            _moveRoutine = null;
        }

        private IEnumerator TurnRoutine(Vector3 faceDir, float duration)
        {
            IsMoving = true;
            LegMode prev = _mode;
            _mode = LegMode.Scurry;
            Quaternion r0 = transform.rotation;
            Quaternion r1 = FacingRotation(faceDir);
            float dur = Mathf.Max(0.05f, duration);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                transform.rotation = Quaternion.Slerp(r0, r1, t / dur);
                yield return null;
            }
            transform.rotation = r1;
            _mode = prev;
            IsMoving = false;
            _moveRoutine = null;
        }

        private IEnumerator ShrinkRoutine(Vector3 target, float duration)
        {
            IsMoving = true;
            ClearPerchFollow();
            _mode = LegMode.Scurry;
            Vector3 start = transform.position;
            Vector3 s0 = transform.localScale;
            float dur = Mathf.Max(0.1f, duration);
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float u = t / dur;
                float e = u * u;
                transform.position = Vector3.Lerp(start, target, e);
                transform.localScale = Vector3.Lerp(s0, s0 * 0.15f, e);
                yield return null;
            }
            transform.position = target;
            SetVisible(false);
            transform.localScale = _baseScale;
            IsMoving = false;
            _moveRoutine = null;
        }

        // ------------------------------------------------------------------
        // Animasyon
        // ------------------------------------------------------------------

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            _time += dt;

            if (_followHorse != null && !IsMoving)
            {
                transform.position = _followHorse.TransformPoint(_followLocal);
            }

            AnimateLegs(dt);
            AnimateHead(dt);
            _flinch = Mathf.MoveTowards(_flinch, 0f, dt * 2.2f);
        }

        private void AnimateLegs(float dt)
        {
            if (_legs == null) return;
            float k = 1f - Mathf.Exp(-14f * dt);

            for (int i = 0; i < _legs.Length; i++)
            {
                Transform leg = _legs[i];
                if (leg == null) continue;
                float ph = _phase[i];
                float lift;
                float swing;

                switch (_mode)
                {
                    case LegMode.Grip:
                    {
                        // At sırtını kavrar: bacaklar içe/aşağı kapanır, ara ara yavaşça sıkar.
                        float squeeze = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(_time * 0.9f)), 8f);
                        lift = -13f - 5f * squeeze + 2.2f * Mathf.Sin(_time * 1.5f + ph * 0.5f);
                        swing = 1.2f * Mathf.Sin(_time * 0.8f + ph);
                        break;
                    }
                    case LegMode.Scurry:
                    {
                        float s = _time * 15f + ph;
                        lift = 3f + 15f * Mathf.Max(0f, Mathf.Sin(s));
                        swing = 15f * Mathf.Cos(s);
                        break;
                    }
                    case LegMode.Leap:
                        lift = 24f + 4f * Mathf.Sin(_time * 22f + ph);
                        swing = 6f * Mathf.Sin(_time * 9f + ph);
                        break;
                    default:
                        // Yavaş "nefes".
                        lift = 3f * Mathf.Sin(_time * 1.25f + ph * 0.5f);
                        swing = 1.5f * Mathf.Sin(_time * 0.7f + ph);
                        break;
                }

                if (_flinch > 0f)
                {
                    lift += _flinch * 16f * Mathf.Sin(_time * 38f + ph * 1.7f);
                    swing += _flinch * 8f * Mathf.Cos(_time * 31f + ph);
                }

                _curLift[i] = Mathf.Lerp(_curLift[i], lift, k);
                _curSwing[i] = Mathf.Lerp(_curSwing[i], swing, k);

                leg.localRotation = Quaternion.AngleAxis(_curLift[i], _liftAxis[i])
                                  * Quaternion.AngleAxis(_curSwing[i], _upAxis[i])
                                  * _legRest[i];
            }
        }

        private void AnimateHead(float dt)
        {
            if (_head == null || _lookTarget == null) return;

            Vector3 to = _lookTarget.position - _head.position;
            if (to.sqrMagnitude < 0.01f) return;
            to.Normalize();

            // Gövdeye göre en fazla maxHeadTurnDegrees döner (baykuş gibi geriye bakabilir).
            Vector3 bodyFwd = transform.TransformDirection(_rootFwdLocal).normalized;
            Vector3 dir = Vector3.RotateTowards(bodyFwd, to, maxHeadTurnDegrees * Mathf.Deg2Rad, 0f);
            if (Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.97f) return;

            // Hafif, yavaş baş eğikliği.
            float roll = 11f * Mathf.Sin(_time * 0.37f) + _flinch * 14f * Mathf.Sin(_time * 25f);
            Quaternion desired = Quaternion.AngleAxis(roll, dir) * Quaternion.LookRotation(dir, Vector3.up) * _headAlign;

            float speed = headTurnSpeed * (1f + _flinch * 3f);
            _head.rotation = Quaternion.Slerp(_head.rotation, desired, 1f - Mathf.Exp(-speed * dt));
        }
    }
}
