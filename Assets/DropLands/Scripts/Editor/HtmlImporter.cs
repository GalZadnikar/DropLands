using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Part = DropLands.EditorTools.MeshBaker.Part;

namespace DropLands.EditorTools
{
    /// <summary>
    /// DropLands > Import HTML Export: turns the exporter's JSON (Tools/HtmlExport/export.mjs, run on the HTML game)
    /// into Unity assets:
    /// - meshes and placeholder prefabs for every model, exactly the HTML shapes and colours (Art/Generated),
    /// - the world layout, the terrain meshes, materials, icons,
    /// - every ScriptableObject (Data/...), created once with the HTML numbers.
    /// Re-running it refreshes generated things only: a ScriptableObject an artist or designer already edited keeps its
    /// values, and an art slot pointing at your own prefab keeps it (only slots that still point at generated
    /// placeholders get refreshed).
    /// </summary>
    public static class HtmlImporter
    {
        public const string Root = "Assets/DropLands";
        const string ExportDir = Root + "/Data/HtmlExport";
        const string GenDir = Root + "/Art/Generated";
        const string MeshDir = GenDir + "/Meshes";
        const string PrefabDir = GenDir + "/Prefabs";
        const string MatDir = Root + "/Art/Materials";
        const string IconDir = Root + "/Art/Icons";
        const string DataDir = Root + "/Data";
        public const string ConfigPath = DataDir + "/GameConfig.asset";

        static Dictionary<string, float[]> prims;
        static Material matOpaque, matTrans, matOutline;
        static bool outlineNext, castNext = true;
        const bool OutlineCharacters = false;

