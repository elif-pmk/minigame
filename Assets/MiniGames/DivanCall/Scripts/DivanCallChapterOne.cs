using System.Collections;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace MiniGames.DivanCall
{
    /// <summary>
    /// Divan — Chapter I sürümü (çocukluk). Aşık Kemiği'nden sonra, akşamüstü: Lala şehzadeyi bahçeden babasının divanına
    /// getirir. Aynı DivanRoom, aynı akış iskeleti (Lala önden yürür → halıda basamaklara → İmparator ve divan kalkar →
    /// [E] eteğini öp → konuşmalar → divan dağılır → gün batımında kapıdan çık), ama:
    ///  - Şehzade çocuk (göz yüksekliği Chapter I sahneleriyle aynı, ~1.38); diz çöküşü daha alçak.
    ///  - Baba daha genç (kısa, koyu sakal); iki ağabey de burada, sakalsız gençler. Boş yer yok:
    ///    küçük ağabey (lacivert kaftan, kırmızı börk) her zamanki yerinde, büyük ağabey (yeşil kaftan) karşısında —
    ///    Chapter II'de boş kalan yer onunkidir.
    ///  - İmparator BABAYI sefere çağırır; baba BÜYÜK oğlunu yanına alır, küçük ağabey ("Ben de hazırım") evde kalır.
    ///  - "İstenmeyen miras" ince: babanın çocuğa verdiği "annene ve kardeşine göz kulak ol" ve İmparatorun "sıra herkese gelir"i.
    ///  - Nizam-ı âlem / vezir ipucu ve örümcek gölgesi YOK (onlar Chapter II'nin önsezisi). Tek önsezi: büyük ağabey
    ///    çıkarken saçını karıştırır, "Dönünce sana gerçek bir yay getiririm." — dönmeyecek.
    ///  - Davranışlar ve küçük sürprizler (koşma, Lala'yı geçme, eğilmeme, basamaklar, İmparatora dik dik bakma, kedi,
    ///    kâtibin kâğıdı, zıplama) DivanCallConduct.cs'te; çocuk olduğu için tepkiler hoşgörülü.
    /// Çıkış: kapıda kararma → "prince_room_mode" YAZILMAZ (Chapter I gecesi anahtarsız varsayılandır) → akşam harem
    /// yürüyüşü (Route.ToPrinceRoom) → Şehzadenin Odası → uyku → Kabus 1. Tab: hub'a döner, anahtar yazılmaz.
    /// Mod, açılışta PlayerPrefs "divan_mode" okunup silinerek seçilir (bkz. <see cref="DivanCallEntry.EnterChapterOne"/>).
    /// </summary>
    public partial class DivanCallManager
    {
        public const string ModeKey = "divan_mode";
        public const string ModeCh1 = "ch1";
        public const string Ch1DonePrefsKey = "divan_call_ch1_done";

        private const float Ch1EyeHeight = 1.38f;   // PrinceRoom / Ahır / Aşık Kemiği yürüyüşü ile aynı çocuk boyu
        private const float Ch1KneelScale = 0.88f;

        private const string Ch1ReturnThought1 = "<i>Babam da büyük ağabeyim de gidiyor. Sefer uzak mı ki?</i>";
        private const string Ch1ReturnThought2 = "<i>“Annene ve kardeşine göz kulak ol.” Nasıl olunur ki bu?</i>";

        private bool _ch1;
        /// <summary>Chapter I: büyük ağabey (yeşil kaftan). _brother Chapter I'de küçük ağabeydir.</summary>
        private DivanFigure _elder;

        private void ReadModeKey()
        {
            _ch1 = PlayerPrefs.GetString(ModeKey, string.Empty) == ModeCh1;
            if (PlayerPrefs.HasKey(ModeKey))
            {
                PlayerPrefs.DeleteKey(ModeKey);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Büyük ağabey, küçük ağabeyin karşısında (Chapter II'de boş kalan yerde), tahta dönük.</summary>
        private void CreateElderBrotherCh1(Transform root)
        {
            _elder = DivanFigure.Create("ElderBrother", DivanFigureStyle.ElderBrother, _env.EmptyBrotherPos, root, 0, true);
            _elder.FacePoint(B(1.4f, 23f), true);
            _elder.AddBlocker(0.3f);
            AttachFelt(_elder, MiniGames.Karakterler.FeltCharacterId.Abi1);   // büyük ağabey (yeşil kaftan) → Abi1
        }

        // ------------------------------------------------------------------
        // Akış
        // ------------------------------------------------------------------

        private IEnumerator FlowRoutineCh1()
        {
            // Oyuncu bahçeden, oyunun ortasından gelmiş gibi: kısa açılma.
            _hud.SetGameplayUiVisible(false);
            _hud.FadeTo(0f, 1.2f);
            yield return MissionBriefing.ShowAndWait(
                "DİVAN — SEFERE ÇAĞRI",
                "Akşamüstü. Bahçede aşık kemiği oynarken Lala geldi: baban seni divana çağırıyor. İmparator gelmiş.",
                new[]
                {
                    "Lala'nın ardından halıda yürü, tahtın önündeki basamaklara kadar git.",
                    "İmparator inince önünde dur ve E / X ile eteğini öp.",
                    "Söylenenleri dinle.",
                    "Divan dağılınca kapıdan çık; Lala seni odana götürecek."
                },
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  E / X: Etkileşim  •  Tab / View: Çıkış");
            ObjectiveHUD.Set("Divana gir", "Lala seni bahçeden getirdi.");
            _env.AdvanceTimeOfDay(0.45f, 50f);   // güneş ufka iner; İmparator kalkınca batar (EmperorRiseRoutine)
            yield return new WaitForSeconds(0.7f);

            yield return SayWait(DivanCallHud.SpeakerLala, _lala, "“Üstün başın toz içinde, şehzadem… Neyse, hünkâr bekletilmez.”", 3.8f, 0.1f);

            _lala.WalkPath(new[] { B(1.0f, 3.0f), B(1.0f, 15.0f), B(1.9f, 15.7f) }, 1.35f);
            Say(DivanCallHud.SpeakerLala, _lala, LalaLeadLine, 5.0f);

            _hud.SetGameplayUiVisible(true);
            LockPlayer(false);
            _stage = Stage.WalkIn;
            _stageTimer = 0f;
            ObjectiveHUD.Set("Halıda yürü, basamakların önüne git", "İmparator babanın yanında, baldakenli koltukta oturuyor.");
            _env.ShowObjective(_env.Kneel);
            StartCoroutine(OverheardRoutineCh1());
        }

        /// <summary>Halıda yürürken uzaktan duyulanlar ve iki ağabey.</summary>
        private IEnumerator OverheardRoutineCh1()
        {
            float t = 0f;
            while (Progress() < 3.5f && t < 7f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            yield return WaitNotBusy();
            if (!_emperorRisen)
            {
                yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“…Haber kuzeyden geldi, Bey. Düşman ordusunu toplamış, sınıra yürüyor.”", 4.4f, 0.3f);
            }
            if (!_emperorRisen)
            {
                yield return SayWait(DivanCallHud.SpeakerFather, _father, "“Duyduk, hünkârım. Sipahiye haber saldım bile.”", 3.6f, 0.4f);
            }

            t = 0f;
            while (Progress() < 7.5f && t < 6f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            yield return WaitNotBusy();
            if (_stage == Stage.WalkIn && !_bowStarted && !_interlude)
            {
                // Küçük ağabey dönüp sırıtır; büyüğü kıpırdamaz.
                if (_brother != null) _brother.SetLookAt(true, _player.transform.position);
                yield return SayFor(DivanCallHud.SpeakerThought, null,
                    "<i>Ağabeylerim de burada. Büyüğü dimdik duruyor… küçüğü yine bana sırıtıyor.</i>", 5f, 2.6f);
                if (_brother != null && !_emperorRisen) _brother.SetLookAt(true, B(-1.4f, 23f));
            }
        }

        private IEnumerator SpeechRoutineCh1()
        {
            yield return new WaitForSeconds(0.4f);
            _emperor.SetLookAt(true, _player.transform.position);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Kalk bakalım, küçük şehzade. Bahçede cenk mi ettin, üstün başın toz içinde?”", 4.6f, 0.4f);
            yield return SayWait(DivanCallHud.SpeakerThought, null, "<i>Aşık kemiği oynuyorduk… Bunu İmparatora söyleyemem herhalde.</i>", 4.0f, 0.3f, false);

            // Babaya döner: sefer
            _emperor.SetLookAt(true, _father.transform.position);
            yield return new WaitForSeconds(0.5f);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Bey. Sınır boyları kaynıyor. Ordu yola çıkıyor; seni de yanımda isterim.”", 4.6f, 0.2f);
            _audio.SetMehter(0.2f, 8f);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Sancağınla, kılıcınla, sipahinle gelirsin.”", 3.6f, 0.3f);
            _father.Bow(1.6f, 0.9f);
            yield return SayWait(DivanCallHud.SpeakerFather, _father, "“Ferman hünkârımındır.”", 3.0f, 0.4f);

            // Baba büyük oğlunu seçer
            LookAtFigure(_father);
            yield return SayWait(DivanCallHud.SpeakerFather, _father, "“Büyük oğlum da benimle gelsin, hünkârım. Kılıcı kınında paslanmasın.”", 4.6f, 0.3f);
            _elder.SetLookAt(false, Vector3.zero);
            _elder.WalkTo(_env.EmptyBrotherPos + _env.Forward * 0.35f, 0.9f);
            yield return new WaitForSeconds(0.45f);
            _elder.Bow(1.2f, 0.6f);
            yield return SayWait(DivanCallHud.SpeakerElderBrother, _elder, "“Başım üstüne, hünkârım!”", 3.0f, 0.4f);

            // Küçük ağabey bir adım atar; baba onu evde bırakır
            _brother.WalkTo(_env.BrotherPos + _env.Forward * 0.3f, 0.8f);
            yield return new WaitForSeconds(0.3f);
            _brother.SetLookAt(true, _father.transform.position);
            yield return SayWait(DivanCallHud.SpeakerYoungerBrother, _brother, "“Ben de hazırım, baba.”", 2.6f, 0.5f);
            _father.SetLookAt(true, _brother.transform.position);
            yield return new WaitForSeconds(0.4f);
            yield return SayWait(DivanCallHud.SpeakerFather, _father, "“Sen kal. Ev de bir kılıç ister.”", 3.2f, 0.6f);
            _brother.Bow(1.0f, 0.35f);
            _brother.SetLookAt(true, B(0f, 18.65f));
            LookAtFigure(_brother);
            yield return SayWait(DivanCallHud.SpeakerThought, null, "<i>Küçük ağabeyim bir şey demedi. Ama yüzü taş gibi oldu.</i>", 4.0f, 0.4f);
            _father.SetLookAt(true, B(0f, 17f));

            // İmparator çocuğu fark eder (hafif, sıcak); hırsını alamayan küçük ağabey lafı bize çarpar
            _emperor.SetLookAt(true, _player.transform.position);
            LookAtFigure(_emperor);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Ya bu küçük aslan? O da mı sefere gelmek ister?”", 3.6f, 0.3f);
            _brother.SetLookAt(true, _player.transform.position);
            yield return SayWait(DivanCallHud.SpeakerYoungerBrother, _brother, "“O mu, hünkârım? O daha bahçede aşık kemiği vuruyor.”", 3.6f, 0.1f);
            _audio.SetMurmur(0.14f, 0.4f); // divanda kısık gülüşmeler
            yield return new WaitForSeconds(0.9f);
            _audio.SetMurmur(0.04f, 1.4f);
            _father.SetLookAt(true, _brother.transform.position);
            _brother.SetLookAt(true, B(-1.4f, 23f));
            _brother.Bow(0.9f, 0.3f);
            yield return new WaitForSeconds(0.6f);
            LookAtFigure(_emperor);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Biz de o yaşta aşık vururduk.”", 2.8f, 0.3f);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Sabret, küçük şehzade. Sıra herkese gelir.”", 3.6f, 0.5f);
            yield return SayWait(DivanCallHud.SpeakerThought, null, "<i>Sıra… Ben bir sıra istemedim ki. Ben Akça'nın iyileşmesini istiyorum.</i>", 4.8f, 0.4f, false);

            // Herkese
            _father.SetLookAt(true, B(0f, 17f));
            _emperor.SetLookAt(false, Vector3.zero);
            _emperor.FacePoint(B(0f, 10f), false);
            yield return SayWait(DivanCallHud.SpeakerEmperor, _emperor, "“Ordu sabah namazından sonra yola revan olur. Allah yâr ve yardımcımız olsun.”", 4.4f, 0.2f);
            _audio.PlayAt("thump", _guards[2] != null ? _guards[2].transform.position : B(-3.3f, 16f), 0.9f);
            _audio.SetMurmur(0.16f, 0.6f);
            yield return SayWait(DivanCallHud.SpeakerDivan, null, "“Âmin… Âmin…”", 2.2f, 0.3f, false);
            _audio.SetMurmur(0.03f, 1.2f);

            yield return ProcessionRoutineCh1();
        }

        /// <summary>İmparator çıkar; baba çocuğa sorumluluk bırakır; küçük ağabey sert, büyük ağabey saçını karıştırır.</summary>
        private IEnumerator ProcessionRoutineCh1()
        {
            _father.Bow(2.2f, 1f);
            _brother.Bow(2.2f, 1f);
            _elder.Bow(2.2f, 1f);
            _lala.Bow(2.2f, 1f);
            for (int i = 0; i < _notables.Count; i++) _notables[i].Bow(2.2f, 0.9f);
            StartCoroutine(CameraBow(2.0f));

            _emperor.SetBlockerEnabled(false);
            _emperor.WalkPath(ExitPath(B(0.95f, 18.15f), 1.0f), 1.0f);
            _leavers.Add(_emperor);
            _audio.Play("steps", 0.45f);
            LookAtFigure(_emperor);
            yield return new WaitForSeconds(1.1f);
            for (int g = 2; g < 4; g++)
            {
                if (_guards[g] == null) continue;
                _guards[g].SetBlockerEnabled(false);
                Vector3 joinA = B(g == 2 ? -0.9f : 2.6f, g == 2 ? 15.0f : 14.6f);
                List<Vector3> path = new List<Vector3> { joinA };
                path.AddRange(ExitPath(B(g == 2 ? -0.7f : 1.0f, 13.0f), g == 2 ? -0.6f : 1.0f));
                _guards[g].WalkPath(path, 1.0f);
                _leavers.Add(_guards[g]);
            }
            yield return new WaitForSeconds(0.8f);
            _vizier.SetLookAt(false, Vector3.zero);
            List<Vector3> vp = new List<Vector3> { B(1.4f, 18.3f) };
            vp.AddRange(ExitPath(B(1.0f, 15.0f), 1.0f));
            _vizier.WalkPath(vp, 0.95f);
            _leavers.Add(_vizier);
            yield return new WaitForSeconds(1.8f);
            _audio.SetMurmur(0.12f, 2f);

            // Baba çocuğa döner: seçilmeden verilen ilk sorumluluk
            _father.SetLookAt(false, Vector3.zero);
            _father.WalkTo(B(-0.35f, 18.3f), 0.8f);
            LookAtFigure(_father);
            float t = 0f;
            while (_father.IsWalking && t < 4f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            _father.SetLookAt(true, _player.transform.position);
            yield return new WaitForSeconds(0.4f);
            yield return SayWait(DivanCallHud.SpeakerFather, _father, "“Oğlum.”", 1.8f, 0.4f);
            string reproach = FatherReproach();
            if (reproach != null)
            {
                yield return SayWait(DivanCallHud.SpeakerFather, _father, reproach, 3.8f, 0.4f);
            }
            yield return SayWait(DivanCallHud.SpeakerFather, _father, "“Ben yokken annene ve kardeşine göz kulak ol.”", 4.0f, 0.2f);
            _father.Nod(1.0f);
            yield return new WaitForSeconds(0.8f);
            yield return SayWait(DivanCallHud.SpeakerThought, null, "<i>Ben mi? Boyum daha babamın kemerine yetmiyor ki…</i>", 4.0f, 0.3f, false);
            _father.SetLookAt(false, Vector3.zero);
            List<Vector3> fp = new List<Vector3> { B(0.9f, 18.3f) };
            fp.AddRange(ExitPath(B(1.0f, 15.0f), 1.0f));
            _father.WalkPath(fp, 1.0f);
            _leavers.Add(_father);
            _audio.Play("steps", 0.35f);

            for (int i = 0; i < _notables.Count; i++)
            {
                int side = _notableSide[i];
                _notables[i].SetLookAt(false, Vector3.zero);
                _notables[i].WalkPath(new[]
                {
                    B(side * 5.7f, 1.6f), B(side * 1.0f, 0.7f), B(side * 0.4f, -1.2f), B(0f, -3.6f)
                }, 0.85f + i * 0.06f);
                _leavers.Add(_notables[i]);
            }
            yield return new WaitForSeconds(1.2f);

            // Küçük ağabey (evde kalan) yanından geçer, durmadan: yarından itibaren talimi o verecek
            _brother.SetLookAt(false, Vector3.zero);
            _brother.SetBlockerEnabled(false);
            _brother.WalkTo(_env.Kneel - _env.Right * 0.9f - _env.Forward * 0.6f, 0.9f);
            LookAtFigure(_brother);
            t = 0f;
            while (_brother.IsWalking && t < 3f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            _brother.SetLookAt(true, _player.transform.position);
            yield return SayWait(DivanCallHud.SpeakerYoungerBrother, _brother, "“Yarın şafakta talimdesin. Babam gidiyor diye gevşemek yok.”", 3.8f, 0.2f);
            _brother.SetLookAt(false, Vector3.zero);
            _brother.WalkPath(ExitPath(B(-0.9f, 14.0f), -0.8f), 1.05f);
            _leavers.Add(_brother);
            yield return new WaitForSeconds(0.8f);

            // Büyük ağabey (sefere giden) gelir, saçını karıştırır
            _elder.SetLookAt(false, Vector3.zero);
            _elder.WalkTo(_env.Kneel + _env.Right * 0.62f + _env.Forward * 0.05f, 1.0f);
            LookAtFigure(_elder);
            t = 0f;
            while (_elder.IsWalking && t < 3f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            _elder.SetLookAt(true, _player.transform.position);
            yield return new WaitForSeconds(0.3f);
            yield return SayWait(DivanCallHud.SpeakerElderBrother, _elder, "“Surat asma. Senin de sıran gelir… acelesi yok.”", 3.6f, 0.2f);
            _elder.HoldArm(true, -118f);
            FeltWave(_elder, 1.6f); // keçe rig'de saç karıştırma: kısa bir el hareketi
            yield return new WaitForSeconds(0.45f);
            StartCoroutine(RuffleHairCh1(1.1f));
            yield return SayWait(DivanCallHud.SpeakerElderBrother, _elder, "“Dönünce sana gerçek bir yay getiririm.”", 3.6f, 0.3f);
            _elder.HoldArm(false);
            _elder.SetLookAt(false, Vector3.zero);
            _elder.SetBlockerEnabled(false);
            List<Vector3> mp = new List<Vector3> { B(0.9f, 16.6f) };
            mp.AddRange(ExitPath(B(0.9f, 14.0f), 0.8f));
            _elder.WalkPath(mp, 1.3f); // hızlı adım, babasına yetişmek ister
            _leavers.Add(_elder);
            LookAtFigure(_elder);
            yield return new WaitForSeconds(1.6f);
            yield return SayWait(DivanCallHud.SpeakerThought, null, "<i>Gerçek bir yay…</i>", 2.8f, 0.6f, false);

            // Lala gelir
            _lala.SetLookAt(false, Vector3.zero);
            _lala.WalkTo(_env.Kneel + _env.Right * 0.85f - _env.Forward * 0.75f, 1.0f);
            LookAtFigure(_lala);
            t = 0f;
            while (_lala.IsWalking && t < 4f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            _lala.SetLookAt(true, _player.transform.position);
            yield return SayWait(DivanCallHud.SpeakerLala, _lala, LalaExitLine(), 4.0f, 0.3f);

            _env.SetDusk(1f, 12f);
            _audio.SetMurmur(0.02f, 5f);
            _audio.SetMehter(0.15f, 6f);
            _lala.SetLookAt(false, Vector3.zero);
            _lala.WalkPath(new[] { B(0.95f, 3.4f), B(1.0f, 2.1f) }, 0.95f);

            yield return EndCineRoutine();
            _stage = Stage.Return;
            _stageTimer = 0f;
            _bestProgress = -Progress();
            ObjectiveHUD.Set("Odana dön", "Akşam oldu. Divanın kapısından çık; Lala kapıda bekliyor.");
            _env.ShowObjective(B(0f, 1.0f));
        }

        /// <summary>Saç karıştırma: kamera hafifçe sallanır ve başı bir iki kez aşağı iner.</summary>
        private IEnumerator RuffleHairCh1(float seconds)
        {
            _audio.Play("rustle", 0.7f);
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / seconds);
                _camDip = (0.02f + Mathf.Abs(Mathf.Sin(t * 14f)) * 0.025f) * (1f - k * 0.5f);
                _shake = Mathf.Max(_shake, 0.12f);
                yield return null;
            }
            _camDip = 0f;
        }

        private IEnumerator LeaveRoutineCh1()
        {
            _stage = Stage.Leaving;
            LockPlayer(true, true);
            _hud.SetGameplayUiVisible(false);
            _hud.SetPrompt(null);
            _env.HideRing();
            _hud.FadeTo(1f, 1.6f);
            _audio.SetMurmur(0f, 1.6f);
            _audio.SetMehter(0.05f, 1.6f);
            yield return SayFor(DivanCallHud.SpeakerThought, null, "<i>Gerçek bir yay… Dönünce ilk onu soracağım.</i>", 3.8f, 4.0f, false);
            while (_hud.FadeAlpha < 0.999f) yield return null; // satır geçilse de kararma tamamlansın
            _hud.HideSubtitle();
            ObjectiveHUD.Hide();
            yield return new WaitForSeconds(0.4f);

            // Chapter I gecesi anahtarsız varsayılandır: prince_room_mode yazılmaz (eskiden kalmışsa temizlenir).
            PlayerPrefs.SetInt(Ch1DonePrefsKey, 1);
            if (PlayerPrefs.HasKey(NextModeKey)) PlayerPrefs.DeleteKey(NextModeKey);
            PlayerPrefs.Save();
            _leaving = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            // Divanın kapısı Mabeyn avlusuna açılır; avludan harem kapısıyla harem koridoruna (kol A → şehzadenin odası).
            // Mabeyn sahnesi yoksa eski akış: akşam harem yürüyüşü → Şehzadenin Odası.
            MiniGames.MabeynWalk.MabeynRoute.Go(MiniGames.MabeynWalk.MabeynRoute.Divan, MiniGames.MabeynWalk.MabeynRoute.Harem,
                "HaremWalk_Scene", "harem_walk", MiniGames.MabeynWalk.MabeynRoute.Ch1Evening,
                () => MiniGames.HaremWalk.HaremWalkRoute.Go(
                    MiniGames.HaremWalk.HaremWalkRoute.Route.ToPrinceRoom, "PrinceRoom_Scene", "prince_room"));
        }
    }
}
