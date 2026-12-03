using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Unity.Cinemachine;
using ApiDiBawahTanah.Grid;
using Cutscenes;

namespace Cutscenes.EditorTools
{
    /// <summary>
    /// Builds the 11-second Freeze-Frame Diorama Intro Cutscene in SampleScene.unity:
    /// - Posisi A (Hutan Barat Laut): 2 dark silhouette antagonists leaning over a glowing orange fissure
    ///   with planted shovel/crowbar, fallen dead trunks, rising embers, smoke, and flickering orange underlight.
    /// - Posisi B (Pinggir Desa): Hero faces NW toward the burning forest; Shot 3 OTS cranes up into gameplay.
    /// </summary>
    public static class IntroCutsceneBuilder
    {
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        private const string CutsceneDir = "Assets/_Project/Cutscenes";
        private const string TimelineAssetPath = CutsceneDir + "/Intro_Diorama.playable";

        private static readonly Vector3 ForestCrackWorldPos = new Vector3(11.5f, 0.06f, 45.0f);

        [MenuItem("Api di Bawah Tanah/Build Intro Diorama Cutscene")]
        public static void BuildIntroCutsceneMenu()
        {
            BuildIntroCutscene(restorePreviousScene: true);
        }

        [MenuItem("Api di Bawah Tanah/Reset Status Intro Cutscene")]
        public static void ResetIntroCutscenePref()
        {
            PlayerPrefs.DeleteKey(IntroCutsceneDirector.PrefKeyIntroPlayed);
            PlayerPrefs.Save();
            Debug.Log("[IntroCutsceneBuilder] Reset 'ApiGambut_IntroCutscenePlayed' -> Cutscene intro akan otomatis diputar lagi pada Play berikutnya.");
        }

        public static void BuildIntroCutscene(bool restorePreviousScene = false)
        {
            if (Application.isPlaying)
            {
                Debug.LogError("[IntroCutsceneBuilder] Exit Play Mode before building cutscene.");
                return;
            }

            string prevScenePath = SceneManager.GetActiveScene().path;
            bool openedSample = false;
            if (prevScenePath != SampleScenePath)
            {
                EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);
                openedSample = true;
            }

            EnsureFolder(CutsceneDir);

            // Cleanup any old build cleanly
            var oldRoot = GameObject.Find("Cutscene_Intro_Diorama");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);

            // Create / load reusable diorama assets
            Material silhouetteMat = CreateOrUpdateSilhouetteMaterial();
            Material crackGlowMat = CreateOrUpdateCrackGlowMaterial();
            Material crackCoreMat = CreateOrUpdateCrackCoreMaterial();
            // Create camera noise preset for Shot 2 shake
            NoiseSettings shakeNoise = LoadOrCreateShakeNoise();

            // Create or overwrite Timeline asset
            if (File.Exists(TimelineAssetPath))
                AssetDatabase.DeleteAsset(TimelineAssetPath);

            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(timeline, TimelineAssetPath);

            // Root Cutscene GameObject
            var root = new GameObject("Cutscene_Intro_Diorama");
            var director = root.AddComponent<PlayableDirector>();
            director.playableAsset = timeline;
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.None;

            var controller = root.AddComponent<CutsceneController>();
            var introDir = root.AddComponent<IntroCutsceneDirector>();

            // Build Diorama Props & Frozen Antagonists (hidden at rest, shown during playback)
            var dioramaRoot = new GameObject("Intro_Diorama_Actors");
            dioramaRoot.transform.SetParent(root.transform, false);

            BuildPosisiAHutan(dioramaRoot.transform, silhouetteMat, crackGlowMat, crackCoreMat,
                out Light crackLight, out Renderer crackRenderer,
                out ParticleSystem embersPS, out ParticleSystem smokePS, out ParticleSystem distantSmokePS);

