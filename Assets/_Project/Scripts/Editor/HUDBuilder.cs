using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using TMPro;
using ApiDiBawahTanah.UI;
using ApiDiBawahTanah.Player;

namespace ApiDiBawahTanah.Editor
{
    public static class HUDBuilder
    {
        [MenuItem("Api di Bawah Tanah/Build HUD Canvas")]
        public static void BuildHUD()
        {
            // 1. Ensure Sprite imports for Kenney UI assets
            string[] requiredSprites = new string[]
            {
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_grey.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_blue.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/slide_horizontal_color.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/slide_horizontal_grey.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/button_rectangle_depth_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_border.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_border.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/button_rectangle_border.png"
            };

            foreach (var path in requiredSprites)
            {
                EnsureSprite(path);
            }

            // 2. Clean existing HUD
            var existingHUD = GameObject.Find("HUD_Canvas");
            if (existingHUD != null)
            {
                Undo.DestroyObjectImmediate(existingHUD);
            }

            var existingCastBar = GameObject.Find("Action_Cast_Bar_Canvas");
            if (existingCastBar != null)
            {
                Undo.DestroyObjectImmediate(existingCastBar);
            }

            // 3. Create Root Canvas
            var canvasObj = new GameObject("HUD_Canvas");
            Undo.RegisterCreatedObjectUndo(canvasObj, "Create HUD Canvas");

            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();
            var hudManager = canvasObj.AddComponent<HUDManager>();

            // Default font
            var tmpFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (tmpFont == null)
            {
                tmpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            }

            // ─── 4. Bottom-Left: Water Gauge Panel ───
            var waterPanelObj = CreateUIPanel("Water_Gauge_Panel", canvasObj.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(36f, 32f), new Vector2(360f, 130f));

            var waterBg = waterPanelObj.AddComponent<Image>();
            waterBg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_blue.png");
            waterBg.type = Image.Type.Sliced;
            waterBg.color = new Color(0.10f, 0.12f, 0.18f, 0.90f);

            // Water Title
            var waterTitle = CreateTMPText("Title_Text", waterPanelObj.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(16f, -14f), new Vector2(-32f, 28f),
                "TANGKI AIR PEMADAM", 17f, FontStyles.Bold, new Color(0.9f, 0.95f, 1.0f, 1.0f), tmpFont);
            waterTitle.alignment = TextAlignmentOptions.Left;

            // Bar Background
            var barBgObj = CreateUIPanel("Bar_Background", waterPanelObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -4f), new Vector2(310f, 28f));
            var barBgImg = barBgObj.AddComponent<Image>();
            barBgImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/slide_horizontal_grey.png");
            barBgImg.type = Image.Type.Sliced;
            barBgImg.color = new Color(0.18f, 0.20f, 0.25f, 1.0f);

            // Fill Bar
            var barFillObj = CreateUIPanel("Bar_Fill", barBgObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            var barFillImg = barFillObj.AddComponent<Image>();
            barFillImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/slide_horizontal_color.png");
            barFillImg.type = Image.Type.Filled;
            barFillImg.fillMethod = Image.FillMethod.Horizontal;
            barFillImg.fillAmount = 1.0f;
            barFillImg.color = new Color(0.0f, 0.90f, 1.0f, 1.0f);

            // Readout Text
            var readoutText = CreateTMPText("Readout_Text", barBgObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(280f, 26f),
                "100 / 100 L", 16f, FontStyles.Bold, Color.white, tmpFont);
            readoutText.alignment = TextAlignmentOptions.Center;

            // Refilling Badge
            var refillBadge = CreateUIPanel("Refill_Badge", waterPanelObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(300f, 22f));
            var refillText = CreateTMPText("Refill_Text", refillBadge.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(300f, 22f),
                "⚡ MENGISI AIR DARI KANAL...", 14f, FontStyles.Bold, new Color(0.2f, 1.0f, 0.9f, 1.0f), tmpFont);
            refillText.alignment = TextAlignmentOptions.Center;

            var waterGaugeUI = waterPanelObj.AddComponent<WaterGaugeUI>();
            SetSerializedField(waterGaugeUI, "fillBarImage", barFillImg);
            SetSerializedField(waterGaugeUI, "readoutText", readoutText);
            SetSerializedField(waterGaugeUI, "refillBadgeObject", refillBadge);
            SetSerializedField(waterGaugeUI, "refillText", refillText);

            // ─── 5. Bottom-Center: Tool Selector Panel ───
            var toolPanelObj = CreateUIPanel("Tool_Selector_Panel", canvasObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 32f), new Vector2(620f, 100f));

