using UnityEngine;

namespace DropLands
{
    /// <summary>ART SLOT. The HUD's look (HTML: style.css variables). Sprites are optional: empty ones use generated rounded shapes.</summary>
    [CreateAssetMenu(menuName = "DropLands/Art/UI Style", fileName = "UIStyle")]
    public class UIStyle : ScriptableObject
    {
        public Font font;
        [Tooltip("Font for emoji icons when a resource/upgrade has no sprite (leave empty for the OS emoji font).")]
        public Font emojiFont;

        [Header("Colours (style.css)")]
        public Color panel = new Color(18 / 255f, 26 / 255f, 22 / 255f, 0.78f);
        public Color text = new Color(0.957f, 0.945f, 0.902f);
        public Color muted = new Color(0.725f, 0.761f, 0.69f);
        public Color accent = new Color(1f, 0.812f, 0.29f);
        public Color good = new Color(0.49f, 0.863f, 0.416f);
        public Color danger = new Color(1f, 0.353f, 0.29f);
        public Color hpFill = new Color(0.45f, 0.75f, 0.27f);
        public Color hpLow = new Color(0.89f, 0.34f, 0.18f);
        public Color enemyHp = new Color(0.85f, 0.2f, 0.16f);
        public Color envHp = new Color(0.89f, 0.64f, 0.17f);

        [Header("Sprites (optional)")]
        public Sprite panelSprite;
        public Sprite pillSprite;
        public Sprite circleSprite;
        public Sprite homeButtonIcon;
        public Sprite bagIcon;
        public Sprite settingsIcon;

        [Header("Sizes (CSS px at a 844 px tall screen)")]
        public float chipFont = 15f;
        public float cardFont = 14f;
        public float floatFont = 18f;
    }
}
