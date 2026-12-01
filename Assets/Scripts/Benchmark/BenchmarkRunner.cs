using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[Serializable]
public class BenchmarkScene
{
    public string Label;
    public bool Enabled = true;
#if UNITY_EDITOR
    [Tooltip("Drag the scene here. Scene Path follows it.")]
    public SceneAsset Scene;
#endif
    [Tooltip("Project path of the scene, e.g. Assets/Scenes/SampleScene.unity. Empty or missing = the run skips it and says so.")]
    public string ScenePath;
}

// Lives alone in the parent scene (Assets/Scenes/Benchmark.unity). Loads each implementation's scene additively,
// one at a time, warms it up, measures it for a fixed time, unloads it, and writes the results.
// The parent scene has no camera, light or UI of its own, so only the scene being measured renders.
// Nothing is drawn by the benchmark while it measures: the results panel is created after the last scene.
public class BenchmarkRunner : MonoBehaviour
{
    private const int MAX_FRAMES = 100_000;          // per scene, warm-up included
    private const int MAX_WARMUP_FRAMES_KEPT = MAX_FRAMES / 4;

    [Tooltip("Measured in this order. A scene with no path, a missing file, or Enabled off is listed as skipped.")]
    public List<BenchmarkScene> Scenes = new List<BenchmarkScene>();

    [Header("Protocol")]
    [Tooltip("Seconds each scene runs before measuring, so shader compiles, buffer generation and first-frame hitches stay out of the numbers.")]
    [Min(0f)] public float WarmupSeconds = 3f;
    [Tooltip("Warm-up also lasts at least this many frames.")]
    [Min(0)] public int MinWarmupFrames = 60;
    [Tooltip("Seconds of measurement per scene.")]
    [Min(1f)] public float MeasureSeconds = 10f;
    [Tooltip("Times the whole list runs. Interleaved (A B C, A B C) so heat and background load hit every scene alike.")]
    [Min(1)] public int Repetitions = 1;
    [Tooltip("Frames to idle after unloading a scene, before the next one loads.")]
    [Min(0)] public int SettleFrames = 30;

    [Header("Run")]
    public bool RunOnStart = true;
    [Tooltip("Also write every frame of every scene to its own CSV.")]
    public bool WritePerFrameCsv = true;
    [Tooltip("Players only: quit when the run is done (for scripted runs).")]
    public bool QuitWhenDone;

    [Header("Results panel (UI Toolkit)")]
    public PanelSettings ResultsPanelSettings;
    public VisualTreeAsset ResultsLayout;

    public bool IsRunning { get; private set; }

    private BenchmarkFrameLog log;
    private float[] scratch;
    private BenchmarkCounters counters;
    private int errorsLogged;
    private bool focusLost;
    private GameObject resultsView;

    private static double Now => Time.realtimeSinceStartupAsDouble;

    private void OnValidate()
    {
        SyncScenePaths();
    }

    private void OnEnable()
    {
        Application.logMessageReceived += OnLogMessage;
    }

    private void OnDisable()
    {
        Application.logMessageReceived -= OnLogMessage;
        counters?.Dispose();
        counters = null;
    }

    private void Start()
    {
        if (RunOnStart)
        {
            StartRun();
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && IsRunning)
        {
            focusLost = true;
        }
    }

    public void StartRun()
    {
        if (IsRunning)
        {
            return;
        }
        StartCoroutine(RunSuite());
    }

    private IEnumerator RunSuite()
    {
        IsRunning = true;
        SyncScenePaths();

        if (resultsView != null)
        {
            Destroy(resultsView);
            resultsView = null;
            yield return null;
        }

        log ??= new BenchmarkFrameLog(MAX_FRAMES);
        scratch ??= new float[MAX_FRAMES];
        counters ??= new BenchmarkCounters(); // started before the first scene so the counters are flowing by its warm-up

        BenchmarkEnvironment environment = BenchmarkEnvironment.Capture();
        string folder = BenchmarkReport.CreateRunFolder();
        var results = new List<BenchmarkSceneResult>();
        Debug.Log($"[Benchmark] Started. {Scenes.Count} scene(s) x {Repetitions} run(s), {WarmupSeconds:0.#} s warm-up + {MeasureSeconds:0.#} s each. Results: {folder}");

        for (int run = 1; run <= Repetitions; run++)
        {
            foreach (BenchmarkScene entry in Scenes)
            {
                if (entry == null)
                {
                    continue;
                }
                var result = new BenchmarkSceneResult(run, entry.Label, entry.ScenePath);
                results.Add(result);

                string unavailable = WhyUnavailable(entry);
                if (unavailable != null)
                {
                    result.Skip(unavailable);
                    Debug.Log($"[Benchmark] Run {run}: {result.Label} skipped: {unavailable}");
                    continue;
                }
                yield return RunScene(result, folder);
            }
        }

        BenchmarkReport.WriteSummary(folder, environment, results, this);
        BenchmarkReport.LogSummary(results);

        IsRunning = false;
        resultsView = BenchmarkResultsView.Show(ResultsPanelSettings, ResultsLayout, environment, results, folder, StartRun);

        if (QuitWhenDone && !Application.isEditor)
        {
            Application.Quit();
        }
    }

