Shader "NangClicker/Turret Toon"
{
    Properties
    {
        _BaseColor ("Body",Color)=(1,1,1,1)
        _Glow ("Core light",Float)=0
        _OutlineColor ("Ink",Color)=(0.055,0.09,0.15,1)
        _OutlineWidth ("Ink width in pixels",Range(0,3))=1.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor, _OutlineColor;
        float _OutlineWidth, _Glow;
        CBUFFER_END
        struct Vertex { float3 positionOS:POSITION; float3 normal:NORMAL; };
        struct Data { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float3 view:TEXCOORD1; };
        Data MainVertex(Vertex v)
        {
            Data o;
            float3 world=TransformObjectToWorld(v.positionOS);
            o.pos=TransformWorldToHClip(world);
            o.normal=TransformObjectToWorldNormal(v.normal);
            o.view=GetWorldSpaceViewDir(world);
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "Body"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex MainVertex
            #pragma fragment Shade
            half4 Shade(Data i):SV_Target
            {
                half3 n=normalize(i.normal);
                half light=dot(n,normalize(float3(-0.45,0.85,-0.36)));
                half level=0.43+0.28*smoothstep(-0.18,-0.12,light)+0.34*smoothstep(0.52,0.59,light);
                half rim=0.14*pow(saturate(1-dot(n,normalize(i.view))),3);
                return half4(_BaseColor.rgb*(level+_Glow)+rim,1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Ink"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Outline
            #pragma fragment Ink
            Data Outline(Vertex v)
            {
                Data o=MainVertex(v);
                // Radial extrusion keeps adjacent faces joined at hard edges.
                float4 center=TransformObjectToHClip(float3(0,0,0));
                float2 delta=(o.pos.xy/o.pos.w-center.xy/center.w)*_ScaledScreenParams.xy;
                o.pos.xy+=delta/max(0.001,length(delta))*2*_OutlineWidth*o.pos.w/_ScaledScreenParams.xy;
                return o;
            }
            half4 Ink(Data i):SV_Target { return _OutlineColor; }
            ENDHLSL
        }
    }
}
