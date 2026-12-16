Shader "Dustbound/Town"
{
    Properties
    {
        _Print ("Markings", 2D) = "white" {}
        _Coat ("Enamel", 2D) = "white" {}
        _Steel ("Plate", 2D) = "white" {}
        _Foil ("Foil", 2D) = "white" {}
        _Cells ("Cells", 2D) = "white" {}
        _Deck ("Deck", 2D) = "white" {}
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Town"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Print); SAMPLER(sampler_Print);
            TEXTURE2D(_Coat); SAMPLER(sampler_Coat);
            TEXTURE2D(_Steel);
            TEXTURE2D(_Foil);
            TEXTURE2D(_Cells);
            TEXTURE2D(_Deck);

            struct Corner
            {
                float3 pos : POSITION;
                half3 normal : NORMAL;
                half4 tangent : TANGENT;
                half4 paint : COLOR;
                float2 uv : TEXCOORD0;
                half4 metal : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Pixel
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 tangent : TEXCOORD2;
                float2 uv : TEXCOORD3;
                half4 paint : COLOR;
                half4 metal : TEXCOORD4;
                half4 fogLight : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Pixel Vertex(Corner v)
            {
                Pixel o = (Pixel)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(v.pos);
                o.clipPos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.tangent = half4(TransformObjectToWorldDir(v.tangent.xyz), v.tangent.w);
                o.uv = v.uv;
                o.metal = v.metal;
                o.paint = half4(SRGBToLinear(v.paint.rgb), v.paint.a);
                o.fogLight = half4(ComputeFogFactor(o.clipPos.z), VertexLighting(o.world, o.normal));
                return o;
            }

            half4 Fragment(Pixel i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normal);
                half3 b = i.tangent.w * cross(n, i.tangent.xyz);
                half3 color = i.paint.rgb;
                int kind = (int)round(i.metal.z * 255.0);
                float2 uv = i.uv;
                float2 tile = uv;
                if (kind == 1)
                {
                    color = SAMPLE_TEXTURE2D(_Print, sampler_Print, uv).rgb;
                    tile = uv * 16;
                }
                else if (kind == 2)
                {
                    color = SAMPLE_TEXTURE2D(_Cells, sampler_Coat, uv).rgb;
                }
                else if (kind == 3)
                {
                    color = SAMPLE_TEXTURE2D(_Deck, sampler_Coat, uv).rgb * lerp(1, color, .79);
                }
                half4 coat;
                if (kind == 4)
                {
                    coat = SAMPLE_TEXTURE2D(_Foil, sampler_Coat, tile);
                }
                else if (i.metal.w > .5)
                {
                    coat = SAMPLE_TEXTURE2D(_Steel, sampler_Coat, tile);
                }
                else
                {
                    coat = SAMPLE_TEXTURE2D(_Coat, sampler_Coat, tile);
                }
                half2 bump = (coat.rg * 2 - 1) * .75;
                half rough = i.metal.x;
                if (i.metal.y == 0)
                {
                    n = normalize(n + bump.x * i.tangent.xyz + bump.y * b);
                    rough = clamp(rough * coat.a * 1.65, .12, .95);
                    color *= lerp(1, coat.b, kind == 1 ? .35 : 1);
                }

                InputData input = (InputData)0;
                input.positionWS = i.world;
                input.positionCS = i.clipPos;
                input.normalWS = n;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                input.shadowCoord = TransformWorldToShadowCoord(i.world);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clipPos);
                input.vertexLighting = i.fogLight.yzw;
                input.bakedGI = SampleSH(n);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = color;
                surface.metallic = i.paint.a;
                surface.smoothness = 1 - rough;
                surface.occlusion = 1;
                surface.normalTS = half3(0,0,1);
                surface.emission = color * i.metal.y * 4.05;
                surface.alpha = 1;
                half4 finalColor = UniversalFragmentPBR(input, surface);
                finalColor.rgb = MixFog(finalColor.rgb, i.fogLight.x);
                return finalColor;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
