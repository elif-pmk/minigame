using System.Collections;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Hücum (kısa atlı çarpışma, 60-90 sn): beyin atı tepeden iner; W tırıs, Shift dörtnal, fare/A-D yön. Yandan geçen
    /// düşmanlara sol tıkla kılıç savrulur (savuruşun ortası isabet anıdır; menzil cömert, ıskalar önemsiz; üst üste
    /// ıskalayınca menzil büyür). Düşmanlar yaklaşınca atın iki yanına yanaşır, vurursa yalnızca sarsıntı (ölüm yok).
    /// Sipahi ve muhafızlar birkaç saniye sonra arkadan gelir. Turgut'a yetişip biraz çarpışınca (ya da en geç 85 sn'de)
    /// düşman bozulur. Oyuncu yönünü kaybederse at Turgut'a doğru hafifçe çekilir; hiç sürmezse kendisi tırısa kalkar.
    /// 2026-12-05: baba önden inmiştir; düşman bozulduğu anda baba düşer ("Bey düştü!"), at onun yanına yürür, ekran kararır.
    /// Hücum boyunca sol tık kılıçtır: DialogueInput.Suppressed = true (düşman bozulunca false; sonraki satırlar tıkla geçer).
    /// </summary>
    public partial class BattlefieldManager
    {
        private bool _chargeActive;
        private float _chargeTime;
        private float _nearTimer;
        private int _playerHits;
        private int _missStreak;
        private bool _rescued;
        private float _noForwardTime;
        private bool _alliesSent;
        private readonly Dictionary<Soldier, Vector3> _home = new Dictionary<Soldier, Vector3>();
        private readonly List<Soldier> _hitCandidates = new List<Soldier>();

        private IEnumerator ChargePhase()
        {
            _ordersEnabled = false;
            _hud.SetOrders(null);
            _rider.lookOnly = false;
            _rider.allowZoom = false;
            _rider.inputLocked = false;
            _rider.AssistTarget = _bp;
            _rider.AssistWeight = 0.15f;
            _sword.Show(true);
            _hud.SetDot(true);
            _audio.MehterCharge(999f);
            _audio.SetDin(0.85f);
            _audio.Play("kos", 0.9f);
            DialogueInput.Suppressed = true; // sol tık = kılıç
            ObjectiveHUD.Set("Babanın ardından", "Yokuş aşağı sür; baban Turgut'a indi. Yanından geçenlere kılıç savur.");
            _hud.SetControls(GameInput.Hint("W: Sür  •  Shift: Dörtnal  •  Fare / A-D: Yön  •  Sol tık: Kılıç  •  Tab: Çıkış",
                "Sol çubuk: Sür  •  B / L3: Dörtnal  •  Sağ çubuk: Yön  •  RT: Kılıç  •  View: Çıkış"));
            Callout(BattlefieldHud.SpeakerAlp, "“Şehzadem—! …Ya Allah! Ardından!”", 2.8f, _alp, true);

            // yarma kolunun halkadaki yerleri + yol üstündeki dağınık düşmanlar
            _home.Clear();
            for (int i = 0; i < _breach.S.Length; i++) _home[_breach.S[i]] = _breach.S[i].Override;
            Vector3 start = _rider.transform.position;
            Vector3 dir = _bp - start;
            dir.y = 0f;
            Vector3 right = Vector3.Cross(Vector3.up, dir.normalized);
            _stragglers.SetAllHidden(false);
            _stragglers.Teleport(Vector3.Lerp(start, _bp, 0.7f), StoryYaw(-dir));
            for (int i = 0; i < _stragglers.S.Length; i++)
            {
                float t = 0.48f + 0.045f * i;
                float side = (i % 2 == 0 ? 1f : -1f) * (2.6f + (i % 3) * 1.1f);
                Vector3 p = BattlefieldWorld.Ground(Vector3.Lerp(start, _bp, t) + right * side);
                Soldier s = _stragglers.S[i];
                s.Pos = p;
                s.HasOverride = true;
                s.Override = p;
                s.Yaw = StoryYaw(start - p);
                _home[s] = p;
            }

            _chargeActive = true;
            _chargeTime = 0f;
            while (!_rescued) yield return null;
            DialogueInput.Suppressed = false; // kılıç bitti; satırlar tıkla geçer

            yield return new WaitForSeconds(1.0f);
            _turgut.FacePoint(_rider.transform.position);
            _callouts.Clear();
            yield return SayWait(BattlefieldHud.SpeakerTurgut, "“Şehzadem! …Siz de mi geldiniz?”", 2.8f, _turgut, 0.5f);

            // baba düşmüştür (Rescue → FatherFalls); at onun yanına yürür, kılıç iner
            _rider.minimumGait = 0;
            _rider.AssistWeight = 0f;
            _rider.AutoSpeed = 1.6f;
            Vector3 toFather = _father != null ? _father.FallenPosition - _rider.transform.position : _rider.Forward * 5f;
            toFather.y = 0f;
            _rider.AutoTarget = _father != null && toFather.magnitude > 3f
                ? _father.FallenPosition - toFather.normalized * 2.5f
                : _rider.transform.position + _rider.Forward * 3f;
            _sword.Show(false);
            _hud.SetDot(false);
            _hud.SetControls("");
            ObjectiveHUD.Hide();
            _callouts.Clear();
            yield return SayWait(BattlefieldHud.SpeakerSoldier, "“Bey! …Bey düştü!”", 2.6f, null, 0.8f);
            _audio.SetDin(0.05f);
            yield return SayWait(BattlefieldHud.SpeakerThoughtPrince, "“Baba.”", 2.4f, null, 0.6f);
            _hud.FadeTo(1f, 2.5f);
            yield return new WaitForSeconds(2.8f);
            _chargeActive = false;
        }

        private void ChargeTick(float dt)
        {
            _chargeTime += dt;
            Vector3 hp = _rider.transform.position;
            float dBp = Flat(hp, _bp);

            // kimse takılmasın: sürmezse at tırısa kalkar, yönünü kaybederse Turgut'a çekilir
            if (!_rescued)
            {
                if (_rider.ForwardHeld)
                {
                    _noForwardTime = 0f;
                    _rider.minimumGait = 0;
                }
                else _noForwardTime += dt;
                if (_noForwardTime > 3f && dBp > 12f) _rider.minimumGait = 1;
                else if (dBp <= 12f && !_rider.ForwardHeld) _rider.minimumGait = 0;
                float lost = _chargeTime > 18f && dBp > 15f ? Mathf.Clamp01((_chargeTime - 18f) / 12f) * 0.8f : 0f;
                _rider.AssistWeight = Mathf.Max(0.15f, Mathf.Max(lost, _noForwardTime > 3f ? 0.8f : 0f));
                _rider.AssistTarget = _bp;
            }

            // arkadan gelenler
            if (!_alliesSent && _chargeTime > 2.5f)
            {
                _alliesSent = true;
                _sipahi.FaceYawOverride = float.NaN;
                _sipahiCharging = false;
                _sipahi.SetTarget(_bp, 7.5f);
                _guards.SetTarget(_bp + _toUs * 4f, 8f);
                _alp.RidePath(new[] { BattlefieldWorld.CommandSpot + new Vector3(-3f, 0f, 14f), _bp + _toUs * 6f + _sideIn * 3f }, 9f);
            }
            if (_alliesSent && _breachKillRate <= 0f && !_rescued && Flat(_sipahi.LiveCenter(), _bp) < 12f && _chargeTime > 10f)
            {
                _breachKillRate = 0.5f;
                _sipahi.Engaged = 1f;
            }

            if (dBp < 13f)
            {
                _nearTimer += dt;
                if (Once("arriveTurgut")) Callout(BattlefieldHud.SpeakerTurgut, "“Şehzadem?!”", 1.6f, _turgut, true);

            }

            if (!_rescued) EnemiesReactToHero(dt, hp);

            if (!_rescued && ((_nearTimer >= 6f && _playerHits >= 2) || _nearTimer >= 12f || _chargeTime >= 85f))
            {
                _rescued = true;
                Rescue();
                for (int i = 0; i < _breach.S.Length; i++) _breach.S[i].HasOverride = false;
                for (int i = 0; i < _stragglers.S.Length; i++) _stragglers.S[i].HasOverride = false;
            }
        }

        private void EnemiesReactToHero(float dt, Vector3 hp)
        {
            Vector3 fwd = _rider.Forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            TroopUnit[] list = { _breach, _stragglers, _enemy, _flank };
            for (int u = 0; u < list.Length; u++)
            {
                TroopUnit unit = list[u];
                if (unit.Routing) continue;
                for (int i = 0; i < unit.S.Length; i++)
                {
                    Soldier s = unit.S[i];
                    if (s.Dead || s.Hidden) continue;
                    float dx = s.Pos.x - hp.x, dz = s.Pos.z - hp.z;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d < 14f)
                    {
                        // atın yanına yanaş (önden değil, yandan geçsinler)
                        float side = Mathf.Sign(dx * right.x + dz * right.z);
                        if (side == 0f) side = 1f;
                        Vector3 target = hp + fwd * Mathf.Min(d * 0.5f, 5f) + right * side * 2.3f;
                        s.HasOverride = true;
                        s.Override = BattlefieldWorld.Ground(target);
                        s.Yaw = StoryYaw(hp - s.Pos);
                        if (d < 2.4f && s.StrikeCooldown <= 0f)
                        {
                            s.StrikeCooldown = 2.4f + Random.value;
                            s.Lunge = 1f;
                            _rider.Shake(0.45f);
                            _rider.Kick(-1.2f, Random.Range(-1.5f, 1.5f));
                            _rider.SpeedMultiplier = 0.7f;
                            _audio.Play("hit", 0.3f);
                        }
                    }
                    else if (d > 18f && s.HasOverride)
                    {
                        Vector3 home;
                        if (_home.TryGetValue(s, out home)) s.Override = home;
                        else s.HasOverride = false;
                    }
                }
            }
        }

        private void OnSwordStrike(int dir)
        {
            if (!_chargeActive) return;
            _audio.Play("swing", 0.75f);
            Vector3 hp = _rider.transform.position;
            Vector3 look = _rider.LookForward;
            float reach = _missStreak >= 4 ? 4.7f : 3.9f;
            _hitCandidates.Clear();
            TroopUnit[] list = { _breach, _stragglers, _enemy, _flank };
            for (int u = 0; u < list.Length; u++) list[u].Collect(hp, reach, _hitCandidates);
            _hitCandidates.Sort((a, b) => Flat(a.Pos, hp).CompareTo(Flat(b.Pos, hp)));
            int hits = 0;
            for (int i = 0; i < _hitCandidates.Count && hits < 2; i++)
            {
                Soldier s = _hitCandidates[i];
                Vector3 to = s.Pos - hp;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f && Vector3.Angle(look, to) > 115f) continue;
                s.Dead = true;
                s.HasOverride = false;
                hits++;
            }
            if (hits > 0)
            {
                _playerHits += hits;
                _missStreak = 0;
                _rider.Kick(1.4f, -dir * 3.2f);
                _rider.Shake(0.25f);
                _rider.SpeedMultiplier = 0.85f;
                _audio.Play("hit", 0.9f);
                _em = Mathf.Max(0.05f, _em - 0.01f * hits);
            }
            else
            {
                _missStreak++;
            }
        }

        private void HandleSwordInput()
        {
            if (!_chargeActive || _rescued || MissionBriefing.BlocksInput) return;
            if (GameInput.AttackPressed) _sword.TrySwing();
        }
    }
}
