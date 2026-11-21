using UnityEngine;
using UnityEngine.Rendering;

// Generates millions of stars on the GPU (StarGen.compute) and draws all of them with a single
// procedural draw call (StarField.shader). The CPU never touches per star data.
// Play mode only. Inspector changes regenerate live while playing.
public class StarField : MonoBehaviour
{
    public enum StarShape
    {
        SkySphere = 0,
        Volume = 1,
        SpiralGalaxy = 2
    }

    [Header("Assets")]
    public ComputeShader Generator;
    public Material StarMaterial;

    [Header("Generation")]
    [Min(1)] public int StarCount = 5_000_000;
    public StarShape Shape = StarShape.SpiralGalaxy;
    [Min(0.01f)] public float Radius = 1000f;
    public uint Seed = 1;
    [Min(1e-5f)] public float MinLuminance = 0.005f;
    [Min(0.01f)] public float MaxLuminance = 500f;

    [Header("Sky Sphere")]
    [Range(0f, 1f)] public float BandFraction = 0.35f;

    [Header("Spiral Galaxy")]
    [Range(1, 8)] public int Arms = 2;
    public float ArmTightness = 2.5f;
    [Range(0f, 0.5f)] public float Thickness = 0.04f;
    [Range(0f, 1f)] public float BulgeFraction = 0.15f;

    [Header("Rendering")]
    [Min(0f)] public float Exposure = 1f;
    [Range(0.5f, 4f)] public float PixelRadius = 1.5f;
    [Range(1f, 16f)] public float MaxGrow = 4f;
    [Min(0f)] public float MinVisibleFlux = 0.002f;

    const int STAR_STRIDE = 16;          // uint4
    const int THREADS_PER_GROUP = 256;   // must match [numthreads] in StarGen.compute
    const int MAX_GROUPS_PER_ROW = 65535;

    static readonly int STARS_ID = Shader.PropertyToID("_Stars");
    static readonly int LOCAL_TO_WORLD_ID = Shader.PropertyToID("_StarLocalToWorld");
    static readonly int REF_DISTANCE_ID = Shader.PropertyToID("_RefDistance");
    static readonly int EXPOSURE_ID = Shader.PropertyToID("_Exposure");
    static readonly int PIXEL_RADIUS_ID = Shader.PropertyToID("_PixelRadius");
    static readonly int MAX_GROW_ID = Shader.PropertyToID("_MaxGrow");
    static readonly int MIN_VISIBLE_FLUX_ID = Shader.PropertyToID("_MinVisibleFlux");

    GraphicsBuffer starBuffer;
    MaterialPropertyBlock props;
    bool isDirty = true;

    void OnEnable()
    {
        isDirty = true;
    }

    void OnDisable()
    {
        ReleaseBuffer();
    }

    void OnValidate()
    {
        isDirty = true;
    }

    void Update()
    {
        if (Generator == null || StarMaterial == null)
        {
            return;
        }

        if (isDirty || starBuffer == null)
        {
            Generate();
        }

        float scale = transform.lossyScale.x; // assumes uniform scale
        props ??= new MaterialPropertyBlock();
        props.SetBuffer(STARS_ID, starBuffer);
        props.SetMatrix(LOCAL_TO_WORLD_ID, transform.localToWorldMatrix);
        props.SetFloat(REF_DISTANCE_ID, Radius * scale);
        props.SetFloat(EXPOSURE_ID, Exposure);
        props.SetFloat(PIXEL_RADIUS_ID, PixelRadius);
        props.SetFloat(MAX_GROW_ID, MaxGrow);
        props.SetFloat(MIN_VISIBLE_FLUX_ID, MinVisibleFlux);

        RenderParams renderParams = new RenderParams(StarMaterial)
        {
            worldBounds = new Bounds(transform.position, Vector3.one * Radius * scale * 4f),
            matProps = props,
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false
        };

        // One draw for every star: 3 vertices each, star index = SV_VertexID / 3.
        // Deliberately not instanceCount = StarCount with a 3 vertex mesh: thousands of tiny
        // instances pack poorly into GPU waves, one big vertex stream does not.
        Graphics.RenderPrimitives(renderParams, MeshTopology.Triangles, StarCount * 3, 1);
    }

    void Generate()
    {
        isDirty = false;

        if (starBuffer == null || starBuffer.count != StarCount)
        {
            ReleaseBuffer();
            starBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, StarCount, STAR_STRIDE);
            Debug.Log($"StarField: {StarCount:N0} stars, {(long)StarCount * STAR_STRIDE / (1024f * 1024f):F0} MB on the GPU");
        }

        int kernel = Generator.FindKernel("Generate");
        int groups = (StarCount + THREADS_PER_GROUP - 1) / THREADS_PER_GROUP;
        int groupsX = Mathf.Min(groups, MAX_GROUPS_PER_ROW);
        int groupsY = (groups + groupsX - 1) / groupsX;

        Generator.SetBuffer(kernel, "_Stars", starBuffer);
        Generator.SetInt("_Count", StarCount);
        Generator.SetInt("_Seed", (int)Seed);
        Generator.SetInt("_Shape", (int)Shape);
        Generator.SetInt("_ThreadsPerRow", groupsX * THREADS_PER_GROUP);
        Generator.SetFloat("_Radius", Radius);
        Generator.SetFloat("_MinLuminance", MinLuminance);
        Generator.SetFloat("_MaxLuminance", MaxLuminance);
        Generator.SetFloat("_BandFraction", BandFraction);
        Generator.SetInt("_Arms", Arms);
        Generator.SetFloat("_ArmTightness", ArmTightness);
        Generator.SetFloat("_Thickness", Thickness);
        Generator.SetFloat("_BulgeFraction", BulgeFraction);

        Generator.Dispatch(kernel, groupsX, groupsY, 1);
    }

    void ReleaseBuffer()
    {
        starBuffer?.Release();
        starBuffer = null;
    }
}
