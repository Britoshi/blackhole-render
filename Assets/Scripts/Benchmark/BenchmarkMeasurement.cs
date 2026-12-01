using System;
using Unity.Profiling;

// What gets recorded every frame, the buffers it goes into, and the statistics computed from them.
//
// Sources (the same list is written into every environment.txt):
//  - CPU / GPU frame times: Unity FrameTimingManager counters read through ProfilerRecorder
//    (Unity Manual 6000.3, "Read frame timing data with ProfilerRecorder", "Frame timing API counter reference").
//    Attaching a recorder turns FrameTimingManager on by itself, in release players too, so no Player Setting is needed.
//    The values arrive 4 frames late (Unity docs), which does not matter over a window of thousands of frames.
//  - Render and memory counters: Unity Manual "Profiler counters reference".
//  - Median / percentiles / min / max / mean / standard deviation as the aggregates, the same set Unity's
//    Performance Testing package reports (com.unity.test-framework.performance, median by default).
public static class BenchmarkChannels
{
    public const int FRAME = 0;          // wall clock time between frames, what the player sees
    public const int CPU_TOTAL = 1;
    public const int CPU_MAIN = 2;
    public const int CPU_RENDER = 3;
    public const int GPU = 4;
    public const int DRAW_CALLS = 5;
    public const int SETPASS_CALLS = 6;
    public const int BATCHES = 7;
    public const int TRIANGLES = 8;
    public const int SYSTEM_MEMORY = 9;
    public const int GFX_MEMORY = 10;
    public const int TOTAL_MEMORY = 11;
    public const int GC_ALLOC = 12;
    public const int COUNT = 13;

    public static readonly string[] CsvNames =
    {
        "frame_ms", "cpu_total_ms", "cpu_main_ms", "cpu_render_ms", "gpu_ms",
        "draw_calls", "setpass_calls", "batches", "triangles",
        "system_mem_mb", "gfx_mem_mb", "total_mem_mb", "gc_alloc_kb"
    };
}

// One Unity profiler counter, read once per frame. Values come back converted: times in milliseconds,
// memory in megabytes (or kilobytes when asked), counts as they are. NaN means "not available here".
public sealed class BenchmarkCounter : IDisposable
{
    private readonly bool zeroMeansMissing;
    private readonly double bytesPerUnit;
    private ProfilerRecorder recorder;
    private double scale = double.NaN;

    public BenchmarkCounter(ProfilerCategory category, string name, bool zeroMeansMissing = true, double bytesPerUnit = 1024.0 * 1024.0)
    {
        this.zeroMeansMissing = zeroMeansMissing;
        this.bytesPerUnit = bytesPerUnit;
        recorder = ProfilerRecorder.StartNew(category, name, 1);
    }

    public float Read()
    {
        if (!recorder.Valid)
        {
            return float.NaN;
        }
        if (double.IsNaN(scale))
        {
            // Read the unit from the counter itself: Unity's pages disagree on ms vs ns for frame timings.
            scale = recorder.UnitType switch
            {
                ProfilerMarkerDataUnit.TimeNanoseconds => 1e-6,
                ProfilerMarkerDataUnit.Bytes => 1.0 / bytesPerUnit,
                _ => 1.0
            };
        }

        long value = recorder.LastValue;
        if (value < 0 || (value == 0 && zeroMeansMissing))
        {
            return float.NaN;
        }
        return (float)(value * scale);
    }

    public void Dispose()
    {
        recorder.Dispose();
    }
}

// All profiler counters, in channel order (channel 0, wall frame time, is measured by the runner).
public sealed class BenchmarkCounters : IDisposable
{
    private readonly BenchmarkCounter[] counters;

    public BenchmarkCounters()
    {
        counters = new[]
        {
            new BenchmarkCounter(ProfilerCategory.Internal, "CPU Total Frame Time"),
            new BenchmarkCounter(ProfilerCategory.Internal, "CPU Main Thread Frame Time"),
            new BenchmarkCounter(ProfilerCategory.Internal, "CPU Render Thread Frame Time"),
            new BenchmarkCounter(ProfilerCategory.Internal, "GPU Frame Time"),
            new BenchmarkCounter(ProfilerCategory.Render, "Draw Calls Count"),
            new BenchmarkCounter(ProfilerCategory.Render, "SetPass Calls Count"),
            new BenchmarkCounter(ProfilerCategory.Render, "Batches Count"),
            new BenchmarkCounter(ProfilerCategory.Render, "Triangles Count"),
            new BenchmarkCounter(ProfilerCategory.Memory, "System Used Memory"),
            new BenchmarkCounter(ProfilerCategory.Memory, "Gfx Used Memory"),
            new BenchmarkCounter(ProfilerCategory.Memory, "Total Used Memory"),
            new BenchmarkCounter(ProfilerCategory.Memory, "GC Allocated In Frame", zeroMeansMissing: false, bytesPerUnit: 1024.0)
        };
    }

