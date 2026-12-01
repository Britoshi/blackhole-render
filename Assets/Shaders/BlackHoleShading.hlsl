// #ifndef BLACK_HOLE_SHADING_INCLUDED
// #define BLACK_HOLE_SHADING_INCLUDED

// #include "BlackHoleCommon.hlsl"

// // dir: unit direction the ray escaped in
// float3 ShadeSky(float3 dir)
// {
//     // TODO: stars / grid
//     return float3(0.0, 0.0, 0.0);
// }

// // diskHit: (r, phi) where the ray crossed the disk. g: redshift factor
// float3 ShadeDisk(float2 diskHit, float g)
// {
//     // TODO: disk texture + blackbody color
//     return float3(1.0, 0.5, 0.1);
// }

// float3 ShadeResult(RayResult result)
// {
//     if (result.HitType == HIT_HORIZON)
//     {
//         return float3(0.0, 0.0, 0.0);
//     }
//     if (result.HitType == HIT_DISK)
//     {
//         return ShadeDisk(result.DiskHit, result.G);
//     }
//     return ShadeSky(result.SkyDir);
// }

// #endif // BLACK_HOLE_SHADING_INCLUDED

#ifndef BLACK_HOLE_SHADING_INCLUDED
#define BLACK_HOLE_SHADING_INCLUDED

#include "BlackHoleCommon.hlsl"
#include "KerrGeodesic.hlsl"

// Set to 1 to replace the sky with a lat/long grid (lensing sanity check).
#define BH_DEBUG_GRID 0

// Disk temperature at its hottest point (Kelvin) and overall brightness.
static const float DISK_PEAK_TEMP  = 5200.0;
static const float DISK_BRIGHTNESS = 2.5;

// ---------------------------------------------------------------------------
// Noise
// ---------------------------------------------------------------------------
float Hash13(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float3 Hash33(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yxz + 33.33);
    return frac((p.xxy + p.yxx) * p.zyx);
}

float ValueNoise3(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);

    float n000 = Hash13(i);
    float n100 = Hash13(i + float3(1, 0, 0));
    float n010 = Hash13(i + float3(0, 1, 0));
    float n110 = Hash13(i + float3(1, 1, 0));
    float n001 = Hash13(i + float3(0, 0, 1));
    float n101 = Hash13(i + float3(1, 0, 1));
    float n011 = Hash13(i + float3(0, 1, 1));
    float n111 = Hash13(i + float3(1, 1, 1));

    return lerp(
        lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
        lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y),
        f.z);
}

float Fbm3(float3 p)
{
    float sum = 0.0;
    float amp = 0.5;
    for (int k = 0; k < 4; k++)
    {
        sum += amp * ValueNoise3(p);
        p = p * 2.03 + 17.1;
        amp *= 0.5;
    }
    return sum / 0.9375;
}

// ---------------------------------------------------------------------------
// Colour
// ---------------------------------------------------------------------------

// Approximate blackbody chromaticity (linear RGB, max channel ~1).
// Brightness is applied separately by the caller.
float3 BlackbodyColor(float T)
{
    float t = clamp(T, 1000.0, 40000.0) / 100.0;

    float3 c;
    c.r = t <= 66.0 ? 1.0 : 1.2929 * pow(max(t - 60.0, 1.0), -0.1332);
    c.g = t <= 66.0 ? 0.39008 * log(t) - 0.63184
                    : 1.1298 * pow(max(t - 60.0, 1.0), -0.0755);
    c.b = t >= 66.0 ? 1.0
        : (t <= 19.0 ? 0.0 : 0.5432 * log(max(t - 10.0, 1.0)) - 1.1962);

    return pow(saturate(c), 2.2);
}

float3 ToneMapACES(float3 x)
{
    return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
}

// HDR -> display. Skip the pow() if your RenderTexture is sRGB.
float3 FinalizeColor(float3 hdr, float exposure)
{
    // float3 mapped = ToneMapACES(hdr * exposure);
    // return pow(mapped, 1.0 / 2.2);
    return ToneMapACES(hdr * exposure);
}

