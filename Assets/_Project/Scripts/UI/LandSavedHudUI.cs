using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.UI
{
    /// <summary>
    /// Displays real-time Land Saved percentage in the HUD (GDD item 7).
    /// Polls FireGrid periodically to calculate unburned flammable cells.
    /// </summary>
    public class LandSavedHudUI : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private TextMeshProUGUI landSavedText;
        [SerializeField] private Image fillBarImage;

        [Header("Colors")]
        [SerializeField] private Color goodColor = new Color(0.2f, 0.9f, 0.4f, 1f);
        [SerializeField] private Color warningColor = new Color(1.0f, 0.85f, 0.2f, 1f);
        [SerializeField] private Color criticalColor = new Color(1.0f, 0.3f, 0.3f, 1f);

        [Header("Settings")]
        [SerializeField] private float pollInterval = 1.5f;

        private Coroutine _pollRoutine;

        private void OnEnable()
        {
            _pollRoutine = StartCoroutine(PollRoutine());
        }

        private void OnDisable()
        {
            if (_pollRoutine != null)
            {
                StopCoroutine(_pollRoutine);
                _pollRoutine = null;
            }
        }

        private IEnumerator PollRoutine()
        {
            while (true)
            {
                UpdateLandSaved();
                yield return new WaitForSeconds(pollInterval);
            }
        }

        private void UpdateLandSaved()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Grid == null)
            {
                SetDisplay(1.0f);
                return;
            }

            var grid = gm.Grid;
            int totalFlammable = 0;
            int scorched = 0;

            for (int x = 0; x < grid.Width; x++)
            {
                for (int z = 0; z < grid.Height; z++)
                {
                    if (grid.IsFlammable(x, z))
                    {
                        totalFlammable++;
                        if (grid.GetHeat(x, z) >= 1.0f)
                        {
                            scorched++;
                        }
                    }
                }
            }

            float percent = totalFlammable > 0 
                ? (float)(totalFlammable - scorched) / totalFlammable 
                : 1.0f;

            SetDisplay(Mathf.Clamp01(percent));
        }

        private void SetDisplay(float percent)
        {
            int pct = Mathf.RoundToInt(percent * 100f);

            Color col = percent >= 0.85f ? goodColor : (percent >= 0.60f ? warningColor : criticalColor);
            string hex = ColorUtility.ToHtmlStringRGB(col);

            if (landSavedText != null)
            {
                landSavedText.text = $"Lahan Selamat: <color=#{hex}><b>{pct}%</b></color>";
            }

            if (fillBarImage != null)
            {
                fillBarImage.fillAmount = percent;
                fillBarImage.color = col;
            }
        }
    }
}
