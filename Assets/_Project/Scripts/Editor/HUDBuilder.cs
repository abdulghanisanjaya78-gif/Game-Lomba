using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor;
using TMPro;
using ApiDiBawahTanah.UI;
using ApiDiBawahTanah.Player;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace ApiDiBawahTanah.Editor
{
    public static class HUDBuilder
    {
        [MenuItem("Api di Bawah Tanah/Build HUD Canvas")]
        public static void BuildHUD()
        {
            // 1. Ensure Sprite imports for Kenney UI & Game-Icons HUD assets (Saran 1 + 3 Floating Pill + Diegetic Ring)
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
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/star_outline.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_square_depth_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_round_depth_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_gloss.png",
                "Assets/_Project/Textures/UI/Icons/icon_sector_village.png",
                "Assets/_Project/Textures/UI/Icons/icon_sector_forest.png",
                "Assets/_Project/Textures/UI/Icons/icon_sector_deer.png",
                "Assets/_Project/Textures/UI/Icons/icon_sector_card.png",
                "Assets/_Project/Textures/UI/Icons/icon_weather_sun.png",
                "Assets/_Project/Textures/UI/Icons/icon_weather_rain.png"
            };

            foreach (var path in requiredSprites)
            {
                EnsureSprite(path);
            }

            // Palette & Overcooked-Style Rounded Tactile Pill Sprites
            Color pillBg = new Color(0.10f, 0.14f, 0.13f, 0.92f);
            Color slotSlateBg = new Color(0.13f, 0.19f, 0.17f, 0.96f);
            Color trackSlateBg = new Color(0.05f, 0.08f, 0.07f, 0.95f);
            Color warmGold = new Color(1.0f, 0.82f, 0.30f, 1f);
            Color aquaAccent = new Color(0.24f, 0.82f, 1.0f, 1f);
            Color emeraldAccent = new Color(0.32f, 0.90f, 0.50f, 1f);

            var pillDepthSprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png");
            var panelRectFlat = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_flat.png");
            var squareSlotSprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_square_depth_flat.png");
            var roundMedalSprite = LoadSprite("Assets/_Project/Textures/UI/circle_white.png");
            var barGlossSprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_gloss.png");

            var iconVillage = LoadSprite("Assets/_Project/Textures/UI/Icons/icon_sector_village.png");
            var iconForest = LoadSprite("Assets/_Project/Textures/UI/Icons/icon_sector_forest.png");
            var iconDeer = LoadSprite("Assets/_Project/Textures/UI/Icons/icon_sector_deer.png");
            var iconCard = LoadSprite("Assets/_Project/Textures/UI/Icons/icon_sector_card.png");
            var iconSun = LoadSprite("Assets/_Project/Textures/UI/Icons/icon_weather_sun.png");
            var iconRain = LoadSprite("Assets/_Project/Textures/UI/Icons/icon_weather_rain.png");

            // 2. Clean existing HUD & World-Space Diegetic Canvases
            var existingHUD = GameObject.Find("HUD_Canvas");
            if (existingHUD != null) Undo.DestroyObjectImmediate(existingHUD);

            var existingCastBar = GameObject.Find("Action_Cast_Bar_Canvas");
            if (existingCastBar != null) Undo.DestroyObjectImmediate(existingCastBar);

            var existingDiegetic = GameObject.Find("Player_Diegetic_Meters_Canvas");
            if (existingDiegetic != null) Undo.DestroyObjectImmediate(existingDiegetic);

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

            // Typography: Kalam Bold + Regular (matching MainMenu's handcrafted warm aesthetic)
            var kalamBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Font/Kalam-Bold SDF.asset");
            var kalamRegular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Font/Kalam-Regular SDF.asset");
            var tmpFont = kalamBold != null ? kalamBold : Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (tmpFont == null) tmpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            var bodyFont = kalamRegular != null ? kalamRegular : tmpFont;

            var whiteSq = LoadSprite("Assets/_Project/Textures/UI/white_square.png");
            if (whiteSq == null) whiteSq = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png");

            // ─── 4. Bottom-Left Unified Floating Vitals Capsule (Water Tank + Integrated Stamina Pill) ───
            var waterPanelObj = CreateUIPanel("Water_Gauge_Panel", canvasObj.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(36f, 24f), new Vector2(314f, 52f));

            var (_, waterRimImg) = AddFloatingPillSurface(waterPanelObj, pillBg, pillDepthSprite, aquaAccent);

            // Backpack Medallion overlapping left edge of the capsule (Overcooked/Splatoon hero emblem!)
            var tankBadgeObj = CreateUIPanel("Water_Emblem_Badge", waterPanelObj.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(14f, 6f), new Vector2(62f, 62f));
            AddFloatingPillSurface(tankBadgeObj, new Color(0.11f, 0.25f, 0.32f, 0.98f), roundMedalSprite, Color.clear);

            var tankIconObj = CreateUIPanel("Water_Tank_Icon", tankBadgeObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(44f, 44f));
            var tankIconImg = tankIconObj.AddComponent<Image>();
            tankIconImg.sprite = LoadSprite("Assets/_Project/Textures/UI/ui_tank_backpack.png");
            tankIconImg.preserveAspect = true;
            tankIconImg.raycastTarget = false;

            var waterHeader = CreateTMPText("Water_Header", waterPanelObj.transform,
                new Vector2(0f, 1f), new Vector2(0.55f, 1f), new Vector2(0f, 1f),
                new Vector2(54f, -6f), new Vector2(0f, 18f),
                "AIR", 11.5f, FontStyles.Bold, new Color(0.62f, 0.94f, 1.0f, 1f), tmpFont);
            waterHeader.alignment = TextAlignmentOptions.Left;

            var readoutText = CreateTMPText("Readout_Text", waterPanelObj.transform,
                new Vector2(0.45f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-14f, -5f), new Vector2(0f, 20f),
                "150 / 150 L", 14.5f, FontStyles.Bold, Color.white, tmpFont);
            readoutText.alignment = TextAlignmentOptions.Right;

            var waterTrackObj = CreateUIPanel("Water_Track", waterPanelObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(20f, 9f), new Vector2(-68f, 17f));
            var waterTrackBg = waterTrackObj.AddComponent<Image>();
            waterTrackBg.sprite = panelRectFlat;
            if (panelRectFlat != null && panelRectFlat.border != Vector4.zero) waterTrackBg.type = Image.Type.Sliced;
            waterTrackBg.color = trackSlateBg;
            waterTrackBg.raycastTarget = false;

            var waterGhostObj = CreateUIPanel("Ghost_Fill", waterTrackObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(-4f, -4f));
            var waterGhostImg = waterGhostObj.AddComponent<Image>();
            waterGhostImg.sprite = barGlossSprite != null ? barGlossSprite : whiteSq;
            waterGhostImg.type = Image.Type.Filled;
            waterGhostImg.fillMethod = Image.FillMethod.Horizontal;
            waterGhostImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            waterGhostImg.fillAmount = 1f;
            waterGhostImg.color = new Color(0.88f, 0.96f, 1f, 0.55f);
            waterGhostImg.raycastTarget = false;

            var barFillObj = CreateUIPanel("Bar_Fill", waterTrackObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(-4f, -4f));
            var barFillImg = barFillObj.AddComponent<Image>();
            barFillImg.sprite = barGlossSprite != null ? barGlossSprite : LoadSprite("Assets/_Project/Textures/UI/WaterBar_HD_Fill.png");
            if (barFillImg.sprite == null) barFillImg.sprite = whiteSq;
            barFillImg.type = Image.Type.Filled;
            barFillImg.fillMethod = Image.FillMethod.Horizontal;
            barFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            barFillImg.fillAmount = 1.0f;
            barFillImg.color = aquaAccent;
            barFillImg.raycastTarget = false;

            // Floating Refill Alert Pill tucked cleanly ABOVE both Water Capsule & Stamina Pill
            var refillBadge = CreateUIPanel("Refill_Badge", waterPanelObj.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f),
                new Vector2(22f, 64f), new Vector2(-56f, 24f));
            AddFloatingPillSurface(refillBadge, new Color(0.08f, 0.34f, 0.28f, 0.94f), pillDepthSprite, Color.clear);
            var refillText = CreateTMPText("Refill_Text", refillBadge.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-12f, 0f),
                "MENGISI AIR DARI KANAL...", 11.5f, FontStyles.Bold, new Color(0.45f, 1.0f, 0.80f, 1f), tmpFont);
            refillText.alignment = TextAlignmentOptions.Center;
            refillBadge.SetActive(false);

            var waterGaugeUI = waterPanelObj.AddComponent<WaterGaugeUI>();
            SetSerializedField(waterGaugeUI, "fillBarImage", barFillImg);
            SetSerializedField(waterGaugeUI, "ghostTrailImage", waterGhostImg);
            SetSerializedField(waterGaugeUI, "readoutText", readoutText);
            SetSerializedField(waterGaugeUI, "refillBadgeObject", refillBadge);
            SetSerializedField(waterGaugeUI, "refillText", refillText);
            SetSerializedField(waterGaugeUI, "panelFrameGraphic", waterRimImg);

            // ─── 4B. Bottom-Left: Sleek Integrated Stamina Pill tucked beside Backpack Emblem ───
            var staminaPanelObj = CreateUIPanel("Stamina_Bar_Panel", canvasObj.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(88f, 82f), new Vector2(276f, 28f));

            AddFloatingPillSurface(staminaPanelObj, pillBg, pillDepthSprite, Color.clear);

            var staminaIconObj = CreateUIPanel("Stamina_Icon", staminaPanelObj.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(9f, 0f), new Vector2(18f, 18f));
            var staminaIconImg = staminaIconObj.AddComponent<Image>();
            staminaIconImg.sprite = LoadSprite("Assets/_Project/Textures/UI/ui_stamina_icon.png");
            if (staminaIconImg.sprite == null) staminaIconImg.sprite = LoadSprite("Assets/_Project/Textures/UI/icon_runner.png");
            staminaIconImg.preserveAspect = true;
            staminaIconImg.raycastTarget = false;

            var staminaLabel = CreateTMPText("Stamina_Label", staminaPanelObj.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(30f, 0f), new Vector2(72f, 18f),
                "[Shift] Lari", 11f, FontStyles.Bold, new Color(0.84f, 0.96f, 0.88f), tmpFont);
            staminaLabel.alignment = TextAlignmentOptions.Left;
            staminaLabel.raycastTarget = false;

            var trackObj = CreateUIPanel("Stamina_Track", staminaPanelObj.transform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(24f, 0f), new Vector2(-146f, 11f));
            var trackImg = trackObj.AddComponent<Image>();
            trackImg.sprite = panelRectFlat;
            if (panelRectFlat != null && panelRectFlat.border != Vector4.zero) trackImg.type = Image.Type.Sliced;
            trackImg.color = trackSlateBg;
            trackImg.raycastTarget = false;

            var staminaGhostObj = CreateUIPanel("Ghost_Fill", trackObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(-3f, -3f));
            var staminaGhostImg = staminaGhostObj.AddComponent<Image>();
            staminaGhostImg.sprite = barGlossSprite != null ? barGlossSprite : whiteSq;
            staminaGhostImg.type = Image.Type.Filled;
            staminaGhostImg.fillMethod = Image.FillMethod.Horizontal;
            staminaGhostImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            staminaGhostImg.fillAmount = 1f;
            staminaGhostImg.color = new Color(1f, 0.96f, 0.72f, 0.55f);
            staminaGhostImg.raycastTarget = false;

            var fillObj = CreateUIPanel("Stamina_Fill", trackObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(-3f, -3f));
            var fillImg = fillObj.AddComponent<Image>();
            fillImg.sprite = barGlossSprite != null ? barGlossSprite : whiteSq;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 1.0f;
            fillImg.color = emeraldAccent;
            fillImg.raycastTarget = false;

            var staminaPercent = CreateTMPText("Stamina_Percent", staminaPanelObj.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-10f, 0f), new Vector2(40f, 18f),
                "100%", 11.5f, FontStyles.Bold, new Color(0.95f, 0.98f, 0.96f), tmpFont);
            staminaPercent.alignment = TextAlignmentOptions.Right;
            staminaPercent.raycastTarget = false;

            var staminaBarUI = staminaPanelObj.AddComponent<StaminaBarUI>();
            SetSerializedField(staminaBarUI, "fillBarImage", fillImg);
            SetSerializedField(staminaBarUI, "ghostTrailImage", staminaGhostImg);
            SetSerializedField(staminaBarUI, "labelText", staminaLabel);
            SetSerializedField(staminaBarUI, "percentText", staminaPercent);
            SetSerializedField(staminaBarUI, "iconImage", staminaIconImg);

            // ─── 5. Bottom-Center: Free-Floating Pop-Out Tactical Action Cards (NO Outer Box!) ───
            var toolPanelObj = CreateUIPanel("Tool_Selector_Panel", canvasObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(380f, 98f));

            var toolSelectorUI = toolPanelObj.AddComponent<ToolSelectorUI>();

            string[] toolNames = { "Selang", "Sekop" };
            string[] toolKeycaps = { "1", "2" };
            string[] toolIconPaths = { "Assets/_Project/Textures/UI/icon_hose.png", "Assets/_Project/Textures/UI/icon_shovel.png" };
            Color[] toolAccents = { aquaAccent, new Color(0.96f, 0.68f, 0.24f, 1f) };
            float slotSize = 78f;
            float slotSpacing = 94f;
            float startX = -141f;

            Button[] slotButtons = new Button[2];
            GameObject[] frameOverlays = new GameObject[2];
            TextMeshProUGUI trenchBadgeText = null;

            for (int i = 0; i < 2; i++)
            {
                var slotObj = CreateUIPanel($"Tool_Slot_{i}", toolPanelObj.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(startX + (i * slotSpacing), -2f), new Vector2(slotSize, slotSize));

                // Drop Shadow behind each card
                var shObj = CreateUIPanel("Drop_Shadow", slotObj.transform,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(4f, 4f));
                var shImg = shObj.AddComponent<Image>();
                shImg.sprite = squareSlotSprite;
                if (squareSlotSprite != null && squareSlotSprite.border != Vector4.zero) shImg.type = Image.Type.Sliced;
                shImg.color = new Color(0.02f, 0.04f, 0.03f, 0.55f);
                shImg.raycastTarget = false;

                // Glowing Highlight Rim BEHIND card face (clean rounded outline!)
                var frameObj = CreateUIPanel("Highlight_Frame", slotObj.transform,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(8f, 8f));
                var hlBorderImg = frameObj.AddComponent<Image>();
                hlBorderImg.sprite = squareSlotSprite;
                if (squareSlotSprite != null && squareSlotSprite.border != Vector4.zero) hlBorderImg.type = Image.Type.Sliced;
                hlBorderImg.color = warmGold;
                hlBorderImg.raycastTarget = false;
                frameObj.SetActive(i == 0);
                frameOverlays[i] = frameObj;

                // Solid Beveled Card Face IN FRONT of Highlight Rim
                var faceObj = CreateUIPanel("Card_Face", slotObj.transform,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                var faceImg = faceObj.AddComponent<Image>();
                faceImg.sprite = squareSlotSprite;
                if (squareSlotSprite != null && squareSlotSprite.border != Vector4.zero) faceImg.type = Image.Type.Sliced;
                faceImg.color = slotSlateBg;
                faceImg.raycastTarget = true;

                // Subtle Top Accent Pill inside card
                var topAccent = CreateUIPanel("Accent_Bar", faceObj.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(-16f, 4f));
                var taImg = topAccent.AddComponent<Image>();
                taImg.sprite = barGlossSprite != null ? barGlossSprite : whiteSq;
                taImg.color = toolAccents[i];
                taImg.raycastTarget = false;

                var slotBtn = slotObj.AddComponent<Button>();
                slotBtn.targetGraphic = faceImg;
                var slotCols = slotBtn.colors;
                slotCols.highlightedColor = new Color(1.22f, 1.18f, 1.10f, 1f);
                slotCols.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
                slotBtn.colors = slotCols;
                slotButtons[i] = slotBtn;

                var icObj = CreateUIPanel("Tool_Icon", slotObj.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 5f), new Vector2(38f, 38f));
                var icImg = icObj.AddComponent<Image>();
                icImg.sprite = LoadSprite(toolIconPaths[i]);
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;

                var lbl = CreateTMPText("Slot_Label", slotObj.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 5f), new Vector2(-8f, 18f),
                    toolNames[i], 12f, FontStyles.Bold, new Color(0.96f, 0.95f, 0.90f), tmpFont);
                lbl.alignment = TextAlignmentOptions.Center;

                CreateKeycapBadge(slotObj.transform, toolKeycaps[i], new Vector2(-1f, -1f), squareSlotSprite, tmpFont);

                if (i == 1)
                {
                    var badgeObj = CreateUIPanel("Trench_Badge", slotObj.transform,
                        new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                        new Vector2(-4f, -6f), new Vector2(32f, 18f));
                    var tbImg = badgeObj.AddComponent<Image>();
                    tbImg.sprite = panelRectFlat;
                    if (panelRectFlat != null && panelRectFlat.border != Vector4.zero) tbImg.type = Image.Type.Sliced;
                    tbImg.color = new Color(0.90f, 0.54f, 0.12f, 0.98f);
                    tbImg.raycastTarget = false;

                    trenchBadgeText = CreateTMPText("Count_Text", badgeObj.transform,
                        Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                        new Vector2(0f, 1f), Vector2.zero,
                        "3/5", 11f, FontStyles.Bold, Color.white, tmpFont);
                    trenchBadgeText.alignment = TextAlignmentOptions.Center;
                }
            }

            // Companion Slot: [F] Panggil Anjing K-9
            var dogSlotObj = CreateUIPanel("Dog_Companion_Slot", toolPanelObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(startX + (2f * slotSpacing), -2f), new Vector2(slotSize, slotSize));

            var dogShObj = CreateUIPanel("Drop_Shadow", dogSlotObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(4f, 4f));
            var dogShImg = dogShObj.AddComponent<Image>();
            dogShImg.sprite = squareSlotSprite;
            if (squareSlotSprite != null && squareSlotSprite.border != Vector4.zero) dogShImg.type = Image.Type.Sliced;
            dogShImg.color = new Color(0.02f, 0.04f, 0.03f, 0.55f);
            dogShImg.raycastTarget = false;

            var dogGlowObj = CreateUIPanel("Ready_Glow", dogSlotObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f));
            var dogGlowGraphic = dogGlowObj.AddComponent<Image>();
            dogGlowGraphic.sprite = squareSlotSprite;
            if (squareSlotSprite != null && squareSlotSprite.border != Vector4.zero) dogGlowGraphic.type = Image.Type.Sliced;
            dogGlowGraphic.color = new Color(0.32f, 0.88f, 1.0f, 0.88f);
            dogGlowGraphic.raycastTarget = false;

            var dogFaceObj = CreateUIPanel("Card_Face", dogSlotObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var dogCard = dogFaceObj.AddComponent<Image>();
            dogCard.sprite = squareSlotSprite;
            if (squareSlotSprite != null && squareSlotSprite.border != Vector4.zero) dogCard.type = Image.Type.Sliced;
            dogCard.color = new Color(0.12f, 0.18f, 0.21f, 0.96f);
            dogCard.raycastTarget = true;

            var dogBtn = dogSlotObj.AddComponent<Button>();
            dogBtn.targetGraphic = dogCard;

            var dogIconObj = CreateUIPanel("Dog_Icon", dogSlotObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 6f), new Vector2(34f, 34f));
            var dogIconImg = dogIconObj.AddComponent<Image>();
            dogIconImg.sprite = LoadSprite("Assets/_Project/Textures/UI/Buffs/icon_buff_dog.png");
            dogIconImg.preserveAspect = true;
            dogIconImg.color = new Color(1.0f, 0.90f, 0.58f, 1f);
            dogIconImg.raycastTarget = false;

            var dogLbl = CreateTMPText("Dog_Label", dogSlotObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 5f), new Vector2(-8f, 18f),
                "Anjing", 12f, FontStyles.Bold, new Color(0.95f, 0.98f, 0.95f), tmpFont);
            dogLbl.alignment = TextAlignmentOptions.Center;

            CreateKeycapBadge(dogSlotObj.transform, "F", new Vector2(-1f, -1f), squareSlotSprite, tmpFont);

            var cdOverlayObj = CreateUIPanel("Cooldown_Overlay", dogSlotObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-4f, -4f));
            var cdOverlayImg = cdOverlayObj.AddComponent<Image>();
            cdOverlayImg.sprite = whiteSq;
            cdOverlayImg.type = Image.Type.Filled;
            cdOverlayImg.fillMethod = Image.FillMethod.Radial360;
            cdOverlayImg.fillOrigin = (int)Image.Origin360.Top;
            cdOverlayImg.color = new Color(0.05f, 0.08f, 0.08f, 0.82f);
            cdOverlayImg.raycastTarget = false;
            cdOverlayObj.SetActive(false);

            var cdText = CreateTMPText("CD_Text", dogSlotObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero,
                "20s", 19f, FontStyles.Bold, new Color(1.0f, 0.86f, 0.35f), tmpFont);
            cdText.alignment = TextAlignmentOptions.Center;
            cdText.gameObject.SetActive(false);

            var dogCooldownUI = dogSlotObj.AddComponent<DogCooldownUI>();
            SetSerializedField(dogCooldownUI, "callButton", dogBtn);
            SetSerializedField(dogCooldownUI, "iconImage", dogIconImg);
            SetSerializedField(dogCooldownUI, "cooldownOverlay", cdOverlayImg);
            SetSerializedField(dogCooldownUI, "readyGlow", dogGlowGraphic);
            SetSerializedField(dogCooldownUI, "cooldownText", cdText);
            SetSerializedField(dogCooldownUI, "hotkeyText", dogLbl);

            SetSerializedField(toolSelectorUI, "toolButtons", slotButtons);
            SetSerializedField(toolSelectorUI, "activeFrames", frameOverlays);
            SetSerializedField(toolSelectorUI, "trenchCountText", trenchBadgeText);
            SetSerializedField(toolSelectorUI, "slotToolTypes", new ToolController.ToolType[] { ToolController.ToolType.Water, ToolController.ToolType.Trench });

            // Ultimate Slot: [Q] Bom Air Raksasa
            CreateStyledUltimateSlot(toolPanelObj.transform, new Vector2(startX + (3f * slotSpacing), -2f), new Vector2(slotSize, slotSize), whiteSq, squareSlotSprite, tmpFont);

            // ─── 6. Top-Center: Overcooked-Style Sleek Weather Countdown Pill ───
            var timerBannerObj = CreateUIPanel("Mission_Timer_Banner", canvasObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -18f), new Vector2(344f, 68f));

            AddFloatingPillSurface(timerBannerObj, pillBg, pillDepthSprite, Color.clear);

            // Weather Medallion on Left (Sun -> Rain Cloud)
            var weatherMedal = CreateUIPanel("Weather_Medallion", timerBannerObj.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(28f, 2f), new Vector2(40f, 40f));
            AddFloatingPillSurface(weatherMedal, new Color(0.16f, 0.22f, 0.20f, 0.98f), roundMedalSprite, Color.clear);

            var weatherIconObj = CreateUIPanel("Weather_Icon", weatherMedal.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(26f, 26f));
            var weatherIconImg = weatherIconObj.AddComponent<Image>();
            weatherIconImg.sprite = iconSun;
            weatherIconImg.color = warmGold;
            weatherIconImg.preserveAspect = true;
            weatherIconImg.raycastTarget = false;

            var timerHeader = CreateTMPText("Header_Label", timerBannerObj.transform,
                new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(0f, 1f),
                new Vector2(56f, -7f), new Vector2(0f, 16f),
                "MENUJU HUJAN", 11f, FontStyles.Bold, new Color(0.86f, 0.90f, 0.85f, 0.95f), tmpFont);
            timerHeader.alignment = TextAlignmentOptions.Left;

            var phaseBadgeTxt = CreateTMPText("Weather_Phase_Text", timerBannerObj.transform,
                new Vector2(0.68f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-14f, -7f), new Vector2(0f, 16f),
                "CERAH", 11f, FontStyles.Bold, warmGold, tmpFont);
            phaseBadgeTxt.alignment = TextAlignmentOptions.Right;

            var timerReadout = CreateTMPText("Timer_Text", timerBannerObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(12f, 4f), new Vector2(130f, 32f),
                "08:00", 27f, FontStyles.Bold, Color.white, tmpFont);
            timerReadout.alignment = TextAlignmentOptions.Center;

            // Slim Weather Timeline Bar along bottom with Rain Goal icon on right
            var weatherTrack = CreateUIPanel("Weather_Track", timerBannerObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(14f, 8f), new Vector2(-88f, 9f));
            var wtBg = weatherTrack.AddComponent<Image>();
            wtBg.sprite = panelRectFlat;
            if (panelRectFlat != null && panelRectFlat.border != Vector4.zero) wtBg.type = Image.Type.Sliced;
            wtBg.color = trackSlateBg;
            wtBg.raycastTarget = false;

            var wtFillObj = CreateUIPanel("Weather_Progress_Fill", weatherTrack.transform,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(-3f, -3f));
            var wtFillImg = wtFillObj.AddComponent<Image>();
            wtFillImg.sprite = barGlossSprite != null ? barGlossSprite : whiteSq;
            wtFillImg.type = Image.Type.Filled;
            wtFillImg.fillMethod = Image.FillMethod.Horizontal;
            wtFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            wtFillImg.fillAmount = 0f;
            wtFillImg.color = new Color(0.96f, 0.76f, 0.28f, 1f);
            wtFillImg.raycastTarget = false;

            var cloudTickObj = CreateUIPanel("Cloud_Milestone_Tick", weatherTrack.transform,
                new Vector2(0.9375f, 0.5f), new Vector2(0.9375f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(3f, 13f));
            var cloudTickImg = cloudTickObj.AddComponent<Image>();
            cloudTickImg.color = new Color(0.45f, 0.86f, 1.0f, 0.95f);
            cloudTickImg.raycastTarget = false;

            if (iconRain != null)
            {
                var rainGoalGo = CreateUIPanel("Rain_Goal_Icon", timerBannerObj.transform,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0.5f),
                    new Vector2(-12f, 12f), new Vector2(16f, 16f));
                var rgImg = rainGoalGo.AddComponent<Image>();
                rgImg.sprite = iconRain;
                rgImg.color = new Color(0.45f, 0.88f, 1.0f, 0.95f);
                rgImg.preserveAspect = true;
                rgImg.raycastTarget = false;
            }

            // ─── 7. Top-Left: Floating Iconic Sector Pill Strip (NO Outer Box!) ───
            var zonePanelObj = CreateUIPanel("Protected_Zones_Panel", canvasObj.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -18f), new Vector2(218f, 160f));

            var (villageStatus, villageBarFill) = CreateFloatingSectorPill(
                zonePanelObj.transform, "Village", 0f, iconVillage, new Color(0.24f, 0.72f, 0.50f, 1f),
                "100%", emeraldAccent, pillBg, trackSlateBg, pillDepthSprite, roundMedalSprite, panelRectFlat, barGlossSprite, tmpFont, -1f);

            var (forestStatus, forestBarFill) = CreateFloatingSectorPill(
                zonePanelObj.transform, "Forest", -40f, iconForest, new Color(0.26f, 0.76f, 0.36f, 1f),
                "100%", emeraldAccent, pillBg, trackSlateBg, pillDepthSprite, roundMedalSprite, panelRectFlat, barGlossSprite, tmpFont, 0.40f);

            var sanctuaryStatus = CreateFloatingWildlifePill(
                zonePanelObj.transform, -80f, iconDeer, new Color(0.86f, 0.62f, 0.22f, 1f),
                "<color=#4ef289><b>8/8 Aman</b></color>", pillBg, pillDepthSprite, roundMedalSprite, tmpFont);

            var (draftStatus, draftBarFill) = CreateFloatingSectorPill(
                zonePanelObj.transform, "Draft", -120f, iconCard, new Color(0.88f, 0.68f, 0.20f, 1f),
                "0/14", new Color(1.0f, 0.82f, 0.28f, 1f), pillBg, trackSlateBg, pillDepthSprite, roundMedalSprite, panelRectFlat, barGlossSprite, tmpFont, -1f);
            draftBarFill.fillAmount = 0f;

            var missionTimerUI = timerBannerObj.AddComponent<MissionTimerUI>();
            SetSerializedField(missionTimerUI, "compactPillMode", true);
            SetSerializedField(missionTimerUI, "timerText", timerReadout);
            SetSerializedField(missionTimerUI, "objectiveTitleText", timerHeader);
            SetSerializedField(missionTimerUI, "weatherProgressFill", wtFillImg);
            SetSerializedField(missionTimerUI, "weatherIconImage", weatherIconImg);
            SetSerializedField(missionTimerUI, "weatherSunSprite", iconSun);
            SetSerializedField(missionTimerUI, "weatherRainSprite", iconRain);
            SetSerializedField(missionTimerUI, "weatherPhaseText", phaseBadgeTxt);
            SetSerializedField(missionTimerUI, "villageStatusText", villageStatus);
            SetSerializedField(missionTimerUI, "villageFillBar", villageBarFill);
            SetSerializedField(missionTimerUI, "forestHealthText", forestStatus);
            SetSerializedField(missionTimerUI, "forestFillBar", forestBarFill);
            SetSerializedField(missionTimerUI, "sanctuaryStatusText", sanctuaryStatus);
            SetSerializedField(missionTimerUI, "draftMilestoneFillBar", draftBarFill);
            SetSerializedField(missionTimerUI, "draftMilestoneText", draftStatus);

            // Top-Right Quick Buttons: Rounded Depth Squares
            var pauseBtn = CreateStyledIconSquareButton("HUD_Pause_Button", canvasObj.transform, new Vector2(-24f, -18f), new Vector2(50f, 50f), "||", 19f, pillBg, squareSlotSprite, tmpFont);
            var guideBtn = CreateStyledIconSquareButton("HUD_Guide_Button", canvasObj.transform, new Vector2(-82f, -18f), new Vector2(50f, 50f), "?", 21f, pillBg, squareSlotSprite, tmpFont);
            SetSerializedField(hudManager, "pauseButton", pauseBtn);
            SetSerializedField(hudManager, "guideButton", guideBtn);

            // ─── 8. Center-Top: Floating Toast Warning Banner ───
            var toastPanelObj = CreateUIPanel("Floating_Toast_Banner", canvasObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -98f), new Vector2(460f, 42f));

            AddFloatingPillSurface(toastPanelObj, new Color(0.80f, 0.16f, 0.14f, 0.95f), pillDepthSprite, Color.clear);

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

            // ─── 9B. World-Space Diegetic Player Halo (Water Left Arc + Stamina Right Arc) ───
            BuildPlayerDiegeticMeters(playerGo != null ? playerGo.transform : null);

            // ─── 10. FASE 5: Result Screen (Victory / Defeat Popup) ───
            var resultScreenUI = BuildResultScreen(canvasObj.transform, tmpFont);

            // ─── 11. FASE 5: Pause Menu Modal ───
            var pauseMenuUI = BuildPauseMenu(canvasObj.transform, tmpFont, pauseBtn);

            // ─── 12. FASE 5: Tutorial Modal ───
            var tutorialModalUI = BuildTutorialModal(canvasObj.transform, tmpFont);

            // ─── 13. FASE 5: Credits Modal ───
            var creditsModalUI = BuildCreditsModal(canvasObj.transform, tmpFont);

            // ─── 14. FASE 5: Main Menu Screen & Buff Systems ───
            var mainMenuUI = BuildMainMenu(canvasObj.transform, tmpFont);
            canvasObj.AddComponent<ApiDiBawahTanah.Buffs.CardDraftUI>();
            canvasObj.AddComponent<ApiDiBawahTanah.Buffs.ActiveBuffsHUD>();

            // Wire all references to HUDManager
            SetSerializedField(hudManager, "toolSelector", toolSelectorUI);
            SetSerializedField(hudManager, "waterGauge", waterGaugeUI);
            SetSerializedField(hudManager, "staminaBar", staminaBarUI);
            SetSerializedField(hudManager, "missionTimer", missionTimerUI);
            SetSerializedField(hudManager, "floatingToast", floatingToastUI);
            SetSerializedField(hudManager, "castBar", actionCastBarUI);
            SetSerializedField(hudManager, "resultScreen", resultScreenUI);
            SetSerializedField(hudManager, "pauseMenu", pauseMenuUI);
            SetSerializedField(hudManager, "mainMenu", mainMenuUI);
            SetSerializedField(hudManager, "tutorialModal", tutorialModalUI);
            SetSerializedField(hudManager, "creditsModal", creditsModalUI);

            EnsureEventSystemInScene();
            AddRadarAndDefeatClarityOnCanvas(canvasObj.transform, tmpFont);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();

            Debug.Log("<color=green>[HUDBuilder] Full HUD Canvas with Result Screen, Pause Menu, Main Menu, and Modals successfully built and saved!</color>");
        }

        private static void EnsureEventSystemInScene()
        {
            var es = Object.FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esGo = new GameObject("EventSystem");
                Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
                es = esGo.AddComponent<EventSystem>();
            }
