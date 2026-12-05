using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using MiniGames.Stable;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Game.MainMenu
{
    /// <summary>
    /// Ana menünün arka planı: Ahır mekânı (Locations/Stable), koridorun içinden ön kapıya (avluya) doğru bakan,
    /// fareyle hafifçe kayan kamera; altın saat ışığı, fenerler ve ahır sesleri.
    /// Ekranın sağında, koridorda sevilebilen keçe at (Doru) ve tayı (Pamuk) durur:
    ///   fare üstündeyken parlar ve başını kaldırır, tıklayınca sevinir (MenuPetAnimal).
    ///   Oyun kolunda X: atı sev, Y: tayı sev.
    /// Bölmelerdeki öbür atlar ve avludaki keçi/köpekler yalnızca keçe görünümlü dekor olarak durur;
    /// can çekişen at menüde gösterilmez. Mekân bulunamazsa Ahır'ın yedek dünyası (StableFallback) kullanılır.
    /// </summary>
    public class MenuBarnBackdrop : MonoBehaviour
    {
        [Header("Kamera (koridor ekseni boyunca, oyuncunun doğuş noktasından)")]
        [Tooltip("Doğuş noktasından ön kapıya doğru ilerleme (m).")]
        public float cameraAlong = 2.6f;
        [Tooltip("Koridorun ortasından sağa (+) / sola (−) kayma (m).")]
        public float cameraLateral = -0.75f;
        public float cameraHeight = 1.5f;
        [Tooltip("Ön kapıya göre sağa dönme (derece): at ile tay ekranın sağına düşsün, koridor derinliği solda kalsın.")]
        public float cameraYawRight = 7f;
        [Tooltip("Aşağı bakış (derece).")]
        public float cameraPitchDown = 4f;
        public float fieldOfView = 55f;
        [Tooltip("Fareye göre kameranın kayma açısı (derece).")]
        public float parallax = 1.4f;

        [Header("At ve tay (kameranın önünde, koridorda)")]
        public float horseAhead = 4.9f;
        public float horseLateral = 1.05f;
        public float foalAhead = 3.75f;
        public float foalLateral = 0.55f;
        [Tooltip("Başların kameraya doğru dönme açısı (derece).")]
        public float animalDiagonal = 22f;

        public const string LocationName = "Stable";

        /// <summary>Menü (onay penceresi, kayıt paneli, geçiş) açıkken kapatılır: sevme ve vurgulama durur.</summary>
        public bool Interactive { get; set; } = true;

        public int TotalPets { get; private set; }

        private const StoryTimeOfDay.Stage TimeOfDay = StoryTimeOfDay.Stage.GoldenHour;
        private const float HorseHeadTop = 2.15f;
        private const float FoalHeadTop = 1.4f;
        private const float AisleBrightness = 0.96f;
        private const float StallBrightness = 0.86f;
        private const float YardBrightness = 0.95f;

        private Camera _cam;
        private LoadedLocation _loc;
        private Vector3 _spawn;
        private Vector3 _front = Vector3.forward;
        private Vector3 _camPos;
        private float _camYaw;
        private float _camPitch;
        private Vector2 _parallax;
        private MenuPetAnimal _horse;
        private MenuPetAnimal _foal;
        private readonly List<MenuPetAnimal> _pets = new List<MenuPetAnimal>();
        private AudioSource _ambience;

        // Arayüz: ad etiketi ve ipucu
        private RectTransform _canvas;
        private TextMeshProUGUI _nameLabel;
        private CanvasGroup _nameGroup;
        private TextMeshProUGUI _hint;
        private MenuPetAnimal _hovered;

        /// <summary>Arka planı kurar; bir sorun çıkarsa her şeyi geri alıp null döner (menü düz zemine düşer).</summary>
        public static MenuBarnBackdrop Create(Transform parent, Camera cam)
        {
            if (cam == null) return null;
            GameObject go = new GameObject("MenuBarnBackdrop");
            go.transform.SetParent(parent, false);
            MenuBarnBackdrop b = go.AddComponent<MenuBarnBackdrop>();
            try
            {
                b.Build(cam);
                return b;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[MainMenu] Ahır arka planı kurulamadı, düz zemin kullanılıyor: " + e);
                Destroy(go);
                return null;
            }
        }

        private void Build(Camera cam)
        {
            _cam = cam;
            LoadWorld();
            ConfigureLighting();
            SetupCamera();
            SetupBarnLights();
            DressStalls();
            SetupPets();
            SetupAudio();
            BuildOverlay();
        }

        // ------------------------------------------------------------------
        // Mekân
        // ------------------------------------------------------------------

        private void LoadWorld()
        {
            _loc = LocationLoader.Load(LocationName, transform);
            if (_loc == null || _loc.Root == null || _loc.Marker("PlayerSpawn") == null)
            {
                if (_loc != null && _loc.Root != null) Destroy(_loc.Root);
                _loc = StableFallback.Build(transform);
                Debug.LogWarning("[MainMenu] Ahır mekânı/işaretçileri yok; yedek dünya kullanılıyor.");
            }

            _spawn = _loc.MarkerPosition("PlayerSpawn");

            // Koridorun ekseni: doğuş noktasından (arka kapı) en uzak fenere (ön kapı) doğru — StableManager ile aynı.
            List<Transform> lights = _loc.FindAllWithPrefix("MK_Light_");
            Transform far = null;
            float farD = -1f;
            for (int i = 0; i < lights.Count; i++)
            {
                float d = (Flat(lights[i].position) - Flat(_spawn)).sqrMagnitude;
                if (d > farD)
                {
                    farD = d;
                    far = lights[i];
                }
            }
            Vector3 dir = far != null ? Flat(far.position) - Flat(_spawn) : Vector3.zero;
            if (dir.sqrMagnitude < 0.01f) dir = _loc.MarkerPosition("NPC_Father", _spawn + Vector3.back) - _spawn;
            dir.y = 0f;
            _front = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
        }

        private Vector3 Right => Vector3.Cross(Vector3.up, _front).normalized;

        private void ConfigureLighting()
        {
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(TimeOfDay);
            RenderSettings.reflectionIntensity = 0.6f;

            Light sun = null;
            foreach (Light l in FindObjectsByType<Light>())
            {
                if (l.type != LightType.Directional) continue;
                if (sun == null) sun = l;
                else l.enabled = false;
            }
            if (sun == null)
            {
                GameObject sunGo = new GameObject("MM_Sun");
                sunGo.transform.SetParent(transform, false);
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            // Ahır sahnesindeki gibi: güneş avlu tarafından, alçaktan; ön kapıdan koridora uzun, sıcak bir ışık düşer.
            float frontYaw = Mathf.Atan2(_front.x, _front.z) * Mathf.Rad2Deg;
            float northYaw = frontYaw + 215f - 180f - tod.Azimuth;
            StoryTimeOfDay.Apply(sun, tod, northYaw);
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;

            GameObject fillGo = new GameObject("MM_FillLight");
            fillGo.transform.SetParent(transform, false);
            fillGo.transform.rotation = Quaternion.Euler(30f, frontYaw - 30f, 0f);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            StoryTimeOfDay.ApplyFill(fill, tod);
            fill.shadows = LightShadows.None;
        }

        private void SetupCamera()
        {
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(TimeOfDay);
            if (RenderSettings.skybox != null)
            {
                _cam.clearFlags = CameraClearFlags.Skybox;
            }
            else
            {
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = tod.SkyColor;
            }
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 220f;
            _cam.fieldOfView = fieldOfView;
            StoryTimeOfDay.ApplyPostFx(_cam, tod);

            _camPos = _spawn + _front * cameraAlong + Right * cameraLateral + Vector3.up * cameraHeight;
            _camYaw = Mathf.Atan2(_front.x, _front.z) * Mathf.Rad2Deg + cameraYawRight;
            _camPitch = cameraPitchDown;
            ApplyCamera();
        }

        private void ApplyCamera()
        {
            float sway = Mathf.Sin(Time.time * 0.21f) * 0.35f;
            float bob = Mathf.Sin(Time.time * 0.33f) * 0.008f;
            _cam.transform.SetPositionAndRotation(_camPos + Vector3.up * bob,
                Quaternion.Euler(_camPitch - _parallax.y * parallax * 0.6f, _camYaw + _parallax.x * parallax + sway, 0f));
        }

        /// <summary>Koridor fenerleri: gölgesiz, sıcak, altın saatte yarı açık.</summary>
        private void SetupBarnLights()
        {
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(TimeOfDay);
            List<Transform> markers = _loc.FindAllWithPrefix("MK_Light_");
            for (int i = 0; i < markers.Count; i++)
            {
                GameObject go = new GameObject("MM_BarnLight_" + (i + 1).ToString("00"));
                go.transform.SetParent(transform, false);
                go.transform.position = markers[i].position;
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.82f, 0.58f, 1f);
                l.intensity = 1.3f * StoryTimeOfDay.LampFactor(tod, 0.75f);
                l.range = 7.5f;
                l.shadows = LightShadows.None;
            }
        }

        /// <summary>
        /// Mekândaki 3D hayvanları gizler; bölmelerdeki atlara ve avludaki keçi/köpeklere keçe görünüm takar
        /// (Ahır sahnesindeki eşleşmeyle). Doru ile Pamuk koridorda ayrıca kurulduğu için bölmeleri boş kalır.
        /// </summary>
        private void DressStalls()
        {
            HideRenderers("Horse_01");
            HideRenderers("Foal_01");
            HideRenderers("Horse_Dying");

            StallFelt("Horse_02", FeltCharacterId.At4, HorseHeadTop, -1f);
            StallFelt("Horse_03", FeltCharacterId.At3, HorseHeadTop, -1f);
            StallFelt("Horse_04", FeltCharacterId.At1, HorseHeadTop, 1f);
            StallFelt("Foal_02", FeltCharacterId.Tay4, FoalHeadTop, 1f);

            YardFelt("Goat_01", FeltCharacterId.Keci, 0.95f, Color.white);
            YardFelt("Goat_02", FeltCharacterId.Keci, 0.95f, new Color(0.32f, 0.3f, 0.29f));
            YardFelt("Goat_03", FeltCharacterId.Keci, 0.95f, new Color(0.85f, 0.58f, 0.38f));
            YardFelt("Dog_01", FeltCharacterId.Kopek, 0.75f, new Color(0.9f, 0.74f, 0.5f));
            YardFelt("Dog_02", FeltCharacterId.Kopek, 0.75f, new Color(0.35f, 0.33f, 0.32f));
        }

        private void HideRenderers(string objectName)
        {
            Transform t = _loc.Find(objectName);
            if (t == null) return;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        private void StallFelt(string objectName, FeltCharacterId id, float headTop, float alongSign)
        {
            Transform t = _loc.Find(objectName);
            if (t == null) return;
            Transform feed = _loc.Marker("Feed_" + objectName);
            Vector3 fwd = feed != null ? feed.position - t.position : _spawn - t.position;
            fwd.y = 0f;
            float forward = id >= FeltCharacterId.Tay1 ? 0.15f : 0.55f;
            FeltCharacterView v = FeltCharacters.AttachSideways(t, id, headTop, fwd, _front * alongSign, 25f, forward, 0f);
            if (v == null) return;
            v.autoWalk = false;
            v.SetBrightness(StallBrightness);
        }

        private void YardFelt(string objectName, FeltCharacterId id, float headTop, Color tint)
        {
            Transform t = _loc.Find(objectName);
            if (t == null) return;
            Transform pivot = new GameObject("Kece_Pivot").transform;
            pivot.SetParent(t, false);
            pivot.rotation = Quaternion.LookRotation(Flat(t.forward).sqrMagnitude > 0.01f ? Flat(t.forward) : _front, Vector3.up);
            FeltCharacterView v = FeltCharacters.AttachAnimal(pivot, id, headTop);
            if (v == null)
            {
                Destroy(pivot.gameObject);
                return;
            }
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r != null && !r.transform.IsChildOf(pivot)) r.enabled = false;
            }
            v.autoWalk = false;
            v.SetTint(tint);
            v.SetBrightness(YardBrightness);
        }

        // ------------------------------------------------------------------
        // At ve tay
        // ------------------------------------------------------------------

        private void SetupPets()
        {
            Vector3 camFlat = Flat(_camPos);
            Vector3 right = Right;
            // Başlar ekranın soluna (menüye ve koridorun derinliğine) baksın; yanları kameraya dönük.
            Vector3 left = Quaternion.Euler(0f, cameraYawRight, 0f) * -right;

            Vector3 horsePos = camFlat + _front * horseAhead + right * horseLateral;
            Vector3 foalPos = camFlat + _front * foalAhead + right * foalLateral;

            _horse = MenuPetAnimal.Create(transform, "MM_Horse_Doru", MenuPetKind.Horse, "Doru", FeltCharacterId.At2,
                HorseHeadTop, Ground(horsePos), camFlat - horsePos, left, animalDiagonal, AisleBrightness);
            _foal = MenuPetAnimal.Create(transform, "MM_Foal_Pamuk", MenuPetKind.Foal, "Pamuk", FeltCharacterId.Tay3,
                FoalHeadTop, Ground(foalPos), camFlat - foalPos, left, animalDiagonal + 6f, AisleBrightness);

            if (_horse != null) _pets.Add(_horse);
            if (_foal != null) _pets.Add(_foal);
            if (_horse != null && _foal != null)
            {
                _horse.Buddy = _foal;
                _foal.Buddy = _horse;
            }
        }

        /// <summary>Zemin yüksekliği: mekânın collider'ı varsa aşağı ışınla bulunur, yoksa doğuş noktasının yüksekliği.</summary>
        private Vector3 Ground(Vector3 p)
        {
            float baseY = _loc.MarkerPosition("PlayerSpawn").y;
            RaycastHit hit;
            if (Physics.Raycast(new Vector3(p.x, baseY + 1.5f, p.z), Vector3.down, out hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                return new Vector3(p.x, hit.point.y, p.z);
            }
            return new Vector3(p.x, baseY, p.z);
        }

        private void SetupAudio()
        {
            _ambience = gameObject.AddComponent<AudioSource>();
            _ambience.clip = StableAudio.Ambience;
            _ambience.loop = true;
            _ambience.spatialBlend = 0f;
            _ambience.volume = 0f;
            _ambience.Play();
        }

        // ------------------------------------------------------------------
        // Arayüz katmanı (menü tuvalinin altında)
        // ------------------------------------------------------------------

        private void BuildOverlay()
        {
            _canvas = MenuUi.CreateCanvas(transform, "MenuBarn_Canvas", 90);

            RectTransform nameRt = MenuUi.Rect(_canvas, "PetName");
            nameRt.anchorMin = nameRt.anchorMax = new Vector2(0.5f, 0.5f);
            nameRt.pivot = new Vector2(0.5f, 0f);
            nameRt.sizeDelta = new Vector2(360f, 70f);
            _nameGroup = nameRt.gameObject.AddComponent<CanvasGroup>();
            _nameGroup.alpha = 0f;
            _nameGroup.blocksRaycasts = false;
            _nameLabel = MenuUi.Text(nameRt, "Label", "", 34f, FontStyles.Normal, MenuUi.Gold, TextAlignmentOptions.Bottom);
            _nameLabel.rectTransform.anchorMin = Vector2.zero;
            _nameLabel.rectTransform.anchorMax = Vector2.one;
            _nameLabel.rectTransform.offsetMin = Vector2.zero;
            _nameLabel.rectTransform.offsetMax = Vector2.zero;
            _nameLabel.characterSpacing = 3f;
            _nameLabel.outlineWidth = 0.22f;
            _nameLabel.outlineColor = new Color32(10, 8, 14, 200);

            _hint = MenuUi.Text(_canvas, "PetHint", "", 21f, FontStyles.Italic, MenuUi.Parchment, TextAlignmentOptions.BottomRight);
            RectTransform h = _hint.rectTransform;
            h.anchorMin = h.anchorMax = new Vector2(1f, 0f);
            h.pivot = new Vector2(1f, 0f);
            h.anchoredPosition = new Vector2(-70f, 64f);
            h.sizeDelta = new Vector2(900f, 34f);
            _hint.outlineWidth = 0.2f;
            _hint.outlineColor = new Color32(10, 8, 14, 190);
        }

        // ------------------------------------------------------------------
        // Kare güncellemesi
        // ------------------------------------------------------------------

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_ambience != null) _ambience.volume = Mathf.MoveTowards(_ambience.volume, 0.32f, dt * 0.15f);

            Mouse mouse = Mouse.current;
            Vector2 target = Vector2.zero;
            if (mouse != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 mp = mouse.position.ReadValue();
                target = new Vector2(mp.x / Screen.width - 0.5f, mp.y / Screen.height - 0.5f) * 2f;
                target = Vector2.ClampMagnitude(target, 1.5f);
            }
            _parallax = Vector2.Lerp(_parallax, target, 1f - Mathf.Exp(-dt * 2.5f));
            ApplyCamera();

            MenuPetAnimal hover = null;
            if (Interactive && mouse != null && !PointerOverUi())
            {
                Ray ray = _cam.ScreenPointToRay(mouse.position.ReadValue());
                float best = float.MaxValue;
                for (int i = 0; i < _pets.Count; i++)
                {
                    float d;
                    if (_pets[i] != null && _pets[i].Raycast(ray, out d) && d < best)
                    {
                        best = d;
                        hover = _pets[i];
                    }
                }
                if (hover != null && mouse.leftButton.wasPressedThisFrame) Pet(hover);
            }

            if (Interactive)
            {
                Gamepad pad = Gamepad.current;
                if (pad != null)
                {
                    if (pad.buttonWest.wasPressedThisFrame && _horse != null) Pet(_horse);
                    if (pad.buttonNorth.wasPressedThisFrame && _foal != null) Pet(_foal);
                }
            }

            for (int i = 0; i < _pets.Count; i++)
            {
                if (_pets[i] != null) _pets[i].Hovered = _pets[i] == hover;
            }
            if (hover != null) _hovered = hover;
            UpdateOverlay(hover != null, dt);
        }

        private void Pet(MenuPetAnimal a)
        {
            a.Pet();
            TotalPets++;
            _hovered = a;
        }

        private static bool PointerOverUi()
        {
            EventSystem es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject();
        }

        private void UpdateOverlay(bool hovering, float dt)
        {
            if (_canvas == null) return;

            // Ad etiketi: fare üstündeki hayvanın başının üstünde.
            _nameGroup.alpha = Mathf.MoveTowards(_nameGroup.alpha, hovering && Interactive ? 1f : 0f, dt * 5f);
            if (_hovered != null && _nameGroup.alpha > 0f)
            {
                Vector3 sp = _cam.WorldToScreenPoint(_hovered.HeadPoint + Vector3.up * 0.25f);
                Vector2 local;
                if (sp.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, sp, null, out local))
                {
                    ((RectTransform)_nameGroup.transform).anchoredPosition = local;
                }
                _nameLabel.text = _hovered.Label +
                                  "\n<size=60%><color=#E0D4B8>" + GameInput.Hint("tıkla, sev", "sevmek için X / Y") + "</color></size>";
            }

            // Köşe ipucu: birkaç kez sevilince silikleşir.
            if (_hint != null)
            {
                _hint.text = GameInput.Hint("Doru ile tayı Pamuk'u sevmek için üzerlerine tıkla",
                    "X: Doru'yu sev     Y: Pamuk'u sev");
                float want = !Interactive ? 0f : (TotalPets >= 3 ? 0.35f : 0.85f);
                Color c = _hint.color;
                c.a = Mathf.MoveTowards(c.a, want, dt * 1.5f);
                _hint.color = c;
            }
        }

        private static Vector3 Flat(Vector3 v)
        {
            return new Vector3(v.x, 0f, v.z);
        }
    }
}
