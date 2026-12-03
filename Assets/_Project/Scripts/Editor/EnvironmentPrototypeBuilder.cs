using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using ApiDiBawahTanah.Grid;

namespace ApiDiBawahTanah.Editor
{
    public static class EnvironmentPrototypeBuilder
    {
        private const int GridWidth = MapLayoutData.GridWidth;
        private const int GridHeight = MapLayoutData.GridHeight;
        private const float CellSize = MapLayoutData.CellSize; // 2.0m

        [MenuItem("Api di Bawah Tanah/Generate Environment Prototype")]
        public static void GenerateEnvironment()
        {
            // Set house model path & import scale
            var housePath = "Assets/_Project/Models/Rumah_Adat_Kalimantan.fbx";
            var mi = ModelImporter.GetAtPath(housePath) as ModelImporter;
            if (mi != null && Mathf.Abs(mi.globalScale - 1f) > 0.01f)
            {
                mi.globalScale = 1f;
                mi.SaveAndReimport();
            }

            // 1. Clean existing generated environment
            var existingEnv = GameObject.Find("--- ENVIRONMENT ---");
            if (existingEnv != null)
            {
                Object.DestroyImmediate(existingEnv);
            }

            var rootEnv = new GameObject("--- ENVIRONMENT ---");
            Undo.RegisterCreatedObjectUndo(rootEnv, "Generate Environment");

            // 2. Materials Setup (Tuned for Clean Daylight Farmstead)
            var peatMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_PeatGround.mat", new Color(0.42f, 0.76f, 0.22f)); // Fresh vibrant green (#6BC238)
            var dryPeatMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_DryPeat.mat", new Color(0.60f, 0.82f, 0.26f)); // Warm golden meadow (#99D142)
            var sanctuaryMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_SanctuaryGround.mat", new Color(0.30f, 0.68f, 0.20f)); // Orchard green
            var charredMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_CharredPeat.mat", new Color(0.32f, 0.24f, 0.16f)); // Scorched earth
            var dirtRoadMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_DirtRoad.mat", new Color(0.78f, 0.62f, 0.40f)); // Warm farm path
            var villageMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_VillageGround.mat", new Color(0.52f, 0.38f, 0.25f)); // Cultivated patch soil
            var waterMat = GetOrCreateWaterMaterial("Assets/_Project/Data/Mat_CanalWater.mat"); // Authentic Peatland Air Hitam River
            var borderMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_BorderCliff.mat", new Color(0.70f, 0.58f, 0.42f)); // Warm cliff stone
            var bridgeMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_BridgeWood.mat", new Color(0.65f, 0.48f, 0.32f)); // Warm wooden bridge
            var lilyMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_LilyPad.mat", new Color(0.24f, 0.75f, 0.22f)); // Teratai hijau segar
            var lilyFlowerMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_LilyFlower.mat", new Color(0.98f, 0.68f, 0.78f)); // Bunga teratai pink
            var emberMat = GetOrCreateEmberMaterial("Assets/_Project/Data/Mat_EmberGlow.mat", new Color(1.000f, 0.400f, 0.050f)); // Bright orange ember
            var windowGlowMat = GetOrCreateWindowGlowMaterial("Assets/_Project/Data/Mat_WindowGlow.mat", new Color(1.000f, 0.880f, 0.350f)); // Warm window glow

            // Kalimantan House Materials
            var houseRoofMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_House_Roof.mat", new Color(0.50f, 0.35f, 0.26f)); // Sirap Ulin hangat
            var housePlankMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_House_Planks.mat", new Color(0.60f, 0.48f, 0.34f)); // Papan kayu ulin
            var houseDarkMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_House_Dark.mat", new Color(0.40f, 0.28f, 0.18f)); // Tiang pancang kayu gelap
            var houseClayMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_House_Clay.mat", new Color(0.62f, 0.34f, 0.20f)); // Tempayan tanah liat
            AssetDatabase.SaveAssets();

            // 3. Ground Grid Setup (32 x 32)
            var groundRoot = new GameObject("Ground_Grid");
            groundRoot.transform.SetParent(rootEnv.transform);

            // Subsurface Peat Slab under entire grid (provides dark seams between tiles and acts as unified smooth floor collider)
            var baseSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseSlab.name = "Subsurface_Peat_Slab";
            baseSlab.transform.SetParent(groundRoot.transform);
            baseSlab.transform.position = new Vector3((GridWidth * CellSize) / 2f - (CellSize / 2f), -0.44f, (GridHeight * CellSize) / 2f - (CellSize / 2f));
            baseSlab.transform.localScale = new Vector3(GridWidth * CellSize + 4f, 1f, GridHeight * CellSize + 4f);
            baseSlab.GetComponent<Renderer>().sharedMaterial = borderMat;

            // River root for water tiles and river decoration
            var riverRoot = new GameObject("Serpentine_River");
            riverRoot.transform.SetParent(rootEnv.transform);

            // Generate tiles
            for (int x = 0; x < GridWidth; x++)
            {
                for (int z = 0; z < GridHeight; z++)
                {
                    bool isCanal = MapLayoutData.IsCanal(x, z);
                    bool isBridge = MapLayoutData.IsBridge(x, z);

                    if (isCanal && !isBridge)
                    {
                        // River Water Tile (recessed below ground)
                        var waterTile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        waterTile.name = $"River_Water_{x}_{z}";
                        waterTile.transform.SetParent(riverRoot.transform);
                        waterTile.transform.position = new Vector3(x * CellSize, -0.15f, z * CellSize);
                        waterTile.transform.localScale = new Vector3(CellSize * 1.02f, 0.2f, CellSize * 1.02f);
                        waterTile.GetComponent<Renderer>().sharedMaterial = waterMat;
                        continue;
                    }

                    // Solid Ground Tile (isTrigger = true so player capsule never bumps into tile seams)
                    var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tile.name = $"Tile_{x}_{z}";
                    tile.transform.SetParent(groundRoot.transform);
                    tile.transform.position = new Vector3(x * CellSize, isBridge ? 0.04f : 0f, z * CellSize);
                    tile.transform.localScale = new Vector3(CellSize * 0.985f, 0.12f, CellSize * 0.985f);
                    var tileCol = tile.GetComponent<Collider>();
                    if (tileCol != null && !isBridge) tileCol.isTrigger = true;

                    var rend = tile.GetComponent<Renderer>();

                    if (isBridge)
                    {
                        rend.sharedMaterial = bridgeMat;
                    }
                    else if (MapLayoutData.IsDirtRoad(x, z))
                    {
                        rend.sharedMaterial = dirtRoadMat;
                    }
                    else if (MapLayoutData.IsVillage(x, z))
                    {
                        rend.sharedMaterial = villageMat;
                    }
                    else if (MapLayoutData.IsForest(x, z))
                    {
                        rend.sharedMaterial = sanctuaryMat;
                    }
                    else if (MapLayoutData.IsNortheastBurntZone(x, z) || MapLayoutData.IsSouthwestBurntZone(x, z))
                    {
                        rend.sharedMaterial = charredMat;
                    }
                    else
                    {
                        float p = Mathf.PerlinNoise(x * 0.15f + 12.3f, z * 0.15f + 45.6f);
                        rend.sharedMaterial = (p > 0.55f) ? dryPeatMat : peatMat;
                    }
                }
            }

            // 4. Floating Lily Pads, Riverbank Reeds & Driftwood
            SetupRiverDetails(riverRoot.transform, lilyMat, lilyFlowerMat);

            // 5. Wooden Bridges (2 bridges: North Bridge & West Bridge)
            SetupWoodenBridges(rootEnv.transform);

            // 6. Enclosed Village (Southeast x=18..30, z=1..13)
            SetupVillage(rootEnv.transform, housePath, villageMat, windowGlowMat, houseRoofMat, housePlankMat, houseDarkMat, houseClayMat);

            // 7. Wildlife Sanctuary (Northwest x=1..11, z=19..31)
            SetupWildlifeSanctuary(rootEnv.transform);

            // 8. Smoldering / Burnt Peat Zones (Northeast & Southwest)
            SetupBurntZones(rootEnv.transform, emberMat);

            // 9. Natural Obstacles (Batu besar / Big Rocks)
            SetupObstacles(rootEnv.transform);

            // 10. Reposition existing player to spawn point (15, 14) -> (30m, 28m)
            var existingPlayer = GameObject.Find("Firefighter_Player");
            if (existingPlayer != null)
            {
                existingPlayer.transform.position = MapLayoutData.PlayerSpawnWorldPos;
                existingPlayer.transform.rotation = Quaternion.Euler(0, 90, 0);
            }

            // 11. Setup Rain Particle System
            SetupRainSystem(rootEnv.transform);

            // 12. Setup Perimeter Tebing Pembatas (64m x 64m)
            SetupPerimeterCliffs(rootEnv.transform, borderMat);

            // 13. Camera & Lighting
            SetupCameraAndLighting();

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log("<color=green>[Api di Bawah Tanah] Concept Map Environment successfully generated!</color>");
        }

