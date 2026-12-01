Shader "Custom/BlackholeDisk"
{
    Properties
    {
        // used for a failed attempt
        _InnerRadius("Inner Radius", Range(0.05, 0.9)) = 0.35

        _Gain("Brightness", Range(0, 20)) = 3
        _Opacity("Gas Density", Range(0.1, 30)) = 6
        _Steps("Ray Steps", Range(16, 128)) = 48
        _Speed("Speed", Float) = 10
        _NoiseScale("Noise Scale", Range(0.1, 4)) = 1
        _NoiseLOD("Noise Layers", Range(1, 8)) = 5
        _DensityH("Radial Brightness Falloff", Range(0, 3)) = 1
        _CloudScale("Cloud Scale", Range(1,20)) = 5
        _CloudStrength("Cloud Density Variation", Range(0,1)) = 0.85
        _FilamentStrength("Filament Strength", Range(0,1)) = 0.8
        _FilamentScale("Filament Scale", Range(4,60)) = 24
        _FilamentContrast("Filament Contrast", Range(0.5,4)) = 1.5
        [HDR] _InnerColor("Inner Color", Color) = (1, 0.8, 0.4, 1)
        [HDR] _OuterColor("Outer Color", Color) = (1, 0.15, 0.02, 1)
        _BlackHolePos("Black Hole Position", Vector) = (0, 0, 0, 1)
        _DiskRadii("Disk Ellipsoid size", Vector) = (750, 25, 750, 0)
        _ShadowScale("Shadow Scale", Float) = 300

        [Header(Soft Edges)]
        _Thickness("Disk Thickness", Range(0.02, 0.6)) = 0.18
        _OuterStart("Outer Fade Start", Range(0.1, 0.95)) = 0.4
        _OuterSoftness("Outer Fade Softness", Range(0.5, 4)) = 1.5
        _HazeGlow("Soft Haze Glow", Range(0, 2)) = 0.35

        [Header(Intersection Lighting)]
        _InnerHot("Inner Edge Heat", Range(0, 8)) = 2
        _InnerHotPower("Inner Heat Falloff", Range(0.5, 6)) = 2.5
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "DisableBatching" = "True"
        }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _InnerRadius;
                float _Gain;
                float _Opacity;
                float _Steps;
                float _Speed;
                float _NoiseScale;
                float _NoiseLOD;
                float _DensityH;
                float _CloudScale;
                float _CloudStrength;
                float _FilamentStrength;
                float _FilamentScale;
                float _FilamentContrast;
                float4 _InnerColor;
                float4 _OuterColor;
                float4 _BlackHolePos;
                float4 _DiskRadii;
                float _ShadowScale;
                float _Thickness;
                float _OuterStart;
                float _OuterSoftness;
                float _HazeGlow;
                float _InnerHot;
                float _InnerHotPower;
            CBUFFER_END

            // references: https://catlikecoding.com/unity/tutorials/pseudorandom-noise/simplex-noise/
            // https://www.bilibili.com/video/BV19a4y17721/?share_source=copy_web&vd_source=1dddbb13efab939576d5aec5f962ddff
            // used simplex noise to create the pattern
            // create a random number for the corner
            uint SimplexPcg(uint v)
            {
                uint state = v * 747796405u + 2891336453u;
                uint word = ((state >> ((state >> 28u) + 4u)) ^ state) * 277803737u;
                return (word >> 22u) ^ word;
            }

            // match output for an input, create the same output for the input
            uint SimplexHash(int3 p)
            {
                return SimplexPcg(SimplexPcg(SimplexPcg(asuint(p.x)) + asuint(p.y)) + asuint(p.z));
            }

            // turn into a vector
            float3 SimplexGradient(uint hash)
            {
                float a = (hash & 0xFFFFu) * (1.0 / 65535.0);
                float b = (hash >> 16) * (1.0 / 65535.0);
                float3 g;
                g.x = a * 2.0 - 1.0;
                g.y = b * 2.0 - 1.0;
                g.z = 1.0 - abs(g.x) - abs(g.y);
                float offset = max(-g.z, 0.0);
                g.x += g.x < 0.0 ? offset : -offset;
                g.y += g.y < 0.0 ? offset : -offset;
                return normalize(g);
            }

            // calculate the corner controbution
            float SimplexKernel(int3 lattice, float3 p)
            {
                float unskew = (lattice.x + lattice.y + lattice.z) * (1.0 / 6.0);
                float3 d = p - (float3)lattice + unskew;
                float f = max(0.0, 0.5 - dot(d, d));
                f = f * f * f * 8.0;
                return f * dot(SimplexGradient(SimplexHash(lattice)), d);
            }

            // finds the four corners and adds their contributions
            float snoise(float3 p)
            {
                p *= 0.6;
                float skew = (p.x + p.y + p.z) * (1.0 / 3.0);
                float3 s = p + skew;
                int3 l0 = (int3)floor(s);
                int3 l1 = l0 + 1;
                float3 rel = s - (float3)l0;
                bool xGy = rel.x > rel.y;
                bool xGz = rel.x > rel.z;
                bool yGz = rel.y > rel.z;
                bool xA = xGy && xGz;
                bool xB = xGy || (xGz && yGz);
                bool yA = !xGy && yGz;
                bool yB = !xGy || (xGz && yGz);
                bool zA = (xGy && !xGz) || (!xGy && !yGz);
                bool zB = !(xGz && yGz);
                int3 lA = l0 + int3(xA ? 1 : 0, yA ? 1 : 0, zA ? 1 : 0);
                int3 lB = l0 + int3(xB ? 1 : 0, yB ? 1 : 0, zB ? 1 : 0);
                float sum = SimplexKernel(l0, p) + SimplexKernel(l1, p) + SimplexKernel(lA, p) + SimplexKernel(lB, p);
                return sum * (1024.0 / (125.0 * 1.7320508));
            }

            float GasNoise(float3 p)
            {
                // Same virtual noise coordinates as the original surface disk.
                float radius = length(p.xz);
                float theta = atan2(p.z, p.x);

                // Slow variation around the orbit, fast variation in radius and height:
                // gives thin horizontal streaks.
                float3 coord = float3(radius * 12.0, theta * 0.5, p.y * 8.0);
                int layers = (int)clamp(floor(_NoiseLOD + 0.5), 1.0, 8.0);
                float value = 1.0;
                // noise layers
                for (int i = 0; i < layers; ++i)
                {
                    value *= 0.5 * snoise(coord * (float)(i * i) * _NoiseScale) + 0.5;
                    if ((i % 2) == 0)
                    {
                        coord.y += _Time.y * _Speed;
                    }
                    else 
                    {
                        coord.y -= _Time.y * _Speed;
                    }
                }
                return max(0.0, value) * exp2((float)layers);
            }

            float GasCloud(float3 p)
            {
                float angle = _Time.y * _Speed * 0.02;
                float c = cos(angle), s = sin(angle);
                float2 rotated = float2(c * p.x - s * p.z, s * p.x + c * p.z);
                float3 q = float3(rotated.x * _CloudScale, p.y * 2.5, rotated.y * _CloudScale);
                q += float3(_Time.y * 0.15, _Time.y, -_Time.y * 0.1);
                float2 warp = float2(snoise(q * 0.45 + float3(13,7,3)), snoise(q * 0.45 + float3(2,19,11)));
                q.xz += warp * 0.45;
                float cloud = snoise(q) * 0.57 + snoise(q * 2.03 + float3(7,3,11)) * 0.29 + snoise(q * 4.07 + float3(1,17,5)) * 0.14;
                return saturate(cloud * 0.5 + 0.5);
            }

            float GasFilaments(float3 p, float cloud)
            {
                float radius = length(p.xz) + (cloud - 0.5) * 0.035;
                float angle = atan2(p.z,p.x) + _Time.y * _Speed * 0.02;
                float3 q = float3(radius * _FilamentScale + cos(angle) * 0.35, p.y * 8.0 + (cloud - 0.5) * 0.35, sin(angle) * 0.35);
                float field = snoise(q) * 0.65 + snoise(q * 2.03 + float3(3,11,7)) * 0.25 + snoise(q * 4.07 + float3(17,1,5)) * 0.10;
                field = saturate(field * 0.5 + 0.5);
                float strand = smoothstep(0.32,0.72,field);
                return pow(max(strand,0.0001),_FilamentContrast);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 cameraWS = GetCameraPositionWS();
                float2 uv = IN.texcoord;
                #if UNITY_REVERSED_Z
                    float nearDepth = 1.0;
                    float farDepth = 0.0;
                #else
                    float nearDepth = UNITY_NEAR_CLIP_VALUE;
                    float farDepth = 1.0;
                #endif
                float3 nearWS = ComputeWorldSpacePosition(uv, nearDepth, UNITY_MATRIX_I_VP);
                float3 farWS = ComputeWorldSpacePosition(uv, farDepth, UNITY_MATRIX_I_VP);
                float3 rayOriginWS = unity_OrthoParams.w > 0.5 ? nearWS : cameraWS;
                float3 rayDirWS = normalize(farWS - nearWS);

                float3 radii = max(_DiskRadii.xyz, float3(0.001,0.001,0.001));
                float3 origin = (rayOriginWS - _BlackHolePos.xyz) / radii;
                float3 localDirection = rayDirWS / radii;
                float localScale = length(localDirection);
                float3 dir = localDirection / max(localScale, 1e-8);

                float b = dot(origin, dir);
                float c = dot(origin, origin) - 1.0;
                float discriminant = b * b - c;
                if (discriminant <= 0.0) return half4(0, 0, 0, 0);
                float root = sqrt(discriminant);
                float enter = max(0.0, -b - root);
                float leave = -b + root;
                if (leave <= enter) return half4(0, 0, 0, 0);

                float3 toCamera = cameraWS - _BlackHolePos.xyz;
                float cameraDistance = max(length(toCamera), 0.001);
                bool insideShadow = false;

                float2 holeUV = ComputeNormalizedDeviceCoordinates(_BlackHolePos.xyz, UNITY_MATRIX_VP);
                float2 offset = (uv - holeUV) * 2.0;
                offset.x *= _ScreenParams.x / _ScreenParams.y;
                insideShadow = length(offset) < (_ShadowScale / cameraDistance);

                float3 entryWS = _BlackHolePos.xyz + (origin + dir * enter) * radii;
                float3 directionWS = dir * radii;
                float entrySide = dot(entryWS - _BlackHolePos.xyz, toCamera);
                float sideSlope = dot(directionWS, toCamera);
                if (insideShadow)
                {
                    if (entrySide < 0.0) return half4(0, 0, 0, 0);
                    if (sideSlope < -0.000001)
                        leave = min(leave, enter - entrySide / sideSlope);
                }
                if (leave <= enter) return half4(0, 0, 0, 0);

                float jitter = frac(52.9829189 * frac(dot(IN.positionCS.xy, float2(0.06711056, 0.00583715))));

                int steps = (int)clamp(floor(_Steps + 0.5), 16.0, 128.0);
                float dt = (leave - enter) / (float)steps;
                float transmittance = 1.0;
                float3 accumulated = float3(0, 0, 0);
                [loop]
                for (int stepIndex = 0; stepIndex < steps; ++stepIndex)
                {
                    float rayT = enter + ((float)stepIndex + jitter) * dt;
                    float3 p = origin + dir * rayT;
                    float radius = length(p.xz);
                    if (radius <= _InnerRadius) continue;

                    float radialT = saturate((radius - _InnerRadius) /  max(1.0 - _InnerRadius, 0.001));
                    float innerFade = smoothstep(_InnerRadius, _InnerRadius + 0.05, radius);
                    float envelope = saturate(1.0 - dot(p, p));
                    float radialDensity = pow(_InnerRadius / max(radius, 0.001), _DensityH);

                    // Long, soft fade toward the outer rim.
                    float outerFade = pow(saturate(1.0 - smoothstep(_OuterStart, 1.0, radius)), _OuterSoftness);
 
                    float halfThickness = _Thickness * (1.0 * radius);
                    float u = p.y / max(halfThickness, 0.001);
                    float verticalFade = exp(-0.5 * u * u);
 
                    float hazeDensity = envelope * innerFade * radialDensity * outerFade * verticalFade;
                    float density = hazeDensity;
                    if (density < 0.0001) continue;

                    float cloud = GasCloud(p);
                    float cloudCoverage = smoothstep(0.22,0.72,cloud);
                    float cloudDensity = lerp(1.0,cloudCoverage,_CloudStrength);

                    float erosion = 0.22 * (1.0 - cloud); 
                    float edgeFade = smoothstep(erosion, erosion + 0.7, envelope);

                    float softEnvelope = envelope * edgeFade;
                    density *= cloudDensity * softEnvelope / max(envelope,0.0001);
                    if (density < 0.0001) continue;

                    float filament = GasFilaments(p,cloud); 
                    density *= lerp(1.0,max(filament,0.02),_FilamentStrength);
                    if (density < 0.0001) continue;

                    float noise = GasNoise(p);
 
                    float heat = 1.0 + _InnerHot * pow(_InnerRadius / max(radius, 0.001), _InnerHotPower);

                    float extinction = density * (0.25 + 0.75 * min(noise,4.0));
                    float alpha = 1.0 - exp(-extinction * _Opacity * dt);
                    float3 color = lerp(_InnerColor.rgb, _OuterColor.rgb, radialT);

                    accumulated += transmittance * alpha * color * noise * heat * _Gain;
 
                    accumulated += transmittance * hazeDensity * dt * _HazeGlow * color * heat * _Gain;

                    transmittance *= 1.0 - alpha;
                    if (transmittance < 0.01) break;
                }
                return half4(accumulated, 1.0 - transmittance);
            }
            ENDHLSL
        }
    }
}
