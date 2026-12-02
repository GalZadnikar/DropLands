using UnityEngine;

namespace DropLands
{
    public enum EntityKind { Tree, Rock, Ruin, Altar, Animal, Fox, Monster }

    /// <summary>
    /// DESIGN SLOT. A kind of thing in the world: how tough it is, what it drops, when it grows back. Its look is the
    /// separate EntityVisual (so art and numbers never step on each other).
    /// </summary>
    [CreateAssetMenu(menuName = "DropLands/Entity", fileName = "Entity")]
    public class EntityDefinition : ScriptableObject
    {
        public EntityKind kind;
        public string displayName = "Tree";
        [Tooltip("HP at level 1 (x the zone's HP factor). Placed objects keep the HP the HTML world generator gave them.")]
        public float baseHp = 20f;
        public ResourceDefinition drops;
        [Tooltip("One piece drops, worth this many times its loot value.")]
        public int objectWorth = 2;
        [Tooltip("Loot factor of the piece before the distance scale (1 = an ordinary piece).")]
        public float lootBase = 1f;
        [Tooltip("Seconds until it grows back (real time, while you are away).")]
        public float regrowSeconds = 90f;
        [Tooltip("Chunks thrown up when hit / when it breaks (HTML particle colours).")]
        public Color hitChunks = new Color(0.6f, 0.42f, 0.25f);
        public Color breakChunks = new Color(0.3f, 0.6f, 0.25f);
        public int breakChunkCount = 5;
        [Tooltip("Height above the ground the chunks start at.")]
        public float breakChunkHeight = 2f;
        public float breakChunkSpeed = 5f;
        public float breakChunkSize = 0.35f;
        public float breakChunkLife = 1f;
        public float breakChunkUp = 5f;
        [Tooltip("Terrain broken by hand drops less (World Rules > Hand Loot).")]
        public bool handLootApplies = true;
        [Tooltip("Height of its damage number / HP bar.")]
        public float labelHeight = 2.6f;
        public EntityVisual visual;
    }
}