        private static void SetupRiverDetails(Transform riverRoot, Material lilyMat, Material flowerMat)
        {
            var reedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/grass_large.fbx");
            var pebblePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_smallFlatA.fbx");
            var deadSnagPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_thin_dark.fbx");

            Random.InitState(4321);

            // 1. Scatter floating water lily pads in river cells
            int lilyCount = 0;
            foreach (var rc in MapLayoutData.RiverCoords)
            {
                if (MapLayoutData.IsBridge(rc.x, rc.z)) continue;

                if (Random.value < 0.35f && lilyCount < 26)
                {
                    lilyCount++;
                    Vector3 center = new Vector3(rc.x * CellSize, -0.04f, rc.z * CellSize);
                    Vector3 offset = new Vector3(Random.Range(-0.45f, 0.45f), 0f, Random.Range(-0.45f, 0.45f));

                    var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    pad.name = $"LilyPad_{lilyCount}";
                    pad.transform.SetParent(riverRoot);
                    pad.transform.position = center + offset;
                    float s = Random.Range(0.40f, 0.70f);
                    pad.transform.localScale = new Vector3(s, 0.015f, s);
                    var col = pad.GetComponent<Collider>();
                    if (col != null) Object.DestroyImmediate(col);
                    pad.GetComponent<Renderer>().sharedMaterial = lilyMat;

                    // Small pink flower bud on some pads
                    if (Random.value < 0.50f)
                    {
                        var flw = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        flw.name = "Flower";
                        flw.transform.SetParent(pad.transform);
                        flw.transform.localPosition = new Vector3(0.12f, 0.5f, 0.12f);
                        flw.transform.localScale = new Vector3(0.28f, 0.28f, 0.28f);
                        var fcol = flw.GetComponent<Collider>();
                        if (fcol != null) Object.DestroyImmediate(fcol);
                        flw.GetComponent<Renderer>().sharedMaterial = flowerMat;
                    }
                }

                // Scatter riverbank reeds
                if (reedPrefab != null && Random.value < 0.28f)
                {
                    var reed = (GameObject)PrefabUtility.InstantiatePrefab(reedPrefab);
                    reed.name = "River_Reed";
                    reed.transform.SetParent(riverRoot);
                    reed.transform.position = new Vector3(rc.x * CellSize + Random.Range(-0.8f, 0.8f), 0.02f, rc.z * CellSize + Random.Range(-0.8f, 0.8f));
                    reed.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0);
                    reed.transform.localScale = Vector3.one * Random.Range(1.1f, 1.6f);
                }

                // Scatter river pebbles
                if (pebblePrefab != null && Random.value < 0.20f)
                {
                    var rock = (GameObject)PrefabUtility.InstantiatePrefab(pebblePrefab);
                    rock.name = "River_Pebble";
                    rock.transform.SetParent(riverRoot);
                    rock.transform.position = new Vector3(rc.x * CellSize + Random.Range(-0.7f, 0.7f), -0.06f, rc.z * CellSize + Random.Range(-0.7f, 0.7f));
                    rock.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0);
                    rock.transform.localScale = Vector3.one * Random.Range(1.2f, 2.0f);
                }
            }

