Shader "ExcavatorSim/URP Live Screen"
{
    Properties
    {
        _BaseMap ("Live RenderTexture", 2D) = "black" {}
        _OverlayMap ("Guide Overlay (RGBA)", 2D) = "black" {}
        _HasOverlay ("Use Overlay", Float) = 0
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _FlipX ("Mirror Flip X", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+2"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "LiveScreen"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite Off
            ZTest LEqual
            Offset -50, -50

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_OverlayMap);
            SAMPLER(sampler_OverlayMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _FlipX;
                float _HasOverlay;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                if (_FlipX > 0.5) uv.x = 1.0 - uv.x;
                half3 col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
                if (_HasOverlay > 0.5)
                {
                    half4 ov = SAMPLE_TEXTURE2D(_OverlayMap, sampler_OverlayMap, IN.uv);
                    col = lerp(col, ov.rgb * 1.15h, ov.a);
                }
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
