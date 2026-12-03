using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using ApiDiBawahTanah.Audio;

namespace ApiDiBawahTanah.Editor
{
    public static class AudioBuilder
    {
        [MenuItem("Api di Bawah Tanah/Setup Audio Manager")]
        public static void SetupAudioManager()
        {
            GenerateProceduralBGMs();

            var audioObj = GameObject.Find("--- AUDIO MANAGER ---");
            if (audioObj == null)
            {
                audioObj = new GameObject("--- AUDIO MANAGER ---");
                Undo.RegisterCreatedObjectUndo(audioObj, "Create Audio Manager");
            }

            var audioMgr = audioObj.GetComponent<AudioManager>();
            if (audioMgr == null)
            {
                audioMgr = audioObj.AddComponent<AudioManager>();
            }

            // Load and assign clips via SerializedObject
            var so = new SerializedObject(audioMgr);

            // Ambience & Music (Real CC0 OGG tracks)
            AssignClip(so, "ambiencePeatSwamp", "Assets/_Project/Audio/ambience_peat_swamp.ogg");
            AssignClip(so, "bgmMenuCalm", "Assets/_Project/Audio/Music/bgm_menu_calm.ogg");
            AssignClip(so, "bgmGameplayLoop", "Assets/_Project/Audio/Music/bgm_gameplay_loop.ogg");
            AssignClip(so, "bgmGameplayUrgent", "Assets/_Project/Audio/Music/bgm_gameplay_urgent.ogg");
            AssignClip(so, "victoryJingle", "Assets/_Project/Audio/Music/bgm_ending_victory.ogg");
            AssignClip(so, "defeatJingle", "Assets/_Project/Audio/Music/bgm_ending_defeat.ogg");
            AssignClip(so, "rainLoopClip", "Assets/_Project/Audio/sfx_rain_loop.ogg");
            AssignClip(so, "fireCrackleLoopClip", "Assets/_Project/Audio/sfx_fire_crackle_loop.ogg");
            AssignClip(so, "thunderClip", "Assets/_Project/Audio/sfx_thunder.ogg");
            AssignClip(so, "blowoutBangClip", "Assets/_Project/Audio/sfx_blowout_bang.ogg");

            // SFX (Real CC0 OGG + Kenney Impact/Interface)
            AssignClip(so, "probeStrikeClip", "Assets/_Project/Audio/sfx_probe_strike.ogg");
            AssignClip(so, "waterSprayClip", "Assets/_Project/Audio/sfx_water_spray.wav");
            AssignClip(so, "steamSizzleClip", "Assets/_Project/Audio/sfx_steam_sizzle.ogg");
            AssignClip(so, "trenchDigClip", "Assets/_Project/Audio/sfx_trench_dig.ogg");
            AssignClip(so, "canalRefillLoopClip", "Assets/_Project/Audio/sfx_canal_refill_loop.ogg");
            AssignClip(so, "dogBarkClip", "Assets/_Project/Audio/sfx_dog_bark.wav");
            AssignClip(so, "dogWhimperClip", "Assets/_Project/Audio/sfx_dog_whimper.ogg");
            AssignClip(so, "toolSwitchClip", "Assets/ThirdParty/Kenney/Audio/Interface/switch_001.ogg");
            AssignClip(so, "actionErrorClip", "Assets/ThirdParty/Kenney/Audio/Interface/error_001.ogg");
            AssignClip(so, "wildlifeAlertClip", "Assets/ThirdParty/Kenney/Audio/Interface/question_001.ogg");

            // Footsteps array
            var footstepProp = so.FindProperty("footstepGrassClips");
            if (footstepProp != null)
            {
                footstepProp.arraySize = 5;
                for (int i = 0; i < 5; i++)
                {
                    string path = $"Assets/ThirdParty/Kenney/Audio/Impact/footstep_grass_00{i}.ogg";
                    footstepProp.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                }
            }

            // Wood Collapse CC0 clips (Kenney Impact)
            var woodProp = so.FindProperty("woodCollapseClips");
            if (woodProp != null)
            {
                woodProp.arraySize = 5;
                for (int i = 0; i < 5; i++)
                {
                    string path = $"Assets/ThirdParty/Kenney/Audio/Impact/impactWood_heavy_00{i}.ogg";
                    woodProp.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                }
            }

            // Heavy Thud / Thunder CC0 clips (Kenney Impact)
            var thudProp = so.FindProperty("heavyThudClips");
            if (thudProp != null)
            {
                thudProp.arraySize = 5;
                for (int i = 0; i < 5; i++)
                {
                    string path = $"Assets/ThirdParty/Kenney/Audio/Impact/impactSoft_heavy_00{i}.ogg";
                    thudProp.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                }
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(audioObj);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();

            Debug.Log("[AudioBuilder] AudioManager configured with procedural CC0 BGM + SFX clips!");
        }

        [MenuItem("Api di Bawah Tanah/Generate Procedural CC0 BGM")]
        public static void GenerateProceduralBGMs()
        {
            if (File.Exists("Assets/_Project/Audio/Music/bgm_menu_calm.ogg") &&
                File.Exists("Assets/_Project/Audio/Music/bgm_gameplay_loop.ogg"))
            {
                Debug.Log("[AudioBuilder] Real CC0 OGG BGM tracks already present; skipping procedural synth overwrite.");
                return;
            }
            const int sampleRate = 22050; // Compact for fast WebGL downloads
            const float loopSec = 16.0f;
            int totalSamples = Mathf.RoundToInt(sampleRate * loopSec);

            // 1. Calm Main Menu BGM (Pentatonic Kalimantan-inspired acoustic kalimba + warm pad)
            float[] menuSamples = new float[totalSamples];
            float[] menuChordRoots = { 130.81f, 164.81f, 196.00f, 146.83f }; // C3, E3, G3, D3
            float[] pentaNotes = { 261.63f, 293.66f, 329.63f, 392.00f, 440.00f, 523.25f };
            int[] melodySeq = { 0, 2, 4, 3, 2, 1, 0, 2, 4, 5, 4, 3, 2, 3, 1, 0 };

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                int bar = Mathf.FloorToInt(t / 4f) % menuChordRoots.Length;
                float barLocal = t % 4f;
                float root = menuChordRoots[bar];
                float padEnv = Mathf.Sin(Mathf.Clamp01(barLocal / 4f) * Mathf.PI);

                float pad = (Mathf.Sin(2f * Mathf.PI * root * t) * 0.55f +
                             Mathf.Sin(2f * Mathf.PI * (root * 1.5f) * t) * 0.30f) * (0.08f + 0.06f * padEnv);

                // Soft plucked motif every 1.0s
                float beatLocal = t % 1.0f;
                int step = Mathf.FloorToInt(t) % melodySeq.Length;
                float noteFreq = pentaNotes[melodySeq[step]];
                float pluckEnv = Mathf.Exp(-beatLocal * 4.2f) * Mathf.Clamp01(beatLocal * 35f);
                float pluck = (Mathf.Sin(2f * Mathf.PI * noteFreq * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * noteFreq * t)) * pluckEnv * 0.14f;

                menuSamples[i] = Mathf.Clamp(pad + pluck, -0.85f, 0.85f);
            }
            ApplySeamlessLoopFade(menuSamples, sampleRate, 0.05f);
            WriteWav16Mono("Assets/_Project/Audio/bgm_menu_calm.wav", menuSamples, sampleRate);

            // 2. Gameplay Tactical BGM (Steady rhythmic pulse + warm mid-bass + light urgent marimba)
            float[] gameSamples = new float[totalSamples];
            float[] bassProg = { 110.00f, 110.00f, 130.81f, 98.00f }; // A2, A2, C3, G2
            float[] gameScale = { 220.00f, 261.63f, 293.66f, 329.63f, 392.00f, 440.00f };
            int[] gamePattern = { 0, 2, 3, 2, 4, 3, 2, 1, 0, 3, 4, 5, 4, 2, 3, 1 };

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                int bar = Mathf.FloorToInt(t / 4f) % bassProg.Length;
                float bassFreq = bassProg[bar];

                // Eighth-note tactical bass pulse (0.5s)
                float eighthLocal = t % 0.5f;
                float bassEnv = Mathf.Exp(-eighthLocal * 6.5f) * Mathf.Clamp01(eighthLocal * 60f);
                float bass = (Mathf.Sin(2f * Mathf.PI * bassFreq * t) * 0.7f +
                              Mathf.Sin(2f * Mathf.PI * bassFreq * 2f * t) * 0.2f) * bassEnv * 0.16f;

                // Subtle atmospheric drone
                float drone = Mathf.Sin(2f * Mathf.PI * (bassFreq * 1.5f) * t) * 0.055f;

                // Syncopated wooden marimba pulse every 0.5s
                int step = Mathf.FloorToInt(t * 2f) % gamePattern.Length;
                float hitLocal = t % 0.5f;
                float accent = (step % 2 == 0) ? 1.0f : 0.62f;
                float noteFreq = gameScale[gamePattern[step]];
                float hitEnv = Mathf.Exp(-hitLocal * 7.5f) * Mathf.Clamp01(hitLocal * 50f);
                float lead = (Mathf.Sin(2f * Mathf.PI * noteFreq * t) + 0.18f * Mathf.Sin(6f * Mathf.PI * noteFreq * t)) * hitEnv * accent * 0.12f;

                gameSamples[i] = Mathf.Clamp(bass + drone + lead, -0.85f, 0.85f);
            }
            ApplySeamlessLoopFade(gameSamples, sampleRate, 0.04f);
            WriteWav16Mono("Assets/_Project/Audio/bgm_gameplay_loop.wav", gameSamples, sampleRate);

