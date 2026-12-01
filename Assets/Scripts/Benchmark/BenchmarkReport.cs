using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The machine and settings a run happened on. Numbers from two runs only compare if these match.
public sealed class BenchmarkEnvironment
{
    public readonly List<KeyValuePair<string, string>> Facts = new List<KeyValuePair<string, string>>();
    public readonly List<string> Warnings = new List<string>();
    public string OneLine;

    public static BenchmarkEnvironment Capture()
    {
        var env = new BenchmarkEnvironment();

        string build = Application.isEditor ? "Editor play mode" : Debug.isDebugBuild ? "Development player" : "Release player";
        string resolution = $"{Screen.width}x{Screen.height}";
        string api = SystemInfo.graphicsDeviceType.ToString();
        int quality = QualitySettings.GetQualityLevel();
        string qualityName = quality >= 0 && quality < QualitySettings.names.Length ? QualitySettings.names[quality] : quality.ToString();
        RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;

        env.Add("Captured", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        env.Add("Build", build);
        env.Add("Unity", Application.unityVersion);
        env.Add("Platform", Application.platform.ToString());
        env.Add("OS", SystemInfo.operatingSystem);
        env.Add("Device", SystemInfo.deviceModel);
        env.Add("CPU", $"{SystemInfo.processorType} ({SystemInfo.processorCount} threads, {SystemInfo.processorFrequency} MHz)");
        env.Add("RAM", $"{SystemInfo.systemMemorySize} MB");
        env.Add("GPU", $"{SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceVendor})");
        env.Add("Graphics API", SystemInfo.graphicsDeviceVersion);
        env.Add("VRAM", $"{SystemInfo.graphicsMemorySize} MB");
        env.Add("Resolution", resolution);
        env.Add("Display refresh", $"{Screen.currentResolution.refreshRateRatio.value:0.##} Hz");
        env.Add("Fullscreen mode", Screen.fullScreenMode.ToString());
        env.Add("Quality level", qualityName);
        env.Add("vSync count", QualitySettings.vSyncCount.ToString());
        env.Add("Target frame rate", Application.targetFrameRate.ToString());
        env.Add("Render pipeline", pipeline != null ? pipeline.name : "Built-in");

        if (pipeline is UniversalRenderPipelineAsset urp)
        {
            foreach (ScriptableRendererData data in urp.rendererDataList)
            {
                if (data == null)
                {
                    continue;
                }
                var features = new List<string>();
                foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                {
                    if (feature != null)
                    {
                        features.Add($"{feature.name} [{feature.GetType().Name}, {(feature.isActive ? "on" : "off")}]");
                    }
                }
                env.Add("Renderer " + data.name, features.Count > 0 ? string.Join("; ", features) : "no renderer features");
            }
        }

        if (Application.isEditor)
        {
            env.Warnings.Add("Editor play mode: numbers include Editor overhead. For real numbers run a player build (Blackhole > Benchmark > Build Benchmark Player).");
        }
        if (QualitySettings.vSyncCount != 0)
        {
            env.Warnings.Add($"vSync is on (vSyncCount = {QualitySettings.vSyncCount}): frame time is capped by the display refresh.");
        }
        if (Application.targetFrameRate > 0)
        {
            env.Warnings.Add($"Application.targetFrameRate = {Application.targetFrameRate} caps the frame rate.");
        }

        env.OneLine = $"{build}  ·  {SystemInfo.deviceModel}  ·  {SystemInfo.graphicsDeviceName} ({api})  ·  {resolution}  ·  Quality: {qualityName}  ·  Unity {Application.unityVersion}";
        return env;
    }

    private void Add(string key, string value)
    {
        Facts.Add(new KeyValuePair<string, string>(key, value));
    }
}

// Files written per run, all in one timestamped folder:
//   summary.csv        one row per scene per repetition, every statistic of every channel
//   environment.txt    machine, settings, protocol, metric definitions and sources
//   frames_*.csv       every frame of one scene (warm-up rows marked), when Write Per Frame Csv is on
// Editor: <project>/BenchmarkResults/<timestamp>/   Player: <persistentDataPath>/BenchmarkResults/<timestamp>/
public static class BenchmarkReport
{
    private static readonly CultureInfo INVARIANT = CultureInfo.InvariantCulture;

    public static string ResultsRoot
    {
        get
        {
            string root = Application.isEditor ? Directory.GetParent(Application.dataPath).FullName : Application.persistentDataPath;
            return Path.Combine(root, "BenchmarkResults");
        }
    }

