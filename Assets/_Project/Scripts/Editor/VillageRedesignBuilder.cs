using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Editor
{
    /// <summary>
    /// Builds the redesigned "Kampung Gambut Nusantara" Village_Area in SampleScene.unity:
    /// - Zona 1 (Gerbang & Posko): Gapura, Menara Pantau Api (Watchtower), Tenda Posko, Papan Nama, Gerobak.
    /// - Zona 2 (Alun-Alun Tengah): Pelataran batu, Sumur Air Desa (Fountain), Tiang Bendera Merah Putih, Lentera & Bangku.
    /// - Zona 3 (Balai Desa & Hunian): Balai Desa (Rumah_Bugis_Saoraja) + 4 Rumah Adat Kalimantan berorientasi organik.
    /// - Zona 4 (Pasar & Kebun Tropis): Kios Pasar (stall-red/green), Kebun Jagung/Bambu/Labu/Melon berpagar rapi.
    /// Preserves Village_Perimeter_Fence & "Rumah_*" naming so VillageFenceFireVFX & VillageIntegrity work 100%.
    /// </summary>
    public static class VillageRedesignBuilder
    {
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        private const string Ftk = "Assets/ThirdParty/Kenney/FantasyTownKit/";
        private const string Nk = "Assets/ThirdParty/Kenney/NatureKit/";
        private const string PropsDir = "Assets/_Project/Prefabs/Props/";

        [MenuItem("Api di Bawah Tanah/Village/Build Redesigned Village")]
        public static void BuildRedesignedVillageMenu()
        {
            BuildRedesignedVillage(restorePreviousScene: true);
        }

        public static void BuildRedesignedVillage(bool restorePreviousScene = false)
        {
            if (Application.isPlaying)
            {
                Debug.LogError("[VillageRedesignBuilder] Exit Play Mode before building village.");
                return;
            }

            string prevScene = SceneManager.GetActiveScene().path;
            bool openedSample = false;
            if (prevScene != SampleScenePath)
            {
                EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);
                openedSample = true;
            }

            var envRoot = GameObject.Find("--- ENVIRONMENT ---");
            if (envRoot == null)
            {
                envRoot = new GameObject("--- ENVIRONMENT ---");
            }

            // Clean up old Village_Area & all instances of legacy Cozy_Farmstead_Decorations
            var oldVillage = envRoot.transform.Find("Village_Area")?.gameObject ?? GameObject.Find("Village_Area");
            if (oldVillage != null) Object.DestroyImmediate(oldVillage);

            GameObject oldFarm;
            while ((oldFarm = GameObject.Find("Cozy_Farmstead_Decorations")) != null)
            {
                Object.DestroyImmediate(oldFarm);
            }

            // Remove stray root-level legacy trees left inside Village_Area footprint (x=35.5..60.5, z=1.5..26.5)
            foreach (var rootGo in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                string n = rootGo.name;
                var p = rootGo.transform.position;
                if (n.StartsWith("Tree") && p.x >= 35.5f && p.x <= 60.5f && p.z >= 1.5f && p.z <= 26.5f)
                {
                    Object.DestroyImmediate(rootGo);
                }
            }

            var villageRoot = new GameObject("Village_Area");
            villageRoot.transform.SetParent(envRoot.transform, false);

            // Shared project materials
            var roofMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_House_Roof.mat");
            var plankMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_House_Planks.mat");
            var darkWoodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_House_Dark.mat");
            var clayMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_House_Clay.mat");
            var windowGlowMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_WindowGlow.mat");

            BuildPerimeterFence(villageRoot.transform);
            BuildZone1_GateAndCommandPost(villageRoot.transform);
            BuildZone2_AlunAlunAndWell(villageRoot.transform);
            BuildZone3_BalaiDesaAndHouses(villageRoot.transform, windowGlowMat, roofMat, plankMat, darkWoodMat, clayMat);
            BuildZone4_MarketAndTropicalGarden(villageRoot.transform);

            EditorUtility.SetDirty(villageRoot);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();

            Debug.Log("[VillageRedesignBuilder] Built Kampung Gambut Nusantara in SampleScene.unity!");

            if (restorePreviousScene && openedSample && !string.IsNullOrEmpty(prevScene))
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }
        }

        private static void BuildPerimeterFence(Transform villageRoot)
        {
            var fenceAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Nk + "fence_simpleCenter.fbx");
            if (fenceAsset == null) return;

            var fenceRoot = new GameObject("Village_Perimeter_Fence");
            fenceRoot.transform.SetParent(villageRoot, false);

            float minX = 18f * MapLayoutData.CellSize; // 36m
            float maxX = 30f * MapLayoutData.CellSize; // 60m
            float minZ = 1f * MapLayoutData.CellSize;  // 2m
            float maxZ = 13f * MapLayoutData.CellSize; // 26m

            // South & North fences
            for (float x = minX; x <= maxX; x += 2.2f)
            {
                SpawnFenceSeg(fenceAsset, fenceRoot.transform, new Vector3(x, 0.05f, minZ), 0f);
                SpawnFenceSeg(fenceAsset, fenceRoot.transform, new Vector3(x, 0.05f, maxZ), 0f);
            }
            // East fence
            for (float z = minZ; z <= maxZ; z += 2.2f)
            {
                SpawnFenceSeg(fenceAsset, fenceRoot.transform, new Vector3(maxX, 0.05f, z), 90f);
            }
            // West fence with clear Gapura opening at z = 15.8 .. 21.6
            for (float z = minZ; z <= 15.4f; z += 2.2f)
            {
                SpawnFenceSeg(fenceAsset, fenceRoot.transform, new Vector3(minX, 0.05f, z), 90f);
            }
            for (float z = 22.0f; z <= maxZ; z += 2.2f)
            {
                SpawnFenceSeg(fenceAsset, fenceRoot.transform, new Vector3(minX, 0.05f, z), 90f);
            }
        }

        private static void SpawnFenceSeg(GameObject prefab, Transform parent, Vector3 pos, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = new Vector3(1.1f, 1.15f, 1.1f);
            SetStaticNoShadow(go);
        }

        private static void BuildZone1_GateAndCommandPost(Transform villageRoot)
        {
            var zone = new GameObject("Zone1_Gerbang_Dan_Posko").transform;
            zone.SetParent(villageRoot, false);

            // Gapura Desa pillars & arch banners flanking the NW road (x=36.5, z=16.0..21.2)
            SpawnFtkProp(zone, "Gapura_Pilar_Selatan", Ftk + "pillar-stone.fbx", new Vector3(36.4f, 0.05f, 16.0f), 0f, 1.9f, addBoxCollider: true, castShadow: true);
            SpawnFtkProp(zone, "Gapura_Pilar_Utara", Ftk + "pillar-stone.fbx", new Vector3(36.4f, 0.05f, 21.2f), 0f, 1.9f, addBoxCollider: true, castShadow: true);
            SpawnFtkProp(zone, "Gapura_Banner_Selatan", Ftk + "banner-red.fbx", new Vector3(36.4f, 0.9f, 16.25f), 90f, 2.0f, castShadow: false);
            SpawnFtkProp(zone, "Gapura_Banner_Utara", Ftk + "banner-red.fbx", new Vector3(36.4f, 0.9f, 20.95f), 90f, 2.0f, castShadow: false);

            // Gate lanterns with subtle warm point lights
            SpawnStreetLantern(zone, "Gate_Lantern_South", new Vector3(37.1f, 0.05f, 15.8f), 0f, withWarmLight: true);
            SpawnStreetLantern(zone, "Gate_Lantern_North", new Vector3(37.1f, 0.05f, 21.4f), 180f, withWarmLight: false);

            // Wooden directional sign outside gate
            SpawnMfpProp(zone, "Sign_Kampung_Gambut", PropsDir + "Posko_WoodenSign.prefab", new Vector3(35.1f, 0.05f, 15.9f), -42f, 1.05f, addCollider: true, castShadow: false);

            // Menara Pantau Api guarding NW village-forest corner
            SpawnMfpProp(zone, "Menara_Pantau_Api", PropsDir + "Posko_Watchtower.prefab", new Vector3(38.6f, 0.05f, 23.6f), -35f, 0.56f, addCollider: true, castShadow: true);

            // Fire Command Tent + supply barrels & crates
            SpawnMfpProp(zone, "Posko_Tenda_Siaga", PropsDir + "Posko_Tent.prefab", new Vector3(41.6f, 0.05f, 23.2f), -145f, 0.62f, addCollider: true, castShadow: true);
            SpawnMfpProp(zone, "Posko_Gerobak_Logistik", PropsDir + "Posko_WoodenCart.prefab", new Vector3(38.8f, 0.02f, 13.6f), 155f, 0.95f, addCollider: true, castShadow: true);
            SpawnMfpProp(zone, "Posko_Barrel_1", PropsDir + "Posko_Barrel_01.prefab", new Vector3(40.1f, 0.05f, 20.6f), 18f, 1.0f, castShadow: false);
            SpawnMfpProp(zone, "Posko_Crate_1", PropsDir + "Posko_WoodenBox.prefab", new Vector3(41.0f, 0.05f, 20.5f), -22f, 1.0f, castShadow: false);

            // Water Pot near gate
            SpawnNkProp(zone, "Village_Water_Pot_Gate", Nk + "pot_large.fbx", new Vector3(38.9f, 0.05f, 20.4f), 0f, 2.2f, castShadow: false);
        }

        private static void BuildZone2_AlunAlunAndWell(Transform villageRoot)
        {
            var zone = new GameObject("Zone2_Alun_Alun").transform;
            zone.SetParent(villageRoot, false);

            // Clean stone plaza tiles (y=0.055f, zero colliders, BatchingStatic)
            var roadAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Ftk + "road.fbx");
            if (roadAsset != null)
            {
                var pathGroup = new GameObject("Plaza_Stone_Paving").transform;
                pathGroup.SetParent(zone, false);

                // Central Alun-Alun 4x3 (x=46..52, z=12..16)
                for (int px = 46; px <= 52; px += 2)
                {
                    for (int pz = 12; pz <= 16; pz += 2)
                    {
                        SpawnRoadTile(roadAsset, pathGroup, new Vector3(px, 0.055f, pz));
                    }
                }
                // Walkways from Gate (x=38..44, z=18) & toward Balai Desa (x=54, z=14) & South Market (x=46, z=10)
                for (int px = 38; px <= 44; px += 2) SpawnRoadTile(roadAsset, pathGroup, new Vector3(px, 0.055f, 18f));
                SpawnRoadTile(roadAsset, pathGroup, new Vector3(44f, 0.055f, 16f));
                SpawnRoadTile(roadAsset, pathGroup, new Vector3(46f, 0.055f, 10f));
                SpawnRoadTile(roadAsset, pathGroup, new Vector3(48f, 0.055f, 10f));
                SpawnRoadTile(roadAsset, pathGroup, new Vector3(54f, 0.055f, 14f));
            }

            // Central Stone Water Well / Fountain (Sumur Desa)
            var basin = SpawnFtkProp(zone, "Sumur_Desa_Basin", Ftk + "fountain-round-detail.fbx", new Vector3(48.8f, 0.05f, 14.0f), 0f, 1.20f, addBoxCollider: true, castShadow: true);
            if (basin != null)
            {
                foreach (var r in basin.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.gameObject != basin) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            SpawnFtkProp(zone, "Sumur_Desa_Center", Ftk + "fountain-center.fbx", new Vector3(48.8f, 0.05f, 14.0f), 0f, 1.20f, castShadow: false);
            SpawnNkProp(zone, "Village_Water_Pot_Plaza", Nk + "pot_large.fbx", new Vector3(47.1f, 0.05f, 15.6f), 0f, 2.0f, castShadow: false);

            // Wooden Benches facing the central well
            SpawnFtkProp(zone, "Plaza_Bench_West", Ftk + "stall-bench.fbx", new Vector3(46.2f, 0.05f, 13.6f), 90f, 2.0f, castShadow: false);
            SpawnFtkProp(zone, "Plaza_Bench_South", Ftk + "stall-bench.fbx", new Vector3(48.8f, 0.05f, 11.7f), 0f, 2.0f, castShadow: false);

            // Indonesian Flagpole standing proudly on the NE corner of the stone plaza
            SetupIndonesianFlag(villageRoot, new Vector3(51.2f, 0.05f, 16.8f));

            // Corner Plaza Lanterns
            SpawnStreetLantern(zone, "Plaza_Lantern_NW", new Vector3(45.5f, 0.05f, 16.6f), 45f, withWarmLight: true);
            SpawnStreetLantern(zone, "Plaza_Lantern_SE", new Vector3(52.2f, 0.05f, 11.4f), -135f, withWarmLight: true);
            SpawnStreetLantern(zone, "Plaza_Lantern_NE", new Vector3(52.5f, 0.05f, 16.9f), 135f, withWarmLight: false);
        }

        private static void BuildZone3_BalaiDesaAndHouses(
            Transform villageRoot,
            Material glowMat,
            Material roofMat,
            Material plankMat,
            Material darkWoodMat,
            Material clayMat)
        {
            // 1. Balai Desa Utama (Rumah_Bugis_Saoraja.fbx) — wrap in container so FBX's -90X rot & 100x scale stay intact; front door (-Z) points West (+90 yaw) toward Alun-Alun
            var saorajaAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Rumah_Bugis_Saoraja.fbx");
            if (saorajaAsset != null)
            {
                var balai = new GameObject("Rumah_Balai_Desa_Saoraja");
                balai.transform.SetParent(villageRoot, false);
                balai.transform.SetPositionAndRotation(new Vector3(56.4f, 0.05f, 14.0f), Quaternion.Euler(0f, 90f, 0f));
                balai.transform.localScale = Vector3.one * 1.02f;

                var model = (GameObject)PrefabUtility.InstantiatePrefab(saorajaAsset, balai.transform);
                model.name = "Rumah_Bugis_Saoraja_Mesh";

                var bc = balai.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 2.75f, -0.4f);
                bc.size = new Vector3(5.1f, 5.5f, 8.2f);

                var porchLightGo = new GameObject("Balai_Porch_WarmLight");
                porchLightGo.transform.SetParent(balai.transform, false);
                porchLightGo.transform.localPosition = new Vector3(0f, 2.55f, -3.1f);
                var pt = porchLightGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.78f, 0.42f);
                pt.intensity = 1.4f;
                pt.range = 6.5f;
                pt.shadows = LightShadows.None;

                OptimizeHouseRenderers(balai);

                SpawnNkProp(villageRoot, "Village_Water_Pot_House6", Nk + "pot_large.fbx", new Vector3(53.4f, 0.05f, 11.4f), 0f, 1.9f, castShadow: false);
            }

            // 2. 4 Rumah Adat Kalimantan arranged organically around the plaza
            var kalimantanAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Rumah_Adat_Kalimantan.fbx");
            if (kalimantanAsset != null)
            {
                SpawnKalimantanHouse(kalimantanAsset, villageRoot, "Rumah_Adat_1_UtaraKiri", new Vector3(46.2f, 0.05f, 22.2f), 182f, 0.88f, glowMat, roofMat, plankMat, darkWoodMat, clayMat);
                SpawnKalimantanHouse(kalimantanAsset, villageRoot, "Rumah_Adat_2_UtaraKanan", new Vector3(54.8f, 0.05f, 21.9f), 208f, 0.92f, glowMat, roofMat, plankMat, darkWoodMat, clayMat);
                SpawnKalimantanHouse(kalimantanAsset, villageRoot, "Rumah_Adat_3_SelatanTengah", new Vector3(49.5f, 0.05f, 5.2f), -8f, 0.86f, glowMat, roofMat, plankMat, darkWoodMat, clayMat);
                SpawnKalimantanHouse(kalimantanAsset, villageRoot, "Rumah_Adat_4_SelatanTimur", new Vector3(56.6f, 0.05f, 5.8f), -35f, 0.90f, glowMat, roofMat, plankMat, darkWoodMat, clayMat);
            }
        }

        private static void BuildZone4_MarketAndTropicalGarden(Transform villageRoot)
        {
            var zone = new GameObject("Zone4_Pasar_Dan_Kebun").transform;
            zone.SetParent(villageRoot, false);

            // Market stalls along South-West plaza edge
            SpawnFtkProp(zone, "Pasar_Kios_Merah", Ftk + "stall-red.fbx", new Vector3(44.2f, 0.05f, 9.2f), 18f, 2.0f, addBoxCollider: true, castShadow: true);
            SpawnFtkProp(zone, "Pasar_Kios_Hijau", Ftk + "stall-green.fbx", new Vector3(46.8f, 0.05f, 8.9f), -12f, 2.0f, addBoxCollider: true, castShadow: true);
            SpawnFtkProp(zone, "Pasar_Gerobak_Barang", Ftk + "cart-high.fbx", new Vector3(41.8f, 0.05f, 9.6f), 32f, 1.55f, addBoxCollider: true, castShadow: true);
            SpawnFtkProp(zone, "Pasar_Stool_1", Ftk + "stall-stool.fbx", new Vector3(45.2f, 0.05f, 10.4f), 0f, 1.8f, castShadow: false);
            SpawnMfpProp(zone, "Pasar_Tong_1", PropsDir + "Posko_Barrel_02.prefab", new Vector3(43.0f, 0.05f, 8.5f), 20f, 0.95f, castShadow: false);

            // Tropical garden plots neatly tucked into SW corner (x=38..44, z=3.4..7.6)
            var garden = new GameObject("Kebun_Tropis_Desa").transform;
            garden.SetParent(zone, false);

            var dirtRow = AssetDatabase.LoadAssetAtPath<GameObject>(Nk + "crops_dirtRow.fbx");
            if (dirtRow != null)
            {
                for (int r = 0; r < 3; r++)
                {
                    var row = (GameObject)PrefabUtility.InstantiatePrefab(dirtRow, garden);
                    row.name = $"Garden_Soil_Row_{r + 1}";
                    row.transform.position = new Vector3(41.0f, 0.02f, 4.0f + r * 1.4f);
                    row.transform.localScale = new Vector3(2.8f, 1.0f, 0.85f);
                    SetStaticNoShadow(row);
                }
            }

            // Diverse tropical crops (corn, pumpkin, melon, carrot)
            string cornPath = Nk + "crops_cornStageD.fbx";
            string pumpkinPath = Nk + "crop_pumpkin.fbx";
            string melonPath = Nk + "crop_melon.fbx";
            string carrotPath = Nk + "crop_carrot.fbx";
            string bambooPath = Nk + "crops_bambooStageB.fbx";

            for (int i = 0; i < 4; i++)
            {
                SpawnNkProp(garden, $"Corn_{i + 1}", cornPath, new Vector3(38.8f + i * 1.25f, 0.05f, 6.8f), (i * 40f), 1.45f, castShadow: false);
                SpawnNkProp(garden, $"Pumpkin_{i + 1}", pumpkinPath, new Vector3(38.9f + i * 1.3f, 0.05f, 5.4f), (i * 55f), 1.45f, castShadow: false);
                SpawnNkProp(garden, $"Melon_{i + 1}", melonPath, new Vector3(39.0f + i * 1.25f, 0.05f, 4.0f), (i * 30f), 1.45f, castShadow: false);
            }
            SpawnNkProp(garden, "Carrot_1", carrotPath, new Vector3(43.6f, 0.05f, 4.1f), 15f, 1.5f, castShadow: false);
            SpawnNkProp(garden, "Carrot_2", carrotPath, new Vector3(43.8f, 0.05f, 5.3f), 75f, 1.5f, castShadow: false);

            // Neat garden hedge borders
            SpawnFtkProp(garden, "Garden_Hedge_North1", Ftk + "hedge.fbx", new Vector3(39.5f, 0.05f, 7.8f), 0f, 1.5f, castShadow: false);
            SpawnFtkProp(garden, "Garden_Hedge_North2", Ftk + "hedge.fbx", new Vector3(41.5f, 0.05f, 7.8f), 0f, 1.5f, castShadow: false);
            SpawnFtkProp(garden, "Garden_Hedge_East", Ftk + "hedge.fbx", new Vector3(44.8f, 0.05f, 5.4f), 90f, 1.5f, castShadow: false);

            // Bamboo & Palm accents around village perimeter
            SpawnNkProp(zone, "Bamboo_Cluster_1", bambooPath, new Vector3(58.0f, 0.05f, 20.5f), 15f, 1.7f, castShadow: false);
            SpawnNkProp(zone, "Bamboo_Cluster_2", bambooPath, new Vector3(58.2f, 0.05f, 10.2f), 55f, 1.7f, castShadow: false);
            SpawnNkProp(zone, "Village_Palm_Tall_NW", Nk + "tree_palmDetailedTall.fbx", new Vector3(42.2f, 0.05f, 24.0f), 25f, 1.35f, castShadow: true);
            SpawnNkProp(zone, "Village_Palm_Tall_SE", Nk + "tree_palmDetailedTall.fbx", new Vector3(58.2f, 0.05f, 3.6f), 110f, 1.35f, castShadow: true);
            SpawnNkProp(zone, "Village_Oak_Shaded", Nk + "tree_oak.fbx", new Vector3(50.6f, 0.05f, 24.4f), 40f, 1.15f, castShadow: true);
            SpawnFtkProp(zone, "Village_Tree_Center", Ftk + "tree-high-round.fbx", new Vector3(37.4f, 0.05f, 3.6f), 0f, 1.25f, castShadow: true);
        }

        private static void SpawnKalimantanHouse(
            GameObject prefab,
            Transform parent,
            string name,
            Vector3 pos,
            float yaw,
            float scale,
            Material glowMat,
            Material roofMat,
            Material plankMat,
            Material darkWoodMat,
            Material clayMat)
        {
            var house = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            house.name = name;
            house.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            house.transform.localScale = Vector3.one * scale;

            foreach (var r in house.GetComponentsInChildren<Renderer>(true))
            {
                string rName = r.name;
                if (roofMat != null && (rName.Contains("Sirap") || rName.Contains("Atap") || rName.Contains("Topi")))
                    r.sharedMaterial = roofMat;
                else if (plankMat != null && (rName.Contains("Dinding") || rName.Contains("Tebeng") || rName.Contains("Baluster") || rName.Contains("Lantai")))
                    r.sharedMaterial = plankMat;
                else if (darkWoodMat != null && (rName.Contains("Tiang") || rName.Contains("Balok") || rName.Contains("Tangga") || rName.Contains("Stringer") || rName.Contains("Brace") || rName.Contains("Bubungan")))
                    r.sharedMaterial = darkWoodMat;
                else if (clayMat != null && rName.Contains("Tempayan"))
                    r.sharedMaterial = clayMat;
            }

            AddBuildingColliderAndGlow(house, glowMat, new Vector3(-1.1f, 1.85f, -0.95f), scale);
            OptimizeHouseRenderers(house);
        }

        private static void AddBuildingColliderAndGlow(GameObject house, Material glowMat, Vector3 glowLocalPos, float scale)
        {
            if (house.GetComponent<Collider>() == null)
            {
                var bc = house.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 2.4f, 0f);
                bc.size = new Vector3(4.6f, 4.8f, 6.8f);
            }

            if (glowMat != null)
            {
                var winGlow = GameObject.CreatePrimitive(PrimitiveType.Quad);
                winGlow.name = "Window_Warm_Glow";
                Object.DestroyImmediate(winGlow.GetComponent<Collider>());
                winGlow.transform.SetParent(house.transform, false);
                winGlow.transform.localPosition = glowLocalPos;
                winGlow.transform.localScale = new Vector3(0.65f, 0.70f, 1f);
                winGlow.GetComponent<Renderer>().sharedMaterial = glowMat;
            }

            var lightObj = new GameObject("Interior_Warm_Light");
            lightObj.transform.SetParent(house.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 1.8f, 0.5f);
            var ptLight = lightObj.AddComponent<Light>();
            ptLight.type = LightType.Point;
            ptLight.color = new Color(1.0f, 0.78f, 0.35f);
            ptLight.range = 7.0f * scale;
            ptLight.intensity = 1.4f;
            ptLight.shadows = LightShadows.None;
        }

        private static void SetupIndonesianFlag(Transform parent, Vector3 pos)
        {
            var flagRoot = new GameObject("Indonesian_Flagpole");
            flagRoot.transform.SetParent(parent, false);
            flagRoot.transform.position = pos;

            var poleMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_FlagPole.mat");
            var redMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_FlagRed.mat");
            var whiteMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_FlagWhite.mat");

            var baseObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseObj.name = "Flag_Pedestal";
            baseObj.transform.SetParent(flagRoot.transform, false);
            baseObj.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            baseObj.transform.localScale = new Vector3(0.75f, 0.14f, 0.75f);
            if (poleMat != null) baseObj.GetComponent<Renderer>().sharedMaterial = poleMat;

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Flag_Pole";
            Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.transform.SetParent(flagRoot.transform, false);
            pole.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            pole.transform.localScale = new Vector3(0.08f, 2.1f, 0.08f);
            if (poleMat != null) pole.GetComponent<Renderer>().sharedMaterial = poleMat;

            var flagRed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flagRed.name = "Bendera_Merah";
            Object.DestroyImmediate(flagRed.GetComponent<Collider>());
            flagRed.transform.SetParent(flagRoot.transform, false);
            flagRed.transform.localPosition = new Vector3(0.60f, 3.90f, 0f);
            flagRed.transform.localScale = new Vector3(1.10f, 0.35f, 0.03f);
            if (redMat != null) flagRed.GetComponent<Renderer>().sharedMaterial = redMat;

            var flagWhite = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flagWhite.name = "Bendera_Putih";
            Object.DestroyImmediate(flagWhite.GetComponent<Collider>());
            flagWhite.transform.SetParent(flagRoot.transform, false);
            flagWhite.transform.localPosition = new Vector3(0.60f, 3.55f, 0f);
            flagWhite.transform.localScale = new Vector3(1.10f, 0.35f, 0.03f);
            if (whiteMat != null) flagWhite.GetComponent<Renderer>().sharedMaterial = whiteMat;

            SetStaticNoShadow(flagRoot);
        }

        private static void SpawnStreetLantern(Transform parent, string name, Vector3 pos, float yaw, bool withWarmLight)
        {
            var go = SpawnFtkProp(parent, name, Ftk + "lantern.fbx", pos, yaw, 1.85f, castShadow: false);
            if (go != null && withWarmLight)
            {
                var lightObj = new GameObject("Lantern_Light");
                lightObj.transform.SetParent(go.transform, false);
                lightObj.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                var pt = lightObj.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.72f, 0.32f);
                pt.intensity = 1.6f;
                pt.range = 6.5f;
                pt.shadows = LightShadows.None;
            }
        }

        private static void SpawnRoadTile(GameObject roadAsset, Transform parent, Vector3 pos)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(roadAsset, parent);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(2.0f, 1.0f, 2.0f);
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
            SetStaticNoShadow(go);
        }

        private static GameObject SpawnFtkProp(Transform parent, string name, string assetPath, Vector3 pos, float yaw, float scale, bool addBoxCollider = false, bool castShadow = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            if (addBoxCollider && go.GetComponentInChildren<Collider>() == null)
            {
                var bc = go.AddComponent<BoxCollider>();
                var rend = go.GetComponentInChildren<Renderer>();
                if (rend != null)
                {
                    bc.center = go.transform.InverseTransformPoint(rend.bounds.center);
                    bc.size = rend.bounds.size / Mathf.Max(0.01f, scale);
                }
            }
            SetShadowCastingRecursive(go, castShadow);
            SetStaticFlagsRecursive(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        private static GameObject SpawnMfpProp(Transform parent, string name, string assetPath, Vector3 pos, float yaw, float scale, bool addCollider = false, bool castShadow = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            if (!addCollider)
            {
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }
            SetShadowCastingRecursive(go, castShadow);
            SetStaticFlagsRecursive(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        private static GameObject SpawnNkProp(Transform parent, string name, string assetPath, Vector3 pos, float yaw, float scale, bool castShadow)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            SetShadowCastingRecursive(go, castShadow);
            SetStaticFlagsRecursive(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        private static void OptimizeHouseRenderers(GameObject houseRoot)
        {
            SetStaticFlagsRecursive(houseRoot, StaticEditorFlags.BatchingStatic);
            foreach (var r in houseRoot.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                bool isMainSilhouette =
                    n.StartsWith("Atap_Sirap") ||
                    n.StartsWith("Roof_Slope") ||
                    n.StartsWith("Dinding") ||
                    n.StartsWith("Wall_") ||
                    n.StartsWith("Tebeng_Layar") ||
                    n.StartsWith("Lantai") ||
                    n.StartsWith("Floor_Platform") ||
                    n.StartsWith("Lego_Canopy") ||
                    n.StartsWith("GotongRoyong_Beam") ||
                    n.StartsWith("Tiang_Sudut") ||
                    n.StartsWith("Tiang_Teras");
                r.shadowCastingMode = isMainSilhouette
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void SetStaticFlagsRecursive(GameObject go, StaticEditorFlags flags)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
            }
        }

        private static void SetShadowCastingRecursive(GameObject go, bool castShadow)
        {
            var mode = castShadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = mode;
            }
        }

        private static void SetStaticNoShadow(GameObject go)
        {
            SetShadowCastingRecursive(go, false);
            SetStaticFlagsRecursive(go, StaticEditorFlags.BatchingStatic);
        }
    }
}
