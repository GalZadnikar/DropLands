using System;
using System.Collections.Generic;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// The root of all DropLands data. Every ScriptableObject the game uses hangs off this asset, so swapping any of
    /// them (a cheaper balance for a test, a different art set) is one drag and drop.
    /// </summary>
    [CreateAssetMenu(menuName = "DropLands/Game Config", fileName = "GameConfig", order = -100)]
    public class GameConfig : ScriptableObject
    {
        [Header("Balance")]
        public ProgressionConfig progression;
        public CombatConfig combat;
        public AimConfig aim;
        public CameraConfig cameraShots;
        public WorldRules world;

        [Header("Content")]
        public WorldLayout layout;
        public ResourceDefinition wood, stone, meat;
        public UpgradeDefinition slingUpgrade, bodyUpgrade, weaponUpgrade;
        public WeaponDefinition hands, sword;
        public EntityDefinition tree, rock, ruin, altar, sheep, cow, fox;

        [Header("Art")]
        public VisualTheme theme;
        public UIStyle ui;
        public AudioLibrary audio;
        public PrimitiveLibrary primitives;
        [Tooltip("Variant key: variant = Body evolution (0-4), look = 1 once Body is upgraded (leather), else 0.")]
        public EntityVisual hero;
        [Tooltip("Variant key: variant = Slingshot evolution (0-4), look = 1 once the Slingshot is upgraded, else 0.")]
        public EntityVisual slingshot;
        public EntityVisual camp;
        public EntityVisual campFire;
        public EntityVisual mountain;
        public EntityVisual tower;
        public EntityVisual approach;
        public EntityVisual ground;
        public EntityVisual plateaus;
        [Tooltip("Optional scenery that is only for looks (grass tufts, bushes, flowers). Placed once at the valley origin.")]
        public EntityVisual dressing;
        [Tooltip("Optional particle effects (landing, hits, pickups...). Empty: only the built-in block effects play.")]
        public FxSet fx;

        [Header("Art set (this config only)")]
        [Tooltip("Gives an Entity, Resource (its loot piece) or Weapon a different look in THIS config, without touching the shared balance asset. This is how a second art set reuses the same numbers.")]
        public List<VisualOverride> visualOverrides = new List<VisualOverride>();

        [Serializable]
        public class VisualOverride
        {
            public string label;
            [Tooltip("An EntityDefinition, ResourceDefinition or WeaponDefinition.")]
            public ScriptableObject target;
            public EntityVisual visual;
        }

        Dictionary<ScriptableObject, EntityVisual> overrideMap;
        void OnEnable() { overrideMap = null; }
        void OnValidate() { overrideMap = null; }

        EntityVisual Lookup(ScriptableObject target, EntityVisual fallback)
        {
            if (target == null) return fallback;
            if (overrideMap == null)
            {
                overrideMap = new Dictionary<ScriptableObject, EntityVisual>();
                if (visualOverrides != null)
                    foreach (var o in visualOverrides) if (o != null && o.target != null && o.visual != null) overrideMap[o.target] = o.visual;
            }
            return overrideMap.TryGetValue(target, out var v) ? v : fallback;
        }

        /// <summary>The look of a thing in this config (its override, else the definition's own visual).</summary>
        public EntityVisual Visual(EntityDefinition d) => Lookup(d, d != null ? d.visual : null);
        public EntityVisual Visual(WeaponDefinition d) => Lookup(d, d != null ? d.visual : null);
        public EntityVisual PickupVisual(ResourceDefinition d) => Lookup(d, d != null ? d.pickupVisual : null);

        public ResourceDefinition Resource(ResourceKind k) => k == ResourceKind.Wood ? wood : k == ResourceKind.Stone ? stone : meat;
        public UpgradeDefinition Upgrade(UpgradeKind k) => k == UpgradeKind.Slingshot ? slingUpgrade : k == UpgradeKind.Body ? bodyUpgrade : weaponUpgrade;
    }
}
