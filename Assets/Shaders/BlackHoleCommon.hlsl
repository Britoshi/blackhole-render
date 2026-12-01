// #ifndef BLACK_HOLE_COMMON_INCLUDED
// #define BLACK_HOLE_COMMON_INCLUDED

// #define PI 3.14159265359

// #define HIT_HORIZON 0
// #define HIT_DISK    1
// #define HIT_SKY     2
// #define HIT_TIMEOUT 3

// float3 _CamPos;
// float3 _CamRight;
// float3 _CamUp;
// float3 _CamForward;
// float  _TanHalfFov;
// float  _Aspect;
// float2 _Resolution;

// struct RayResult
// {
//     int    HitType;
//     float3 SkyDir;
//     float2 DiskHit;
//     float  G;
// };

// RayResult MakeResult(int hitType)
// {
//     RayResult result;
//     result.HitType = hitType;
//     result.SkyDir = float3(0.0, 0.0, 1.0);
//     result.DiskHit = float2(0.0, 0.0);
//     result.G = 1.0;
//     return result;
// }

// #endif // BLACK_HOLE_COMMON_INCLUDED

#ifndef BLACK_HOLE_COMMON_INCLUDED
#define BLACK_HOLE_COMMON_INCLUDED

#define PI 3.14159265359

#define HIT_HORIZON 0
#define HIT_DISK    1
#define HIT_SKY     2
#define HIT_TIMEOUT 3

float3 _CamPos;
float3 _CamRight;
float3 _CamUp;
float3 _CamForward;
float  _TanHalfFov;
float  _Aspect;
float2 _Resolution;

// Seconds, set from C# (Time.time). Drives disk rotation.
float  _DiskTime;

struct RayResult
{
    int    HitType;
    float3 SkyDir;    // direction the ray escaped in
    float3 ExitPos;   // position where the ray left the simulation sphere
    float2 DiskHit;   // (areal radius R in Schwarzschild coords, azimuth phi)
    float  G;         // total frequency ratio nu_observed / nu_emitted
};

RayResult MakeResult(int hitType)
{
    RayResult result;
    result.HitType = hitType;
    result.SkyDir = float3(0.0, 0.0, 1.0);
    result.ExitPos = float3(0.0, 0.0, 0.0);
    result.DiskHit = float2(0.0, 0.0);
    result.G = 1.0;
    return result;
}

#endif // BLACK_HOLE_COMMON_INCLUDED