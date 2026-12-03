using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using TMPro;
using ApiDiBawahTanah.MainMenu;

namespace ApiDiBawahTanah.Editor
{
    /// <summary>
    /// Builds V3 Cinematic Living Kalimantan Peatland Diorama in MainMenu.unity (A + B + C):
    /// - A: 100% Organic seamless peatland terrain (NO square checkerboard grid & NO zigzag river!),
    ///      smooth flowing S-curve Crystal Teal-Blue river, distant Kalimantan mountain silhouettes,
    ///      glowing Golden Hour Sun Disc + soft halo, and drifting low-poly sunset clouds.
    /// - B: Living action scene — Firefighter actively spraying a high-pressure water jet + mist + sizzling steam
    ///      onto roaring peat fire across the dug firebreak trench, alert K-9 companion, waving Merah Putih flag,
    ///      tall billowing wildfire smoke columns, and full-screen drifting ash flakes & glowing cinders.
    /// - C: Cinematic Title-to-Menu camera glide (y=11.5, pitch=3° panoramic sky/canopy/smoke -> y=2.65, pitch=13° valley).
    /// </summary>
    public static class MainMenuDioramaBuilder
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        private const string SkyTexPath = "Assets/_Project/Data/Tex_MainMenuSunsetSky.png";
        private const string SkyMatPath = "Assets/_Project/Data/Mat_MainMenuSunsetSky.mat";
        private const string SunTexPath = "Assets/_Project/Data/Tex_MainMenuSunGlow.png";
        private const string SunMatPath = "Assets/_Project/Data/Mat_MainMenuSunGlow.mat";
        private const string ScrimTexPath = "Assets/_Project/Data/Tex_LeftMenuScrim.png";
        private const string VolumeProfilePath = "Assets/Settings/MainMenuProfile.asset";

        private const float MenuStartCameraY = 11.5f;
        private const float MenuStartCameraPitch = 3.0f;
        private const float MenuLandedCameraY = 2.65f;
        private const float MenuLandedCameraPitch = 13.0f;
        private const float MenuCameraZ = -11.5f;
        private const float BaseGroundY = -1.32f;

        private class PeatPalette
        {
            public Material[] canopies;
            public Material barkDark;
            public Material barkMed;
            public Material woodInner;
            public Material swampBoulder;
            public Material swampMoss;
            public Material charredPeat;
            public Material charredStone;
            public Material wiltedCanopy;
            public Material lushMeadowTiled;
            public Material mossBankTiled;
            public Material dryFringeTiled;
            public Material burnedPeatTiled;
            public Material villageSoilTiled;
            public Material mountainNear;
            public Material mountainFar;
            public Material cloudWarm;
        }

        [MenuItem("Api di Bawah Tanah/Build MainMenu 3D Diorama")]
        public static void BuildMainMenuDiorama()
        {
            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.path != MainMenuScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                activeScene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            }

            CleanupPreviousBuild();

            // 1. Crisp Golden Hour Sunset Lighting, Atmospheric Horizon Fog & Camera Angle
            var cam = SetupCameraAndLighting();
            var volumeProfile = SetupPostProcessingVolume();

            // 2. Rich Golden Hour Sunset Sky Dome
            CreateGoldenHourSkyDome();

            // 3. Root Diorama Container
            var dioramaRoot = new GameObject("Menu_Diorama_Root");
            Undo.RegisterCreatedObjectUndo(dioramaRoot, "Build MainMenu 3D Diorama V3");

            var palette = LoadPeatPalette();
            var swayingTrees = new List<Transform>();
            var floatingProps = new List<Transform>();
            var flickerLights = new List<Light>();
            var driftingClouds = new List<Transform>();
            var wavingFlags = new List<Transform>();

            BuildOrganicValleyAndSmoothRiver(dioramaRoot.transform, palette, floatingProps);
            BuildSunsetSunCloudsAndMountains(dioramaRoot.transform, palette, driftingClouds);
            BuildKalimantanVillage(dioramaRoot.transform, palette, flickerLights, wavingFlags);
            BuildLushForestAndRiverbanks(dioramaRoot.transform, palette, swayingTrees);
            var heroAnim = BuildHeroFirefighterActionAndWildlife(dioramaRoot.transform, out Renderer nozzleTipRend, out Transform sprayRootTr);
            BuildRoaringWildfiresSmokeAndAsh(dioramaRoot.transform, palette, flickerLights);

            // 4. Sync TitleToMainMenuTransition camera heights + pitches & attach MenuDioramaAnimator
            var transition = Object.FindAnyObjectByType<TitleToMainMenuTransition>(FindObjectsInactive.Include);
            if (transition != null)
            {
                var soTrans = new SerializedObject(transition);
                var startYProp = soTrans.FindProperty("startCameraY");
                var menuYProp = soTrans.FindProperty("menuCameraY");
                var startPitchProp = soTrans.FindProperty("startCameraPitch");
                var menuPitchProp = soTrans.FindProperty("menuCameraPitch");
                if (startYProp != null) startYProp.floatValue = MenuStartCameraY;
                if (menuYProp != null) menuYProp.floatValue = MenuLandedCameraY;
                if (startPitchProp != null) startPitchProp.floatValue = MenuStartCameraPitch;
                if (menuPitchProp != null) menuPitchProp.floatValue = MenuLandedCameraPitch;
                soTrans.ApplyModifiedPropertiesWithoutUndo();
            }

            var animator = dioramaRoot.AddComponent<MenuDioramaAnimator>();
            animator.SetReferences(
                transition,
                cam != null ? cam.transform : null,
                new Vector3(0f, MenuLandedCameraY, MenuCameraZ),
                new Vector3(MenuLandedCameraPitch, 0f, 0f),
                swayingTrees,
                floatingProps,
                flickerLights,
                driftingClouds,
                wavingFlags,
                heroAnim,
                nozzleTipRend,
                sprayRootTr);

