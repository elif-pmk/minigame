using System.Collections.Generic;
using System.Text;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.DreamWorld
{
    /// <summary>
    /// Rüya Alemi sahnesi (First-Person View).
    /// Tüm Resources/MiniGames/ altındaki DreamWorld tanımlı rüya mini-game'lerini otomatik keşfedip
    /// farklı noktalara yerleştirir.
    /// </summary>
    public class DreamWorldManager : MonoBehaviour
    {
        [Header("Rüya Alemi Ayarları")]
        public float realmRadius = 56f;
        public Vector3 wakeUpPortalPosition = new Vector3(0f, 0f, -14f);

        [Header("Sahne Referansları")]
        public Camera mainCamera;

        private FirstPersonController _player;
        private readonly List<WorldLocationPortal> _portals = new List<WorldLocationPortal>();
        private readonly List<Transform> _floatingIslands = new List<Transform>();
        private WorldLocationPortal _nearestInteractable;

        private TrainingHUDRefs _hud;
        private GameObject _interactBanner;
        private TextMeshProUGUI _interactPromptText;
        private TextMeshProUGUI _interactDescText;
        private TextMeshProUGUI _locationsListText;

        private void Start()
        {
            ConfigureDreamAtmosphere();
            BuildDreamRealmIfNeeded();
            SpawnDreamLocations();
            SetupFpsPlayer();
            BuildDreamHUD();
        }

        private void ConfigureDreamAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.15f, 0.12f, 0.26f, 1f);
            RenderSettings.fogDensity = 0.019f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.24f, 0.54f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.18f, 0.36f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.08f, 0.16f, 1f);
            RenderSettings.ambientIntensity = 1.0f;
        }

        public void BuildDreamRealmIfNeeded()
        {
            Transform existing = transform.Find("DreamWorld_Environment");
            if (existing != null) return;

            GameObject root = new GameObject("DreamWorld_Environment");
            root.transform.SetParent(transform, false);

            Material dreamFloorMat = TrainingVisualUtils.CreateMaterial(new Color(0.16f, 0.14f, 0.28f), 0.35f);
            Material monolithMat = TrainingVisualUtils.CreateMaterial(new Color(0.24f, 0.20f, 0.38f), 0.30f);
            Material glowRingMat = TrainingVisualUtils.CreateMaterial(
                new Color(0.58f, 0.42f, 0.96f),
                0.5f,
                0.2f,
                new Color(0.35f, 0.22f, 0.65f));

            // Ana rüya platformu
            TrainingVisualUtils.CreatePart("DreamGround", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(realmRadius * 2f, 0.5f, realmRadius * 2f), dreamFloorMat);

            // Merkezde parlayan rüya halkası
            TrainingVisualUtils.CreatePart("DreamCenterRing", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.03f, 0f), Vector3.zero, new Vector3(5.2f, 0.04f, 5.2f), glowRingMat);

            // Çevrede yavaşça süzülen sürreal taş sütunlar / yüzen adacıklar
            System.Random rng = new System.Random(707);
            for (int i = 0; i < 18; i++)
            {
                float angle = (i / 18f) * Mathf.PI * 2f;
                float r = 24f + (float)rng.NextDouble() * 34f;
                float y = 2.5f + (float)rng.NextDouble() * 9.5f;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
                Vector3 scale = new Vector3(
                    1.2f + (float)rng.NextDouble() * 2.2f,
                    2.5f + (float)rng.NextDouble() * 5.5f,
                    1.2f + (float)rng.NextDouble() * 2.2f);

                GameObject mon = TrainingVisualUtils.CreatePart("FloatingMonolith_" + i, PrimitiveType.Cube, root.transform,
                    pos, new Vector3((float)rng.NextDouble() * 14f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 14f),
                    scale, monolithMat);
                _floatingIslands.Add(mon.transform);
            }
        }

        private void SpawnDreamLocations()
        {
            _portals.Clear();
            GameObject portalRoot = new GameObject("DreamLocations_Root");
            portalRoot.transform.SetParent(transform, false);

            // 1) Tüm takım üyelerinin Resources/MiniGames/ altına eklediği DreamWorld mini-game'lerini otomatik yükle
            List<MiniGameDefinition> dreamDefs = MiniGameRegistry.LoadForRealm(MiniGameRealm.DreamWorld);
            for (int i = 0; i < dreamDefs.Count; i++)
            {
                MiniGameDefinition def = dreamDefs[i];
                WorldLocationPortal portal = WorldLocationPortal.Create(
                    portalRoot.transform,
                    def.miniGameId,
                    def.displayName,
                    def.description,
                    def.ownerName,
                    def.sceneName,
                    def.worldPosition,
                    def.portalColor,
                    def.interactRadius,
                    isRealmTransition: false);
                _portals.Add(portal);
            }

            // 2) Uyan — Ana Dünyaya Dönüş Geçidi
            WorldLocationPortal wakePortal = WorldLocationPortal.Create(
                portalRoot.transform,
                "wake_up_portal",
                "Uyan — Ana Dünyaya Dön",
                "Rüyadan uyanıp ana oyundaki boş araziye geri dön.",
                "Ortak",
                MiniGameSession.MainWorldSceneName,
                wakeUpPortalPosition,
                new Color(1f, 0.80f, 0.34f, 1f),
                3.6f,
                isRealmTransition: true);
            _portals.Add(wakePortal);
        }

        private void SetupFpsPlayer()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                mainCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = new Color(0.12f, 0.09f, 0.22f, 1f);
            mainCamera.fieldOfView = 66f;

            GameObject playerGo = new GameObject("FPS_DreamPlayer");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.worldBoundaryRadius = realmRadius - 3f;
            _player.gravity = 15f; // Rüyada hafifçe düşük yerçekimi hissi!

            Vector3 spawnPos = Vector3.zero;
            float spawnYaw = 0f;
            if (MiniGameSession.HasSavedReturnPosition && MiniGameSession.ReturnSceneName == MiniGameSession.DreamWorldSceneName)
            {
                spawnPos = MiniGameSession.SavedReturnPosition;
                spawnYaw = MiniGameSession.SavedReturnYaw;
                MiniGameSession.ClearSavedReturnPosition();
            }

            _player.Initialize(mainCamera, spawnPos, spawnYaw);
        }

        private void BuildDreamHUD()
        {
            _hud = TrainingHUDBuilder.BuildHUD(
                "RÜYA ALEMİ (FPS)",
                "WASD / Sol Çubuk: Yürü  •  Fare (Ekrana Tıkla) / Sağ Çubuk: Bak  •  Space / A: Hafif Zıpla  •  E / X: Rüya Mini-Game'ine Gir  •  Tab / View: Uyan (Ana Dünya)",
                "Uyan — Ana Dünya [Tab]",
                () => _player.Initialize(mainCamera, Vector3.zero, 0f),
                () => MiniGameSession.TravelToRealm(MiniGameSession.MainWorldSceneName));

            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CenterDot",
                _hud.RootRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(6f, 6f),
                new Color(0.88f, 0.80f, 1f, 0.85f));
            dot.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            // Sağ üst rüya geçitleri listesi (sol üst ortak görev panelinin)
            ObjectiveHUD.TopOffset = 100f;
            RectTransform listPanel = TrainingHUDBuilder.CreatePanel(
                "DreamLocationsPanel",
                _hud.RootRect,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-22f, -118f),
                new Vector2(380f, 220f),
                new Color(0.10f, 0.08f, 0.18f, 0.78f));

            _locationsListText = TrainingHUDBuilder.CreateText(
                "DreamLocationsText",
                listPanel,
                "",
                17f,
                FontStyles.Normal,
                new Color(0.90f, 0.86f, 1f, 1f),
                TextAlignmentOptions.TopLeft,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-24f, -20f));

            RectTransform banner = TrainingHUDBuilder.CreatePanel(
                "InteractPromptPanel",
                _hud.RootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 92f),
                new Vector2(560f, 96f),
                new Color(0.12f, 0.09f, 0.22f, 0.92f));
            _interactBanner = banner.gameObject;
            _interactBanner.SetActive(false);

            _interactPromptText = TrainingHUDBuilder.CreateText(
                "InteractTitle",
                banner,
                "[E / X] Rüya Sahnesine Gir",
                26f,
                FontStyles.Bold,
                new Color(0.88f, 0.72f, 1f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -12f),
                new Vector2(530f, 36f));

            _interactDescText = TrainingHUDBuilder.CreateText(
                "InteractDesc",
                banner,
                "",
                17f,
                FontStyles.Normal,
                new Color(0.86f, 0.84f, 0.95f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 12f),
                new Vector2(530f, 32f));
        }

        private void Update()
        {
            // Yüzen taş monolitleri yavaşça süzülür
            for (int i = 0; i < _floatingIslands.Count; i++)
            {
                Transform t = _floatingIslands[i];
                if (t == null) continue;
                t.position += new Vector3(0f, Mathf.Sin(Time.time * 0.7f + i) * 0.22f * Time.deltaTime, 0f);
                t.Rotate(Vector3.up, 4.5f * Time.deltaTime, Space.World);
            }

            if (_player == null) return;

            Keyboard kb = Keyboard.current;
            if (GameInput.ExitPressed)
            {
                MiniGameSession.TravelToRealm(MiniGameSession.MainWorldSceneName);
                return;
            }

            UpdateNearestPortal();
            UpdateDreamHUD();

            if (_nearestInteractable != null && GameInput.InteractPressed)
            {
                if (_nearestInteractable.IsRealmTransition)
                {
                    MiniGameSession.TravelToRealm(_nearestInteractable.TargetSceneName);
                }
                else
                {
                    Vector3 backStep = _player.WorldPosition - _player.ForwardFlat * 2.2f;
                    backStep.y = 0f;
                    MiniGameSession.EnterMiniGame(
                        _nearestInteractable.TargetSceneName,
                        _nearestInteractable.LocationId,
                        MiniGameSession.DreamWorldSceneName,
                        backStep,
                        _player.Yaw);
                }
            }
        }

        private void UpdateNearestPortal()
        {
            _nearestInteractable = null;
            float bestDist = float.MaxValue;
            Vector3 pPos = _player.WorldPosition;

            for (int i = 0; i < _portals.Count; i++)
            {
                WorldLocationPortal p = _portals[i];
                float dist = Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(p.transform.position.x, p.transform.position.z));
                if (dist <= p.InteractRadius && dist < bestDist)
                {
                    bestDist = dist;
                    _nearestInteractable = p;
                }
            }
        }

        private void UpdateObjective(int dreamMiniGameCount)
        {
            if (_nearestInteractable != null)
            {
                ObjectiveHUD.Set(GameInput.Hint("[E] ", "[X] ") + _nearestInteractable.DisplayName
                                 + (_nearestInteractable.IsRealmTransition ? "" : " — gir"),
                    _nearestInteractable.Description);
                return;
            }

            WorldLocationPortal closest = null;
            float best = float.MaxValue;
            Vector3 pPos = _player.WorldPosition;
            for (int i = 0; i < _portals.Count; i++)
            {
                WorldLocationPortal p = _portals[i];
                if (p.IsRealmTransition) continue;
                float d = Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(p.transform.position.x, p.transform.position.z));
                if (d < best)
                {
                    best = d;
                    closest = p;
                }
            }
            if (dreamMiniGameCount == 0 || closest == null)
            {
                ObjectiveHUD.Set("Uyanmak için geçide git", "Geçide yaklaşıp " + GameInput.Hint("E", "X") + " tuşuna bas.");
            }
            else
            {
                ObjectiveHUD.Set("Bir kâbusa gir",
                    "En yakın: " + closest.DisplayName + " (" + Mathf.RoundToInt(best) + " m)\nUyanmak için geçide git.");
            }
        }

        private void UpdateDreamHUD()
        {
            if (_hud == null) return;

            int dreamMiniGameCount = Mathf.Max(0, _portals.Count - 1);
            _hud.ScoreText.text = "Rüya Mini-Game: " + dreamMiniGameCount;
            _hud.AttemptsText.text = Cursor.lockState == CursorLockMode.Locked
                ? "Fare Kilitli (Çıkmak için Esc)"
                : "Etrafa bakmak için ekrana tıkla";
            _hud.HistoryText.text = "Rüya Alemi — Yeni rüya mini-game'leri Resources/MiniGames/ üzerinden otomatik eklenir";

            if (_locationsListText != null)
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("<b>RÜYA GEÇİTLERİ</b>\n");
                Vector3 pPos = _player.WorldPosition;
                for (int i = 0; i < _portals.Count; i++)
                {
                    WorldLocationPortal p = _portals[i];
                    float d = Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(p.transform.position.x, p.transform.position.z));
                    sb.Append("• ").Append(p.DisplayName).Append("  (").Append(Mathf.RoundToInt(d)).Append(" m)\n");
                }
                if (dreamMiniGameCount == 0)
                {
                    sb.Append("\n<i>Henüz rüya mini-game'i eklenmedi.\nRealm = DreamWorld tanımlı bir MiniGameDefinition eklenince burada otomatik görünür.</i>");
                }
                _locationsListText.text = sb.ToString();
            }

            UpdateObjective(dreamMiniGameCount);

            if (_interactBanner != null)
            {
                bool show = _nearestInteractable != null;
                _interactBanner.SetActive(show);
                if (show)
                {
                    _interactPromptText.text = "[E / X] " + _nearestInteractable.DisplayName;
                    _interactDescText.text = _nearestInteractable.Description + "  (" + _nearestInteractable.OwnerName + ")";
                }
            }
        }
    }
}