    public static string CreateRunFolder()
    {
        string folder = Path.Combine(ResultsRoot, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", INVARIANT));
        Directory.CreateDirectory(folder);
        return folder;
    }

    public static void WriteFrames(string folder, BenchmarkSceneResult result, BenchmarkFrameLog log)
    {
        string path = Path.Combine(folder, $"frames_run{result.Run}_{FileSafe(result.Label)}.csv");
        using var writer = new StreamWriter(path, false, new UTF8Encoding(false));

        writer.Write("frame,phase");
        foreach (string name in BenchmarkChannels.CsvNames)
        {
            writer.Write(',');
            writer.Write(name);
        }
        writer.WriteLine();

        var line = new StringBuilder(256);
        for (int i = 0; i < log.Count; i++)
        {
            line.Clear();
            line.Append(i).Append(',').Append(log.IsWarmup[i] ? "warmup" : "measure");
            for (int c = 0; c < BenchmarkChannels.COUNT; c++)
            {
                line.Append(',').Append(Csv(log.Channels[c][i]));
            }
            writer.WriteLine(line);
        }
    }

    public static void WriteSummary(string folder, BenchmarkEnvironment env, List<BenchmarkSceneResult> results, BenchmarkRunner settings)
    {
        WriteEnvironment(Path.Combine(folder, "environment.txt"), env, results, settings);

        using var writer = new StreamWriter(Path.Combine(folder, "summary.csv"), false, new UTF8Encoding(false));
        var header = new List<string>
        {
            "run", "label", "scene", "status", "note", "load_ms", "warmup_frames", "frames", "seconds",
            "avg_fps", "one_percent_low_fps", "bound", "bound_gpu_pct", "bound_cpu_pct", "bound_balanced_pct",
            "bound_indeterminate_pct", "resolution", "cameras", "errors_logged", "resolution_changed", "focus_lost", "truncated"
        };
        foreach (string name in BenchmarkChannels.CsvNames)
        {
            foreach (string stat in new[] { "n", "mean", "median", "p95", "p99", "min", "max", "stdev" })
            {
                header.Add($"{name}_{stat}");
            }
        }
        writer.WriteLine(string.Join(",", header));

        foreach (BenchmarkSceneResult r in results)
        {
            var row = new List<string>
            {
                r.Run.ToString(INVARIANT), Quote(r.Label), Quote(r.ScenePath), r.Status, Quote(r.Note),
                Csv(r.LoadMs), r.WarmupFrames.ToString(INVARIANT), r.Frames.ToString(INVARIANT), Csv(r.Seconds),
                Csv(r.AvgFps), Csv(r.OnePercentLowFps), r.Measured ? r.Bound : "",
                Csv(r.BoundPercent(BenchmarkSceneResult.BOUND_GPU)), Csv(r.BoundPercent(BenchmarkSceneResult.BOUND_CPU)),
                Csv(r.BoundPercent(BenchmarkSceneResult.BOUND_BALANCED)), Csv(r.BoundPercent(BenchmarkSceneResult.BOUND_INDETERMINATE)),
                r.Measured ? $"{r.Width}x{r.Height}" : "", r.Cameras.ToString(INVARIANT), r.ErrorsLogged.ToString(INVARIANT),
                Flag(r.ResolutionChanged), Flag(r.FocusLost), Flag(r.Truncated)
            };
            foreach (BenchmarkStat s in r.Stats)
            {
                row.Add(s.Count.ToString(INVARIANT));
                row.Add(Csv(s.Mean));
                row.Add(Csv(s.Median));
                row.Add(Csv(s.P95));
                row.Add(Csv(s.P99));
                row.Add(Csv(s.Min));
                row.Add(Csv(s.Max));
                row.Add(Csv(s.StdDev));
            }
            writer.WriteLine(string.Join(",", row));
        }
    }

    public static void LogSummary(List<BenchmarkSceneResult> results)
    {
        var text = new StringBuilder("[Benchmark] Done.\n");
        foreach (BenchmarkSceneResult r in results)
        {
            if (!r.Measured)
            {
                text.AppendLine($"  run {r.Run}  {r.Label,-14} {r.Status}: {r.Note}");
                continue;
            }
            BenchmarkStat frame = r.Stats[BenchmarkChannels.FRAME];
            text.AppendLine($"  run {r.Run}  {r.Label,-14} {Ui(r.AvgFps, 1),8} FPS avg   median {Ui(frame.Median, 2)} ms   p99 {Ui(frame.P99, 2)} ms   " +
                            $"CPU main {Ui(r.Stats[BenchmarkChannels.CPU_MAIN].Median, 2)} ms   GPU {GpuCell(r)} ms   bound {BoundCell(r)}");
        }
        Debug.Log(text.ToString());
    }

    // Short display form: "n/a" for missing values.
    public static string Ui(double value, int decimals)
    {
        return double.IsNaN(value) || double.IsInfinity(value) ? "n/a" : value.ToString("F" + decimals, INVARIANT);
    }

    // Below this share of frames with a GPU time, the GPU median and the bottleneck are flagged as partial.
    public const double GPU_COVERAGE_WARNING_PERCENT = 90.0;

    // GPU median, with the share of frames it comes from when that share is low: "14.95 (6%)".
    public static string GpuCell(BenchmarkSceneResult r)
    {
        string value = Ui(r.Stats[BenchmarkChannels.GPU].Median, 2);
        double coverage = r.GpuCoveragePercent;
        return coverage > 0.0 && coverage < GPU_COVERAGE_WARNING_PERCENT ? $"{value} ({coverage.ToString("F0", INVARIANT)}%)" : value;
    }

    // Most common bottleneck class and its share of measured frames: "GPU 78%".
    public static string BoundCell(BenchmarkSceneResult r)
    {
        return r.Frames > 0 ? $"{r.Bound} {r.BoundPercent(r.BoundClass).ToString("F0", INVARIANT)}%" : "n/a";
    }

    private static void WriteEnvironment(string path, BenchmarkEnvironment env, List<BenchmarkSceneResult> results, BenchmarkRunner settings)
    {
        var text = new StringBuilder();
        text.AppendLine("Black hole renderer benchmark");
        text.AppendLine();
        foreach (KeyValuePair<string, string> fact in env.Facts)
        {
            text.AppendLine($"{fact.Key}: {fact.Value}");
        }

        text.AppendLine();
        text.AppendLine("Protocol");
        text.AppendLine($"  Warm-up: {settings.WarmupSeconds.ToString(INVARIANT)} s and at least {settings.MinWarmupFrames} frames per scene (not in the statistics)");
        text.AppendLine($"  Measurement: {settings.MeasureSeconds.ToString(INVARIANT)} s per scene");
        text.AppendLine($"  Repetitions: {settings.Repetitions} (interleaved: every scene once, then again)");
        text.AppendLine("  Each scene is loaded additively into an empty parent scene and made the active scene; between scenes it is");
        text.AppendLine($"  unloaded, Resources.UnloadUnusedAssets and GC.Collect run, then {settings.SettleFrames} idle frames.");
        text.AppendLine("  The camera in each scene is left exactly as that scene sets it up.");

        text.AppendLine();
        text.AppendLine("Scenes");
        foreach (BenchmarkScene entry in settings.Scenes)
        {
            if (entry != null)
            {
                text.AppendLine($"  {entry.Label}: {(string.IsNullOrEmpty(entry.ScenePath) ? "(none)" : entry.ScenePath)}{(entry.Enabled ? "" : " (disabled)")}");
            }
        }

        var warnings = new List<string>(env.Warnings);
        foreach (BenchmarkSceneResult r in results)
        {
            warnings.AddRange(ResultWarnings(r));
        }
        text.AppendLine();
        text.AppendLine("Warnings");
        if (warnings.Count == 0)
        {
            text.AppendLine("  none");
        }
        foreach (string warning in warnings)
        {
            text.AppendLine("  - " + warning);
        }

        text.AppendLine();
        text.AppendLine("Definitions");
        text.AppendLine("  frame_ms        Wall-clock time between consecutive frames (Time.realtimeSinceStartupAsDouble, read at the same point every frame).");
        text.AppendLine("                  This is what the player sees: 1000 / frame_ms = FPS.");
        text.AppendLine("  cpu_total_ms, cpu_main_ms, cpu_render_ms, gpu_ms");
        text.AppendLine("                  Unity FrameTimingManager counters, read with ProfilerRecorder. They arrive 4 frames late.");
        text.AppendLine("                  On Apple (tile-based) GPUs the GPU time can be larger than the frame time (Unity manual).");
        text.AppendLine("  avg_fps         Measured frames / measured seconds.");
        text.AppendLine("  one_percent_low_fps  1000 / mean of the slowest 1% of measured frame_ms values.");
        text.AppendLine("  median, p95, p99  Percentiles of the measured frames, linear interpolation between the two closest ranks.");
        text.AppendLine("  bound           Most common bottleneck over the measured frames. Each frame is classified by Unity's own rule");
        text.AppendLine("                  (SRP Core, Runtime/Debugging/FrameTiming/FrameTimeBottleneck.cs, DetermineBottleneck), using the");
        text.AppendLine("                  frame's own cpu_total/cpu_main/cpu_render/gpu values:");
        text.AppendLine("                    GPU           gpu > 80% of cpu_total, and cpu_main and cpu_render are not");
        text.AppendLine("                    CPU           gpu < 80% of cpu_total, and cpu_main or cpu_render is above it");
        text.AppendLine("                    Balanced      anything else");
        text.AppendLine("                    Indeterminate the frame has no GPU or main thread time");
        text.AppendLine("                  bound_*_pct is each class's share of all measured frames. Unity's debug panel applies the same rule");
        text.AppendLine("                  to a running average; its PresentLimited class needs present-wait time, which ProfilerRecorder does");
        text.AppendLine("                  not expose, so those frames count as Balanced (vSync and frame caps are warned about instead).");
        text.AppendLine("  {counter}_n     Measured frames on which that counter reported a value. Statistics use only those frames.");
        text.AppendLine("  draw_calls, setpass_calls, batches, triangles");
        text.AppendLine("                  Unity render counters. On some frames they report nothing and a following frame reports two frames'");
        text.AppendLine("                  worth (seen in Editor play mode), so use the median; mean, p95, p99 and max are inflated by those frames.");
        text.AppendLine("  *_mem_mb        Unity memory counters in MB (Gfx Used Memory is only reported in the Editor and development players).");
        text.AppendLine("  gc_alloc_kb     Managed memory allocated per frame (Editor and development players).");
        text.AppendLine("  n/a / empty     The counter is not available on this platform or build type.");

        text.AppendLine();
        text.AppendLine("Sources");
        text.AppendLine("  https://docs.unity3d.com/6000.3/Documentation/Manual/frame-timing-manager-record-timing-data.html");
        text.AppendLine("  https://docs.unity3d.com/6000.3/Documentation/Manual/frame-timing-manager-counter-reference.html");
        text.AppendLine("  https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/profile-rendering/frame-timing-manager/manager");
        text.AppendLine("  https://docs.unity.com/en-us/engine/6000.3/manual/analysis/profiler/counters-reference");
        text.AppendLine("  https://unity.com/blog/engine-platform/detecting-performance-bottlenecks-with-unity-frame-timing-manager");
        text.AppendLine("  https://docs.unity3d.com/Packages/com.unity.test-framework.performance@3.0/manual/measure-frames.html");

        File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
    }

    public static List<string> ResultWarnings(BenchmarkSceneResult r)
    {
        var warnings = new List<string>();
        if (!r.Measured)
        {
            return warnings;
        }
        string who = $"Run {r.Run} {r.Label}";
        if (r.ErrorsLogged > 0)
        {
            warnings.Add($"{who}: {r.ErrorsLogged} errors/exceptions logged while it ran. Logging is slow, so these numbers are not trustworthy.");
        }
        if (r.FocusLost)
        {
            warnings.Add($"{who}: the window lost focus during the run.");
        }
        if (r.ResolutionChanged)
        {
            warnings.Add($"{who}: the resolution changed during measurement.");
        }
        if (r.Truncated)
        {
            warnings.Add($"{who}: frame buffer filled up, measurement stopped early after {r.Frames} frames.");
        }
        if (r.Cameras != 1)
        {
            warnings.Add($"{who}: {r.Cameras} enabled cameras in the scene (expected 1).");
        }
        int gpuFrames = r.Stats[BenchmarkChannels.GPU].Count;
        if (gpuFrames == 0)
        {
            warnings.Add($"{who}: no GPU time reported on this platform/build; bound is Indeterminate.");
        }
        else if (r.GpuCoveragePercent < GPU_COVERAGE_WARNING_PERCENT)
        {
            warnings.Add($"{who}: GPU time reported on only {gpuFrames} of {r.Frames} frames ({r.GpuCoveragePercent.ToString("F0", INVARIANT)}%). " +
                         "GPU ms comes from those frames only and the rest count as Indeterminate. Judge this scene by frame time.");
        }
        return warnings;
    }

    private static string Csv(double value)
    {
        return double.IsNaN(value) || double.IsInfinity(value) ? "" : value.ToString("0.####", INVARIANT);
    }

    private static string Flag(bool value)
    {
        return value ? "1" : "0";
    }

    private static string Quote(string value)
    {
        value ??= "";
        return value.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }

    private static string FileSafe(string value)
    {
        var safe = new StringBuilder(value.Length);
        foreach (char c in value)
        {
            safe.Append(char.IsLetterOrDigit(c) ? c : '_');
        }
        return safe.ToString();
    }
}
