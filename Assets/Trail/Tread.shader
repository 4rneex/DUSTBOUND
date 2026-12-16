Shader "Dustbound/Tread"
{
    Properties
    {
        _BaseMap ("Tread", 2D) = "white" {}
        _Strength ("Pressure", Range(0, 1)) = 0.79
    }
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend DstColor Zero
            ColorMask RGB
            Cull Off
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Stamp
            #pragma fragment Shade
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Strength;
            CBUFFER_END

            struct Ground
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float4 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Print
            {
                float4 clipPos : SV_POSITION;
                float4 uv : TEXCOORD0;
                half3 light : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Print Stamp(Ground input)
            {
                Print output = (Print)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 world = TransformObjectToWorld(input.position);
                float3 side = input.tangent.xyz;
                float3 up = input.normal;
                float3 front = cross(side, up);
                half3 sun = GetMainLight().direction;
                output.light = half3(dot(sun, side), dot(sun, front), dot(sun, up));
                output.clipPos = TransformWorldToHClip(world);
                output.uv = input.uv;
                output.uv.z *= 1 - smoothstep(44, 80, distance(world, GetCameraPositionWS()));
                return output;
            }

            half4 Shade(Print input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 map = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv.xy);
                half2 slope = map.rg * 2 - 1;
                half edge = dot(slope, input.light.xy) * saturate(input.light.z * 3);
                half cut = map.b - 0.5h + edge * 0.41h;
                half ridge = smoothstep(.56h, .69h, abs(input.uv.x*2-1));
                half skid = -0.34h + edge * 0.22h + ridge * 0.13h + cut * 0.19h;
                half shade = lerp(cut, skid, input.uv.w);
                half tone = max(0.42h, 1 + shade * map.a * input.uv.z * _Strength);
                return half4(tone, tone, tone, 1);
            }
            ENDHLSL
        }
    }
}
