using System.Collections;
using Game.Core;
using UnityEngine;

namespace Game.Story
{
    /// <summary>
    /// Tam ekran ara yazı / zaman atlaması kartları ("Altı yıl sonra", "Dört yıl sonra", bölüm kartları…) için bekleme yardımcısı.
    /// Sol tık kartı erken bitirir (her zaman; sunum modunda da): tık tüketilir (sonraki satıra / oynanışa sızmaz),
    /// <see cref="Skipped"/> true olur, kalan beklemeler ve söndürmeler kısalır (kart ekranda takılı kalmaz).
    /// Tık koruması DialogueInput'unkidir (duraklatma, "Nasıl oynanır" kartı, imleç serbestken UI üstü, Suppressed).
    ///
    /// Kullanım (her kart için yeni bir örnek):
    ///   TitleCardSkip card = new TitleCardSkip();
    ///   _hud.ShowCard("Dört yıl sonra", "", 1.4f);
    ///   yield return card.Wait(3.2f);
    ///   _hud.HideCard(card.Fade(1.2f));
    ///   yield return card.Wait(1.4f);
    ///   if (card.Skipped) _hud.HideCard(TitleCardSkip.QuickFade);
    /// </summary>
    public sealed class TitleCardSkip
    {
        /// <summary>Geçilen kartın hızlı söndürme süresi (sn).</summary>
        public const float QuickFade = 0.15f;

        /// <summary>Bu kart sol tıkla geçildi mi?</summary>
        public bool Skipped { get; private set; }

        /// <summary>Kart geçildiyse hızlı söndürme, değilse verilen süre.</summary>
        public float Fade(float seconds)
        {
            return Skipped ? QuickFade : seconds;
        }

        /// <summary>
        /// Kendi döngüsünde (ör. elle yapılan yazı söndürme / belirme) her karede çağrılır: sol tık geldiyse tüketir ve
        /// kartı geçilmiş sayar. Kart geçildiyse true.
        /// </summary>
        public bool Poll()
        {
            if (!Skipped && DialogueInput.TryConsumeAdvance()) Skipped = true;
            return Skipped;
        }

        /// <summary>
        /// Kart beklemesi: sol tıkla erken biter ve kart "geçildi" sayılır; kart zaten geçildiyse yalnızca hızlı söndürme
        /// kadar bekler. İlk karede tık dinlenmez (önceki satırı geçen tık kartı da geçmesin).
        /// </summary>
        public IEnumerator Wait(float seconds)
        {
            if (Skipped)
            {
                yield return new WaitForSeconds(Mathf.Min(seconds, QuickFade));
                yield break;
            }

            DialogueInput.MarkLineActive();
            yield return null;
            float t = 0f;
            while (t < seconds)
            {
                if (DialogueInput.TryConsumeAdvance())
                {
                    Skipped = true;
                    yield break;
                }
                t += Time.deltaTime;
                yield return null;
            }
        }
    }
}
