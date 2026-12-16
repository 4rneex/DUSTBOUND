Shader "Dustbound/Sky"
{
    Properties
    {
        _Earth ("Earth", 2D) = "black" {}
        _Stars ("Stars", 2D) = "black" {}
        _Direction ("Earth direction", Vector) = (-0.32, 0.19, 1, 0)
        _Size ("Earth diameter in degrees", Range(1,8)) = 4
        _Sun ("Sun direction", Vector) = (-0.82, 0.51, -0.51, 0)
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex SkyVertex
            #pragma fragment SkyColor
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Earth);
            SAMPLER(sampler_Earth);
            TEXTURE2D(_Stars);
            SAMPLER(sampler_Stars);
            CBUFFER_START(UnityPerMaterial)
                float4 _Direction;
                float4 _Sun;
                float _Size;
            CBUFFER_END

            struct Vertex
            {
                float3 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Sky
            {
                float4 clipPos : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Sky SkyVertex(Vertex input)
            {
                Sky output = (Sky)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.clipPos = TransformObjectToHClip(input.position);
                output.direction = input.position;
                return output;
            }

            half4 SkyColor(Sky input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 ray = normalize(input.direction);
                float2 sky = ray.xy / dot(abs(ray), float3(1,1,1));
                if (ray.z < 0)
                {
                    sky = (1 - abs(sky.yx)) * sign(sky);
                }
                float star = SAMPLE_TEXTURE2D(_Stars, sampler_Stars, sky * 0.5 + 0.5).r;

                float3 earth = normalize(_Direction.xyz);
                float3 east = normalize(cross(float3(0,1,0), earth));
                float3 north = cross(earth, east);
                float2 offset = float2(dot(ray, east), dot(ray, north));
                float width = 2.1 * tan(radians(0.5 * _Size));
                float2 uv = offset / width + 0.5;
                float3 globe = SAMPLE_TEXTURE2D(_Earth, sampler_Earth, uv).rgb;
                float facing = step(0, dot(ray, earth));
                float outside = smoothstep(0.475, 0.48, length(uv - 0.5));
                float3 color = lerp(float3(star,star,star), globe, facing * (1 - outside));

                float3 light = normalize(_Sun.xyz);
                float angle = length(ray - light);
                float disc = 1 - smoothstep(0.0040, 0.0053, angle);
                float halo = 0.000059 / (0.000045 + angle * angle);
                float skew = abs(dot(ray, normalize(cross(light, float3(1,0,0)))));
                float streak = exp2(-skew * 860 - angle * 29);
                color += float3(1,0.93,0.82) * (disc * 8 + halo + streak * 0.26);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
