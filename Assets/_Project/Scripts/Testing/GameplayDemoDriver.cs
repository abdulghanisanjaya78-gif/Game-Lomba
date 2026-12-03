#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using ApiDiBawahTanah.Buffs;
using ApiDiBawahTanah.Companion;
using ApiDiBawahTanah.Core;
using ApiDiBawahTanah.Fire;
using ApiDiBawahTanah.Grid;
using ApiDiBawahTanah.Player;
using Cutscenes;

namespace ApiDiBawahTanah.Testing
{
    /// <summary>
    /// Editor-only scripted showcase driver for recording clean, repeatable 60fps promo/submission footage.
    /// Completely excluded from player builds via #if UNITY_EDITOR and can be removed cleanly anytime.
    /// </summary>
    public class GameplayDemoDriver : MonoBehaviour
    {
        public enum DemoMode
        {
            MainMenuAndGameplay,
            EndingDefeatVillage,
            EndingDefeatForest,
            EndingVictory
        }

        public static GameplayDemoDriver Instance { get; private set; }
        public static Action OnClipFinished;
        public static DemoMode ActiveMode = DemoMode.MainMenuAndGameplay;
        public static bool AutoRunRequested = false;

        private const float CellSize = 2.0f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            if (AutoRunRequested)
            {
                AutoRunRequested = false;
                StartCoroutine(RunSequenceRoutine(ActiveMode));
            }
        }

        private IEnumerator RunSequenceRoutine(DemoMode mode)
        {
            HideDevOverlays();

            if (mode == DemoMode.MainMenuAndGameplay)
            {
                yield return RunMainMenuAndGameplayRoutine();
            }
            else
            {
                yield return RunEndingClipRoutine(mode);
            }

            OnClipFinished?.Invoke();
        }

