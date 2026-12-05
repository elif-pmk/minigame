using System.Collections;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Komuta evresi: düşmanın yürüyüşü (kamp → geçit → su → kıyı → çarpışma), bizim bölüklerin yerlerine yürümesi,
    /// dört emir ve etkileri, hattın yarılması ve "tepede kal" yolu. Ağır yapay zekâ yok; durum makinesi + oranlar.
    ///
    /// Planın etkisi:
    ///  - Bölükler plandaki yerlerinde başlar. Düşmanın geçtiği yere (ön hat) uzak olanlar oraya geç yetişir; okçular
    ///    menzil dışında kalabilir, azap yetişemezse düşman önce okçulara çarpar.
    ///  - Tahmin doğruysa bölükler düşman yürüyüşe geçer geçmez yerlerine yürür; yanlışsa ancak yön belli olunca
    ///    (gözcü sayısı bunu öne çeker). Yanlış tahminde düşmanın bir kolu ayrıca korudan çıkar (koru zaten asıl
    ///    geçiş değilse).
    ///  - Plan kalitesi düşmanın baskısını (moral ve kayıp hızı) ve hat yarılınca kaybedilenleri ölçekler.
    /// </summary>
    public partial class BattlefieldManager
    {
        private enum EnemyState { Waiting, Approach, Crossing, Landing, Engaged, Broken }

        private bool _commandActive;
        private bool _ordersEnabled;
        private EnemyState _es = EnemyState.Waiting;
        private float _esTime;
        private float _cmdTime;
        private float _em = 1f;
        private readonly List<Vector3> _ePath = new List<Vector3>();
        private readonly List<float> _eSpeed = new List<float>();
        private int _eWp = -1;
        private int _crossWp = -1;
        private int _landWp = -1;
        private Vector3 _front, _toUs, _sideIn, _objective;
        private bool _revealed;
        private float _revealAt;
        private TroopUnit _engagedWith;
        private float _engageTime = -1f;
        private float _breakAt = -1f;
        private bool _breakNow;
        private bool _breakDone;
        private float _lastOrderTime;
        private readonly float[] _cool = new float[4];
        private float _holdTimer;
        private bool _akinciOut;
        private bool _akinciArrived;
        private TroopUnit _akinciTarget;
        private bool _sipahiCharging;
        private bool _sipahiImpact;
        private float _sipahiMelee;
        private TroopUnit _sipahiTarget;
        private bool _sipahiWithAlp;
        private bool _flankSpawned;
        private TroopUnit _flankTarget;
        private float _flankEngagedBy;
        private int _flankVolleyHits;
        private bool _turgutFollows = true;
        private float _turgutSpeed = 5f;
        private Vector3 _bp;
        private bool _charged;
        private bool _stayed;
        private float _akinciLossRate;
        private float _breachKillRate;
        private readonly Dictionary<TroopUnit, float> _lossAcc = new Dictionary<TroopUnit, float>();
        private readonly HashSet<string> _said = new HashSet<string>();
        private float _nextEnemyRetarget;

        private bool Once(string key)
        {
            return _said.Add(key);
        }

        // ------------------------------------------------------------------
        // Evre 2: komuta
        // ------------------------------------------------------------------
        private IEnumerator CommandPhase()
        {
            BuildEnemyPath();
            _audio.MoveDin(_front);
            _audio.PlayAt("horn", BattlefieldWorld.CampCenter, 1f);
            _audio.Play("horn", 0.35f);
            yield return new WaitForSeconds(1.2f);
            Callout(BattlefieldHud.SpeakerAlp, "“Karaca'nın borusu. Kıpırdadılar, şehzadem.”", 3.2f, _alp);
            ObjectiveHUD.Set("Savaşı yönet", "Düşman ırmağa inince emir ver. Bölüklerin hâli sancaklarından okunur.");
            _hud.SetControls(GameInput.Hint("Fare: Bak  •  Sağ tık: Dikkatle bak  •  H: Kart  •  Tab: Çıkış",
                "Sağ çubuk: Bak  •  LT: Dikkatle bak  •  Menu: Kart  •  View: Çıkış"));
            _todTarget = 1f;
            _todSpeed = 1f / 300f;
            _mistTarget = 0.35f;

            _commandActive = true;
            _ordersEnabled = true;
            _cmdTime = 0f;
            _lastOrderTime = 0f;
            // asıl darbe düşmanın gerçekten geldiği yere hazırlandıysa düşman daha baştan sarsık gelir
            _em = _plan.AttackRight ? 0.86f : 1f;
            _es = _plan.Actual == BattlefieldPlan.Kamp ? EnemyState.Waiting : EnemyState.Approach;
            _esTime = 0f;
            if (_es == EnemyState.Approach) StartEnemyMarch();

            // tahmin doğruysa bölükler hemen yerine yürür; değilse yön belli olunca
            if (_plan.GuessRight) _revealAt = 2f;
            else if (_plan.Crossing == BattlefieldPlan.Koru && _plan.Actual == BattlefieldPlan.Koru) _revealAt = _plan.Scouts >= 2 ? 30f : 999f;
            else _revealAt = Mathf.Max(6f, 15f - _plan.Scouts * 3f) + (_plan.Actual == BattlefieldPlan.Kamp ? 30f : 0f);

            while (!_breakNow) yield return null;
        }

        private void BuildEnemyPath()
        {
            _ePath.Clear();
            _eSpeed.Clear();
            string c = _plan.Crossing;
            if (c == BattlefieldPlan.Koru)
            {
                Add(-50f, 92f, 2.6f);
                Add(-104f, 74f, 2.6f);
                Add(-104f, 45f, 1.0f); _crossWp = 2;
                Add(-88f, 32f, 1.9f);
                Add(-68f, 26f, 1.9f); _landWp = 4;
                _front = BattlefieldWorld.Ground(-66f, 26f);
                _toUs = new Vector3(1f, 0f, -0.25f).normalized;
                _objective = BattlefieldWorld.Ground(-20f, 14f);
            }
            else
            {
                float sx = (c == BattlefieldPlan.GecitBati) ? -1f : 1f;
                float fx = sx * 48f;
                Add(sx * 26f, 86f, 2.6f);
                Add(fx, 71f, 2.4f);
                Add(fx, 46f, 1.0f); _crossWp = 2; _landWp = 2;
                _front = BattlefieldWorld.Ground(fx, 46f);
                Vector3 toCenter = (new Vector3(0f, 0f, 18f) - _front);
                toCenter.y = 0f;
                _toUs = Vector3.Lerp(Vector3.back, toCenter.normalized, 0.35f).normalized;
                _objective = c == BattlefieldPlan.Tepe ? BattlefieldWorld.Ground(BattlefieldWorld.TepeCenter.x, BattlefieldWorld.TepeCenter.y)
                    : BattlefieldWorld.Ground(sx * 10f, 16f);
            }
            // içeri yön: ovanın ortasına doğru
            Vector3 side = Vector3.Cross(Vector3.up, _toUs).normalized;
            if (Vector3.Dot(side, new Vector3(0f, 0f, 18f) - _front) < 0f) side = -side;
            _sideIn = side;
        }

        private void Add(float x, float z, float speed)
        {
            _ePath.Add(BattlefieldWorld.Ground(x, z));
            _eSpeed.Add(speed);
        }

        private void StartEnemyMarch()
        {
            _eWp = 0;
            _enemy.SetTarget(_ePath[0], _eSpeed[0]);
            _es = EnemyState.Approach;
            _esTime = 0f;
        }

        private Vector3 Station(TroopUnit u)
        {
            if (u == _azap) return _front + _toUs * 10f;
            if (u == _archers) return _front + _toUs * 25f + _sideIn * 5f;
            if (u == _sipahi) return _front + _toUs * 21f + _sideIn * 19f;
            return _front + _toUs * 21f - _sideIn * 16f; // akıncı: dış kanat
        }

        private void MarchToStation(TroopUnit u, float speedMul = 1f)
        {
            if (u.Routing || u.Alive == 0) return;
            Vector3 st = BattlefieldWorld.Ground(Station(u));
            if (Flat(u.Center, st) < 10f) return;
            u.SetTarget(st, (u.Cavalry ? 5f : 2.2f) * speedMul);
            u.FaceYawOverride = StoryYaw(-_toUs);
        }

        private static float StoryYaw(Vector3 dir)
        {
            dir.y = 0f;
            return dir.sqrMagnitude > 0.0001f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : 0f;
        }

        // ------------------------------------------------------------------
        // Her kare: savaşın kendisi (emirler ayrı)
        // ------------------------------------------------------------------
        private void CommandTick(float dt)
        {
            _cmdTime += dt;
            _esTime += dt;
            for (int i = 0; i < 4; i++) if (_cool[i] > 0f) _cool[i] -= dt;
            if (_holdTimer > 0f) _holdTimer -= dt;

            TickEnemy(dt);
            TickReveal();
            TickEngagement(dt);
            TickFlank(dt);
            TickSipahi(dt);
            TickAkinci(dt);
            TickBreakAftermathLosses(dt);

            // düşman atlıları piyadenin ardından gelir
            if (!_enemyCav.Routing && _enemy.Alive > 0)
            {
                Vector3 behind = _enemy.LiveCenter() - _enemy.Forward * 9f;
                if (Flat(_enemyCav.Center, behind) > 3f) _enemyCav.SetTarget(behind, _es == EnemyState.Crossing ? 1.1f : 3f);
                _enemyCav.FaceYawOverride = _enemy.Yaw;
            }

            // muhafızlar tepede, beyin ardında
            if (!_charged && Flat(_guards.Center, BattlefieldWorld.CommandSpot) > 14f && !_guards.Moving)
                _guards.SetTarget(BattlefieldWorld.CommandSpot + new Vector3(0f, 0f, -10f), 3f);

            // morali toparlanma (çarpışmada olmayanlar)
            RecoverMorale(_archers, dt);
            RecoverMorale(_sipahi, dt);
            RecoverMorale(_akinci, dt);
            if (_engagedWith != _azap && !_azap.Routing) RecoverMorale(_azap, dt);
            if (_holdTimer > 0f && !_azap.Routing) _azap.Morale = Mathf.Min(1f, _azap.Morale + 0.012f * dt);

            // düşman moral → sancak
            _enemy.Morale = Mathf.Clamp01(_em);

            if (_ordersEnabled && !MissionBriefing.BlocksInput) HandleOrders();
            if (_ordersEnabled) _hud.SetOrders(OrdersText());

            // kimse takılmasın: uzun süre emir yoksa Alp Ağa kendisi verir
            if (_ordersEnabled && !_stayed && _cmdTime - _lastOrderTime > 28f
                && (_es == EnemyState.Crossing || _es == EnemyState.Landing || _es == EnemyState.Engaged))
            {
                _lastOrderTime = _cmdTime;
                Callout(BattlefieldHud.SpeakerAlp, "“İzninizle, şehzadem.”", 2.2f, _alp);
                if (_es == EnemyState.Crossing && _cool[0] <= 0f) IssueOrder(0, true);
                else if (_cool[2] <= 0f) IssueOrder(2, true);
                else if (_cool[0] <= 0f) IssueOrder(0, true);
            }

            // hattın yarılma anı (her zaman gelir)
            if (_engageTime > 0f && _breakAt < 0f) _breakAt = _engageTime + 40f;
            if (!_breakDone && _cmdTime >= 80f && ((_breakAt > 0f && _cmdTime >= _breakAt) || _cmdTime >= 175f)) _breakNow = true;
        }

        private void RecoverMorale(TroopUnit u, float dt)
        {
            if (u == null || u.Routing || u == _engagedWith) return;
            u.Morale = Mathf.Min(1f, u.Morale + 0.01f * dt);
            u.Engaged = Mathf.MoveTowards(u.Engaged, 0f, dt);
        }

        private void TickEnemy(float dt)
        {
            if (_es == EnemyState.Broken) return;
            if (_es == EnemyState.Waiting)
            {
                if (_esTime > 30f)
                {
                    Callout(BattlefieldHud.SpeakerAlp, "“Kamptan çıkıyorlar. Bekledikleri bizim sabrımızmış.”", 3.6f, _alp);
                    StartEnemyMarch();
                }
                return;
            }

            if (_es == EnemyState.Approach || _es == EnemyState.Crossing || (_es == EnemyState.Landing && _eWp < _landWp))
            {
                if (!_enemy.Moving)
                {
                    if (_eWp == _crossWp && _es == EnemyState.Crossing)
                    {
                        // sudan çıktılar
                        _es = EnemyState.Landing;
                        _esTime = 0f;
                        if (_plan.Crossing != BattlefieldPlan.Koru)
                        {
                            Callout(BattlefieldHud.SpeakerAlp, "“Karaya çıkıyorlar!”", 2.4f, _alp);
                        }
                    }
                    if (_eWp < _ePath.Count - 1 && (_es != EnemyState.Landing || _eWp < _landWp))
                    {
                        _eWp++;
                        _enemy.SetTarget(_ePath[_eWp], _eSpeed[_eWp]);
                        if (_eWp == _crossWp)
                        {
                            _es = EnemyState.Crossing;
                            _esTime = 0f;
                            if (_plan.Crossing != BattlefieldPlan.Koru)
                            {
                                bool inRange = _archers.Alive > 0 && Flat(_archers.LiveCenter(), _front) < 85f;
                                Callout(BattlefieldHud.SpeakerAlp, inRange ? "“Suya girdiler, şehzadem! Okçular menzilde.”"
                                    : "“Suya girdiler… Okçularımız uzakta kaldı, şehzadem.”", 3.2f, _alp, true);
                            }
                        }
                    }
                }
                if (_es == EnemyState.Crossing && _esTime > 7f && _plan.Crossing != BattlefieldPlan.Koru && Once("stuck"))
                {
                    Callout(BattlefieldHud.SpeakerAlp, "“Çamura saplandılar! Sipahi için an bu, şehzadem!”", 3.2f, _alp);
                }
            }

            if (_es == EnemyState.Landing && _eWp >= _landWp && !_enemy.Moving || (_es == EnemyState.Landing && _eWp >= _landWp && _esTime > 1.5f))
            {
                if (_plan.Crossing == BattlefieldPlan.Koru && Once("koruEmerge"))
                {
                    Callout(BattlefieldHud.SpeakerAlp, "“Korudan! Şehzadem, korudan çıkıyorlar!”", 3f, _alp, true);
                    if (!_revealed) Reveal();
                }
                // kıyıdan en yakın bölüğümüze yürü
                TroopUnit tgt = NearestOurUnit(_enemy.LiveCenter(), 45f);
                if (tgt != null)
                {
                    Vector3 d = _enemy.LiveCenter() - tgt.LiveCenter();
                    d.y = 0f;
                    float dist = d.magnitude;
                    if (Time.time >= _nextEnemyRetarget)
                    {
                        _nextEnemyRetarget = Time.time + 1f;
                        _enemy.SetTarget(tgt.LiveCenter() + (dist > 0.1f ? d / dist : Vector3.forward) * 5f, 1.9f);
                    }
                    if (dist < 11f) Engage(tgt);
                }
                else if (Time.time >= _nextEnemyRetarget)
                {
                    _nextEnemyRetarget = Time.time + 1.5f;
                    _enemy.SetTarget(_objective, 1.6f);
                }
            }
            else if (_es == EnemyState.Engaged)
            {
                if (_engagedWith == null || _engagedWith.Routing || _engagedWith.Alive == 0)
                {
                    _es = EnemyState.Landing;
                    _engagedWith = null;
                }
                else if (Time.time >= _nextEnemyRetarget)
                {
                    _nextEnemyRetarget = Time.time + 1f;
                    Vector3 d = _enemy.LiveCenter() - _engagedWith.LiveCenter();
                    d.y = 0f;
                    float dist = Mathf.Max(0.1f, d.magnitude);
                    _enemy.SetTarget(_engagedWith.LiveCenter() + d / dist * 4.2f, 1.2f);
                    _enemy.FaceTowards(_engagedWith.LiveCenter());
                    if (!_engagedWith.Moving) _engagedWith.FaceYawOverride = YawTo(_engagedWith.Center, _enemy.LiveCenter());
                }
            }
        }

        private TroopUnit NearestOurUnit(Vector3 p, float max)
        {
            TroopUnit best = null;
            float bd = max;
            TroopUnit[] list = { _azap, _archers, _sipahi, _akinci };
            for (int i = 0; i < list.Length; i++)
            {
                TroopUnit u = list[i];
                if (u.Routing || u.Alive == 0) continue;
                if (u == _sipahi && _sipahiCharging) continue;
                if (u == _akinci && _akinciOut) continue;
                float d = Flat(u.LiveCenter(), p);
                if (u == _azap) d -= 6f; // azap öne çıkar
                if (d < bd) { bd = d; best = u; }
            }
            return best;
        }

        private void Engage(TroopUnit u)
        {
            if (_engagedWith == u && _es == EnemyState.Engaged) return;
            _engagedWith = u;
            _es = EnemyState.Engaged;
            if (_engageTime < 0f) _engageTime = _cmdTime;
            if (u == _azap) Callout(BattlefieldHud.SpeakerAlp, "“Azap karşıladı. Hat tutsun, şehzadem!”", 3f, _alp, true);
            else if (u == _archers) Callout(BattlefieldHud.SpeakerAlp, "“Okçuların üstüne yürüyorlar! Azap yetişemedi!”", 3.2f, _alp, true);
            else Callout(BattlefieldHud.SpeakerAlp, "“Çarpıştılar!”", 2.2f, _alp, true);
        }

        private void TickReveal()
        {
            if (_revealed || _es == EnemyState.Waiting) return;
            if (_cmdTime >= _revealAt) Reveal();
        }

        private void Reveal()
        {
            _revealed = true;
            if (!_plan.GuessRight)
            {
                string line = "“Şehzadem… " + BattlefieldPlan.From(_plan.Crossing) + " geliyorlar! Biz "
                              + (_plan.Guess == BattlefieldPlan.Kamp ? "kampta beklerler sanıyorduk." : BattlefieldPlan.From(_plan.Guess) + " bekliyorduk.") + "”";
                Callout(BattlefieldHud.SpeakerAlp, line, 3.8f, _alp, true);
                if (Once("lalaGuess")) Callout(BattlefieldHud.SpeakerLala, "“Tahmin tutmadı. Olur. Şimdi ne yapacağına bak.”", 3.4f, _lala);
            }
            else
            {
                Callout(BattlefieldHud.SpeakerAlp, "“Dediğiniz gibi, " + BattlefieldPlan.From(_plan.Crossing) + " geliyorlar.”", 3.2f, _alp);
            }
            MarchToStation(_azap);
            MarchToStation(_archers);
            if (!_sipahiCharging) MarchToStation(_sipahi);
            if (_plan.Akinci == BattlefieldPlan.Yedek && !_akinciOut) MarchToStation(_akinci);
        }

        private void TickEngagement(float dt)
        {
            if (_es != EnemyState.Engaged || _engagedWith == null) return;
            TroopUnit u = _engagedWith;
            float pressure = (0.55f + 0.65f * _em) * (1.3f - _plan.Quality * 0.6f);
            float mul = 1f;
            if (u == _azap && _holdTimer > 0f) mul *= 0.45f;
            if (u == _archers) mul *= 1.6f;
            if (u.Cavalry) mul *= 0.8f;
            float floor = _breakDone ? 0.05f : 0.18f;
            u.Morale = Mathf.Max(floor, u.Morale - 0.0105f * pressure * mul * dt);
            if (!_breakDone) AccLoss(u, 0.27f * pressure * mul * dt); // yarılmadan sonra kayıp TickBreakAftermathLosses'ta
            _em = Mathf.Max(0.05f, _em - 0.0035f * dt);
            AccLoss(_enemy, 0.2f * dt);
            u.Engaged = Mathf.MoveTowards(u.Engaged, 1f, dt);
            _enemy.Engaged = Mathf.MoveTowards(_enemy.Engaged, 1f, dt);
            _audio.SetDin(Mathf.Lerp(0.35f, 0.6f, 1f - _em));
            _audio.MoveDin(u.LiveCenter());

            if (u == _azap && u.Morale < 0.45f && Once("azapWaver")) Callout(BattlefieldHud.SpeakerAlp, "“Azap sallanıyor, şehzadem!”", 2.6f, _alp);
            if (_cmdTime - _engageTime > 10f && !_akinciOut && _akinci.Alive > 0 && Once("turgutFlank"))
                Callout(BattlefieldHud.SpeakerTurgut, "“Şehzadem, kanat açık! Bir işaret yeter!”", 3f, _turgut);
        }

        private void AccLoss(TroopUnit u, float amount)
        {
            float acc;
            _lossAcc.TryGetValue(u, out acc);
            acc += amount;
            while (acc >= 1f)
            {
                acc -= 1f;
                u.Kill(1, u == _engagedWith || u.Enemy ? (Vector3?)(u.Enemy ? _enemy.LiveCenter() : _enemy.LiveCenter()) : null);
            }
            _lossAcc[u] = acc;
        }

        // ------------------------------------------------------------------
        // Korudan çıkan kol (yanlış tahminin bedeli)
        // ------------------------------------------------------------------
        private void TickFlank(float dt)
        {
            bool shouldSpawn = !_plan.GuessRight && _plan.Actual != BattlefieldPlan.Koru && _plan.Crossing != BattlefieldPlan.Koru;
            if (shouldSpawn && !_flankSpawned && _engageTime > 0f && _cmdTime > _engageTime + 14f && !_breakDone)
            {
                _flankSpawned = true;
                _flank.SetAllHidden(false);
                _flank.Teleport(new Vector3(-84f, 0f, 30f), 100f);
                Callout(BattlefieldHud.SpeakerAlp, "“Korudan! Korudan da çıkıyorlar, şehzadem!”", 3f, _alp, true);
                _audio.PlayAt("horn", new Vector3(-90f, 2f, 30f), 0.8f);
            }
            if (!_flankSpawned || _flank.Routing) return;

            if (_flank.Alive == 0)
            {
                _flank.Rout(new Vector3(-110f, 0f, 40f));
                return;
            }
            if (_flankTarget == null || _flankTarget.Routing || _flankTarget.Alive == 0)
            {
                _flankTarget = _archers.Alive > 0 && !_archers.Routing ? _archers : NearestOurUnit(_flank.LiveCenter(), 200f);
            }
            if (_flankTarget == null) return;
            Vector3 d = _flank.LiveCenter() - _flankTarget.LiveCenter();
            d.y = 0f;
            float dist = d.magnitude;
            if (Time.frameCount % 30 == 0) _flank.SetTarget(_flankTarget.LiveCenter() + (dist > 0.1f ? d / dist : Vector3.left) * 4.5f, 2.3f);
            if (dist < 10f)
            {
                float pressure = 0.55f * (1.25f - _plan.Quality * 0.5f);
                float floor = _breakDone ? 0.05f : 0.2f;
                _flankTarget.Morale = Mathf.Max(floor, _flankTarget.Morale - 0.009f * pressure * dt * (_flankTarget == _archers ? 1.5f : 1f));
                AccLoss(_flankTarget, 0.2f * pressure * dt);
                AccLoss(_flank, 0.15f * dt);
                _flankTarget.Engaged = 1f;
                _flank.Engaged = 1f;
                if (Once("flankHit")) Callout(BattlefieldHud.SpeakerAlp, "“Okçular sıkıştı! Birini gönderin, şehzadem!”", 3f, _alp);
            }
            // akıncı ya da sipahi üstlerine çökerse dağılırlar
            if (_flankEngagedBy > 0f)
            {
                _flankEngagedBy += dt;
                if (_flankEngagedBy > 5f) RoutFlank();
            }
        }

        private void RoutFlank()
        {
            if (_flank.Routing) return;
            _flank.Kill(Mathf.Max(2, _flank.Alive / 3), _flank.LiveCenter());
            _flank.Rout(new Vector3(-112f, 0f, 42f));
            Callout(BattlefieldHud.SpeakerAlp, "“Korudakiler dağıldı!”", 2.4f, _alp);
        }

        // ------------------------------------------------------------------
        // Emirler
        // ------------------------------------------------------------------
        private string OrdersText()
        {
            bool pad = GameInput.UsingGamepad;
            string k0 = pad ? "[Yukarı]" : "[1]", k1 = pad ? "[Sağ]" : "[2]", k2 = pad ? "[Aşağı]" : "[3]", k3 = pad ? "[Sol]" : "[4]";
            string s0 = Entry(k0 + " Okçular: ateş", _cool[0] > 0f || _archers.Alive == 0 || _archers.Routing);
            string s1 = _sipahiWithAlp ? "<color=#FFFFFF55>" + k1 + " Sipahi: Alp Ağa'yla</color>"
                : Entry(k1 + " Sipahi: hücum", _cool[1] > 0f || _sipahiCharging || _sipahi.Alive == 0);
            string s2 = Entry(k2 + " Azap: hattı tut", _cool[2] > 0f || _azap.Routing || _azap.Alive == 0);
            string s3 = Entry(k3 + (_akinciOut ? " Akıncı: geri çekil" : " Akıncı: kanattan dolan"), _cool[3] > 0f || _akinci.Alive == 0 || _breakDone);
            return s0 + "     " + s1 + "     " + s2 + "     " + s3;
        }

        private static string Entry(string text, bool dim)
        {
            return dim ? "<color=#FFFFFF55>" + text + "</color>" : text;
        }

        private void HandleOrders()
        {
            for (int i = 0; i < 4; i++)
            {
                if (GameInput.OptionPressed(i)) IssueOrder(i, false);
            }
        }

        private void IssueOrder(int i, bool byAlp)
        {
            if (!byAlp) _lastOrderTime = _cmdTime;
            switch (i)
            {
                case 0: OrderArchers(byAlp); break;
                case 1: OrderSipahi(); break;
                case 2: OrderAzap(); break;
                case 3: OrderAkinci(); break;
            }
        }

        private void Signal(Color c, TroopUnit u)
        {
            if (_herald != null && _herald.Flag != null)
            {
                _herald.Flag.Signal(c, 2.4f);
                _herald.SetArm(-95f);
                StartCoroutine(LowerArm(2.4f));
            }
            if (u != null && u.Banner != null) u.Banner.Dip();
            _audio.Play("kos", 0.55f);
        }

        private IEnumerator LowerArm(float t)
        {
            yield return new WaitForSeconds(t);
            if (_herald != null) _herald.SetArm(-40f);
        }

        private TroopUnit NearestEnemyTo(Vector3 p, float max)
        {
            TroopUnit best = null;
            float bd = max;
            TroopUnit[] list = { _enemy, _flank, _breach };
            for (int i = 0; i < list.Length; i++)
            {
                TroopUnit u = list[i];
                if (u.Routing || u.Alive == 0) continue;
                float d = Flat(u.LiveCenter(), p);
                if (d < bd) { bd = d; best = u; }
            }
            return best;
        }

        private void OrderArchers(bool byAlp)
        {
            if (_archers.Alive == 0 || _archers.Routing) return;
            if (_cool[0] > 0f)
            {
                if (!byAlp && Once("archCool" + Mathf.FloorToInt(_cmdTime / 10f))) Callout(BattlefieldHud.SpeakerHerald, "“Okçular yay geriyor, şehzadem.”", 2f, _herald);
                return;
            }
            Signal(ColArchers, _archers);
            TroopUnit target = NearestEnemyTo(_archers.LiveCenter(), 90f);
            if (target == null || _es == EnemyState.Waiting)
            {
                _cool[0] = 3f;
                Callout(BattlefieldHud.SpeakerAlp, "“Menzilde kimse yok, şehzadem. Oklar boşa gider.”", 2.8f, _alp);
                return;
            }
            _cool[0] = 7f;
            LaunchVolley(target);
        }

        private void OrderSipahi()
        {
            if (_sipahiWithAlp || _sipahi.Alive == 0) return;
            if (_cool[1] > 0f || _sipahiCharging)
            {
                if (Once("sipCool" + Mathf.FloorToInt(_cmdTime / 10f))) Callout(BattlefieldHud.SpeakerHerald, "“Sipahi atlarını topluyor, şehzadem.”", 2.2f, _herald);
                return;
            }
            TroopUnit target;
            if (_flankSpawned && !_flank.Routing && _flank.Alive > 0 && _es != EnemyState.Crossing) target = _flank;
            else target = _enemy;
            if (target == _enemy && (_es == EnemyState.Approach || _es == EnemyState.Waiting))
            {
                Callout(BattlefieldHud.SpeakerAlp, "“Irmağın öte yakasına mı, şehzadem? Su atları boğar. Bekleyelim.”", 3.4f, _alp);
                return;
            }
            Signal(ColSipahi, _sipahi);
            _audio.MehterCharge(8f);
            _sipahiTarget = target;
            _sipahiCharging = true;
            _sipahiImpact = false;
            _sipahiMelee = 0f;
            _cool[1] = 28f;
            _sipahi.FaceYawOverride = float.NaN;
        }

        private void TickSipahi(float dt)
        {
            if (!_sipahiCharging || _sipahiWithAlp) return;
            TroopUnit t = _sipahiTarget;
            if (t == null || t.Alive == 0 || t.Routing)
            {
                EndSipahiCharge();
                return;
            }
            if (!_sipahiImpact)
            {
                _sipahi.SetTarget(t.LiveCenter(), 9f);
                if (Flat(_sipahi.LiveCenter(), t.LiveCenter()) < 8f)
                {
                    _sipahiImpact = true;
                    _sipahiMelee = 5f;
                    _audio.PlayAt("hit", t.LiveCenter(), 1f);
                    if (t == _flank)
                    {
                        _flankEngagedBy = Mathf.Max(_flankEngagedBy, 4f);
                        AccLoss(_sipahi, 1f);
                        Callout(BattlefieldHud.SpeakerAlp, "“Sipahi korudakilerin üstüne çöktü!”", 2.6f, _alp);
                    }
                    else if (_es == EnemyState.Crossing || (_es == EnemyState.Landing && _esTime < 10f))
                    {
                        _em = Mathf.Max(0.05f, _em - 0.22f);
                        _enemy.Kill(10, _sipahi.LiveCenter());
                        AccLoss(_sipahi, 1f);
                        Callout(BattlefieldHud.SpeakerAlp, "“Tam vaktinde! Suda boğuşuyorlar!”", 2.8f, _alp);
                    }
                    else if (_es == EnemyState.Engaged)
                    {
                        _em = Mathf.Max(0.05f, _em - 0.15f);
                        _enemy.Kill(7, _sipahi.LiveCenter());
                        AccLoss(_sipahi, 2f);
                        Callout(BattlefieldHud.SpeakerAlp, "“Yandan vurdular! Azabın yükü hafifledi.”", 2.8f, _alp);
                    }
                    else
                    {
                        _em = Mathf.Max(0.05f, _em - 0.07f);
                        _enemy.Kill(3, _sipahi.LiveCenter());
                        AccLoss(_sipahi, 5f);
                        _sipahi.Morale = Mathf.Max(0.3f, _sipahi.Morale - 0.3f);
                        Callout(BattlefieldHud.SpeakerAlp, "“Mızrak duvarına çarptılar! Erkendi, şehzadem.”", 3f, _alp);
                    }
                }
            }
            else
            {
                _sipahiMelee -= dt;
                _sipahi.Engaged = 1f;
                _sipahi.SetTarget(t.LiveCenter() + (_sipahi.LiveCenter() - t.LiveCenter()).normalized * 3f, 2f);
                if (_sipahiMelee <= 0f) EndSipahiCharge();
            }
        }

        private void EndSipahiCharge()
        {
            _sipahiCharging = false;
            _sipahi.Engaged = 0f;
            if (_revealed) MarchToStation(_sipahi);
            else _sipahi.SetTarget(UnitSpot(_plan.Sipahi, new Vector3(-12f, 0f, -14f)), 5f);
        }

        private void OrderAzap()
        {
            if (_azap.Alive == 0 || _azap.Routing) return;
            if (_cool[2] > 0f) return;
            Signal(ColAzap, _azap);
            _holdTimer = 20f;
            _cool[2] = 25f;
            _azap.Morale = Mathf.Min(1f, _azap.Morale + 0.1f);
            if (_azap.Moving)
            {
                _azap.SetTarget(_azap.Target, 3.2f);
                Callout(BattlefieldHud.SpeakerAlp, "“Azap koşar adım!”", 2.2f, _alp);
            }
            else if (_es != EnemyState.Engaged || _engagedWith != _azap)
            {
                Callout(BattlefieldHud.SpeakerHerald, "“Azap kalkanları dikti, şehzadem.”", 2.4f, _herald);
            }
            else
            {
                Callout(BattlefieldHud.SpeakerAlp, "“Tutuyorlar! Ayak diremişler!”", 2.4f, _alp);
            }
        }

        private void OrderAkinci()
        {
            if (_akinci.Alive == 0 || _breakDone) return;
            if (_cool[3] > 0f) return;
            if (_akinciOut)
            {
                Signal(ColAkinci, _akinci);
                _akinciOut = false;
                _akinciTarget = null;
                _cool[3] = 6f;
                if (_revealed) MarchToStation(_akinci, 1.4f);
                else _akinci.SetTarget(UnitSpot(_plan.Akinci, new Vector3(12f, 0f, -14f)), 6f);
                Callout(BattlefieldHud.SpeakerTurgut, "“Geri çekiliyoruz!”", 2f, _turgut);
                return;
            }
            if (_breakDone) return;
            TroopUnit target;
            if (_flankSpawned && !_flank.Routing && _flank.Alive > 0) target = _flank;
            else target = _enemy;
            if (target == _enemy && (_es == EnemyState.Approach || _es == EnemyState.Waiting))
            {
                Callout(BattlefieldHud.SpeakerTurgut, "“Irmağın öte yanına mı, şehzadem? Bir emredin, geçeriz… ama erken.”", 3.4f, _turgut);
                _cool[3] = 3f;
                return;
            }
            Signal(ColAkinci, _akinci);
            _audio.MehterCharge(8f);
            _akinciOut = true;
            _akinciArrived = false;
            _akinciTarget = target;
            _cool[3] = 6f;
            _akinci.FaceYawOverride = float.NaN;
        }

        private void TickAkinci(float dt)
        {
            if (!_akinciOut || _akinciTarget == null || _breakDone) return;
            TroopUnit t = _akinciTarget;
            if (t.Alive == 0 || t.Routing)
            {
                if (t == _flank && _flankSpawned) { _akinciTarget = _enemy; _akinciArrived = false; return; }
                return;
            }
            Vector3 flankPos = t.LiveCenter() - _sideIn * 12f + _toUs * 2f;
            if (t == _flank) flankPos = t.LiveCenter() + new Vector3(0f, 0f, 10f);
            if (Time.frameCount % 20 == 0) _akinci.SetTarget(flankPos, _akinciArrived ? 2.5f : 8f);
            _akinci.FaceTowards(t.LiveCenter());
            if (!_akinciArrived && Flat(_akinci.LiveCenter(), flankPos) < 7f)
            {
                _akinciArrived = true;
                if (t == _flank)
                {
                    _flankEngagedBy = Mathf.Max(_flankEngagedBy, 0.01f);
                    Callout(BattlefieldHud.SpeakerTurgut, "“Korudakileri biz alırız, şehzadem!”", 2.6f, _turgut);
                }
                else if (_es == EnemyState.Engaged)
                {
                    _em = Mathf.Max(0.05f, _em - 0.18f);
                    _enemy.Kill(6, _akinci.LiveCenter());
                    AccLoss(_akinci, 1f);
                    Callout(BattlefieldHud.SpeakerTurgut, "“Kanattan girdik, şehzadem!”", 2.4f, _turgut);
                }
                else if (_es == EnemyState.Crossing)
                {
                    _em = Mathf.Max(0.05f, _em - 0.08f);
                    _enemy.Kill(3, _akinci.LiveCenter());
                    AccLoss(_akinci, 2f);
                    Callout(BattlefieldHud.SpeakerTurgut, "“Kıyıdan ok yağdırıyoruz!”", 2.4f, _turgut);
                }
                else
                {
                    _em = Mathf.Max(0.05f, _em - 0.05f);
                    AccLoss(_akinci, 4f);
                    _akinci.Morale = Mathf.Max(0.3f, _akinci.Morale - 0.25f);
                    Callout(BattlefieldHud.SpeakerTurgut, "“Erken saldık, şehzadem! Saflarını bozamadık!”", 3f, _turgut);
                }
            }
            if (_akinciArrived)
            {
                _akinci.Engaged = 0.6f;
                if (t == _enemy)
                {
                    _em = Mathf.Max(0.05f, _em - 0.003f * dt);
                    AccLoss(_akinci, 0.05f * dt);
                }
            }
        }

        // ------------------------------------------------------------------
        // Ok yağmuru (görsel + etki inişte)
        // ------------------------------------------------------------------
        private class Volley
        {
            public Vector3[] From;
            public Vector3[] To;
            public float[] Delay;
            public float Time;
            public float Flight = 2.2f;
            public TroopUnit Target;
            public bool Applied;
        }

        private readonly List<Volley> _volleys = new List<Volley>();
        private Mesh _arrowMesh;
        private RenderParams _arrowRp;
        private Matrix4x4[] _arrowMatrices;

        private void LaunchVolley(TroopUnit target)
        {
            if (_arrowMesh == null)
            {
                LowPolyBuilder b = new LowPolyBuilder(1);
                b.Box(0, Vector3.zero, new Vector3(0.035f, 0.035f, 0.85f));
                _arrowMesh = b.Build("BF_Arrow");
                _arrowRp = new RenderParams(BattlefieldMaterials.Get(new Color(0.25f, 0.18f, 0.10f)));
                _arrowRp.shadowCastingMode = ShadowCastingMode.Off;
                _arrowRp.worldBounds = new Bounds(Vector3.zero, Vector3.one * 800f);
                _arrowMatrices = new Matrix4x4[400];
            }
            const int n = 34;
            Volley v = new Volley { From = new Vector3[n], To = new Vector3[n], Delay = new float[n], Target = target };
            List<Soldier> shooters = new List<Soldier>();
            for (int i = 0; i < _archers.S.Length; i++) if (!_archers.S[i].Dead) shooters.Add(_archers.S[i]);
            Vector3 tc = target.LiveCenter();
            float spread = 7f;
            for (int i = 0; i < n; i++)
            {
                Soldier s = shooters.Count > 0 ? shooters[i % shooters.Count] : null;
                v.From[i] = (s != null ? s.Pos : _archers.Center) + Vector3.up * 1.5f;
                Vector2 r = Random.insideUnitCircle * spread;
                v.To[i] = BattlefieldWorld.Ground(tc.x + r.x, tc.z + r.y);
                if (BattlefieldWorld.WaterDepth(v.To[i].x, v.To[i].z) > 0f) v.To[i].y = BattlefieldWorld.WaterLevel;
                v.Delay[i] = Random.Range(0f, 0.45f);
            }
            float dist = Flat(_archers.LiveCenter(), tc);
            v.Flight = Mathf.Lerp(1.6f, 2.8f, Mathf.InverseLerp(20f, 90f, dist));
            _volleys.Add(v);
            _audio.Play("volley", 0.55f);
        }

        private void TickVolleys(float dt)
        {
            for (int k = _volleys.Count - 1; k >= 0; k--)
            {
                Volley v = _volleys[k];
                v.Time += dt;
                if (!v.Applied && v.Time >= v.Flight + 0.2f)
                {
                    v.Applied = true;
                    ApplyVolley(v.Target);
                }
                if (v.Time > v.Flight + 5f) _volleys.RemoveAt(k);
            }
        }

        private void ApplyVolley(TroopUnit t)
        {
            if (t == null || t.Alive == 0) return;
            if (t == _flank)
            {
                _flank.Kill(3, null);
                _flankVolleyHits++;
                if (_flankVolleyHits >= 2) RoutFlank();
                return;
            }
            float mul = 1f;
            string line = null;
            if (_es == EnemyState.Crossing) { mul = 2.2f; line = "“Suya düşüyorlar! Bir daha, şehzadem!”"; }
            else if (_es == EnemyState.Landing && _esTime < 8f) { mul = 1.5f; line = "“Kıyıda yakaladık!”"; }
            else if (_es == EnemyState.Engaged) { mul = 0.6f; line = "“Dikkat, şehzadem — kendi azabımız da orada.”"; }
            else if (_es == EnemyState.Approach) { mul = 0.7f; line = "“Uzaktan ancak sıyırdık.”"; }
            _em = Mathf.Max(0.05f, _em - 0.06f * mul);
            t.Kill(Mathf.RoundToInt(3f * mul), null);
            if (_es == EnemyState.Engaged && _engagedWith != null) AccLoss(_engagedWith, 0.6f);
            if (line != null && Once("volley_" + _es + "_" + Mathf.FloorToInt(_cmdTime / 20f))) Callout(BattlefieldHud.SpeakerAlp, line, 2.6f, _alp);
        }

        private void RenderVolleys()
        {
            if (_volleys.Count == 0 || _arrowMesh == null) return;
            int n = 0;
            for (int k = 0; k < _volleys.Count; k++)
            {
                Volley v = _volleys[k];
                for (int i = 0; i < v.From.Length && n < _arrowMatrices.Length; i++)
                {
                    float t = (v.Time - v.Delay[i]) / v.Flight;
                    if (t <= 0f) continue;
                    t = Mathf.Min(t, 1f);
                    float arc = Mathf.Lerp(10f, 18f, Mathf.InverseLerp(20f, 90f, Flat(v.From[i], v.To[i])));
                    Vector3 p = Vector3.Lerp(v.From[i], v.To[i], t) + Vector3.up * (4f * arc * t * (1f - t));
                    float t2 = Mathf.Min(1f, t + 0.02f);
                    Vector3 p2 = Vector3.Lerp(v.From[i], v.To[i], t2) + Vector3.up * (4f * arc * t2 * (1f - t2));
                    Vector3 dir = t < 1f ? (p2 - p) : (v.To[i] - v.From[i]).normalized * 0.3f + Vector3.down;
                    if (dir.sqrMagnitude < 1e-6f) dir = Vector3.down;
                    Vector3 pos = t < 1f ? p : v.To[i] + Vector3.up * 0.3f;
                    _arrowMatrices[n++] = Matrix4x4.TRS(pos, Quaternion.LookRotation(dir.normalized), Vector3.one);
                }
            }
            if (n > 0) Graphics.RenderMeshInstanced(_arrowRp, _arrowMesh, 0, _arrowMatrices, n, 0);
        }

        // ------------------------------------------------------------------
        // Evre 3: hat yarılır
        // ------------------------------------------------------------------
        private IEnumerator BreakPhase()
        {
            _breakDone = true;
            _ordersEnabled = false;
            _hud.SetOrders(null);
            _callouts.Clear();

            // yarılma yeri: akıncı dışarıdaysa onların olduğu yer; değilse ön hattın dış kanadı
            Vector3 lineCenter = _azap.Alive > 0 ? _azap.LiveCenter() : Station(_azap);
            _bp = _akinciOut ? _akinci.LiveCenter() : lineCenter - _sideIn * 9f - _toUs * 2f;
            _bp = BattlefieldWorld.Ground(_bp);
            float q = _plan.Quality;

            // azap dağılır
            _azap.Kill(Mathf.RoundToInt(6f * (1.3f - q * 0.6f)), lineCenter);
            _azap.Morale = 0.08f;
            _azap.Rout(lineCenter + _toUs * 32f);
            _holdTimer = 0f;

            // Turgut boşluğa dalar ve kuşatılır
            _akinciOut = true;
            _akinciTarget = null;
            _akinci.SetTarget(_bp, 8f);
            _akinci.Engaged = 1f;
            _turgutSpeed = 8f;

            // yarma kolu
            _breach.SetAllHidden(false);
            _breach.Teleport(_bp - _toUs * 14f, StoryYaw(_toUs));
            int bn = _breach.S.Length;
            for (int i = 0; i < bn; i++)
            {
                float a = i / (float)bn * Mathf.PI * 2f;
                float r = 6.5f + (i % 3) * 1.4f;
                _breach.S[i].HasOverride = true;
                _breach.S[i].Override = BattlefieldWorld.Ground(_bp.x + Mathf.Cos(a) * r, _bp.z + Mathf.Sin(a) * r);
            }
            _breach.Engaged = 1f;
            _enemy.SetTarget(_bp - _toUs * 9f, 1.6f);
            _engagedWith = _akinci;
            _es = EnemyState.Engaged;
            _akinciLossRate = 0.22f * (1.25f - q * 0.5f);

            _audio.SetDin(0.7f);
            _audio.MoveDin(_bp);
            _audio.PlayAt("horn", _bp + Vector3.up * 2f, 1f);
            Callout(BattlefieldHud.SpeakerAlp, "“Azap dağıldı! Hat yarıldı!”", 2.6f, _alp, true);
            Callout(BattlefieldHud.SpeakerAlp, "“Turgut… Turgut'u kuşattılar!”", 2.8f, _alp);
            ObjectiveHUD.Set("Hat yarıldı", "Turgut'un akıncıları kuşatıldı.");
            yield return new WaitForSeconds(4.6f);

            // 2026-12-05: baba önce kendisi atılır (Alp Ağa babaya "Beyim", oğluna "Şehzadem" der)
            yield return FatherChargesRoutine();

            _alp.FacePoint(_rider.transform.position);
            _callouts.Clear();
            ShowLine(BattlefieldHud.SpeakerAlp, "“Şehzadem, kalın burada!”", 3.2f);
            _alp.Talk(2.5f);
            FeltTalk(_alp, 2.5f);
            _audio.SetHeart(0.5f);
            yield return LineWait(1.2f);

            ObjectiveHUD.Set("Karar senin", "Babanın ardından sür ya da tepede kal.");
            float waited = 0f;
            bool decided = false;
            bool lalaSaid = false;
            _rider.inputLocked = false;
            while (!decided)
            {
                if (!MissionBriefing.IsOpen) waited += Time.deltaTime;
                _hud.SetPrompt(GameInput.Hint("[W] Babanın ardından sür     •     [E] Tepede kal", "[Sol çubuk ileri] Babanın ardından sür     •     [X] Tepede kal"));
                if (!MissionBriefing.BlocksInput)
                {
                    if (GameInput.Move.y > 0.5f) { _charged = true; decided = true; }
                    else if (GameInput.InteractPressed) { _stayed = true; decided = true; }
                }
                if (!decided && waited >= 20f && !lalaSaid)
                {
                    lalaSaid = true;
                    _hud.SetPrompt(null);
                    _lala.FacePoint(_rider.transform.position);
                    yield return SayWait(BattlefieldHud.SpeakerLala, "“Baban gitti, şehzadem.”", 2.8f, _lala, 0.4f);
                    _charged = true;
                    decided = true;
                    _rider.minimumGait = 1; // at kendiliğinden yokuşa iner
                }
                yield return null;
            }
            _hud.SetPrompt(null);
            _audio.SetHeart(0f);
        }

        /// <summary>Hat yarıldıktan sonra kuşatılanların kaybı ve yardıma gelenlerin yarma koluna verdirdiği kayıp.</summary>
        private void TickBreakAftermathLosses(float dt)
        {
            if (!_breakDone || _es == EnemyState.Broken) return;
            if (_akinci.Alive > 4) AccLoss(_akinci, _akinciLossRate * dt);
            _akinci.Engaged = 1f;
            if (_breachKillRate > 0f) AccLoss(_breach, _breachKillRate * dt);
        }

        // ------------------------------------------------------------------
        // Tepede kal
        // ------------------------------------------------------------------
        private IEnumerator StayPhase()
        {
            _stayed = true;
            _ordersEnabled = true;
            _sipahiWithAlp = true;
            _sipahiCharging = false;
            yield return SayWait(BattlefieldHud.SpeakerAlp, "“Beyin ardından ben inerim. Sipahi, ardımdan!”", 3f, _alp);
            Vector3 approach = _bp + _toUs * 6f;
            _alp.RidePath(new[] { BattlefieldWorld.CommandSpot + new Vector3(-4f, 0f, 12f), approach }, 8.5f);
            _sipahi.SetTarget(_bp, 7f);
            _sipahi.FaceYawOverride = float.NaN;
            _audio.MehterCharge(30f);
            ObjectiveHUD.Set("Tepede kal", "Alp Ağa sipahiyle Turgut'a iniyor. Emir vermeye devam et.");
            _hud.SetControls(GameInput.Hint("1-4: Emir  •  Fare: Bak  •  Sağ tık: Dikkatle bak  •  Tab: Çıkış",
                "Yön tuşları: Emir  •  Sağ çubuk: Bak  •  LT: Dikkatle bak  •  View: Çıkış"));

            float t = 0f;
            bool arrived = false;
            while (t < 34f)
            {
                if (!MissionBriefing.IsOpen) t += Time.deltaTime;
                if (!arrived && Flat(_sipahi.LiveCenter(), _bp) < 11f)
                {
                    arrived = true;
                    _breachKillRate = 0.55f;
                    _sipahi.Engaged = 1f;
                    Callout(BattlefieldHud.SpeakerHerald, "“Alp Ağa yetişti, şehzadem!”", 2.4f, _herald);
                }
                if (arrived) AccLoss(_sipahi, 0.07f * Time.deltaTime);
                yield return null;
            }
            _ordersEnabled = false;
            _hud.SetOrders(null);
            _sipahi.Kill(2, _bp);
            Rescue(); // baba da burada düşer (FatherFalls)
            _callouts.Clear();
            yield return SayWait(BattlefieldHud.SpeakerHerald, "“Alp Ağa Turgut'u çıkardı! Düşman ırmağa dönüyor!”", 3.6f, _herald, 0.9f);
            // babanın atı boş döner
            yield return FatherHorseReturnsRoutine();
            _hud.FadeTo(1f, 2.5f);
            yield return new WaitForSeconds(2.8f);
        }

        /// <summary>Düşman bozulur: bütün kollar ırmağın ötesine kaçar.</summary>
        private void Rescue()
        {
            _es = EnemyState.Broken;
            _breachKillRate = 0f;
            TroopUnit[] enemies = { _enemy, _enemyCav, _flank, _breach, _stragglers };
            for (int i = 0; i < enemies.Length; i++)
            {
                TroopUnit u = enemies[i];
                u.ClearOverrides();
                if (u.Alive == 0) continue;
                Vector3 c = u.LiveCenter();
                u.Rout(BattlefieldWorld.Ground(c.x * 0.6f, BattlefieldWorld.RiverZ(c.x) + 26f));
                u.Yaw = 0f;
            }
            _akinci.Engaged = 0f;
            _audio.SetDin(0.2f);
            _audio.StopMehterCharge();
            _audio.SetMehter(0.32f);
            FatherFalls();
        }

    }
}
