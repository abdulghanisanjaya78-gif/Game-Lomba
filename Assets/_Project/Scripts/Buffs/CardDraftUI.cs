using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using ApiDiBawahTanah.Core;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ApiDiBawahTanah.Buffs
{
    public class CardDraftUI : MonoBehaviour
    {
        public static CardDraftUI Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._rootPanel != null && Instance._rootPanel.activeSelf;

        [Header("Style Assets (Optional - Auto Loaded if Null)")]
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Sprite buttonSprite;
        [SerializeField] private Sprite circleSprite;
        [SerializeField] private TMP_FontAsset tmpFont;

        private GameObject _rootPanel;
        private CanvasGroup _canvasGroup;
        private readonly List<CardSlotView> _slots = new List<CardSlotView>();
        private float _animTime = 0f;

        private class CardSlotView
        {
            public GameObject root;
            public RectTransform rt;
            public Image bgImage;
            public Image accentBar;
            public Image badgeBg;
            public TextMeshProUGUI badgeText;
            public Image iconImage;
            public Image iconCircle;
            public TextMeshProUGUI titleText;
            public TextMeshProUGUI descText;
            public Button button;
            public TextMeshProUGUI keyHintText;
            public bool isHovered;
            public int index;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            LoadDefaultsIfNeeded();
            BuildDraftOverlay();
            if (_rootPanel != null) _rootPanel.SetActive(false);
        }

        private void OnEnable()
        {
            GameEvents.OnCardDraftOpened += HandleDraftOpened;
            GameEvents.OnCardDraftClosed += HandleDraftClosed;
            GameEvents.OnLevelStarted += HandleDraftClosed;
        }

        private void OnDisable()
        {
            GameEvents.OnCardDraftOpened -= HandleDraftOpened;
            GameEvents.OnCardDraftClosed -= HandleDraftClosed;
            GameEvents.OnLevelStarted -= HandleDraftClosed;
        }

        private void LoadDefaultsIfNeeded()
        {
            var reg = RuntimeAssetRegistry.Instance;
            if (tmpFont == null && reg != null)
            {
                tmpFont = reg.kalamBoldFont != null ? reg.kalamBoldFont : reg.kalamRegularFont;
            }
            if (tmpFont == null)
            {
                tmpFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            }
            if (reg != null)
            {
                if (panelSprite == null) panelSprite = reg.fantasyPanelBg != null ? reg.fantasyPanelBg : reg.panelGrey;
                if (buttonSprite == null) buttonSprite = reg.btnYellowFlat;
                if (circleSprite == null) circleSprite = reg.circleWhite;
            }
#if UNITY_EDITOR
            if (reg == null || reg.kalamBoldFont == null)
            {
                var kf = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Font/Kalam-Bold SDF.asset");
                if (kf != null) tmpFont = kf;
            }
            if (panelSprite == null)
                panelSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_flat.png");
            if (buttonSprite == null)
                buttonSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png");
            if (circleSprite == null)
                circleSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/circle_white.png");
#endif
        }

        private void BuildDraftOverlay()
        {
            _rootPanel = new GameObject("Card_Draft_Overlay", typeof(RectTransform));
            _rootPanel.transform.SetParent(transform, false);
            var rootRt = _rootPanel.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            var backdrop = _rootPanel.AddComponent<Image>();
            backdrop.color = new Color(0.03f, 0.05f, 0.09f, 0.84f);

            _canvasGroup = _rootPanel.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;

            // Header Title
            var titleTmp = CreateText("Draft_Title", _rootPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 290f), new Vector2(900f, 56f),
                "PILIH PERLENGKAPAN LAPANGAN", 38f, FontStyles.Bold, new Color(1f, 0.85f, 0.35f));
            titleTmp.alignment = TextAlignmentOptions.Center;

            var subTmp = CreateText("Draft_Subtitle", _rootPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 244f), new Vector2(820f, 34f),
                "Pilih 1 kartu buff untuk sisa misi  •  Klik kartu atau tekan tombol [1] [2] [3]",
                18f, FontStyles.Normal, new Color(0.80f, 0.87f, 0.96f));
            subTmp.alignment = TextAlignmentOptions.Center;

            // Cards Container
            var rowGo = new GameObject("Cards_Row", typeof(RectTransform));
            rowGo.transform.SetParent(_rootPanel.transform, false);
            var rowRt = rowGo.GetComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0.5f, 0.5f);
            rowRt.anchorMax = new Vector2(0.5f, 0.5f);
            rowRt.pivot = new Vector2(0.5f, 0.5f);
            rowRt.anchoredPosition = new Vector2(0f, -24f);
            rowRt.sizeDelta = new Vector2(1060f, 440f);

            _slots.Clear();
            float cardW = 326f;
            float cardH = 425f;
            float spacing = 30f;

            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * (cardW + spacing);
                var slot = CreateCardSlot(rowGo.transform, i, new Vector2(x, 0f), new Vector2(cardW, cardH));
                _slots.Add(slot);
            }
        }

        private CardSlotView CreateCardSlot(Transform parent, int index, Vector2 pos, Vector2 size)
        {
            var cardGo = new GameObject($"Card_Slot_{index}", typeof(RectTransform));
            cardGo.transform.SetParent(parent, false);
            var rt = cardGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var bg = cardGo.AddComponent<Image>();
            if (panelSprite != null)
            {
                bg.sprite = panelSprite;
                bg.type = Image.Type.Sliced;
            }
            bg.color = new Color(0.09f, 0.13f, 0.12f, 0.96f);

            var borderSprite = RuntimeAssetRegistry.Instance != null ? RuntimeAssetRegistry.Instance.fantasyBorderDouble : null;
#if UNITY_EDITOR
            if (borderSprite == null)
                borderSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Border/panel-border-014.png");
#endif
            if (borderSprite != null)
            {
                var frameGo = new GameObject("Frame_Border", typeof(RectTransform));
                frameGo.transform.SetParent(cardGo.transform, false);
                var fRt = frameGo.GetComponent<RectTransform>();
                fRt.anchorMin = Vector2.zero;
                fRt.anchorMax = Vector2.one;
                fRt.offsetMin = Vector2.zero;
                fRt.offsetMax = Vector2.zero;
                var frameImg = frameGo.AddComponent<Image>();
                frameImg.sprite = borderSprite;
                if (borderSprite.border != Vector4.zero) frameImg.type = Image.Type.Sliced;
                frameImg.color = new Color(0.89f, 0.77f, 0.48f, 0.90f);
                frameImg.raycastTarget = false;
            }

            var btn = cardGo.AddComponent<Button>();
            btn.targetGraphic = bg;
            int captured = index;
            btn.onClick.AddListener(() => SelectSlot(captured));

            // Top color stripe
            var accentGo = new GameObject("Accent_Stripe", typeof(RectTransform));
            accentGo.transform.SetParent(cardGo.transform, false);
            var accRt = accentGo.GetComponent<RectTransform>();
            accRt.anchorMin = new Vector2(0f, 1f);
            accRt.anchorMax = new Vector2(1f, 1f);
            accRt.pivot = new Vector2(0.5f, 1f);
            accRt.anchoredPosition = new Vector2(0f, 0f);
            accRt.sizeDelta = new Vector2(0f, 12f);
            var accentImg = accentGo.AddComponent<Image>();
            accentImg.color = new Color(0.25f, 0.78f, 0.52f);
            accentImg.raycastTarget = false;

            // Badge Pill ("BUFF" / "TRADE-OFF")
            var badgeGo = new GameObject("Type_Badge", typeof(RectTransform));
            badgeGo.transform.SetParent(cardGo.transform, false);
            var bRt = badgeGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.5f, 1f);
            bRt.anchorMax = new Vector2(0.5f, 1f);
            bRt.pivot = new Vector2(0.5f, 1f);
            bRt.anchoredPosition = new Vector2(0f, -26f);
            bRt.sizeDelta = new Vector2(138f, 28f);
            var badgeImg = badgeGo.AddComponent<Image>();
            if (panelSprite != null)
            {
                badgeImg.sprite = panelSprite;
                badgeImg.type = Image.Type.Sliced;
            }
            badgeImg.color = new Color(0.16f, 0.55f, 0.34f, 0.95f);
            badgeImg.raycastTarget = false;

            var badgeTxt = CreateText("Badge_Text", badgeGo.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                "BUFF", 13f, FontStyles.Bold, Color.white);
            badgeTxt.alignment = TextAlignmentOptions.Center;

            // Icon Circle + Icon Sprite
            var iconBgGo = new GameObject("Icon_Circle", typeof(RectTransform));
            iconBgGo.transform.SetParent(cardGo.transform, false);
            var icRt = iconBgGo.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.5f, 1f);
            icRt.anchorMax = new Vector2(0.5f, 1f);
            icRt.pivot = new Vector2(0.5f, 1f);
            icRt.anchoredPosition = new Vector2(0f, -68f);
            icRt.sizeDelta = new Vector2(98f, 98f);
            var iconCircleImg = iconBgGo.AddComponent<Image>();
            if (circleSprite != null) iconCircleImg.sprite = circleSprite;
            iconCircleImg.color = new Color(0.18f, 0.25f, 0.35f, 0.95f);
            iconCircleImg.raycastTarget = false;

            var iconGo = new GameObject("Icon_Sprite", typeof(RectTransform));
            iconGo.transform.SetParent(iconBgGo.transform, false);
            var iRt = iconGo.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.5f, 0.5f);
            iRt.anchorMax = new Vector2(0.5f, 0.5f);
            iRt.pivot = new Vector2(0.5f, 0.5f);
            iRt.anchoredPosition = Vector2.zero;
            iRt.sizeDelta = new Vector2(64f, 64f);
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.color = Color.white;
            iconImg.raycastTarget = false;

            // Card Title
            var titleTxt = CreateText("Card_Title", cardGo.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -172f), new Vector2(290f, 48f),
                "Kartu Buff", 21f, FontStyles.Bold, Color.white);
            titleTxt.alignment = TextAlignmentOptions.Center;
            titleTxt.textWrappingMode = TextWrappingModes.Normal;

            // Card Description
            var descTxt = CreateText("Card_Desc", cardGo.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -228f), new Vector2(278f, 124f),
                "+Efek kartu", 16f, FontStyles.Normal, new Color(0.86f, 0.91f, 0.97f));
            descTxt.alignment = TextAlignmentOptions.Top;
            descTxt.textWrappingMode = TextWrappingModes.Normal;

            // Bottom Hint Pill
            var hintGo = new GameObject("Pick_Hint", typeof(RectTransform));
            hintGo.transform.SetParent(cardGo.transform, false);
            var hRt = hintGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 0f);
            hRt.anchorMax = new Vector2(0.5f, 0f);
            hRt.pivot = new Vector2(0.5f, 0f);
            hRt.anchoredPosition = new Vector2(0f, 20f);
            hRt.sizeDelta = new Vector2(220f, 40f);
            var hintImg = hintGo.AddComponent<Image>();
            if (buttonSprite != null)
            {
                hintImg.sprite = buttonSprite;
                hintImg.type = Image.Type.Sliced;
            }
            hintImg.color = new Color(0.95f, 0.78f, 0.25f, 1f);
            hintImg.raycastTarget = false;

            var keyHintTxt = CreateText("Hint_Text", hintGo.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                $"[{index + 1}] PILIH", 16f, FontStyles.Bold, new Color(0.10f, 0.12f, 0.16f));
            keyHintTxt.alignment = TextAlignmentOptions.Center;

            var slot = new CardSlotView
            {
                root = cardGo,
                rt = rt,
                bgImage = bg,
                accentBar = accentImg,
                badgeBg = badgeImg,
                badgeText = badgeTxt,
                iconImage = iconImg,
                iconCircle = iconCircleImg,
                titleText = titleTxt,
                descText = descTxt,
                button = btn,
                keyHintText = keyHintTxt,
                index = index
            };

            // Hover scale via EventTrigger
            var trigger = cardGo.AddComponent<EventTrigger>();
            var enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enterEntry.callback.AddListener(_ => slot.isHovered = true);
            trigger.triggers.Add(enterEntry);

            var exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exitEntry.callback.AddListener(_ => slot.isHovered = false);
            trigger.triggers.Add(exitEntry);

            return slot;
        }

        private void HandleDraftOpened(BuffCardData[] choices)
        {
            if (_rootPanel == null || choices == null) return;

            for (int i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                slot.isHovered = false;
                if (i < choices.Length && choices[i] != null)
                {
                    var card = choices[i];
                    slot.root.SetActive(true);
                    slot.titleText.text = card.title;
                    slot.descText.text = card.description;
                    slot.accentBar.color = card.accentColor;
                    slot.iconCircle.color = Color.Lerp(new Color(0.14f, 0.18f, 0.26f), card.accentColor, 0.28f);

                    if (card.icon != null)
                    {
                        slot.iconImage.sprite = card.icon;
                        slot.iconImage.enabled = true;
                        slot.iconImage.color = Color.Lerp(Color.white, card.accentColor, 0.18f);
                    }
                    else
                    {
                        slot.iconImage.enabled = false;
                    }

                    if (card.isTradeOff)
                    {
                        slot.badgeText.text = "TRADE-OFF";
                        slot.badgeBg.color = new Color(0.84f, 0.44f, 0.12f, 0.98f);
                    }
                    else
                    {
                        slot.badgeText.text = "BUFF";
                        slot.badgeBg.color = new Color(0.16f, 0.62f, 0.36f, 0.98f);
                    }
                    slot.keyHintText.text = $"[{i + 1}] PILIH";
                }
                else
                {
                    slot.root.SetActive(false);
                }
            }

            _animTime = 0f;
            _canvasGroup.alpha = 0f;
            _rootPanel.transform.SetAsLastSibling();
            _rootPanel.SetActive(true);
        }

        private void HandleDraftClosed()
        {
            if (_rootPanel != null)
            {
                _rootPanel.SetActive(false);
            }
        }

        private void Update()
        {
            if (!IsOpen) return;

            _animTime += Time.unscaledDeltaTime;
            _canvasGroup.alpha = Mathf.Clamp01(_animTime / 0.18f);

            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (!s.root.activeSelf) continue;
                float pop = Mathf.Clamp01((_animTime - i * 0.04f) / 0.20f);
                float baseScale = Mathf.Lerp(0.88f, 1.0f, pop);
                float target = s.isHovered ? baseScale * 1.05f : baseScale;
                s.rt.localScale = Vector3.Lerp(s.rt.localScale, Vector3.one * target, Time.unscaledDeltaTime * 14f);
            }

            // Number shortcuts 1 / 2 / 3
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SelectSlot(0);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SelectSlot(1);
                else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SelectSlot(2);
            }
#else
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) SelectSlot(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) SelectSlot(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) SelectSlot(2);
#endif
        }

        private void SelectSlot(int index)
        {
            if (CardDraftDirector.Instance != null)
            {
                CardDraftDirector.Instance.PickCard(index);
            }
        }

        private TextMeshProUGUI CreateText(string name, Transform parent,
            Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size,
            string content, float fontSize, FontStyles style, Color color)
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
            if (tmpFont != null) tmp.font = tmpFont;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
