using UnityEngine;
using TMPro;

namespace ApiDiBawahTanah.Core
{
    /// <summary>
    /// Build-safe asset registry placed at Assets/_Project/Resources/RuntimeAssetRegistry.asset.
    /// Ensures dynamically spawned VFX, UI, and Audio components work identically in WebGL / Standalone builds
    /// without relying on UnityEditor.AssetDatabase.
    /// </summary>
    [CreateAssetMenu(fileName = "RuntimeAssetRegistry", menuName = "Api di Bawah Tanah/Core/Runtime Asset Registry")]
    public class RuntimeAssetRegistry : ScriptableObject
    {
        private static RuntimeAssetRegistry _cached;
        public static RuntimeAssetRegistry Instance
        {
            get
            {
                if (_cached == null)
                {
                    _cached = Resources.Load<RuntimeAssetRegistry>("RuntimeAssetRegistry");
                }
                return _cached;
            }
        }

        [Header("Shaders")]
        public Shader rainScreenShader;
        public Shader stylizedWaterShader;

        [Header("VFX & Terrain Materials")]
        public Material matWaterSplash;
        public Material matWaterRipple;
        public Material matSmokeParticle;
        public Material matFlameParticle;
        public Material matSteamParticle;
        public Material matEmberGlow;
        public Material matEmberSpark;
        public Material matDirtParticle;
        public Material matCharredPeat;
        public Material matDryPeat;
        public Material matAlertBadge;
        public Material matCrackDecal;

        [Header("Environment & Trench Prefabs")]
        public GameObject stumpOldPrefab;
        public GameObject trenchSinglePrefab;
        public GameObject trenchEndPrefab;
        public GameObject trenchStraightPrefab;
        public GameObject trenchCornerPrefab;
        public GameObject trenchTeePrefab;
        public GameObject trenchCrossPrefab;

        [Header("UI Panel & Button Sprites")]
        public Sprite panelGrey;
        public Sprite panelBlue;
        public Sprite btnYellowFlat;
        public Sprite btnBlueFlat;
        public Sprite btnGreyFlat;
        public Sprite btnYellowBorder;
        public Sprite btnBlueBorder;
        public Sprite whiteSquare;
        public Sprite circleWhite;
        public Sprite ringWhite;

        [Header("Kenney UI & Fantasy Borders (Option D Tailored)")]
        public Sprite fantasyPanelBg;
        public Sprite fantasyBorderSimple;
        public Sprite fantasyBorderDouble;
        public Sprite fantasyBorderOrnate;
        public Sprite fantasyDividerFade;
        public Sprite kenneySquareSlot;
        public Sprite kenneyBarGlossWhite;
        public Sprite kenneySquareBorderYellow;
        public Sprite kenneySquareBorderBlue;
        public Sprite kenneyRectDepthFlat;
        public Sprite kenneyRoundDepthFlat;

        [Header("Sector & Weather HUD Icons")]
        public Sprite iconSectorVillage;
        public Sprite iconSectorForest;
        public Sprite iconSectorDeer;
        public Sprite iconSectorCard;
        public Sprite iconWeatherSun;
        public Sprite iconWeatherRain;

        [Header("Tutorial & Mechanics Icons")]
        public Sprite iconHose;
        public Sprite iconShovel;
        public Sprite iconDog;
        public Sprite iconHydroBomb;
        public Sprite iconBuffOverdrive;
        public Sprite iconItemCoffee;
        public Sprite iconBuffCannon;
        public Sprite waterDroplet;
        public Sprite iconStamina;
        public Sprite iconTank;

        [Header("Typography (Kalam SDF)")]
        public TMP_FontAsset kalamBoldFont;
        public TMP_FontAsset kalamRegularFont;

        [Header("Main Menu Branding")]
        public Sprite mainMenuLogo;
        public Sprite mainMenuBoardTools;
        public Sprite mainMenuBoardGears;

        [Header("Audio Clips (BGM & Impact Fallbacks)")]
        public AudioClip bgmMenuCalm;
        public AudioClip bgmGameplayLoop;
        public AudioClip bgmGameplayUrgent;
        public AudioClip bgmEndingVictory;
        public AudioClip bgmEndingDefeat;
        public AudioClip ambiencePeatSwamp;
        public AudioClip rainLoopClip;
        public AudioClip fireCrackleLoopClip;
        public AudioClip thunderClip;
        public AudioClip blowoutBangClip;
        public AudioClip[] woodCollapseClips;
        public AudioClip[] heavyThudClips;
    }
}
