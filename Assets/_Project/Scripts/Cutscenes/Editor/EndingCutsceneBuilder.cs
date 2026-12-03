using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Unity.Cinemachine;
using Cutscenes;

namespace Cutscenes.EditorTools
{
    /// <summary>
    /// Builds both 3D Ending Cutscenes (Victory_Ending.playable & Defeat_Ending.playable)
    /// inside SampleScene.unity under Cutscene_Ending_Suite.
    /// </summary>
    public static class EndingCutsceneBuilder
    {
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        private const string CutsceneDir = "Assets/_Project/Cutscenes";
        private const string VictoryTimelinePath = CutsceneDir + "/Victory_Ending.playable";
        private const string DefeatTimelinePath = CutsceneDir + "/Defeat_Ending.playable";

        [MenuItem("Api di Bawah Tanah/Build Ending Cutscenes (Win & Lose)")]
        public static void BuildEndingCutscenesMenu()
        {
            BuildEndingCutscenes(restorePreviousScene: true);
        }

        public static void BuildEndingCutscenes(bool restorePreviousScene = false)
        {
            if (Application.isPlaying)
            {
                Debug.LogError("[EndingCutsceneBuilder] Exit Play Mode before building ending cutscenes.");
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

            var oldRoot = GameObject.Find("Cutscene_Ending_Suite");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);

            if (File.Exists(VictoryTimelinePath)) AssetDatabase.DeleteAsset(VictoryTimelinePath);
            if (File.Exists(DefeatTimelinePath)) AssetDatabase.DeleteAsset(DefeatTimelinePath);

            var winTimeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(winTimeline, VictoryTimelinePath);

            var loseTimeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(loseTimeline, DefeatTimelinePath);

            var root = new GameObject("Cutscene_Ending_Suite");
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.None;
            director.playableAsset = winTimeline;

            var controller = root.AddComponent<CutsceneController>();
            var endingDir = root.AddComponent<EndingCutsceneDirector>();

            var mainCam = Camera.main ?? Object.FindFirstObjectByType<Camera>();
            var brain = mainCam != null ? (mainCam.GetComponent<CinemachineBrain>() ?? mainCam.gameObject.AddComponent<CinemachineBrain>()) : null;

            var camRoot = new GameObject("CutsceneCameras_Ending").transform;
            camRoot.SetParent(root.transform, false);

            // Victory Cameras (9.5s)
            var winTrack = winTimeline.CreateTrack<CinemachineTrack>(null, "Victory_Cameras");
            if (brain != null) director.SetGenericBinding(winTrack, brain);

            var w1 = CreateVCam(camRoot, "VCam_Win1_RainRelief", 45f, new Vector3(32.0f, 1.40f, 24.6f), new Vector3(14f, 325f, 0f));
            var w2 = CreateVCam(camRoot, "VCam_Win2_ForestWildlife", 48f, new Vector3(16.0f, 3.2f, 41.0f), new Vector3(18f, 315f, 0f));
            var w3 = CreateVCam(camRoot, "VCam_Win3_VillageSunbreak", 50f, new Vector3(27.2f, 1.55f, 30.0f), new Vector3(14f, 125f, 0f));

            AddShotClip(director, winTrack, w1, "Win1_RainRelief", 0.0, 3.2);
            AddShotClip(director, winTrack, w2, "Win2_ForestWildlife", 3.2, 3.1);
            AddShotClip(director, winTrack, w3, "Win3_VillageSunbreak", 6.3, 3.2);

            // Defeat Cameras (8.5s)
            var loseTrack = loseTimeline.CreateTrack<CinemachineTrack>(null, "Defeat_Cameras");
            if (brain != null) director.SetGenericBinding(loseTrack, brain);

            NoiseSettings shakeNoise = LoadShakeNoise();
            var l1 = CreateVCam(camRoot, "VCam_Lose1_DisasterShake", 44f, new Vector3(38.0f, 2.4f, 22.0f), new Vector3(14f, 130f, 0f));
            if (shakeNoise != null)
            {
                var noise = l1.gameObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
                noise.NoiseProfile = shakeNoise;
                noise.AmplitudeGain = 0.14f;
                noise.FrequencyGain = 1.2f;
            }
            var l2 = CreateVCam(camRoot, "VCam_Lose2_HeroDogHaze", 42f, new Vector3(26.8f, 1.0f, 29.8f), new Vector3(10f, 135f, 0f));
            var l3 = CreateVCam(camRoot, "VCam_Lose3_SmogPullback", 52f, new Vector3(36.0f, 8.5f, 24.0f), new Vector3(28f, 45f, 0f));

            AddShotClip(director, loseTrack, l1, "Lose1_DisasterShake", 0.0, 2.8);
            AddShotClip(director, loseTrack, l2, "Lose2_HeroDogHaze", 2.8, 2.8);
            AddShotClip(director, loseTrack, l3, "Lose3_SmogPullback", 5.6, 2.9);

            // Defeat Diorama Fire Clusters (2x2 Flipbook Alpha-Blended Outer Flames + Additive Hot Yellow Core + Charcoal Smoke)
            var vfxRoot = new GameObject("Ending_Defeat_VFX");
            vfxRoot.transform.SetParent(root.transform, false);
            vfxRoot.SetActive(false);

            Texture2D flameTex = CreateProceduralFlameTexture();
            Texture2D smokeTex = CreateProceduralSmokeTexture();
            Texture2D scorchTex = CreateProceduralScorchTexture();
            Texture2D softCircleTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/tex_particle_soft_circle.png");
            Material sparkAssetMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_EmberSpark.mat");

            // Alpha-blended outer flames prevent bright cream walls/fog from washing fire out into white mist!
            Material flameMat = CreateParticleMat("Mat_EndingDefeatFlame", Color.white, additive: false, flameTex);
            Material flameCoreMat = CreateParticleMat("Mat_EndingDefeatFlameCore", Color.white, additive: true, flameTex);
            Material haloMat = CreateParticleMat("Mat_EndingDefeatHeatHalo", new Color(1.0f, 0.30f, 0.04f, 0.16f), additive: true, softCircleTex);
            Material smogMat = CreateParticleMat("Mat_EndingDefeatSmog", new Color(0.15f, 0.12f, 0.10f, 0.50f), additive: false, smokeTex);
            Material scorchMat = CreateParticleMat("Mat_EndingDefeatScorch", new Color(0.05f, 0.04f, 0.035f, 0.85f), additive: false, scorchTex);
            Material emberMat = CreateParticleMat("Mat_EndingDefeatEmber", new Color(1.0f, 0.55f, 0.14f, 0.92f), additive: true, softCircleTex);
            if (sparkAssetMat == null) sparkAssetMat = emberMat;

            var smogPs = CreateLoopPS(vfxRoot.transform, "Ending_Defeat_Smog_PS", smogMat,
                rate: 10f, radius: 11.0f, lifeMin: 4.2f, lifeMax: 6.4f, sizeMin: 3.2f, sizeMax: 5.5f, speedMin: 0.6f, speedMax: 1.2f);
            ConfigureSmokeMotion(smogPs, 0.55f);

            var emberPs = CreateLoopPS(vfxRoot.transform, "Ending_Defeat_Ember_PS", sparkAssetMat,
                rate: 28f, radius: 10.0f, lifeMin: 1.8f, lifeMax: 3.0f, sizeMin: 0.07f, sizeMax: 0.14f, speedMin: 1.3f, speedMax: 2.8f);
            EnableNoise(emberPs, 1.5f, 0.85f, 1.3f);

            // 6 Natural Layered Wildfire Clusters (default offsets around focus; EndingCutsceneDirector snaps to roofs & ground)
            (Vector3 pos, float scale)[] clusters =
            {
                (new Vector3(-1.8f, 2.75f, 6.6f), 1.35f),
                (new Vector3(6.8f, 0.35f, 5.2f), 1.35f),
                (new Vector3(6.9f, 2.95f, 0.0f), 1.40f),
                (new Vector3(2.2f, 0.30f, 2.8f), 1.30f),
                (new Vector3(-4.8f, 2.55f, -7.8f), 1.25f),
                (new Vector3(7.4f, 0.35f, -4.4f), 1.25f)
            };

            AnimationCurve flameSizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.72f),
                new Keyframe(0.22f, 1.15f),
                new Keyframe(0.70f, 0.65f),
                new Keyframe(1f, 0.14f)
            );

