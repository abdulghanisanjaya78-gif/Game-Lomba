using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.UI
{
    /// <summary>
    /// 4-Tab Tactical Guide Modal ("Panduan Taktis: Pemadam Gambut").
    /// Replaces legacy static probe text and integrates directly with TutorialDirector.
    /// Reuses existing Non-AI Kenney UI and Game-icons sprites.
    /// </summary>
    public class TutorialModalUI : MonoBehaviour
    {
        public static TutorialModalUI Instance { get; private set; }

        [Header("Modal Root")]
        [SerializeField] private GameObject tutorialPanel;

        [Header("Buttons")]
        [SerializeField] private Button closeButton;

        [Header("Optional Pre-wired Icons")]
        [SerializeField] private Sprite hoseIcon;
        [SerializeField] private Sprite shovelIcon;
        [SerializeField] private Sprite dogIcon;
        [SerializeField] private Sprite hydroBombIcon;
        [SerializeField] private Sprite buffCardIcon;
        [SerializeField] private Sprite coffeeItemIcon;
        [SerializeField] private Sprite alertIcon;
        [SerializeField] private Sprite waterDropIcon;

        private const int TabCount = 4;
        private readonly Button[] _tabButtons = new Button[TabCount];
        private readonly Image[] _tabImages = new Image[TabCount];
        private readonly GameObject[] _tabPages = new GameObject[TabCount];
        private int _currentTab = 0;
        private bool _tabsInitialized = false;
        private bool _pausedByTutorialModal = false;
        private Button _startPracticeButton;

        public bool IsOpen => tutorialPanel != null && tutorialPanel.activeSelf;

        private struct GuideEntry
        {
            public string title;
            public string description;
            public Color accent;
            public Sprite icon;

            public GuideEntry(string t, string d, Color a, Sprite i)
            {
                title = t;
                description = d;
                accent = a;
                icon = i;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (tutorialPanel != null) tutorialPanel.SetActive(false);
            if (closeButton != null) closeButton.onClick.AddListener(HideTutorial);

            LoadFallbackIcons();
            BuildTabbedContentIfNeeded();
        }

        public void ShowTutorial()
        {
            ShowTutorial(showPracticeButton: true);
        }

        public void ShowTutorial(bool showPracticeButton)
        {
            if (tutorialPanel != null)
            {
                BuildTabbedContentIfNeeded();
                ApplyBottomButtonsLayout(showPracticeButton);
                SelectTab(0);
                if (Time.timeScale > 0f &&
                    (MainMenuUI.Instance == null || !MainMenuUI.Instance.IsMenuOpen) &&
                    (PauseMenuUI.Instance == null || !PauseMenuUI.Instance.IsPaused) &&
                    !Buffs.CardDraftUI.IsOpen)
                {
                    Time.timeScale = 0f;
                    _pausedByTutorialModal = true;
                }
                tutorialPanel.transform.SetAsLastSibling();
                tutorialPanel.SetActive(true);
            }
        }

        public void HideTutorial()
        {
            if (tutorialPanel != null)
            {
                tutorialPanel.SetActive(false);
            }
            if (_pausedByTutorialModal)
            {
                _pausedByTutorialModal = false;
                if ((PauseMenuUI.Instance == null || !PauseMenuUI.Instance.IsPaused) &&
                    !Buffs.CardDraftUI.IsOpen &&
                    (MainMenuUI.Instance == null || !MainMenuUI.Instance.IsMenuOpen))
                {
                    Time.timeScale = 1f;
                }
            }
        }

        public void SelectTab(int tabIndex)
        {
            _currentTab = Mathf.Clamp(tabIndex, 0, TabCount - 1);
            for (int i = 0; i < TabCount; i++)
            {
                bool active = (i == _currentTab);
                if (_tabPages[i] != null) _tabPages[i].SetActive(active);
                if (_tabImages[i] != null)
                {
                    _tabImages[i].color = active
                        ? new Color(0.18f, 0.58f, 0.85f, 1f)
                        : new Color(0.16f, 0.20f, 0.28f, 0.95f);
                }
            }
        }

        private void OnStartInteractiveTutorialClicked()
        {
            HideTutorial();

            if (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused)
            {
                PauseMenuUI.Instance.ResumeGame();
            }
            if (MainMenuUI.Instance != null && MainMenuUI.Instance.IsMenuOpen)
            {
                MainMenuUI.Instance.StartGame();
            }

            TutorialDirector.Instance?.StartInteractiveTutorial(forceRestart: true);
        }

        private void LoadFallbackIcons()
        {
            var reg = RuntimeAssetRegistry.Instance;
            if (reg != null)
            {
                if (hoseIcon == null) hoseIcon = reg.iconHose;
                if (shovelIcon == null) shovelIcon = reg.iconShovel;
                if (dogIcon == null) dogIcon = reg.iconDog;
                if (hydroBombIcon == null) hydroBombIcon = reg.iconHydroBomb;
                if (buffCardIcon == null) buffCardIcon = reg.iconBuffOverdrive;
                if (coffeeItemIcon == null) coffeeItemIcon = reg.iconItemCoffee;
                if (alertIcon == null) alertIcon = reg.iconBuffCannon;
                if (waterDropIcon == null) waterDropIcon = reg.waterDroplet;
            }
#if UNITY_EDITOR
            if (hoseIcon == null) hoseIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/icon_hose.png");
            if (shovelIcon == null) shovelIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/icon_shovel.png");
            if (dogIcon == null) dogIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Buffs/icon_buff_dog.png");
            if (hydroBombIcon == null) hydroBombIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Buffs/icon_hydro_bomb.png");
            if (buffCardIcon == null) buffCardIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Buffs/icon_buff_overdrive.png");
            if (coffeeItemIcon == null) coffeeItemIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Buffs/icon_item_coffee.png");
            if (alertIcon == null) alertIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Buffs/icon_buff_cannon.png");
            if (waterDropIcon == null) waterDropIcon = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/WaterBar_HD_Droplet.png");
#endif
        }

        private void BuildTabbedContentIfNeeded()
        {
            if (_tabsInitialized || tutorialPanel == null) return;
            _tabsInitialized = true;

            Transform dialogTr = tutorialPanel.transform.Find("Tutorial_Dialog");
            if (dialogTr == null) return;

            var dialogRt = dialogTr.GetComponent<RectTransform>();
            if (dialogRt != null)
            {
                dialogRt.sizeDelta = new Vector2(860f, 620f);
            }

            // Hide or clear legacy single-page text if present
            var legacyContent = dialogTr.Find("Tutorial_Content");
            if (legacyContent != null)
            {
                legacyContent.gameObject.SetActive(false);
            }

            var oldTabs = dialogTr.Find("Tutorial_Tabs_Row");
            if (oldTabs != null) Destroy(oldTabs.gameObject);
            var oldBody = dialogTr.Find("Tutorial_Pages_Container");
            if (oldBody != null) Destroy(oldBody.gameObject);
            var oldStartBtn = dialogTr.Find("Start_Practice_Button");
            if (oldStartBtn != null) Destroy(oldStartBtn.gameObject);

            var reg = RuntimeAssetRegistry.Instance;
            TMP_FontAsset font = reg != null ? (reg.kalamBoldFont != null ? reg.kalamBoldFont : reg.kalamRegularFont) : null;
            if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (font == null) font = TMP_Settings.defaultFontAsset;

            Sprite panelSprite = null;
            Sprite btnBlueSprite = null;
            Sprite btnGreySprite = null;
            if (reg != null)
            {
                panelSprite = reg.kenneyRectDepthFlat != null ? reg.kenneyRectDepthFlat : reg.panelGrey;
                btnBlueSprite = reg.btnBlueFlat;
                btnGreySprite = reg.btnGreyFlat;
            }
#if UNITY_EDITOR
            if (font == null) font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Font/Kalam-Bold SDF.asset");
            if (panelSprite == null) panelSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png");
            if (btnBlueSprite == null) btnBlueSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/button_rectangle_depth_flat.png");
            if (btnGreySprite == null) btnGreySprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png");
#endif

            var titleTmp = dialogTr.Find("Tutorial_Title")?.GetComponent<TextMeshProUGUI>();
            if (titleTmp != null)
            {
                titleTmp.text = "PANDUAN TAKTIS: PEMADAM GAMBUT";
                titleTmp.fontSize = 25f;
            }

            // 1. Tab Strip Row
            var tabsRow = CreateRect("Tutorial_Tabs_Row", dialogTr,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -68f), new Vector2(800f, 40f));
            var hlg = tabsRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            string[] tabLabels =
            {
                "1. Kontrol & Alat",
                "2. Pelacakan & Alam",
                "3. Bom Air & Buff",
                "4. Api Letup & Misi"
            };

            for (int i = 0; i < TabCount; i++)
            {
                int capturedIdx = i;
                var tabGo = new GameObject($"Tab_{i}", typeof(RectTransform));
                tabGo.transform.SetParent(tabsRow.transform, false);
                var img = tabGo.AddComponent<Image>();
                if (btnGreySprite != null) { img.sprite = btnGreySprite; img.type = Image.Type.Sliced; }
                var btn = tabGo.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.onClick.AddListener(() => SelectTab(capturedIdx));

                var lbl = CreateTMP("Label", tabGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(-10f, -4f), tabLabels[i], 13.5f, FontStyles.Bold, Color.white, font);
                lbl.alignment = TextAlignmentOptions.Center;

                _tabButtons[i] = btn;
                _tabImages[i] = img;
            }

            // 2. Pages Container
            var pagesContainer = CreateRect("Tutorial_Pages_Container", dialogTr,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -4f), new Vector2(800f, 396f));

            // Define 4 clean pages matching actual current mechanics
            GuideEntry[][] pagesData = new GuideEntry[][]
            {
                new GuideEntry[]
                {
                    new GuideEntry("Gerak & Lari Cepat  [WASD] / [Panah] + [Shift]",
                        "Patroli lahan gambut dengan WASD. Tahan Shift untuk berlari cepat ke titik bahaya (perhatikan bar Stamina di kiri-bawah & busur kanan di kaki karakter).",
                        new Color(0.35f, 0.92f, 0.55f), null),
                    new GuideEntry("[1] Selang Air — Tahan [Klik Kiri] & Isi Ulang di Sungai",
                        "Semprot terus bara atau api permukaan hingga padam & tanah menjadi lembap. Mendekatlah ke tepi Sungai atau Jembatan untuk mengisi tangki air secara otomatis!",
                        new Color(0.28f, 0.88f, 1.0f), hoseIcon),
                    new GuideEntry("[2] Sekop Parit — Gali Sekat Bakar Penghalang Api",
                        "Klik tanah gambut kosong untuk menggali parit penahan rambatan api (diam 2 detik). Maksimal 5 muatan parit, pulih otomatis setiap 25 detik.",
                        new Color(1.0f, 0.72f, 0.25f), shovelIcon),
                    new GuideEntry("Navigasi Cepat  [M] Mini-Map  &  [Esc] Pause",
                        "Buka/tutup peta api permukaan dengan [M]. Api terbuka ditandai merah, anjing pelacak kuning, dan Api Letup berkedip merah muda-kuning.",
                        new Color(0.75f, 0.85f, 1.0f), waterDropIcon)
                },
                new GuideEntry[]
                {
                    new GuideEntry("[F] Anjing Pelacak — Endus Bara Tersembunyi",
                        "Api gambut sering membara di bawah tanah sebelum muncul ke permukaan! Tekan [F] agar anjing berlari melacak bara terdekat dan menyorot area 5x5 di tanah & Mini-Map.",
                        new Color(0.35f, 0.88f, 1.0f), dogIcon),
                    new GuideEntry("Asap Tipis & Retakan Tanah Kering",
                        "Kepulan asap tipis menandakan tanah gambut di bawahnya mulai membara. Tanah yang mengering memunculkan retakan cokelat dan jauh lebih cepat terbakar.",
                        new Color(1.0f, 0.78f, 0.30f), alertIcon),
                    new GuideEntry("Perilaku Satwa Liar di Cagar Alam",
                        "Rusa dan rubah di Hutan Barat Laut peka terhadap panas bawah tanah — perhatikan saat satwa mulai gelisah atau berlari menjauhi titik ancaman!",
                        new Color(0.45f, 0.92f, 0.55f), null)
                },
                new GuideEntry[]
                {
                    new GuideEntry("[Q] Bom Air Raksasa (Ledakan Hydro 5x5)",
                        "Meteran Bom Air terisi pasif dan bertambah lebih cepat setiap kali Anda memadamkan api atau menggali parit. Saat 100%, arahkan kursor dan tekan [Q] untuk memadamkan area 5x5 seketika!",
                        new Color(0.28f, 0.90f, 1.0f), hydroBombIcon),
                    new GuideEntry("Sistem Draft Kartu Buff (Pilih 1 dari 3)",
                        "Setiap mencapai target jumlah petak api yang dipadamkan (progres di kiri-atas), misi terjeda sejenak untuk memilih 1 Kartu Buff permanen (tekan [1]/[2]/[3] atau klik kartu).",
                        new Color(1.0f, 0.85f, 0.28f), buffCardIcon),
                    new GuideEntry("Item Suplai di Lapangan (Kopi & Jerigen)",
                        "Ambil item berkilau yang sesekali muncul di peta untuk bonus sementara seperti Stamina Tak Terbatas, Air Gratis, atau isi ulang tangki penuh.",
                        new Color(0.42f, 0.95f, 0.72f), coffeeItemIcon)
                },
                new GuideEntry[]
                {
                    new GuideEntry("Ancaman Langka: API LETUP (Lompat Sungai & Parit)",
                        "Api spesial berkedip dengan hitung mundur 5.5 detik! Jika tidak disiram sebelum meledak, bara akan melompat menyeberangi sungai maupun parit! Padamkan tepat waktu untuk bonus +10% Bom Air.",
                        new Color(1.0f, 0.35f, 0.78f), alertIcon),
                    new GuideEntry("Kondisi MENANG: Bertahan 8 Menit Hingga Hujan Turun",
                        "Pertahankan pos sampai waktu misi 08:00 habis. Pada detik ke-450 awan mendung berkumpul, dan hujan deras turun memadamkan seluruh lahan gambut.",
                        new Color(0.32f, 0.92f, 0.55f), waterDropIcon),
                    new GuideEntry("Kondisi KALAH: Desa Runtuh atau Hutan Hangus >= 60%",
                        "Misi gagal jika Integritas Desa Warga mencapai 0% atau >= 60% Cagar Alam Barat Laut hangus permanen. Prioritaskan api yang mendekati batas desa dan hutan!",
                        new Color(1.0f, 0.32f, 0.28f), alertIcon)
                }
            };

            for (int p = 0; p < TabCount; p++)
            {
                var pageGo = CreateRect($"Page_{p}", pagesContainer.transform,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                var vlg = pageGo.AddComponent<VerticalLayoutGroup>();
                vlg.spacing = 10f;
                vlg.padding = new RectOffset(4, 4, 6, 6);
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                var entries = pagesData[p];
                for (int e = 0; e < entries.Length; e++)
                {
                    BuildGuideCardRow(pageGo.transform, entries[e], panelSprite, font);
                }

                _tabPages[p] = pageGo;
            }

            // 3. Bottom Action Buttons: Create "Mulai Latihan Interaktif" and position Close_Button
            _startPracticeButton = CreateButton("Start_Practice_Button", dialogTr,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-135f, 32f), new Vector2(280f, 46f),
                "Mulai Latihan Interaktif", 16f, btnBlueSprite,
                new Color(0.22f, 0.72f, 0.96f, 1f), font, OnStartInteractiveTutorialClicked);

            ApplyBottomButtonsLayout(showPracticeButton: true);
            SelectTab(0);
        }

        private void ApplyBottomButtonsLayout(bool showPracticeButton)
        {
            if (_startPracticeButton != null)
            {
                _startPracticeButton.gameObject.SetActive(showPracticeButton);
            }

            if (closeButton != null)
            {
                var closeRt = closeButton.GetComponent<RectTransform>();
                if (closeRt != null)
                {
                    closeRt.anchoredPosition = showPracticeButton
                        ? new Vector2(145f, 32f)
                        : new Vector2(0f, 32f);
                    closeRt.sizeDelta = showPracticeButton
                        ? new Vector2(210f, 46f)
                        : new Vector2(240f, 46f);
                }
            }
        }

        private void BuildGuideCardRow(Transform parent, GuideEntry entry, Sprite panelSprite, TMP_FontAsset font)
        {
            var card = new GameObject("Guide_Card", typeof(RectTransform));
            card.transform.SetParent(parent, false);
            var le = card.AddComponent<LayoutElement>();
            le.preferredHeight = 86f;
            le.minHeight = 76f;

            var bg = card.AddComponent<Image>();
            if (panelSprite != null) { bg.sprite = panelSprite; bg.type = Image.Type.Sliced; }
            bg.color = new Color(0.13f, 0.17f, 0.25f, 0.96f);

            // Left accent bar
            var accentBar = CreateRect("Accent", card.transform,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(6f, 0f));
            var aImg = accentBar.AddComponent<Image>();
            aImg.color = entry.accent;

            float textLeftOffset = 18f;
            if (entry.icon != null)
            {
                var iconBox = CreateRect("Icon", card.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(16f, 0f), new Vector2(48f, 48f));
                var iconImg = iconBox.AddComponent<Image>();
                iconImg.sprite = entry.icon;
                iconImg.preserveAspect = true;
                iconImg.color = Color.white;
                textLeftOffset = 76f;
            }

            var titleTxt = CreateTMP("Title", card.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(textLeftOffset, -8f), new Vector2(-(textLeftOffset + 14f), 24f),
                entry.title, 15.5f, FontStyles.Bold, entry.accent, font);
            titleTxt.alignment = TextAlignmentOptions.Left;

            var descTxt = CreateTMP("Desc", card.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(textLeftOffset, -33f), new Vector2(-(textLeftOffset + 14f), -38f),
                entry.description, 13.5f, FontStyles.Normal, new Color(0.92f, 0.95f, 0.99f), font);
            descTxt.alignment = TextAlignmentOptions.TopLeft;
            descTxt.textWrappingMode = TextWrappingModes.Normal;
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size,
            string text, float fontSize, FontStyles style, Color color, TMP_FontAsset font)
        {
            var go = CreateRect(name, parent, aMin, aMax, pivot, pos, size);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.raycastTarget = false;
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static Button CreateButton(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size,
            string label, float fontSize, Sprite bgSprite, Color bgColor, TMP_FontAsset font, UnityEngine.Events.UnityAction onClick)
        {
            var go = CreateRect(name, parent, aMin, aMax, pivot, pos, size);
            var img = go.AddComponent<Image>();
            if (bgSprite != null)
            {
                img.sprite = bgSprite;
                if (bgSprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            }
            img.color = bgColor;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var lbl = CreateTMP("Label", go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-12f, -4f), label, fontSize, FontStyles.Bold, Color.white, font);
            lbl.alignment = TextAlignmentOptions.Center;
            return btn;
        }
    }
}
