
using UnityEngine;

public class GPUPerformanceTest : MonoBehaviour
{
    private FrameTiming[] timings = new FrameTiming[1];

    void Update()
    {
        FrameTimingManager.CaptureFrameTimings();

        if (Time.frameCount % 120 != 0)
            return;

        uint count = FrameTimingManager.GetLatestTimings(1, timings);

        if (count > 0)
        {
            Debug.Log(
                $"GPU Frame Time: {timings[0].gpuFrameTime:F3} ms | " +
                $"CPU Frame Time: {timings[0].cpuFrameTime:F3} ms"
            );
        }
    }
}
