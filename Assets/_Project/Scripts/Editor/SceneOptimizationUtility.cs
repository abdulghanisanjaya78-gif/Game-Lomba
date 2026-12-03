using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ApiDiBawahTanah.EditorTools
{
    public static class SceneOptimizationUtility
    {
        private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";

        [MenuItem("Api di Bawah Tanah/Release/Optimize Scene Batching & Shadows")]
        public static void OptimizeSampleScene()
        {
            Scene active = EditorSceneManager.GetActiveScene();
            if (!string.Equals(active.path, SampleScenePath, StringComparison.OrdinalIgnoreCase))
            {
                active = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);
            }

            int staticMarked = 0;
            int shadowsOff = 0;
            int shadowsKept = 0;

            var envRoot = GameObject.Find("--- ENVIRONMENT ---");
            if (envRoot != null)
            {
                OptimizeEnvironmentHierarchy(envRoot.transform, ref staticMarked);
            }

            var renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;

                if (ShouldDisableShadowCasting(r))
                {
                    if (r.shadowCastingMode != ShadowCastingMode.Off)
                    {
                        Undo.RecordObject(r, "Disable Decorative Shadow Casting");
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        EditorUtility.SetDirty(r);
                        shadowsOff++;
                    }
                }
                else if (r.shadowCastingMode != ShadowCastingMode.Off)
                {
                    shadowsKept++;
                }
            }

            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);

            Debug.Log($"[SceneOptimizationUtility] SampleScene optimized: BatchingStatic added={staticMarked}, ShadowsOff={shadowsOff}, ShadowsKept={shadowsKept}");
        }

        private static void OptimizeEnvironmentHierarchy(Transform envRoot, ref int staticMarked)
        {
            for (int i = 0; i < envRoot.childCount; i++)
            {
                Transform child = envRoot.GetChild(i);
                if (child == null) continue;

                string n = child.name;
                if (n == "Ground_Grid"
                    || n == "Forest_Sanctuary"
                    || n == "Wildlife_Sanctuary"
                    || n == "Indonesian_Flagpole"
                    || n == "Rain_Particle_System")
                {
                    // Animated at runtime (subsidence, tree burn/fall, AI movement, weather)
                    continue;
                }

                if (n == "Outer_Contextual_Border")
                {
                    OptimizeOuterBorder(child, ref staticMarked);
                    continue;
                }

                if (n == "Village_Area")
                {
                    OptimizeVillageArea(child, ref staticMarked);
                    continue;
                }

                MarkSubtreeBatchingStatic(child, ref staticMarked);
            }
        }

        private static void OptimizeOuterBorder(Transform borderRoot, ref int staticMarked)
        {
            for (int i = 0; i < borderRoot.childCount; i++)
            {
                Transform child = borderRoot.GetChild(i);
                if (child == null) continue;

                if (child.name == "Ring2_Organic_Outer_Forest")
                {
                    // Swayed at runtime by OuterAtmosphereVFX
                    continue;
                }

                if (child.name == "Ring1_Close_Perimeter")
                {
                    for (int c = 0; c < child.childCount; c++)
                    {
                        Transform prop = child.GetChild(c);
                        if (prop == null) continue;
                        string lower = prop.name.ToLowerInvariant();
                        // OuterAtmosphereVFX sways & swaps materials on grass/fence/log/stump
                        if (lower.Contains("grass") || lower.Contains("fence") || lower.Contains("log") || lower.Contains("stump"))
                            continue;
                        MarkSubtreeBatchingStatic(prop, ref staticMarked);
                    }
                    continue;
                }

                // Horizon_Peat_Skirt, Decorative_River_Extensions, Perimeter_Colliders, etc.
                MarkSubtreeBatchingStatic(child, ref staticMarked);
            }
        }

        private static void OptimizeVillageArea(Transform villageRoot, ref int staticMarked)
        {
            for (int i = 0; i < villageRoot.childCount; i++)
            {
                Transform child = villageRoot.GetChild(i);
                if (child == null) continue;

                // VillageFenceFireVFX tilts/sinks & scorches fences when village burns
                if (child.name == "Village_Perimeter_Fence") continue;

                MarkSubtreeBatchingStatic(child, ref staticMarked);
            }
        }

        private static void MarkSubtreeBatchingStatic(Transform root, ref int staticMarked)
        {
            var stack = new System.Collections.Generic.Stack<Transform>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                Transform t = stack.Pop();
                if (t == null) continue;
                GameObject go = t.gameObject;

                if (go.GetComponent<Animator>() != null
                    || go.GetComponent<ParticleSystem>() != null
                    || go.GetComponent<Light>() != null
                    || go.GetComponent<Camera>() != null)
                {
                    continue;
                }

                var flags = GameObjectUtility.GetStaticEditorFlags(go);
                if ((flags & StaticEditorFlags.BatchingStatic) == 0)
                {
                    Undo.RecordObject(go, "Mark BatchingStatic");
                    GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.BatchingStatic);
                    EditorUtility.SetDirty(go);
                    staticMarked++;
                }

                for (int i = 0; i < t.childCount; i++)
                {
                    stack.Push(t.GetChild(i));
                }
            }
        }

        private static bool ShouldDisableShadowCasting(Renderer r)
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                return true;

            string path = GetHierarchyPath(r.transform);

            if (path.Contains("/Ground_Grid/")
                || path.Contains("/Serpentine_River/")
                || path.Contains("/Burnt_Peat_Zones/")
                || path.Contains("/Perimeter_Borders/")
                || path.Contains("/Outer_Contextual_Border/")
                || path.Contains("/Rain_Particle_System/")
                || path.Contains("/CrackDecals")
                || path.Contains("/GroundIndicator"))
            {
                return true;
            }

            if (path.Contains("/Firefighter_Player/")
                || path.Contains("/K9_")
                || path.Contains("/Dog_")
                || path.Contains("/Wildlife_Sanctuary/"))
            {
                return false;
            }

            if (path.Contains("/Forest_Sanctuary/")
                || path.Contains("/Wooden_Bridges/"))
            {
                // Keep tree trunks/canopies & bridges casting shadows, drop tiny tufts/ferns
                string lower = r.gameObject.name.ToLowerInvariant();
                if (lower.Contains("grass") || lower.Contains("flower") || lower.Contains("mushroom") || lower.Contains("reed") || lower.Contains("lily") || lower.Contains("pebble"))
                    return true;
                return r.bounds.size.y < 0.75f;
            }

            if (path.Contains("/Cozy_Pumpkin_Farm/")
                || path.Contains("/Village_Area/"))
            {
                // Keep buildings, watchtower, tent, market stalls, well, fences, lamp posts casting shadows; drop tiny ground clutter
                return r.bounds.size.y < 0.85f && r.bounds.size.x < 1.5f && r.bounds.size.z < 1.5f;
            }

            return false;
        }

        private static string GetHierarchyPath(Transform t)
        {
            var sb = new System.Text.StringBuilder(128);
            while (t != null)
            {
                sb.Insert(0, t.name);
                sb.Insert(0, '/');
                t = t.parent;
            }
            return sb.ToString();
        }
    }
}
