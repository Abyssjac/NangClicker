Shader "NangClicker/Eclipse/Glint"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+28" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float3 pos:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            V Vert(A i)
            {
                V o;
                o.pos = TransformObjectToHClip(i.pos);
                o.uv = i.uv*2.-1.;
                o.color = i.color;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float2 p = abs(i.uv);
                float d = max(p.x,p.y)+min(p.x,p.y)*4.;
                float light = exp2(-4.*d)+.4*exp2(-14.*dot(p,p));
                return half4(i.color.rgb*light*2.,i.color.a);
            }
            ENDHLSL
        }
    }
}
