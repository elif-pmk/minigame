using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;

namespace MiniGames.WarCouncil
{
    /// <summary>
    /// Ordugâh girişi (Chapter III açılışı) için ek kurulum: kuzeydeki çadırlar, çadır/ateş/at çarpışmaları, otağ kapısının
    /// dışarıdan [E] ile açılan eşiği, hekimin çadır önü, aşçının kazanı, saka çocuğunun su fıçısı, ırmağın öbür yakasında
    /// Karaca'nın ateşleri ve şafakta seyisin tuttuğu eğerli at (Kır). Işık: akşamüstü (gün batımı ile alacakaranlık arası),
    /// otağa girince gece iç mekânı, sonda şafak (GoDawn).
    /// </summary>
    public partial class WarCouncilEnvironment
    {
        // Ordugâh sınırı (oyuncu bu dikdörtgenin dışına çıkmaz)
        public const float CampMinX = -24f, CampMaxX = 24f, CampMinZ = -16f, CampMaxZ = 50f;

        public Vector3 CampSpawn => new Vector3(1.0f, 0f, 46f);
        public float CampSpawnYaw => 0f; // ırmağa, Karaca'nın ateşlerine bakar; otağ arkada (güneyde)
        public Vector3 GossipFire => new Vector3(-2f, 0f, 17f);
        public Vector3 HekimStation => new Vector3(5.2f, 0f, 20.5f);
        public Vector3 CauldronPos => new Vector3(-6.8f, 0f, 29.5f);
        public Vector3 BarrelPos => new Vector3(-2.7f, 0f, 6.1f);
        public Vector3 AkinciFire => new Vector3(10f, 0f, 4f);
        public Vector3 KirPos => new Vector3(5.0f, 0f, 6.0f);
        public Vector3 LalaDoorPos => new Vector3(-1.2f, 0f, DoorZ + 1.9f);

        public Transform KirSaddle { get; private set; }
        /// <summary>Babanın atı (yağız, al haşalı). Yalnızca şafakta görünür; baba eğerdedir (WarCouncilFather.cs).</summary>
        public Transform FatherHorse { get; private set; }
        public Vector3 FatherHorsePos => new Vector3(3.0f, 0f, 10.8f);

        /// <summary>Kır'ın 2D keçe görünümü (KirEgerli; eğer çizimde var, 3D eğer gizli).</summary>
        public FeltCharacterView KirFelt { get; private set; }
        /// <summary>Babanın yağız atının 2D keçe görünümü (At4; kameraya döner, başı gittiği yöne).</summary>
        public FeltCharacterView FatherHorseFelt { get; private set; }

        private BoxCollider _doorBlocker;
        private GameObject _enterTrigger;
        private GameObject _kir;
        private GameObject _kirTrigger;
        private readonly List<Light> _campLights = new List<Light>();

