using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

namespace ApiDiBawahTanah.Editor
{
    public static class EnvironmentPrototypeBuilder
    {
        private const int GridWidth = 32;
        private const int GridHeight = 32;
        private const float CellSize = 2.0f; // 2 meters per cell -> 64m x 64m (GDD Section 1 & 4)

        [MenuItem("Api di Bawah Tanah/Generate Environment Prototype")]
        public static void GenerateEnvironment()
        {
            // Set house model path
            var housePath = "Assets/_Project/Models/Rumah_Adat_Kalimantan.fbx";
            var importer = AssetDatabase.LoadAssetAtPath<GameObject>(housePath);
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
                Undo.DestroyObjectImmediate(existingEnv);
            }

            var rootEnv = new GameObject("--- ENVIRONMENT ---");
            Undo.RegisterCreatedObjectUndo(rootEnv, "Generate Environment");

            // Materials
            var peatMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_PeatGround.mat", new Color(0.22f, 0.15f, 0.09f)); // Gambut lembap gelap
            var dryPeatMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_DryPeat.mat", new Color(0.40f, 0.26f, 0.16f)); // Gambut kering
            var waterMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_CanalWater.mat", new Color(0.12f, 0.38f, 0.44f, 0.85f), true); // Air kanal
            var villageMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_VillageGround.mat", new Color(0.32f, 0.24f, 0.16f)); // Tanah desa
            var borderMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_BorderCliff.mat", new Color(0.18f, 0.14f, 0.11f)); // Batu pembatas gelap
            var bridgeMat = GetOrCreateMaterial("Assets/_Project/Data/Mat_BridgeWood.mat", new Color(0.55f, 0.40f, 0.28f)); // Kayu jembatan

            // 2. Setup Ground Grid (32 x 32)
            var groundRoot = new GameObject("Ground_Grid");
            groundRoot.transform.SetParent(rootEnv.transform);

            // Base ground slab under grid
            var baseSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseSlab.name = "Subsurface_Peat_Slab";
            baseSlab.transform.SetParent(groundRoot.transform);
            baseSlab.transform.position = new Vector3((GridWidth * CellSize) / 2f - (CellSize / 2f), -0.55f, (GridHeight * CellSize) / 2f - (CellSize / 2f));
            baseSlab.transform.localScale = new Vector3(GridWidth * CellSize + 4f, 1f, GridHeight * CellSize + 4f);
            baseSlab.GetComponent<Renderer>().sharedMaterial = borderMat;

            // Bridge coordinates per GDD Section 4: (14,8), (14,24), (6,16), (24,16)
            HashSet<Vector2Int> bridgeSet = new HashSet<Vector2Int>()
            {
                new Vector2Int(14, 8),
                new Vector2Int(14, 24),
                new Vector2Int(6, 16),
                new Vector2Int(24, 16)
            };

            // Generate tiles
            for (int x = 0; x < GridWidth; x++)
            {
                for (int z = 0; z < GridHeight; z++)
                {
                    bool isCanalNS = (x == 14);
                    bool isCanalWE = (z == 16);
                    bool isBridge = bridgeSet.Contains(new Vector2Int(x, z));

                    // Skip canal tiles unless it's a bridge
                    if ((isCanalNS || isCanalWE) && !isBridge) continue;

                    var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tile.name = $"Tile_{x}_{z}";
                    tile.transform.SetParent(groundRoot.transform);
                    tile.transform.position = new Vector3(x * CellSize, 0f, z * CellSize);
                    tile.transform.localScale = new Vector3(CellSize * 0.95f, 0.12f, CellSize * 0.95f);

                    var rend = tile.GetComponent<Renderer>();
                    if (isBridge)
                    {
                        rend.sharedMaterial = bridgeMat;
                    }
                    else if (x >= 22 && x <= 29 && z >= 22 && z <= 29)
                    {
                        rend.sharedMaterial = villageMat; // Area Desa (GDD 4: Tenggara)
                    }
                    else
                    {
                        float p = Mathf.PerlinNoise(x * 0.15f + 12.3f, z * 0.15f + 45.6f);
                        rend.sharedMaterial = (p > 0.60f) ? dryPeatMat : peatMat;
                    }
                }
            }

            // 3. Setup Canals (GDD 4: Kolom x=14 dan Baris z=16)
            var canalRoot = new GameObject("Canal_System");
            canalRoot.transform.SetParent(rootEnv.transform);

