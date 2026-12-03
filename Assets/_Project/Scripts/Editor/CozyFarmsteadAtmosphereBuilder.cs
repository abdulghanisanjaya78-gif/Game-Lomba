using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Editor
{
    [InitializeOnLoad]
    public static class CozyFarmsteadAtmosphereBuilder
    {
        private const string RunOnceKey = "TunedGoldenHour_v2";

        static CozyFarmsteadAtmosphereBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (!SessionState.GetBool(RunOnceKey, false))
                {
                    var activeScene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
                    if (!string.Equals(activeScene.name, "SampleScene", System.StringComparison.Ordinal))
                        return;

                    SessionState.SetBool(RunOnceKey, true);
                    ApplyAtmosphere();
                    if (activeScene.isDirty)
                    {
                        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(activeScene);
                        Debug.Log("<color=green>[GoldenHour] Saved scene successfully!</color>");
                    }
                }
            };
        }

        [MenuItem("Api di Bawah Tanah/Theme/Apply Balanced Soft Contrast Palette")]
        [MenuItem("Api di Bawah Tanah/Theme/Apply Golden Hour Atmosphere")]
        [MenuItem("Api di Bawah Tanah/Theme/Apply Cozy Farmstead Atmosphere")]
        public static void ApplyAtmosphere()
        {
            var activeScene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if (!string.Equals(activeScene.name, "SampleScene", System.StringComparison.Ordinal))
            {
                Debug.LogWarning("[GoldenHour] Open SampleScene before applying atmosphere.");
                return;
            }

            Undo.SetCurrentGroupName("Apply Balanced Golden Hour Atmosphere");
            int undoGroup = Undo.GetCurrentGroup();

            Debug.Log("<color=green>[GoldenHour] Applying balanced, soft-contrast Peatland palette...</color>");

            // 1. Lighting & Sun
            ApplyLighting();

            // 2. Sky & Environment RenderSettings
            ApplyRenderSettings();

            // 3. Post-Processing Profile (URP Global Volume)
            ApplyPostProcessing();

            // 4. Harmonized Stylized & Textured Materials
            ApplyStylizedMaterials();

            // 5. Tighten Ground_Grid seams from stark 8cm black gaps to subtle 3cm cell hairlines
            NormalizeGroundTileSeams();

            // 6. Cleanup legacy Cozy_Farmstead_Decorations if redesigned Kampung Gambut Village is built
            var oldFarm = GameObject.Find("Cozy_Farmstead_Decorations");
            var villageArea = GameObject.Find("Village_Area");
            bool hasRedesignedVillage = villageArea != null && villageArea.transform.Find("Zone2_Alun_Alun") != null;
            if (hasRedesignedVillage && oldFarm != null)
            {
                Undo.DestroyObjectImmediate(oldFarm);
            }

            // 7. Update GridView tile colors
            ApplyGridViewColors();

            // 8. Save Scene and Assets
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();

            Undo.CollapseUndoOperations(undoGroup);
            Debug.Log("<color=green>[GoldenHour] Balanced atmosphere transformation COMPLETE!</color>");
        }

        private static void ApplyLighting()
        {
            var lightObj = GameObject.Find("Directional Light");
            if (lightObj != null)
            {
                var light = lightObj.GetComponent<Light>();
                if (light != null)
                {
                    Undo.RecordObject(light, "Update Sun Light");
                    light.color = new Color(1.0f, 0.91f, 0.76f); // Warm soft amber sunlight
                    light.intensity = 1.22f;
                    light.shadows = LightShadows.Soft;
                    light.shadowStrength = 0.54f; // Softer shadows to avoid crushed dark contrast
                }

                Undo.RecordObject(lightObj.transform, "Update Sun Angle");
                lightObj.transform.rotation = Quaternion.Euler(35f, -40f, 0f);
            }
        }

        private static void ApplyRenderSettings()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.81f, 0.94f);     // Soft twilight pastel blue
            RenderSettings.ambientEquatorColor = new Color(0.90f, 0.84f, 0.72f); // Gentle golden horizon bounce
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.40f, 0.30f);  // Lifted warm earth fill to soften dark shadows
            RenderSettings.ambientIntensity = 1.15f;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.90f, 0.85f, 0.76f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 50f;
            RenderSettings.fogEndDistance = 105f;

            var cam = Camera.main;
            if (cam != null)
            {
                Undo.RecordObject(cam, "Update Camera Sky");
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.55f, 0.74f, 0.92f); // Calm twilight dusk blue
            }
        }

        [MenuItem("Api di Bawah Tanah/Theme/Apply Post-Processing Opsi 2 (Warm Cinematic Firewatch)")]
        public static void ApplyPostProcessing()
        {
            var profilePath = "Assets/Settings/SampleSceneProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null) return;

            Undo.RecordObject(profile, "Update Post Processing Profile (Opsi 2 Warm Cinematic)");

            if (!profile.TryGet<Tonemapping>(out var tonemap)) tonemap = profile.Add<Tonemapping>(true);
            tonemap.active = true;
            tonemap.mode.overrideState = true;
            tonemap.mode.value = TonemappingMode.Neutral;

            if (!profile.TryGet<WhiteBalance>(out var wb)) wb = profile.Add<WhiteBalance>(true);
            wb.active = true;
            wb.temperature.overrideState = true;
            wb.temperature.value = 11f;
            wb.tint.overrideState = true;
            wb.tint.value = 3f;

            if (!profile.TryGet<ColorAdjustments>(out var colorAdj)) colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.active = true;
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.08f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 5f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 2f;
            colorAdj.colorFilter.overrideState = true;
            colorAdj.colorFilter.value = new Color(1.0f, 0.982f, 0.950f, 1f);

            if (!profile.TryGet<SplitToning>(out var split)) split = profile.Add<SplitToning>(true);
            split.active = true;
            split.shadows.overrideState = true;
            split.shadows.value = new Color(0.42f, 0.49f, 0.56f, 1f);
            split.highlights.overrideState = true;
            split.highlights.value = new Color(0.56f, 0.51f, 0.43f, 1f);
            split.balance.overrideState = true;
            split.balance.value = -8f;

            if (!profile.TryGet<ShadowsMidtonesHighlights>(out var smh)) smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.active = true;
            smh.shadows.overrideState = true;
            smh.shadows.value = new Vector4(0.99f, 1.00f, 1.01f, 0.01f);
            smh.midtones.overrideState = true;
            smh.midtones.value = new Vector4(1.00f, 1.00f, 1.00f, 0.0f);
            smh.highlights.overrideState = true;
            smh.highlights.value = new Vector4(1.01f, 1.00f, 0.98f, 0.0f);

            if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.08f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.36f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.58f;
            bloom.tint.overrideState = true;
            bloom.tint.value = new Color(1.0f, 0.92f, 0.78f, 1f);
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = true;

            if (!profile.TryGet<Vignette>(out var vignette)) vignette = profile.Add<Vignette>(true);
            vignette.active = true;
            vignette.color.overrideState = true;
            vignette.color.value = new Color(0.14f, 0.11f, 0.08f, 1f);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.12f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.44f;

            if (profile.TryGet<DepthOfField>(out var dof))
            {
                dof.active = false;
            }

            if (Camera.main != null)
            {
                var uacd = Camera.main.GetUniversalAdditionalCameraData();
                if (uacd != null)
                {
                    Undo.RecordObject(uacd, "Enable Camera SMAA");
                    uacd.renderPostProcessing = true;
                    uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    uacd.antialiasingQuality = AntialiasingQuality.Medium;
                    EditorUtility.SetDirty(uacd);
                }
            }

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        private static void ApplyStylizedMaterials()
        {
            var wetDiff = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/tex_peat_wet_diff_1k.jpg");
            var wetNor = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/tex_peat_wet_nor_1k.jpg");
            var dryDiff = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/tex_peat_dry_diff_1k.jpg");
            var dryNor = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/tex_peat_dry_nor_1k.jpg");
            var burnedDiff = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/tex_peat_burned_diff_1k.jpg");

            // Balanced Peatland palette: coherent moss-sage greens, gentle dry ochre transition, non-crushed burnt peat
            SetMaterialProps("Assets/_Project/Data/Mat_PeatGround.mat", new Color(0.64f, 0.76f, 0.44f), 0.10f, 0.08f, wetDiff, wetNor);
            SetMaterialProps("Assets/_Project/Data/Mat_SanctuaryGround.mat", new Color(0.56f, 0.72f, 0.38f), 0.10f, 0.08f, wetDiff, wetNor);
            SetMaterialProps("Assets/_Project/Data/Mat_DryPeat.mat", new Color(0.76f, 0.72f, 0.52f), 0.10f, 0.08f, dryDiff, dryNor);
            SetMaterialProps("Assets/_Project/Data/Mat_DirtRoad.mat", new Color(0.76f, 0.64f, 0.46f), 0.12f, 0.08f, dryDiff, dryNor);
            SetMaterialProps("Assets/_Project/Data/Mat_VillageGround.mat", new Color(0.68f, 0.56f, 0.42f), 0.12f, 0.08f, dryDiff, null);
            SetMaterialProps("Assets/_Project/Data/Mat_CharredPeat.mat", new Color(0.58f, 0.52f, 0.47f), 0.05f, -1f, burnedDiff, null);
            SetMaterialProps("Assets/_Project/Data/Mat_SwampMoss.mat", new Color(0.50f, 0.66f, 0.34f), 0.10f, 0.08f, wetDiff, wetNor);
            SetMaterialProps("Assets/_Project/Data/Mat_OuterPeatSkirt.mat", new Color(0.48f, 0.60f, 0.34f), 0.08f, 0.06f, wetDiff, wetNor, new Vector2(18f, 18f));

            SetMaterialProps("Assets/_Project/Data/Mat_BorderCliff.mat", new Color(0.58f, 0.49f, 0.39f), 0.15f);
            SetMaterialProps("Assets/_Project/Data/Mat_BridgeWood.mat", new Color(0.62f, 0.46f, 0.32f), 0.18f);
            SetMaterialProps("Assets/_Project/Data/Mat_EmberGlow.mat", new Color(1.000f, 0.420f, 0.050f), 0.80f);
            SetMaterialProps("Assets/_Project/Data/Mat_WindowGlow.mat", new Color(1.000f, 0.840f, 0.350f), 0.60f);

            var waterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_CanalWater.mat");
            if (waterMat != null)
            {
                Undo.RecordObject(waterMat, "Soften CanalWater Contrast");
                waterMat.SetColor("_BaseColor", new Color(0.22f, 0.52f, 0.58f, 0.90f));
                waterMat.SetColor("_Color", new Color(0.22f, 0.52f, 0.58f, 0.90f));
                if (waterMat.HasProperty("_ShallowColor")) waterMat.SetColor("_ShallowColor", new Color(0.28f, 0.60f, 0.66f, 1f));
                if (waterMat.HasProperty("_DeepColor")) waterMat.SetColor("_DeepColor", new Color(0.10f, 0.32f, 0.40f, 1f));
                if (waterMat.HasProperty("_FoamColor")) waterMat.SetColor("_FoamColor", new Color(0.62f, 0.76f, 0.78f, 0.55f));
                if (waterMat.HasProperty("_CausticColor")) waterMat.SetColor("_CausticColor", new Color(0.66f, 0.84f, 0.86f, 1f));
                if (waterMat.HasProperty("_FoamAmount")) waterMat.SetFloat("_FoamAmount", 0.08f);
                if (waterMat.HasProperty("_ShoreFoamDistance")) waterMat.SetFloat("_ShoreFoamDistance", 0.03f);
                if (waterMat.HasProperty("_ShoreOutlineWidth")) waterMat.SetFloat("_ShoreOutlineWidth", 1.8f);
                if (waterMat.HasProperty("_Smoothness")) waterMat.SetFloat("_Smoothness", 0.85f);
                EditorUtility.SetDirty(waterMat);
            }
        }

        private static void SetMaterialProps(
            string path,
            Color baseColor,
            float smoothness,
            float bumpScale = -1f,
            Texture2D baseMap = null,
            Texture2D bumpMap = null,
            Vector2? tiling = null)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) return;

            Undo.RecordObject(mat, "Update Material: " + mat.name);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_Color", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            if (baseMap != null)
            {
                mat.mainTexture = baseMap;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseMap);
            }
            if (tiling.HasValue)
            {
                mat.mainTextureScale = tiling.Value;
                if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tiling.Value);
                if (mat.HasProperty("_BumpMap")) mat.SetTextureScale("_BumpMap", tiling.Value);
            }
            if (bumpMap != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", bumpMap);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (bumpScale >= 0f && mat.HasProperty("_BumpScale"))
            {
                mat.SetFloat("_BumpScale", bumpScale);
            }
            EditorUtility.SetDirty(mat);
        }

        private static void NormalizeGroundTileSeams()
        {
            var groundRoot = GameObject.Find("--- ENVIRONMENT ---/Ground_Grid");
            if (groundRoot == null) return;

            for (int i = 0; i < groundRoot.transform.childCount; i++)
            {
                Transform child = groundRoot.transform.GetChild(i);
                if (child == null || !child.name.StartsWith("Tile_")) continue;
                Vector3 s = child.localScale;
                if (Mathf.Abs(s.x - 1.92f) < 0.02f || Mathf.Abs(s.z - 1.92f) < 0.02f)
                {
                    Undo.RecordObject(child, "Soften Ground Tile Seams");
                    child.localScale = new Vector3(1.97f, s.y, 1.97f);
                    EditorUtility.SetDirty(child);
                }
            }
        }

        private static void ApplyGridViewColors()
        {
            var gridView = Object.FindAnyObjectByType<GridView>();
            if (gridView == null) return;

            Undo.RecordObject(gridView, "Update GridView Colors");
            var so = new SerializedObject(gridView);

            SetSerializedColor(so, "wetSoilColor", new Color(0.460f, 0.355f, 0.255f));
            SetSerializedColor(so, "drySoilColor", new Color(0.740f, 0.660f, 0.480f));
            SetSerializedColor(so, "burningColor", new Color(1.380f, 0.500f, 0.120f));
            SetSerializedColor(so, "scorchedColor", new Color(0.280f, 0.250f, 0.230f));
            SetSerializedColor(so, "trenchColor", new Color(0.400f, 0.295f, 0.195f));
            var charredMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_CharredPeat.mat");
            var cmProp = so.FindProperty("charredTileMaterial");
            if (cmProp != null && charredMat != null) cmProp.objectReferenceValue = charredMat;

            so.ApplyModifiedProperties();
        }

        private static void SetSerializedColor(SerializedObject so, string propertyName, Color color)
        {
            var prop = so.FindProperty(propertyName);
            if (prop != null)
            {
                prop.colorValue = color;
            }
        }

        private static void ApplyFarmsteadProps()
        {
            var rootEnv = GameObject.Find("--- ENVIRONMENT ---");
            if (rootEnv == null) return;

            // Cari atau buat wadah Cozy Farmstead Decoration
            var farmRoot = rootEnv.transform.Find("Cozy_Farmstead_Decorations")?.gameObject;
            if (farmRoot != null)
            {
                Undo.DestroyObjectImmediate(farmRoot);
            }

            farmRoot = new GameObject("Cozy_Farmstead_Decorations");
            farmRoot.transform.SetParent(rootEnv.transform);
            Undo.RegisterCreatedObjectUndo(farmRoot, "Create Farmstead Props");

            // Asset paths dari Kenney NatureKit
            string pumpkinPath = "Assets/ThirdParty/Kenney/NatureKit/crop_pumpkin.fbx";
            string fencePath = "Assets/ThirdParty/Kenney/NatureKit/fence_simple.fbx";
            string fenceGatePath = "Assets/ThirdParty/Kenney/NatureKit/fence_gate.fbx";
            string dirtRowPath = "Assets/ThirdParty/Kenney/NatureKit/crops_dirtRow.fbx";
            string treeOakPath = "Assets/ThirdParty/Kenney/NatureKit/tree_oak.fbx";
            string cliffStepsPath = "Assets/ThirdParty/Kenney/NatureKit/cliff_steps_stone.fbx";
            string cliffBlockPath = "Assets/ThirdParty/Kenney/NatureKit/cliff_block_stone.fbx";

            var pumpkinAsset = AssetDatabase.LoadAssetAtPath<GameObject>(pumpkinPath);
            var fenceAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fencePath);
            var fenceGateAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fenceGatePath);
            var dirtRowAsset = AssetDatabase.LoadAssetAtPath<GameObject>(dirtRowPath);
            var treeOak = AssetDatabase.LoadAssetAtPath<GameObject>(treeOakPath);
            var cliffSteps = AssetDatabase.LoadAssetAtPath<GameObject>(cliffStepsPath);
            var cliffBlock = AssetDatabase.LoadAssetAtPath<GameObject>(cliffBlockPath);

            // 1. Kebun Labu (Pumpkin Patch) di area pelataran desa (x=44..52, z=12..18)
            if (pumpkinAsset != null)
            {
                var pumpkinPatch = new GameObject("Pumpkin_Patch");
                pumpkinPatch.transform.SetParent(farmRoot.transform);

                // Barisan labu oranye matang
                Vector3[] pumpkinPositions = new Vector3[]
                {
                    new Vector3(45.0f, 0.05f, 13.0f),
                    new Vector3(46.5f, 0.05f, 13.2f),
                    new Vector3(48.0f, 0.05f, 12.9f),
                    new Vector3(49.5f, 0.05f, 13.1f),
                    new Vector3(51.0f, 0.05f, 13.0f),

                    new Vector3(45.2f, 0.05f, 14.8f),
                    new Vector3(46.8f, 0.05f, 15.0f),
                    new Vector3(48.2f, 0.05f, 14.7f),
                    new Vector3(49.8f, 0.05f, 15.1f),
                    new Vector3(51.2f, 0.05f, 14.9f),

                    new Vector3(45.5f, 0.05f, 16.5f),
                    new Vector3(47.0f, 0.05f, 16.7f),
                    new Vector3(48.5f, 0.05f, 16.4f),
                    new Vector3(50.0f, 0.05f, 16.6f),
                    new Vector3(51.5f, 0.05f, 16.5f),
                };

                for (int i = 0; i < pumpkinPositions.Length; i++)
                {
                    var p = Object.Instantiate(pumpkinAsset, pumpkinPositions[i], Quaternion.Euler(0, Random.Range(0, 360), 0), pumpkinPatch.transform);
                    p.name = $"Pumpkin_{i + 1}";
                    p.transform.localScale = Vector3.one * Random.Range(1.3f, 1.65f); // Labu bulat besar segar
                }

                // Alur tanah kebun di bawah labu
                if (dirtRowAsset != null)
                {
                    for (int r = 0; r < 3; r++)
                    {
                        var row = Object.Instantiate(dirtRowAsset, new Vector3(48.0f, 0.02f, 13.0f + r * 1.8f), Quaternion.identity, pumpkinPatch.transform);
                        row.transform.localScale = new Vector3(3.5f, 1.0f, 0.9f);
                    }
                }

                // Pagar kayu keliling kebun labu
                if (fenceAsset != null)
                {
                    var fenceGroup = new GameObject("Pumpkin_Fence");
                    fenceGroup.transform.SetParent(pumpkinPatch.transform);

                    // Sisi Selatan (Depan)
                    for (float fx = 44.0f; fx <= 52.0f; fx += 2.0f)
                    {
                        if (Mathf.Abs(fx - 48.0f) < 0.5f && fenceGateAsset != null)
                        {
                            var gate = Object.Instantiate(fenceGateAsset, new Vector3(fx, 0.05f, 11.8f), Quaternion.identity, fenceGroup.transform);
                            gate.name = "Fence_Gate";
                        }
                        else
                        {
                            var f = Object.Instantiate(fenceAsset, new Vector3(fx, 0.05f, 11.8f), Quaternion.identity, fenceGroup.transform);
                            f.name = "Fence_South";
                        }
                    }

                    // Sisi Utara (Belakang)
                    for (float fx = 44.0f; fx <= 52.0f; fx += 2.0f)
                    {
                        var f = Object.Instantiate(fenceAsset, new Vector3(fx, 0.05f, 17.8f), Quaternion.identity, fenceGroup.transform);
                        f.name = "Fence_North";
                    }

                    // Sisi Barat & Timur
                    for (float fz = 12.8f; fz <= 16.8f; fz += 2.0f)
                    {
                        var fWest = Object.Instantiate(fenceAsset, new Vector3(43.5f, 0.05f, fz), Quaternion.Euler(0, 90, 0), fenceGroup.transform);
                        fWest.name = "Fence_West";

                        var fEast = Object.Instantiate(fenceAsset, new Vector3(52.5f, 0.05f, fz), Quaternion.Euler(0, 90, 0), fenceGroup.transform);
                        fEast.name = "Fence_East";
                    }
                }
            }

            // 2. Pohon Apel & Oak Rimbun Bertingkat (Stylized Round Trees)
            if (treeOak != null)
            {
                var treeGroup = new GameObject("Stylized_Apple_Trees");
                treeGroup.transform.SetParent(farmRoot.transform);

                Vector3[] treeSpots = new Vector3[]
                {
                    new Vector3(41.0f, 0.05f, 19.5f),
                    new Vector3(53.5f, 0.05f, 19.0f),
                    new Vector3(42.0f, 0.05f, 11.0f),
                    new Vector3(53.5f, 0.05f, 11.2f),
                    new Vector3(30.0f, 0.05f, 30.0f),
                    new Vector3(20.0f, 0.05f, 28.0f),
                };

                for (int i = 0; i < treeSpots.Length; i++)
                {
                    var tr = Object.Instantiate(treeOak, treeSpots[i], Quaternion.Euler(0, Random.Range(0, 360), 0), treeGroup.transform);
                    tr.name = $"Stylized_Tree_{i + 1}";
                    tr.transform.localScale = Vector3.one * Random.Range(1.1f, 1.4f);
                }
            }

            // 3. Undakan Tangga Batu (Stepped Stone Cliffs) sesuai gambar referensi
            if (cliffSteps != null)
            {
                var cliffGroup = new GameObject("Stepped_Stone_Terrace");
                cliffGroup.transform.SetParent(farmRoot.transform);

                // Tangga batu di tepi jalan setapak menuju kebun (x=38, z=14)
                var stairs = Object.Instantiate(cliffSteps, new Vector3(38.0f, 0.0f, 14.0f), Quaternion.Euler(0, -90, 0), cliffGroup.transform);
                stairs.name = "Stone_Stairs_Entrance";
                stairs.transform.localScale = new Vector3(1.8f, 1.0f, 1.5f);

                if (cliffBlock != null)
                {
                    var blockLeft = Object.Instantiate(cliffBlock, new Vector3(38.0f, 0.0f, 12.0f), Quaternion.identity, cliffGroup.transform);
                    blockLeft.name = "Stone_Cliff_Left";
                    blockLeft.transform.localScale = new Vector3(1.5f, 1.0f, 1.5f);

                    var blockRight = Object.Instantiate(cliffBlock, new Vector3(38.0f, 0.0f, 16.0f), Quaternion.identity, cliffGroup.transform);
                    blockRight.name = "Stone_Cliff_Right";
                    blockRight.transform.localScale = new Vector3(1.5f, 1.0f, 1.5f);
                }
            }
        }

        [MenuItem("Api di Bawah Tanah/Theme/Capture Contrast Preview")]
        public static void CaptureContrastPreview()
        {
            const string outPath = @"C:\Users\zaqi sonjaya\.gemini\antigravity\brain\cf0e1d8d-4a8e-4a95-9c7e-6b91b1a95947\scratch\contrast_after.png";
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(outPath));

            var camGo = new GameObject("Temp_PreviewCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.transform.position = new Vector3(18f, 38f, 34f);
            cam.transform.LookAt(new Vector3(18f, 0f, 46f), Vector3.forward);
            cam.fieldOfView = 52f;

            var rt = new RenderTexture(1280, 960, 24);
            cam.targetTexture = rt;
            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            System.IO.File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo);
            Debug.Log("[GoldenHour] Saved contrast preview to: " + outPath);
        }
    }
}
