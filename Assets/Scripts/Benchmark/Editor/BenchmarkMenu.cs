using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

// Blackhole > Benchmark menu. Also callable from the command line:
//   Unity -batchmode -projectPath <project> -executeMethod BenchmarkMenu.CreateBenchmarkScene -quit
public static class BenchmarkMenu
{
    public const string SCENE_PATH = "Assets/Scenes/Benchmark.unity";
    private const string UI_FOLDER = "Assets/UI/Benchmark";
    private const string PANEL_SETTINGS_PATH = UI_FOLDER + "/BenchmarkPanelSettings.asset";
    private const string THEME_PATH = UI_FOLDER + "/BenchmarkTheme.tss";
    private const string LAYOUT_PATH = UI_FOLDER + "/BenchmarkResults.uxml";

    // Never overwrites: if the scene exists it is left alone.
    [MenuItem("Blackhole/Benchmark/Create Benchmark Scene", priority = 0)]
    public static void CreateBenchmarkScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SCENE_PATH) != null)
        {
            Debug.LogWarning($"[Benchmark] {SCENE_PATH} already exists, left untouched. Use Blackhole > Benchmark > Open Benchmark Scene.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        PanelSettings panelSettings = GetOrCreatePanelSettings();
        var layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(LAYOUT_PATH);
        if (layout == null)
        {
            Debug.LogWarning($"[Benchmark] {LAYOUT_PATH} not found; the run still works and writes its files, but shows no results panel.");
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var runner = new GameObject("Benchmark Runner").AddComponent<BenchmarkRunner>();
        runner.Scenes = new List<BenchmarkScene>
        {
            Entry("Full Render", "Assets/Scenes/SampleScene.unity"),
            Entry("Baked", ""),
            Entry("Screen Space", "Assets/Scenes/ScreenSpaceScene.unity")
        };
        runner.ResultsPanelSettings = panelSettings;
        runner.ResultsLayout = layout;

        if (!EditorSceneManager.SaveScene(scene, SCENE_PATH))
        {
            Debug.LogError($"[Benchmark] Could not save {SCENE_PATH}.");
            return;
        }
        Debug.Log($"[Benchmark] Created {SCENE_PATH}. Press Play to run it. Assign the Baked scene on the Benchmark Runner when it exists.");
    }

    [MenuItem("Blackhole/Benchmark/Open Benchmark Scene", priority = 1)]
    public static void OpenBenchmarkScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SCENE_PATH) == null)
        {
            Debug.LogWarning($"[Benchmark] {SCENE_PATH} does not exist yet. Use Blackhole > Benchmark > Create Benchmark Scene.");
            return;
        }
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
        }
    }

    // Release player: the fair numbers. Development player: adds the counters that release players do not report
    // (Gfx Used Memory, GC allocations), at some cost to frame time.
    [MenuItem("Blackhole/Benchmark/Build Benchmark Player (Release)", priority = 20)]
    public static void BuildRelease()
    {
        Build(false);
    }

    [MenuItem("Blackhole/Benchmark/Build Benchmark Player (Development)", priority = 21)]
    public static void BuildDevelopment()
    {
        Build(true);
    }

    [MenuItem("Blackhole/Benchmark/Open Results Folder", priority = 40)]
    public static void OpenResultsFolder()
    {
        string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "BenchmarkResults");
        if (!Directory.Exists(folder))
        {
            Debug.Log("[Benchmark] No results yet: " + folder);
            return;
        }
        EditorUtility.RevealInFinder(folder);
    }

    // Builds the parent scene plus every enabled scene on the runner, without touching the project's Build Settings.
    private static void Build(bool development)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SCENE_PATH) == null)
        {
            Debug.LogWarning($"[Benchmark] {SCENE_PATH} does not exist yet. Use Blackhole > Benchmark > Create Benchmark Scene first.");
            return;
        }

        EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
        var runner = Object.FindFirstObjectByType<BenchmarkRunner>();
        if (runner == null)
        {
            Debug.LogError($"[Benchmark] No BenchmarkRunner in {SCENE_PATH}.");
            return;
        }

        var scenes = new List<string> { SCENE_PATH };
        foreach (BenchmarkScene entry in runner.Scenes)
        {
            string path = entry?.Scene != null ? AssetDatabase.GetAssetPath(entry.Scene) : entry?.ScenePath;
            if (entry != null && entry.Enabled && !string.IsNullOrEmpty(path) && AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null && !scenes.Contains(path))
            {
                scenes.Add(path);
            }
        }

        BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string folder = Path.Combine(projectRoot, "Builds", development ? "Benchmark-Development" : "Benchmark");
        string file = target switch
        {
            BuildTarget.StandaloneOSX => "BlackholeBenchmark.app",
            BuildTarget.StandaloneWindows => "BlackholeBenchmark.exe",
            BuildTarget.StandaloneWindows64 => "BlackholeBenchmark.exe",
            _ => "BlackholeBenchmark"
        };

        var options = new BuildPlayerOptions
        {
            scenes = scenes.ToArray(),
            locationPathName = Path.Combine(folder, file),
            target = target,
            targetGroup = BuildPipeline.GetBuildTargetGroup(target),
            options = development ? BuildOptions.Development : BuildOptions.None
        };

        Debug.Log($"[Benchmark] Building {(development ? "development" : "release")} player with: {string.Join(", ", scenes)}");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[Benchmark] Built {options.locationPathName}. Results will be written under the player's persistentDataPath/BenchmarkResults.");
            EditorUtility.RevealInFinder(options.locationPathName);
        }
        else
        {
            Debug.LogError($"[Benchmark] Build {report.summary.result}: {report.summary.totalErrors} error(s). See the Console.");
        }
    }

    private static BenchmarkScene Entry(string label, string path)
    {
        var entry = new BenchmarkScene { Label = label, Enabled = true, ScenePath = path };
        if (!string.IsNullOrEmpty(path))
        {
            entry.Scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }
        return entry;
    }

    private static PanelSettings GetOrCreatePanelSettings()
    {
        var existing = AssetDatabase.LoadAssetAtPath<PanelSettings>(PANEL_SETTINGS_PATH);
        if (existing != null)
        {
            return existing;
        }

        var panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        panelSettings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(THEME_PATH);
        panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panelSettings.referenceResolution = new Vector2Int(1920, 1080);
        panelSettings.match = 0.5f;
        AssetDatabase.CreateAsset(panelSettings, PANEL_SETTINGS_PATH);
        AssetDatabase.SaveAssets();
        return panelSettings;
    }
}