// ---------------------------------------------------------------------------
// Sky
// ---------------------------------------------------------------------------
float3 DebugGridSky(float3 direction)
{
    float longitude = atan2(direction.z, direction.x);
    float latitude = asin(clamp(direction.y, -1.0, 1.0));

    float2 uv = float2(longitude / (2.0 * PI) + 0.5, latitude / PI + 0.5);
    float2 cell = abs(frac(uv * float2(24.0, 12.0)) - 0.5);
    float lines = max(smoothstep(0.46, 0.49, cell.x),
                      smoothstep(0.46, 0.49, cell.y));

    return lerp(float3(0.005, 0.008, 0.02), float3(0.12, 0.38, 0.55), lines);
}

// Stars live in 3D cells, so there is no pole pinching like equirect UVs.
float3 StarLayer(float3 dir, float scale, float threshold, float radius, float gain)
{
    float3 p = dir * scale;
    float3 id = floor(p);
    float3 f = p - id;

    if (Hash13(id) < threshold)
        return float3(0.0, 0.0, 0.0);

    float3 pos = 0.2 + 0.6 * Hash33(id + 7.7);
    float d = length(f - pos);

    float s = saturate(1.0 - d / radius);
    s *= s;

    float mag = Hash13(id + 3.1);
    float bright = gain * (0.4 + 6.0 * pow(mag, 8.0));
    float T = lerp(3000.0, 14000.0, Hash13(id + 9.9));

    return BlackbodyColor(T) * s * bright;
}

// dir: unit direction the ray escaped in
float3 ShadeSky(float3 dir)
{
    dir = normalize(dir);

#if BH_DEBUG_GRID
    return DebugGridSky(dir);
#else
    float3 col = float3(0.002, 0.003, 0.006);

    // Faint Milky-Way-like band.
    float3 galN = normalize(float3(0.35, 0.8, -0.5));
    float lat = dot(dir, galN);
    float band = exp(-25.0 * lat * lat);

    float cloud = Fbm3(dir * 3.0 + 5.0);
    float dust  = Fbm3(dir * 9.0);
    float3 mw = lerp(float3(0.9, 0.6, 0.35), float3(0.35, 0.5, 0.9),
                     Fbm3(dir * 2.0 + 11.0));

    col += mw * band * (0.02 + 0.10 * cloud * cloud) * (0.4 + 0.8 * dust);

    col += StarLayer(dir, 55.0, 0.86, 0.13, 1.0);
    col += StarLayer(dir, 120.0, 0.93, 0.12, 0.6) * (0.6 + 3.0 * band);

    return col;
#endif
}

// ---------------------------------------------------------------------------
// Accretion disk
// ---------------------------------------------------------------------------

// diskHit: (R, phi) where the ray crossed the disk. g: redshift factor
float3 ShadeDisk(float2 diskHit, float g)
{
    float R = diskHit.x;
    float phi = diskHit.y;

    // Thin-disk (Novikov-Thorne-like) emission: T^4 ~ R^-3 (1 - sqrt(Rin/R)).
    // Peaks at R = 49/36 * Rin with value ~0.0567 -> normalise to 1.
    float x = R / DISK_INNER_R;
    float f = pow(x, -3.0) * (1.0 - rsqrt(x));
    float t4 = saturate(f / 0.0567);
    float emitTemp = DISK_PEAK_TEMP * pow(t4, 0.25);

    // Differentially rotating turbulence (Keplerian shear).
    float omega = sqrt(BH_MASS / (R * R * R));
    float a = phi + omega * _DiskTime;
    float2 dirv = float2(cos(a), sin(a));

    float n1 = Fbm3(float3(R * 14.0, dirv * 2.5));
    float n2 = Fbm3(float3(R * 45.0, dirv * 6.0));
    float tex = lerp(0.55, 1.45, n1) * lerp(0.8, 1.2, n2);

    // Relativistic beaming: bolometric intensity scales as g^4.
    // Colour follows the observed temperature g * T.
    float g2 = g * g;
    float intensity = t4 * g2 * g2 * tex * DISK_BRIGHTNESS;
    float3 color = BlackbodyColor(g * emitTemp) * intensity;

    float edge = smoothstep(DISK_INNER_R, DISK_INNER_R * 1.05, R) *
                 (1.0 - smoothstep(DISK_OUTER_R * 0.6, DISK_OUTER_R, R));

    return color * edge;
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
    if (result.HitType == HIT_TIMEOUT)
    {
        // Rays orbiting at the photon sphere: practically on the shadow edge.
        return float3(0.0, 0.0, 0.0);
    }
    return ShadeSky(result.SkyDir);
}

#endif // BLACK_HOLE_SHADING_INCLUDED