            var toolBg = toolPanelObj.AddComponent<Image>();
            toolBg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_grey.png");
            toolBg.type = Image.Type.Sliced;
            toolBg.color = new Color(0.12f, 0.14f, 0.18f, 0.88f);

            var toolSelectorUI = toolPanelObj.AddComponent<ToolSelectorUI>();

            // Create 3 Slots
            var slots = new ToolSelectorUI.ToolSlot[3];
            string[] toolTitles = { "Tusuk Panas", "Siram Air", "Gali Parit" };
            string[] toolHotkeys = { "[1]", "[2]", "[3]" };
            ToolController.ToolType[] types = { ToolController.ToolType.Probe, ToolController.ToolType.Water, ToolController.ToolType.Trench };

            float slotWidth = 180f;
            float slotHeight = 74f;
            float spacing = 14f;
            float startX = -((slotWidth * 3 + spacing * 2) * 0.5f) + slotWidth * 0.5f;

            for (int i = 0; i < 3; i++)
            {
                var slotObj = CreateUIPanel($"Slot_{i}_{types[i]}", toolPanelObj.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(startX + i * (slotWidth + spacing), 0f), new Vector2(slotWidth, slotHeight));

                var btnImg = slotObj.AddComponent<Image>();
                btnImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png");
                btnImg.type = Image.Type.Sliced;
                btnImg.color = new Color(0.20f, 0.22f, 0.28f, 1.0f);

                var btn = slotObj.AddComponent<Button>();
                int capturedIndex = i;
                btn.onClick.AddListener(() => toolSelectorUI.OnSlotClicked(capturedIndex));

                // Hotkey badge
                var hk = CreateTMPText("Hotkey_Text", slotObj.transform,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(8f, -6f), new Vector2(40f, 24f),
                    toolHotkeys[i], 16f, FontStyles.Bold, new Color(1f, 0.8f, 0.2f, 1f), tmpFont);
                hk.alignment = TextAlignmentOptions.TopLeft;

                // Tool name
                var nameTxt = CreateTMPText("Name_Text", slotObj.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(10f, 2f), new Vector2(120f, 28f),
                    toolTitles[i], 17f, FontStyles.Bold, Color.white, tmpFont);
                nameTxt.alignment = TextAlignmentOptions.Left;

                // Subtitle / Badge
                TextMeshProUGUI badgeTxt = null;
                if (i == 2)
                {
                    badgeTxt = CreateTMPText("Badge_Text", slotObj.transform,
                        new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                        new Vector2(-8f, 6f), new Vector2(60f, 20f),
                        "6/6", 14f, FontStyles.Bold, new Color(0.4f, 1f, 0.4f, 1f), tmpFont);
                    badgeTxt.alignment = TextAlignmentOptions.BottomRight;
                }

                slots[i] = new ToolSelectorUI.ToolSlot
                {
                    toolType = types[i],
                    rootObject = slotObj,
                    backgroundBorder = btnImg,
                    hotkeyText = hk,
                    nameText = nameTxt,
                    badgeText = badgeTxt,
                    normalColor = new Color(0.20f, 0.22f, 0.28f, 1.0f),
                    selectedColor = new Color(0.95f, 0.70f, 0.15f, 1.0f)
                };
            }

            SetSerializedField(toolSelectorUI, "slots", slots);
            toolSelectorUI.Initialize(1, 6);

