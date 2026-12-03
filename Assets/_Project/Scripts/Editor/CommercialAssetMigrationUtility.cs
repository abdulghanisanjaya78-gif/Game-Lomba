using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ApiDiBawahTanah.Editor
{
    /// <summary>
    /// Builds URP Prefabs for all custom Blender static props and migrates
    /// SampleScene & MainMenu off Oode studios / Meadow Forest Props / Printables / PolyPizza.
    /// </summary>
    public static class CommercialAssetMigrationUtility
    {
        private const string ModelsDir = "Assets/_Project/Models/Props/";
        private const string PrefabsDir = "Assets/_Project/Prefabs/Props/";
        private const string MatsDir = "Assets/_Project/Data/Props/";

        private static readonly Dictionary<string, string> LegacyFileToNewName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Oode studios
            { "Bridge", "Bridge_Gambut" },
            { "Dead tree 001", "DeadTree_01" },
            { "Dead tree 002", "DeadTree_02" },
            { "Dead tree 003", "DeadTree_03" },
            { "Dead tree 004", "DeadTree_04" },
            { "Rock 001", "PeatRock_001" },
            { "Rock 004", "PeatRock_004" },
            { "Rock 005", "PeatRock_005" },
            { "Rock 006", "PeatRock_006" },
            { "Rock 007", "PeatRock_007" },
            { "Rock 008", "PeatRock_008" },
            { "Rock 009", "PeatRock_009" },
            { "Rock 010", "PeatRock_010" },
            // Meadow Forest Props
            { "NF_Struct_Watchtower_01", "Posko_Watchtower" },
            { "NF_Struct_Tent_01", "Posko_Tent" },
            { "NF_Prop_WoodenCart_01", "Posko_WoodenCart" },
            { "NF_Prop_WoodenSign_01", "Posko_WoodenSign" },
            { "NF_Prop_WoodenBox_01", "Posko_WoodenBox" },
            { "NF_Prop_Barrel_01", "Posko_Barrel_01" },
            { "NF_Prop_Barrel_02", "Posko_Barrel_02" },
            { "NF_Prop_Branch_01", "Forest_Branch_01" },
            { "NF_Prop_Branch_03", "Forest_Branch_03" },
            { "NF_Prop_TreeStump_02", "Forest_TreeStump_02" },
            { "NF_Prop_Stump_01", "Forest_Stump_01" },
            { "NF_Prop_Stump_02", "Forest_Stump_02" },
            { "NF_Prop_Stump_03", "Forest_Stump_03" },
            { "NF_Prop_Stump_04", "Forest_Stump_04" },
            { "NF_Prop_Rock_07", "Forest_Rock_07" },
            { "NF_Prop_Rock_12", "Forest_Rock_12" },
            { "NF_Prop_Rock_15", "Forest_Rock_15" },
            { "NF_Prop_Rock_17", "Forest_Rock_17" },
            { "NF_Prop_Rock_19", "Forest_Rock_19" },
        };

        [MenuItem("Api di Bawah Tanah/Release/Run Full Commercial Asset Migration")]
        public static void RunFullMigration()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("[CommercialMigration] Exit Play Mode first.");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            var matMap = BuildPropMaterials();
            var prefabMap = BuildPropPrefabs(matMap);

            // Rebuild K9 CC0 Husky + custom Blender Gear
            DogReplacementUtility.BuildGermanShepherdK9();

            // Migrate both scenes
            string prevScene = SceneManager.GetActiveScene().path;
            MigrateScene("Assets/Scenes/MainMenu.unity", prefabMap, matMap);
            MigrateScene("Assets/Scenes/SampleScene.unity", prefabMap, matMap);

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            RuntimeAssetRegistryBuilder.RebuildRegistryAsset();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            AuditRemainingLegacyReferences();
        }

        private static Dictionary<string, Material> BuildPropMaterials()
        {
            Directory.CreateDirectory(MatsDir);
            var map = new Dictionary<string, Material>();

            // Bridge
            map["Mat_Bridge_Plank"] = UpsertMat("Mat_Bridge_Plank", new Color(0.48f, 0.31f, 0.17f), 0f, 0.18f);
            map["Mat_Bridge_DarkWood"] = UpsertMat("Mat_Bridge_DarkWood", new Color(0.28f, 0.17f, 0.09f), 0f, 0.14f);
            map["Mat_Bridge_Rope"] = UpsertMat("Mat_Bridge_Rope", new Color(0.72f, 0.58f, 0.36f), 0f, 0.10f);
            map["Mat_Bridge_Iron"] = UpsertMat("Mat_Bridge_Iron", new Color(0.20f, 0.21f, 0.23f), 0.70f, 0.55f);

            // Posko Damkar
            map["Mat_Posko_WoodPlank"] = UpsertMat("Mat_Posko_WoodPlank", new Color(0.55f, 0.36f, 0.19f), 0f, 0.18f);
            map["Mat_Posko_WoodDark"] = UpsertMat("Mat_Posko_WoodDark", new Color(0.30f, 0.18f, 0.10f), 0f, 0.14f);
            map["Mat_Posko_WoodLight"] = UpsertMat("Mat_Posko_WoodLight", new Color(0.72f, 0.54f, 0.32f), 0f, 0.22f);
            map["Mat_Posko_SirapRoof"] = UpsertMat("Mat_Posko_SirapRoof", new Color(0.36f, 0.19f, 0.12f), 0f, 0.12f);
            map["Mat_Posko_DamkarRed"] = UpsertMat("Mat_Posko_DamkarRed", new Color(0.82f, 0.22f, 0.12f), 0f, 0.35f);
            map["Mat_Posko_TentCream"] = UpsertMat("Mat_Posko_TentCream", new Color(0.86f, 0.80f, 0.66f), 0f, 0.15f);
            map["Mat_Posko_Iron"] = UpsertMat("Mat_Posko_Iron", new Color(0.20f, 0.22f, 0.24f), 0.72f, 0.58f);
            map["Mat_Posko_Burlap"] = UpsertMat("Mat_Posko_Burlap", new Color(0.66f, 0.55f, 0.38f), 0f, 0.08f);

            // Alam Gambut
            map["Mat_Alam_Deadwood"] = UpsertMat("Mat_Alam_Deadwood", new Color(0.32f, 0.25f, 0.20f), 0f, 0.10f);
            map["Mat_Alam_Charred"] = UpsertMat("Mat_Alam_Charred", new Color(0.16f, 0.13f, 0.12f), 0f, 0.08f);
            map["Mat_Alam_Bark"] = UpsertMat("Mat_Alam_Bark", new Color(0.36f, 0.24f, 0.15f), 0f, 0.12f);
            map["Mat_Alam_Heartwood"] = UpsertMat("Mat_Alam_Heartwood", new Color(0.64f, 0.46f, 0.28f), 0f, 0.20f);
            map["Mat_Alam_RockDark"] = UpsertMat("Mat_Alam_RockDark", new Color(0.34f, 0.33f, 0.31f), 0f, 0.08f);
            map["Mat_Alam_RockLight"] = UpsertMat("Mat_Alam_RockLight", new Color(0.48f, 0.45f, 0.41f), 0f, 0.10f);
            map["Mat_Alam_Moss"] = UpsertMat("Mat_Alam_Moss", new Color(0.28f, 0.39f, 0.18f), 0f, 0.12f);

            return map;
        }

        private static Material UpsertMat(string name, Color col, float metallic, float smoothness)
        {
            string path = MatsDir + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }
            mat.SetColor("_BaseColor", col);
            mat.SetColor("_Color", col);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Dictionary<string, GameObject> BuildPropPrefabs(Dictionary<string, Material> matMap)
        {
            Directory.CreateDirectory(PrefabsDir);
            var map = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

            var uniqueNames = new HashSet<string>(LegacyFileToNewName.Values, StringComparer.OrdinalIgnoreCase);
            foreach (string propName in uniqueNames)
            {
                string fbxPath = ModelsDir + propName + ".fbx";
                var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (imp != null)
                {
                    bool ch = false;
                    if (imp.weldVertices) { imp.weldVertices = false; ch = true; }
                    if (imp.importNormals != ModelImporterNormals.Calculate) { imp.importNormals = ModelImporterNormals.Calculate; ch = true; }
                    if (imp.normalCalculationMode != ModelImporterNormalCalculationMode.Unweighted) { imp.normalCalculationMode = ModelImporterNormalCalculationMode.Unweighted; ch = true; }
                    if (imp.normalSmoothingAngle > 0.01f) { imp.normalSmoothingAngle = 0f; ch = true; }
                    if (imp.animationType != ModelImporterAnimationType.None) { imp.animationType = ModelImporterAnimationType.None; ch = true; }
                    if (ch) imp.SaveAndReimport();
                }

                var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbxAsset == null)
                {
                    Debug.LogError("[CommercialMigration] Missing FBX: " + fbxPath);
                    continue;
                }

                string prefabPath = PrefabsDir + propName + ".prefab";
                var root = new GameObject(propName);
                try
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, root.transform);
                    inst.name = propName + "_Mesh";
                    inst.transform.localPosition = Vector3.zero;
                    inst.transform.localRotation = Quaternion.identity;
                    inst.transform.localScale = Vector3.one;

                    ApplyMaterials(inst, matMap);

                    // Add appropriate colliders
                    if (propName == "Bridge_Gambut")
                    {
                        var deckCol = root.AddComponent<BoxCollider>();
                        deckCol.center = new Vector3(0f, 0.57f, 0f);
                        deckCol.size = new Vector3(2.68f, 0.16f, 6.24f);
                    }
                    else if (!propName.StartsWith("Forest_Branch"))
                    {
                        var mf = inst.GetComponentInChildren<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null)
                        {
                            var col = root.AddComponent<BoxCollider>();
                            var b = mf.sharedMesh.bounds;
                            // Shrink watchtower & tree trunk colliders to footprint for clean navigation
                            if (propName == "Posko_Watchtower")
                            {
                                col.center = new Vector3(0f, 2.0f, 0f);
                                col.size = new Vector3(4.1f, 4.0f, 4.1f);
                            }
                            else if (propName.StartsWith("DeadTree_0") && propName != "DeadTree_04")
                            {
                                col.center = new Vector3(0f, b.size.y * 0.4f, 0f);
                                col.size = new Vector3(0.85f, b.size.y * 0.8f, 0.85f);
                            }
                            else
                            {
                                col.center = inst.transform.TransformPoint(b.center);
                                col.size = new Vector3(
                                    Mathf.Abs(b.size.x),
                                    Mathf.Abs(b.size.y),
                                    Mathf.Abs(b.size.z));
                            }
                        }
                    }

                    var saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    map[propName] = saved;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }

            Debug.Log($"[CommercialMigration] Built {map.Count} custom Blender prop prefabs.");
            return map;
        }

        private static void MigrateScene(string scenePath, Dictionary<string, GameObject> prefabMap, Dictionary<string, Material> matMap)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int replacedPrefabs = 0;
            int replacedMeshes = 0;

            // 1. Collect all PrefabInstance roots referencing Oode studios or Meadow Forest Props
            var allTransforms = new List<Transform>();
            foreach (var rootGo in scene.GetRootGameObjects())
            {
                foreach (var tr in rootGo.GetComponentsInChildren<Transform>(true))
                {
                    allTransforms.Add(tr);
                }
            }

            var handledRoots = new HashSet<GameObject>();
            foreach (var tr in allTransforms)
            {
                if (tr == null) continue;
                var go = tr.gameObject;
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(go)) continue;

                string srcPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                if (!IsLegacyThirdPartyPath(srcPath)) continue;

                string baseName = Path.GetFileNameWithoutExtension(srcPath);
                if (!LegacyFileToNewName.TryGetValue(baseName, out string newName) || !prefabMap.TryGetValue(newName, out var newPrefab))
                {
                    Debug.LogWarning($"[CommercialMigration] Unmapped legacy prefab in {scene.name}: {srcPath}");
                    continue;
                }

                Transform parent = go.transform.parent;
                int siblingIndex = go.transform.GetSiblingIndex();
                Vector3 localPos = go.transform.localPosition;
                Quaternion localRot = go.transform.localRotation;
                Vector3 localScale = go.transform.localScale;
                string origName = go.name;
                int layer = go.layer;
                string tag = go.tag;
                StaticEditorFlags staticFlags = GameObjectUtility.GetStaticEditorFlags(go);
                bool active = go.activeSelf;

                // Preserve whether old instance had colliders disabled/absent (e.g. MainMenu diorama)
                bool hadCollider = go.GetComponentInChildren<Collider>(true) != null;

                var replacement = (GameObject)PrefabUtility.InstantiatePrefab(newPrefab, parent);
                replacement.name = origName;
                replacement.transform.SetSiblingIndex(siblingIndex);
                replacement.transform.localPosition = localPos;
                replacement.transform.localRotation = localRot;
                replacement.transform.localScale = localScale;
                replacement.layer = layer;
                replacement.tag = tag;
                replacement.SetActive(active);
                GameObjectUtility.SetStaticEditorFlags(replacement, staticFlags);

                if (!hadCollider)
                {
                    foreach (var c in replacement.GetComponentsInChildren<Collider>(true))
                    {
                        UnityEngine.Object.DestroyImmediate(c);
                    }
                }

                handledRoots.Add(go);
                UnityEngine.Object.DestroyImmediate(go);
                replacedPrefabs++;
            }

            // 2. Replace any loose unpacked MeshFilter / MeshCollider / MeshRenderer referencing legacy meshes
            foreach (var rootGo in scene.GetRootGameObjects())
            {
                foreach (var mf in rootGo.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    string mPath = AssetDatabase.GetAssetPath(mf.sharedMesh);
                    if (!IsLegacyThirdPartyPath(mPath)) continue;

                    string baseName = Path.GetFileNameWithoutExtension(mPath);
                    if (!LegacyFileToNewName.TryGetValue(baseName, out string newName)) continue;

                    var newFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + newName + ".fbx");
                    if (newFbx == null) continue;
                    var newMf = newFbx.GetComponentInChildren<MeshFilter>();
                    if (newMf != null && newMf.sharedMesh != null)
                    {
                        mf.sharedMesh = newMf.sharedMesh;
                        var mr = mf.GetComponent<MeshRenderer>();
                        if (mr != null && newFbx.GetComponentInChildren<MeshRenderer>() is MeshRenderer srcMr)
                        {
                            mr.sharedMaterials = RemapMaterials(srcMr.sharedMaterials, matMap);
                        }
                        var mc = mf.GetComponent<MeshCollider>();
                        if (mc != null) mc.sharedMesh = newMf.sharedMesh;
                        EditorUtility.SetDirty(mf.gameObject);
                        replacedMeshes++;
                    }
                }

                // Clean gimersia.png plaque in MainMenu if present
                foreach (var img in rootGo.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                {
                    if (img != null && img.sprite != null)
                    {
                        string sp = AssetDatabase.GetAssetPath(img.sprite);
                        if (sp.EndsWith("gimersia.png", StringComparison.OrdinalIgnoreCase))
                        {
                            img.sprite = null;
                            img.gameObject.SetActive(false);
                        }
                    }
                }

                // Sync in-scene Credits_Content text with updated commercial credits
                foreach (var tmp in rootGo.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (tmp != null && tmp.gameObject.name == "Credits_Content")
                    {
                        tmp.text =
                            "<b>API DI BAWAH TANAH</b> — Gimersia Inspire 2026 (Tema: Melestarikan)\n" +
                            "<b>100% Bebas AI Generatif & 100% Aset Free Commercial (Tim / CC0 / CC BY)</b>\n\n" +
                            "• <b>Model 3D Orisinal Tim (Blender):</b> Rumah Adat Kalimantan, Nozzle, Pohon Gambut, Sekop, Parit, Jembatan, Menara & Tenda Posko, Pohon Mati, Bebatuan, & Gear K-9\n" +
                            "• <b>Karakter, Alam & UI (CC0):</b> Nature Kit, Mini Characters, UI Pack & Borders — Kenney (kenney.nl)\n" +
                            "• <b>Satwa Liar & Anjing K-9 (CC0):</b> Ultimate Animated Animal Pack (Husky, Stag, Deer, Fox) — Quaternius (quaternius.com)\n" +
                            "• <b>Tekstur & Ikon (Tim / CC0 / CC BY):</b> Poly Haven PBR (CC0), Ikon Alat & Stamina (Tim), Game-icons.net (Delapouite & Lorc, CC BY 3.0), Twemoji (CC BY 4.0)\n" +
                            "• <b>Musik BGM (OpenGameArt CC0):</b> Sunset Plains (Yoiyami), Opening Theme (nene), Determined to Fly (OwlishMedia), Victory Theme (cynicmusic), Eye of the Storm (Joth)\n" +
                            "• <b>Audio & SFX (100% CC0):</b> OpenGameArt (PagDev, Ylmir, themightyglider, rubberduck, TyberiusGames, Dog Barking Mono), Wikimedia Commons (jackthemurray, Jidanni), & Kenney Audio (CC0)";
                        EditorUtility.SetDirty(tmp);
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[CommercialMigration] Scene {scene.name}: replacedPrefabs={replacedPrefabs}, replacedLooseMeshes={replacedMeshes}");
        }

        [MenuItem("Api di Bawah Tanah/Release/Audit Legacy References")]
        public static void AuditRemainingLegacyReferences()
        {
            string[] forbiddenPrefixes = {
                "Assets/ThirdParty/Printables",
                "Assets/ThirdParty/Oode studios",
                "Assets/ThirdParty/Meadow Forest Props",
                "Assets/ThirdParty/PolyPizza",
                "Assets/ThirdParty/SimpleNaturePack",
                "Assets/gimersia.png"
            };

            string[] scanTargets = {
                "Assets/Scenes/MainMenu.unity",
                "Assets/Scenes/SampleScene.unity",
                "Assets/_Project/Prefabs/DogCompanion.prefab",
                "Assets/_Project/Animations/DogAnimatorController.controller",
                "Assets/_Project/Data/RuntimeAssetRegistry.asset"
            };

            int issues = 0;
            foreach (string t in scanTargets)
            {
                string[] deps = AssetDatabase.GetDependencies(t, true);
                foreach (string d in deps)
                {
                    foreach (string pref in forbiddenPrefixes)
                    {
                        if (d.StartsWith(pref, StringComparison.OrdinalIgnoreCase))
                        {
                            Debug.LogError($"[AuditLegacy] STILL REFERENCED: {t} -> {d}");
                            issues++;
                        }
                    }
                }
            }
            Debug.Log($"[AuditLegacy] Audit finished. Remaining legacy references = {issues}");
        }

        private static bool IsLegacyThirdPartyPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return path.StartsWith("Assets/ThirdParty/Oode studios", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("Assets/ThirdParty/Meadow Forest Props", StringComparison.OrdinalIgnoreCase);
        }

        private static Material[] RemapMaterials(Material[] srcMats, Dictionary<string, Material> matMap)
        {
            var res = new Material[srcMats.Length];
            for (int i = 0; i < srcMats.Length; i++)
            {
                if (srcMats[i] != null)
                {
                    string key = srcMats[i].name.Replace(" (Instance)", "");
                    if (matMap.TryGetValue(key, out var m)) { res[i] = m; continue; }
                }
                res[i] = srcMats[i];
            }
            return res;
        }

        private static void ApplyMaterials(GameObject root, Dictionary<string, Material> matMap)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = RemapMaterials(r.sharedMaterials, matMap);
            }
        }
    }
}
