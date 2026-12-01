#ifndef BAKED_TABLES_INCLUDED
#define BAKED_TABLES_INCLUDED

#include "KerrGeodesic.hlsl"

// Must match the constants in BlackHoleBakedRenderer.cs
#define N_ALPHA 4096
#define N_PHI   1024

static const float PHI_MAX   = 3.0 * PI;                 // 1.5 orbits
static const float ALPHA_EPS = 1e-4;                     // table density near the shadow edge
static const float B_CRIT    = 5.196152422706632 * BH_MASS;   // 3*sqrt(3)*M

float Asinh(float x) { return sign(x) * log(abs(x) + sqrt(x * x + 1.0)); }

// Angle from "toward the hole" at which a ray just barely gets captured.
float AlphaCrit(float camRho)
{
    return asin(B_CRIT / (OpticalIndex(camRho) * camRho));
}

// The table is sampled densely near alphaC (both sides) using an asinh warp.
float AlphaToCoord(float alpha, float alphaC)
{
    float xmin = Asinh(-alphaC / ALPHA_EPS);
    float xmax = Asinh((PI - alphaC) / ALPHA_EPS);
    float x    = Asinh((alpha - alphaC) / ALPHA_EPS);
    return saturate((x - xmin) / (xmax - xmin));
}

float CoordToAlpha(float u, float alphaC)
{
    float xmin = Asinh(-alphaC / ALPHA_EPS);
    float xmax = Asinh((PI - alphaC) / ALPHA_EPS);
    float x = lerp(xmin, xmax, u);
    return clamp(alphaC + ALPHA_EPS * sinh(x), 0.0, PI);
}

#endif