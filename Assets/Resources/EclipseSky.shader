Shader "NangClicker/Eclipse/Sidereal"
{
    Properties
    {
        _Radius ("Dial radius", Float) = 10
        _Aspect ("Dial aspect", Float) = 1
        _Spacing ("Map scale", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Radius, _Spacing, _Aspect;
            CBUFFER_END

            struct Varyings { float4 positionCS:SV_POSITION; float2 board:TEXCOORD0; };
            Varyings Vert(float3 position:POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position);
                o.board = position.xz / _Spacing;
                return o;
            }

            float skyHash(float2 p)
            {
                float3 h = frac(p.xyx * float3(.1031,.1030,.0973));
                h += dot(h, h.yzx + 33.33);
                return frac((h.x + h.y) * h.z);
            }
            float skyNoise(float2 p)
            {
                float2 id = floor(p), s = frac(p);
                s = s*s*(3.-2.*s);
                return lerp(lerp(skyHash(id), skyHash(id + float2(1,0)),s.x),
                            lerp(skyHash(id+float2(0,1)),skyHash(id+1.),s.x),s.y);
            }
            float wisp(float2 p)
            {
                float v = 0;
                float2x2 twist = float2x2(1.70,1.18,-1.18,1.70);
                float amplitude = .5;
                [unroll] for (int i=0;i<4;i++)
                {
                    v += amplitude * skyNoise(p);
                    p = mul(twist,p) + 7.2;
                    amplitude *= .5;
                }
                return v;
            }
            float stars(float2 p, float pixel, float density)
            {
                float2 id = floor(p);
                float seed = skyHash(id);
                float2 d = frac(p) - .20 - .60 * float2(skyHash(id + 91.),skyHash(id + 135.));
                float radius = max(.011, pixel*.56) * (.55 + .92*seed);
                float flicker = .84 + .16*sin(_Time.y * (1.1 + seed) + seed*320.);
                float2 dist = abs(d);
                float spark = max(dist.x,dist.y) + 7.*min(dist.x,dist.y);
                float star = 1.-smoothstep(0.,radius+pixel*.5,length(d));
                star += step(.94,seed)*.59*exp2(-43.*spark);
                return step(1.-density,seed) * (.18 + .85 * seed) * star * flicker;
            }
            float stroke(float dist, float width, float pixel)
            {
                return saturate((width - abs(dist))/pixel+.5) * saturate(2.*width/pixel);
            }
            float3 dial(float2 p, float pixel, float r)
            {
                float t = atan2(p.y,p.x)/TWO_PI;
                float d = r - _Radius;
                float2 arcs = abs(frac(t*float2(6.,12.)+.5)-.5);
                float divisions = abs(frac(180.*t+.5)-.5)*(_Radius*TWO_PI/180.);
                float longTick = step(abs(frac(t*36.+.5)-.5),.04);
                float lines = stroke(d,.019,pixel) + .5*stroke(d-.35,.011,pixel);
                lines += stroke(divisions,.012,pixel) * step(abs(d-.15),.041 + .083*longTick);
                lines += step(.16,arcs.x) * stroke(d-.45,.009,pixel);
                lines *= smoothstep(.025,.049,arcs.y);
                float2 q = float2(arcs.y*_Radius*TWO_PI/12.,d-.16);
                float diamond = q.x + abs(q.y)*.72;
                lines += stroke(diamond-.205,.021,pixel);
                lines += .6*step(.48,arcs.x)*stroke(diamond-.28,.009,pixel);
                float flare = exp2(-10.*diamond)*1.2 + .38*stroke(diamond-.075,.067,pixel);
                float orbit = .6*stroke(d-2.13,.009,pixel) + .25*stroke(d-2.21,.013,pixel);
                float orb = abs(frac(t*6. - _Time.y*.009)-.5) * r*TWO_PI/6.;
                orbit += exp2(-11.*length(float2(d-2.13,orb)));
                return float3(.38,.21,.074)*lines + float3(.11,.39,.54)*(flare+orbit*.47);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p = i.board;
                float pixel = max(.001,max(length(ddx(p)),length(ddy(p))));
                float2 axis = p / float2(1.,_Aspect);
                float r = max(.001,length(axis));
                float2 q = p*.105 + float2(10.,42.) + _Time.y*float2(.0012,.0018);
                float clouds = wisp(q);
                float ribbon = wisp(float2(q.y*2.,q.x)+clouds*2.);
                float3 ink = lerp(float3(.004,.009,.026),float3(.021,.039,.099),clouds);
                ink += lerp(float3(.059,.009,.153),float3(.009,.137,.155),smoothstep(.25,.7,clouds))
                      * smoothstep(.36,.88,ribbon) * smoothstep(.12,.8,clouds);
                ink += float3(.30,.52,.76)*stars(p*1.16,pixel*1.16,.37);
                ink += float3(.75,.60,.36)*stars(p*.53+37.,pixel*.53,.32);
                ink *= .56 + .44*smoothstep(_Radius-1.,_Radius+.5,r);
                ink += float3(.006,.042,.069)*exp2(-1.3*abs(r-_Radius+.4));
                ink += dial(axis,pixel,r);
                return half4(ink,1.);
            }
            ENDHLSL
        }
    }
}

