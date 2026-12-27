Shader "WestTaihu/Sky"
{
    Properties { _Sky("Panorama",2D)="white"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Sky);SAMPLER(sampler_Sky);
            float _CampusPortrait;
            float noiseDot(float2 v){
                float3 t=frac(v.xyx*float3(.101,.097,.113));
                t+=dot(t,t.yzx+33.33);return frac((t.x+t.y)*t.z);
            }
            half3 bokeh(float2 uv,float density,float fuzz){
                float2 s=uv*density;
                float2 q=floor(s),p=frac(s);
                float seed=noiseDot(q),t=noiseDot(q+71);
                float2 center=.3+.4*float2(seed,t);
                float r=length(p-center);
                float intensity=1-smoothstep(.03+t*.06,.09+t*.08+fuzz,r);
                return lerp(half3(.145,.27,.56),half3(1,.59,.24),step(.61,t))*intensity*seed*seed*seed;
            }
            half3 studio(float2 pixel){
                float2 uv=(pixel-.5*_ScreenParams.xy)/_ScreenParams.y;
                half3 bg=lerp(half3(.005,.008,.026),half3(.038,.065,.133),1-smoothstep(-.55,.65,uv.y));
                float2 glow=uv+float2(.50,.34);
                bg+=half3(.24,.103,.067)*exp2(-7.5*dot(glow,glow));
                bg+=bokeh(uv+1,3.6,.14)*.30h+bokeh(uv+.3,8.1,.11)*.19h+bokeh(uv,19,.05)*.085h+bokeh(uv+.2,31,.028)*.053h;
                bg*=1-.45*smoothstep(.43,1.3,length(uv));
                return bg;
            }
            struct SkyVertex {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
            SkyVertex Vert(float3 pos:POSITION){
                SkyVertex v;v.pos=TransformObjectToHClip(pos);v.dir=pos;return v;
            }
            half4 Frag(SkyVertex p):SV_Target{
                if(_CampusPortrait>.5)return half4(studio(p.pos.xy),1);
                float3 v=normalize(p.dir);
                float2 uv=float2(atan2(-v.z,v.x+.00001)*.15915494+.166,.532+asin(saturate(v.y))*.296);
                // Longitude wraps at the west meridian. The two ends are adjacent
                // texels, so take the shortest U derivative across that seam.
                float2 dx=ddx(uv),dy=ddy(uv);
                dx.x-=round(dx.x);
                dy.x-=round(dy.x);
                half3 clouds=SAMPLE_TEXTURE2D_GRAD(_Sky,sampler_Sky,uv,dx,dy).rgb;
                half cover=smoothstep(.18h,.7h,clouds.r);
                clouds=lerp(clouds*half3(.85,1.03,1.2)+half3(.018,.043,.085),clouds,cover);
                // Same azimuth and elevation as the daylight used by the scene.
                half facing=saturate(dot(v,float3(-.703,.53,-.474)));
                half3 air=lerp(half3(.41,.56,.83),half3(.98,.69,.50),facing*facing);
                clouds*=half3(.86,.92,1.146);
                clouds+=half3(.20,.084,.018)*cover*facing;
                half3 sky=lerp(air,clouds,smoothstep(-.055,.36,v.y));
                sky+=half3(.52,.255,.113)*pow(facing,34)+half3(.82,.72,.56)*pow(facing,760);
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
