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

            // Ambience & Music
            AssignClip(so, "ambiencePeatSwamp", "Assets/_Project/Audio/ambience_peat_swamp.wav");
            AssignClip(so, "victoryJingle", "Assets/ThirdParty/Kenney/Audio/Music/Steel jingles/jingles_STEEL00.ogg");
            AssignClip(so, "defeatJingle", "Assets/ThirdParty/Kenney/Audio/Music/Steel jingles/jingles_STEEL16.ogg");

            // SFX
            AssignClip(so, "probeStrikeClip", "Assets/_Project/Audio/sfx_probe_strike.wav");
            AssignClip(so, "waterSprayClip", "Assets/_Project/Audio/sfx_water_spray.wav");
            AssignClip(so, "steamSizzleClip", "Assets/_Project/Audio/sfx_steam_sizzle.wav");
            AssignClip(so, "trenchDigClip", "Assets/_Project/Audio/sfx_trench_dig.wav");
            AssignClip(so, "canalRefillLoopClip", "Assets/_Project/Audio/sfx_canal_refill_loop.wav");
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
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    footstepProp.GetArrayElementAtIndex(i).objectReferenceValue = clip;
                }
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(audioObj);
            UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();

            Debug.Log("[AudioBuilder] AudioManager successfully configured with all CC0 & procedural audio clips!");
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
