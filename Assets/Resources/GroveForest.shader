Shader "NangClicker/Grove/Forest"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "GroveCanopy.hlsl"
            struct Attributes { float3 pos:POSITION; half4 tint:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float3 local:TEXCOORD1; half3 color:COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float wind = .045*sin(_Time.y*1.45+v.pos.x*.85+v.pos.z*.55)*(1.-v.tint.a);
                v.pos.x += wind;
                v.pos.z -= wind*.31;
                o.world = TransformObjectToWorld(v.pos);
                o.positionCS = TransformWorldToHClip(o.world);
                o.local = v.pos;
                o.color = SRGBToLinear(v.tint.rgb);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p = i.world.xz;
                float mottling = groveSeed(floor(p*7.));
                float3 c = i.color*groveSun(p)*(.92+.13*mottling);
                c *= lerp(float3(.52,.69,.71),1.,smoothstep(-.68,1.03,i.local.y));
                float fog = smoothstep(.9,1.54,max(abs(i.local.x)/14.,abs(i.local.z)/12.));
                c = lerp(c,float3(.015,.063,.064),fog*.67);
                return half4(c,1.);
            }
            ENDHLSL
        }
    }
}