    public void ReadInto(float[][] channels, int frame)
    {
        for (int i = 0; i < counters.Length; i++)
        {
            channels[i + 1][frame] = counters[i].Read();
        }
    }

    public void Dispose()
    {
        foreach (BenchmarkCounter counter in counters)
        {
            counter.Dispose();
        }
    }
}

// Pre-allocated per-frame buffers, reused for every scene, so measuring allocates nothing.
public sealed class BenchmarkFrameLog
{
    public readonly int Capacity;
    public readonly float[][] Channels;
    public readonly bool[] IsWarmup;
    public int Count;

    public BenchmarkFrameLog(int capacity)
    {
        Capacity = capacity;
        IsWarmup = new bool[capacity];
        Channels = new float[BenchmarkChannels.COUNT][];
        for (int c = 0; c < BenchmarkChannels.COUNT; c++)
        {
            Channels[c] = new float[capacity];
        }
    }
}

public struct BenchmarkStat
{
    public int Count;
    public double Mean;
    public double Median;
    public double P95;
    public double P99;
    public double Min;
    public double Max;
    public double StdDev;
    public double SlowestPercentMean; // mean of the slowest 1% of samples (at least one sample)

    public static readonly BenchmarkStat Empty = new BenchmarkStat
    {
        Count = 0,
        Mean = double.NaN,
        Median = double.NaN,
        P95 = double.NaN,
        P99 = double.NaN,
        Min = double.NaN,
        Max = double.NaN,
        StdDev = double.NaN,
        SlowestPercentMean = double.NaN
    };

    // NaN samples (counter not available that frame) are left out. scratch must be at least length long.
    public static BenchmarkStat Compute(float[] values, int start, int length, float[] scratch)
    {
        int n = 0;
        double sum = 0.0;
        for (int i = start; i < start + length; i++)
        {
            float v = values[i];
            if (float.IsNaN(v))
            {
                continue;
            }
            scratch[n++] = v;
            sum += v;
        }
        if (n == 0)
        {
            return Empty;
        }

        Array.Sort(scratch, 0, n);

        double mean = sum / n;
        double squares = 0.0;
        for (int i = 0; i < n; i++)
        {
            double d = scratch[i] - mean;
            squares += d * d;
        }

        int slowCount = Math.Max(1, (int)Math.Ceiling(n * 0.01));
        double slowSum = 0.0;
        for (int i = n - slowCount; i < n; i++)
        {
            slowSum += scratch[i];
        }

        return new BenchmarkStat
        {
            Count = n,
            Mean = mean,
            Median = Percentile(scratch, n, 0.50),
            P95 = Percentile(scratch, n, 0.95),
            P99 = Percentile(scratch, n, 0.99),
            Min = scratch[0],
            Max = scratch[n - 1],
            StdDev = n > 1 ? Math.Sqrt(squares / (n - 1)) : 0.0,
            SlowestPercentMean = slowSum / slowCount
        };
    }

    // Linear interpolation between the two closest ranks of the sorted samples.
    private static double Percentile(float[] sorted, int n, double p)
    {
        double rank = p * (n - 1);
        int lo = (int)Math.Floor(rank);
        int hi = Math.Min(lo + 1, n - 1);
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (rank - lo);
    }
}

public sealed class BenchmarkSceneResult
{
    public readonly int Run;
    public readonly string Label;
    public readonly string ScenePath;

    public string Status = "pending"; // measured / skipped / failed
    public string Note = "";
    public double LoadMs = double.NaN;
    public int WarmupFrames;
    public int Frames;
    public double Seconds;
    public int Width;
    public int Height;
    public int Cameras;
    public int ErrorsLogged;
    public bool ResolutionChanged;
    public bool FocusLost;
    public bool Truncated;
    public readonly BenchmarkStat[] Stats = new BenchmarkStat[BenchmarkChannels.COUNT];

