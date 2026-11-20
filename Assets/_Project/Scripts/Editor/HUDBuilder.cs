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
                "Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/button_rectangle_border.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/star.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/star_outline.png"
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

            // ─── 4. Bottom-Left: Custom Jerrycan Water Gauge Panel (User Custom Design) ───
            var waterPanelObj = CreateUIPanel("Water_Gauge_Panel", canvasObj.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(24f, 24f), new Vector2(330f, 138f));

            // A. Frame Layer: 3D Jerrycan Tank + Hose + Empty Capsule Frame
            var waterFrameObj = CreateUIPanel("Water_Frame", waterPanelObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var waterFrameImg = waterFrameObj.AddComponent<Image>();
            waterFrameImg.sprite = LoadSprite("Assets/_Project/Textures/UI/WaterBar_HD_Frame.png");
            waterFrameImg.raycastTarget = false;

            // B. Fill Layer: Glossy Liquid Bar Fill (drains horizontally from right to left)
            var barFillObj = CreateUIPanel("Bar_Fill", waterPanelObj.transform,
                new Vector2(0.3032f, 0.2415f), new Vector2(0.8599f, 0.4280f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero);
            var barFillImg = barFillObj.AddComponent<Image>();
            barFillImg.sprite = LoadSprite("Assets/_Project/Textures/UI/WaterBar_HD_Fill.png");
            barFillImg.type = Image.Type.Filled;
            barFillImg.fillMethod = Image.FillMethod.Horizontal;
            barFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            barFillImg.fillAmount = 1.0f;
            barFillImg.color = Color.white;
            barFillImg.raycastTarget = false;

            // C. Droplet Icon Layer: Left side inside the liquid capsule
            var dropletObj = CreateUIPanel("Water_Droplet", waterPanelObj.transform,
                new Vector2(0.320f, 0.260f), new Vector2(0.368f, 0.410f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            var dropImg = dropletObj.AddComponent<Image>();
            dropImg.sprite = LoadSprite("Assets/_Project/Textures/UI/WaterBar_HD_Droplet.png");
            dropImg.raycastTarget = false;

            // D. Readout Text: Volume display above the capsule bar
            var readoutText = CreateTMPText("Readout_Text", waterPanelObj.transform,
                new Vector2(0.30f, 0.45f), new Vector2(0.86f, 0.68f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero,
                "20 / 20 L", 13f, FontStyles.Bold, new Color(0.92f, 0.96f, 1.0f, 1.0f), tmpFont);
            readoutText.alignment = TextAlignmentOptions.Center;

            // E. Refill Badge: Pulses when near canal
            var refillBadge = CreateUIPanel("Refill_Badge", waterPanelObj.transform,
                new Vector2(0.25f, 0f), new Vector2(0.90f, 0.20f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            var refillText = CreateTMPText("Refill_Text", refillBadge.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero,
                "[ ! ] MENGISI AIR DARI KANAL...", 12f, FontStyles.Bold, new Color(0.2f, 1.0f, 0.7f, 1.0f), tmpFont);
            refillText.alignment = TextAlignmentOptions.Center;
            refillBadge.SetActive(false);

            var waterGaugeUI = waterPanelObj.AddComponent<WaterGaugeUI>();
            SetSerializedField(waterGaugeUI, "fillBarImage", barFillImg);
            SetSerializedField(waterGaugeUI, "readoutText", readoutText);
            SetSerializedField(waterGaugeUI, "refillBadgeObject", refillBadge);
            SetSerializedField(waterGaugeUI, "refillText", refillText);

            // ─── 5. Bottom-Center: Tool Selector ───
            // ─── 5. Bottom-Center: Tool Selector & Dog Companion Hotbar (GDD 3) ───
            var toolPanelObj = CreateUIPanel("Tool_Selector_Panel", canvasObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 28f), new Vector2(520f, 96f));

            var toolBg = toolPanelObj.AddComponent<Image>();
            toolBg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_grey.png");
            toolBg.type = Image.Type.Sliced;
            toolBg.color = new Color(0.12f, 0.14f, 0.18f, 0.92f);

            var toolSelectorUI = toolPanelObj.AddComponent<ToolSelectorUI>();

            string[] toolNames = { "[1] Siram Air", "[2] Gali Parit" };
            float slotW = 150f;
            float slotSpacing = 162f;
            float startX = -slotSpacing;

            Button[] slotButtons = new Button[2];
            GameObject[] frameOverlays = new GameObject[2];
            TextMeshProUGUI trenchBadgeText = null;

            for (int i = 0; i < 2; i++)
            {
                var slotObj = CreateUIPanel($"Tool_Slot_{i}", toolPanelObj.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(startX + (i * slotSpacing), 0f), new Vector2(slotW, 68f));

                var slotImg = slotObj.AddComponent<Image>();
                slotImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png");
                slotImg.type = Image.Type.Sliced;
                slotImg.color = new Color(0.24f, 0.26f, 0.32f, 1.0f);

                var slotBtn = slotObj.AddComponent<Button>();
                slotButtons[i] = slotBtn;

                var lbl = CreateTMPText("Slot_Label", slotObj.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -2f), new Vector2(slotW - 12f, 40f),
                    toolNames[i], 15f, FontStyles.Bold, Color.white, tmpFont);
                lbl.alignment = TextAlignmentOptions.Center;

                var frameObj = CreateUIPanel("Highlight_Frame", slotObj.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(slotW + 8f, 76f));
                var frameImg = frameObj.AddComponent<Image>();
                frameImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_border.png");
                frameImg.type = Image.Type.Sliced;
                frameImg.fillCenter = false;
                frameImg.raycastTarget = false;
                frameImg.color = new Color(1.0f, 0.85f, 0.2f, 1.0f);
                frameObj.SetActive(i == 0); // Slot 0 (Siram) is starting active tool
                frameOverlays[i] = frameObj;

                if (i == 1) // Slot 1: Gali Parit
                {
                    var badgeObj = CreateUIPanel("Trench_Badge", slotObj.transform,
                        new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                        new Vector2(-6f, -6f), new Vector2(48f, 24f));
                    var badgeImg = badgeObj.AddComponent<Image>();
                    badgeImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png");
                    badgeImg.type = Image.Type.Sliced;
                    badgeImg.color = new Color(0.9f, 0.6f, 0.1f, 1.0f);

                    trenchBadgeText = CreateTMPText("Count_Text", badgeObj.transform,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        Vector2.zero, new Vector2(44f, 20f),
                        "3/5", 13f, FontStyles.Bold, Color.white, tmpFont);
                    trenchBadgeText.alignment = TextAlignmentOptions.Center;
                }
            }

            // Companion Slot: [F] Panggil Anjing
            var dogSlotObj = CreateUIPanel("Dog_Companion_Slot", toolPanelObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(startX + (2 * slotSpacing), 0f), new Vector2(slotW, 68f));

            var dogSlotImg = dogSlotObj.AddComponent<Image>();
            dogSlotImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png");
            dogSlotImg.type = Image.Type.Sliced;
            dogSlotImg.color = new Color(0.20f, 0.28f, 0.35f, 1.0f);

            var dogBtn = dogSlotObj.AddComponent<Button>();

            var dogLbl = CreateTMPText("Dog_Label", dogSlotObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -2f), new Vector2(slotW - 12f, 40f),
                "[F] Anjing", 15f, FontStyles.Bold, new Color(0.95f, 0.98f, 1.0f), tmpFont);
            dogLbl.alignment = TextAlignmentOptions.Center;

            // Ready Glow Frame
            var dogGlowObj = CreateUIPanel("Ready_Glow", dogSlotObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(slotW + 8f, 76f));
            var dogGlowImg = dogGlowObj.AddComponent<Image>();
            dogGlowImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/button_rectangle_border.png");
            dogGlowImg.type = Image.Type.Sliced;
            dogGlowImg.fillCenter = false;
            dogGlowImg.raycastTarget = false;
            dogGlowImg.color = new Color(0.3f, 0.85f, 1.0f, 0.9f);

            // Cooldown Overlay (Radial Fill)
            var cdOverlayObj = CreateUIPanel("Cooldown_Overlay", dogSlotObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(slotW, 68f));
            var cdOverlayImg = cdOverlayObj.AddComponent<Image>();
            cdOverlayImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png");
            cdOverlayImg.type = Image.Type.Filled;
            cdOverlayImg.fillMethod = Image.FillMethod.Radial360;
            cdOverlayImg.fillOrigin = (int)Image.Origin360.Top;
            cdOverlayImg.color = new Color(0.1f, 0.1f, 0.12f, 0.85f);
            cdOverlayObj.SetActive(false);

            // Cooldown Timer Text
            var cdText = CreateTMPText("CD_Text", dogSlotObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(slotW, 40f),
                "20s", 16f, FontStyles.Bold, new Color(1.0f, 0.85f, 0.3f), tmpFont);
            cdText.alignment = TextAlignmentOptions.Center;
            cdText.gameObject.SetActive(false);

            var dogCooldownUI = dogSlotObj.AddComponent<DogCooldownUI>();
            SetSerializedField(dogCooldownUI, "callButton", dogBtn);
            SetSerializedField(dogCooldownUI, "cooldownOverlay", cdOverlayImg);
            SetSerializedField(dogCooldownUI, "readyGlow", dogGlowImg);
            SetSerializedField(dogCooldownUI, "cooldownText", cdText);
            SetSerializedField(dogCooldownUI, "hotkeyText", dogLbl);

            SetSerializedField(toolSelectorUI, "toolButtons", slotButtons);
            SetSerializedField(toolSelectorUI, "activeFrames", frameOverlays);
            SetSerializedField(toolSelectorUI, "trenchCountText", trenchBadgeText);
            SetSerializedField(toolSelectorUI, "slotToolTypes", new ToolController.ToolType[] { ToolController.ToolType.Water, ToolController.ToolType.Trench });

            // ─── 6. Top-Center: Mission Timer Banner ───
            var timerBannerObj = CreateUIPanel("Mission_Timer_Banner", canvasObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(340f, 74f));

            var timerBg = timerBannerObj.AddComponent<Image>();
            timerBg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_grey.png");
            timerBg.type = Image.Type.Sliced;
            timerBg.color = new Color(0.10f, 0.12f, 0.16f, 0.90f);

            var timerHeader = CreateTMPText("Header_Label", timerBannerObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -8f), new Vector2(300f, 20f),
                "SISA WAKTU MISI", 12f, FontStyles.Bold, new Color(0.7f, 0.75f, 0.85f, 1.0f), tmpFont);
            timerHeader.alignment = TextAlignmentOptions.Center;

            var timerReadout = CreateTMPText("Timer_Text", timerBannerObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 10f), new Vector2(300f, 38f),
                "03:00", 32f, FontStyles.Bold, Color.white, tmpFont);
            timerReadout.alignment = TextAlignmentOptions.Center;

            // ─── 7. Top-Right: Protected Zones Panel & Pause Button ───
            var zonePanelObj = CreateUIPanel("Protected_Zones_Panel", canvasObj.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-36f, -24f), new Vector2(300f, 84f));

            var zoneBg = zonePanelObj.AddComponent<Image>();
            zoneBg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_blue.png");
            zoneBg.type = Image.Type.Sliced;
            zoneBg.color = new Color(0.12f, 0.14f, 0.20f, 0.90f);

            var villageStatus = CreateTMPText("Village_Status_Text", zonePanelObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(270f, 26f),
                "Desa Warga: <color=#4deeea><b>Aman</b></color>", 15f, FontStyles.Normal, Color.white, tmpFont);
            villageStatus.alignment = TextAlignmentOptions.Left;

            var sanctuaryStatus = CreateTMPText("Sanctuary_Status_Text", zonePanelObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(270f, 26f),
                "Cagar Alam: <color=#55ff77><b>4/4 Aman</b></color>", 15f, FontStyles.Normal, Color.white, tmpFont);
            sanctuaryStatus.alignment = TextAlignmentOptions.Left;

            var missionTimerUI = timerBannerObj.AddComponent<MissionTimerUI>();
            SetSerializedField(missionTimerUI, "timerText", timerReadout);
            SetSerializedField(missionTimerUI, "villageStatusText", villageStatus);
            SetSerializedField(missionTimerUI, "sanctuaryStatusText", sanctuaryStatus);

            // Pause Button [ || ] on HUD next to zone panel
            var pauseBtn = CreateUIButton("HUD_Pause_Button", canvasObj.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-346f, -24f), new Vector2(56f, 56f),
                "||", 22f, "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png", tmpFont);

            // ─── 8. Center-Top: Floating Toast Warning Banner ───
            var toastPanelObj = CreateUIPanel("Floating_Toast_Banner", canvasObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -115f), new Vector2(460f, 48f));

            var toastBg = toastPanelObj.AddComponent<Image>();
            toastBg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png");
            toastBg.type = Image.Type.Sliced;
            toastBg.color = new Color(0.95f, 0.25f, 0.20f, 0.95f);

            var toastText = CreateTMPText("Toast_Text", toastPanelObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(430f, 38f),
                "Pesan Peringatan", 16f, FontStyles.Bold, Color.white, tmpFont);
            toastText.alignment = TextAlignmentOptions.Center;

            var toastCanvasGroup = toastPanelObj.AddComponent<CanvasGroup>();
            toastCanvasGroup.alpha = 0f;
            toastCanvasGroup.blocksRaycasts = false;
            var floatingToastUI = toastPanelObj.AddComponent<FloatingToastUI>();
            SetSerializedField(floatingToastUI, "toastRoot", toastPanelObj);
            SetSerializedField(floatingToastUI, "canvasGroup", toastCanvasGroup);
            SetSerializedField(floatingToastUI, "messageText", toastText);

            // ─── 9. World-Space Billboard: Action Cast Bar ───
            var castBarObj = new GameObject("Action_Cast_Bar_Canvas");
            Undo.RegisterCreatedObjectUndo(castBarObj, "Create Action Cast Bar Canvas");

            var castCanvas = castBarObj.AddComponent<Canvas>();
            castCanvas.renderMode = RenderMode.WorldSpace;
            castCanvas.sortingOrder = 50;

            var castRt = castBarObj.GetComponent<RectTransform>();
            castRt.sizeDelta = new Vector2(200f, 40f);
            castRt.localScale = Vector3.one * 0.012f;

            var castBarBgObj = CreateUIPanel("Bar_Background", castBarObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(180f, 22f));
            var castBarBgImg = castBarBgObj.AddComponent<Image>();
            castBarBgImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/slide_horizontal_grey.png");
            castBarBgImg.type = Image.Type.Sliced;
            castBarBgImg.color = new Color(0.12f, 0.14f, 0.18f, 0.95f);

            var castFillObj = CreateUIPanel("Bar_Fill", castBarBgObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            var castFillImg = castFillObj.AddComponent<Image>();
            castFillImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png");
            castFillImg.type = Image.Type.Filled;
            castFillImg.fillMethod = Image.FillMethod.Horizontal;
            castFillImg.fillAmount = 0.5f;
            castFillImg.color = new Color(1.0f, 0.75f, 0.15f, 1.0f);

            var actionLabel = CreateTMPText("Action_Label", castBarObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 8f), new Vector2(220f, 24f),
                "Menggali Parit...", 14f, FontStyles.Bold, Color.white, tmpFont);
            actionLabel.alignment = TextAlignmentOptions.Center;
            actionLabel.gameObject.SetActive(false);

            var popupLabel = CreateTMPText("Popup_Feedback_Text", castBarObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 32f), new Vector2(260f, 32f),
                "HANGAT (Bawah Tanah)", 18f, FontStyles.Bold, Color.yellow, tmpFont);
            popupLabel.alignment = TextAlignmentOptions.Center;
            popupLabel.gameObject.SetActive(false);

            var actionCastBarUI = castBarObj.AddComponent<ActionCastBarUI>();
            SetSerializedField(actionCastBarUI, "actionNameText", actionLabel);
            SetSerializedField(actionCastBarUI, "fillBarImage", castFillImg);
            SetSerializedField(actionCastBarUI, "castBarRoot", castBarBgObj);
            SetSerializedField(actionCastBarUI, "probeResultRoot", popupLabel.gameObject);
            SetSerializedField(actionCastBarUI, "probeResultText", popupLabel);

            var playerGo = GameObject.Find("Firefighter_Player");
            if (playerGo != null)
            {
                SetSerializedField(actionCastBarUI, "playerTransform", playerGo.transform);
            }

            // ─── 10. FASE 5: Result Screen (Victory / Defeat Popup) ───
            var resultScreenUI = BuildResultScreen(canvasObj.transform, tmpFont);

            // ─── 11. FASE 5: Pause Menu Modal ───
            var pauseMenuUI = BuildPauseMenu(canvasObj.transform, tmpFont, pauseBtn);

            // ─── 12. FASE 5: Tutorial Modal ───
            var tutorialModalUI = BuildTutorialModal(canvasObj.transform, tmpFont);

            // ─── 13. FASE 5: Credits Modal ───
            var creditsModalUI = BuildCreditsModal(canvasObj.transform, tmpFont);

            // ─── 14. FASE 5: Main Menu Screen ───
            var mainMenuUI = BuildMainMenu(canvasObj.transform, tmpFont);

            // Wire all references to HUDManager
            SetSerializedField(hudManager, "toolSelector", toolSelectorUI);
            SetSerializedField(hudManager, "waterGauge", waterGaugeUI);
            SetSerializedField(hudManager, "missionTimer", missionTimerUI);
            SetSerializedField(hudManager, "floatingToast", floatingToastUI);
            SetSerializedField(hudManager, "castBar", actionCastBarUI);
            SetSerializedField(hudManager, "resultScreen", resultScreenUI);
            SetSerializedField(hudManager, "pauseMenu", pauseMenuUI);
            SetSerializedField(hudManager, "mainMenu", mainMenuUI);
            SetSerializedField(hudManager, "tutorialModal", tutorialModalUI);
            SetSerializedField(hudManager, "creditsModal", creditsModalUI);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();

            Debug.Log("<color=green>[HUDBuilder] Full HUD Canvas with Result Screen, Pause Menu, Main Menu, and Modals successfully built and saved!</color>");
        }

        private static ResultScreenUI BuildResultScreen(Transform parent, TMP_FontAsset font)
        {
            // Dark Backdrop
            var rootObj = CreateUIPanel("Result_Screen_Overlay", parent,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var overlayImg = rootObj.AddComponent<Image>();
            overlayImg.color = new Color(0.04f, 0.05f, 0.08f, 0.88f);

            // Dialog Frame
            var dialogObj = CreateUIPanel("Dialog_Panel", rootObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 15f), new Vector2(660f, 540f));
            var dialogImg = dialogObj.AddComponent<Image>();
            dialogImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_grey.png");
            dialogImg.type = Image.Type.Sliced;
            dialogImg.color = new Color(0.12f, 0.14f, 0.19f, 0.98f);

            // Title
            var titleTxt = CreateTMPText("Result_Title", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(600f, 50f),
                "MISI BERHASIL!", 36f, FontStyles.Bold, new Color(0.31f, 0.78f, 0.44f), font);
            titleTxt.alignment = TextAlignmentOptions.Center;

            // Reason Subtitle
            var reasonTxt = CreateTMPText("Result_Reason", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -76f), new Vector2(600f, 32f),
                "Semua bara api bawah tanah berhasil dipadamkan!", 16f, FontStyles.Normal, new Color(0.8f, 0.85f, 0.9f), font);
            reasonTxt.alignment = TextAlignmentOptions.Center;

            // 3 Stars Row
            var starsRow = CreateUIPanel("Stars_Row", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -120f), new Vector2(260f, 64f));

            var starGold = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/star.png");
            var starEmpty = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/star_outline.png");

            Image[] starImgs = new Image[3];
            float[] starX = { -80f, 0f, 80f };
            for (int s = 0; s < 3; s++)
            {
                var sObj = CreateUIPanel($"Star_{s}", starsRow.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(starX[s], 0f), new Vector2(58f, 58f));
                var sImg = sObj.AddComponent<Image>();
                sImg.sprite = starGold;
                sImg.preserveAspect = true;
                starImgs[s] = sImg;
            }

            // Stats Inner Box
            var statsBox = CreateUIPanel("Stats_Box", dialogObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -22f), new Vector2(580f, 175f));
            var statsBg = statsBox.AddComponent<Image>();
            statsBg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_blue.png");
            statsBg.type = Image.Type.Sliced;
            statsBg.color = new Color(0.08f, 0.10f, 0.15f, 0.95f);

            var landTxt = CreateTMPText("Land_Saved_Text", statsBox.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(540f, 32f),
                "Lahan Gambut: <b>94%</b> (502/528 petak)", 18f, FontStyles.Normal, Color.white, font);
            landTxt.alignment = TextAlignmentOptions.Left;

            var wildTxt = CreateTMPText("Wildlife_Saved_Text", statsBox.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -50f), new Vector2(540f, 32f),
                "Satwa Terlindungi: <b>100%</b> (4/4 ekor)", 18f, FontStyles.Normal, Color.white, font);
            wildTxt.alignment = TextAlignmentOptions.Left;

            var timeTxt = CreateTMPText("Time_Remaining_Text", statsBox.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -86f), new Vector2(540f, 32f),
                "Sisa Waktu: <b>01:42</b> (56%)", 18f, FontStyles.Normal, Color.white, font);
            timeTxt.alignment = TextAlignmentOptions.Left;

            var recordTxt = CreateTMPText("Best_Record_Text", statsBox.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -126f), new Vector2(540f, 32f),
                "Rekor Terbaik: <b>[ ★ ★ ★ ]</b>", 17f, FontStyles.Normal, new Color(1.0f, 0.85f, 0.3f), font);
            recordTxt.alignment = TextAlignmentOptions.Left;

            // Buttons Container
            var btnContainer = CreateUIPanel("Buttons_Container", dialogObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 40f), new Vector2(580f, 60f));

            var retryBtn = CreateUIButton("Retry_Button", btnContainer.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-195f, 0f), new Vector2(175f, 52f),
                "Ulangi Misi", 16f, "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png", font);

            var nextBtn = CreateUIButton("Next_Button", btnContainer.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f), new Vector2(175f, 52f),
                "Lanjut Misi", 16f, "Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png", font);

            var menuBtn = CreateUIButton("Menu_Button", btnContainer.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(195f, 0f), new Vector2(175f, 52f),
                "Menu Utama", 16f, "Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/button_rectangle_depth_flat.png", font);

            var resultUI = parent.gameObject.AddComponent<ResultScreenUI>();
            SetSerializedField(resultUI, "resultPanel", rootObj);
            SetSerializedField(resultUI, "titleText", titleTxt);
            SetSerializedField(resultUI, "reasonText", reasonTxt);
            SetSerializedField(resultUI, "starImages", starImgs);
            SetSerializedField(resultUI, "starGoldSprite", starGold);
            SetSerializedField(resultUI, "starEmptySprite", starEmpty);
            SetSerializedField(resultUI, "landSavedText", landTxt);
            SetSerializedField(resultUI, "wildlifeSavedText", wildTxt);
            SetSerializedField(resultUI, "timeRemainingText", timeTxt);
            SetSerializedField(resultUI, "bestRecordText", recordTxt);
            SetSerializedField(resultUI, "retryButton", retryBtn);
            SetSerializedField(resultUI, "nextLevelButton", nextBtn);
            SetSerializedField(resultUI, "mainMenuButton", menuBtn);

            rootObj.SetActive(false);
            return resultUI;
        }

        private static PauseMenuUI BuildPauseMenu(Transform parent, TMP_FontAsset font, Button hudPauseBtn)
        {
            var rootObj = CreateUIPanel("Pause_Menu_Overlay", parent,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var overlayImg = rootObj.AddComponent<Image>();
            overlayImg.color = new Color(0.04f, 0.05f, 0.08f, 0.80f);

            var dialogObj = CreateUIPanel("Pause_Dialog", rootObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(500f, 480f));
            var dialogImg = dialogObj.AddComponent<Image>();
            dialogImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_grey.png");
            dialogImg.type = Image.Type.Sliced;
            dialogImg.color = new Color(0.12f, 0.14f, 0.19f, 0.98f);

            var titleTxt = CreateTMPText("Pause_Title", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(450f, 45f),
                "PERMAINAN DIJEDA", 30f, FontStyles.Bold, Color.white, font);
            titleTxt.alignment = TextAlignmentOptions.Center;

            // Volume Slider Box
            var volBox = CreateUIPanel("Volume_Box", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -90f), new Vector2(420f, 60f));

            var volLbl = CreateTMPText("Vol_Label", volBox.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(10f, 0f), new Vector2(140f, 30f),
                "Volume Suara:", 16f, FontStyles.Bold, Color.white, font);
            volLbl.alignment = TextAlignmentOptions.Left;

            var sliderObj = CreateUIPanel("Volume_Slider", volBox.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-10f, 0f), new Vector2(250f, 26f));
            var slider = sliderObj.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;

            var sliderBg = sliderObj.AddComponent<Image>();
            sliderBg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/slide_horizontal_grey.png");
            sliderBg.type = Image.Type.Sliced;
            sliderBg.color = new Color(0.2f, 0.22f, 0.28f, 1f);

            var fillArea = CreateUIPanel("Fill Area", sliderObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-10f, -6f));
            var fill = CreateUIPanel("Fill", fillArea.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var fillImg = fill.AddComponent<Image>();
            fillImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/slide_horizontal_color.png");
            fillImg.type = Image.Type.Sliced;
            slider.fillRect = fill.GetComponent<RectTransform>();

            // Buttons Stack
            float btnStartY = -180f;
            float btnStep = 64f;

            var resumeBtn = CreateUIButton("Resume_Button", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, btnStartY), new Vector2(360f, 52f),
                "Lanjutkan Permainan", 17f, "Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/button_rectangle_depth_flat.png", font);

            var retryBtn = CreateUIButton("Retry_Button", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, btnStartY - btnStep), new Vector2(360f, 52f),
                "Ulangi Misi", 17f, "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png", font);

            var tutorialBtn = CreateUIButton("Tutorial_Button", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, btnStartY - (btnStep * 2)), new Vector2(360f, 52f),
                "Panduan Taktis", 17f, "Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png", font);

            var menuBtn = CreateUIButton("Menu_Button", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, btnStartY - (btnStep * 3)), new Vector2(360f, 52f),
                "Menu Utama", 17f, "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png", font);

            var pauseUI = parent.gameObject.AddComponent<PauseMenuUI>();
            SetSerializedField(pauseUI, "pausePanel", rootObj);
            SetSerializedField(pauseUI, "masterVolumeSlider", slider);
            SetSerializedField(pauseUI, "resumeButton", resumeBtn);
            SetSerializedField(pauseUI, "retryButton", retryBtn);
            SetSerializedField(pauseUI, "tutorialButton", tutorialBtn);
            SetSerializedField(pauseUI, "mainMenuButton", menuBtn);

            if (hudPauseBtn != null)
            {
                hudPauseBtn.onClick.AddListener(pauseUI.PauseGame);
            }

            rootObj.SetActive(false);
            return pauseUI;
        }

        private static TutorialModalUI BuildTutorialModal(Transform parent, TMP_FontAsset font)
        {
            var rootObj = CreateUIPanel("Tutorial_Modal_Overlay", parent,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var overlayImg = rootObj.AddComponent<Image>();
            overlayImg.color = new Color(0.04f, 0.05f, 0.08f, 0.85f);

            var dialogObj = CreateUIPanel("Tutorial_Dialog", rootObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(740f, 580f));
            var dialogImg = dialogObj.AddComponent<Image>();
            dialogImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_blue.png");
            dialogImg.type = Image.Type.Sliced;
            dialogImg.color = new Color(0.10f, 0.13f, 0.20f, 0.98f);

            var titleTxt = CreateTMPText("Tutorial_Title", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -22f), new Vector2(680f, 40f),
                "PANDUAN TAKTIS: PEMADAM GAMBUT", 26f, FontStyles.Bold, new Color(0.4f, 0.9f, 1.0f), font);
            titleTxt.alignment = TextAlignmentOptions.Center;

            string guideContent =
                "<b>TUJUAN MISI:</b>\n" +
                "Padamkan titik bara api di bawah tanah sebelum merambat membakar Desa atau Cagar Alam!\n\n" +
                "<b>3 PERKAKAS UTAMA:</b>\n" +
                "<b>[1] Tusuk Panas:</b> Deteksi suhu bawah tanah (Dingin, Hangat, Panas).\n" +
                "<b>[2] Siram Air:</b> Padamkan bara dan dinginkan tanah gambut. Isi tangki saat dekat kanal air!\n" +
                "<b>[3] Gali Parit:</b> Buat parit sekat bakar penahan rambatan api ke pemukiman warga.\n\n" +
                "<b>PETUNJUK ORGANIK DI LAPANGAN:</b>\n" +
                "- <b>Asap Tipis:</b> Mengepul di atas cell dengan bara api tersembunyi.\n" +
                "- <b>Tanah Kering:</b> Retakan tanah muncul saat gambut mengering dan rentan terbakar.\n" +
                "- <b>Satwa Liar:</b> Rusa dan rubah di Cagar Alam akan gelisah dan kabur menjauhi titik bara.";

            var contentTxt = CreateTMPText("Tutorial_Content", dialogObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 10f), new Vector2(660f, 380f),
                guideContent, 17f, FontStyles.Normal, Color.white, font);
            contentTxt.alignment = TextAlignmentOptions.TopLeft;

            var closeBtn = CreateUIButton("Close_Button", dialogObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 36f), new Vector2(220f, 50f),
                "Mengerti / Tutup", 17f, "Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png", font);

            var tutorialUI = parent.gameObject.AddComponent<TutorialModalUI>();
            SetSerializedField(tutorialUI, "tutorialPanel", rootObj);
            SetSerializedField(tutorialUI, "closeButton", closeBtn);

            rootObj.SetActive(false);
            return tutorialUI;
        }

        private static CreditsModalUI BuildCreditsModal(Transform parent, TMP_FontAsset font)
        {
            var rootObj = CreateUIPanel("Credits_Modal_Overlay", parent,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var overlayImg = rootObj.AddComponent<Image>();
            overlayImg.color = new Color(0.04f, 0.05f, 0.08f, 0.85f);

            var dialogObj = CreateUIPanel("Credits_Dialog", rootObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(700f, 520f));
            var dialogImg = dialogObj.AddComponent<Image>();
            dialogImg.sprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_grey.png");
            dialogImg.type = Image.Type.Sliced;
            dialogImg.color = new Color(0.12f, 0.14f, 0.19f, 0.98f);

            var titleTxt = CreateTMPText("Credits_Title", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -22f), new Vector2(640f, 40f),
                "KREDIT & LISENSI ASET", 26f, FontStyles.Bold, new Color(1f, 0.85f, 0.3f), font);
            titleTxt.alignment = TextAlignmentOptions.Center;

            string creditContent =
                "<b>API DI BAWAH TANAH</b>\n" +
                "Game Jam 20 Hari — Tema: Melestarikan (Solo Game)\n" +
                "<b>100% Buatan Manusia & CC0 (ZERO GENERATIVE AI)</b>\n\n" +
                "• <b>Rumah Adat Kalimantan:</b> Model 3D orisinal buatan tim (Blender 3D)\n" +
                "• <b>Vegetasi & Lingkungan:</b> Nature Kit oleh Kenney (CC0 1.0 Universal)\n" +
                "• <b>Satwa Liar:</b> Animated Animal Pack oleh Quaternius (CC0)\n" +
                "• <b>Karakter Pemain:</b> Mini Characters oleh Kenney (CC0)\n" +
                "• <b>Tekstur Gambut PBR:</b> Poly Haven (CC0 1.0 Universal)\n" +
                "• <b>Audio & SFX:</b> Synthesizer Waveform & Interface Sounds Kenney (CC0)\n" +
                "• <b>UI & Ikon:</b> UI Pack oleh Kenney (CC0 1.0 Universal)";

            var contentTxt = CreateTMPText("Credits_Content", dialogObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 15f), new Vector2(620f, 320f),
                creditContent, 16f, FontStyles.Normal, Color.white, font);
            contentTxt.alignment = TextAlignmentOptions.TopLeft;

            var closeBtn = CreateUIButton("Close_Button", dialogObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 32f), new Vector2(180f, 48f),
                "Tutup", 16f, "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png", font);

            var creditsUI = parent.gameObject.AddComponent<CreditsModalUI>();
            SetSerializedField(creditsUI, "creditsPanel", rootObj);
            SetSerializedField(creditsUI, "closeButton", closeBtn);

            rootObj.SetActive(false);
            return creditsUI;
        }

        private static MainMenuUI BuildMainMenu(Transform parent, TMP_FontAsset font)
        {
            var rootObj = CreateUIPanel("Main_Menu_Overlay", parent,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var overlayImg = rootObj.AddComponent<Image>();
            overlayImg.color = new Color(0.05f, 0.06f, 0.09f, 0.94f);

            // Title Banner
            var titleTxt = CreateTMPText("Main_Title", rootObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -140f), new Vector2(900f, 75f),
                "API DI BAWAH TANAH", 54f, FontStyles.Bold, new Color(1.0f, 0.65f, 0.15f), font);
            titleTxt.alignment = TextAlignmentOptions.Center;

            var subTxt = CreateTMPText("Main_Subtitle", rootObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -210f), new Vector2(800f, 34f),
                "Simulasi Taktis Pemadaman Kebakaran Lahan Gambut", 21f, FontStyles.Normal, new Color(0.85f, 0.9f, 0.95f), font);
            subTxt.alignment = TextAlignmentOptions.Center;

            var tagTxt = CreateTMPText("Main_Tagline", rootObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -245f), new Vector2(800f, 26f),
                "Game Jam 20 Hari — Tema: Melestarikan (100% Bebas AI Generatif)", 14f, FontStyles.Italic, new Color(0.55f, 0.60f, 0.70f), font);
            tagTxt.alignment = TextAlignmentOptions.Center;

            var recordTxt = CreateTMPText("Record_Display", rootObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -290f), new Vector2(500f, 32f),
                "Rekor Level 1: <b>[ ★ ★ ★ ]</b>", 17f, FontStyles.Normal, new Color(1f, 0.85f, 0.3f), font);
            recordTxt.alignment = TextAlignmentOptions.Center;

            // Buttons Stack
            float btnStartY = -370f;
            float btnStep = 68f;

            var playBtn = CreateUIButton("Play_Button", rootObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, btnStartY), new Vector2(340f, 56f),
                "MULAI MISI", 20f, "Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png", font);

            var tutorialBtn = CreateUIButton("Tutorial_Button", rootObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, btnStartY - btnStep), new Vector2(340f, 56f),
                "Panduan Taktis", 18f, "Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/button_rectangle_depth_flat.png", font);

            var creditsBtn = CreateUIButton("Credits_Button", rootObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, btnStartY - (btnStep * 2)), new Vector2(340f, 56f),
                "Kredit & Lisensi", 18f, "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png", font);

            var quitBtn = CreateUIButton("Quit_Button", rootObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, btnStartY - (btnStep * 3)), new Vector2(340f, 56f),
                "Keluar", 18f, "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png", font);

            var menuUI = parent.gameObject.AddComponent<MainMenuUI>();
            SetSerializedField(menuUI, "menuPanel", rootObj);
            SetSerializedField(menuUI, "recordText", recordTxt);
            SetSerializedField(menuUI, "playButton", playBtn);
            SetSerializedField(menuUI, "tutorialButton", tutorialBtn);
            SetSerializedField(menuUI, "creditsButton", creditsBtn);
            SetSerializedField(menuUI, "quitButton", quitBtn);

            rootObj.SetActive(false);
            return menuUI;
        }

        private static Button CreateUIButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, string labelText, float fontSize, string spritePath, TMP_FontAsset font)
        {
            var go = CreateUIPanel(name, parent, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
            var img = go.AddComponent<Image>();
            var sprite = LoadSprite(spritePath);
            img.sprite = sprite;
            if (sprite != null && sprite.border != Vector4.zero)
            {
                img.type = Image.Type.Sliced;
            }

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = colors;

            // Contrasting label color based on button theme
            Color txtColor = Color.white;
            if (spritePath.Contains("Yellow") || spritePath.Contains("Grey"))
            {
                txtColor = new Color(0.12f, 0.15f, 0.22f, 1f); // Dark charcoal navy for light buttons
            }

            var txt = CreateTMPText("Label", go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), Vector2.zero, labelText, fontSize, FontStyles.Bold, txtColor, font);
            txt.alignment = TextAlignmentOptions.Center;

            return btn;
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
            if (ti != null)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    dirty = true;
                }
                if (ti.spriteImportMode != SpriteImportMode.Single)
                {
                    ti.spriteImportMode = SpriteImportMode.Single;
                    dirty = true;
                }
                if (!ti.alphaIsTransparency)
                {
                    ti.alphaIsTransparency = true;
                    dirty = true;
                }
                if (ti.mipmapEnabled)
                {
                    ti.mipmapEnabled = false;
                    dirty = true;
                }

                Vector4 targetBorder = Vector4.zero;
                if (path.Contains("button")) targetBorder = new Vector4(12, 14, 12, 12);
                else if (path.Contains("panel")) targetBorder = new Vector4(14, 14, 14, 14);
                else if (path.Contains("slide")) targetBorder = new Vector4(10, 10, 10, 10);

                if (targetBorder != Vector4.zero && ti.spriteBorder != targetBorder)
                {
                    ti.spriteBorder = targetBorder;
                    dirty = true;
                }

                if (dirty)
                {
                    ti.SaveAndReimport();
                }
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
                else if (value is System.Array arr)
                {
                    prop.arraySize = arr.Length;
                    for (int idx = 0; idx < arr.Length; idx++)
                    {
                        var elem = prop.GetArrayElementAtIndex(idx);
                        var item = arr.GetValue(idx);
                        if (item is Object o) elem.objectReferenceValue = o;
                    }
                }
                so.ApplyModifiedProperties();
            }
        }
    }
}
