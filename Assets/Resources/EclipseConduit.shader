Shader "NangClicker/Eclipse/Conduit"
{
    Properties
    {
        _Outer("Outer seal", 2D) = "black" {}
        _Runes("Orbit", 2D) = "black" {}
        _Core("Knot", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+12" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Outer); SAMPLER(sampler_Outer);
            TEXTURE2D(_Runes); SAMPLER(sampler_Runes);
            TEXTURE2D(_Core); SAMPLER(sampler_Core);

            struct A { float3 position:POSITION; float4 uv:TEXCOORD0; half4 color:COLOR; };
            struct V
            {
                float4 pos:SV_POSITION;
                float4 uv:TEXCOORD0;
                float4 spin:TEXCOORD1;
                half4 color:COLOR;
            };
            V Vert(A i)
            {
                V o;
                o.pos = TransformObjectToHClip(i.position);
                o.uv = i.uv;
                float s,c;
                sincos(i.uv.z*1.69,s,c);
                o.spin.xy = mul(float2x2(c,-s,s,c),i.uv.xy)*.5+.5;
                o.spin.zw = mul(float2x2(c,s,-s,c),i.uv.xy)*.5+.5;
                o.color = i.color;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p = i.uv.xy;
                float t = i.uv.z;
                half light;
                if (i.uv.w > .5)
                {
                    // A bright knot traces the link, trailed by a thinner filament.
                    float head = p.x - lerp(-1.,1.57,t);
                    light = (exp2(-8.*abs(p.y))+.21*exp2(-5.*p.y*p.y))*(1.-p.x*p.x);
                    light += exp2(-29.*(head*head+p.y*p.y*.34));
                }
                else
                {
                    half outer = SAMPLE_TEXTURE2D(_Outer,sampler_Outer,i.spin.xy).a;
                    half runes = SAMPLE_TEXTURE2D(_Runes,sampler_Runes,i.spin.zw).a;
                    half knot = SAMPLE_TEXTURE2D(_Core,sampler_Core,i.spin.xy).a;
                    float d = length(p);
                    light = outer*1.25+runes*1.38+knot*.8+.14*exp2(-65.*(d-.80)*(d-.80));
                    float2 pin = abs(i.spin.zw-.5);
                    float2 delta = float2(max(pin.x,pin.y)-.43,min(pin.x,pin.y));
                    light += .86*exp2(-1200.*dot(delta,delta));
                }
                return half4(i.color.rgb*light*1.64,i.color.a);
            }
            ENDHLSL
        }
    }
}
