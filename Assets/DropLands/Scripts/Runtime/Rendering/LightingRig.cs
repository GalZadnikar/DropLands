using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// Pushes the VisualTheme into the DropLands shaders (sun, hemisphere ambient, fog) and mirrors it into Unity's own
    /// lighting (main light, trilight ambient, linear fog, camera clear colour) so materials an artist brings in
    /// (URP Lit, Toony Colors...) sit in the same light. Runs in edit mode too, so the scene previews the real look.
    /// </summary>
    [ExecuteAlways]
    public class LightingRig : MonoBehaviour
    {
        public VisualTheme theme;
        public Light sun;
        public Camera targetCamera;
        [Tooltip("Fog start/end in m from the camera. The game sets it every frame like the HTML (camera distance + theme offsets).")]
        public Vector2 fogRange = new Vector2(120f, 380f);

        static readonly int LightDir = Shader.PropertyToID("_DL_LightDir");
        static readonly int LightColor = Shader.PropertyToID("_DL_LightColor");
        static readonly int AmbGround = Shader.PropertyToID("_DL_AmbGround");
        static readonly int AmbSky = Shader.PropertyToID("_DL_AmbSky");
        static readonly int FogColor = Shader.PropertyToID("_DL_FogColor");
        static readonly int FogRange = Shader.PropertyToID("_DL_FogRange");
        static readonly int Toon = Shader.PropertyToID("_DL_Toon");
        static readonly int Rim = Shader.PropertyToID("_DL_Rim");
        static readonly int RimShape = Shader.PropertyToID("_DL_RimShape");
        static readonly int ShadowTint = Shader.PropertyToID("_DL_ShadowTint");
        static readonly int Outline = Shader.PropertyToID("_DL_Outline");

        void OnEnable() => Apply();
        void LateUpdate() => Apply();
        void OnValidate() => Apply();

        public void Apply()
        {
            if (theme == null) return;
            ApplyGlobals(theme, fogRange);
            if (sun != null)
            {
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.LookRotation(-theme.SunDirUnity);
                sun.color = theme.sunColor;
                sun.intensity = theme.sunIntensity * 1.6f;
                sun.shadows = theme.realtimeShadows ? LightShadows.Soft : LightShadows.None;
                sun.shadowStrength = theme.shadowStrength;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = theme.ambientSky;
            RenderSettings.ambientEquatorColor = Color.Lerp(theme.ambientGround, theme.ambientSky, 0.5f);
            RenderSettings.ambientGroundColor = theme.ambientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = theme.fogColor;
            RenderSettings.fogStartDistance = fogRange.x;
            RenderSettings.fogEndDistance = fogRange.y;
            if (targetCamera != null)
            {
                targetCamera.clearFlags = CameraClearFlags.SolidColor;
                targetCamera.backgroundColor = theme.fogColor;
            }
        }

        /// <summary>Shader globals only (also used by the editor so prefabs preview correctly).</summary>
        public static void ApplyGlobals(VisualTheme t, Vector2 fog)
        {
            Vector3 d = t.SunDirUnity;
            Shader.SetGlobalVector(LightDir, new Vector4(d.x, d.y, d.z, 0));
            Shader.SetGlobalVector(LightColor, new Vector4(t.sunColor.r * t.sunIntensity, t.sunColor.g * t.sunIntensity, t.sunColor.b * t.sunIntensity, 1));
            Shader.SetGlobalVector(AmbGround, (Vector4)t.ambientGround);
            Shader.SetGlobalVector(AmbSky, (Vector4)t.ambientSky);
            Shader.SetGlobalVector(FogColor, (Vector4)t.fogColor);
            Shader.SetGlobalVector(FogRange, new Vector4(fog.x, fog.y, 0, 0));
            Shader.SetGlobalVector(Toon, new Vector4(t.toonAmount, t.rampThreshold, t.rampSmoothing, t.realtimeShadows ? 1f : 0f)); // URP already applies the sun's shadowStrength
            Shader.SetGlobalVector(Rim, new Vector4(t.rimColor.r, t.rimColor.g, t.rimColor.b, t.rimStrength));
            Shader.SetGlobalVector(RimShape, new Vector4(t.rimMin, Mathf.Max(t.rimMin + 0.01f, t.rimMax), t.shadeSaturation, t.shadowTintAmount));
            Shader.SetGlobalVector(ShadowTint, (Vector4)t.shadowTint);
            Shader.SetGlobalVector(Outline, new Vector4(t.outlineWidth, t.outlineDarkness, 0, 0));
        }
    }
}
