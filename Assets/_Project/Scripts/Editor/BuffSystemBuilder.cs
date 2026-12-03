using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using ApiDiBawahTanah.Buffs;

namespace ApiDiBawahTanah.Editor
{
    public static class BuffSystemBuilder
    {
        private const string DataFolder = "Assets/_Project/Data/Buffs";
        private const string IconFolder = "Assets/_Project/Textures/UI/Buffs";
        private const string PropFolder = "Assets/ThirdParty/Kenney/BuffProps";

        [MenuItem("Api di Bawah Tanah/Buffs/Build Buff System")]
        public static void BuildBuffSystem()
        {
            EnsureDirectories();
            ConfigureBuffSprites();

            // Load non-AI Game-icons.net Sprites (CC BY 3.0)
            var iconNozzle   = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_buff_nozzle.png");
            var iconTank     = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_buff_tank.png");
            var iconBoots    = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_buff_boots.png");
            var iconShovel   = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_buff_shovel.png");
            var iconDog      = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_buff_dog.png");
            var iconJerrycan = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_item_jerrycan.png");
            var iconCoffee   = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_item_coffee.png");
            var iconValve    = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_buff_valve.png");
            var iconPump     = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_buff_pump.png");
            var iconCannon   = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_buff_cannon.png");
            var iconSpade    = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_buff_spade_steel.png");
            var iconHydroUlt = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_buff_hydro_ult.png");
            var iconRunner   = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_buff_runner_pro.png");
            var iconOverdrv  = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/icon_buff_overdrive.png");
            var ringSprite   = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/ring_white.png");

            // Load non-AI Kenney 3D Models (CC0 1.0)
            var barrelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropFolder}/barrel.fbx");
            var mugPrefab    = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropFolder}/mug.fbx");

