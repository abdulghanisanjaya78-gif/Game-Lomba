using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace ApiDiBawahTanah.Editor
{
    /// <summary>
    /// Exports SampleScene environment geometry, URP materials, and textures into a self-contained
    /// Blender 5.2 project (.blend) plus universal .glb with preserved collections and coordinates.
    /// </summary>
    public static class MapBlenderExporter
    {
        private const string TargetScenePath = "Assets/Scenes/SampleScene.unity";
        private const string BlenderExePath = @"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe";

        [Serializable]
        private class ExportManifest
        {
            public string sceneName;
            public string binFile;
            public List<MaterialEntry> materials = new List<MaterialEntry>();
            public List<MeshEntry> meshes = new List<MeshEntry>();
            public List<ObjectEntry> objects = new List<ObjectEntry>();
            public List<LightEntry> lights = new List<LightEntry>();
        }

        [Serializable]
        private class MaterialEntry
        {
            public string name;
            public float[] baseColor = new float[4];
            public float[] emissionColor = new float[4];
            public float roughness = 0.7f;
            public float metallic = 0.0f;
            public float alpha = 1.0f;
            public bool isWater = false;
            public string textureFile = "";
        }

        [Serializable]
        private class SubmeshEntry
        {
            public int indexOffsetBytes;
            public int indexCount;
            public int materialIndex;
        }

        [Serializable]
        private class MeshEntry
        {
            public string name;
            public int vertexCount;
            public long posOffsetBytes;
            public long normOffsetBytes;
            public long uvOffsetBytes;
            public bool hasNormals;
            public bool hasUVs;
            public List<SubmeshEntry> submeshes = new List<SubmeshEntry>();
        }

        [Serializable]
        private class ObjectEntry
        {
            public string name;
            public string collection;
            public int meshIndex;
            public float[] matrix4x4 = new float[16];
            public int[] overrideMaterials = Array.Empty<int>();
        }

        [Serializable]
        private class LightEntry
        {
            public string name;
            public float[] matrix4x4 = new float[16];
            public float[] color = new float[3];
            public float intensity = 1f;
        }

        [MenuItem("Api di Bawah Tanah/Export Map ke Blender (.blend & .glb)")]
        public static void ExportMainMapMenu()
        {
            string outBlend = ExportSampleSceneToBlender(includeCharacters: false, runBlender: true);
            if (!string.IsNullOrEmpty(outBlend))
            {
                EditorUtility.RevealInFinder(outBlend);
            }
        }

        public static string ExportSampleSceneToBlender(bool includeCharacters = false, bool runBlender = true)
        {
            string prevScene = SceneManager.GetActiveScene().path;
            bool switchedScene = !string.Equals(prevScene, TargetScenePath, StringComparison.OrdinalIgnoreCase);

            try
            {
                if (switchedScene)
                {
                    EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
                }

                string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                string exportRoot = Path.Combine(projectRoot, "Exports", "Blender");
                string rawDir = Path.Combine(exportRoot, "raw");
                string texDir = Path.Combine(exportRoot, "textures");
                Directory.CreateDirectory(exportRoot);
                Directory.CreateDirectory(rawDir);
                Directory.CreateDirectory(texDir);

                var manifest = new ExportManifest { sceneName = "ApiDiBawahTanah_MainMap" };
                var matToIdx = new Dictionary<Material, int>();
                var texToFile = new Dictionary<Texture, string>();
                var meshToIdx = new Dictionary<Mesh, int>();

                string binPath = Path.Combine(rawDir, "meshes.bin");
                using (var bw = new BinaryWriter(File.Open(binPath, FileMode.Create, FileAccess.Write)))
                {
                    var roots = SceneManager.GetActiveScene().GetRootGameObjects();
                    foreach (var root in roots)
                    {
                        if (!includeCharacters && (root.name == "Firefighter_Player" || root.name == "Dog_Companion"))
                            continue;
                        if (root.name.Contains("Canvas") || root.name == "EventSystem" || root.name.StartsWith("--- AUDIO"))
                            continue;

                        // Directional lights
                        foreach (var lt in root.GetComponentsInChildren<Light>(true))
                        {
                            if (lt.type == LightType.Directional && lt.gameObject.activeInHierarchy)
                            {
                                Color c = lt.color.linear;
                                manifest.lights.Add(new LightEntry
                                {
                                    name = lt.gameObject.name,
                                    matrix4x4 = UnityToBlenderMatrix(lt.transform.localToWorldMatrix),
                                    color = new[] { c.r, c.g, c.b },
                                    intensity = lt.intensity
                                });
                            }
                        }

                        // Collect MeshFilters
                        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                        {
                            if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                            var mr = mf.GetComponent<MeshRenderer>();
                            if (mr == null || !mr.enabled) continue;

                            string collectionName = ResolveCollectionName(root, mf.transform);
                            int meshIdx = GetOrExportMesh(mf.sharedMesh, mr.sharedMaterials, meshToIdx, matToIdx, texToFile, texDir, manifest, bw);
                            if (meshIdx < 0) continue;

                            var overrideMats = new List<int>();
                            var sharedMats = mr.sharedMaterials;
                            for (int s = 0; s < sharedMats.Length; s++)
                            {
                                overrideMats.Add(GetOrExportMaterial(sharedMats[s], matToIdx, texToFile, texDir, manifest));
                            }

                            manifest.objects.Add(new ObjectEntry
                            {
                                name = mf.gameObject.name,
                                collection = collectionName,
                                meshIndex = meshIdx,
                                matrix4x4 = UnityToBlenderMatrix(mf.transform.localToWorldMatrix),
                                overrideMaterials = overrideMats.ToArray()
                            });
                        }
                    }
                }

                manifest.binFile = binPath;
                string manifestPath = Path.Combine(rawDir, "scene_manifest.json");
                File.WriteAllText(manifestPath, JsonUtility.ToJson(manifest, true), new UTF8Encoding(false));
                Debug.Log($"[MapBlenderExporter] Exported {manifest.objects.Count} objects, {manifest.meshes.Count} unique meshes, {manifest.materials.Count} materials.");

                string blendOutput = Path.Combine(exportRoot, "ApiDiBawahTanah_MainMap.blend");
                if (runBlender)
                {
                    RunBlenderAssembler(manifestPath, exportRoot, blendOutput);
                }

                return blendOutput;
            }
            finally
            {
                if (switchedScene && !string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                {
                    EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
                }
            }
        }

        private static string ResolveCollectionName(GameObject root, Transform t)
        {
            if (root.name == "Firefighter_Player" || root.name == "Dog_Companion") return "Characters";
            if (root.name != "--- ENVIRONMENT ---") return "Root_Props_And_Trees";

            Transform cur = t;
            while (cur.parent != null && cur.parent != root.transform)
            {
                cur = cur.parent;
            }
            return cur == root.transform ? "Environment_Other" : cur.name;
        }

        private static int GetOrExportMesh(
            Mesh mesh,
            Material[] fallbackMats,
            Dictionary<Mesh, int> meshToIdx,
            Dictionary<Material, int> matToIdx,
            Dictionary<Texture, string> texToFile,
            string texDir,
            ExportManifest manifest,
            BinaryWriter bw)
        {
            if (meshToIdx.TryGetValue(mesh, out int existingIdx)) return existingIdx;

            Vector3[] verts = mesh.vertices;
            if (verts == null || verts.Length == 0) return -1;

            Vector3[] norms = mesh.normals;
            Vector2[] uvs = mesh.uv;
            bool hasNorms = norms != null && norms.Length == verts.Length;
            bool hasUVs = uvs != null && uvs.Length == verts.Length;

            long posOffset = bw.BaseStream.Position;
            for (int i = 0; i < verts.Length; i++)
            {
                // Convert Unity (x, y, z) -> Blender Z-up (x, z, y)
                bw.Write(verts[i].x);
                bw.Write(verts[i].z);
                bw.Write(verts[i].y);
            }

            long normOffset = bw.BaseStream.Position;
            if (hasNorms)
            {
                for (int i = 0; i < norms.Length; i++)
                {
                    bw.Write(norms[i].x);
                    bw.Write(norms[i].z);
                    bw.Write(norms[i].y);
                }
            }

            long uvOffset = bw.BaseStream.Position;
            if (hasUVs)
            {
                for (int i = 0; i < uvs.Length; i++)
                {
                    bw.Write(uvs[i].x);
                    bw.Write(uvs[i].y);
                }
            }

            var entry = new MeshEntry
            {
                name = string.IsNullOrEmpty(mesh.name) ? $"Mesh_{manifest.meshes.Count}" : mesh.name,
                vertexCount = verts.Length,
                posOffsetBytes = posOffset,
                normOffsetBytes = normOffset,
                uvOffsetBytes = uvOffset,
                hasNormals = hasNorms,
                hasUVs = hasUVs
            };

            int subCount = Mathf.Max(1, mesh.subMeshCount);
            for (int s = 0; s < subCount; s++)
            {
                int[] tris = mesh.GetTriangles(s);
                if (tris == null || tris.Length < 3) continue;

                long idxOffset = bw.BaseStream.Position;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    // Reverse triangle winding when swapping Y & Z axes so front faces remain outward CCW in Blender
                    bw.Write(tris[t]);
                    bw.Write(tris[t + 2]);
                    bw.Write(tris[t + 1]);
                }

                Material subMat = (fallbackMats != null && s < fallbackMats.Length) ? fallbackMats[s] : null;
                int matIdx = GetOrExportMaterial(subMat, matToIdx, texToFile, texDir, manifest);

                entry.submeshes.Add(new SubmeshEntry
                {
                    indexOffsetBytes = (int)idxOffset,
                    indexCount = tris.Length,
                    materialIndex = matIdx
                });
            }

            int idx = manifest.meshes.Count;
            manifest.meshes.Add(entry);
            meshToIdx[mesh] = idx;
            return idx;
        }

        private static int GetOrExportMaterial(
            Material mat,
            Dictionary<Material, int> matToIdx,
            Dictionary<Texture, string> texToFile,
            string texDir,
            ExportManifest manifest)
        {
            if (mat == null)
            {
                foreach (var kv in matToIdx)
                {
                    if (kv.Key == null) return kv.Value;
                }
                var def = new MaterialEntry
                {
                    name = "Default_Peat",
                    baseColor = new[] { 0.4f, 0.4f, 0.4f, 1f },
                    emissionColor = new[] { 0f, 0f, 0f, 1f }
                };
                int dIdx = manifest.materials.Count;
                manifest.materials.Add(def);
                return dIdx;
            }

            if (matToIdx.TryGetValue(mat, out int existing)) return existing;

            bool isWater = mat.shader != null && mat.shader.name.Contains("Water");
            Color baseCol = Color.white;
            if (mat.HasProperty("_BaseColor")) baseCol = mat.GetColor("_BaseColor");
            else if (isWater && mat.HasProperty("_ShallowColor")) baseCol = mat.GetColor("_ShallowColor");
            else if (mat.HasProperty("_Color")) baseCol = mat.GetColor("_Color");

            Color linBase = baseCol.linear;
            float smoothness = mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : (isWater ? 0.88f : 0.30f);
            float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;

            Color linEmiss = Color.black;
            if (mat.IsKeywordEnabled("_EMISSION") && mat.HasProperty("_EmissionColor"))
            {
                linEmiss = mat.GetColor("_EmissionColor").linear;
            }

            Texture tex = null;
            if (mat.HasProperty("_BaseMap")) tex = mat.GetTexture("_BaseMap");
            if (tex == null && mat.HasProperty("_MainTex")) tex = mat.GetTexture("_MainTex");

            string texFile = "";
            if (tex != null)
            {
                texFile = ExportTexturePng(tex, texToFile, texDir);
            }

            var me = new MaterialEntry
            {
                name = mat.name,
                baseColor = new[] { linBase.r, linBase.g, linBase.b, baseCol.a },
                emissionColor = new[] { linEmiss.r, linEmiss.g, linEmiss.b, 1f },
                roughness = Mathf.Clamp(1f - smoothness, 0.05f, 0.98f),
                metallic = Mathf.Clamp01(metallic),
                alpha = isWater ? 0.82f : Mathf.Clamp01(baseCol.a),
                isWater = isWater,
                textureFile = texFile
            };

            int idx = manifest.materials.Count;
            manifest.materials.Add(me);
            matToIdx[mat] = idx;
            return idx;
        }

        private static string ExportTexturePng(Texture tex, Dictionary<Texture, string> texToFile, string texDir)
        {
            if (texToFile.TryGetValue(tex, out string cached)) return cached;

            string safeName = MakeSafeFileName(tex.name);
            if (string.IsNullOrEmpty(safeName)) safeName = $"tex_{texToFile.Count}";
            string outPath = Path.Combine(texDir, safeName + ".png");
            int suffix = 1;
            while (File.Exists(outPath) && texToFile.ContainsValue(outPath))
            {
                outPath = Path.Combine(texDir, $"{safeName}_{suffix++}.png");
            }

            int w = Mathf.Clamp(tex.width, 16, 2048);
            int h = Mathf.Clamp(tex.height, 16, 2048);
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture prev = RenderTexture.active;
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                Texture2D readable = new Texture2D(w, h, TextureFormat.RGBA32, false);
                readable.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                readable.Apply();
                byte[] png = readable.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(readable);
                File.WriteAllBytes(outPath, png);
                texToFile[tex] = outPath;
                return outPath;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[MapBlenderExporter] Failed texture decode for {tex.name}: {ex.Message}");
                return "";
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static float[] UnityToBlenderMatrix(Matrix4x4 u)
        {
            // P swaps Y and Z rows & columns: M_b = P * M_u * P
            // Row 0 = (u.m00, u.m02, u.m01, u.m03)
            // Row 1 = (u.m20, u.m22, u.m21, u.m23)
            // Row 2 = (u.m10, u.m12, u.m11, u.m13)
            // Row 3 = (u.m30, u.m32, u.m31, u.m33)
            return new float[]
            {
                u.m00, u.m02, u.m01, u.m03,
                u.m20, u.m22, u.m21, u.m23,
                u.m10, u.m12, u.m11, u.m13,
                u.m30, u.m32, u.m31, u.m33
            };
        }

        private static string MakeSafeFileName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "tex";
            var sb = new StringBuilder(name.Length);
            foreach (char c in name)
            {
                sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
            }
            return sb.ToString();
        }

        private static void RunBlenderAssembler(string manifestPath, string exportRoot, string blendOutput)
        {
            if (!File.Exists(BlenderExePath))
            {
                Debug.LogError($"[MapBlenderExporter] Blender executable not found at: {BlenderExePath}");
                return;
            }

            string scriptPath = Path.GetFullPath(Path.Combine(Application.dataPath, "_Project", "Scripts", "Editor", "assemble_unity_map_blend.py"));
            if (!File.Exists(scriptPath))
            {
                Debug.LogError($"[MapBlenderExporter] Assembler Python script missing at: {scriptPath}");
                return;
            }

            string glbOutput = Path.Combine(exportRoot, "ApiDiBawahTanah_MainMap.glb");
            string previewOutput = Path.Combine(exportRoot, "MainMap_BlenderPreview.png");
            string args = $"--background --python-exit-code 1 --python \"{scriptPath}\" -- \"{manifestPath}\" \"{blendOutput}\" \"{glbOutput}\" \"{previewOutput}\"";

            var psi = new ProcessStartInfo
            {
                FileName = BlenderExePath,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            string stdout = proc.StandardOutput.ReadToEnd();
            string stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit();

            if (proc.ExitCode != 0)
            {
                Debug.LogError($"[MapBlenderExporter] Blender assembler failed (code {proc.ExitCode}):\n{stderr}\n{stdout}");
            }
            else
            {
                Debug.Log($"[MapBlenderExporter] Blender export complete!\n.blend: {blendOutput}\n.glb: {glbOutput}\n{stdout}");
            }
        }
    }
}
