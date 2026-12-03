using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Buffs
{
    /// <summary>
    /// Compact top-left chip row showing acquired permanent cards and timed item countdowns.
    /// </summary>
    public class ActiveBuffsHUD : MonoBehaviour
    {
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Sprite borderSprite;
        [SerializeField] private Sprite fillSprite;
        [SerializeField] private TMP_FontAsset tmpFont;

        private RectTransform _containerRt;
        private readonly List<ChipEntry> _entries = new List<ChipEntry>();

        private class ChipEntry
        {
            public GameObject go;
            public BuffManager.ActiveTimedItem timedRef;
            public Image timerFill;
            public TextMeshProUGUI timerText;
            public int lastDisplayedSeconds = -1;
        }

        private void Awake()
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
                if (panelSprite == null) panelSprite = reg.kenneyRectDepthFlat != null ? reg.kenneyRectDepthFlat : (reg.fantasyPanelBg != null ? reg.fantasyPanelBg : reg.panelGrey);
                if (fillSprite == null) fillSprite = reg.kenneyBarGlossWhite != null ? reg.kenneyBarGlossWhite : reg.whiteSquare;
            }
#if UNITY_EDITOR
            if (tmpFont == null)
                tmpFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Font/Kalam-Bold SDF.asset");
            if (panelSprite == null)
                panelSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png");
            if (fillSprite == null)
                fillSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_gloss.png");
#endif
            CreateContainer();
        }

        private void OnEnable()
        {
            GameEvents.OnBuffsChanged += Rebuild;
            GameEvents.OnLevelStarted += Rebuild;
        }

        private void OnDisable()
        {
            GameEvents.OnBuffsChanged -= Rebuild;
            GameEvents.OnLevelStarted -= Rebuild;
        }

        private void CreateContainer()
        {
            var go = new GameObject("Active_Buffs_HUD", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _containerRt = go.GetComponent<RectTransform>();
            _containerRt.anchorMin = new Vector2(0f, 1f);
            _containerRt.anchorMax = new Vector2(0f, 1f);
            _containerRt.pivot = new Vector2(0f, 1f);
            _containerRt.anchoredPosition = new Vector2(24f, -186f);
            _containerRt.sizeDelta = new Vector2(226f, 320f);

            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;
        }

        public void Rebuild()
        {
            if (_containerRt == null) return;

            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].go != null) Destroy(_entries[i].go);
            }
            _entries.Clear();

            var bm = BuffManager.Instance;
            if (bm == null) return;

            // Active Timed Items first (most urgent visibility; Draft milestone now lives cleanly in Sector Card)
            for (int i = 0; i < bm.ActiveItems.Count; i++)
            {
                var itemEntry = bm.ActiveItems[i];
                if (itemEntry.data == null) continue;
                CreateTimedChip(itemEntry);
            }

            // Permanent Drafted Cards
            for (int i = 0; i < bm.ActiveCards.Count; i++)
            {
                var card = bm.ActiveCards[i];
                if (card == null) continue;
                CreateCardChip(card);
            }
        }

        private void CreateCardChip(BuffCardData card)
        {
            var chip = CreateBaseChip(card.shortLabel, card.icon, card.accentColor, false);
            _entries.Add(new ChipEntry { go = chip.root });
        }

        private void CreateDraftProgressChip(int count, int target)
        {
            Color gold = new Color(1f, 0.84f, 0.28f, 1f);
            var chip = CreateBaseChip($"Kartu: {count}/{target} Api Padam", null, gold, false);
            chip.label.fontSize = 12f;
            chip.label.color = new Color(1f, 0.92f, 0.65f, 1f);

            // Thin progress bar along bottom edge
            if (fillSprite != null)
            {
                var bgBar = new GameObject("Prog_Bg", typeof(RectTransform));
                bgBar.transform.SetParent(chip.root.transform, false);
                var bRt = bgBar.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0f, 0f);
                bRt.anchorMax = new Vector2(1f, 0f);
                bRt.pivot = new Vector2(0.5f, 0f);
                bRt.anchoredPosition = new Vector2(2f, 1f);
                bRt.sizeDelta = new Vector2(-10f, 3f);
                var bImg = bgBar.AddComponent<Image>();
                bImg.sprite = fillSprite;
                bImg.color = new Color(1f, 1f, 1f, 0.14f);
                bImg.raycastTarget = false;

                var fillBar = new GameObject("Prog_Fill", typeof(RectTransform));
                fillBar.transform.SetParent(bgBar.transform, false);
                var fRt = fillBar.GetComponent<RectTransform>();
                fRt.anchorMin = Vector2.zero;
                fRt.anchorMax = Vector2.one;
                fRt.offsetMin = Vector2.zero;
                fRt.offsetMax = Vector2.zero;
                var fImg = fillBar.AddComponent<Image>();
                fImg.sprite = fillSprite;
                fImg.type = Image.Type.Filled;
                fImg.fillMethod = Image.FillMethod.Horizontal;
                fImg.fillAmount = Mathf.Clamp01((float)count / Mathf.Max(1, target));
                fImg.color = gold;
                fImg.raycastTarget = false;
            }

            _entries.Add(new ChipEntry { go = chip.root });
        }

        private void CreateTimedChip(BuffManager.ActiveTimedItem timed)
        {
            var d = timed.data;
            var chip = CreateBaseChip(d.shortLabel, d.icon, d.accentColor, true);

            // Timer readout on right
            var tGo = new GameObject("Timer_Txt", typeof(RectTransform));
            tGo.transform.SetParent(chip.root.transform, false);
            var tRt = tGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(1f, 0.5f);
            tRt.anchorMax = new Vector2(1f, 0.5f);
            tRt.pivot = new Vector2(1f, 0.5f);
            tRt.anchoredPosition = new Vector2(-8f, 1f);
            tRt.sizeDelta = new Vector2(46f, 22f);
            var tTmp = tGo.AddComponent<TextMeshProUGUI>();
            if (tmpFont != null) tTmp.font = tmpFont;
            tTmp.fontSize = 13f;
            tTmp.fontStyle = FontStyles.Bold;
            tTmp.color = new Color(1f, 0.94f, 0.65f);
            tTmp.alignment = TextAlignmentOptions.Right;
            int initialSeconds = Mathf.CeilToInt(Mathf.Max(0f, timed.remainingTime));
            tTmp.text = $"{initialSeconds}s";
            tTmp.raycastTarget = false;

            // Bottom progress fill
            var barGo = new GameObject("Timer_Bar", typeof(RectTransform));
            barGo.transform.SetParent(chip.root.transform, false);
            var bRt = barGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(1f, 0f);
            bRt.pivot = new Vector2(0.5f, 0f);
            bRt.anchoredPosition = Vector2.zero;
            bRt.sizeDelta = new Vector2(-6f, 4f);
            var barImg = barGo.AddComponent<Image>();
            if (fillSprite != null) barImg.sprite = fillSprite;
            barImg.type = Image.Type.Filled;
            barImg.fillMethod = Image.FillMethod.Horizontal;
            barImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            barImg.fillAmount = timed.duration > 0f ? Mathf.Clamp01(timed.remainingTime / timed.duration) : 1f;
            barImg.color = d.accentColor;
            barImg.raycastTarget = false;

            _entries.Add(new ChipEntry
            {
                go = chip.root,
                timedRef = timed,
                timerFill = barImg,
                timerText = tTmp,
                lastDisplayedSeconds = initialSeconds
            });
        }

        private (GameObject root, TextMeshProUGUI label) CreateBaseChip(string text, Sprite icon, Color accent, bool isTimed)
        {
            var go = new GameObject($"BuffChip_{text}", typeof(RectTransform));
            go.transform.SetParent(_containerRt, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(216f, isTimed ? 36f : 30f);

            var bgImg = go.AddComponent<Image>();
            if (panelSprite != null)
            {
                bgImg.sprite = panelSprite;
                if (panelSprite.border != Vector4.zero) bgImg.type = Image.Type.Sliced;
            }
            bgImg.color = new Color(0.09f, 0.13f, 0.12f, 0.92f);
            bgImg.raycastTarget = false;

            // Left color bar
            var stripeGo = new GameObject("Accent", typeof(RectTransform));
            stripeGo.transform.SetParent(go.transform, false);
            var sRt = stripeGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 0.5f);
            sRt.anchoredPosition = Vector2.zero;
            sRt.sizeDelta = new Vector2(5f, 0f);
            var sImg = stripeGo.AddComponent<Image>();
            sImg.color = accent;
            sImg.raycastTarget = false;

            // Icon
            if (icon != null)
            {
                var icGo = new GameObject("Icon", typeof(RectTransform));
                icGo.transform.SetParent(go.transform, false);
                var icRt = icGo.GetComponent<RectTransform>();
                icRt.anchorMin = new Vector2(0f, 0.5f);
                icRt.anchorMax = new Vector2(0f, 0.5f);
                icRt.pivot = new Vector2(0f, 0.5f);
                icRt.anchoredPosition = new Vector2(10f, isTimed ? 1f : 0f);
                icRt.sizeDelta = new Vector2(20f, 20f);
                var icImg = icGo.AddComponent<Image>();
                icImg.sprite = icon;
                icImg.preserveAspect = true;
                icImg.color = Color.Lerp(Color.white, accent, 0.25f);
                icImg.raycastTarget = false;
            }

            // Label
            var lblGo = new GameObject("Label", typeof(RectTransform));
            lblGo.transform.SetParent(go.transform, false);
            var lRt = lblGo.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 0.5f);
            lRt.anchorMax = new Vector2(1f, 0.5f);
            lRt.pivot = new Vector2(0f, 0.5f);
            float leftOffset = icon != null ? 36f : 12f;
            lRt.anchoredPosition = new Vector2(leftOffset, isTimed ? 1f : 0f);
            lRt.sizeDelta = new Vector2(isTimed ? -(leftOffset + 48f) : -(leftOffset + 8f), 24f);
            var tmp = lblGo.AddComponent<TextMeshProUGUI>();
            if (tmpFont != null) tmp.font = tmpFont;
            tmp.text = text;
            tmp.fontSize = 13f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Left;
            tmp.raycastTarget = false;

            return (go, tmp);
        }

        private void Update()
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                var e = _entries[i];
                if (e.timedRef == null) continue;
                if (e.timerFill != null && e.timedRef.duration > 0f)
                {
                    e.timerFill.fillAmount = Mathf.Clamp01(e.timedRef.remainingTime / e.timedRef.duration);
                }
                if (e.timerText != null)
                {
                    int secs = Mathf.CeilToInt(Mathf.Max(0f, e.timedRef.remainingTime));
                    if (secs != e.lastDisplayedSeconds)
                    {
                        e.lastDisplayedSeconds = secs;
                        e.timerText.text = $"{secs}s";
                    }
                }
            }
        }
    }
}
