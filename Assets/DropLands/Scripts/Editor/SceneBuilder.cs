using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace DropLands.EditorTools
{
    /// <summary>DropLands > Build Game Scene: a fresh scene with the camera, the sun, the lighting rig, the game, the HUD and the valley.</summary>
    public static class SceneBuilder
    {
        public const string ScenePath = HtmlImporter.Root + "/Scenes/DropLands.unity";

        [MenuItem("DropLands/Build Game Scene", priority = 1)]
        public static void Build()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(HtmlImporter.ConfigPath);
            if (cfg == null) { HtmlImporter.ImportAll(); cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(HtmlImporter.ConfigPath); }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            HtmlImporter.EnsureFolder(HtmlImporter.Root + "/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(HtmlImporter.ConfigPath); // (re)load after the scene switch unloaded unused assets

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = cfg.theme.fogColor;
            cam.fieldOfView = cfg.cameraShots.verticalFov;
            cam.nearClipPlane = cfg.cameraShots.near; cam.farClipPlane = cfg.cameraShots.far;
            cam.allowHDR = false; cam.allowMSAA = true;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = Js.ToUnity(0, 8.2f, 15f);
            camGo.transform.LookAt(Js.ToUnity(0, 0, -24f));

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.None;

            var rigGo = new GameObject("Lighting");
            var rig = rigGo.AddComponent<LightingRig>();
            rig.theme = cfg.theme; rig.sun = sun; rig.targetCamera = cam;
            rig.Apply();

            var gameGo = new GameObject("Game");
            var hud = gameGo.AddComponent<Hud>();
            var game = gameGo.AddComponent<DropLandsGame>();
            game.config = cfg; game.cam = cam; game.lighting = rig; game.hud = hud;
            gameGo.AddComponent<SfxPlayer>().library = cfg.audio;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            EnvironmentBuilder.Build(cfg, (p, parent) => (GameObject)PrefabUtility.InstantiatePrefab(p, parent));

            RenderSettings.skybox = null;
            EditorSceneManager.SaveScene(scene, ScenePath);
            MobileLook.ApplyToScene(cfg);
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (var s in EditorBuildSettings.scenes) if (s.path != ScenePath) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            Debug.Log("[DropLands] Scene built: " + ScenePath + " (set the Game view to a portrait size, e.g. 1080x2340, to see it as on a phone).");
        }

        [MenuItem("DropLands/Rebuild Environment In Open Scene", priority = 21)]
        public static void RebuildEnvironment()
        {
            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(HtmlImporter.ConfigPath);
            var old = GameObject.Find(EnvironmentBuilder.RootName);
            if (old != null) Object.DestroyImmediate(old);
            EnvironmentBuilder.Build(cfg, (p, parent) => (GameObject)PrefabUtility.InstantiatePrefab(p, parent));
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        [MenuItem("DropLands/Erase Saved Progress", priority = 40)]
        public static void EraseSave() { SaveData.Erase(); Debug.Log("[DropLands] Saved progress erased."); }
    }
}
