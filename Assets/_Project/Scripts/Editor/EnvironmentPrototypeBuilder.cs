using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

namespace ApiDiBawahTanah.Editor
{
    public static class EnvironmentPrototypeBuilder
    {
        private const int GridWidth = 24;
        private const int GridHeight = 24;
        private const float CellSize = 2.0f; // 2 meters per cell -> 48m x 48m

        [MenuItem("Api di Bawah Tanah/Generate Environment Prototype")]
        public static void GenerateEnvironment()
        {
            // Set house importer scale to 1.0f
            var housePath = "Assets/_Project/Models/Rumah_Bugis_Saoraja.fbx";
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

            // 2. Setup Ground Grid (24 x 24)
            var groundRoot = new GameObject("Ground_Grid");
            groundRoot.transform.SetParent(rootEnv.transform);

            // Base ground slab under grid
            var baseSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseSlab.name = "Subsurface_Peat_Slab";
            baseSlab.transform.SetParent(groundRoot.transform);
            baseSlab.transform.position = new Vector3((GridWidth * CellSize) / 2f - (CellSize / 2f), -0.55f, (GridHeight * CellSize) / 2f - (CellSize / 2f));
            baseSlab.transform.localScale = new Vector3(GridWidth * CellSize + 4f, 1f, GridHeight * CellSize + 4f);
            baseSlab.GetComponent<Renderer>().sharedMaterial = borderMat;

            // Generate tiles
            for (int x = 0; x < GridWidth; x++)
            {
                for (int z = 0; z < GridHeight; z++)
                {
                    // Kolom 0-1 adalah Kanal Air
                    if (x <= 1) continue;

                    var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tile.name = $"Tile_{x}_{z}";
                    tile.transform.SetParent(groundRoot.transform);
                    tile.transform.position = new Vector3(x * CellSize, 0f, z * CellSize);
                    tile.transform.localScale = new Vector3(CellSize * 0.95f, 0.12f, CellSize * 0.95f);

                    var rend = tile.GetComponent<Renderer>();
                    if (x >= 16 && z <= 8)
                    {
                        rend.sharedMaterial = villageMat; // Area Desa
                    }
                    else
                    {
                        float p = Mathf.PerlinNoise(x * 0.18f + 12.3f, z * 0.18f + 45.6f);
                        rend.sharedMaterial = (p > 0.62f) ? dryPeatMat : peatMat; // Kluster gambut kering vs lembap alami
                    }
                }
            }

            // 3. Setup Canal (Kolom 0 - 1)
            var canalRoot = new GameObject("Canal_System");
            canalRoot.transform.SetParent(rootEnv.transform);

            var waterSurface = GameObject.CreatePrimitive(PrimitiveType.Cube);
            waterSurface.name = "Canal_Water_Surface";
            waterSurface.transform.SetParent(canalRoot.transform);
            waterSurface.transform.position = new Vector3(0.5f * CellSize, -0.12f, (GridHeight * CellSize) / 2f - (CellSize / 2f));
            waterSurface.transform.localScale = new Vector3(2f * CellSize, 0.2f, GridHeight * CellSize);
            waterSurface.GetComponent<Renderer>().sharedMaterial = waterMat;

            // Jembatan kayu penyeberangan kanal
            var bridgeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/bridge_wood.fbx");
            if (bridgeAsset != null)
            {
                var bridge1 = (GameObject)PrefabUtility.InstantiatePrefab(bridgeAsset);
                bridge1.name = "Canal_Bridge_Mid";
                bridge1.transform.SetParent(canalRoot.transform);
                bridge1.transform.position = new Vector3(1f, 0.05f, 12f * CellSize);
                bridge1.transform.localScale = new Vector3(2.2f, 1.2f, 2f);
                bridge1.transform.rotation = Quaternion.Euler(0, 90, 0);

                var bridge2 = (GameObject)PrefabUtility.InstantiatePrefab(bridgeAsset);
                bridge2.name = "Canal_Bridge_South";
                bridge2.transform.SetParent(canalRoot.transform);
                bridge2.transform.position = new Vector3(1f, 0.05f, 4f * CellSize);
                bridge2.transform.localScale = new Vector3(2.2f, 1.2f, 2f);
                bridge2.transform.rotation = Quaternion.Euler(0, 90, 0);
            }

            // 4. Setup Desa / Pemukiman (Rumah Panggung Bugis Saoraja)
            var villageRoot = new GameObject("Village_Area");
            villageRoot.transform.SetParent(rootEnv.transform);

            var houseAsset = AssetDatabase.LoadAssetAtPath<GameObject>(housePath);
            if (houseAsset != null)
            {
                // Rumah 1 (Besar - Balai Desa) - Rotasi tegak lurus X=-90, hadap barat Y=90
                var house1 = (GameObject)PrefabUtility.InstantiatePrefab(houseAsset);
                house1.name = "Rumah_Panggung_1";
                house1.transform.SetParent(villageRoot.transform);
                house1.transform.position = new Vector3(38f, 2.52f, 7f);
                house1.transform.rotation = Quaternion.Euler(-90f, 90f, 0f);
                house1.transform.localScale = Vector3.one * 0.72f;

                // Rumah 2 (Warga)
                var house2 = (GameObject)PrefabUtility.InstantiatePrefab(houseAsset);
                house2.name = "Rumah_Panggung_2";
                house2.transform.SetParent(villageRoot.transform);
                house2.transform.position = new Vector3(39f, 2.52f, 15f);
                house2.transform.rotation = Quaternion.Euler(-90f, 90f, 0f);
                house2.transform.localScale = Vector3.one * 0.60f;
            }

            // Pagar dan dekorasi desa
            var fenceAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/fence_simpleCenter.fbx");
            if (fenceAsset != null)
            {
                for (int f = 0; f < 8; f++)
                {
                    var fence = (GameObject)PrefabUtility.InstantiatePrefab(fenceAsset);
                    fence.name = $"Village_Fence_{f}";
                    fence.transform.SetParent(villageRoot.transform);
                    fence.transform.position = new Vector3(33f, 0.05f, 3f + (f * 2.2f));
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
                pot.transform.position = new Vector3(35.5f, 0.05f, 9.5f);
                pot.transform.localScale = Vector3.one * 2.0f;
            }

            // 5. Setup Hutan Lindung (Habitat Satwa)
            var forestRoot = new GameObject("Forest_Sanctuary");
            forestRoot.transform.SetParent(rootEnv.transform);

            string[] treePaths = new string[]
            {
                "Assets/ThirdParty/Kenney/NatureKit/tree_detailed.fbx",
                "Assets/ThirdParty/Kenney/NatureKit/tree_plateau.fbx",
                "Assets/ThirdParty/Kenney/NatureKit/tree_fat.fbx",
                "Assets/ThirdParty/Kenney/NatureKit/tree_palmTall.fbx",
                "Assets/ThirdParty/Kenney/NatureKit/tree_palmDetailedTall.fbx",
                "Assets/ThirdParty/Kenney/NatureKit/tree_palmBend.fbx",
                "Assets/ThirdParty/Kenney/NatureKit/tree_oak.fbx"
            };

            var matCanopyDark = GetOrCreateMaterial("Assets/_Project/Data/Mat_TropicalCanopyDark.mat", new Color(0.10f, 0.24f, 0.11f));
            var matCanopyMed = GetOrCreateMaterial("Assets/_Project/Data/Mat_TropicalCanopyMed.mat", new Color(0.16f, 0.35f, 0.15f));
            var matCanopyBright = GetOrCreateMaterial("Assets/_Project/Data/Mat_TropicalCanopyBright.mat", new Color(0.22f, 0.44f, 0.18f));
            var matBarkDark = GetOrCreateMaterial("Assets/_Project/Data/Mat_TropicalBarkDark.mat", new Color(0.18f, 0.12f, 0.08f));
            var matBarkMed = GetOrCreateMaterial("Assets/_Project/Data/Mat_TropicalBarkMed.mat", new Color(0.28f, 0.18f, 0.12f));

            var loadedTrees = new List<GameObject>();
            foreach (var tp in treePaths)
            {
                var t = AssetDatabase.LoadAssetAtPath<GameObject>(tp);
                if (t != null) loadedTrees.Add(t);
            }

            Random.InitState(777);
            if (loadedTrees.Count > 0)
            {
                for (int i = 0; i < 45; i++)
                {
                    var treePrefab = loadedTrees[Random.Range(0, loadedTrees.Count)];
                    var treeInstance = (GameObject)PrefabUtility.InstantiatePrefab(treePrefab);
                    treeInstance.name = $"Tropical_Tree_{i}";
                    treeInstance.transform.SetParent(forestRoot.transform);

                    float tx = Random.Range(16f, 46f);
                    float tz = Random.Range(28f, 46f);
                    if (tx > 32f && tz < 20f) continue; // Buffer desa

                    treeInstance.transform.position = new Vector3(tx, 0.05f, tz);
                    treeInstance.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0);
                    float scale = Random.Range(2.4f, 4.2f);
                    treeInstance.transform.localScale = Vector3.one * scale;

                    // Berikan palet warna kanopi hutan tropis
                    foreach (var r in treeInstance.GetComponentsInChildren<Renderer>())
                    {
                        var mats = r.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            if (mats[m] == null) continue;
                            string mName = mats[m].name.ToLower();
                            if (mName.Contains("leaf") || mName.Contains("leaves"))
                            {
                                mats[m] = treePrefab.name.Contains("palm") ? matCanopyBright : (Random.value < 0.5f ? matCanopyDark : matCanopyMed);
                            }
                            else if (mName.Contains("wood") || mName.Contains("bark"))
                            {
                                mats[m] = (Random.value < 0.5f) ? matBarkDark : matBarkMed;
                            }
                        }
                        r.sharedMaterials = mats;
                    }
                }
            }

