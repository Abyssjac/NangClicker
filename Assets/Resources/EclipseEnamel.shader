Shader "NangClicker/Eclipse/Enamel"
{
    Properties
    {
        [PerRendererData] _Tile ("Lane axis, range, role", Vector) = (0,0,0,0)
        [PerRendererData] _Signal ("Wave, warning, flash, seed", Vector) = (0,0,0,0)
        _Origin ("Core x,z + inverse spacing", Vector) = (0,0,1,0)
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

            CBUFFER_START(UnityPerMaterial)
                float4 _Tile, _Signal, _Origin;
            CBUFFER_END

            struct Attributes { float3 position:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float2 map:TEXCOORD2;
            };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(input.position);
                o.positionCS = TransformWorldToHClip(world);
                o.uv = input.uv;
                o.normal = input.normal;
                o.map = (world.xz - _Origin.xy) * _Origin.z;
                return o;
            }
            float stroke(float dist,float width,float aa)
            {
                return saturate((width - abs(dist))/aa+.5) * saturate(2.*width/aa);
            }
            float3 enamel(float2 p, float2 map, float radius, float aa)
            {
                // The engraved azimuth circles are continuous across neighbouring columns.
                float r = length(map);
                float radiusMark = abs(frac((r+.25)/3.)-.5)*3.;
                float orbit = stroke(radiusMark,.015,aa*.57);
                float3 surface = lerp(float3(.025,.066,.123),float3(.037,.13,.167),
                                    saturate(.8-r*.058+.17*sin(map.x*.47+map.y*.64)));
                surface += orbit*float3(.026,.050,.052);
                float socket = abs(p.x)+abs(p.y);
                surface += float3(.05,.096,.115)*stroke(socket-.092,.027,aa);
                return surface;
            }
            float3 lane(float2 p, float aa)
            {
                float across = abs(dot(p,float2(-_Tile.y,_Tile.x)));
                float toward = dot(p,_Tile.xy);
                float beat = pow(saturate(.5+.5*cos((_Tile.z - toward*.56)*1.56+_Time.y*2.45)),4.);
                float rails = stroke(across-.44,.021,aa);
                float arrow = stroke(toward-.13+across*.78,.050,aa)*saturate((.23-across)/aa+.5);
                float middle = 1.-smoothstep(.40,.52,across);
                float3 gold = float3(.95,.49,.15);
                float3 surface = lerp(float3(.102,.065,.064),float3(.178,.107,.067),middle);
                surface += gold*(.17+.6*_Signal.y)*rails;
                surface += gold*(.29+.56*_Signal.y+.54*_Signal.y*beat)*arrow;
                surface += gold*beat*middle*_Signal.y*.089;
                return surface;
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
                float wall = step(.5,_Tile.w)*(1.-step(1.5,_Tile.w));
                if (i.normal.y < .5)
                {
                    float depth = i.uv.y;
                    float fade = saturate(1.-depth*.95);
                    float3 edge = float3(.018,.038,.080)*(.44+fade*.69+i.normal.x*.25);
                    edge += float3(.30,.16,.067)*wall*stroke(depth-.133,.021,aa*.60);
                    edge += energy * fade * (.11*glow+.62*crest*stroke(depth-.106,.027,aa*.61));
                    return half4(edge,1.);
                }

                float3 face;
                float3 rim = float3(.063,.124,.156);
                if (_Tile.w < .5)
                    face = enamel(p,i.map,radius,aa);
                else if (wall > .5)
                {
                    face = float3(.034,.040,.084);
                    rim = float3(.243,.146,.069);
                    float diamond = q.x + q.y;
                    face += rim*(.46*stroke(radius-.734,.017,aa) + .43*stroke(diamond-.17,.030,aa));
                    face += rim*.62*stroke(diamond,.053,aa);
                }
                else if (_Tile.w < 2.5)
                {
                    face = lane(p,aa);
                    rim = float3(.236,.144,.077);
                }
                else
                {
                    float core = step(3.5,_Tile.w);
                    rim = lerp(float3(.32,.21,.51),float3(.99,.53,.14),core);
                    float r = length(p);
                    face = float3(.04,.03,.08)+rim*(.058+.12*max(core,_Signal.y));
                    face += rim*(.5+.5*max(core,_Signal.y))*stroke(r-.67,.028,aa);
                }

                // A narrow light-facing bevel with ambient occlusion in the seams.
                face *= .92+.15*_Signal.w+.04*p.y;
                face *= 1.-.32*smoothstep(.78,1.,radius);
                face += rim*(.68+.28*p.y-.14*p.x)*stroke(radius-.898,.024,aa);
                face *= 1.-.68*smoothstep(.94,1.016,radius);
                face += energy*(.22*glow+.17*crest+(.9*glow+.45*crest)*stroke(radius-.88,.039,aa));
                return half4(face,1.);
            }
            ENDHLSL
        }
    }
}