        private void BuildCampPrologue()
        {
            Transform t = Group("CampPrologue");
            Material canvasA = M(0.82f, 0.76f, 0.62f, 0.08f);
            Material canvasB = M(0.62f, 0.52f, 0.38f, 0.08f);
            Material red = M(0.52f, 0.11f, 0.09f, 0.1f);
            Material log = M(0.22f, 0.14f, 0.08f, 0.2f);
            Material wood = M(0.36f, 0.24f, 0.13f, 0.25f);
            Material ember = TrainingVisualUtils.CreateMaterial(new Color(0.5f, 0.12f, 0.04f), 0.2f, 0f, new Color(1.4f, 0.4f, 0.08f));

            // Kuzeydeki çadırlar (ırmak tarafı); yol ortada açık kalır
            Vector3[] tents =
            {
                new Vector3(-9f, 0f, 33f), new Vector3(11f, 0f, 34f), new Vector3(-15f, 0f, 24f), new Vector3(16f, 0f, 26f),
                new Vector3(-8f, 0f, 41f), new Vector3(9.5f, 0f, 43f), new Vector3(-16f, 0f, 36f), new Vector3(17f, 0f, 38f)
            };
            for (int i = 0; i < tents.Length; i++)
            {
                float r = 1.7f + (i % 3) * 0.3f;
                Transform tt = new GameObject("CampTentN_" + i).transform;
                tt.SetParent(t, false);
                tt.position = tents[i];
                BuildTentShell(tt, tents[i], r, 1.4f, 3.0f + (i % 2) * 0.35f, false, i % 2 == 0 ? canvasB : canvasA, red, canvasA, i % 3 == 1 ? red : canvasB);
                AddTentCollider(tt, r);
            }

            // Otağ kapısı: dışarıdan bakılınca "[E] Otağa gir" (kapının hemen önünde, tetikleyici)
            _enterTrigger = new GameObject("EnterInteract");
            _enterTrigger.transform.SetParent(t, false);
            _enterTrigger.transform.position = new Vector3(0f, 1.1f, DoorZ + 0.3f);
            BoxCollider et = _enterTrigger.AddComponent<BoxCollider>();
            et.isTrigger = true;
            et.size = new Vector3(DoorWidth, 2.1f, 0.4f);
            WarInteractable ei = _enterTrigger.AddComponent<WarInteractable>();
            ei.Kind = WarInteractKind.Enter;
            ei.Id = "enter";
            _enterTrigger.SetActive(false);

            // Hekimin çadır önü: alçak sehpa, ot demetleri, kavanozlar, fener
            Vector3 hs = HekimStation;
            GameObject table = Part("HekimSehpa", PrimitiveType.Cube, t, hs + new Vector3(0.9f, 0.35f, 0.9f), new Vector3(0f, 20f, 0f), new Vector3(1.0f, 0.06f, 0.6f), wood);
            table.name = "HekimSehpa";
            Part("SehpaLeg", PrimitiveType.Cube, t, hs + new Vector3(0.9f, 0.16f, 0.9f), new Vector3(0f, 20f, 0f), new Vector3(0.8f, 0.32f, 0.4f), M(0.26f, 0.17f, 0.09f, 0.2f));
            Material herb = M(0.36f, 0.46f, 0.24f, 0.1f);
            Material herb2 = M(0.52f, 0.42f, 0.22f, 0.1f);
            Material jar = M(0.62f, 0.50f, 0.36f, 0.5f);
            for (int i = 0; i < 4; i++)
            {
                Part("OtDemeti", PrimitiveType.Capsule, t, hs + new Vector3(0.6f + i * 0.18f, 0.43f, 0.8f + i * 0.06f), new Vector3(90f, 20f + i * 15f, 0f),
                    new Vector3(0.06f, 0.12f, 0.06f), i % 2 == 0 ? herb : herb2);
            }
            for (int i = 0; i < 3; i++)
            {
                Part("Kavanoz", PrimitiveType.Cylinder, t, hs + new Vector3(0.75f + i * 0.2f, 0.45f, 1.05f), Vector3.zero, new Vector3(0.08f, 0.06f, 0.08f), jar);
            }
            GameObject hsCol = new GameObject("HekimSehpaCollider");
            hsCol.transform.SetParent(t, false);
            hsCol.transform.position = hs + new Vector3(0.9f, 0.3f, 0.9f);
            hsCol.transform.rotation = Quaternion.Euler(0f, 20f, 0f);
            hsCol.AddComponent<BoxCollider>().size = new Vector3(1.05f, 0.6f, 0.65f);
            Material glow = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.75f, 0.4f), 0.5f, 0f, new Color(1.8f, 1.05f, 0.45f));
            Part("HekimFenerDirek", PrimitiveType.Cylinder, t, hs + new Vector3(0.2f, 0.75f, 1.6f), Vector3.zero, new Vector3(0.04f, 0.75f, 0.04f), log);
            Part("HekimFener", PrimitiveType.Cylinder, t, hs + new Vector3(0.2f, 1.55f, 1.6f), Vector3.zero, new Vector3(0.13f, 0.1f, 0.13f), glow);
            AddCampLight("HekimFener", hs + new Vector3(0.2f, 1.6f, 1.6f), new Color(1f, 0.66f, 0.34f), 1.4f, 6f);

