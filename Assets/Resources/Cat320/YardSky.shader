Shader "DiggerPC/Training Yard Sky"
{
    Properties
    {
        _QuarrySky ("Quarry HDR panorama", 2D)="black" {}
        _QuarryGain ("Visible sky gain", Float)=.718
        _QuarryHaze ("Yard haze at panorama horizon", Color)=(.46,.48,.48,1)
        [HideInInspector] _UseQuarry ("Quarry panorama enabled", Float)=0
        _Zenith ("Zenith", Color)=(0.23,.46,.62,1)
        _Horizon ("Horizon", Color)=(.65,.74,.77,1)
        _Ground ("Terrain haze", Color)=(.30,.33,.31,1)
    }
    SubShader
    {
        Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_QuarrySky); SAMPLER(sampler_QuarrySky);
            CBUFFER_START(UnityPerMaterial)
            float4 _Zenith,_Horizon,_Ground,_QuarryHaze;
            float _QuarryGain, _UseQuarry;
            CBUFFER_END
            struct A {float4 vertex:POSITION;};
            struct V {float4 pos:SV_POSITION;float3 sky:TEXCOORD0;};
            V vert(A i) {V o;o.pos=TransformObjectToHClip(i.vertex.xyz);o.sky=i.vertex.xyz;return o;}
            float noise(float2 p) {
                float2 j=floor(p),f=frac(p);f=f*f*(3.-2.*f);
                float4 x=frac(sin(float4(dot(j,float2(127.1,311.7)),dot(j+float2(1,0),float2(127.1,311.7)),
                  dot(j+float2(0,1),float2(127.1,311.7)),dot(j+float2(1,1),float2(127.1,311.7))))*4375.85);
                return lerp(lerp(x.x,x.y,f.x),lerp(x.z,x.w,f.x),f.y);
            }
            half4 frag(V i):SV_Target {
                float3 u=normalize(i.sky);
                UNITY_BRANCH
                if (_UseQuarry>.5) {
                    // The panorama is already rotated from the Blender master into
                    // Unity latitude-longitude convention. Its companion cubemap
                    // uses the same orientation.
                    float2 uv=float2(.5-atan2(u.z,u.x)*.1591549431,
                                     .5+asin(clamp(u.y,-1,1))*.3183098862);
                    float3 hdr=SAMPLE_TEXTURE2D(_QuarrySky,sampler_QuarrySky,uv).rgb*_QuarryGain;
                    float peak=max(hdr.r,max(hdr.g,hdr.b));
                    // Keep the bright solar disc finite without darkening the sky.
                    hdr*=rcp(1+max(0,peak-2.2)*.18);
                    float haze=1-smoothstep(.003,.076,abs(u.y));
                    return half4(lerp(hdr,_QuarryHaze.rgb,haze),1);
                }
                float h=saturate(u.y);
                float3 a=lerp(_Horizon.rgb,_Zenith.rgb,pow(h,.68));
                float2 p=u.xz/max(.09,h)*4.2+float2(4,10);
                float cloud=smoothstep(.52,.83,noise(p)*.61+noise(p*2.29)*.27+noise(p*4.9)*.12)*smoothstep(.04,.19,h);
                a=lerp(a,half3(.69,.73,.75),cloud*.55);
                return half4(lerp(_Ground.rgb,a,smoothstep(-.25,0,u.y)),1);
            }
            ENDHLSL
        }
    }
}
