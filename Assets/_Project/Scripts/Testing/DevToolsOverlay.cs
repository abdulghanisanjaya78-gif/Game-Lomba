#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Player;
using ApiDiBawahTanah.Companion;
using ApiDiBawahTanah.Village;
using ApiDiBawahTanah.Buffs;
using ApiDiBawahTanah.UI;
using ApiDiBawahTanah.Wildlife;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace ApiDiBawahTanah.Testing
{
    /// <summary>
    /// In-game Dev Tools overlay for fast playtesting (Unity Editor & Development Build only).
    /// Toggle with Backquote (`) or F9.
    /// </summary>
    public class DevToolsOverlay : MonoBehaviour
    {
        public static DevToolsOverlay Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._panelRoot != null && Instance._panelRoot.activeSelf;

        private enum Tab { Quick, Buffs, FireMap, World }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("--- DEV TOOLS ---");
            DontDestroyOnLoad(go);
            go.AddComponent<DevToolsOverlay>();
        }

        private Canvas _canvas;
        private GameObject _panelRoot;
        private TextMeshProUGUI _telemetryText;
        private TMP_FontAsset _font;
        private Sprite _panelSprite;
        private Sprite _btnSprite;

        private Tab _activeTab = Tab.Quick;
        private readonly Dictionary<Tab, GameObject> _tabContents = new Dictionary<Tab, GameObject>();
        private readonly Dictionary<Tab, Image> _tabButtonImages = new Dictionary<Tab, Image>();

        // Cached dynamic buttons to refresh colors/labels cleanly
        private readonly List<(BuffCardData card, Image bg, TextMeshProUGUI lbl)> _cardToggles = new List<(BuffCardData, Image, TextMeshProUGUI)>();
        private readonly List<Action> _stateRefreshes = new List<Action>();

        // Local dev states
        private float _devSpeed = 1f;
        private bool _devSpeedOverrideActive;
        private bool _godWater;
        private bool _godStamina;
        private bool _instantDig;
        private bool _godVillage;
        private bool _hudHidden;

        private float _telemetryTimer;
        private float _fpsSmooth = 60f;
        private float _uiRefreshTimer;

        // Cached scene refs
        private GameManager _gm;
        private FireSimulator _sim;
        private IgnitionDirector _ign;
        private GridView _gridView;
        private PlayerController _player;
        private ToolController _tools;
        private WaterTank _tank;
        private DogCompanion _dog;
        private VillageIntegrity _village;
        private GameObject _hudCanvasGo;

        private static readonly Color ColBg = new Color(0.08f, 0.10f, 0.14f, 0.94f);
        private static readonly Color ColSection = new Color(0.13f, 0.16f, 0.22f, 0.95f);
        private static readonly Color ColBtn = new Color(0.20f, 0.25f, 0.34f, 1f);
        private static readonly Color ColBtnActive = new Color(0.18f, 0.62f, 0.38f, 1f);
        private static readonly Color ColBtnWarn = new Color(0.75f, 0.38f, 0.16f, 1f);
        private static readonly Color ColBtnDanger = new Color(0.74f, 0.20f, 0.22f, 1f);
        private static readonly Color ColAccent = new Color(1.0f, 0.82f, 0.30f, 1f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureEventSystem();
            LoadAssets();
            BuildCanvas();
            SetOpen(false);
            Debug.Log("<color=#66d9ff>[DevTools] Siap! Tekan [`] (Backquote) atau [F9] saat bermain untuk buka/tutup Dev Tools.</color>");
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            GameEvents.OnBuffsChanged += RefreshDynamicStates;
            GameEvents.OnLevelStarted += RebindSceneRefs;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            GameEvents.OnBuffsChanged -= RefreshDynamicStates;
            GameEvents.OnLevelStarted -= RebindSceneRefs;
        }

        private void HandleSceneLoaded(Scene s, LoadSceneMode m)
        {
            RebindSceneRefs();
            RebuildBuffButtonsIfNeeded();
        }

        private void LoadAssets()
        {
            _font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
#if UNITY_EDITOR
            _panelSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_grey.png");
            _btnSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png");
#endif
        }

        private void RebindSceneRefs()
        {
            _gm = GameManager.Instance ?? FindAnyObjectByType<GameManager>();
            _sim = FindAnyObjectByType<FireSimulator>();
            _ign = FindAnyObjectByType<IgnitionDirector>();
            _gridView = FindAnyObjectByType<GridView>();
            _player = FindAnyObjectByType<PlayerController>();
            _tools = FindAnyObjectByType<ToolController>();
            _tank = FindAnyObjectByType<WaterTank>();
            _dog = DogCompanion.Instance ?? FindAnyObjectByType<DogCompanion>();
            _village = VillageIntegrity.Instance ?? FindAnyObjectByType<VillageIntegrity>();
            if (_hudCanvasGo == null) _hudCanvasGo = GameObject.Find("HUD_Canvas");

            ApplyCheatFlagsToScene();
        }

        private void ApplyCheatFlagsToScene()
        {
            if (_tank != null) _tank.DevInfiniteWater = _godWater;
            if (_player != null) _player.DevInfiniteStamina = _godStamina;
            if (_tools != null) _tools.DevInstantDig = _instantDig;
            if (_village != null) _village.DevInvulnerable = _godVillage;
        }

        public void SetOpen(bool open)
        {
            if (_panelRoot == null) return;
            _panelRoot.SetActive(open);
            if (open)
            {
                EnsureEventSystem();
                Cursor.visible = true;
                RebindSceneRefs();
                RebuildBuffButtonsIfNeeded();
                UpdateTelemetry();
                RefreshDynamicStates();
            }
        }

        private static void EnsureEventSystem()
        {
            var es = EventSystem.current ?? FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
            }
#if ENABLE_INPUT_SYSTEM
            var mod = es.GetComponent<InputSystemUIInputModule>();
            if (mod == null)
            {
                mod = es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
            if (mod.actionsAsset == null)
            {
                mod.AssignDefaultActions();
            }
            var oldMod = es.GetComponent<StandaloneInputModule>();
            if (oldMod != null) Destroy(oldMod);
#else
            if (es.GetComponent<StandaloneInputModule>() == null)
            {
                es.gameObject.AddComponent<StandaloneInputModule>();
            }
#endif
        }

        public void ToggleOpen() => SetOpen(!IsOpen);

        private void Update()
        {
            bool togglePressed = false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                togglePressed = kb.backquoteKey.wasPressedThisFrame || kb.f9Key.wasPressedThisFrame;
            }
#else
            togglePressed = Input.GetKeyDown(KeyCode.BackQuote) || Input.GetKeyDown(KeyCode.F9);
#endif
            if (togglePressed)
            {
                ToggleOpen();
            }

            // Maintain dev timeScale only when explicitly overridden in Dev Tools and no modal/bot controls timeScale
            bool botControlsTime = PlaytestBotController.Instance != null && PlaytestBotController.Instance.IsBotActive;
            if (!botControlsTime && _devSpeedOverrideActive && !CardDraftUI.IsOpen &&
                (PauseMenuUI.Instance == null || !PauseMenuUI.Instance.IsPaused) &&
                !IsMainMenuOpen())
            {
                if (Mathf.Abs(Time.timeScale - _devSpeed) > 0.01f && _devSpeed >= 0f)
                {
                    Time.timeScale = _devSpeed;
                }
            }

            // Smooth FPS tracking
            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f)
            {
                _fpsSmooth = Mathf.Lerp(_fpsSmooth, 1f / dt, 0.1f);
            }

            if (!IsOpen) return;

            _telemetryTimer += dt;
            if (_telemetryTimer >= 0.20f)
            {
                _telemetryTimer = 0f;
                UpdateTelemetry();
            }

            _uiRefreshTimer += dt;
            if (_uiRefreshTimer >= 0.4f)
            {
                _uiRefreshTimer = 0f;
                RefreshDynamicStates();
            }
        }

        private bool IsMainMenuOpen()
        {
            if (_hudCanvasGo == null) return false;
            var mm = _hudCanvasGo.transform.Find("Main_Menu_Overlay");
            return mm != null && mm.gameObject.activeSelf;
        }

        private void BuildCanvas()
        {
            var cGo = new GameObject("DevTools_Canvas");
            cGo.transform.SetParent(transform, false);
            _canvas = cGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 160;

            var scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            cGo.AddComponent<GraphicRaycaster>();

            // Right-side compact panel
            _panelRoot = CreatePanel("DevTools_Panel", cGo.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-16f, -10f), new Vector2(372f, 840f), ColBg, _panelSprite);

            // Header bar
            var header = CreatePanel("Header", _panelRoot.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -6f), new Vector2(-12f, 38f), ColSection, _panelSprite);

            var title = CreateText("Title", header.transform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(10f, 0f), new Vector2(-52f, 30f),
                "DEV TOOLS  [` / F9]", 16f, FontStyles.Bold, ColAccent);
            title.alignment = TextAlignmentOptions.Left;

            CreateButton("CloseBtn", header.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-4f, 0f), new Vector2(30f, 28f),
                "X", 14f, ColBtnDanger, () => SetOpen(false));

            // Telemetry Box
            var teleBox = CreatePanel("Telemetry_Box", _panelRoot.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -50f), new Vector2(-16f, 76f), ColSection, _panelSprite);
            _telemetryText = CreateText("Telemetry_Txt", teleBox.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f), new Vector2(-14f, -8f),
                "Loading telemetry...", 12.5f, FontStyles.Normal, new Color(0.88f, 0.94f, 1f));
            _telemetryText.alignment = TextAlignmentOptions.TopLeft;

            // Tabs Row
            var tabsRow = new GameObject("Tabs_Row", typeof(RectTransform));
            tabsRow.transform.SetParent(_panelRoot.transform, false);
            var trt = tabsRow.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -132f);
            trt.sizeDelta = new Vector2(-16f, 32f);
            var hlg = tabsRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 4f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            CreateTabButton(tabsRow.transform, Tab.Quick, "Umum");
            CreateTabButton(tabsRow.transform, Tab.Buffs, "Buffs");
            CreateTabButton(tabsRow.transform, Tab.FireMap, "Api/Map");
            CreateTabButton(tabsRow.transform, Tab.World, "TP/Sesi");

            // Body ScrollView
            var scrollGo = new GameObject("Body_Scroll", typeof(RectTransform));
            scrollGo.transform.SetParent(_panelRoot.transform, false);
            var srt = scrollGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 1f);
            srt.offsetMin = new Vector2(8f, 10f);
            srt.offsetMax = new Vector2(-8f, -170f);

            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 28f;

            var viewport = new GameObject("Viewport", typeof(RectTransform));
            viewport.transform.SetParent(scrollGo.transform, false);
            var vrt = viewport.GetComponent<RectTransform>();
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = Vector2.zero;
            vrt.offsetMax = Vector2.zero;
            viewport.AddComponent<RectMask2D>();
            scroll.viewport = vrt;

            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var crt = content.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(0f, 600f);
            var csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            scroll.content = crt;

            // Build tab containers inside Scroll Content
            BuildQuickTab(CreateTabContainer(content.transform, Tab.Quick));
            BuildBuffsTab(CreateTabContainer(content.transform, Tab.Buffs));
            BuildFireMapTab(CreateTabContainer(content.transform, Tab.FireMap));
            BuildWorldTab(CreateTabContainer(content.transform, Tab.World));

            SelectTab(Tab.Quick);
        }

        private Transform CreateTabContainer(Transform parent, Tab tab)
        {
            var go = new GameObject($"Tab_{tab}", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var csf = go.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _tabContents[tab] = go;
            return go.transform;
        }

        private void CreateTabButton(Transform parent, Tab tab, string label)
        {
            var btnGo = new GameObject($"TabBtn_{tab}", typeof(RectTransform));
            btnGo.transform.SetParent(parent, false);
            var img = btnGo.AddComponent<Image>();
            if (_btnSprite != null) { img.sprite = _btnSprite; img.type = Image.Type.Sliced; }
            img.color = ColBtn;
            var btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => SelectTab(tab));

            var txt = CreateText("Txt", btnGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                label, 13f, FontStyles.Bold, Color.white);
            txt.alignment = TextAlignmentOptions.Center;
            _tabButtonImages[tab] = img;
        }

        private void SelectTab(Tab tab)
        {
            _activeTab = tab;
            foreach (var kv in _tabContents) kv.Value.SetActive(kv.Key == tab);
            foreach (var kv in _tabButtonImages) kv.Value.color = kv.Key == tab ? ColBtnActive : ColBtn;
            if (tab == Tab.Buffs) RebuildBuffButtonsIfNeeded();
            RefreshDynamicStates();
        }

        // ─── TAB 1: UMUM (Time, Cheats, Quick Refill) ────────────────────
        private void BuildQuickTab(Transform root)
        {
            AddSectionHeader(root, "KECEPATAN & WAKTU");
            var rowSpeed = AddRow(root, 32f);
            float[] speeds = { 0f, 0.5f, 1f, 2f, 4f, 8f };
            string[] speedLabels = { "Pause", "0.5x", "1x", "2x", "4x", "8x" };
            for (int i = 0; i < speeds.Length; i++)
            {
                float sp = speeds[i];
                var (img, _) = AddRowButton(rowSpeed, speedLabels[i], ColBtn, () =>
                {
                    _devSpeed = sp;
                    _devSpeedOverrideActive = !Mathf.Approximately(sp, 1f);
                    Time.timeScale = sp;
                    if (PlaytestBotController.Instance != null && PlaytestBotController.Instance.IsBotActive && sp > 0f)
                    {
                        PlaytestBotController.Instance.BotTimeScale = sp;
                    }
                    RefreshDynamicStates();
                });
                _stateRefreshes.Add(() => img.color = Mathf.Approximately(_devSpeed, sp) ? ColBtnActive : ColBtn);
            }

            var rowJump = AddRow(root, 32f);
            AddRowButton(rowJump, "+30s", ColBtn, () => _gm?.DevAdvanceTime(30f));
            AddRowButton(rowJump, "+60s", ColBtn, () => _gm?.DevAdvanceTime(60f));
            AddRowButton(rowJump, "t=448 (Mendung)", ColBtnWarn, () => _gm?.DevJumpToTime(448f));
            AddRowButton(rowJump, "t=478 (Hujan)", ColBtnWarn, () => _gm?.DevJumpToTime(478f));

            AddSectionHeader(root, "CHEATS PEMAIN");
            AddToggleButton(root, "Air Tangki Tak Terbatas", () => _godWater, v => { _godWater = v; ApplyCheatFlagsToScene(); });
            AddToggleButton(root, "Stamina Tak Terbatas", () => _godStamina, v => { _godStamina = v; ApplyCheatFlagsToScene(); });
            AddToggleButton(root, "Gali Parit Instan (0.05s)", () => _instantDig, v => { _instantDig = v; ApplyCheatFlagsToScene(); });
            AddToggleButton(root, "Desa Kebal Api (God)", () => _godVillage, v => { _godVillage = v; ApplyCheatFlagsToScene(); });

            var rowRefill = AddRow(root, 34f);
            AddRowButton(rowRefill, "Refill Semua (Air/Stamina/Parit/Anjing/Ult)", ColBtnActive, () =>
            {
                RebindSceneRefs();
                _tank?.RefillFull();
                _player?.DevRefillStamina();
                _tools?.DevRefillTrenches();
                _dog?.DevResetCooldown();
                WaterUltimateController.Instance?.DevFillCharge();
                GameEvents.TriggerWarningToast("Dev: Semua resource + Ultimate 100% penuh!");
            });

            AddSectionHeader(root, "AKSI CEPAT LAINNYA");
            var rowMisc = AddRow(root, 32f);
            AddRowButton(rowMisc, "Isi Bom Air 100% [Q]", ColBtnActive, () =>
            {
                WaterUltimateController.Instance?.DevFillCharge();
                GameEvents.TriggerWarningToast("Dev: Ultimate Bom Air [Q] SIAP 100%!");
            });
            AddRowButton(rowMisc, "Buka Draft Kartu", ColBtnWarn, () => CardDraftDirector.Instance?.DebugOpenDraft());
            AddRowButton(rowMisc, "Spawn Bara Depan", ColBtnWarn, () => SpawnEmberAhead(0.45f));
            var rowMisc2 = AddRow(root, 32f);
            AddRowButton(rowMisc2, "Padamkan Semua Api", ColBtnActive, ExtinguishAllFire);
            AddRowButton(rowMisc2, "Toggle F1 Heatmap", ColBtn, () =>
            {
                RebindSceneRefs();
                if (_gridView != null) _gridView.showDebugHeatmap = !_gridView.showDebugHeatmap;
            });

            var rowTut = AddRow(root, 32f);
            AddRowButton(rowTut, "Mulai Tutorial", ColBtnActive, () => TutorialDirector.Instance?.ResetTutorialProgressAndStart());
            AddRowButton(rowTut, "Lewati Tutorial", ColBtn, () => TutorialDirector.Instance?.SkipTutorial());
            AddRowButton(rowTut, "Buka Panduan 4-Tab", ColBtnWarn, () => UI.TutorialModalUI.Instance?.ShowTutorial());

            AddSectionHeader(root, "PLAYTEST BOT [F8]");
            AddToggleButton(root, "Bot Playtest Aktif (F8)",
                () => PlaytestBotController.Instance != null && PlaytestBotController.Instance.IsBotActive,
                v =>
                {
                    if (v) PlaytestBotController.Instance?.StartSingleBot(1f);
                    else PlaytestBotController.Instance?.StopBot();
                });
            AddToggleButton(root, "Mode Taktis Penuh (OFF = Baseline)",
                () => PlaytestBotController.Instance == null || PlaytestBotController.Instance.Mode == PlaytestBotController.BotMode.TacticalFull,
                v =>
                {
                    if (PlaytestBotController.Instance != null)
                    {
                        PlaytestBotController.Instance.Mode = v ? PlaytestBotController.BotMode.TacticalFull : PlaytestBotController.BotMode.FairBaseline;
                    }
                });
            var rowBot = AddRow(root, 32f);
            AddRowButton(rowBot, "Bot Live 1x", ColBtnActive, () => PlaytestBotController.Instance?.StartSingleBot(1f));
            AddRowButton(rowBot, "Bot Live 4x", ColBtnWarn, () => PlaytestBotController.Instance?.StartSingleBot(4f));
            AddRowButton(rowBot, "Batch 3 Sesi (4x)", ColBtnDanger, () => PlaytestBotController.Instance?.StartBatchPlaytest(3, 4f));
        }

        // ─── TAB 2: BUFFS & ITEMS ────────────────────────────────────────
        private Transform _cardsContainer;
        private Transform _itemsContainer;
        private bool _buffListsBuilt;

        private void BuildBuffsTab(Transform root)
        {
            AddSectionHeader(root, "DRAFT & RESET");
            var r0 = AddRow(root, 34f);
            AddRowButton(r0, "Buka Draft 1/3", ColBtnWarn, () => CardDraftDirector.Instance?.DebugOpenDraft());
            AddRowButton(r0, "Clear Semua Buff", ColBtnDanger, () => BuffManager.Instance?.ResetBuffs());

            AddSectionHeader(root, "TOGGLE KARTU BUFF (KLIK AKTIF/MATI)");
            var cardsGo = new GameObject("Cards_Container", typeof(RectTransform));
            cardsGo.transform.SetParent(root, false);
            var cvlg = cardsGo.AddComponent<VerticalLayoutGroup>();
            cvlg.spacing = 4f;
            cvlg.childControlWidth = true;
            cvlg.childControlHeight = false;
            cvlg.childForceExpandWidth = true;
            var ccsf = cardsGo.AddComponent<ContentSizeFitter>();
            ccsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _cardsContainer = cardsGo.transform;

            AddSectionHeader(root, "ITEM SUPLAI (SPAWN / PAKAI LANGSUNG)");
            var itemsGo = new GameObject("Items_Container", typeof(RectTransform));
            itemsGo.transform.SetParent(root, false);
            var ivlg = itemsGo.AddComponent<VerticalLayoutGroup>();
            ivlg.spacing = 4f;
            ivlg.childControlWidth = true;
            ivlg.childControlHeight = false;
            ivlg.childForceExpandWidth = true;
            var icsf = itemsGo.AddComponent<ContentSizeFitter>();
            icsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _itemsContainer = itemsGo.transform;
        }

        private void RebuildBuffButtonsIfNeeded()
        {
            if (_buffListsBuilt || _cardsContainer == null || _itemsContainer == null) return;
            var dir = CardDraftDirector.Instance;
            var sp = ItemPickupSpawner.Instance;
            if (dir == null && sp == null) return;

            _cardToggles.Clear();
            if (dir != null && dir.CardPool != null)
            {
                foreach (var card in dir.CardPool)
                {
                    if (card == null) continue;
                    var row = AddRow(_cardsContainer, 30f);
                    var c = card;
                    var (img, lbl) = AddRowButton(row, card.title, ColBtn, () =>
                    {
                        var bm = BuffManager.Instance;
                        if (bm == null) return;
                        if (bm.HasCard(c)) bm.RemoveCard(c);
                        else bm.AddCard(c);
                        RefreshDynamicStates();
                    });
                    _cardToggles.Add((c, img, lbl));
                }
            }

            if (sp != null && sp.ItemPool != null)
            {
                for (int i = 0; i < sp.ItemPool.Length; i++)
                {
                    var item = sp.ItemPool[i];
                    if (item == null) continue;
                    int idx = i;
                    var it = item;
                    var row = AddRow(_itemsContainer, 30f);
                    AddRowButton(row, $"Spawn: {item.title}", ColBtn, () => sp.DebugSpawnNearPlayer(idx));
                    AddRowButton(row, $"Pakai: {item.shortLabel}", ColBtnActive, () => BuffManager.Instance?.AddTimedItem(it));
                }
            }

            _buffListsBuilt = true;
            RefreshDynamicStates();
        }

        // ─── TAB 3: API & MAP ────────────────────────────────────────────
        private void BuildFireMapTab(Transform root)
        {
            AddSectionHeader(root, "VISUALISASI & SPAWN API");
            AddToggleButton(root, "Tampilkan Heatmap Bawah Tanah (F1)",
                () => _gridView != null && _gridView.showDebugHeatmap,
                v => { RebindSceneRefs(); if (_gridView != null) _gridView.showDebugHeatmap = v; });

            var r1 = AddRow(root, 32f);
            AddRowButton(r1, "Bara Depan (0.45)", ColBtnWarn, () => SpawnEmberAhead(0.45f));
            AddRowButton(r1, "Api Terbuka Depan (0.85)", ColBtnDanger, () => SpawnEmberAhead(0.85f));

            var r2 = AddRow(root, 32f);
            AddRowButton(r2, "Spawn Bara Acak", ColBtnWarn, () => _ign?.DevSpawnRandomEmber());
            AddRowButton(r2, "Spawn Api Letup (Lompat)", ColBtnDanger, () => ExplosiveFireDirector.Instance?.DevTriggerExplosiveFire(4.0f));
            AddRowButton(r2, "Padamkan Semua Api", ColBtnActive, ExtinguishAllFire);

            var r3 = AddRow(root, 32f);
            AddRowButton(r3, "Hanguskan Depan (Tes Pohon)", ColBtnDanger, () => SpawnEmberAhead(1.0f));
            AddRowButton(r3, "Pulihkan Sel Hangus", ColBtn, RestoreScorchedCells);

            AddSectionHeader(root, "INTEGRITAS DESA");
            var r4 = AddRow(root, 32f);
            AddRowButton(r4, "Desa 100%", ColBtnActive, () => _village?.DevSetIntegrity(100f));
            AddRowButton(r4, "Desa 50%", ColBtnWarn, () => _village?.DevSetIntegrity(50f));
            AddRowButton(r4, "Desa 10%", ColBtnDanger, () => _village?.DevSetIntegrity(10f));
        }

        // ─── TAB 4: TELEPORT & SESI ──────────────────────────────────────
        private void BuildWorldTab(Transform root)
        {
            AddSectionHeader(root, "TELEPORT CEPAT");
            var r1 = AddRow(root, 32f);
            AddRowButton(r1, "Titik Awal (15,14)", ColBtn, () => TeleportCoord(15, 14));
            AddRowButton(r1, "Jembatan Utara (11,24)", ColBtn, () => TeleportCoord(11, 24));
            var r2 = AddRow(root, 32f);
            AddRowButton(r2, "Jembatan Barat (4,15)", ColBtn, () => TeleportCoord(4, 15));
            AddRowButton(r2, "Desa (22,8)", ColBtn, () => TeleportCoord(22, 8));
            var r3 = AddRow(root, 32f);
            AddRowButton(r3, "Cagar Alam (6,24)", ColBtn, () => TeleportCoord(6, 24));
            AddRowButton(r3, "Zona Timur Laut (24,24)", ColBtn, () => TeleportCoord(24, 24));

            AddSectionHeader(root, "KONTROL SESI & TAMPILAN");
            var r4 = AddRow(root, 34f);
            AddRowButton(r4, "Trigger MENANG", ColBtnActive, () => _gm?.TriggerWin());
            AddRowButton(r4, "Trigger KALAH", ColBtnDanger, () => _gm?.TriggerLose("Dev Tools: Uji Layar Kalah"));

            var r5 = AddRow(root, 34f);
            AddRowButton(r5, "Turunkan Hujan", ColBtnActive, () => FindAnyObjectByType<Session.RainEvent>()?.ForceStartRain());
            AddRowButton(r5, "Restart Sesi", ColBtnWarn, () =>
            {
                _devSpeed = 1f;
                _devSpeedOverrideActive = false;
                Time.timeScale = 1f;
                _gm?.StartLevel();
            });
            AddToggleButton(root, "Sembunyikan HUD Game (Screenshot)", () => _hudHidden, v =>
            {
                _hudHidden = v;
                if (_hudCanvasGo == null) _hudCanvasGo = GameObject.Find("HUD_Canvas");
                if (_hudCanvasGo != null) _hudCanvasGo.SetActive(!v);
            });
        }

        // ─── ACTIONS ─────────────────────────────────────────────────────
        private void SpawnEmberAhead(float targetHeat)
        {
            RebindSceneRefs();
            if (_sim == null || _sim.Grid == null || _player == null) return;
            var grid = _sim.Grid;
            float cs = _sim.Tuning != null ? _sim.Tuning.cellSize : 2.0f;

            Vector3 fwd = _player.transform.forward;
            Vector3 targetPos = _player.transform.position + fwd * (cs * 1.5f);
            GridCoord c = new GridCoord(
                Mathf.Clamp(Mathf.RoundToInt(targetPos.x / cs), 0, grid.Width - 1),
                Mathf.Clamp(Mathf.RoundToInt(targetPos.z / cs), 0, grid.Height - 1));

            if (!grid.IsFlammable(c))
            {
                c = _player.CurrentGridCoord;
            }
            if (grid.IsValidCoord(c) && grid.IsFlammable(c))
            {
                bool wasBurn = grid.GetHeat(c) >= (_sim.Tuning != null ? _sim.Tuning.burningThreshold : 0.7f);
                grid.SetHeat(c, targetHeat);
                if (!wasBurn && targetHeat >= 0.7f)
                {
                    grid.SetWasBurning(c.x, c.z, true);
                    GameEvents.TriggerCellIgnitedVisible(c);
                }
                GameEvents.TriggerWarningToast($"Dev: Set heat ({c.x},{c.z}) = {targetHeat:F2}");
            }
        }

        private void ExtinguishAllFire()
        {
            RebindSceneRefs();
            if (_sim == null || _sim.Grid == null) return;
            var grid = _sim.Grid;
            float scorch = _sim.Tuning != null ? _sim.Tuning.scorchedThreshold : 1f;
            float smolder = _sim.Tuning != null ? _sim.Tuning.smolderingThreshold : 0.2f;
            int count = 0;

            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    float h = grid.GetHeat(x, z);
                    if (h > 0f && h < scorch)
                    {
                        grid.SetHeat(x, z, 0f);
                        grid.SetWasBurning(x, z, false);
                        grid.SetMoisture(x, z, Mathf.Max(grid.GetMoisture(x, z), 0.55f));
                        if (h >= smolder)
                        {
                            GameEvents.TriggerCellExtinguished(new GridCoord(x, z));
                            count++;
                        }
                    }
                }
            }
            GameEvents.TriggerWarningToast($"Dev: {count} titik api dipadamkan.");
        }

        private void RestoreScorchedCells()
        {
            RebindSceneRefs();
            if (_sim == null || _sim.Grid == null) return;
            var grid = _sim.Grid;
            float scorch = _sim.Tuning != null ? _sim.Tuning.scorchedThreshold : 1f;
            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    if (grid.GetHeat(x, z) >= scorch)
                    {
                        grid.SetHeat(x, z, 0f);
                        grid.SetWasBurning(x, z, false);
                        grid.SetMoisture(x, z, 0.45f);
                    }
                }
            }
            GameEvents.TriggerWarningToast("Dev: Sel hangus dipulihkan.");
        }

        private void TeleportCoord(int gx, int gz)
        {
            RebindSceneRefs();
            if (_player == null) return;
            float cs = (_sim != null && _sim.Tuning != null) ? _sim.Tuning.cellSize : 2.0f;
            _player.DevTeleport(new Vector3(gx * cs, 0.05f, gz * cs));
        }

        private void UpdateTelemetry()
        {
            if (_telemetryText == null) return;
            if (_gm == null) RebindSceneRefs();

            float st = _gm != null ? _gm.SessionTime : 0f;
            float dur = (_gm != null && _gm.CurrentFireTuning != null) ? _gm.CurrentFireTuning.sessionDuration : 480f;
            int min = Mathf.FloorToInt(st / 60f);
            int sec = Mathf.FloorToInt(st % 60f);
            int dMin = Mathf.FloorToInt(dur / 60f);
            int dSec = Mathf.FloorToInt(dur % 60f);

            GridCoord pc = _player != null ? _player.CurrentGridCoord : default;
            float wCur = _tank != null ? _tank.CurrentWater : 0f;
            float wMax = _tank != null ? _tank.MaxWater : 0f;
            int trCur = _tools != null ? _tools.TrenchCharges : 0;
            int trMax = _tools != null ? _tools.MaxTrenchCharges : 0;
            float vil = _village != null ? _village.CurrentIntegrity : 100f;

            int smoldering = 0, burning = 0, scorched = 0;
            var grid = _sim != null ? _sim.Grid : null;
            if (grid != null)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    for (int z = 0; z < grid.Height; z++)
                    {
                        float h = grid.GetHeat(x, z);
                        if (h >= 1f) scorched++;
                        else if (h >= 0.7f) burning++;
                        else if (h >= 0.2f) smoldering++;
                    }
                }
            }

            int aliveW = WildlifeManager.Instance != null ? WildlifeManager.Instance.AliveCount : 0;
            int totW = WildlifeManager.Instance != null ? WildlifeManager.Instance.TotalCount : 0;
            int ultPct = WaterUltimateController.Instance != null ? Mathf.FloorToInt(WaterUltimateController.Instance.ChargeNormalized * 100f) : 0;
            var bot = PlaytestBotController.Instance;
            string botTag = (bot != null && bot.IsBotActive)
                ? $"<color=#4ef289>BOT: {bot.CurrentActionLabel}</color>"
                : (bot != null && !string.IsNullOrEmpty(bot.LastBatchSummary) ? $"<color=#88ddff>{bot.LastBatchSummary}</color>" : "BOT: OFF [F8]");

            _telemetryText.text =
                $"Waktu: <b>{min:00}:{sec:00}</b>/{dMin:00}:{dSec:00}  |  Speed: <b>{Time.timeScale:0.#}x</b>  |  FPS: <b>{Mathf.RoundToInt(_fpsSmooth)}</b>\n" +
                $"Pos: ({pc.x},{pc.z})  |  Air: {wCur:0}/{wMax:0}L  |  Parit: {trCur}/{trMax}  |  Ult[Q]: {ultPct}%  |  Desa: {vil:0}%\n" +
                $"Api: <color=#ff6644>{burning}</color>  |  Membara: <color=#ffd24c>{smoldering}</color>  |  Satwa: {aliveW}/{totW}  |  {botTag}";
        }

        private void RefreshDynamicStates()
        {
            for (int i = 0; i < _stateRefreshes.Count; i++) _stateRefreshes[i]?.Invoke();
            var bm = BuffManager.Instance;
            for (int i = 0; i < _cardToggles.Count; i++)
            {
                var (card, img, lbl) = _cardToggles[i];
                bool owned = bm != null && bm.HasCard(card);
                img.color = owned ? ColBtnActive : ColBtn;
                lbl.text = owned ? $"[AKTIF] {card.title}" : card.title;
            }
        }

        // ─── UI HELPERS ──────────────────────────────────────────────────
        private void AddSectionHeader(Transform parent, string title)
        {
            var go = new GameObject($"Header_{title}", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, 20f);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = title;
            tmp.fontSize = 11.5f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = ColAccent;
            tmp.alignment = TextAlignmentOptions.BottomLeft;
            tmp.raycastTarget = false;
        }

        private Transform AddRow(Transform parent, float height)
        {
            var go = new GameObject("Row", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, height);
            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 4f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return go.transform;
        }

        private (Image img, TextMeshProUGUI lbl) AddRowButton(Transform rowParent, string label, Color color, Action onClick)
        {
            var go = new GameObject($"Btn_{label}", typeof(RectTransform));
            go.transform.SetParent(rowParent, false);
            var img = go.AddComponent<Image>();
            if (_btnSprite != null) { img.sprite = _btnSprite; img.type = Image.Type.Sliced; }
            img.color = color;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var txt = CreateText("Txt", go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6f, -2f),
                label, 12f, FontStyles.Bold, Color.white);
            txt.alignment = TextAlignmentOptions.Center;
            txt.textWrappingMode = TextWrappingModes.Normal;
            return (img, txt);
        }

        private void AddToggleButton(Transform parent, string label, Func<bool> getter, Action<bool> setter)
        {
            var row = AddRow(parent, 30f);
            Image imgRef = null;
            TextMeshProUGUI lblRef = null;
            (imgRef, lblRef) = AddRowButton(row, label, ColBtn, () =>
            {
                bool next = !getter();
                setter(next);
                RefreshDynamicStates();
            });
            _stateRefreshes.Add(() =>
            {
                bool on = getter();
                imgRef.color = on ? ColBtnActive : ColBtn;
                lblRef.text = $"{(on ? "[ON] " : "[OFF] ")}{label}";
            });
        }

        private GameObject CreatePanel(string name, Transform parent,
            Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color col, Sprite sp)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            if (sp != null) { img.sprite = sp; img.type = Image.Type.Sliced; }
            img.color = col;
            return go;
        }

        private Button CreateButton(string name, Transform parent,
            Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size,
            string label, float fontSize, Color col, Action onClick)
        {
            var go = CreatePanel(name, parent, aMin, aMax, pivot, pos, size, col, _btnSprite);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateText("Txt", go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                label, fontSize, FontStyles.Bold, Color.white);
            txt.alignment = TextAlignmentOptions.Center;
            return btn;
        }

        private TextMeshProUGUI CreateText(string name, Transform parent,
            Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size,
            string text, float fontSize, FontStyles style, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
#endif
