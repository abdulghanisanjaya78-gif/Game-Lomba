using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using ApiDiBawahTanah.Companion;
using ApiDiBawahTanah.Audio;
using ApiDiBawahTanah.UI;
using System.Linq;

namespace ApiDiBawahTanah.Editor
{
    public static class DogSetupBuilder
    {
        [MenuItem("Api di Bawah Tanah/Setup Dog Companion")]
        public static void SetupDogCompanion()
        {
            string fbxPath = "Assets/ThirdParty/Quaternius/Animals/Fox.fbx";
            var allAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            var clips = allAssets.OfType<AnimationClip>().ToList();

            AnimationClip idleClip = clips.FirstOrDefault(c => c.name == "AnimalArmature|Idle");
            AnimationClip walkClip = clips.FirstOrDefault(c => c.name == "AnimalArmature|Walk");
            AnimationClip gallopClip = clips.FirstOrDefault(c => c.name == "AnimalArmature|Gallop");
            AnimationClip attackClip = clips.FirstOrDefault(c => c.name == "AnimalArmature|Attack");

            if (idleClip == null || walkClip == null || gallopClip == null || attackClip == null)
            {
                Debug.LogError("[DogSetupBuilder] Failed to locate required animation clips in Fox.fbx!");
                return;
            }

            // 1. Create DogAnimatorController.controller
            string animControllerPath = "Assets/_Project/Animations/DogAnimatorController.controller";
            var controller = AnimatorController.CreateAnimatorControllerAtPath(animControllerPath);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsBarking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsAlert", AnimatorControllerParameterType.Bool);

            var rootStateMachine = controller.layers[0].stateMachine;

            var idleState = rootStateMachine.AddState("Idle");
            idleState.motion = idleClip;

            var walkState = rootStateMachine.AddState("Walk");
            walkState.motion = walkClip;

            var gallopState = rootStateMachine.AddState("Gallop");
            gallopState.motion = gallopClip;

            var barkState = rootStateMachine.AddState("Bark");
            barkState.motion = attackClip;

            // Idle <-> Walk
            var tIdleToWalk = idleState.AddTransition(walkState);
            tIdleToWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            tIdleToWalk.hasExitTime = false;
            tIdleToWalk.duration = 0.15f;

            var tWalkToIdle = walkState.AddTransition(idleState);
            tWalkToIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            tWalkToIdle.hasExitTime = false;
            tWalkToIdle.duration = 0.15f;

            // Walk <-> Gallop
            var tWalkToGallop = walkState.AddTransition(gallopState);
            tWalkToGallop.AddCondition(AnimatorConditionMode.Greater, 2.0f, "Speed");
            tWalkToGallop.hasExitTime = false;
            tWalkToGallop.duration = 0.15f;

            var tGallopToWalk = gallopState.AddTransition(walkState);
            tGallopToWalk.AddCondition(AnimatorConditionMode.Less, 2.0f, "Speed");
            tGallopToWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            tGallopToWalk.hasExitTime = false;
            tGallopToWalk.duration = 0.15f;

            var tGallopToIdle = gallopState.AddTransition(idleState);
            tGallopToIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            tGallopToIdle.hasExitTime = false;
            tGallopToIdle.duration = 0.15f;

            // AnyState -> Bark
            var tAnyToBark = rootStateMachine.AddAnyStateTransition(barkState);
            tAnyToBark.AddCondition(AnimatorConditionMode.If, 0, "IsBarking");
            tAnyToBark.hasExitTime = false;
            tAnyToBark.duration = 0.10f;

            var tBarkToIdle = barkState.AddTransition(idleState);
            tBarkToIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "IsBarking");
            tBarkToIdle.hasExitTime = false;
            tBarkToIdle.duration = 0.15f;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("<color=green>[DogSetupBuilder] DogAnimatorController created cleanly!</color>");

