using UnityEngine;

namespace DropLands
{
    /// <summary>A weapon type: its numbers and its look (variant key: variant = the Weapon evolution, 0-3).</summary>
    [CreateAssetMenu(menuName = "DropLands/Weapon", fileName = "Weapon")]
    public class WeaponDefinition : ScriptableObject
    {
        public string id = "sword";
        public string displayName = "Sword";
        public Sprite icon;
        public string emoji = "🗡️";
        [Tooltip("x the Weapon upgrade's damage.")]
        public float damageMult = 1f;
        [Tooltip("Seconds between auto-attacks.")]
        public float interval = 0.45f;
        [Tooltip("0 = melee. Ranged weapons reach enemies already fighting from this far.")]
        public float range = 0f;
        [Tooltip("Hits everything this close to its target.")]
        public float area = 0f;
        [Tooltip("Bare hands: no heavy attacks, no levels.")]
        public bool isHands;
        public EntityVisual visual;
    }
}
