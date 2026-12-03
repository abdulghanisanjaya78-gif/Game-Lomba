using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.IO;

namespace ApiDiBawahTanah.EditorTools
{
    public static class WaterAnimationFixer
    {
        [MenuItem("Tools/Fix Water Animations")]
        public static void FixAndExtractWaterAnimations()
        {
            string fbxPath = "Assets/_Project/Models/character-water-spray.fbx";
            var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);

            AnimationClip srcIdle = null;
            AnimationClip srcWalk = null;

            foreach (var a in assets)
            {
                if (a is AnimationClip clip)
                {
                    if (clip.name == "Idle_Sprayer" || clip.name.Contains("Idle"))
                    {
                        if (srcIdle == null || clip.name == "Idle_Sprayer")
                            srcIdle = clip;
                    }
                    else if (clip.name == "Walk_Sprayer" || clip.name.Contains("Walk"))
                    {
                        if (srcWalk == null || clip.name == "Walk_Sprayer")
                            srcWalk = clip;
                    }
                }
            }

            if (srcIdle == null || srcWalk == null)
            {
                Debug.LogError($"[WaterAnimationFixer] Could not find source clips in {fbxPath}! Idle={srcIdle}, Walk={srcWalk}");
                return;
            }

            Debug.Log($"[WaterAnimationFixer] Found source clips: Idle='{srcIdle.name}' ({srcIdle.length}s), Walk='{srcWalk.name}' ({srcWalk.length}s)");

            string idleAnimPath = "Assets/_Project/Animations/Player_Idle_Water.anim";
            string walkAnimPath = "Assets/_Project/Animations/Player_Walk_Water.anim";

            var fixedIdle = CreateRetargetedClip(srcIdle, "Player_Idle_Water", true);
            var fixedWalk = CreateRetargetedClip(srcWalk, "Player_Walk_Water", true);

            AssetDatabase.CreateAsset(fixedIdle, idleAnimPath);
            AssetDatabase.CreateAsset(fixedWalk, walkAnimPath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[WaterAnimationFixer] Created retargeted clips at {idleAnimPath} and {walkAnimPath}");

            // Update Animator Controller
            string controllerPath = "Assets/_Project/Animations/PlayerAnimatorController.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                Debug.LogError($"[WaterAnimationFixer] Could not load AnimatorController at {controllerPath}!");
                return;
            }

            bool updatedIdle = false;
            bool updatedWalk = false;

            foreach (var layer in controller.layers)
            {
                foreach (var childState in layer.stateMachine.states)
                {
                    if (childState.state.name == "Idle_Water")
                    {
                        childState.state.motion = fixedIdle;
                        updatedIdle = true;
                        Debug.Log("[WaterAnimationFixer] Connected 'Player_Idle_Water' to Idle_Water state.");
                    }
                    else if (childState.state.name == "Walk_Water")
                    {
                        childState.state.motion = fixedWalk;
                        updatedWalk = true;
                        Debug.Log("[WaterAnimationFixer] Connected 'Player_Walk_Water' to Walk_Water state.");
                    }
                }
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"<color=green>[WaterAnimationFixer] SUCCESS! Updated Idle={updatedIdle}, Walk={updatedWalk}</color>");
        }

        private static AnimationClip CreateRetargetedClip(AnimationClip source, string newName, bool loop)
        {
            var newClip = new AnimationClip();
            newClip.name = newName;

            var bindings = AnimationUtility.GetCurveBindings(source);
            int copiedCount = 0;

            foreach (var b in bindings)
            {
                string path = b.path;

                // Strip 'character-worker/' or 'character-worker'
                if (path.StartsWith("character-worker/"))
                {
                    path = path.Substring("character-worker/".Length);
                }
                else if (path == "character-worker")
                {
                    path = "";
                }

                // Filter out Camera, Light, and non-character props
                if (path.StartsWith("Camera") || path.StartsWith("Light") || path.StartsWith("001") ||
                    path.StartsWith("002") || path.StartsWith("003") || path.StartsWith("Cube") ||
                    path.StartsWith("Cylinder") || b.type.Name == "Camera")
                {
                    continue;
                }

                var curve = AnimationUtility.GetEditorCurve(source, b);
                var newBinding = b;
                newBinding.path = path;

                AnimationUtility.SetEditorCurve(newClip, newBinding, curve);
                copiedCount++;
            }

            // Set looping
            var settings = AnimationUtility.GetAnimationClipSettings(newClip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(newClip, settings);

            Debug.Log($"[WaterAnimationFixer] Clip '{newName}' created with {copiedCount} curves (filtered from {bindings.Length}). Looping={loop}");
            return newClip;
        }
    }
}
