using System.Collections.Generic;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.PickpocketAndPlague
{
    /// <summary>
    /// Keçe karakterler (2D rig) — Yankesici ve Veba. PickpocketPlagueFigure yer tutucularının 3D görselleri gizlenir; yol,
    /// kovalamaca, engel ve olay mantığı aynen çalışır. Rig'ler çağrı noktasında takılır (figür sınıfı değişmedi).
    ///  - Çarşı ahalisi / esnaf / kâtip → Buyuk, kadınlar → Cariye, bekçiler → Genc, hekimler → Buyuk.
    ///  - Yankesici → Genc + safran/sarı ton: 3D'de sarıyı yalnızca o giyer, kalabalıkta keçe hâli de okunsun.
    ///    Elindeki çalıntı kese (oyun işareti) görünür kalır.
    ///  - Hastalar: sakallı → Buyuk, sakalsız → Cariye (yer tutucuda başka cinsiyet işareti yok). Yatan hasta: rig kameraya
    ///    dönmez, hasırın üstüne sırt üstü yatırılır. Diz çöken (yankesici yakalanınca, hastabakıcı kadın) ve duvara yaslanıp
    ///    oturan: rig, yer tutucunun çöküşü kadar iner (bacaklar zeminin altında kalır).
    ///  - Işık: çarşı kuşluk vakti (0.95), veba mahallesi bulutlu ve sisli (0.72).
    /// </summary>
    public partial class PickpocketPlagueEnvironment
    {
        private class FeltEntry
        {
            public PickpocketPlagueFigure Figure;
            public Transform Visual;
            public FeltCharacterView View;
            public float BaseY;
            public float TalkUntil;
            public bool Lying;
        }

        private readonly List<FeltEntry> _felt = new List<FeltEntry>();
        private readonly Dictionary<PickpocketPlagueFigure, FeltEntry> _feltByFigure = new Dictionary<PickpocketPlagueFigure, FeltEntry>();

        private const float FeltMarketBrightness = 0.95f;
        private const float FeltPlagueBrightness = 0.72f;

        private static FeltCharacterId FeltIdFor(PickpocketPlagueFigure f, int variant)
        {
            switch (f.Style)
            {
                case PPFigureStyle.Woman: return FeltCharacterId.Cariye;
                case PPFigureStyle.Thief:
                case PPFigureStyle.Guard: return FeltCharacterId.Genc;
                case PPFigureStyle.Sick: return Mathf.Abs(variant) % 2 == 0 ? FeltCharacterId.Buyuk : FeltCharacterId.Cariye;
                default: return FeltCharacterId.Buyuk;   // ahali, esnaf, hekim
            }
        }

        /// <summary>Figüre keçe rig takar. variant: Create'e verilen (hastanın sakalı → cinsiyet). plague: veba mahallesinde mi.</summary>
        private FeltCharacterView AttachFelt(PickpocketPlagueFigure f, int variant, bool plague, params Transform[] keep)
        {
            if (f == null) return null;
            FeltCharacterView v = FeltCharacters.Attach(f.transform, FeltIdFor(f, variant), f.Height, 0f, true, keep);
            if (v == null) return null;
            v.SetBrightness(plague ? FeltPlagueBrightness : FeltMarketBrightness);
            FeltEntry e = new FeltEntry { Figure = f, Visual = f.transform.Find("Visual"), View = v, BaseY = v.transform.localPosition.y };
            _felt.Add(e);
            _feltByFigure[f] = e;
            ApplyFeltDrop(e);
            return v;
        }

        /// <summary>Yatan hasta: rig sırt üstü hasıra yatırılır (baş figürün arkasına, ayaklar ileri — 3D yer tutucu gibi).</summary>
        private void LayFeltDown(PickpocketPlagueFigure f, float lieHeight)
        {
            FeltEntry e;
            if (f == null || !_feltByFigure.TryGetValue(f, out e) || e.View == null) return;
            e.Lying = true;
            e.View.billboard = false;
            e.View.autoWalk = false;
            Transform host = f.transform;
            Transform t = e.View.transform;
            Vector3 headDir = -host.forward;
            float hs = Mathf.Approximately(host.lossyScale.y, 0f) ? 1f : host.lossyScale.y;
            float rootOffset = e.BaseY * hs;   // rig kökü → görselin alt ucu (dünya m)
            t.rotation = Quaternion.LookRotation(Vector3.down, headDir);   // ön yüz (-Z) göğe
            t.position = host.position + Vector3.up * lieHeight + host.forward * (f.Height * 0.5f) + headDir * rootOffset;
        }

        /// <summary>Konuşan figürün keçe rig'i (yöneticiden çağrılır: kalabalık sesi, hekimler).</summary>
        public void FeltTalk(PickpocketPlagueFigure f, float seconds)
        {
            FeltEntry e;
            if (f != null && _feltByFigure.TryGetValue(f, out e)) e.TalkUntil = Mathf.Max(e.TalkUntil, Time.time + Mathf.Max(0.2f, seconds));
        }

        private void UpdateFelt()
        {
            float now = Time.time;
            for (int i = 0; i < _felt.Count; i++)
            {
                FeltEntry e = _felt[i];
                if (e.View == null || e.Figure == null || e.Lying) continue;
                e.View.SetTalking(now < e.TalkUntil);
                ApplyFeltDrop(e);
            }
        }

        /// <summary>Diz çökme / duvara yaslanıp oturma: yer tutucunun gövdesi (Visual) ne kadar indiyse rig de o kadar iner.</summary>
        private static void ApplyFeltDrop(FeltEntry e)
        {
            if (e.Lying || e.Visual == null) return;
            float drop = Mathf.Max(0f, -e.Visual.localPosition.y);
            if (drop < 0.05f) drop = 0f;   // yürüyüş sekmesi / nefes
            Vector3 lp = e.View.transform.localPosition;
            lp.y = e.BaseY - drop;
            e.View.transform.localPosition = lp;
        }
    }
}
