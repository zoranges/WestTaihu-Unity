Shader "WestTaihu/Training"
{
    Properties {
        _Glow("Unlit",Float)=0
        _Tint("Accent",Color)=(1,1,1,1)
        _Grain("Grain",2D)="gray"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Glow;
                half4 _Tint;
            CBUFFER_END
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            struct P {float4 pos:SV_POSITION;float3 w:TEXCOORD0;half3 n:TEXCOORD1;half3 rgb:COLOR;};
            P Vert(float3 pos:POSITION,half3 n:NORMAL,half4 color:COLOR){
                P o;
                o.w=TransformObjectToWorld(pos);
                o.pos=TransformWorldToHClip(o.w);
                o.n=TransformObjectToWorldNormal(n);
                o.rgb=SRGBToLinear(color.rgb)*_Tint.rgb;
                return o;
            }
            half4 Frag(P p):SV_Target {
                float3 dir=_WorldSpaceCameraPos-p.w;
                float d=length(dir);
                half3 v=dir/max(.001,d);
                half3 n=normalize(p.n);
                half3 col=p.rgb;
                if(_Glow<.5){
                    Light sun=GetMainLight(TransformWorldToShadowCoord(p.w));
                    half l=saturate(dot(n,sun.direction))*sun.shadowAttenuation;
                    half edge=1-saturate(dot(n,v));
                    half3 H=SafeNormalize(v+sun.direction);
                    half spec=saturate(dot(n,H));
                    // Subtle fine grain, shared with the campus material.
                    half dust=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,(p.w.xz+p.w.y*float2(.55,.38))*.65).r;
                    col*=.95+.1*dust;
                    half3 fill=lerp(half3(.20,.23,.31),half3(.42,.56,.76),n.y*.5+.5);
                    col*=fill+sun.color*l;
                    col+=half3(.036,.062,.092)*edge*edge;
                    col+=sun.color*l*pow(spec,48)*.185;
                    col=col/(1+.26*max(0,col-.57));
                }
                half haze=1-exp2(-.021*max(0,d-26));
                col=lerp(col,half3(.50,.72,.93),haze);
                return half4(col,1);
            }
            ENDHLSL
        }
        UsePass "WestTaihu/Campus/ShadowCaster"
    }
}