            // Build Cinemachine Track + 6 Virtual Cameras (5 Cinematic Shots + Gameplay Handoff = 22.5s total)
            var mainCam = Camera.main;
            if (mainCam == null) mainCam = Object.FindFirstObjectByType<Camera>();
            var brain = mainCam.GetComponent<CinemachineBrain>();
            if (brain == null) brain = mainCam.gameObject.AddComponent<CinemachineBrain>();
            brain.enabled = false;
            EditorUtility.SetDirty(brain);

            var camTrack = timeline.CreateTrack<CinemachineTrack>(null, "Cameras");
            director.SetGenericBinding(camTrack, brain);

            var camRoot = new GameObject("CutsceneCameras_Intro_Diorama").transform;
            camRoot.SetParent(root.transform, false);

            // Shot 1: 0.0s .. 4.5s (Peaceful golden dusk over Rumah Adat & Flagpole -> forest smoke horizon)
            Vector3 s1Pos = new Vector3(56.0f, 4.6f, 8.2f);
            var vcam1 = CreateVCam(camRoot, "VCam_Shot1_VillageToSmoke", 48f,
                s1Pos, LookEuler(s1Pos, new Vector3(47.5f, 2.2f, 16.5f)));
            AddShotClip(director, camTrack, vcam1, "Shot1_VillageToSmoke", 0.0, 4.5);

            // Shot 2: 4.5s .. 9.0s (Low angle close-up near glowing fissure & full Stag witness + subtle Perlin shake)
            Vector3 s2Pos = new Vector3(13.0f, 0.92f, 40.2f);
            var vcam2 = CreateVCam(camRoot, "VCam_Shot2_ForestStagAndCrack", 42f,
                s2Pos, LookEuler(s2Pos, ForestCrackWorldPos + new Vector3(-0.35f, 0.85f, 0.75f)));
            var noise = vcam2.gameObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
            noise.NoiseProfile = shakeNoise;
            noise.AmplitudeGain = 0.08f;
            noise.FrequencyGain = 1.0f;
            AddShotClip(director, camTrack, vcam2, "Shot2_ForestStagAndCrack", 4.5, 4.5);

            // Shot 3: 9.0s .. 14.0s (Hero & Dog evening patrol along Pinggir Desa dirt road)
            Vector3 s3Pos = new Vector3(27.0f, 1.38f, 24.4f);
            var vcam3 = CreateVCam(camRoot, "VCam_Shot3_PatrolPinggirDesa", 48f,
                s3Pos, LookEuler(s3Pos, new Vector3(31.3f, 0.62f, 23.0f)));
            AddShotClip(director, camTrack, vcam3, "Shot3_PatrolPinggirDesa", 9.0, 5.0);

            // Shot 4: 14.0s .. 18.5s (Dog barks toward forest smoke & Hero freezes alert)
            Vector3 s4Pos = new Vector3(26.55f, 0.94f, 31.35f);
            var vcam4 = CreateVCam(camRoot, "VCam_Shot4_DogBarkAlert", 44f,
                s4Pos, LookEuler(s4Pos, new Vector3(29.2f, 0.55f, 28.7f)));
            AddShotClip(director, camTrack, vcam4, "Shot4_DogBarkAlert", 14.0, 4.5);

            // Shot 5: 18.5s .. 22.5s (OTS Hero & Dog -> crane up revealing forest & village)
            Vector3 heroPos = MapLayoutData.PlayerSpawnWorldPos;
            Vector3 otsStartPos = IntroCutsceneDirector.ComputeOtsStartPos(heroPos, ForestCrackWorldPos);
            var vcam5 = CreateVCam(camRoot, "VCam_Shot5_HeroOTSCrane", 52f,
                otsStartPos, LookEuler(otsStartPos, new Vector3(12.5f, 1.45f, 44.5f)));
            AddShotClip(director, camTrack, vcam5, "Shot5_HeroOTSCrane", 18.5, 4.0);

