Shader "ExcavatorSim/URP Cab Glass"
{
    Properties
    {
        _TransmissionTint ("Glass Transmission Tint", Color) = (0.58, 0.78, 0.72, 1.0)
        _TintStrength ("Tint Strength", Range(0.0, 1.0)) = 0.42
        _Roughness ("Roughness", Range(0.01, 0.25)) = 0.02
        _FresnelF0 ("Fresnel F0", Range(0.02, 0.25)) = 0.14
        _FresnelMax ("Fresnel Grazing Max", Range(0.2, 0.95)) = 0.85
        _FresnelPower ("Fresnel Power", Range(1.5, 6.0)) = 3.0
        _ReflectionIntensity ("Reflection Intensity", Range(0.2, 2.5)) = 1.50
        _SpecularIntensity ("Sun Specular Intensity", Range(0.2, 4.0)) = 2.4
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardAutomotiveGlass"
            Tags { "LightMode" = "UniversalForward" }

            // Opaque-texture physical multiplicative transmission + Fresnel HDRI reflection
            // Cull Off + ZWrite On + front-face normal flip ensures both exterior and interior cab views
            // render all panes (single-sided or thick) cleanly without double-stacking fog.
            Blend One Zero
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _REFLECTION_PROBE_ATLAS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TransmissionTint;
                half _TintStrength;
                half _Roughness;
                half _FresnelF0;
                half _FresnelMax;
                half _FresnelPower;
                half _ReflectionIntensity;
                half _SpecularIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.screenPos = ComputeScreenPos(posInputs.positionCS);
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, FRONT_FACE_TYPE isFrontFace : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                N = IS_FRONT_VFACE(isFrontFace, N, -N);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half NdotV = saturate(dot(N, V));

                // 1. Physical multiplicative transmission through pale-green laminated automotive glass
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                half3 bgColor = SampleSceneColor(screenUV);
                half3 tint = lerp(half3(1.0h, 1.0h, 1.0h), _TransmissionTint.rgb, _TintStrength);
                half3 transmitted = bgColor * tint;

                // 2. Schlick Fresnel for realistic automotive glazing
                half fresnel = lerp(_FresnelF0, _FresnelMax, pow(1.0h - NdotV, _FresnelPower));

                // 3. HDR environment reflection (4K quarry HDRI + baked HDR ReflectionProbe via Forward+ cluster loop)
                float3 R = reflect(-V, N);
                half3 envRefl = GlossyEnvironmentReflection(R, IN.positionWS, _Roughness, 1.0h, screenUV, true) * _ReflectionIntensity;

                // 4. Crisp GGX direct sun specular glint
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + V);
                half NdotL = saturate(dot(N, L));
                half NdotH = saturate(dot(N, H));

                half alphaRough = max(0.012h, _Roughness * _Roughness);
                half a2 = alphaRough * alphaRough;
                half denom = (NdotH * NdotH * (a2 - 1.0h) + 1.0h);
                half D = a2 / (3.14159265h * denom * denom + 1e-5h);
                half3 sunSpec = mainLight.color * (D * 0.14h * _SpecularIntensity * NdotL * (0.30h + 0.70h * fresnel));

                half3 color = lerp(transmitted, envRefl, fresnel) + sunSpec;
                color = MixFog(color, IN.fogFactor);

                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