            // 2. Fallen log near river bank (matching Concept Art diagonal log at center)
            if (deadSnagPrefab != null)
            {
                var riverLog = (GameObject)PrefabUtility.InstantiatePrefab(deadSnagPrefab);
                riverLog.name = "River_Fallen_Log";
                riverLog.transform.SetParent(riverRoot);
                riverLog.transform.position = new Vector3(31.0f, 0.15f, 22.0f);
                riverLog.transform.rotation = Quaternion.Euler(90f, 40f, 0f);
                riverLog.transform.localScale = new Vector3(1.2f, 2.8f, 1.2f);
            }
        }

        private static void SetupWoodenBridges(Transform parent)
        {
            var bridgeRoot = new GameObject("Wooden_Bridges");
            bridgeRoot.transform.SetParent(parent);

            var bridgeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/bridge_wood.fbx");
            if (bridgeAsset == null) return;

            // North Bridge at (11.0, 24.0) -> (22.0m, 48.0m) spanning East-West across river
            Vector3 northBridgePos = new Vector3(11.0f * CellSize, 0.06f, 24.0f * CellSize);
            SpawnBridge(bridgeAsset, bridgeRoot.transform, "Bridge_North", northBridgePos, 90f, new Vector3(3.0f, 1.3f, 2.8f));

            // West Bridge at (4.0, 15.0) -> (8.0m, 30.0m) spanning East-West across river
            Vector3 westBridgePos = new Vector3(4.0f * CellSize, 0.06f, 15.0f * CellSize);
            SpawnBridge(bridgeAsset, bridgeRoot.transform, "Bridge_West", westBridgePos, 90f, new Vector3(3.0f, 1.3f, 2.8f));
        }

        private static void SetupVillage(Transform parent, string housePath, Material villageMat, Material windowGlowMat, Material roofMat, Material plankMat, Material darkWoodMat, Material clayMat)
        {
            var villageRoot = new GameObject("Village_Area");
            villageRoot.transform.SetParent(parent);

            // 1. 6 Kalimantan Stilt Houses (oriented towards central courtyard)
            var houseAsset = AssetDatabase.LoadAssetAtPath<GameObject>(housePath);
            if (houseAsset != null)
            {
                // Top row (North of village)
                SpawnHouseWithGlow(houseAsset, villageRoot.transform, "Rumah_Adat_1_TopLeft", new Vector3(40.0f, 0.05f, 20.0f), 0f, 0.95f, windowGlowMat, roofMat, plankMat, darkWoodMat, clayMat);
                SpawnHouseWithGlow(houseAsset, villageRoot.transform, "Rumah_Adat_2_TopRight", new Vector3(54.0f, 0.05f, 19.0f), -90f, 1.0f, windowGlowMat, roofMat, plankMat, darkWoodMat, clayMat);

                // Mid row
                SpawnHouseWithGlow(houseAsset, villageRoot.transform, "Rumah_Adat_3_MidLeft", new Vector3(39.0f, 0.05f, 11.0f), 90f, 0.90f, windowGlowMat, roofMat, plankMat, darkWoodMat, clayMat);

                // Bottom row (South of village)
                SpawnHouseWithGlow(houseAsset, villageRoot.transform, "Rumah_Adat_4_BottomLeft", new Vector3(42.0f, 0.05f, 4.0f), 0f, 0.85f, windowGlowMat, roofMat, plankMat, darkWoodMat, clayMat);
                SpawnHouseWithGlow(houseAsset, villageRoot.transform, "Rumah_Adat_5_BottomCenter", new Vector3(50.0f, 0.05f, 4.0f), 0f, 0.85f, windowGlowMat, roofMat, plankMat, darkWoodMat, clayMat);
                SpawnHouseWithGlow(houseAsset, villageRoot.transform, "Rumah_Adat_6_BottomRight", new Vector3(57.0f, 0.05f, 4.0f), 0f, 0.90f, windowGlowMat, roofMat, plankMat, darkWoodMat, clayMat);
            }

            // 2. Indonesian Flagpole (Sang Saka Merah Putih) in village courtyard
            SetupIndonesianFlag(villageRoot.transform, new Vector3(51.0f, 0f, 13.0f));

            // 3. Perimeter Wooden Fence enclosing village
            SetupVillageFence(villageRoot.transform);

            // 4. Village Props (Water Pots & Small Palms)
            var potAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/pot_large.fbx");
            if (potAsset != null)
            {
                SpawnProp(potAsset, villageRoot.transform, "Village_Water_Pot_Gate", new Vector3(38.0f, 0.05f, 19.0f), 2.2f);
                SpawnProp(potAsset, villageRoot.transform, "Village_Water_Pot_Plaza", new Vector3(48.0f, 0.05f, 12.0f), 2.0f);
                SpawnProp(potAsset, villageRoot.transform, "Village_Water_Pot_House6", new Vector3(56.0f, 0.05f, 8.0f), 1.8f);
            }

            var palmShortAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_palmShort.fbx");
            if (palmShortAsset != null)
            {
                SpawnProp(palmShortAsset, villageRoot.transform, "Village_Palm_1", new Vector3(38.0f, 0.05f, 22.0f), 1.6f);
                SpawnProp(palmShortAsset, villageRoot.transform, "Village_Palm_2", new Vector3(57.0f, 0.05f, 13.0f), 1.6f);
                SpawnProp(palmShortAsset, villageRoot.transform, "Village_Palm_3", new Vector3(47.0f, 0.05f, 15.0f), 1.4f);
            }

            // 5. Cozy Farmstead Pumpkin Patch, Log Fences, and Stone Steps
            SetupCozyFarmsteadVillageProps(villageRoot.transform);
        }

        private static void SetupCozyFarmsteadVillageProps(Transform parent)
        {
            var patchRoot = new GameObject("Cozy_Pumpkin_Farm");
            patchRoot.transform.SetParent(parent);

            var pumpkinAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/crop_pumpkin.fbx");
            var fenceAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/fence_simple.fbx");
            var dirtRowAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/crops_dirtRow.fbx");
            var treeOakAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_oak.fbx");
            var flowerYellow = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/flower_yellowA.fbx");
            var cliffSteps = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/cliff_steps_stone.fbx");

            // Labu di pelataran desa
            if (pumpkinAsset != null)
            {
                Vector3[] posList = new Vector3[]
                {
                    new Vector3(45.0f, 0.05f, 13.0f), new Vector3(46.5f, 0.05f, 13.2f), new Vector3(48.0f, 0.05f, 12.9f),
                    new Vector3(49.5f, 0.05f, 13.1f), new Vector3(51.0f, 0.05f, 13.0f),
                    new Vector3(45.2f, 0.05f, 14.8f), new Vector3(46.8f, 0.05f, 15.0f), new Vector3(48.2f, 0.05f, 14.7f),
                    new Vector3(49.8f, 0.05f, 15.1f), new Vector3(51.2f, 0.05f, 14.9f),
                };

                for (int i = 0; i < posList.Length; i++)
                {
                    var p = Object.Instantiate(pumpkinAsset, posList[i], Quaternion.Euler(0, (i * 47) % 360, 0), patchRoot.transform);
                    p.name = $"Cozy_Pumpkin_{i + 1}";
                    p.transform.localScale = Vector3.one * 1.55f;
                }
            }

            // Pagar kayu pendek di depan kebun labu
            if (fenceAsset != null)
            {
                for (float fx = 44.0f; fx <= 52.0f; fx += 2.0f)
                {
                    var f = Object.Instantiate(fenceAsset, new Vector3(fx, 0.05f, 11.5f), Quaternion.identity, patchRoot.transform);
                    f.name = "Pumpkin_Log_Fence";
                }
            }

            // Tangga batu di pintu masuk pelataran kebun
            if (cliffSteps != null)
            {
                var stairs = Object.Instantiate(cliffSteps, new Vector3(37.5f, 0.0f, 14.0f), Quaternion.Euler(0, -90, 0), patchRoot.transform);
                stairs.name = "Carved_Stone_Steps";
                stairs.transform.localScale = new Vector3(1.6f, 1.0f, 1.4f);
            }

            // Pohon apel / oak rimbun bertingkat
            if (treeOakAsset != null)
            {
                var tr1 = Object.Instantiate(treeOakAsset, new Vector3(41.0f, 0.05f, 19.5f), Quaternion.Euler(0, 30, 0), patchRoot.transform);
                tr1.transform.localScale = Vector3.one * 1.3f;
                var tr2 = Object.Instantiate(treeOakAsset, new Vector3(53.5f, 0.05f, 11.0f), Quaternion.Euler(0, 110, 0), patchRoot.transform);
                tr2.transform.localScale = Vector3.one * 1.3f;
            }

            // Bunga kuning cerah di sekitar labu
            if (flowerYellow != null)
            {
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * 60f * Mathf.Deg2Rad;
                    Vector3 fPos = new Vector3(48.0f + Mathf.Cos(angle) * 4.5f, 0.05f, 14.0f + Mathf.Sin(angle) * 3.5f);
                    var fl = Object.Instantiate(flowerYellow, fPos, Quaternion.Euler(0, i * 45, 0), patchRoot.transform);
                    fl.transform.localScale = Vector3.one * 1.4f;
                }
            }
        }

        private static void SpawnHouseWithGlow(GameObject prefab, Transform parent, string name, Vector3 pos, float yaw, float scale, Material glowMat, Material roofMat, Material plankMat, Material darkWoodMat, Material clayMat)
        {
            var house = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            house.name = name;
            house.transform.SetParent(parent);
            house.transform.position = pos;
            house.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            house.transform.localScale = Vector3.one * scale;

            // Apply authentic Dayak/Banjar timber materials to house parts
            foreach (var r in house.GetComponentsInChildren<Renderer>())
            {
                string rName = r.name;
                if (rName.Contains("Sirap") || rName.Contains("Atap") || rName.Contains("Topi"))
                {
                    r.sharedMaterial = roofMat;
                }
                else if (rName.Contains("Dinding") || rName.Contains("Tebeng") || rName.Contains("Baluster") || rName.Contains("Lantai"))
                {
                    r.sharedMaterial = plankMat;
                }
                else if (rName.Contains("Tiang") || rName.Contains("Balok") || rName.Contains("Tangga") || rName.Contains("Stringer") || rName.Contains("Brace") || rName.Contains("Bubungan"))
                {
                    r.sharedMaterial = darkWoodMat;
                }
                else if (rName.Contains("Tempayan"))
                {
                    r.sharedMaterial = clayMat;
                }
            }

            // Warm glowing window quad (Concept Art aesthetic)
            var winGlow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            winGlow.name = "Window_Warm_Glow";
            winGlow.transform.SetParent(house.transform);
            winGlow.transform.localPosition = new Vector3(-1.1f, 1.85f, -0.95f);
            winGlow.transform.localRotation = Quaternion.identity;
            winGlow.transform.localScale = new Vector3(0.65f, 0.70f, 1f);
            var col = winGlow.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            winGlow.GetComponent<Renderer>().sharedMaterial = glowMat;

            // Warm interior point light
            var lightObj = new GameObject("Interior_Warm_Light");
            lightObj.transform.SetParent(house.transform);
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
            flagRoot.transform.SetParent(parent);
            flagRoot.transform.position = pos;

            var poleMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_FlagPole.mat", new Color(0.80f, 0.80f, 0.85f));
            var redMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_FlagRed.mat", new Color(0.88f, 0.08f, 0.08f));
            var whiteMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_FlagWhite.mat", new Color(0.96f, 0.96f, 0.96f));

            // Stone base
            var baseObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseObj.name = "Flag_Pedestal";
            baseObj.transform.SetParent(flagRoot.transform);
            baseObj.transform.localPosition = new Vector3(0, 0.12f, 0);
            baseObj.transform.localScale = new Vector3(0.6f, 0.12f, 0.6f);
            baseObj.GetComponent<Renderer>().sharedMaterial = poleMat;

            // Flag pole
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Flag_Pole";
            pole.transform.SetParent(flagRoot.transform);
            pole.transform.localPosition = new Vector3(0, 2.2f, 0);
            pole.transform.localScale = new Vector3(0.08f, 2.1f, 0.08f);
            pole.GetComponent<Renderer>().sharedMaterial = poleMat;

            // Flag Top (Merah)
            var flagRed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flagRed.name = "Bendera_Merah";
            flagRed.transform.SetParent(flagRoot.transform);
            flagRed.transform.localPosition = new Vector3(0.60f, 3.90f, 0f);
            flagRed.transform.localScale = new Vector3(1.10f, 0.35f, 0.03f);
            var colR = flagRed.GetComponent<Collider>();
            if (colR != null) Object.DestroyImmediate(colR);
            flagRed.GetComponent<Renderer>().sharedMaterial = redMat;

            // Flag Bottom (Putih)
            var flagWhite = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flagWhite.name = "Bendera_Putih";
            flagWhite.transform.SetParent(flagRoot.transform);
            flagWhite.transform.localPosition = new Vector3(0.60f, 3.55f, 0f);
            flagWhite.transform.localScale = new Vector3(1.10f, 0.35f, 0.03f);
            var colW = flagWhite.GetComponent<Collider>();
            if (colW != null) Object.DestroyImmediate(colW);
            flagWhite.GetComponent<Renderer>().sharedMaterial = whiteMat;
        }

        private static void SetupVillageFence(Transform parent)
        {
            var fenceAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/fence_simpleCenter.fbx");
            if (fenceAsset == null) return;

            var fenceRoot = new GameObject("Village_Perimeter_Fence");
            fenceRoot.transform.SetParent(parent);

            float minX = 18f * CellSize; // 36m
            float maxX = 30f * CellSize; // 60m
            float minZ = 1f * CellSize;  // 2m
            float maxZ = 13f * CellSize; // 26m

            // South fence (z = minZ)
            for (float x = minX; x <= maxX; x += 2.2f)
            {
                SpawnFence(fenceAsset, fenceRoot.transform, new Vector3(x, 0.05f, minZ), 0f);
            }

            // North fence (z = maxZ)
            for (float x = minX; x <= maxX; x += 2.2f)
            {
                SpawnFence(fenceAsset, fenceRoot.transform, new Vector3(x, 0.05f, maxZ), 0f);
            }

            // East fence (x = maxX)
            for (float z = minZ; z <= maxZ; z += 2.2f)
            {
                SpawnFence(fenceAsset, fenceRoot.transform, new Vector3(maxX, 0.05f, z), 90f);
            }

            // West fence (x = minX) - leaves gap between z=16m and z=22m for the Village Gate
            for (float z = minZ; z <= 15.5f; z += 2.2f)
            {
                SpawnFence(fenceAsset, fenceRoot.transform, new Vector3(minX, 0.05f, z), 90f);
            }
            for (float z = 22.0f; z <= maxZ; z += 2.2f)
            {
                SpawnFence(fenceAsset, fenceRoot.transform, new Vector3(minX, 0.05f, z), 90f);
            }
        }

        private static void SetupWildlifeSanctuary(Transform parent)
        {
            var forestRoot = new GameObject("Forest_Sanctuary");
            forestRoot.transform.SetParent(parent);

            var customTreeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Pohon_Gambut_LowPoly.fbx");
            string[] treePaths = new string[]
            {
                "Assets/ThirdParty/Kenney/NatureKit/tree_detailed.fbx",
                "Assets/ThirdParty/Kenney/NatureKit/tree_fat.fbx",
                "Assets/ThirdParty/Kenney/NatureKit/tree_palmTall.fbx",
                "Assets/ThirdParty/Kenney/NatureKit/tree_oak.fbx"
            };

            var loadedTrees = new List<GameObject>();
            foreach (var tp in treePaths)
            {
                var t = AssetDatabase.LoadAssetAtPath<GameObject>(tp);
                if (t != null) loadedTrees.Add(t);
            }

            Random.InitState(999);

            // 1. Spawn Custom Low-Poly Kalimantan Peat Trees (Upright rotation: 90 deg on X)
            if (customTreeAsset != null)
            {
                Vector3[] peatTreePositions = new Vector3[]
                {
                    new Vector3(4.0f, 0.05f, 44.0f),
                    new Vector3(6.5f, 0.05f, 49.0f),
                    new Vector3(3.5f, 0.05f, 55.0f),
                    new Vector3(6.0f, 0.05f, 59.0f),
                    new Vector3(9.0f, 0.05f, 58.0f)
                };

                for (int i = 0; i < peatTreePositions.Length; i++)
                {
                    var treeInstance = (GameObject)PrefabUtility.InstantiatePrefab(customTreeAsset);
                    treeInstance.name = $"Pohon_Gambut_Kalimantan_{i}";
                    treeInstance.transform.SetParent(forestRoot.transform);
                    treeInstance.transform.position = peatTreePositions[i];
                    treeInstance.transform.rotation = Quaternion.Euler(90f, Random.Range(0, 360), 0);
                    treeInstance.transform.localScale = Vector3.one * Random.Range(1.8f, 2.3f);
                }
            }

            // 2. Spawn Supporting Tropical Trees (strictly on west bank x <= 14m, z >= 40m)
            if (loadedTrees.Count > 0)
            {
                for (int i = 0; i < 20; i++)
                {
                    var treePrefab = loadedTrees[Random.Range(0, loadedTrees.Count)];
                    var treeInstance = (GameObject)PrefabUtility.InstantiatePrefab(treePrefab);
                    treeInstance.name = $"Sanctuary_Tree_{i}";
                    treeInstance.transform.SetParent(forestRoot.transform);

                    float tx = Random.Range(2.5f, 13.5f);
                    float tz = Random.Range(40.0f, 60.0f);
                    treeInstance.transform.position = new Vector3(tx, 0.05f, tz);
                    treeInstance.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0);
                    treeInstance.transform.localScale = Vector3.one * Random.Range(2.2f, 3.4f);
                }
            }

            // 3. Wildlife Agents
            var wildlifeRoot = new GameObject("Wildlife_Sanctuary");
            wildlifeRoot.transform.SetParent(parent);
            var wm = wildlifeRoot.AddComponent<ApiDiBawahTanah.Wildlife.WildlifeManager>();

            Vector2 sMin = new Vector2(2f, 38f);
            Vector2 sMax = new Vector2(16f, 62f);

            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Stag.fbx", "Wildlife_Stag_1", new Vector3(10f, 0.05f, 52f), wildlifeRoot.transform, 0.27f, 180f, "Assets/_Project/Data/AC_Wildlife_Stag.controller", "Rusa Jantan (Stag)", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Stag.fbx", "Wildlife_Stag_2", new Vector3(14f, 0.05f, 46f), wildlifeRoot.transform, 0.25f, 220f, "Assets/_Project/Data/AC_Wildlife_Stag.controller", "Rusa Jantan Muda", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Wildlife_Deer_1", new Vector3(8f, 0.05f, 55f), wildlifeRoot.transform, 0.24f, 140f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", "Rusa Betina (Deer)", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Wildlife_Deer_2", new Vector3(12f, 0.05f, 54f), wildlifeRoot.transform, 0.23f, 90f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", "Rusa Betina (Deer)", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Wildlife_Deer_3", new Vector3(5f, 0.05f, 47f), wildlifeRoot.transform, 0.22f, 45f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", "Rusa Betina (Deer)", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Wildlife_Fawn_1", new Vector3(9f, 0.05f, 56f), wildlifeRoot.transform, 0.16f, 160f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", "Anak Rusa (Fawn)", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Wildlife_Fawn_2", new Vector3(11f, 0.05f, 52f), wildlifeRoot.transform, 0.16f, 120f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", "Anak Rusa (Fawn)", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Fox.fbx", "Wildlife_Fox_1", new Vector3(12f, 0.05f, 42f), wildlifeRoot.transform, 0.17f, 75f, "Assets/_Project/Data/AC_Wildlife_Fox.controller", "Rubah Rawa (Fox)", sMin, sMax);
        }

        private static void SetupBurntZones(Transform parent, Material emberMat)
        {
            var burntRoot = new GameObject("Burnt_Peat_Zones");
            burntRoot.transform.SetParent(parent);

            var stumpAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/stump_old.fbx");
            var stumpTallAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/stump_oldTall.fbx");
            var deadTreeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_thin_dark.fbx");

            // 1. Northeast Burnt Zone (x=19..28, z=19..29 -> 38m..56m, 38m..58m)
            Vector3[] neStumps = new Vector3[]
            {
                new Vector3(44f, 0.05f, 46f),
                new Vector3(48f, 0.05f, 52f),
                new Vector3(52f, 0.05f, 48f),
                new Vector3(42f, 0.05f, 54f),
                new Vector3(50f, 0.05f, 42f)
            };
            for (int i = 0; i < neStumps.Length; i++)
            {
                var prefab = (i % 2 == 0 && stumpTallAsset != null) ? stumpTallAsset : stumpAsset;
                if (prefab != null)
                {
                    var stump = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    stump.name = $"Burnt_Stump_NE_{i}";
                    stump.transform.SetParent(burntRoot.transform);
                    stump.transform.position = neStumps[i];
                    stump.transform.rotation = Quaternion.Euler(0, i * 72f, 0);
                    stump.transform.localScale = Vector3.one * 1.8f;
                }
            }

            if (deadTreeAsset != null)
            {
                var snag1 = (GameObject)PrefabUtility.InstantiatePrefab(deadTreeAsset);
                snag1.name = "Dead_Snag_NE_1";
                snag1.transform.SetParent(burntRoot.transform);
                snag1.transform.position = new Vector3(46f, 0.05f, 50f);
                snag1.transform.localScale = Vector3.one * 2.2f;

                var snag2 = (GameObject)PrefabUtility.InstantiatePrefab(deadTreeAsset);
                snag2.name = "Dead_Snag_NE_2";
                snag2.transform.SetParent(burntRoot.transform);
                snag2.transform.position = new Vector3(53f, 0.05f, 44f);
                snag2.transform.localScale = Vector3.one * 2.0f;

                // Fallen log
                var log1 = (GameObject)PrefabUtility.InstantiatePrefab(deadTreeAsset);
                log1.name = "Fallen_Log_NE";
                log1.transform.SetParent(burntRoot.transform);
                log1.transform.position = new Vector3(45f, 0.2f, 43f);
                log1.transform.rotation = Quaternion.Euler(90f, 35f, 0f);
                log1.transform.localScale = new Vector3(1.2f, 2.2f, 1.2f);
            }

            // Ambient rising smoke column in Northeast zone
            CreateSmokeColumn(burntRoot.transform, new Vector3(48f, 0.15f, 48f), "Smoke_Column_Northeast");

            // 2. Southwest Burnt Zone (x=2..9, z=2..9 -> 4m..18m, 4m..18m)
            Vector3[] swStumps = new Vector3[]
            {
                new Vector3(8f, 0.05f, 10f),
                new Vector3(12f, 0.05f, 14f),
                new Vector3(14f, 0.05f, 8f),
                new Vector3(6f, 0.05f, 6f)
            };
            for (int i = 0; i < swStumps.Length; i++)
            {
                var prefab = (i % 2 == 1 && stumpTallAsset != null) ? stumpTallAsset : stumpAsset;
                if (prefab != null)
                {
                    var stump = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    stump.name = $"Burnt_Stump_SW_{i}";
                    stump.transform.SetParent(burntRoot.transform);
                    stump.transform.position = swStumps[i];
                    stump.transform.rotation = Quaternion.Euler(0, i * 90f, 0);
                    stump.transform.localScale = Vector3.one * 1.7f;
                }
            }

            if (deadTreeAsset != null)
            {
                var snagSW = (GameObject)PrefabUtility.InstantiatePrefab(deadTreeAsset);
                snagSW.name = "Dead_Snag_SW";
                snagSW.transform.SetParent(burntRoot.transform);
                snagSW.transform.position = new Vector3(10f, 0.05f, 12f);
                snagSW.transform.localScale = Vector3.one * 1.9f;
            }

            // Ambient rising smoke column in Southwest zone
            CreateSmokeColumn(burntRoot.transform, new Vector3(10f, 0.15f, 10f), "Smoke_Column_Southwest");
        }

        private static void CreateSmokeColumn(Transform parent, Vector3 pos, string name)
        {
            var smokeObj = new GameObject(name);
            smokeObj.transform.SetParent(parent);
            smokeObj.transform.position = pos;

            var ps = smokeObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 3.2f;
            main.startSpeed = 1.4f;
            main.startSize = 0.85f;
            main.startColor = new Color(0.55f, 0.52f, 0.48f, 0.35f);
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 10f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.9f;

            var colOverLifetime = ps.colorOverLifetime;
            colOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.6f, 0.55f, 0.5f), 0f), new GradientColorKey(new Color(0.7f, 0.65f, 0.6f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.4f, 0f), new GradientAlphaKey(0.2f, 0.6f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLifetime.color = grad;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.5f));

            ps.Play();
        }

        private static void SetupObstacles(Transform parent)
        {
            var obstacleRoot = new GameObject("Obstacles");
            obstacleRoot.transform.SetParent(parent);

            var rockAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_tallA.fbx");
            if (rockAsset != null)
            {
                // Vantage rock in sanctuary: (7m, 0m, 54m) -> cell (3.5, 27)
                var rockSanctuary = (GameObject)PrefabUtility.InstantiatePrefab(rockAsset);
                rockSanctuary.name = "Sanctuary_Lookout_Rock";
                rockSanctuary.transform.SetParent(obstacleRoot.transform);
                rockSanctuary.transform.position = new Vector3(7.0f, 0f, 54.0f);
                rockSanctuary.transform.rotation = Quaternion.Euler(0, 45f, 0);
                rockSanctuary.transform.localScale = Vector3.one * 3.2f;

                // River rock near west bridge: (14m, 0m, 36m)
                var rockRiver = (GameObject)PrefabUtility.InstantiatePrefab(rockAsset);
                rockRiver.name = "River_Bank_Rock";
                rockRiver.transform.SetParent(obstacleRoot.transform);
                rockRiver.transform.position = new Vector3(14.0f, 0f, 36.0f);
                rockRiver.transform.rotation = Quaternion.Euler(0, 110f, 0);
                rockRiver.transform.localScale = Vector3.one * 2.5f;

                // Rock near northeast puddle: (34m, 0m, 42m)
                var rockNE = (GameObject)PrefabUtility.InstantiatePrefab(rockAsset);
                rockNE.name = "Northeast_Bog_Rock";
                rockNE.transform.SetParent(obstacleRoot.transform);
                rockNE.transform.position = new Vector3(34.0f, 0f, 42.0f);
                rockNE.transform.rotation = Quaternion.Euler(0, 220f, 0);
                rockNE.transform.localScale = Vector3.one * 2.6f;
            }
        }

        private static void SetupRainSystem(Transform parent)
        {
            var rainObj = new GameObject("Rain_Particle_System");
            rainObj.transform.SetParent(parent);
            rainObj.transform.position = new Vector3(32f, 18.5f, 32f);
            rainObj.transform.rotation = Quaternion.Euler(98f, 0f, -10f);
            var ps = rainObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = new ParticleSystem.MinMaxCurve(26f, 34f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.085f);
            main.startColor = new Color(0.76f, 0.90f, 1.0f, 0.62f);
            main.maxParticles = 1800;
            var emission = ps.emission;
            emission.rateOverTime = 950f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(38f, 38f, 1f);
            var rend = rainObj.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Stretch;
                rend.velocityScale = 0.085f;
                rend.lengthScale = 3.2f;
            }
            ps.Stop();
        }

        private static void SetupPerimeterCliffs(Transform parent, Material borderMat)
        {
            var borderRoot = new GameObject("Perimeter_Borders");
            borderRoot.transform.SetParent(parent);

            var cliffAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/cliff_block_stone.fbx");
            if (cliffAsset == null) return;

            for (int x = -1; x <= GridWidth + 1; x += 2)
            {
                SpawnCliff(cliffAsset, borderRoot.transform, new Vector3(x * CellSize, 0f, -2f), borderMat);
                SpawnCliff(cliffAsset, borderRoot.transform, new Vector3(x * CellSize, 0f, GridHeight * CellSize), borderMat);
            }
            for (int z = 0; z < GridHeight; z += 2)
            {
                SpawnCliff(cliffAsset, borderRoot.transform, new Vector3(-2f, 0f, z * CellSize), borderMat);
                SpawnCliff(cliffAsset, borderRoot.transform, new Vector3(GridWidth * CellSize, 0f, z * CellSize), borderMat);
            }
        }

        private static void SpawnBridge(GameObject prefab, Transform parent, string name, Vector3 pos, float yaw, Vector3 scale)
        {
            var bridge = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            bridge.name = name;
            bridge.transform.SetParent(parent);
            bridge.transform.position = pos;
            bridge.transform.localScale = scale;
            bridge.transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        private static void SpawnFence(GameObject prefab, Transform parent, Vector3 pos, float yaw)
        {
            var fence = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            fence.name = "Fence";
            fence.transform.SetParent(parent);
            fence.transform.position = pos;
            fence.transform.rotation = Quaternion.Euler(0, yaw, 0);
            fence.transform.localScale = Vector3.one * 1.5f;
        }

        private static void SpawnProp(GameObject prefab, Transform parent, string name, Vector3 pos, float scale)
        {
            var prop = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            prop.name = name;
            prop.transform.SetParent(parent);
            prop.transform.position = pos;
            prop.transform.localScale = Vector3.one * scale;
        }

        private static void SpawnAnimal(string path, string name, Vector3 pos, Transform parent, float scale, float yaw, string controllerPath, string speciesName, Vector2 sMin, Vector2 sMax)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset != null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                instance.name = name;
                instance.transform.SetParent(parent);
                instance.transform.position = pos;
                instance.transform.localScale = Vector3.one * scale;
                instance.transform.rotation = Quaternion.Euler(0, yaw, 0);

                var anim = instance.GetComponent<Animator>();
                if (anim == null) anim = instance.AddComponent<Animator>();
                if (!string.IsNullOrEmpty(controllerPath))
                {
                    var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
                    if (ctrl != null) anim.runtimeAnimatorController = ctrl;
                }

                var agent = instance.GetComponent<ApiDiBawahTanah.Wildlife.WildlifeAgent>();
                if (agent == null) agent = instance.AddComponent<ApiDiBawahTanah.Wildlife.WildlifeAgent>();

                var so = new SerializedObject(agent);
                var propSpecies = so.FindProperty("speciesName");
                if (propSpecies != null) propSpecies.stringValue = speciesName;
                var propMin = so.FindProperty("sanctuaryMin");
                if (propMin != null) propMin.vector2Value = sMin;
                var propMax = so.FindProperty("sanctuaryMax");
                if (propMax != null) propMax.vector2Value = sMax;
                so.ApplyModifiedProperties();
            }
        }

        private static void SpawnCliff(GameObject prefab, Transform parent, Vector3 pos, Material mat)
        {
            var cliff = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            cliff.transform.SetParent(parent);
            cliff.transform.position = pos;
            cliff.transform.localScale = new Vector3(2f, 1.5f, 2f);
            foreach (var r in cliff.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = mat;
            }
        }

        private static void SetupCameraAndLighting()
        {
            var camObj = Camera.main != null ? Camera.main.gameObject : GameObject.Find("Main Camera");
            if (camObj != null)
            {
                camObj.transform.position = new Vector3(32f, 44f, -6f);
                camObj.transform.rotation = Quaternion.Euler(54f, 0f, 0f);

                var cam = camObj.GetComponent<Camera>();
                if (cam != null)
                {
                    cam.fieldOfView = 58f;
                    cam.backgroundColor = new Color(0.18f, 0.16f, 0.14f);
                }
            }

            var lights = Object.FindObjectsByType<Light>();
            Light dirLight = null;
            foreach (var l in lights)
            {
                if (l.type == LightType.Directional)
                {
                    dirLight = l;
                    break;
                }
            }

            if (dirLight != null)
            {
                dirLight.transform.rotation = Quaternion.Euler(52f, -38f, 0f);
                dirLight.color = new Color(1f, 0.94f, 0.82f);
                dirLight.intensity = 1.45f;
                dirLight.shadows = LightShadows.Soft;
            }

            // Warm ambient lighting (Trilight)
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.70f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.45f, 0.38f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.24f, 0.18f);
        }

        private static Material GetOrCreateWaterMaterial(string path)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var waterShader = Shader.Find("Custom/StylizedWaterURP");
            if (mat == null)
            {
                mat = new Material(waterShader != null ? waterShader : Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            if (waterShader != null && mat.shader != waterShader)
            {
                mat.shader = waterShader;
            }

            // Stylized Tropical River (Crystal Teal-Blue + Warped Voronoi Caustics + Animated Shoreline Foam)
            mat.SetColor("_DeepColor", new Color(0.04f, 0.34f, 0.56f, 1.0f));
            mat.SetColor("_ShallowColor", new Color(0.14f, 0.74f, 0.94f, 1.0f));
            mat.SetColor("_FoamColor", new Color(0.95f, 0.99f, 1.0f, 1.0f));
            mat.SetColor("_CausticColor", new Color(0.72f, 0.96f, 1.0f, 1.0f));
            mat.SetVector("_FlowSpeed", new Vector4(0.12f, -0.58f, 0.0f, 0.0f));
            mat.SetFloat("_WaveScale", 1.05f);
            mat.SetFloat("_WaveHeight", 0.004f);
            mat.SetFloat("_ShoreFoamDistance", 0.05f);
            mat.SetFloat("_ShoreOutlineWidth", 4.2f);
            mat.SetFloat("_DepthDistance", 0.085f);
            mat.SetFloat("_RefractionStrength", 0.008f);
            mat.SetFloat("_FoamAmount", 0.16f);
            mat.SetFloat("_CausticStrength", 0.28f);
            mat.SetFloat("_SunGlintIntensity", 0.75f);
            mat.SetFloat("_SunGlintPower", 110.0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateMaterial(string path, Color col, bool isTransparent = false)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                mat.color = col;

                if (isTransparent)
                {
                    mat.SetFloat("_Surface", 1);
                    mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                }

                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                mat.color = col;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static Material GetOrCreateEmberMaterial(string path, Color emissiveColor)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.15f, 0.05f, 0.02f, 1f));
                mat.color = new Color(0.15f, 0.05f, 0.02f, 1f);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissiveColor * 4.5f);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.15f, 0.05f, 0.02f, 1f));
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissiveColor * 4.5f);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static Material GetOrCreateWindowGlowMaterial(string path, Color emissiveColor)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", emissiveColor);
                mat.color = emissiveColor;
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissiveColor * 2.5f);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", emissiveColor);
                mat.color = emissiveColor;
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissiveColor * 2.5f);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }
    }
}
