using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace ApiDiBawahTanah.Editor
{
    /// <summary>
    /// Builds Opsi 1 (Contextual Peatland Eco-Border) around the 32x32 playable grid (0m..62m):
    /// - Uses cohesive existing peatland materials (Mat_TropicalCanopy*, Mat_SwampBoulder, Mat_SwampMoss, Mat_TropicalBark*)
    ///   so there are zero pastel-mint Kenney artifacts.
    /// - Clustered, staggered organic rocks/logs/ferns (not a rigid 1-file dotted line) + multi-species outer forest.
    /// - Keeps South camera foreground low-profile (rocks, logs, moss tufts) so camera view is unobstructed.
    /// - Extends river North & South into horizon fog + wide outer peat skirt + 4 clean perimeter BoxColliders.
    /// </summary>
    public static class OuterBorderBuilder
    {
        private const string ContainerName = "Outer_Contextual_Border";
        private const float CellSize = 2.0f;

        private class PaletteMats
        {
            public Material[] canopies;
            public Material barkDark;
            public Material barkMed;
            public Material woodInner;
            public Material swampBoulder;
            public Material swampMoss;
            public Material charred;
            public Material wiltedCanopy;
            public Material charredStone;
            public Material outerPeat;
            public Material water;
            public Material lily;
        }

        [MenuItem("Api di Bawah Tanah/Environment/Build Contextual Outer Borders (Opsi 1)")]
        public static void BuildContextualOuterBorders()
        {
            var envRoot = GameObject.Find("--- ENVIRONMENT ---");
            if (envRoot == null)
            {
                Debug.LogError("[OuterBorderBuilder] Could not find '--- ENVIRONMENT ---' root in active scene.");
                return;
            }

            Undo.SetCurrentGroupName("Build Contextual Outer Borders (Opsi 1)");
            int undoGroup = Undo.GetCurrentGroup();

            CleanupPreviousOuterObjects(envRoot.transform);

            var borderRoot = new GameObject(ContainerName);
            borderRoot.transform.SetParent(envRoot.transform);
            Undo.RegisterCreatedObjectUndo(borderRoot, "Create Outer_Contextual_Border");

            // Load 100% CC0 & team models
            var peatTreeAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Pohon_Gambut_LowPoly.fbx");
            var treeOak = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_oak.fbx");
            var treeFat = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_fat.fbx");
            var treeDetailed = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_detailed.fbx");
            var treePlateau = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_plateau.fbx");
            var treeThinDark = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/tree_thin_dark.fbx");

            var rockTallA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_tallA.fbx");
            var rockTallB = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_tallB.fbx");
            var rockLargeA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_largeA.fbx");
            var rockLargeB = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_largeB.fbx");
            var logLarge = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/log_large.fbx");
            var stumpOld = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/stump_old.fbx");
            var grassLarge = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/grass_large.fbx");
            var fenceSimple = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/fence_simple.fbx");
            var lilyPadAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/lily_large.fbx");

            var mats = new PaletteMats
            {
                canopies = LoadValidMats(
                    "Assets/_Project/Data/Mat_TropicalCanopyBright.mat",
                    "Assets/_Project/Data/Mat_TropicalCanopyMed.mat",
                    "Assets/_Project/Data/Mat_TropicalCanopyDark.mat"
                ),
                barkDark = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_TropicalBarkDark.mat"),
                barkMed = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_TropicalBarkMed.mat"),
                woodInner = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_House_Planks.mat"),
                swampBoulder = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SwampBoulder.mat"),
                swampMoss = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SwampMoss.mat"),
                charred = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_CharredPeat.mat"),
                wiltedCanopy = GetOrCreateSimpleMat("Assets/_Project/Data/Mat_WiltedFringeCanopy.mat", new Color(0.28f, 0.24f, 0.14f)),
                charredStone = GetOrCreateSimpleMat("Assets/_Project/Data/Mat_CharredStone.mat", new Color(0.22f, 0.20f, 0.19f)),
                outerPeat = GetOrCreateSimpleMat("Assets/_Project/Data/Mat_OuterPeatSkirt.mat", new Color(0.16f, 0.24f, 0.11f)),
                water = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_CanalWater.mat"),
                lily = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_LilyPad.mat")
            };

            if (mats.swampBoulder == null) mats.swampBoulder = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_BorderCliff.mat");
            if (mats.swampMoss == null) mats.swampMoss = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SanctuaryGround.mat");
            if (mats.barkDark == null) mats.barkDark = mats.charred;
            if (mats.barkMed == null) mats.barkMed = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_BridgeWood.mat");

            var greenTreePool = new List<GameObject>();
            if (treeOak != null) greenTreePool.Add(treeOak);
            if (treeFat != null) greenTreePool.Add(treeFat);
            if (treeDetailed != null) greenTreePool.Add(treeDetailed);
            if (treePlateau != null) greenTreePool.Add(treePlateau);

            var lowRockPool = new List<GameObject>();
            if (rockLargeA != null) lowRockPool.Add(rockLargeA);
            if (rockLargeB != null) lowRockPool.Add(rockLargeB);

            var tallRockPool = new List<GameObject>();
            if (rockTallA != null) tallRockPool.Add(rockTallA);
            if (rockTallB != null) tallRockPool.Add(rockTallB);

            var rng = new System.Random(2026);

            BuildOuterHorizonSkirt(borderRoot.transform, mats);
            BuildDecorativeRiverExtensions(borderRoot.transform, mats, grassLarge, lilyPadAsset, lowRockPool, logLarge, rng);
            BuildClosePerimeterRing(borderRoot.transform, lowRockPool, tallRockPool, logLarge, stumpOld, grassLarge, fenceSimple, mats, rng);
            BuildOrganicOuterForest(borderRoot.transform, peatTreeAsset, greenTreePool, treeThinDark, mats, rng);
            BuildBoundaryColliders(borderRoot.transform);

            EditorUtility.SetDirty(borderRoot);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();
            Undo.CollapseUndoOperations(undoGroup);

            Debug.Log("<color=green>[OuterBorderBuilder] Opsi 1 (Contextual Peatland Eco-Border) built with cohesive peatland palette!</color>");
        }

        private static Material[] LoadValidMats(params string[] paths)
        {
            var list = new List<Material>();
            foreach (var p in paths)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m != null) list.Add(m);
            }
            return list.ToArray();
        }

        private static void CleanupPreviousOuterObjects(Transform envRoot)
        {
            var existing = envRoot.Find(ContainerName);
            if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

            var perim = envRoot.Find("Perimeter_Borders");
            if (perim != null)
            {
                for (int i = perim.childCount - 1; i >= 0; i--)
                    Undo.DestroyObjectImmediate(perim.GetChild(i).gameObject);
            }

            var fs = envRoot.Find("Forest_Sanctuary");
            if (fs != null)
            {
                for (int i = fs.childCount - 1; i >= 0; i--)
                {
                    var child = fs.GetChild(i);
                    Vector3 p = child.position;
                    bool isInsidePlayable = (p.x >= -0.4f && p.x <= 62.4f && p.z >= -0.4f && p.z <= 62.4f);
                    if (!isInsidePlayable) Undo.DestroyObjectImmediate(child.gameObject);
                }
            }

            var gg = envRoot.Find("Ground_Grid");
            if (gg != null)
            {
                for (int i = gg.childCount - 1; i >= 0; i--)
                {
                    var child = gg.GetChild(i);
                    if (child.name.Contains("Subsurface_Peat_Slab ("))
                    {
                        Undo.DestroyObjectImmediate(child.gameObject);
                    }
                }
            }
        }

        private static void BuildOuterHorizonSkirt(Transform parent, PaletteMats mats)
        {
            var skirtRoot = new GameObject("Horizon_Peat_Skirt");
            skirtRoot.transform.SetParent(parent);

            Material lushFloor = mats.outerPeat;
            Material burntFloor = mats.charred != null ? mats.charred : mats.outerPeat;

            // Ground_Grid top is +0.06, River_Water top is -0.05 -> skirt top at -0.03 sits seamlessly against bank tiles!
            CreateSkirtSlab(skirtRoot.transform, "Skirt_West", new Vector3(-31f, -0.09f, 31f), new Vector3(60f, 0.12f, 184f), lushFloor);
            CreateSkirtSlab(skirtRoot.transform, "Skirt_East_South", new Vector3(93f, -0.09f, -15f), new Vector3(60f, 0.12f, 92f), lushFloor);
            CreateSkirtSlab(skirtRoot.transform, "Skirt_East_North", new Vector3(93f, -0.09f, 77f), new Vector3(60f, 0.12f, 92f), burntFloor);

            // North split around river channel x=25..31
            CreateSkirtSlab(skirtRoot.transform, "Skirt_North_West", new Vector3(12.0f, -0.09f, 93f), new Vector3(26f, 0.12f, 60f), lushFloor);
            CreateSkirtSlab(skirtRoot.transform, "Skirt_North_East", new Vector3(47.0f, -0.09f, 93f), new Vector3(32f, 0.12f, 60f), burntFloor);

            // South split around river channel x=21..27
            CreateSkirtSlab(skirtRoot.transform, "Skirt_South_West", new Vector3(10.0f, -0.09f, -31f), new Vector3(22f, 0.12f, 60f), lushFloor);
            CreateSkirtSlab(skirtRoot.transform, "Skirt_South_East", new Vector3(45.0f, -0.09f, -31f), new Vector3(36f, 0.12f, 60f), lushFloor);

            // Deep riverbed floor under decorative river extensions so depth shader renders cleanly
            CreateSkirtSlab(skirtRoot.transform, "Riverbed_North_Ext", new Vector3(28f, -0.60f, 93f), new Vector3(14f, 1.0f, 60f), burntFloor);
            CreateSkirtSlab(skirtRoot.transform, "Riverbed_South_Ext", new Vector3(24f, -0.60f, -31f), new Vector3(14f, 1.0f, 60f), burntFloor);
        }

        private static void CreateSkirtSlab(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = name;
            slab.transform.SetParent(parent);
            slab.transform.position = pos;
            slab.transform.localScale = scale;
            var col = slab.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            var r = slab.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private static void BuildDecorativeRiverExtensions(
            Transform parent, PaletteMats mats, GameObject grassAsset, GameObject lilyAsset,
            List<GameObject> lowRocks, GameObject logAsset, System.Random rng)
        {
            var riverExtRoot = new GameObject("Decorative_River_Extensions");
            riverExtRoot.transform.SetParent(parent);

            // North exit (grid z=31 has x=13,14,15 -> world x=26,28,30)
            for (int dz = 1; dz <= 16; dz++)
            {
                int gridZ = 31 + dz;
                int shift = Mathf.RoundToInt(Mathf.Sin(dz * 0.42f) * 1.1f);
                for (int dx = 0; dx < 3; dx++)
                {
                    int gx = 13 + dx + shift;
                    SpawnDecorWaterTile(riverExtRoot.transform, $"River_Ext_N_{gx}_{gridZ}", gx * CellSize, gridZ * CellSize, mats.water);
                }

                if (dz % 2 == 0)
                {
                    float leftX = (12 + shift) * CellSize - 0.25f;
                    float rightX = (16 + shift) * CellSize + 0.25f;
                    SpawnStyledProp(grassAsset, riverExtRoot.transform, new Vector3(leftX, -0.02f, gridZ * CellSize), (float)rng.NextDouble() * 360f, 2.5f, mats, rng, false);
                    SpawnStyledProp(grassAsset, riverExtRoot.transform, new Vector3(rightX, -0.02f, gridZ * CellSize), (float)rng.NextDouble() * 360f, 2.5f, mats, rng, false);
                }
                if (lilyAsset != null && dz <= 11 && dz % 3 == 1)
                {
                    float lx = (14 + shift + (float)(rng.NextDouble() - 0.5) * 1.4f) * CellSize;
                    var lp = SpawnStyledProp(lilyAsset, riverExtRoot.transform, new Vector3(lx, -0.04f, gridZ * CellSize), (float)rng.NextDouble() * 360f, 1.45f, mats, rng, false);
                    ForceSingleMat(lp, mats.lily);
                }
            }

            // South exit (grid z=0 has x=11,12,13 -> world x=22,24,26)
            for (int dz = 1; dz <= 14; dz++)
            {
                int gridZ = -dz;
                int shift = Mathf.RoundToInt(Mathf.Sin(dz * 0.38f) * 0.9f);
                for (int dx = 0; dx < 3; dx++)
                {
                    int gx = 11 + dx + shift;
                    SpawnDecorWaterTile(riverExtRoot.transform, $"River_Ext_S_{gx}_{gridZ}", gx * CellSize, gridZ * CellSize, mats.water);
                }

                if (dz % 2 == 1)
                {
                    float leftX = (10 + shift) * CellSize - 0.25f;
                    float rightX = (14 + shift) * CellSize + 0.25f;
                    SpawnStyledProp(grassAsset, riverExtRoot.transform, new Vector3(leftX, -0.02f, gridZ * CellSize), (float)rng.NextDouble() * 360f, 2.5f, mats, rng, false);
                    SpawnStyledProp(grassAsset, riverExtRoot.transform, new Vector3(rightX, -0.02f, gridZ * CellSize), (float)rng.NextDouble() * 360f, 2.5f, mats, rng, false);
                }
                if (lilyAsset != null && dz <= 9 && dz % 2 == 0)
                {
                    float lx = (12 + shift + (float)(rng.NextDouble() - 0.5) * 1.2f) * CellSize;
                    var lp = SpawnStyledProp(lilyAsset, riverExtRoot.transform, new Vector3(lx, -0.04f, gridZ * CellSize), (float)rng.NextDouble() * 360f, 1.45f, mats, rng, false);
                    ForceSingleMat(lp, mats.lily);
                }
            }

            // Natural riverside bank boulders framing river mouths
            if (lowRocks.Count > 0)
            {
                SpawnStyledProp(lowRocks[0], riverExtRoot.transform, new Vector3(20.1f, -0.05f, -1.7f), 25f, 2.3f, mats, rng, false);
                SpawnStyledProp(lowRocks[lowRocks.Count - 1], riverExtRoot.transform, new Vector3(27.9f, -0.05f, -1.7f), 140f, 2.3f, mats, rng, false);
            }
            if (logAsset != null)
            {
                SpawnStyledProp(logAsset, riverExtRoot.transform, new Vector3(24.0f, -0.03f, 63.4f), 8f, 2.1f, mats, rng, false);
            }
        }

        private static void SpawnDecorWaterTile(Transform parent, string name, float worldX, float worldZ, Material waterMat)
        {
            var waterTile = GameObject.CreatePrimitive(PrimitiveType.Cube);
            waterTile.name = name;
            waterTile.transform.SetParent(parent);
            waterTile.transform.position = new Vector3(worldX, -0.15f, worldZ);
            waterTile.transform.localScale = new Vector3(CellSize * 1.02f, 0.2f, CellSize * 1.02f);
            var col = waterTile.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            var rend = waterTile.GetComponent<Renderer>();
            if (rend != null && waterMat != null) rend.sharedMaterial = waterMat;
        }

        private static void BuildClosePerimeterRing(
            Transform parent, List<GameObject> lowRocks, List<GameObject> tallRocks,
            GameObject logAsset, GameObject stumpAsset, GameObject grassAsset, GameObject fenceAsset,
            PaletteMats mats, System.Random rng)
        {
            var ringRoot = new GameObject("Ring1_Close_Perimeter");
            ringRoot.transform.SetParent(parent);

            // 1. SOUTH EDGE (Camera Foreground -> strictly low organic rock clusters, fallen logs, ferns!)
            for (float x = -1.5f; x <= 63.5f; x += 2.7f)
            {
                if (x >= 20.2f && x <= 27.8f) continue;

                // Cluster 1-2 low boulders staggered in depth (-1.6m .. -3.2m) so it doesn't look like a dotted ruler line
                float cx = x + (float)(rng.NextDouble() - 0.5) * 0.9f;
                float cz = -1.75f - (float)rng.NextDouble() * 1.25f;
                float yaw = (float)rng.NextDouble() * 360f;

                int roll = rng.Next(100);
                if (roll < 55 && lowRocks.Count > 0)
                {
                    SpawnStyledProp(lowRocks[rng.Next(lowRocks.Count)], ringRoot.transform, new Vector3(cx, -0.06f, cz), yaw, 2.0f + (float)rng.NextDouble() * 1.1f, mats, rng, false);
                    if (rng.NextDouble() < 0.55)
                    {
                        SpawnStyledProp(lowRocks[rng.Next(lowRocks.Count)], ringRoot.transform, new Vector3(cx + 0.9f, -0.08f, cz - 0.7f), yaw + 75f, 1.5f + (float)rng.NextDouble() * 0.8f, mats, rng, false);
                    }
                }
                else if (roll < 82 && logAsset != null)
                {
                    SpawnStyledProp(logAsset, ringRoot.transform, new Vector3(cx, -0.04f, cz), yaw, 2.0f + (float)rng.NextDouble() * 0.6f, mats, rng, false);
                }
                else if (stumpAsset != null)
                {
                    SpawnStyledProp(stumpAsset, ringRoot.transform, new Vector3(cx, -0.04f, cz), yaw, 2.2f + (float)rng.NextDouble() * 0.6f, mats, rng, false);
                }

                if (grassAsset != null && rng.NextDouble() < 0.8)
                {
                    SpawnStyledProp(grassAsset, ringRoot.transform, new Vector3(cx + (float)(rng.NextDouble() - 0.5) * 1.1f, -0.04f, cz + 0.55f), (float)rng.NextDouble() * 360f, 2.4f + (float)rng.NextDouble() * 0.8f, mats, rng, false);
                }
            }

            // 2. WEST EDGE: Clustered mossy boulders, logs & ferns
            for (float z = -1.0f; z <= 63.0f; z += 2.8f)
            {
                float cx = -1.8f - (float)rng.NextDouble() * 1.3f;
                float cz = z + (float)(rng.NextDouble() - 0.5) * 0.9f;
                var pool = (rng.NextDouble() < 0.45 && tallRocks.Count > 0) ? tallRocks : lowRocks;
                if (pool.Count > 0)
                {
                    SpawnStyledProp(pool[rng.Next(pool.Count)], ringRoot.transform, new Vector3(cx, -0.06f, cz), (float)rng.NextDouble() * 360f, 1.85f + (float)rng.NextDouble() * 0.95f, mats, rng, false);
                    if (rng.NextDouble() < 0.45 && lowRocks.Count > 0)
                        SpawnStyledProp(lowRocks[rng.Next(lowRocks.Count)], ringRoot.transform, new Vector3(cx - 0.9f, -0.07f, cz + 0.7f), (float)rng.NextDouble() * 360f, 1.6f, mats, rng, false);
                }
                if (grassAsset != null && rng.NextDouble() < 0.75)
                {
                    SpawnStyledProp(grassAsset, ringRoot.transform, new Vector3(cx + 0.75f, -0.04f, cz), (float)rng.NextDouble() * 360f, 2.5f, mats, rng, false);
                }
            }

            // 3. NORTH EDGE: West Sanctuary mossy rocks vs East Burnt Zone charred boulders/logs/stumps
            for (float x = -1.5f; x <= 63.5f; x += 2.75f)
            {
                if (x >= 24.2f && x <= 31.8f) continue;

                float cx = x + (float)(rng.NextDouble() - 0.5) * 0.9f;
                float cz = 63.85f + (float)rng.NextDouble() * 1.35f;
                bool isBurntSide = x > 33f;

                if (isBurntSide && rng.NextDouble() < 0.42 && stumpAsset != null)
                {
                    SpawnStyledProp(stumpAsset, ringRoot.transform, new Vector3(cx, -0.04f, cz), (float)rng.NextDouble() * 360f, 2.3f, mats, rng, true);
                }
                else if (isBurntSide && rng.NextDouble() < 0.68 && logAsset != null)
                {
                    SpawnStyledProp(logAsset, ringRoot.transform, new Vector3(cx, -0.04f, cz), (float)rng.NextDouble() * 360f, 2.15f, mats, rng, true);
                }
                else
                {
                    var pool = (rng.NextDouble() < 0.5 && tallRocks.Count > 0) ? tallRocks : lowRocks;
                    if (pool.Count > 0)
                    {
                        SpawnStyledProp(pool[rng.Next(pool.Count)], ringRoot.transform, new Vector3(cx, -0.06f, cz), (float)rng.NextDouble() * 360f, 1.9f + (float)rng.NextDouble() * 1.0f, mats, rng, isBurntSide);
                    }
                }
                if (!isBurntSide && grassAsset != null && rng.NextDouble() < 0.7)
                {
                    SpawnStyledProp(grassAsset, ringRoot.transform, new Vector3(cx, -0.04f, cz - 0.7f), (float)rng.NextDouble() * 360f, 2.5f, mats, rng, false);
                }
            }

            // 4. EAST EDGE: South half behind Village (wooden fence + moss tufts), North half behind Burnt Zone (charred boulders/logs)
            for (float z = 0f; z <= 62.5f; z += 2.35f)
            {
                bool isVillageSide = z <= 28.5f;
                if (isVillageSide && fenceAsset != null)
                {
                    SpawnStyledProp(fenceAsset, ringRoot.transform, new Vector3(63.45f, 0.02f, z), 90f + (float)(rng.NextDouble() - 0.5) * 5f, 2.0f, mats, rng, false);
                    if (grassAsset != null && rng.NextDouble() < 0.65)
                        SpawnStyledProp(grassAsset, ringRoot.transform, new Vector3(64.5f, -0.04f, z), (float)rng.NextDouble() * 360f, 2.4f, mats, rng, false);
                }
                else
                {
                    float cx = 63.85f + (float)rng.NextDouble() * 1.2f;
                    float cz = z + (float)(rng.NextDouble() - 0.5) * 0.9f;
                    var pool = (rng.NextDouble() < 0.5 && tallRocks.Count > 0) ? tallRocks : lowRocks;
                    if (pool.Count > 0)
                    {
                        SpawnStyledProp(pool[rng.Next(pool.Count)], ringRoot.transform, new Vector3(cx, -0.06f, cz), (float)rng.NextDouble() * 360f, 1.95f + (float)rng.NextDouble() * 0.9f, mats, rng, true);
                    }
                }
            }
        }

        private static void BuildOrganicOuterForest(
            Transform parent, GameObject peatTreeAsset, List<GameObject> greenTreePool,
            GameObject deadTreeAsset, PaletteMats mats, System.Random rng)
        {
            var forestRoot = new GameObject("Ring2_Organic_Outer_Forest");
            forestRoot.transform.SetParent(parent);

            var placed = new List<Vector2>();
            const float minSpacing = 4.2f;

            for (int attempt = 0; attempt < 1150; attempt++)
            {
                float wx = -26f + (float)rng.NextDouble() * 114f;
                float wz = -10f + (float)rng.NextDouble() * 98f;

                if (wx > -3.8f && wx < 65.8f && wz > -3.8f && wz < 65.8f) continue;
                if (wz > 62f && wx > 22.5f && wx < 33.5f) continue;
                if (wz < 0f && wx > 18.5f && wx < 29.5f) continue;
                // Keep South foreground clear for camera visibility
                if (wz < 0f && wx > -5f && wx < 67f) continue;

                Vector2 cand = new Vector2(wx, wz);
                bool tooClose = false;
                for (int i = 0; i < placed.Count; i++)
                {
                    if ((placed[i] - cand).sqrMagnitude < minSpacing * minSpacing)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;
                placed.Add(cand);

                bool isBurntFringe = (wx > 34f && wz > 30f);

                if (isBurntFringe)
                {
                    if (rng.NextDouble() < 0.72 && deadTreeAsset != null)
                    {
                        float s = 3.2f + (float)rng.NextDouble() * 1.4f;
                        SpawnStyledProp(deadTreeAsset, forestRoot.transform, new Vector3(wx, -0.05f, wz), (float)rng.NextDouble() * 360f, s, mats, rng, true);
                    }
                    else if (peatTreeAsset != null)
                    {
                        float s = 0.70f + (float)rng.NextDouble() * 0.35f;
                        var pt = SpawnZUpPeatTree(peatTreeAsset, forestRoot.transform, new Vector3(wx, -0.03f, wz), (float)rng.NextDouble() * 360f, s);
                        ApplyCohesivePaletteMaterials(pt, mats, rng, true);
                    }
                }
                else
                {
                    if (rng.NextDouble() < 0.38 && peatTreeAsset != null)
                    {
                        float s = 0.74f + (float)rng.NextDouble() * 0.34f;
                        SpawnZUpPeatTree(peatTreeAsset, forestRoot.transform, new Vector3(wx, -0.03f, wz), (float)rng.NextDouble() * 360f, s);
                    }
                    else if (greenTreePool.Count > 0)
                    {
                        var prefab = greenTreePool[rng.Next(greenTreePool.Count)];
                        float s = 3.2f + (float)rng.NextDouble() * 1.35f;
                        SpawnStyledProp(prefab, forestRoot.transform, new Vector3(wx, -0.05f, wz), (float)rng.NextDouble() * 360f, s, mats, rng, false);
                    }
                }
            }
        }

        private static void BuildBoundaryColliders(Transform parent)
        {
            var wallsRoot = new GameObject("Playable_Boundary_Walls");
            wallsRoot.transform.SetParent(parent);

            CreateBoundaryWall(wallsRoot.transform, "Wall_West", new Vector3(-1.35f, 1.5f, 31f), new Vector3(0.8f, 4f, 66f));
            CreateBoundaryWall(wallsRoot.transform, "Wall_East", new Vector3(63.35f, 1.5f, 31f), new Vector3(0.8f, 4f, 66f));
            CreateBoundaryWall(wallsRoot.transform, "Wall_South", new Vector3(31f, 1.5f, -1.35f), new Vector3(66f, 4f, 0.8f));
            CreateBoundaryWall(wallsRoot.transform, "Wall_North", new Vector3(31f, 1.5f, 63.35f), new Vector3(66f, 4f, 0.8f));
        }

        private static void CreateBoundaryWall(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(parent);
            wall.transform.position = pos;
            var bc = wall.AddComponent<BoxCollider>();
            bc.size = size;
            bc.isTrigger = false;
        }

        private static GameObject SpawnStyledProp(
            GameObject prefab, Transform parent, Vector3 pos, float yaw, float scale,
            PaletteMats mats, System.Random rng, bool charredOverride)
        {
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;

            ApplyCohesivePaletteMaterials(go, mats, rng, charredOverride);
            return go;
        }

        private static void ApplyCohesivePaletteMaterials(GameObject go, PaletteMats mats, System.Random rng, bool charredOverride)
        {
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
                    string slotName = shared[i] != null ? shared[i].name.ToLower() : "";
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

        private static void ForceSingleMat(GameObject go, Material mat)
        {
            if (go == null || mat == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
            }
        }

        private static GameObject SpawnZUpPeatTree(GameObject prefab, Transform parent, Vector3 pos, float yaw, float scale)
        {
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            return go;
        }

        private static Material GetOrCreateSimpleMat(string path, Color col)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.color = col;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
