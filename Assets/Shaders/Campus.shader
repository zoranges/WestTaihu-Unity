Shader "WestTaihu/Campus"
{
    Properties
    {
        _Walls("Building bake", 2D)="white"{}
        _Terrain("Terrain bake", 2D)="white"{}
        _Plaza("Plaza bake", 2D)="white"{}
        _Doors("Enamel", 2D)="white"{}
        _Rooftops("Lettering", 2D)="white"{}
        _Canopy("Trees", 2D)="white"{}
        _Details("Signs", 2D)="white"{}
        _Grain("Surface grain", 2D)="gray"{}
        _Environment("Reflected sky", 2D)="white"{}
        _Forecourt("South plaza reflection",2D)="black"{}
        [HideInInspector] _SrcBlend("Source", Float)=1
        [HideInInspector] _DstBlend("Destination", Float)=0
        [HideInInspector] _ZWrite("Depth", Float)=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_Walls); SAMPLER(sampler_Walls);
        TEXTURE2D(_Terrain); SAMPLER(sampler_Terrain);
        TEXTURE2D(_Plaza); SAMPLER(sampler_Plaza);
        TEXTURE2D(_Doors); SAMPLER(sampler_Doors);
        TEXTURE2D(_Rooftops); SAMPLER(sampler_Rooftops);
        TEXTURE2D(_Canopy); SAMPLER(sampler_Canopy);
        TEXTURE2D(_Details); SAMPLER(sampler_Details);
        TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
        TEXTURE2D(_Environment); SAMPLER(sampler_Environment);
        TEXTURE2D(_Forecourt); SAMPLER(sampler_Forecourt);
        float4 _Visitor;
        float _CampusPortrait;
        float4 _PlayerBends[5];
        float3 rotateCloth(float3 p,float4 q){
            return p+2*cross(q.xyz,cross(q.xyz,p)+q.w*p);
        }
        // Meet on the rotation bisector without shrinking the cross section.
        // For the waist, carry the pelvis up through the lower sweatshirt.
        void bendFabric(inout float3 p,inout float3 n,float slot){
            int channel=(int)abs(slot)-1;
            float pivot=slot>0?(channel<2?-30.9:-44.8):0;
            float t=channel==4?1-smoothstep(2,22,p.y):
                .5*(1-smoothstep(.1,13,abs(p.y-pivot)));
            float4 joint=_PlayerBends[channel];
            float4 q=normalize(float4(joint.xyz*(slot>0?t:-t),lerp(1,joint.w,t)));
            p.y-=pivot;
            p=rotateCloth(p,q);
            p.y+=pivot;
            n=rotateCloth(n,q);
        }
        struct Vertex {
            float4 positionOS:POSITION;
            float3 normalOS:NORMAL;
            float2 uv:TEXCOORD0;
            float2 kind:TEXCOORD1;
            float4 paint:COLOR;
        };
        struct Pixel {
            float4 positionCS:SV_POSITION;
            float3 world:TEXCOORD0;
            half3 normalWS:TEXCOORD1;
            float2 uv:TEXCOORD2;
            half4 paint:TEXCOORD3;
            half kind:TEXCOORD4;
        };
        Pixel Vert(Vertex v){
            Pixel o;
            float3 pos=v.positionOS.xyz,n=v.normalOS;
            #if defined(CAMPUS_ACTOR)
            if(abs(v.kind.y)>.5 && !(v.kind.y==-5 && v.kind.x==37)) bendFabric(pos,n,v.kind.y);
            #endif
            o.world=TransformObjectToWorld(pos);
            o.positionCS=TransformWorldToHClip(o.world);
            o.normalWS=TransformObjectToWorldNormal(n);
            o.uv=v.uv;
            #if defined(CAMPUS_ACTOR)
            // The photo view only draws the player. Keep the lock UVs aligned
            // to the hair, and anchor skin and fabric detail to each rigid bone.
            if((_CampusPortrait>.5 && abs(v.kind.x-36)>.5)||(v.paint.a<.081 && v.kind.x==25))
            {
                o.uv=v.positionOS.xy+v.positionOS.z*float2(.57,.31);
                // Continue the weave across matching upper and lower cuffs.
                if(v.kind.y>0) o.uv.y+=v.kind.y<3?30.9:44.8;
            }
            #endif
            o.paint=v.paint;
            o.kind=v.kind.x;
            return o;
        }
        half4 Decal(float2 uv,half tag){
            half4 c=half4(1,1,1,1);
            if(tag==22)c=SAMPLE_TEXTURE2D(_Rooftops,sampler_Rooftops,uv);
            else if(tag==23)c=SAMPLE_TEXTURE2D(_Canopy,sampler_Canopy,uv);
            else if(tag==25){
                c=SAMPLE_TEXTURE2D_BIAS(_Details,sampler_Details,uv,-.63);
                clip(c.a-.455h);
            }
            clip(c.a-.27h);
            return c;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma shader_feature_local _ CAMPUS_TREE CAMPUS_MASKED CAMPUS_ACTOR
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            // Metres in world space keep the texel scale constant across meshes.
            float tileHash(float2 p){
                float3 t=frac(p.xyx*float3(.1031,.1030,.0973));
                t+=dot(t,t.yzx+33.33);
                return frac((t.x+t.y)*t.z);
            }
            half3 grains(float2 p){
                return SAMPLE_TEXTURE2D(_Grain,sampler_Grain,p).rgb-.5h;
            }
            half3 skyLight(half3 R){
                float2 uv=float2(atan2(-R.z,R.x+.00001)*.15915494+.166,
                                 .532+asin(saturate(.15+R.y*.84))*.296);
                half3 sky=SAMPLE_TEXTURE2D_LOD(_Environment,sampler_Environment,uv,1.5).rgb;
                half3 horizon=lerp(half3(.095,.11,.105),half3(.083,.147,.129),saturate(.87+3*R.y));
                return lerp(horizon,sky*half3(.78,.92,1.05),smoothstep(-.085h,.095h,R.y));
            }
            half3 forecourt(float3 w,float3 R,half3 sky){
                // Reproject onto a local plane so neighbouring mullions see
                // a continuous skyline even as the camera moves across a door.
                float3 dir=R+(w-float3(388,3.6,-657))/103;
                float3 q=float3(dir.x,dir.y,-dir.z);
                bool centre=q.z>=abs(q.x);
                float z=max(.01,centre?q.z:abs(q.x));
                float u=(centre?q.x:-sign(q.x)*q.z)/z;
                float2 uv=float2(((centre?1:(q.x>0?2:0))+.5+.498*clamp(u,-1,1))/3,.5+q.y/z);
                half4 scene=SAMPLE_TEXTURE2D_LOD(_Forecourt,sampler_Forecourt,uv,1.0);
                half mask=saturate(scene.a*1.35h)*(1-smoothstep(.37,.5,abs(uv.y-.5)));
                return lerp(sky,scene.rgb*half3(.91,1,1.04),mask);
            }
            // A broad key and a cool fill for inspection. Model-space paint
            // still defines the eyelid, iris, lip seam and individual locks.
            half3 PortraitLight(half3 baseColor,half3 normal,half3 viewDir,half material,float2 uv,float height){
                half3 n=mul((half3x3)UNITY_MATRIX_V,normal);
                half3 v=mul((half3x3)UNITY_MATRIX_V,viewDir);
                half3 l=half3(-.818,.382,.430);
                half3 H=SafeNormalize(l+v);
                half raw=dot(n,l), key=smoothstep(-.44h,.97h,raw);
                half spec=saturate(dot(n,H));
                half edge=1-saturate(dot(n,v));
                half3 rim=half3(.43,.57,.98)*saturate(n.x+.12h)+half3(1,.61,.34)*saturate(-n.x);
                half3 light=half3(.203,.185,.243)+half3(.815,.687,.571)*key;
                light+=half3(.057,.061,.078)*saturate(n.y);
                half3 c=baseColor*light;
                if(material==35||material==43){
                    half soft=1-smoothstep(0,.64h,abs(raw));
                    half3 grain=grains(uv*.033);
                    c+=baseColor*half3(.084,.022,.016)*soft;
                    c+=half3(.051,.035,.033)*pow(spec,material==43?54:26)*key;
                    c+=rim*(edge*edge)*.145h;
                    c*=1+grain.r*.041+grain.g*.055+grain.b*.08;
                    // Soft occlusion at the base of the chin and inside the hood.
                    c*=lerp(half3(.54,.43,.42),half3(1,1,1),smoothstep(1.43,1.526,height));
                }else if(material==36){
                    float2 strandUV=float2(uv.x*1.14+.003*sin(uv.y*10+uv.x*9),uv.y*.014);
                    half3 fibre=grains(strandUV);
                    half wave=exp2(-34*pow(abs(n.y-H.y+.021*fibre.g),2));
                    c=baseColor*(light+.083h)+half3(.027,.020,.017)*wave*key;
                    c+=rim*(.088h*edge*edge*edge+.019h*saturate(n.y));
                    c*=max(.42h,1+.49*fibre.g+.50*fibre.b);
                }else if(material==40)c=baseColor*(light*.47+.26);
                else if(material==41)c=baseColor*(light*.59+.45)+half3(.007,.009,.012)*spec;
                else if(material==42)c=baseColor*1.2h;
                else if(material!=44){
                    half3 weave=grains(uv*.031);
                    half yarn=sin(uv.x*33+uv.y*3+weave.b)*sin(uv.y*28);
                    half fade=1-smoothstep(.05,.105,length(fwidth(uv)));
                    c*=1+.21*weave.r+.20*weave.g+.25*weave.b+.07*yarn*fade;
                    c*=lerp(.83,1,smoothstep(1.388,1.516,height));
                    c+=rim*edge*edge*(material==39?.34h:.10h);
                }
                return c;
            }
            half4 Frag(Pixel p):SV_Target {
                half tag=round(p.paint.a*255.0h), k=round(p.kind);
                float3 w=p.world;
                half3 rgb=SRGBToLinear(p.paint.rgb);
                float3 ray=_WorldSpaceCameraPos-w;
                float d=length(ray);
                half3 V=ray/max(.001,d);
                half3 N=normalize(p.normalWS);
                N*=dot(N,V)<0?-1:1;
                #if defined(CAMPUS_ACTOR)
                if(_CampusPortrait>.5)return half4(PortraitLight(rgb,N,V,k,p.uv,w.y-_Visitor.y),1);
                #elif defined(CAMPUS_TREE)
                // The canopy atlas is the only sampler needed by these cutouts.
                tag=23; k=0;
                rgb*=Decal(p.uv,23).rgb;
                #else
                bool ground=tag==0||tag==4||tag==6;
                bool glazing=k==1||k==17||k==33||k==34;
                bool metal=k==16||k==7||k==10||k==11;
                half localDetail=1-smoothstep(16,63,d);
                if(ground){
                    float2 delta=w.xz-float2(389,-610);
                    float2 uv=.5+(w.xz-float2(220,-455))/1712;
                    half3 bake=SAMPLE_TEXTURE2D(_Terrain,sampler_Terrain,uv).rgb;
                    float edge=1-smoothstep(191,200,max(abs(delta.x),abs(delta.y)));
                    if(edge>0)bake=lerp(bake,SAMPLE_TEXTURE2D(_Plaza,sampler_Plaza,.5+delta/402).rgb,edge);
                    half influence=lerp(k==12?.81h:.045h,k==12?.94h:k==6?.62h:.38h,localDetail);
                    rgb=lerp(bake,rgb,influence);
                    N=half3(0,1,0);
                }else if(tag==2||tag==3){
                    half3 wall=SAMPLE_TEXTURE2D(_Walls,sampler_Walls,p.uv).rgb;
                    rgb=lerp(rgb,wall,.81h*smoothstep(.002h,.02h,dot(wall,half3(.3,.56,.14))));
                }else if(tag==21)rgb=SAMPLE_TEXTURE2D(_Doors,sampler_Doors,p.uv).rgb;
                #if defined(CAMPUS_MASKED)
                else if(tag==22||tag==25)rgb*=Decal(p.uv,tag).rgb;
                #endif

                float2 st=abs(N.y)>.68?w.xz:float2(abs(N.x)>abs(N.z)?w.z:w.x,w.y);
                float2 pixel=max(fwidth(st),.0002);
                half gasket=0;
                if(k==3&&N.y>.7){
                    half3 plot=grains(w.xz*.036);
                    half3 tuft=grains(w.xz*.52);
                    half grain=grains(w.xz*.14).g;
                    if(tag==14)rgb=half3(.079,.178,.033);
                    float variation=.74*plot.b+.45*plot.g+1.26*tuft.b+.72*tuft.g+.38*tuft.r+.28*grain;
                    rgb*=1+variation*half3(1.3,.91,.72);
                    rgb+=max(0,plot.b+tuft.b)*half3(.078,.038,.006);
                    N=normalize(half3(.28h*tuft.r,1,.27h*tuft.g));
                }else if(k==8&&N.y>.65){
                    // Granite flags, staggered joints and bevels with a filtered lip.
                    float2 slab=float2(1.65,.95);
                    float2 q=st/slab;
                    q.x+=.5*fmod(abs(floor(q.y)),2);
                    float2 gap=(frac(q+.5)-.5)*slab;
                    float2 seam=(1-smoothstep(.003-.48*pixel,.008+.48*pixel,abs(gap)))*saturate(.019/pixel);
                    float2 lip=sign(gap)*(1-smoothstep(.007,.017+.5*pixel,abs(gap)))*saturate(.028/pixel);
                    half3 dust=grains(st*.46);
                    half batch=tileHash(floor(q))-.5;
                    rgb*=1+half3(.18,.15,.11)*batch+.20*dust.g+.14*dust.r+.15*dust.b;
                    rgb*=1-.49*max(seam.x,seam.y);
                    N=normalize(float3(-lip.x*.27+.03*dust.g,1,-lip.y*.27+.03*dust.r));
                }else if(k==2||k==19||k==6||k==12){
                    half3 grit=grains(st*.40);
                    half3 chips=grains(st*.155);
                    if(k==2)rgb*=half3(.56,.61,.68);
                    rgb*=1+.37*grit.r+.38*grit.g+.27*chips.g+.43*chips.b;
                    N=normalize(N+half3(.066*grit.g,0,.055*chips.r));
                }else if(k==18){
                    float2 wood=w.x>425?w.zx:w.xz;
                    half3 veins=grains(wood*float2(.92,.108));
                    float growth=sin(wood.x*326+6*veins.b+1.3*veins.g);
                    rgb*=1+.48*veins.b+.19*veins.g+.13*growth*(1-smoothstep(.002,.016,fwidth(wood.x)));
                }else if(k==15||k==28||k==0||k==13||k==29||k==26){
                    half3 dust=grains(st*.39);
                    rgb*=1+localDetail*(dust.g*.21+dust.r*.12+dust.b*.22);
                    if(k==28)rgb*=.80;
                }else if(k==30){
                    // Recessed balcony doors use a stable room ID stored in the blue channel.
                    float2 uv=p.uv;
                    float jamb=min(uv.x,1-uv.x);
                    rgb=half3(.44,.34,.26)*(.19+.33*smoothstep(.02,.42,jamb))*(1-.6*smoothstep(.63,.98,uv.y));
                    if(jamb>.14&&uv.y<.84){
                        float frame=min(min(jamb-.14,abs(uv.x-.5)),min(.84-uv.y,abs(uv.y-.69)));
                        half curtain=(1-smoothstep(.14,.28+.22*p.paint.b,jamb))*(.70+.23*cos(uv.x*82));
                        half3 pane=half3(.022,.045,.073)*(.56+p.paint.b*.6)+curtain*half3(.12,.085,.064);
                        rgb=lerp(half3(.013,.015,.017),pane,smoothstep(.007,.017,frame));
                    }
                }else if(k==31){
                    rgb*=.48+.42*smoothstep(.04,.24,frac(p.uv.x*6));
                }else if(k==32){
                    float2 q=(p.uv-float2(.41,.51))*float2(1,.92);
                    half fan=1-smoothstep(.285,.32,length(q));
                    rgb*=.76-.42*fan*(.7+.3*smoothstep(.17,.38,frac(23*q.y)));
                }else if(glazing){
                    // A slight bow redirects the reflected sky independently for each pane.
                    float2 q=st/float2(1.72,w.y>25?4.17:4.5);
                    float2 bow=frac(q)-.5;
                    half seed=tileHash(floor(q));
                    float2 dp=max(fwidth(q),.0001);
                    if(tag<14&&abs(N.y)<.25){
                        float2 seam=(1-smoothstep(.001,.005+dp,.5-abs(bow)))*saturate(.015/dp);
                        gasket=max(seam.x,seam.y);
                        float interior=frac(q.y-.32*V.y/max(.25,dot(V,N)));
                        half ceiling=smoothstep(.86,.89,interior)*(1-smoothstep(.96,.99,interior));
                        half blind=step(.72h,seed)*smoothstep(.40,.45,interior)*(.7+.24*cos(124*interior));
                        rgb+=half3(.092,.086,.069)*(ceiling+blind)*(1-smoothstep(.035,.088,dp.y));
                    }
                    N=normalize(N+half3(N.z,.0,-N.x)*(.018*bow.x+.013*(seed-.5))+half3(0,.023*bow.y,0));
                    rgb*=.43+.30*seed;
                }else if(k==4){
                    float2 flow=st-float2(.48,.026)*_Time.y;
                    half3 wave=grains(flow*float2(.025,.12));
                    half3 ripples=grains(st*float2(.083,.42)+_Time.y*float2(.032,.079));
                    N=normalize(half3(.19*wave.b+.088*ripples.g,1,.24*ripples.b+.16*wave.g));
                    rgb=half3(.018,.102,.113)*(1+.45*wave.b+.35*ripples.b);
                }
                #endif
                // Skip cascade selection and PCF outside the sun's shadow range.
                Light sun=GetMainLight();
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    half fadeSun=GetMainLightShadowFade(w);
                    UNITY_BRANCH if(fadeSun<1.0h){
                        sun.shadowAttenuation=lerp(MainLightRealtimeShadow(TransformWorldToShadowCoord(w)),1.0h,fadeSun);
                    }
                #endif
                half lit=saturate(dot(N,sun.direction))*sun.shadowAttenuation;
                if(tag==23||k==20||k==23)lit=(.34h+.29h*abs(dot(N,sun.direction)))*sun.shadowAttenuation;
                half3 azure=half3(.35,.465,.665);
                half3 ambient=lerp(half3(.30,.248,.238),azure,saturate(.6h*N.y+.5h));
                half dusk=saturate(.55h-.6h*N.y);
                ambient+=half3(.11,.076,.046)*dusk;
                half3 c=rgb*(ambient+sun.color*lit);
                if(tag==23||k==20||k==23||k==3){
                    // Thin leaves pick up warmer transmission against the sun.
                    half scatter=saturate(dot(-V,sun.direction));
                    c+=rgb*half3(.33,.245,.035)*sun.shadowAttenuation*(.32+scatter*scatter);
                    c.g*=1.055h;
                }
                half alpha=1;
                #if !defined(CAMPUS_TREE) && !defined(CAMPUS_ACTOR)
                if(glazing||k==4||metal){
                    half3 R=reflect(-V,N);
                    half edge=1-saturate(dot(N,V));
                    half fresnel=edge*edge*edge*edge;
                    half3 sky=skyLight(R);
                    if(k==4)c=lerp(rgb,sky,.18h+.68h*fresnel);
                    else if(metal)c=lerp(c,sky,.065h+.22h*fresnel);
                    else {
                        bool south=abs(w.x-388)<58&&abs(w.z+646)<14&&R.z<0&&w.y<25;
                        if(south)sky=forecourt(w,R,sky);
                        half shine=k==17?.083h:k==33?.27h:south?.365h:.228h;
                        c=c*.76h+sky*(shine+.48h*fresnel)*half3(.64h,.88h,1.0h);
                        c=lerp(c,half3(.013,.02,.027),gasket);
                        if(k==33)alpha=.61h+.31h*fresnel;
                        if(k==34)alpha=.33h+.4h*fresnel;
                    }
                    half spec=pow(saturate(dot(R,sun.direction)),metal?42:126);
                    c+=spec*sun.color*sun.shadowAttenuation*(metal?.48h:.83h);
                }else if(k==21)c=rgb*(.96h+.37h*lit);
                #elif defined(CAMPUS_ACTOR)
                {
                    // Diffuse fabric, warm cheeks, satin hair and the bag's
                    // leather patches react differently to the same sunlight.
                    half facing=saturate(dot(N,V));
                    half rim=1-facing;
                    half3 H=SafeNormalize(V+sun.direction);
                    half spec=saturate(dot(N,H));
                    half visible=saturate(lit*3);
                    if(k==35||k==43){
                        half wrap=smoothstep(-.4h,.91h,dot(N,sun.direction));
                        c=rgb*(half3(.455,.43,.49)+sun.color*wrap*(.45+.36*sun.shadowAttenuation));
                        c+=half3(1,.83,.74)*pow(spec,k==43?42:26)*visible*.037h;
                        c+=half3(.068,.035,.029)*rim*rim;
                    }else if(k==36){
                        half band=exp2(-40*pow(abs(N.y-H.y),2));
                        c+=half3(.024,.020,.018)*band*visible;
                        c+=half3(.022,.024,.044)*rim*rim;
                    }else if(k==40||k==41)c=rgb*(.74h+.24h*lit);
                    else if(k==42)c=rgb*1.16h;
                    else if(k==44)c=rgb*.68h;
                    else if(k==37||k==39){
                        half polish=k==39?.85h:.17h;
                        c+=sun.color*pow(spec,k==39?68:28)*polish*visible;
                        c+=half3(.18,.25,.32)*polish*rim*rim;
                    }else if(k==38)c+=half3(.018,.019,.02)*rim*rim;
                    else {
                        if(tag==20&&d<5){
                            half3 weave=grains(p.uv*.098);
                            half fade=1-smoothstep(2.2,5,d);
                            half knit=sin(p.uv.y*6.28)*sin(p.uv.x*5.44);
                            half detail=1-smoothstep(.16,.53,length(fwidth(p.uv)));
                            c*=1+fade*(.17h*weave.g+.18h*weave.b+.075h*detail*knit);
                        }
                        c+=(rgb*.17h+half3(.038,.046,.052))*rim*rim*rim;
                    }
                }
                #endif
                #if defined(CAMPUS_MASKED)
                if(tag==25)c=lerp(c,rgb,.56h);
                #endif
                if(N.y>.52h&&d<12){
                    float3 relative=w-_Visitor.xyz;
                    c*=1-.56*exp(-5*dot(relative,relative));
                }
                // Warm highlights, cool skylight and a gradual blue distance veil.
                half sunward=saturate(dot(-V,sun.direction));
                half haze=1-exp2(-.0023*max(d-27,0));
                half3 skyHaze=lerp(half3(.41,.555,.794),half3(.99,.68,.48),sunward*sunward);
                c=lerp(c,skyHaze,haze);
                c=c/(1+.245h*max(c-.54h,0));
                c*=1.035h;
                return half4(c,alpha);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma shader_feature_local _ CAMPUS_TREE CAMPUS_MASKED CAMPUS_ACTOR
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            float3 _LightDirection;
            Pixel ShadowVert(Vertex v){
                Pixel p=Vert(v);
                p.positionCS=TransformWorldToHClip(ApplyShadowBias(p.world,p.normalWS,_LightDirection));
                return p;
            }
            half4 ShadowFrag(Pixel p):SV_Target{
                #if defined(CAMPUS_TREE)
                Decal(p.uv,23);
                #elif defined(CAMPUS_MASKED)
                Decal(p.uv,round(p.paint.a*255.0h));
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
}
