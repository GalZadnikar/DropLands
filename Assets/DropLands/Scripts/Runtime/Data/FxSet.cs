using System;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// ART SLOT. Particle effects for the moments of the core loop. Every slot is optional: drop in any prefab with
    /// particle systems (it is spawned, left to play, then removed after "Life" seconds). The built-in block effects of
    /// the prototype (rings, chunks, craters) still play underneath; "Built-in Chunks" turns the flying blocks down.
    /// Per-thing effects (a tree's wood chips, a rock's dust) are on each EntityVisual: Hit Fx and Break Fx.
    /// </summary>
    [CreateAssetMenu(menuName = "DropLands/Art/Fx Set", fileName = "FxSet")]
    public class FxSet : ScriptableObject
    {
        [Serializable]
        public class Fx
        {
            public GameObject prefab;
            public float scale = 1f;
            [Tooltip("Metres, x right, y up, z forward (Unity space).")]
            public Vector3 offset;
            public float life = 4f;
            public bool Has => prefab != null;
        }

        [Header("Slingshot and landing")]
        [Tooltip("When the hero leaves the slingshot.")]
        public Fx launch = new Fx();
        [Tooltip("Follows the hero through the air (a trail).")]
        public Fx flightTrail = new Fx();
        [Tooltip("The meteor landing. Its size also grows with the blast radius (Scale = size at a 10 m blast).")]
        public Fx landing = new Fx();
        [Tooltip("Added on top for a heavy landing (upgraded Body).")]
        public Fx landingHeavy = new Fx();
        public Fx waterSplash = new Fx();

        [Header("Fighting")]
        [Tooltip("A heavy (combo) sword hit, at the target.")]
        public Fx heavyHit = new Fx();
        [Tooltip("On the hero when a fox bites.")]
        public Fx heroHurt = new Fx();
        public Fx heroDeath = new Fx();
        [Tooltip("Where the fox bite lands.")]
        public Fx foxBite = new Fx();

        [Header("Loot and home")]
        [Tooltip("On the hero for every piece of loot collected.")]
        public Fx pickupCollect = new Fx();
        [Tooltip("At the camp when the bag is delivered.")]
        public Fx deliver = new Fx();
        public Fx upgrade = new Fx();
        [Tooltip("An upgrade that changes the look (every 5th level).")]
        public Fx upgradeMajor = new Fx();

        [Header("Sound")]
        [Tooltip("Many effect packs put their own sounds in the prefabs. Off: they stay silent and only the game's sounds (Audio Library) play.")]
        public bool playPrefabSounds = false;

        [Header("Built-in block effects")]
        [Tooltip("1 = all the flying block chunks of the prototype, 0 = none (rings, craters and markers always stay).")]
        [Range(0, 1)] public float builtinChunks = 1f;
    }
}