        [MenuItem("DropLands/Import HTML Export (build all assets)", priority = 0)]
        public static void ImportAll()
        {
            try
            {
                EditorUtility.DisplayProgressBar("DropLands", "Reading the HTML export", 0.05f);
                foreach (var d in new[] { GenDir, MeshDir, PrefabDir, PrefabDir + "/Props", PrefabDir + "/Characters", PrefabDir + "/Loot", PrefabDir + "/Environment", PrefabDir + "/Weapons", MatDir, IconDir, DataDir + "/Config", DataDir + "/Visuals", DataDir + "/Entities", DataDir + "/ResourceTypes", DataDir + "/Upgrades", DataDir + "/Weapons", DataDir + "/Art" })
                    EnsureFolder(d);

                prims = new Dictionary<string, float[]>();
                var pj = MiniJson.O(MiniJson.Parse(File.ReadAllText(ExportDir + "/primitives.json")));
                foreach (var kv in pj) { var l = (List<object>)kv.Value; var a = new float[l.Count]; for (int i = 0; i < a.Length; i++) a[i] = MiniJson.F(l[i]); prims[kv.Key] = a; }

                EditorUtility.DisplayProgressBar("DropLands", "Materials", 0.1f);
                var shader = Shader.Find("DropLands/FlatLit");
                var fxShader = Shader.Find("DropLands/FlatLitInstanced");
                if (shader == null || fxShader == null) throw new Exception("DropLands shaders not found (Art/Shaders).");
                matOpaque = Mat("DL_Opaque", shader, false);
                matTrans = Mat("DL_Transparent", shader, true);
                var outlineShader = Shader.Find("DropLands/FlatLitOutline");
                matOutline = outlineShader != null ? Mat("DL_Opaque_Outline", outlineShader, false) : matOpaque;
                var fxOpaque = Mat("DL_FX_Opaque", fxShader, false);
                var fxTrans = Mat("DL_FX_Transparent", fxShader, true);

                EditorUtility.DisplayProgressBar("DropLands", "Primitive meshes", 0.15f);
                var lib = GetOrCreate<PrimitiveLibrary>(DataDir + "/Art/Primitives.asset");
                string[] primNames = { "box", "cyl", "cone", "peakbase", "sphere", "disc", "ring", "thinring", "stone0", "stone1", "stone2", "stone3" };
                lib.meshes = new Mesh[primNames.Length];
                for (int i = 0; i < primNames.Length; i++)
                {
                    var parts = new List<Part> { new Part { mesh = primNames[i], m = Matrix4x4.identity, col = Color.white, emit = 0 } };
                    lib.meshes[i] = SaveMesh(MeshBaker.Bake("DL_Prim_" + primNames[i], parts, prims), $"{MeshDir}/Prim_{primNames[i]}.asset");
                }
                lib.fxOpaque = fxOpaque; lib.fxTransparent = fxTrans;
                EditorUtility.SetDirty(lib);

                EditorUtility.DisplayProgressBar("DropLands", "Models", 0.25f);
                var models = MiniJson.O(MiniJson.Parse(File.ReadAllText(ExportDir + "/models.json")));
                var P = new Dictionary<string, GameObject>();
                int n = 0;
                foreach (var kv in models)
                {
                    string name = kv.Key;
                    if (name.StartsWith("hero_") || name == "camp_all") continue;
                    if ((n++ & 15) == 0) EditorUtility.DisplayProgressBar("DropLands", "Models: " + name, 0.25f + 0.35f * n / models.Count);
                    string folder = name.StartsWith("pickup_") ? "Loot" : name.StartsWith("sword_") || name.StartsWith("bow_") || name.StartsWith("staff_") ? "Weapons"
                        : name == "mountain" || name == "tower" || name == "approach" || name.StartsWith("sling_") ? "Environment" : "Props";
                    outlineNext = folder == "Loot" || folder == "Weapons";
                    castNext = !(name == "mountain" || name == "approach" || name.StartsWith("tower"));
                    P[name] = StaticPrefab(name, ReadParts(MiniJson.O(kv.Value)), folder);
                    outlineNext = false; castNext = true;
                }
                // the camp: everything but the fire, then the fire with its flames as separate pieces that flicker
                var campParts = ReadParts(MiniJson.O(models["camp_all"]));
                var still = campParts.FindAll(p => p.emit < 1.5f);
                var fire = campParts.FindAll(p => p.emit >= 1.5f);
                P["camp"] = StaticPrefab("camp", still, "Environment");
                P["camp_fire"] = FirePrefab(fire);
                // rigs: no outlines on the hero and animals for now (set true to bring them back, then re-import)
                outlineNext = OutlineCharacters;
                string[] heroNodes = { "Leg_L", "Leg_R", "Arm_L", "Arm_R", "Hand_R" };
                foreach (var kv in models) if (kv.Key.StartsWith("hero_")) P[kv.Key] = ExportedRig(kv.Key, MiniJson.O(kv.Value), heroNodes);
                P["fox"] = FoxRig();
                P["sheep"] = AnimalRig("sheep", 1);
                for (int t = 2; t <= 5; t++) P["cow_t" + t] = AnimalRig("cow_t" + t, t);
                outlineNext = false;

                EditorUtility.DisplayProgressBar("DropLands", "Icons", 0.65f);
                var icon = new Dictionary<string, Sprite>();
                foreach (var f in Directory.GetFiles(IconDir, "*.png")) { var nm = Path.GetFileNameWithoutExtension(f); icon[nm] = Icon(f.Replace('\\', '/')); }
                Sprite Ic(string k) => icon.TryGetValue(k, out var s) ? s : null;

                EditorUtility.DisplayProgressBar("DropLands", "Data", 0.7f);
                var cfg = GetOrCreate<GameConfig>(ConfigPath);
                cfg.progression = cfg.progression != null ? cfg.progression : GetOrCreate<ProgressionConfig>(DataDir + "/Config/Progression.asset");
                cfg.combat = cfg.combat != null ? cfg.combat : GetOrCreate<CombatConfig>(DataDir + "/Config/Combat.asset");
                cfg.aim = cfg.aim != null ? cfg.aim : GetOrCreate<AimConfig>(DataDir + "/Config/AimFlight.asset");
                cfg.cameraShots = cfg.cameraShots != null ? cfg.cameraShots : GetOrCreate<CameraConfig>(DataDir + "/Config/CameraShots.asset");
                cfg.world = cfg.world != null ? cfg.world : GetOrCreate<WorldRules>(DataDir + "/Config/WorldRules.asset");
                // two looks: the HTML prototype exactly, and the polished mobile look (toon ramp, shadows, rim, outlines)
                if (AssetDatabase.LoadAssetAtPath<VisualTheme>(DataDir + "/Art/VisualTheme.asset") != null && AssetDatabase.LoadAssetAtPath<VisualTheme>(DataDir + "/Art/VisualTheme_HTML.asset") == null)
                    AssetDatabase.MoveAsset(DataDir + "/Art/VisualTheme.asset", DataDir + "/Art/VisualTheme_HTML.asset");
                var htmlTheme = GetOrCreate<VisualTheme>(DataDir + "/Art/VisualTheme_HTML.asset");
                var mobileTheme = GetOrCreate<VisualTheme>(DataDir + "/Art/VisualTheme_Mobile.asset", MobileLook.InitMobileTheme);
                foreach (var th in new[] { htmlTheme, mobileTheme })
                {
                    if (th.opaque == null) th.opaque = matOpaque;
                    if (th.transparent == null) th.transparent = matTrans;
                    if (th.outlined == null) th.outlined = matOutline;
                    EditorUtility.SetDirty(th);
                }
                if (cfg.theme == null) cfg.theme = mobileTheme;
                cfg.ui = cfg.ui != null ? cfg.ui : GetOrCreate<UIStyle>(DataDir + "/Art/UIStyle.asset");
                if (cfg.ui.homeButtonIcon == null) cfg.ui.homeButtonIcon = Ic("eagle");
                if (cfg.ui.bagIcon == null) cfg.ui.bagIcon = Ic("bag");
                if (cfg.ui.settingsIcon == null) cfg.ui.settingsIcon = Ic("settings");
                EditorUtility.SetDirty(cfg.ui);
                cfg.audio = cfg.audio != null ? cfg.audio : GetOrCreate<AudioLibrary>(DataDir + "/Art/AudioLibrary.asset");
                cfg.primitives = lib;

                // art slots (EntityVisual)
                var V = new Dictionary<string, EntityVisual>();
                {
                    var vs = new List<EntityVisual.Variant>();
                    for (int v = 0; v < 2; v++) for (int t = 1; t <= 5; t++) for (int l = 1; l <= 4; l++)
                        vs.Add(Var($"{(v == 0 ? "cone" : "round")} tree, zone {t}, look {l}", v, t, l, P[$"tree_v{v}_t{t}_l{l}"]));
                    var dead = new List<EntityVisual.Variant>();
                    for (int l = 1; l <= 4; l++) dead.Add(Var($"stump, look {l}", -1, -1, l, P[$"tree_dead_l{l}"]));
                    V["Tree"] = Visual("Tree", "variant: 0 = cone tree, 1 = round tree\ntier: valley zone 1-5 (every 95 m)\nlook: 1-4, older and bigger farther out (more wood)",
                        P["tree_v0_t1_l1"], vs, P["tree_dead_l1"], dead, v => { v.hitShake = 0.5f; v.hitShakeSpeed = 50; v.shakeTilts = true; v.hitFlash = 0.6f; });
                }
                {
                    var vs = new List<EntityVisual.Variant>();
                    for (int v = 0; v < 3; v++) for (int t = 1; t <= 5; t++) for (int l = 1; l <= 2; l++)
                        vs.Add(Var($"rock shape {v}, zone {t}, look {l}", v, t, l, P[$"rock_v{v}_t{t}_l{l}"]));
                    V["Rock"] = Visual("Rock", "variant: shape 0-2\ntier: valley zone 1-5 (zone 3+ has a crystal)\nlook: 2 = weathered, with moss",
                        P["rock_v0_t1_l1"], vs, P["rock_dead"], null, v => { v.hitShake = 0.3f; v.hitShakeSpeed = 60; v.shakeTilts = false; v.hitFlash = 0.6f; });
                }
                {
                    var vs = new List<EntityVisual.Variant>();
                    for (int hi = 0; hi < 8; hi++) for (int l = 1; l <= 3; l++)
                    {
                        float h = 2.5f + hi * 0.5f;
                        vs.Add(Var($"ruin {h:0.0} m, look {l}", hi, -1, l, P[$"ruin_h{h.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)}_l{l}"]));
                    }
                    V["Ruin"] = Visual("Ruin", "variant: column height step 0-7 (2.5 m to 6 m)\nlook: 1-3, older farther out (moss, then ivy)",
                        P["ruin_h4.0_l1"], vs, P["ruin_dead"], null, v => { v.hitShake = 0.3f; v.hitShakeSpeed = 60; v.shakeTilts = false; v.hitFlash = 0.6f; });
                }
                V["Altar"] = Visual("StormAltar", "The storm shrine's crystal altar (storms come in a later pass).", P["altar"], null, P["altar_dead"], null, v => { v.shakeTilts = false; v.hitShake = 0.2f; });
                V["Sheep"] = Visual("Sheep", "Rig pivots: Head, Leg_FL, Leg_FR, Leg_BL, Leg_BR.", P["sheep"], null, null, null, v => { v.hitFlash = 0.8f; });
                {
                    var vs = new List<EntityVisual.Variant>();
                    for (int t = 2; t <= 5; t++) vs.Add(Var($"cow, zone {t}", -1, t, -1, P["cow_t" + t]));
                    V["Cow"] = Visual("Cow", "tier: valley zone 2-5 (darker brown farther out).\nRig pivots: Head, Leg_FL, Leg_FR, Leg_BL, Leg_BR.", P["cow_t2"], vs, null, null, v => { v.hitFlash = 0.8f; });
                }
                V["Fox"] = Visual("Fox", "Rig pivots: Head, Tail, Leg_FL, Leg_FR, Leg_BL, Leg_BR.\nAnimator parameters (optional): Speed, Windup, Hit.", P["fox"], null, null, null, v => { v.hitFlash = 0.9f; });
                {
                    var vs = new List<EntityVisual.Variant>();
                    for (int b = 0; b <= 4; b++) vs.Add(Var($"Body evolution {b}", b, -1, 0, P["hero_b" + b]));
                    vs.Add(Var("Body evolution 0 + leather", 0, -1, 1, P["hero_b0_first"]));
                    vs.Add(Var("Body evolution 1 + leather", 1, -1, 1, P["hero_b1_first"]));
                    for (int b = 2; b <= 4; b++) vs.Add(Var($"Body evolution {b}", b, -1, 1, P["hero_b" + b]));
                    V["Hero"] = Visual("Hero", "variant: Body evolution 0-4 (armour; it all turns gold at 4)\nlook: 1 once Body has been upgraded (leather jerkin before the 2nd evolution)\nRig pivots: Leg_L, Leg_R, Arm_L, Arm_R, Hand_R (the weapon goes here). Animator (optional): Speed, Attack, Hit, Sit.", P["hero_b0"], vs, null, null, null);
                }
                {
                    var vs = new List<EntityVisual.Variant>();
                    for (int m = 0; m <= 4; m++) for (int f = 0; f <= 1; f++) vs.Add(Var($"Slingshot evolution {m}{(f == 1 ? ", upgraded once" : "")}", m, -1, f, P[$"sling_m{m}_f{f}"]));
                    V["Slingshot"] = Visual("Slingshot", "variant: Slingshot evolution 0-4\nlook: 1 once the Slingshot has been upgraded (leather bindings)\nThe bands and the pouch are drawn by the game (colours in the Visual Theme).", P["sling_m0_f0"], vs, null, null, null);
                }
                {
                    var vs = new List<EntityVisual.Variant>();
                    for (int m = 0; m <= 3; m++) vs.Add(Var($"Weapon evolution {m}", m, -1, -1, P["sword_m" + m]));
                    V["Sword"] = Visual("Sword", "variant: Weapon evolution 0-3. Pivot at the hand; the blade points along +Y.", P["sword_m0"], vs, null, null, null);
                }
                foreach (var res in new[] { "wood", "stone", "meat" })
                {
                    var vs = new List<EntityVisual.Variant>();
                    for (int l = 1; l <= 4; l++) vs.Add(Var($"{res}, look {l}", -1, -1, l, P[$"pickup_{res}_l{l}"]));
                    V["Pickup_" + res] = Visual("Loot_" + char.ToUpper(res[0]) + res.Substring(1), "look: 1-4, more and bigger pieces from farther out (pays the same)", P[$"pickup_{res}_l1"], vs, null, null, null);
                }
                V["Camp"] = Visual("Camp", "The campfire camp at home (without the fire).", P["camp"], null, null, null, null);
                V["CampFire"] = Visual("CampFire", "The fire: children Flame_Outer, Flame_Inner, Glow flicker (CampFire component).", P["camp_fire"], null, null, null, null);
                V["Mountain"] = Visual("Mountain", "Background mountain, built 1 x 1 (scaled by the layout's size and height).", P["mountain"], null, null, null, null);
                V["Tower"] = Visual("Tower", "The far tower at the valley's end.", P["tower"], null, null, null, null);
                if (P.ContainsKey("approach")) V["Approach"] = Visual("OldRoad", "The old ruin-stone road from the camp.", P["approach"], null, null, null, null);

                // resources, upgrades, weapons
                cfg.wood = Res("Wood", ResourceKind.Wood, "Wood", "🪵", new Color(0.784f, 0.541f, 0.29f), Ic("wood"), V["Pickup_wood"]);
                cfg.stone = Res("Stone", ResourceKind.Stone, "Stone", "🪨", new Color(0.7f, 0.72f, 0.78f), Ic("stone"), V["Pickup_stone"]);
                cfg.meat = Res("Meat", ResourceKind.Meat, "Meat", "🍖", new Color(0.9f, 0.35f, 0.3f), Ic("meat"), V["Pickup_meat"]);
                cfg.slingUpgrade = Upg("Slingshot", UpgradeKind.Slingshot, "Slingshot", cfg.wood, 33, 8, "Range", "m", Ic("slingshot"));
                cfg.bodyUpgrade = Upg("Body", UpgradeKind.Body, "Body", cfg.meat, 20, 0, "HP", "", Ic("body"));
                cfg.weaponUpgrade = Upg("Weapon", UpgradeKind.Weapon, "Weapon", cfg.stone, 30, 0, "Damage", "", Ic("sword"));
                cfg.hands = Wpn("Hands", "hands", "Bare hands", 0.6f, 0.45f, true, Ic("hands"), null);
                cfg.sword = Wpn("Sword", "sword", "Sword", 1f, 0.45f, false, Ic("sword"), V["Sword"]);

                // design slots (EntityDefinition)
                cfg.tree = Ent("Tree", EntityKind.Tree, "Tree", 20, cfg.wood, 2, 1, 90, new Color(0.6f, 0.42f, 0.25f), new Color(0.3f, 0.6f, 0.25f), 5, 2, 5, 0.35f, 1, 5, true, 2.6f, V["Tree"]);
                cfg.rock = Ent("Rock", EntityKind.Rock, "Rock", 24, cfg.stone, 3, 1, 100, new Color(0.65f, 0.65f, 0.68f), new Color(0.6f, 0.6f, 0.62f), 6, 1, 6, 0.35f, 1, 6, true, 1.8f, V["Rock"]);
                cfg.ruin = Ent("Ruin", EntityKind.Ruin, "Ruin", 42, cfg.stone, 3, 1, 240, new Color(0.65f, 0.65f, 0.68f), new Color(0.8f, 0.72f, 0.58f), 8, 2, 6, 0.4f, 1, 6, true, 1.8f, V["Ruin"]);
                cfg.altar = Ent("StormAltar", EntityKind.Altar, "Storm altar", 1, null, 0, 1, 300, new Color(0.6f, 0.8f, 1f), new Color(0.6f, 0.85f, 1f), 10, 2, 6, 0.3f, 1, 6, false, 2.4f, V["Altar"]);
                cfg.sheep = Ent("Sheep", EntityKind.Animal, "Sheep", 14, cfg.meat, 2, 1.5f, 60, new Color(0.9f, 0.35f, 0.3f), new Color(0.9f, 0.3f, 0.25f), 6, 1, 5, 0.25f, 0.8f, 5, false, 1.5f, V["Sheep"]);
                cfg.cow = Ent("Cow", EntityKind.Animal, "Cow", 14, cfg.meat, 2, 1.5f, 60, new Color(0.9f, 0.35f, 0.3f), new Color(0.9f, 0.3f, 0.25f), 6, 1, 5, 0.25f, 0.8f, 5, false, 1.7f, V["Cow"]);
                cfg.fox = Ent("Fox", EntityKind.Fox, "Fox", 22, cfg.meat, 3, 3, 75, new Color(1f, 0.85f, 0.6f), new Color(0.95f, 0.5f, 0.2f), 10, 0.8f, 5, 0.25f, 0.8f, 5, false, 1.6f, V["Fox"]);

                cfg.hero = V["Hero"]; cfg.slingshot = V["Slingshot"]; cfg.camp = V["Camp"]; cfg.campFire = V["CampFire"];
                cfg.mountain = V["Mountain"]; cfg.tower = V["Tower"]; cfg.approach = V.TryGetValue("Approach", out var ap) ? ap : null;

                EditorUtility.DisplayProgressBar("DropLands", "World layout", 0.8f);
                cfg.layout = ImportLayout();

                EditorUtility.DisplayProgressBar("DropLands", "Terrain", 0.9f);
                var terrain = new DLTerrain(cfg.layout, cfg.world);
                var ground = SaveMesh(terrain.BuildGround(cfg.theme), MeshDir + "/Ground.asset");
                var plats = SaveMesh(terrain.BuildPlateaus(cfg.theme), MeshDir + "/Plateaus.asset");
                cfg.ground = Visual("Ground", "The valley floor, built from the World Layout and the theme's zone colours (DropLands > Rebuild Terrain).", MeshPrefab("Ground", ground, "Environment"), null, null, null, null);
                cfg.plateaus = Visual("Plateaus", "Plateaus, cliffs and ramps, built from the World Layout.", MeshPrefab("Plateaus", plats, "Environment"), null, null, null, null);

                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[DropLands] Imported {P.Count} prefabs, {cfg.layout.objects.Count} world objects, {cfg.layout.animals.Count} animals, {cfg.layout.foxes.Count} foxes. Config: {ConfigPath}");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("DropLands/Rebuild Terrain From Layout", priority = 20)]
        public static void RebuildTerrain()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (cfg == null) { Debug.LogError("[DropLands] Import the HTML export first."); return; }
            var terrain = new DLTerrain(cfg.layout, cfg.world);
            SaveMesh(terrain.BuildGround(cfg.theme), MeshDir + "/Ground.asset");
            SaveMesh(terrain.BuildPlateaus(cfg.theme), MeshDir + "/Plateaus.asset");
            AssetDatabase.SaveAssets();
            Debug.Log("[DropLands] Terrain rebuilt.");
        }

        // ------------------------------------------------------------------ prefabs
        static List<Part> ReadParts(Dictionary<string, object> model)
        {
            var list = new List<Part>();
            foreach (var po in MiniJson.A(model, "parts"))
            {
                var p = MiniJson.O(po);
                var c = MiniJson.A(p, "col");
                list.Add(new Part { mesh = MiniJson.S(p, "mesh"), m = MeshBaker.FromJs(MiniJson.A(p, "m")), col = new Color(MiniJson.F(c[0]), MiniJson.F(c[1]), MiniJson.F(c[2]), MiniJson.F(c[3])), emit = MiniJson.F(p, "emit") });
            }
            return list;
        }

        static Material[] MatsFor(IList<Part> parts)
        {
            bool o = MeshBaker.HasOpaque(parts), t = MeshBaker.HasTransparent(parts);
            var op = outlineNext ? matOutline : matOpaque;
            return o && t ? new[] { op, matTrans } : t ? new[] { matTrans } : new[] { op };
        }

        static void AddRenderer(GameObject go, Mesh mesh, Material[] mats)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            bool opaque = false; foreach (var m in mats) if (m != matTrans) opaque = true;
            mr.shadowCastingMode = castNext && opaque ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        static GameObject StaticPrefab(string name, List<Part> parts, string folder)
        {
            var mesh = SaveMesh(MeshBaker.Bake("DL_" + name, parts, prims), $"{MeshDir}/{name}.asset");
            var go = new GameObject(name);
            AddRenderer(go, mesh, MatsFor(parts));
            return SavePrefab(go, $"{PrefabDir}/{folder}/{name}.prefab");
        }

        static GameObject MeshPrefab(string name, Mesh mesh, string folder)
        {
            var go = new GameObject(name);
            castNext = name != "Ground";
            AddRenderer(go, mesh, new[] { matOpaque });
            castNext = true;
            return SavePrefab(go, $"{PrefabDir}/{folder}/{name}.prefab");
        }

        static GameObject FirePrefab(List<Part> fire)
        {
            var go = new GameObject("camp_fire");
            var cf = go.AddComponent<CampFire>();
            string[] names = { "Flame_Outer", "Flame_Inner", "Glow" };
            for (int i = 0; i < fire.Count; i++)
            {
                var p = fire[i];
                var M = p.m;
                Vector3 pos = M.GetColumn(3);
                Vector3 sc = new Vector3(((Vector3)M.GetColumn(0)).magnitude, ((Vector3)M.GetColumn(1)).magnitude, ((Vector3)M.GetColumn(2)).magnitude);
                var unit = new Part { mesh = p.mesh, m = Matrix4x4.identity, col = p.col, emit = p.emit };
                var mesh = SaveMesh(MeshBaker.Bake("DL_fire_" + i, new List<Part> { unit }, prims), $"{MeshDir}/camp_fire_{i}.asset");
                var child = new GameObject(i < names.Length ? names[i] : "Fire " + i);
                child.transform.SetParent(go.transform, false);
                child.transform.localPosition = new Vector3(pos.x, pos.y, -pos.z);
                child.transform.localScale = sc;
                AddRenderer(child, mesh, MatsFor(new List<Part> { unit }));
                if (i == 0) cf.flameOuter = child.transform; else if (i == 1) cf.flameInner = child.transform; else if (i == 2) cf.glow = child.transform;
            }
            return SavePrefab(go, $"{PrefabDir}/Environment/camp_fire.prefab");
        }

        sealed class Pivot { public string name, parent; public float px, py, pz, rx, ry, rz, sx = 1, sy = 1, sz = 1; public List<Part> parts = new List<Part>(); }

        static GameObject Rig(string name, List<Part> rootParts, List<Pivot> pivots, string folder)
        {
            var go = new GameObject(name);
            if (rootParts.Count > 0) AddRenderer(go, SaveMesh(MeshBaker.Bake("DL_" + name, rootParts, prims), $"{MeshDir}/{name}.asset"), MatsFor(rootParts));
            var made = new Dictionary<string, Transform>();
            foreach (var pv in pivots)
            {
                var t = new GameObject(pv.name).transform;
                t.SetParent(pv.parent != null && made.TryGetValue(pv.parent, out var par) ? par : go.transform, false);
                t.localPosition = new Vector3(pv.px, pv.py, -pv.pz);
                t.localRotation = Js.Euler(pv.rx, pv.ry, pv.rz);
                t.localScale = new Vector3(pv.sx, pv.sy, pv.sz);
                if (pv.parts.Count > 0) AddRenderer(t.gameObject, SaveMesh(MeshBaker.Bake($"DL_{name}_{pv.name}", pv.parts, prims), $"{MeshDir}/{name}_{pv.name}.asset"), MatsFor(pv.parts));
                made[pv.name] = t;
            }
            return SavePrefab(go, $"{PrefabDir}/{folder}/{name}.prefab");
        }

        /// <summary>A rig recorded from the HTML drawing code: its node() frames become pivots.</summary>
        static GameObject ExportedRig(string name, Dictionary<string, object> model, string[] nodeNames)
        {
            var parts = ReadParts(model);
            var partNodes = new List<int>();
            foreach (var po in MiniJson.A(model, "parts")) partNodes.Add(MiniJson.I(MiniJson.O(po), "node", -1));
            var rootParts = new List<Part>();
            var pivots = new List<Pivot>();
            var world = new Dictionary<int, Matrix4x4>();
            foreach (var no in MiniJson.A(model, "nodes"))
            {
                var nd = MiniJson.O(no);
                int id = MiniJson.I(nd, "id"), parent = MiniJson.I(nd, "parent");
                var p = MiniJson.A(nd, "p");
                world[id] = MeshBaker.FromJs(MiniJson.A(nd, "m"));
                pivots.Add(new Pivot
                {
                    name = id - 1 < nodeNames.Length ? nodeNames[id - 1] : "Node" + id,
                    parent = parent > 0 && parent - 1 < nodeNames.Length ? nodeNames[parent - 1] : null,
                    px = MiniJson.F(p[0]), py = MiniJson.F(p[1]), pz = MiniJson.F(p[2]), rx = MiniJson.F(p[3]), ry = MiniJson.F(p[4]), rz = MiniJson.F(p[5]),
                    sx = MiniJson.F(p[6]), sy = MiniJson.F(p[7]), sz = MiniJson.F(p[8]),
                });
            }
            for (int i = 0; i < parts.Count; i++)
            {
                int nid = partNodes[i];
                if (nid <= 0 || !world.ContainsKey(nid)) { rootParts.Add(parts[i]); continue; }
                var part = parts[i];
                part.m = world[nid].inverse * part.m;
                pivots[nid - 1].parts.Add(part);
            }
            return Rig(name, rootParts, pivots, "Characters");
        }

        static Part Pt(string mesh, float px, float py, float pz, float rx, float ry, float rz, float sx, float sy, float sz, Color col, float emit = 0)
            => new Part { mesh = mesh, m = MeshBaker.JsTrs(px, py, pz, rx, ry, rz, sx, sy, sz), col = col, emit = emit };

        /// <summary>drawFox() at rest, split into pivots for the legs, the head and the tail.</summary>
        static GameObject FoxRig()
        {
            Color fur = new Color(0.93f, 0.47f, 0.16f), white = new Color(0.97f, 0.94f, 0.9f), dark = new Color(0.18f, 0.12f, 0.1f);
            var root = new List<Part>
            {
                Pt("box", 0, 0.55f, 0.05f, 0, 0, 0, 0.44f, 0.4f, 0.95f, fur),
                Pt("box", 0, 0.5f, -0.36f, 0, 0, 0, 0.36f, 0.3f, 0.2f, white),
            };
            var head = new Pivot { name = "Head", px = 0, py = 0.8f, pz = -0.45f };
            head.parts.Add(Pt("box", 0, 0, -0.13f, 0, 0, 0, 0.38f, 0.32f, 0.36f, fur));
            head.parts.Add(Pt("box", 0, -0.06f, -0.39f, 0, 0, 0, 0.18f, 0.14f, 0.24f, white));
            head.parts.Add(Pt("box", 0, -0.04f, -0.52f, 0, 0, 0, 0.08f, 0.08f, 0.06f, dark));
            foreach (var s in new[] { -1f, 1f })
            {
                head.parts.Add(Pt("cone", s * 0.12f, 0.13f, -0.1f, 0, 0, s * -0.15f, 0.09f, 0.22f, 0.06f, fur));
                head.parts.Add(Pt("sphere", s * 0.1f, 0.06f, -0.32f, 0, 0, 0, 0.06f, 0.06f, 0.04f, dark));
            }
            var pivots = new List<Pivot> { head };
            pivots.AddRange(Legs(0.15f, 0.18f, -0.3f, 0.38f, 0.1f, 0.36f, 0.1f, dark));
            var tail = new Pivot { name = "Tail", px = 0, py = 0.62f, pz = 0.5f, rx = 0.7f };
            tail.parts.Add(Pt("box", 0, 0, 0.28f, 0, 0, 0, 0.2f, 0.2f, 0.55f, fur));
            tail.parts.Add(Pt("box", 0, 0, 0.62f, 0, 0, 0, 0.16f, 0.16f, 0.16f, white));
            pivots.Add(tail);
            return Rig("fox", root, pivots, "Characters");
        }

        /// <summary>drawAnimal() at rest: a sheep (tier 1) or a horned cow (tier 2+, browner farther out).</summary>
        static GameObject AnimalRig(string name, int tier)
        {
            bool sheep = tier == 1;
            Color body = sheep ? new Color(0.95f, 0.95f, 0.9f) : new Color(0.5f + 0.05f * tier, 0.32f, 0.22f);
            Color dark = sheep ? new Color(0.25f, 0.22f, 0.2f) : new Color(0.3f, 0.2f, 0.15f);
            var root = new List<Part> { Pt(sheep ? "sphere" : "box", 0, 0.75f, 0, 0, 0, 0, 1.0f, 0.8f, 1.4f, body) };
            var head = new Pivot { name = "Head", px = 0, py = 0.9f, pz = -0.8f };
            head.parts.Add(Pt("box", 0, 0, 0, 0, 0, 0, 0.45f, 0.45f, 0.5f, dark));
            if (!sheep) foreach (var sd in new[] { -1f, 1f }) head.parts.Add(Pt("cone", sd * 0.2f, -0.15f, -0.25f, -1.2f, 0, 0, 0.06f, 0.3f, 0.06f, Color.white));
            var pivots = new List<Pivot> { head };
            pivots.AddRange(Legs(0.3f, 0.2f, -0.45f, 0.45f, 0.16f, 0.45f, 0.16f, dark));
            return Rig(name, root, pivots, "Characters");
        }

        static IEnumerable<Pivot> Legs(float lx, float ly, float zf, float zb, float sx, float sy, float sz, Color col)
        {
            foreach (var (nm, x, z) in new[] { ("Leg_FL", -lx, zf), ("Leg_FR", lx, zf), ("Leg_BL", -lx, zb), ("Leg_BR", lx, zb) })
            {
                var p = new Pivot { name = nm, px = x, py = ly, pz = z };
                p.parts.Add(Pt("box", 0, 0, 0, 0, 0, 0, sx, sy, sz, col));
                yield return p;
            }
        }

        // ------------------------------------------------------------------ data
        static EntityVisual.Variant Var(string label, int v, int t, int l, GameObject p) => new EntityVisual.Variant { label = label, variant = v, tier = t, look = l, prefab = p };

        static bool IsGenerated(UnityEngine.Object o) => o != null && AssetDatabase.GetAssetPath(o).StartsWith(GenDir);

        static bool AllGenerated(List<EntityVisual.Variant> list)
        {
            if (list == null) return true;
            foreach (var v in list) if (v != null && v.prefab != null && !IsGenerated(v.prefab)) return false;
            return true;
        }

        static EntityVisual Visual(string file, string meaning, GameObject prefab, List<EntityVisual.Variant> variants, GameObject dead, List<EntityVisual.Variant> deadVariants, Action<EntityVisual> init)
        {
            var v = GetOrCreate($"{DataDir}/Visuals/{file}.asset", init);
            v.variantKeyMeaning = meaning;
            if (v.prefab == null || IsGenerated(v.prefab)) v.prefab = prefab;
            if (AllGenerated(v.variants)) v.variants = variants ?? new List<EntityVisual.Variant>();
            if (v.deadPrefab == null || IsGenerated(v.deadPrefab)) v.deadPrefab = dead;
            if (AllGenerated(v.deadVariants)) v.deadVariants = deadVariants ?? new List<EntityVisual.Variant>();
            EditorUtility.SetDirty(v);
            return v;
        }

        static ResourceDefinition Res(string file, ResourceKind kind, string name, string emoji, Color col, Sprite icon, EntityVisual pickup)
        {
            var r = GetOrCreate<ResourceDefinition>($"{DataDir}/ResourceTypes/{file}.asset", x => { x.kind = kind; x.displayName = name; x.emoji = emoji; x.uiColor = col; });
            if (r.icon == null) r.icon = icon;
            if (r.pickupVisual == null) r.pickupVisual = pickup;
            EditorUtility.SetDirty(r);
            return r;
        }

        static UpgradeDefinition Upg(string file, UpgradeKind kind, string name, ResourceDefinition res, int baseCost, int firstCost, string stat, string unit, Sprite icon)
        {
            var u = GetOrCreate<UpgradeDefinition>($"{DataDir}/Upgrades/{file}.asset", x => { x.kind = kind; x.displayName = name; x.baseCost = baseCost; x.firstCost = firstCost; x.statName = stat; x.unit = unit; });
            if (u.resource == null) u.resource = res;
            if (u.icon == null) u.icon = icon;
            EditorUtility.SetDirty(u);
            return u;
        }

        static WeaponDefinition Wpn(string file, string id, string name, float mult, float interval, bool hands, Sprite icon, EntityVisual vis)
        {
            var w = GetOrCreate<WeaponDefinition>($"{DataDir}/Weapons/{file}.asset", x => { x.id = id; x.displayName = name; x.damageMult = mult; x.interval = interval; x.isHands = hands; x.emoji = hands ? "✊" : "🗡️"; });
            if (w.icon == null) w.icon = icon;
            if (w.visual == null) w.visual = vis;
            EditorUtility.SetDirty(w);
            return w;
        }

        static EntityDefinition Ent(string file, EntityKind kind, string name, float hp, ResourceDefinition drops, int worth, float lootBase, float regrow, Color hit, Color brk, int count, float height, float speed, float size, float life, float up, bool hand, float label, EntityVisual vis)
        {
            var e = GetOrCreate<EntityDefinition>($"{DataDir}/Entities/{file}.asset", x =>
            {
                x.kind = kind; x.displayName = name; x.baseHp = hp; x.drops = drops; x.objectWorth = worth; x.lootBase = lootBase; x.regrowSeconds = regrow;
                x.hitChunks = hit; x.breakChunks = brk; x.breakChunkCount = count; x.breakChunkHeight = height; x.breakChunkSpeed = speed; x.breakChunkSize = size; x.breakChunkLife = life; x.breakChunkUp = up;
                x.handLootApplies = hand; x.labelHeight = label;
            });
            if (e.visual == null) e.visual = vis;
            EditorUtility.SetDirty(e);
            return e;
        }

        static WorldLayout ImportLayout()
        {
            var L = GetOrCreate<WorldLayout>(DataDir + "/WorldLayout.asset");
            var w = MiniJson.O(MiniJson.Parse(File.ReadAllText(ExportDir + "/world.json")));
            L.seed = MiniJson.I(w, "seed", 1337);
            L.objects.Clear();
            foreach (var oo in MiniJson.A(w, "objects"))
            {
                var o = MiniJson.O(oo);
                string type = MiniJson.S(o, "type");
                var kind = type == "tree" ? EntityKind.Tree : type == "rock" ? EntityKind.Rock : type == "ruin" ? EntityKind.Ruin : EntityKind.Altar;
                L.objects.Add(new WorldLayout.StaticObj
                {
                    id = MiniJson.I(o, "id"), kind = kind, x = MiniJson.F(o, "x"), y = MiniJson.F(o, "y"), z = MiniJson.F(o, "z"), rot = MiniJson.F(o, "rot"),
                    s = MiniJson.F(o, "s", 1), r = MiniJson.F(o, "r", 0.9f), h = MiniJson.F(o, "h"), tier = MiniJson.I(o, "tier", 1), variant = MiniJson.I(o, "variant"),
                    maxHp = MiniJson.F(o, "maxHp", 1), k = MiniJson.F(o, "k", 1), lk = MiniJson.F(o, "lk", 1), lair = MiniJson.I(o, "lair"),
                });
            }
            L.animals.Clear();
            foreach (var ao in MiniJson.A(w, "animals"))
            {
                var a = MiniJson.O(ao);
                L.animals.Add(new WorldLayout.AnimalSpawn
                {
                    id = MiniJson.I(a, "id"), x = MiniJson.F(a, "x"), y = MiniJson.F(a, "y"), z = MiniJson.F(a, "z"), homeX = MiniJson.F(a, "homeX"), homeZ = MiniJson.F(a, "homeZ"),
                    rot = MiniJson.F(a, "rot"), tier = MiniJson.I(a, "tier", 1), maxHp = MiniJson.F(a, "maxHp", 1), k = MiniJson.F(a, "k", 1), lk = MiniJson.F(a, "lk", 1), r = MiniJson.F(a, "r", 0.9f), stray = MiniJson.B(a, "stray"),
                });
            }
            L.foxes.Clear();
            foreach (var fo in MiniJson.A(w, "foxes"))
            {
                var f = MiniJson.O(fo);
                L.foxes.Add(new WorldLayout.FoxSpawn
                {
                    id = MiniJson.I(f, "id"), x = MiniJson.F(f, "x"), y = MiniJson.F(f, "y"), z = MiniJson.F(f, "z"), homeX = MiniJson.F(f, "homeX"), homeZ = MiniJson.F(f, "homeZ"),
                    rot = MiniJson.F(f, "rot"), tier = MiniJson.I(f, "tier", 1), maxHp = MiniJson.F(f, "maxHp", 1), k = MiniJson.F(f, "k", 1), lk = MiniJson.F(f, "lk", 1),
                    r = MiniJson.F(f, "r", 0.55f), scale = MiniJson.F(f, "scale", 1.2f), pack = MiniJson.I(f, "pack", -1),
                });
            }
            L.lakes.Clear();
            foreach (var lo in MiniJson.A(w, "lakes")) { var l = MiniJson.O(lo); L.lakes.Add(new WorldLayout.Lake { x = MiniJson.F(l, "x"), z = MiniJson.F(l, "z"), r = MiniJson.F(l, "r"), y = MiniJson.F(l, "y") }); }
            L.plateaus.Clear();
            foreach (var po in MiniJson.A(w, "plateaus"))
            {
                var p = MiniJson.O(po);
                var pl = new WorldLayout.Plateau { id = MiniJson.I(p, "id"), x = MiniJson.F(p, "x"), z = MiniJson.F(p, "z"), r = MiniJson.F(p, "r"), h = MiniJson.F(p, "h"), ph = MiniJson.F(p, "ph"), content = MiniJson.S(p, "content") };
                foreach (var ro in MiniJson.A(p, "ramps")) { var r = MiniJson.O(ro); pl.ramps.Add(new WorldLayout.Ramp { ax = MiniJson.F(r, "ax"), az = MiniJson.F(r, "az"), bx = MiniJson.F(r, "bx"), bz = MiniJson.F(r, "bz"), w = MiniJson.F(r, "w", 4.2f), h0 = MiniJson.F(r, "h0"), h1 = MiniJson.F(r, "h1") }); }
                L.plateaus.Add(pl);
            }
            L.decor.Clear();
            foreach (var d0 in MiniJson.A(w, "decor")) { var d = MiniJson.O(d0); L.decor.Add(new WorldLayout.Decor { kind = MiniJson.S(d, "kind"), x = MiniJson.F(d, "x"), y = MiniJson.F(d, "y"), z = MiniJson.F(d, "z"), s = MiniJson.F(d, "s", 1), h = MiniJson.F(d, "h", 1) }); }
            var cage = MiniJson.O(w.TryGetValue("cage", out var c) ? c : null);
            L.hasCage = cage != null;
            if (cage != null) L.cage = new Vector3(MiniJson.F(cage, "x"), MiniJson.F(cage, "y"), MiniJson.F(cage, "z"));
            L.heightSamples.Clear();
            foreach (var so in MiniJson.A(w, "heightSamples")) { var s = (List<object>)so; L.heightSamples.Add(new Vector4(MiniJson.F(s[0]), MiniJson.F(s[1]), MiniJson.F(s[2]), MiniJson.F(s[3]))); }
            EditorUtility.SetDirty(L);
            return L;
        }

        // ------------------------------------------------------------------ asset helpers
        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static T GetOrCreate<T>(string path, Action<T> init = null) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            init?.Invoke(a);
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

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

        static GameObject SavePrefab(GameObject go, string path)
        {
            var p = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            return p;
        }

        static Material Mat(string name, Shader shader, bool transparent)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetFloat("_SrcBlend", transparent ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            m.SetFloat("_DstBlend", transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", transparent ? 0 : 1);
            m.SetFloat("_Cull", transparent ? (float)CullMode.Off : (float)CullMode.Back);
            m.SetFloat("_OffsetFactor", transparent ? -2 : 0);
            m.SetFloat("_OffsetUnits", transparent ? -2 : 0);
            m.renderQueue = transparent ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
            m.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
            if (m.HasProperty("_UseVertexColor")) { m.SetFloat("_UseVertexColor", 1); m.EnableKeyword("_DL_VERTEXCOLOR"); m.SetFloat("_Flat", 0); m.DisableKeyword("_DL_FLAT"); }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Sprite Icon(string path)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null && (ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
