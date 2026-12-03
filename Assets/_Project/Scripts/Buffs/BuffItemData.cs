using UnityEngine;

namespace ApiDiBawahTanah.Buffs
{
    [CreateAssetMenu(fileName = "BuffItem", menuName = "Api di Bawah Tanah/Buffs/Buff Item")]
    public class BuffItemData : ScriptableObject
    {
        [Header("Identity")]
        public string id;
        public string title;
        public string shortLabel;
        [TextArea(2, 4)]
        public string description;

        [Header("Timed Behavior")]
        public float duration = 12f;
        public bool refillTankOnPickup;
        public bool freeWater;
        public bool infiniteStamina;

        [Header("Presentation")]
        public Color accentColor = new Color(0.25f, 0.78f, 1.0f, 1f);
        public Sprite icon;
        public GameObject modelPrefab;

        [Header("Stat Modifiers")]
        public BuffModifier[] modifiers;
    }
}
