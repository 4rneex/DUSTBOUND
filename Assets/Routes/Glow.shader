Shader "Dustbound/Glow"
{
    Properties
    {
        [HDR] _Color("Light", Color) = (0.055,1.35,1.15,1)
        _Pulse("Pulse", Range(0,0.3)) = 0.11
        _Speed("Speed", Float) = 2.45
        _Ready("Parked", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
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

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Pulse, _Speed, _Ready;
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
                float pulse = 1 + sin(_Time.y * _Speed) * _Pulse;
                half3 tint = lerp(_Color.rgb,half3(.09,1.55,.4),_Ready);
                float distance = abs(i.uv.y);
                float fade = 1 - saturate(distance);
                float glow = fade * fade;
                float seam = 1 - smoothstep(.015,.072,distance);
                float intensity = glow * .54 + seam * .73;
                if (i.uv.x < 0)
                {
                    intensity = glow * glow * .29 + seam * .54;
                }
                half3 color = (tint * intensity + seam * .27) * pulse;
                return half4(color,saturate(intensity * .69));
            }
            ENDHLSL
        }
    }
}
