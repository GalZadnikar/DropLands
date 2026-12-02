using System;
using System.Collections.Generic;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// ART SLOT. How one kind of thing looks. Artists: drop your prefab into "Prefab" and you are done; everything
    /// else is optional. The game places, scales, rotates, shakes and flashes whatever prefab is here.
    /// - Variants pick a different prefab for some objects (match by variant / tier / look; -1 = any). What the numbers
    ///   mean for each kind is written in "Variant key meaning" (e.g. trees: variant 0 = cone tree, 1 = round tree;
    ///   tier 1-5 = valley zone; look 1-4 = older/bigger farther out).
    /// - Animated characters: either give the prefab an Animator (parameters: Speed (float), Attack (trigger), Hit
    ///   (trigger), Sit (bool), Windup (bool)), or keep the placeholder's named pivots (Leg_L, Arm_R...) for the
    ///   built-in procedural animation.
    /// - Materials can be anything (URP Lit, Toony Colors...). DropLands/FlatLit matches the HTML look exactly.
    /// </summary>
    [CreateAssetMenu(menuName = "DropLands/Art/Entity Visual", fileName = "Visual")]
    public class EntityVisual : ScriptableObject
    {
        [TextArea(2, 6)] public string variantKeyMeaning;

        [Tooltip("The default look.")]
        public GameObject prefab;
        public List<Variant> variants = new List<Variant>();

        [Header("After it is destroyed (stump, rubble). Empty = nothing stays.")]
        public GameObject deadPrefab;
        public List<Variant> deadVariants = new List<Variant>();

        [Header("Placement")]
        [Tooltip("Multiplies the game's own scale for this thing.")]
        public float scale = 1f;
        public Vector3 offset;
        [Tooltip("Extra yaw (degrees), for meshes authored facing another way.")]
        public float yawOffset;

        [Header("Feel")]
        [Tooltip("Hit flash strength (HTML emissive while hit).")]
        public float hitFlash = 0.6f;
        [Tooltip("Shake on hit (radians or metres, as in the HTML code).")]
        public float hitShake = 0.5f;
        public float hitShakeSpeed = 50f;
        [Tooltip("On: it tilts when hit (trees). Off: it jiggles sideways (rocks, ruins).")]
        public bool shakeTilts = true;
        [Tooltip("Optional particle prefab spawned when it breaks (plays on top of the built-in chunks).")]
        public GameObject breakFx;
        [Tooltip("Optional particle prefab spawned on every hit.")]
        public GameObject hitFx;
        [Tooltip("Size of the two effects above.")]
        public float fxScale = 1f;
        [Tooltip("Height above the ground the hit effect appears at.")]
        public float hitFxHeight = 1f;

        [Header("Hero only")]
        [Tooltip("Moves an Animator-driven hero while it sits in the slingshot pouch (metres at scale 1; x right, y up, z forward).")]
        public Vector3 seatedOffset;

        [Serializable]
        public class Variant
        {
            public string label;
            [Tooltip("-1 = any")] public int variant = -1;
            [Tooltip("-1 = any")] public int tier = -1;
            [Tooltip("-1 = any")] public int look = -1;
            public GameObject prefab;
        }

        public GameObject Resolve(int variant = -1, int tier = -1, int look = -1) => Pick(variants, prefab, variant, tier, look);
        public GameObject ResolveDead(int variant = -1, int tier = -1, int look = -1) => Pick(deadVariants, deadPrefab, variant, tier, look);

        static GameObject Pick(List<Variant> list, GameObject fallback, int variant, int tier, int look)
        {
            GameObject best = fallback;
            int bestScore = -1;
            if (list == null) return best;
            foreach (var v in list)
            {
                if (v == null || v.prefab == null) continue;
                if (v.variant >= 0 && v.variant != variant) continue;
                if (v.tier >= 0 && v.tier != tier) continue;
                if (v.look >= 0 && v.look != look) continue;
                int score = (v.variant >= 0 ? 4 : 0) + (v.tier >= 0 ? 2 : 0) + (v.look >= 0 ? 1 : 0);
                if (score > bestScore) { bestScore = score; best = v.prefab; }
            }
            return best;
        }
    }
}
