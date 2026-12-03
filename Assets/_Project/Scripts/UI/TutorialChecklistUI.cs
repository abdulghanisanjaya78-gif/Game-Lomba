using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.UI
{
    /// <summary>
    /// Non-intrusive Top-Right tutorial mission card (anchored below Pause button)
    /// plus a pulsing highlight ring that guides the player's eyes to the active HUD slot.
    /// </summary>
    public class TutorialChecklistUI : MonoBehaviour
    {
        private GameObject _cardRoot;
        private TextMeshProUGUI _headerText;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _bodyText;
        private TextMeshProUGUI _progressText;
        private Image _progressFill;
        private Button _skipButton;
        private Button _completeButton;

        // Pulsing highlight overlay over target HUD element (hotbar slot, stamina, water gauge)
        private RectTransform _highlightRingRt;
        private Image _highlightRingImg;
        private Transform _canvasTransform;
        private Transform _currentTargetTr;

        public static TutorialChecklistUI CreateOnCanvas(Transform canvasTransform)
        {
            if (canvasTransform == null) return null;

            var existing = canvasTransform.Find("Tutorial_Checklist_Card");
            if (existing != null)
            {
                var comp = existing.GetComponent<TutorialChecklistUI>();
                if (comp != null) return comp;
                Destroy(existing.gameObject);
            }

            var rootObj = new GameObject("Tutorial_Checklist_Card", typeof(RectTransform));
            rootObj.transform.SetParent(canvasTransform, false);

            var rt = rootObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-24f, -92f);
            rt.sizeDelta = new Vector2(354f, 234f);

            var ui = rootObj.AddComponent<TutorialChecklistUI>();
            ui.BuildVisuals(canvasTransform);
            return ui;
        }

        private void BuildVisuals(Transform canvasTransform)
        {
            _canvasTransform = canvasTransform;

            var reg = RuntimeAssetRegistry.Instance;
            TMP_FontAsset font = reg != null ? (reg.kalamBoldFont != null ? reg.kalamBoldFont : reg.kalamRegularFont) : null;
            if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (font == null) font = TMP_Settings.defaultFontAsset;

            Sprite panelSprite = null;
            Sprite borderSprite = null;
            Sprite dividerSprite = null;
            Sprite btnSprite = null;
            Sprite highlightBorderSprite = null;
            Sprite barGlossSprite = null;
            Sprite whiteSprite = null;
            if (reg != null)
            {
                panelSprite = reg.kenneyRectDepthFlat != null ? reg.kenneyRectDepthFlat : (reg.fantasyPanelBg != null ? reg.fantasyPanelBg : reg.panelBlue);
                borderSprite = null;
                dividerSprite = reg.fantasyDividerFade;
                btnSprite = reg.btnYellowFlat;
                highlightBorderSprite = reg.fantasyBorderOrnate != null ? reg.fantasyBorderOrnate : reg.btnYellowBorder;
                barGlossSprite = reg.kenneyBarGlossWhite;
                whiteSprite = reg.whiteSquare;
            }
#if UNITY_EDITOR
            if (reg == null || reg.kalamBoldFont == null)
            {
                var kf = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Font/Kalam-Bold SDF.asset");
                if (kf != null) font = kf;
            }
            if (panelSprite == null) panelSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png");
            if (dividerSprite == null) dividerSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Divider Fade/divider-fade-003.png");
            if (btnSprite == null) btnSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png");
            if (highlightBorderSprite == null) highlightBorderSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Border/panel-border-027.png");
            if (barGlossSprite == null) barGlossSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_gloss.png");
            if (whiteSprite == null) whiteSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/white_square.png");
#endif
            if (whiteSprite == null)
            {
                whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f));
            }

            _cardRoot = CreateChild("Tutorial_Card_Visuals", transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // Soft Floating Tactile Card (matching Overcooked rounded bevel style)
            var shadowGo = CreateChild("Drop_Shadow", _cardRoot.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(4f, 4f));
            var shadowImg = shadowGo.AddComponent<Image>();
            if (panelSprite != null) { shadowImg.sprite = panelSprite; if (panelSprite.border != Vector4.zero) shadowImg.type = Image.Type.Sliced; }
            shadowImg.color = new Color(0.02f, 0.04f, 0.04f, 0.55f);
            shadowImg.raycastTarget = false;

            var faceGo = CreateChild("Card_Face", _cardRoot.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var bgImg = faceGo.AddComponent<Image>();
            if (panelSprite != null)
            {
                bgImg.sprite = panelSprite;
                if (panelSprite.border != Vector4.zero) bgImg.type = Image.Type.Sliced;
            }
            bgImg.color = new Color(0.10f, 0.15f, 0.14f, 0.94f);
            bgImg.raycastTarget = false;

            // Top color strip pill
            var accentStrip = CreateChild("Top_Pill_Accent", _cardRoot.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(-24f, 5f));
            var accImg = accentStrip.AddComponent<Image>();
            accImg.sprite = barGlossSprite != null ? barGlossSprite : whiteSprite;
            accImg.color = new Color(0.28f, 0.88f, 0.98f, 0.95f);
            accImg.raycastTarget = false;

            // Header label
            _headerText = CreateTMP("Header_Text", _cardRoot.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-31f, -15f), new Vector2(-120f, 20f),
                "LATIHAN LAPANGAN (1/6)", 11.5f, FontStyles.Bold, new Color(0.96f, 0.88f, 0.62f), font);
            _headerText.alignment = TextAlignmentOptions.Left;

            // Progress Bar Track
            var trackGo = CreateChild("Progress_Track", _cardRoot.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -38f), new Vector2(-36f, 9f));
            var trackImg = trackGo.AddComponent<Image>();
            if (panelSprite != null)
            {
                trackImg.sprite = panelSprite;
                if (panelSprite.border != Vector4.zero) trackImg.type = Image.Type.Sliced;
            }
            else if (whiteSprite != null) trackImg.sprite = whiteSprite;
            trackImg.color = new Color(0.04f, 0.06f, 0.07f, 0.95f);
            trackImg.raycastTarget = false;

            var fillGo = CreateChild("Progress_Fill", trackGo.transform,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(-2f, -2f));
            _progressFill = fillGo.AddComponent<Image>();
            _progressFill.sprite = barGlossSprite != null ? barGlossSprite : whiteSprite;
            _progressFill.type = Image.Type.Filled;
            _progressFill.fillMethod = Image.FillMethod.Horizontal;
            _progressFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _progressFill.fillAmount = 1f / 6f;
            _progressFill.color = new Color(0.32f, 0.86f, 0.94f, 1f);
            _progressFill.raycastTarget = false;

            // Step Title
            _titleText = CreateTMP("Title_Text", _cardRoot.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -54f), new Vector2(-36f, 24f),
                "1. Patroli & Lari Cepat", 15.5f, FontStyles.Bold, new Color(1.0f, 0.88f, 0.35f), font);
            _titleText.alignment = TextAlignmentOptions.Left;

            // Step Instruction Body
            _bodyText = CreateTMP("Body_Text", _cardRoot.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -82f), new Vector2(-36f, 82f),
                "", 13f, FontStyles.Normal, new Color(0.93f, 0.96f, 1.0f), font);
            _bodyText.alignment = TextAlignmentOptions.TopLeft;
            _bodyText.textWrappingMode = TextWrappingModes.Normal;

            // Live Progress Hint
            _progressText = CreateTMP("Progress_Text", _cardRoot.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 40f), new Vector2(-36f, 22f),
                "", 12f, FontStyles.Bold, new Color(0.65f, 0.95f, 0.82f), font);
            _progressText.alignment = TextAlignmentOptions.Left;

            // Skip Button (top-right inside card)
            _skipButton = CreateSmallButton("Skip_Button", _cardRoot.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-15f, -13f), new Vector2(68f, 22f),
                "Lewati", 11f, new Color(0.24f, 0.30f, 0.29f, 0.95f), panelSprite != null ? panelSprite : whiteSprite, font,
                () => TutorialDirector.Instance?.SkipTutorial());

            // Complete / Ready Button (bottom-right, visible on final briefing step)
            _completeButton = CreateSmallButton("Complete_Button", _cardRoot.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-16f, 14f), new Vector2(150f, 26f),
                "Siap Bertugas! [Spasi]", 11.5f, new Color(0.18f, 0.72f, 0.42f, 1f), btnSprite != null ? btnSprite : whiteSprite, font,
                () => TutorialDirector.Instance?.CompleteTutorial());
            _completeButton.gameObject.SetActive(false);

            // Highlight Ring on Canvas using FantasyBorders ornate corners
            var ringGo = CreateChild("Tutorial_HUD_Highlight_Ring", canvasTransform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(96f, 96f));
            _highlightRingRt = ringGo.GetComponent<RectTransform>();
            _highlightRingImg = ringGo.AddComponent<Image>();
            if (highlightBorderSprite != null)
            {
                _highlightRingImg.sprite = highlightBorderSprite;
                if (highlightBorderSprite.border != Vector4.zero) _highlightRingImg.type = Image.Type.Sliced;
            }
            _highlightRingImg.color = new Color(0.96f, 0.84f, 0.40f, 0.95f);
            _highlightRingImg.raycastTarget = false;
            ringGo.SetActive(false);

            // Keep outer root active so GameEvents subscriptions remain alive; toggle visual child instead
            transform.SetSiblingIndex(Mathf.Min(6, canvasTransform.childCount - 1));
            _cardRoot.SetActive(false);
        }

        private void Awake()
        {
            if (_cardRoot == null && transform.parent != null)
            {
                // Recover cleanly if Tutorial_Checklist_Card was baked into scene in Edit Mode
                for (int i = transform.childCount - 1; i >= 0; i--)
                {
                    DestroyImmediate(transform.GetChild(i).gameObject);
                }
                var oldRing = transform.parent.Find("Tutorial_HUD_Highlight_Ring");
                if (oldRing != null) DestroyImmediate(oldRing.gameObject);
                BuildVisuals(transform.parent);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnTutorialStateChanged += HandleTutorialStateChanged;
            GameEvents.OnTutorialStepChanged += HandleTutorialStepChanged;
            RefreshFromDirector();
        }

        private void OnDisable()
        {
            GameEvents.OnTutorialStateChanged -= HandleTutorialStateChanged;
            GameEvents.OnTutorialStepChanged -= HandleTutorialStepChanged;
            if (_highlightRingRt != null) _highlightRingRt.gameObject.SetActive(false);
        }

        private void HandleTutorialStateChanged(bool isActive)
        {
            if (_cardRoot != null) _cardRoot.SetActive(isActive);
            if (!isActive && _highlightRingRt != null)
            {
                _highlightRingRt.gameObject.SetActive(false);
            }
        }

        private void HandleTutorialStepChanged(int stepIdx, int totalSteps, string title, string body)
        {
            RefreshFromDirector();
        }

        public void RefreshFromDirector()
        {
            var td = TutorialDirector.Instance;
            if (td == null || !td.IsTutorialActive)
            {
                if (_cardRoot != null) _cardRoot.SetActive(false);
                if (_highlightRingRt != null) _highlightRingRt.gameObject.SetActive(false);
                return;
            }

            if (_cardRoot != null && !_cardRoot.activeSelf) _cardRoot.SetActive(true);

            int stepHuman = Mathf.Clamp(td.CurrentStepIndex + 1, 1, TutorialDirector.TotalSteps);
            if (_headerText != null) _headerText.text = $"LATIHAN LAPANGAN ({stepHuman}/{TutorialDirector.TotalSteps})";
            if (_progressFill != null) _progressFill.fillAmount = (float)stepHuman / TutorialDirector.TotalSteps;
            if (_titleText != null) _titleText.text = td.CurrentTitle;
            if (_bodyText != null) _bodyText.text = td.CurrentInstruction;
            if (_progressText != null) _progressText.text = td.CurrentProgressHint;

            bool isFinalStep = td.CurrentStepIndex == TutorialDirector.TotalSteps - 1;
            if (_completeButton != null) _completeButton.gameObject.SetActive(isFinalStep);

            ResolveHighlightTarget(td.HighlightTargetName);
        }

        private void ResolveHighlightTarget(string targetName)
        {
            _currentTargetTr = null;
            if (string.IsNullOrEmpty(targetName) || _canvasTransform == null)
            {
                if (_highlightRingRt != null) _highlightRingRt.gameObject.SetActive(false);
                return;
            }

            _currentTargetTr = FindDeepChild(_canvasTransform, targetName);
            if (_highlightRingRt != null)
            {
                _highlightRingRt.gameObject.SetActive(_currentTargetTr != null);
            }
        }

        private void Update()
        {
            var td = TutorialDirector.Instance;
            if (td == null || !td.IsTutorialActive)
            {
                if (_highlightRingRt != null && _highlightRingRt.gameObject.activeSelf)
                    _highlightRingRt.gameObject.SetActive(false);
                return;
            }

            if (_progressText != null && _progressText.text != td.CurrentProgressHint)
            {
                _progressText.text = td.CurrentProgressHint;
            }

            // Hide highlight ring temporarily while blocking modals (Pause / MainMenu / CardDraft / TutorialModal) are open
            bool blockedByOverlay = (MainMenuUI.Instance != null && MainMenuUI.Instance.IsMenuOpen)
                                    || (PauseMenuUI.Instance != null && PauseMenuUI.Instance.IsPaused)
                                    || (TutorialModalUI.Instance != null && TutorialModalUI.Instance.IsOpen)
                                    || Buffs.CardDraftUI.IsOpen;
            if (_highlightRingRt != null)
            {
                if (blockedByOverlay || _currentTargetTr == null || !_currentTargetTr.gameObject.activeInHierarchy)
                {
                    if (_highlightRingRt.gameObject.activeSelf) _highlightRingRt.gameObject.SetActive(false);
                }
                else
                {
                    if (!_highlightRingRt.gameObject.activeSelf) _highlightRingRt.gameObject.SetActive(true);
                    var targetRt = _currentTargetTr as RectTransform;
                    if (targetRt != null)
                    {
                        float pulse = 1f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
                        _highlightRingRt.position = targetRt.TransformPoint(targetRt.rect.center);
                        _highlightRingRt.sizeDelta = targetRt.rect.size + new Vector2(12f * pulse, 12f * pulse);
                        if (_highlightRingImg != null)
                        {
                            float a = 0.60f + 0.38f * Mathf.Sin(Time.unscaledTime * 6f);
                            _highlightRingImg.color = new Color(0.28f, 0.95f, 1.0f, a);
                        }
                    }
                }
            }
        }

        private static Transform FindDeepChild(Transform parent, string name)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == name) return c;
                Transform sub = FindDeepChild(c, name);
                if (sub != null) return sub;
            }
            return null;
        }

        private static GameObject CreateChild(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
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
            var go = CreateChild(name, parent, aMin, aMax, pivot, pos, size);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.raycastTarget = false;
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static Button CreateSmallButton(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size,
            string label, float fontSize, Color bgColor, Sprite bgSprite, TMP_FontAsset font, UnityEngine.Events.UnityAction onClick)
        {
            var go = CreateChild(name, parent, aMin, aMax, pivot, pos, size);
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
                Vector2.zero, new Vector2(-6f, -2f), label, fontSize, FontStyles.Bold, Color.white, font);
            lbl.alignment = TextAlignmentOptions.Center;
            return btn;
        }
    }
}