            // Aşçının kazanı: taşlar, ateş, büyük bakır kazan
            Vector3 cp = CauldronPos;
            Material stone = M(0.42f, 0.40f, 0.38f, 0.15f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                Part("OcakTasi", PrimitiveType.Sphere, t, cp + new Vector3(Mathf.Sin(a) * 0.62f, 0.12f, Mathf.Cos(a) * 0.62f), Vector3.zero, new Vector3(0.3f, 0.22f, 0.26f), stone);
            }
            Part("OcakKoru", PrimitiveType.Sphere, t, cp + Vector3.up * 0.1f, Vector3.zero, new Vector3(0.7f, 0.14f, 0.7f), ember);
            Part("Kazan", PrimitiveType.Sphere, t, cp + Vector3.up * 0.55f, Vector3.zero, new Vector3(0.95f, 0.6f, 0.95f), M(0.42f, 0.26f, 0.14f, 0.6f, 0.7f));
            Part("KazanAgiz", PrimitiveType.Cylinder, t, cp + Vector3.up * 0.82f, Vector3.zero, new Vector3(0.78f, 0.02f, 0.78f), M(0.30f, 0.22f, 0.12f, 0.7f));
            Part("Kepce", PrimitiveType.Cylinder, t, cp + new Vector3(0.25f, 1.0f, 0f), new Vector3(0f, 0f, 25f), new Vector3(0.025f, 0.4f, 0.025f), wood);
            GameObject cc = new GameObject("KazanCollider");
            cc.transform.SetParent(t, false);
            cc.transform.position = cp + Vector3.up * 0.5f;
            CapsuleCollider ccol = cc.AddComponent<CapsuleCollider>();
            ccol.radius = 0.75f;
            ccol.height = 1.0f;
            AddCampLight("KazanAtesi", cp + Vector3.up * 0.5f, new Color(1f, 0.5f, 0.2f), 1.5f, 6f);

            // Saka çocuğunun su fıçısı (otağ kapısının batısında)
            Vector3 bp = BarrelPos;
            Part("Fici", PrimitiveType.Cylinder, t, bp + Vector3.up * 0.45f, Vector3.zero, new Vector3(0.6f, 0.45f, 0.6f), M(0.40f, 0.26f, 0.14f, 0.25f));
            Part("FiciCember", PrimitiveType.Cylinder, t, bp + Vector3.up * 0.7f, Vector3.zero, new Vector3(0.62f, 0.03f, 0.62f), M(0.30f, 0.30f, 0.32f, 0.6f, 0.7f));
            Part("FiciCember2", PrimitiveType.Cylinder, t, bp + Vector3.up * 0.2f, Vector3.zero, new Vector3(0.62f, 0.03f, 0.62f), M(0.30f, 0.30f, 0.32f, 0.6f, 0.7f));
            Part("FiciSu", PrimitiveType.Cylinder, t, bp + Vector3.up * 0.9f, Vector3.zero, new Vector3(0.54f, 0.01f, 0.54f), M(0.20f, 0.30f, 0.36f, 0.9f));
            GameObject bc = new GameObject("FiciCollider");
            bc.transform.SetParent(t, false);
            bc.transform.position = bp + Vector3.up * 0.45f;
            CapsuleCollider bcol = bc.AddComponent<CapsuleCollider>();
            bcol.radius = 0.32f;
            bcol.height = 0.9f;

