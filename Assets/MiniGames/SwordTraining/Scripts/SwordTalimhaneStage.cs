using Game.Core;
using Game.Locations;
using UnityEngine;

namespace MiniGames.SwordTraining
{
    /// <summary>
    /// Kılıç İdmanı'nın sahnesi — HER İKİ modda (hub portalı ve Chapter II hikâyesi) aynı görünüm:
    /// Blender `Talimhane` mekânı yüklenir, oyuncu kum halkasında (`MK_DuelPlayer`) durur, karşısında
    /// hub'da talim kuklası, hikâyede ağabey. Öğleye doğru ışık (StoryTimeOfDay), üç tonlu ortam ve post-process.
    /// Mekân yüklenemezse <see cref="UsesLocation"/> false döner ve yönetici Elif'in eski arenasını kurar.
    /// </summary>
    public class SwordTalimhaneStage
    {
        public const string LocationName = "Talimhane";
        public const float EyeHeight = 1.72f;
        /// <summary>Hikâye gün saati (Chapter II): Okçuluk kuşlukta, Kılıç öğleye doğru. Hub'da da aynı ışık.</summary>
        public const StoryTimeOfDay.Stage TimeOfDay = StoryTimeOfDay.Stage.Midday;

        public bool UsesLocation { get; private set; }
        public GameObject Root { get; private set; }
        public Vector3 Origin { get; private set; }
        public Vector3 Right { get; private set; } = Vector3.right;
        public Vector3 Forward { get; private set; } = Vector3.forward;
        public float Scale { get; private set; } = 1f;
        /// <summary>Oyuncunun ayak konumu (halkada ya da eski arenada).</summary>
        public Vector3 PlayerPos { get; private set; } = new Vector3(0f, 0f, -2.05f);
        /// <summary>Halkanın karşı yanına doğru birim yön (oyuncudan rakibe).</summary>
        public Vector3 TowardOpponent { get; private set; } = Vector3.forward;

        public static SwordTalimhaneStage Create()
        {
            SwordTalimhaneStage s = new SwordTalimhaneStage();
            s.UsesLocation = s.TryLoad();
            return s;
        }

        /// <summary>Oyuncudan rakip yönünde, metre cinsinden (mekân ölçeğiyle) bir zemin noktası.</summary>
        public Vector3 InFrontOfPlayer(float meters)
        {
            return PlayerPos + TowardOpponent * (meters * Scale);
        }

        /// <summary>Blender koordinatını (x doğu, y kuzey, z yukarı; metre) Unity dünya konumuna çevirir.</summary>
        public Vector3 B(float x, float y, float z = 0f)
        {
            return Origin + Right * (x * Scale) + Forward * (y * Scale) + Vector3.up * (z * Scale);
        }

        private bool TryLoad()
        {
            LoadedLocation loc = LocationLoader.Load(LocationName);
            if (loc == null || loc.Root == null) return false;

            Transform a = loc.Marker("DuelPlayer");
            Transform b = loc.Marker("DuelOpponent");
            if (a == null || b == null)
            {
                Object.Destroy(loc.Root);
                return false;
            }
            Vector3 axis = b.position - a.position;
            axis.y = 0f;
            if (axis.sqrMagnitude < 0.25f)
            {
                Object.Destroy(loc.Root);
                return false;
            }
            Root = loc.Root;
            Scale = axis.magnitude / 3.0f;                 // Blender: DuelPlayer x=-1.5, DuelOpponent x=+1.5
            Right = axis.normalized;
            Vector3 origin = (a.position + b.position) * 0.5f;
            origin.y = a.position.y;
            Origin = origin;
            Vector3 fwd = Vector3.Cross(Right, Vector3.up);
            Transform stand = loc.Marker("ArcheryStand");   // Blender y=-7 (güney)
            if (stand != null && Vector3.Dot(stand.position - Origin, fwd) > 0f) fwd = -fwd;
            Forward = fwd.normalized;

            Vector3 p = a.position;
            p.y = Origin.y;
            PlayerPos = p;
            TowardOpponent = Right;
            return true;
        }

        /// <summary>Öğleye doğru güneş + gölgesiz dolgu + ortam + sis (mekân yoksa da eski arenayı aynı ışıkla aydınlatır).</summary>
        public void SetupLighting(Transform owner)
        {
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(TimeOfDay);
            RenderSettings.reflectionIntensity = 0.55f;

            Light sun = null;
            Light[] all = Object.FindObjectsByType<Light>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].type != LightType.Directional) continue;
                if (sun == null) sun = all[i];
                else all[i].enabled = false;
            }
            if (sun == null)
            {
                GameObject sunGo = new GameObject("Talimhane_Sun");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            StoryTimeOfDay.Apply(sun, tod, StoryTimeOfDay.YawOf(Forward));
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;

            GameObject fillGo = new GameObject("Talimhane_Fill");
            if (owner != null) fillGo.transform.SetParent(owner, false);
            Vector3 fillDir = -((Forward * 0.6f + Right * 0.8f).normalized * 0.8f + Vector3.up * 0.6f);
            fillGo.transform.rotation = Quaternion.LookRotation(fillDir, Vector3.up);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            StoryTimeOfDay.ApplyFill(fill, tod);
            fill.shadows = LightShadows.None;
        }

        /// <summary>Kamerayı halkadaki göz hizasına koyar, verilen noktaya baktırır, gök rengi ve post-process.</summary>
        public void SetupCamera(Camera cam, Vector3 lookAt)
        {
            if (cam == null) return;
            cam.transform.position = PlayerPos + Vector3.up * (EyeHeight * (UsesLocation ? Scale : 1f));
            cam.transform.LookAt(lookAt);
            cam.fieldOfView = 56f;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 220f;
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(TimeOfDay);
            if (RenderSettings.skybox == null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = tod.SkyColor;
            }
            StoryTimeOfDay.ApplyPostFx(cam, tod);
        }
    }
}
