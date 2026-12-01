Shader "Custom/BlackholePhotonRing"
{
    Properties
    {
        _BlackHolePos("Black Hole Position", Vector) = (0,0,0,1)
        _ShadowScale("Shadow Scale", Float) = 300
        _RingRadius("Ring Radius", Range(1.001,1.15)) = 1.015
        _RingWidth("Ring Width", Range(0.3,6)) = 1.2
        _RingBrightness("Ring Brightness", Range(0,20)) = 5
        [HDR] _RingColor("Ring Color", Color) = (1,0.85,0.55,1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Photon Ring"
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
                float _RingRadius;
                float _RingWidth;
                float _RingBrightness;
                float4 _RingColor;
            CBUFFER_END

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 centerCS = TransformWorldToHClip(_BlackHolePos.xyz);
                if (centerCS.w <= 0.0001) return half4(0,0,0,0);

                float2 centerUV = ComputeNormalizedDeviceCoordinates(_BlackHolePos.xyz,UNITY_MATRIX_VP);
                float2 offset = (input.texcoord - centerUV) * 2.0;
                offset.x *= _ScreenParams.x / _ScreenParams.y;
                float cameraDistance = max(distance(GetCameraPositionWS(), _BlackHolePos.xyz),0.001);
                float shadowRadius = max(_ShadowScale / cameraDistance,0.00001);
                float ringRadius = shadowRadius * _RingRadius;

                float pixelSize = 2.0 / max(_ScaledScreenParams.y,1.0);
                float distancePixels = abs(length(offset) - ringRadius) / pixelSize;
                float halfWidth = max(_RingWidth,0.3) * 0.5;
                float feather = 0.75;
                float coverage = 1.0 - smoothstep(max(halfWidth - feather,0.0), halfWidth + feather,distancePixels);
                float3 color = _RingColor.rgb * _RingBrightness * coverage;
                return half4(color,0.0);
            }
            ENDHLSL
        }
    }
}
