using UnityEngine;

namespace ApiDiBawahTanah.Buffs
{
    [CreateAssetMenu(fileName = "BuffCard", menuName = "Api di Bawah Tanah/Buffs/Buff Card")]
    public class BuffCardData : ScriptableObject
    {
        [Header("Identity")]
        public string id;
        public string title;
        public string shortLabel;
        [TextArea(2, 4)]
        public string description;

        [Header("Presentation")]
        public bool isTradeOff;
        public Color accentColor = new Color(0.25f, 0.78f, 0.52f, 1f);
        public Sprite icon;

        [Header("Stat Modifiers")]
        public BuffModifier[] modifiers;
    }
}
