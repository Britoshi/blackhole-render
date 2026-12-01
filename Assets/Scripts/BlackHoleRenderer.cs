using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Camera))]
public class BlackHoleRenderer : MonoBehaviour
{
    private const int THREAD_GROUP_SIZE = 8;
    private const string KERNEL_NAME = "CSMain";

    public ComputeShader Tracer;
    public RawImage Display;
    // [Range(0.25f, 1f)] public float RenderScale = 0.25f;
    [Range(0.25f, 1f)] public float RenderScale = 1f;
    [Range(1, 3)] public int SamplesPerAxis = 2;
    public float Exposure = 1f;

    private Camera cam;
    private RenderTexture target;
    private int kernel;
    

    private void Start()
    {
        cam = GetComponent<Camera>();
        kernel = Tracer.FindKernel(KERNEL_NAME);
    }

    private void LateUpdate()
    {
        EnsureTarget();
        SetParameters();

        int groupsX = Mathf.CeilToInt(target.width / (float)THREAD_GROUP_SIZE);
        int groupsY = Mathf.CeilToInt(target.height / (float)THREAD_GROUP_SIZE);
        Tracer.Dispatch(kernel, groupsX, groupsY, 1);
    }

    private void OnDestroy()
    {
        if (target != null)
        {
            target.Release();
        }
    }

    private void EnsureTarget()
    {
        int width = Mathf.Max(1, Mathf.RoundToInt(Screen.width * RenderScale));
        int height = Mathf.Max(1, Mathf.RoundToInt(Screen.height * RenderScale));

        if (target != null && target.width == width && target.height == height)
        {
            return;
        }
        if (target != null)
        {
            target.Release();
        }

        target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBHalf);
        target.enableRandomWrite = true;
        target.Create();
        Display.texture = target;
    }

    private void SetParameters()
    {
        Transform camTransform = cam.transform;

        Tracer.SetTexture(kernel, "Result", target);
        Tracer.SetVector("_CamPos", camTransform.position);
        Tracer.SetVector("_CamRight", camTransform.right);
        Tracer.SetVector("_CamUp", camTransform.up);
        Tracer.SetVector("_CamForward", camTransform.forward);
        Tracer.SetFloat("_TanHalfFov", Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
        Tracer.SetFloat("_Aspect", (float)target.width / target.height);
        Tracer.SetVector("_Resolution", new Vector2(target.width, target.height));
        // Tracer.SetFloat("_DiskTime", Time.time);
        Tracer.SetFloat("_DiskTime", 0f);     // in BlackHoleBakedRenderer.cs it is Baked.SetFloat(...)
        Tracer.SetInt("_SamplesPerAxis", SamplesPerAxis);
        Tracer.SetFloat("_Exposure", Exposure);
    }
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