Shader "WestTaihu/Locator"
{
    Properties { [PerRendererData] _MainTex("Campus plan",2D)="white"{} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZTest Always ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _PlayerMap, _GoalMap;
            struct InputDataMap { float4 pos:POSITION; float2 uv:TEXCOORD0; };
            struct MapPixel { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            MapPixel Vert(InputDataMap v){
                MapPixel o;
                o.pos=TransformObjectToHClip(v.pos.xyz);o.uv=v.uv;return o;
            }
            float lineDist(float2 p,float2 a,float2 b){
                float2 d=b-a;
                return length(p-a-d*saturate(dot(p-a,d)/dot(d,d)));
            }
            half4 Frag(MapPixel v):SV_Target {
                float2 p=(v.uv-.5)*200;
                float r=length(p);
                clip(99-r);
                half3 ice=half3(.62,.82,1);
                float2 uv=_PlayerMap.xy+p*_GoalMap.w;
                half3 col=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb;
                col*=1-.45*smoothstep(54,94,r);
                float2 q=float2(dot(p,float2(_PlayerMap.w,-_PlayerMap.z)),dot(p,_PlayerMap.zw));
                col+=half3(.02,.12,.16)*smoothstep(0,3,q.y*.59-abs(q.x))*(1-smoothstep(6,70,r));
                half alpha=.93;
                if(r>89){
                    col=half3(.017,.036,.094);
                    col+=ice*(.45*smoothstep(95,97,r)+.55*(1-smoothstep(.2,1.15,abs(r-91))));
                    float2 oct=abs(p);
                    if(min(min(oct.x,oct.y),abs(oct.x-oct.y)*.707)<1.1)col+=ice*.65;
                    alpha*=1-smoothstep(97.0,99.0,r);
                }
                float2 h=p-float2(0,78);
                col=lerp(col,half3(.013,.028,.067),.81*(1-smoothstep(9,15,length(h))));
                float north=min(min(lineDist(h,float2(-4,-5),float2(-4,5)),lineDist(h,float2(4,-5),float2(4,5))),lineDist(h,float2(-4,5),float2(4,-5)));
                col=lerp(col,1,1-smoothstep(.58,1.42,north));
                float2 t=p-_GoalMap.xy;
                float pin=(abs(t.x)+abs(t.y))*.707;
                if(_GoalMap.z>6){
                    col=lerp(col,half3(.042,.064,.159),1-smoothstep(6.5,7.8,pin));
                    col=lerp(col,half3(1,.74,.21),1-smoothstep(4.5,5.5,pin));
                    col=lerp(col,1,1-smoothstep(1,2.6,length(t)));
                }
                float d=max(abs(q.x)-(.46*(13-q.y)),(-5-q.y)-.36*abs(q.x));
                col=lerp(col,half3(.012,.043,.10),1-smoothstep(1.3,2.5,d));
                col=lerp(col,ice,1-smoothstep(.2,1.3,d));
                col=lerp(col,lerp(half3(.025,.56,.98),half3(.20,1,1),step(q.x,0)),1-smoothstep(-1.6,-.55,d));
                return half4(col,alpha);
            }
            ENDHLSL
        }
    }
}
