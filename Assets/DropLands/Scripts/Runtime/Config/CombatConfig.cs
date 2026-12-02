using UnityEngine;

namespace DropLands
{
    /// <summary>The hero, hitting things and getting hit (HTML: config.js HEAVY, FOX, PLAYER_SPEED, SHOCK_MULT ...; main.js MELEE_REACH).</summary>
    [CreateAssetMenu(menuName = "DropLands/Config/Combat", fileName = "Combat")]
    public class CombatConfig : ScriptableObject
    {
        [Header("Hero")]
        public float playerSpeed = 9f;
        [Tooltip("The hero's model scale (it keeps one size; Body evolutions show as armour).")]
        public float heroScale = 1.3f;
        [Tooltip("Collision radius x hero scale.")]
        public float heroRadius = 0.45f;
        [Tooltip("Hip height in hero model units (seating in the pouch).")]
        public float hip = 0.72f;
        [Tooltip("Walking climbs ramps and bumps up to this, not cliffs.")]
        public float stepUp = 0.8f;
        public float gravity = 36f;
        [Tooltip("Upward speed when stepping off an edge.")]
        public float hopOff = 4.5f;
        [Tooltip("Things on the same level are within this height.")]
        public float sameLevel = 2.2f;

        [Header("Landing blast")]
        [Tooltip("The landing shockwave hits everything in its radius for this many times your weapon damage.")]
        public float shockMult = 4f;

        [Header("Melee reach (edge to edge, m)")]
        public float reachStatic = 1.2f;
        public float reachAnimal = 1.3f;
        public float reachFox = 2.0f;
        public float reachMonster = 1.5f;
        [Tooltip("Bow and Staff hit anything peaceful from this close.")]
        public float peacefulReach = 7f;

        [Header("Heavy attacks (every Nth auto-attack)")]
        public int heavyEvery = 3;
        public float swordHeavyMult = 2.5f;
        [Tooltip("Walking longer than this (s) or farther (m) loses the combo.")]
        public float swordGraceTime = 0.6f;
        public float swordGraceDist = 2f;
        public float heavyHitstop = 0.07f;
        public float heavyShake = 0.28f;

        [Header("Foxes")]
        [Tooltip("Bite damage at zone HP factor k: this x the enemy damage scale (a tenth of the Body HP at that zone).")]
        public float foxDamage = 10f;
        public float foxAggro = 11f;
        [Tooltip("A calm roaming fox attacks if you walk this close.")]
        public float foxGround = 5f;
        public float foxLeash = 26f;
        public float foxSpeed = 6.5f;
        [Tooltip("Seconds of visible crouch + red bite marker before the bite lands.")]
        public float foxWindup = 0.42f;
        public float foxCooldown = 1.3f;
        public float foxBiteRange = 1.15f;
        [Tooltip("A pack fox calls for help at this share of its HP...")]
        public float packCallAt = 0.5f;
        [Tooltip("...and calm pack members this close come.")]
        public float packCallRadius = 10f;
        public float packHowlTime = 0.6f;
        public float packWander = 3f;
        public float soloWander = 8f;

        [Header("Water")]
        [Tooltip("Share of max HP lost per second in deep water.")]
        public float waterDrain = 0.08f;
        public float waterSinkIn = 1.6f;
        public float waterDepth = 2.7f;
        public float waterSpeed = 0.55f;
        [Tooltip("Landing deep in water: below this blast share, just a splash.")]
        public float waterNoBlast = 0.06f;

        [Header("Death")]
        [Tooltip("Share of each carried resource that waits at the death spot.")]
        public float dropKeep = 0.5f;
        [Tooltip("The older pile stays if it is worth this much more than the new one.")]
        public float dropSimilar = 1.25f;
        public float dropReach = 1.2f;

        public float HeroR => heroRadius * heroScale;
    }
}
