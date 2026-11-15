using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace ApiDiBawahTanah.UI
{
    public class TutorialModalUI : MonoBehaviour
    {
        public static TutorialModalUI Instance { get; private set; }

        [Header("Modal Root")]
        [SerializeField] private GameObject tutorialPanel;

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

            if (tutorialPanel != null) tutorialPanel.SetActive(false);
            if (closeButton != null) closeButton.onClick.AddListener(HideTutorial);
        }

        public void ShowTutorial()
        {
            if (tutorialPanel != null)
            {
                tutorialPanel.SetActive(true);
            }
        }

        public void HideTutorial()
        {
            if (tutorialPanel != null)
            {
                tutorialPanel.SetActive(false);
            }
        }
    }
}
