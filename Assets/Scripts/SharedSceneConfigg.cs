
using UnityEngine;

[CreateAssetMenu(menuName = "Black Hole/Shared Scene Config")]
public class SharedSceneConfigg : ScriptableObject
{
    [Header("Black Hole")]
    public float schwarzschildRadius = 0.5f;
    public float escapeRadius = 40f;

    [Header("Ray Tracing")]
    public int maxSteps = 20000;
    public float stepScale = 0.0625f;

    [Header("Disk - To Be Confirmed")]
    public float innerRadius;
    public float outerRadius;
    public float temperature;

    [Header("Visual Settings")]
    public string sky = "DebugGridSky";
    public bool bloom = false;
    public float exposure;
}
