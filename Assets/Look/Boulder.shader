Shader "Dustbound/Boulder"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Stone", 2D) = "white" {}
        [NoScaleOffset] _BumpMap("Surface", 2D) = "bump" {}
        [NoScaleOffset] _Powder("Dust", 2D) = "white" {}
        [NoScaleOffset] _Relief("Basin relief", 2D) = "white" {}
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Boulder"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            TEXTURE2D(_Powder);
            TEXTURE2D(_Relief);
            SAMPLER(sampler_Relief);

            struct Corner
            {
                float3 pos : POSITION;
                half3 normal : NORMAL;
                half4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Pixel
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 tangent : TEXCOORD2;
                float2 uv : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Pixel Vertex(Corner v)
            {
                Pixel o = (Pixel)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(v.pos);
                o.clipPos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.tangent = half4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w);
                o.uv = v.uv;
                return o;
            }

            half4 Fragment(Pixel i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 field = SAMPLE_TEXTURE2D(_Relief, sampler_Relief, i.world.xz / 8192 + .5);
                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half3 small = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, i.uv));
                half3 grit = SAMPLE_TEXTURE2D(_Powder, sampler_BaseMap, i.world.xz * .38).rgb;
                half3 n = normalize(i.normal);
                half3 b = i.tangent.w * cross(n, i.tangent.xyz);
                half3 rock = normalize(n * small.z + small.x * i.tangent.xyz + small.y * b);
                half dust = smoothstep(.53, .97, .68 * n.y + .32 * rock.y + (grit.r - .22) * 1.44);
                color *= lerp(.69, 1.48, field.g);
                color = lerp(color, grit, dust * .67);
                n = normalize(lerp(rock, n, dust * .6));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world), i.world, half4(1,1,1,1));
                half sky = min(sun.shadowAttenuation, .18 + .82 * field.b);
                half3 direct = sun.color * (saturate(dot(n,sun.direction)) * sky);
                half floorLight = smoothstep(-.85, .26, n.y) * .61 + .39;
                half3 bounce = max(SampleSH(n), 0) * floorLight;
                return half4(color * (direct + bounce), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}