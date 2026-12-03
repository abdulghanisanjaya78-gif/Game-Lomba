// Placed in Editor folder. Targets Cinemachine 3.x (Unity 6).
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Unity.Cinemachine;
using Cutscenes;

namespace Cutscenes.EditorTools
{
    [System.Serializable]
    public class ShotSpec
    {
        public string name = "Shot";
        public float start;
        public float duration = 3f;
        public Vector3 position;
        public Vector3 euler;
        public string lookAt; // optional scene object name; overrides euler
        public float fov = 50f;
    }

    [System.Serializable]
    public class AnimSpec
    {
        public string target;
        public string clip;
        public float start;
    }

    [System.Serializable]
    public class AudioSpec
    {
        public string clip;
        public float start;
    }

    [System.Serializable]
    public class CutsceneSpec
    {
        public string name = "NewCutscene";
        public string outputFolder = "Assets/_Project/Cutscenes";
        public List<ShotSpec> shots = new List<ShotSpec>();
        public List<AnimSpec> animations = new List<AnimSpec>();
        public List<AudioSpec> audio = new List<AudioSpec>();
    }

    public static class CutsceneBuilder
    {
        [MenuItem("Tools/Cutscenes/Build From Spec")]
        public static void BuildFromSelection()
        {
            var json = Selection.activeObject as TextAsset;
            if (json == null)
            {
                EditorUtility.DisplayDialog("Cutscene Builder", "Select a cutscene spec .json file in the Project window first.", "OK");
                return;
            }
            var spec = JsonUtility.FromJson<CutsceneSpec>(json.text);
            Build(spec);
        }

        public static void Build(CutsceneSpec spec)
        {
            Directory.CreateDirectory(spec.outputFolder);
            AssetDatabase.Refresh();
            string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{spec.outputFolder}/{spec.name}.playable");

            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(timeline, assetPath);

            var root = new GameObject($"Cutscene_{spec.name}");
            var director = root.AddComponent<PlayableDirector>();
            director.playableAsset = timeline;
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.None;
            root.AddComponent<CutsceneController>();

            if (spec.shots.Count > 0)
            {
                var cam = Camera.main;
                if (cam == null)
                {
                    Debug.LogError("[CutsceneBuilder] No Camera tagged MainCamera in the scene.");
                    return;
                }
                var brain = cam.GetComponent<CinemachineBrain>();
                if (brain == null) brain = cam.gameObject.AddComponent<CinemachineBrain>();

                var camTrack = timeline.CreateTrack<CinemachineTrack>(null, "Cameras");
                director.SetGenericBinding(camTrack, brain);

                var camRoot = new GameObject($"CutsceneCameras_{spec.name}").transform;
                camRoot.SetParent(root.transform, false);

                foreach (var s in spec.shots)
                {
                    var go = new GameObject($"VCam_{s.name}");
                    go.transform.SetParent(camRoot, false);
                    go.transform.position = s.position;

                    var lookTarget = FindObject(s.lookAt);
                    if (lookTarget != null)
                        go.transform.rotation = Quaternion.LookRotation((lookTarget.transform.position + Vector3.up * 1.4f) - s.position);
                    else
                        go.transform.rotation = Quaternion.Euler(s.euler);

                    var vcam = go.AddComponent<CinemachineCamera>();
                    var lens = vcam.Lens;
                    lens.FieldOfView = s.fov;
                    vcam.Lens = lens;

                    var clip = camTrack.CreateClip<CinemachineShot>();
                    clip.displayName = s.name;
                    clip.start = s.start;
                    clip.duration = s.duration;

                    var shot = (CinemachineShot)clip.asset;
                    shot.VirtualCamera.exposedName = GUID.Generate().ToString();
                    director.SetReferenceValue(shot.VirtualCamera.exposedName, vcam);
                }
            }

            foreach (var a in spec.animations)
            {
                var target = FindObject(a.target);
                var ac = AssetDatabase.LoadAssetAtPath<AnimationClip>(a.clip);
                if (target == null || ac == null)
                {
                    Debug.LogWarning($"[CutsceneBuilder] Skipping animation: target '{a.target}' or clip '{a.clip}' not found.");
                    continue;
                }
                var animator = target.GetComponent<Animator>();
                if (animator == null) animator = target.AddComponent<Animator>();

                var track = timeline.CreateTrack<AnimationTrack>(null, $"Anim_{a.target}");
                director.SetGenericBinding(track, animator);
                var clip = track.CreateClip<AnimationPlayableAsset>();
                ((AnimationPlayableAsset)clip.asset).clip = ac;
                clip.displayName = ac.name;
                clip.start = a.start;
                clip.duration = ac.length;
            }

            if (spec.audio.Count > 0)
            {
                var track = timeline.CreateTrack<AudioTrack>(null, "Audio");
                foreach (var a in spec.audio)
                {
                    var ac = AssetDatabase.LoadAssetAtPath<AudioClip>(a.clip);
                    if (ac == null)
                    {
                        Debug.LogWarning($"[CutsceneBuilder] Audio clip not found: {a.clip}");
                        continue;
                    }
                    var clip = track.CreateClip<AudioPlayableAsset>();
                    ((AudioPlayableAsset)clip.asset).clip = ac;
                    clip.displayName = ac.name;
                    clip.start = a.start;
                    clip.duration = ac.length;
                }
            }

            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = root;
            Debug.Log($"[CutsceneBuilder] Built '{spec.name}' -> {assetPath}. Save the scene to keep the PlayableDirector setup.");
        }

        private static GameObject FindObject(string name)
        {
            return string.IsNullOrEmpty(name) ? null : GameObject.Find(name);
        }
    }
}