    private IEnumerator RunScene(BenchmarkSceneResult result, string folder)
    {
        Debug.Log($"[Benchmark] Run {result.Run}: {result.Label} ({result.ScenePath}) loading");
        errorsLogged = 0;
        focusLost = false;

        double loadStart = Now;
        AsyncOperation load = BeginLoad(result.ScenePath);
        if (load == null)
        {
            result.Fail("Unity refused to load the scene");
            yield break;
        }
        while (!load.isDone)
        {
            yield return null;
        }
        result.LoadMs = (Now - loadStart) * 1000.0;

        Scene scene = SceneManager.GetSceneByPath(result.ScenePath);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            result.Fail("scene did not load");
            yield break;
        }
        // The active scene owns lighting/render settings and receives objects its scripts create at runtime.
        SceneManager.SetActiveScene(scene);
        result.Cameras = CountEnabledCameras(scene);

        // Warm-up: same recording as measurement (kept for the per-frame CSV) but left out of the statistics.
        log.Count = 0;
        double last = Now;
        double warmupStart = last;
        int warmupFrames = 0;
        while (warmupFrames < MinWarmupFrames || Now - warmupStart < WarmupSeconds)
        {
            yield return null;
            double now = Now;
            if (log.Count < MAX_WARMUP_FRAMES_KEPT)
            {
                Record(true, (now - last) * 1000.0);
            }
            last = now;
            warmupFrames++;
        }
        result.WarmupFrames = warmupFrames;

        // Measurement: no logging, allocation or file IO in here.
        int measureStart = log.Count;
        int width = Screen.width;
        int height = Screen.height;
        double measureStartTime = last;
        while (last - measureStartTime < MeasureSeconds)
        {
            yield return null;
            if (log.Count >= log.Capacity)
            {
                result.Truncated = true;
                break;
            }
            double now = Now;
            Record(false, (now - last) * 1000.0);
            last = now;
            if (Screen.width != width || Screen.height != height)
            {
                result.ResolutionChanged = true;
            }
        }

        result.Status = "measured";
        result.Frames = log.Count - measureStart;
        result.Seconds = last - measureStartTime;
        result.Width = width;
        result.Height = height;
        result.ErrorsLogged = errorsLogged;
        result.FocusLost = focusLost;
        result.Compute(log, measureStart, scratch);

        AsyncOperation unload = SceneManager.UnloadSceneAsync(scene);
        while (unload != null && !unload.isDone)
        {
            yield return null;
        }

        if (WritePerFrameCsv)
        {
            BenchmarkReport.WriteFrames(folder, result, log);
        }
        Debug.Log($"[Benchmark] Run {result.Run}: {result.Label} done, {result.Frames} frames, {result.AvgFps:0.0} FPS average");

        yield return Resources.UnloadUnusedAssets();
        GC.Collect();
        for (int i = 0; i < SettleFrames; i++)
        {
            yield return null;
        }
    }

    private void Record(bool warmup, double frameMs)
    {
        int frame = log.Count++;
        log.IsWarmup[frame] = warmup;
        log.Channels[BenchmarkChannels.FRAME][frame] = (float)frameMs;
        counters.ReadInto(log.Channels, frame);
    }

    private void OnLogMessage(string message, string stackTrace, LogType type)
    {
        if (IsRunning && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
        {
            errorsLogged++;
        }
    }

    private void SyncScenePaths()
    {
#if UNITY_EDITOR
        foreach (BenchmarkScene entry in Scenes)
        {
            if (entry != null && entry.Scene != null)
            {
                entry.ScenePath = AssetDatabase.GetAssetPath(entry.Scene);
            }
        }
#endif
    }

    private static string WhyUnavailable(BenchmarkScene entry)
    {
        if (!entry.Enabled)
        {
            return "disabled";
        }
        if (string.IsNullOrEmpty(entry.ScenePath))
        {
            return "no scene assigned yet";
        }
#if UNITY_EDITOR
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.ScenePath) == null)
        {
            return "scene file not found: " + entry.ScenePath;
        }
#else
        if (SceneUtility.GetBuildIndexByScenePath(entry.ScenePath) < 0)
        {
            return "scene not included in this build: " + entry.ScenePath;
        }
#endif
        return null;
    }

    private static AsyncOperation BeginLoad(string scenePath)
    {
        var parameters = new LoadSceneParameters(LoadSceneMode.Additive);
#if UNITY_EDITOR
        // Loads by path without the scene being in Build Settings.
        return EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath, parameters);
#else
        return SceneManager.LoadSceneAsync(scenePath, parameters);
#endif
    }

    private static int CountEnabledCameras(Scene scene)
    {
        int count = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Camera cam in root.GetComponentsInChildren<Camera>())
            {
                if (cam.enabled)
                {
                    count++;
                }
            }
        }
        return count;
    }
}