            // Canal North-South (Col x = 14)
            var waterNS = GameObject.CreatePrimitive(PrimitiveType.Cube);
            waterNS.name = "Canal_Water_NorthSouth";
            waterNS.transform.SetParent(canalRoot.transform);
            waterNS.transform.position = new Vector3(14f * CellSize, -0.12f, (GridHeight * CellSize) / 2f - (CellSize / 2f));
            waterNS.transform.localScale = new Vector3(CellSize * 1.05f, 0.2f, GridHeight * CellSize);
            waterNS.GetComponent<Renderer>().sharedMaterial = waterMat;

            // Canal West-East (Row z = 16)
            var waterWE = GameObject.CreatePrimitive(PrimitiveType.Cube);
            waterWE.name = "Canal_Water_WestEast";
            waterWE.transform.SetParent(canalRoot.transform);
            waterWE.transform.position = new Vector3((GridWidth * CellSize) / 2f - (CellSize / 2f), -0.12f, 16f * CellSize);
            waterWE.transform.localScale = new Vector3(GridWidth * CellSize, 0.2f, CellSize * 1.05f);
            waterWE.GetComponent<Renderer>().sharedMaterial = waterMat;

            // Jembatan kayu penyeberangan kanal (4 titik)
            var bridgeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/bridge_wood.fbx");
            if (bridgeAsset != null)
            {
                SpawnBridge(bridgeAsset, canalRoot.transform, new Vector3(14f * CellSize, 0.05f, 8f * CellSize), 0f);
                SpawnBridge(bridgeAsset, canalRoot.transform, new Vector3(14f * CellSize, 0.05f, 24f * CellSize), 0f);
                SpawnBridge(bridgeAsset, canalRoot.transform, new Vector3(6f * CellSize, 0.05f, 16f * CellSize), 90f);
                SpawnBridge(bridgeAsset, canalRoot.transform, new Vector3(24f * CellSize, 0.05f, 16f * CellSize), 90f);
            }

            // 4. Setup Desa Pemukiman Warga (GDD 4: Tenggara x=22..29, z=22..29 -> 6 Rumah Panggung)
            var villageRoot = new GameObject("Village_Area");
            villageRoot.transform.SetParent(rootEnv.transform);

            var houseAsset = AssetDatabase.LoadAssetAtPath<GameObject>(housePath);
            if (houseAsset != null)
            {
                // Balai Desa (Pusat)
                SpawnHouse(houseAsset, villageRoot.transform, "Rumah_Adat_BalaiDesa", new Vector3(52f, 0.05f, 52f), -90f, 1.15f);
                // 5 Rumah Warga sekeliling jalan desa
                SpawnHouse(houseAsset, villageRoot.transform, "Rumah_Adat_Warga_1", new Vector3(46f, 0.05f, 54f), 0f, 0.90f);
                SpawnHouse(houseAsset, villageRoot.transform, "Rumah_Adat_Warga_2", new Vector3(56f, 0.05f, 46f), -90f, 0.90f);
                SpawnHouse(houseAsset, villageRoot.transform, "Rumah_Adat_Warga_3", new Vector3(46f, 0.05f, 46f), 90f, 0.85f);
                SpawnHouse(houseAsset, villageRoot.transform, "Rumah_Adat_Warga_4", new Vector3(52f, 0.05f, 44f), 0f, 0.85f);
                SpawnHouse(houseAsset, villageRoot.transform, "Rumah_Adat_Warga_5", new Vector3(56f, 0.05f, 56f), 180f, 0.85f);
            }

            // Pagar dan dekorasi desa
            var fenceAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/fence_simpleCenter.fbx");
            if (fenceAsset != null)
            {
                for (int f = 0; f < 6; f++)
                {
                    var fence = (GameObject)PrefabUtility.InstantiatePrefab(fenceAsset);
                    fence.name = $"Village_Fence_{f}";
                    fence.transform.SetParent(villageRoot.transform);
                    fence.transform.position = new Vector3(44f, 0.05f, 45f + (f * 2.2f));
                    fence.transform.rotation = Quaternion.Euler(0, 90, 0);
                    fence.transform.localScale = Vector3.one * 1.5f;
                }
            }

            // Gentong air desa
            var potAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/pot_large.fbx");
            if (potAsset != null)
            {
                var pot = (GameObject)PrefabUtility.InstantiatePrefab(potAsset);
                pot.name = "Village_Water_Pot";
                pot.transform.SetParent(villageRoot.transform);
                pot.transform.position = new Vector3(50f, 0.05f, 50f);
                pot.transform.localScale = Vector3.one * 2.0f;
            }

