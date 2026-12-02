using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// ART SLOT. The look of the world: sun, ambient, fog and the palette of things that are drawn from code (ground,
    /// cliffs, water, effects). Colours are the HTML game's own numbers and show on screen exactly as picked.
    /// Changes apply live (LightingRig), also in edit mode.
    /// </summary>
    [CreateAssetMenu(menuName = "DropLands/Art/Visual Theme", fileName = "VisualTheme")]
    public class VisualTheme : ScriptableObject
    {
        [Header("Sun (direction in HTML space: x right, y up, z toward the camera)")]
        public Vector3 sunDirection = new Vector3(0.45f, 0.8f, 0.35f);
        public Color sunColor = new Color(1f, 0.95f, 0.85f);
        public float sunIntensity = 0.78f;

        [Header("Ambient (hemisphere)")]
        public Color ambientGround = new Color(0.42f, 0.40f, 0.36f);
        public Color ambientSky = new Color(0.62f, 0.70f, 0.82f);

        [Header("Fog / sky")]
        public Color fogColor = new Color(0.68f, 0.84f, 0.95f);
        [Tooltip("Fog starts/ends this far past the camera's look-at point.")]
        public Vector2 fogOffset = new Vector2(70f, 520f);
        [Tooltip("At the slingshot the fog moves out with the reach: start = max(offset.x, range x a), end = max(offset.y, range x b + c).")]
        public Vector3 aimFogFromRange = new Vector3(0.6f, 1.3f, 100f);

        [Header("Ground (zone colours by distance, every 95 m)")]
        public Color[] zoneColors =
        {
            new Color(0.47f, 0.72f, 0.34f), new Color(0.36f, 0.62f, 0.30f), new Color(0.45f, 0.52f, 0.28f),
            new Color(0.50f, 0.44f, 0.32f), new Color(0.36f, 0.32f, 0.34f),
        };
        public float zoneSpan = 95f;
        [Tooltip("How much each 4 m ground square differs from its neighbours (0.12 = the prototype's patchwork, 0 = none).")]
        [Range(0, 0.3f)] public float groundNoise = 0.12f;
        [Tooltip("Off: flat-shaded squares like the prototype. On: smooth rolling ground with blended zone colours (for textured ground).")]
        public bool groundSmooth = false;
        public Color[] cliffBands = { new Color(0.55f, 0.48f, 0.42f), new Color(0.62f, 0.55f, 0.47f), new Color(0.5f, 0.44f, 0.4f) };
        public Color rampTop = new Color(0.72f, 0.6f, 0.42f);
        public Color rampSide = new Color(0.52f, 0.45f, 0.38f);
        public Color rampSteps = new Color(0.62f, 0.5f, 0.35f);

        [Header("Water")]
        public Color water = new Color(0.32f, 0.62f, 0.86f);
        public float waterGlow = 0.25f;
        public Color sand = new Color(0.85f, 0.8f, 0.6f);
        public float sandGlow = 0.1f;

        [Header("Slingshot bands and pouch (by evolution)")]
        public Color bandColor = new Color(0.35f, 0.2f, 0.12f);
        public Color bandColorEvolved = new Color(0.9f, 0.3f, 0.2f);
        public Color bandColorTop = new Color(0.8f, 0.4f, 1f);
        public Color pouchColor = new Color(0.42f, 0.26f, 0.14f);
        public Color pouchLip = new Color(0.36f, 0.22f, 0.12f);

        [Header("Effects")]
        public Color blastRing = new Color(1f, 0.95f, 0.8f);
        public Color blastRingOuter = new Color(1f, 0.7f, 0.3f);
        public Color blastDirt = new Color(0.55f, 0.42f, 0.28f);
        public Color blastSparks = new Color(1f, 0.85f, 0.5f);
        public Color crater = new Color(0.3f, 0.22f, 0.14f);
        public Color aimPin = new Color(1f, 0.5f, 0.2f);
        public Color biteMarker = new Color(1f, 0.25f, 0.05f);
        public Color deathBeacon = new Color(1f, 0.3f, 0.22f);
        public Color heavySpark = new Color(1f, 0.85f, 0.45f);

        [Header("Toon layer (all 0 = the HTML prototype exactly)")]
        [Tooltip("0 = smooth HTML lighting, 1 = cel-shaded steps.")]
        [Range(0, 1)] public float toonAmount = 0f;
        [Tooltip("Where light turns to shade (-1..1, the sun's angle on the surface).")]
        [Range(-1, 1)] public float rampThreshold = 0.1f;
        [Tooltip("How soft that edge is.")]
        [Range(0.001f, 1)] public float rampSmoothing = 0.12f;
        [Tooltip("Shaded parts get this much more saturated (instead of going grey).")]
        [Range(0, 1)] public float shadeSaturation = 0f;
        [Tooltip("Colour the shade is tinted with (cool shadows read well on phones).")]
        public Color shadowTint = new Color(0.78f, 0.82f, 1f);
        [Range(0, 1)] public float shadowTintAmount = 0f;

        [Header("Real-time shadows (the sun)")]
        public bool realtimeShadows = false;
        [Tooltip("How dark cast shadows are in the DropLands shaders (Unity's light gets the same strength).")]
        [Range(0, 1)] public float shadowStrength = 0.75f;
        [Tooltip("Multiplies the round blob shadows under the hero, animals and foxes.")]
        [Range(0, 1)] public float blobShadowStrength = 1f;

        [Header("Rim light")]
        public Color rimColor = new Color(1f, 0.95f, 0.85f);
        [Range(0, 1)] public float rimStrength = 0f;
        [Range(0, 1)] public float rimMin = 0.55f;
        [Range(0, 1)] public float rimMax = 0.95f;

        [Header("Outline (DropLands/FlatLitOutline materials: characters, loot)")]
        [Tooltip("Width in thousandths of the screen height.")]
        [Range(0, 6)] public float outlineWidth = 0f;
        [Range(0, 1)] public float outlineDarkness = 0.65f;

        [Header("Hero outline (Quick Outline)")]
        [Tooltip("0 = no outline. About 1/1000 of the screen height per unit.")]
        [Range(0, 10)] public float heroOutlineWidth = 2.5f;
        public Color heroOutlineColor = new Color(0.08f, 0.06f, 0.1f, 1f);
        [Tooltip("On: the outline also shows where trees or rocks hide the hero (a silhouette). Off: only around the visible parts.")]
        public bool heroOutlineThroughObjects = true;

        [Header("Materials (DropLands/FlatLit). The importer creates them.")]
        public Material opaque;
        public Material transparent;
        public Material outlined;

        /// <summary>Unity-space direction to the sun.</summary>
        public Vector3 SunDirUnity => Js.ToUnity(sunDirection).normalized;
    }
}
