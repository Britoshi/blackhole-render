Shader "Custom/BlackholeFullscreenRenderPass"
{   
    Properties
    {
        _BlitTexture("Blit Texture", 2D) = "white" {}
        _BlackHolePos("Black Hole Position", Vector) = (0, 0, 0, 1)
    } 
    SubShader
    {
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        ENDHLSL
        
        Tags { "RenderType"="Opaque" }
        LOD 100
        ZWrite Off Cull Off
        Pass
        {
            Name "BlackholeFullscreenRenderPass"

            HLSLPROGRAM
            
            #pragma vertex Vert
            #pragma fragment Frag

            float3 _BlackHolePos;   // <-- here

            float4 Frag (Varyings input) : SV_Target
            {
                float aspectRatio = _ScreenParams.x / _ScreenParams.y;

                // This pixel, -1 to 1, aspect corrected
                float2 screenPosRaw = input.texcoord * 2.0 - 1.0;
                float2 screenPos = screenPosRaw;
                screenPos.x *= aspectRatio;

                // Black hole, same space
                float4 positionCS = TransformWorldToHClip(_BlackHolePos);   // set from C#
                bool inFront = positionCS.w > 0.0;

                float2 bhPosRaw = ComputeNormalizedDeviceCoordinates(_BlackHolePos, UNITY_MATRIX_VP) * 2.0 - 1.0;
                float2 bhPos = bhPosRaw;
                bhPos.x *= aspectRatio;

                float radius = length(bhPos - screenPos);

                float3 camPos = GetCameraPositionWS();
                float distanceToBlackHole = length(_BlackHolePos - camPos);
                float DTB_inv = 1.0 / distanceToBlackHole;

                float4 color = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, input.texcoord).rgba;
                

                if (inFront)
                {
                    float innerRad= 300;

                    if(radius < innerRad * DTB_inv)
                    {
                        return float4(0, 0, 0, 1);
                    }
                    else
                    { 
                        float outerValOffset = innerRad * 2.6;
                        float inner = innerRad * DTB_inv;
                        float outer = (innerRad + outerValOffset) * DTB_inv;
                        if(radius < (innerRad + outerValOffset) * DTB_inv)
                        {

                            float t = saturate((radius - inner) / (outer - inner));   // 0 at inner edge, 1 at outer edge
                            float2 newSampleUV = lerp(bhPosRaw, screenPosRaw, sqrt(t)) * 0.5 + 0.5;
                            color = SAMPLE_TEXTURE2D(_BlitTexture, sampler_LinearClamp, newSampleUV).rgba;

                        }
                    }



                }


                return color;
            }
            
            ENDHLSL
        }
    }
}
