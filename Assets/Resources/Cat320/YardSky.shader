Shader "DiggerPC/Training Yard Sky"
{
    Properties
    {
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
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Zenith,_Horizon,_Ground;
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
