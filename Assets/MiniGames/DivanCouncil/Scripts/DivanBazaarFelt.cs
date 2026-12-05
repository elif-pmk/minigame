using System.Collections.Generic;
using MiniGames.DivanCall;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.DivanCouncil
{
    /// <summary>
    /// Keçe karakterler (2D rig) — Divan Kararları &amp; Çarşı. DivanFigure / BazaarFigure yer tutucularının 3D görselleri gizlenir;
    /// yürüme, bakma, collider ve olay mantığı aynen çalışır. Rig'ler çağrı noktasında takılır (ortak figür sınıfları değişmedi).
    ///  - Divan: Kadı, Yeniçeri Ağası, Defterdar, kâtip, divan ağaları → Buyuk; kapıkulları → Genc. Oturanlarda (kâtip bağdaş,
    ///    ağalar sedirde) rig, figürün çöküşü kadar iner (DivanCall'daki gibi), bacakları rahle / sedir / zeminin arkasında kalır.
    ///  - Çarşı: esnaf, fırıncı, ihtiyar, emekli asker → Buyuk; kadınlar → Cariye; hamal, yankesici, genç çarşılı → Genc;
    ///    çocuk → Cocuk; güvercinler → Kus. İskemlede / sekide oturan çarşılı: ayakta rig, oturağın önünde zeminde durur.
    /// </summary>
    public partial class DivanBazaarEnvironment
    {
        private class FeltEntry
        {
            public Transform Host;
            public DivanFigure Divan;          // oturan DivanFigure için çöküş takibi
            public FeltCharacterView View;
            public float BaseY;
            public float TalkUntil;
        }

        private readonly List<FeltEntry> _felt = new List<FeltEntry>();
        private readonly Dictionary<Transform, FeltEntry> _feltByHost = new Dictionary<Transform, FeltEntry>();
        private float _feltBrightness = -1f;

        private static FeltCharacterId FeltIdFor(BazaarFigureStyle style, bool young)
        {
            switch (style)
            {
                case BazaarFigureStyle.Woman: return FeltCharacterId.Cariye;
                case BazaarFigureStyle.Child: return FeltCharacterId.Cocuk;
                case BazaarFigureStyle.Porter:
                case BazaarFigureStyle.Thief: return FeltCharacterId.Genc;
                case BazaarFigureStyle.Townsman: return young ? FeltCharacterId.Genc : FeltCharacterId.Buyuk;
                default: return FeltCharacterId.Buyuk;   // esnaf, fırıncı, ihtiyar, emekli asker
            }
        }

        /// <summary>Çarşı figürüne keçe rig. seatH > 0: figür o yükseklikte oturuyor → rig oturağın önünde, zeminde ayakta.</summary>
        private FeltCharacterView AttachFelt(BazaarFigure f, BazaarFigureStyle style, bool young = false, float seatH = 0f, params Transform[] keep)
        {
            if (f == null) return null;
            float headTop = f.Height, bottom = 0f;
            if (seatH > 0.05f)
            {
                bottom = -seatH;
                headTop = f.Height - seatH;
            }
            FeltCharacterView v = FeltCharacters.Attach(f.transform, FeltIdFor(style, young), headTop, bottom, true, keep);
            Register(f.transform, null, v);
            return v;
        }

        private void AttachFelt(DivanFigure f, FeltCharacterId id)
        {
            if (f == null) return;
            FeltCharacterView v = FeltCharacters.Attach(f.transform, id, f.Height);
            Register(f.transform, f, v);
        }

        private void Register(Transform host, DivanFigure divan, FeltCharacterView v)
        {
            if (v == null) return;
            FeltEntry e = new FeltEntry { Host = host, Divan = divan, View = v, BaseY = v.transform.localPosition.y };
            if (_feltBrightness > 0f) v.SetBrightness(_feltBrightness);
            _felt.Add(e);
            _feltByHost[host] = e;
            if (divan != null) ApplyFeltSeat(e);
        }

        private void FeltTalk(Component host, float seconds)
        {
            FeltEntry e;
            if (host != null && _feltByHost.TryGetValue(host.transform, out e))
                e.TalkUntil = Mathf.Max(e.TalkUntil, Time.time + Mathf.Max(0.2f, seconds));
        }

        private void FeltWave(Component host, float seconds)
        {
            FeltEntry e;
            if (host != null && _feltByHost.TryGetValue(host.transform, out e) && e.View != null) e.View.Wave(seconds);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform t = FindDeep(root.GetChild(i), name);
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>Güvercinler: yerde gagalar, oyuncu yaklaşınca uçar — 2D kuş başı gittiği yöne bakar.</summary>
        private void AttachFeltPigeons()
        {
            for (int i = 0; i < _pigeons.Count; i++)
            {
                if (_pigeons[i].Body == null) continue;
                FeltCharacterView v = FeltCharacters.AttachAnimal(_pigeons[i].Body, FeltCharacterId.Kus, 0.26f);
                Register(_pigeons[i].Body, null, v);
            }
        }

        private void UpdateFelt()
        {
            if (_felt.Count == 0) return;
            // Işıksız sprite'lar parlamasın: Divan gün batımı öncesi huzmeli iç mekân, çarşı gün batımı.
            float bright = _inBazaarMode ? 0.8f : 0.84f;
            bool changed = Mathf.Abs(bright - _feltBrightness) > 0.005f;
            if (changed) _feltBrightness = bright;
            float now = Time.time;
            for (int i = 0; i < _felt.Count; i++)
            {
                FeltEntry e = _felt[i];
                if (e.View == null) continue;
                if (changed) e.View.SetBrightness(bright);
                e.View.SetTalking(now < e.TalkUntil);
                if (e.Divan != null) ApplyFeltSeat(e);
            }
        }

        /// <summary>DivanFigure oturunca görseli boyunun ~0.46'sı kadar iner; aynı çöküşü baş yüksekliğinden okuyup rig'e uygular.</summary>
        private static void ApplyFeltSeat(FeltEntry e)
        {
            DivanFigure f = e.Divan;
            float drop = 0f;
            Transform ft = f.transform;
            if (f.IsSeated) drop = Mathf.Clamp(f.Height * 0.93f - (f.HeadPosition.y - ft.position.y), 0f, f.Height * 0.46f);
            float hs = Mathf.Approximately(ft.lossyScale.y, 0f) ? 1f : ft.lossyScale.y;
            Vector3 lp = e.View.transform.localPosition;
            lp.y = e.BaseY - drop / hs;
            e.View.transform.localPosition = lp;
        }
    }
}
