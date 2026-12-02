using UnityEngine;

namespace DropLands
{
    /// <summary>An upgrade path (Slingshot, Body, Weapon): what it costs. Its curve lives in Progression.</summary>
    [CreateAssetMenu(menuName = "DropLands/Upgrade", fileName = "Upgrade")]
    public class UpgradeDefinition : ScriptableObject
    {
        public UpgradeKind kind;
        public string displayName = "Slingshot";
        public Sprite icon;
        public string emoji = "🪃";
        public ResourceDefinition resource;
        public int baseCost = 33;
        [Tooltip("Cost of level 1 -> 2 (0 = use the curve).")]
        public int firstCost = 8;
        public string statName = "Range";
        public string unit = "m";
    }
}