            // Gameplay Handoff: 21.7s .. 23.5s (Overlaps Shot 5 by 0.8s for smooth blend to exact CameraFollow pose)
            Vector3 gameplayCamPos = heroPos + new Vector3(0f, 13.5f, -9.0f);
            var vcamEnd = CreateVCam(camRoot, "VCam_GameplayEnd", 58f,
                gameplayCamPos, new Vector3(52f, 0f, 0f));
            AddShotClip(director, camTrack, vcamEnd, "Gameplay_Handoff", 21.7, 1.8);

            // Build Audio Sources + Timeline AudioTrack (SFX cues + Ambience loop)
            var ambGo = new GameObject("Intro_AmbienceAudio");
            ambGo.transform.SetParent(root.transform, false);
            var ambSrc = ambGo.AddComponent<AudioSource>();
            ambSrc.playOnAwake = false;
            ambSrc.spatialBlend = 0f;
            var ambClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/ambience_peat_swamp.ogg");

            var sfxGo = new GameObject("Intro_SfxAudio");
            sfxGo.transform.SetParent(root.transform, false);
            var sfxSrc = sfxGo.AddComponent<AudioSource>();
            sfxSrc.playOnAwake = false;
            sfxSrc.spatialBlend = 0f;
            sfxSrc.volume = 0.85f;

            var audioTrack = timeline.CreateTrack<AudioTrack>(null, "SFX");
            director.SetGenericBinding(audioTrack, sfxSrc);
            AddAudioCue(audioTrack, "Assets/_Project/Audio/sfx_probe_strike.ogg", 4.85, 1.8);
            AddAudioCue(audioTrack, "Assets/_Project/Audio/sfx_steam_sizzle.ogg", 6.2, 2.0);
            AddAudioCue(audioTrack, "Assets/_Project/Audio/sfx_dog_bark.wav", 14.35, 1.4);
            AddAudioCue(audioTrack, "Assets/_Project/Audio/sfx_dog_bark.wav", 16.05, 1.4);

            // Wire serialized refs on IntroCutsceneDirector via SerializedObject
            var so = new SerializedObject(introDir);
            so.FindProperty("controller").objectReferenceValue = controller;
            so.FindProperty("dioramaActorsRoot").objectReferenceValue = dioramaRoot;
            so.FindProperty("crackPointLight").objectReferenceValue = crackLight;
            so.FindProperty("crackMeshRenderer").objectReferenceValue = crackRenderer;
            so.FindProperty("crackEmberPS").objectReferenceValue = embersPS;
            so.FindProperty("crackSmokePS").objectReferenceValue = smokePS;
            so.FindProperty("distantForestSmokePS").objectReferenceValue = distantSmokePS;
            so.FindProperty("ambienceSource").objectReferenceValue = ambSrc;
            so.FindProperty("ambienceClip").objectReferenceValue = ambClip;
            var dl = GameObject.Find("Directional Light");
            if (dl != null) so.FindProperty("directionalLight").objectReferenceValue = dl.GetComponent<Light>();
            so.ApplyModifiedPropertiesWithoutUndo();