            // ─── 6. Top-Center: Mission Header & Timer Panel ───
            var missionPanelObj = CreateUIPanel("Mission_Header_Panel", canvasObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(460f, 90f));

            var missionBg = missionPanelObj.AddComponent<Image>();
            missionBg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_blue.png");
            missionBg.type = Image.Type.Sliced;
            missionBg.color = new Color(0.12f, 0.14f, 0.20f, 0.90f);

            var objTitle = CreateTMPText("Objective_Title", missionPanelObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -10f), new Vector2(420f, 24f),
                "MISI: PADAMKAN API BAWAH TANAH", 14f, FontStyles.Bold, new Color(0.75f, 0.85f, 0.95f, 1f), tmpFont);
            objTitle.alignment = TextAlignmentOptions.Center;

            var timerText = CreateTMPText("Timer_Text", missionPanelObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 10f), new Vector2(260f, 48f),
                "03:00", 38f, FontStyles.Bold, Color.white, tmpFont);
            timerText.alignment = TextAlignmentOptions.Center;

            // ─── 7. Top-Right: Protected Zones Status Panel ───
            var protectedPanelObj = CreateUIPanel("Protected_Zones_Panel", canvasObj.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-36f, -24f), new Vector2(340f, 90f));

            var protectedBg = protectedPanelObj.AddComponent<Image>();
            protectedBg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_grey.png");
            protectedBg.type = Image.Type.Sliced;
            protectedBg.color = new Color(0.10f, 0.12f, 0.16f, 0.88f);

            var villageText = CreateTMPText("Village_Status_Text", protectedPanelObj.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(-28f, 28f),
                "Desa: <color=#4ef289>Aman</color>", 17f, FontStyles.Bold, Color.white, tmpFont);
            villageText.alignment = TextAlignmentOptions.Left;

            var sanctuaryText = CreateTMPText("Sanctuary_Status_Text", protectedPanelObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(-28f, 28f),
                "Cagar Alam: <color=#4ef289>4/4 Aman</color>", 17f, FontStyles.Bold, Color.white, tmpFont);
            sanctuaryText.alignment = TextAlignmentOptions.Left;

            var missionTimerUI = missionPanelObj.AddComponent<MissionTimerUI>();
            SetSerializedField(missionTimerUI, "timerText", timerText);
            SetSerializedField(missionTimerUI, "objectiveTitleText", objTitle);
            SetSerializedField(missionTimerUI, "villageStatusText", villageText);
            SetSerializedField(missionTimerUI, "sanctuaryStatusText", sanctuaryText);

            // ─── 8. Center Toast Panel ───
            var toastPanelObj = CreateUIPanel("Floating_Toast_Panel", canvasObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -80f), new Vector2(460f, 54f));

            var toastBg = toastPanelObj.AddComponent<Image>();
            toastBg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png");
            toastBg.type = Image.Type.Sliced;
            toastBg.color = new Color(0.85f, 0.20f, 0.15f, 0.95f);

            var toastCg = toastPanelObj.AddComponent<CanvasGroup>();
            toastCg.alpha = 0f;

            var toastText = CreateTMPText("Toast_Message_Text", toastPanelObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(440f, 44f),
                "⚠️ Pesan Peringatan", 18f, FontStyles.Bold, Color.white, tmpFont);
            toastText.alignment = TextAlignmentOptions.Center;

            var floatingToastUI = toastPanelObj.AddComponent<FloatingToastUI>();
            SetSerializedField(floatingToastUI, "toastRoot", toastPanelObj);
            SetSerializedField(floatingToastUI, "messageText", toastText);
            SetSerializedField(floatingToastUI, "canvasGroup", toastCg);
            toastPanelObj.SetActive(false);

            // ─── 9. World-Space Action Cast Bar ───
            var castBarCanvasObj = new GameObject("Action_Cast_Bar_Canvas");
            Undo.RegisterCreatedObjectUndo(castBarCanvasObj, "Create Cast Bar Canvas");

            var castCanvas = castBarCanvasObj.AddComponent<Canvas>();
            castCanvas.renderMode = RenderMode.WorldSpace;
            castCanvas.sortingOrder = 90;

            var castRect = castBarCanvasObj.GetComponent<RectTransform>();
            castRect.sizeDelta = new Vector2(2f, 1f);
            castRect.localScale = Vector3.one * 0.01f;

            var castRoot = CreateUIPanel("Cast_Bar_Root", castBarCanvasObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(180f, 38f));

            var castBgImg = castRoot.AddComponent<Image>();
            castBgImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/slide_horizontal_grey.png");
            castBgImg.type = Image.Type.Sliced;
            castBgImg.color = new Color(0.15f, 0.15f, 0.18f, 0.90f);

            var castFill = CreateUIPanel("Cast_Fill", castRoot.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f), new Vector2(-4f, -4f));
            var castFillImg = castFill.AddComponent<Image>();
            castFillImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/slide_horizontal_color.png");
            castFillImg.type = Image.Type.Filled;
            castFillImg.fillMethod = Image.FillMethod.Horizontal;
            castFillImg.fillAmount = 0.5f;
            castFillImg.color = new Color(1.0f, 0.75f, 0.15f, 1.0f);

            var castTitle = CreateTMPText("Cast_Title", castRoot.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(170f, 32f),
                "Menusuk Tanah...", 16f, FontStyles.Bold, Color.white, tmpFont);
            castTitle.alignment = TextAlignmentOptions.Center;

            // Probe Result Popup
            var probeResultRoot = CreateUIPanel("Probe_Result_Root", castBarCanvasObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 40f), new Vector2(180f, 36f));

            var probeResultText = CreateTMPText("Probe_Result_Text", probeResultRoot.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(180f, 36f),
                "❄️ DINGIN", 24f, FontStyles.Bold, new Color(0.3f, 0.9f, 0.5f, 1f), tmpFont);
            probeResultText.alignment = TextAlignmentOptions.Center;
            probeResultRoot.SetActive(false);

            var actionCastBarUI = castBarCanvasObj.AddComponent<ActionCastBarUI>();
            SetSerializedField(actionCastBarUI, "castBarRoot", castRoot);
            SetSerializedField(actionCastBarUI, "fillBarImage", castFillImg);
            SetSerializedField(actionCastBarUI, "actionNameText", castTitle);
            SetSerializedField(actionCastBarUI, "probeResultRoot", probeResultRoot);
            SetSerializedField(actionCastBarUI, "probeResultText", probeResultText);
            castRoot.SetActive(false);

            // Wire HUDManager references
            SetSerializedField(hudManager, "toolSelector", toolSelectorUI);
            SetSerializedField(hudManager, "waterGauge", waterGaugeUI);
            SetSerializedField(hudManager, "missionTimer", missionTimerUI);
            SetSerializedField(hudManager, "floatingToast", floatingToastUI);
            SetSerializedField(hudManager, "castBar", actionCastBarUI);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();

            Debug.Log("<color=green>[HUDBuilder] HUD Canvas and Action Cast Bar successfully built and saved!</color>");
        }

        private static GameObject CreateUIPanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return go;
        }

        private static TextMeshProUGUI CreateTMPText(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, string text, float fontSize, FontStyles style, Color color, TMP_FontAsset font)
        {
            var go = CreateUIPanel(name, parent, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static Sprite LoadSprite(string path)
        {
            EnsureSprite(path);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void EnsureSprite(string path)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.Sprite)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spritePixelsPerUnit = 100f;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
        }

        private static void SetSerializedField(Object target, string propertyName, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                if (value is Object unityObj) prop.objectReferenceValue = unityObj;
                else if (value is bool b) prop.boolValue = b;
                else if (value is float f) prop.floatValue = f;
                else if (value is int i) prop.intValue = i;
                else if (value is string s) prop.stringValue = s;
                so.ApplyModifiedProperties();
            }
        }
    }
}
