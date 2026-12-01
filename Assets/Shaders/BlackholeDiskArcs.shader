// Artistic secondary images of the disk, composited after background lensing.
// Noise functions match the PCG / simplex implementation supplied by the user.
// This is a screen-space approximation, not curved-ray integration.
// Upper arc follows a circle-to-exponential contour; textured shoulders
// extend from the arc down to the disk plane outside the protected center.
// Lower arc and the source noise/color functions retain the prior implementation.
Shader "Custom/BlackholeDiskArcs"
{
    Properties
    {
        _BlackHolePos("Black Hole Position", Vector) = (0, 0, 0, 1)
        _ShadowScale("Shadow Scale", Float) = 300
        _ArcStart("Arc Inner Radius", Range(1.001, 2)) = 1.08
        _UpperWidth("Upper Arc Width", Range(0.02, 1.5)) = 0.5
        _LowerWidth("Lower Arc Width", Range(0.02, 1.5)) = 0.3
        _LowerBrightness("Lower Arc Brightness", Range(0, 2)) = 0.65
        _ArcBrightness("Arc Brightness", Range(0, 20)) = 3
        _InnerRadius("Disk Inner Radius", Range(0.05, 0.9)) = 0.35
        _Speed("Speed", Float) = 20
        _NoiseScale("Noise Scale", Range(0.1, 4)) = 1
        _NoiseLOD("Noise Layers", Range(1, 8)) = 5
        _DensityH("Radial Brightness Falloff", Range(0, 3)) = 1
        [HDR] _InnerColor("Inner Color", Color) = (1, 0.8, 0.4, 1)
        [HDR] _OuterColor("Outer Color ", Color) = (1, 0.15, 0.02, 1)

        [Header(Joint)]
        _SideFloor("Brightness At Disk Plane", Range(0, 1)) = 0.7
        _JoinGlow("Join Glow", Range(0, 8)) = 2
        _JoinWidth("Join Glow Width", Range(0.05, 0.8)) = 0.25

        [Header(Upper Arc Tails)]
        _TailJoin("Upper Tail Bend Start", Range(0.6,0.95)) = 0.8
        _TailFill("Textured Gap Fill", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Disk Arcs"
            Blend One One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BlackHolePos;
                float _ShadowScale;
                float _ArcStart;
                float _UpperWidth;
                float _LowerWidth;
                float _LowerBrightness;
                float _ArcBrightness;
                float _CameraZAngle;
                float _InnerRadius;
                float _Speed;
                float _NoiseScale;
                float _NoiseLOD;
                float _DensityH;
                float4 _InnerColor;
                float4 _OuterColor;
                float _SideFloor;
                float _JoinGlow;
                float _JoinWidth;
                float _TailJoin;
                float _TailFill;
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

            uint SimplexHash(int3 p)
            {
                return SimplexPcg(SimplexPcg(SimplexPcg(asuint(p.x)) + asuint(p.y)) + asuint(p.z));
            }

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

            float SimplexKernel(int3 lattice, float3 p)
            {
                float unskew = (lattice.x + lattice.y + lattice.z) * (1.0 / 6.0);
                float3 d = p - (float3)lattice + unskew;
                float f = max(0.0, 0.5 - dot(d, d));
                f = f * f * f * 8.0;
                return f * dot(SimplexGradient(SimplexHash(lattice)), d);
            }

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

            float SampleFlowGas(float2 flowUV)
            {
                float time = _Time.y * _Speed * 0.02;
                float3 p = float3(flowUV.x * 1.2 - time, flowUV.y * 14.0,  time * 0.2);
                p *= _NoiseScale;
                int layers = (int)clamp(floor(_NoiseLOD + 0.5),1.0,8.0);
                float sum = 0.0;
                float amplitude = 0.5;
                float totalAmplitude = 0.0;
                
                for (int i = 0; i < layers; ++i)
                {
                    sum += snoise(p) * amplitude;
                    totalAmplitude += amplitude;
                    p = p * 2.03 + float3(7.1,3.7,11.3);
                    amplitude *= 0.5;
                }
                float cloud = saturate(0.5 + 0.5 * sum / max(totalAmplitude,0.0001));
                return lerp(0.35,1.5,smoothstep(0.2,0.8,cloud));
            }

            float3 SampleDiskImage(float radialT, float2 direction, float textureRadius, float2 flowUV, bool useFlow)
            {
                float radius = lerp(_InnerRadius, 1.0, radialT);
                float3 cameraOffset = GetCameraPositionWS() - _BlackHolePos.xyz;
                float2 toCamera = cameraOffset.xz;
                float camLength = length(toCamera);
                toCamera = camLength > 0.0001 ? toCamera / camLength : float2(0, -1);
                float2 right = float2(-toCamera.y, toCamera.x);
                float2 diskDirection = right * direction.x - toCamera * abs(direction.y); 
                float rho = textureRadius * 12.0;
                float theta = atan2(diskDirection.y,diskDirection.x);
                float3 sphericalCoord = float3(rho + cos(theta) * 0.5, sin(theta) * 0.5, 0.0);
                float noise;
                if (useFlow)
                {
                    noise = SampleFlowGas(flowUV);
                }
                else
                {
                    int layers = (int)clamp(floor(_NoiseLOD + 0.5), 1.0, 8.0);
                    noise = 1.0; 

                    for (int i = 0; i < layers; i++)
                    {
                        float frequency = (float)(i * i);
                        noise *= 0.5 * snoise(sphericalCoord * frequency * _NoiseScale) + 0.5;
                        if ((i % 2) == 0) sphericalCoord.y += _Time.y * _Speed;
                        else sphericalCoord.y -= _Time.y * _Speed;
                    }
                    noise = abs(noise) * exp2((float)layers);
                }
                float density = (1.0 - radius) * pow(_InnerRadius / max(radius, 0.001), _DensityH);
                float3 color = lerp(_InnerColor.rgb, _OuterColor.rgb, radialT);
                return color * noise * density;
            }

            float UpperTailHeight(float x, float radius)
            {
                float joinFraction = clamp(_TailJoin,0.6,0.95);
                float joinX = radius * joinFraction;
                float joinY = sqrt(max(radius * radius - joinX * joinX,0.000001));
                if (x <= joinX)
                    return sqrt(max(radius * radius - x * x,0.0));

                float lengthScale = joinY * joinY / max(joinX,0.0001);
                return joinY * exp(-(x - joinX) / lengthScale);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 centerCS = TransformWorldToHClip(_BlackHolePos.xyz);
                if (centerCS.w <= 0.0001) return half4(0, 0, 0, 0);

                float2 centerUV = ComputeNormalizedDeviceCoordinates(_BlackHolePos.xyz, UNITY_MATRIX_VP);
                float2 offset = (input.texcoord - centerUV) * 2.0;
                offset.x *= _ScreenParams.x / _ScreenParams.y;
                float angle = radians(-_CameraZAngle);
                float c = cos(angle), s = sin(angle);
                offset = float2(c * offset.x + s * offset.y, -s * offset.x + c * offset.y);
                float distanceToHole = max(distance(GetCameraPositionWS(), _BlackHolePos.xyz), 0.0001);
                float shadowRadius = max(_ShadowScale / distanceToHole, 0.00001);
                float screenRadius = length(offset);
                float relativeRadius = screenRadius / shadowRadius;

                float2 direction = offset / max(screenRadius, 0.00001);
                float absY = abs(direction.y);

                float upperMix = step(0.0, direction.y);
                float baseWidth = lerp(_LowerWidth, _UpperWidth, upperMix);

                float taper = smoothstep(0.0, 0.3, absY);
                float width = baseWidth * taper;

                float t = (relativeRadius - _ArcStart) / max(width, 0.0001);
                float tailFade = 1.0;
                if (offset.y >= 0.0)
                {
                    float2 p = offset / shadowRadius;
                    float innerHeight = UpperTailHeight(abs(p.x),_ArcStart);
                    float outerHeight = UpperTailHeight(abs(p.x),_ArcStart + _UpperWidth);

                    float fillZone = smoothstep(_ArcStart * 0.7, _ArcStart * 1.05,abs(p.x));
                    innerHeight *= 1.0 - saturate(_TailFill) * fillZone;
                    float span = outerHeight - innerHeight;
                    if (span <= 0.0001) return half4(0,0,0,0);
                    t = (p.y - innerHeight) / span;
                    tailFade = smoothstep(0.003,0.025,span);

                    float centerProtection = smoothstep(_ArcStart, _ArcStart + 0.025,length(p));
                    tailFade *= centerProtection;
                    float tailZone = smoothstep(_ArcStart, _ArcStart + _UpperWidth, abs(p.x));

                    float planeFade = smoothstep(0.06, 0.18, abs(p.y));

                    tailFade *= lerp(1.0, planeFade, tailZone);
                }

                if (t <= 0.0 || t >= 1.0) return half4(0, 0, 0, 0);

                float edge = smoothstep(0.0, 0.12, t) * (1.0 - smoothstep(0.8, 1.0, t));

                float sideFade = lerp(_SideFloor, 1.0, smoothstep(0.0, 0.35, absY));
                float brightness = lerp(_LowerBrightness, 1.0, upperMix);

                float joinT = absY / max(_JoinWidth, 0.0001);
                brightness *= 1.0 + _JoinGlow * exp(-joinT * joinT);

                float textureRadius = lerp(_InnerRadius,1.0,t);
                float2 flowUV = float2(0,0);
                bool upperFlow = offset.y >= 0.0;

                if (upperFlow)
                {
                    float2 p = offset / shadowRadius;
                    float flowRadius = _ArcStart + 0.5 * _UpperWidth;
                    float flowHeight = UpperTailHeight(abs(p.x),flowRadius);
                    flowUV = float2(p.x,p.y - flowHeight);
                }
                float3 color = SampleDiskImage(t, direction, textureRadius, flowUV, upperFlow) * edge * sideFade * tailFade * brightness * _ArcBrightness;
                return half4(color, 0.0);
            }
            ENDHLSL
        }
    }
}