            // Persist assets & SampleScene.unity
            EditorUtility.SetDirty(timeline);
            EditorUtility.SetDirty(root);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());

            Debug.Log($"[IntroCutsceneBuilder] Built 22.5s Opsi-C Hybrid diorama cutscene in {SampleScenePath} -> {TimelineAssetPath} (Noise: {(shakeNoise != null ? shakeNoise.name : "null")}).");

            if (restorePreviousScene && openedSample && !string.IsNullOrEmpty(prevScenePath) && File.Exists(prevScenePath))
            {
                EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
            }
        }

        private static Transform BuildPosisiAHutan(
            Transform dioramaRoot,
            Material silhouetteMat,
            Material crackGlowMat,
            Material crackCoreMat,
            out Light crackLight,
            out Renderer crackRenderer,
            out ParticleSystem embersPS,
            out ParticleSystem smokePS,
            out ParticleSystem distantSmokePS)
        {
            var posisiA = new GameObject("PosisiA_Hutan").transform;
            posisiA.SetParent(dioramaRoot, false);
            posisiA.position = ForestCrackWorldPos;

            // 1. Glowing orange fissure on the ground
            var crackGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            crackGo.name = "Intro_Glowing_Crack";
            Object.DestroyImmediate(crackGo.GetComponent<Collider>());
            crackGo.transform.SetParent(posisiA, false);
            crackGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            crackGo.transform.localRotation = Quaternion.Euler(90f, 18f, 0f);
            crackGo.transform.localScale = new Vector3(4.2f, 4.2f, 1f);
            crackRenderer = crackGo.GetComponent<Renderer>();
            crackRenderer.sharedMaterial = crackGlowMat;
            crackRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Bright hot inner ember core underneath crack pattern (soft subtle radial pool, not a hard square)
            var coreGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            coreGo.name = "Intro_Crack_GlowCore";
            Object.DestroyImmediate(coreGo.GetComponent<Collider>());
            coreGo.transform.SetParent(crackGo.transform, false);
            coreGo.transform.localPosition = new Vector3(0f, 0f, 0.015f);
            coreGo.transform.localScale = new Vector3(0.42f, 0.28f, 1f);
            var coreRenderer = coreGo.GetComponent<Renderer>();
            coreRenderer.sharedMaterial = crackCoreMat;
            coreRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 2. Flickering orange Point Light (underlighting antagonists)
            var lightGo = new GameObject("Intro_Crack_PointLight");
            lightGo.transform.SetParent(posisiA, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            crackLight = lightGo.AddComponent<Light>();
            crackLight.type = LightType.Point;
            crackLight.color = new Color(1.0f, 0.42f, 0.08f, 1f);
            crackLight.intensity = 6.5f;
            crackLight.range = 10.5f;
            crackLight.shadows = LightShadows.Soft;

            // 3. Fallen Dead Trees & Cut Stump framing the fissure behind & beside antagonists (clear foreground sightline)
            PlacePrefabProp(posisiA, "Fallen_DeadTree_Left",
                "Assets/_Project/Prefabs/Props/DeadTree_01.prefab",
                new Vector3(-3.6f, 0.24f, 2.5f), new Vector3(84f, 42f, 10f), Vector3.one * 0.46f);

            PlacePrefabProp(posisiA, "Fallen_DeadTree_Right",
                "Assets/_Project/Prefabs/Props/DeadTree_03.prefab",
                new Vector3(3.5f, 0.22f, 2.2f), new Vector3(86f, -125f, -6f), Vector3.one * 0.45f);

            PlacePrefabProp(posisiA, "Fallen_Branch_Near",
                "Assets/_Project/Prefabs/Props/Forest_Branch_01.prefab",
                new Vector3(-2.1f, 0.12f, -1.6f), new Vector3(5f, 38f, -8f), Vector3.one * 0.85f);

            PlacePrefabProp(posisiA, "Cut_Stump_Near",
                "Assets/_Project/Prefabs/Props/Forest_TreeStump_02.prefab",
                new Vector3(2.35f, 0.0f, -1.4f), new Vector3(0f, 28f, 0f), Vector3.one * 0.85f);

            // 4. Witness Stag illuminated by the orange fissure underlight (Pilihan 1 — natural scale & clear silhouette)
            CreateWitnessStag(posisiA, "Intro_Stag_Witness",
                new Vector3(-0.85f, 0f, 2.0f), new Vector3(0f, 152f, 0f), 0.42f);

            // 5. Rising Embers & Smoke Particles
            embersPS = CreateEmberParticles(posisiA);
            smokePS = CreateSmokeParticles(posisiA, "Crack_Smoke_PS", Vector3.up * 0.25f, rate: 12f, minSize: 0.7f, maxSize: 1.7f, speed: 1.15f);

            // Larger smoke column rising above forest canopy so Shot 3 (Hero OTS) clearly sees smoke over the treeline
            distantSmokePS = CreateSmokeParticles(dioramaRoot, "Distant_Forest_Smoke_PS",
                ForestCrackWorldPos + new Vector3(1.5f, 1.5f, -1.0f), rate: 8f, minSize: 2.6f, maxSize: 4.8f, speed: 1.9f);

            return posisiA;
        }

        private static void StripUnexpectedSceneComponents(GameObject go)
        {
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);
            foreach (var cam in go.GetComponentsInChildren<Camera>(true))
            {
                if (cam != null && cam.gameObject != go) Object.DestroyImmediate(cam.gameObject);
                else if (cam != null) Object.DestroyImmediate(cam);
            }
            foreach (var al in go.GetComponentsInChildren<AudioListener>(true))
                Object.DestroyImmediate(al);
            foreach (var l in go.GetComponentsInChildren<Light>(true))
            {
                if (l != null && l.gameObject != go) Object.DestroyImmediate(l.gameObject);
                else if (l != null) Object.DestroyImmediate(l);
            }
        }

        private static void CreateWitnessStag(Transform parent, string name, Vector3 localPos, Vector3 localEuler, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Quaternius/Animals/Stag.fbx");
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, parent);
            go.name = name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = Vector3.one * scale;
            StripUnexpectedSceneComponents(go);

            var ac = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Project/Data/AC_Wildlife_Stag.controller");
            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            if (ac != null) anim.runtimeAnimatorController = ac;
        }

        private static void CreateFrozenAntagonist(Transform parent, string name, Material silhouetteMat, Vector3 localPos, Vector3 localEuler, float scale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/character-dig-shovel.fbx");
            GameObject go;
            if (prefab != null)
            {
                go = Object.Instantiate(prefab, parent);
                go.name = name;
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = name;
                go.transform.SetParent(parent, false);
            }

            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = Vector3.one * scale;

            StripUnexpectedSceneComponents(go);
            foreach (var anim in go.GetComponentsInChildren<Animator>(true))
                anim.enabled = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = silhouetteMat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }

        private static void CreatePlantedCrowbar(Transform parent, string name, Material mat, Vector3 localPos, Vector3 localEuler)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(localEuler);

            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaft.name = "Shaft";
            Object.DestroyImmediate(shaft.GetComponent<Collider>());
            shaft.transform.SetParent(root.transform, false);
            shaft.transform.localPosition = new Vector3(0f, 0.58f, 0f);
            shaft.transform.localScale = new Vector3(0.055f, 0.62f, 0.055f);
            shaft.GetComponent<Renderer>().sharedMaterial = mat;

            var hook = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hook.name = "HookHead";
            Object.DestroyImmediate(hook.GetComponent<Collider>());
            hook.transform.SetParent(root.transform, false);
            hook.transform.localPosition = new Vector3(0.09f, 1.18f, 0f);
            hook.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
            hook.transform.localScale = new Vector3(0.24f, 0.05f, 0.06f);
            hook.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void PlacePlantedShovel(Transform parent, string name, Material mat, Vector3 localPos, Vector3 localEuler)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/sekop.fbx");
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, parent);
            go.name = name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = Vector3.one * 0.022f;
            StripUnexpectedSceneComponents(go);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;
        }

        private static void PlacePrefabProp(Transform parent, string name, string assetPath, Vector3 localPos, Vector3 localEuler, Vector3 localScale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, parent);
            go.name = name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            StripUnexpectedSceneComponents(go);
        }

        private static ParticleSystem CreateEmberParticles(Transform parent)
        {
            var go = new GameObject("Crack_Embers_PS");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.12f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.prewarm = true;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 2.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.12f, 1f), new Color(1f, 0.85f, 0.25f, 1f));
            main.gravityModifier = -0.18f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 140;

            var emission = ps.emission;
            emission.rateOverTime = 26f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.15f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.8f, 0.25f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_EmberSpark.mat");
            if (mat != null) r.sharedMaterial = mat;
            return ps;
        }

        private static ParticleSystem CreateSmokeParticles(Transform parent, string name, Vector3 localPos, float rate, float minSize, float maxSize, float speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.prewarm = true;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.4f, 5.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.65f, speed * 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.20f, 0.16f, 0.14f, 0.42f), new Color(0.32f, 0.22f, 0.18f, 0.56f));
            main.gravityModifier = -0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = minSize * 0.45f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.85f));

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 0.45f, 0.18f), 0f), new GradientColorKey(new Color(0.22f, 0.20f, 0.22f), 0.35f), new GradientColorKey(new Color(0.14f, 0.14f, 0.16f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.65f, 0.22f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SmokeParticle.mat");
            if (mat != null) r.sharedMaterial = mat;
            return ps;
        }

        private static CinemachineCamera CreateVCam(Transform parent, string name, float fov, Vector3 worldPos, Vector3 euler)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(euler);

            var vcam = go.AddComponent<CinemachineCamera>();
            var lens = vcam.Lens;
            lens.FieldOfView = fov;
            vcam.Lens = lens;
            return vcam;
        }

        private static void AddShotClip(PlayableDirector director, CinemachineTrack camTrack, CinemachineCamera vcam, string label, double start, double duration)
        {
            var clip = camTrack.CreateClip<CinemachineShot>();
            clip.displayName = label;
            clip.start = start;
            clip.duration = duration;

            var shot = (CinemachineShot)clip.asset;
            shot.VirtualCamera.exposedName = GUID.Generate().ToString();
            director.SetReferenceValue(shot.VirtualCamera.exposedName, vcam);
        }

        private static void AddAudioCue(AudioTrack track, string assetPath, double start, double maxDuration)
        {
            var ac = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            if (ac == null) return;
            var clip = track.CreateClip<AudioPlayableAsset>();
            ((AudioPlayableAsset)clip.asset).clip = ac;
            clip.displayName = ac.name;
            clip.start = start;
            clip.duration = Mathf.Min((float)maxDuration, ac.length);
        }

        private static void BindCameraAnimation(PlayableDirector director, TimelineAsset timeline, GameObject vcamGo, AnimationClip ac, double start, double duration)
        {
            var anim = vcamGo.GetComponent<Animator>();
            if (anim == null) anim = vcamGo.AddComponent<Animator>();
            anim.applyRootMotion = false;

            var track = timeline.CreateTrack<AnimationTrack>(null, $"Anim_{vcamGo.name}");
            track.trackOffset = TrackOffset.ApplyTransformOffsets;
            track.position = Vector3.zero;
            track.rotation = Quaternion.identity;
            director.SetGenericBinding(track, anim);
            var clip = track.CreateClip<AnimationPlayableAsset>();
            ((AnimationPlayableAsset)clip.asset).clip = ac;
            clip.displayName = ac.name;
            clip.start = start;
            clip.duration = duration;
        }

        private static AnimationClip CreateShot1DollyClip()
        {
            Vector3 p0 = new Vector3(18.5f, 5.4f, 53.5f);
            Vector3 p1 = new Vector3(13.8f, 2.5f, 47.9f);
            Vector3 look0 = ForestCrackWorldPos + new Vector3(0f, 0.9f, 0f);
            Vector3 look1 = ForestCrackWorldPos + new Vector3(0f, 0.7f, 0f);
            return SaveTransformClip("Shot1_DollyIn", 3.0f,
                p0, LookEuler(p0, look0),
                p1, LookEuler(p1, look1));
        }

        private static AnimationClip CreateShot2LowCreepClip()
        {
            Vector3 p0 = new Vector3(11.45f, 0.52f, 42.15f);
            Vector3 p1 = new Vector3(11.50f, 0.64f, 42.95f);
            Vector3 look = ForestCrackWorldPos + new Vector3(0f, 1.05f, 0.2f);
            return SaveTransformClip("Shot2_LowCreep", 4.0f,
                p0, LookEuler(p0, look),
                p1, LookEuler(p1, look));
        }

        private static AnimationClip CreateShot3HeroOTSCraneClip()
        {
            Vector3 heroPos = MapLayoutData.PlayerSpawnWorldPos;
            Vector3 p0 = ComputeOtsStartPos(heroPos, ForestCrackWorldPos);
            Vector3 e0 = LookEuler(p0, new Vector3(14.5f, 1.35f, 42.5f));

            Vector3 pMid = new Vector3(31.2f, 6.2f, 23.0f);
            Vector3 eMid = LookEuler(pMid, new Vector3(22.0f, 0.6f, 36.0f));

            Vector3 p1 = heroPos + new Vector3(0.2f, 12.6f, -8.4f);
            Vector3 e1 = new Vector3(48f, 348f, 0f);

            string path = $"{CutsceneDir}/Shot3_OTSCrane.anim";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

            var clip = new AnimationClip { name = "Shot3_OTSCrane" };
            SetVector3Keyframes(clip, "m_LocalPosition", new[]
            {
                (0.0f, p0), (1.7f, pMid), (3.4f, p1)
            });
            SetEulerKeyframes(clip, new[]
            {
                (0.0f, e0), (1.7f, eMid), (3.4f, e1)
            });

            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static Vector3 ComputeOtsStartPos(Vector3 heroPos, Vector3 targetPos)
        {
            Vector3 fwd = targetPos - heroPos;
            fwd.y = 0f;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            return heroPos - fwd * 2.15f + right * 0.72f + Vector3.up * 1.62f;
        }

        private static AnimationClip SaveTransformClip(string clipName, float length, Vector3 p0, Vector3 e0, Vector3 p1, Vector3 e1)
        {
            string path = $"{CutsceneDir}/{clipName}.anim";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

            var clip = new AnimationClip { name = clipName };
            SetVector3Keyframes(clip, "m_LocalPosition", new[] { (0.0f, p0), (length, p1) });
            SetEulerKeyframes(clip, new[] { (0.0f, e0), (length, e1) });
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static void SetVector3Keyframes(AnimationClip clip, string propPrefix, (float t, Vector3 v)[] keys)
        {
            var cx = new AnimationCurve();
            var cy = new AnimationCurve();
            var cz = new AnimationCurve();
            foreach (var k in keys)
            {
                cx.AddKey(k.t, k.v.x);
                cy.AddKey(k.t, k.v.y);
                cz.AddKey(k.t, k.v.z);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), propPrefix + ".x"), cx);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), propPrefix + ".y"), cy);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), propPrefix + ".z"), cz);
        }

        private static void SetEulerKeyframes(AnimationClip clip, (float t, Vector3 e)[] keys)
        {
            // Shortest-angle unwrap across keys so Y never spins 350 degrees
            var unwrapped = new Vector3[keys.Length];
            unwrapped[0] = keys[0].e;
            for (int i = 1; i < keys.Length; i++)
            {
                unwrapped[i] = new Vector3(
                    unwrapped[i - 1].x + Mathf.DeltaAngle(unwrapped[i - 1].x, keys[i].e.x),
                    unwrapped[i - 1].y + Mathf.DeltaAngle(unwrapped[i - 1].y, keys[i].e.y),
                    unwrapped[i - 1].z + Mathf.DeltaAngle(unwrapped[i - 1].z, keys[i].e.z));
            }

            var cx = new AnimationCurve();
            var cy = new AnimationCurve();
            var cz = new AnimationCurve();
            for (int i = 0; i < keys.Length; i++)
            {
                cx.AddKey(keys[i].t, unwrapped[i].x);
                cy.AddKey(keys[i].t, unwrapped[i].y);
                cz.AddKey(keys[i].t, unwrapped[i].z);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "localEulerAnglesRaw.x"), cx);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "localEulerAnglesRaw.y"), cy);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "localEulerAnglesRaw.z"), cz);
        }

        private static Vector3 LookEuler(Vector3 from, Vector3 to)
        {
            return Quaternion.LookRotation((to - from).normalized, Vector3.up).eulerAngles;
        }

        private static Material CreateOrUpdateSilhouetteMaterial()
        {
            string path = $"{CutsceneDir}/Mat_IntroAntagonistSilhouette.mat";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(lit);
            mat.name = "Mat_IntroAntagonistSilhouette";
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.055f, 0.055f, 0.07f, 1f));
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.055f, 0.055f, 0.07f, 1f));
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.22f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateOrUpdateCrackGlowMaterial()
        {
            string path = $"{CutsceneDir}/Mat_IntroCrackGlow.mat";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(lit);
            mat.name = "Mat_IntroCrackGlow";
            var crackTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/tex_crack_decal.png");
            if (crackTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", crackTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", crackTex);
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", crackTex);
            }
            // Alpha-clip so ONLY jagged crack veins render & emit orange glow (zero orange square border!)
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.20f);
            mat.EnableKeyword("_ALPHATEST_ON");
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.90f, 0.32f, 0.04f, 1.0f));
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", new Color(1.0f, 0.38f, 0.04f, 1f) * 4.5f);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material CreateOrUpdateCrackCoreMaterial()
        {
            string path = $"{CutsceneDir}/Mat_IntroCrackCore.mat";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent");
            var mat = new Material(unlit);
            mat.name = "Mat_IntroCrackCore";
            var glowTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/tex_particle_soft_circle.png");
            if (glowTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", glowTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", glowTex);
            }
            ConfigureTransparentUrp(mat);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1.0f, 0.42f, 0.06f, 0.38f));
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void ConfigureTransparentUrp(Material mat)
        {
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        private static NoiseSettings LoadOrCreateShakeNoise()
        {
            var preset = AssetDatabase.LoadAssetAtPath<NoiseSettings>("Packages/com.unity.cinemachine/Presets/Noise/6D Shake.asset");
            if (preset != null) return preset;

            preset = AssetDatabase.LoadAssetAtPath<NoiseSettings>("Packages/com.unity.cinemachine/Presets/Noise/Handheld_normal_mild.asset");
            if (preset != null) return preset;

            string path = $"{CutsceneDir}/Intro_Shake_Noise.asset";
            var existing = AssetDatabase.LoadAssetAtPath<NoiseSettings>(path);
            if (existing != null) return existing;

            var noise = ScriptableObject.CreateInstance<NoiseSettings>();
            noise.PositionNoise = new[]
            {
                new NoiseSettings.TransformNoiseParams
                {
                    X = new NoiseSettings.NoiseParams { Frequency = 3.2f, Amplitude = 0.14f },
                    Y = new NoiseSettings.NoiseParams { Frequency = 4.6f, Amplitude = 0.20f },
                    Z = new NoiseSettings.NoiseParams { Frequency = 2.4f, Amplitude = 0.08f },
                }
            };
            noise.OrientationNoise = new[]
            {
                new NoiseSettings.TransformNoiseParams
                {
                    X = new NoiseSettings.NoiseParams { Frequency = 5.1f, Amplitude = 1.4f },
                    Y = new NoiseSettings.NoiseParams { Frequency = 2.8f, Amplitude = 0.7f },
                    Z = new NoiseSettings.NoiseParams { Frequency = 3.9f, Amplitude = 1.1f },
                }
            };
            AssetDatabase.CreateAsset(noise, path);
            return noise;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/") ?? "Assets";
            string name = Path.GetFileName(assetPath);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
