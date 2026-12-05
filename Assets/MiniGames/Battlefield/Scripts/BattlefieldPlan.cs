using UnityEngine;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Savaş meclisinin (çadır sahnesi) PlayerPrefs'e yazdığı plan. Açılışta okunur ve silinir; yoksa (hub portalından
    /// açıldıysa) makul bir varsayılan plan kullanılır.
    ///   ch3_war_attack        : asıl darbenin vurulacağı yer   — gecit_bati | gecit_dogu | tepe | koru
    ///   ch3_war_enemy_guess   : düşmanın geleceği tahmin edilen yer — aynı küme + kamp
    ///   ch3_war_enemy_actual  : düşmanın gerçekte geldiği yer   — aynı küme + kamp
    ///   ch3_war_archers / _sipahi / _azap / _akinci : bölüğün yeri — bölge ya da "yedek"
    ///   ch3_war_scouts_used   : kaç gözcü yollandı (int)
    /// Plan zorluğu değiştirir: asıl darbe ve tahmin gerçek yerle örtüşürse kolaylaşır; yanlışsa düşman beklenmedik
    /// yandan (çoğu zaman korudan) da çıkar ve bölükler yerlerine geç yetişir.
    /// </summary>
    public class BattlefieldPlan
    {
        public const string KeyAttack = "ch3_war_attack";
        public const string KeyGuess = "ch3_war_enemy_guess";
        public const string KeyActual = "ch3_war_enemy_actual";
        public const string KeyArchers = "ch3_war_archers";
        public const string KeySipahi = "ch3_war_sipahi";
        public const string KeyAzap = "ch3_war_azap";
        public const string KeyAkinci = "ch3_war_akinci";
        public const string KeyScouts = "ch3_war_scouts_used";

        public const string GecitBati = "gecit_bati";
        public const string GecitDogu = "gecit_dogu";
        public const string Tepe = "tepe";
        public const string Koru = "koru";
        public const string Kamp = "kamp";
        public const string Yedek = "yedek";

        public string Attack = GecitBati;
        public string Guess = GecitBati;
        public string Actual = GecitBati;
        public string Archers = GecitBati;
        public string Sipahi = Yedek;
        public string Azap = GecitBati;
        public string Akinci = Koru;
        public int Scouts = 1;
        public bool FromCouncil;

        /// <summary>Düşmanın asıl gövdesinin ırmağı geçtiği yer ("kamp" ise sonradan seçilen geçit).</summary>
        public string Crossing = GecitBati;

        /// <summary>0 = kötü plan, 1 = kusursuz plan.</summary>
        public float Quality;

        public bool GuessRight => Guess == Actual;
        public bool AttackRight => Attack == Actual;

        public static BattlefieldPlan ReadAndClear()
        {
            BattlefieldPlan p = new BattlefieldPlan();
            p.FromCouncil = PlayerPrefs.HasKey(KeyAttack) || PlayerPrefs.HasKey(KeyActual);
            p.Attack = ReadRegion(KeyAttack, p.Attack, false, false);
            p.Guess = ReadRegion(KeyGuess, p.Guess, true, false);
            p.Actual = ReadRegion(KeyActual, p.Actual, true, false);
            p.Archers = ReadRegion(KeyArchers, p.Archers, false, true);
            p.Sipahi = ReadRegion(KeySipahi, p.Sipahi, false, true);
            p.Azap = ReadRegion(KeyAzap, p.Azap, false, true);
            p.Akinci = ReadRegion(KeyAkinci, p.Akinci, false, true);
            p.Scouts = Mathf.Max(0, PlayerPrefs.GetInt(KeyScouts, p.Scouts));

            string[] keys = { KeyAttack, KeyGuess, KeyActual, KeyArchers, KeySipahi, KeyAzap, KeyAkinci, KeyScouts };
            bool any = false;
            for (int i = 0; i < keys.Length; i++)
            {
                if (PlayerPrefs.HasKey(keys[i]))
                {
                    PlayerPrefs.DeleteKey(keys[i]);
                    any = true;
                }
            }
            if (any) PlayerPrefs.Save();

            p.Resolve();
            return p;
        }

        private static string ReadRegion(string key, string fallback, bool allowKamp, bool allowYedek)
        {
            if (!PlayerPrefs.HasKey(key)) return fallback;
            string v = PlayerPrefs.GetString(key, fallback);
            v = string.IsNullOrEmpty(v) ? fallback : v.Trim().ToLowerInvariant();
            if (v == GecitBati || v == GecitDogu || v == Tepe || v == Koru) return v;
            if (allowKamp && v == Kamp) return v;
            if (allowYedek && v == Yedek) return v;
            return fallback;
        }

        private void Resolve()
        {
            // "kamp": düşman önce kampta bekler, sonra asıl darbenin uzağındaki geçitten geçer.
            if (Actual == Kamp)
            {
                Crossing = (Attack == GecitDogu || Attack == Tepe) ? GecitBati : GecitDogu;
            }
            else
            {
                Crossing = Actual;
            }

            float q = 0f;
            if (AttackRight) q += 0.30f;
            else if (Actual == Kamp && (Attack == GecitBati || Attack == GecitDogu)) q += 0.12f;
            if (GuessRight) q += 0.25f;

            string[] units = { Archers, Sipahi, Azap, Akinci };
            for (int i = 0; i < units.Length; i++)
            {
                if (units[i] == Crossing || units[i] == Actual) q += 0.08f;
                else if (units[i] == Yedek) q += 0.03f;
                else if (Near(units[i], Crossing)) q += 0.04f;
            }
            q += Mathf.Min(Scouts, 3) * 0.04f;
            Quality = Mathf.Clamp01(q);
        }

        /// <summary>Yan yana sayılan bölgeler (tepe doğu geçidine, koru batı geçidine yakın).</summary>
        public static bool Near(string a, string b)
        {
            if (a == b) return true;
            if ((a == Tepe && b == GecitDogu) || (a == GecitDogu && b == Tepe)) return true;
            if ((a == Koru && b == GecitBati) || (a == GecitBati && b == Koru)) return true;
            return false;
        }

        // ------------------------------------------------------------------
        // Türkçe adlar (ek uyumu elle)
        // ------------------------------------------------------------------
        public static string Name(string r)
        {
            switch (r)
            {
                case GecitBati: return "batı geçidi";
                case GecitDogu: return "doğu geçidi";
                case Tepe: return "tepe";
                case Koru: return "koru";
                case Kamp: return "kamp";
                default: return "yedek";
            }
        }

        /// <summary>-de / -da hâli: "batı geçidinde", "tepede", "yedekte".</summary>
        public static string At(string r)
        {
            switch (r)
            {
                case GecitBati: return "batı geçidinde";
                case GecitDogu: return "doğu geçidinde";
                case Tepe: return "tepede";
                case Koru: return "koruda";
                case Kamp: return "kampta";
                default: return "yedekte";
            }
        }

        /// <summary>-den / -dan hâli: "batı geçidinden", "korudan".</summary>
        public static string From(string r)
        {
            switch (r)
            {
                case GecitBati: return "batı geçidinden";
                case GecitDogu: return "doğu geçidinden";
                case Tepe: return "tepeden";
                case Koru: return "korudan";
                case Kamp: return "kamptan";
                default: return "yedekten";
            }
        }
    }
}
