using System.Collections;
using UnityEngine;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Audio;
using ApiDiBawahTanah.Buffs;

namespace ApiDiBawahTanah.Player
{
    /// <summary>
    /// Controls the slow-charging Water Ultimate skill: "Bom Air Raksasa" [Q].
    /// Hybrid charge: slow passive gain + faster bonus when extinguishing embers/fires or digging trenches.
    /// Fires a fast parabolic water bomb to cursor (up to 10 cells) that detonates a 5x5 hydro blast.
    /// </summary>
    public class WaterUltimateController : MonoBehaviour
    {
        public static WaterUltimateController Instance { get; private set; }

        [SerializeField] private FireSimulator simulator;
        [SerializeField] private FireTuning tuning;

        public float CurrentCharge { get; private set; } = 0f;
        public float MaxCharge => tuning != null ? Mathf.Max(1f, tuning.waterUltimateMaxCharge) : 100f;
        public float ChargeNormalized => Mathf.Clamp01(CurrentCharge / MaxCharge);
        public bool IsReady => CurrentCharge >= MaxCharge - 0.01f && !_isDetonationInFlight;
        public bool IsInFlight => _isDetonationInFlight;

        private bool _isDetonationInFlight = false;
        private bool _suppressExtinguishCharge = false;
        private float _uiNotifyTimer = 0f;
        private float _lastNotifiedCharge = -1f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            ResolveReferences();
        }

        private void OnEnable()
        {
            GameEvents.OnLevelStarted += HandleLevelStarted;
            GameEvents.OnCellExtinguished += HandleCellExtinguished;
            GameEvents.OnTrenchCreated += HandleTrenchCreated;
        }

        private void OnDisable()
        {
            GameEvents.OnLevelStarted -= HandleLevelStarted;
            GameEvents.OnCellExtinguished -= HandleCellExtinguished;
            GameEvents.OnTrenchCreated -= HandleTrenchCreated;
        }

        private void Start()
        {
            ResolveReferences();
            NotifyCharge(force: true);
        }

        private void ResolveReferences()
        {
            if (simulator == null) simulator = Object.FindAnyObjectByType<FireSimulator>();
            if (tuning == null && simulator != null) tuning = simulator.Tuning;
            if (tuning == null && GameManager.Instance != null) tuning = GameManager.Instance.CurrentFireTuning;
        }

        private void HandleLevelStarted()
        {
            StopAllCoroutines();
            _isDetonationInFlight = false;
            _suppressExtinguishCharge = false;
            bool tutorialActive = TutorialDirector.Instance != null && TutorialDirector.Instance.IsTutorialActive;
            CurrentCharge = tutorialActive ? MaxCharge : 0f;
            ResolveReferences();
            NotifyCharge(force: true);
        }

        private void HandleCellExtinguished(GridCoord coord)
        {
            if (_suppressExtinguishCharge) return;
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;
            float bonus = tuning != null ? tuning.waterUltimateChargePerExtinguish : 3.5f;
            AddCharge(bonus);
        }