            // 5. Setup Hutan Lindung (Cagar Alam / Habitat Satwa) - GDD 4: Barat Laut x=1..10, z=1..10
            var forestRoot = new GameObject("Forest_Sanctuary");
            forestRoot.transform.SetParent(rootEnv.transform);

            var customTreeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Pohon_Gambut_LowPoly.fbx");
            string[] treePaths = new string[]
            {
                "Assets/ThirdParty/Kenney/NatureKit/tree_detailed.fbx",
                "Assets/ThirdParty/Kenney/NatureKit/tree_fat.fbx",
                "Assets/ThirdParty/Kenney/NatureKit/tree_palmTall.fbx",
                "Assets/ThirdParty/Kenney/NatureKit/tree_oak.fbx"
            };

            var matCanopyDark = GetOrCreateMaterial("Assets/_Project/Data/Mat_TropicalCanopyDark.mat", new Color(0.10f, 0.24f, 0.11f));
            var matCanopyMed = GetOrCreateMaterial("Assets/_Project/Data/Mat_TropicalCanopyMed.mat", new Color(0.16f, 0.35f, 0.15f));
            var matCanopyBright = GetOrCreateMaterial("Assets/_Project/Data/Mat_TropicalCanopyBright.mat", new Color(0.22f, 0.44f, 0.18f));
            var matBarkDark = GetOrCreateMaterial("Assets/_Project/Data/Mat_TropicalBarkDark.mat", new Color(0.18f, 0.12f, 0.08f));

            var loadedTrees = new List<GameObject>();
            if (customTreeAsset != null) loadedTrees.Add(customTreeAsset);
            foreach (var tp in treePaths)
            {
                var t = AssetDatabase.LoadAssetAtPath<GameObject>(tp);
                if (t != null) loadedTrees.Add(t);
            }

            Random.InitState(888);
            if (loadedTrees.Count > 0)
            {
                for (int i = 0; i < 40; i++)
                {
                    var treePrefab = loadedTrees[Random.Range(0, loadedTrees.Count)];
                    var treeInstance = (GameObject)PrefabUtility.InstantiatePrefab(treePrefab);
                    treeInstance.name = $"Sanctuary_Tree_{i}";
                    treeInstance.transform.SetParent(forestRoot.transform);

                    float tx = Random.Range(2f, 20f);
                    float tz = Random.Range(2f, 20f);
                    treeInstance.transform.position = new Vector3(tx, 0.05f, tz);
                    treeInstance.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0);
                    float scale = treePrefab == customTreeAsset ? Random.Range(1.8f, 2.6f) : Random.Range(2.5f, 4.0f);
                    treeInstance.transform.localScale = Vector3.one * scale;
                }
            }

            // 6. Setup Satwa Liar (GDD 10.9: 8 ekor satwa di Cagar Alam Barat Laut)
            var wildlifeRoot = new GameObject("Wildlife_Sanctuary");
            wildlifeRoot.transform.SetParent(rootEnv.transform);
            var wm = wildlifeRoot.AddComponent<ApiDiBawahTanah.Wildlife.WildlifeManager>();

