Shader "Dustbound/Horizon"
{
    Properties
    {
        [NoScaleOffset] _Earth("Earth", 2D) = "black" {}
        [NoScaleOffset] _Stars("Stars", 2D) = "black" {}
        _Direction("Earth direction", Vector) = (.64,.15,-.76,0)
        _Sun("Sun direction", Vector) = (-.8,.238,-.48,0)
        _Size("Earth diameter in degrees", Range(1,6)) = 3.6
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Direction;
                float4 _Sun;
                float _Size;
            CBUFFER_END
            TEXTURE2D(_Earth);
            SAMPLER(sampler_Earth);
            TEXTURE2D(_Stars);
            SAMPLER(sampler_Stars);

            struct Corner
            {
                float3 pos : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Sky
            {
                float4 clipPos : SV_POSITION;
                float3 ray : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Sky Vertex(Corner v)
            {
                Sky o = (Sky)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.clipPos = TransformObjectToHClip(v.pos);
                o.ray = v.pos;
                return o;
            }

            half4 Fragment(Sky i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 ray = normalize(i.ray);
                float2 sky = ray.xy / dot(abs(ray), float3(1,1,1));
                if (ray.z < 0)
                {
                    sky = (1 - abs(sky.yx)) * sign(sky);
                }
                half stars = SAMPLE_TEXTURE2D(_Stars, sampler_Stars, sky * .5 + .5).r;
                float3 sun = normalize(_Sun.xyz);
                float3 earth = normalize(_Direction.xyz);
                float3 up = normalize(cross(earth, sun));
                float3 lit = cross(up, earth);
                float2 disk = float2(dot(ray, lit), dot(ray, up)) / tan(radians(.5 * _Size));
                float2 uv = float2(-.866 * disk.x - .5 * disk.y, .5 * disk.x - .866 * disk.y);
                half3 globe = SAMPLE_TEXTURE2D(_Earth, sampler_Earth, uv * .478 + .5).rgb;
                float radius = length(disk);
                float facing = step(0, dot(ray, earth));
                float face = 1 - smoothstep(.96, 1.01, radius);
                float rim = exp2(-abs(radius - .986) * 32) * saturate(disk.x + .21);
                globe += half3(.063,.21,.38) * rim;
                half3 color = lerp(half3(.77,.85,1) * stars * .66h, globe, face * facing);

                float angle = length(ray - sun);
                float edge = max(.00023, fwidth(angle) * .54);
                float core = 1 - smoothstep(.00465 - edge, .00465 + edge, angle);
                float halo = .000067 / (.000044 + angle * angle);
                float3 axis = normalize(cross(float3(0,1,0), sun));
                float2 glare = float2(dot(ray,axis), dot(ray,cross(sun,axis)));
                float crossRay = min(abs(glare.x), abs(glare.y));
                float diagonal = min(abs(glare.x + glare.y), abs(glare.x - glare.y));
                float streak = exp2(-angle * 34) * (exp2(-crossRay * 884) + .58 * exp2(-diagonal * 815));
                color += half3(1,.96,.91) * (core * 5 + halo + streak * .29);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}