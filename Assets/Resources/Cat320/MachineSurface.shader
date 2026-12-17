Shader "DiggerPC/Machine Surface"
{
    Properties
    {
        _BaseMap ("Reference grey", 2D) = "white" {}
        _Detail ("Fine aggregate (sRGB)", 2D) = "white" {}
        _BakedColor ("Source paint / wear (sRGB)", 2D) = "white" {}
        [Normal] _BakedNormal ("Source bevel & surface normals", 2D) = "bump" {}
        _BakedSurface ("Source metallic / roughness / occlusion", 2D) = "white" {}
        [HideInInspector] _PbrAtlas ("Use dedicated wear atlas", Float) = 0
        [HideInInspector] _TrackShoe ("Track steel finish", Float) = 0
        [HideInInspector] _ShoeSeed ("Non-instanced shoe seed", Float) = 0
        _BaseColor ("Multiplier (linear)", Color) = (1,1,1,1)
        _Soil ("Yard surface", Range(0,1)) = 0
        _Wear ("Surface patina", Range(0,1)) = 0.72
        _Cutoff ("Depth alpha", Range(0,1)) = .5
        [HideInInspector] _Cull ("Cull", Float)=2
        [HideInInspector] _AlphaClip ("Clip", Float)=0
        [HideInInspector] _Smoothness ("Smoothness", Float)=.5
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Name "WorkingSteel"
            Tags {"LightMode"="UniversalForward"}
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_Detail);
            SAMPLER(sampler_Detail);
            TEXTURE2D(_BakedColor); SAMPLER(sampler_BakedColor);
            TEXTURE2D(_BakedNormal); SAMPLER(sampler_BakedNormal);
            TEXTURE2D(_BakedSurface); SAMPLER(sampler_BakedSurface);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Soil;
            float _Wear;
            float _PbrAtlas;
            float _TrackShoe;
            float _ShoeSeed;
            CBUFFER_END
            struct A {
                float3 p:POSITION; float3 n:NORMAL; float4 color:COLOR; float2 uv:TEXCOORD0; float2 surface:TEXCOORD1; float4 tangent:TANGENT;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct V {
                float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float3 local:TEXCOORD2;
                float4 color:TEXCOORD3; float2 surface:TEXCOORD4; half fog:TEXCOORD5; half3 vertexSH:TEXCOORD6;
                float2 uv:TEXCOORD7; half4 tangentWS:TEXCOORD8; nointerpolation half shoeSeed:TEXCOORD9;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            V Vert(A i) {
                V o=(V)0;UNITY_SETUP_INSTANCE_ID(i);UNITY_TRANSFER_INSTANCE_ID(i,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs a=GetVertexPositionInputs(i.p);
                o.positionCS=a.positionCS;o.world=a.positionWS;o.normal=TransformObjectToWorldNormal(i.n);o.local=i.p;
                o.color=i.color;o.surface=i.surface;o.fog=ComputeFogFactor(o.positionCS.z);
                o.uv=i.uv;
                float shoe=_ShoeSeed;
                #if defined(UNITY_INSTANCING_ENABLED)
                    // Instance index follows the physical plate, not a point on the ground.
                    shoe=float(unity_InstanceID)+1.0;
                #endif
                o.shoeSeed=frac(shoe*.61803399);
                o.tangentWS=half4(TransformObjectToWorldDir(i.tangent.xyz,false),i.tangent.w*GetOddNegativeScale());
                OUTPUT_SH(o.normal,o.vertexSH);
                return o;
            }
            half4 Frag(V i):SV_Target {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 nw=NormalizeNormalPerPixel(i.normal);
                SurfaceData s=(SurfaceData)0;
                s.alpha=1;
                s.normalTS=half3(0,0,1);
                UNITY_BRANCH
                if (_PbrAtlas>.5)
                {
                    s.albedo=SAMPLE_TEXTURE2D(_BakedColor,sampler_BakedColor,i.uv).rgb;
                    half3 material=SAMPLE_TEXTURE2D(_BakedSurface,sampler_BakedSurface,i.uv).rgb;
                    s.metallic=material.r;
                    s.smoothness=1-material.g;
                    s.occlusion=lerp(.34,1,material.b);
                    UNITY_BRANCH
                    if (_TrackShoe>.5)
                    {
                        // Only the source friction-rail material has a polished contact band.
                        half rail=1-smoothstep(.38,.52,i.surface.x);
                        float2 dirtUV=i.local.xz*float2(3.7,8.8)+float2(i.shoeSeed*7.31,i.shoeSeed*3.83);
                        half grit=dot(SAMPLE_TEXTURE2D(_Detail,sampler_Detail,dirtUV).rgb,half3(.25,.51,.24));
                        half dust=smoothstep(.26,.76,grit*2.1+i.shoeSeed*.26)*(1-rail*.88);
                        s.albedo=lerp(s.albedo*lerp(.82,1.03,i.shoeSeed),half3(.114,.086,.055),dust*.51);
                        s.metallic=lerp(material.r*lerp(.76,.31,dust),max(.44,material.r*.86),rail);
                        s.smoothness=1-lerp(lerp(.73,.95,saturate(material.g*.58+dust*.42)),
                                            lerp(.48,.67,material.g),rail);
                    }
                    float3 tangent=i.tangentWS.xyz-nw*dot(nw,i.tangentWS.xyz);
                    float tangentLengthSq=dot(tangent,tangent);
                    if (tangentLengthSq>.001)
                    {
                        tangent*=rsqrt(tangentLengthSq);
                        float3 bitangent=cross(nw,tangent)*i.tangentWS.w;
                        s.normalTS=UnpackNormalScale(SAMPLE_TEXTURE2D(_BakedNormal,sampler_BakedNormal,i.uv),lerp(1,.30,_TrackShoe));
                        nw=NormalizeNormalPerPixel(tangent*s.normalTS.x+bitangent*s.normalTS.y+nw*s.normalTS.z);
                    }
                }
                else
                {
                    float3 p=i.local;
                    half3 n=abs(TransformWorldToObjectDir(nw));
                    n=max(n*n*n,half3(.002,.002,.002));n/=n.x+n.y+n.z;
                    float3 fine=p*1.28;float3 broad=p*.188;
                    half3 d=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,fine.zy).rgb*n.x+
                        SAMPLE_TEXTURE2D(_Detail,sampler_Detail,fine.xz).rgb*n.y+
                        SAMPLE_TEXTURE2D(_Detail,sampler_Detail,fine.xy).rgb*n.z;
                    half3 df=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,broad.xz+half2(.38,.27)).rgb;
                    half grit=saturate(dot(d,half3(.25,.51,.24))*3.12);
                    half patina=i.color.a*_Wear;
                    half3 source=SRGBToLinear(saturate(i.color.rgb))*_BaseColor.rgb;
                    half3 layer=lerp(source,source*lerp(.63,1.14,grit),patina);
                    half soilMix=smoothstep(.18,.82,dot(df,half3(.31,.56,.13)));
                    half3 terrain=lerp(d*.69,d*1.21,soilMix)*half3(1.05,1.01,.91);
                    s.albedo=lerp(layer,terrain,_Soil);s.alpha=1;
                    s.metallic=lerp(i.surface.y,0,_Soil);
                    s.smoothness=lerp(saturate(1-i.surface.x+patina*(grit-.5)*.17),.23,_Soil);
                    s.normalTS=half3(0,0,1);s.occlusion=lerp(1,lerp(.76,1,grit),patina);
                }
                InputData id=(InputData)0;
                id.positionWS=i.world; id.positionCS=i.positionCS;id.normalWS=nw;id.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    id.shadowCoord=ComputeScreenPos(TransformWorldToHClip(i.world));
                #else
                    id.shadowCoord=TransformWorldToShadowCoord(i.world);
                #endif
                id.fogCoord=i.fog;id.vertexLighting=half3(0,0,0);
                id.bakedGI=SampleSHPixel(i.vertexSH,nw);
                id.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                id.shadowMask=half4(1,1,1,1);
                id.preExposureMultiplier=1;
                URP_LIGHT_ACCUM4 col=UniversalFragmentPBR(id,s,false,true,false,false,true,false,true);
                col.rgb=BlendDistanceFog(col.rgb,i.positionCS);
                return col;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    Fallback "Universal Render Pipeline/Lit"
}
