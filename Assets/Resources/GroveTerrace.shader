Shader "NangClicker/Grove/Terrace"
{
    Properties
    {
        [PerRendererData] _Tile ("Lane axis, range, role", Vector) = (0,0,0,0)
        [PerRendererData] _Approach ("Incoming road segments", Vector) = (0,0,0,0)
        [PerRendererData] _Signal ("Wave, warning, flash, seed", Vector) = (0,0,0,0)
        _Origin ("Core x,z and inverse spacing", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GroveCanopy.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Tile, _Approach, _Signal, _Origin;
            CBUFFER_END

            struct Attributes { float3 position:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float2 world:TEXCOORD2;
            };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.position);
                o.positionCS = TransformWorldToHClip(world);
                o.uv = input.uv;
                o.normal = input.normal;
                o.world = world.xz;
                return o;
            }
            float stroke(float dist,float width,float aa)
            {
                return saturate((width-abs(dist))/aa+.5) * saturate(2.*width/aa);
            }
            float tuft(float2 p, float aa)
            {
                p.x -= p.y*.3;
                return (1.-smoothstep(.09,.09+aa,abs(p.x)*1.6+abs(p.y)*.55));
            }
            float3 meadow(float2 p, float2 pos, float radius, float aa, float grain)
            {
                float tone = groveNoise(pos*.48)*.58+grain*.42;
                float3 surface = lerp(float3(.083,.241,.088),float3(.349,.517,.132),tone);
                surface *= 1.0 - .18*smoothstep(.82,1.,radius);
                float2 b = (p - float2(.42,.32))*float2(step(.5,_Signal.w)*2.-1.,1.);
                float sprig = tuft(b,aa)+tuft((b-float2(-.144,-.035))*float2(-1.,1.3),aa);
                surface += step(.63,grain)*float3(.024,.035,.005);
                surface += sprig*step(.59,_Signal.w)*float3(.139,.162,.033);
                return surface;
            }
            float segment(float2 p, float2 axis)
            {
                return length(p-axis*max(0.,dot(p,axis)));
            }
            float3 path(float2 p, float aa, float grain)
            {
                float toward = dot(p,_Tile.xy);
                float across = abs(dot(p,float2(-_Tile.y,_Tile.x)));
                float road = min(segment(p,_Tile.xy),min(segment(p,_Approach.xy),segment(p,_Approach.zw)));
                float beat = pow(saturate(.5+.5*cos((_Tile.z-toward*.56)*1.56+_Time.y*2.45)),4.);
                float rails = stroke(road-.49,.035,aa);
                float arrow = stroke(toward-.12+across*.78,.066,aa)*saturate((.26-across)/aa+.5);
                float field = 1.-smoothstep(.41,.62,road);
                float3 surface = lerp(float3(.215,.173,.101),float3(.395,.272,.146),field);
                surface *= .84+.26*grain;
                surface *= 1.-.40*stroke(road-.49,.092,aa);
                surface += float3(.85,.52,.139)*(.34+.48*_Signal.y)*rails;
                surface += float3(1.,.73,.32)*(.34+.52*_Signal.y+.53*_Signal.y*beat)*arrow;
                return surface+float3(.15,.07,.013)*beat*field*_Signal.y;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p = i.uv*2.-1.;
                float aa = max(.001,max(length(ddx(p)),length(ddy(p))));
                float2 q = abs(p);
                float radius = max(q.y,dot(q,float2(.8660254,.5)))*1.1547;
                float elevation = abs(_Signal.x);
                float crest = smoothstep(.025,.46,elevation);
                float glow = max(_Signal.z*.68,crest);
                float3 energy = lerp(float3(.12,.88,1.25),float3(.58,.23,1.13),step(_Signal.x,-.02));
                if(i.normal.y < .5)
                {
                    float depth = i.uv.y;
                    float fade = saturate(1.-depth*.95);
                    float3 edge = float3(.097,.106,.068)*(.44+fade*.69+i.normal.x*.25);
                    edge += float3(.039,.081,.027)*(1.-smoothstep(.10,.18,depth));
                    edge += energy * fade * (.11*glow+.62*crest*stroke(depth-.106,.027,aa*.61));
                    return half4(edge,1.);
                }
                float grain = groveNoise(i.world*4.6);
                float3 face;
                if (_Tile.w < .5)
                {
                    face = meadow(p,i.world,radius,aa,grain);
                }
                else if (_Tile.w < 1.5)
                {
                    float moss = smoothstep(.35,.84,grain + .37*radius-.25);
                    face = lerp(float3(.301,.337,.249),float3(.130,.217,.081),moss);
                    float d = q.x+q.y;
                    face *= 1.-.35*stroke(radius-.798,.042,aa);
                    face += float3(.316,.181,.072)*stroke(d-.24,.046,aa);
                    face += float3(.17,.196,.128)*stroke(radius-.718,.021,aa);
                }
                else if (_Tile.w > 4.5)
                {
                    float ripple = groveNoise(i.world*2.1+_Time.y*float2(.19,.08));
                    float shimmer = stroke(ripple-.62,.043,aa*.42);
                    face = lerp(float3(.018,.104,.174),float3(.032,.42,.443),grain*.4+.55*ripple);
                    face += float3(.09,.26,.23)*shimmer*.64;
                    face += float3(.04,.21,.18)*stroke(radius-.89,.04,aa);
                }
                else if (_Tile.w < 2.5)
                    face = path(p,aa,grain);
                else
                {
                    float core = step(3.5,_Tile.w);
                    float3 rim = lerp(float3(.46,.35,.61),float3(.99,.53,.14),core);
                    face = float3(.096,.071,.11)+rim*(.058+.12*max(core,_Signal.y));
                    face += rim*(.5+.5*max(core,_Signal.y))*stroke(length(p)-.67,.028,aa);
                }
                face *= (.91+.13*_Signal.w+.038*p.y)*groveSun(i.world);
                face += (.043+.03*p.y-.01*p.x)*stroke(radius-.91,.027,aa);
                face *= 1.-.28*smoothstep(.94,1.016,radius);
                face = lerp(face,float3(.055,.064,.092),.58*glow);
                face += energy*(.22*glow+.17*crest+(.9*glow+.45*crest)*stroke(radius-.88,.039,aa));
                return half4(face,1.);
            }
            ENDHLSL
        }
    }
}