        private IEnumerator RunMainMenuAndGameplayRoutine()
        {
            // Ensure SampleScene plays the atmospheric Intro Cutscene and suppresses first-time tutorial popups
            PlayerPrefs.SetInt(IntroCutsceneDirector.PrefKeyIntroPlayed, 0);
            PlayerPrefs.SetInt(TutorialDirector.PrefKeyCompleted, 1);
            PlayerPrefs.Save();

            // Wait for MainMenu scene & hold cleanly on Title Screen, then swoop into Main Menu buttons
            while (SceneManager.GetActiveScene().name != "MainMenu")
                yield return null;

            yield return new WaitForSecondsRealtime(1.8f);

            var titleTrans = FindAnyObjectByType<TitleToMainMenuTransition>();
            if (titleTrans != null)
            {
                titleTrans.TriggerTransition();
                float waitTrans = 0f;
                while (!titleTrans.HasCompletedTransition && waitTrans < 3.0f)
                {
                    waitTrans += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            yield return new WaitForSecondsRealtime(1.8f);

            var menuMgr = FindAnyObjectByType<MainMenuManager>();
            if (menuMgr != null)
            {
                menuMgr.StartGame();
            }
            else
            {
                SceneManager.LoadScene("SampleScene");
            }

            // Wait for SampleScene load
            while (SceneManager.GetActiveScene().name != "SampleScene")
                yield return null;

            yield return new WaitForSecondsRealtime(0.15f);
            HideDevOverlays();
            TutorialDirector.Instance?.SkipTutorial();

            // Let atmospheric dusk Intro Cutscene play through Shots 1-2 (~5.4s), then smooth skip crossfade
            yield return new WaitForSecondsRealtime(5.4f);
            if (IntroCutsceneDirector.Instance != null)
            {
                IntroCutsceneDirector.Instance.RequestSkipWithFade();
            }

            while (CutsceneState.IsActive)
                yield return null;

            // Brief beat after dawn fade-in so bright gameplay HUD & diorama settle
            yield return new WaitForSecondsRealtime(1.1f);
            TutorialDirector.Instance?.SkipTutorial();

            var gm = GameManager.Instance;
            var player = FindAnyObjectByType<PlayerController>();
            var tools = FindAnyObjectByType<ToolController>();
            var dog = DogCompanion.Instance;
            var grid = gm != null ? gm.Grid : null;

            if (gm == null || player == null || tools == null || grid == null)
            {
                yield return new WaitForSecondsRealtime(4.0f);
                yield break;
            }

            player.ExternalBotControl = true;
            player.DevInfiniteStamina = true;

            // Find clean walkable peat cells near the central bridge/battlefield
            GridCoord heroCoord = new GridCoord(
                Mathf.RoundToInt(player.transform.position.x / CellSize),
                Mathf.RoundToInt(player.transform.position.z / CellSize)
            );

            List<GridCoord> fireCluster = FindWalkableCellsNear(grid, heroCoord, 3, 7, 4);
            if (fireCluster.Count > 0)
            {
                // Ignite embers & visible flames so K-9 & Hose have vivid action
                grid.SetHeat(fireCluster[0], 0.90f);
                if (fireCluster.Count > 1) grid.SetHeat(fireCluster[1], 0.86f);
                if (fireCluster.Count > 2) grid.SetHeat(fireCluster[2], 0.55f);
                if (fireCluster.Count > 3) grid.SetHeat(fireCluster[3], 0.50f);
            }

            // BEAT 1: Sprint toward ember cluster & call K-9 [F]
            Vector3 clusterCenter = fireCluster.Count > 0
                ? CoordToWorld(fireCluster[0], player.transform.position.y)
                : player.transform.position + new Vector3(6f, 0f, 3f);

            yield return MovePlayerToward(player, clusterCenter, stopDist: 4.5f, sprint: true, maxTime: 3.0f);

            if (dog != null)
            {
                dog.DevResetCooldown();
                dog.CallDog();
            }
            // Hold briefly as K-9 runs over, barks, and drops glowing golden detection area
            yield return HoldAim(player, clusterCenter, duration: 2.6f);

            // BEAT 2: Spray water hose [1] with steam & extinguish fire
            tools.SelectTool(ToolController.ToolType.Water);
            foreach (var c in fireCluster)
            {
                if (grid.GetHeat(c) < 0.25f) continue;
                Vector3 targetW = CoordToWorld(c, player.transform.position.y);
                yield return MovePlayerToward(player, targetW, stopDist: 2.6f, sprint: false, maxTime: 2.0f);
                yield return SprayAtTarget(player, tools, grid, c, targetW, duration: 2.2f);
            }
            tools.StopSpraying();

            // Walk right up to nearest Canal edge to showcase water refill
            GridCoord canalNeighbor = FindNearestCanalWalkableSpot(grid, new GridCoord(
                Mathf.RoundToInt(player.transform.position.x / CellSize),
                Mathf.RoundToInt(player.transform.position.z / CellSize)
            ));
            Vector3 canalSpotWorld = CoordToWorld(canalNeighbor, player.transform.position.y);
            yield return MovePlayerToward(player, canalSpotWorld, stopDist: 0.6f, sprint: true, maxTime: 3.0f);
            yield return HoldAim(player, canalSpotWorld + Vector3.left * 2f, duration: 2.2f);

            // BEAT 3: Dig 2 adjacent trench firebreaks [2]
            tools.SelectTool(ToolController.ToolType.Trench);
            tools.DevRefillTrenches();
            tools.DevInstantDig = false;
            var trenchSpots = FindWalkableCellsNear(grid, new GridCoord(
                Mathf.RoundToInt(player.transform.position.x / CellSize),
                Mathf.RoundToInt(player.transform.position.z / CellSize)
            ), 1, 3, 2);
            foreach (var tc in trenchSpots)
            {
                Vector3 tw = CoordToWorld(tc, player.transform.position.y);
                yield return MovePlayerToward(player, tw, stopDist: 2.4f, sprint: false, maxTime: 1.5f);
                player.ApplyBotMovement(Vector3.zero, false, tw, false, Time.deltaTime);
                tools.TryUseTool(tc, grid, player.transform.position, CellSize);
                float waitDig = 0f;
                while (tools.IsActionInProgress && waitDig < 2.2f)
                {
                    waitDig += Time.deltaTime;
                    player.ApplyBotMovement(Vector3.zero, false, tw, false, Time.deltaTime);
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(0.35f);
            }

            // BEAT 4: Tactical Buff Card Draft showcase
            var draft = CardDraftDirector.Instance;
            if (draft != null)
            {
                draft.DebugOpenDraft();
                yield return new WaitForSecondsRealtime(2.6f);
                if (draft.IsDraftActive) draft.PickCard(0);
                yield return new WaitForSecondsRealtime(0.7f);
            }

            // BEAT 5: Dramatic 3x3 blaze cleared by Hydro Bomb [Q]
            GridCoord curCoord = new GridCoord(
                Mathf.RoundToInt(player.transform.position.x / CellSize),
                Mathf.RoundToInt(player.transform.position.z / CellSize)
            );
            var bombTargets = FindWalkableCellsNear(grid, curCoord, 3, 5, 5);
            if (bombTargets.Count > 0)
            {
                foreach (var bc in bombTargets) grid.SetHeat(bc, 0.94f);
                Vector3 bombCenter = CoordToWorld(bombTargets[0], player.transform.position.y);
                yield return HoldAim(player, bombCenter, duration: 1.4f);

                var ult = WaterUltimateController.Instance;
                if (ult != null)
                {
                    ult.DevFillCharge();
                    ult.TryCastAtWorldPoint(bombCenter, true);
                }
                yield return HoldAim(player, bombCenter, duration: 4.2f);
            }
            else
            {
                yield return new WaitForSecondsRealtime(3.0f);
            }

            player.ExternalBotControl = false;
        }

        private IEnumerator RunEndingClipRoutine(DemoMode mode)
        {
            PlayerPrefs.SetInt(IntroCutsceneDirector.PrefKeyIntroPlayed, 1);
            PlayerPrefs.SetInt(TutorialDirector.PrefKeyCompleted, 1);
            PlayerPrefs.Save();

            if (SceneManager.GetActiveScene().name != "SampleScene")
            {
                SceneManager.LoadScene("SampleScene");
            }
            while (SceneManager.GetActiveScene().name != "SampleScene")
                yield return null;

            yield return new WaitForSecondsRealtime(0.25f);
            HideDevOverlays();
            TutorialDirector.Instance?.SkipTutorial();

            // Wait a crisp beat for daylight scene & audio stabilization
            yield return new WaitForSecondsRealtime(1.1f);

            var gm = GameManager.Instance;
            if (gm == null)
            {
                yield return new WaitForSecondsRealtime(4.0f);
                yield break;
            }

            if (mode == DemoMode.EndingVictory && gm.Grid != null)
            {
                // Spawn a few glowing embers near center so rain storm dramatically douses them
                for (int x = 24; x <= 28; x++)
                    for (int z = 25; z <= 28; z++)
                        if (gm.Grid.IsValidCoord(x, z) && gm.Grid.GetCellType(x, z) != CellType.Canal)
                            gm.Grid.SetHeat(x, z, 0.85f);
                yield return new WaitForSecondsRealtime(0.4f);
                gm.TriggerWin();
                yield return new WaitForSecondsRealtime(12.2f);
            }
            else if (mode == DemoMode.EndingDefeatVillage)
            {
                gm.TriggerLose("Desa runtuh! Api melalap habis pemukiman warga.");
                yield return new WaitForSecondsRealtime(11.2f);
            }
            else if (mode == DemoMode.EndingDefeatForest)
            {
                gm.TriggerLose("Hutan habitat hilang! Lebih dari 70% satwa mati.");
                yield return new WaitForSecondsRealtime(11.2f);
            }
        }

        private static IEnumerator MovePlayerToward(PlayerController player, Vector3 target, float stopDist, bool sprint, float maxTime)
        {
            float elapsed = 0f;
            while (elapsed < maxTime)
            {
                Vector3 diff = target - player.transform.position;
                diff.y = 0f;
                if (diff.magnitude <= stopDist) break;
                player.ApplyBotMovement(diff.normalized, sprint, target, false, Time.deltaTime);
                elapsed += Time.deltaTime;
                yield return null;
            }
            player.ApplyBotMovement(Vector3.zero, false, target, false, Time.deltaTime);
        }

        private static IEnumerator HoldAim(PlayerController player, Vector3 aimTarget, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                player.ApplyBotMovement(Vector3.zero, false, aimTarget, false, Time.deltaTime);
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        private static IEnumerator SprayAtTarget(PlayerController player, ToolController tools, FireGrid grid, GridCoord coord, Vector3 targetWorld, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                player.ApplyBotMovement(Vector3.zero, false, targetWorld, true, Time.deltaTime);
                tools.TrySprayHose(coord, grid, player.transform.position, CellSize, Time.deltaTime, targetWorld);
                elapsed += Time.deltaTime;
                yield return null;
            }
            tools.StopSpraying();
        }

        private static Vector3 CoordToWorld(GridCoord c, float y) => new Vector3(c.x * CellSize, y, c.z * CellSize);

        private static List<GridCoord> FindWalkableCellsNear(FireGrid grid, GridCoord origin, int minR, int maxR, int maxCount)
        {
            var result = new List<GridCoord>();
            for (int r = minR; r <= maxR && result.Count < maxCount; r++)
            {
                for (int dx = -r; dx <= r && result.Count < maxCount; dx++)
                {
                    for (int dz = -r; dz <= r && result.Count < maxCount; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                        var c = new GridCoord(origin.x + dx, origin.z + dz);
                        if (!grid.IsValidCoord(c)) continue;
                        var t = grid.GetCellType(c);
                        if (t == CellType.Ground || t == CellType.Forest)
                        {
                            result.Add(c);
                        }
                    }
                }
            }
            return result;
        }

        private static GridCoord FindNearestCanalWalkableSpot(FireGrid grid, GridCoord origin)
        {
            GridCoord best = origin;
            float bestDist = float.MaxValue;
            for (int x = 1; x < grid.Width - 1; x++)
            {
                for (int z = 1; z < grid.Height - 1; z++)
                {
                    var c = new GridCoord(x, z);
                    var t = grid.GetCellType(c);
                    if (t != CellType.Ground) continue;
                    bool adjCanal =
                        grid.GetCellType(x + 1, z) == CellType.Canal ||
                        grid.GetCellType(x - 1, z) == CellType.Canal ||
                        grid.GetCellType(x, z + 1) == CellType.Canal ||
                        grid.GetCellType(x, z - 1) == CellType.Canal;
                    if (!adjCanal) continue;
                    float d = (x - origin.x) * (x - origin.x) + (z - origin.z) * (z - origin.z);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = c;
                    }
                }
            }
            return best;
        }

        private static void HideDevOverlays()
        {
            if (DevToolsOverlay.Instance != null)
            {
                DevToolsOverlay.Instance.gameObject.SetActive(false);
            }
            var bot = FindAnyObjectByType<AutoPlaytestBot>();
            if (bot != null) bot.gameObject.SetActive(false);
        }
    }
}
#endif
