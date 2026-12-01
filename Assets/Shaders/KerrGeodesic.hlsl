
// #ifndef KERR_GEODESIC_INCLUDED
// #define KERR_GEODESIC_INCLUDED

// #include "BlackHoleCommon.hlsl"

// // Schwarzschild radius in our simulation units.
// // Black hole is located at the world origin.
// static const float SCHWARZSCHILD_RADIUS = 0.5;

// // In isotropic coordinates, the event horizon is at rs / 4.
// static const float HORIZON_RADIUS = SCHWARZSCHILD_RADIUS * 0.25;

// static const float ESCAPE_RADIUS = 40.0;
// // static const int MAX_STEPS = 10000;
// static const int MAX_STEPS = 20000;

// // Calculate the spatial bending acceleration of a light ray.
// //
// // This is derived from the optical refractive index of
// // Schwarzschild spacetime in isotropic coordinates.
// float3 GravitationalAcceleration(float3 position, float3 direction)
// {
//     float r = length(position);

//     float a = SCHWARZSCHILD_RADIUS * 0.25;

//     // Avoid evaluating at the coordinate singularity.
//     r = max(r, HORIZON_RADIUS * 1.001);

//     float q = a / r;

//     // Radial derivative of ln(n).
//     float dLogNdr = -(a / (r * r)) *
//         (3.0 / (1.0 + q) + 1.0 / (1.0 - q));

//     // Gradient of ln(n), directed radially.
//     float3 gradLogN = dLogNdr * (position / r);

//     // Remove the component parallel to the ray direction.
//     // This ensures the direction changes without changing
//     // its unit length.
//     return gradLogN -
//            direction * dot(gradLogN, direction);
// }

// // Trace one ray through the Schwarzschild gravitational field.
// RayResult TraceSchwarzschild(float3 rayOrigin, float3 rayDirection)
// {
//     float3 position = rayOrigin;
//     float3 direction = normalize(rayDirection);

//     for (int i = 0; i < MAX_STEPS; i++)
//     {
//         float r = length(position);

//         // Has the ray entered the event horizon?
//         if (r <= HORIZON_RADIUS * 1.01)
//         {
//             return MakeResult(HIT_HORIZON);
//         }

//         // Has the ray escaped the black hole region?
//         if (r >= ESCAPE_RADIUS && dot(position, direction) > 0.0)
//         {
//             RayResult result = MakeResult(HIT_SKY);
//             result.SkyDir = direction;
//             return result;
//         }

//         // Adaptive integration step.
//         float stepSize = 0.0625 * clamp(r * 0.02, 0.002, 0.08);        // First evaluation of the acceleration.
//         float3 acceleration1 =
//             GravitationalAcceleration(position, direction);

//         // Estimate the direction at the midpoint.
//         float3 midDirection =
//             normalize(direction + 0.5 * stepSize * acceleration1);

//         // Estimate the position at the midpoint.
//         float3 midPosition =
//             position + 0.5 * stepSize * direction;

//         // Evaluate acceleration at the midpoint.
//         float3 accelerationMid =
//             GravitationalAcceleration(midPosition, midDirection);

//         // Update position and direction.
//         position += stepSize * midDirection;

//         direction = normalize(
//             direction + stepSize * accelerationMid
//         );
//     }

//     // A ray that does not escape within our integration
//     // budget is treated as captured for this renderer.
//     // return MakeResult(HIT_HORIZON);
//     return MakeResult(HIT_TIMEOUT);
// }

// float MeasureDeflection(float b)
// {
//     // Start sufficiently far from the black hole.
//     // float3 origin = float3(0.0, 0.0, -50.0);
//     float3 origin = float3(0.0, 0.0, -500.0);

//     float r0 = length(origin);
//     float a = SCHWARZSCHILD_RADIUS * 0.25;
//     float q = a / r0;

//     // Optical index at the starting position.
//     float n = pow(1.0 + q, 3.0) / (1.0 - q);

//     float sinAlpha = b / (n * r0);

//     if (abs(sinAlpha) >= 1.0)
//         return -1.0;

//     float cosAlpha = sqrt(1.0 - sinAlpha * sinAlpha);

//     float3 e_r = normalize(origin);
//     float3 e_t = float3(1.0, 0.0, 0.0);

//     float3 initialDirection = normalize(
//         -cosAlpha * e_r + sinAlpha * e_t
//     );

//     RayResult result = TraceSchwarzschild(
//         origin,
//         initialDirection
//     );

//     if (result.HitType != HIT_SKY)
//         return -1.0;

//     float cosine = clamp(
//         dot(initialDirection, result.SkyDir),
//         -1.0,
//         1.0
//     );

//     return acos(cosine);
// }

// // Test a single ray with a specified impact parameter.
// // Returns:
// // 0 = captured
// // 1 = escaped
// // 2 = timed out
// int TestRayImpactParameter(float b)
// {
//     float3 origin = float3(0.0, 1.0, -10.0);

//     float r0 = length(origin);
//     float a = SCHWARZSCHILD_RADIUS * 0.25;
//     float q = a / r0;

