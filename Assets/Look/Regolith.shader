Shader "Dustbound/Regolith"
{
    Properties
    {
        [NoScaleOffset] _Relief("Basin relief", 2D) = "white" {}
        [HideInInspector] _EnableInstancedPerPixelNormal("Ground normals", Float) = 1
        [HideInInspector] [PerRendererData] _NumLayersCount("Layers", Float) = 4
        [HideInInspector] _Control("Weight", 2D) = "red" {}
        [HideInInspector] _Splat0("Dust", 2D) = "grey" {}
        [HideInInspector] _Splat1("Basalt", 2D) = "grey" {}
        [HideInInspector] _Splat2("Ejecta", 2D) = "grey" {}
        [HideInInspector] _Splat3("Track", 2D) = "grey" {}
        [HideInInspector] _Normal0("Dust relief", 2D) = "bump" {}
        [HideInInspector] _Normal1("Basalt relief", 2D) = "bump" {}
        [HideInInspector] _Normal2("Ejecta relief", 2D) = "bump" {}
        [HideInInspector] _Normal3("Track relief", 2D) = "bump" {}
        [HideInInspector] _MainTex("Base", 2D) = "grey" {}
        [HideInInspector] _BaseColor("Tint", Color) = (1,1,1,1)
        [HideInInspector] _TerrainHolesTexture("Holes", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Geometry+1" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "TerrainCompatible"="True" "IgnoreProjector"="False" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SplatmapVert
            #pragma fragment Surface
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #define _NORMALMAP 1
            #define _TERRAIN_INSTANCED_PERPIXEL_NORMAL 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"

            TEXTURE2D(_Relief);
            SAMPLER(sampler_Relief);

            half4 Surface(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.uvMainAndLM.xy;
                float2 cell = (uv * (_Control_TexelSize.zw - 1) + 0.5) * _Control_TexelSize.xy;
                half4 soil = SAMPLE_TEXTURE2D(_Control, sampler_Control, cell);
                half4 map = SAMPLE_TEXTURE2D(_Relief, sampler_Relief, uv);

                half3 dust = half3(.219, .213, .209) * soil.r;
                half3 basalt = half3(.092, .092, .102) * soil.g;
                half3 ejecta = half3(.165, .156, .150) * soil.b;
                half3 track = half3(.285, .272, .255) * soil.a;
                half3 color = dust + basalt + ejecta + track;
                half3 bump = half3(0,0,1);
                float range = distance(input.positionWS, GetCameraPositionWS());

                if (range < 224)
                {
                    float2 bend = (map.gr - 0.5) * float2(.33, .21);
                    float4 first = input.uvSplat01 + float4(bend, -bend.yx);
                    float4 second = input.uvSplat23 + float4(-bend, bend.yx);
                    half3 detail = SAMPLE_TEXTURE2D(_Splat0, sampler_Splat0, first.xy).rgb * soil.r;
                    detail += SAMPLE_TEXTURE2D(_Splat1, sampler_Splat0, first.zw).rgb * soil.g;
                    detail += SAMPLE_TEXTURE2D(_Splat2, sampler_Splat0, second.xy).rgb * soil.b;
                    detail += SAMPLE_TEXTURE2D(_Splat3, sampler_Splat0, second.zw).rgb * soil.a;
                    half fade = 1 - smoothstep(80, 224, range);
                    color = lerp(color, detail, fade);
                    NormalMapMix(first, second, soil, bump);
                    bump = lerp(half3(0,0,1), bump, fade * .89h);
                }

                float2 ledgeUV = input.positionWS.xz / 47.8;
                half3 ledge = UnpackNormal(SAMPLE_TEXTURE2D(_Normal1, sampler_Normal0, ledgeUV));
                bump.xy += ledge.xy * (.18h + .16h * soil.g + .09h * soil.b);
                InputData surface;
                InitializeInputData(input, normalize(bump), surface);
                half3 normal = surface.normalWS;
                Light sun = GetMainLight(surface.shadowCoord, surface.positionWS, half4(1,1,1,1));
                half light = saturate(dot(normal, sun.direction));
                half forward = saturate(dot(surface.viewDirectionWS, sun.direction));
                half opposition = 1 + .21h * forward * forward * forward * forward;
                half distant = smoothstep(55, 152, range);
                half visible = min(map.b, lerp(1, map.a, distant));
                half shadow = min(visible, sun.shadowAttenuation);
                half3 direct = sun.color * (light * opposition * shadow);
                half3 bounce = max(SampleSH(normal), 0);
                half3 tint = lerp(half3(.94, .98, 1.06), half3(1.05, 1.01, .96), map.g);
                half3 stone = color * tint * (.30h + map.r * 1.40h);
                return half4(stone * (direct + bounce), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Terrain/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Terrain/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Terrain/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Terrain/Lit/SceneSelectionPass"
        UsePass "Hidden/Nature/Terrain/Utilities/PICKING"
    }
    Dependency "AddPassShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Add Pass)"
    Dependency "BaseMapShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Base Pass)"
    Dependency "BaseMapGenShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Basemap Gen)"
    Fallback "Universal Render Pipeline/Terrain/Lit"
}