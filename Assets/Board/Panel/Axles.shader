Shader "Dustbound/Axles"
{
    Properties
    {
        _MainTex("Chassis", 2D) = "black" {}
        _Wheel("Wheel", 2D) = "black" {}
        _Steer("Steering", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Input
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_Wheel);
            SAMPLER(sampler_Wheel);
            CBUFFER_START(UnityPerMaterial)
                float4 _Steer;
            CBUFFER_END

            Output Vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = TransformObjectToHClip(v.position.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 panel = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                float2 pixel = i.uv * float2(1200,820);
                bool left = pixel.x < 600;
                float row = clamp(round((pixel.y - 467) / 154), -1, 1);
                float2 hub = float2(left ? 474 : 726, 467 + row * 154);
                float2 pair = left ? _Steer.xy : _Steer.zw;
                float angle = radians(max(row,0) * pair.x + max(-row,0) * pair.y);
                float s, c;
                sincos(angle,s,c);
                float2 local = mul(float2x2(c,-s,s,c),pixel-hub) / 128;
                half4 tire = SAMPLE_TEXTURE2D(_Wheel,sampler_Wheel,local+.5);
                half3 color = lerp(panel,tire.rgb,tire.a);
                return half4(color * 1.4,1);
            }
            ENDHLSL
        }
    }
}
