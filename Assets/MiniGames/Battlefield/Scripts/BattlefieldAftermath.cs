using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.DivanCall;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniGames.Battlefield
{
    /// <summary>
    /// Savaş sonrası: kuşluk vakti, duman, sessizlik. Bey attan inmiş, ovada yürür (ortak FirstPersonController; yürüme
    /// bölgesi düz). Örtülü ölüler (kan yok), yere düşmüş sancaklar, kırık mızraklar. Yol boyunca askerlerin kendi
    /// aralarında konuştukları duyulur — zehir meselesi dahil; hiçbiri çözülmez, oyun hüküm vermez. Biri bey geçerken
    /// susar. 2026-12-05 (baba savaşta ölür): ırmak kıyısında babanın örtülü naaşı yatar (yüzü örtülü, kavuğu yanında, yağız atı
    /// boş bekler). Şehzade durur; Turgut "Beni çıkarmaya indi." der; Alp Ağa döner ve ilk kez "Beyim." der, herkes eğilir —
    /// kahraman burada bey olur. İç ses: "Ben istemedim ki." Sonra Alp Ağa kayıpları sözle bildirir (sayı ekranı yok), elçi gelir
    /// ya da düşman çekilir. En sonda iç ses: "Ağır mı?" — "Değil, baba." — "Ağırmış."
    /// </summary>
    public partial class BattlefieldManager
    {
        private bool _walkActive;
        private float _walkTime;
        private bool _reachedAlp;
        private bool _walkHinted;
        private DivanFigure _alpFoot, _lalaFoot, _turgutFoot, _groom;
        private BattlefieldRider _kir;
        private Transform _afterRoot;

        private class Aside
        {
            public Vector3 Pos;
            public DivanFigure A, B;
            public string[] Lines;
            public bool[] FromB;
            public bool Silent;
            public bool Done;
            public bool Bowed;
        }

        private readonly List<Aside> _asides = new List<Aside>();
        private bool _asideRunning;

        private Mesh _bodyMesh, _debrisMesh;
        private readonly List<Matrix4x4>[] _bodyLists = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };
        private readonly List<Matrix4x4> _debrisList = new List<Matrix4x4>();
        private Matrix4x4[][] _bodyArrays;
        private Matrix4x4[] _debrisArray;
        private RenderParams[] _bodyRp;
        private RenderParams[] _debrisRp;

        private class Puff
        {
            public Transform T;
            public Renderer R;
            public Vector3 Origin;
            public float Age;
            public float Life;
        }

        private readonly List<Puff> _puffs = new List<Puff>();
        private MaterialPropertyBlock _mpb;
        private float _crowTimer = 6f;

        private static float PathX(float z)
        {
            return Mathf.Sin(z * 0.08f) * 2.5f;
        }

        // ------------------------------------------------------------------
        // Evre 5
        // ------------------------------------------------------------------
        private IEnumerator AftermathPhase()
        {
            _outcome = ComputeOutcome();
            Debug.Log("[Battlefield] Sonuç: " + _outcome + " (kayıp oranı " + _lossFraction.ToString("0.00") + ", "
                      + (_charged ? "hücuma kalktı" : "tepede kaldı") + ")");

            _hud.SetFadeImmediate(1f);
            _hud.HideSubtitle();
            _callouts.Clear();
            _hud.SetOrders(null);
            _hud.SetPrompt(null);
            _hud.SetDot(false);
            _hud.SetCinematic(false);
            _commandActive = false;
            _chargeActive = false;
            _inAftermath = true;

            for (int i = 0; i < _units.Count; i++)
            {
                _units[i].SetAllHidden(true);
                _units[i].Visible = false;
            }
            _volleys.Clear();
            _alp.gameObject.SetActive(false);
            _lala.gameObject.SetActive(false);
            _herald.gameObject.SetActive(false);
            _turgut.gameObject.SetActive(false);
            _rider.AutoTarget = null;
            _rider.SetVisualVisible(false);
            _rider.enabled = false;
            _sword.ShowImmediate(false);

            // kuşluk vakti, dumanlı pus
            StoryTimeOfDay.Preset p = StoryTimeOfDay.Get(StoryTimeOfDay.Stage.MidMorning);
            p.FogColor = Color.Lerp(p.FogColor, new Color(0.56f, 0.55f, 0.53f), 0.55f);
            p.FogDensity *= 1.9f;
            p.SunIntensity *= 0.82f;
            p.SkyColor = Color.Lerp(p.SkyColor, new Color(0.66f, 0.66f, 0.66f), 0.45f);
            BattlefieldWorld.ApplyTime(_world, mainCamera, p, 1f);
            _mist = 0.3f;

            _audio.StopMehterCharge();
            _audio.SetMehter(0f);
            _audio.SetDin(0f);
            _audio.SetHeart(0f);
            _audio.SetWind(0.42f);
            _audio.SetFire(0.2f);

            BuildAftermathScene();

            GameObject wgo = new GameObject("BF_Walker");
            wgo.transform.SetParent(transform, false);
            _walker = wgo.AddComponent<FirstPersonController>();
            _walker.eyeHeight = 1.68f;
            _walker.walkSpeed = 2.1f;
            _walker.sprintSpeed = 3.0f;
            _walker.jumpVelocity = 0f;
            _walker.worldBoundaryRadius = 80f;
            _walker.headBobAmount = 0.02f;
            _walker.headSwayAmount = 0.01f;
            _walker.Initialize(mainCamera, new Vector3(0.5f, 0f, 7f), 0f);
            mainCamera.fieldOfView = 66f;
            LockCursor();

            yield return new WaitForSeconds(0.6f);
            _hud.FadeTo(0f, 3f);
            _hud.Caption("Kuşluk vakti", 3.5f);
            ObjectiveHUD.Set("Alp Ağa'nın yanına yürü", "Irmak kıyısında seni bekliyor.");
            _hud.SetControls(GameInput.Hint("WASD: Yürü  •  Fare: Bak  •  Tab: Çıkış", "Sol çubuk: Yürü  •  Sağ çubuk: Bak  •  View: Çıkış"));
            _walkActive = true;
            _walkTime = 0f;

            while (!_reachedAlp) yield return null;

            // --- Babanın naaşı, ilk "Beyim." ---
            _walkActive = false;
            while (_asideRunning) yield return null;
            _walker.SetInputLocked(true);
            LockCursor();
            _hud.SetControls("");
            _hud.SetCinematic(true);
            ObjectiveHUD.Hide();
            yield return FatherBodyRoutine();

            // --- Alp Ağa'nın raporu ---
            yield return ReportLines();
            if (_outcome == "agir") yield return EnemyRetreats();
            else yield return EnvoyComes();

            // --- yalnız kalır ---
            _alpFoot.WalkPath(new[] { new Vector3(-3f, 0f, 43f), new Vector3(-6f, 0f, 40f) }, 1.1f);
            yield return new WaitForSeconds(1.2f);
            yield return SayWaitFigure(BattlefieldHud.SpeakerLala, "“Kılıcını sil, beyim. Kınına öyle koy.”", 3.4f, _lalaFoot);
            _lalaFoot.WalkPath(new[] { new Vector3(-2.5f, 0f, 42f), new Vector3(-5f, 0f, 39.5f) }, 0.9f);
            yield return new WaitForSeconds(1.5f);
            yield return LookAtSmooth(mainCamera.transform.position + Flatten(mainCamera.transform.forward) * 4f + Vector3.down * 1.1f, 1.4f);

            _sword.Show(true);
            _sword.Hold(true);
            yield return new WaitForSeconds(2.6f);
            yield return SayWait(BattlefieldHud.SpeakerFatherMemory, "“Ağır mı?”", 2.8f, null, 0.5f);
            yield return SayWait(BattlefieldHud.SpeakerChildMemory, "“Değil, baba.”", 2.6f, null, 0.5f);
            yield return SayWait(BattlefieldHud.SpeakerFatherMemory, "“Olur. Alışırsın. Ben de alıştım.”", 3.8f, null, 2.2f);
            yield return SayWait(BattlefieldHud.SpeakerThought, "“Ağırmış.”", 3.6f, null, 1.2f);
            _sword.Hold(false);
            _sword.Show(false);
            ObjectiveHUD.Hide();
            _hud.FadeTo(1f, 3.5f);
            _audio.SetWind(0.15f);
            _audio.SetFire(0f);
            yield return new WaitForSeconds(4f);
        }

        private static Vector3 Flatten(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        private IEnumerator SayWaitFigure(string speaker, string text, float dur, DivanFigure who, float gap = 0.35f)
        {
            ShowLine(speaker, text, dur);
            if (who != null) who.TalkFor(dur * 0.85f);
            FeltTalk(who, dur * 0.85f);
            yield return LineWait(dur + gap);
            FeltStopTalk(who);
        }

        private IEnumerator LookAtSmooth(Vector3 target, float seconds)
        {
            Quaternion from = mainCamera.transform.rotation;
            Vector3 d = target - mainCamera.transform.position;
            if (d.sqrMagnitude < 0.0001f) yield break;
            Quaternion to = Quaternion.LookRotation(d.normalized, Vector3.up);
            Vector3 e = to.eulerAngles;
            to = Quaternion.Euler(e.x, e.y, 0f);
            float t = 0f;
            while (t < seconds)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                mainCamera.transform.rotation = Quaternion.Slerp(from, to, k);
                yield return null;
            }
        }

        private IEnumerator ReportLines()
        {
            string a1, a2;
            if (_outcome == "iyi")
            {
                a1 = "“Hat tuttu, beyim. Kaybımız az… az ama var.”";
                a2 = "“Bir avuç yiğit. Adlarını yazdırırım; köylerine haber gider.”";
            }
            else if (_outcome == "pahali")
            {
                a1 = "“Meydan bizde kaldı, beyim. Ama azabın yarısı yok.”";
                a2 = "“Turgut'un akıncılarından da çoğu. Bugün çok ocak söndü.”";
            }
            else
            {
                a1 = "“Ağır oldu, beyim. Azap bölüğü dağıldı, sipahiden de çok yiğit düştü.”";
                a2 = "“Karaca ırmağın ötesine döndü… Buna zafer demek bana düşmez.”";
            }
            yield return SayWaitFigure(BattlefieldHud.SpeakerAlp, a1, 3.8f, _alpFoot);
            yield return SayWaitFigure(BattlefieldHud.SpeakerAlp, a2, 4.2f, _alpFoot);
            if (_stayed)
            {
                yield return SayWaitFigure(BattlefieldHud.SpeakerAlp, "“Turgut'u ben çıkardım. Babanıza… yetişemedim.”", 3.8f, _alpFoot);
                yield return SayWaitFigure(BattlefieldHud.SpeakerTurgut, "“Alp Ağa yetişti, beyim. Sağ olsun.”", 3f, _turgutFoot);
            }
            else
            {
                yield return SayWaitFigure(BattlefieldHud.SpeakerAlp, "“Babanızın ardından indiniz. Kimse yetişemezdi; siz de.”", 3.8f, _alpFoot);
                yield return SayWaitFigure(BattlefieldHud.SpeakerTurgut, "“Borcum var, beyim.”", 2.6f, _turgutFoot);
            }
        }

        private IEnumerator EnvoyComes()
        {
            BattlefieldRider envoy = BattlefieldRider.Create("Elci", RiderStyle.Envoy, new Vector3(34f, 0f, 44.5f), -90f, _afterRoot);
            AttachFeltRider(envoy, FeltCharacterId.Genc, FeltCharacterId.At4);   // elçi genç, koyu at; ak bayrak görünür kalır
            envoy.RideTo(new Vector3(7.5f, 0f, 45.5f), 3f);
            yield return SayWaitFigure(BattlefieldHud.SpeakerAlp, "“Ak bayrak. Karaca'nın elçisi.”", 2.8f, _alpFoot);
            float w = 0f;
            while (envoy.IsMoving && w < 10f)
            {
                w += Time.deltaTime;
                yield return null;
            }
            envoy.FacePoint(_walker.transform.position);
            yield return LookAtSmooth(envoy.HeadPosition, 1f);
            yield return SayWait(BattlefieldHud.SpeakerEnvoy, "“Karaca Bey selam eder. Irmağın berisi sizindir, der.”", 3.6f, envoy, 0.4f);
            yield return SayWait(BattlefieldHud.SpeakerEnvoy, "“Şartlarınızı sorar.”", 2.4f, envoy, 0f);
            yield return new WaitForSeconds(2.2f); // bey bir şey söylemez
            yield return SayWaitFigure(BattlefieldHud.SpeakerAlp, "“…Beyim?”", 2f, _alpFoot, 0.8f);
            yield return SayWaitFigure(BattlefieldHud.SpeakerLala, "“Yarın. Bugün ölüler gömülür.”", 3.2f, _lalaFoot);
            envoy.RideTo(new Vector3(36f, 0f, 45f), 3.2f);
            yield return LookAtSmooth(_alpFoot.HeadPosition, 1.2f);
        }

        private IEnumerator EnemyRetreats()
        {
            // ırmağın ötesinde çekilen kol
            _enemy.Visible = true;
            _enemy.Routing = false;
            _enemy.Broken = false;
            _enemy.Morale = 0.4f;
            for (int i = 0; i < _enemy.S.Length; i++)
            {
                _enemy.S[i].Hidden = i % 3 == 0; // seyrelmiş
                _enemy.S[i].Dead = false;
                _enemy.S[i].Fall = 0f;
                _enemy.S[i].HasOverride = false;
            }
            if (_enemy.Banner != null) _enemy.Banner.gameObject.SetActive(true);
            _enemy.Teleport(new Vector3(-6f, 0f, 78f), 0f);
            _enemy.SetTarget(BattlefieldWorld.CampCenter, 1.4f);
            yield return LookAtSmooth(new Vector3(-6f, 2f, 78f), 1.4f);
            yield return SayWaitFigure(BattlefieldHud.SpeakerAlp, "“Çekiliyorlar. Elçi bile yollamadılar.”", 3.2f, _alpFoot);
            yield return SayWaitFigure(BattlefieldHud.SpeakerLala, "“Bir daha gelirler. Sen de bir daha durursun karşılarında.”", 4f, _lalaFoot);
            yield return LookAtSmooth(_alpFoot.HeadPosition, 1.2f);
        }

        // ------------------------------------------------------------------
        // Yürüyüş
        // ------------------------------------------------------------------
        private void WalkTick(float dt)
        {
            _walkTime += dt;
            Vector3 p = _walker.transform.position;

            for (int i = 0; i < _asides.Count; i++)
            {
                Aside a = _asides[i];
                float d = Flat(p, a.Pos);
                if (!a.Done && !_asideRunning && d < 7.5f) StartCoroutine(RunAside(a));
                if (a.Done && !a.Bowed && d < 3.2f)
                {
                    a.Bowed = true;
                    if (a.A != null) a.A.Bow(1.3f, 0.35f);
                    if (a.B != null) a.B.Bow(1.3f, 0.35f);
                }
            }

            if (!_walkHinted && _walkTime > 45f)
            {
                _walkHinted = true;
                Callout(BattlefieldHud.SpeakerLala, "“Şehzadem… buradayız.”", 2.4f);
                _alpFoot.Point(2.4f);
            }

            if (!_reachedAlp && (Flat(p, _alpFoot.transform.position) < 3.4f || p.z > 41.5f)) _reachedAlp = true;

            _crowTimer -= dt;
            if (_crowTimer <= 0f)
            {
                _crowTimer = Random.Range(9f, 16f);
                _audio.PlayAt("crow", p + new Vector3(Random.Range(-25f, 25f), 8f, Random.Range(5f, 30f)), 0.6f);
            }
        }

        private IEnumerator RunAside(Aside a)
        {
            _asideRunning = true;
            a.Done = true;
            for (int i = 0; i < a.Lines.Length; i++)
            {
                bool b = a.FromB[i];
                DivanFigure who = b ? a.B : a.A;
                string speaker = b ? BattlefieldHud.SpeakerSoldier2 : BattlefieldHud.SpeakerSoldier;
                float dur = Mathf.Clamp(1.6f + a.Lines[i].Length * 0.045f, 2.2f, 4.4f);
                ShowLine(speaker, a.Lines[i], dur);
                if (who != null) who.TalkFor(dur * 0.85f);
                FeltTalk(who, dur * 0.85f);
                yield return LineWait(dur + 0.4f);
                FeltStopTalk(who);
            }
            if (a.Silent)
            {
                // bey yaklaşınca susar
                float w = 0f;
                while (_walker != null && Flat(_walker.transform.position, a.Pos) > 4.5f && w < 6f)
                {
                    w += Time.deltaTime;
                    yield return null;
                }
                ShowLine("", "<i><color=#C9C2B2>(Seni görünce susuyor.)</color></i>", 2.6f);
                if (a.A != null)
                {
                    a.A.SetTalking(false);
                    FeltStopTalk(a.A);
                    a.A.FacePoint(_walker.transform.position, false);
                    a.A.Bow(1.4f, 0.5f);
                }
                a.Bowed = true;
                yield return LineWait(2.8f);
            }
            _asideRunning = false;
        }

        // ------------------------------------------------------------------
        // Sahne
        // ------------------------------------------------------------------
        private void BuildAftermathScene()
        {
            _afterRoot = new GameObject("BF_Aftermath").transform;
            _afterRoot.SetParent(transform, false);
            System.Random rng = new System.Random(_outcome == "iyi" ? 3 : _outcome == "pahali" ? 5 : 7);

            // insanlar
            _alpFoot = DivanFigure.Create("AlpAga_Yaya", DivanFigureStyle.Notable, new Vector3(0.8f, 0f, 45.2f), _afterRoot, 1);
            _alpFoot.FacePoint(new Vector3(0f, 0f, 30f), true);
            _lalaFoot = DivanFigure.Create("Lala_Yaya", DivanFigureStyle.Lala, new Vector3(-1.7f, 0f, 44.4f), _afterRoot);
            _lalaFoot.FacePoint(new Vector3(0f, 0f, 30f), true);
            _turgutFoot = DivanFigure.Create("Turgut_Yaya", DivanFigureStyle.Notable, new Vector3(3.6f, 0f, 43.2f), _afterRoot, 2);
            _turgutFoot.SitAt(new Vector3(3.6f, 0f, 43.2f), new Vector3(0f, 0f, 38f), true);
            _kir = BattlefieldRider.Create("Kir", RiderStyle.Guard, new Vector3(-6f, 0f, 42.6f), 80f, _afterRoot, true);
            _groom = DivanFigure.Create("Seyis", DivanFigureStyle.Kapikulu, new Vector3(-5.2f, 0f, 41.4f), _afterRoot, 3);
            _groom.FacePoint(_kir.transform.position, true);
            // keçe: Alp Ağa (yaşlı), Lala (ayakta → tam boy), Turgut (genç; bağdaş: rig çöküş kadar iner), seyis (genç), eğerli Kır
            AttachFeltFoot(_alpFoot, FeltCharacterId.Buyuk);
            AttachFeltFoot(_lalaFoot, FeltCharacterId.Lala);
            AttachFeltFoot(_turgutFoot, FeltCharacterId.Genc);
            AttachFeltFoot(_groom, FeltCharacterId.Genc);
            AttachFeltRider(_kir, FeltCharacterId.Genc, FeltCharacterId.KirEgerli);
            BuildFatherBody();


            // fısıltılar
            AddAside(new Vector3(-4.6f, 0f, 14.6f), new Vector3(-3.3f, 0f, 13.3f), true, true,
                new[] { "“Ağabeyi ölmeseydi bugün o mu önde giderdi?”", "“Sus. Ölünün yanında bu konuşulmaz.”" }, new[] { false, true }, false);
            AddAside(new Vector3(4.4f, 0f, 22.2f), new Vector3(5.5f, 0f, 21.4f), false, false,
                new[] { "“Şerbeti kim verdi, bilen yok.”", "“Bilen susar, bilmeyen konuşur. Sen hangisisin?”" }, new[] { false, true }, false);
            AddAside(new Vector3(-4.9f, 0f, 30.1f), new Vector3(-6.0f, 0f, 29.0f), false, true,
                new[] { "“Gülbahar Hatun'un adamları kampta yoktu, dikkat ettin mi?”",
                        "“Nigâr Hatun'un da karnı burnunda… Doğan oğlan olursa, her şey yeniden değişir.”" }, new[] { false, true }, false);
            if (_charged)
            {
                AddAside(new Vector3(4.6f, 0f, 35.4f), new Vector3(5.7f, 0f, 36.3f), false, false,
                    new[] { "“Yaşlı bey öne atıldı. Şehzade de ardından indi, gördün mü?”", "“Gördüm. Yetişemedi.”" }, new[] { false, true }, false);
            }
            else
            {
                AddAside(new Vector3(4.6f, 0f, 35.4f), new Vector3(5.7f, 0f, 36.3f), false, false,
                    new[] { "“Yaşlı bey öne atıldı. Kimse tutamadı.”", "“Şehzade tepede kaldı. …İnse ne değişirdi?”" }, new[] { false, true }, false);
            }
            AddAside(new Vector3(2.3f, 0f, 39.6f), new Vector3(3.3f, 0f, 40.6f), false, true,
                new[] { "“Derler ki o gece şerbeti ilk tadan—”" }, new[] { false }, true);

            // örtülü ölüler (kan yok), dağınık silahlar, düşmüş sancaklar
            _bodyMesh = BattlefieldMeshes.Covered();
            _debrisMesh = BattlefieldMeshes.Debris();
            int bodies = _outcome == "iyi" ? 24 : _outcome == "pahali" ? 36 : 50;
            int placed = 0, guard = 0;
            while (placed < bodies && guard++ < 2000)
            {
                float x = -19f + (float)rng.NextDouble() * 38f;
                float z = 8f + (float)rng.NextDouble() * 32f;
                if (Mathf.Abs(x - PathX(z)) < 2.4f) continue;
                if (NearAside(x, z, 1.8f)) continue;
                float yaw = (float)rng.NextDouble() * 360f;
                _bodyLists[placed % 3].Add(Matrix4x4.TRS(BattlefieldWorld.Ground(x, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one));
                placed++;
            }
            // oturan askerlerin yanındaki örtülü yoldaş
            _bodyLists[0].Add(Matrix4x4.TRS(new Vector3(-4.0f, 0f, 16.2f), Quaternion.Euler(0f, 80f, 0f), Vector3.one));
            for (int i = 0; i < 30; i++)
            {
                float x = -20f + (float)rng.NextDouble() * 40f;
                float z = 7f + (float)rng.NextDouble() * 36f;
                if (Mathf.Abs(x - PathX(z)) < 1.4f) continue;
                _debrisList.Add(Matrix4x4.TRS(BattlefieldWorld.Ground(x, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Vector3.one));
            }
            _bodyArrays = new Matrix4x4[3][];
            Color[] cloth = { new Color(0.66f, 0.60f, 0.50f), new Color(0.50f, 0.49f, 0.46f), new Color(0.44f, 0.36f, 0.28f) };
            _bodyRp = new RenderParams[3];
            for (int i = 0; i < 3; i++)
            {
                _bodyArrays[i] = _bodyLists[i].ToArray();
                _bodyRp[i] = new RenderParams(BattlefieldMaterials.Get(cloth[i], 0.05f));
                _bodyRp[i].shadowCastingMode = ShadowCastingMode.On;
                _bodyRp[i].receiveShadows = true;
                _bodyRp[i].worldBounds = new Bounds(new Vector3(0f, 0f, 26f), new Vector3(80f, 10f, 60f));
            }
            _debrisArray = _debrisList.ToArray();
            _debrisRp = new RenderParams[2];
            _debrisRp[0] = new RenderParams(BattlefieldMaterials.Get(new Color(0.36f, 0.26f, 0.16f)));
            _debrisRp[1] = new RenderParams(BattlefieldMaterials.Get(new Color(0.45f, 0.40f, 0.34f), 0.3f, 0.3f));
            for (int i = 0; i < 2; i++) _debrisRp[i].worldBounds = new Bounds(new Vector3(0f, 0f, 26f), new Vector3(80f, 10f, 60f));

            Color[] banners = { ColAzap, ColKaraca, ColAkinci, ColKaraca, ColSipahi };
            for (int i = 0; i < banners.Length; i++)
            {
                float z = 11f + i * 6.5f + (float)rng.NextDouble() * 2f;
                float x = (i % 2 == 0 ? -1f : 1f) * (5f + (float)rng.NextDouble() * 8f);
                BattlefieldBanner b = BattlefieldBanner.Create("DusmusSancak_" + i, _afterRoot, banners[i], new Color(0.5f, 0.45f, 0.3f), 4.2f);
                b.transform.position = BattlefieldWorld.Ground(x, z);
                b.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                b.Lying = true;
            }

            // duman sütunları
            Material smoke = BattlefieldMaterials.Soft(new Color(0.34f, 0.33f, 0.32f, 0.4f));
            if (smoke != null)
            {
                Mesh quad = BattlefieldWorld.BuildQuad();
                Vector3[] sources = { new Vector3(-13f, 0f, 21f), new Vector3(15f, 0f, 31f), new Vector3(-32f, 0f, 37f), new Vector3(26f, 0f, 12f), new Vector3(-9f, 0f, 49f), new Vector3(-48f, 0f, 40f) };
                for (int s = 0; s < sources.Length; s++)
                {
                    // için için yanan araba / ateş kalıntısı
                    TrainingVisualUtils.CreatePart("Embers", PrimitiveType.Cube, _afterRoot, BattlefieldWorld.Ground(sources[s]) + Vector3.up * 0.2f,
                        new Vector3(0f, s * 40f, 0f), new Vector3(1.6f, 0.4f, 1.1f), BattlefieldMaterials.Emissive(new Color(0.12f, 0.09f, 0.08f), new Color(0.55f, 0.16f, 0.04f)));
                    for (int k = 0; k < 9; k++)
                    {
                        GameObject go = new GameObject("Smoke_" + s + "_" + k);
                        go.transform.SetParent(_afterRoot, false);
                        go.AddComponent<MeshFilter>().sharedMesh = quad;
                        MeshRenderer mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = smoke;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        Puff pf = new Puff { T = go.transform, R = mr, Origin = BattlefieldWorld.Ground(sources[s]), Life = 10f + k * 0.3f };
                        pf.Age = k / 9f * pf.Life;
                        _puffs.Add(pf);
                    }
                }
                _mpb = new MaterialPropertyBlock();
            }
        }

        private bool NearAside(float x, float z, float r)
        {
            for (int i = 0; i < _asides.Count; i++)
            {
                Aside a = _asides[i];
                if (Mathf.Abs(a.Pos.x - x) < r + 1f && Mathf.Abs(a.Pos.z - z) < r + 1f) return true;
            }
            if (Mathf.Abs(x - 0.8f) < 5f && z > 40f) return true;
            return false;
        }

        private void AddAside(Vector3 pa, Vector3 pb, bool aSits, bool bSits, string[] lines, bool[] fromB, bool silent)
        {
            Aside a = new Aside { Pos = (pa + pb) * 0.5f, Lines = lines, FromB = fromB, Silent = silent };
            a.A = DivanFigure.Create("Asker_" + _asides.Count + "A", _asides.Count % 2 == 0 ? DivanFigureStyle.Kapikulu : DivanFigureStyle.Notable, pa, _afterRoot, _asides.Count);
            a.B = DivanFigure.Create("Asker_" + _asides.Count + "B", _asides.Count % 2 == 0 ? DivanFigureStyle.Notable : DivanFigureStyle.Kapikulu, pb, _afterRoot, _asides.Count + 3);
            if (aSits) a.A.SitAt(pa, pb, true);
            else a.A.FacePoint(pb, true);
            if (bSits) a.B.SitAt(pb, pa, true);
            else a.B.FacePoint(pa, true);
            // keçe: konuşan askerler (nefer) genç
            AttachFeltFoot(a.A, FeltCharacterId.Genc);
            AttachFeltFoot(a.B, FeltCharacterId.Genc);
            _asides.Add(a);
        }

        private void RenderAftermath()
        {
            if (!_inAftermath || _bodyArrays == null) return;
            for (int i = 0; i < 3; i++)
            {
                if (_bodyArrays[i].Length > 0) Graphics.RenderMeshInstanced(_bodyRp[i], _bodyMesh, 0, _bodyArrays[i], _bodyArrays[i].Length, 0);
            }
            if (_debrisArray.Length > 0)
            {
                Graphics.RenderMeshInstanced(_debrisRp[0], _debrisMesh, 0, _debrisArray, _debrisArray.Length, 0);
                Graphics.RenderMeshInstanced(_debrisRp[1], _debrisMesh, 1, _debrisArray, _debrisArray.Length, 0);
            }

            // duman
            float dt = Time.deltaTime;
            Vector3 cp = mainCamera.transform.position;
            for (int i = 0; i < _puffs.Count; i++)
            {
                Puff pf = _puffs[i];
                pf.Age += dt;
                if (pf.Age > pf.Life) pf.Age -= pf.Life;
                float k = pf.Age / pf.Life;
                Vector3 pos = pf.Origin + new Vector3(Mathf.Sin(k * 3f + i) * 0.6f + k * 4f, 0.8f + k * 11f, k * 1.5f);
                pf.T.position = pos;
                float s = Mathf.Lerp(1.6f, 7.5f, k);
                pf.T.localScale = new Vector3(s, s, 1f);
                Vector3 d = pos - cp;
                if (d.sqrMagnitude > 0.01f) pf.T.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                if (_mpb != null)
                {
                    float a = Mathf.Clamp01(k * 6f) * (1f - k) * 0.55f;
                    _mpb.SetColor("_BaseColor", new Color(0.34f, 0.33f, 0.32f, a));
                    pf.R.SetPropertyBlock(_mpb);
                }
            }

            // yürüyüş alanı sınırı (düz zemin; ırmağa ve yamaçlara çıkılmaz)
            if (_walker != null && _walker.enabled && _walkActive)
            {
                Vector3 p = _walker.transform.position;
                Vector3 c = new Vector3(Mathf.Clamp(p.x, -16f, 16f), p.y, Mathf.Clamp(p.z, 3f, 46f));
                if ((c - p).sqrMagnitude > 0.000001f)
                {
                    _walker.transform.position = c;
                    mainCamera.transform.position += c - p;
                }
            }
        }
    }
}
