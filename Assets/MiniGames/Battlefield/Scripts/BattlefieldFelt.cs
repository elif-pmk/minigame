using System.Collections.Generic;
using MiniGames.DivanCall;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Keçe karakterler (2D rig) — Cenk Meydanı. Yer tutucuların (BattlefieldRider atlıları, savaş sonrası yaya DivanFigure'lar)
    /// 3D görselleri gizlenir, mantık/yol/collider aynen çalışır.
    ///  - Atlı: at → 2D at (AttachAnimal gibi: kameraya döner, başı atın gittiği yöne bakar); binici → ayrı 2D insan, eyerin
    ///    üstünde, bacakları atın yanına sarkar (Lala oturan rig'le). Binicinin sprite'ları atın önünde çizilir (SortingGroup +1).
    ///  - Baba attan düşünce rig kameraya dönmeyi bırakır ve düşen gövdeyle birlikte yere yatar.
    ///  - Bölük askerleri (TroopUnit) GPU instancing ile çizilir, GameObject'leri yok: dokunulmadı.
    /// </summary>
    public partial class BattlefieldManager
    {
        private class FeltRider
        {
            public BattlefieldRider Rider;
            public FeltCharacterView Human;
            public FeltCharacterView Horse;
            public FeltRiderSeat Seat;
            public float TalkUntil;
            public bool FallHandled;
        }

        private class FeltFoot
        {
            public DivanFigure Figure;
            public FeltCharacterView View;
            public float BaseY;
            public float TalkUntil;
        }

        private readonly Dictionary<BattlefieldRider, FeltRider> _feltRiders = new Dictionary<BattlefieldRider, FeltRider>();
        private readonly Dictionary<DivanFigure, FeltFoot> _feltFoot = new Dictionary<DivanFigure, FeltFoot>();
        private float _feltBrightness = -1f;
        private BattlefieldRider _calloutWho;

        // Atın kulak ucu ~2.2 m (3D yer tutucu); binici kökü eyer hizasında (Visual/Rider), başının üstü kökten ~1.05 m.
        private const float FeltHorseHeadTop = 2.2f;
        private const float FeltRiderHeadTop = 1.05f;
        private const float FeltRiderFeet = -0.62f;   // ayakta rig: bacaklar atın böğrüne sarkar

        /// <summary>Atlı figüre 2D at + 2D binici takar (riderless: yalnızca at).</summary>
        private void AttachFeltRider(BattlefieldRider r, FeltCharacterId human, FeltCharacterId horse)
        {
            if (r == null) return;
            FeltRider e = new FeltRider { Rider = r };
            Transform riderRoot = r.transform.Find("Visual/Rider");

            // At: binici kökü atın çocuğu olduğu için at rig'i onu gizlemesin (binici kendi rig'iyle gizlenir).
            e.Horse = FeltCharacters.Attach(r.transform, horse, FeltHorseHeadTop, 0f, true, riderRoot);
            if (e.Horse != null) e.Horse.headFollowsHost = true;

            if (riderRoot != null)
            {
                // sancak / ak bayrak oyunda işaret verir: görünür kalsın
                Transform flag = r.Flag != null ? r.Flag.transform : null;
                if (human == FeltCharacterId.Lala)
                    e.Human = FeltCharacters.Attach(riderRoot, FeltCharacterId.Lala, FeltRiderHeadTop, 0.02f, true, flag);  // oturan rig
                else
                    e.Human = FeltCharacters.Attach(riderRoot, human, FeltRiderHeadTop, FeltRiderFeet, true, flag);
                if (e.Human != null)
                {
                    e.Human.autoWalk = false;   // at yürürken binici adım atmasın
                    SortingGroup sg = e.Human.GetComponent<SortingGroup>();
                    if (sg != null) sg.sortingOrder += 1;
                    // ata binmiş görünsün: atın arkasında kalan bacak gizlenir, kalan bacak eyerin ortasından üzengiye iner
                    e.Seat = FeltRiderSeat.Seat(e.Human, e.Horse);
                }
            }
            if (_feltBrightness > 0f)
            {
                if (e.Human != null) e.Human.SetBrightness(_feltBrightness);
                if (e.Horse != null) e.Horse.SetBrightness(_feltBrightness);
            }
            _feltRiders[r] = e;
        }

        /// <summary>Yaya DivanFigure'a keçe rig (oturunca rig, figürün çöküşü kadar iner; bacaklar zeminin altında kalır).</summary>
        private void AttachFeltFoot(DivanFigure f, FeltCharacterId id)
        {
            if (f == null) return;
            FeltCharacterView v = FeltCharacters.Attach(f.transform, id, f.Height);
            if (v == null) return;
            FeltFoot e = new FeltFoot { Figure = f, View = v, BaseY = v.transform.localPosition.y };
            if (_feltBrightness > 0f) v.SetBrightness(_feltBrightness);
            _feltFoot[f] = e;
            ApplyFeltSeat(e);
        }

        private void FeltTalk(BattlefieldRider r, float seconds)
        {
            FeltRider e;
            if (r != null && _feltRiders.TryGetValue(r, out e)) e.TalkUntil = Mathf.Max(e.TalkUntil, Time.time + seconds);
        }

        private void FeltStopTalk(BattlefieldRider r)
        {
            FeltRider e;
            if (r != null && _feltRiders.TryGetValue(r, out e)) e.TalkUntil = 0f;
        }

        private void FeltTalk(DivanFigure f, float seconds)
        {
            FeltFoot e;
            if (f != null && _feltFoot.TryGetValue(f, out e)) e.TalkUntil = Mathf.Max(e.TalkUntil, Time.time + seconds);
        }

        private void FeltStopTalk(DivanFigure f)
        {
            FeltFoot e;
            if (f != null && _feltFoot.TryGetValue(f, out e)) e.TalkUntil = 0f;
        }

        private void UpdateFelt()
        {
            // Işıksız sprite'lar şafakta parlamasın: şafak loş, sabaha doğru açılır; savaş sonrası dumanlı kuşluk.
            float bright = _inAftermath ? 0.86f : Mathf.Lerp(0.7f, 0.9f, Mathf.Clamp01(_todT));
            bool changed = Mathf.Abs(bright - _feltBrightness) > 0.005f;
            if (changed) _feltBrightness = bright;
            float now = Time.time;

            foreach (FeltRider e in _feltRiders.Values)
            {
                if (e.Rider == null) continue;
                if (changed)
                {
                    if (e.Human != null) e.Human.SetBrightness(bright);
                    if (e.Horse != null) e.Horse.SetBrightness(bright);
                }
                if (e.Human == null) continue;
                e.Human.SetTalking(now < e.TalkUntil);
                if (!e.FallHandled && e.Rider.Fallen)
                {
                    // düşen gövdeyle birlikte yere yatar (kameraya dönmez)
                    e.FallHandled = true;
                    e.TalkUntil = 0f;
                    if (e.Seat != null) e.Seat.enabled = false;   // yere düşen binici iki bacağıyla yatar
                    e.Human.billboard = false;
                    e.Human.transform.localRotation = Quaternion.identity;
                }
            }

            foreach (FeltFoot e in _feltFoot.Values)
            {
                if (e.View == null || e.Figure == null) continue;
                if (changed) e.View.SetBrightness(bright);
                e.View.SetTalking(now < e.TalkUntil);
                ApplyFeltSeat(e);
            }
        }

        /// <summary>DivanFigure oturunca görseli boyunun ~0.46'sı kadar iner; aynı çöküşü baş yüksekliğinden okuyup rig'e uygular.</summary>
        private static void ApplyFeltSeat(FeltFoot e)
        {
            float drop = 0f;
            float h = e.Figure.Height;
            Transform ft = e.Figure.transform;
            if (e.Figure.IsSeated)
                drop = Mathf.Clamp(h * 0.93f - (e.Figure.HeadPosition.y - ft.position.y), 0f, h * 0.46f);
            float hs = Mathf.Approximately(ft.lossyScale.y, 0f) ? 1f : ft.lossyScale.y;
            Vector3 lp = e.View.transform.localPosition;
            lp.y = e.BaseY - drop / hs;
            e.View.transform.localPosition = lp;
        }
    }
}