            // 5. UI Polish: Subtle Left Gradient Scrim (BestRecord_Badge stays removed!), About & Settings
            SetupMenuUIEnhancements(volumeProfile);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            Debug.Log("<color=green>[MainMenuDioramaBuilder] V3 Cinematic Kalimantan Peatland Diorama selesai dibangun dan disimpan!</color>");
        }

        private static PeatPalette LoadPeatPalette()
        {
            var canopiesList = new List<Material>();
            string[] canopyPaths =
            {
                "Assets/_Project/Data/Mat_TropicalCanopyBright.mat",
                "Assets/_Project/Data/Mat_TropicalCanopyMed.mat",
                "Assets/_Project/Data/Mat_TropicalCanopyDark.mat"
            };
            foreach (var p in canopyPaths)
            {
                var m = LoadMat(p);
                if (m != null) canopiesList.Add(m);
            }

            var peatBase = LoadMat("Assets/_Project/Data/Mat_PeatGround.mat");
            var dryBase = LoadMat("Assets/_Project/Data/Mat_DryPeat.mat");
            var charredBase = LoadMat("Assets/_Project/Data/Mat_CharredPeat.mat");
            var villageBase = LoadMat("Assets/_Project/Data/Mat_VillageGround.mat");

            var boulder = LoadMat("Assets/_Project/Data/Mat_SwampBoulder.mat");
            if (boulder == null) boulder = LoadMat("Assets/_Project/Data/Mat_BorderCliff.mat");

            var moss = LoadMat("Assets/_Project/Data/Mat_SwampMoss.mat");
            if (moss == null) moss = peatBase;

            var barkDark = LoadMat("Assets/_Project/Data/Mat_TropicalBarkDark.mat");
            if (barkDark == null) barkDark = charredBase;

            var barkMed = LoadMat("Assets/_Project/Data/Mat_TropicalBarkMed.mat");
            if (barkMed == null) barkMed = LoadMat("Assets/_Project/Data/Mat_BridgeWood.mat");

            return new PeatPalette
            {
                canopies = canopiesList.ToArray(),
                barkDark = barkDark,
                barkMed = barkMed,
                woodInner = LoadMat("Assets/_Project/Data/Mat_House_Planks.mat"),
                swampBoulder = boulder,
                swampMoss = moss,
                charredPeat = charredBase,
                charredStone = CreateOrUpdateSolidMat("Assets/_Project/Data/Mat_CharredStone.mat", new Color(0.18f, 0.16f, 0.15f), 0.06f),
                wiltedCanopy = CreateOrUpdateSolidMat("Assets/_Project/Data/Mat_WiltedFringeCanopy.mat", new Color(0.36f, 0.27f, 0.14f), 0.08f),
                lushMeadowTiled = CreateOrUpdateTiledGroundMat("Assets/_Project/Data/Mat_MenuLushMeadow.mat", peatBase, new Color(0.36f, 0.65f, 0.23f), Vector2.one),
                mossBankTiled = CreateOrUpdateTiledGroundMat("Assets/_Project/Data/Mat_MenuMossBank.mat", peatBase, new Color(0.27f, 0.52f, 0.19f), new Vector2(4f, 4f)),
                dryFringeTiled = CreateOrUpdateTiledGroundMat("Assets/_Project/Data/Mat_MenuDryFringe.mat", dryBase != null ? dryBase : peatBase, new Color(0.58f, 0.43f, 0.25f), Vector2.one),
                burnedPeatTiled = CreateOrUpdateTiledGroundMat("Assets/_Project/Data/Mat_MenuBurnedPeat.mat", charredBase != null ? charredBase : peatBase, new Color(0.16f, 0.14f, 0.13f), Vector2.one),
                villageSoilTiled = CreateOrUpdateTiledGroundMat("Assets/_Project/Data/Mat_MenuVillageSoil.mat", villageBase != null ? villageBase : dryBase, new Color(0.64f, 0.49f, 0.31f), Vector2.one),
                mountainNear = CreateOrUpdateSolidMat("Assets/_Project/Data/Mat_MenuMountainNear.mat", new Color(0.21f, 0.33f, 0.24f), 0.04f),
                mountainFar = CreateOrUpdateSolidMat("Assets/_Project/Data/Mat_MenuMountainFar.mat", new Color(0.36f, 0.35f, 0.33f), 0.02f),
                cloudWarm = CreateOrUpdateCloudMat("Assets/_Project/Data/Mat_MenuCloudWarm.mat", new Color(1.0f, 0.94f, 0.84f))
            };
        }

        private static void CleanupPreviousBuild()
        {
            DestroyIfExists("Menu_Diorama_Root");
            DestroyIfExists("Menu_Sky_Dome");
            DestroyIfExists("Menu_Global_Volume");

            var canvas = GameObject.Find("Canvas");
            if (canvas == null) return;

            var toDelete = new List<GameObject>();
            foreach (var tr in canvas.GetComponentsInChildren<Transform>(true))
            {
                if (tr == null) continue;
                if (tr.name == "BestRecord_Badge" ||
                    tr.name == "LeftMenu_GradientScrim" ||
                    tr.name == "AboutContent_Root" ||
                    tr.name == "Row_ResetTutorial" ||
                    tr.name == "PanelStyledBackground" ||
                    tr.name == "HoverFireRing")
                {
                    toDelete.Add(tr.gameObject);
                }
            }
            foreach (var go in toDelete)
            {
                if (go != null) Object.DestroyImmediate(go);
            }

            foreach (var panel in canvas.GetComponentsInChildren<ProceduralUIPanel>(true))
            {
                if (panel == null) continue;
                panel.enabled = false;
                panel.enabled = true;
            }
        }

        private static void DestroyIfExists(string name)
        {
            var go = GameObject.Find(name);
            if (go != null) Object.DestroyImmediate(go);
        }

        private static Camera SetupCameraAndLighting()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = GameObject.Find("Main Camera");
                if (camGo != null) cam = camGo.GetComponent<Camera>();
            }

            if (cam != null)
            {
                Undo.RecordObject(cam, "Configure MainMenu Camera V3");
                cam.transform.position = new Vector3(0f, MenuStartCameraY, MenuCameraZ);
                cam.transform.rotation = Quaternion.Euler(MenuStartCameraPitch, 0f, 0f);
                cam.fieldOfView = 48f;
                cam.nearClipPlane = 0.2f;
                cam.farClipPlane = 220f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.88f, 0.68f, 0.45f, 1f);

                var camData = cam.GetComponent<UniversalAdditionalCameraData>();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                }
            }

            var lightGo = GameObject.Find("Directional Light");
            if (lightGo != null)
            {
                var dirLight = lightGo.GetComponent<Light>();
                if (dirLight != null)
                {
                    Undo.RecordObject(dirLight, "Configure Golden Hour Sunset Light");
                    dirLight.color = new Color(1.0f, 0.86f, 0.62f);
                    dirLight.intensity = 1.42f;
                    dirLight.shadows = LightShadows.Soft;
                    dirLight.shadowStrength = 0.72f;
                }
                lightGo.transform.rotation = Quaternion.Euler(28f, -38f, 0f);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.78f, 0.92f);
            RenderSettings.ambientEquatorColor = new Color(0.95f, 0.80f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.28f, 0.19f);
            RenderSettings.ambientIntensity = 1.12f;

            // Warm sunset horizon haze: keeps foreground & midground 100% crisp, softens distant mountain ridges at 55..135m
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.94f, 0.73f, 0.49f);
            RenderSettings.fogStartDistance = 54f;
            RenderSettings.fogEndDistance = 138f;

            return cam;
        }

        [MenuItem("Api di Bawah Tanah/Restore MainMenu Volume Profile")]
        public static void RestoreMainMenuProfileMenu()
        {
            var profile = CreateOrRepairMainMenuVolumeProfile();
            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.path != "Assets/Scenes/MainMenu.unity")
            {
                activeScene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            }

            var volGo = GameObject.Find("Menu_Global_Volume");
            if (volGo == null) volGo = new GameObject("Menu_Global_Volume");
            var vol = volGo.GetComponent<Volume>() ?? volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
            vol.priority = 1f;
            EditorUtility.SetDirty(volGo);
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("<color=green>[MainMenuDioramaBuilder] MainMenuProfile.asset & Menu_Global_Volume berhasil dipulihkan!</color>");
        }

        private static VolumeProfile CreateOrRepairMainMenuVolumeProfile()
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath) != null)
            {
                AssetDatabase.DeleteAsset(VolumeProfilePath);
            }

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            T AddPersisted<T>() where T : VolumeComponent
            {
                var c = profile.Add<T>(true);
                c.name = typeof(T).Name;
                if (!AssetDatabase.IsSubAsset(c))
                {
                    AssetDatabase.AddObjectToAsset(c, profile);
                }
                return c;
            }

            var tonemap = AddPersisted<Tonemapping>();
            tonemap.active = true;
            tonemap.mode.overrideState = true;
            tonemap.mode.value = TonemappingMode.Neutral;

            var wb = AddPersisted<WhiteBalance>();
            wb.active = true;
            wb.temperature.overrideState = true;
            wb.temperature.value = 12f;
            wb.tint.overrideState = true;
            wb.tint.value = 3f;

            var colorAdj = AddPersisted<ColorAdjustments>();
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.15f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 18f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 17f;
            colorAdj.colorFilter.overrideState = true;
            colorAdj.colorFilter.value = new Color(1.0f, 0.98f, 0.94f, 1f);

            var split = AddPersisted<SplitToning>();
            split.active = true;
            split.shadows.overrideState = true;
            split.shadows.value = new Color(0.34f, 0.45f, 0.58f, 1f);
            split.highlights.overrideState = true;
            split.highlights.value = new Color(0.64f, 0.50f, 0.38f, 1f);
            split.balance.overrideState = true;
            split.balance.value = -8f;

            var bloom = AddPersisted<Bloom>();
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.98f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.68f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.66f;
            bloom.tint.overrideState = true;
            bloom.tint.value = new Color(1.0f, 0.88f, 0.68f, 1f);

            var vignette = AddPersisted<Vignette>();
            vignette.active = true;
            vignette.color.overrideState = true;
            vignette.color.value = new Color(0.09f, 0.06f, 0.04f, 1f);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.18f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.42f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static VolumeProfile SetupPostProcessingVolume()
        {
            var profile = CreateOrRepairMainMenuVolumeProfile();

            var volGo = new GameObject("Menu_Global_Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
            vol.priority = 1f;

            return profile;
        }

        private static void CreateGoldenHourSkyDome()
        {
            var tex = new Texture2D(2, 256, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color lowerHaze = new Color(0.92f, 0.70f, 0.46f, 1f);
            Color sunsetAmber = new Color(0.98f, 0.66f, 0.38f, 1f);
            Color roseGoldBand = new Color(0.92f, 0.68f, 0.58f, 1f);
            Color duskLavender = new Color(0.54f, 0.64f, 0.82f, 1f);
            Color deepTwilightBlue = new Color(0.18f, 0.35f, 0.62f, 1f);

            for (int y = 0; y < 256; y++)
            {
                float v = y / 255f;
                Color c;
                if (v < 0.48f)
                    c = Color.Lerp(lowerHaze, sunsetAmber, Smooth01(0.36f, 0.48f, v));
                else if (v < 0.55f)
                    c = Color.Lerp(sunsetAmber, roseGoldBand, Smooth01(0.48f, 0.55f, v));
                else if (v < 0.66f)
                    c = Color.Lerp(roseGoldBand, duskLavender, Smooth01(0.55f, 0.66f, v));
                else
                    c = Color.Lerp(duskLavender, deepTwilightBlue, Smooth01(0.66f, 0.92f, v));

                tex.SetPixel(0, y, c);
                tex.SetPixel(1, y, c);
            }
            tex.Apply();

            File.WriteAllBytes(SkyTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(SkyTexPath, ImportAssetOptions.ForceUpdate);

            var importedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SkyTexPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(SkyMatPath);
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (mat == null)
            {
                mat = new Material(unlitShader);
                AssetDatabase.CreateAsset(mat, SkyMatPath);
            }
            if (unlitShader != null && mat.shader != unlitShader)
                mat.shader = unlitShader;

            mat.SetTexture("_BaseMap", importedTex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Cull", 1f);
            EditorUtility.SetDirty(mat);

            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "Menu_Sky_Dome";
            dome.transform.position = new Vector3(0f, 2f, MenuCameraZ);
            dome.transform.localScale = Vector3.one * 320f;
            RemoveCollider(dome);

            var rend = dome.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        private static float GetRiverCenterXFloat(float z)
        {
            // Smooth natural S-curve flowing from distant forest (-7m) through bridge (-1.0m at z=2.2) to foreground (+0.8m)
            return -1.15f - z * 0.105f + Mathf.Sin(z * 0.145f + 0.35f) * 2.15f;
        }

        private static float GetRiverHalfWidth(float z)
        {
            return 2.15f + Mathf.Sin(z * 0.21f + 1.1f) * 0.28f;
        }

        private static void BuildOrganicValleyAndSmoothRiver(Transform root, PeatPalette palette, List<Transform> floatingProps)
        {
            var terrainGroup = new GameObject("Organic_Valley_And_Smooth_River");
            terrainGroup.transform.SetParent(root);

            var waterMat = LoadMat("Assets/_Project/Data/Mat_CanalWater.mat");
            var dirtRoadMat = LoadMat("Assets/_Project/Data/Mat_DirtRoad.mat");
            var skirtMat = LoadMat("Assets/_Project/Data/Mat_OuterPeatSkirt.mat");
            var lilyMat = LoadMat("Assets/_Project/Data/Mat_LilyPad.mat");
            var flowerMat = LoadMat("Assets/_Project/Data/Mat_LilyFlower.mat");
            var rockLargeA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_largeA.fbx");
            var rockLargeB = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_largeB.fbx");
            var rockSmallFlat = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_smallFlatA.fbx");

            // 1. Deep Dark Peat Riverbed Slab (recessed well below water at groundY - 0.72f)
            CreateBox(terrainGroup.transform, "Subsurface_Riverbed_Slab", new Vector3(0f, BaseGroundY - 0.72f, 34f), new Vector3(230f, 0.90f, 128f), skirtMat != null ? skirtMat : palette.burnedPeatTiled);

            // 2. ONE Continuous Smooth Crystal Teal-Blue Water Plane (ZERO square tile seams!)
            var waterPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterPlane.name = "Menu_PeatRiver_Water";
            waterPlane.transform.SetParent(terrainGroup.transform);
            waterPlane.transform.position = new Vector3(-3.0f, BaseGroundY - 0.14f, 30f);
            waterPlane.transform.localScale = new Vector3(4.8f, 1f, 10.6f); // 48m x 106m continuous crystal water sheet under smooth curved banks
            RemoveCollider(waterPlane);
            if (waterMat != null) waterPlane.GetComponent<Renderer>().sharedMaterial = waterMat;

            // 3. True Continuous Procedural Curved Riverbank & Valley Meshes (ZERO cubes, ZERO zigzag, 100% WebGL serialized Mesh assets!)
            var banksRoot = new GameObject("Seamless_Curved_Valley_Meshes");
            banksRoot.transform.SetParent(terrainGroup.transform);

            var westMesh = CreateOrUpdateCurvedBankMesh("Assets/_Project/Data/Mesh_MenuWestLand.asset", false);
            var westGo = new GameObject("West_Seamless_Peatland", typeof(MeshFilter), typeof(MeshRenderer));
            westGo.transform.SetParent(banksRoot.transform, false);
            westGo.GetComponent<MeshFilter>().sharedMesh = westMesh;
            westGo.GetComponent<MeshRenderer>().sharedMaterial = palette.lushMeadowTiled;

            var eastMesh = CreateOrUpdateCurvedBankMesh("Assets/_Project/Data/Mesh_MenuEastLand.asset", true);
            var eastGo = new GameObject("East_Seamless_Peatland", typeof(MeshFilter), typeof(MeshRenderer));
            eastGo.transform.SetParent(banksRoot.transform, false);
            eastGo.GetComponent<MeshFilter>().sharedMesh = eastMesh;
            eastGo.GetComponent<MeshRenderer>().sharedMaterial = palette.lushMeadowTiled;

            // 4. Conformal Organic Ground Biome Patches (flat multi-lobed organic decals with world-space UVs — zero raised rims!)
            var moundsRoot = new GameObject("Organic_Biome_Patches");
            moundsRoot.transform.SetParent(terrainGroup.transform);

            // Warm Packed Kalimantan Village Courtyard Soil under Rumah Adat
            SpawnOrganicBiomePatch(moundsRoot.transform, "Assets/_Project/Data/Mesh_Patch_VillageMain.asset", "Village_Courtyard_Earth_Main", new Vector3(8.6f, BaseGroundY + 0.062f, 8.8f), 7.2f, 5.4f, -12f, 11, palette.villageSoilTiled);
            SpawnOrganicBiomePatch(moundsRoot.transform, "Assets/_Project/Data/Mesh_Patch_VillageEast.asset", "Village_Courtyard_Earth_East", new Vector3(13.4f, BaseGroundY + 0.064f, 10.6f), 5.2f, 4.4f, 18f, 23, palette.villageSoilTiled);

            // Foreground Wildfire Scorched Peat & Dry Fringe (strictly South of Firebreak Trench z=2.15f!)
            SpawnOrganicBiomePatch(moundsRoot.transform, "Assets/_Project/Data/Mesh_Patch_FgDry.asset", "Foreground_DryPeat_Fringe", new Vector3(8.8f, BaseGroundY + 0.060f, -0.95f), 6.8f, 2.95f, -4f, 37, palette.dryFringeTiled);
            SpawnOrganicBiomePatch(moundsRoot.transform, "Assets/_Project/Data/Mesh_Patch_FgBurn1.asset", "Foreground_BurnedPeat_Core", new Vector3(8.2f, BaseGroundY + 0.068f, -1.15f), 5.1f, 2.25f, -6f, 51, palette.burnedPeatTiled);
            SpawnOrganicBiomePatch(moundsRoot.transform, "Assets/_Project/Data/Mesh_Patch_FgBurn2.asset", "Foreground_BurnedPeat_East", new Vector3(13.4f, BaseGroundY + 0.066f, -1.75f), 4.8f, 2.55f, 11f, 67, palette.burnedPeatTiled);

            // Deep Forest Wildfire Scorched Scars (visible in panoramic views & forest clearings)
            SpawnOrganicBiomePatch(moundsRoot.transform, "Assets/_Project/Data/Mesh_Patch_EastDry.asset", "EastForest_DryFringe", new Vector3(21.5f, BaseGroundY + 0.062f, 23.5f), 11.2f, 9.2f, 16f, 79, palette.dryFringeTiled);
            SpawnOrganicBiomePatch(moundsRoot.transform, "Assets/_Project/Data/Mesh_Patch_EastBurn.asset", "EastForest_BurnScar", new Vector3(21.5f, BaseGroundY + 0.072f, 23.5f), 8.8f, 7.2f, 19f, 83, palette.burnedPeatTiled);
            SpawnOrganicBiomePatch(moundsRoot.transform, "Assets/_Project/Data/Mesh_Patch_WestDry.asset", "WestForest_DryFringe", new Vector3(-20.5f, BaseGroundY + 0.062f, 25.0f), 8.8f, 7.4f, -18f, 97, palette.dryFringeTiled);
            SpawnOrganicBiomePatch(moundsRoot.transform, "Assets/_Project/Data/Mesh_Patch_WestBurn.asset", "WestForest_BurnScar", new Vector3(-20.5f, BaseGroundY + 0.072f, 25.0f), 6.8f, 5.6f, -15f, 103, palette.burnedPeatTiled);

            // 5. Smooth Curved Dirt Footpath from West Woods -> Bridge (z=2.2) -> Village Courtyard
            var roadMat = dirtRoadMat != null ? dirtRoadMat : palette.villageSoilTiled;
            Vector3[] pathNodes =
            {
                new Vector3(-9.2f, BaseGroundY + 0.065f, 1.5f),
                new Vector3(-7.4f, BaseGroundY + 0.065f, 1.8f),
                new Vector3(-5.6f, BaseGroundY + 0.065f, 2.05f),
                new Vector3(-3.9f, BaseGroundY + 0.065f, 2.18f),
                new Vector3(1.5f, BaseGroundY + 0.065f, 2.25f),
                new Vector3(2.9f, BaseGroundY + 0.065f, 2.55f),
                new Vector3(4.2f, BaseGroundY + 0.065f, 3.65f),
                new Vector3(5.3f, BaseGroundY + 0.065f, 5.15f),
                new Vector3(6.1f, BaseGroundY + 0.065f, 6.65f)
            };
            for (int i = 0; i < pathNodes.Length; i++)
            {
                var stone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stone.name = $"Footpath_Patch_{i}";
                stone.transform.SetParent(moundsRoot.transform);
                stone.transform.position = pathNodes[i];
                stone.transform.rotation = Quaternion.Euler(0f, i * 23f, 0f);
                stone.transform.localScale = new Vector3(2.25f, 0.018f, 1.75f);
                RemoveCollider(stone);
                if (roadMat != null) stone.GetComponent<Renderer>().sharedMaterial = roadMat;
            }

            // 6. Natural Riverbank Boulders, Floating Lily Pads, Lotus Flowers, Bridge & Canoe
            var rng = new System.Random(2026);
            var riverPropsRoot = new GameObject("River_Natural_Props");
            riverPropsRoot.transform.SetParent(terrainGroup.transform);

            for (float z = -4.5f; z <= 28f; z += 2.6f)
            {
                float rc = GetRiverCenterXFloat(z);
                float hw = GetRiverHalfWidth(z);

                // Shoreline stones softening water-to-grass transition
                if (rockLargeA != null && rng.NextDouble() < 0.68)
                {
                    bool westSide = rng.NextDouble() < 0.5;
                    float rx = westSide ? (rc - hw - 0.15f) : (rc + hw + 0.15f);
                    if (Mathf.Abs(z - 2.2f) > 1.8f) // keep bridge approaches clear
                    {
                        var rAsset = (rng.NextDouble() < 0.5 && rockLargeB != null) ? rockLargeB : rockLargeA;
                        var rb = SpawnFBX(rAsset, riverPropsRoot.transform, $"Shore_Stone_{z:F1}", new Vector3(rx, BaseGroundY - 0.10f, z), Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * Mathf.Lerp(0.65f, 1.15f, (float)rng.NextDouble()));
                        ApplyCohesiveMaterials(rb, palette, rng, false);
                        RemoveCollidersRecursive(rb);
                    }
                }

                // Floating Lily Pads & Pink Lotus Buds
                if (z >= -4f && z <= 18f && Mathf.Abs(z - 2.2f) > 1.3f && lilyMat != null)
                {
                    int padCount = rng.Next(1, 3);
                    for (int p = 0; p < padCount; p++)
                    {
                        float px = rc + Mathf.Lerp(-hw * 0.62f, hw * 0.62f, (float)rng.NextDouble());
                        float pz = z + Mathf.Lerp(-0.9f, 0.9f, (float)rng.NextDouble());
                        var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        pad.name = $"LilyPad_{z:F1}_{p}";
                        pad.transform.SetParent(riverPropsRoot.transform);
                        pad.transform.position = new Vector3(px, BaseGroundY - 0.135f, pz);
                        float s = Mathf.Lerp(0.42f, 0.72f, (float)rng.NextDouble());
                        pad.transform.localScale = new Vector3(s, 0.014f, s);
                        RemoveCollider(pad);
                        pad.GetComponent<Renderer>().sharedMaterial = lilyMat;

                        if (flowerMat != null && rng.NextDouble() < 0.48)
                        {
                            var flw = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                            flw.name = "LotusBud";
                            flw.transform.SetParent(pad.transform, false);
                            flw.transform.localPosition = new Vector3(0.10f, 0.60f, 0.10f);
                            flw.transform.localScale = Vector3.one * 0.28f;
                            RemoveCollider(flw);
                            flw.GetComponent<Renderer>().sharedMaterial = flowerMat;
                        }
                        floatingProps.Add(pad.transform);
                    }
                }
            }

            // Exact Gameplay Wooden Plank + 4 Rope Post Bridge (Custom Blender Bridge_Gambut) spanning cleanly across the river at z = 2.2f
            var gameplayBridgeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Props/Bridge_Gambut.prefab");
            if (gameplayBridgeAsset != null)
            {
                float bx = GetRiverCenterXFloat(2.2f) - 0.15f;
                float riverAngle = Mathf.Atan2(GetRiverCenterXFloat(2.8f) - GetRiverCenterXFloat(1.6f), 1.2f) * Mathf.Rad2Deg;
                // SampleScene uses rotY ~270 deg (so local Z 6.27m spans East-West across the river, deck sits right at ground level when y = groundY - 0.64)
                var bridge = SpawnFBX(gameplayBridgeAsset, riverPropsRoot.transform, "Diorama_Wooden_Bridge", new Vector3(bx, BaseGroundY - 0.56f, 2.2f), Quaternion.Euler(0f, 270f + riverAngle, 0f), new Vector3(0.95f, 1.0f, 0.96f));
                RemoveCollidersRecursive(bridge);
            }

            // Moored Wooden Canoe gently bobbing in the foreground bend
            var canoeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/canoe.fbx");
            if (canoeAsset != null)
            {
                float cx = GetRiverCenterXFloat(-1.6f) - 0.85f;
                var canoe = SpawnFBX(canoeAsset, riverPropsRoot.transform, "River_Canoe", new Vector3(cx, BaseGroundY - 0.11f, -1.6f), Quaternion.Euler(0f, 24f, 0f), Vector3.one * 1.48f);
                RemoveCollidersRecursive(canoe);
                floatingProps.Add(canoe.transform);
            }

            // Dug Firebreak Trench ("Parit Sekat Bakar") shielding the Village from the Foreground Peat Fire!
            var trenchPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_Straight.prefab");
            if (trenchPrefab != null)
            {
                for (int tx = 0; tx < 5; tx++)
                {
                    float wx = 4.8f + tx * 1.95f;
                    var tr = SpawnFBX(trenchPrefab, terrainGroup.transform, $"Firebreak_Trench_{tx}", new Vector3(wx, BaseGroundY + 0.08f, 2.15f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 0.96f);
                    StripBehavioursAndColliders(tr);
                }
            }

            if (rockSmallFlat != null)
            {
                for (int i = 0; i < 6; i++)
                {
                    var rs = SpawnFBX(rockSmallFlat, riverPropsRoot.transform, $"Path_Pebble_{i}", new Vector3(-6.5f + i * 2.1f, BaseGroundY + 0.06f, 1.3f + (i % 2) * 1.6f), Quaternion.Euler(0f, i * 57f, 0f), Vector3.one * 0.9f);
                    ApplyCohesiveMaterials(rs, palette, rng, false);
                    RemoveCollidersRecursive(rs);
                }
            }
        }

        private static float Smooth01(float edge0, float edge1, float x)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge0, edge1, x));
        }

        private static Mesh CreateOrUpdateCurvedBankMesh(string assetPath, bool isEast)
        {
            const int nz = 92;
            const int nx = 30;
            const float zMin = -14f;
            const float zMax = 78f;

            var verts = new Vector3[nz * nx];
            var uvs = new Vector2[nz * nx];
            var tris = new int[(nz - 1) * (nx - 1) * 6];

            for (int iz = 0; iz < nz; iz++)
            {
                float tz = iz / (float)(nz - 1);
                float wz = Mathf.Lerp(zMin, zMax, tz);
                float rc = GetRiverCenterXFloat(wz);
                float hw = GetRiverHalfWidth(wz);

                for (int ix = 0; ix < nx; ix++)
                {
                    float distFromCenter;
                    float wy;
                    if (ix == 0)
                    {
                        // Underwater riverbed edge cleanly below water plane (-0.14f)
                        distFromCenter = hw - 0.85f;
                        wy = BaseGroundY - 0.42f;
                    }
                    else if (ix == 1)
                    {
                        // Exact smooth shoreline water-level intersection -> StylizedWaterURP generates silky foam!
                        distFromCenter = hw;
                        wy = BaseGroundY - 0.14f;
                    }
                    else if (ix == 2)
                    {
                        // Gentle grassy riverbank crown
                        distFromCenter = hw + 0.55f;
                        wy = BaseGroundY + 0.05f;
                    }
                    else
                    {
                        float u = (ix - 2f) / (nx - 3f);
                        distFromCenter = hw + 0.55f + u * u * 96f;
                        float wxTmp = isEast ? (rc + distFromCenter) : (rc - distFromCenter);

                        // Normalized 0..1 Smooth01 mask -> gentle 0.3m..1.4m rolling Kalimantan hills on outer wings!
                        float hillMask = Smooth01(18f, 42f, distFromCenter) * 0.65f + Smooth01(34f, 64f, wz) * 0.75f;
                        float wave = Mathf.Sin(wxTmp * 0.08f + 0.6f) * Mathf.Cos(wz * 0.07f + 0.3f) * 0.65f
                                   + (Mathf.PerlinNoise(wxTmp * 0.045f + 40f, wz * 0.045f + 40f) - 0.30f) * 1.25f;
                        wy = BaseGroundY + 0.05f + hillMask * Mathf.Max(-0.04f, wave);
                    }

                    float wx = isEast ? (rc + distFromCenter) : (rc - distFromCenter);
                    int idx = iz * nx + ix;
                    verts[idx] = new Vector3(wx, wy, wz);
                    uvs[idx] = new Vector2(wx * 0.22f, wz * 0.22f); // Isotropic world-space UVs -> zero texture stretching!
                }
            }

            int ti = 0;
            for (int iz = 0; iz < nz - 1; iz++)
            {
                for (int ix = 0; ix < nx - 1; ix++)
                {
                    int v00 = iz * nx + ix;
                    int v10 = v00 + 1;
                    int v01 = (iz + 1) * nx + ix;
                    int v11 = v01 + 1;

                    if (isEast)
                    {
                        tris[ti++] = v00; tris[ti++] = v01; tris[ti++] = v11;
                        tris[ti++] = v00; tris[ti++] = v11; tris[ti++] = v10;
                    }
                    else
                    {
                        tris[ti++] = v00; tris[ti++] = v11; tris[ti++] = v01;
                        tris[ti++] = v00; tris[ti++] = v10; tris[ti++] = v11;
                    }
                }
            }

            return SaveOrUpdateMeshAsset(assetPath, isEast ? "Mesh_MenuEastLand" : "Mesh_MenuWestLand", verts, uvs, tris);
        }

        private static void SpawnOrganicBiomePatch(
            Transform parent, string meshAssetPath, string name, Vector3 centerPos,
            float radiusX, float radiusZ, float yawDeg, int seed, Material mat)
        {
            const int rings = 3;
            const int segs = 28;
            int vertCount = 1 + rings * segs;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segs * 3 + (rings - 1) * segs * 6];

            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            verts[0] = new Vector3(0f, 0.008f, 0f);
            uvs[0] = new Vector2(centerPos.x * 0.22f, centerPos.z * 0.22f);

            for (int r = 1; r <= rings; r++)
            {
                float frac = r / (float)rings;
                float yOff = (r == rings) ? -0.025f : 0.006f; // Outer rim tucks gently into the turf -> zero floating saucer edge!
                for (int s = 0; s < segs; s++)
                {
                    float ang = (s / (float)segs) * Mathf.PI * 2f;
                    float wobble = 1.0f
                                 + Mathf.Sin(ang * 3f + seed * 0.7f) * 0.14f
                                 + Mathf.Cos(ang * 5f + seed * 1.3f) * 0.08f;
                    Vector3 local = new Vector3(Mathf.Cos(ang) * radiusX * frac * wobble, yOff, Mathf.Sin(ang) * radiusZ * frac * wobble);
                    Vector3 worldOffset = rot * local;
                    int idx = 1 + (r - 1) * segs + s;
                    verts[idx] = local;
                    uvs[idx] = new Vector2((centerPos.x + worldOffset.x) * 0.22f, (centerPos.z + worldOffset.z) * 0.22f);
                }
            }

            int ti = 0;
            for (int s = 0; s < segs; s++)
            {
                int next = (s + 1) % segs;
                tris[ti++] = 0;
                tris[ti++] = 1 + next;
                tris[ti++] = 1 + s;
            }
            for (int r = 1; r < rings; r++)
            {
                int ringA = 1 + (r - 1) * segs;
                int ringB = 1 + r * segs;
                for (int s = 0; s < segs; s++)
                {
                    int next = (s + 1) % segs;
                    int a0 = ringA + s, a1 = ringA + next;
                    int b0 = ringB + s, b1 = ringB + next;
                    tris[ti++] = a0; tris[ti++] = a1; tris[ti++] = b1;
                    tris[ti++] = a0; tris[ti++] = b1; tris[ti++] = b0;
                }
            }

            var mesh = SaveOrUpdateMeshAsset(meshAssetPath, name + "_Mesh", verts, uvs, tris);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent);
            go.transform.position = centerPos;
            go.transform.rotation = rot;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static Mesh CreateOrUpdateLowPolyMountainRangeMesh(string assetPath, float zStart, float zEnd, float maxPeakHeight, int seedOffset)
        {
            const int nx = 44;
            const int nz = 12;
            const float xMin = -115f;
            const float xMax = 120f;

            // Build flat-shaded faceted triangles so mountains match the stylized low-poly trees & houses!
            var quadVerts = new Vector3[nx * nz];
            for (int iz = 0; iz < nz; iz++)
            {
                float vz = iz / (float)(nz - 1);
                float wz = Mathf.Lerp(zStart, zEnd, vz);
                float ridgeEnvelope = Mathf.Sin(vz * Mathf.PI); // 0 at front foot & back base, 1 along ridge crest!

                for (int ix = 0; ix < nx; ix++)
                {
                    float ux = ix / (float)(nx - 1);
                    float wx = Mathf.Lerp(xMin, xMax, ux);

                    float n1 = Mathf.PerlinNoise(wx * 0.022f + seedOffset, wz * 0.032f + seedOffset);
                    float n2 = 1f - Mathf.Abs(Mathf.PerlinNoise(wx * 0.045f + seedOffset * 2.1f, wz * 0.045f) * 2f - 1f); // broad Kalimantan mountain ridge!
                    // Carve a scenic saddle pass near x = +13.5m so the Golden Hour Sun gleams right between twin peaks!
                    float sunPassDip = 1f - 0.45f * Mathf.Exp(-Mathf.Pow((wx - 13.5f) / 16f, 2f));
                    float riverValleyDip = 1f - 0.38f * Mathf.Exp(-Mathf.Pow((wx + 7.5f) / 14f, 2f));

                    float h = ridgeEnvelope * maxPeakHeight * (0.38f + n1 * 0.42f + n2 * 0.34f) * sunPassDip * riverValleyDip;
                    quadVerts[iz * nx + ix] = new Vector3(wx, BaseGroundY - 0.45f + h, wz);
                }
            }

            int triVertCount = (nx - 1) * (nz - 1) * 6;
            var flatVerts = new Vector3[triVertCount];
            var flatUvs = new Vector2[triVertCount];
            var flatTris = new int[triVertCount];
            int k = 0;

            for (int iz = 0; iz < nz - 1; iz++)
            {
                for (int ix = 0; ix < nx - 1; ix++)
                {
                    Vector3 v00 = quadVerts[iz * nx + ix];
                    Vector3 v10 = quadVerts[iz * nx + ix + 1];
                    Vector3 v01 = quadVerts[(iz + 1) * nx + ix];
                    Vector3 v11 = quadVerts[(iz + 1) * nx + ix + 1];

                    flatVerts[k] = v00; flatUvs[k] = Vector2.zero; flatTris[k] = k; k++;
                    flatVerts[k] = v01; flatUvs[k] = Vector2.up;   flatTris[k] = k; k++;
                    flatVerts[k] = v11; flatUvs[k] = Vector2.one;  flatTris[k] = k; k++;

                    flatVerts[k] = v00; flatUvs[k] = Vector2.zero; flatTris[k] = k; k++;
                    flatVerts[k] = v11; flatUvs[k] = Vector2.one;  flatTris[k] = k; k++;
                    flatVerts[k] = v10; flatUvs[k] = Vector2.right; flatTris[k] = k; k++;
                }
            }

            return SaveOrUpdateMeshAsset(assetPath, Path.GetFileNameWithoutExtension(assetPath), flatVerts, flatUvs, flatTris);
        }

        private static Mesh SaveOrUpdateMeshAsset(string assetPath, string meshName, Vector3[] verts, Vector2[] uvs, int[] tris)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            bool isNew = (mesh == null);
            if (isNew) mesh = new Mesh();
            else mesh.Clear();

            mesh.name = meshName;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            if (isNew) AssetDatabase.CreateAsset(mesh, assetPath);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void BuildSunsetSunCloudsAndMountains(Transform root, PeatPalette palette, List<Transform> driftingClouds)
        {
            var skyGroup = new GameObject("Sunset_Sun_Clouds_And_Mountains");
            skyGroup.transform.SetParent(root);

            // 1. Glowing Golden Hour Sun Disc & Soft Atmospheric Halo
            var sunMat = GetOrCreateSunGlowMaterial();
            if (sunMat != null)
            {
                var sunHalo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                sunHalo.name = "GoldenHour_Sun_Halo";
                sunHalo.transform.SetParent(skyGroup.transform);
                sunHalo.transform.position = new Vector3(13.5f, 16.8f, 98f);
                sunHalo.transform.rotation = Quaternion.Euler(0f, 7f, 0f);
                sunHalo.transform.localScale = new Vector3(34f, 34f, 1f);
                RemoveCollider(sunHalo);
                var hr = sunHalo.GetComponent<Renderer>();
                hr.sharedMaterial = sunMat;
                hr.shadowCastingMode = ShadowCastingMode.Off;
                hr.receiveShadows = false;
            }

            // 2. Sculpted Low-Poly Faceted Kalimantan Mountain Ranges (Near Forest Ridge + Far Misty Range!)
            var mountainRoot = new GameObject("Kalimantan_Horizon_Mountains");
            mountainRoot.transform.SetParent(skyGroup.transform);

            var nearMtnMesh = CreateOrUpdateLowPolyMountainRangeMesh("Assets/_Project/Data/Mesh_MenuMountainsNear.asset", 54f, 78f, 13.5f, 17);
            var nearMtnGo = new GameObject("LowPoly_MountainRange_Near", typeof(MeshFilter), typeof(MeshRenderer));
            nearMtnGo.transform.SetParent(mountainRoot.transform, false);
            nearMtnGo.GetComponent<MeshFilter>().sharedMesh = nearMtnMesh;
            nearMtnGo.GetComponent<MeshRenderer>().sharedMaterial = palette.mountainNear;

            var farMtnMesh = CreateOrUpdateLowPolyMountainRangeMesh("Assets/_Project/Data/Mesh_MenuMountainsFar.asset", 72f, 102f, 21.5f, 53);
            var farMtnGo = new GameObject("LowPoly_MountainRange_Far", typeof(MeshFilter), typeof(MeshRenderer));
            farMtnGo.transform.SetParent(mountainRoot.transform, false);
            farMtnGo.GetComponent<MeshFilter>().sharedMesh = farMtnMesh;
            farMtnGo.GetComponent<MeshRenderer>().sharedMaterial = palette.mountainFar;

            // 3. Drifting Stylized Low-Poly Sunset Clouds
            var cloudRoot = new GameObject("Drifting_Sunset_Clouds");
            cloudRoot.transform.SetParent(skyGroup.transform);

            Vector3[] cloudAnchors =
            {
                new Vector3(-38f, 16.5f, 56f),
                new Vector3(-18f, 19.2f, 68f),
                new Vector3(-4f,  15.8f, 52f),
                new Vector3(9f,   20.5f, 74f),
                new Vector3(24f,  16.8f, 60f),
                new Vector3(40f,  18.6f, 66f),
                new Vector3(-28f, 14.2f, 44f),
                new Vector3(16f,  14.6f, 46f),
                new Vector3(-52f, 18.0f, 64f),
                new Vector3(52f,  17.4f, 62f)
            };

            var rng = new System.Random(777);
            for (int i = 0; i < cloudAnchors.Length; i++)
            {
                var cGo = new GameObject($"Sunset_Cloud_{i}");
                cGo.transform.SetParent(cloudRoot.transform);
                cGo.transform.localPosition = cloudAnchors[i];
                float baseScale = Mathf.Lerp(1.15f, 1.85f, (float)rng.NextDouble());

                Vector3[] puffOffsets =
                {
                    new Vector3(0f, 0.25f, 0f),
                    new Vector3(-1.45f, -0.08f, 0.12f),
                    new Vector3(1.50f, -0.05f, -0.10f),
                    new Vector3(-0.65f, 0.35f, -0.18f),
                    new Vector3(0.75f, 0.28f, 0.15f)
                };
                Vector3[] puffScales =
                {
                    new Vector3(2.8f, 1.35f, 1.8f),
                    new Vector3(2.1f, 0.95f, 1.4f),
                    new Vector3(2.2f, 1.00f, 1.5f),
                    new Vector3(1.9f, 1.25f, 1.5f),
                    new Vector3(1.8f, 1.15f, 1.4f)
                };

                for (int p = 0; p < puffOffsets.Length; p++)
                {
                    var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    puff.name = $"CloudPuff_{p}";
                    puff.transform.SetParent(cGo.transform, false);
                    puff.transform.localPosition = puffOffsets[p] * baseScale;
                    puff.transform.localScale = puffScales[p] * baseScale;
                    RemoveCollider(puff);
                    var pr = puff.GetComponent<Renderer>();
                    pr.sharedMaterial = palette.cloudWarm;
                    pr.shadowCastingMode = ShadowCastingMode.Off;
                    pr.receiveShadows = false;
                }

                driftingClouds.Add(cGo.transform);
            }
        }

        private static Material GetOrCreateSunGlowMaterial()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x / (size - 1f)) * 2f - 1f;
                    float dy = (y / (size - 1f)) * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    // Crisp warm-white solar disc (r < 0.22) + soft golden corona halo fading smoothly to 0 at r = 1.0
                    float core = Mathf.Clamp01((0.24f - r) / 0.06f);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 2.8f) * 0.72f;
                    float alpha = Mathf.Clamp01(core + halo);

                    Color col = Color.Lerp(new Color(1.0f, 0.68f, 0.26f, 1f), new Color(1.0f, 0.98f, 0.86f, 1f), Mathf.Clamp01(core + halo * 0.45f));
                    col.a = alpha;
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();

            File.WriteAllBytes(SunTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(SunTexPath, ImportAssetOptions.ForceUpdate);

            var ti = AssetImporter.GetAtPath(SunTexPath) as TextureImporter;
            if (ti != null && !ti.alphaIsTransparency)
            {
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }

            var importedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SunTexPath);
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) return null;

            var mat = AssetDatabase.LoadAssetAtPath<Material>(SunMatPath);
            if (mat == null)
            {
                mat = new Material(unlitShader);
                AssetDatabase.CreateAsset(mat, SunMatPath);
            }
            mat.shader = unlitShader;
            mat.SetTexture("_BaseMap", importedTex);
            mat.SetColor("_BaseColor", new Color(1.35f, 1.15f, 0.88f, 1f)); // Subtle HDR bloom boost!
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildKalimantanVillage(Transform root, PeatPalette palette, List<Light> flickerLights, List<Transform> wavingFlags)
        {
            var villageGroup = new GameObject("Kalimantan_Village_Area");
            villageGroup.transform.SetParent(root);

            float groundY = BaseGroundY + 0.08f;
            var houseAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Rumah_Adat_Kalimantan.fbx");
            var houseRoofMat = LoadMat("Assets/_Project/Data/Mat_House_Roof.mat");
            var housePlankMat = LoadMat("Assets/_Project/Data/Mat_House_Planks.mat");
            var houseDarkMat = LoadMat("Assets/_Project/Data/Mat_House_Dark.mat");
            var houseClayMat = LoadMat("Assets/_Project/Data/Mat_House_Clay.mat");
            var windowGlowMat = LoadMat("Assets/_Project/Data/Mat_WindowGlow.mat");

            if (houseAsset != null)
            {
                SpawnStyledKalimantanHouse(houseAsset, villageGroup.transform, "Rumah_Adat_Hero", new Vector3(7.2f, groundY, 8.8f), -150f, 0.56f, houseRoofMat, housePlankMat, houseDarkMat, houseClayMat, windowGlowMat, flickerLights);
                SpawnStyledKalimantanHouse(houseAsset, villageGroup.transform, "Rumah_Adat_East", new Vector3(13.2f, groundY, 10.8f), -122f, 0.52f, houseRoofMat, housePlankMat, houseDarkMat, houseClayMat, windowGlowMat, flickerLights);
            }

            // Sang Saka Merah Putih Flagpole with Animated Waving Cloth Pivot!
            BuildIndonesianFlagpole(villageGroup.transform, new Vector3(4.1f, groundY, 6.2f), wavingFlags);

            // Cozy Village Props: Fences, Clay Pots, Pumpkin Patch & Wildflowers
            var fenceAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/fence_simple.fbx");
            if (fenceAsset != null)
            {
                float[] fxList = { 3.5f, 5.5f, 9.4f, 11.4f };
                for (int i = 0; i < fxList.Length; i++)
                {
                    var f = SpawnFBX(fenceAsset, villageGroup.transform, $"Village_Fence_{i}", new Vector3(fxList[i], groundY, 4.8f), Quaternion.identity, Vector3.one * 1.25f);
                    RemoveCollidersRecursive(f);
                }
            }

            var potAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/pot_large.fbx");
            if (potAsset != null)
            {
                var pot = SpawnFBX(potAsset, villageGroup.transform, "Village_ClayPot", new Vector3(5.1f, groundY, 6.9f), Quaternion.identity, Vector3.one * 1.45f);
                RemoveCollidersRecursive(pot);
            }

            var pumpkinAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/crop_pumpkin.fbx");
            var flowerYellow = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/flower_yellowA.fbx");
            if (pumpkinAsset != null)
            {
                Vector3[] pPos =
                {
                    new Vector3(9.6f, groundY, 6.2f),
                    new Vector3(10.7f, groundY, 6.5f),
                    new Vector3(10.1f, groundY, 7.3f)
                };
                for (int i = 0; i < pPos.Length; i++)
                {
                    var pk = SpawnFBX(pumpkinAsset, villageGroup.transform, $"Cozy_Pumpkin_{i}", pPos[i], Quaternion.Euler(0f, i * 55f, 0f), Vector3.one * 1.35f);
                    RemoveCollidersRecursive(pk);
                }
            }
            if (flowerYellow != null)
            {
                Vector3[] fPos =
                {
                    new Vector3(3.65f, groundY, 4.35f),
                    new Vector3(8.8f, groundY, 5.8f),
                    new Vector3(-4.2f, groundY, 3.6f),
                    new Vector3(-5.8f, groundY, 1.2f)
                };
                for (int i = 0; i < fPos.Length; i++)
                {
                    var fl = SpawnFBX(flowerYellow, villageGroup.transform, $"Wildflower_{i}", fPos[i], Quaternion.Euler(0f, i * 48f, 0f), Vector3.one * 1.3f);
                    RemoveCollidersRecursive(fl);
                }
            }
        }

        private static void SpawnStyledKalimantanHouse(
            GameObject houseAsset, Transform parent, string name, Vector3 pos, float yaw, float scale,
            Material roofMat, Material plankMat, Material darkMat, Material clayMat, Material glowMat, List<Light> flickerLights)
        {
            var house = SpawnFBX(houseAsset, parent, name, pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
            RemoveCollidersRecursive(house);

            foreach (var r in house.GetComponentsInChildren<Renderer>())
            {
                string rn = r.name;
                if ((rn.Contains("Sirap") || rn.Contains("Atap") || rn.Contains("Topi")) && roofMat != null)
                    r.sharedMaterial = roofMat;
                else if ((rn.Contains("Dinding") || rn.Contains("Tebeng") || rn.Contains("Baluster") || rn.Contains("Lantai")) && plankMat != null)
                    r.sharedMaterial = plankMat;
                else if ((rn.Contains("Tiang") || rn.Contains("Balok") || rn.Contains("Tangga") || rn.Contains("Stringer") || rn.Contains("Brace") || rn.Contains("Bubungan")) && darkMat != null)
                    r.sharedMaterial = darkMat;
                else if (rn.Contains("Tempayan") && clayMat != null)
                    r.sharedMaterial = clayMat;
            }

            if (glowMat != null)
            {
                var winGlow = GameObject.CreatePrimitive(PrimitiveType.Quad);
                winGlow.name = "House_Warm_Window";
                winGlow.transform.SetParent(house.transform, false);
                winGlow.transform.localPosition = new Vector3(-1.1f, 1.85f, -0.95f);
                winGlow.transform.localRotation = Quaternion.identity;
                winGlow.transform.localScale = new Vector3(0.70f, 0.72f, 1f);
                RemoveCollider(winGlow);
                winGlow.GetComponent<Renderer>().sharedMaterial = glowMat;
            }

            var houseLightGo = new GameObject(name + "_Lantern");
            houseLightGo.transform.SetParent(house.transform, false);
            houseLightGo.transform.localPosition = new Vector3(0f, 1.6f, -1.8f);
            var pt = houseLightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.76f, 0.34f);
            pt.range = 8.5f;
            pt.intensity = 2.0f;
            pt.shadows = LightShadows.None;
            flickerLights.Add(pt);
        }

        private static void BuildIndonesianFlagpole(Transform parent, Vector3 pos, List<Transform> wavingFlags)
        {
            var flagRoot = new GameObject("Indonesian_Flagpole");
            flagRoot.transform.SetParent(parent);
            flagRoot.transform.position = pos;

            var poleMat = LoadMat("Assets/_Project/Data/Mat_FlagPole.mat");
            var redMat = LoadMat("Assets/_Project/Data/Mat_FlagRed.mat");
            var whiteMat = LoadMat("Assets/_Project/Data/Mat_FlagWhite.mat");

            var ped = CreateBox(flagRoot.transform, "Flag_Base", Vector3.zero, new Vector3(0.40f, 0.16f, 0.40f), poleMat);
            ped.transform.localPosition = new Vector3(0f, 0.08f, 0f);

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Pole";
            pole.transform.SetParent(flagRoot.transform, false);
            pole.transform.localPosition = new Vector3(0f, 1.48f, 0f);
            pole.transform.localScale = new Vector3(0.06f, 1.48f, 0.06f);
            RemoveCollider(pole);
            if (poleMat != null) pole.GetComponent<Renderer>().sharedMaterial = poleMat;

            // Segmented waving cloth pivot attached to the pole top so it waves naturally in the wind!
            var pivotA = new GameObject("Flag_Cloth_Pivot_Inner");
            pivotA.transform.SetParent(flagRoot.transform, false);
            pivotA.transform.localPosition = new Vector3(0.03f, 2.58f, 0f);

            var fRed1 = CreateBox(pivotA.transform, "Flag_Red_1", Vector3.zero, new Vector3(0.46f, 0.26f, 0.025f), redMat);
            fRed1.transform.localPosition = new Vector3(0.23f, 0.13f, 0f);
            var fWhite1 = CreateBox(pivotA.transform, "Flag_White_1", Vector3.zero, new Vector3(0.46f, 0.26f, 0.025f), whiteMat);
            fWhite1.transform.localPosition = new Vector3(0.23f, -0.13f, 0f);

            var pivotB = new GameObject("Flag_Cloth_Pivot_Outer");
            pivotB.transform.SetParent(pivotA.transform, false);
            pivotB.transform.localPosition = new Vector3(0.44f, 0f, 0f);

            var fRed2 = CreateBox(pivotB.transform, "Flag_Red_2", Vector3.zero, new Vector3(0.46f, 0.26f, 0.025f), redMat);
            fRed2.transform.localPosition = new Vector3(0.23f, 0.13f, 0f);
            var fWhite2 = CreateBox(pivotB.transform, "Flag_White_2", Vector3.zero, new Vector3(0.46f, 0.26f, 0.025f), whiteMat);
            fWhite2.transform.localPosition = new Vector3(0.23f, -0.13f, 0f);

            wavingFlags.Add(pivotA.transform);
            wavingFlags.Add(pivotB.transform);
        }

        private static void BuildLushForestAndRiverbanks(Transform root, PeatPalette palette, List<Transform> swayingTrees)
        {
            var forestGroup = new GameObject("Lush_Rainforest_And_Outcrops");
            forestGroup.transform.SetParent(root);

            float groundY = BaseGroundY + 0.05f;
            var peatTreeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Pohon_Gambut_LowPoly.fbx");
            var oakAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_oak.fbx");
            var detailedTreeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_detailed.fbx");
            var fatTreeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_fat.fbx");
            var plateauAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_plateau.fbx");
            var palmShortAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_palmShort.fbx");
            var deadSnagAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_thin_dark.fbx");
            var rockTallAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_tallA.fbx");
            var rockTallBAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_tallB.fbx");
            var rockLargeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_largeA.fbx");
            var logAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/log_large.fbx");
            var reedAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/grass_large.fbx");

            var rng = new System.Random(2026);

            // 1. Sculpted Organic Rocky Outcrops
            if (rockTallAsset != null)
            {
                Vector3[] rockClusterPos =
                {
                    new Vector3(-12.2f, groundY, 12.8f),
                    new Vector3(-15.5f, groundY, 18.0f),
                    new Vector3(17.2f, groundY, 14.8f),
                    new Vector3(5.8f, groundY, 25.0f),
                    new Vector3(-8.5f, groundY, 24.5f)
                };
                float[] rockScales = { 2.5f, 3.1f, 2.7f, 3.2f, 2.9f };
                for (int i = 0; i < rockClusterPos.Length; i++)
                {
                    var prefab = (i % 2 == 1 && rockTallBAsset != null) ? rockTallBAsset : rockTallAsset;
                    var rk = SpawnFBX(prefab, forestGroup.transform, $"Valley_Boulder_{i}", rockClusterPos[i], Quaternion.Euler(0f, i * 53f + 15f, 0f), Vector3.one * rockScales[i]);
                    ApplyCohesiveMaterials(rk, palette, rng, false);
                    RemoveCollidersRecursive(rk);
                }

                var r1 = SpawnFBX(rockTallAsset, forestGroup.transform, "River_Vantage_Rock", new Vector3(-4.8f, groundY, 5.8f), Quaternion.Euler(0f, 42f, 0f), Vector3.one * 1.75f);
                ApplyCohesiveMaterials(r1, palette, rng, false);
                RemoveCollidersRecursive(r1);
            }

            if (rockLargeAsset != null && logAsset != null)
            {
                var rl = SpawnFBX(rockLargeAsset, forestGroup.transform, "West_Foreground_Boulder", new Vector3(-6.8f, groundY, -1.5f), Quaternion.Euler(0f, 25f, 0f), Vector3.one * 1.55f);
                ApplyCohesiveMaterials(rl, palette, rng, false);
                RemoveCollidersRecursive(rl);

                var lg = SpawnFBX(logAsset, forestGroup.transform, "West_Mossy_Log", new Vector3(-5.0f, groundY + 0.06f, -0.7f), Quaternion.Euler(0f, 38f, 0f), Vector3.one * 1.42f);
                ApplyCohesiveMaterials(lg, palette, rng, false);
                RemoveCollidersRecursive(lg);
            }

            // 2. Hero Kalimantan Peat Trees (X=90 deg upright fix)
            if (peatTreeAsset != null)
            {
                Vector3[] pos =
                {
                    new Vector3(-7.2f, groundY, 7.6f),
                    new Vector3(-10.2f, groundY, 4.0f),
                    new Vector3(3.6f, groundY, 12.2f),
                    new Vector3(10.8f, groundY, 13.8f),
                    new Vector3(15.2f, groundY, 7.8f)
                };
                float[] scales = { 0.64f, 0.58f, 0.62f, 0.68f, 0.60f };
                for (int i = 0; i < pos.Length; i++)
                {
                    var tr = SpawnFBX(peatTreeAsset, forestGroup.transform, $"Pohon_Gambut_{i}", pos[i], Quaternion.Euler(90f, i * 72f + 15f, 0f), Vector3.one * scales[i]);
                    RemoveCollidersRecursive(tr);
                    swayingTrees.Add(tr.transform);
                }
            }

            // 3. Multi-Species Tropical Sanctuary & Dense Rainforest Blanket up to Mountain Base
            var treePool = new List<GameObject>();
            if (oakAsset != null) treePool.Add(oakAsset);
            if (detailedTreeAsset != null) treePool.Add(detailedTreeAsset);
            if (fatTreeAsset != null) treePool.Add(fatTreeAsset);
            if (plateauAsset != null) treePool.Add(plateauAsset);

            if (treePool.Count > 0)
            {
                Vector3[] westGrove =
                {
                    new Vector3(-5.8f, groundY, 10.4f),
                    new Vector3(-8.8f, groundY, 8.8f),
                    new Vector3(-12.2f, groundY, 6.8f),
                    new Vector3(-8.6f, groundY, 1.5f),
                    new Vector3(-12.8f, groundY, 2.2f),
                    new Vector3(-16.8f, groundY, 9.5f),
                    new Vector3(-20.8f, groundY, 5.2f),
                    new Vector3(-23.5f, groundY, 12.0f)
                };
                for (int i = 0; i < westGrove.Length; i++)
                {
                    var tr = SpawnFBX(treePool[i % treePool.Count], forestGroup.transform, $"Sanctuary_Tree_{i}", westGrove[i], Quaternion.Euler(0f, i * 83f, 0f), Vector3.one * (1.35f + (i % 2) * 0.28f));
                    ApplyCohesiveMaterials(tr, palette, rng, false);
                    RemoveCollidersRecursive(tr);
                    swayingTrees.Add(tr.transform);
                }

                // 165 Dense Rainforest Trees spanning z = 11m .. 56m and wings x = -50m .. +52m
                for (int i = 0; i < 165; i++)
                {
                    float tz = Mathf.Lerp(10.5f, 55f, (i % 33) / 32f) + (float)(rng.NextDouble() * 2.2 - 1.1);
                    float rCenter = GetRiverCenterXFloat(tz);
                    bool east = (i % 2 == 0);
                    float dist = 3.8f + (float)(rng.NextDouble() * 44.0);
                    float tx = east ? (rCenter + dist) : (rCenter - dist);

                    // Keep Rumah_Adat village courtyard & Hero Firefighter sightlines open
                    if (tx > 2.2f && tx < 15.0f && tz < 14.8f) tz += 6.8f;

                    bool inEastFire = (tx >= 14f && tx <= 30f && tz >= 16f && tz <= 32f);
                    bool inWestFire = (tx >= -27f && tx <= -13f && tz >= 19f && tz <= 31f);
                    bool isBurnt = inEastFire || inWestFire;

                    GameObject prefab = (isBurnt && deadSnagAsset != null && rng.NextDouble() < 0.68)
                        ? deadSnagAsset
                        : treePool[rng.Next(treePool.Count)];

                    float sc = isBurnt
                        ? Mathf.Lerp(1.50f, 2.35f, (float)rng.NextDouble())
                        : Mathf.Lerp(1.75f, 3.25f, (float)rng.NextDouble());

                    var hTree = SpawnFBX(prefab, forestGroup.transform, $"Forest_Canopy_{i}", new Vector3(tx, groundY, tz), Quaternion.Euler(0f, (float)(rng.NextDouble() * 360.0), 0f), Vector3.one * sc);
                    ApplyCohesiveMaterials(hTree, palette, rng, isBurnt);
                    RemoveCollidersRecursive(hTree);
                    if (i < 16 && !isBurnt) swayingTrees.Add(hTree.transform);
                }

                if (peatTreeAsset != null)
                {
                    Vector3[] deepPeatTrees =
                    {
                        new Vector3(-16.0f, groundY, 17.0f),
                        new Vector3(-26.0f, groundY, 20.0f),
                        new Vector3(-10.5f, groundY, 26.0f),
                        new Vector3(11.0f, groundY, 22.0f),
                        new Vector3(22.0f, groundY, 16.0f),
                        new Vector3(28.0f, groundY, 25.0f),
                        new Vector3(4.5f, groundY, 32.0f),
                        new Vector3(-12.5f, groundY, 35.0f)
                    };
                    for (int i = 0; i < deepPeatTrees.Length; i++)
                    {
                        var ptr = SpawnFBX(peatTreeAsset, forestGroup.transform, $"Deep_PeatTree_{i}", deepPeatTrees[i], Quaternion.Euler(90f, i * 47f, 0f), Vector3.one * 0.70f);
                        RemoveCollidersRecursive(ptr);
                    }
                }
            }

            if (palmShortAsset != null)
            {
                var p1 = SpawnFBX(palmShortAsset, forestGroup.transform, "Village_Palm_1", new Vector3(3.5f, groundY, 8.2f), Quaternion.Euler(0f, 35f, 0f), Vector3.one * 1.38f);
                var p2 = SpawnFBX(palmShortAsset, forestGroup.transform, "Village_Palm_2", new Vector3(11.5f, groundY, 7.2f), Quaternion.Euler(0f, 140f, 0f), Vector3.one * 1.28f);
                ApplyCohesiveMaterials(p1, palette, rng, false);
                ApplyCohesiveMaterials(p2, palette, rng, false);
                RemoveCollidersRecursive(p1);
                RemoveCollidersRecursive(p2);
                swayingTrees.Add(p1.transform);
                swayingTrees.Add(p2.transform);
            }

            // Charred Snags in Right-Foreground Fire Zone
            if (deadSnagAsset != null)
            {
                var s1 = SpawnFBX(deadSnagAsset, forestGroup.transform, "Charred_Snag_1", new Vector3(11.2f, groundY, -0.7f), Quaternion.Euler(0f, 45f, 0f), Vector3.one * 1.65f);
                var s2 = SpawnFBX(deadSnagAsset, forestGroup.transform, "Charred_Snag_2", new Vector3(13.6f, groundY, 0.6f), Quaternion.Euler(0f, 130f, 0f), Vector3.one * 1.48f);
                ApplyCohesiveMaterials(s1, palette, rng, true);
                ApplyCohesiveMaterials(s2, palette, rng, true);
                RemoveCollidersRecursive(s1);
                RemoveCollidersRecursive(s2);
            }

            // Natural Riverbank Reeds following the smooth S-curve
            if (reedAsset != null)
            {
                for (float z = -4.0f; z <= 16.0f; z += 3.2f)
                {
                    if (Mathf.Abs(z - 2.2f) < 1.6f) continue;
                    float rx = GetRiverCenterXFloat(z);
                    float hw = GetRiverHalfWidth(z);
                    var rw = SpawnFBX(reedAsset, forestGroup.transform, $"Reed_W_{z:F1}", new Vector3(rx - hw - 0.35f, groundY, z + 0.3f), Quaternion.Euler(0f, z * 41f, 0f), Vector3.one * 1.35f);
                    var re = SpawnFBX(reedAsset, forestGroup.transform, $"Reed_E_{z:F1}", new Vector3(rx + hw + 0.35f, groundY, z - 0.3f), Quaternion.Euler(0f, z * 67f, 0f), Vector3.one * 1.35f);
                    ApplyCohesiveMaterials(rw, palette, rng, false);
                    ApplyCohesiveMaterials(re, palette, rng, false);
                    RemoveCollidersRecursive(rw);
                    RemoveCollidersRecursive(re);
                }
            }
        }

        private static Animator BuildHeroFirefighterActionAndWildlife(Transform root, out Renderer nozzleTipRend, out Transform sprayRootTr)
        {
            var castGroup = new GameObject("Hero_Action_And_Wildlife");
            castGroup.transform.SetParent(root);

            float groundY = BaseGroundY + 0.08f;
            Animator heroAnim = null;
            nozzleTipRend = null;
            sprayRootTr = null;

            // 1. Firefighter Hero standing clearly East of the bridge corner post, actively spraying across the Firebreak Trench onto Peat_Fire_Main!
            Vector3 ffPos = new Vector3(3.55f, groundY, 1.35f);
            Vector3 fireTargetPos = new Vector3(6.85f, groundY + 0.08f, -0.50f);
            Vector3 aimDir = (fireTargetPos - ffPos);
            aimDir.y = 0f;
            float aimYaw = Quaternion.LookRotation(aimDir.normalized, Vector3.up).eulerAngles.y;

            var fireAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/character-water-spray.fbx");
            var workerFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/Characters/character-worker.fbx");
            var colormapTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/Kenney/Characters/Textures/colormap.png");
            Material workerColormapMat = null;
            if (workerFbx != null)
            {
                foreach (var wr in workerFbx.GetComponentsInChildren<Renderer>(true))
                {
                    if (wr != null && wr.sharedMaterial != null)
                    {
                        workerColormapMat = wr.sharedMaterial;
                        break;
                    }
                }
            }
            if (workerColormapMat == null && colormapTex != null)
            {
                workerColormapMat = CreateOrUpdateTexturedMat("Assets/_Project/Data/Mat_MenuFirefighterColormap.mat", colormapTex, Color.white, 0.20f);
            }

            if (fireAsset != null)
            {
                // Match gameplay Firefighter_Player scale closely (1.72f)
                var ff = SpawnFBX(fireAsset, castGroup.transform, "Menu_Firefighter", ffPos, Quaternion.Euler(0f, aimYaw, 0f), Vector3.one * 1.72f);
                RemoveCollidersRecursive(ff);

                foreach (var c in ff.GetComponentsInChildren<Camera>(true)) { c.enabled = false; c.gameObject.SetActive(false); }
                foreach (var l in ff.GetComponentsInChildren<Light>(true)) { l.enabled = false; l.gameObject.SetActive(false); }

                var tankBlueMat = CreateOrUpdateSolidMat("Assets/_Project/Data/Mat_MenuTankBlue.mat", new Color(0.20f, 0.55f, 0.85f), 0.25f);
                var tankCapMat = CreateOrUpdateSolidMat("Assets/_Project/Data/Mat_MenuTankCap.mat", new Color(0.88f, 0.90f, 0.92f), 0.35f);

                foreach (var r in ff.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    // Hide baked static Water_* geometry in the FBX so our live ParticleSystem jet is sharp
                    if (r.name.Contains("Water") || (r.transform.parent != null && r.transform.parent.name.Contains("Water")))
                    {
                        r.enabled = false;
                        continue;
                    }
                    // Fix pure-white unmapped FBX colormap by assigning exact Kenney character-worker colormap!
                    if ((r.name == "body-mesh" || r.name == "head-mesh") && workerColormapMat != null)
                    {
                        r.sharedMaterial = workerColormapMat;
                    }
                    else if (r.name == "Cube" && tankBlueMat != null)
                    {
                        r.sharedMaterial = tankBlueMat;
                    }
                    else if (r.name.StartsWith("Cylinder") && tankCapMat != null)
                    {
                        r.sharedMaterial = tankCapMat;
                    }
                    else if (r.name == "Nozzle_DiffuserTip")
                    {
                        nozzleTipRend = r;
                    }
                }

                heroAnim = ff.GetComponent<Animator>();
                if (heroAnim == null) heroAnim = ff.AddComponent<Animator>();
                var playerCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Project/Animations/PlayerAnimatorController.controller");
                if (playerCtrl != null) heroAnim.runtimeAnimatorController = playerCtrl;

                // Measure exact world position of the brass nozzle tip so water fires strictly out of the barrel, NEVER the face!
                Vector3 nozzleWorldPos = nozzleTipRend != null
                    ? nozzleTipRend.bounds.center
                    : (ffPos + ff.transform.TransformVector(new Vector3(0.32f, 0.28f, 0.36f)));

                sprayRootTr = BuildLiveWaterHoseSprayVFX(castGroup.transform, nozzleWorldPos, fireTargetPos);
            }

            // 2. Alert K-9 Search Dog beside Firefighter facing the wildfire
            var dogPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/DogCompanion.prefab");
            if (dogPrefab != null)
            {
                var dog = (GameObject)PrefabUtility.InstantiatePrefab(dogPrefab);
                dog.name = "Menu_DogCompanion";
                dog.transform.SetParent(castGroup.transform);
                dog.transform.position = new Vector3(3.15f, groundY, 2.65f);
                dog.transform.rotation = Quaternion.Euler(0f, aimYaw + 8f, 0f);
                dog.transform.localScale = Vector3.one * 0.82f;

                foreach (var mb in dog.GetComponents<MonoBehaviour>())
                {
                    if (mb != null) Object.DestroyImmediate(mb);
                }
                RemoveCollidersRecursive(dog);
            }

            // 3. Sanctuary Stag & Deer grazing peacefully on the lush West bank meadow (safely West of the curved river)
            SpawnMenuAnimal("Assets/ThirdParty/Quaternius/Animals/Stag.fbx", "Menu_Sanctuary_Stag", new Vector3(-5.8f, groundY, 7.2f), 145f, 0.27f, "Assets/_Project/Data/AC_Wildlife_Stag.controller", castGroup.transform);
            SpawnMenuAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Menu_Sanctuary_Deer", new Vector3(-3.8f, groundY, 5.2f), 152f, 0.25f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", castGroup.transform);

            return heroAnim;
        }

        private static Transform BuildLiveWaterHoseSprayVFX(Transform parent, Vector3 nozzleWorldPos, Vector3 impactWorldPos)
        {
            var waterMat = LoadMat("Assets/_Project/Data/Mat_WaterSplash.mat");
            var rippleMat = LoadMat("Assets/_Project/Data/Mat_WaterRipple.mat");
            var steamMat = LoadMat("Assets/_Project/Data/Mat_SteamParticle.mat");
            if (steamMat == null) steamMat = LoadMat("Assets/_Project/Data/Mat_SmokeParticle.mat");

            Vector3 toTarget = impactWorldPos - nozzleWorldPos;
            float dist = toTarget.magnitude;
            Vector3 launchDir = (toTarget.normalized + Vector3.up * 0.20f).normalized;
            Quaternion sprayRot = Quaternion.LookRotation(launchDir, Vector3.up);

            var sprayRoot = new GameObject("Live_Firefighter_WaterSpray_VFX");
            sprayRoot.transform.SetParent(parent);
            sprayRoot.transform.position = nozzleWorldPos + launchDir * 0.08f;
            sprayRoot.transform.rotation = sprayRot;

            // 1. High-Pressure Stretched-Billboard Core Water Jet (tapers razor-sharp right at the brass tip!)
            var jetGo = new GameObject("Water_CoreJet_Stream");
            jetGo.transform.SetParent(sprayRoot.transform, false);
            jetGo.transform.localRotation = Quaternion.identity;

            var jetPs = jetGo.AddComponent<ParticleSystem>();
            var jMain = jetPs.main;
            jMain.loop = true;
            jMain.prewarm = true;
            jMain.simulationSpace = ParticleSystemSimulationSpace.World;
            float speed = Mathf.Clamp(dist * 2.85f, 9.0f, 13.0f);
            float life = dist / speed * 1.03f;
            jMain.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.94f, speed * 1.06f);
            jMain.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.92f, life * 1.08f);
            jMain.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.20f);
            jMain.startColor = new Color(0.68f, 0.95f, 1.0f, 0.95f);
            jMain.gravityModifier = 0.42f;
            jMain.maxParticles = 95;

            var jEm = jetPs.emission;
            jEm.rateOverTime = 70f;

            var jSh = jetPs.shape;
            jSh.shapeType = ParticleSystemShapeType.Cone;
            jSh.angle = 1.8f;
            jSh.radius = 0.025f;

            var jSize = jetPs.sizeOverLifetime;
            jSize.enabled = true;
            jSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 1.45f));

            var jCol = jetPs.colorOverLifetime;
            jCol.enabled = true;
            var jGrad = new Gradient();
            jGrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.88f, 0.98f, 1f), 0f), new GradientColorKey(new Color(0.38f, 0.86f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.88f, 0.78f), new GradientAlphaKey(0f, 1f) }
            );
            jCol.color = jGrad;

            var jRend = jetGo.GetComponent<ParticleSystemRenderer>();
            jRend.renderMode = ParticleSystemRenderMode.Stretch;
            jRend.lengthScale = 2.3f;
            jRend.velocityScale = 0.055f;
            if (waterMat != null) jRend.sharedMaterial = waterMat;

            // 2. Fine Spray Mist Cone (starts tiny at nozzle tip and blooms mid-flight so it never clips character face)
            var mistGo = new GameObject("Water_FineMist");
            mistGo.transform.SetParent(sprayRoot.transform, false);
            mistGo.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            mistGo.transform.localRotation = Quaternion.identity;

            var mistPs = mistGo.AddComponent<ParticleSystem>();
            var mMain = mistPs.main;
            mMain.loop = true;
            mMain.prewarm = true;
            mMain.simulationSpace = ParticleSystemSimulationSpace.World;
            mMain.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.70f, speed * 0.98f);
            mMain.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.72f, life * 1.10f);
            mMain.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            mMain.startColor = new Color(0.80f, 0.96f, 1.0f, 0.40f);
            mMain.gravityModifier = 0.24f;
            mMain.maxParticles = 60;

            var mEm = mistPs.emission;
            mEm.rateOverTime = 30f;

            var mSh = mistPs.shape;
            mSh.shapeType = ParticleSystemShapeType.Cone;
            mSh.angle = 5.5f;
            mSh.radius = 0.03f;

            var mSize = mistPs.sizeOverLifetime;
            mSize.enabled = true;
            mSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.35f, 1f, 1.95f));

            var mCol = mistPs.colorOverLifetime;
            mCol.enabled = true;
            var mGrad = new Gradient();
            mGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.55f, 0.88f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.22f), new GradientAlphaKey(0f, 1f) }
            );
            mCol.color = mGrad;
            if (waterMat != null) mistGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = waterMat;

            // 3. Water Impact Foam Splash + Ground Ripples + Sizzling White Steam Plume at Fire Edge!
            var impactRoot = new GameObject("Water_FireImpact_SplashAndSteam");
            impactRoot.transform.SetParent(parent);
            impactRoot.transform.position = impactWorldPos;

            var splashGo = new GameObject("Impact_WaterSplash");
            splashGo.transform.SetParent(impactRoot.transform, false);
            splashGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var spPs = splashGo.AddComponent<ParticleSystem>();
            var spMain = spPs.main;
            spMain.loop = true;
            spMain.prewarm = true;
            spMain.simulationSpace = ParticleSystemSimulationSpace.World;
            spMain.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.58f);
            spMain.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.8f);
            spMain.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            spMain.startColor = new Color(0.85f, 0.98f, 1f, 0.92f);
            spMain.gravityModifier = 1.05f;
            spMain.maxParticles = 45;
            var spEm = spPs.emission;
            spEm.rateOverTime = 34f;
            var spSh = spPs.shape;
            spSh.shapeType = ParticleSystemShapeType.Cone;
            spSh.angle = 42f;
            spSh.radius = 0.25f;
            if (waterMat != null) splashGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = waterMat;

            if (rippleMat != null)
            {
                var ripGo = new GameObject("Impact_GroundRipples");
                ripGo.transform.SetParent(impactRoot.transform, false);
                ripGo.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                var rPs = ripGo.AddComponent<ParticleSystem>();
                var rMain = rPs.main;
                rMain.loop = true;
                rMain.prewarm = true;
                rMain.startLifetime = 0.75f;
                rMain.startSpeed = 0f;
                rMain.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
                rMain.startColor = new Color(0.70f, 0.94f, 1f, 0.65f);
                rMain.maxParticles = 12;
                var rEm = rPs.emission;
                rEm.rateOverTime = 5f;
                var rSize = rPs.sizeOverLifetime;
                rSize.enabled = true;
                rSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.35f, 1f, 2.2f));
                var rCol = rPs.colorOverLifetime;
                rCol.enabled = true;
                var rGrad = new Gradient();
                rGrad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.5f, 0.9f, 1f), 1f) },
                    new[] { new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(0f, 1f) }
                );
                rCol.color = rGrad;
                var rRend = ripGo.GetComponent<ParticleSystemRenderer>();
                rRend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                rRend.sharedMaterial = rippleMat;
            }

            // Sizzling White Steam Plume rising where cold hose water meets burning peat!
            var steamGo = new GameObject("Impact_SizzlingSteam");
            steamGo.transform.SetParent(impactRoot.transform, false);
            steamGo.transform.localPosition = new Vector3(0.15f, 0.12f, -0.05f);
            steamGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var stPs = steamGo.AddComponent<ParticleSystem>();
            var stMain = stPs.main;
            stMain.loop = true;
            stMain.prewarm = true;
            stMain.simulationSpace = ParticleSystemSimulationSpace.World;
            stMain.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            stMain.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 2.8f);
            stMain.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            stMain.startColor = new Color(0.96f, 0.97f, 0.99f, 0.52f);
            stMain.maxParticles = 45;

            var stEm = stPs.emission;
            stEm.rateOverTime = 16f;

            var stSh = stPs.shape;
            stSh.shapeType = ParticleSystemShapeType.Cone;
            stSh.angle = 18f;
            stSh.radius = 0.28f;

            var stVel = stPs.velocityOverLifetime;
            stVel.enabled = true;
            stVel.space = ParticleSystemSimulationSpace.World;
            stVel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            stVel.y = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            stVel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

            var stSize = stPs.sizeOverLifetime;
            stSize.enabled = true;
            stSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 2.45f));

            var stCol = stPs.colorOverLifetime;
            stCol.enabled = true;
            var stGrad = new Gradient();
            stGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.92f, 0.90f, 0.86f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.20f), new GradientAlphaKey(0f, 1f) }
            );
            stCol.color = stGrad;
            if (steamMat != null) steamGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = steamMat;
            return sprayRoot.transform;
        }

        private static Material CreateOrUpdateTexturedMat(string path, Texture tex, Color tint, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            mat.color = tint;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void SpawnMenuAnimal(string fbxPath, string name, Vector3 pos, float yaw, float scale, string ctrlPath, Transform parent)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (asset == null) return;
            var go = SpawnFBX(asset, parent, name, pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
            RemoveCollidersRecursive(go);
            var anim = go.GetComponent<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ctrlPath);
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;
        }

        private static void BuildRoaringWildfiresSmokeAndAsh(Transform root, PeatPalette palette, List<Light> flickerLights)
        {
            var vfxGroup = new GameObject("Wildfire_SmokePlumes_And_AmbientAsh");
            vfxGroup.transform.SetParent(root);

            float groundY = BaseGroundY + 0.08f;
            var rng = new System.Random(99);
            var stumpAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/stump_old.fbx");
            var rockSmallAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_smallFlatA.fbx");
            var emberMat = LoadMat("Assets/_Project/Data/Mat_EmberGlow.mat");
            var crackMat = LoadMat("Assets/_Project/Data/Mat_CrackDecal.mat");
            var flameMat = LoadMat("Assets/_Project/Data/Mat_FlameParticle.mat");
            var smokeMat = LoadMat("Assets/_Project/Data/Mat_SmokeParticle.mat");
            var sparkMat = LoadMat("Assets/_Project/Data/Mat_EmberSpark.mat");

            // 1. Foreground Peat Wildfires right across the Firebreak Trench (being actively hosed down!)
            SpawnRoaringHotspot(vfxGroup.transform, "Peat_Fire_Main", new Vector3(6.65f, groundY, -0.45f), 1.28f, false, emberMat, crackMat, flameMat, smokeMat, sparkMat, stumpAsset, rockSmallAsset, palette, rng, flickerLights);
            SpawnRoaringHotspot(vfxGroup.transform, "Peat_Fire_Secondary", new Vector3(9.8f, groundY, -1.35f), 1.08f, false, emberMat, crackMat, flameMat, smokeMat, sparkMat, stumpAsset, rockSmallAsset, palette, rng, flickerLights);
            SpawnRoaringHotspot(vfxGroup.transform, "Peat_Fire_EastFlank", new Vector3(13.2f, groundY, -1.9f), 1.15f, true, emberMat, crackMat, flameMat, smokeMat, sparkMat, stumpAsset, rockSmallAsset, palette, rng, flickerLights);

            // 2. Massive Midground & Horizon Forest Wildfires with Tall Billowing Smoke Plumes (dramatic in Title Screen y=11.5 pitch=3° AND Menu!)
            SpawnRoaringHotspot(vfxGroup.transform, "Forest_Inferno_East1", new Vector3(18.5f, groundY, 19.5f), 2.15f, true, emberMat, crackMat, flameMat, smokeMat, sparkMat, stumpAsset, rockSmallAsset, palette, rng, flickerLights);
            SpawnRoaringHotspot(vfxGroup.transform, "Forest_Inferno_East2", new Vector3(24.5f, groundY, 25.0f), 2.55f, true, emberMat, crackMat, flameMat, smokeMat, sparkMat, stumpAsset, rockSmallAsset, palette, rng, flickerLights);
            SpawnRoaringHotspot(vfxGroup.transform, "Forest_Inferno_East3", new Vector3(19.5f, groundY, 32.0f), 2.30f, true, emberMat, crackMat, flameMat, smokeMat, sparkMat, stumpAsset, rockSmallAsset, palette, rng, flickerLights);
            SpawnRoaringHotspot(vfxGroup.transform, "Forest_Inferno_West1", new Vector3(-19.0f, groundY, 23.5f), 2.20f, true, emberMat, crackMat, flameMat, smokeMat, sparkMat, stumpAsset, rockSmallAsset, palette, rng, flickerLights);
            SpawnRoaringHotspot(vfxGroup.transform, "Forest_Inferno_West2", new Vector3(-25.5f, groundY, 31.0f), 2.40f, true, emberMat, crackMat, flameMat, smokeMat, sparkMat, stumpAsset, rockSmallAsset, palette, rng, flickerLights);

            // 3. Full-Screen Ambient Glowing Wildfire Cinders & Drifting Ash Flakes (covers BOTH Title y=11.5 & Menu y=2.65!)
            BuildAmbientCindersAndAsh(vfxGroup.transform, sparkMat, smokeMat);
        }

        private static void BuildAmbientCindersAndAsh(Transform parent, Material sparkMat, Material smokeMat)
        {
            // A. Glowing Orange-Gold Wildfire Cinders drifting across the valley & sky
            var cindersGo = new GameObject("Menu_Ambient_GlowingCinders");
            cindersGo.transform.SetParent(parent);
            cindersGo.transform.position = new Vector3(1.5f, 5.5f, 4.0f);

            var cPs = cindersGo.AddComponent<ParticleSystem>();
            var cMain = cPs.main;
            cMain.loop = true;
            cMain.prewarm = true;
            cMain.simulationSpace = ParticleSystemSimulationSpace.World;
            cMain.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 7.5f);
            cMain.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
            cMain.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.15f);
            cMain.startColor = new Color(1.0f, 0.78f, 0.28f, 0.92f);
            cMain.maxParticles = 110;

            var cEm = cPs.emission;
            cEm.rateOverTime = 18f;

            var cSh = cPs.shape;
            cSh.shapeType = ParticleSystemShapeType.Box;
            cSh.scale = new Vector3(28f, 14f, 22f);

            // ALL 3 velocityOverLifetime axes in TwoConstants mode -> 0 Unity curve errors!
            var cVel = cPs.velocityOverLifetime;
            cVel.enabled = true;
            cVel.space = ParticleSystemSimulationSpace.World;
            cVel.x = new ParticleSystem.MinMaxCurve(-0.55f, -0.15f);
            cVel.y = new ParticleSystem.MinMaxCurve(0.12f, 0.45f);
            cVel.z = new ParticleSystem.MinMaxCurve(-0.20f, 0.15f);

            var cCol = cPs.colorOverLifetime;
            cCol.enabled = true;
            var cGrad = new Gradient();
            cGrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.92f, 0.48f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.10f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) }
            );
            cCol.color = cGrad;
            if (sparkMat != null) cindersGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = sparkMat;

            // B. Subtle Dark Charcoal Ash Flakes drifting lazily on the tropical breeze
            var ashGo = new GameObject("Menu_Ambient_AshFlakes");
            ashGo.transform.SetParent(parent);
            ashGo.transform.position = new Vector3(1.0f, 6.0f, 3.5f);

            var aPs = ashGo.AddComponent<ParticleSystem>();
            var aMain = aPs.main;
            aMain.loop = true;
            aMain.prewarm = true;
            aMain.simulationSpace = ParticleSystemSimulationSpace.World;
            aMain.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 8.5f);
            aMain.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
            aMain.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            aMain.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            aMain.startColor = new Color(0.22f, 0.19f, 0.17f, 0.55f);
            aMain.maxParticles = 85;

            var aEm = aPs.emission;
            aEm.rateOverTime = 13f;

            var aSh = aPs.shape;
            aSh.shapeType = ParticleSystemShapeType.Box;
            aSh.scale = new Vector3(26f, 14f, 20f);

            var aVel = aPs.velocityOverLifetime;
            aVel.enabled = true;
            aVel.space = ParticleSystemSimulationSpace.World;
            aVel.x = new ParticleSystem.MinMaxCurve(-0.65f, -0.22f);
            aVel.y = new ParticleSystem.MinMaxCurve(-0.28f, -0.05f);
            aVel.z = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);

            var aCol = aPs.colorOverLifetime;
            aCol.enabled = true;
            var aGrad = new Gradient();
            aGrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.26f, 0.22f, 0.20f), 0f), new GradientColorKey(new Color(0.18f, 0.16f, 0.15f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.25f), new GradientAlphaKey(0.50f, 0.75f), new GradientAlphaKey(0f, 1f) }
            );
            aCol.color = aGrad;
            if (smokeMat != null) ashGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = smokeMat;
        }

        private static void SpawnRoaringHotspot(
            Transform parent, string name, Vector3 pos, float scale, bool tallSkyPlume,
            Material emberMat, Material crackMat, Material flameMat, Material smokeMat, Material sparkMat,
            GameObject stumpAsset, GameObject rockAsset, PeatPalette palette, System.Random rng,
            List<Light> flickerLights)
        {
            var spotRoot = new GameObject(name);
            spotRoot.transform.SetParent(parent);
            spotRoot.transform.position = pos;

            if (crackMat != null)
            {
                var crack = GameObject.CreatePrimitive(PrimitiveType.Quad);
                crack.name = "Subsurface_Crack";
                crack.transform.SetParent(spotRoot.transform, false);
                crack.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                crack.transform.localRotation = Quaternion.Euler(90f, 25f, 0f);
                crack.transform.localScale = Vector3.one * (2.4f * scale);
                RemoveCollider(crack);
                crack.GetComponent<Renderer>().sharedMaterial = crackMat;
            }

            if (emberMat != null)
            {
                var glowBed = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                glowBed.name = "Glowing_Ember_Bed";
                glowBed.transform.SetParent(spotRoot.transform, false);
                glowBed.transform.localPosition = new Vector3(0f, 0.01f, 0f);
                glowBed.transform.localScale = new Vector3(1.15f * scale, 0.025f, 1.15f * scale);
                RemoveCollider(glowBed);
                glowBed.GetComponent<Renderer>().sharedMaterial = emberMat;
            }

            if (stumpAsset != null)
            {
                var stump = SpawnFBX(stumpAsset, spotRoot.transform, "Charred_Stump", pos + new Vector3(0.52f * scale, -0.02f, 0.28f * scale), Quaternion.Euler(0f, 42f, 0f), Vector3.one * (1.25f * scale));
                ApplyCohesiveMaterials(stump, palette, rng, true);
                RemoveCollidersRecursive(stump);
            }

            if (rockAsset != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    float ang = i * 120f * Mathf.Deg2Rad;
                    Vector3 rPos = pos + new Vector3(Mathf.Cos(ang) * 0.72f * scale, -0.02f, Mathf.Sin(ang) * 0.72f * scale);
                    var rk = SpawnFBX(rockAsset, spotRoot.transform, $"Charred_Clod_{i}", rPos, Quaternion.Euler(0f, i * 67f, 0f), Vector3.one * (1.25f * scale));
                    ApplyCohesiveMaterials(rk, palette, rng, true);
                    RemoveCollidersRecursive(rk);
                }
            }

            var fireLightGo = new GameObject(name + "_Light");
            fireLightGo.transform.SetParent(spotRoot.transform, false);
            fireLightGo.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            var pt = fireLightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.48f, 0.12f);
            pt.range = 9.5f * scale;
            pt.intensity = 2.8f * scale;
            pt.shadows = LightShadows.None;
            flickerLights.Add(pt);

            // 1. Roaring Outer Orange-Red Teardrop Flames
            var flameGo = new GameObject(name + "_OuterFlames");
            flameGo.transform.SetParent(spotRoot.transform, false);
            flameGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            var fps = flameGo.AddComponent<ParticleSystem>();
            var fMain = fps.main;
            fMain.prewarm = true;
            fMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            fMain.startSpeed = new ParticleSystem.MinMaxCurve(1.35f * scale, 2.35f * scale);
            fMain.startSize = new ParticleSystem.MinMaxCurve(0.65f * scale, 1.15f * scale);
            fMain.startColor = new Color(1.0f, 0.48f, 0.10f, 0.95f);
            fMain.maxParticles = 42;
            var fEm = fps.emission;
            fEm.rateOverTime = 24f;
            var fSh = fps.shape;
            fSh.shapeType = ParticleSystemShapeType.Circle;
            fSh.radius = 0.45f * scale;
            var fCol = fps.colorOverLifetime;
            fCol.enabled = true;
            var fGrad = new Gradient();
            fGrad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.88f, 0.30f), 0f), new GradientColorKey(new Color(1f, 0.38f, 0.06f), 0.52f), new GradientColorKey(new Color(0.75f, 0.10f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.18f), new GradientAlphaKey(0f, 1f) }
            );
            fCol.color = fGrad;
            var fSize = fps.sizeOverLifetime;
            fSize.enabled = true;
            fSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1.05f, 1f, 0.16f));
            if (flameMat != null) flameGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = flameMat;

            // 2. Hot Inner Yellow-White Core
            var coreGo = new GameObject(name + "_InnerCore");
            coreGo.transform.SetParent(spotRoot.transform, false);
            coreGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            var cps = coreGo.AddComponent<ParticleSystem>();
            var cMain = cps.main;
            cMain.prewarm = true;
            cMain.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.55f);
            cMain.startSpeed = new ParticleSystem.MinMaxCurve(0.75f * scale, 1.35f * scale);
            cMain.startSize = new ParticleSystem.MinMaxCurve(0.38f * scale, 0.65f * scale);
            cMain.startColor = new Color(1.0f, 0.96f, 0.68f, 0.95f);
            cMain.maxParticles = 22;
            var cEm = cps.emission;
            cEm.rateOverTime = 16f;
            var cSh = cps.shape;
            cSh.shapeType = ParticleSystemShapeType.Circle;
            cSh.radius = 0.22f * scale;
            var cSize = cps.sizeOverLifetime;
            cSize.enabled = true;
            cSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.12f));
            if (flameMat != null) coreGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = flameMat;

            // 3. Rising Sparks Fountain above the flames
            if (sparkMat != null)
            {
                var spkGo = new GameObject(name + "_RisingSparks");
                spkGo.transform.SetParent(spotRoot.transform, false);
                spkGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                spkGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                var kPs = spkGo.AddComponent<ParticleSystem>();
                var kMain = kPs.main;
                kMain.prewarm = true;
                kMain.simulationSpace = ParticleSystemSimulationSpace.World;
                kMain.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
                kMain.startSpeed = new ParticleSystem.MinMaxCurve(1.4f * scale, 2.8f * scale);
                kMain.startSize = new ParticleSystem.MinMaxCurve(0.06f * scale, 0.14f * scale);
                kMain.startColor = new Color(1f, 0.80f, 0.25f, 0.95f);
                kMain.maxParticles = 28;
                var kEm = kPs.emission;
                kEm.rateOverTime = 10f;
                var kSh = kPs.shape;
                kSh.shapeType = ParticleSystemShapeType.Cone;
                kSh.angle = 18f;
                kSh.radius = 0.25f * scale;
                kGoRenderer(spkGo, sparkMat);
            }

            // 4. Tall Billowing Wildfire Smoke Plume rising into the sunset sky!
            var smokeGo = new GameObject(name + "_SmokePlume");
            smokeGo.transform.SetParent(spotRoot.transform, false);
            smokeGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            smokeGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var sps = smokeGo.AddComponent<ParticleSystem>();
            var sMain = sps.main;
            sMain.prewarm = true;
            sMain.startLifetime = tallSkyPlume
                ? new ParticleSystem.MinMaxCurve(6.5f, 9.5f)
                : new ParticleSystem.MinMaxCurve(4.2f, 6.2f);
            sMain.startSpeed = tallSkyPlume
                ? new ParticleSystem.MinMaxCurve(1.45f * scale, 2.25f * scale)
                : new ParticleSystem.MinMaxCurve(1.15f * scale, 1.75f * scale);
            sMain.startSize = tallSkyPlume
                ? new ParticleSystem.MinMaxCurve(0.85f * scale, 1.55f * scale)
                : new ParticleSystem.MinMaxCurve(0.55f * scale, 0.95f * scale);
            sMain.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            sMain.startColor = new Color(0.26f, 0.22f, 0.20f, tallSkyPlume ? 0.48f : 0.36f);
            sMain.maxParticles = tallSkyPlume ? 65 : 42;
            sMain.simulationSpace = ParticleSystemSimulationSpace.World;

            var sEm = sps.emission;
            sEm.rateOverTime = tallSkyPlume ? 7.5f : 6.0f;

            var sSh = sps.shape;
            sSh.shapeType = ParticleSystemShapeType.Cone;
            sSh.angle = 11f;
            sSh.radius = 0.32f * scale;

            // Wind drift on smoke columns (ALL 3 axes in TwoConstants mode -> 0 errors!)
            var sVel = sps.velocityOverLifetime;
            sVel.enabled = true;
            sVel.space = ParticleSystemSimulationSpace.World;
            sVel.x = new ParticleSystem.MinMaxCurve(-0.55f, -0.18f);
            sVel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            sVel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);

            var sCol = sps.colorOverLifetime;
            sCol.enabled = true;
            var sGrad = new Gradient();
            sGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.32f, 0.25f, 0.21f), 0f),
                    new GradientColorKey(new Color(0.45f, 0.38f, 0.33f), 0.55f),
                    new GradientColorKey(new Color(0.68f, 0.58f, 0.48f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(tallSkyPlume ? 0.48f : 0.36f, 0.20f),
                    new GradientAlphaKey(tallSkyPlume ? 0.32f : 0.22f, 0.68f),
                    new GradientAlphaKey(0f, 1f)
                }
            );
            sCol.color = sGrad;

            var sSize = sps.sizeOverLifetime;
            sSize.enabled = true;
            sSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, tallSkyPlume ? 3.35f : 2.75f));
            if (smokeMat != null) smokeGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = smokeMat;
        }

        private static void kGoRenderer(GameObject go, Material mat)
        {
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private static void ApplyCohesiveMaterials(GameObject go, PeatPalette mats, System.Random rng, bool charredOverride)
        {
            if (go == null || mats == null) return;
            Material chosenCanopy = (mats.canopies != null && mats.canopies.Length > 0)
                ? mats.canopies[rng.Next(mats.canopies.Length)]
                : mats.swampMoss;

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var shared = r.sharedMaterials;
                var replaced = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    string slotName = shared[i] != null ? shared[i].name.ToLowerInvariant() : "";
                    if (charredOverride)
                    {
                        if (slotName.Contains("dirt") || slotName.Contains("stone"))
                            replaced[i] = mats.charredStone != null ? mats.charredStone : mats.swampBoulder;
                        else if (slotName.Contains("leaf") || slotName.Contains("_defaultmat") || slotName.Contains("daun") || slotName.Contains("green") || slotName.Contains("canopy"))
                            replaced[i] = mats.wiltedCanopy != null ? mats.wiltedCanopy : mats.barkDark;
                        else
                            replaced[i] = mats.barkDark != null ? mats.barkDark : shared[i];
                        continue;
                    }

                    if (slotName.Contains("leaf") || slotName.Contains("_defaultmat"))
                        replaced[i] = chosenCanopy != null ? chosenCanopy : shared[i];
                    else if (slotName.Contains("grass"))
                        replaced[i] = mats.swampMoss != null ? mats.swampMoss : shared[i];
                    else if (slotName.Contains("dirt") || slotName.Contains("stone"))
                        replaced[i] = mats.swampBoulder != null ? mats.swampBoulder : shared[i];
                    else if (slotName.Contains("woodinner"))
                        replaced[i] = mats.woodInner != null ? mats.woodInner : shared[i];
                    else if (slotName.Contains("woodbark") || slotName.Contains("wooddark"))
                        replaced[i] = mats.barkDark != null ? mats.barkDark : shared[i];
                    else if (slotName.Contains("wood"))
                        replaced[i] = mats.barkMed != null ? mats.barkMed : shared[i];
                    else
                        replaced[i] = shared[i];
                }
                r.sharedMaterials = replaced;
            }
        }

        private static Sprite GetOrCreateLeftScrimSprite()
        {
            var tex = new Texture2D(64, 2, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            for (int x = 0; x < 64; x++)
            {
                float u = x / 63f;
                float alpha = Mathf.Pow(1f - u, 1.85f) * 0.58f;
                Color c = new Color(0.05f, 0.04f, 0.03f, alpha);
                tex.SetPixel(x, 0, c);
                tex.SetPixel(x, 1, c);
            }
            tex.Apply();

            File.WriteAllBytes(ScrimTexPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(ScrimTexPath, ImportAssetOptions.ForceUpdate);

            var ti = AssetImporter.GetAtPath(ScrimTexPath) as TextureImporter;
            if (ti != null && (ti.textureType != TextureImporterType.Sprite || !ti.alphaIsTransparency))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(ScrimTexPath);
        }

        private static void SetupMenuUIEnhancements(VolumeProfile volumeProfile)
        {
            var canvas = GameObject.Find("Canvas");
            if (canvas == null) return;

            var kalamRegular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Font/Kalam-Regular SDF.asset");
            var kalamBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Font/Kalam-Bold SDF.asset");
            var bodyFont = kalamRegular != null ? kalamRegular : (kalamBold != null ? kalamBold : TMP_Settings.defaultFontAsset);

            // 1. Keep Mainmenu milky-white overlay disabled & place Left Gradient Scrim so 3D diorama stays 100% crisp!
            var mainmenuTr = canvas.transform.Find("Mainmenu");
            if (mainmenuTr != null)
            {
                var panelWashImg = mainmenuTr.GetComponent<Image>();
                if (panelWashImg != null)
                {
                    Undo.RecordObject(panelWashImg, "Clear Milky Mainmenu Overlay");
                    panelWashImg.color = new Color(0f, 0f, 0f, 0f);
                    panelWashImg.raycastTarget = false;
                    panelWashImg.enabled = false;
                }

                var scrimSprite = GetOrCreateLeftScrimSprite();
                var scrimGo = new GameObject("LeftMenu_GradientScrim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                scrimGo.transform.SetParent(mainmenuTr, false);
                scrimGo.transform.SetAsFirstSibling();

                var srt = scrimGo.GetComponent<RectTransform>();
                srt.anchorMin = new Vector2(0f, 0f);
                srt.anchorMax = new Vector2(0.45f, 1f);
                srt.offsetMin = Vector2.zero;
                srt.offsetMax = Vector2.zero;

                var img = scrimGo.GetComponent<Image>();
                img.sprite = scrimSprite;
                img.color = Color.white;
                img.raycastTarget = false;
            }

            // 2. Populate AboutPanel ("Tentang")
            Transform aboutTr = null;
            foreach (var tr in canvas.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name == "AboutPanel") { aboutTr = tr; break; }
            }
            if (aboutTr != null)
            {
                var contentRoot = new GameObject("AboutContent_Root", typeof(RectTransform));
                contentRoot.transform.SetParent(aboutTr, false);
                var art = contentRoot.GetComponent<RectTransform>();
                art.anchorMin = Vector2.zero;
                art.anchorMax = Vector2.one;
                art.offsetMin = new Vector2(48f, 40f);
                art.offsetMax = new Vector2(-48f, -108f);

                var aboutTxtGo = new GameObject("AboutBodyText", typeof(RectTransform), typeof(TextMeshProUGUI));
                aboutTxtGo.transform.SetParent(contentRoot.transform, false);
                var trt = aboutTxtGo.GetComponent<RectTransform>();
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;

                var aboutTmp = aboutTxtGo.GetComponent<TextMeshProUGUI>();
                aboutTmp.font = bodyFont;
                aboutTmp.fontSize = 24f;
                aboutTmp.color = new Color(0.98f, 0.95f, 0.88f, 1f);
                aboutTmp.alignment = TextAlignmentOptions.TopLeft;
                aboutTmp.lineSpacing = 6f;
                aboutTmp.raycastTarget = false;
                aboutTmp.text =
                    "<color=#FFD56B><b>MISI PELESTARIAN GAMBUT</b></color>\n" +
                    "Padamkan bara api bawah tanah sebelum merembet ke Desa Kalimantan dan Cagar Alam Satwa. Bertahanlah menjaga ekosistem gambut hingga hujan turun!\n\n" +
                    "<color=#FFD56B><b>KONTROL UTAMA</b></color>\n" +
                    "• <b>WASD / Panah</b> : Gerak    • <b>Shift</b> : Lari Cepat\n" +
                    "• <b>[1] Selang Air</b> (Klik Tahan) : Padamkan api & dinginkan gambut\n" +
                    "• <b>[2] Sekop Parit</b> : Gali sekat bakar untuk memutus rambatan bara\n" +
                    "• <b>[F] Anjing K-9</b> : Lacak titik panas bawah tanah   • <b>[Q]</b> : Bom Air\n" +
                    "• <b>[M]</b> Peta Taktis   • <b>[Esc]</b> Jeda / Pengaturan";
            }

            // 3. Clean QualityDropdown + Reset Tutorial row in Pengaturan
            Transform settingsTr = null;
            foreach (var tr in canvas.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name == "Pengaturan") { settingsTr = tr; break; }
            }
            if (settingsTr != null)
            {
                var qDropdown = settingsTr.GetComponentInChildren<TMP_Dropdown>(true);
                if (qDropdown != null)
                {
                    qDropdown.ClearOptions();
                    var names = QualitySettings.names;
                    var labels = new List<string>(names.Length);
                    for (int i = 0; i < names.Length; i++)
                    {
                        if (i == 0) labels.Add($"{names[i]} (Ringan / WebGL Cepat)");
                        else if (i == names.Length - 1) labels.Add($"{names[i]} (Visual Penuh)");
                        else labels.Add(names[i]);
                    }
                    qDropdown.AddOptions(labels);
                    qDropdown.value = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, Mathf.Max(0, labels.Count - 1));
                    qDropdown.RefreshShownValue();
                }

                if (settingsTr != null)
                {
                    var resetRow = new GameObject("Row_ResetTutorial", typeof(RectTransform));
                    resetRow.transform.SetParent(settingsTr, false);
                    var rrt = resetRow.GetComponent<RectTransform>();
                    rrt.anchorMin = new Vector2(0.5f, 0f);
                    rrt.anchorMax = new Vector2(0.5f, 0f);
                    rrt.pivot = new Vector2(0.5f, 0f);
                    rrt.anchoredPosition = new Vector2(0f, 36f);
                    rrt.sizeDelta = new Vector2(460f, 56f);

                    var btnGo = new GameObject("ResetTutorialButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(HoverOvalButton));
                    btnGo.transform.SetParent(resetRow.transform, false);
                    var brt = btnGo.GetComponent<RectTransform>();
                    brt.anchorMin = Vector2.zero;
                    brt.anchorMax = Vector2.one;
                    brt.offsetMin = Vector2.zero;
                    brt.offsetMax = Vector2.zero;

                    var img = btnGo.GetComponent<Image>();
                    img.color = new Color(0.24f, 0.14f, 0.08f, 0.85f);

                    var txtGo = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI));
                    txtGo.transform.SetParent(btnGo.transform, false);
                    var trt = txtGo.GetComponent<RectTransform>();
                    trt.anchorMin = Vector2.zero;
                    trt.anchorMax = Vector2.one;
                    trt.offsetMin = Vector2.zero;
                    trt.offsetMax = Vector2.zero;

                    var btnTmp = txtGo.GetComponent<TextMeshProUGUI>();
                    btnTmp.font = bodyFont;
                    btnTmp.fontSize = 26f;
                    btnTmp.fontStyle = FontStyles.Bold;
                    btnTmp.textWrappingMode = TextWrappingModes.NoWrap;
                    btnTmp.color = new Color(1f, 0.90f, 0.56f, 1f);
                    btnTmp.alignment = TextAlignmentOptions.Center;
                    btnTmp.text = "Ulangi Tutorial Lapangan";
                }
            }
        }

        private static Material LoadMat(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);

        private static Material CreateOrUpdateTiledGroundMat(string path, Material sourceMat, Color tint, Vector2 tiling)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            if (mat == null)
            {
                mat = sourceMat != null ? new Material(sourceMat) : new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (sourceMat != null)
            {
                mat.CopyPropertiesFromMaterial(sourceMat);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            mat.color = tint;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
            mat.mainTextureScale = tiling;
            if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tiling);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateSolidMat(string path, Color col, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.color = col;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateCloudMat(string path, Color col)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.color = col;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.02f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.28f, 0.22f, 0.14f));
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = scale;
            RemoveCollider(go);
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject SpawnFBX(GameObject prefab, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = scale;
            return go;
        }

        private static void StripBehavioursAndColliders(GameObject go)
        {
            if (go == null) return;
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb != null) Object.DestroyImmediate(mb);
            }
            RemoveCollidersRecursive(go);
        }

        private static void RemoveCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
        }

        private static void RemoveCollidersRecursive(GameObject go)
        {
            if (go == null) return;
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
            {
                if (col != null) Object.DestroyImmediate(col);
            }
        }
    }
}