//     // Optical refractive index at the camera.
//     float n = pow(1.0 + q, 3.0) / (1.0 - q);

//     // Radial direction from the black hole to the camera.
//     float3 e_r = normalize(origin);

//     // Tangential direction perpendicular to e_r.
//     float3 e_t = float3(1.0, 0.0, 0.0);

//     // Convert impact parameter to local launch angle.
//     float sinAlpha = b / (n * r0);

//     if (abs(sinAlpha) >= 1.0)
//         return 2;

//     float cosAlpha = sqrt(1.0 - sinAlpha * sinAlpha);

//     // Launch the ray toward the black hole with a tangential offset.
//     float3 direction = normalize(
//         -cosAlpha * e_r + sinAlpha * e_t
//     );

//     RayResult result = TraceSchwarzschild(origin, direction);

//     if (result.HitType == HIT_HORIZON)
//         return 0;

//     if (result.HitType == HIT_SKY)
//         return 1;

//     return 2;
// }

// #endif

#ifndef KERR_GEODESIC_INCLUDED
#define KERR_GEODESIC_INCLUDED

#include "BlackHoleCommon.hlsl"

// NOTE: despite the file name, this is Schwarzschild (non-spinning) physics.
//
// Units: rs = 2M = 0.5, so M = 0.25. Black hole sits at the origin.
// Integration happens in ISOTROPIC coordinates (rho). Physical quantities
// (disk radii, orbital speed, redshift) use the areal / Schwarzschild radius R:
//     R = rho * (1 + M/(2 rho))^2
static const float SCHWARZSCHILD_RADIUS = 0.5;
static const float BH_MASS = SCHWARZSCHILD_RADIUS * 0.5;
static const float ISO_A = SCHWARZSCHILD_RADIUS * 0.25;      // M/2

// Isotropic horizon: rho = M/2.
static const float HORIZON_RADIUS = SCHWARZSCHILD_RADIUS * 0.25;

static const float ESCAPE_RADIUS = 40.0;
static const int   MAX_STEPS = 20000;
static const float STEP_SCALE = 0.0625;

// static const float STEP_SCALE = 0.03125;
//static const int MAX_STEPS = 40000;

//static const int MAX_STEPS = 80000;
//static const float STEP_SCALE = 0.015625;

// Accretion disk lies in the y = 0 plane, spin axis is +y.
// Areal radii: inner edge at the ISCO (6M), outer edge at 20M.
static const float DISK_INNER_R = 6.0 * BH_MASS;
static const float DISK_OUTER_R = 20.0 * BH_MASS;

// Distance (isotropic) the test rays start from.
static const float TEST_START_RADIUS = 30.0;

float ArealRadius(float rho)
{
    float s = 1.0 + ISO_A / rho;
    return rho * s * s;
}

// Optical refractive index of Schwarzschild in isotropic coordinates.
float OpticalIndex(float rho)
{
    float q = ISO_A / rho;
    return pow(1.0 + q, 3.0) / (1.0 - q);
}

// Spatial bending acceleration of a light ray (grad_perp ln n).
float3 GravitationalAcceleration(float3 position, float3 direction)
{
    float r = length(position);
    float a = ISO_A;

    r = max(r, HORIZON_RADIUS * 1.001);

    float q = a / r;

    float dLogNdr = -(a / (r * r)) *
        (3.0 / (1.0 + q) + 1.0 / (1.0 - q));

    float3 gradLogN = dLogNdr * (position / r);

    return gradLogN - direction * dot(gradLogN, direction);
}

// Frequency ratio g = nu_obs / nu_emit for light from a Keplerian disk
// element at the hit point, seen by a static camera.
//
//   g_inf = sqrt(1 - 3M/R) / (1 - Omega * L_photon)       (E = 1 at infinity)
//   Omega = sqrt(M / R^3)
//   L_photon = angular momentum about the spin (y) axis = n * (r x p)_y
//
// We trace camera -> scene, so the photon's real momentum is -direction.
// Final division by sqrt(1 - 2M/R_cam) converts from "at infinity" to the
// static camera's own clock.
float DiskRedshift(float3 hitPos, float3 hitDir, float rho, float R, float camFactor)
{
    float omega = sqrt(BH_MASS / (R * R * R));
    float n = OpticalIndex(rho);

    float lzTraced = n * (hitPos.z * hitDir.x - hitPos.x * hitDir.z);
    float denom = max(1.0 + omega * lzTraced, 0.05);

    float g = sqrt(max(1.0 - 3.0 * BH_MASS / R, 0.0)) / denom;
    return g * camFactor;
}