#if ENABLE_INPUT_SYSTEM
            var mod = es.GetComponent<InputSystemUIInputModule>();
            if (mod == null) mod = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (mod.actionsAsset == null) mod.AssignDefaultActions();
#else
            if (es.GetComponent<StandaloneInputModule>() == null)
                es.gameObject.AddComponent<StandaloneInputModule>();
#endif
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
            AddFloatingPillSurface(dialogObj, new Color(0.10f, 0.14f, 0.13f, 0.96f),
                LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png"), Color.clear);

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
                "Rekor Terbaik: <b>[ 3/3 Bintang ]</b>", 17f, FontStyles.Normal, new Color(1.0f, 0.85f, 0.3f), font);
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
            AddFloatingPillSurface(dialogObj, new Color(0.10f, 0.14f, 0.13f, 0.96f),
                LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png"), Color.clear);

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
                Vector2.zero, new Vector2(860f, 620f));
            AddFloatingPillSurface(dialogObj, new Color(0.10f, 0.14f, 0.13f, 0.96f),
                LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png"), Color.clear);

            var titleTxt = CreateTMPText("Tutorial_Title", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -22f), new Vector2(780f, 40f),
                "PANDUAN TAKTIS: PEMADAM GAMBUT", 25f, FontStyles.Bold, new Color(0.4f, 0.9f, 1.0f), font);
            titleTxt.alignment = TextAlignmentOptions.Center;

            string guideContent =
                "<b>TUJUAN MISI:</b> Bertahan 8 menit sampai hujan turun, lindungi Desa & Cagar Alam!\n\n" +
                "<b>[1] Selang Air:</b> Tahan Klik Kiri untuk siram bara/api. Dekati Sungai/Jembatan untuk isi tangki.\n" +
                "<b>[2] Sekop Parit:</b> Klik tanah kosong untuk menggali parit penahan api (maks 5 muatan).\n" +
                "<b>[F] Anjing Pelacak:</b> Endus bara bawah tanah & tandai area di Mini-Map [M].\n" +
                "<b>[Q] Bom Air & Kartu Buff:</b> Padamkan api untuk mengisi Bom Air 5x5 dan membuka Draft Kartu Buff!\n" +
                "<b>Api Letup:</b> Siram api berkedip dalam 5.5 detik sebelum meledak melompati sungai/parit.";

            var contentTxt = CreateTMPText("Tutorial_Content", dialogObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 10f), new Vector2(760f, 380f),
                guideContent, 16f, FontStyles.Normal, Color.white, font);
            contentTxt.alignment = TextAlignmentOptions.TopLeft;

            var closeBtn = CreateUIButton("Close_Button", dialogObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(145f, 32f), new Vector2(210f, 46f),
                "Mengerti / Tutup", 16f, "Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png", font);

            var tutorialUI = parent.gameObject.AddComponent<TutorialModalUI>();
            SetSerializedField(tutorialUI, "tutorialPanel", rootObj);
            SetSerializedField(tutorialUI, "closeButton", closeBtn);
            SetSerializedField(tutorialUI, "hoseIcon", LoadSprite("Assets/_Project/Textures/UI/icon_hose.png"));
            SetSerializedField(tutorialUI, "shovelIcon", LoadSprite("Assets/_Project/Textures/UI/icon_shovel.png"));
            SetSerializedField(tutorialUI, "dogIcon", LoadSprite("Assets/_Project/Textures/UI/Buffs/icon_buff_dog.png"));
            SetSerializedField(tutorialUI, "hydroBombIcon", LoadSprite("Assets/_Project/Textures/UI/Buffs/icon_hydro_bomb.png"));
            SetSerializedField(tutorialUI, "buffCardIcon", LoadSprite("Assets/_Project/Textures/UI/Buffs/icon_buff_overdrive.png"));
            SetSerializedField(tutorialUI, "coffeeItemIcon", LoadSprite("Assets/_Project/Textures/UI/Buffs/icon_item_coffee.png"));
            SetSerializedField(tutorialUI, "alertIcon", LoadSprite("Assets/_Project/Textures/UI/Buffs/icon_buff_cannon.png"));
            SetSerializedField(tutorialUI, "waterDropIcon", LoadSprite("Assets/_Project/Textures/UI/WaterBar_HD_Droplet.png"));

            TutorialChecklistUI.CreateOnCanvas(parent);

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
                Vector2.zero, new Vector2(740f, 580f));
            AddFloatingPillSurface(dialogObj, new Color(0.10f, 0.14f, 0.13f, 0.96f),
                LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png"), Color.clear);

            var titleTxt = CreateTMPText("Credits_Title", dialogObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -22f), new Vector2(680f, 40f),
                "KREDIT & LISENSI ASET", 26f, FontStyles.Bold, new Color(1f, 0.85f, 0.3f), font);
            titleTxt.alignment = TextAlignmentOptions.Center;

            string creditContent =
                "<b>API DI BAWAH TANAH</b> — Gimersia Inspire 2026 (Tema: Melestarikan)\n" +
                "<b>100% Bebas AI Generatif & 100% Aset Free Commercial (Tim / CC0 / CC BY)</b>\n\n" +
                "• <b>Model 3D Orisinal Tim (Blender):</b> Rumah Adat Kalimantan, Nozzle, Pohon Gambut, Sekop, Parit, Jembatan, Menara & Tenda Posko, Pohon Mati, Bebatuan, & Gear K-9\n" +
                "• <b>Karakter, Alam & UI (CC0):</b> Nature Kit, Mini Characters, UI Pack & Borders — Kenney (kenney.nl)\n" +
                "• <b>Satwa Liar & Anjing K-9 (CC0):</b> Ultimate Animated Animal Pack (Husky, Stag, Deer, Fox) — Quaternius (quaternius.com)\n" +
                "• <b>Tekstur & Ikon (Tim / CC0 / CC BY):</b> Poly Haven PBR (CC0), Ikon Alat & Stamina (Tim), Game-icons.net (Delapouite & Lorc, CC BY 3.0), Twemoji (CC BY 4.0)\n" +
                "• <b>Musik BGM (OpenGameArt CC0):</b> Sunset Plains (Yoiyami), Opening Theme (nene), Determined to Fly (OwlishMedia), Victory Theme (cynicmusic), Eye of the Storm (Joth)\n" +
                "• <b>Audio & SFX (100% CC0):</b> OpenGameArt (PagDev, Ylmir, themightyglider, rubberduck, TyberiusGames, Dog Barking Mono), Wikimedia Commons (jackthemurray, Jidanni), & Kenney Audio (CC0)";

            var contentTxt = CreateTMPText("Credits_Content", dialogObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 12f), new Vector2(660f, 410f),
                creditContent, 14f, FontStyles.Normal, Color.white, font);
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
                "Rekor Level 1: <b>[ 3/3 Bintang ]</b>", 17f, FontStyles.Normal, new Color(1f, 0.85f, 0.3f), font);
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

                Vector4 targetBorder = RuntimeAssetRegistryBuilder.GetRecommendedNineSliceBorder(path);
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

        [MenuItem("Api di Bawah Tanah/HUD/Add or Update Ultimate Slot")]
        public static void AddOrUpdateUltimateSlotInActiveScene()
        {
            var panel = GameObject.Find("HUD_Canvas/Tool_Selector_Panel");
            if (panel == null)
            {
                Debug.LogWarning("[HUDBuilder] 'HUD_Canvas/Tool_Selector_Panel' not found.");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var tmpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (tmpFont == null) tmpFont = TMP_Settings.defaultFontAsset;

            var rt = panel.GetComponent<RectTransform>();
            var existingUlt = panel.transform.Find("Water_Ultimate_Slot");
            if (existingUlt != null)
            {
                Object.DestroyImmediate(existingUlt.gameObject);
            }

            // Compact live scene layout (width 280 -> 388): keep clean gap between slots
            var slot0 = panel.transform.Find("Tool_Slot_0")?.GetComponent<RectTransform>();
            if (rt != null && rt.sizeDelta.x < 480f)
            {
                rt.sizeDelta = new Vector2(388f, rt.sizeDelta.y);
                var s0 = panel.transform.Find("Tool_Slot_0")?.GetComponent<RectTransform>();
                var s1 = panel.transform.Find("Tool_Slot_1")?.GetComponent<RectTransform>();
                var dog = panel.transform.Find("Dog_Companion_Slot")?.GetComponent<RectTransform>();
                if (s0 != null) s0.anchoredPosition = new Vector2(-128f, s0.anchoredPosition.y);
                if (s1 != null) s1.anchoredPosition = new Vector2(-44f, s1.anchoredPosition.y);
                if (dog != null)
                {
                    dog.anchoredPosition = new Vector2(46f, dog.anchoredPosition.y);
                    var dogGlow = dog.Find("Ready_Glow")?.GetComponent<RectTransform>();
                    if (dogGlow != null && dogGlow.sizeDelta.x > 70f) dogGlow.sizeDelta = new Vector2(60f, 60f);
                    var dogCd = dog.Find("Cooldown_Overlay")?.GetComponent<RectTransform>();
                    if (dogCd != null && dogCd.sizeDelta.x > 70f) dogCd.sizeDelta = new Vector2(52f, 52f);
                    var dogCdTxt = dog.Find("CD_Text")?.GetComponent<RectTransform>();
                    if (dogCdTxt != null && dogCdTxt.sizeDelta.x > 70f) dogCdTxt.sizeDelta = new Vector2(54f, 28f);
                }
            }

            Vector2 ultPos = (rt != null && rt.sizeDelta.x > 480f) ? new Vector2(248f, 0f) : new Vector2(126f, 0f);
            Vector2 ultSize = (rt != null && rt.sizeDelta.x > 480f) ? new Vector2(68f, 68f) : new Vector2(58f, 58f);
            if (rt != null && rt.sizeDelta.x > 480f && rt.sizeDelta.x < 680f)
            {
                rt.sizeDelta = new Vector2(680f, rt.sizeDelta.y);
            }

            CreateUltimateSlotOnPanel(panel.transform, ultPos, ultSize, tmpFont);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log("<color=cyan>[HUDBuilder] Water_Ultimate_Slot [Q] added/updated in Tool_Selector_Panel!</color>");
        }

        private static void ShiftChildX(Transform child, float deltaX)
        {
            if (child == null) return;
            var crt = child.GetComponent<RectTransform>();
            if (crt != null)
            {
                crt.anchoredPosition = new Vector2(crt.anchoredPosition.x + deltaX, crt.anchoredPosition.y);
            }
        }

        private static void CreateUltimateSlotOnPanel(Transform panelTransform, Vector2 anchoredPos, Vector2 size, TMP_FontAsset tmpFont)
        {
            var ultObj = CreateUIPanel("Water_Ultimate_Slot", panelTransform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                anchoredPos, size);

            var bgImg = ultObj.AddComponent<Image>();
            bgImg.sprite = LoadSprite("Assets/_Project/Textures/UI/circle_white.png");
            bgImg.color = new Color(0.11f, 0.24f, 0.36f, 0.96f);

            var castBtn = ultObj.AddComponent<Button>();
            castBtn.targetGraphic = bgImg;

            var iconObj = CreateUIPanel("Ult_Icon", ultObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f), new Vector2(size.x * 0.50f, size.y * 0.50f));
            var iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = LoadSprite("Assets/_Project/Textures/UI/Buffs/icon_hydro_bomb.png");
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconImg.color = new Color(0.75f, 0.90f, 1.0f, 0.90f);

            var chargeOverlayObj = CreateUIPanel("Charge_Overlay", ultObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, size);
            var chargeOverlayImg = chargeOverlayObj.AddComponent<Image>();
            chargeOverlayImg.sprite = LoadSprite("Assets/_Project/Textures/UI/circle_white.png");
            chargeOverlayImg.type = Image.Type.Filled;
            chargeOverlayImg.fillMethod = Image.FillMethod.Radial360;
            chargeOverlayImg.fillOrigin = (int)Image.Origin360.Top;
            chargeOverlayImg.fillClockwise = false;
            chargeOverlayImg.raycastTarget = false;
            chargeOverlayImg.color = new Color(0.04f, 0.07f, 0.11f, 0.72f);

            var readyGlowObj = CreateUIPanel("Ready_Glow", ultObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(size.x + 8f, size.y + 8f));
            var readyGlowImg = readyGlowObj.AddComponent<Image>();
            readyGlowImg.sprite = LoadSprite("Assets/_Project/Textures/UI/ring_white.png");
            readyGlowImg.raycastTarget = false;
            readyGlowImg.color = new Color(0.25f, 0.92f, 1.0f, 1.0f);
            readyGlowObj.SetActive(false);

            var hotkeyLbl = CreateTMPText("Ult_Hotkey", ultObj.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 6f), new Vector2(36f, 16f),
                "[Q]", 10.5f, FontStyles.Bold, new Color(0.95f, 0.98f, 1f, 1f), tmpFont);
            hotkeyLbl.alignment = TextAlignmentOptions.Center;
            hotkeyLbl.raycastTarget = false;

            var chargeTxt = CreateTMPText("Charge_Text", ultObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -6f), new Vector2(size.x + 12f, 18f),
                "0%", 11f, FontStyles.Bold, Color.white, tmpFont);
            chargeTxt.alignment = TextAlignmentOptions.Center;
            chargeTxt.raycastTarget = false;

            var ultUI = ultObj.AddComponent<UltimateSlotUI>();
            SetSerializedField(ultUI, "castButton", castBtn);
            SetSerializedField(ultUI, "chargeOverlay", chargeOverlayImg);
            SetSerializedField(ultUI, "iconImage", iconImg);
            SetSerializedField(ultUI, "readyGlow", readyGlowImg);
            SetSerializedField(ultUI, "chargeText", chargeTxt);
            SetSerializedField(ultUI, "hotkeyText", hotkeyLbl);
        }

        [MenuItem("Api di Bawah Tanah/HUD/Add Radar & Defeat Clarity UI")]
        public static void AddRadarAndDefeatClarityInActiveScene()
        {
            var canvasObj = GameObject.Find("HUD_Canvas");
            if (canvasObj == null)
            {
                Debug.LogWarning("[HUDBuilder] HUD_Canvas not found in active scene.");
                return;
            }
            var tmpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (tmpFont == null) tmpFont = TMP_Settings.defaultFontAsset;

            AddRadarAndDefeatClarityOnCanvas(canvasObj.transform, tmpFont);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log("<color=cyan>[HUDBuilder] Added Live Minimap, Offscreen Threat Radar, Forest % HUD & Emergency Alert Banner!</color>");
        }

        private static void AddRadarAndDefeatClarityOnCanvas(Transform canvasTr, TMP_FontAsset tmpFont)
        {
            var kalamBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Font/Kalam-Bold SDF.asset");
            if (kalamBold != null) tmpFont = kalamBold;

            var whiteSq = LoadSprite("Assets/_Project/Textures/UI/white_square.png");

            var pillDepthSprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png");
            var squareSlotSprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_square_depth_flat.png");
            Color pillBg = new Color(0.10f, 0.14f, 0.13f, 0.92f);

            // 1. Live Minimap Tactical Radar Pill Tablet (Bottom-Right cleanly docked at -24, 24)
            var oldMinimap = canvasTr.Find("Minimap_Panel");
            if (oldMinimap != null) Object.DestroyImmediate(oldMinimap.gameObject);

            var minimapContainer = CreateUIPanel("Minimap_Panel", canvasTr,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-24f, 24f), new Vector2(192f, 214f));

            var bodyObj = CreateUIPanel("Minimap_Body", minimapContainer.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            AddFloatingPillSurface(bodyObj, pillBg, pillDepthSprite, Color.clear);

            var titleTxt = CreateTMPText("Minimap_Title", bodyObj.transform,
                new Vector2(0f, 1f), new Vector2(0.76f, 1f), new Vector2(0f, 1f),
                new Vector2(14f, -8f), new Vector2(0f, 20f),
                "PETA GAMBUT", 11.5f, FontStyles.Bold, new Color(0.96f, 0.92f, 0.78f, 0.98f), tmpFont);
            titleTxt.alignment = TextAlignmentOptions.Left;
            titleTxt.raycastTarget = false;

            CreateKeycapBadge(bodyObj.transform, "M", new Vector2(-11f, -8f), squareSlotSprite, tmpFont);

            var rawGo = CreateUIPanel("Minimap_Display", bodyObj.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 29f), new Vector2(154f, 154f));
            var rawImg = rawGo.AddComponent<RawImage>();
            rawImg.raycastTarget = false;

            var markerGo = CreateUIPanel("Player_Marker", rawGo.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(10f, 10f));
            var markerImg = markerGo.AddComponent<Image>();
            markerImg.sprite = LoadSprite("Assets/_Project/Textures/UI/circle_white.png");
            markerImg.color = new Color(0.25f, 0.95f, 1.0f, 1f);
            markerImg.raycastTarget = false;

            var minimapComp = minimapContainer.AddComponent<MinimapUI>();
            SetSerializedField(minimapComp, "minimapRoot", bodyObj);
            SetSerializedField(minimapComp, "mapTextureDisplay", rawImg);
            SetSerializedField(minimapComp, "playerMarker", markerGo.GetComponent<RectTransform>());
            SetSerializedField(minimapComp, "startVisible", true);

            // Place before overlays so Pause/Result/Main Menu draw on top
            minimapContainer.transform.SetSiblingIndex(Mathf.Min(4, canvasTr.childCount - 1));

            // 2. Persistent Emergency Alert Pill Banner
            var oldAlert = canvasTr.Find("Emergency_Alert_Banner");
            if (oldAlert != null) Object.DestroyImmediate(oldAlert.gameObject);

            var alertObj = CreateUIPanel("Emergency_Alert_Banner", canvasTr,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -146f), new Vector2(540f, 40f));
            var (alertBgImg, _) = AddFloatingPillSurface(
                alertObj,
                new Color(0.78f, 0.14f, 0.12f, 0.94f),
                pillDepthSprite, Color.clear);

            var alertCg = alertObj.AddComponent<CanvasGroup>();
            alertCg.alpha = 0f;
            alertCg.blocksRaycasts = false;

            var alertTxt = CreateTMPText("Emergency_Text", alertObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-24f, -4f),
                "[ ! ] DARURAT ZONA!", 14.5f, FontStyles.Bold, Color.white, tmpFont);
            alertTxt.alignment = TextAlignmentOptions.Center;
            alertTxt.raycastTarget = false;

            var emergencyComp = alertObj.AddComponent<EmergencyAlertUI>();
            SetSerializedField(emergencyComp, "canvasGroup", alertCg);
            SetSerializedField(emergencyComp, "backgroundImage", alertBgImg);
            SetSerializedField(emergencyComp, "alertText", alertTxt);
            alertObj.transform.SetSiblingIndex(Mathf.Min(5, canvasTr.childCount - 1));

            // 3. Offscreen Surface Fire Indicator Layer
            var oldOffscreen = canvasTr.Find("Offscreen_Threat_Layer");
            if (oldOffscreen != null) Object.DestroyImmediate(oldOffscreen.gameObject);

            var offLayer = CreateUIPanel("Offscreen_Threat_Layer", canvasTr,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            offLayer.transform.SetSiblingIndex(0);

            var arrowSprite = LoadSprite("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/arrow_basic_n.png");
            var (vilRoot, vilArrow, vilTxt) = CreateThreatPointer("Village_Threat_Marker", offLayer.transform, arrowSprite, new Color(1.0f, 0.24f, 0.20f, 1f), tmpFont);
            var (forRoot, forArrow, forTxt) = CreateThreatPointer("Forest_Threat_Marker", offLayer.transform, arrowSprite, new Color(1.0f, 0.58f, 0.12f, 1f), tmpFont);

            var offComp = offLayer.AddComponent<OffscreenThreatIndicatorUI>();
            SetSerializedField(offComp, "villageMarkerRoot", vilRoot);
            SetSerializedField(offComp, "villageArrowGraphic", vilArrow);
            SetSerializedField(offComp, "villageDistanceText", vilTxt);
            SetSerializedField(offComp, "forestMarkerRoot", forRoot);
            SetSerializedField(offComp, "forestArrowGraphic", forArrow);
            SetSerializedField(offComp, "forestDistanceText", forTxt);

            // Ensure Result_Reason can show 2 clean lines
            var reasonObj = canvasTr.Find("Result_Screen_Overlay/Dialog_Panel/Result_Reason")?.GetComponent<RectTransform>();
            if (reasonObj != null && reasonObj.sizeDelta.y < 52f)
            {
                reasonObj.sizeDelta = new Vector2(reasonObj.sizeDelta.x, 54f);
            }
        }

        private static (Image bgImg, Image glowRimImg) AddFloatingPillSurface(
            GameObject go, Color bgColor, Sprite bgSprite, Color optionalRimColor, bool raycast = false)
        {
            // Soft Drop Shadow behind pill
            var shGo = CreateUIPanel("Drop_Shadow", go.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -4f), new Vector2(4f, 4f));
            var shImg = shGo.AddComponent<Image>();
            if (bgSprite != null)
            {
                shImg.sprite = bgSprite;
                if (bgSprite.border != Vector4.zero) shImg.type = Image.Type.Sliced;
            }
            shImg.color = new Color(0.02f, 0.04f, 0.03f, 0.52f);
            shImg.raycastTarget = false;

            Image glowRimImg = null;
            if (optionalRimColor.a > 0.01f)
            {
                var rimGo = CreateUIPanel("Glow_Rim", go.transform,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(5f, 5f));
                glowRimImg = rimGo.AddComponent<Image>();
                if (bgSprite != null)
                {
                    glowRimImg.sprite = bgSprite;
                    if (bgSprite.border != Vector4.zero) glowRimImg.type = Image.Type.Sliced;
                }
                glowRimImg.color = new Color(optionalRimColor.r, optionalRimColor.g, optionalRimColor.b, 0.25f);
                glowRimImg.raycastTarget = false;
            }

            // Solid Beveled Pill Face
            var faceGo = CreateUIPanel("Pill_Face", go.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            var bgImg = faceGo.AddComponent<Image>();
            if (bgSprite != null)
            {
                bgImg.sprite = bgSprite;
                if (bgSprite.border != Vector4.zero) bgImg.type = Image.Type.Sliced;
            }
            bgImg.color = bgColor;
            bgImg.raycastTarget = raycast;

            return (bgImg, glowRimImg);
        }

        private static void CreateKeycapBadge(Transform parent, string keyText, Vector2 offset, Sprite keyBgSprite, TMP_FontAsset font)
        {
            var badge = CreateUIPanel($"Keycap_{keyText}", parent,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero);

            var rt = badge.GetComponent<RectTransform>();
            if (offset.x < -5f)
            {
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = offset;
            }
            else
            {
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(5f, -6f);
            }
            rt.sizeDelta = new Vector2(20f, 19f);

            var kImg = badge.AddComponent<Image>();
            if (keyBgSprite != null)
            {
                kImg.sprite = keyBgSprite;
                if (keyBgSprite.border != Vector4.zero) kImg.type = Image.Type.Sliced;
            }
            kImg.color = new Color(0.96f, 0.88f, 0.68f, 0.98f);
            kImg.raycastTarget = false;

            var txt = CreateTMPText("Key_Text", badge.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 1f), Vector2.zero,
                keyText, 11f, FontStyles.Bold, new Color(0.11f, 0.14f, 0.13f), font);
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;
        }

        private static (TextMeshProUGUI label, Image fillBar) CreateFloatingSectorPill(
            Transform parent, string rowKey, float yPos, Sprite iconSprite, Color medalColor,
            string defaultText, Color barColor, Color pillBg, Color trackBg,
            Sprite pillSprite, Sprite medalSprite, Sprite trackSprite, Sprite barFillSprite,
            TMP_FontAsset font, float dangerTickNormalized)
        {
            var rowGo = CreateUIPanel($"Pill_{rowKey}", parent,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, yPos), new Vector2(0f, 34f));

            AddFloatingPillSurface(rowGo, pillBg, pillSprite, Color.clear);

            // Left Icon Medallion
            var medalGo = CreateUIPanel("Icon_Medal", rowGo.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(5f, 0f), new Vector2(26f, 26f));
            var mImg = medalGo.AddComponent<Image>();
            mImg.sprite = medalSprite;
            mImg.preserveAspect = true;
            mImg.color = medalColor;
            mImg.raycastTarget = false;

            if (iconSprite != null)
            {
                var icGo = CreateUIPanel("Icon", medalGo.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(16f, 16f));
                var icImg = icGo.AddComponent<Image>();
                icImg.sprite = iconSprite;
                icImg.color = Color.white;
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;
            }

            // Sleek Horizontal Glossy Micro-Bar
            var trackGo = CreateUIPanel($"{rowKey}_Bar_Track", rowGo.transform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-9f, 0f), new Vector2(-104f, 11f));
            var trImg = trackGo.AddComponent<Image>();
            trImg.sprite = trackSprite;
            if (trackSprite != null && trackSprite.border != Vector4.zero) trImg.type = Image.Type.Sliced;
            trImg.color = trackBg;
            trImg.raycastTarget = false;

            var fillGo = CreateUIPanel($"{rowKey}_Bar_Fill", trackGo.transform,
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(-3f, -3f));
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = barFillSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 1f;
            fillImg.color = barColor;
            fillImg.raycastTarget = false;

            if (dangerTickNormalized > 0f && dangerTickNormalized < 1f)
            {
                var tickGo = CreateUIPanel("LossLimit_Tick", trackGo.transform,
                    new Vector2(dangerTickNormalized, 0.5f), new Vector2(dangerTickNormalized, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(2.5f, 14f));
                var tickImg = tickGo.AddComponent<Image>();
                tickImg.color = new Color(1.0f, 0.30f, 0.25f, 0.95f);
                tickImg.raycastTarget = false;
            }

            var lbl = CreateTMPText($"{rowKey}_Status_Text", rowGo.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-10f, 0f), new Vector2(64f, 22f),
                defaultText, 12.5f, FontStyles.Bold, new Color(0.96f, 0.98f, 0.94f), font);
            lbl.alignment = TextAlignmentOptions.Right;
            lbl.raycastTarget = false;

            return (lbl, fillImg);
        }

        private static TextMeshProUGUI CreateFloatingWildlifePill(
            Transform parent, float yPos, Sprite iconSprite, Color medalColor,
            string defaultText, Color pillBg, Sprite pillSprite, Sprite medalSprite, TMP_FontAsset font)
        {
            var rowGo = CreateUIPanel("Pill_Sanctuary", parent,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, yPos), new Vector2(0f, 34f));

            AddFloatingPillSurface(rowGo, pillBg, pillSprite, Color.clear);

            var medalGo = CreateUIPanel("Icon_Medal", rowGo.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(5f, 0f), new Vector2(26f, 26f));
            var mImg = medalGo.AddComponent<Image>();
            mImg.sprite = medalSprite;
            mImg.preserveAspect = true;
            mImg.color = medalColor;
            mImg.raycastTarget = false;

            if (iconSprite != null)
            {
                var icGo = CreateUIPanel("Icon", medalGo.transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(16f, 16f));
                var icImg = icGo.AddComponent<Image>();
                icImg.sprite = iconSprite;
                icImg.color = Color.white;
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;
            }

            var tagLbl = CreateTMPText("Tag_Text", rowGo.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(38f, 0f), new Vector2(64f, 20f),
                "Satwa", 12f, FontStyles.Bold, new Color(0.86f, 0.90f, 0.85f), font);
            tagLbl.alignment = TextAlignmentOptions.Left;
            tagLbl.raycastTarget = false;

            var statusLbl = CreateTMPText("Sanctuary_Status_Text", rowGo.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-10f, 0f), new Vector2(100f, 22f),
                defaultText, 12.5f, FontStyles.Bold, Color.white, font);
            statusLbl.alignment = TextAlignmentOptions.Right;
            statusLbl.raycastTarget = false;

            return statusLbl;
        }

        private static Button CreateStyledIconSquareButton(
            string name, Transform parent, Vector2 anchoredPos, Vector2 size, string labelText, float fontSize, Color bgColor, Sprite bgSprite, TMP_FontAsset font)
        {
            var go = CreateUIPanel(name, parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), anchoredPos, size);
            var (card, _) = AddFloatingPillSurface(go, bgColor, bgSprite, Color.clear, raycast: true);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = card;
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.22f, 1.18f, 1.10f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            btn.colors = colors;

            var txt = CreateTMPText("Label", go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), Vector2.zero, labelText, fontSize, FontStyles.Bold, new Color(0.98f, 0.96f, 0.90f), font);
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;
            return btn;
        }

        private static void CreateStyledUltimateSlot(Transform panelTransform, Vector2 anchoredPos, Vector2 size, Sprite whiteSq, Sprite squareSlotSprite, TMP_FontAsset tmpFont)
        {
            var ultObj = CreateUIPanel("Water_Ultimate_Slot", panelTransform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                anchoredPos, size);

            var shObj = CreateUIPanel("Drop_Shadow", ultObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(4f, 4f));
            var shImg = shObj.AddComponent<Image>();
            shImg.sprite = squareSlotSprite;
            if (squareSlotSprite != null && squareSlotSprite.border != Vector4.zero) shImg.type = Image.Type.Sliced;
            shImg.color = new Color(0.02f, 0.04f, 0.03f, 0.55f);
            shImg.raycastTarget = false;

            var readyGlowObj = CreateUIPanel("Ready_Glow", ultObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(8f, 8f));
            var readyGlowGraphic = readyGlowObj.AddComponent<Image>();
            readyGlowGraphic.sprite = squareSlotSprite;
            if (squareSlotSprite != null && squareSlotSprite.border != Vector4.zero) readyGlowGraphic.type = Image.Type.Sliced;
            readyGlowGraphic.color = new Color(0.32f, 0.92f, 1.0f, 1f);
            readyGlowGraphic.raycastTarget = false;
            readyGlowObj.SetActive(false);

            var faceObj = CreateUIPanel("Card_Face", ultObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var card = faceObj.AddComponent<Image>();
            card.sprite = squareSlotSprite;
            if (squareSlotSprite != null && squareSlotSprite.border != Vector4.zero) card.type = Image.Type.Sliced;
            card.color = new Color(0.10f, 0.17f, 0.22f, 0.96f);
            card.raycastTarget = true;

            var castBtn = ultObj.AddComponent<Button>();
            castBtn.targetGraphic = card;

            var iconObj = CreateUIPanel("Ult_Icon", ultObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 5f), new Vector2(38f, 38f));
            var iconImg = iconObj.AddComponent<Image>();
            iconImg.sprite = LoadSprite("Assets/_Project/Textures/UI/Buffs/icon_hydro_bomb.png");
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconImg.color = new Color(0.68f, 0.88f, 0.98f, 0.90f);

            var chargeOverlayObj = CreateUIPanel("Charge_Overlay", ultObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-4f, -4f));
            var chargeOverlayImg = chargeOverlayObj.AddComponent<Image>();
            chargeOverlayImg.sprite = whiteSq;
            chargeOverlayImg.type = Image.Type.Filled;
            chargeOverlayImg.fillMethod = Image.FillMethod.Radial360;
            chargeOverlayImg.fillOrigin = (int)Image.Origin360.Top;
            chargeOverlayImg.fillClockwise = false;
            chargeOverlayImg.raycastTarget = false;
            chargeOverlayImg.color = new Color(0.04f, 0.07f, 0.08f, 0.72f);

            CreateKeycapBadge(ultObj.transform, "Q", new Vector2(-1f, -1f), squareSlotSprite, tmpFont);

            var chargeTxt = CreateTMPText("Charge_Text", ultObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 5f), new Vector2(-8f, 18f),
                "0%", 12f, FontStyles.Bold, Color.white, tmpFont);
            chargeTxt.alignment = TextAlignmentOptions.Center;
            chargeTxt.raycastTarget = false;

            var ultUI = ultObj.AddComponent<UltimateSlotUI>();
            SetSerializedField(ultUI, "castButton", castBtn);
            SetSerializedField(ultUI, "chargeOverlay", chargeOverlayImg);
            SetSerializedField(ultUI, "iconImage", iconImg);
            SetSerializedField(ultUI, "readyGlow", readyGlowGraphic);
            SetSerializedField(ultUI, "chargeText", chargeTxt);
        }

        private static void BuildPlayerDiegeticMeters(Transform playerTransform)
        {
            var ringSprite = LoadSprite("Assets/_Project/Textures/UI/ring_white.png");
            if (ringSprite == null) return;

            var metersObj = new GameObject("Player_Diegetic_Meters_Canvas");
            Undo.RegisterCreatedObjectUndo(metersObj, "Create Player Diegetic Meters");

            var canvas = metersObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 15;

            var rt = metersObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(180f, 180f);
            rt.localScale = Vector3.one * 0.0115f;
            rt.rotation = Quaternion.Euler(90f, 0f, 0f);
            if (playerTransform != null)
            {
                rt.position = playerTransform.position + new Vector3(0f, 0.14f, 0f);
            }

            var cg = metersObj.AddComponent<CanvasGroup>();
            cg.interactable = false;
            cg.blocksRaycasts = false;

            // Left Semicircular Arc: Water Tank
            var waterTrack = CreateUIPanel("Water_Track_Arc", metersObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var wtImg = waterTrack.AddComponent<Image>();
            wtImg.sprite = ringSprite;
            wtImg.type = Image.Type.Filled;
            wtImg.fillMethod = Image.FillMethod.Radial360;
            wtImg.fillOrigin = (int)Image.Origin360.Bottom;
            wtImg.fillClockwise = true;
            wtImg.fillAmount = 0.43f;
            wtImg.color = new Color(0.05f, 0.08f, 0.08f, 0.25f);
            wtImg.raycastTarget = false;

            var waterFill = CreateUIPanel("Water_Fill_Arc", metersObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var wfImg = waterFill.AddComponent<Image>();
            wfImg.sprite = ringSprite;
            wfImg.type = Image.Type.Filled;
            wfImg.fillMethod = Image.FillMethod.Radial360;
            wfImg.fillOrigin = (int)Image.Origin360.Bottom;
            wfImg.fillClockwise = true;
            wfImg.fillAmount = 0.43f;
            wfImg.color = new Color(0.22f, 0.80f, 1.0f, 0.24f);
            wfImg.raycastTarget = false;

            // Right Semicircular Arc: Stamina
            var stamTrack = CreateUIPanel("Stamina_Track_Arc", metersObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var stImg = stamTrack.AddComponent<Image>();
            stImg.sprite = ringSprite;
            stImg.type = Image.Type.Filled;
            stImg.fillMethod = Image.FillMethod.Radial360;
            stImg.fillOrigin = (int)Image.Origin360.Bottom;
            stImg.fillClockwise = false;
            stImg.fillAmount = 0.43f;
            stImg.color = new Color(0.05f, 0.08f, 0.08f, 0f);
            stImg.raycastTarget = false;

            var stamFill = CreateUIPanel("Stamina_Fill_Arc", metersObj.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var sfImg = stamFill.AddComponent<Image>();
            sfImg.sprite = ringSprite;
            sfImg.type = Image.Type.Filled;
            sfImg.fillMethod = Image.FillMethod.Radial360;
            sfImg.fillOrigin = (int)Image.Origin360.Bottom;
            sfImg.fillClockwise = false;
            sfImg.fillAmount = 0.43f;
            sfImg.color = new Color(0.32f, 0.90f, 0.52f, 0f);
            sfImg.raycastTarget = false;

            var diegeticUI = metersObj.AddComponent<PlayerDiegeticMetersUI>();
            SetSerializedField(diegeticUI, "canvasGroup", cg);
            SetSerializedField(diegeticUI, "waterTrackArc", wtImg);
            SetSerializedField(diegeticUI, "waterFillArc", wfImg);
            SetSerializedField(diegeticUI, "staminaTrackArc", stImg);
            SetSerializedField(diegeticUI, "staminaFillArc", sfImg);
            SetSerializedField(diegeticUI, "playerTransform", playerTransform);
        }

        private static (RectTransform root, RectTransform arrow, TextMeshProUGUI label) CreateThreatPointer(
            string name, Transform parent, Sprite arrowSprite, Color tintColor, TMP_FontAsset tmpFont)
        {
            var rootObj = CreateUIPanel(name, parent,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(140f, 64f));

            var arrowObj = CreateUIPanel("Arrow", rootObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 18f), new Vector2(28f, 28f));
            var arrowImg = arrowObj.AddComponent<Image>();
            arrowImg.sprite = arrowSprite;
            arrowImg.color = tintColor;
            arrowImg.raycastTarget = false;

            var lbl = CreateTMPText("Label", rootObj.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -18f), new Vector2(160f, 34f),
                "BAHAYA!", 12f, FontStyles.Bold, tintColor, tmpFont);
            lbl.alignment = TextAlignmentOptions.Center;
            lbl.raycastTarget = false;

            rootObj.SetActive(false);
            return (rootObj.GetComponent<RectTransform>(), arrowObj.GetComponent<RectTransform>(), lbl);
        }
    }
}