        private void HandleTrenchCreated(GridCoord coord)
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;
            float bonus = tuning != null ? tuning.waterUltimateChargePerTrench : 2.5f;
            AddCharge(bonus);
        }

        private void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsGameActive) return;
            if (CurrentCharge >= MaxCharge) return;

            float passiveRate = StatBuffs.Mod(BuffStat.UltimateChargeRate, tuning != null ? tuning.waterUltimatePassiveChargePerSec : 1.0f);
            CurrentCharge = Mathf.Min(MaxCharge, CurrentCharge + passiveRate * Time.deltaTime);

            _uiNotifyTimer += Time.deltaTime;
            if (_uiNotifyTimer >= 0.15f || CurrentCharge >= MaxCharge)
            {
                _uiNotifyTimer = 0f;
                NotifyCharge(force: false);
            }
        }

        public void AddCharge(float amount)
        {
            if (amount <= 0f) return;
            float scaledAmount = StatBuffs.Mod(BuffStat.UltimateChargeRate, amount);
            float prev = CurrentCharge;
            CurrentCharge = Mathf.Min(MaxCharge, CurrentCharge + scaledAmount);
            if (Mathf.Abs(CurrentCharge - prev) > 0.001f)
            {
                bool justReady = prev < MaxCharge - 0.01f && CurrentCharge >= MaxCharge - 0.01f;
                NotifyCharge(force: justReady);
                if (justReady)
                {
                    GameEvents.TriggerWaterUltimateReady();
                    GameEvents.TriggerWarningToast("Bom Air Raksasa SIAP! Tekan [Q] atau klik kanan untuk bidik 5x5!");
                }
            }
        }

        public void SetChargeNormalized(float normalized01)
        {
            CurrentCharge = Mathf.Clamp01(normalized01) * MaxCharge;
            _isDetonationInFlight = false;
            NotifyCharge(force: true);
        }

        public void DevFillCharge()
        {
            SetChargeNormalized(1f);
        }

        public GridCoord ComputeClampedImpactCoord(Vector3 rawAimWorld, bool hasValidAim, out Vector3 impactWorld, out int effectiveRadius)
        {
            ResolveReferences();
            int baseRadius = tuning != null ? Mathf.Max(1, tuning.waterUltimateRadiusCells) : 2;
            effectiveRadius = Mathf.Clamp(Mathf.RoundToInt(StatBuffs.Mod(BuffStat.UltimateRadiusBonus, baseRadius)), 1, 4);

            if (simulator == null || simulator.Grid == null)
            {
                impactWorld = rawAimWorld;
                return new GridCoord(0, 0);
            }

            var grid = simulator.Grid;
            float cellSize = tuning != null ? tuning.cellSize : MapLayoutData.CellSize;
            int maxRangeCells = tuning != null ? Mathf.Max(3, tuning.waterUltimateRangeCells) : 10;

            Vector3 playerPos = transform.position;
            Vector3 desiredWorld = (hasValidAim && rawAimWorld != Vector3.zero)
                ? rawAimWorld
                : (playerPos + transform.forward * (3.5f * cellSize));

            Vector3 delta = desiredWorld - playerPos;
            delta.y = 0f;
            float maxDistWorld = maxRangeCells * cellSize;
            if (delta.magnitude > maxDistWorld && delta.sqrMagnitude > 0.01f)
            {
                desiredWorld = playerPos + delta.normalized * maxDistWorld;
            }

            int gx = Mathf.Clamp(Mathf.RoundToInt(desiredWorld.x / cellSize), 0, grid.Width - 1);
            int gz = Mathf.Clamp(Mathf.RoundToInt(desiredWorld.z / cellSize), 0, grid.Height - 1);
            impactWorld = new Vector3(gx * cellSize, 0.08f, gz * cellSize);
            return new GridCoord(gx, gz);
        }

        public bool TryCastAtWorldPoint(Vector3 rawAimWorld, bool hasValidAim)
        {
            ResolveReferences();
            if (_isDetonationInFlight) return false;

            if (CurrentCharge < MaxCharge - 0.01f)
            {
                int pct = Mathf.FloorToInt(ChargeNormalized * 100f);
                GameEvents.TriggerActionFailed($"Bom Air belum siap ({pct}% / 100%)");
                return false;
            }

            if (simulator == null || simulator.Grid == null) return false;

            Vector3 playerPos = transform.position;
            GridCoord targetCoord = ComputeClampedImpactCoord(rawAimWorld, hasValidAim, out Vector3 impactWorld, out _);

            Vector3 faceDir = (impactWorld - playerPos);
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
            }

            CurrentCharge = 0f;
            NotifyCharge(force: true);

            float flightDuration = tuning != null ? Mathf.Clamp(tuning.waterUltimateFlightDuration, 0.15f, 1.0f) : 0.36f;
            Vector3 launchOrigin = playerPos + transform.forward * 0.55f + Vector3.up * 1.15f;

            StartCoroutine(LaunchAndDetonateRoutine(launchOrigin, impactWorld, targetCoord, flightDuration));
            return true;
        }

        private IEnumerator LaunchAndDetonateRoutine(Vector3 origin, Vector3 impactWorld, GridCoord targetCoord, float duration)
        {
            _isDetonationInFlight = true;
            GameEvents.TriggerWaterUltimateLaunched(origin, impactWorld, duration);
            AudioManager.Instance?.PlayHydroBombLaunchSFX();

            yield return new WaitForSeconds(duration);

            int baseRadius = tuning != null ? Mathf.Max(1, tuning.waterUltimateRadiusCells) : 2;
            int radius = Mathf.Clamp(Mathf.RoundToInt(StatBuffs.Mod(BuffStat.UltimateRadiusBonus, baseRadius)), 1, 4);
            int extinguishedCount = ApplyHydroDetonation(targetCoord, radius);

            GameEvents.TriggerWaterUltimateDetonated(impactWorld, radius);
            AudioManager.Instance?.PlayHydroBombDetonationSFX(impactWorld);
            CameraFollow.Instance?.AddTraumaAtPosition(impactWorld, 0.25f, 34f);

            if (extinguishedCount > 0)
            {
                GameEvents.TriggerWarningToast($"BOM AIR RAKSASA! {extinguishedCount} petak api langsung padam!");
            }

            _isDetonationInFlight = false;
        }

        private int ApplyHydroDetonation(GridCoord center, int radius)
        {
            if (simulator == null || simulator.Grid == null) return 0;
            var grid = simulator.Grid;

            float scorchedThresh = tuning != null ? tuning.scorchedThreshold : 1.0f;
            float smolderingThresh = tuning != null ? tuning.smolderingThreshold : 0.20f;
            float centerHeatDrop = tuning != null ? tuning.waterUltimateCenterHeatDrop : 1.25f;
            float edgeHeatDrop = tuning != null ? tuning.waterUltimateEdgeHeatDrop : 0.90f;
            float edgeMoistureAdd = tuning != null ? tuning.waterUltimateEdgeMoistureAdd : 0.75f;

            int extinguished = 0;
            _suppressExtinguishCharge = true;

            try
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    for (int dz = -radius; dz <= radius; dz++)
                    {
                        GridCoord c = new GridCoord(center.x + dx, center.z + dz);
                        if (!grid.IsValidCoord(c)) continue;

                        CellType ct = grid.GetCellType(c);
                        if (ct == CellType.Canal || ct == CellType.Bridge) continue;

                        int cheb = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
                        float heatDrop = cheb <= 1 ? centerHeatDrop : edgeHeatDrop;

                        float oldHeat = grid.GetHeat(c);
                        if (oldHeat >= scorchedThresh)
                        {
                            // Bom Air washes scorched crust cleanly (inner 3x3 instant cool wash, outer edge 45%) without farming extinguish count
                            float wash = (cheb <= 1) ? 1.0f : grid.AddScorchWashProgress(c.x, c.z, 0.45f);
                            GameEvents.TriggerCellDoused(c, 0.80f);
                            if (wash >= 1.0f)
                            {
                                grid.SetHeat(c, 0f);
                                grid.SetWasBurning(c.x, c.z, false);
                                GameEvents.TriggerScorchedWashedClean(c);
                            }
                        }
                        else if (oldHeat > 0f)
                        {
                            float newHeat = Mathf.Max(0f, oldHeat - heatDrop);
                            grid.SetHeat(c, newHeat);
                            if (newHeat < burningThreshFallback(tuning)) grid.SetWasBurning(c.x, c.z, false);

                            if (oldHeat >= smolderingThresh)
                            {
                                GameEvents.TriggerCellDoused(c, oldHeat);
                                if (newHeat < smolderingThresh)
                                {
                                    extinguished++;
                                    GameEvents.TriggerCellExtinguished(c);
                                }
                            }
                        }

                        float m = grid.GetMoisture(c);
                        float targetM = (cheb <= 1) ? 1.0f : Mathf.Min(1.0f, m + edgeMoistureAdd);
                        grid.SetMoisture(c, targetM);
                    }
                }
            }
            finally
            {
                _suppressExtinguishCharge = false;
            }

            return extinguished;
        }

        private static float burningThreshFallback(FireTuning t) => t != null ? t.burningThreshold : 0.70f;

        private void NotifyCharge(bool force)
        {
            if (force || Mathf.Abs(CurrentCharge - _lastNotifiedCharge) >= 0.4f || (CurrentCharge >= MaxCharge && _lastNotifiedCharge < MaxCharge))
            {
                _lastNotifiedCharge = CurrentCharge;
                GameEvents.TriggerWaterUltimateChargeChanged(CurrentCharge, MaxCharge);
            }
        }
    }
}
