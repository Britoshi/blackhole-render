using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Camera))]
public class BlackHoleBakedRenderer : MonoBehaviour
{
    private const int GROUP = 8;
    private const int N_ALPHA = 4096;   // must match BakedTables.hlsl
    private const int N_PHI = 1024;

    public ComputeShader Baked;
    public RawImage Display;
    [Range(0.25f, 1f)] public float RenderScale = 0.75f;
    [Range(1, 3)] public int SamplesPerAxis = 2;
    public float Exposure = 0.6f;

    private Camera cam;
    private RenderTexture target;
    private ComputeBuffer tableR, tableDir;
    private int kBake, kMain;
    private float bakedRho = -1f;

    private void Start()
    {
        cam = GetComponent<Camera>();
        kBake = Baked.FindKernel("CSBake");
        kMain = Baked.FindKernel("CSMain");
        tableR = new ComputeBuffer(N_ALPHA * N_PHI, sizeof(float));
        tableDir = new ComputeBuffer(N_ALPHA, 4 * sizeof(float));
    }

    private void OnEnable()
    {
        bakedRho = -1f;      // force a rebake when re-enabled
    }

    private void LateUpdate()
    {
        EnsureTarget();

        float rho = cam.transform.position.magnitude;
        if (Mathf.Abs(rho - bakedRho) > 1e-4f)
            Bake(rho);

        SetParameters(rho);

        int gx = Mathf.CeilToInt(target.width / (float)GROUP);
        int gy = Mathf.CeilToInt(target.height / (float)GROUP);
        Baked.Dispatch(kMain, gx, gy, 1);
    }

    private void Bake(float rho)
    {
        Baked.SetFloat("_BakeCamRho", rho);
        Baked.SetBuffer(kBake, "_BakeR", tableR);
        Baked.SetBuffer(kBake, "_BakeDir", tableDir);
        Baked.Dispatch(kBake, Mathf.CeilToInt(N_ALPHA / 64f), 1, 1);
        bakedRho = rho;
    }

    private void SetParameters(float rho)
    {
        Transform t = cam.transform;

        Baked.SetBuffer(kMain, "_TableR", tableR);
        Baked.SetBuffer(kMain, "_TableDir", tableDir);
        Baked.SetTexture(kMain, "Result", target);

        Baked.SetFloat("_BakeCamRho", rho);
        Baked.SetVector("_CamPos", t.position);
        Baked.SetVector("_CamRight", t.right);
        Baked.SetVector("_CamUp", t.up);
        Baked.SetVector("_CamForward", t.forward);
        Baked.SetFloat("_TanHalfFov", Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
        Baked.SetFloat("_Aspect", (float)target.width / target.height);
        Baked.SetVector("_Resolution", new Vector2(target.width, target.height));
        // Baked.SetFloat("_DiskTime", Time.time);
        Baked.SetFloat("_DiskTime", 0f);     // in BlackHoleBakedRenderer.cs it is Baked.SetFloat(...)
        Baked.SetInt("_SamplesPerAxis", SamplesPerAxis);
        Baked.SetFloat("_Exposure", Exposure);
    }

    private void EnsureTarget()
    {
        int w = Mathf.Max(1, Mathf.RoundToInt(Screen.width * RenderScale));
        int h = Mathf.Max(1, Mathf.RoundToInt(Screen.height * RenderScale));

        if (target != null && target.width == w && target.height == h)
        {
            Display.texture = target;
            return;
        }
        if (target != null) target.Release();

        target = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBHalf);
        target.enableRandomWrite = true;
        target.Create();
        Display.texture = target;
    }

    private void OnDestroy()
    {
        if (target != null) target.Release();
        if (tableR != null) tableR.Release();
        if (tableDir != null) tableDir.Release();
    }

    [ContextMenu("Validate Bake")]
    private void ValidateBake()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Enter Play mode first."); return; }

        double rho = cam.transform.position.magnitude;
        Bake((float)rho);

        var dir = new Vector4[N_ALPHA];
        tableDir.GetData(dir);

        const double M = 0.25, a = M / 2.0, eps = 1e-4;
        double q = a / rho;
        double n = System.Math.Pow(1 + q, 3) / (1 - q);
        double bCrit = 3.0 * System.Math.Sqrt(3.0) * M;               // 1.29904
        double alphaC = System.Math.Asin(bCrit / (n * rho));

        double xmin = Asinh(-alphaC / eps);
        double xmax = Asinh((System.Math.PI - alphaC) / eps);

        int first = -1, timeouts = 0;
        for (int i = 0; i < N_ALPHA; i++)
        {
            if (dir[i].z > 1.5f) timeouts++;
            if (first < 0 && dir[i].z > 0.5f) first = i;
        }

        int violations = 0;                                           // captured after the transition?
        for (int i = first; i < N_ALPHA; i++) if (dir[i].z < 0.5f) violations++;

        double x = xmin + (xmax - xmin) * first / (N_ALPHA - 1);
        double alpha = alphaC + eps * System.Math.Sinh(x);
        double b = n * rho * System.Math.Sin(alpha);

        Debug.Log($"Baked b_c = {b:F5} (theory {bCrit:F5}, err {b - bCrit:E2}); " +
                $"non-monotonic entries: {violations}; timeouts: {timeouts}/{N_ALPHA}");
    }

    private static double Asinh(double v) => System.Math.Log(v + System.Math.Sqrt(v * v + 1.0));

    private void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.pKey.wasPressedThisFrame) SavePng(GetType().Name);
    }

    private void SavePng(string label)
    {
        RenderTexture src = target;   // use `final` instead if your raymarcher is the bloom version
        var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(src, rt);

        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);

        // Name the file after the camera settings so pairs match automatically.
        var orbit = FindFirstObjectByType<CameraOrbit>();   // older Unity: FindObjectOfType<CameraOrbit>()
        string tag = orbit != null
            ? string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "_d{0:0.##}_p{1:0.##}", orbit.distance, orbit.pitch)
            : "_" + Time.frameCount;

        string dirPath = System.IO.Path.Combine(Application.dataPath, "../Captures");
        System.IO.Directory.CreateDirectory(dirPath);
        System.IO.File.WriteAllBytes(
            System.IO.Path.Combine(dirPath, label + tag + ".png"), tex.EncodeToPNG());
        Debug.Log("Saved " + label + tag);
    }
}