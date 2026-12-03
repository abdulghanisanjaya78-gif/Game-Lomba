#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;
using ApiDiBawahTanah.Testing;

namespace ApiDiBawahTanah.Editor
{
    /// <summary>
    /// Editor-only controller driving Unity Recorder (1920x1080 Constant 60fps MP4 + Audio)
    /// across domain reloads via SessionState for repeatable showcase & ending recordings.
    /// </summary>
    [InitializeOnLoad]
    public static class GameplayShowcaseRecorder
    {
        private const string KeyWaiting = "ShowcaseRec_Waiting";
        private const string KeyMode = "ShowcaseRec_Mode";
        private const string KeyOutBase = "ShowcaseRec_OutBase";

        private static RecorderController _recorder;
        private static RecorderControllerSettings _controllerSettings;

        static GameplayShowcaseRecorder()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Api di Bawah Tanah/Showcase Recorder/1. Record Main Menu + Gameplay")]
        public static void RecordClip1() => StartClip(GameplayDemoDriver.DemoMode.MainMenuAndGameplay, "clip_01_mainmenu_gameplay_raw", "Assets/Scenes/MainMenu.unity");

        [MenuItem("Api di Bawah Tanah/Showcase Recorder/2. Record Defeat Ending (Village)")]
        public static void RecordClip2() => StartClip(GameplayDemoDriver.DemoMode.EndingDefeatVillage, "clip_02_ending_defeat_village_raw", "Assets/Scenes/SampleScene.unity");

        [MenuItem("Api di Bawah Tanah/Showcase Recorder/3. Record Defeat Ending (Forest)")]
        public static void RecordClip3() => StartClip(GameplayDemoDriver.DemoMode.EndingDefeatForest, "clip_03_ending_defeat_forest_raw", "Assets/Scenes/SampleScene.unity");

        [MenuItem("Api di Bawah Tanah/Showcase Recorder/4. Record Victory Ending (Rain + Sunbreak)")]
        public static void RecordClip4() => StartClip(GameplayDemoDriver.DemoMode.EndingVictory, "clip_04_ending_victory_raw", "Assets/Scenes/SampleScene.unity");

        public static void StartClip(GameplayDemoDriver.DemoMode mode, string fileBaseName, string startScenePath)
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[ShowcaseRecorder] Already in Play Mode; stop Play Mode first.");
                return;
            }

            string outDir = Path.GetFullPath("Exports/Recordings");
            Directory.CreateDirectory(outDir);
            string outBase = Path.Combine(outDir, fileBaseName).Replace("\\", "/");
            if (File.Exists(outBase + ".mp4")) File.Delete(outBase + ".mp4");

            SessionState.SetBool(KeyWaiting, true);
            SessionState.SetInt(KeyMode, (int)mode);
            SessionState.SetString(KeyOutBase, outBase);

            EditorSceneManager.OpenScene(startScenePath, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(KeyWaiting, false))
            {
                SessionState.SetBool(KeyWaiting, false);
                var mode = (GameplayDemoDriver.DemoMode)SessionState.GetInt(KeyMode, 0);
                string outBase = SessionState.GetString(KeyOutBase, "");

                // Spawn runtime demo driver inside Play Mode so Domain Reload does not wipe it
                var driverGo = new GameObject("--- DEMO RECORDER DRIVER ---");
                UnityEngine.Object.DontDestroyOnLoad(driverGo);
                GameplayDemoDriver.ActiveMode = mode;
                GameplayDemoDriver.AutoRunRequested = true;
                GameplayDemoDriver.OnClipFinished = HandleClipFinished;
                driverGo.AddComponent<GameplayDemoDriver>();

                BeginUnityRecording(outBase);
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                StopUnityRecording();
            }
        }

        private static void BeginUnityRecording(string outputBaseNoExt)
        {
            _controllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            _controllerSettings.ExitPlayMode = false;
            _controllerSettings.FrameRatePlayback = FrameRatePlayback.Constant;
            _controllerSettings.FrameRate = 60.0f;
            _controllerSettings.CapFrameRate = true;

            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "ShowcaseMovie";
            movie.Enabled = true;
            movie.CaptureAlpha = false;
            movie.CaptureAudio = true;
            movie.OutputFile = outputBaseNoExt;

            var enc = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
            };
            movie.EncoderSettings = enc;

            movie.ImageInputSettings = new GameViewInputSettings
            {
                OutputWidth = 1920,
                OutputHeight = 1080
            };
            movie.AudioInputSettings.PreserveAudio = true;

            _controllerSettings.AddRecorderSettings(movie);
            _controllerSettings.SetRecordModeToManual();

            _recorder = new RecorderController(_controllerSettings);
            _recorder.PrepareRecording();
            bool started = _recorder.StartRecording();
            Debug.Log($"[ShowcaseRecorder] Started 1920x1080@60fps recording -> {outputBaseNoExt}.mp4 (ok={started})");
        }

        private static void HandleClipFinished()
        {
            GameplayDemoDriver.OnClipFinished = null;
            StopUnityRecording();
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            };
        }

        private static void StopUnityRecording()
        {
            if (_recorder != null)
            {
                if (_recorder.IsRecording())
                {
                    _recorder.StopRecording();
                    string outBase = SessionState.GetString(KeyOutBase, "");
                    Debug.Log($"[ShowcaseRecorder] Saved recording -> {outBase}.mp4");
                }
                _recorder = null;
            }
            if (_controllerSettings != null)
            {
                UnityEngine.Object.DestroyImmediate(_controllerSettings);
                _controllerSettings = null;
            }
        }
    }
}
#endif