            // Irmağın öbür yakasında Karaca'nın ateşleri (uzak tepenin yamacında, akşamüstü görünür)
            Material enemyFire = TrainingVisualUtils.CreateMaterial(new Color(1f, 0.4f, 0.12f), 0.3f, 0f, new Color(3.2f, 1.0f, 0.25f));
            Random.State saved = Random.state;
            Random.InitState(4417);
            for (int i = 0; i < 14; i++)
            {
                float x = Random.Range(12f, 46f);
                float z = Random.Range(72f, 78f);
                // HillFar_0: merkez (30, -6, 90), yarıçaplar (35, 13, 20)
                float dx = (x - 30f) / 35f, dz = (z - 90f) / 20f;
                float k = 1f - dx * dx - dz * dz;
                float y = k > 0f ? -6f + 13f * Mathf.Sqrt(k) : 0f;
                Part("KaracaAtesi", PrimitiveType.Sphere, t, new Vector3(x, Mathf.Max(0.3f, y) + 0.2f, z), Vector3.zero, Vector3.one * 0.55f, enemyFire);
            }
            Random.state = saved;

            BuildKir(t, log);
            BuildFatherHorse(t);
        }

        private static void AddTentCollider(Transform tent, float r)
        {
            CapsuleCollider c = tent.gameObject.AddComponent<CapsuleCollider>();
            c.radius = r * 0.93f;
            c.height = 3.2f;
            c.center = new Vector3(0f, 1.6f, 0f);
        }

        private void AddCampLight(string name, Vector3 pos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject("Light_" + name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.enabled = false;
            _campLights.Add(l);
        }

        private void SetCampLights(bool on)
        {
            for (int i = 0; i < _campLights.Count; i++) if (_campLights[i] != null) _campLights[i].enabled = on;
        }

        /// <summary>Beyin atı Kır: kır donlu, eğerli, kuzeye (ırmağa) bakar. Yalnızca şafakta görünür.</summary>
        private void BuildKir(Transform parent, Material log)
        {
            Transform h = BuildHorse(parent, "Kir", KirPos, 0f, M(0.66f, 0.64f, 0.60f, 0.2f), M(0.82f, 0.80f, 0.76f, 0.1f),
                M(0.55f, 0.11f, 0.09f, 0.15f), out Transform saddle);
            KirSaddle = saddle;
            // 2D keçe Kır (eğerli çizim): yanı otağ kapısından çıkan oyuncuya (batıya) dönük, başı kuzeye (ırmağa).
            // Host'un 3D gövdesi + eğeri gizlenir; "Interact_kir" tetikleyicisi, collider ve eğere çıkış aynen çalışır.
            KirFelt = FeltCharacters.AttachSideways(h, FeltCharacterId.KirEgerli, 2.15f, Vector3.left, Vector3.forward, 25f);
            if (KirFelt != null) KirFelt.autoWalk = false;

            _kirTrigger = new GameObject("Interact_kir");
            _kirTrigger.transform.SetParent(h, false);
            _kirTrigger.transform.localPosition = new Vector3(0f, 1.1f, 0.1f);
            BoxCollider kt = _kirTrigger.AddComponent<BoxCollider>();
            kt.isTrigger = true;
            kt.size = new Vector3(1.1f, 2.0f, 2.4f);
            WarInteractable wi = _kirTrigger.AddComponent<WarInteractable>();
            wi.Kind = WarInteractKind.Horse;
            wi.Id = "kir";
            _kirTrigger.SetActive(false);

            _kir = h.gameObject;
            _kir.SetActive(false);
        }

        /// <summary>Babanın atı: yağız (kara) don, al haşa. Ordugâh girişinde görünmez; şafakta baba eğerde bekler.</summary>
        private void BuildFatherHorse(Transform parent)
        {
            FatherHorse = BuildHorse(parent, "BabaninAti", FatherHorsePos, 180f, M(0.10f, 0.08f, 0.08f, 0.3f), M(0.05f, 0.04f, 0.04f, 0.1f),
                M(0.40f, 0.07f, 0.11f, 0.2f), out Transform saddle);
            // 2D keçe yağız at (At4): baba üstünde bekler, sonra ırmağa sürer → serbest hareket eden hayvan gibi kameraya
            // döner, başı atın gittiği yöne bakar. Baba ayrı bir WarFigure (atın çocuğu değil), kendi rig'iyle önde çizilir.
            FatherHorseFelt = FeltCharacters.AttachAnimal(FatherHorse, FeltCharacterId.At4, 2.15f);
            FatherHorse.gameObject.SetActive(false);
        }

        /// <summary>Eğerli at gövdesi (çarpışmalı). saddle: eğerin oturak noktası (yerel y = 1.5).</summary>
        private Transform BuildHorse(Transform parent, string name, Vector3 pos, float yaw, Material hm, Material mane, Material cloth, out Transform saddle)
        {
            Transform h = new GameObject(name).transform;
            h.SetParent(parent, false);
            h.position = pos;
            h.rotation = Quaternion.Euler(0f, yaw, 0f);
            Material leather = M(0.30f, 0.18f, 0.10f, 0.35f);
            Material gold = M(0.80f, 0.62f, 0.26f, 0.6f, 0.7f);
            Part("Body", PrimitiveType.Capsule, h, new Vector3(0f, 1.15f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.5f, 0.75f, 0.55f), hm);
            Part("Neck", PrimitiveType.Capsule, h, new Vector3(0f, 1.55f, 0.65f), new Vector3(35f, 0f, 0f), new Vector3(0.24f, 0.38f, 0.3f), hm);
            Part("Mane", PrimitiveType.Cube, h, new Vector3(0f, 1.72f, 0.55f), new Vector3(35f, 0f, 0f), new Vector3(0.06f, 0.5f, 0.12f), mane);
            Part("Head", PrimitiveType.Capsule, h, new Vector3(0f, 1.72f, 0.95f), new Vector3(100f, 0f, 0f), new Vector3(0.2f, 0.3f, 0.22f), hm);
            Part("Bridle", PrimitiveType.Cube, h, new Vector3(0f, 1.74f, 1.0f), new Vector3(10f, 0f, 0f), new Vector3(0.22f, 0.04f, 0.2f), leather);
            Part("Tail", PrimitiveType.Capsule, h, new Vector3(0f, 1.0f, -0.82f), new Vector3(-20f, 0f, 0f), new Vector3(0.1f, 0.35f, 0.1f), mane);
            for (int l = 0; l < 4; l++)
            {
                float lx = l % 2 == 0 ? -0.15f : 0.15f;
                float lz = l < 2 ? 0.5f : -0.5f;
                Part("Leg", PrimitiveType.Cylinder, h, new Vector3(lx, 0.45f, lz), Vector3.zero, new Vector3(0.1f, 0.45f, 0.1f), hm);
            }
            // Eğer: kırmızı haşa + deri eğer + üzengiler
            Part("Hasa", PrimitiveType.Cube, h, new Vector3(0f, 1.43f, -0.02f), Vector3.zero, new Vector3(0.62f, 0.04f, 0.7f), cloth);
            Part("HasaKenar", PrimitiveType.Cube, h, new Vector3(0f, 1.42f, -0.02f), Vector3.zero, new Vector3(0.66f, 0.02f, 0.74f), gold);
            saddle = new GameObject("Eger").transform;
            saddle.SetParent(h, false);
            saddle.localPosition = new Vector3(0f, 1.5f, 0f);
            Part("EgerOturak", PrimitiveType.Cube, saddle, Vector3.zero, Vector3.zero, new Vector3(0.36f, 0.08f, 0.44f), leather);
            Part("EgerKas", PrimitiveType.Cube, saddle, new Vector3(0f, 0.08f, 0.2f), new Vector3(-15f, 0f, 0f), new Vector3(0.24f, 0.12f, 0.05f), leather);
            for (int s = -1; s <= 1; s += 2)
            {
                Part("UzengiKayis", PrimitiveType.Cube, h, new Vector3(s * 0.3f, 1.15f, 0f), Vector3.zero, new Vector3(0.02f, 0.5f, 0.04f), leather);
                Part("Uzengi", PrimitiveType.Cube, h, new Vector3(s * 0.3f, 0.88f, 0f), Vector3.zero, new Vector3(0.06f, 0.03f, 0.1f), gold);
            }
            GameObject col = new GameObject(name + "Collider");
            col.transform.SetParent(h, false);
            col.transform.localPosition = new Vector3(0f, 1.0f, 0.1f);
            col.AddComponent<BoxCollider>().size = new Vector3(0.7f, 2.0f, 2.1f);
            return h;
        }


        public void SetKirVisible(bool on)
        {
            if (_kir != null) _kir.SetActive(on);
        }

        public void SetKirInteractable(bool on)
        {
            if (_kirTrigger != null) _kirTrigger.SetActive(on);
        }

        public void SetEnterInteractable(bool on)
        {
            if (_enterTrigger != null) _enterTrigger.SetActive(on);
        }

        public void SetDoorBlocked(bool on)
        {
            if (_doorBlocker != null) _doorBlocker.enabled = on;
        }

        public void CloseFlap(bool instant)
        {
            _flapOpenTarget = 0f;
            if (instant) _flapOpen = 0f;
        }

        /// <summary>Konuşulabilen kişinin üstüne tetikleyici (bakınca "[E] Konuş").</summary>
        public static WarInteractable AddTalkTrigger(WarFigure f, string id)
        {
            GameObject go = new GameObject("Interact_talk_" + id);
            go.transform.SetParent(f.transform, false);
            go.transform.localPosition = new Vector3(0f, f.Height * 0.55f, 0f);
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(0.9f, f.Height * 1.1f, 0.9f);
            WarInteractable wi = go.AddComponent<WarInteractable>();
            wi.Kind = WarInteractKind.Talk;
            wi.Id = id;
            return wi;
        }

        // ------------------------------------------------------------------
        // Işık: akşamüstü (dışarısı) ve gece (otağın içi)
        // ------------------------------------------------------------------

        /// <summary>Ordugâh, akşamüstü: güneş ufukta batmış sayılır (gün batımı ile alacakaranlık arası), ateşler yanık.</summary>
        public void GoDusk()
        {
            StoryTimeOfDay.Preset dusk = StoryTimeOfDay.Lerp(StoryTimeOfDay.Stage.Sunset, StoryTimeOfDay.Stage.Dusk, 0.5f);
            StoryTimeOfDay.Apply(_sun, dusk, 0f);
            StoryTimeOfDay.ApplyBackground(_cam, dusk);
            StoryTimeOfDay.UpdatePostFx(_postFx, dusk);
            if (_cam != null) _cam.farClipPlane = 220f;
            _lampScale = 0.8f;
            for (int i = 0; i < _fires.Count; i++) _fires[i].enabled = true;
            SetCampLights(true);
            CloseFlap(true);
            SetDoorBlocked(true);
            SetKirVisible(false);
            FeltLight(0);
        }

        /// <summary>Otağın içi, gece (meclis): BuildLighting'in kurduğu hâle döner.</summary>
        public void GoInterior()
        {
            StoryTimeOfDay.Preset night = StoryTimeOfDay.Get(StoryTimeOfDay.Stage.Night);
            StoryTimeOfDay.ApplyInterior(night, 0.45f);
            if (_sun != null) _sun.enabled = false;
            StoryTimeOfDay.ApplyBackground(_cam, night);
            StoryTimeOfDay.UpdatePostFx(_postFx, night);
            if (_cam != null) _cam.farClipPlane = 120f;
            _lampScale = 1f;
            for (int i = 0; i < _fires.Count; i++) _fires[i].enabled = false;
            SetCampLights(false);
            CloseFlap(true);
            SetDoorBlocked(true);
            FeltLight(1);
        }
    }
}
