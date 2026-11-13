#ifndef BLACK_HOLE_SHADING_INCLUDED
#define BLACK_HOLE_SHADING_INCLUDED

#include "BlackHoleCommon.hlsl"

// dir: unit direction the ray escaped in
float3 ShadeSky(float3 dir)
{
    // TODO: stars / grid
    return float3(0.0, 0.0, 0.0);
}

// diskHit: (r, phi) where the ray crossed the disk. g: redshift factor
float3 ShadeDisk(float2 diskHit, float g)
{
    // TODO: disk texture + blackbody color
    return float3(1.0, 0.5, 0.1);
}

float3 ShadeResult(RayResult result)
{
    if (result.HitType == HIT_HORIZON)
    {
        return float3(0.0, 0.0, 0.0);
    }
    if (result.HitType == HIT_DISK)
    {
        return ShadeDisk(result.DiskHit, result.G);
    }
    return ShadeSky(result.SkyDir);
}

#endif // BLACK_HOLE_SHADING_INCLUDED