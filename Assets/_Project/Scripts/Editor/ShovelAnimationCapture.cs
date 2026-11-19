using UnityEngine;
using UnityEditor;
using System.IO;

namespace ApiDiBawahTanah.EditorTools
{
    public static class ShovelAnimationCapture
    {
        [MenuItem("Tools/Capture Dig Stages")]
        public static string CaptureLiveDigStages()
        {
            var player = Object.FindAnyObjectByType<Player.PlayerController>();
            if (player == null) return "Error: PlayerController not found in scene!";

            var anim = player.GetComponentInChildren<Animator>();
            if (anim == null) return "Error: Animator not found on player!";

            var visuals = player.GetComponent<Player.PlayerToolVisuals>();
            if (visuals != null)
            {
                visuals.UpdateVisuals((int)Player.ToolController.ToolType.Trench);
            }

            var shovel = player.transform.Find("root/torso/arm-right/Shovel_Holder");
            if (shovel != null) shovel.gameObject.SetActive(true);

            // Setup camera: Side/front profile (player faces right on screen, exactly matching reference image)
            var cam = Camera.main;
            if (cam == null) return "Error: Main Camera not found!";

            cam.transform.position = player.transform.position - player.transform.right * 2.7f + player.transform.forward * 0.9f + Vector3.up * 1.1f;
            cam.transform.LookAt(player.transform.position + Vector3.up * 0.75f);

            var clipAssets = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Models/character-dig-shovel.fbx");
            AnimationClip digClip = null;
            foreach (var a in clipAssets)
            {
                if (a is AnimationClip c && c.name == "Dig_Shovel")
                {
                    digClip = c;
                    break;
                }
            }
            if (digClip == null) return "Error: Dig_Shovel clip not found in FBX!";

            // 6 stages matching the 6 panels:
            // 1: Ready / Aim Stance (0.15s)
            // 2: Push into Dirt (0.50s)
            // 3: Foot Stomp on Blade! (0.95s)
            // 4: Pry & Scoop (1.35s)
            // 5: Lift at Waist (1.70s)
            // 6: The Toss / Fling (2.10s)
            float[] times = new float[] { 0.15f, 0.50f, 0.95f, 1.35f, 1.70f, 2.10f };
            string[] names = new string[] {
                "panel_1_aim",
                "panel_2_push",
                "panel_3_stomp",
                "panel_4_pry",
                "panel_5_lift",
                "panel_6_toss"
            };

            int w = 960;
            int h = 540;
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;

            string outDir = "C:/Users/zaqi sonjaya/.gemini/antigravity/brain/ca93c528-d8d8-432a-826d-4bb86cd63ecf/";
            var sb = new System.Text.StringBuilder();

            for (int i = 0; i < times.Length; i++)
            {
                // Sample animation on player hierarchy
                digClip.SampleAnimation(player.gameObject, times[i]);

                // Force SkinnedMeshRenderer GPU update
                foreach (var smr in player.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    smr.updateWhenOffscreen = true;
                }

                cam.Render();
                RenderTexture.active = rt;

                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();

                byte[] png = tex.EncodeToPNG();
                Object.DestroyImmediate(tex);

                string filePath = Path.Combine(outDir, names[i] + ".png");
                File.WriteAllBytes(filePath, png);
                sb.AppendLine($"Captured {names[i]} at t={times[i]}s -> {filePath}");
            }

            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);

            return sb.ToString();
        }
    }
}
