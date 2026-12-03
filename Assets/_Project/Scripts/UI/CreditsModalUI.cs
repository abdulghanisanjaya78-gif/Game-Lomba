using UnityEngine;
using UnityEngine.UI;

namespace ApiDiBawahTanah.UI
{
    public class CreditsModalUI : MonoBehaviour
    {
        public static CreditsModalUI Instance { get; private set; }

        [Header("Modal Root")]
        [SerializeField] private GameObject creditsPanel;

        [Header("Buttons")]
        [SerializeField] private Button closeButton;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (creditsPanel != null) creditsPanel.SetActive(false);
            if (closeButton != null) closeButton.onClick.AddListener(HideCredits);
        }

        public void ShowCredits()
        {
            if (creditsPanel != null)
            {
                creditsPanel.transform.SetAsLastSibling();
                creditsPanel.SetActive(true);
            }
        }

        public void HideCredits()
        {
            if (creditsPanel != null) creditsPanel.SetActive(false);
        }
    }
}