// Trace one ray. useDisk = false is used by the numerical tests.
RayResult TraceRay(float3 rayOrigin, float3 rayDirection, bool useDisk)
{
    float3 position = rayOrigin;
    float3 direction = normalize(rayDirection);

    float camR = ArealRadius(length(rayOrigin));
    float camFactor = rsqrt(max(1.0 - 2.0 * BH_MASS / camR, 1e-4));

    for (int i = 0; i < MAX_STEPS; i++)
    {
        float r = length(position);

        if (r <= HORIZON_RADIUS * 1.01)
        {
            return MakeResult(HIT_HORIZON);
        }

        if (r >= ESCAPE_RADIUS && dot(position, direction) > 0.0)
        {
            RayResult result = MakeResult(HIT_SKY);
            result.SkyDir = direction;
            result.ExitPos = position;
            return result;
        }

        float stepSize = STEP_SCALE * clamp(r * 0.02, 0.002, 0.08);

        float3 prevPos = position;
        float3 prevDir = direction;

        // Midpoint (RK2) step.
        float3 acceleration1 =
            GravitationalAcceleration(position, direction);

        float3 midDirection =
            normalize(direction + 0.5 * stepSize * acceleration1);

        float3 midPosition =
            position + 0.5 * stepSize * direction;

        float3 accelerationMid =
            GravitationalAcceleration(midPosition, midDirection);

        position += stepSize * midDirection;

        direction = normalize(
            direction + stepSize * accelerationMid
        );

        // Did this step cross the disk plane (y = 0)?
        if (useDisk && prevPos.y * position.y < 0.0)
        {
            float t = prevPos.y / (prevPos.y - position.y);
            float3 hitPos = lerp(prevPos, position, t);
            float3 hitDir = normalize(lerp(prevDir, direction, t));

            float rho = length(hitPos);
            float R = ArealRadius(rho);

            if (R >= DISK_INNER_R && R <= DISK_OUTER_R)
            {
                RayResult result = MakeResult(HIT_DISK);
                result.DiskHit = float2(R, atan2(hitPos.z, hitPos.x));
                result.G = DiskRedshift(hitPos, hitDir, rho, R, camFactor);
                return result;
            }
        }
    }

    return MakeResult(HIT_TIMEOUT);
}

RayResult TraceSchwarzschild(float3 rayOrigin, float3 rayDirection)
{
    return TraceRay(rayOrigin, rayDirection, true);
}

// ---------------------------------------------------------------------------
// Test helpers (disk disabled)
// ---------------------------------------------------------------------------

// Launch a ray from (0,0,-TEST_START_RADIUS) with impact parameter b
// (b = L/E, conserved) and return the signed excess  delta = dphi - pi,
// where dphi is the angle swept around the hole between the start and exit
// positions. This is compared on the CPU against a quadrature of the exact
// Schwarzschild orbit equation between the SAME two endpoints.
//
// (The old version started at 500 units, which needs ~90k steps at the
// 0.005 step cap and always hit MAX_STEPS = 20000 -> returned -1.)
//
// Returns -999 on failure.
float MeasureDeflection(float b, out float exitRho)
{
    float3 origin = float3(0.0, 0.0, -TEST_START_RADIUS);
    exitRho = 0.0;

    float r0 = length(origin);
    float n = OpticalIndex(r0);

    float sinAlpha = b / (n * r0);
    if (abs(sinAlpha) >= 1.0)
        return -999.0;

    float cosAlpha = sqrt(1.0 - sinAlpha * sinAlpha);

    float3 e_r = normalize(origin);
    float3 e_t = float3(1.0, 0.0, 0.0);

    float3 initialDirection = normalize(-cosAlpha * e_r + sinAlpha * e_t);

    RayResult result = TraceRay(origin, initialDirection, false);

    if (result.HitType != HIT_SKY)
        return -999.0;

    exitRho = length(result.ExitPos);

    float3 o = normalize(origin);
    float3 e = normalize(result.ExitPos);
    float3 N = normalize(cross(origin, initialDirection));

    float ang = atan2(dot(cross(o, e), N), dot(o, e));
    if (ang < 0.0)
        ang += 2.0 * PI;

    return ang - PI;
}

// 0 = captured, 1 = escaped, 2 = timed out
int TestRayImpactParameter(float b)
{
    float3 origin = float3(0.0, 1.0, -10.0);

    float r0 = length(origin);
    float n = OpticalIndex(r0);

    float3 e_r = normalize(origin);
    float3 e_t = float3(1.0, 0.0, 0.0);

    float sinAlpha = b / (n * r0);
    if (abs(sinAlpha) >= 1.0)
        return 2;

    float cosAlpha = sqrt(1.0 - sinAlpha * sinAlpha);

    float3 direction = normalize(-cosAlpha * e_r + sinAlpha * e_t);

    RayResult result = TraceRay(origin, direction, false);

    if (result.HitType == HIT_HORIZON)
        return 0;
    if (result.HitType == HIT_SKY)
        return 1;
    return 2;
}

// Bisect for the capture threshold. Theory: b_c = 3*sqrt(3)*M = 1.29904.
float FindCriticalImpactParameter()
{
    float lo = 1.0;
    float hi = 1.6;

    for (int k = 0; k < 32; k++)
    {
        float mid = 0.5 * (lo + hi);
        int r = TestRayImpactParameter(mid);

        // Captured -> too small. Escaped or timed out (orbiting
        // right at the photon sphere) -> not smaller than b_c.
        if (r == 0)
            lo = mid;
        else
            hi = mid;
    }

    return 0.5 * (lo + hi);
}

#endif