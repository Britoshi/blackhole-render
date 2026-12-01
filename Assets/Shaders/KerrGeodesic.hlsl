
#ifndef KERR_GEODESIC_INCLUDED
#define KERR_GEODESIC_INCLUDED

#include "BlackHoleCommon.hlsl"

// Schwarzschild radius in our simulation units.
// Black hole is located at the world origin.
static const float SCHWARZSCHILD_RADIUS = 0.5;

// In isotropic coordinates, the event horizon is at rs / 4.
static const float HORIZON_RADIUS = SCHWARZSCHILD_RADIUS * 0.25;

static const float ESCAPE_RADIUS = 40.0;
// static const int MAX_STEPS = 10000;
 static const int MAX_STEPS = 20000;
 static const float STEP_SCALE = 0.0625;

// static const float STEP_SCALE = 0.03125;
//static const int MAX_STEPS = 40000;

//static const int MAX_STEPS = 80000;
//static const float STEP_SCALE = 0.015625;


// Calculate the spatial bending acceleration of a light ray.
//
// This is derived from the optical refractive index of
// Schwarzschild spacetime in isotropic coordinates.
float3 GravitationalAcceleration(float3 position, float3 direction)
{
    float r = length(position);

    float a = SCHWARZSCHILD_RADIUS * 0.25;

    // Avoid evaluating at the coordinate singularity.
    r = max(r, HORIZON_RADIUS * 1.001);

    float q = a / r;

    // Radial derivative of ln(n).
    float dLogNdr = -(a / (r * r)) *
        (3.0 / (1.0 + q) + 1.0 / (1.0 - q));

    // Gradient of ln(n), directed radially.
    float3 gradLogN = dLogNdr * (position / r);

    // Remove the component parallel to the ray direction.
    // This ensures the direction changes without changing
    // its unit length.
    return gradLogN -
           direction * dot(gradLogN, direction);
}

// Trace one ray through the Schwarzschild gravitational field.
RayResult TraceSchwarzschild(float3 rayOrigin, float3 rayDirection)
{
    float3 position = rayOrigin;
    float3 direction = normalize(rayDirection);

    for (int i = 0; i < MAX_STEPS; i++)
    {
        float r = length(position);

        // Has the ray entered the event horizon?
        if (r <= HORIZON_RADIUS * 1.01)
        {
            return MakeResult(HIT_HORIZON);
        }

        // Has the ray escaped the black hole region?
        if (r >= ESCAPE_RADIUS && dot(position, direction) > 0.0)
        {
            RayResult result = MakeResult(HIT_SKY);
            result.SkyDir = direction;
            return result;
        }

        // Adaptive integration step.
        // float stepSize = 0.0625 * clamp(r * 0.02, 0.002, 0.08);        // First evaluation of the acceleration.
        float stepSize = STEP_SCALE * clamp(r * 0.02, 0.002, 0.08);
        float3 acceleration1 =
            GravitationalAcceleration(position, direction);

        // Estimate the direction at the midpoint.
        float3 midDirection =
            normalize(direction + 0.5 * stepSize * acceleration1);

        // Estimate the position at the midpoint.
        float3 midPosition =
            position + 0.5 * stepSize * direction;

        // Evaluate acceleration at the midpoint.
        float3 accelerationMid =
            GravitationalAcceleration(midPosition, midDirection);

        // Update position and direction.
        position += stepSize * midDirection;

        direction = normalize(
            direction + stepSize * accelerationMid
        );
    }

    // A ray that does not escape within our integration
    // budget is treated as captured for this renderer.
    // return MakeResult(HIT_HORIZON);
    return MakeResult(HIT_TIMEOUT);
}

float MeasureDeflection(float b)
{
    // Start sufficiently far from the black hole.
    // float3 origin = float3(0.0, 0.0, -50.0);
    float3 origin = float3(0.0, 0.0, -500.0);

    float r0 = length(origin);
    float a = SCHWARZSCHILD_RADIUS * 0.25;
    float q = a / r0;

    // Optical index at the starting position.
    float n = pow(1.0 + q, 3.0) / (1.0 - q);

    float sinAlpha = b / (n * r0);

    if (abs(sinAlpha) >= 1.0)
        return -1.0;

    float cosAlpha = sqrt(1.0 - sinAlpha * sinAlpha);

    float3 e_r = normalize(origin);
    float3 e_t = float3(1.0, 0.0, 0.0);

    float3 initialDirection = normalize(
        -cosAlpha * e_r + sinAlpha * e_t
    );

    RayResult result = TraceSchwarzschild(
        origin,
        initialDirection
    );

    if (result.HitType != HIT_SKY)
        return -1.0;

    float cosine = clamp(
        dot(initialDirection, result.SkyDir),
        -1.0,
        1.0
    );

    return acos(cosine);
}

// Test a single ray with a specified impact parameter.
// Returns:
// 0 = captured
// 1 = escaped
// 2 = timed out
int TestRayImpactParameter(float b)
{
    float3 origin = float3(0.0, 1.0, -10.0);

    float r0 = length(origin);
    float a = SCHWARZSCHILD_RADIUS * 0.25;
    float q = a / r0;

    // Optical refractive index at the camera.
    float n = pow(1.0 + q, 3.0) / (1.0 - q);

    // Radial direction from the black hole to the camera.
    float3 e_r = normalize(origin);

    // Tangential direction perpendicular to e_r.
    float3 e_t = float3(1.0, 0.0, 0.0);

    // Convert impact parameter to local launch angle.
    float sinAlpha = b / (n * r0);

    if (abs(sinAlpha) >= 1.0)
        return 2;

    float cosAlpha = sqrt(1.0 - sinAlpha * sinAlpha);

    // Launch the ray toward the black hole with a tangential offset.
    float3 direction = normalize(
        -cosAlpha * e_r + sinAlpha * e_t
    );

    RayResult result = TraceSchwarzschild(origin, direction);

    if (result.HitType == HIT_HORIZON)
        return 0;

    if (result.HitType == HIT_SKY)
        return 1;

    return 2;
}

#endif
