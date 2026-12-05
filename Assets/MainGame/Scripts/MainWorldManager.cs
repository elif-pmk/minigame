using System.Collections.Generic;
using System.Text;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.MainGame
{
    /// <summary>
    /// Ana oyun sahnesi (şimdilik boş arazi).
    /// Tüm Resources/MiniGames/ altındaki MainWorld tanımlı mini-game'leri otomatik keşfedip
    /// farklı dünya lokasyonlarına yerleştirir; kimse bu sahneyi düzenlemeden yeni mini-game ekleyebilir.
    /// </summary>
    public class MainWorldManager : MonoBehaviour
    {
        [Header("Boş Arazi Ayarları")]
        public float terrainSize = 180f;
        public Vector3 dreamPortalPosition = new Vector3(26f, 0f, -16f);

        [Header("Sahne Referansları")]
        public Camera mainCamera;

        private FirstPersonController _player;
        private readonly List<WorldLocationPortal> _portals = new List<WorldLocationPortal>();
        private WorldLocationPortal _nearestInteractable;

        private TrainingHUDRefs _hud;
        private GameObject _interactBanner;
        private TextMeshProUGUI _interactPromptText;
        private TextMeshProUGUI _interactDescText;
        private TextMeshProUGUI _locationsListText;

        private void Start()
        {
            ConfigureDaylightAtmosphere();
            BuildEmptyTerrainIfNeeded();
            SpawnAllLocations();
            SetupFpsPlayer();
            BuildHubHUD();
        }

        private void ConfigureDaylightAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.76f, 0.84f, 0.88f, 1f);
            RenderSettings.fogDensity = 0.006f;
            RenderSettings.ambientIntensity = 1.0f;
        }

        public void BuildEmptyTerrainIfNeeded()
        {
            Transform existing = transform.Find("MainWorld_Terrain");
            if (existing != null) return;

            GameObject root = new GameObject("MainWorld_Terrain");
            root.transform.SetParent(transform, false);

            Material grassMat = TrainingVisualUtils.CreateMaterial(new Color(0.28f, 0.44f, 0.22f), 0.10f);
            Material borderStoneMat = TrainingVisualUtils.CreateMaterial(new Color(0.48f, 0.50f, 0.48f), 0.18f);
            Material spawnStoneMat = TrainingVisualUtils.CreateMaterial(new Color(0.58f, 0.57f, 0.52f), 0.22f);

            // Geniş boş çim arazi
            TrainingVisualUtils.CreatePart("EmptyFieldGround", PrimitiveType.Cube, root.transform,
                new Vector3(0f, -0.25f, 0f), Vector3.zero, new Vector3(terrainSize, 0.5f, terrainSize), grassMat);

            // Başlangıç taş dairesi
            TrainingVisualUtils.CreatePart("SpawnPad", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(4.5f, 0.04f, 4.5f), spawnStoneMat);

            // Ufukta hafif sınır taşları
            int markers = 24;
            float r = (terrainSize * 0.5f) - 4f;
            for (int i = 0; i < markers; i++)
            {
                float angle = (i / (float)markers) * Mathf.PI * 2f;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * r, 0.6f, Mathf.Sin(angle) * r);
                TrainingVisualUtils.CreatePart("BorderStone_" + i, PrimitiveType.Cube, root.transform,
                    pos, new Vector3(0f, -angle * Mathf.Rad2Deg, 0f), new Vector3(1.2f, 1.4f, 2.2f), borderStoneMat);
            }
        }

        private void SpawnAllLocations()
        {
            _portals.Clear();
            GameObject portalRoot = new GameObject("WorldLocations_Root");
            portalRoot.transform.SetParent(transform, false);

            // 1) Tüm takım üyelerinin Resources/MiniGames/ altına eklediği MainWorld mini-game'lerini otomatik yükle
            List<MiniGameDefinition> defs = MiniGameRegistry.LoadForRealm(MiniGameRealm.MainWorld);

            for (int i = 0; i < defs.Count; i++)
            {
                MiniGameDefinition def = defs[i];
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

            // 2) Rüya Alemi Geçidi (Ana Dünya <-> Rüya Alemi)
            WorldLocationPortal dreamPortal = WorldLocationPortal.Create(
                portalRoot.transform,
                "dream_world_portal",
                "Rüya Alemi Geçidi",
                "Rüya sahneleri ve rüya mini-game'lerinin bulunduğu aleme geç.",
                "Ortak",
                MiniGameSession.DreamWorldSceneName,
                dreamPortalPosition,
                new Color(0.62f, 0.34f, 0.96f, 1f),
                3.6f,
                isRealmTransition: true);
            _portals.Add(dreamPortal);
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
            mainCamera.fieldOfView = 65f;

            GameObject playerGo = new GameObject("FPS_Player");
            _player = playerGo.AddComponent<FirstPersonController>();
            _player.worldBoundaryRadius = (terrainSize * 0.5f) - 5f;

            Vector3 spawnPos = Vector3.zero;
            float spawnYaw = 0f;
            if (MiniGameSession.HasSavedReturnPosition && MiniGameSession.ReturnSceneName == MiniGameSession.MainWorldSceneName)
            {
                spawnPos = MiniGameSession.SavedReturnPosition;
                spawnYaw = MiniGameSession.SavedReturnYaw;
                MiniGameSession.ClearSavedReturnPosition();
            }

            _player.Initialize(mainCamera, spawnPos, spawnYaw);
        }

        private void BuildHubHUD()
        {
            _hud = TrainingHUDBuilder.BuildHUD(
                "ANA DÜNYA (BOŞ ARAZİ — FPS)",
                "WASD / Sol Çubuk: Yürü  •  Fare (Ekrana Tıkla) / Sağ Çubuk: Etrafa Bak  •  Shift / L3: Koş  •  Space / A: Zıpla  •  E / X: Mini-Game'e Gir  •  Tab / View: Rüya Alemi",
                "Rüya Alemi [Tab]",
                () => _player.Initialize(mainCamera, Vector3.zero, 0f),
                () => MiniGameSession.TravelToRealm(MiniGameSession.DreamWorldSceneName));

            // Merkez küçük nişan noktası
            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CenterDot",
                _hud.RootRect,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(6f, 6f),
                new Color(1f, 1f, 1f, 0.8f));
            dot.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            // Sağ üst keşfedilen lokasyonlar listesi (tüm portalları sığdıracak dinamik yükseklik)
            ObjectiveHUD.TopOffset = 100f;
            float listHeight = Mathf.Clamp(54f + _portals.Count * 22f, 220f, 520f);
            RectTransform listPanel = TrainingHUDBuilder.CreatePanel(
                "LocationsListPanel",
                _hud.RootRect,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-22f, -118f),
                new Vector2(390f, listHeight),
                new Color(0.06f, 0.08f, 0.11f, 0.76f));

            _locationsListText = TrainingHUDBuilder.CreateText(
                "LocationsListText",
                listPanel,
                "",
                15f,
                FontStyles.Normal,
                new Color(0.90f, 0.93f, 0.96f, 1f),
                TextAlignmentOptions.TopLeft,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-24f, -20f));

            // Etkileşim Banner'ı (Bir portalın yakınına gelince görünür)
            RectTransform banner = TrainingHUDBuilder.CreatePanel(
                "InteractPromptPanel",
                _hud.RootRect,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 92f),
                new Vector2(560f, 96f),
                new Color(0.07f, 0.09f, 0.13f, 0.90f));
            _interactBanner = banner.gameObject;
            _interactBanner.SetActive(false);

            _interactPromptText = TrainingHUDBuilder.CreateText(
                "InteractTitle",
                banner,
                "[E / X] Mini-Game'e Gir",
                26f,
                FontStyles.Bold,
                new Color(1f, 0.86f, 0.38f, 1f),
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
                new Color(0.84f, 0.88f, 0.92f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 12f),
                new Vector2(530f, 32f));
        }

        private void Update()
        {
            if (_player == null) return;

            Keyboard kb = Keyboard.current;
            if (GameInput.ExitPressed)
            {
                MiniGameSession.TravelToRealm(MiniGameSession.DreamWorldSceneName);
                return;
            }

            UpdateNearestPortal();
            UpdateHubHUD();

            if (_nearestInteractable != null && GameInput.InteractPressed)
            {
                ActivatePortal(_nearestInteractable);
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

        private void ActivatePortal(WorldLocationPortal portal)
        {
            if (portal.IsRealmTransition)
            {
                MiniGameSession.TravelToRealm(portal.TargetSceneName);
            }
            else
            {
                // Portalın biraz önüne dönüş noktası kaydet
                Vector3 backStep = _player.WorldPosition - _player.ForwardFlat * 2.2f;
                backStep.y = 0f;
                MiniGameSession.EnterMiniGame(
                    portal.TargetSceneName,
                    portal.LocationId,
                    MiniGameSession.MainWorldSceneName,
                    backStep,
                    _player.Yaw);
            }
        }

        private void UpdateObjective()
        {
            if (_nearestInteractable != null)
            {
                ObjectiveHUD.Set(GameInput.Hint("[E] ", "[X] ") + _nearestInteractable.DisplayName + " — gir",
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
            ObjectiveHUD.Set("Bir mekâna yürü ve içine gir",
                closest != null
                    ? "En yakın: " + closest.DisplayName + " (" + Mathf.RoundToInt(best) + " m)\nParlayan işaretlere yaklaş."
                    : "Parlayan işaretlere yaklaş.");
        }

        private void UpdateHubHUD()
        {
            if (_hud == null) return;

            _hud.ScoreText.text = "Lokasyon Sayısı: " + _portals.Count;
            _hud.AttemptsText.text = Cursor.lockState == CursorLockMode.Locked
                ? "Fare Kilitli (Çıkmak için Esc)"
                : "Etrafa bakmak için ekrana tıkla";
            _hud.HistoryText.text = "Konum: (" + Mathf.RoundToInt(_player.WorldPosition.x) + ", " + Mathf.RoundToInt(_player.WorldPosition.z) + ")";

            if (_locationsListText != null)
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("<b>LOKASYONLAR</b>\n");
                Vector3 pPos = _player.WorldPosition;
                for (int i = 0; i < _portals.Count; i++)
                {
                    WorldLocationPortal p = _portals[i];
                    float d = Vector2.Distance(new Vector2(pPos.x, pPos.z), new Vector2(p.transform.position.x, p.transform.position.z));
                    sb.Append("• ").Append(p.DisplayName).Append("  (").Append(Mathf.RoundToInt(d)).Append(" m)\n");
                }
                _locationsListText.text = sb.ToString();
            }

            UpdateObjective();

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
