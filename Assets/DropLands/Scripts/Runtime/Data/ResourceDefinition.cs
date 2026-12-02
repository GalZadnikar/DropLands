using UnityEngine;

namespace DropLands
{
    public enum ResourceKind { Wood, Stone, Meat }

    /// <summary>A resource (wood, stone, meat): its name, icon and how its loot looks.</summary>
    [CreateAssetMenu(menuName = "DropLands/Resource", fileName = "Resource")]
    public class ResourceDefinition : ScriptableObject
    {
        public ResourceKind kind;
        public string displayName = "Wood";
        [Tooltip("UI icon. Empty: the emoji below is shown.")]
        public Sprite icon;
        public string emoji = "🪵";
        public Color uiColor = new Color(0.78f, 0.54f, 0.29f);
        [Tooltip("The piece lying on the ground and flying into the bag (variant key: look 1-4 = from farther out).")]
        public EntityVisual pickupVisual;
    }
}