            // 1. Create / Update 5 Prototype Buff Cards
            var card1 = CreateOrUpdateCard(
                "Card_01_Nozel", "nozel_tekanan_tinggi",
                "Nozel Tekanan Tinggi", "Nozel +",
                "<color=#66ffaa>• Jangkauan selang +1 petak\n• Daya padam selang ×1.3</color>",
                false, new Color(0.24f, 0.82f, 0.96f, 1f), iconNozzle,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.HoseRange, 1f, 1f),
                    new BuffModifier(BuffStat.HoseHeatPower, 1.3f, 0f)
                });

            var card2 = CreateOrUpdateCard(
                "Card_02_Tangki", "tangki_jumbo",
                "Tangki Jumbo", "Tangki 1.5×",
                "<color=#66ffaa>• Kapasitas tangki air ×1.5\n• Isi ulang di kanal ×1.3</color>",
                false, new Color(0.26f, 0.68f, 1.0f, 1f), iconTank,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.WaterCapacity, 1.5f, 0f),
                    new BuffModifier(BuffStat.WaterRefillRate, 1.3f, 0f)
                });

            var card3 = CreateOrUpdateCard(
                "Card_03_BotRawa", "sepatu_bot_rawa",
                "Sepatu Bot Rawa", "Bot Rawa",
                "<color=#66ffaa>• Kecepatan jalan & lari ×1.15\n• Konsumsi stamina ×0.7</color>",
                false, new Color(0.32f, 0.86f, 0.48f, 1f), iconBoots,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.MoveSpeed, 1.15f, 0f),
                    new BuffModifier(BuffStat.StaminaDrain, 0.70f, 0f)
                });

            var card4 = CreateOrUpdateCard(
                "Card_04_GaliNekat", "gali_nekat",
                "Gali Nekat", "Gali Nekat",
                "<color=#66ffaa>• Gali parit 2× lebih cepat\n• Muatan parit +2 & pulih ×0.6</color>\n<color=#ff9966>• Selang boros air ×1.35</color>",
                true, new Color(1.0f, 0.65f, 0.22f, 1f), iconShovel,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.TrenchDigTime, 0.50f, 0f),
                    new BuffModifier(BuffStat.TrenchRegenTime, 0.60f, 0f),
                    new BuffModifier(BuffStat.TrenchMaxCharges, 1f, 2f),
                    new BuffModifier(BuffStat.HoseWaterCost, 1.35f, 0f)
                });

            var card5 = CreateOrUpdateCard(
                "Card_05_AnjingElit", "anjing_pelacak_elit",
                "Anjing Pelacak Elit", "Anjing Elit",
                "<color=#66ffaa>• Cooldown panggil anjing ×0.5\n• Radius endus bara ×1.5</color>\n<color=#ff9966>• Waktu gali parit ×1.20</color>",
                true, new Color(0.95f, 0.56f, 0.28f, 1f), iconDog,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.DogCooldown, 0.50f, 0f),
                    new BuffModifier(BuffStat.DogSenseRadius, 1.50f, 0f),
                    new BuffModifier(BuffStat.TrenchDigTime, 1.20f, 0f)
                });

            var card6 = CreateOrUpdateCard(
                "Card_06_KatupHemat", "katup_hemat_air",
                "Katup Hemat Air", "Hemat Air",
                "<color=#66ffaa>• Konsumsi air selang ×0.65 (35% lebih irit)\n• Isi ulang di kanal ×1.25</color>",
                false, new Color(0.28f, 0.88f, 0.95f, 1f), iconValve,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.HoseWaterCost, 0.65f, 0f),
                    new BuffModifier(BuffStat.WaterRefillRate, 1.25f, 0f)
                });

            var card7 = CreateOrUpdateCard(
                "Card_07_SiphonSungai", "pompa_sedot_kilat",
                "Pompa Sedot Kilat", "Sedot ×2",
                "<color=#66ffaa>• Kecepatan isi air di kanal ×2.0\n• Daya padam selang ×1.15</color>",
                false, new Color(0.22f, 0.72f, 1.0f, 1f), iconPump,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.WaterRefillRate, 2.0f, 0f),
                    new BuffModifier(BuffStat.HoseHeatPower, 1.15f, 0f)
                });

            var card8 = CreateOrUpdateCard(
                "Card_08_JetMeriam", "meriam_air_jarak_jauh",
                "Meriam Air Jarak Jauh", "Meriam +2",
                "<color=#66ffaa>• Jangkauan selang +2 petak\n• Daya padam selang ×1.55</color>\n<color=#ff9966>• Air boros ×1.30 & jalan ×0.96</color>",
                true, new Color(0.42f, 0.78f, 1.0f, 1f), iconCannon,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.HoseRange, 1f, 2f),
                    new BuffModifier(BuffStat.HoseHeatPower, 1.55f, 0f),
                    new BuffModifier(BuffStat.HoseWaterCost, 1.30f, 0f),
                    new BuffModifier(BuffStat.MoveSpeed, 0.96f, 0f)
                });

            var card9 = CreateOrUpdateCard(
                "Card_09_SekopBaja", "sekop_baja_ringan",
                "Sekop Baja Ringan", "Sekop +3",
                "<color=#66ffaa>• Muatan parit maksimal +3\n• Waktu gali parit ×0.75</color>",
                false, new Color(0.95f, 0.76f, 0.28f, 1f), iconSpade,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.TrenchMaxCharges, 1f, 3f),
                    new BuffModifier(BuffStat.TrenchDigTime, 0.75f, 0f)
                });

            var card10 = CreateOrUpdateCard(
                "Card_10_KomandanBomAir", "reaktor_bom_air",
                "Reaktor Bom Air", "Ult [Q] 7×7",
                "<color=#66ffaa>• Pengisian Bom Air [Q] ×1.45 lebih cepat\n• Radius ledakan Bom Air +1 (jadi 7×7 petak!)</color>",
                false, new Color(0.25f, 0.95f, 1.0f, 1f), iconHydroUlt,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.UltimateChargeRate, 1.45f, 0f),
                    new BuffModifier(BuffStat.UltimateRadiusBonus, 1f, 1f)
                });

            var card11 = CreateOrUpdateCard(
                "Card_11_PelariGambut", "pelari_maraton_gambut",
                "Pelari Maraton Gambut", "Maraton +",
                "<color=#66ffaa>• Kecepatan jalan & lari ×1.25\n• Konsumsi stamina ×0.50</color>\n<color=#ff9966>• Kapasitas tangki air ×0.90</color>",
                true, new Color(0.45f, 0.95f, 0.52f, 1f), iconRunner,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.MoveSpeed, 1.25f, 0f),
                    new BuffModifier(BuffStat.StaminaDrain, 0.50f, 0f),
                    new BuffModifier(BuffStat.WaterCapacity, 0.90f, 0f)
                });

            var card12 = CreateOrUpdateCard(
                "Card_12_PompaOverdrive", "pompa_overdrive",
                "Pompa Overdrive", "Overdrive",
                "<color=#66ffaa>• Pengisian Bom Air [Q] ×1.35\n• Daya padam selang ×1.35</color>\n<color=#ff9966>• Stamina lari lebih boros ×1.25</color>",
                true, new Color(1.0f, 0.52f, 0.24f, 1f), iconOverdrv,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.UltimateChargeRate, 1.35f, 0f),
                    new BuffModifier(BuffStat.HoseHeatPower, 1.35f, 0f),
                    new BuffModifier(BuffStat.StaminaDrain, 1.25f, 0f)
                });

            // 2. Create / Update 2 Prototype Timed Items
            var item1 = CreateOrUpdateItem(
                "Item_01_JerikenAir", "jeriken_air",
                "Jeriken Air", "Air Gratis",
                "Tangki langsung penuh & selang bebas air selama 12 dtk.",
                12f, true, true, false,
                new Color(0.20f, 0.86f, 1.0f, 1f), iconJerrycan, barrelPrefab,
                new BuffModifier[0]);

            var item2 = CreateOrUpdateItem(
                "Item_02_KopiTubruk", "kopi_tubruk",
                "Kopi Tubruk", "Kopi 1.2×",
                "Stamina tak terbatas & kecepatan gerak ×1.2 selama 15 dtk.",
                15f, false, false, true,
                new Color(0.92f, 0.64f, 0.26f, 1f), iconCoffee, mugPrefab,
                new BuffModifier[]
                {
                    new BuffModifier(BuffStat.MoveSpeed, 1.20f, 0f)
                });

            AssetDatabase.SaveAssets();

            // 3. Build Scene Container --- BUFFS ---
            var existingBuffRoot = GameObject.Find("--- BUFFS ---");
            if (existingBuffRoot != null)
            {
                Undo.DestroyObjectImmediate(existingBuffRoot);
            }

            var buffRoot = new GameObject("--- BUFFS ---");
            Undo.RegisterCreatedObjectUndo(buffRoot, "Create --- BUFFS ---");

            buffRoot.AddComponent<BuffManager>();

            var draftDir = buffRoot.AddComponent<CardDraftDirector>();
            SetSerializedField(draftDir, "draftExtinguishMilestones", new int[] { 14, 34, 60, 92, 130, 175, 225 });
            SetSerializedField(draftDir, "cardPool", new BuffCardData[]
            {
                card1, card2, card3, card4, card5, card6,
                card7, card8, card9, card10, card11, card12
            });

            var spawner = buffRoot.AddComponent<ItemPickupSpawner>();
            SetSerializedField(spawner, "firstSpawnTime", 45f);
            SetSerializedField(spawner, "spawnInterval", 55f);
            SetSerializedField(spawner, "itemLifetime", 50f);
            SetSerializedField(spawner, "minPlayerDistCells", 4);
            SetSerializedField(spawner, "maxPlayerDistCells", 12);
            SetSerializedField(spawner, "itemPool", new BuffItemData[] { item1, item2 });
            SetSerializedField(spawner, "groundRingSprite", ringSprite);

            // 4. Attach CardDraftUI and ActiveBuffsHUD to HUD_Canvas
            var hudCanvas = GameObject.Find("HUD_Canvas");
            if (hudCanvas != null)
            {
                if (hudCanvas.GetComponent<CardDraftUI>() == null)
                    Undo.AddComponent<CardDraftUI>(hudCanvas);
                if (hudCanvas.GetComponent<ActiveBuffsHUD>() == null)
                    Undo.AddComponent<ActiveBuffsHUD>(hudCanvas);
            }
            else
            {
                Debug.LogWarning("[BuffSystemBuilder] HUD_Canvas tidak ditemukan di scene!");
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("<color=green>[BuffSystemBuilder] Buff Cards (12) + Supply Items (2) & UI wired successfully!</color>");
        }

        private static void EnsureDirectories()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Data"))
                AssetDatabase.CreateFolder("Assets/_Project", "Data");
            if (!AssetDatabase.IsValidFolder(DataFolder))
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Buffs");
        }

        private static void ConfigureBuffSprites()
        {
            if (!Directory.Exists(IconFolder)) return;
            foreach (string file in Directory.GetFiles(IconFolder, "*.png"))
            {
                string assetPath = file.Replace("\\", "/");
                var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti != null && (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single))
                {
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.alphaIsTransparency = true;
                    ti.mipmapEnabled = false;
                    ti.SaveAndReimport();
                }
            }
        }

        private static BuffCardData CreateOrUpdateCard(
            string fileName, string id, string title, string shortLabel, string desc,
            bool isTradeOff, Color accent, Sprite icon, BuffModifier[] mods)
        {
            string path = $"{DataFolder}/{fileName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<BuffCardData>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<BuffCardData>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.id = id;
            asset.title = title;
            asset.shortLabel = shortLabel;
            asset.description = desc;
            asset.isTradeOff = isTradeOff;
            asset.accentColor = accent;
            if (icon != null) asset.icon = icon;
            asset.modifiers = mods;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static BuffItemData CreateOrUpdateItem(
            string fileName, string id, string title, string shortLabel, string desc,
            float duration, bool refill, bool freeWater, bool infStamina,
            Color accent, Sprite icon, GameObject modelPrefab, BuffModifier[] mods)
        {
            string path = $"{DataFolder}/{fileName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<BuffItemData>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<BuffItemData>();
                AssetDatabase.CreateAsset(asset, path);
            }
            asset.id = id;
            asset.title = title;
            asset.shortLabel = shortLabel;
            asset.description = desc;
            asset.duration = duration;
            asset.refillTankOnPickup = refill;
            asset.freeWater = freeWater;
            asset.infiniteStamina = infStamina;
            asset.accentColor = accent;
            if (icon != null) asset.icon = icon;
            if (modelPrefab != null) asset.modelPrefab = modelPrefab;
            asset.modifiers = mods;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void SetSerializedField(Object target, string fieldName, object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(fieldName);
            if (prop == null) return;

            if (prop.isArray && value is float[] floats)
            {
                prop.arraySize = floats.Length;
                for (int i = 0; i < floats.Length; i++)
                    prop.GetArrayElementAtIndex(i).floatValue = floats[i];
            }
            else if (prop.isArray && value is int[] ints)
            {
                prop.arraySize = ints.Length;
                for (int i = 0; i < ints.Length; i++)
                    prop.GetArrayElementAtIndex(i).intValue = ints[i];
            }
            else if (prop.isArray && value is BuffCardData[] cards)
            {
                prop.arraySize = cards.Length;
                for (int i = 0; i < cards.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = cards[i];
            }
            else if (prop.isArray && value is BuffItemData[] items)
            {
                prop.arraySize = items.Length;
                for (int i = 0; i < items.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
            else if (value is float f) prop.floatValue = f;
            else if (value is int iv) prop.intValue = iv;
            else if (value is Object obj) prop.objectReferenceValue = obj;

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
