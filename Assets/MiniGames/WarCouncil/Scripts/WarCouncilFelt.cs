using System.Collections.Generic;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.WarCouncil
{
    /// <summary>
    /// Keçe karakterler (2D rig) — Ordugâh + Otağ (Chapter III). WarFigure yer tutucularının 3D görselleri gizlenir;
    /// yürüyüş, yol, bakış, collider ve konuşma tetikleyicileri aynen çalışır.
    ///  - Rig, figürün "Visual" düğümüne takılır: WarFigure.SetVisible (Visual'ı kapatır), bağdaş kurma (SitCrossLegged:
    ///    Visual makama iner, bacaklar makamın içinde kalır) ve ata binme (SetMounted: Visual eğere iner, bacaklar atın
    ///    böğrüne sarkar) rig'e kendiliğinden geçer.
    ///  - Eldeki bakır ibrik (sakacı, saka çocuğu) görünür kalır; kılıç, kavuk, kürk vb. kostüm parçaları gizlenir.
    ///  - Konuşma: satır boyunca SetTalking (Say / SkipLine / Turgut–Alp fısıltısı); satır geçilince jest biter.
    ///  - Işık: ordugâh akşamüstü, otağın içi gece (kandil), sonda şafak → SetFeltLight.
    /// Eşleme: Alp Ağa, sakacı, hekim, aşçı, yaşlı sipahi → Buyuk · Turgut, keşif eri, seyis, neferler, akıncılar,
    /// üvey kardeşler → Genc · Lala → Lala (ayakta) · saka çocuğu → Cocuk · baba (yaşlı bey) → Baba.
    /// Atlar: beyin eğerli Kır'ı ve babanın yağız atı WarCouncilCampEnvironment'ta takılır (kazıktaki atlar zaten 2D).
    /// </summary>
    public partial class WarCouncilManager
    {
        // Işığa göre parlaklık (ışıksız sprite'lar parlamasın)
        private const float FeltDusk = 0.8f;
        private const float FeltInterior = 0.72f;
        private const float FeltDawn = 0.8f;

        private readonly Dictionary<WarFigure, FeltCharacterView> _felt = new Dictionary<WarFigure, FeltCharacterView>();
        private readonly Dictionary<WarFigure, float> _feltTalkUntil = new Dictionary<WarFigure, float>();
        private float _feltBrightness = FeltDusk;

        /// <summary>WarFigure'a keçe rig takar (figür oluşturulduktan hemen sonra çağrılır).</summary>
        private FeltCharacterView AttachFelt(WarFigure f, FeltCharacterId id)
        {
            if (f == null) return null;
            Transform visual = f.transform.Find("Visual");
            if (visual == null) visual = f.transform;
            // ibrik (sakacı / saka çocuğu) oyunda su getirme sahnesini okutur: görünür kalsın
            List<Transform> keep = new List<Transform>();
            AddIfFound(keep, visual, "Ewer");
            AddIfFound(keep, visual, "EwerNeck");
            FeltCharacterView v = FeltCharacters.Attach(visual, id, f.Height, 0f, true, keep.ToArray());
            if (v == null) return null;
            v.SetBrightness(_feltBrightness);
            _felt[f] = v;
            return v;
        }

        private static void AddIfFound(List<Transform> list, Transform root, string name)
        {
            Transform t = FindDeep(root, name);
            if (t != null) list.Add(t);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform r = FindDeep(root.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>Babayı (atlıyken) atın önünde çizdirir.</summary>
        private static void FeltDrawAbove(FeltCharacterView v)
        {
            if (v == null) return;
            SortingGroup sg = v.GetComponent<SortingGroup>();
            if (sg != null) sg.sortingOrder += 1;
        }

        private void FeltTalk(WarFigure who, float seconds)
        {
            if (who == null || !_felt.ContainsKey(who)) return;
            float until = Time.time + Mathf.Max(0f, seconds);
            float cur;
            _feltTalkUntil[who] = _feltTalkUntil.TryGetValue(who, out cur) ? Mathf.Max(cur, until) : until;
        }

        private void FeltStopTalk(WarFigure who)
        {
            if (who != null) _feltTalkUntil[who] = 0f;
        }

        /// <summary>Sahnenin ışığı değişince (akşamüstü / otağ gecesi / şafak) tüm keçe rig'lerin parlaklığı.</summary>
        private void SetFeltLight(float brightness)
        {
            _feltBrightness = brightness;
            foreach (FeltCharacterView v in _felt.Values) if (v != null) v.SetBrightness(brightness);
            if (_env != null)
            {
                if (_env.KirFelt != null) _env.KirFelt.SetBrightness(brightness);
                if (_env.FatherHorseFelt != null) _env.FatherHorseFelt.SetBrightness(brightness);
            }
        }

        private void UpdateFelt()
        {
            float now = Time.time;
            foreach (KeyValuePair<WarFigure, FeltCharacterView> kv in _felt)
            {
                if (kv.Value == null) continue;
                float until;
                kv.Value.SetTalking(_feltTalkUntil.TryGetValue(kv.Key, out until) && now < until);
            }
        }
    }
}
