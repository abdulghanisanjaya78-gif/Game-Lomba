using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.Rendering;
using ApiDiBawahTanah.Core;

namespace ApiDiBawahTanah.Editor
{
    public class RuntimeAssetRegistryBuilder : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            RebuildRegistryAsset();
        }

        [MenuItem("Api di Bawah Tanah/WebGL Build/Rebuild Runtime Asset Registry")]
        public static void RebuildRegistryAsset()
        {
            const string resDir = "Assets/_Project/Resources";
            const string assetPath = resDir + "/RuntimeAssetRegistry.asset";

            if (!AssetDatabase.IsValidFolder(resDir))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Resources");
            }

            // Ensure UI icons are Sprite-imported
            string[] spritePaths =
            {
                "Assets/_Project/Textures/UI/white_square.png",
                "Assets/_Project/Textures/UI/circle_white.png",
                "Assets/_Project/Textures/UI/ring_white.png",
                "Assets/_Project/Textures/UI/icon_hose.png",
                "Assets/_Project/Textures/UI/icon_shovel.png",
                "Assets/_Project/Textures/UI/ui_stamina_icon.png",
                "Assets/_Project/Textures/UI/ui_tank_backpack.png",
                "Assets/_Project/Textures/UI/WaterBar_HD_Droplet.png",
                "Assets/_Project/Textures/UI/Buffs/icon_buff_dog.png",
                "Assets/_Project/Textures/UI/Buffs/icon_hydro_bomb.png",
                "Assets/_Project/Textures/UI/Buffs/icon_buff_overdrive.png",
                "Assets/_Project/Textures/UI/Buffs/icon_item_coffee.png",
                "Assets/_Project/Textures/UI/Buffs/icon_buff_cannon.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_grey.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_blue.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/button_rectangle_depth_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_border.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/button_rectangle_border.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_square_depth_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_gloss.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Blue/Double/button_rectangle_gloss.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Green/Double/button_rectangle_gloss.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Yellow/Double/button_rectangle_gloss.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Red/Double/button_rectangle_gloss.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Yellow/Double/button_square_border.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Blue/Double/button_square_border.png",
                "Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Border/panel-border-001.png",
                "Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Border/panel-border-014.png",
                "Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Border/panel-border-027.png",
                "Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Border/panel-border-013.png",
                "Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Divider Fade/divider-fade-003.png",
                "Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Panel/panel-015.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png",
                "Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_round_depth_flat.png",
                "Assets/_Project/Textures/UI/Icons/icon_sector_village.png",
                "Assets/_Project/Textures/UI/Icons/icon_sector_forest.png",
                "Assets/_Project/Textures/UI/Icons/icon_sector_deer.png",
                "Assets/_Project/Textures/UI/Icons/icon_sector_card.png",
                "Assets/_Project/Textures/UI/Icons/icon_weather_sun.png",
                "Assets/_Project/Textures/UI/Icons/icon_weather_rain.png"
            };

            foreach (var sp in spritePaths)
            {
                EnsureSpriteImport(sp);
            }

            var reg = AssetDatabase.LoadAssetAtPath<RuntimeAssetRegistry>(assetPath);
            if (reg == null)
            {
                reg = ScriptableObject.CreateInstance<RuntimeAssetRegistry>();
                AssetDatabase.CreateAsset(reg, assetPath);
            }

            reg.rainScreenShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/RainScreenURP.shader");
            reg.stylizedWaterShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/StylizedWaterURP.shader");

            reg.matWaterSplash = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_WaterSplash.mat");
            reg.matWaterRipple = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_WaterRipple.mat");
            reg.matSmokeParticle = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SmokeParticle.mat");
            reg.matFlameParticle = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_FlameParticle.mat");
            reg.matSteamParticle = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_SteamParticle.mat");
            reg.matEmberGlow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_EmberGlow.mat");
            reg.matEmberSpark = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_EmberSpark.mat");
            reg.matDirtParticle = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_DirtParticle.mat");
            reg.matCharredPeat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_CharredPeat.mat");
            reg.matDryPeat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_DryPeat.mat");
            reg.matAlertBadge = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_AlertBadge.mat");
            reg.matCrackDecal = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Data/Mat_CrackDecal.mat");

            reg.stumpOldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/stump_old.fbx");
            reg.trenchSinglePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_Single.prefab");
            reg.trenchEndPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_End.prefab");
            reg.trenchStraightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_Straight.prefab");
            reg.trenchCornerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_Corner.prefab");
            reg.trenchTeePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_Tee.prefab");
            reg.trenchCrossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Trench/Trench_Cross.prefab");

            reg.panelGrey = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_grey.png");
            reg.panelBlue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/panel_blue.png");
            reg.btnYellowFlat = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_depth_flat.png");
            reg.btnBlueFlat = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/button_rectangle_depth_flat.png");
            reg.btnGreyFlat = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Default/button_rectangle_depth_flat.png");
            reg.btnYellowBorder = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Yellow/Default/button_rectangle_border.png");
            reg.btnBlueBorder = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Blue/Default/button_rectangle_border.png");
            reg.whiteSquare = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/white_square.png");
            reg.circleWhite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/circle_white.png");
            reg.ringWhite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/ring_white.png");

            reg.fantasyPanelBg = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_flat.png");
            reg.fantasyBorderSimple = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Border/panel-border-001.png");
            reg.fantasyBorderDouble = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Border/panel-border-014.png");
            reg.fantasyBorderOrnate = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Border/panel-border-027.png");
            reg.fantasyDividerFade = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/FantasyBorders/PNG/Double/Divider Fade/divider-fade-003.png");
            reg.kenneySquareSlot = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_square_depth_flat.png");
            reg.kenneyBarGlossWhite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_gloss.png");
            reg.kenneySquareBorderYellow = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Yellow/Double/button_square_border.png");
            reg.kenneySquareBorderBlue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Blue/Double/button_square_border.png");
            reg.kenneyRectDepthFlat = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_rectangle_depth_flat.png");
            reg.kenneyRoundDepthFlat = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ThirdParty/Kenney/UI/PNG/Grey/Double/button_round_depth_flat.png");

            reg.iconSectorVillage = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Icons/icon_sector_village.png");
            reg.iconSectorForest = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Icons/icon_sector_forest.png");
            reg.iconSectorDeer = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Icons/icon_sector_deer.png");
            reg.iconSectorCard = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Icons/icon_sector_card.png");
            reg.iconWeatherSun = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Icons/icon_weather_sun.png");
            reg.iconWeatherRain = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Icons/icon_weather_rain.png");

            reg.iconHose = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/icon_hose.png");
            reg.iconShovel = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/icon_shovel.png");
            reg.iconDog = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Buffs/icon_buff_dog.png");
            reg.iconHydroBomb = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Buffs/icon_hydro_bomb.png");
            reg.iconBuffOverdrive = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Buffs/icon_buff_overdrive.png");
            reg.iconItemCoffee = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Buffs/icon_item_coffee.png");
            reg.iconBuffCannon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Buffs/icon_buff_cannon.png");
            reg.waterDroplet = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/WaterBar_HD_Droplet.png");
            reg.iconStamina = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/ui_stamina_icon.png");
            reg.iconTank = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/ui_tank_backpack.png");

            reg.kalamBoldFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Font/Kalam-Bold SDF.asset");
            reg.kalamRegularFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Font/Kalam-Regular SDF.asset");

            reg.mainMenuLogo = null;
            reg.mainMenuBoardGears = null;
            reg.mainMenuBoardTools = null;

            reg.bgmMenuCalm = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Music/bgm_menu_calm.ogg");
            reg.bgmGameplayLoop = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Music/bgm_gameplay_loop.ogg");
            reg.bgmGameplayUrgent = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Music/bgm_gameplay_urgent.ogg");
            reg.bgmEndingVictory = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Music/bgm_ending_victory.ogg");
            reg.bgmEndingDefeat = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Music/bgm_ending_defeat.ogg");
            reg.ambiencePeatSwamp = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/ambience_peat_swamp.ogg");
            reg.rainLoopClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/sfx_rain_loop.ogg");
            reg.fireCrackleLoopClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/sfx_fire_crackle_loop.ogg");
            reg.thunderClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/sfx_thunder.ogg");
            reg.blowoutBangClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/sfx_blowout_bang.ogg");

            reg.woodCollapseClips = new AudioClip[5];
            reg.heavyThudClips = new AudioClip[5];
            for (int i = 0; i < 5; i++)
            {
                reg.woodCollapseClips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/ThirdParty/Kenney/Audio/Impact/impactWood_heavy_00{i}.ogg");
                reg.heavyThudClips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/ThirdParty/Kenney/Audio/Impact/impactSoft_heavy_00{i}.ogg");
            }

            EditorUtility.SetDirty(reg);
            AssetDatabase.SaveAssets();

            EnsureShadersIncluded(reg.rainScreenShader, reg.stylizedWaterShader);
            Debug.Log("<color=green>[RuntimeAssetRegistryBuilder] RuntimeAssetRegistry.asset & AlwaysIncludedShaders updated for WebGL!</color>");
        }

        private static void EnsureSpriteImport(string path)
        {
            if (!File.Exists(path)) return;
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;

            bool dirty = false;
            if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
            if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
            if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }

            Vector4 targetBorder = GetRecommendedNineSliceBorder(path);
            if (targetBorder != Vector4.zero && ti.spriteBorder != targetBorder)
            {
                ti.spriteBorder = targetBorder;
                dirty = true;
            }

            if (dirty) ti.SaveAndReimport();
        }

        public static Vector4 GetRecommendedNineSliceBorder(string path)
        {
            if (path.Contains("panel-border-027")) return new Vector4(32, 32, 32, 32);
            if (path.Contains("panel-border-014") || path.Contains("panel-border-013")) return new Vector4(24, 24, 24, 24);
            if (path.Contains("panel-border-")) return new Vector4(24, 24, 24, 24);
            if (path.Contains("FantasyBorders") && path.Contains("Panel")) return new Vector4(16, 16, 16, 16);
            if (path.Contains("/Double/") && (path.Contains("button") || path.Contains("panel"))) return new Vector4(24, 26, 24, 24);
            if (path.Contains("button")) return new Vector4(12, 14, 12, 12);
            if (path.Contains("panel")) return new Vector4(14, 14, 14, 14);
            if (path.Contains("slide")) return new Vector4(10, 10, 10, 10);
            return Vector4.zero;
        }

        private static void EnsureShadersIncluded(params Shader[] shaders)
        {
            var graphicsAsset = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            if (graphicsAsset == null) return;

            var so = new SerializedObject(graphicsAsset);
            var prop = so.FindProperty("m_AlwaysIncludedShaders");
            if (prop == null) return;

            bool changed = false;
            foreach (var s in shaders)
            {
                if (s == null) continue;
                bool exists = false;
                for (int i = 0; i < prop.arraySize; i++)
                {
                    if (prop.GetArrayElementAtIndex(i).objectReferenceValue == s)
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                {
                    int idx = prop.arraySize;
                    prop.InsertArrayElementAtIndex(idx);
                    prop.GetArrayElementAtIndex(idx).objectReferenceValue = s;
                    changed = true;
                }
            }

            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }
    }
}