            for (int i = 0; i < clusters.Length; i++)
            {
                float sc = clusters[i].scale;
                var cGo = new GameObject($"Ending_Defeat_FireCluster_{i}");
                cGo.transform.SetParent(vfxRoot.transform, false);
                cGo.transform.localPosition = clusters[i].pos;

                // Soft dark charcoal scorch stain beneath burning structure (at ground y)
                var scorchQ = GameObject.CreatePrimitive(PrimitiveType.Quad);
                scorchQ.name = "ScorchDecal";
                Object.DestroyImmediate(scorchQ.GetComponent<Collider>());
                scorchQ.transform.SetParent(cGo.transform, false);
                scorchQ.transform.localPosition = new Vector3(0f, -clusters[i].pos.y + 0.06f, 0f);
                scorchQ.transform.localRotation = Quaternion.Euler(90f, i * 47f, 0f);
                scorchQ.transform.localScale = new Vector3(4.8f * sc, 4.8f * sc, 1f);
                var sr = scorchQ.GetComponent<Renderer>();
                sr.sharedMaterial = scorchMat;
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // 1. Subtle Warm Bounce Heat Glow (kept low so it never washes out flame silhouettes)
                var haloPs = CreateLoopPS(cGo.transform, "HeatGlow_PS", haloMat,
                    rate: 3f, radius: 0.35f * sc, lifeMin: 0.9f, lifeMax: 1.4f, sizeMin: 2.2f * sc, sizeMax: 3.1f * sc, speedMin: 0.3f, speedMax: 0.7f);
                haloPs.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                ApplyColorGradient(haloPs, new Color(1.0f, 0.32f, 0.03f), new Color(0.75f, 0.12f, 0.01f), 0.20f, 0f);

                // 2. Stylized 2x2 Flipbook Alpha-Blended Outer Flames (vivid crimson-orange tongues, legible against any surface)
                var flamePs = CreateLoopPS(cGo.transform, "Flame_PS", flameMat,
                    rate: 38f, radius: 0.48f * sc, lifeMin: 0.50f, lifeMax: 0.88f, sizeMin: 1.15f * sc, sizeMax: 1.85f * sc, speedMin: 1.8f * sc, speedMax: 3.1f * sc);
                flamePs.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                var fm = flamePs.main;
                fm.startRotation = new ParticleSystem.MinMaxCurve(-0.14f, 0.14f);
                ApplyColorGradient3(flamePs,
                    new Color(1.0f, 0.82f, 0.18f), new Color(1.0f, 0.34f, 0.02f), new Color(0.80f, 0.08f, 0.01f),
                    0.96f, 0f);
                var fSz = flamePs.sizeOverLifetime;
                fSz.enabled = true;
                fSz.size = new ParticleSystem.MinMaxCurve(1f, flameSizeCurve);
                EnableFlameFlipbook(flamePs);
                EnableNoise(flamePs, 0.32f, 1.8f, 1.5f);

                // 3. Hot Golden-Yellow Inner Core Flames (Additive glow inside the center only)
                var corePs = CreateLoopPS(cGo.transform, "InnerCore_PS", flameCoreMat,
                    rate: 24f, radius: 0.24f * sc, lifeMin: 0.36f, lifeMax: 0.62f, sizeMin: 0.65f * sc, sizeMax: 1.05f * sc, speedMin: 1.2f * sc, speedMax: 2.0f * sc);
                corePs.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                var cm = corePs.main;
                cm.startRotation = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
                ApplyColorGradient(corePs, new Color(1.0f, 0.96f, 0.55f), new Color(1.0f, 0.56f, 0.08f), 0.82f, 0f);
                var cSz = corePs.sizeOverLifetime;
                cSz.enabled = true;
                cSz.size = new ParticleSystem.MinMaxCurve(1f, flameSizeCurve);
                EnableFlameFlipbook(corePs);
                EnableNoise(corePs, 0.25f, 2.0f, 1.5f);

                // 4. Swirling Rising Embers
                var sparkPs = CreateLoopPS(cGo.transform, "Sparks_PS", sparkAssetMat,
                    rate: 16f, radius: 0.75f * sc, lifeMin: 1.4f, lifeMax: 2.4f, sizeMin: 0.06f * sc, sizeMax: 0.12f * sc, speedMin: 1.6f * sc, speedMax: 3.3f * sc);
                sparkPs.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                ApplyColorGradient(sparkPs, new Color(1.0f, 0.90f, 0.38f), new Color(1.0f, 0.32f, 0.04f), 0.95f, 0f);
                EnableNoise(sparkPs, 1.6f, 0.9f, 1.4f);

                // 5. Continuous Overlapping Dark Charcoal Smoke Columns rising out of flame tips
                var darkPlume = CreateLoopPS(cGo.transform, "PlumeSmoke_PS", smogMat,
                    rate: 12f, radius: 0.75f * sc, lifeMin: 4.4f, lifeMax: 6.8f, sizeMin: 1.75f * sc, sizeMax: 2.75f * sc, speedMin: 1.2f * sc, speedMax: 2.0f * sc);
                darkPlume.transform.localPosition = new Vector3(0f, 1.45f, 0f);
                ApplyColorGradient(darkPlume, new Color(0.14f, 0.11f, 0.09f), new Color(0.32f, 0.27f, 0.23f), 0.44f, 0f);
                ConfigureSmokeMotion(darkPlume, 0.65f);
                var dSz = darkPlume.sizeOverLifetime;
                dSz.enabled = true;
                dSz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.70f, 1f, 2.35f));

                if (i < 4)
                {
                    var lGo = new GameObject("FireLight");
                    lGo.transform.SetParent(cGo.transform, false);
                    lGo.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                    var pt = lGo.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = new Color(1.0f, 0.40f, 0.06f, 1f);
                    pt.range = 17f;
                    pt.intensity = 4.5f * sc;
                    pt.shadows = LightShadows.None;
                }
            }

            // Wide Wind-Driven Swirling Karhutla Ember & Ash Storm
            var ashGo = new GameObject("Ending_Defeat_AshStorm_PS");
            ashGo.transform.SetParent(vfxRoot.transform, false);
            ashGo.transform.localPosition = new Vector3(0f, 4.5f, 0f);
            var ashPs = ashGo.AddComponent<ParticleSystem>();
            var am = ashPs.main;
            am.loop = true;
            am.playOnAwake = false;
            am.prewarm = true;
            am.maxParticles = 380;
            am.simulationSpace = ParticleSystemSimulationSpace.World;
            am.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 4.0f);
            am.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
            am.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.15f);
            am.gravityModifier = 0.05f;
            var aem = ashPs.emission; aem.enabled = true; aem.rateOverTime = 75f;
            var ashShape = ashPs.shape;
            ashShape.shapeType = ParticleSystemShapeType.Box;
            ashShape.scale = new Vector3(44f, 9f, 44f);
            var avel = ashPs.velocityOverLifetime;
            avel.enabled = true;
            avel.space = ParticleSystemSimulationSpace.World;
            avel.x = new ParticleSystem.MinMaxCurve(2.5f, 4.2f);
            avel.y = new ParticleSystem.MinMaxCurve(-0.5f, 0.6f);
            avel.z = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            ApplyColorGradient(ashPs, new Color(1.0f, 0.56f, 0.16f), new Color(0.20f, 0.16f, 0.13f), 0.88f, 0f);
            EnableNoise(ashPs, 1.4f, 0.75f, 1.1f);
            var aRen = ashPs.GetComponent<ParticleSystemRenderer>();
            aRen.sharedMaterial = emberMat;
            aRen.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Audio Source
            var ambGo = new GameObject("Ending_AmbienceAudio");
            ambGo.transform.SetParent(root.transform, false);
            var ambSrc = ambGo.AddComponent<AudioSource>();
            ambSrc.playOnAwake = false;
            ambSrc.spatialBlend = 0f;
            var ambClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/ambience_peat_swamp.ogg");

            // Wire serialized fields on EndingCutsceneDirector
            var so = new SerializedObject(endingDir);
            so.FindProperty("controller").objectReferenceValue = controller;
            so.FindProperty("victoryTimeline").objectReferenceValue = winTimeline;
            so.FindProperty("defeatTimeline").objectReferenceValue = loseTimeline;
            so.FindProperty("defeatVfxRoot").objectReferenceValue = vfxRoot;
            so.FindProperty("defeatSmogPS").objectReferenceValue = smogPs;
            so.FindProperty("defeatEmberPS").objectReferenceValue = emberPs;
            so.FindProperty("ambienceSource").objectReferenceValue = ambSrc;
            so.FindProperty("ambienceClip").objectReferenceValue = ambClip;
            var dl = GameObject.Find("Directional Light");
            if (dl != null) so.FindProperty("directionalLight").objectReferenceValue = dl.GetComponent<Light>();
            so.ApplyModifiedPropertiesWithoutUndo();

            ExtractAndWireVictoryAnimation();

            EditorUtility.SetDirty(winTimeline);
            EditorUtility.SetDirty(loseTimeline);
            EditorUtility.SetDirty(root);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());

            Debug.Log("[EndingCutsceneBuilder] Built Victory_Ending (9.5s) & Defeat_Ending (8.5s) in SampleScene.unity.");

            if (restorePreviousScene && openedSample && !string.IsNullOrEmpty(prevScenePath) && File.Exists(prevScenePath))
            {
                EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
            }
        }

        private static CinemachineCamera CreateVCam(Transform parent, string name, float fov, Vector3 pos, Vector3 euler)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
            var vcam = go.AddComponent<CinemachineCamera>();
            var lens = vcam.Lens;
            lens.FieldOfView = fov;
            lens.NearClipPlane = 0.2f;
            lens.FarClipPlane = 260f;
            vcam.Lens = lens;
            return vcam;
        }

        private static void AddShotClip(PlayableDirector director, CinemachineTrack track, CinemachineCamera vcam, string displayName, double start, double duration)
        {
            var clip = track.CreateClip<CinemachineShot>();
            clip.displayName = displayName;
            clip.start = start;
            clip.duration = duration;
            var shot = (CinemachineShot)clip.asset;
            shot.VirtualCamera.exposedName = GUID.Generate().ToString();
            director.SetReferenceValue(shot.VirtualCamera.exposedName, vcam);
        }

        private static NoiseSettings LoadShakeNoise()
        {
            return AssetDatabase.LoadAssetAtPath<NoiseSettings>("Packages/com.unity.cinemachine/Presets/Noise/6D Shake.asset")
                ?? AssetDatabase.LoadAssetAtPath<NoiseSettings>("Packages/com.unity.cinemachine/Presets/Noise/Handheld_normal_mild.asset")
                ?? AssetDatabase.LoadAssetAtPath<NoiseSettings>(CutsceneDir + "/Intro_Shake_Noise.asset");
        }

        private static Material CreateParticleMat(string matName, Color tint, bool additive, Texture2D customTex = null)
        {
            string path = $"{CutsceneDir}/{matName}.mat";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            var mat = new Material(sh) { name = matName };
            var tex = customTex != null ? customTex : AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/tex_particle_soft_circle.png");
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static float SmoothRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D CreateProceduralFlameTexture()
        {
            // 256x256 2x2 animated flipbook of 4 distinct stylized S-wave multi-tongue flames (bulbous base + curved licking tips)
            string path = $"{CutsceneDir}/Tex_DefeatFlameOrganic.png";
            const int tile = 128;
            const int S = tile * 2;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color[S * S];

            float[] phases = { 0.0f, 1.6f, 3.2f, 4.8f };
            float[] leans = { -0.14f, 0.10f, 0.15f, -0.10f };

            for (int ty = 0; ty < 2; ty++)
            {
                for (int tx = 0; tx < 2; tx++)
                {
                    int idx = ty * 2 + tx;
                    float ph = phases[idx];
                    float lean = leans[idx];
                    float seed = idx * 7.3f;

                    for (int y = 0; y < tile; y++)
                    {
                        float v = (float)y / (tile - 1); // 0=base, 1=tip
                        for (int x = 0; x < tile; x++)
                        {
                            float u = (float)x / (tile - 1) * 2f - 1f;
                            float nEdge = (Mathf.PerlinNoise((u + 2f) * 3.0f + seed, v * 3.6f + seed) - 0.5f) * 0.12f;

                            // Unified rounded fiery base cauldron (keeps bottom fat and cohesive)
                            float dBase = Mathf.Sqrt(Mathf.Pow((u + nEdge * 0.4f) / 0.44f, 2f) + Mathf.Pow((v - 0.25f) / 0.20f, 2f));
                            float aBase = SmoothRange(1.06f, 0.80f, dBase);

                            // Main tall S-curved center flame tongue
                            float sway = lean * Mathf.Max(0f, v - 0.12f) + Mathf.Sin(v * 6.2f + ph) * 0.19f * Mathf.Max(0f, v - 0.16f);
                            float tMain = Mathf.Clamp01((v - 0.14f) / 0.76f);
                            float halfW = 0.36f * Mathf.Pow(1f - tMain, 0.78f) + 0.02f;
                            float dMain = Mathf.Abs(u - sway + nEdge * 0.45f) / halfW;
                            float aMain = SmoothRange(1.06f, 0.76f, dMain) * SmoothRange(0.10f, 0.24f, v) * SmoothRange(0.92f, 0.80f, v);

                            // Left curving shoulder tongue
                            float lv = Mathf.Clamp01((v - 0.18f) / 0.50f);
                            float lc = -0.24f - 0.16f * Mathf.Sin(lv * Mathf.PI * 0.85f) + Mathf.Sin(lv * 4.5f + ph) * 0.05f;
                            float lw = 0.18f * Mathf.Sin(lv * Mathf.PI) + 0.015f;
                            float dLeft = Mathf.Abs(u - lc + nEdge * 0.3f) / lw;
                            float aLeft = (lv > 0.01f && lv < 0.99f) ? SmoothRange(1.05f, 0.75f, dLeft) : 0f;

                            // Right curving shoulder tongue
                            float rv = Mathf.Clamp01((v - 0.20f) / 0.52f);
                            float rc = 0.25f + 0.16f * Mathf.Sin(rv * Mathf.PI * 0.85f) + Mathf.Sin(rv * 4.8f + ph + 1.8f) * 0.05f;
                            float rw = 0.17f * Mathf.Sin(rv * Mathf.PI) + 0.015f;
                            float dRight = Mathf.Abs(u - rc + nEdge * 0.3f) / rw;
                            float aRight = (rv > 0.01f && rv < 0.99f) ? SmoothRange(1.05f, 0.75f, dRight) : 0f;

                            // Detached rising ember-flame tip on alternating frames
                            float aTip = 0f;
                            if (idx % 2 == 1)
                            {
                                float txTip = sway * 0.9f + lean * 0.15f;
                                float dTip = Mathf.Sqrt(Mathf.Pow((u - txTip) / 0.075f, 2f) + Mathf.Pow((v - 0.90f) / 0.07f, 2f));
                                aTip = SmoothRange(1.05f, 0.65f, dTip);
                            }

                            // Strict smooth margin so tile borders have alpha=0 (zero visible quads)
                            float border = SmoothRange(0.96f, 0.84f, Mathf.Max(Mathf.Abs(u), Mathf.Abs(v * 2f - 1f)));
                            float a = Mathf.Clamp01(Mathf.Max(Mathf.Max(aBase, aMain), Mathf.Max(aTip, Mathf.Max(aLeft, aRight))) * border);

                            float coreHeat = Mathf.Clamp01(1.0f - Mathf.Min(dBase, dMain) * 0.42f) * (1f - v * 0.18f);
                            float rgb = Mathf.Lerp(0.86f, 1.0f, coreHeat);
                            px[(ty * tile + y) * S + (tx * tile + x)] = new Color(rgb, rgb, rgb, a);
                        }
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null) { imp.wrapMode = TextureWrapMode.Clamp; imp.alphaIsTransparency = true; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void EnableFlameFlipbook(ParticleSystem ps)
        {
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = 2;
            tsa.numTilesY = 2;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.99f));
            tsa.cycleCount = 2;
        }

        private static Texture2D CreateProceduralSmokeTexture()
        {
            string path = $"{CutsceneDir}/Tex_DefeatSmokeSoft.png";
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                float ny = (float)y / (S - 1) * 2f - 1f;
                for (int x = 0; x < S; x++)
                {
                    float nx = (float)x / (S - 1) * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    float n1 = Mathf.PerlinNoise((nx + 2.3f) * 2.1f, (ny + 1.7f) * 2.1f);
                    float n2 = Mathf.PerlinNoise((nx + 5.1f) * 4.4f, (ny + 3.9f) * 4.4f) * 0.5f;
                    float fbm = (n1 + n2) / 1.5f;
                    float mask = SmoothRange(0.95f, 0.12f, Mathf.Sqrt(r2));
                    float a = Mathf.Clamp01(mask * Mathf.Lerp(0.35f, 1.15f, fbm));
                    float tone = Mathf.Lerp(0.72f, 1.0f, fbm);
                    px[y * S + x] = new Color(tone, tone, tone, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null) { imp.wrapMode = TextureWrapMode.Clamp; imp.alphaIsTransparency = true; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D CreateProceduralScorchTexture()
        {
            string path = $"{CutsceneDir}/Tex_DefeatScorchRadial.png";
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                float ny = (float)y / (S - 1) * 2f - 1f;
                for (int x = 0; x < S; x++)
                {
                    float nx = (float)x / (S - 1) * 2f - 1f;
                    float n = Mathf.PerlinNoise((nx + 4.2f) * 2.8f, (ny + 6.1f) * 2.8f);
                    float dist = Mathf.Sqrt(nx * nx + ny * ny) + (n - 0.5f) * 0.38f;
                    float a = SmoothRange(0.88f, 0.15f, dist);
                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null) { imp.wrapMode = TextureWrapMode.Clamp; imp.alphaIsTransparency = true; imp.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void EnableNoise(ParticleSystem ps, float strength, float freq, float scroll)
        {
            var n = ps.noise;
            n.enabled = true;
            n.strength = strength;
            n.frequency = freq;
            n.scrollSpeed = scroll;
            n.quality = ParticleSystemNoiseQuality.Medium;
        }

        private static void ConfigureSmokeMotion(ParticleSystem ps, float noiseStrength)
        {
            var main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.283f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
            vel.y = new ParticleSystem.MinMaxCurve(0.40f, 0.90f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.20f, 0.30f);
            EnableNoise(ps, noiseStrength, 0.45f, 0.35f);
        }

        private static ParticleSystem CreateLoopPS(
            Transform parent, string name, Material mat,
            float rate, float radius, float lifeMin, float lifeMax,
            float sizeMin, float sizeMax, float speedMin, float speedMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.gravityModifier = -0.02f;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = g;

            var ren = ps.GetComponent<ParticleSystemRenderer>();
            ren.sharedMaterial = mat;
            ren.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        private static void ApplyColorGradient3(ParticleSystem ps, Color c0, Color c1, Color c2, float startAlpha, float endAlpha)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(c0, 0f), new GradientColorKey(c1, 0.52f), new GradientColorKey(c2, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(startAlpha, 0.18f), new GradientAlphaKey(endAlpha, 1f) }
            );
            col.color = g;
        }

        private static void ApplyColorGradient(ParticleSystem ps, Color startCol, Color endCol, float startAlpha, float endAlpha)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(startCol, 0f), new GradientColorKey(endCol, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(startAlpha, 0.2f), new GradientAlphaKey(endAlpha, 1f) }
            );
            col.color = g;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath)?.Replace("\\", "/") ?? "Assets";
            string name = Path.GetFileName(assetPath);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        [MenuItem("Api di Bawah Tanah/Extract & Wire Victory Character Animation")]
        public static void ExtractAndWireVictoryAnimation()
        {
            const string fbxPath = "Assets/_Project/Models/CutSceneEnd.fbx";
            const string outAnimPath = "Assets/_Project/Animations/Player_Victory_End.anim";
            const string ctrlPath = "Assets/_Project/Animations/PlayerAnimatorController.controller";

            var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            AnimationClip srcClip = null;
            foreach (var a in assets)
            {
                if (a is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    if (clip.name.Contains("WinGame") || srcClip == null)
                    {
                        srcClip = clip;
                        if (clip.name.Contains("WinGame")) break;
                    }
                }
            }
            if (srcClip == null)
            {
                Debug.LogWarning($"[EndingCutsceneBuilder] No AnimationClip found inside {fbxPath}.");
                return;
            }

            if (File.Exists(outAnimPath)) AssetDatabase.DeleteAsset(outAnimPath);

            var retargeted = new AnimationClip { name = "Player_Victory_End" };
            var bindings = AnimationUtility.GetCurveBindings(srcClip);
            int copied = 0;
            foreach (var b in bindings)
            {
                string path = b.path;
                if (path.StartsWith("character-worker/")) path = path.Substring("character-worker/".Length);
                else if (path == "character-worker") path = "";

                if (b.type == typeof(Camera) ||
                    path.StartsWith("Camera") || path.StartsWith("Light") ||
                    path.StartsWith("Cube") || path.StartsWith("Cylinder") ||
                    path.Contains("Semprotan") || path.Contains("Nozzle_") || path.Contains("Water_Spray"))
                {
                    continue;
                }

                var curve = AnimationUtility.GetEditorCurve(srcClip, b);
                var nb = b;
                nb.path = path;
                AnimationUtility.SetEditorCurve(retargeted, nb, curve);
                copied++;
            }

            var settings = AnimationUtility.GetAnimationClipSettings(retargeted);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(retargeted, settings);
            AssetDatabase.CreateAsset(retargeted, outAnimPath);

            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (ac == null || ac.layers == null || ac.layers.Length == 0)
            {
                Debug.LogWarning($"[EndingCutsceneBuilder] AnimatorController not found at {ctrlPath}.");
                return;
            }

            bool hasParam = false;
            foreach (var p in ac.parameters)
            {
                if (p.name == "IsVictory") { hasParam = true; break; }
            }
            if (!hasParam) ac.AddParameter("IsVictory", AnimatorControllerParameterType.Bool);

            var sm = ac.layers[0].stateMachine;
            AnimatorState victoryState = null;
            AnimatorState idleState = null;
            foreach (var s in sm.states)
            {
                if (s.state.name == "Victory_End") victoryState = s.state;
                else if (s.state.name == "Idle") idleState = s.state;
            }
            if (victoryState == null) victoryState = sm.AddState("Victory_End", new Vector3(340f, -120f, 0f));
            victoryState.motion = retargeted;
            victoryState.speed = 1f;
            victoryState.writeDefaultValues = true;

            bool hasAnyToVictory = false;
            foreach (var t in sm.anyStateTransitions)
            {
                if (t.destinationState == victoryState) { hasAnyToVictory = true; break; }
            }
            if (!hasAnyToVictory)
            {
                var tr = sm.AddAnyStateTransition(victoryState);
                tr.hasExitTime = false;
                tr.duration = 0.22f;
                tr.canTransitionToSelf = false;
                tr.AddCondition(AnimatorConditionMode.If, 0f, "IsVictory");
            }

            if (idleState != null)
            {
                bool hasBackToIdle = false;
                foreach (var t in victoryState.transitions)
                {
                    if (t.destinationState == idleState) { hasBackToIdle = true; break; }
                }
                if (!hasBackToIdle)
                {
                    var trBack = victoryState.AddTransition(idleState);
                    trBack.hasExitTime = false;
                    trBack.duration = 0.15f;
                    trBack.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsVictory");
                }
            }

            EditorUtility.SetDirty(retargeted);
            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            Debug.Log($"[EndingCutsceneBuilder] Extracted 'Player_Victory_End.anim' ({srcClip.length:F2}s, {copied} curves) and wired to PlayerAnimatorController.");
        }
    }
}