            // Semak-semak lebat hutan rawa tropis
            var bushAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/plant_bushLarge.fbx");
            var fernAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/plant_flatTall.fbx");
            for (int b = 0; b < 28; b++)
            {
                var bp = (Random.value < 0.6f && bushAsset != null) ? bushAsset : fernAsset;
                if (bp == null) continue;
                var bush = (GameObject)PrefabUtility.InstantiatePrefab(bp);
                bush.name = $"Forest_Undergrowth_{b}";
                bush.transform.SetParent(forestRoot.transform);
                bush.transform.position = new Vector3(Random.Range(18f, 46f), 0.05f, Random.Range(28f, 46f));
                bush.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0);
                bush.transform.localScale = Vector3.one * Random.Range(1.8f, 2.6f);
                foreach (var r in bush.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        mats[m] = (Random.value < 0.5f) ? matCanopyMed : matCanopyBright;
                    }
                    r.sharedMaterials = mats;
                }
            }

            // 6. Setup Satwa Liar (Quaternius CC0 Realistic Low-Poly Animals)
            var wildlifeRoot = new GameObject("Wildlife_Sanctuary");
            wildlifeRoot.transform.SetParent(rootEnv.transform);
            var wm = wildlifeRoot.AddComponent<ApiDiBawahTanah.Wildlife.WildlifeManager>();

            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Stag.fbx", "Wildlife_Stag", new Vector3(30f, 0.05f, 34f), wildlifeRoot.transform, 0.27f, 195f, "Assets/_Project/Data/AC_Wildlife_Stag.controller", "Rusa Jantan (Stag)");
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Wildlife_Deer", new Vector3(26f, 0.05f, 32f), wildlifeRoot.transform, 0.24f, 140f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", "Rusa Betina (Deer)");
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Deer.fbx", "Wildlife_Deer_Young", new Vector3(28f, 0.05f, 36f), wildlifeRoot.transform, 0.17f, 160f, "Assets/_Project/Data/AC_Wildlife_Deer.controller", "Anak Rusa (Fawn)");
            SpawnAnimal("Assets/ThirdParty/Quaternius/Animals/Fox.fbx", "Wildlife_Fox", new Vector3(23f, 0.05f, 30f), wildlifeRoot.transform, 0.17f, 75f, "Assets/_Project/Data/AC_Wildlife_Fox.controller", "Rubah Rawa (Fox)");

            // 7. Setup Rintangan Alami (Batu besar / Obstacles di tengah lapangan)
            var obstacleRoot = new GameObject("Obstacles");
            obstacleRoot.transform.SetParent(rootEnv.transform);

            var rockAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_tallA.fbx");
            if (rockAsset != null)
            {
                Vector3[] rockPos = new Vector3[]
                {
                    new Vector3(12f, 0f, 16f),
                    new Vector3(24f, 0f, 20f),
                    new Vector3(18f, 0f, 28f),
                    new Vector3(30f, 0f, 24f)
                };

                var matBoulder = GetOrCreateMaterial("Assets/_Project/Data/Mat_SwampBoulder.mat", new Color(0.24f, 0.22f, 0.20f));
                var matMoss = GetOrCreateMaterial("Assets/_Project/Data/Mat_SwampMoss.mat", new Color(0.18f, 0.32f, 0.14f));

                for (int r = 0; r < rockPos.Length; r++)
                {
                    var rock = (GameObject)PrefabUtility.InstantiatePrefab(rockAsset);
                    rock.name = $"Rock_Obstacle_{r}";
                    rock.transform.SetParent(obstacleRoot.transform);
                    rock.transform.position = rockPos[r];
                    rock.transform.rotation = Quaternion.Euler(0, r * 72f, 0);
                    rock.transform.localScale = Vector3.one * 2.2f;

                    foreach (var rend in rock.GetComponentsInChildren<Renderer>())
                    {
                        var mats = rend.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            if (mats[m] != null && mats[m].name.ToLower().Contains("grass")) mats[m] = matMoss;
                            else mats[m] = matBoulder;
                        }
                        rend.sharedMaterials = mats;
                    }
                }
            }

            // 8. Setup Karakter Pemadam (Player Preview)
            var playerRoot = new GameObject("Player_Preview");
            playerRoot.transform.SetParent(rootEnv.transform);

            var workerAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/Characters/character-worker.fbx");
            if (workerAsset != null)
            {
                var worker = (GameObject)PrefabUtility.InstantiatePrefab(workerAsset);
                worker.name = "Firefighter_Player";
                worker.transform.SetParent(playerRoot.transform);
                worker.transform.position = new Vector3(5.5f, 0.05f, 12f); // Dekat kanal & jembatan tengah
                worker.transform.rotation = Quaternion.Euler(0, 90, 0);
                worker.transform.localScale = Vector3.one * 1.6f;
            }

            // 9. Setup Perimeter / Tebing Pembatas Sekeliling Peta
            var borderRoot = new GameObject("Perimeter_Borders");
            borderRoot.transform.SetParent(rootEnv.transform);

            var cliffAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/cliff_block_stone.fbx");
            if (cliffAsset != null)
            {
                // Sisi Selatan & Utara
                for (int x = -1; x <= GridWidth + 1; x += 2)
                {
                    SpawnCliff(cliffAsset, borderRoot.transform, new Vector3(x * CellSize, 0f, -2f), borderMat);
                    SpawnCliff(cliffAsset, borderRoot.transform, new Vector3(x * CellSize, 0f, GridHeight * CellSize), borderMat);
                }
                // Sisi Timur
                for (int z = 0; z < GridHeight; z += 2)
                {
                    SpawnCliff(cliffAsset, borderRoot.transform, new Vector3(GridWidth * CellSize, 0f, z * CellSize), borderMat);
                }
            }

            // 10. Setup Camera & Directional Lighting
            SetupCameraAndLighting();

            // Mark scene dirty so user can save
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log("<color=green>[Api di Bawah Tanah] Environment Prototype successfully generated!</color>");
        }

        private static void SpawnAnimal(string path, string name, Vector3 pos, Transform parent, float scale = 1.2f, float yaw = 0f, string controllerPath = null, string speciesName = "Rusa")
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset != null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                instance.name = name;
                instance.transform.SetParent(parent);
                instance.transform.position = pos;
                instance.transform.localScale = Vector3.one * scale;
                instance.transform.rotation = Quaternion.Euler(0, yaw != 0f ? yaw : Random.Range(0, 360), 0);

                // Add Animator & Assign Controller
                var anim = instance.GetComponent<Animator>();
                if (anim == null) anim = instance.AddComponent<Animator>();
                if (!string.IsNullOrEmpty(controllerPath))
                {
                    var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
                    if (ctrl != null) anim.runtimeAnimatorController = ctrl;
                }

                // Add WildlifeAgent Component
                var agent = instance.GetComponent<ApiDiBawahTanah.Wildlife.WildlifeAgent>();
                if (agent == null) agent = instance.AddComponent<ApiDiBawahTanah.Wildlife.WildlifeAgent>();
                var so = new SerializedObject(agent);
                var prop = so.FindProperty("speciesName");
                if (prop != null) prop.stringValue = speciesName;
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
            // Main Camera setup (Isometric-style top down)
            var camObj = Camera.main != null ? Camera.main.gameObject : GameObject.Find("Main Camera");
            if (camObj != null)
            {
                camObj.transform.position = new Vector3(24f, 34f, -4f);
                camObj.transform.rotation = Quaternion.Euler(54f, 0f, 0f);

                var cam = camObj.GetComponent<Camera>();
                if (cam != null)
                {
                    cam.fieldOfView = 56f;
                    cam.backgroundColor = new Color(0.18f, 0.16f, 0.14f);
                }
            }

            // Align SceneView camera
            var sv = SceneView.lastActiveSceneView;
            if (sv != null)
            {
                sv.pivot = new Vector3(24f, 2f, 24f);
                sv.rotation = Quaternion.Euler(54f, -25f, 0f);
                sv.size = 28f;
                sv.Repaint();
            }

            // Directional Light setup (Suasana kemarau lahan gambut Indonesia)
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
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
                dirLight.color = new Color(1f, 0.92f, 0.78f); // Warm sunlight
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
                    mat.SetFloat("_Surface", 1); // Transparent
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