    public BenchmarkSceneResult(int run, string label, string scenePath)
    {
        Run = run;
        Label = string.IsNullOrEmpty(label) ? "(unnamed)" : label;
        ScenePath = scenePath ?? "";
        for (int c = 0; c < Stats.Length; c++)
        {
            Stats[c] = BenchmarkStat.Empty;
        }
    }

    public bool Measured => Status == "measured";

    public double AvgFps => Seconds > 0.0 ? Frames / Seconds : double.NaN;

    public double OnePercentLowFps
    {
        get
        {
            double slowest = Stats[BenchmarkChannels.FRAME].SlowestPercentMean;
            return slowest > 0.0 ? 1000.0 / slowest : double.NaN;
        }
    }

    // Bottleneck per measured frame, by Unity's own rule: SRP Core, Runtime/Debugging/FrameTiming/FrameTimeBottleneck.cs,
    // DetermineBottleneck (com.unity.render-pipelines.core 17.3). All four inputs come from the same FrameTimingManager frame,
    // so they are compared within one row. Unity's PresentLimited class needs the main thread's present-wait time, which is
    // not available as a ProfilerRecorder counter; those frames land in Balanced. Its causes (vSync, a frame-rate cap) are
    // reported as environment warnings instead.
    public const int BOUND_GPU = 0, BOUND_CPU = 1, BOUND_BALANCED = 2, BOUND_INDETERMINATE = 3, BOUND_CLASSES = 4;
    public static readonly string[] BoundNames = { "GPU", "CPU", "Balanced", "Indeterminate" };
    public readonly int[] BoundFrames = new int[BOUND_CLASSES];

    public int BoundClass
    {
        get
        {
            int best = BOUND_INDETERMINATE;
            for (int c = 0; c < BOUND_CLASSES; c++)
            {
                if (BoundFrames[c] > BoundFrames[best])
                {
                    best = c;
                }
            }
            return best;
        }
    }

    public string Bound => Frames > 0 ? BoundNames[BoundClass] : "";

    public double BoundPercent(int boundClass)
    {
        return Frames > 0 ? 100.0 * BoundFrames[boundClass] / Frames : double.NaN;
    }

    // Share of measured frames that reported a GPU time.
    public double GpuCoveragePercent => Frames > 0 ? 100.0 * Stats[BenchmarkChannels.GPU].Count / Frames : double.NaN;

    public static int ClassifyFrame(float fullFrame, float main, float render, float gpu)
    {
        const float kNearFullFrameTimeThresholdPercent = 0.2f;
        if (float.IsNaN(gpu) || float.IsNaN(main) || float.IsNaN(fullFrame) || gpu == 0f || main == 0f)
        {
            return BOUND_INDETERMINATE; // missing data
        }
        if (float.IsNaN(render))
        {
            render = 0f; // no render thread in direct mode
        }
        float fullFrameTimeWithMargin = (1f - kNearFullFrameTimeThresholdPercent) * fullFrame;
        if (gpu > fullFrameTimeWithMargin && main < fullFrameTimeWithMargin && render < fullFrameTimeWithMargin)
        {
            return BOUND_GPU;
        }
        if (gpu < fullFrameTimeWithMargin && (main > fullFrameTimeWithMargin || render > fullFrameTimeWithMargin))
        {
            return BOUND_CPU;
        }
        return BOUND_BALANCED;
    }

    public void Skip(string why)
    {
        Status = "skipped";
        Note = why;
    }

    public void Fail(string why)
    {
        Status = "failed";
        Note = why;
    }

    public void Compute(BenchmarkFrameLog log, int start, float[] scratch)
    {
        for (int c = 0; c < BenchmarkChannels.COUNT; c++)
        {
            Stats[c] = BenchmarkStat.Compute(log.Channels[c], start, Frames, scratch);
        }

        Array.Clear(BoundFrames, 0, BoundFrames.Length);
        float[] total = log.Channels[BenchmarkChannels.CPU_TOTAL];
        float[] main = log.Channels[BenchmarkChannels.CPU_MAIN];
        float[] render = log.Channels[BenchmarkChannels.CPU_RENDER];
        float[] gpu = log.Channels[BenchmarkChannels.GPU];
        for (int i = start; i < start + Frames; i++)
        {
            BoundFrames[ClassifyFrame(total[i], main[i], render[i], gpu[i])]++;
        }
    }
}
