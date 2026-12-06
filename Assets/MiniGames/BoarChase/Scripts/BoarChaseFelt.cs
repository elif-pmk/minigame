using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniGames.BoarChase
{
    /// <summary>
    /// Av ormanının keçe diorama görünümü (öğleden sonra):
    ///  - Zemin, ağaçlar, çalılar, kayalar, kütükler ve yaban domuzu <see cref="FeltWorld"/> ile mat, lifli keçe (low-poly
    ///    biçimler kesilmiş keçe parçaları gibi okunur; her parçaya dünya ölçekli UV verilir).
    ///  - Orman sisi yumuşak bir yün adaçayı rengine çekilir ve biraz incelir (diorama: yakın plan net, uzak katmanlar puslu).
    ///  - Yumuşak gölge, çok düşük yansıma, açık/sıcak ortam; post-process keçe değerlerinde (tehlike vinyeti aynen çalışır).
    ///  - Hedef kule: tepesinde dikişli kırmızı keçe flama (ağaçların arasından seçilsin), döşemelerde dikiş.
    /// Ağabeyin hiyerarşisi (2D keçe rig + yay / oklar) olduğu gibi kalır. Oynanış ve çarpışma verisi değişmez.
    /// </summary>
    public static class BoarChaseFelt
    {
        public static readonly Color FeltFog = new Color(0.62f, 0.67f, 0.56f, 1f);

        public static void Begin()
        {
            FeltWorld.BeginScene();
        }

        /// <summary>Orman, domuz, ağabey, kamera ve atmosfer kurulduktan sonra çağrılır.</summary>
        public static void Apply(BoarChaseManager manager, Camera cam, ForestChaseTrack track)
        {
            if (track != null) AddTowerCraft(track);

            FeltWorld.Options opt = new FeltWorld.Options
            {
                tint = new Color(1f, 0.99f, 0.96f, 1f),   // öğleden sonra, hafif sıcak yün
                extraDesaturate = 0.02f
            };
            opt.filter = (r, m) => r.GetComponentInParent<BoarChaseBrotherArcher>() == null;
            FeltWorld.FeltifyScene(opt);

            // Işık: keçe sert gölge vermez, yansıtmaz; ortam açık ve sıcak.
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(BoarChaseManager.TimeOfDay);
            FeltWorld.SoftenLights(0.52f, 0.08f);
            RenderSettings.reflectionIntensity = 0.08f;
            Color amb = tod.Ambient * 1.07f;
            amb = new Color(amb.r * 1.02f, amb.g * 1.01f, amb.b * 0.96f, 1f);
            LocationAtmosphere.SetAmbient(amb, 1.3f, 0.55f);

            // Sis: yün adaçayı (krem-yeşil), biraz daha ince; arka plan aynı renk (ufuk sisin içinde kaybolur).
            Color fog = FeltWorld.Tone(FeltFog) * 0.88f;
            fog.a = 1f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = 0.016f;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = fog;
            }

            TunePostFx(-5f, 3f, 0.26f, 0.22f);
        }

        private static void TunePostFx(float saturation, float contrast, float vignette, float bloom)
        {
            foreach (Volume v in Object.FindObjectsByType<Volume>())
            {
                if (v == null || v.sharedProfile == null || v.sharedProfile.name != "Location_PostFx_Profile") continue;
                VolumeProfile p = v.sharedProfile;
                ColorAdjustments ca;
                if (p.TryGet(out ca))
                {
                    ca.saturation.Override(saturation);
                    ca.contrast.Override(contrast);
                }
                Vignette vg;
                if (!p.TryGet(out vg))
                {
                    vg = p.Add<Vignette>();
                    vg.smoothness.Override(0.45f);
                }
                vg.intensity.Override(vignette);
                Bloom b;
                if (p.TryGet(out b)) b.intensity.Override(bloom);
            }
        }

        /// <summary>Av kulesi: çatı ucunda kırmızı keçe flama (yön bulmayı kolaylaştırır) ve döşeme kenarlarında dikiş.</summary>
        private static void AddTowerCraft(ForestChaseTrack track)
        {
            Transform tower = null;
            foreach (Transform t in track.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "ForestShelterTower") { tower = t; break; }
            }
            if (tower == null || tower.Find("FeltPennant") != null) return;

            GameObject holder = new GameObject("FeltPennant");
            holder.transform.SetParent(tower, false);
            Transform h = holder.transform;
            Material pole = FeltWorld.CreateMaterial(new Color(0.30f, 0.21f, 0.14f), 0.1f);
            Material cloth = FeltWorld.CreateMaterial(new Color(0.70f, 0.22f, 0.16f), 0.05f);
            NoCollider(TrainingVisualUtils.CreatePart("PennantPole", PrimitiveType.Cylinder, h,
                new Vector3(0f, 11.75f, 0f), Vector3.zero, new Vector3(0.07f, 0.85f, 0.07f), pole));
            NoCollider(TrainingVisualUtils.CreatePart("PennantCloth", PrimitiveType.Cube, h,
                new Vector3(0.47f, 12.25f, 0f), Vector3.zero, new Vector3(0.86f, 0.52f, 0.03f), cloth));

            FeltWorld.StitchBuilder flag = new FeltWorld.StitchBuilder(0.05f, 0.032f, 0.016f);
            Vector3 fc = new Vector3(0.47f, 12.25f, 0f);
            flag.Rect(fc + new Vector3(0f, 0f, -0.016f), Vector3.right, Vector3.up, Vector3.back, 0.86f, 0.52f, 0.05f);
            flag.Rect(fc + new Vector3(0f, 0f, 0.016f), Vector3.right, Vector3.up, Vector3.forward, 0.86f, 0.52f, 0.05f);
            flag.Build("PennantStitches", h, new Color(0.95f, 0.88f, 0.70f));

            // Döşemeler: alt döşemenin üstü (y 0.28) ve üst platformun dört yanı (y 5.2, ±2.4)
            FeltWorld.StitchBuilder deck = new FeltWorld.StitchBuilder(0.07f, 0.045f, 0.02f);
            deck.Rect(new Vector3(0f, 0.28f, 0f), Vector3.right, Vector3.forward, Vector3.up, 4.6f, 4.6f, 0.14f);
            deck.Line(new Vector3(-2.3f, 5.2f, -2.4f), new Vector3(2.3f, 5.2f, -2.4f), Vector3.back);
            deck.Line(new Vector3(-2.3f, 5.2f, 2.4f), new Vector3(2.3f, 5.2f, 2.4f), Vector3.forward);
            deck.Line(new Vector3(-2.4f, 5.2f, -2.3f), new Vector3(-2.4f, 5.2f, 2.3f), Vector3.left);
            deck.Line(new Vector3(2.4f, 5.2f, -2.3f), new Vector3(2.4f, 5.2f, 2.3f), Vector3.right);
            deck.Build("DeckStitches", tower, new Color(0.90f, 0.82f, 0.62f));
        }

        private static void NoCollider(GameObject go)
        {
            if (go == null) return;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);
        }
    }
}
