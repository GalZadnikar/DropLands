using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// Puts a Quick Outline (Assets/QuickOutline) on a character so it pops against the ground and trees. Used for
    /// the hero and the weapon in its hand. Width, colour and "through objects" are the VisualTheme's Hero outline values.
    /// </summary>
    public static class CharacterOutline
    {
        public static void Apply(GameObject go, VisualTheme theme)
        {
            if (go == null || theme == null) return;
            var o = go.GetComponent<global::Outline>();
            if (theme.heroOutlineWidth <= 0) { if (o != null) o.enabled = false; return; }
            if (o == null) o = go.AddComponent<global::Outline>();
            o.enabled = true;
            o.OutlineMode = theme.heroOutlineThroughObjects ? global::Outline.Mode.OutlineAll : global::Outline.Mode.OutlineVisible;
            o.OutlineColor = theme.heroOutlineColor;
            o.OutlineWidth = theme.heroOutlineWidth;
        }
    }
}
