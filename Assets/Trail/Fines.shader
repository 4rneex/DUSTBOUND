Shader "Dustbound/Fines"
{
    Properties
    {
        _BaseMap ("Fines", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Scatter
            #pragma fragment Grain
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            struct Particle
            {
                float3 position : POSITION;
                half4 tint : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Dust
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 tint : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Dust Scatter(Particle input)
            {
                Dust output = (Dust)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.world = TransformObjectToWorld(input.position);
                output.clipPos = TransformWorldToHClip(output.world);
                output.uv = input.uv;
                output.tint = input.tint;
                return output;
            }

            half4 Grain(Dust input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 dust = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * input.tint;
                Light sun = GetMainLight(TransformWorldToShadowCoord(input.world));
                dust.rgb *= half3(0.12h, 0.13h, 0.15h) + sun.color * sun.shadowAttenuation * 0.37h;
                return dust;
            }
            ENDHLSL
        }
    }
}
