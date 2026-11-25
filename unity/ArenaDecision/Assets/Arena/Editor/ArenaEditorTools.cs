using System;
using ArenaDecision.Live;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ArenaDecisionEditor
{
    /// <summary>Generates the live scene and builds the macOS player (batchmode: -executeMethod ArenaDecisionEditor.ArenaEditorTools.X -quit).</summary>
    public static class ArenaEditorTools
    {
        public const string ScenePath = "Assets/Arena/Scenes/Live.unity";
        private const string Live = "Assets/Arena/Live/";

        [MenuItem("Arena/Build Live Scene")]
        public static void BuildLiveScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 7;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.086f, 0.094f, 0.114f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 200f;
            camGo.transform.rotation = Quaternion.Euler(30f, 45f, 0f);

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.85f;
            light.color = new Color(1f, 0.93f, 0.82f);
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.75f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; // dim cool fill: the torches carry the warmth
            RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.42f);

            var panel = LoadOrCreate(Live + "HudPanel.asset", () => ScriptableObject.CreateInstance<PanelSettings>());
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Live + "HudTheme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.match = 0.5f;
            EditorUtility.SetDirty(panel);

            var hudGo = new GameObject("Hud");
            hudGo.AddComponent<UIDocument>().panelSettings = panel;
            var hud = hudGo.AddComponent<HudView>();
            hud.style = AssetDatabase.LoadAssetAtPath<StyleSheet>(Live + "Hud.uss");
            var menu = hudGo.AddComponent<MenuView>(); // same UIDocument: the menu is an overlay tree above the HUD

            var lit = LoadOrCreate(Live + "Lit.mat", () => new Material(Shader.Find("Standard")));

            var boot = new GameObject("Bootstrap");
            var view = boot.AddComponent<ArenaView>();
            view.cam = cam;
            view.lit = lit;
            view.sprite = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            view.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BoardArt.Assign(boot);
            PickupArt.Assign(boot);
            var player = boot.AddComponent<EventPlayer>();
            player.view = view; player.hud = hud;
            var bootstrap = boot.AddComponent<ArenaBootstrap>();
            bootstrap.player = player; bootstrap.menu = menu;

            if (panel.themeStyleSheet == null || hud.style == null) throw new InvalidOperationException("HudTheme.tss or Hud.uss not imported");
            if (view.sprite == null || view.font == null) throw new InvalidOperationException("Built-in sprite material or font not found");
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save " + ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Arena: scene written to " + ScenePath);
        }

        // Reuses existing assets so regenerating the scene keeps their GUIDs (no churn in git).
        private static T LoadOrCreate<T>(string path, Func<T> make) where T : UnityEngine.Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = make();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        [MenuItem("Arena/Build macOS Player")]
        public static void BuildPlayer()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "../Build/ArenaDecision.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None,
            });
            Debug.Log("Arena: build " + report.summary.result + " → " + report.summary.outputPath + " (" + report.summary.totalErrors + " errors)");
            if (report.summary.result != BuildResult.Succeeded)
            {
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw new InvalidOperationException("Player build failed: " + report.summary.result);
            }
        }
    }
}