            AssetDatabase.Refresh();
            ConfigureWebGLAudioImport("Assets/_Project/Audio/bgm_menu_calm.wav");
            ConfigureWebGLAudioImport("Assets/_Project/Audio/bgm_gameplay_loop.wav");
        }

        private static void ApplySeamlessLoopFade(float[] samples, int sampleRate, float fadeSec)
        {
            int fadeSamples = Mathf.Min(samples.Length / 4, Mathf.RoundToInt(sampleRate * fadeSec));
            for (int i = 0; i < fadeSamples; i++)
            {
                float g = (float)i / fadeSamples;
                samples[i] *= g;
                samples[samples.Length - 1 - i] *= g;
            }
        }

        private static void WriteWav16Mono(string assetPath, float[] samples, int sampleRate)
        {
            string dir = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            using (var fs = new FileStream(assetPath, FileMode.Create))
            using (var bw = new BinaryWriter(fs))
            {
                int byteRate = sampleRate * 2;
                int dataSize = samples.Length * 2;
                bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataSize);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(sampleRate);
                bw.Write(byteRate);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                bw.Write(dataSize);

                for (int i = 0; i < samples.Length; i++)
                {
                    short s = (short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * 32767f);
                    bw.Write(s);
                }
            }
        }

        private static void ConfigureWebGLAudioImport(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) return;
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.65f;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        private static void AssignClip(SerializedObject so, string propName, string assetPath)
        {
            var prop = so.FindProperty(propName);
            if (prop != null)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
                prop.objectReferenceValue = clip;
                if (clip == null)
                {
                    Debug.LogWarning($"[AudioBuilder] Could not find clip at path: {assetPath}");
                }
            }
        }
    }
}