            // 2. Instantiate and build Dog Companion Prefab
            var dogRoot = new GameObject("Dog_Companion");
            var foxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var visualInstance = Object.Instantiate(foxPrefab, dogRoot.transform);
            visualInstance.name = "Dog_Visual";
            visualInstance.transform.localPosition = Vector3.zero;
            visualInstance.transform.localRotation = Quaternion.identity;
            visualInstance.transform.localScale = Vector3.one * 0.38f; // Scaled to ~1.1m search dog

            var animator = visualInstance.GetComponent<Animator>();
            if (animator == null) animator = visualInstance.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;

            // Canine Search & Rescue Materials (Golden retriever / Malinois coat)
            var renderer = visualInstance.GetComponentInChildren<SkinnedMeshRenderer>();
            if (renderer != null)
            {
                Shader urpShader = Shader.Find("Universal Render Pipeline/Lit");
                if (urpShader == null) urpShader = Shader.Find("Standard");

                Material dogCoatMat = new Material(urpShader);
                dogCoatMat.name = "M_Dog_GoldenCoat";
                dogCoatMat.color = new Color(0.82f, 0.58f, 0.32f); // Golden amber brown
                dogCoatMat.SetFloat("_Smoothness", 0.15f);

                Material dogLightMat = new Material(urpShader);
                dogLightMat.name = "M_Dog_LightChest";
                dogLightMat.color = new Color(0.95f, 0.90f, 0.82f); // Cream chest & muzzle

                Material dogNoseMat = new Material(urpShader);
                dogNoseMat.name = "M_Dog_DarkNose";
                dogNoseMat.color = new Color(0.12f, 0.10f, 0.10f); // Dark nose & ears

                renderer.materials = new Material[] { dogCoatMat, dogLightMat, dogNoseMat, dogNoseMat, dogNoseMat };
            }

            // Components
            var pathfinder = dogRoot.AddComponent<DogPathfinder>();
            var areaMarker = dogRoot.AddComponent<DogAreaMarker>();
            var companion = dogRoot.AddComponent<DogCompanion>();

            // Save Prefab
            string prefabPath = "Assets/_Project/Prefabs/DogCompanion.prefab";
            PrefabUtility.SaveAsPrefabAsset(dogRoot, prefabPath);
            Object.DestroyImmediate(dogRoot);

            Debug.Log("<color=green>[DogSetupBuilder] DogCompanion.prefab saved successfully!</color>");

            // 3. Spawn or update Dog in active scene
            SpawnDogInScene(prefabPath);

            // 4. Wire Audio Clips
            WireAudioClips();
        }

        public static void SpawnDogInScene(string prefabPath)
        {
            var existingDog = GameObject.Find("Dog_Companion");
            if (existingDog != null)
            {
                Undo.DestroyObjectImmediate(existingDog);
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return;

            var player = GameObject.FindWithTag("Player");
            Vector3 spawnPos = Vector3.zero;
            if (player != null)
            {
                spawnPos = player.transform.position + new Vector3(-2.5f, 0f, -2.5f);
            }

            var dogInstance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            dogInstance.name = "Dog_Companion";
            dogInstance.transform.position = spawnPos;
            Undo.RegisterCreatedObjectUndo(dogInstance, "Spawn Dog Companion");

            Debug.Log($"<color=cyan>[DogSetupBuilder] Dog Companion spawned in scene at {spawnPos}!</color>");
        }

        public static void WireAudioClips()
        {
            var audioMgr = Object.FindAnyObjectByType<AudioManager>();
            if (audioMgr == null) return;

            var barkClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/sfx_dog_bark.wav");
            var whimperClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/sfx_dog_whimper.ogg");

            SerializedObject so = new SerializedObject(audioMgr);
            var propBark = so.FindProperty("dogBarkClip");
            var propWhimper = so.FindProperty("dogWhimperClip");

            if (propBark != null && barkClip != null) propBark.objectReferenceValue = barkClip;
            if (propWhimper != null && whimperClip != null) propWhimper.objectReferenceValue = whimperClip;

            so.ApplyModifiedProperties();
            Debug.Log("<color=green>[DogSetupBuilder] AudioManager wired with dogBarkClip and dogWhimperClip!</color>");
        }
    }
}
