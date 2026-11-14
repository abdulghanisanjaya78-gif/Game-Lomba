using UnityEngine;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.UI
{
    public class HUDManager : MonoBehaviour
    {
        public static HUDManager Instance { get; private set; }

        [Header("Sub-Systems")]
        [SerializeField] private ToolSelectorUI toolSelector;
        [SerializeField] private WaterGaugeUI waterGauge;
        [SerializeField] private MissionTimerUI missionTimer;
        [SerializeField] private FloatingToastUI floatingToast;
        [SerializeField] private ActionCastBarUI castBar;

        public ToolSelectorUI ToolSelector => toolSelector;
        public WaterGaugeUI WaterGauge => waterGauge;
        public MissionTimerUI MissionTimer => missionTimer;
        public FloatingToastUI FloatingToast => floatingToast;
        public ActionCastBarUI CastBar => castBar;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            FindSubSystemsIfMissing();
        }

        private void FindSubSystemsIfMissing()
        {
            if (toolSelector == null) toolSelector = GetComponentInChildren<ToolSelectorUI>(true);
            if (waterGauge == null) waterGauge = GetComponentInChildren<WaterGaugeUI>(true);
            if (missionTimer == null) missionTimer = GetComponentInChildren<MissionTimerUI>(true);
            if (floatingToast == null) floatingToast = GetComponentInChildren<FloatingToastUI>(true);
            if (castBar == null) castBar = Object.FindAnyObjectByType<ActionCastBarUI>(FindObjectsInactive.Include);
        }
    }
}
