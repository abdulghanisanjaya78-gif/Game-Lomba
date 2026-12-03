using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Audio;

namespace ApiDiBawahTanah.UI
{
    /// <summary>
    /// WebGL-friendly Settings modal (Master, BGM, SFX volume sliders, High/Fast WebGL Quality toggle, Reset Tutorial).
    /// Self-creates cleanly on HUD_Canvas so it works from both Main Menu and Pause Menu without scene edits.
    /// </summary>
    public class SettingsModalUI : MonoBehaviour
    {
        public static SettingsModalUI Instance { get; private set; }

        private const string PrefWebGLFastQuality = "Graphics_WebGLFastMode";

        private GameObject _panelRoot;
        private Slider _masterSlider;
        private Slider _bgmSlider;
        private Slider _sfxSlider;
        private TextMeshProUGUI _masterValTxt;
        private TextMeshProUGUI _bgmValTxt;
        private TextMeshProUGUI _sfxValTxt;
        private TextMeshProUGUI _qualityBtnTxt;
        private Image _qualityBtnImg;
        private TextMeshProUGUI _resetTutTxt;
        private bool _fastMode;

        public bool IsOpen => _panelRoot != null && _panelRoot.activeSelf;

        public static SettingsModalUI GetOrCreate()
        {
            if (Instance != null) return Instance;

            var existing = FindAnyObjectByType<SettingsModalUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var hudCanvas = GameObject.Find("HUD_Canvas");
            if (hudCanvas == null) return null;

            var ui = hudCanvas.AddComponent<SettingsModalUI>();
            ui.BuildOverlay(hudCanvas.transform);
            return ui;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            _fastMode = PlayerPrefs.GetInt(PrefWebGLFastQuality, 0) == 1;
            ApplyGraphicsMode(_fastMode, save: false);
        }

        public void ShowSettings()
        {
            if (_panelRoot == null)
            {
                var hudCanvas = GameObject.Find("HUD_Canvas");
                if (hudCanvas != null) BuildOverlay(hudCanvas.transform);
            }
            if (_panelRoot == null) return;

            SyncFromState();
            _panelRoot.transform.SetAsLastSibling();
            _panelRoot.SetActive(true);
        }

        public void HideSettings()
        {
            if (_panelRoot != null) _panelRoot.SetActive(false);
        }

        private void SyncFromState()
        {
            var am = AudioManager.Instance;
            if (am != null)
            {
                if (_masterSlider != null) _masterSlider.SetValueWithoutNotify(am.MasterVolume);
                if (_bgmSlider != null) _bgmSlider.SetValueWithoutNotify(am.BgmVolume);
                if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(am.SfxVolume);
                UpdatePctTexts(am.MasterVolume, am.BgmVolume, am.SfxVolume);
            }

            if (_qualityBtnTxt != null)
            {
                _qualityBtnTxt.text = _fastMode ? "Ringan (WebGL Cepat)" : "Tinggi (Visual Penuh)";
            }
            if (_qualityBtnImg != null)
            {
                _qualityBtnImg.color = _fastMode
                    ? new Color(0.24f, 0.56f, 0.84f, 1f)
                    : new Color(0.20f, 0.64f, 0.42f, 1f);
            }
        }

        private void UpdatePctTexts(float m, float b, float s)
        {
            if (_masterValTxt != null) _masterValTxt.text = $"{Mathf.RoundToInt(m * 100f)}%";
            if (_bgmValTxt != null) _bgmValTxt.text = $"{Mathf.RoundToInt(b * 100f)}%";
            if (_sfxValTxt != null) _sfxValTxt.text = $"{Mathf.RoundToInt(s * 100f)}%";
        }

