
using UnityEngine;

public class ConvergenceRunner : MonoBehaviour
{
    public ComputeShader testShader;

    void Start()
    {
        if (testShader == null)
        {
            Debug.LogError("Assign the convergence test shader!");
            return;
        }

        ComputeBuffer buffer = new ComputeBuffer(3, sizeof(float) * 4);

        try
        {
            int kernel = testShader.FindKernel("CSMain");
            testShader.SetBuffer(kernel, "Results", buffer);
            testShader.Dispatch(kernel, 1, 1, 1);

            Vector4[] results = new Vector4[3];
            buffer.GetData(results);

            float[] impactParameters = { 1.6f, 2.0f, 3.0f };

            for (int i = 0; i < 3; i++)
            {
                int hitType = Mathf.RoundToInt(results[i].x);


                Debug.Log(
                    $"b = {impactParameters[i]:F1} | " +
                    $"Hit = {hitType} | " +
                    $"Sky Direction = " +
                    $"({results[i].y:F6}, {results[i].z:F6}, {results[i].w:F6})"
                );

            }
        }
        finally
        {
            buffer.Release();
        }
    }
}
