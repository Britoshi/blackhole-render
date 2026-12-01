
using UnityEngine;

public class TimeoutStatsRunner : MonoBehaviour
{
    public ComputeShader testShader;
    public Camera testCamera;

    const int width = 32;
    const int height = 18;

    void Start()
    {
        if (testShader == null || testCamera == null)
        {
            Debug.LogError("Assign shader and camera!");
            return;
        }

        ComputeBuffer buffer =
            new ComputeBuffer(width * height, 8);

        try
        {
            int kernel = testShader.FindKernel("CSMain");

            Transform cam = testCamera.transform;

            testShader.SetVector("_CamPos", cam.position);
            testShader.SetVector("_CamForward", cam.forward);
            testShader.SetVector("_CamRight", cam.right);
            testShader.SetVector("_CamUp", cam.up);

            testShader.SetFloat("_Aspect", testCamera.aspect);
            testShader.SetFloat("_TanHalfFov",
                Mathf.Tan(testCamera.fieldOfView *
                0.5f * Mathf.Deg2Rad));

            testShader.SetInt("_Width", width);
            testShader.SetInt("_Height", height);
            testShader.SetBuffer(kernel, "Results", buffer);

            testShader.Dispatch(kernel, 4, 3, 1);

            Vector2[] results = new Vector2[width * height];
            buffer.GetData(results);

            int captured = 0, escaped = 0, timeouts = 0;
            float totalSteps = 0;

            foreach (Vector2 result in results)
            {
                int hit = Mathf.RoundToInt(result.x);

                if (hit == 0) captured++;
                if (hit == 2) escaped++;
                if (hit == 3) timeouts++;

                totalSteps += result.y;
            }

            int total = results.Length;

            Debug.Log($"Total Rays: {total}");
            Debug.Log($"Captured: {captured}");
            Debug.Log($"Escaped: {escaped}");
            Debug.Log($"Timeouts: {timeouts}");
            Debug.Log($"Timeout Percentage: " +
                $"{100f * timeouts / total:F2}%");
            Debug.Log($"Average Steps: " +
                $"{totalSteps / total:F1}");
        }
        finally
        {
            buffer.Release();
        }
    }
}
