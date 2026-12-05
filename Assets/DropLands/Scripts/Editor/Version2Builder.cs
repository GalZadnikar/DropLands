using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DropLands.EditorTools
{
    /// <summary>
    /// DropLands > Version 2: a second art set on the same game. It builds
    ///   Scenes/DropLands_Version2.unity  (a copy of the DropLands scene)
    ///   Data/V2/GameConfig_V2.asset      (shares every balance asset with GameConfig; only the art differs)
    ///   Art/V2/...                       (prefabs, materials, animator controllers, ground meshes)
    /// from the asset packs in the project: KayKit Adventurers (hero, weapons), Quirky Series (animals), EmaceArt Tiny
    /// Forest (trees, rocks, grass), Hand-painted Grass and Ground Textures (ground), Epic Toon FX (effects).
    /// Pack assets are never changed: every V2 prefab is a small wrapper around the pack's prefab with DropLands
    /// materials (so the theme's toon shading, shadows, fog and the hit flash work on them).
    /// "Build" only creates what is missing, so anything an artist changed stays. The two "Rebuild/Reset" menus
    /// overwrite on purpose.
    /// </summary>
    public static class Version2Builder
    {
        const string Root = HtmlImporter.Root;
        const string ArtDir = Root + "/Art/V2";
        const string DataDir = Root + "/Data/V2";
        public const string ScenePath = Root + "/Scenes/DropLands_Version2.unity";
        public const string ConfigPath = DataDir + "/GameConfig_V2.asset";

        const string KayKit = "Assets/KayKit/Characters";
        const string KayKitPrefabs = KayKit + "/KayKit - Adventurers (for Unity)/Prefabs";
        const string KayKitClips = KayKit + "/Animations/Animations/Rig_Medium";
        const string Quirky = "Assets/Quirky Series/Ultimate Pack Vol.1/Mega Pack Vol.1";
        const string Emace = "Assets/EmaceArt/Tiny Forest Remastered";
        const string Painted = "Assets/Handpainted_Grass_and_Ground_Textures/Textures";
        const string Etfx = "Assets/Epic Toon FX/Prefabs";

        static bool rebuildArt, resetData;
        static readonly List<string> missing = new List<string>();

        [MenuItem("DropLands/Version 2/Build Version 2 (art set and scene)", priority = 60)]
        public static void Build() => Run(false, false);

        [MenuItem("DropLands/Version 2/Rebuild V2 prefabs, materials and animators (overwrites them)", priority = 61)]
        public static void RebuildArt() => Run(true, false);

        [MenuItem("DropLands/Version 2/Reset V2 look data to defaults (theme, effects, post-processing, art slots)", priority = 62)]
        public static void ResetData() => Run(false, true);

        /// <summary>Everything from scratch (both overwrites at once).</summary>
        public static void RebuildAll() => Run(true, true);

        static void Run(bool art, bool data)
        {
            rebuildArt = art; resetData = data; missing.Clear();
            var baseCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(HtmlImporter.ConfigPath);
            if (baseCfg == null) { Debug.LogError("[DropLands] Run DropLands > Import HTML Export first (GameConfig is missing)."); return; }
            if (!File.Exists(SceneBuilder.ScenePath)) { Debug.LogError("[DropLands] Run DropLands > Build Game Scene first (the DropLands scene is missing)."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var d in new[] { "/Materials", "/Meshes", "/Animation", "/Prefabs/Trees", "/Prefabs/Rocks", "/Prefabs/Animals", "/Prefabs/Hero", "/Prefabs/Weapons", "/Prefabs/Environment" })
                HtmlImporter.EnsureFolder(ArtDir + d);
            HtmlImporter.EnsureFolder(DataDir + "/Visuals");
            try
            {
                Progress("Config and theme", 0.05f);
                var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
                if (cfg == null) { AssetDatabase.CopyAsset(HtmlImporter.ConfigPath, ConfigPath); cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath); }
                var theme = Theme(baseCfg);
                if (cfg.theme == null || cfg.theme == baseCfg.theme || resetData) cfg.theme = theme;

                Progress("Ground", 0.12f);
                Ground(cfg, baseCfg);

                Progress("Trees and rocks", 0.25f);
                Override(cfg, baseCfg.tree, Trees(baseCfg), "Tree: EmaceArt Tiny Forest");
                Override(cfg, baseCfg.rock, Rocks(baseCfg), "Rock: EmaceArt Tiny Forest");

                Progress("Animals", 0.45f);
                Override(cfg, baseCfg.sheep, Sheep(baseCfg), "Sheep: Quirky Series");
                Override(cfg, baseCfg.cow, Cows(baseCfg), "Cow: Quirky Series");
                Override(cfg, baseCfg.fox, Foxes(baseCfg), "Fox: Quirky Series");

                Progress("Hero and weapons", 0.6f);
                var hero = Hero(baseCfg);
                if (cfg.hero == null || cfg.hero == baseCfg.hero || resetData) cfg.hero = hero;
                Override(cfg, baseCfg.sword, Sword(baseCfg), "Sword: KayKit");

                Progress("Grass and scenery", 0.72f);
                var dressing = Dressing(cfg);
                if (cfg.dressing == null || resetData) cfg.dressing = dressing;

                Progress("Effects", 0.85f);
                var fx = Fx();
                if (cfg.fx == null || resetData) cfg.fx = fx;
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();
                if (rebuildArt) AssetDatabase.ImportAsset(ArtDir + "/Prefabs", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate); // pick up the rebuilt animators and materials

                Progress("Scene", 0.92f);
                Scene(Post());
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
            }
            if (missing.Count > 0) Debug.LogWarning("[DropLands] Version 2: these pack assets were not found, their slots keep the base look:\n  " + string.Join("\n  ", missing));
            Debug.Log("[DropLands] Version 2 ready: " + ScenePath + " with " + ConfigPath + ".");
        }

        static void Progress(string what, float k) => EditorUtility.DisplayProgressBar("DropLands Version 2", what, k);

        // ------------------------------------------------------------------ small helpers
        static T Load<T>(string path) where T : UnityEngine.Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null && !missing.Contains(path)) missing.Add(path);
            return a;
        }

        static Bounds BoundsOf(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero); bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
            return b;
        }

        static Bounds BoundsOfPrefab(GameObject prefab)
        {
            if (prefab == null) return new Bounds(Vector3.zero, Vector3.one);
            var go = UnityEngine.Object.Instantiate(prefab, Vector3.zero, prefab.transform.rotation);
            var b = BoundsOf(go);
            UnityEngine.Object.DestroyImmediate(go);
            return b;
        }

        static Texture TexOf(Material m)
        {
            if (m == null) return null;
            foreach (var n in new[] { "_BaseMap", "_MainTex" }) if (m.HasProperty(n) && m.GetTexture(n) != null) return m.GetTexture(n);
            foreach (var n in m.GetTexturePropertyNames()) if (m.GetTexture(n) != null) return m.GetTexture(n);
            return null;
        }

        /// <summary>A DropLands/FlatLit material for a textured pack model (smooth shading, no vertex colours).</summary>
        static Material Mat(string name, Texture tex, Color tint)
        {
            string path = $"{ArtDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null && !rebuildArt) return m;
            var shader = Shader.Find("DropLands/FlatLit");
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_UseVertexColor", 0); m.DisableKeyword("_DL_VERTEXCOLOR");
            m.SetFloat("_Flat", 0); m.DisableKeyword("_DL_FLAT");
            m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1); m.SetFloat("_Cull", (float)CullMode.Back);
            m.renderQueue = (int)RenderQueue.Geometry;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// A wrapper prefab: an empty root (what the game moves, turns and scales) with the pack's prefab inside as
        /// "Model", resized, re-centred and given DropLands materials. The pack prefab stays linked and untouched.
        /// </summary>
        static GameObject Wrap(string folder, string name, GameObject src, float scale, bool centre, float sink, Func<Material, Material> remap, bool castShadows, Action<GameObject, GameObject> post = null)
        {
            string path = $"{ArtDir}/Prefabs/{folder}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !rebuildArt) return existing;
            if (src == null) return existing;
            var root = new GameObject(name);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localScale = src.transform.localScale * scale;
            if (centre)
            {
                var b = BoundsOf(root);
                model.transform.localPosition = new Vector3(-b.center.x, -b.min.y - sink, -b.center.z);
            }
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = remap(ms[i]);
                r.sharedMaterials = ms;
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c); // the game has its own collision
            post?.Invoke(root, model);
            var p = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return p;
        }

        static Transform FindDeep(Transform t, string name)
        {
            foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c;
            return null;
        }

        /// <summary>A V2 art slot: starts as a copy of the base slot (same feel settings), then `fill` swaps the look.</summary>
        static EntityVisual Vis(string file, EntityVisual copyFrom, Action<EntityVisual> fill)
        {
            string path = $"{DataDir}/Visuals/{file}.asset";
            var v = AssetDatabase.LoadAssetAtPath<EntityVisual>(path);
            if (v != null && !resetData) return v;
            bool fresh = v == null;
            if (fresh) v = ScriptableObject.CreateInstance<EntityVisual>();
            if (copyFrom != null) EditorUtility.CopySerialized(copyFrom, v);
            v.name = file;
            fill(v);
            if (fresh) AssetDatabase.CreateAsset(v, path); else EditorUtility.SetDirty(v);
            return v;
        }

        static void Override(GameConfig cfg, ScriptableObject target, EntityVisual visual, string label)
        {
            if (target == null || visual == null) return;
            foreach (var o in cfg.visualOverrides)
                if (o.target == target) { if (resetData || o.visual == null) { o.visual = visual; o.label = label; } return; }
            cfg.visualOverrides.Add(new GameConfig.VisualOverride { label = label, target = target, visual = visual });
        }

        static EntityVisual.Variant Var(string label, int v, int t, int l, GameObject p) => new EntityVisual.Variant { label = label, variant = v, tier = t, look = l, prefab = p };
        static GameObject FxPrefab(string rel) => Load<GameObject>($"{Etfx}/{rel}.prefab");

        // ------------------------------------------------------------------ theme and post-processing
        static VisualTheme Theme(GameConfig baseCfg)
        {
            string path = DataDir + "/VisualTheme_V2.asset";
            var t = AssetDatabase.LoadAssetAtPath<VisualTheme>(path);
            if (t != null && !resetData) return t;
            bool fresh = t == null;
            if (fresh) t = ScriptableObject.CreateInstance<VisualTheme>();
            var from = AssetDatabase.LoadAssetAtPath<VisualTheme>(Root + "/Data/Art/VisualTheme_Mobile.asset");
            if (from == null) from = baseCfg.theme;
            EditorUtility.CopySerialized(from, t);
            t.name = "VisualTheme_V2";
            // softer, rounder shading for smooth characters; deeper, cooler shade like a mid-core forest
            t.sunColor = new Color(1f, 0.95f, 0.84f);
            t.sunIntensity = 0.62f;
            t.ambientSky = new Color(0.56f, 0.66f, 0.78f);
            t.ambientGround = new Color(0.40f, 0.44f, 0.42f);
            t.fogColor = new Color(0.62f, 0.83f, 0.90f);
            t.toonAmount = 0.75f;
            t.rampThreshold = 0.12f;
            t.rampSmoothing = 0.28f;
            t.shadeSaturation = 0.35f;
            t.shadowTint = new Color(0.66f, 0.78f, 1f);
            t.shadowTintAmount = 0.9f;
            t.realtimeShadows = true;
            t.shadowStrength = 0.6f;
            t.blobShadowStrength = 0.35f;
            t.rimStrength = 0.32f;
            t.rimMin = 0.5f; t.rimMax = 0.95f;
            t.outlineWidth = 2.2f;
            // the ground is textured now: zone colours are light tints over the hand-painted grass, blended smoothly
            t.groundSmooth = true;
            t.groundNoise = 0.05f;
            t.zoneColors = new[]
            {
                new Color(1.10f, 1.32f, 1.05f), new Color(0.92f, 1.22f, 1.02f), new Color(1.30f, 1.22f, 0.85f),
                new Color(1.30f, 1.05f, 0.85f), new Color(0.95f, 0.92f, 1.20f),
            };
            t.cliffBands = new[] { new Color(0.92f, 0.88f, 0.86f), new Color(1f, 0.96f, 0.92f), new Color(0.84f, 0.80f, 0.80f) };
            t.rampTop = new Color(1f, 0.92f, 0.78f);
            t.rampSide = new Color(0.86f, 0.80f, 0.76f);
            t.rampSteps = new Color(1.1f, 1.0f, 0.86f);
            if (fresh) AssetDatabase.CreateAsset(t, path); else EditorUtility.SetDirty(t);
            return t;
        }

        static VolumeProfile Post()
        {
            string path = DataDir + "/PostProcess_V2.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p != null && !resetData) return p;
            if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, path); }
            T Comp<T>() where T : VolumeComponent
            {
                if (p.TryGet<T>(out var c)) return c;
                c = p.Add<T>(true);
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, p);
                return c;
            }
            var b = Comp<Bloom>();
            b.threshold.Override(1.15f); b.intensity.Override(0.6f); b.scatter.Override(0.6f); b.tint.Override(new Color(1f, 0.95f, 0.85f));
            var ca = Comp<ColorAdjustments>();
            ca.contrast.Override(12f); ca.saturation.Override(14f); ca.postExposure.Override(0f); ca.colorFilter.Override(new Color(0.97f, 1f, 0.98f));
            var v = Comp<Vignette>();
            v.intensity.Override(0.3f); v.smoothness.Override(0.45f); v.color.Override(new Color(0.03f, 0.08f, 0.14f));
            var tm = Comp<Tonemapping>();
            tm.mode.Override(TonemappingMode.None);
            EditorUtility.SetDirty(p);
            return p;
        }

        // ------------------------------------------------------------------ ground
        static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = Path.GetFileNameWithoutExtension(path);
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static Material GroundMat()
        {
            string path = ArtDir + "/Materials/V2_Ground.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null && !rebuildArt) return m;
            var shader = Shader.Find("DropLands/Ground");
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_BaseMap", Load<Texture2D>(Painted + "/Grass/Grass_normal/Grass_normal_up.png"));
            m.SetTexture("_PatchMap", Load<Texture2D>(Painted + "/Grass/Grass_lighted/Grass_lighted_up.png"));
            m.SetTexture("_SideMap", Load<Texture2D>(Painted + "/Dirt/dirt_desatured_rocks/dirt_desatured_rocks_up.png"));
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_PatchTint", new Color(0.92f, 1f, 0.9f));
            m.SetColor("_SideTint", new Color(0.82f, 0.8f, 0.84f));
            m.SetFloat("_TopScale", 0.085f);
            m.SetFloat("_SideScale", 0.11f);
            m.SetFloat("_PatchScale", 0.045f);
            m.SetFloat("_PatchAmount", 0.55f);
            m.SetFloat("_SlopeStart", 0.45f); m.SetFloat("_SlopeEnd", 0.72f);
            m.SetFloat("_FogAmount", 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject MeshPrefab(string name, Mesh mesh, Material mat, bool cast)
        {
            string path = $"{ArtDir}/Prefabs/Environment/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !rebuildArt) return existing;
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var p = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return p;
        }

        /// <summary>The valley floor and plateaus again, smooth and textured. The meshes are rebuilt every time (from the layout and the V2 theme's zone tints).</summary>
        static void Ground(GameConfig cfg, GameConfig baseCfg)
        {
            var terrain = new DLTerrain(cfg.layout, cfg.world);
            var ground = SaveMesh(terrain.BuildGround(cfg.theme), ArtDir + "/Meshes/Ground_V2.asset");
            var plats = SaveMesh(terrain.BuildPlateaus(cfg.theme), ArtDir + "/Meshes/Plateaus_V2.asset");
            var mat = GroundMat();
            var gp = MeshPrefab("Ground_V2", ground, mat, false);
            var pp = MeshPrefab("Plateaus_V2", plats, mat, true);
            var gv = Vis("Ground_V2", baseCfg.ground, v => { v.variantKeyMeaning = "The valley floor: a smooth mesh built from the World Layout, textured by the V2_Ground material (hand-painted grass) and tinted by the V2 theme's zone colours. DropLands > Version 2 > Build rebuilds the mesh."; v.prefab = gp; });
            var pv = Vis("Plateaus_V2", baseCfg.plateaus, v => { v.variantKeyMeaning = "Plateaus, cliffs and ramps (same V2_Ground material: grass on top, the side texture on the cliffs)."; v.prefab = pp; });
            if (cfg.ground == null || cfg.ground == baseCfg.ground || resetData) cfg.ground = gv;
            if (cfg.plateaus == null || cfg.plateaus == baseCfg.plateaus || resetData) cfg.plateaus = pv;
        }

        // ------------------------------------------------------------------ trees and rocks (EmaceArt Tiny Forest)
        static Material Forest(string name, Color tint)
        {
            var src = Load<Material>(Emace + "/Materials/EA04_LPNP-TinyForest_Colorsheet_v1.mat");
            return Mat(name, TexOf(src), tint);
        }

        static EntityVisual Trees(GameConfig baseCfg)
        {
            var baseVis = baseCfg.tree.visual;
            var bushy = Load<GameObject>(Emace + "/Prefabs/Bushes/EA04_Bush_Stoolids_01a_PRE.prefab");
            var round = Load<GameObject>(Emace + "/Prefabs/Trees/Cuboids/EA04_Trees_Cuboids_01a_PRE.prefab");   // lime green
            var red = Load<GameObject>(Emace + "/Prefabs/Trees/Stoolids/EA04_Trees_Stoolids_01b_PRE.prefab");     // autumn red
            var spire = Load<GameObject>(Emace + "/Prefabs/Trees/Tire/EA04_Trees_Tire_01d_PRE.prefab");
            if (bushy == null || round == null || red == null || spire == null) return null;
            Color[] zone = { Color.white, new Color(0.86f, 0.96f, 0.84f), Color.white, new Color(0.94f, 0.88f, 0.92f), new Color(0.76f, 0.72f, 0.88f) };
            var heights = new Dictionary<GameObject, float>();
            float H(GameObject p) { if (!heights.TryGetValue(p, out var h)) heights[p] = h = BoundsOfPrefab(p).size.y; return h; }
            var vs = new List<EntityVisual.Variant>();
            GameObject first = null;
            for (int v = 0; v < 2; v++) for (int t = 1; t <= 5; t++) for (int l = 1; l <= 4; l++)
            {
                bool near = t <= 2;
                var src = v == 0 ? (near ? bushy : spire) : (near ? round : red);
                string kind = v == 0 ? (near ? "Bushy" : "Spire") : (near ? "Round" : "Red");
                float want = H(baseVis.Resolve(v, t, l)) * (kind == "Spire" ? 1.45f : 1.25f); // same size steps as the prototype, a little taller
                int tt = t;
                var p = Wrap("Trees", $"Tree_{kind}_Zone{t}_Look{l}", src, want / H(src), true, 0.04f, m => Forest($"V2_Forest_Zone{tt}", zone[tt - 1]), true);
                vs.Add(Var($"{kind} tree, zone {t}, look {l}", v, t, l, p));
                if (first == null) first = p;
            }
            return Vis("Tree_V2", baseVis, x =>
            {
                x.variantKeyMeaning = "EmaceArt Tiny Forest trees.\nvariant: 0 = bushy tree (zones 1-2) / spire tree (zones 3-5), 1 = round tree (zones 1-2) / red tree (zones 3-5)\ntier: valley zone 1-5\nlook: 1-4, bigger farther out (more wood)\nStumps are still the base set's.";
                x.prefab = first; x.variants = vs;
                x.hitFx = FxPrefab("Combat/Sword/Hit/SwordHitMini/SwordHitMiniYellow"); x.breakFx = FxPrefab("Combat/Giblets/GibletExplodeWood"); x.fxScale = 1.4f; x.hitFxHeight = 1.4f;
            });
        }

        static EntityVisual Rocks(GameConfig baseCfg)
        {
            var baseVis = baseCfg.rock.visual;
            var small = Load<GameObject>(Emace + "/Prefabs/Rocks/Snot/EA04_Rocks_Snot_01a_PRE.prefab");
            var single = Load<GameObject>(Emace + "/Prefabs/EA04_Rocks_Snot_01b_PRE.prefab");
            var blocks = Load<GameObject>(Emace + "/Prefabs/Rocks/Cuboids/EA04_Rocks_Cuboids_01b_PRE.prefab");
            var crystal = Load<GameObject>(Emace + "/Prefabs/Rocks/Stoolids/EA04_Rocks_Stoolids_01d_PRE.prefab");
            if (small == null || single == null || blocks == null || crystal == null) return null;
            Color[] zone = { Color.white, new Color(0.92f, 0.95f, 0.9f), new Color(0.9f, 0.9f, 0.96f), new Color(0.82f, 0.8f, 0.9f), new Color(0.7f, 0.68f, 0.82f) };
            var moss = new Color(0.84f, 1f, 0.8f);
            var widths = new Dictionary<GameObject, float>();
            float W(GameObject p) { if (!widths.TryGetValue(p, out var w)) { var b = BoundsOfPrefab(p).size; widths[p] = w = Mathf.Max(b.x, b.z); } return w; }
            var vs = new List<EntityVisual.Variant>();
            GameObject first = null;
            for (int v = 0; v < 3; v++) for (int t = 1; t <= 5; t++) for (int l = 1; l <= 2; l++)
            {
                bool gem = v == 0 && t >= 3; // the prototype's rocks have a crystal from zone 3 on
                var src = gem ? crystal : v == 0 ? single : v == 1 ? small : blocks;
                string kind = gem ? "Crystal" : v == 0 ? "Boulder" : v == 1 ? "Pair" : "Blocks";
                float want = W(baseVis.Resolve(v, t, l)) * (gem ? 1.5f : 1.2f);
                int tt = t; bool mossy = l == 2;
                Color tint = gem ? Color.white : zone[t - 1] * (mossy ? moss : Color.white);
                if (kind == "Blocks") tint *= new Color(0.86f, 0.9f, 0.96f); // the pale pink blocks, cooled toward stone grey
                tint.a = 1;
                string mat = gem ? "V2_Forest_Crystal" : $"V2_Forest_Rock_{kind}_Zone{tt}{(mossy ? "_Moss" : "")}";
                var p = Wrap("Rocks", $"Rock_{kind}_Zone{t}_Look{l}", src, want / W(src), true, 0.06f * want, m => Forest(mat, tint), true);
                vs.Add(Var($"{kind}, zone {t}, look {l}", v, t, l, p));
                if (first == null) first = p;
            }
            return Vis("Rock_V2", baseVis, x =>
            {
                x.variantKeyMeaning = "EmaceArt Tiny Forest rocks.\nvariant: 0 = boulder (a crystal cluster from zone 3 on), 1 = pair of rocks, 2 = blocks\ntier: valley zone 1-5 (tinted cooler farther out)\nlook: 2 = mossy (green tint)\nRubble is still the base set's.";
                x.prefab = first; x.variants = vs;
                x.hitFx = FxPrefab("Combat/Sword/Hit/SwordHitMini/SwordHitMiniYellow"); x.breakFx = FxPrefab("Combat/Giblets/GibletExplodeStone"); x.fxScale = 1.4f; x.hitFxHeight = 0.9f;
            });
        }

        // ------------------------------------------------------------------ animals (Quirky Series)
        static AnimatorState BoolState(AnimatorStateMachine sm, AnimatorState from, string name, Motion motion, string param, float blend = 0.15f, float speed = 1f)
        {
            var s = sm.AddState(name); s.motion = motion; s.speed = speed;
            var a = from.AddTransition(s); a.hasExitTime = false; a.duration = blend; a.AddCondition(AnimatorConditionMode.If, 0, param);
            var b = s.AddTransition(from); b.hasExitTime = false; b.duration = blend; b.AddCondition(AnimatorConditionMode.IfNot, 0, param);
            return s;
        }

        static AnimatorState TriggerState(AnimatorStateMachine sm, AnimatorState back, string name, Motion motion, string trigger, float speed = 1f, float blendIn = 0.05f, float exit = 0.85f)
        {
            var s = sm.AddState(name); s.motion = motion; s.speed = speed;
            var a = sm.AddAnyStateTransition(s); a.hasExitTime = false; a.duration = blendIn; a.canTransitionToSelf = true; a.AddCondition(AnimatorConditionMode.If, 0, trigger);
            var b = s.AddTransition(back); b.hasExitTime = true; b.exitTime = exit; b.duration = 0.1f;
            return s;
        }

        /// <summary>Writes the controller to disk now, so the prefabs built next link to the finished asset.</summary>
        static AnimatorController Saved(AnimatorController c, string path)
        {
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        }

        /// <summary>An empty controller at this path. An existing one is emptied in place, so prefabs that use it keep their link.</summary>
        static AnimatorController FreshController(string path)
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (c == null) return AnimatorController.CreateAnimatorControllerAtPath(path);
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(path)) if (sub != null && sub != c) UnityEngine.Object.DestroyImmediate(sub, true);
            c.layers = new AnimatorControllerLayer[0];
            c.parameters = new AnimatorControllerParameter[0];
            c.AddLayer("Base Layer");
            return c;
        }

        /// <summary>
        /// The game-driven controller for a Quirky animal: Speed blends idle / walk / run, Graze eats, Hit flinches,
        /// and for foxes Windup crouches before the bite, Attack bites and Howl calls the pack. The clips are the
        /// animal's own (taken from its AC_ controller); a second layer keeps the eyes blinking.
        /// </summary>
        static AnimatorController AnimalController(string animal, AnimatorController src, bool predator)
        {
            string path = $"{ArtDir}/Animation/Animal_{animal}.controller";
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (c != null && !rebuildArt) return c;
            if (src == null) return c;
            var clips = new Dictionary<string, Motion>();
            foreach (var layer in src.layers) foreach (var st in layer.stateMachine.states) clips[st.state.name] = st.state.motion;
            Motion Clip(string n) => clips.TryGetValue(n, out var m) ? m : null;
            c = FreshController(path);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Graze", AnimatorControllerParameterType.Bool);
            c.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            if (predator)
            {
                c.AddParameter("Windup", AnimatorControllerParameterType.Bool);
                c.AddParameter("Howl", AnimatorControllerParameterType.Bool);
                c.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            }
            var sm = c.layers[0].stateMachine;
            var move = c.CreateBlendTreeInController("Move", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Idle_A"), 0f); tree.AddChild(Clip("Walk"), 1f); tree.AddChild(Clip("Run"), 2f);
            // Quirky clips are 10-frame loops (0.42 s): at full speed the idle bob reads as hopping on the spot and
            // eating as pecking/biting, so the calm loops play slower.
            var kids = tree.children; kids[0].timeScale = 0.4f; tree.children = kids;
            sm.defaultState = move;
            BoolState(sm, move, "Graze", Clip("Eat"), "Graze", 0.2f, 0.45f);
            TriggerState(sm, move, "Hit", Clip("Hit"), "Hit", 1.0f, 0.04f, 0.8f);
            if (predator)
            {
                BoolState(sm, move, "Windup", Clip("Fear"), "Windup", 0.08f, 1.6f);
                BoolState(sm, move, "Howl", Clip("Jump"), "Howl", 0.1f, 0.8f);
                TriggerState(sm, move, "Attack", Clip("Attack"), "Attack", 1.6f, 0.03f, 0.8f);
            }
            if (Clip("Eyes_Blink") != null)
            {
                c.AddLayer("Face");
                var layers = c.layers; layers[1].defaultWeight = 1f; c.layers = layers;
                var face = c.layers[1].stateMachine;
                var blink = face.AddState("Blink"); blink.motion = Clip("Eyes_Blink");
                face.defaultState = blink;
            }
            return Saved(c, path);
        }

        static GameObject Animal(string name, string pack, string animal, float scale, Color tint, bool predator)
        {
            var src = Load<GameObject>($"{Quirky}/{pack}/Prefabs/{animal}.prefab");
            var ctrl = AnimalController(animal, Load<AnimatorController>($"{Quirky}/{pack}/Animations/AC_{animal}.controller"), predator);
            string matName = "V2_" + animal + (tint == Color.white ? "" : "_" + ColorUtility.ToHtmlStringRGB(tint));
            return Wrap("Animals", name, src, scale, false, 0, m => Mat(matName, TexOf(m), tint), true, (root, model) =>
            {
                var an = model.GetComponentInChildren<Animator>();
                if (an == null) return;
                an.runtimeAnimatorController = ctrl;
                an.applyRootMotion = false;                               // the game moves them
                an.cullingMode = AnimatorCullingMode.CullCompletely;      // off-screen animals cost nothing
                AnimalLods(root);                                         // small animals seen from afar: never LOD-cull them
            });
        }

        /// <summary>The Quirky prefabs ship showcase LOD cut-offs (95/70/35/5% of screen height), which cull a ~1 m animal
        /// beyond ~25 m on the Mobile quality level. Swap in distances that suit the game camera; the last LOD never culls.</summary>
        internal static void AnimalLods(GameObject root)
        {
            var lod = root.GetComponentInChildren<LODGroup>(true);
            if (lod == null) return;
            var lods = lod.GetLODs();
            float[] h = { 0.12f, 0.06f, 0.03f };
            for (int i = 0; i < lods.Length; i++)
                lods[i].screenRelativeTransitionHeight = i == lods.Length - 1 ? 0f : h[Mathf.Min(i, h.Length - 1)] / (1 << Mathf.Max(0, i - h.Length + 1));
            lod.SetLODs(lods);
        }

        const string AnimalHit = "Combat/Brawling/Toon/Radial/ToonRadialPunchLight", AnimalGone = "Interactive/Stars/StarPoof";

        static EntityVisual Sheep(GameConfig baseCfg)
        {
            var p = Animal("Sheep", "Farm Vol.1", "Sheep", 1.3f, Color.white, false);
            if (p == null) return null;
            return Vis("Sheep_V2", baseCfg.sheep.visual, x =>
            {
                x.variantKeyMeaning = "Quirky Series sheep. Animator: Speed (0 still, 1 walk, 2 run), Graze, Hit.";
                x.prefab = p; x.variants = new List<EntityVisual.Variant>();
                x.hitFx = FxPrefab(AnimalHit); x.breakFx = FxPrefab(AnimalGone); x.fxScale = 1.5f; x.hitFxHeight = 0.9f;
            });
        }

        static EntityVisual Cows(GameConfig baseCfg)
        {
            var vs = new List<EntityVisual.Variant>
            {
                Var("zone 2: cow", -1, 2, -1, Animal("Cow", "Farm Vol.1", "Cow", 1.2f, Color.white, false)),
                Var("zone 3: buffalo", -1, 3, -1, Animal("Buffalo", "Farm Vol.1", "Buffalo", 1.2f, Color.white, false)),
                Var("zone 4: ox", -1, 4, -1, Animal("Ox", "Arctic Vol.1", "Ox", 1.2f, Color.white, false)),
                Var("zone 5: dark ox", -1, 5, -1, Animal("Ox_Dark", "Arctic Vol.1", "Ox", 1.25f, new Color(0.62f, 0.58f, 0.7f), false)),
            };
            if (vs[0].prefab == null) return null;
            return Vis("Cow_V2", baseCfg.cow.visual, x =>
            {
                x.variantKeyMeaning = "Quirky Series cattle.\ntier: valley zone 2 = cow, 3 = buffalo, 4 = ox, 5 = dark ox.\nAnimator: Speed (0 still, 1 walk, 2 run), Graze, Hit.";
                x.prefab = vs[0].prefab; x.variants = vs;
                x.hitFx = FxPrefab(AnimalHit); x.breakFx = FxPrefab(AnimalGone); x.fxScale = 1.7f; x.hitFxHeight = 1f;
            });
        }

        static EntityVisual Foxes(GameConfig baseCfg)
        {
            var fox = Animal("Fox", "Forest Vol.1", "Fox", 1.25f, Color.white, true);
            var wolf = Animal("Wolf", "Forest Vol.1", "Wolf", 1.05f, Color.white, true);
            if (fox == null) return null;
            var vs = new List<EntityVisual.Variant>();
            if (wolf != null) { vs.Add(Var("zone 4: wolf", -1, 4, -1, wolf)); vs.Add(Var("zone 5: wolf", -1, 5, -1, wolf)); }
            return Vis("Fox_V2", baseCfg.fox.visual, x =>
            {
                x.variantKeyMeaning = "Quirky Series fox (zones 1-3) and wolf (zones 4-5).\nAnimator: Speed (0 still, 1 walk, 2 run), Windup (crouch before the bite), Attack (the bite), Howl, Hit.";
                x.prefab = fox; x.variants = vs;
                x.hitFx = FxPrefab("Combat/Brawling/Toon/Radial/ToonRadialPunchMedium"); x.breakFx = FxPrefab("Environment/Smoke/White/SmokeExplosionWhite"); x.fxScale = 1.5f; x.hitFxHeight = 0.9f;
            });
        }

        // ------------------------------------------------------------------ hero and weapons (KayKit Adventurers)
        static AnimationClip HeroClip(string name)
        {
            foreach (var g in AssetDatabase.FindAssets(name + " t:AnimationClip", new[] { KayKitClips }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<AnimationClip>(p);
            }
            if (!missing.Contains("KayKit clip " + name)) missing.Add("KayKit clip " + name);
            return null;
        }

        /// <summary>
        /// The hero's controller. Body layer: Speed blends idle / walk / run, Sit is the slingshot pouch, Air is the
        /// flight (then a landing). Upper-body layer (arms, torso, head only): Attack chops and Hit flinches, so the
        /// hero can swing while running.
        /// </summary>
        static AnimatorController HeroController()
        {
            string path = ArtDir + "/Animation/Hero_V2.controller";
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (c != null && !rebuildArt) return c;
            if (HeroClip("Idle_A") == null) return c;
            string maskPath = ArtDir + "/Animation/Hero_UpperBody.mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
            if (mask == null) { mask = new AvatarMask(); AssetDatabase.CreateAsset(mask, maskPath); }
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                    || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers);
            }
            EditorUtility.SetDirty(mask);

            c = FreshController(path);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Sit", AnimatorControllerParameterType.Bool);
            c.AddParameter("Air", AnimatorControllerParameterType.Bool);
            c.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            var sm = c.layers[0].stateMachine;
            var move = c.CreateBlendTreeInController("Move", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(HeroClip("Idle_A"), 0f); tree.AddChild(HeroClip("Walking_A"), 1f); tree.AddChild(HeroClip("Running_A"), 2f);
            sm.defaultState = move;
            var sit = sm.AddState("Sit"); sit.motion = HeroClip("Sit_Chair_Idle");
            var toSit = sm.AddAnyStateTransition(sit); toSit.hasExitTime = false; toSit.duration = 0.12f; toSit.canTransitionToSelf = false; toSit.AddCondition(AnimatorConditionMode.If, 0, "Sit");
            var sitOut = sit.AddTransition(move); sitOut.hasExitTime = false; sitOut.duration = 0.15f; sitOut.AddCondition(AnimatorConditionMode.IfNot, 0, "Sit"); sitOut.AddCondition(AnimatorConditionMode.IfNot, 0, "Air");
            var air = sm.AddState("Air"); air.motion = HeroClip("Jump_Idle");
            var toAir = sm.AddAnyStateTransition(air); toAir.hasExitTime = false; toAir.duration = 0.08f; toAir.canTransitionToSelf = false; toAir.AddCondition(AnimatorConditionMode.If, 0, "Air");
            var land = sm.AddState("Land"); land.motion = HeroClip("Jump_Land"); land.speed = 1.3f;
            var airOut = air.AddTransition(land); airOut.hasExitTime = false; airOut.duration = 0.04f; airOut.AddCondition(AnimatorConditionMode.IfNot, 0, "Air");
            var landOut = land.AddTransition(move); landOut.hasExitTime = true; landOut.exitTime = 0.7f; landOut.duration = 0.15f;

            c.AddLayer("Upper body");
            var layers = c.layers; layers[1].defaultWeight = 1f; layers[1].avatarMask = mask; layers[1].blendingMode = AnimatorLayerBlendingMode.Override; c.layers = layers;
            var up = c.layers[1].stateMachine;
            var none = up.AddState("None");
            up.defaultState = none;
            var chop = HeroClip("Melee_1H_Attack_Chop");
            TriggerState(up, none, "Attack", chop, "Attack", chop != null ? Mathf.Max(1f, chop.length / 0.42f) : 1f, 0.04f, 0.85f); // fits between two auto-attacks
            var hit = HeroClip("Hit_A");
            TriggerState(up, none, "Hit", hit, "Hit", hit != null ? Mathf.Max(1f, hit.length / 0.3f) : 1f, 0.03f, 0.8f);
            return Saved(c, path);
        }

        static GameObject HeroPrefab(string character, AnimatorController ctrl)
        {
            var src = Load<GameObject>($"{KayKitPrefabs}/Characters/{character}.prefab");
            return Wrap("Hero", "Hero_" + character, src, 0.8f, false, 0, m => Mat("V2_KayKit_" + (m != null ? m.name : "none"), TexOf(m), Color.white), true, (root, model) =>
            {
                var an = model.GetComponentInChildren<Animator>();
                if (an != null) { an.runtimeAnimatorController = ctrl; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
                // the game hangs the weapon on a child called Hand_R, and on Back while the hero sits in the slingshot
                var slot = FindDeep(model.transform, "handslot.r");
                if (slot != null) { var hand = new GameObject("Hand_R").transform; hand.SetParent(slot, false); }
                var chest = FindDeep(model.transform, "chest");
                if (chest != null)
                {
                    var back = new GameObject("Back").transform; back.SetParent(chest, false);
                    back.localPosition = new Vector3(0.05f, 0.1f, -0.32f); back.localRotation = Quaternion.Euler(0, 0, 150);
                }
            });
        }

        static EntityVisual Hero(GameConfig baseCfg)
        {
            var ctrl = HeroController();
            var knight = HeroPrefab("Knight", ctrl);
            // the other adventurers, ready to drop into the slot (or into Variants, one per Body evolution)
            foreach (var other in new[] { "Barbarian", "Rogue", "Rogue_Hooded", "Ranger", "Mage", "Druid", "Engineer" }) HeroPrefab(other, ctrl);
            if (knight == null) return null;
            return Vis("Hero_V2", baseCfg.hero, x =>
            {
                x.variantKeyMeaning = "KayKit Adventurers: the Knight. Art/V2/Prefabs/Hero has the other adventurers ready (same animator).\nvariant: Body evolution 0-4, look: 1 once Body is upgraded. Empty here = the Knight for all; add a Variant per evolution to change the hero as it levels.\nAnimator: Speed, Sit, Air, Attack, Hit. Children Hand_R and Back hold the weapon.";
                x.prefab = knight; x.variants = new List<EntityVisual.Variant>();
                x.seatedOffset = new Vector3(0, 0.5f, -0.05f);
            });
        }

        static GameObject Weapon(string name, string file, float scale)
        {
            var src = Load<GameObject>($"{KayKitPrefabs}/Accessories/{file}.prefab");
            return Wrap("Weapons", name, src, scale, false, 0, m => Mat("V2_KayKit_" + (m != null ? m.name : "none"), TexOf(m), Color.white), true);
        }

        static EntityVisual Sword(GameConfig baseCfg)
        {
            var w0 = Weapon("Sword_0_Short", "sword_1handed", 0.85f);
            var w1 = Weapon("Sword_1", "sword_1handed", 1f);
            var w2 = Weapon("Sword_2_Great", "sword_2handed", 0.95f);
            var w3 = Weapon("Sword_3_Royal", "sword_2handed_color", 1.05f);
            if (w0 == null) return null;
            return Vis("Sword_V2", baseCfg.sword.visual, x =>
            {
                x.variantKeyMeaning = "KayKit swords.\nvariant: Weapon evolution 0-3 (short sword, sword, greatsword, royal greatsword).";
                x.prefab = w0;
                x.variants = new List<EntityVisual.Variant> { Var("evolution 0", 0, -1, -1, w0), Var("evolution 1", 1, -1, -1, w1), Var("evolution 2", 2, -1, -1, w2), Var("evolution 3", 3, -1, -1, w3) };
            });
        }

        // ------------------------------------------------------------------ grass tufts and little scenery
        /// <summary>
        /// Grass tufts, tiny bushes and pebbles scattered over the valley for looks only: clusters placed with a fixed
        /// seed, kept off the camp, the lakes and the cliffs, and baked into one mesh per 48 m square (cheap to draw).
        /// </summary>
        static EntityVisual Dressing(GameConfig cfg)
        {
            string prefabPath = ArtDir + "/Prefabs/Environment/Dressing_V2.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null || rebuildArt)
            {
                var sources = new List<(Mesh mesh, Matrix4x4 local, float size, float weight, float min, float max)>();
                void Src(string path, float weight, float min, float max)
                {
                    var p = Load<GameObject>(path);
                    var mf = p != null ? p.GetComponentInChildren<MeshFilter>() : null;
                    if (mf == null || mf.sharedMesh == null) return;
                    var local = Matrix4x4.Translate(-p.transform.position) * mf.transform.localToWorldMatrix;
                    sources.Add((mf.sharedMesh, local, Mathf.Max(0.01f, BoundsOfPrefab(p).size.y), weight, min, max));
                }
                Src(Emace + "/Prefabs/Grass/EA04_Grass_Stick_01a_PRE.prefab", 3, 0.45f, 0.7f);
                Src(Emace + "/Prefabs/Grass/EA04_Grass_Stick_01b_PRE.prefab", 3, 0.5f, 0.85f);
                Src(Emace + "/Prefabs/Grass/EA04_Grass_Stick_01c_PRE.prefab", 2, 0.55f, 0.95f);
                Src(Emace + "/Prefabs/Grass/EA04_Grass_Stick_01d_PRE.prefab", 2, 0.55f, 1.0f);
                Src(Emace + "/Prefabs/Bushes/EA04_Bush_Stoolids_01a_PRE.prefab", 0.5f, 0.9f, 1.4f);
                Src(Emace + "/Prefabs/EA04_Rocks_Snot_01b_PRE.prefab", 0.6f, 0.2f, 0.38f);
                if (sources.Count == 0) return null;
                float total = 0; foreach (var s in sources) total += s.weight;

                var terrain = new DLTerrain(cfg.layout, cfg.world);
                var W = cfg.world;
                var rnd = new System.Random(20261);
                float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
                const float Cell = 48f;
                var cells = new Dictionary<long, List<CombineInstance>>();
                var cellTints = new Dictionary<long, List<Color>>();
                float area = (W.maxX - W.minX + 30) * (W.maxZ - W.minZ + 30);
                int clusters = Mathf.RoundToInt(area / 45f);
                for (int i = 0; i < clusters; i++)
                {
                    float cx = R(W.minX - 15, W.maxX + 15), cz = R(W.minZ - 15, W.maxZ + 15);
                    int n = rnd.Next(3, 8);
                    for (int k = 0; k < n; k++)
                    {
                        float a = R(0, Mathf.PI * 2), d = R(0, 1.7f), x = cx + Mathf.Cos(a) * d, z = cz + Mathf.Sin(a) * d;
                        if (Js.Hypot(x, z) < 13f) continue;                                   // the camp and the slingshot
                        if (Mathf.Abs(x) < 4.5f && z < 0 && z > -70) continue;                 // the old road out of the camp
                        if (terrain.InLake(x, z, 2.5f)) continue;
                        float h = terrain.HeightAt(x, z);
                        if (Mathf.Abs(terrain.HeightAt(x + 0.9f, z) - h) > 0.45f || Mathf.Abs(terrain.HeightAt(x - 0.9f, z) - h) > 0.45f
                            || Mathf.Abs(terrain.HeightAt(x, z + 0.9f) - h) > 0.45f || Mathf.Abs(terrain.HeightAt(x, z - 0.9f) - h) > 0.45f) continue; // cliffs, ramps
                        float pick = R(0, total); int si = 0;
                        for (; si < sources.Count - 1; si++) { pick -= sources[si].weight; if (pick <= 0) break; }
                        var s = sources[si];
                        float scale = R(s.min, s.max) / s.size;
                        var m = Matrix4x4.TRS(Js.ToUnity(x, h - 0.03f, z), Quaternion.Euler(0, R(0, 360), 0), Vector3.one * scale) * s.local;
                        long key = ((long)Mathf.FloorToInt(x / Cell) << 32) ^ (uint)Mathf.FloorToInt(z / Cell);
                        if (!cells.TryGetValue(key, out var list)) { cells[key] = list = new List<CombineInstance>(); cellTints[key] = new List<Color>(); }
                        list.Add(new CombineInstance { mesh = s.mesh, transform = m });
                        // every tuft gets its own shade of green (vertex colour); pebbles stay stone-coloured
                        float g = R(0.85f, 1.25f);
                        cellTints[key].Add(si >= 5 ? Color.white : si == 4 ? new Color(0.95f, 1.05f, 0.95f) : new Color(0.62f * g, 1.12f * g, 0.5f * g));
                    }
                }
                string meshPath = ArtDir + "/Meshes/Dressing_V2.asset";
                AssetDatabase.DeleteAsset(meshPath);
                var mat = Forest("V2_Forest_Dressing", Color.white);
                mat.SetFloat("_UseVertexColor", 1); mat.EnableKeyword("_DL_VERTEXCOLOR"); EditorUtility.SetDirty(mat);
                var root = new GameObject("Dressing_V2");
                bool firstMesh = true; int ci = 0;
                foreach (var kv in cells)
                {
                    var mesh = new Mesh { name = "Dressing_" + ci, indexFormat = IndexFormat.UInt32 };
                    mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                    var cols = new Color[mesh.vertexCount]; int vi = 0; var tints = cellTints[kv.Key];
                    for (int q = 0; q < kv.Value.Count; q++) { int n = kv.Value[q].mesh.vertexCount; for (int w = 0; w < n && vi < cols.Length; w++) cols[vi++] = tints[q]; }
                    mesh.colors = cols;
                    mesh.RecalculateBounds();
                    if (firstMesh) { AssetDatabase.CreateAsset(mesh, meshPath); firstMesh = false; } else AssetDatabase.AddObjectToAsset(mesh, meshPath);
                    var go = new GameObject("Cell " + ci++);
                    go.transform.SetParent(root.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true;
                    r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                AssetDatabase.SaveAssets();
                prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                UnityEngine.Object.DestroyImmediate(root);
            }
            var pf = prefab;
            return Vis("Dressing_V2", null, v =>
            {
                v.variantKeyMeaning = "Grass tufts, tiny bushes and pebbles for looks only (EmaceArt Tiny Forest), baked into one mesh per 48 m square.\nDropLands > Version 2 > Rebuild V2 prefabs... scatters them again; or replace the prefab with hand-placed scenery.";
                v.prefab = pf;
            });
        }

        // ------------------------------------------------------------------ effects (Epic Toon FX)
        static FxSet Fx()
        {
            string path = DataDir + "/FxSet_V2.asset";
            var f = AssetDatabase.LoadAssetAtPath<FxSet>(path);
            if (f != null && !resetData) return f;
            bool fresh = f == null;
            if (fresh) f = ScriptableObject.CreateInstance<FxSet>();
            void Set(FxSet.Fx fx, string rel, float scale, float life = 4f, float up = 0f) { fx.prefab = FxPrefab(rel); fx.scale = scale; fx.life = life; fx.offset = new Vector3(0, up, 0); }
            Set(f.launch, "Environment/Smoke/White/SmokeExplosionWhite", 1.5f, 3f, 1.2f);
            Set(f.flightTrail, "Environment/Smoke/White/SmokeWhiteSoftTrail", 1.2f, 8f);
            Set(f.landing, "Combat/Brawling/Toon/ToonBodySlam", 4f, 4f, 0.15f);
            Set(f.landingHeavy, "Combat/Explosions (Misc)/FlashExplosionRadial", 2.6f, 4f, 0.5f);
            Set(f.waterSplash, "Environment/Water/Flowing/Soft/WaterSplashSoft", 2.2f, 4f);
            Set(f.heavyHit, "Combat/Sword/Hit/SwordHitCritical/SwordHitYellowCritical", 1.4f, 3f);
            Set(f.heroHurt, "Combat/Brawling/RoundHit/RoundHitRed", 1.4f, 2f);
            Set(f.heroDeath, "Combat/Explosions (Misc)/StunStarExplosion", 2.2f, 4f, 1f);
            Set(f.foxBite, "Combat/Sword/Slash/SwordSlashMini/SwordSlashMiniRed", 1.6f, 2f);
            Set(f.pickupCollect, "Interactive/Loot/ItemSparkleBurst/ItemSparkleBurstYellow", 1f, 2f);
            Set(f.deliver, "Interactive/Stars/StarExplosion", 2f, 4f, 1.5f);
            Set(f.upgrade, "Interactive/Level Up/Nova/LevelupNovaYellow", 1.2f, 4f, 0.2f);
            Set(f.upgradeMajor, "Interactive/Level Up/Cylinder/LevelupCylinderYellow", 1.6f, 5f, 0.2f);
            f.builtinChunks = 0.5f;
            if (fresh) AssetDatabase.CreateAsset(f, path); else EditorUtility.SetDirty(f);
            return f;
        }

        // ------------------------------------------------------------------ the scene
        static void Scene(VolumeProfile profile)
        {
            if (!File.Exists(ScenePath)) AssetDatabase.CopyAsset(SceneBuilder.ScenePath, ScenePath);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            var game = UnityEngine.Object.FindFirstObjectByType<DropLandsGame>();
            if (game != null)
            {
                game.config = cfg; EditorUtility.SetDirty(game);
                var sfx = game.GetComponent<SfxPlayer>();
                if (sfx != null) { sfx.library = cfg.audio; EditorUtility.SetDirty(sfx); }
            }
            var rig = UnityEngine.Object.FindFirstObjectByType<LightingRig>();
            if (rig != null) { rig.theme = cfg.theme; rig.Apply(); EditorUtility.SetDirty(rig); }
            var vol = UnityEngine.Object.FindFirstObjectByType<Volume>();
            if (vol != null && profile != null) { vol.sharedProfile = profile; EditorUtility.SetDirty(vol); }
            var old = GameObject.Find(EnvironmentBuilder.RootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            EnvironmentBuilder.Build(cfg, (p, parent) => (GameObject)PrefabUtility.InstantiatePrefab(p, parent));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == ScenePath)) { list.Add(new EditorBuildSettingsScene(ScenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
        }
    }
}
