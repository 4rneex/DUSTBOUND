Shader "Dustbound/Map"
{
    Properties
    {
        _MainTex("Display",2D)="black"{}
        _Relief("Terrain",2D)="black"{}
        _Flow("Direction",2D)="black"{}
        _Routes("Paths",2D)="black"{}
        _Labels("Labels",2D)="black"{}
        _Sector("Sector",Vector)=(0,0,3200,0)
        _Pose("Pose",Vector)=(0,0,0,1)
        _Port("Dock",Vector)=(0,0,0,1)
        _Next("Route point",Vector)=(0,0,0,0)
        _Choice("Tier and label",Vector)=(0,0,0,0)
        _Test("Depth",Float)=4
        _Write("Write",Float)=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Cull Off
            ZWrite [_Write]
            ZTest [_Test]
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
            TEXTURE2D(_Relief);
            TEXTURE2D(_Routes);
            TEXTURE2D(_Labels);
            TEXTURE2D(_Flow);
            SAMPLER(sampler_MainTex);
            SAMPLER(sampler_Relief);
            SAMPLER(sampler_Routes);
            SAMPLER(sampler_Labels);
            SAMPLER(sampler_Flow);

            CBUFFER_START(UnityPerMaterial)
                float4 _Pose, _Port, _Next, _Sector, _Choice;
                float _Test, _Write;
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

            float2 Project(float2 p, float2 up)
            {
                return float2(dot(p,float2(up.y,-up.x)),dot(p,up));
            }

            float2 Edge(float2 origin, float2 goal)
            {
                float2 ray = goal-origin;
                float2 limit = (float2(519,207)-origin*sign(ray))/max(abs(ray),.001);
                return origin + ray*min(1,min(limit.x,limit.y));
            }

            half3 Stroke(half3 col, float d, half3 ink)
            {
                col = lerp(col,half3(.002,.009,.014),1-smoothstep(4,7,d));
                return lerp(col,ink,1-smoothstep(-1.5,1.5,d));
            }

            half3 Chevrons(half3 col, float2 uv, float across, float scale, bool overview)
            {
                float id = abs(_Next.z)-1;
                float2 tile = float2(fmod(id,6),floor(id/6));
                float2 at = (tile+uv)/float2(6,8);
                float2 code = SAMPLE_TEXTURE2D_LOD(_Flow,sampler_Flow,at,0).rg;
                float along = dot(code,float2(16320,63.75))-100;
                float spacing = overview ? 98*scale : 78;
                float phase = (frac(along/spacing)-.5)*spacing/scale*sign(_Next.z);
                float width = min(17,117/scale);
                float shape = max(across-width,abs(phase+across*.81-6)-5.3);
                shape = max(shape,across*scale-149);
                return Stroke(col,shape,half3(.94,1,1));
            }

            half3 Pad(half3 col, float2 world, float scale)
            {
                float2 axis = normalize(_Port.zw+float2(0,.00001));
                float2 local = Project(world-_Port.xy,axis);
                float2 p = abs(local);
                float2 grid = abs(frac(local/5+.5)-.5)*5/scale;
                float lines = 1-smoothstep(.6,2,min(grid.x,grid.y));
                col = lerp(half3(.006,.021,.029),half3(.014,.054,.072),lines);
                if (local.y>7 && p.x<3.72)
                {
                    col += half3(.002,.021,.021);
                }
                float rim = max(p.x-3.72,p.y-7)/scale;
                half3 rail = half3(.07,.87,.92);
                if (_Next.w == 1)
                {
                    rail = half3(.17,1,.41);
                }
                col = lerp(col,rail*.09,1-smoothstep(-2,1,rim));
                float dash = max(p.x/scale-2.8,abs(frac(p.y/2.5)*2-1)*12-7);
                dash = max(dash,(p.y-7)/scale);
                col = Stroke(col,dash,half3(.67,.92,1));
                float tick = max(abs(p.x-3.72)-.92,p.y)/scale-3;
                float mark = min(tick,abs(rim)-3.4);
                if (p.x>2.2 && p.y>5.5)
                {
                    mark -= 2;
                }
                return Stroke(col,mark,rail);
            }

            half3 Rover(half3 col, float2 p, float scale, bool parking)
            {
                float arrow = max(abs(p.x)*1.75+p.y*.63-17,-p.y-19+abs(p.x)*.42);
                if (parking)
                {
                    float size = max(28,1.94/scale);
                    float2 q = p/size;
                    float body = max(abs(q.x)-1,-q.y-1.48);
                    arrow = max(body,q.y+.83*abs(q.x)-1.62)*size;
                    col = Stroke(col,arrow,half3(.92,1,1));
                    float nose = max(abs(q.x)-.68,abs(q.y+abs(q.x)*.81-.85)-.18);
                    return lerp(col,half3(.005,.04,.05),1-smoothstep(-1,2,nose*size));
                }
                return Stroke(col,arrow,half3(.88,1,1));
            }

            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 px = i.uv * float2(1200,820);
                half3 col = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                float2 label = (px-float2(22,25))/float2(680,136);
                if (_Next.z!=0 && all(label>0) && all(label<1))
                {
                    float2 at = (float2(_Choice.y, 14-_Choice.z) + label)/float2(6,15);
                    col = SAMPLE_TEXTURE2D(_Labels,sampler_Labels,at).rgb;
                }

                float2 offset = px-float2(600,464);
                if (all(abs(offset)<float2(570,258)))
                {
                    float2 up = normalize(_Pose.zw+float2(0,.00001));
                    float2 right = float2(up.y,-up.x);
                    bool active = _Next.z!=0;
                    bool overview = _Choice.w>0;
                    float range = length(_Port.xy-_Pose.xy);
                    bool parking = active && !overview && range<23;
                    float scale = .94;
                    float2 origin = float2(0,-123);
                    if (active && !overview)
                    {
                        scale = lerp(.063,.94,smoothstep(8,90,range));
                        origin.y *= smoothstep(4,36,range);
                    }
                    float2 local = offset-origin;
                    float2 world = _Pose.xy + (local.x*right + local.y*up)*scale;
                    float2 target = origin + Project(_Port.xy-_Pose.xy,up)/scale;
                    if (overview && active)
                    {
                        float2 edge = abs(_Pose.xy-_Sector.xy);
                        scale = max(_Sector.z/414,max(edge.x/532,edge.y/226));
                        world = _Sector.xy+offset*scale;
                        target = (_Port.xy-_Sector.xy)/scale;
                    }
                    float2 uv = (world-_Sector.xy)/_Sector.z+.5;
                    col = SAMPLE_TEXTURE2D(_Relief,sampler_Relief,world/8192+.5).rgb;
                    float outside = max(abs(world.x),abs(world.y));
                    col = lerp(col,half3(.006,.021,.029),smoothstep(3920,4096,outside));
                    float3 gap = (1-SAMPLE_TEXTURE2D(_Routes,sampler_Routes,uv).rgb)*159.375/scale;
                    if (active && !parking && all(uv>0) && all(uv<1))
                    {
                        float3 ink = 1-smoothstep(3,6,gap);
                        if (_Choice.w>0)
                        {
                            col = lerp(col,half3(.09,.71,.42),ink.r*.47);
                            col = lerp(col,half3(1,.56,.11),ink.g*.47);
                            col = lerp(col,half3(1,.14,.08),ink.b*.47);
                        }
                        float proximity = gap.r;
                        half3 color = half3(.12,.95,.50);
                        if (_Choice.x==1)
                        {
                            proximity = gap.g;
                            color = half3(1,.64,.12);
                        }
                        if (_Choice.x==2)
                        {
                            proximity = gap.b;
                            color = half3(1,.16,.075);
                        }
                        col *= .32+.68*smoothstep(7,11,proximity);
                        col = lerp(col,color,1-smoothstep(4,7,proximity));
                        float avoid = length(world-_Pose.xy)/scale;
                        float opacity = smoothstep(25,42,avoid);
                        col = lerp(col,Chevrons(col,uv,proximity,scale,overview),opacity);
                    }
                    if (parking)
                    {
                        col = Pad(col,world,scale);
                    }
                    else if (active)
                    {
                        float2 mark = target;
                        bool visible = overview || all(abs(target)<float2(570,258));
                        if (!overview && range<=220 && any(abs(target)>float2(519,207)))
                        {
                            mark = Edge(origin,target);
                            visible = true;
                        }
                        if (visible)
                        {
                            float2 d = abs(offset-mark);
                            float diamond = d.x+d.y;
                            col = lerp(col,half3(.005,.05,.06),1-smoothstep(45,50,diamond));
                            col = Stroke(col,abs(diamond-35)-6,half3(.01,1,.83));
                            col = lerp(col,half3(.83,1,.98),1-smoothstep(8,12,length(d)));
                        }
                        float2 stepTo = Project(_Next.xy-_Pose.xy,up)/scale;
                        float2 next = origin+stepTo;
                        bool offMap = any(abs(next)>float2(534,222));
                        if (!overview && (offMap || _Next.w == 2) && length(stepTo)>1)
                        {
                            float2 dir = normalize(stepTo);
                            float2 pin = Edge(origin,origin+dir*max(75,length(stepTo)));
                            if (!visible || length(pin-mark)>68)
                            {
                                float2 q = Project(offset-pin,dir);
                                float tip = max(abs(q.x)-29,abs(q.y+abs(q.x)*.73-10)-7);
                                col = Stroke(col,tip,half3(1,.82,.39));
                            }
                        }
                    }
                    float2 p = Project((world-_Pose.xy)/scale,up);
                    col = Rover(col,p,scale,parking);
                }
                return half4(col*1.25,1);
            }
            ENDHLSL
        }
    }
}

