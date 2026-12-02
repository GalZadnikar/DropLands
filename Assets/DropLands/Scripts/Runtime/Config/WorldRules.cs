using UnityEngine;

namespace DropLands
{
    /// <summary>The world's rules (HTML: config.js WORLD, MAGNET, REWARD, REGROW_SECONDS, EAGLE ...; main.js HOME_PAD).</summary>
    [CreateAssetMenu(menuName = "DropLands/Config/World Rules", fileName = "WorldRules")]
    public class WorldRules : ScriptableObject
    {
        [Header("Valley bounds (HTML coordinates: the valley runs toward -z)")]
        public float minX = -55f, maxX = 55f, minZ = -560f, maxZ = 40f;

        [Header("Loot")]
        [Tooltip("A piece from an ordinary object flies to you from this close (m).")]
        public float magnetObject = 5f;
        [Tooltip("Every other piece (rewards, chests...).")]
        public float magnetOther = 3.7f;
        [Tooltip("Terrain you break by hand drops this share of a landing's loot.")]
        public float handLoot = 0.45f;
        [Tooltip("Loot factor units of meat a fox drops.")]
        public float foxMeat = 9f;
        [Tooltip("Loot factor of an animal's piece.")]
        public float animalLoot = 1.5f;

        [Header("Home")]
        [Tooltip("Walk onto this pad in front of the slingshot to get home (x half-width, z from..to).")]
        public float homePadWidth = 8f;
        public float homePadZ0 = -2.8f, homePadZ1 = 5.2f;
        [Tooltip("Seconds standing still while calling to go home.")]
        public float callTime = 1f;
        [Tooltip("The trip home: min..max s, plus per m.")]
        public float carryMin = 1.5f, carryMax = 3.2f, carryPerM = 0.008f;
        [Tooltip("Eagly (the eagle) is rescued from the cage in the HTML game; until that is ported, the call works from the start.")]
        public bool callHomeFromStart = true;

        [Header("Starting kit")]
        [Tooltip("The HTML game hands the Sword over from the half-buried chest; until chests are ported you start with it.")]
        public bool startWithSword = true;

        [Header("Camp & slingshot")]
        public float slingForkZ = -2.1f;
        public float slingRestBack = 1.7f;
        public float slingSeatY = 1.8f;

        [Header("Misc")]
        [Tooltip("Craters fade after this many seconds.")]
        public float craterLife = 240f;
        public int craterMax = 60;

        public bool InBounds(float x, float z, float pad = 0) => x > minX + pad && x < maxX - pad && z > minZ + pad && z < maxZ - pad;
    }
}
