using System.Collections.Generic;
using Game.Core;
using MiniGames.Karakterler;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.BoarChase
{
    /// <summary>
    /// Büyük ağabey: kovalamaca belli bir süre/ilerleme eşiğini geçince oyuncunun kaçış yönünde,
    /// küçük bir yükseltinin üstünde belirir ve yaban domuzuna ok atar. İlk oklar ıskalar
    /// (domuzun yanına saplanır), sonra biri tutturur: domuz devrilir, ölür; oyuncu kurtarılmıştır.
    /// Kurtarılmak bir borç ve utanç olarak okunur ("istenmeyen miras" teması).
    /// Bileşeni <see cref="BoarChaseManager"/> çalışma zamanında ekler; sahneye dokunmak gerekmez.
    /// </summary>
    public class BoarChaseBrotherArcher : MonoBehaviour
    {
        [Header("Belirme Zamanlaması")]
        [Tooltip("Kovalamaca başladıktan bu kadar saniye sonra ağabey her durumda belirir.")]
        public float appearAfterSeconds = 8f;
        [Tooltip("Oyuncu başlangıçtan sığınağa olan yolun bu oranını kat ettiyse ağabey erken belirir (0-1).")]
        [Range(0f, 1f)] public float appearAtShelterProgress = 0.4f;
        [Tooltip("İlerleme eşiği ne olursa olsun bu süreden önce belirmez (oyuncu önce gerçekten kaçsın).")]
        public float minAppearSeconds = 4f;
        [Tooltip("Domuz kıl payı yakalamak üzereyken isabetli okun hemen gelmesi için gereken en kısa kovalamaca süresi.")]
        public float emergencyRescueMinSeconds = 5f;

        [Header("Atış Ayarları")]
        [Tooltip("İsabetten önce kaç ok ıskalar (1-2 önerilir).")]
        public int missCount = 2;
        public float riseDuration = 0.7f;
        public float drawTime = 1.0f;
        [Tooltip("İki atış (bırakış) arasındaki toplam süre.")]
        public float shotInterval = 1.4f;
        [Tooltip("Acil (yakalanmak üzere) durumunda germe süresi.")]
        public float emergencyDrawTime = 0.35f;
        public float arrowSpeed = 34f;
        public float missOffsetMin = 0.9f;
        public float missOffsetMax = 1.6f;

        [Header("Konum (Oyuncunun Kaçış Yönünde Yükselti)")]
        public float spawnAheadDistance = 24f;
        public float spawnSideOffset = 7f;
        public float moundHeight = 0.9f;
        public float moundRadius = 1.6f;

        [Header("Bitiş Sahnesi (Altyazı Zamanlaması)")]
        public float lowerBowDelay = 0.7f;
        public float subtitleStartDelay = 1.6f;
        public float line1Hold = 1.5f;
        public float line2Hold = 2.0f;
        public float innerVoiceHold = 3.0f;
        public float summaryDelay = 0.4f;

        private enum BrotherState
        {
            Hidden,
            Rising,
            Drawing,
            Recovering,
            AwaitingHit,
            StoodDown,
            Outro,
            Done
        }

        private class FlyingArrow
        {
            public GameObject Go;
            public Vector3 Start;
            public Vector3 End;
            public float Duration;
            public float T;
            public float ArcHeight;
            public bool IsHit;
            public bool Stuck;
        }

        private struct FxBit
        {
            public GameObject Go;
            public Vector3 Velocity;
            public Vector3 BaseScale;
            public float Life;
            public float MaxLife;
            public bool Gravity;
        }

        /// <summary>Altyazıda ağabeyin konuşma etiketi (Okçuluk / Kılıç hikâyesiyle aynı).</summary>
        public const string Speaker = "<color=#F2CF7A><b>Ağabeyin:</b></color> ";

        private BoarChaseManager _manager;
        private ForestChaseTrack _track;
        private WildBoarChaser _boar;
        private Transform _listener;

        // Görseller
        private Transform _figureRoot;
        private FeltCharacterView _felt;   // ağabeyin 2D keçe görünümü (Abi2); yay, kiriş ve oklar 3D kalır
        private Transform _moundRoot;
        private Transform _headAnchor;
        private Transform _armL;
        private Transform _armR;
        private Transform _bowPivot;
        private Transform _bowTopTip;
        private Transform _bowBottomTip;
        private Transform _nockedArrow;
        private LineRenderer _bowString;
        private Material _arrowWoodMat;
        private Material _arrowHeadMat;
        private Material _fletchMat;
        private Material _dustMat;
        private Material _debrisMat;

        // Altyazı
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private CanvasGroup _subtitleGroup;
        private float _subtitleTarget;

        private AudioSource _audio;

        private readonly List<FlyingArrow> _arrows = new List<FlyingArrow>();
        private readonly List<FxBit> _fx = new List<FxBit>();

        private BrotherState _state = BrotherState.Hidden;
        private float _stateTimer;
        private float _currentDrawTime;
        private int _shotsFired;
        private bool _forceHit;
        private float _draw;
        private float _aimBlend;
        private float _aimPitch;
        private Vector3 _standPos;
        private Vector3 _riseFrom;
        private Vector3 _lastBoarPos;
        private Vector3 _boarVelocity;
        private bool _hasLastBoarPos;
        private float _outroTimer;
        private int _outroStep;

        public bool HasAppeared => _state != BrotherState.Hidden;
        public bool HasHitBoar => _state == BrotherState.Outro || _state == BrotherState.Done;

        public Vector3 HeadWorldPosition => _headAnchor != null
            ? _headAnchor.position
            : _standPos + Vector3.up * 1.72f;

        public void Init(BoarChaseManager manager, RectTransform hudRoot, ForestChaseTrack track, WildBoarChaser boar, Transform listener)
        {
            _manager = manager;
            _track = track;
            _boar = boar;
            _listener = listener;

            if (_audio == null)
            {
                _audio = gameObject.GetComponent<AudioSource>();
                if (_audio == null) _audio = gameObject.AddComponent<AudioSource>();
                _audio.playOnAwake = false;
                _audio.spatialBlend = 0f;
            }

            BuildFigureIfNeeded();
            BuildSubtitleIfNeeded(hudRoot);
            ResetForNewChase();
        }

        // ------------------------------------------------------------------
        // Yöneticiden gelen çağrılar
        // ------------------------------------------------------------------

        public void ResetForNewChase()
        {
            for (int i = 0; i < _arrows.Count; i++)
            {
                if (_arrows[i].Go != null) Destroy(_arrows[i].Go);
            }
            _arrows.Clear();
            for (int i = 0; i < _fx.Count; i++)
            {
                if (_fx[i].Go != null) Destroy(_fx[i].Go);
            }
            _fx.Clear();

            _state = BrotherState.Hidden;
            _stateTimer = 0f;
            _shotsFired = 0;
            _forceHit = false;
            _draw = 0f;
            _aimBlend = 0f;
            _outroTimer = 0f;
            _outroStep = 0;
            _hasLastBoarPos = false;
            _boarVelocity = Vector3.zero;

            if (_figureRoot != null) _figureRoot.gameObject.SetActive(false);
            if (_moundRoot != null) _moundRoot.gameObject.SetActive(false);
            HideSubtitle();
            if (_subtitleGroup != null) _subtitleGroup.alpha = 0f;
            if (_subtitlePanel != null) _subtitlePanel.SetActive(false);
        }

        /// <summary>Kovalamaca sürerken her kare çağrılır: belirme eşiğini kontrol eder.</summary>
        public void TickChase(float elapsed, float shelterProgress, Vector3 playerPos, Vector3 boarPos)
        {
            if (_state != BrotherState.Hidden) return;

            bool timeUp = elapsed >= appearAfterSeconds;
            bool farEnough = elapsed >= minAppearSeconds && shelterProgress >= appearAtShelterProgress;
            if (timeUp || farEnough)
            {
                Appear(playerPos, boarPos, false);
            }
        }

        /// <summary>Domuz oyuncuyu yakalamak üzere: bir sonraki ok hemen ve isabetli gelir.</summary>
        public void RequestImmediateHit(Vector3 playerPos, Vector3 boarPos)
        {
            switch (_state)
            {
                case BrotherState.Hidden:
                    _forceHit = true;
                    Appear(playerPos, boarPos, true);
                    break;
                case BrotherState.Rising:
                    _forceHit = true;
                    _stateTimer = Mathf.Max(_stateTimer, riseDuration * 0.7f);
                    break;
                case BrotherState.Drawing:
                    _forceHit = true;
                    _currentDrawTime = Mathf.Min(_currentDrawTime, _stateTimer + emergencyDrawTime);
                    break;
                case BrotherState.Recovering:
                    _forceHit = true;
                    BeginDraw(emergencyDrawTime);
                    break;
            }
        }

        /// <summary>Oyuncu sığınağa kendi ulaştı: ağabey atışı bırakır, havadaki oklar ıskalar.</summary>
        public void StandDown()
        {
            if (_state == BrotherState.Outro || _state == BrotherState.Done) return;
            bool wasVisible = _state != BrotherState.Hidden;
            _state = wasVisible ? BrotherState.StoodDown : BrotherState.Hidden;
            if (wasVisible && _figureRoot != null) _figureRoot.position = _standPos;
            _forceHit = false;
            _draw = 0f;
            for (int i = 0; i < _arrows.Count; i++)
            {
                FlyingArrow a = _arrows[i];
                if (!a.Stuck && a.IsHit)
                {
                    a.IsHit = false;
                    a.End = new Vector3(a.End.x + 1.2f, 0f, a.End.z + 0.8f);
                }
            }
        }

        public Vector3 ResolveMoundCollision(Vector3 pos, float agentRadius)
        {
            if (_moundRoot == null || !_moundRoot.gameObject.activeSelf) return pos;
            Vector3 c = _moundRoot.position;
            float dx = pos.x - c.x;
            float dz = pos.z - c.z;
            float minDist = agentRadius + moundRadius;
            float distSq = dx * dx + dz * dz;
            if (distSq < minDist * minDist && distSq > 0.0001f)
            {
                float dist = Mathf.Sqrt(distSq);
                float push = minDist - dist;
                pos.x += (dx / dist) * push;
                pos.z += (dz / dist) * push;
            }
            return pos;
        }

        // ------------------------------------------------------------------
        // Belirme
        // ------------------------------------------------------------------

        private void Appear(Vector3 playerPos, Vector3 boarPos, bool emergency)
        {
            BuildFigureIfNeeded();
            _standPos = ChooseLookoutPosition(playerPos, boarPos);

            _moundRoot.position = new Vector3(_standPos.x, 0f, _standPos.z);
            _moundRoot.gameObject.SetActive(true);

            Vector3 standTop = new Vector3(_standPos.x, moundHeight - 0.05f, _standPos.z);
            Vector3 toPlayer = playerPos - standTop;
            toPlayer.y = 0f;
            Vector3 awayFromPlayer = toPlayer.sqrMagnitude > 0.01f ? -toPlayer.normalized : Vector3.back;

            // Yükseltinin arkasından tırmanıp tepeye çıkar
            _riseFrom = standTop + awayFromPlayer * (moundRadius * 0.95f) - Vector3.up * 0.75f;
            _standPos = standTop;

            _figureRoot.position = emergency ? _standPos : _riseFrom;
            Vector3 toBoar = boarPos - _standPos;
            toBoar.y = 0f;
            _figureRoot.rotation = Quaternion.LookRotation(toBoar.sqrMagnitude > 0.01f ? toBoar.normalized : -awayFromPlayer);
            _figureRoot.gameObject.SetActive(true);

            _state = BrotherState.Rising;
            _stateTimer = emergency ? riseDuration : 0f;
            _draw = 0f;
            _aimBlend = emergency ? 1f : 0f;

            PlayClip(BoarChaseAudio.GetClip("twig_snap"), 0.7f, _standPos);
            if (_manager != null) _manager.OnBrotherAppeared();
        }

        private Vector3 ChooseLookoutPosition(Vector3 playerPos, Vector3 boarPos)
        {
            Vector3 escapeDir = playerPos - boarPos;
            escapeDir.y = 0f;
            if (escapeDir.sqrMagnitude < 0.01f)
            {
                escapeDir = _listener != null ? _listener.forward : Vector3.forward;
                escapeDir.y = 0f;
            }
            escapeDir.Normalize();

            float radiusLimit = (_track != null ? _track.forestRadius : 72f) - 5f;
            float firstSide = Random.value < 0.5f ? -1f : 1f;
            float[] angleOffsets = { 0f, 18f, -18f, 32f, -32f, 48f, -48f };
            float[] distScales = { 1f, 0.8f, 0.62f };

            Vector3 best = playerPos + escapeDir * spawnAheadDistance;
            float bestScore = float.MinValue;

            for (int d = 0; d < distScales.Length; d++)
            {
                for (int a = 0; a < angleOffsets.Length; a++)
                {
                    for (int s = 0; s < 2; s++)
                    {
                        float side = s == 0 ? firstSide : -firstSide;
                        Vector3 dir = Quaternion.Euler(0f, angleOffsets[a], 0f) * escapeDir;
                        Vector3 perp = new Vector3(-dir.z, 0f, dir.x) * side;
                        Vector3 cand = playerPos + dir * (spawnAheadDistance * distScales[d]) + perp * spawnSideOffset;
                        cand.y = 0f;

                        float rawScore = ScoreLookout(cand, radiusLimit);
                        if (rawScore >= 1f) return cand; // tamamen temiz: ilk uygun adayı al

                        float score = rawScore - Mathf.Abs(angleOffsets[a]) * 0.01f - d * 0.2f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            best = cand;
                        }
                    }
                }
            }

            // Hiçbir aday temiz değilse ormanın içine çek
            float r = new Vector2(best.x, best.z).magnitude;
            if (r > radiusLimit && r > 0.01f)
            {
                best.x *= radiusLimit / r;
                best.z *= radiusLimit / r;
            }
            best.y = 0f;
            return best;
        }

        // 1 = tamamen uygun; daha düşük = engellerle çakışıyor
        private float ScoreLookout(Vector3 cand, float radiusLimit)
        {
            float score = 1f;
            if (new Vector2(cand.x, cand.z).magnitude > radiusLimit) score -= 2f;

            if (_track != null)
            {
                Vector3 shelter = _track.SafeShelterPosition;
                if (Vector2.Distance(new Vector2(cand.x, cand.z), new Vector2(shelter.x, shelter.z)) < 7f) score -= 1.5f;

                IReadOnlyList<ForestTreeCollider> solids = _track.TreeColliders;
                float clearance = moundRadius + 0.8f;
                for (int i = 0; i < solids.Count; i++)
                {
                    Vector2 d = solids[i].PosXZ - new Vector2(cand.x, cand.z);
                    float minD = clearance + solids[i].Radius;
                    if (d.sqrMagnitude < minD * minD)
                    {
                        score -= 0.5f;
                    }
                }
            }
            return score;
        }

        // ------------------------------------------------------------------
        // Kare güncellemesi
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.deltaTime;
            TrackBoarVelocity(dt);

            switch (_state)
            {
                case BrotherState.Rising:
                    UpdateRising(dt);
                    break;
                case BrotherState.Drawing:
                    UpdateDrawing(dt);
                    break;
                case BrotherState.Recovering:
                    _stateTimer += dt;
                    _draw = Mathf.MoveTowards(_draw, 0f, dt * 6f);
                    if (_stateTimer >= Mathf.Max(0.15f, shotInterval - drawTime))
                    {
                        BeginDraw(drawTime);
                    }
                    break;
                case BrotherState.AwaitingHit:
                    _draw = Mathf.MoveTowards(_draw, 0f, dt * 6f);
                    break;
                case BrotherState.StoodDown:
                    _draw = Mathf.MoveTowards(_draw, 0f, dt * 4f);
                    _aimBlend = Mathf.MoveTowards(_aimBlend, 0f, dt * 1.5f);
                    break;
                case BrotherState.Outro:
                    UpdateOutro(dt);
                    break;
                case BrotherState.Done:
                    _aimBlend = Mathf.MoveTowards(_aimBlend, 0f, dt * 1.5f);
                    break;
            }

            UpdatePose(dt);
            UpdateArrows(dt);
            UpdateFx(dt);
            UpdateSubtitleFade(dt);
        }

        private void TrackBoarVelocity(float dt)
        {
            if (_boar == null || dt <= 0f) return;
            Vector3 p = _boar.transform.position;
            if (_hasLastBoarPos)
            {
                Vector3 v = (p - _lastBoarPos) / dt;
                v.y = 0f;
                _boarVelocity = Vector3.Lerp(_boarVelocity, v, 0.35f);
            }
            _lastBoarPos = p;
            _hasLastBoarPos = true;
        }

        private void UpdateRising(float dt)
        {
            _stateTimer += dt;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_stateTimer / Mathf.Max(0.01f, riseDuration)));
            _figureRoot.position = Vector3.Lerp(_riseFrom, _standPos, k);
            _aimBlend = Mathf.Max(_aimBlend, k);
            if (_stateTimer >= riseDuration)
            {
                _figureRoot.position = _standPos;
                BeginDraw(_forceHit ? emergencyDrawTime : drawTime);
            }
        }

        private void BeginDraw(float duration)
        {
            _state = BrotherState.Drawing;
            _stateTimer = 0f;
            _currentDrawTime = Mathf.Max(0.1f, duration);
        }

        private void UpdateDrawing(float dt)
        {
            _stateTimer += dt;
            _aimBlend = Mathf.MoveTowards(_aimBlend, 1f, dt * 4f);
            _draw = Mathf.Clamp01(_stateTimer / _currentDrawTime);
            if (_stateTimer >= _currentDrawTime)
            {
                bool hit = _forceHit || _shotsFired >= missCount;
                ReleaseArrow(hit);
                _shotsFired++;
                _draw = 0f;
                if (hit)
                {
                    _state = BrotherState.AwaitingHit;
                }
                else
                {
                    _state = BrotherState.Recovering;
                    _stateTimer = 0f;
                }
            }
        }

        // ------------------------------------------------------------------
        // Oklar
        // ------------------------------------------------------------------

        private void ReleaseArrow(bool hit)
        {
            if (_boar == null || _bowPivot == null) return;

            Vector3 start = _bowPivot.position + _figureRoot.forward * 0.25f;
            Vector3 boarPos = _boar.transform.position;
            float dist = Vector3.Distance(start, boarPos);
            float duration = Mathf.Clamp(dist / Mathf.Max(1f, arrowSpeed), 0.3f, 1.2f);

            Vector3 end;
            if (hit)
            {
                end = ComputeBoarHitPoint(start);
            }
            else
            {
                end = ComputeMissPoint(start, boarPos, duration);
            }

            GameObject arrowGo = CreateArrowObject("BrotherArrow");
            arrowGo.transform.position = start;
            arrowGo.transform.rotation = Quaternion.LookRotation((end - start).normalized);

            _arrows.Add(new FlyingArrow
            {
                Go = arrowGo,
                Start = start,
                End = end,
                Duration = duration,
                T = 0f,
                ArcHeight = dist * 0.05f,
                IsHit = hit,
                Stuck = false
            });

            PlayClip(TrainingVisualUtils.GetProceduralSfx("bow_release"), 0.85f, start);
            PlayClip(TrainingVisualUtils.GetProceduralSfx("arrow_miss"), 0.75f, boarPos);
        }

        private Vector3 ComputeBoarHitPoint(Vector3 from)
        {
            Vector3 bodyCenter = _boar.transform.position + Vector3.up * 0.78f;
            Vector3 toward = from - bodyCenter;
            toward.y = 0f;
            toward = toward.sqrMagnitude > 0.01f ? toward.normalized : -_boar.transform.forward;
            return bodyCenter + toward * 0.35f;
        }

        private Vector3 ComputeMissPoint(Vector3 from, Vector3 boarPos, float flightTime)
        {
            Vector3 predicted = boarPos + _boarVelocity * flightTime;
            predicted.y = 0f;

            Vector3 line = predicted - new Vector3(from.x, 0f, from.z);
            line.y = 0f;
            line = line.sqrMagnitude > 0.01f ? line.normalized : Vector3.forward;
            Vector3 perp = new Vector3(-line.z, 0f, line.x);
            float side = (_shotsFired % 2 == 0) ? 1f : -1f;
            if (Random.value < 0.3f) side = -side;

            Vector3 moveDir = _boarVelocity.sqrMagnitude > 0.1f ? _boarVelocity.normalized : Vector3.zero;

            // İkinci ıska: yakında bir ağaç varsa gövdesine saplansın
            if (_shotsFired >= 1 && _track != null)
            {
                IReadOnlyList<ForestTreeCollider> solids = _track.TreeColliders;
                float bestSq = 3.5f * 3.5f;
                int bestIdx = -1;
                for (int i = 0; i < solids.Count; i++)
                {
                    if (solids[i].Radius > 0.76f) continue; // büyük olanlar kaya
                    Vector2 d = solids[i].PosXZ - new Vector2(predicted.x, predicted.z);
                    if (d.sqrMagnitude < bestSq && d.sqrMagnitude > 0.5f)
                    {
                        bestSq = d.sqrMagnitude;
                        bestIdx = i;
                    }
                }
                if (bestIdx >= 0)
                {
                    ForestTreeCollider tree = solids[bestIdx];
                    Vector3 treeBase = new Vector3(tree.PosXZ.x, 0f, tree.PosXZ.y);
                    Vector3 toShooter = new Vector3(from.x, 0f, from.z) - treeBase;
                    toShooter = toShooter.sqrMagnitude > 0.01f ? toShooter.normalized : -line;
                    return treeBase + toShooter * tree.Radius + Vector3.up * Random.Range(0.9f, 1.4f);
                }
            }

            float offset = Random.Range(missOffsetMin, missOffsetMax);
            return predicted + perp * (offset * side) + moveDir * 0.5f;
        }

        private void UpdateArrows(float dt)
        {
            for (int i = 0; i < _arrows.Count; i++)
            {
                FlyingArrow a = _arrows[i];
                if (a.Stuck || a.Go == null) continue;

                if (a.IsHit && _boar != null)
                {
                    // İsabetli ok koşan domuzu izler
                    a.End = ComputeBoarHitPoint(a.Start);
                }

                a.T += dt / Mathf.Max(0.05f, a.Duration);
                float t = Mathf.Clamp01(a.T);
                Vector3 pos = ArcPoint(a, t);
                Vector3 ahead = ArcPoint(a, Mathf.Min(1f, t + 0.03f));
                Vector3 dir = ahead - pos;
                if (dir.sqrMagnitude < 0.000001f) dir = a.End - a.Start;
                a.Go.transform.position = pos;
                if (dir.sqrMagnitude > 0.000001f)
                {
                    a.Go.transform.rotation = Quaternion.LookRotation(dir.normalized);
                }

                if (a.T >= 1f)
                {
                    a.Stuck = true;
                    Vector3 fwd = a.Go.transform.forward;
                    a.Go.transform.position = a.End + fwd * 0.16f;

                    if (a.IsHit && _boar != null && !_boar.IsDead && _state == BrotherState.AwaitingHit)
                    {
                        OnArrowHitBoar(a, fwd);
                    }
                    else
                    {
                        if (a.End.y > 0.3f)
                        {
                            // Ağaca saplandı: hafif titreşim hissi için küçük kabuk parçaları
                            SpawnDebris(a.End, 4, _debrisMat, 1.2f);
                        }
                        else
                        {
                            SpawnDebris(a.End, 5, _dustMat, 1.6f);
                        }
                        PlayClip(BoarChaseAudio.GetClip("arrow_thunk"), 0.9f, a.End);
                    }
                }
            }
        }

        private static Vector3 ArcPoint(FlyingArrow a, float t)
        {
            return Vector3.Lerp(a.Start, a.End, t) + Vector3.up * (a.ArcHeight * 4f * t * (1f - t));
        }

        private void OnArrowHitBoar(FlyingArrow arrow, Vector3 arrowDir)
        {
            if (_boar.BodyPivot != null)
            {
                arrow.Go.transform.SetParent(_boar.BodyPivot, true);
            }

            Vector3 flatArrow = new Vector3(arrowDir.x, 0f, arrowDir.z);
            flatArrow = flatArrow.sqrMagnitude > 0.001f ? flatArrow.normalized : Vector3.zero;
            Vector3 slide = _boarVelocity * 0.65f + flatArrow * 1.6f;
            float fallSide = Vector3.Cross(_boar.transform.forward, flatArrow).y >= 0f ? -1f : 1f;
            _boar.KillByArrow(slide, fallSide);

            Vector3 impact = arrow.End;
            SpawnHitBurst(impact);

            PlayClip(TrainingVisualUtils.GetProceduralSfx("arrow_hit"), 1f, impact);
            PlayClip(BoarChaseAudio.GetClip("arrow_thunk"), 0.8f, impact);
            PlayClip(BoarChaseAudio.GetClip("boar_death"), 1f, impact);

            _state = BrotherState.Outro;
            _outroTimer = 0f;
            _outroStep = 0;
            _draw = 0f;

            if (_manager != null) _manager.OnBrotherArrowHitBoar();
        }

        // ------------------------------------------------------------------
        // Bitiş sahnesi (yay iner, altyazılar)
        // ------------------------------------------------------------------

        private void UpdateOutro(float dt)
        {
            _outroTimer += dt;
            if (_outroTimer >= lowerBowDelay)
            {
                _aimBlend = Mathf.MoveTowards(_aimBlend, 0f, dt * 1.4f);
            }

            float t1 = subtitleStartDelay;
            float t2 = t1 + line1Hold;
            float t3 = t2 + line2Hold;
            float t4 = t3 + innerVoiceHold;
            float t5 = t4 + summaryDelay;

            // Hikâye modunda (yalnızca): satır ekrandayken sol tık o satırın kalan süresini atlar.
            if (_outroStep >= 1 && _outroStep <= 3 && _manager != null && _manager.IsStoryMode
                && DialogueInput.TryConsumeAdvance())
            {
                float next = _outroStep == 1 ? t2 : (_outroStep == 2 ? t3 : t4);
                if (_outroTimer < next) _outroTimer = next;
            }

            if (_outroStep == 0 && _outroTimer >= t1)
            {
                _outroStep = 1;
                ShowSubtitle(Speaker + "“Kalk. Bitti.”", false);
            }
            if (_outroStep == 1 && _outroTimer >= t2)
            {
                _outroStep = 2;
                ShowSubtitle(Speaker + "“Bir domuzdan kaçan şehzade… Babam duymasın.”", false);
            }
            if (_outroStep == 2 && _outroTimer >= t3)
            {
                _outroStep = 3;
                ShowSubtitle("Beni kurtardı. Teşekkür edemedim.", true);
            }
            if (_outroStep == 3 && _outroTimer >= t4)
            {
                _outroStep = 4;
                HideSubtitle();
            }
            if (_outroStep == 4 && _outroTimer >= t5)
            {
                _outroStep = 5;
                _state = BrotherState.Done;
                if (_manager != null) _manager.OnBrotherRescueSequenceFinished();
            }
        }

        /// <summary>
        /// Alttaki sıcak, koyu altyazı şeridinde bir satır gösterir (Yalın'ın oyunlarıyla aynı şerit). Yönetici de
        /// kovalamaca sonundaki ağabey / atlı ulak satırları için kullanır. innerVoice: iç ses (italik, soluk).
        /// </summary>
        public void SayLine(string richText, bool innerVoice)
        {
            ShowSubtitle(richText, innerVoice);
        }

        /// <summary>Altyazı şeridini yumuşakça kapatır.</summary>
        public void ClearLine()
        {
            HideSubtitle();
        }

        private void ShowSubtitle(string text, bool innerVoice)
        {
            if (_subtitleText == null) return;
            _subtitlePanel.SetActive(true);
            _subtitleText.text = text;
            _subtitleText.fontStyle = innerVoice ? FontStyles.Italic : FontStyles.Normal;
            _subtitleText.color = innerVoice
                ? new Color(0.88f, 0.86f, 0.80f, 1f)
                : new Color(0.97f, 0.95f, 0.90f, 1f);
            _subtitleTarget = 1f;
            // keçe ağabey yalnızca kendi satırında konuşur (iç ses / ulak satırında susar)
            if (_felt != null) _felt.SetTalking(!innerVoice && text.StartsWith(Speaker));
        }

        private void HideSubtitle()
        {
            _subtitleTarget = 0f;
            if (_felt != null) _felt.SetTalking(false);
            if (_subtitleGroup == null && _subtitlePanel != null) _subtitlePanel.SetActive(false);
        }

        private void UpdateSubtitleFade(float dt)
        {
            if (_subtitleGroup == null) return;
            float a = Mathf.MoveTowards(_subtitleGroup.alpha, _subtitleTarget, dt * 4f);
            _subtitleGroup.alpha = a;
            if (a <= 0f && _subtitleTarget <= 0f && _subtitlePanel.activeSelf) _subtitlePanel.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Poz (gövde yönü, kollar, yay kirişi)
        // ------------------------------------------------------------------

        private void UpdatePose(float dt)
        {
            if (_figureRoot == null || !_figureRoot.gameObject.activeSelf) return;

            bool faceListener = (_state == BrotherState.Outro && _outroTimer >= lowerBowDelay)
                || _state == BrotherState.Done
                || _state == BrotherState.StoodDown;

            Vector3 target;
            if (faceListener && _listener != null) target = _listener.position;
            else if (_boar != null) target = _boar.transform.position + Vector3.up * 0.7f;
            else target = _figureRoot.position + _figureRoot.forward;

            Vector3 flat = target - _figureRoot.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f)
            {
                Quaternion want = Quaternion.LookRotation(flat.normalized);
                _figureRoot.rotation = Quaternion.Slerp(_figureRoot.rotation, want, dt * (faceListener ? 2.2f : 7f));
            }

            // Nişan yükselişi (kol pitch'i): hedefe göre + yay kavsi için hafif yukarı
            if (_armL != null && !faceListener && _boar != null)
            {
                Vector3 toT = target - _armL.position;
                float horiz = new Vector2(toT.x, toT.z).magnitude;
                float elev = Mathf.Atan2(toT.y, Mathf.Max(0.1f, horiz)) * Mathf.Rad2Deg;
                _aimPitch = Mathf.Lerp(_aimPitch, Mathf.Clamp(elev + 4f, -30f, 30f), dt * 6f);
            }

            float aim = Mathf.SmoothStep(0f, 1f, _aimBlend);

            if (_armL != null)
            {
                Quaternion lowered = Quaternion.Euler(72f, 8f, 0f);
                Quaternion raised = Quaternion.Euler(-_aimPitch, 0f, 0f);
                _armL.localRotation = Quaternion.Slerp(lowered, raised, aim);
            }

            float pull = Mathf.Lerp(0f, 0.42f, _draw);
            Vector3 nockLocal = new Vector3(0f, 0f, -0.11f - pull);

            if (_bowString != null && _bowTopTip != null && _bowBottomTip != null)
            {
                _bowString.SetPosition(0, _bowTopTip.localPosition);
                _bowString.SetPosition(1, nockLocal);
                _bowString.SetPosition(2, _bowBottomTip.localPosition);
            }

            if (_nockedArrow != null)
            {
                bool showNocked = _state == BrotherState.Drawing || (_state == BrotherState.Rising && aim > 0.5f);
                _nockedArrow.gameObject.SetActive(showNocked);
                _nockedArrow.localPosition = nockLocal;
            }

            if (_armR != null && _bowPivot != null)
            {
                Quaternion relaxed = _figureRoot.rotation * Quaternion.Euler(78f, -6f, 0f);
                Vector3 nockWorld = _bowPivot.TransformPoint(nockLocal);
                Vector3 toNock = nockWorld - _armR.position;
                Quaternion drawn = toNock.sqrMagnitude > 0.0001f
                    ? Quaternion.LookRotation(toNock.normalized, _figureRoot.up)
                    : relaxed;
                _armR.rotation = Quaternion.Slerp(relaxed, drawn, aim);
            }
        }

        // ------------------------------------------------------------------
        // Efektler
        // ------------------------------------------------------------------

        private void SpawnHitBurst(Vector3 pos)
        {
            for (int i = 0; i < 10; i++)
            {
                Vector3 vel = new Vector3(Random.Range(-2.2f, 2.2f), Random.Range(1.2f, 3.4f), Random.Range(-2.2f, 2.2f));
                float s = Random.Range(0.18f, 0.34f);
                GameObject puff = ForestLowPoly.Part("HitDust", ForestLowPoly.Shape.Blob, i, null,
                    new Vector3(pos.x, 0.25f, pos.z), new Vector3(0f, i * 41f, 0f), Vector3.one * s, _dustMat);
                puff.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _fx.Add(new FxBit { Go = puff, Velocity = vel, BaseScale = Vector3.one * s, Life = 0f, MaxLife = Random.Range(0.5f, 0.9f), Gravity = false });
            }

            // (Eski genişleyen yer halkası kaldırıldı: arcade bir efektti; toz ve yaprak kırıntısı yeterli.)
            SpawnDebris(pos, 6, _debrisMat, 2.6f);
        }

        private void SpawnDebris(Vector3 pos, int count, Material mat, float power)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 vel = new Vector3(Random.Range(-1f, 1f) * power, Random.Range(0.6f, 1.4f) * power, Random.Range(-1f, 1f) * power);
                float s = Random.Range(0.05f, 0.11f);
                GameObject bit = TrainingVisualUtils.CreatePart("ArrowDebris", PrimitiveType.Cube, null,
                    pos + Vector3.up * 0.05f, new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), 0f), Vector3.one * s, mat);
                _fx.Add(new FxBit { Go = bit, Velocity = vel, BaseScale = Vector3.one * s, Life = 0f, MaxLife = Random.Range(0.45f, 0.8f), Gravity = true });
            }
        }

        private void UpdateFx(float dt)
        {
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                FxBit f = _fx[i];
                f.Life += dt;
                if (f.Go == null || f.Life >= f.MaxLife)
                {
                    if (f.Go != null) Destroy(f.Go);
                    _fx.RemoveAt(i);
                    continue;
                }

                float t = f.Life / f.MaxLife;
                if (f.Gravity) f.Velocity += Vector3.down * 12f * dt;
                else f.Velocity *= Mathf.Max(0f, 1f - dt * 2.5f);
                Vector3 p = f.Go.transform.position + f.Velocity * dt;
                if (p.y < 0.02f)
                {
                    p.y = 0.02f;
                    f.Velocity = new Vector3(f.Velocity.x * 0.4f, 0f, f.Velocity.z * 0.4f);
                }
                f.Go.transform.position = p;
                f.Go.transform.localScale = f.BaseScale * Mathf.Lerp(1f, 0.05f, t * t);
                _fx[i] = f;
            }
        }

        private void PlayClip(AudioClip clip, float volume, Vector3 worldPos)
        {
            if (_audio == null || clip == null) return;
            float dist = _listener != null ? Vector3.Distance(_listener.position, worldPos) : 10f;
            float atten = Mathf.Lerp(1f, 0.35f, Mathf.Clamp01(dist / 30f));
            _audio.PlayOneShot(clip, volume * atten);
        }

        // ------------------------------------------------------------------
        // Görsel kurulum
        // ------------------------------------------------------------------

        private void BuildSubtitleIfNeeded(RectTransform hudRoot)
        {
            if (_subtitlePanel != null || hudRoot == null) return;

            // Sıcak, koyu altyazı şeridi (Okçuluk / Kılıç hikâye altyazısıyla aynı): alt ortada, tuş satırının üstünde
            RectTransform panel = TrainingHUDBuilder.CreatePanel(
                "BrotherSubtitlePanel",
                hudRoot,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 96f),
                new Vector2(1180f, 60f),
                new Color(0.06f, 0.04f, 0.02f, 0.62f));
            Image bg = panel.GetComponent<Image>();
            if (bg != null) bg.raycastTarget = false;
            _subtitleGroup = panel.gameObject.AddComponent<CanvasGroup>();
            _subtitleGroup.alpha = 0f;
            _subtitleGroup.blocksRaycasts = false;
            _subtitleGroup.interactable = false;

            _subtitleText = TrainingHUDBuilder.CreateText(
                "BrotherSubtitleText",
                panel,
                "",
                25f,
                FontStyles.Normal,
                new Color(0.97f, 0.95f, 0.90f, 1f),
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-30f, -8f));
            TrainingVisualUtils.EnsureTurkishFontSupport(_subtitleText);
            _subtitleText.richText = true;
            _subtitleText.enableAutoSizing = true;
            _subtitleText.fontSizeMin = 16f;
            _subtitleText.fontSizeMax = 25f;

            _subtitlePanel = panel.gameObject;
            _subtitlePanel.SetActive(false);
        }

        private GameObject CreateArrowObject(string name)
        {
            GameObject arrow = new GameObject(name);
            // Ok ucu yerel orijinde, şaft -Z yönünde uzanır
            TrainingVisualUtils.CreatePart("Shaft", PrimitiveType.Cylinder, arrow.transform,
                new Vector3(0f, 0f, -0.42f), new Vector3(90f, 0f, 0f), new Vector3(0.022f, 0.42f, 0.022f), _arrowWoodMat);
            TrainingVisualUtils.CreatePart("Head", PrimitiveType.Cube, arrow.transform,
                new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 45f), new Vector3(0.04f, 0.04f, 0.10f), _arrowHeadMat);
            TrainingVisualUtils.CreatePart("Fletch_A", PrimitiveType.Cube, arrow.transform,
                new Vector3(0f, 0f, -0.76f), Vector3.zero, new Vector3(0.08f, 0.006f, 0.13f), _fletchMat);
            TrainingVisualUtils.CreatePart("Fletch_B", PrimitiveType.Cube, arrow.transform,
                new Vector3(0f, 0f, -0.76f), new Vector3(0f, 0f, 90f), new Vector3(0.08f, 0.006f, 0.13f), _fletchMat);
            return arrow;
        }

        private void BuildFigureIfNeeded()
        {
            if (_figureRoot != null) return;

            // Renkler Kılıç'taki ağabeyle aynı (SwordBrotherOpponent): lacivert kaftan, krem iç entari, pirinç kuşak,
            // kırmızı börk. Biçimler yüzlü low-poly (ForestLowPoly); pivotlar (kollar, yay, baş) değişmedi.
            Material robe = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.22f, 0.45f), 0.08f);
            Material inner = TrainingVisualUtils.CreateMaterial(new Color(0.85f, 0.75f, 0.50f), 0.08f);
            Material trim = TrainingVisualUtils.CreateMaterial(new Color(0.72f, 0.60f, 0.34f), 0.3f, 0.2f);
            Material skin = TrainingVisualUtils.CreateMaterial(new Color(0.74f, 0.56f, 0.44f), 0.15f);
            Material bork = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.12f, 0.12f), 0.15f);
            Material boots = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.10f, 0.07f), 0.2f);
            Material beard = TrainingVisualUtils.CreateMaterial(new Color(0.20f, 0.14f, 0.10f), 0.05f);
            Material leather = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.22f, 0.12f), 0.15f);
            Material bowWood = TrainingVisualUtils.CreateMaterial(new Color(0.42f, 0.24f, 0.11f), 0.25f);
            Material earth = TrainingVisualUtils.CreateMaterial(new Color(0.36f, 0.27f, 0.17f), 0.04f);
            Material moss = TrainingVisualUtils.CreateMaterial(new Color(0.22f, 0.29f, 0.13f), 0.04f);
            Material rock = TrainingVisualUtils.CreateMaterial(new Color(0.47f, 0.45f, 0.40f), 0.08f);

            _arrowWoodMat = TrainingVisualUtils.CreateMaterial(new Color(0.62f, 0.42f, 0.20f), 0.2f);
            _arrowHeadMat = TrainingVisualUtils.CreateMaterial(new Color(0.55f, 0.56f, 0.6f), 0.5f, 0.6f);
            _fletchMat = TrainingVisualUtils.CreateMaterial(new Color(0.88f, 0.86f, 0.80f), 0.15f);
            _dustMat = TrainingVisualUtils.CreateMaterial(new Color(0.52f, 0.43f, 0.31f), 0.02f);
            _debrisMat = TrainingVisualUtils.CreateMaterial(new Color(0.27f, 0.33f, 0.15f), 0.04f);

            // --- Yükselti (toprak tümsek + kayalar) ---
            GameObject moundGo = new GameObject("BrotherLookoutMound");
            moundGo.transform.SetParent(transform, false);
            _moundRoot = moundGo.transform;
            float mr = moundRadius + 0.2f;
            ForestLowPoly.Part("MoundEarth", ForestLowPoly.Shape.Rock, 2, _moundRoot,
                new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(mr * 2f, moundHeight * 2.4f, mr * 2f), earth);
            ForestLowPoly.Part("MoundMoss", ForestLowPoly.Shape.Blob, 1, _moundRoot,
                new Vector3(0.2f, moundHeight * 0.45f, -0.3f), Vector3.zero, new Vector3(mr * 1.7f, moundHeight * 1.3f, mr * 1.6f), moss);
            ForestLowPoly.Part("MoundRock_A", ForestLowPoly.Shape.Rock, 0, _moundRoot,
                new Vector3(mr * 0.75f, 0.3f, mr * 0.4f), new Vector3(10f, 30f, 6f), new Vector3(0.9f, 0.7f, 0.8f), rock);
            ForestLowPoly.Part("MoundRock_B", ForestLowPoly.Shape.Rock, 3, _moundRoot,
                new Vector3(-mr * 0.7f, 0.22f, -mr * 0.5f), new Vector3(-8f, 70f, 4f), new Vector3(0.7f, 0.5f, 0.65f), rock);
            moundGo.SetActive(false);

            // --- Ağabey figürü (~1.85 m + börk) ---
            GameObject figGo = new GameObject("BrotherArcherFigure");
            figGo.transform.SetParent(transform, false);
            _figureRoot = figGo.transform;
            Transform f = _figureRoot;

            ForestLowPoly.Part("Leg_L", ForestLowPoly.Shape.Capsule, 0, f,
                new Vector3(-0.10f, 0.45f, 0f), Vector3.zero, new Vector3(0.16f, 0.45f, 0.16f), boots);
            ForestLowPoly.Part("Leg_R", ForestLowPoly.Shape.Capsule, 0, f,
                new Vector3(0.10f, 0.45f, 0f), Vector3.zero, new Vector3(0.16f, 0.45f, 0.16f), boots);
            TrainingVisualUtils.CreatePart("Boot_L", PrimitiveType.Cube, f,
                new Vector3(-0.10f, 0.06f, 0.04f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.26f), boots);
            TrainingVisualUtils.CreatePart("Boot_R", PrimitiveType.Cube, f,
                new Vector3(0.10f, 0.06f, 0.04f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.26f), boots);

            ForestLowPoly.Part("KaftanSkirt", ForestLowPoly.Shape.Trunk, 0, f,
                new Vector3(0f, 0.72f, 0f), Vector3.zero, new Vector3(0.56f, 0.40f, 0.46f), robe);
            ForestLowPoly.Part("Torso", ForestLowPoly.Shape.Capsule, 1, f,
                new Vector3(0f, 1.30f, 0f), Vector3.zero, new Vector3(0.42f, 0.40f, 0.30f), robe);
            TrainingVisualUtils.CreatePart("InnerFront", PrimitiveType.Cube, f,
                new Vector3(0f, 1.0f, 0.15f), Vector3.zero, new Vector3(0.13f, 0.9f, 0.05f), inner);
            ForestLowPoly.Part("Sash", ForestLowPoly.Shape.Prism, 0, f,
                new Vector3(0f, 1.08f, 0f), Vector3.zero, new Vector3(0.44f, 0.05f, 0.33f), trim);

            GameObject headAnchor = new GameObject("HeadAnchor");
            headAnchor.transform.SetParent(f, false);
            headAnchor.transform.localPosition = new Vector3(0f, 1.72f, 0f);
            _headAnchor = headAnchor.transform;

            ForestLowPoly.Part("Head", ForestLowPoly.Shape.Blob, 0, f,
                new Vector3(0f, 1.72f, 0.01f), Vector3.zero, new Vector3(0.22f, 0.26f, 0.23f), skin);
            ForestLowPoly.Part("Beard", ForestLowPoly.Shape.Blob, 2, f,
                new Vector3(0f, 1.63f, 0.08f), new Vector3(10f, 0f, 0f), new Vector3(0.17f, 0.12f, 0.12f), beard);
            TrainingVisualUtils.CreatePart("Mustache", PrimitiveType.Cube, f,
                new Vector3(0f, 1.68f, 0.12f), Vector3.zero, new Vector3(0.12f, 0.022f, 0.03f), beard);
            ForestLowPoly.Part("Bork", ForestLowPoly.Shape.Prism, 0, f,
                new Vector3(0f, 1.87f, -0.01f), new Vector3(-6f, 0f, 0f), new Vector3(0.24f, 0.09f, 0.24f), bork);
            ForestLowPoly.Part("BorkBand", ForestLowPoly.Shape.Prism, 0, f,
                new Vector3(0f, 1.795f, 0f), Vector3.zero, new Vector3(0.25f, 0.02f, 0.25f), trim);

            // Sırtta sadak + oklar
            ForestLowPoly.Part("Quiver", ForestLowPoly.Shape.Prism, 1, f,
                new Vector3(0.12f, 1.38f, -0.20f), new Vector3(0f, 0f, -22f), new Vector3(0.13f, 0.28f, 0.13f), leather);
            for (int i = 0; i < 3; i++)
            {
                TrainingVisualUtils.CreatePart("QuiverFletch_" + i, PrimitiveType.Cube, f,
                    new Vector3(0.20f + i * 0.025f, 1.66f + i * 0.015f, -0.20f + (i - 1) * 0.03f),
                    new Vector3(0f, 0f, -22f), new Vector3(0.05f, 0.12f, 0.01f), _fletchMat);
            }

            // Sol kol (yayı tutan)
            GameObject armLGo = new GameObject("ArmL_Pivot");
            armLGo.transform.SetParent(f, false);
            armLGo.transform.localPosition = new Vector3(-0.24f, 1.52f, 0.02f);
            _armL = armLGo.transform;
            ForestLowPoly.Part("ArmL", ForestLowPoly.Shape.Capsule, 2, _armL,
                new Vector3(0f, 0f, 0.30f), new Vector3(90f, 0f, 0f), new Vector3(0.12f, 0.30f, 0.12f), robe);
            ForestLowPoly.Part("HandL", ForestLowPoly.Shape.Blob, 1, _armL,
                new Vector3(0f, 0f, 0.62f), Vector3.zero, new Vector3(0.10f, 0.10f, 0.10f), skin);

            // Sağ kol (kirişi çeken)
            GameObject armRGo = new GameObject("ArmR_Pivot");
            armRGo.transform.SetParent(f, false);
            armRGo.transform.localPosition = new Vector3(0.24f, 1.52f, 0.02f);
            _armR = armRGo.transform;
            ForestLowPoly.Part("ArmR", ForestLowPoly.Shape.Capsule, 3, _armR,
                new Vector3(0f, 0f, 0.25f), new Vector3(90f, 0f, 0f), new Vector3(0.12f, 0.25f, 0.12f), robe);
            ForestLowPoly.Part("HandR", ForestLowPoly.Shape.Blob, 2, _armR,
                new Vector3(0f, 0f, 0.50f), Vector3.zero, new Vector3(0.10f, 0.10f, 0.10f), skin);

            BuildBow(bowWood, leather);

            // 2D keçe rig: Ch II'deki tek ağabey (küçük abi) → Abi2. Yay (kiriş + yaydaki ok dahil) oynanışı okunur
            // kılmak için görünür kalır; kaftan, kollar, baş, sadak gizlenir. İkindi ışığı → tam parlaklık.
            _felt = FeltCharacters.Attach(f, FeltCharacterId.Abi2, 1.92f, 0f, true, _bowPivot);

            figGo.SetActive(false);
        }

        private void BuildBow(Material bowWood, Material leather)
        {
            GameObject bowGo = new GameObject("BrotherBow");
            bowGo.transform.SetParent(_armL, false);
            bowGo.transform.localPosition = new Vector3(0f, 0f, 0.64f);
            bowGo.transform.localRotation = Quaternion.identity;
            _bowPivot = bowGo.transform;

            TrainingVisualUtils.CreatePart("Grip", PrimitiveType.Cylinder, _bowPivot,
                Vector3.zero, Vector3.zero, new Vector3(0.042f, 0.11f, 0.042f), leather);
            TrainingVisualUtils.CreatePart("UpperLimb_A", PrimitiveType.Cube, _bowPivot,
                new Vector3(0f, 0.22f, 0.03f), new Vector3(-14f, 0f, 0f), new Vector3(0.028f, 0.28f, 0.036f), bowWood);
            TrainingVisualUtils.CreatePart("UpperLimb_B", PrimitiveType.Cube, _bowPivot,
                new Vector3(0f, 0.45f, -0.04f), new Vector3(-34f, 0f, 0f), new Vector3(0.022f, 0.26f, 0.028f), bowWood);
            TrainingVisualUtils.CreatePart("LowerLimb_A", PrimitiveType.Cube, _bowPivot,
                new Vector3(0f, -0.22f, 0.03f), new Vector3(14f, 0f, 0f), new Vector3(0.028f, 0.28f, 0.036f), bowWood);
            TrainingVisualUtils.CreatePart("LowerLimb_B", PrimitiveType.Cube, _bowPivot,
                new Vector3(0f, -0.45f, -0.04f), new Vector3(34f, 0f, 0f), new Vector3(0.022f, 0.26f, 0.028f), bowWood);

            GameObject topTip = new GameObject("TopTip");
            topTip.transform.SetParent(_bowPivot, false);
            topTip.transform.localPosition = new Vector3(0f, 0.56f, -0.11f);
            _bowTopTip = topTip.transform;

            GameObject botTip = new GameObject("BottomTip");
            botTip.transform.SetParent(_bowPivot, false);
            botTip.transform.localPosition = new Vector3(0f, -0.56f, -0.11f);
            _bowBottomTip = botTip.transform;

            GameObject stringGo = new GameObject("BowString");
            stringGo.transform.SetParent(_bowPivot, false);
            _bowString = stringGo.AddComponent<LineRenderer>();
            _bowString.useWorldSpace = false;
            _bowString.positionCount = 3;
            _bowString.startWidth = 0.01f;
            _bowString.endWidth = 0.01f;
            _bowString.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            if (unlit != null)
            {
                Material strMat = new Material(unlit);
                Color strColor = new Color(0.92f, 0.90f, 0.84f);
                if (strMat.HasProperty("_BaseColor")) strMat.SetColor("_BaseColor", strColor);
                if (strMat.HasProperty("_Color")) strMat.SetColor("_Color", strColor);
                _bowString.sharedMaterial = strMat;
            }

            GameObject nocked = new GameObject("NockedArrow");
            nocked.transform.SetParent(_bowPivot, false);
            nocked.transform.localPosition = new Vector3(0f, 0f, -0.11f);
            _nockedArrow = nocked.transform;
            // Kirişteki ok: çentik orijinde, uç +Z yönünde
            TrainingVisualUtils.CreatePart("NockedShaft", PrimitiveType.Cylinder, _nockedArrow,
                new Vector3(-0.025f, 0f, 0.42f), new Vector3(90f, 0f, 0f), new Vector3(0.018f, 0.42f, 0.018f), _arrowWoodMat);
            TrainingVisualUtils.CreatePart("NockedHead", PrimitiveType.Cube, _nockedArrow,
                new Vector3(-0.025f, 0f, 0.86f), new Vector3(0f, 0f, 45f), new Vector3(0.034f, 0.034f, 0.09f), _arrowHeadMat);
            TrainingVisualUtils.CreatePart("NockedFletch", PrimitiveType.Cube, _nockedArrow,
                new Vector3(-0.025f, 0f, 0.07f), Vector3.zero, new Vector3(0.07f, 0.006f, 0.11f), _fletchMat);
            nocked.SetActive(false);
        }
    }
}
