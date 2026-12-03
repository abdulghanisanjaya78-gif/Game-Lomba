using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ApiDiBawahTanah.Editor
{
    /// <summary>
    /// Replaces the companion mesh/rig in DogCompanion.prefab with the CC0
    /// rigged & animated Quaternius Husky plus original Blender K9 Damkar tactical gear.
    /// </summary>
    public static class DogReplacementUtility
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/DogCompanion.prefab";
        private const string ControllerPath = "Assets/_Project/Animations/DogAnimatorController.controller";
        private const string HuskyFbxPath = "Assets/ThirdParty/Quaternius/Animals/Husky.fbx";
        private const string GearDir = "Assets/_Project/Models/K9Gear/";
        private const string MatDir = "Assets/_Project/Data/K9/";

        [MenuItem("Api di Bawah Tanah/Companion/Build CC0 Husky K9")]
        public static void BuildGermanShepherdK9()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("[DogReplacementUtility] Exit Play Mode before rebuilding DogCompanion.");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. Configure FBX importer for Generic Rig + Looping Clips
            ConfigureHuskyModelImporter();

            var huskyAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HuskyFbxPath);
            if (huskyAsset == null)
            {
                Debug.LogError("[DogReplacementUtility] Missing Husky.fbx at " + HuskyFbxPath);
                return;
            }

            // 2. Build persistent URP Lit Materials
            var matMap = BuildUrpMaterials();

            // 3. Rewire DogAnimatorController states to Husky CC0 clips
            RewireAnimatorController();

            // 4. Rebuild DogCompanion.prefab cleanly
            var prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var toRemove = new List<GameObject>();
                foreach (Transform child in prefabRoot.transform)
                {
                    string n = child.name;
                    if (n == "Dog_Visual" || n == "AnimalArmature" || n == "Fox" || n.StartsWith("GermanShepherd") || n.StartsWith("Husky"))
                    {
                        toRemove.Add(child.gameObject);
                    }
                }
                foreach (var go in toRemove) Object.DestroyImmediate(go);

                var rootAnim = prefabRoot.GetComponent<Animator>();
                if (rootAnim != null) Object.DestroyImmediate(rootAnim);

                prefabRoot.transform.localScale = Vector3.one;

                var modelGo = (GameObject)PrefabUtility.InstantiatePrefab(huskyAsset, prefabRoot.transform);
                modelGo.name = "Husky_K9_Model";
                modelGo.transform.localPosition = Vector3.zero;
                modelGo.transform.localRotation = Quaternion.identity;
                modelGo.transform.localScale = Vector3.one;

                ApplyUrpMaterials(modelGo, matMap);

                // Ensure nose (+Z forward in Dog_Companion local space)
                var headTr = FindDeepChild(modelGo.transform, "Head");
                var tailTr = FindDeepChild(modelGo.transform, "Tail1");
                if (headTr != null && tailTr != null)
                {
                    Vector3 headLocal = prefabRoot.transform.InverseTransformPoint(headTr.position);
                    Vector3 tailLocal = prefabRoot.transform.InverseTransformPoint(tailTr.position);
                    if (headLocal.z < tailLocal.z)
                    {
                        modelGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    }
                }

                // Normalize height to ~0.96m with paws at Y=0
                var combined = ComputeBounds(modelGo);
                float curHeight = Mathf.Max(0.01f, combined.size.y);
                float targetHeight = 0.96f;
                float normScale = targetHeight / curHeight;
                modelGo.transform.localScale = Vector3.one * normScale;

                combined = ComputeBounds(modelGo);
                float minYInPrefab = prefabRoot.transform.InverseTransformPoint(combined.min).y;
                modelGo.transform.localPosition = new Vector3(0f, -minYInPrefab, 0f);

                // Attach custom Blender K9 Vest, Backpack, Radio, Flashlight (Torso2) & Collar (Neck2)
                AttachK9GearProps(prefabRoot.transform, modelGo.transform, matMap);

                // Configure Animator directly on Husky_K9_Model
                var anim = modelGo.GetComponent<Animator>();
                if (anim == null) anim = modelGo.AddComponent<Animator>();
                anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
                Avatar avatar = LoadAvatarFromFbx(HuskyFbxPath);
                if (avatar != null) anim.avatar = avatar;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                // Bind DogCompanion.dogAnimator serialized reference
                var dogComp = prefabRoot.GetComponent<ApiDiBawahTanah.Companion.DogCompanion>();
                if (dogComp != null)
                {
                    var so = new SerializedObject(dogComp);
                    var animProp = so.FindProperty("dogAnimator");
                    if (animProp != null) animProp.objectReferenceValue = anim;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                // Adjust Colliders to match Husky K9 footprint
                var box = prefabRoot.GetComponent<BoxCollider>();
                if (box != null)
                {
                    box.center = new Vector3(0f, 0.42f, 0.04f);
                    box.size = new Vector3(0.38f, 0.84f, 1.05f);
                }
                var cap = prefabRoot.GetComponent<CapsuleCollider>();
                if (cap != null)
                {
                    cap.center = new Vector3(0f, 0.42f, 0f);
                    cap.radius = 0.34f;
                    cap.height = 0.86f;
                }

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
                var finalB = ComputeBounds(prefabRoot);
                Debug.Log($"[DogReplacementUtility] Rebuilt CC0 Husky K9! FinalPrefabSize={finalB.size:F2}, Controller={(anim.runtimeAnimatorController != null)}, Avatar={(anim.avatar != null)}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            AssetDatabase.SaveAssets();
        }

        private static void ConfigureHuskyModelImporter()
        {
            var importer = AssetImporter.GetAtPath(HuskyFbxPath) as ModelImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.animationType != ModelImporterAnimationType.Generic)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                changed = true;
            }
            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                changed = true;
            }
            // Preserve crisp flat-shaded low-poly facets matching Quaternius CC0 style
            if (importer.weldVertices)
            {
                importer.weldVertices = false;
                changed = true;
            }
            if (importer.importNormals != ModelImporterNormals.Calculate)
            {
                importer.importNormals = ModelImporterNormals.Calculate;
                changed = true;
            }
            if (importer.normalCalculationMode != ModelImporterNormalCalculationMode.Unweighted)
            {
                importer.normalCalculationMode = ModelImporterNormalCalculationMode.Unweighted;
                changed = true;
            }
            if (importer.normalSmoothingAngle > 0.01f)
            {
                importer.normalSmoothingAngle = 0f;
                changed = true;
            }

            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }
            if (clips != null && clips.Length > 0)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    string nl = clips[i].name.ToLowerInvariant();
                    if (nl.Contains("idle") || nl.Contains("walk") || nl.Contains("gallop") || nl.Contains("attack") || nl.Contains("run"))
                    {
                        if (!clips[i].loopTime)
                        {
                            clips[i].loopTime = true;
                            changed = true;
                        }
                    }
                }
                importer.clipAnimations = clips;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static void RewireAnimatorController()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (ctrl == null)
            {
                Debug.LogError("[DogReplacementUtility] Missing AnimatorController at " + ControllerPath);
                return;
            }

            AnimationClip clipIdle = null, clipWalk = null, clipGallop = null, clipAttack = null;
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(HuskyFbxPath))
            {
                if (obj is AnimationClip ac && !ac.name.StartsWith("__preview"))
                {
                    string n = ac.name.ToLowerInvariant();
                    if (n.EndsWith("|idle") || n == "idle") clipIdle = ac;
                    else if (n.EndsWith("|walk") || n == "walk") clipWalk = ac;
                    else if (n.EndsWith("|gallop") || n == "gallop") clipGallop = ac;
                    else if (n.EndsWith("|attack") || n == "attack") clipAttack = ac;
                }
            }

            var sm = ctrl.layers[0].stateMachine;
            foreach (var childState in sm.states)
            {
                string sn = childState.state.name;
                if (sn == "Idle" && clipIdle != null) childState.state.motion = clipIdle;
                else if (sn == "Walk" && clipWalk != null) childState.state.motion = clipWalk;
                else if (sn == "Gallop" && clipGallop != null) childState.state.motion = clipGallop;
                else if (sn == "Bark" && clipAttack != null) childState.state.motion = clipAttack;
            }

            EditorUtility.SetDirty(ctrl);
        }

        private static void AttachK9GearProps(Transform prefabRoot, Transform modelGo, Dictionary<string, Material> matMap)
        {
            // Skinned K9 gear baked directly inside GermanShepherd.fbx stays locked across all animations.
            string[] embeddedGear = { "K9_Tactical_Backpack", "K9_Radio_Transponder", "K9_Shoulder_Flashlight", "K9_Collar" };
            bool allEmbedded = true;
            foreach (var gearName in embeddedGear)
            {
                var tr = FindDeepChild(modelGo, gearName);
                if (tr == null)
                {
                    allEmbedded = false;
                    continue;
                }
                foreach (var r in tr.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            if (allEmbedded)
            {
                Debug.Log("[DogReplacementUtility] Using skinned K9 gear baked inside GermanShepherd.fbx (zero floating gaps).");
                return;
            }

            var torso2 = FindDeepChild(modelGo, "Torso2");
            var neck2 = FindDeepChild(modelGo, "Neck2");
            if (torso2 == null || neck2 == null)
            {
                Debug.LogWarning("[DogReplacementUtility] Could not find Torso2 or Neck2 bone for K9 gear.");
                return;
            }

            var modelBounds = ComputeBounds(modelGo.gameObject);
            float heightScale = modelBounds.size.y / 2.92f;
            Vector3 tPosWorld = torso2.position;
            Vector3 nPosWorld = neck2.position;

            // 0. Attach custom Blender K9 Damkar Tactical Vest snugly over Torso2 ribcage
            var vestGo = SpawnGearPieceAndReturn(
                GearDir + "K9_Vest.fbx", "K9_Tactical_Vest_Mesh", torso2,
                new Vector3(tPosWorld.x, tPosWorld.y + 0.03f, tPosWorld.z + 0.02f),
                Quaternion.Euler(0f, 180f, 0f),
                new Vector3(0.68f, 0.72f, 0.74f),
                matMap
            );
            var vr = vestGo != null ? vestGo.GetComponentInChildren<Renderer>() : null;
            Bounds vestB = vr != null ? vr.bounds : modelBounds;
            var vestMeshTr = vr != null ? vr.transform : null;

            // Measure exact mid-flank surface X of the fitted vest
            float flankRightX = vestB.center.x + vestB.extents.x * 0.92f;
            float flankLeftX = vestB.center.x - vestB.extents.x * 0.92f;
            float flankY = vestB.center.y;
            float flankZ = vestB.center.z;
            if (vestMeshTr != null && vestMeshTr.TryGetComponent<SkinnedMeshRenderer>(out var vestSmr) && vestSmr != null)
            {
                var baked = new Mesh();
                vestSmr.BakeMesh(baked);
                float maxRx = float.MinValue, minLx = float.MaxValue;
                foreach (var v in baked.vertices)
                {
                    Vector3 wp = vestMeshTr.TransformPoint(v);
                    if (Mathf.Abs(wp.y - flankY) < 0.045f && Mathf.Abs(wp.z - flankZ) < 0.06f)
                    {
                        if (wp.x > maxRx) maxRx = wp.x;
                        if (wp.x < minLx) minLx = wp.x;
                    }
                }
                Object.DestroyImmediate(baked);
                if (maxRx > vestB.center.x) flankRightX = maxRx;
                if (minLx < vestB.center.x) flankLeftX = minLx;
            }

            // 1. Compact K9 Tactical Backpack resting flush on top of fitted vest spine
            SpawnGearPiece(
                GearDir + "K9_Backpack.fbx", "K9_Tactical_Backpack", torso2,
                new Vector3(vestB.center.x, vestB.max.y + 0.005f, vestB.center.z - 0.02f),
                Quaternion.Euler(0f, 180f, 0f),
                Vector3.one * 0.45f,
                matMap
            );

            // 2. Compact K9 Radio Transponder flush on Right (+X) vest flank
            var radioAsset = AssetDatabase.LoadAssetAtPath<GameObject>(GearDir + "K9_Radio.fbx");
            Quaternion radioBaseRot = radioAsset != null ? radioAsset.transform.localRotation : Quaternion.identity;
            SpawnGearPiece(
                GearDir + "K9_Radio.fbx", "K9_Radio_Transponder", torso2,
                new Vector3(flankRightX + 0.01f, flankY - 0.01f, flankZ),
                Quaternion.Euler(0f, -90f, 0f) * radioBaseRot,
                Vector3.one * 0.42f,
                matMap
            );

            // 3. Compact K9 Tactical Flashlight flush on Left (-X) vest flank pointing forward (+Z)
            SpawnGearPiece(
                GearDir + "K9_Flashlight.fbx", "K9_Shoulder_Flashlight", torso2,
                new Vector3(flankLeftX - 0.01f, flankY + 0.01f, flankZ + 0.02f),
                Quaternion.Euler(0f, -90f, 0f),
                Vector3.one * 0.40f,
                matMap
            );

            // 4. Shrinkwrapped K9 Collar hugging Neck2 snugly
            var collarAsset = AssetDatabase.LoadAssetAtPath<GameObject>(GearDir + "K9_Collar.fbx");
            Quaternion collarBaseRot = collarAsset != null ? collarAsset.transform.localRotation : Quaternion.identity;
            SpawnGearPiece(
                GearDir + "K9_Collar.fbx", "K9_Collar", neck2,
                new Vector3(nPosWorld.x, nPosWorld.y - 0.05f, nPosWorld.z + 0.02f),
                Quaternion.Euler(45f, 180f, 0f) * collarBaseRot,
                Vector3.one * 0.56f,
                matMap
            );
        }

        private static GameObject SpawnGearPieceAndReturn(
            string assetPath,
            string objName,
            Transform boneParent,
            Vector3 worldPos,
            Quaternion worldRot,
            Vector3 worldScale,
            Dictionary<string, Material> matMap)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (asset == null)
            {
                Debug.LogWarning("[DogReplacementUtility] Missing K9 gear FBX: " + assetPath);
                return null;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.name = objName;
            go.transform.SetPositionAndRotation(worldPos, worldRot);
            go.transform.localScale = worldScale;
            ApplyUrpMaterials(go, matMap);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            go.transform.SetParent(boneParent, true);
            return go;
        }

        private static void SpawnGearPiece(
            string assetPath,
            string objName,
            Transform boneParent,
            Vector3 worldPos,
            Quaternion worldRot,
            Vector3 worldScale,
            Dictionary<string, Material> matMap)
        {
            SpawnGearPieceAndReturn(assetPath, objName, boneParent, worldPos, worldRot, worldScale, matMap);
        }

        private static Dictionary<string, Material> BuildUrpMaterials()
        {
            Directory.CreateDirectory(MatDir);
            var map = new Dictionary<string, Material>();

            // Quaternius Husky CC0 materials (warm charcoal-brown saddle, silver-tan fur, cream chest, dark nose/eyes)
            map["Husky_CoatDark"] = GetOrCreateUrpMat("Mat_Husky_CoatDark", new Color(0.16f, 0.14f, 0.13f), 0f, 0.16f);
            map["Husky_CoatGrey"] = GetOrCreateUrpMat("Mat_Husky_CoatGrey", new Color(0.58f, 0.44f, 0.28f), 0f, 0.18f);
            map["Husky_WhiteFur"] = GetOrCreateUrpMat("Mat_Husky_WhiteFur", new Color(0.92f, 0.90f, 0.86f), 0f, 0.18f);
            map["Husky_InnerEar"] = GetOrCreateUrpMat("Mat_Husky_InnerEar", new Color(0.52f, 0.32f, 0.24f), 0f, 0.16f);
            map["Husky_NoseAndEyes"] = GetOrCreateUrpMat("Mat_Husky_NoseAndEyes", new Color(0.05f, 0.05f, 0.05f), 0f, 0.65f);

            map["GSD_TanFur"] = map["Husky_CoatGrey"];
            map["GSD_BlackSaddle"] = map["Husky_CoatDark"];
            map["GSD_NoseAndEyes"] = map["Husky_NoseAndEyes"];
            map["GSD_InnerEar"] = map["Husky_InnerEar"];

            map["K9_Vest_Charcoal"] = GetOrCreateUrpMat("Mat_K9_Vest_Charcoal", new Color(0.10f, 0.11f, 0.13f), 0.05f, 0.34f);
            map["K9_Vest_Reflective"] = GetOrCreateUrpMat("Mat_K9_Vest_Reflective", new Color(1.00f, 0.74f, 0.06f), 0f, 0.58f, new Color(0.65f, 0.44f, 0.02f));
            map["K9_Vest_Patch"] = GetOrCreateUrpMat("Mat_K9_Vest_Patch", new Color(0.82f, 0.20f, 0.12f), 0f, 0.45f);

            map["K9_Collar_Strap"] = GetOrCreateUrpMat("Mat_K9_Collar_Strap", new Color(0.11f, 0.11f, 0.13f), 0f, 0.35f);
            map["K9_Collar_Buckle"] = GetOrCreateUrpMat("Mat_K9_Collar_Buckle", new Color(0.95f, 0.72f, 0.15f), 0.75f, 0.72f);
            map["K9_Flashlight_Body"] = GetOrCreateUrpMat("Mat_K9_Flashlight_Body", new Color(0.13f, 0.14f, 0.16f), 0.3f, 0.50f);
            map["K9_Flashlight_Lens"] = GetOrCreateUrpMat("Mat_K9_Flashlight_Lens", new Color(1.0f, 0.96f, 0.80f), 0f, 0.8f, new Color(1.0f, 0.90f, 0.60f));

            map["Brown"] = GetOrCreateUrpMat("Mat_K9_Pack_Roll", new Color(0.45f, 0.34f, 0.20f), 0f, 0.25f);
            map["Green"] = GetOrCreateUrpMat("Mat_K9_Pack_Olive", new Color(0.24f, 0.29f, 0.17f), 0f, 0.25f);
            map["LightGreen"] = GetOrCreateUrpMat("Mat_K9_Pack_OliveLight", new Color(0.32f, 0.37f, 0.23f), 0f, 0.25f);
            map["Gold"] = map["K9_Collar_Buckle"];
            map["Black"] = GetOrCreateUrpMat("Mat_K9_Radio_Black", new Color(0.11f, 0.12f, 0.14f), 0.1f, 0.40f);
            map["DarkGrey"] = GetOrCreateUrpMat("Mat_K9_Radio_DarkGrey", new Color(0.22f, 0.24f, 0.26f), 0.1f, 0.35f);
            map["LightGrey"] = GetOrCreateUrpMat("Mat_K9_Radio_Metal", new Color(0.75f, 0.77f, 0.80f), 0.75f, 0.72f);
            map["Red"] = map["K9_Vest_Patch"];

            return map;
        }

        private static Material GetOrCreateUrpMat(string fileName, Color color, float metallic, float smoothness, Color? emission = null)
        {
            string path = MatDir + fileName + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetColor("_Color", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ApplyUrpMaterials(GameObject root, Dictionary<string, Material> matMap)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string key = mats[i].name.Replace(" (Instance)", "");
                    if (matMap.TryGetValue(key, out var replacement))
                    {
                        mats[i] = replacement;
                        changed = true;
                    }
                    else
                    {
                        foreach (var kvp in matMap)
                        {
                            if (key.Contains(kvp.Key))
                            {
                                mats[i] = kvp.Value;
                                changed = true;
                                break;
                            }
                        }
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static Avatar LoadAvatarFromFbx(string fbxPath)
        {
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (obj is Avatar av) return av;
            }
            return null;
        }

        private static Transform FindDeepChild(Transform parent, string name)
        {
            if (parent.name == name) return parent;
            foreach (Transform c in parent)
            {
                var res = FindDeepChild(c, name);
                if (res != null) return res;
            }
            return null;
        }

        private static Bounds ComputeBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Bounds b = new Bounds(root.transform.position, Vector3.zero);
            bool has = false;
            foreach (var r in renderers)
            {
                if (!has)
                {
                    b = r.bounds;
                    has = true;
                }
                else
                {
                    b.Encapsulate(r.bounds);
                }
            }
            return b;
        }
    }
}
