Shader "NangClicker/Magic Circle Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite", 2D) = "white" {}
        [HDR] _Tint("Tint", Color) = (1,1,1,1)
        _Opacity("Opacity", Range(0,1)) = 1
        _Emission("Emission", Float) = 1
        [Toggle(_INVERT_LUMINANCE)] _UseWhiteBackground("Dark Lines on White", Float) = 0
        [PerRendererData] _LayerTint("Layer Tint", Color) = (1,1,1,1)
        [PerRendererData] _LayerOpacity("Layer Opacity", Float) = 1
        [PerRendererData] _LayerEmission("Layer Emission", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+25" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _INVERT_LUMINANCE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint, _LayerTint;
                half _Opacity, _Emission, _LayerOpacity, _LayerEmission;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 sprite = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half coverage = sprite.a;
                #if defined(_INVERT_LUMINANCE)
                    coverage *= saturate(1 - dot(sprite.rgb, half3(0.2126h, 0.7152h, 0.0722h)));
                #endif
                half4 tint = input.color * _Tint * _LayerTint;
                half alpha = saturate(coverage * tint.a * _Opacity * _LayerOpacity);
                half3 hdr = tint.rgb * max(0, _Emission * _LayerEmission);
                return half4(hdr, alpha);
            }
            ENDHLSL
        }
    }
}