        private void ApplyGraphicsMode(bool fastMode, bool save = true)
        {
            _fastMode = fastMode;
            if (save)
            {
                PlayerPrefs.SetInt(PrefWebGLFastQuality, _fastMode ? 1 : 0);
                PlayerPrefs.Save();
            }

            var volumes = FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i] != null) volumes[i].enabled = !_fastMode;
            }

            QualitySettings.shadows = _fastMode ? ShadowQuality.Disable : ShadowQuality.All;
        }

        private void BuildOverlay(Transform canvasTr)
        {
            if (_panelRoot != null) return;

            var reg = RuntimeAssetRegistry.Instance;
            TMP_FontAsset font = reg != null ? (reg.kalamBoldFont != null ? reg.kalamBoldFont : reg.kalamRegularFont) : null;
#if UNITY_EDITOR
            if (font == null) font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Font/Kalam-Bold SDF.asset");
#endif
            if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (font == null) font = TMP_Settings.defaultFontAsset;

            Sprite panelSprite = reg != null ? (reg.kenneyRectDepthFlat != null ? reg.kenneyRectDepthFlat : reg.panelGrey) : null;
            Sprite btnYellow = reg != null ? reg.btnYellowFlat : null;
            Sprite btnGrey = reg != null ? reg.btnGreyFlat : null;
            Sprite whiteSq = reg != null ? reg.whiteSquare : null;
            Sprite knobCircle = reg != null ? reg.circleWhite : null;
#if UNITY_EDITOR
            if (panelSprite == null) panelSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png");
            if (btnYellow == null) btnYellow = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png");
            if (btnGrey == null) btnGrey = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png");
            if (knobCircle == null) knobCircle = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/circle_white.png");
#endif
            if (whiteSq == null)
            {
                whiteSq = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f));
            }
            if (knobCircle == null) knobCircle = whiteSq;

            _panelRoot = MakePanel("Settings_Modal_Overlay", canvasTr, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.03f, 0.04f, 0.07f, 0.84f), null);

            var dialog = MakePanel("Settings_Dialog", _panelRoot.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(580f, 480f), new Color(0.11f, 0.14f, 0.21f, 0.98f), panelSprite);

            var topAccent = MakePanel("Accent_Top", dialog.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(-12f, 6f), new Color(0.28f, 0.88f, 1f, 0.95f), whiteSq);
            topAccent.GetComponent<Image>().raycastTarget = false;

            var title = MakeTMP("Title", dialog.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(480f, 38f), "PENGATURAN", 26f, FontStyles.Bold, new Color(0.35f, 0.90f, 1f), font);
            title.alignment = TextAlignmentOptions.Center;

            (_masterSlider, _masterValTxt) = CreateSliderRow(dialog.transform, "Volume Master", -88f, font, whiteSq, knobCircle, val =>
            {
                AudioManager.Instance?.SetMasterVolume(val);
                if (_masterValTxt != null) _masterValTxt.text = $"{Mathf.RoundToInt(val * 100f)}%";
            });

            (_bgmSlider, _bgmValTxt) = CreateSliderRow(dialog.transform, "Musik Latar (BGM)", -146f, font, whiteSq, knobCircle, val =>
            {
                AudioManager.Instance?.SetBgmVolume(val);
                if (_bgmValTxt != null) _bgmValTxt.text = $"{Mathf.RoundToInt(val * 100f)}%";
            });

            (_sfxSlider, _sfxValTxt) = CreateSliderRow(dialog.transform, "Efek Suara (SFX)", -204f, font, whiteSq, knobCircle, val =>
            {
                AudioManager.Instance?.SetSfxVolume(val);
                if (_sfxValTxt != null) _sfxValTxt.text = $"{Mathf.RoundToInt(val * 100f)}%";
            });

            // Graphics Quality Row (WebGL performance friendly)
            var qLbl = MakeTMP("Quality_Label", dialog.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(40f, -270f), new Vector2(190f, 30f), "Kualitas Grafis", 15f, FontStyles.Bold, Color.white, font);
            qLbl.alignment = TextAlignmentOptions.MidlineLeft;

            (_qualityBtnImg, _qualityBtnTxt) = MakeBtn("Quality_Toggle_Btn", dialog.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-40f, -270f), new Vector2(260f, 38f),
                "Tinggi (Visual Penuh)", 14f, btnGrey, new Color(0.20f, 0.64f, 0.42f, 1f), font, () =>
                {
                    ApplyGraphicsMode(!_fastMode, save: true);
                    SyncFromState();
                });

            // Reset Tutorial Button
            var (_, resetTxt) = MakeBtn("Reset_Tutorial_Btn", dialog.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -334f), new Vector2(360f, 38f),
                "Reset Tutorial Lapangan (Aktif Ulang)", 14f, btnGrey, new Color(0.32f, 0.36f, 0.46f, 1f), font, () =>
                {
                    PlayerPrefs.SetInt(TutorialDirector.PrefKeyCompleted, 0);
                    PlayerPrefs.Save();
                    if (_resetTutTxt != null) _resetTutTxt.text = "Tutorial direset! Aktif saat mulai misi.";
                });
            _resetTutTxt = resetTxt;

            // Close Button
            MakeBtn("Close_Settings_Btn", dialog.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 28f), new Vector2(200f, 46f),
                "Tutup", 17f, btnYellow, Color.white, font, HideSettings);

            _panelRoot.SetActive(false);
        }

        private static (Slider slider, TextMeshProUGUI valTxt) CreateSliderRow(
            Transform parent, string label, float yPos, TMP_FontAsset font, Sprite whiteSq, Sprite knobSprite, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var lbl = MakeTMP(label + "_Lbl", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(40f, yPos), new Vector2(180f, 28f), label, 15f, FontStyles.Bold, Color.white, font);
            lbl.alignment = TextAlignmentOptions.MidlineLeft;

            var sliderGo = new GameObject(label + "_Slider", typeof(RectTransform));
            sliderGo.transform.SetParent(parent, false);
            var srt = sliderGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 1f); srt.anchorMax = new Vector2(0f, 1f); srt.pivot = new Vector2(0f, 0.5f);
            srt.anchoredPosition = new Vector2(228f, yPos); srt.sizeDelta = new Vector2(226f, 24f);

            var bg = MakePanel("Bg", sliderGo.transform, new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.05f, 0.07f, 0.11f, 1f), whiteSq);
            bg.GetComponent<Image>().raycastTarget = false;

            var fillArea = MakePanel("FillArea", sliderGo.transform, new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Color.clear, null);
            var fill = MakePanel("Fill", fillArea.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.24f, 0.82f, 1f, 1f), whiteSq);

            var handleArea = MakePanel("HandleArea", sliderGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-12f, 0f), Color.clear, null);
            var handle = MakePanel("Handle", handleArea.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(22f, 22f), new Color(1f, 0.86f, 0.25f, 1f), knobSprite);

            var slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            slider.onValueChanged.AddListener(onChanged);

            var valTxt = MakeTMP(label + "_Val", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-40f, yPos), new Vector2(56f, 28f), "100%", 14f, FontStyles.Bold, new Color(0.85f, 0.94f, 1f), font);
            valTxt.alignment = TextAlignmentOptions.MidlineRight;

            return (slider, valTxt);
        }

        private static GameObject MakePanel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot,
            Vector2 pos, Vector2 size, Color col, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            if (col.a > 0f || sprite != null)
            {
                var img = go.AddComponent<Image>();
                if (sprite != null)
                {
                    img.sprite = sprite;
                    if (sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
                }
                img.color = col;
            }
            return go;
        }

        private static TextMeshProUGUI MakeTMP(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot,
            Vector2 pos, Vector2 size, string text, float fontSize, FontStyles style, Color col, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.raycastTarget = false;
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static (Image img, TextMeshProUGUI txt) MakeBtn(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot,
            Vector2 pos, Vector2 size, string text, float fontSize, Sprite sprite, Color col, TMP_FontAsset font, UnityEngine.Events.UnityAction onClick)
        {
            var go = MakePanel(name, parent, aMin, aMax, pivot, pos, size, col, sprite);
            var img = go.GetComponent<Image>();
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            var lbl = MakeTMP("Label", go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-12f, -4f), text, fontSize, FontStyles.Bold, Color.white, font);
            lbl.alignment = TextAlignmentOptions.Center;
            return (img, lbl);
        }
    }
}
