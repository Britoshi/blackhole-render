// StarField.shader
// Draws one triangle per star straight out of the GPU buffer. No mesh, no per-instance CPU data.
// Works in Built-in and URP (the pass has no LightMode tag, which both pipelines render).

Shader "Custom/StarField"
{
    Properties { }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Blend One One   
            ZWrite Off
            ZTest LEqual   
            Cull Off

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5
            #include "UnityCG.cginc"

            StructuredBuffer<uint4> _Stars;
            float4x4 _StarLocalToWorld;
            float _RefDistance; // a star at this distance shows its stored luminance as is
            float _Exposure;
            float _PixelRadius;      
            float _MaxGrow;          
            float _MinVisibleFlux;   

            struct v2f
            {
                float4 pos   : SV_POSITION;
                float2 uv    : TEXCOORD0;
                float3 color : TEXCOORD1;
            };

            // Equilateral triangle circumscribing the unit circle.
            // 3 vertex invocations per star instead of 6 for a non indexed quad.
            static const float2 CORNERS[3] =
            {
                float2( 0.0,        2.0),
                float2(-1.7320508, -1.0),
                float2( 1.7320508, -1.0)
            };

            // Tanner Helland's fit of blackbody color, converted to linear.
            float3 Blackbody(float kelvin)
            {
                float t = kelvin / 100.0;
                float hot = max(t - 60.0, 1e-3);
                float3 c;
                c.r = t <= 66.0 ? 1.0 : 1.29293618606 * pow(hot, -0.1332047592);
                c.g = t <= 66.0 ? 0.39008157876 * log(t) - 0.63184144378
                : 1.12989086089 * pow(hot, -0.0755148492);
                c.b = t >= 66.0 ? 1.0
                : (t <= 19.0 ? 0.0 : 0.54320678911 * log(max(t - 10.0, 1e-3)) - 1.19625408914);
                return pow(saturate(c), 2.2);
            }

            v2f Vert(uint vertexID : SV_VertexID)
            {
                v2f o;
                uint starIndex = vertexID / 3;
                uint corner = vertexID - starIndex * 3;

                uint4 raw = _Stars[starIndex];
                float3 posWS = mul(_StarLocalToWorld, float4(asfloat(raw.xyz), 1.0)).xyz;
                float luminance = f16tof32(raw.w & 0xFFFFu);
                float kelvin = 1000.0 + (raw.w >> 16) * (39000.0 / 65535.0);

                // Inverse square falloff, so flying through a volume or galaxy just works.
                float3 toStar = posWS - _WorldSpaceCameraPos;
                float flux = luminance * _Exposure * (_RefDistance * _RefDistance)
                / max(dot(toStar, toStar), 1e-6);

                float4 clip = mul(UNITY_MATRIX_VP, float4(posWS, 1.0));

                // Too faint, or behind the camera: park the triangle outside the clip volume
                // so the rasterizer throws it away for free.
                if (flux < _MinVisibleFlux || clip.w <= 0.0)
                {
                    o.pos = float4(-2.0, -2.0, -2.0, 1.0);
                    o.uv = 0;
                    o.color = 0;
                    return o;
                }

                // Real stars are far smaller than a pixel. A world sized quad would shimmer and
                // pop as it falls between pixels, so give every star a fixed screen footprint.
                // Bright stars grow, and intensity is divided by the extra area so energy is kept:
                // dim stars get dimmer (not smaller), bright stars get bigger (not clipped).
                float grow = clamp(sqrt(flux), 1.0, _MaxGrow);
                float radiusPx = _PixelRadius * grow;
                float intensity = flux / (grow * grow);

                float2 offsetPx = CORNERS[corner] * radiusPx;
                clip.xy += offsetPx * (2.0 / _ScreenParams.xy) * clip.w;

                o.pos = clip;
                o.uv = CORNERS[corner];
                o.color = Blackbody(kelvin) * intensity;
                return o;
            }

            float4 Frag(v2f i) : SV_Target
            {
                // Smooth bump that reaches zero at the circle edge. No discard, so the
                // corners of the triangle just add zero.
                float f = saturate(1.0 - dot(i.uv, i.uv));
                f *= f;
                return float4(i.color * f, 0.0);
            }
            ENDCG
        }
    }
}
