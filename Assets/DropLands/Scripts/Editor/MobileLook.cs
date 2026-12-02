using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DropLands.EditorTools
{
    /// <summary>
    /// DropLands > Apply Mobile Look: the polished hybrid-casual look on top of the HTML base.
    /// - VisualTheme_Mobile: cel ramp, cool saturated shade, soft real-time sun shadows, rim light, outlines on characters.
    /// - URP: 4x MSAA (crisp flat edges, cheap on phone GPUs), one shadow cascade at 1024 on mobile / two at 2048 on PC,
    ///   shadows only as far as the play view needs, HDR so only real glows bloom.
    /// - Quality: phones use the "Mobile" level.
    /// - Post-processing (Data/Art/PostProcess_Mobile.asset): a gentle bloom on glows, a little contrast and saturation,
    ///   a soft vignette, no tonemapping (keeps the palette exact).
    /// Every value is an asset field, so an artist can tune it; VisualTheme_HTML is the untouched prototype look.
    /// </summary>
    public static class MobileLook
    {
        const string ProfilePath = HtmlImporter.Root + "/Data/Art/PostProcess_Mobile.asset";

        public static void InitMobileTheme(VisualTheme t)
        {
            t.sunColor = new Color(1f, 0.94f, 0.82f);
            t.sunIntensity = 0.56f;
            t.ambientSky = new Color(0.58f, 0.65f, 0.80f);
            t.ambientGround = new Color(0.44f, 0.40f, 0.37f);
            t.toonAmount = 1f;
            t.rampThreshold = 0.08f;
            t.rampSmoothing = 0.1f;
            t.shadeSaturation = 0.25f;
            t.shadowTint = new Color(0.74f, 0.8f, 1f);
            t.shadowTintAmount = 0.8f;
            t.realtimeShadows = true;
            t.shadowStrength = 0.65f;
            t.blobShadowStrength = 0.55f;
            t.rimColor = new Color(1f, 0.96f, 0.86f);
            t.rimStrength = 0.28f;
            t.rimMin = 0.55f;
            t.rimMax = 0.95f;
            t.outlineWidth = 2.2f;
            t.outlineDarkness = 0.62f;
        }

        [MenuItem("DropLands/Apply Mobile Look (lighting, URP, post-processing)", priority = 2)]
        public static void Apply()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(HtmlImporter.ConfigPath);
            var mobile = AssetDatabase.LoadAssetAtPath<VisualTheme>(HtmlImporter.Root + "/Data/Art/VisualTheme_Mobile.asset");
            if (cfg != null && mobile != null) { cfg.theme = mobile; EditorUtility.SetDirty(cfg); }
            ConfigureUrp("Assets/Settings/Mobile_RPAsset.asset", msaa: 4, scale: 1f, shadowDist: 60, cascades: 1, res: 1024, softQuality: 1);
            ConfigureUrp("Assets/Settings/PC_RPAsset.asset", msaa: 4, scale: 1f, shadowDist: 80, cascades: 2, res: 2048, softQuality: 2);
            SetPhoneQuality();
            KeepOutlineNormalsExact();
            var profile = Profile();
            CreateTcp2Presets();
            ApplyToScene(cfg, profile);
            AssetDatabase.SaveAssets();
            Debug.Log("[DropLands] Mobile look applied: VisualTheme_Mobile, URP (MSAA 4x, soft sun shadows), phone quality level, post-processing volume.");
        }

        // Vertex compression must leave UV3 (the outline's smoothed normals) alone, or the outline cracks into dashes
        static void KeepOutlineNormalsExact()
        {
            const int TexCoord3 = 1 << 6; // Player Settings > Vertex Compression channel bit for UV3
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings.Length == 0) return;
            var so = new SerializedObject(settings[0]);
            var p = so.FindProperty("VertexChannelCompressionMask");
            if (p == null || (p.intValue & TexCoord3) == 0) return;
            p.intValue &= ~TexCoord3;
            so.ApplyModifiedProperties();
        }

        static void ConfigureUrp(string path, int msaa, float scale, float shadowDist, int cascades, int res, int softQuality)
        {
            var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (a == null) return;
            var so = new SerializedObject(a);
            void I(string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; }
            void F(string n, float v) { var p = so.FindProperty(n); if (p != null) p.floatValue = v; }
            void B(string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; }
            I("m_MSAA", msaa);
            F("m_RenderScale", scale);
            B("m_SupportsHDR", true);
            B("m_MainLightShadowsSupported", true);
            I("m_MainLightShadowmapResolution", res);
            F("m_ShadowDistance", shadowDist);
            I("m_ShadowCascadeCount", cascades);
            B("m_SoftShadowsSupported", true);
            I("m_SoftShadowQuality", softQuality);
            F("m_ShadowDepthBias", 1f);
            F("m_ShadowNormalBias", 0.6f);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(a);
        }

        static void SetPhoneQuality()
        {
            int mobile = System.Array.IndexOf(QualitySettings.names, "Mobile");
            if (mobile < 0) return;
            var qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (qs.Length == 0) return;
            var so = new SerializedObject(qs[0]);
            var map = so.FindProperty("m_PerPlatformDefaultQuality");
            if (map == null) return;
            for (int i = 0; i < map.arraySize; i++)
            {
                var e = map.GetArrayElementAtIndex(i);
                var key = e.FindPropertyRelative("first");
                if (key != null && (key.stringValue == "Android" || key.stringValue == "iPhone")) e.FindPropertyRelative("second").intValue = mobile;
            }
            so.ApplyModifiedProperties();
        }

        static T Comp<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (p.TryGet<T>(out var c)) return c;
            c = p.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }

        // Toony Colors Pro 2 presets for TEXTURED artist assets (Hybrid Shader 2 has no vertex colours, so the generated
        // placeholders keep DropLands/FlatLit). Tuned to sit next to VisualTheme_Mobile: same cool shade, rim and outline.
        // Created once; after that the materials belong to the artist.
        const string Tcp2Dir = HtmlImporter.Root + "/Art/Materials/TCP2";

        [MenuItem("DropLands/Create Toony Colors Pro 2 presets", priority = 3)]
        public static void CreateTcp2Presets()
        {
            var plain = Shader.Find("Toony Colors Pro 2/Hybrid Shader 2");
            var outlined = Shader.Find("Toony Colors Pro 2/Hybrid Shader 2 (Outline)");
            if (plain == null || outlined == null) { Debug.LogWarning("[DropLands] Toony Colors Pro 2 Hybrid Shader 2 not found; presets skipped."); return; }
            if (!AssetDatabase.IsValidFolder(Tcp2Dir)) AssetDatabase.CreateFolder(HtmlImporter.Root + "/Art/Materials", "TCP2");
            Tcp2(Tcp2Dir + "/TCP2_Mobile_Props.mat", plain, false);
            Tcp2(Tcp2Dir + "/TCP2_Mobile_Characters_Outline.mat", outlined, true);
            // TCP2's outline pass uses the "Outline" LightMode, which URP only draws through a Render Objects feature
            foreach (var r in new[] { "Assets/Settings/Mobile_Renderer.asset", "Assets/Settings/PC_Renderer.asset" }) EnsureOutlineFeature(r);
        }

        static void EnsureOutlineFeature(string path)
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (data == null) return;
            foreach (var f in data.rendererFeatures) if (f != null && f.name == "TCP2 Outline") return;
            var feature = ScriptableObject.CreateInstance<RenderObjects>();
            feature.name = "TCP2 Outline";
            feature.settings.Event = RenderPassEvent.AfterRenderingOpaques;
            feature.settings.filterSettings.RenderQueueType = RenderQueueType.Opaque;
            feature.settings.filterSettings.LayerMask = ~0;
            feature.settings.filterSettings.PassNames = new[] { "Outline" };
            feature.settings.overrideMode = RenderObjects.RenderObjectsSettings.OverrideMaterialMode.None; // draw the material's own Outline pass
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            so.ApplyModifiedProperties();
            data.SetDirty();
            EditorUtility.SetDirty(data);
        }

        static void Tcp2(string path, Shader shader, bool outline)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return; // never overwrite the artist's tuning
            var m = new Material(shader);
            void F(string n, float v) { if (m.HasProperty(n)) m.SetFloat(n, v); }
            void C(string n, Color v) { if (m.HasProperty(n)) m.SetColor(n, v); }
            C("_BaseColor", Color.white);
            // The rig drives the Unity sun at sunIntensity x 1.6; these colours bring TCP2 back to the DropLands balance
            // (lit = ambient + sunIntensity) so textured props sit next to the vertex-coloured world.
            C("_HColor", new Color(0.64f, 0.61f, 0.56f));    // lit side: warm, like the sun colour
            C("_SColor", new Color(0.10f, 0.12f, 0.22f));    // shade: ambient plus a little cool blue (theme shadowTint)
            F("_RampThreshold", 0.55f);
            F("_RampSmoothing", 0.08f);                       // soft cel edge (theme rampSmoothing)
            F("_ShadowColorLightAtten", 1f);                  // sun shadows take the shade colour
            F("_UseRim", 1f);
            C("_RimColor", new Color(1f, 0.96f, 0.86f, 0.45f));
            F("_RimMin", 0.55f); F("_RimMax", 0.95f);
            F("_IndirectIntensity", 1f);
            F("_UseFresnelReflections", 0f); F("_UseReflections", 0f); F("_UseSpecular", 0f);
            F("_UseMobileMode", 1f);
            if (outline)
            {
                F("_UseOutline", 1f);
                F("_OutlineWidth", 8f);                         // about the same thickness as the DropLands outline
                C("_OutlineColor", new Color(0.16f, 0.13f, 0.12f, 1f));
            F("_OutlineLightingTypeURP", 0f);
            }
            AssetDatabase.CreateAsset(m, path);
            MaterialEditor.ApplyMaterialPropertyDrawers(m); // turns on the shader keywords behind the toggles
            EditorUtility.SetDirty(m);
        }

        static VolumeProfile Profile()
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            bool fresh = p == null;
            if (fresh) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, ProfilePath); }
            if (fresh || !p.Has<Bloom>())
            {
                var b = Comp<Bloom>(p);
                b.threshold.Override(1.25f); b.intensity.Override(0.45f); b.scatter.Override(0.55f); b.tint.Override(new Color(1f, 0.93f, 0.82f));
            }
            if (fresh || !p.Has<ColorAdjustments>())
            {
                var c = Comp<ColorAdjustments>(p);
                c.contrast.Override(6f); c.saturation.Override(6f); c.postExposure.Override(0f);
            }
            if (fresh || !p.Has<Vignette>())
            {
                var v = Comp<Vignette>(p);
                v.intensity.Override(0.18f); v.smoothness.Override(0.5f); v.color.Override(new Color(0.08f, 0.1f, 0.2f));
            }
            if (fresh || !p.Has<Tonemapping>())
            {
                var t = Comp<Tonemapping>(p);
                t.mode.Override(TonemappingMode.None);
            }
            EditorUtility.SetDirty(p);
            return p;
        }

        public static void ApplyToScene(GameConfig cfg, VolumeProfile profile = null)
        {
            profile ??= Profile();
            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (data == null) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.None; // MSAA from the URP asset does the edges
                data.renderShadows = true;
                cam.allowMSAA = true;
                cam.allowHDR = true;
            }
            var vgo = GameObject.Find("Post Processing");
            if (vgo == null) vgo = new GameObject("Post Processing");
            var vol = vgo.GetComponent<Volume>();
            if (vol == null) vol = vgo.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 0; vol.sharedProfile = profile;
            var rig = Object.FindFirstObjectByType<LightingRig>();
            if (rig != null && cfg != null) { rig.theme = cfg.theme; rig.Apply(); EditorUtility.SetDirty(rig); }
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }
    }
}