            // Habitat boundaries for West-Northwest Sanctuary: Vector2(2f, 2f) to Vector2(20f, 20f)
            Vector2 sMin = new Vector2(2f, 2f);
            Vector2 sMax = new Vector2(20f, 20f);

            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Stag.fbx", "Wildlife_Stag_1", new Vector3(10f, 0.05f, 12f), wildlifeRoot.transform, 0.27f, 180f, "Assets/_Project/Data/AC_Wildlife_Stag.controller", "Rusa Jantan (Stag)", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Stag.fbx", "Wildlife_Stag_2", new Vector3(16f, 0.05f, 8f), wildlifeRoot.transform, 0.25f, 220f, "Assets/_Project/Data/AC_Wildlife_Stag.controller", "Rusa Jantan Muda", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Wildlife_Deer_1", new Vector3(8f, 0.05f, 15f), wildlifeRoot.transform, 0.24f, 140f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", "Rusa Betina (Deer)", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Wildlife_Deer_2", new Vector3(14f, 0.05f, 14f), wildlifeRoot.transform, 0.23f, 90f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", "Rusa Betina (Deer)", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Wildlife_Deer_3", new Vector3(5f, 0.05f, 7f), wildlifeRoot.transform, 0.22f, 45f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", "Rusa Betina (Deer)", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Wildlife_Fawn_1", new Vector3(9f, 0.05f, 16f), wildlifeRoot.transform, 0.16f, 160f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", "Anak Rusa (Fawn)", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Wildlife_Fawn_2", new Vector3(13f, 0.05f, 15f), wildlifeRoot.transform, 0.16f, 120f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", "Anak Rusa (Fawn)", sMin, sMax);
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Fox.fbx", "Wildlife_Fox_1", new Vector3(17f, 0.05f, 6f), wildlifeRoot.transform, 0.17f, 75f, "Assets/_Project/Data/AC_Wildlife_Fox.controller", "Rubah Rawa (Fox)", sMin, sMax);

            // 7. Setup Rintangan Alami (Batu besar / Obstacles)
            var obstacleRoot = new GameObject("Obstacles");
            obstacleRoot.transform.SetParent(rootEnv.transform);

            var rockAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_tallA.fbx");
            if (rockAsset != null)
            {
                Vector3[] rockPos = new Vector3[]
                {
                    new Vector3(8f, 0f, 44f),
                    new Vector3(16f, 0f, 50f),
                    new Vector3(44f, 0f, 12f),
                    new Vector3(52f, 0f, 18f),
                    new Vector3(16f, 0f, 24f),
                    new Vector3(40f, 0f, 36f)
                };

                for (int r = 0; r < rockPos.Length; r++)
                {
                    var rock = (GameObject)PrefabUtility.InstantiatePrefab(rockAsset);
                    rock.name = $"Rock_Obstacle_{r}";
                    rock.transform.SetParent(obstacleRoot.transform);
                    rock.transform.position = rockPos[r];
                    rock.transform.rotation = Quaternion.Euler(0, r * 60f, 0);
                    rock.transform.localScale = Vector3.one * 2.4f;
                }
            }

            // 8. Reposition existing player to spawn point (GDD 4: Dekat persilangan kanal sekitar (15,17) -> (30m, 34m))
            var existingPlayer = GameObject.Find("Firefighter_Player");
            if (existingPlayer != null)
            {
                existingPlayer.transform.position = new Vector3(30f, 0.05f, 34f);
                existingPlayer.transform.rotation = Quaternion.Euler(0, 90, 0);
            }

            // 9. Setup Rain Particle System
            var rainObj = new GameObject("Rain_Particle_System");
            rainObj.transform.SetParent(rootEnv.transform);
            rainObj.transform.position = new Vector3(32f, 20f, 32f);
            var ps = rainObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startSpeed = 25f;
            main.startLifetime = 1.0f;
            main.startSize = 0.08f;
            main.startColor = new Color(0.7f, 0.85f, 1.0f, 0.6f);
            main.maxParticles = 2000;
            var emission = ps.emission;
            emission.rateOverTime = 800f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(64f, 1f, 64f);
            ps.Stop(); // Started dynamically by RainEvent at Detik 480

            // 10. Setup Perimeter Tebing Pembatas (64m x 64m)
            var borderRoot = new GameObject("Perimeter_Borders");
            borderRoot.transform.SetParent(rootEnv.transform);

            var cliffAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/cliff_block_stone.fbx");
            if (cliffAsset != null)
            {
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

            // 11. Camera & Lighting
            SetupCameraAndLighting();

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log("<color=green>[Api di Bawah Tanah] 32x32 Environment Prototype successfully generated!</color>");
        }

        private static void SpawnBridge(GameObject prefab, Transform parent, Vector3 pos, float yaw)
        {
            var bridge = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            bridge.transform.SetParent(parent);
            bridge.transform.position = pos;
            bridge.transform.localScale = new Vector3(2.2f, 1.2f, 2f);
            bridge.transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        private static void SpawnHouse(GameObject prefab, Transform parent, string name, Vector3 pos, float yaw, float scale)
        {
            var house = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            house.name = name;
            house.transform.SetParent(parent);
            house.transform.position = pos;
            house.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            house.transform.localScale = Vector3.one * scale;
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
                camObj.transform.position = new Vector3(32f, 42f, -8f);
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
                dirLight.color = new Color(1f, 0.92f, 0.78f);
                dirLight.intensity = 1.35f;
                dirLight.shadows = LightShadows.Soft;
            }
        }

        private static Material GetOrCreateMaterial(string path, Color col, bool isTransparent = false)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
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
                mat.color = col;
            }
            return mat;
        }
    }
}
