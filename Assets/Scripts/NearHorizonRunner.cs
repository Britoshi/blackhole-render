
using UnityEngine;

public class NearHorizonRunner : MonoBehaviour
{
    public ComputeShader testShader;

    void Start()
    {
        if (testShader == null)
        {
            Debug.LogError("Assign NearHorizonTest!");
            return;
        }

        ComputeBuffer buffer = new ComputeBuffer(3, 16);

        try
        {
            int kernel = testShader.FindKernel("CSMain");
            testShader.SetBuffer(kernel, "Results", buffer);
            testShader.Dispatch(kernel, 1, 1, 1);

            Vector4[] results = new Vector4[3];
            buffer.GetData(results);

            for (int i = 0; i < 3; i++)
            {
                Debug.Log(
                    $"Ray {i + 1} | " +
                    $"Radius = {results[i].x:F6} | " +
                    $"Hit = {results[i].y:F0}"
                );
            }
        }
        finally
        {
            buffer.Release();
        }
    }
}
