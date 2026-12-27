using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WestTaihu
{
    [Serializable]
    public sealed class Stop
    {
        public string id,name,type,detail;
        public float x,y,z,startX,startY,startZ,yaw;
    }
    [Serializable] public sealed class Atlas { public Stop[] stops; public float mapX,mapZ,mapSpan; }

    public sealed class CampusGame : MonoBehaviour
    {
        public TextAsset terrain,places,motion;
        public Font typeface;
        public Transform actor;
        public Transform[] joints;
        public CampusVisitor[] visitors;
        CampusCrowd crowd;
        public Camera view;
        public Texture2D mapTexture;
        public Shader mapShader,combatShader;
        public Texture2D grain;
        public GameObject scenery;
        CloudBattle battle;
        public Mesh portraitHead,portraitEyes;
        MeshFilter faceFilter,eyeFilter;
        Mesh travelHead,travelEyes;
        internal Material locator;
        bool portrait,paused,unfocused;
        float portraitYaw,portraitPitch,portraitDistance;
        int roamMask;
        static readonly int Studio=Shader.PropertyToID("_CampusPortrait");
        static readonly int MapPos=Shader.PropertyToID("_PlayerMap");
        static readonly int MapGoal=Shader.PropertyToID("_GoalMap");
        WalkSurface map;
        WalkSurface.Point player;
        StudentMotion student;
        CampusHud hud;
        CampusSound sound;
        Stop[] stops;
        internal Atlas atlas;
        Vector2 velocity;
        float yaw,pitch=10,airTime,distance,heading,turnLean,cameraHeight,cameraBoom;
        const float StandDistance=3.94f;
        int target,nearest,visited;
        const float Hang=.62f;
        static readonly int Foot=Shader.PropertyToID("_Visitor");
        public static Vector3 World(double x,double y,double z)=>new Vector3((float)x,(float)y,(float)-z);

        FrameBudget budget;
        UniversalRenderPipelineAsset pipeline;
        UniversalAdditionalCameraData cameraData;
        float defaultScale,defaultShadows,checkDisplay;
        int defaultSamples,shortSide;
        bool quiet;
        void ConfigureGraphics()
        {
            // Only decorative geometry is range limited. The terrain, character,
            // targets, routes and game logic are independent of these distances.
            var distances=view.layerCullDistances;
            distances[28]=345;
            view.layerCullDistances=distances;
            cameraData=view.GetUniversalAdditionalCameraData();
            pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if(!pipeline)return;
            defaultScale=pipeline.renderScale;
            defaultShadows=pipeline.shadowDistance;
            checkDisplay=1;
            defaultSamples=pipeline.msaaSampleCount;
            budget=new FrameBudget(Screen.currentResolution.refreshRateRatio.value);
            ApplyGraphics();
        }
        void ApplyGraphics()
        {
            if(budget==null)return;
            shortSide=Mathf.Min(Screen.width,Screen.height);
            float scale=portrait?1:budget.Scale(shortSide);
            int samples=portrait?4:budget.Level==2?1:defaultSamples;
            if(!Mathf.Approximately(pipeline.renderScale,scale))pipeline.renderScale=scale;
            if(pipeline.msaaSampleCount!=samples)pipeline.msaaSampleCount=samples;
            // Reduce the number of distant renderers and shadow casters when
            // pixel scaling alone cannot help. The hero has no LODGroup.
            float lod=portrait||budget.Level==0?1:budget.Level==1?.85f:.70f;
            QualitySettings.lodBias=lod;
            pipeline.shadowDistance=defaultShadows*lod;
            cameraData.renderShadows=!portrait;
            budget.Restart();
            Debug.Log($"WESTTAIHU_FRAME tier={budget.Level} cadence={budget.Cadence} scale={scale:F2} msaa={samples} portrait={portrait}");
        }
        void FramePacing()
        {
            bool hold=paused||unfocused||(battle.Active?battle.Frozen:hud.IsOpen);
            if(quiet!=hold){
                quiet=hold;
                OnDemandRendering.renderFrameInterval=hold?2:1;
                budget?.Restart();
            }
            if(budget==null||hold||portrait)return;
            float dt=Time.unscaledDeltaTime;
            int prior=budget.Cadence;
            checkDisplay-=dt;
            if(checkDisplay<=0){
                checkDisplay=3;
                budget.RefreshDisplay(Screen.currentResolution.refreshRateRatio.value);
            }
            bool resize=shortSide!=Mathf.Min(Screen.width,Screen.height);
            if(resize||budget.Sample(dt))ApplyGraphics();
            else if(prior!=budget.Cadence)Debug.Log($"WESTTAIHU_FRAME cadence={budget.Cadence} refreshed");
        }
        void Awake()
        {
            Screen.sleepTimeout=SleepTimeout.NeverSleep;
            Application.targetFrameRate=60;
            QualitySettings.vSyncCount=0;
            QualitySettings.lodBias=1f;
            ConfigureGraphics();
            map=new WalkSurface(terrain.bytes);
            student=new StudentMotion(joints,motion.bytes);
            crowd=new CampusCrowd(visitors,student);
            atlas=JsonUtility.FromJson<Atlas>(places.text);
            stops=atlas.stops;
            visited=PlayerPrefs.GetInt("campus.visited",0);
            sound=new CampusSound(gameObject);
            hud=new CampusHud(transform,typeface,stops,Travel,Guide);
            var miniature=hud.MapRoot.gameObject.AddComponent<UnityEngine.UI.RawImage>();
            miniature.texture=mapTexture;miniature.raycastTarget=false;
            miniature.material=locator=new Material(mapShader);
            foreach(var t in joints)t.gameObject.layer=30;
            eyeFilter=joints[0].GetComponent<MeshFilter>();
            faceFilter=joints[1].GetComponent<MeshFilter>();
            travelHead=faceFilter.sharedMesh;travelEyes=eyeFilter.sharedMesh;
            roamMask=view.cullingMask;
            Shader.SetGlobalFloat(Studio,0);
            Travel(0);
            UpdateCamera(0);
            UpdateGuide();
            battle=new CloudBattle(this,student,hud,sound,map);
            StartBattle();
        }
        void StartBattle()
        {
            velocity=Vector2.zero;airTime=turnLean=0;
            foreach(var person in visitors)person.body.gameObject.SetActive(false);
            battle.Enter(World(player.x,player.y,player.z),yaw);
        }
        void ReturnHome()
        {
            foreach(var person in visitors)person.body.gameObject.SetActive(true);
            actor.SetPositionAndRotation(World(player.x,player.y,player.z),Quaternion.Euler(0,heading,0));
            Shader.SetGlobalVector(Foot,actor.position);
            student.Apply(0,0,0);
            UpdateCamera(0);UpdateGuide();
        }
        void Travel(int id)
        {
            var s=stops[id];
            player=new WalkSurface.Point(s.startX,s.startY,s.startZ);
            yaw=heading=s.yaw;pitch=10;airTime=turnLean=0;velocity=Vector2.zero;
            student.Reset();student.Apply(0,0,0);
            actor.SetPositionAndRotation(World(player.x,player.y,player.z),Quaternion.Euler(0,yaw,0));
            cameraHeight=(float)player.y;
            distance=cameraBoom=StandDistance;
            Guide(id);
        }
        void Guide(int id){ target=id;hud.Close(); }
        void OnApplicationPause(bool value){paused=value;if(value){hud?.ResetPointers();PlayerPrefs.Save();}sound?.SetPaused(paused||unfocused);battle?.Suspend(paused||unfocused);}
        void OnApplicationFocus(bool value){unfocused=!value;if(!value)hud?.ResetPointers();sound?.SetPaused(paused||unfocused);battle?.Suspend(paused||unfocused);}
        static readonly int Cloth=Shader.PropertyToID("_PlayerBends");
        readonly Vector4[] bends=new Vector4[5];
        static readonly int[] upper={7,11,15,18,19},lower={6,10,14,17,12};
        void LateUpdate()
        {
            SetCloth(joints,bends);
            Shader.SetGlobalVectorArray(Cloth,bends);
        }
        internal static void SetCloth(Transform[] joints,Vector4[] bends)
        {
            for(int i=0;i<bends.Length;i++){
                var q=Quaternion.Inverse(joints[upper[i]].localRotation)*joints[lower[i]].localRotation;
                float sign=q.w<0?-1:1;
                bends[i]=new Vector4(q.x*sign,q.y*sign,q.z*sign,q.w*sign);
            }
        }
        void OnDestroy()
        {
            OnDemandRendering.renderFrameInterval=1;
            QualitySettings.lodBias=1;
            if(pipeline){pipeline.renderScale=defaultScale;pipeline.msaaSampleCount=defaultSamples;pipeline.shadowDistance=defaultShadows;}
            battle?.Dispose();hud?.Dispose();sound?.Dispose();if(locator)Destroy(locator);
            Shader.SetGlobalVector(Foot,new Vector4(0,-100,0,0));Shader.SetGlobalFloat(Studio,0);
        }
        void SetPortrait(bool active)
        {
            portrait=active;
            ApplyGraphics();
            faceFilter.sharedMesh=active?portraitHead:travelHead;
            eyeFilter.sharedMesh=active?portraitEyes:travelEyes;
            portraitYaw=-9;portraitPitch=2.5f;portraitDistance=.79f;
            view.cullingMask=active?1<<30:roamMask;
            view.fieldOfView=active?27.5f:58;
            // Keep the iris, cornea and glints distinct even on 16-bit depth buffers.
            view.nearClipPlane=active?.28f:.06f;
            view.farClipPlane=active?3.2f:1050;
            Shader.SetGlobalFloat(Studio,active?1:0);
            if(active){
                velocity=Vector2.zero;turnLean=0;
                actor.gameObject.SetActive(true);
            }
        }
        void PortraitView()
        {
            portraitYaw=Mathf.Repeat(portraitYaw-hud.Look.x*.21f+180,360)-180;
            portraitPitch=Mathf.Clamp(portraitPitch+hud.Look.y*.12f,-17,29);
            float zoom=hud.Pinch*.0028f+Input.mouseScrollDelta.y*.145f;
            portraitDistance=Mathf.Clamp(portraitDistance*Mathf.Exp(-zoom),.62f,4.48f);
            float body=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.24f,4.2f,portraitDistance));
            // Move the focus from the eyes down to the centre of the full figure.
            float focusHeight=Mathf.Lerp(.131f,.042f,Mathf.InverseLerp(.62f,1.43f,portraitDistance));
            var focus=joints[1].position+Vector3.up*focusHeight;
            var target=Vector3.Lerp(focus,actor.position+Vector3.up*.89f,body);
            view.farClipPlane=Mathf.Max(3.2f,portraitDistance+2.1f);
            var rot=Quaternion.Euler(portraitPitch,heading+180+portraitYaw,0);
            view.transform.SetPositionAndRotation(target-rot*Vector3.forward*portraitDistance,rot);
        }
        void UpdateLocator(float x,float z,float goalX,float goalZ)
        {
            float theta=yaw*Mathf.Deg2Rad;
            locator.SetVector(MapPos,new Vector4((x-atlas.mapX)/atlas.mapSpan,1-(z-atlas.mapZ)/atlas.mapSpan,Mathf.Sin(theta),Mathf.Cos(theta)));
            var delta=new Vector2(goalX-x,z-goalZ);
            // Leave the centre arrow and north label clear. The HUD shows exact distance.
            float metres=delta.magnitude;
            var mark=delta.normalized*Mathf.Clamp(metres,24,60);
            locator.SetVector(MapGoal,new Vector4(mark.x,mark.y,metres,1/atlas.mapSpan));
        }
        void Update()
        {
            FramePacing();
            float dt=Mathf.Min(Time.deltaTime,.067f);
            if(battle.Active){
                battle.Tick(dt);
                if(!battle.Active)ReturnHome();
                return;
            }
            hud.Poll(visited);
            if(portrait!=hud.Portrait)SetPortrait(hud.Portrait);
            if(hud.EnterBattle&&!hud.IsOpen&&!hud.Portrait){StartBattle();return;}
            if(hud.IsOpen){
                velocity=Vector2.zero;
                sound.Tick(dt,0,0,hud.Muted,true);sound.Ui(hud.UiEvent);return;
            }
            if(!portrait){
                yaw=Mathf.Repeat(yaw+hud.Look.x*.17f,360);
                pitch=Mathf.Clamp(pitch-hud.Look.y*.14f,-12,62);
            }
            Vector2 stick=hud.Move;
            bool jumping=hud.Jump&&airTime==0;
            if(jumping)airTime=.0001f;
            bool run=hud.Run||Input.GetKey(KeyCode.LeftShift);
            float rad=yaw*Mathf.Deg2Rad,cs=Mathf.Cos(rad),sn=Mathf.Sin(rad);
            var desired=new Vector2(cs*stick.x+sn*stick.y,sn*stick.x-cs*stick.y)*(run?5.2f:2.25f);
            // Decelerate before reversing, so the torso leads a change of direction.
            float oldHeading=heading;
            if(desired.sqrMagnitude>.01f){
                float targetHeading=Mathf.Atan2(desired.x,-desired.y)*Mathf.Rad2Deg;
                heading=Mathf.MoveTowardsAngle(heading,targetHeading,dt*(airTime>0?430:720));
                float alignment=Mathf.Cos(Mathf.DeltaAngle(heading,targetHeading)*Mathf.Deg2Rad);
                desired*=Mathf.Lerp(.04f,1,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.5f,.86f,alignment)));
            }
            float accel=desired.sqrMagnitude<velocity.sqrMagnitude?29:21;
            velocity=Vector2.MoveTowards(velocity,desired,dt*(airTime>0?10:accel));
            var prev=player;
            player=map.Move(player,velocity.x*dt,velocity.y*dt);
            var delta=new Vector2((float)(player.x-prev.x),(float)(prev.z-player.z));
            float speed=delta.magnitude/Mathf.Max(dt,.0001f);
            sound.Tick(dt,map.Footing(player),speed,hud.Muted,portrait);
            sound.Ui(hud.UiEvent);
            if(jumping)sound.Play(1);
            // Match a wall slide when collision changes the intended direction.
            if(speed>.1f&&speed<velocity.magnitude*.93f)
                heading=Mathf.MoveTowardsAngle(oldHeading,Mathf.Atan2(delta.x,delta.y)*Mathf.Rad2Deg,dt*720);
            actor.rotation=Quaternion.Euler(0,heading,0);
            float turn=Mathf.Clamp(Mathf.DeltaAngle(oldHeading,heading)/Mathf.Max(dt*265,.01f),-1,1);
            turnLean=Mathf.Lerp(turnLean,turn*Mathf.Clamp01(speed/4),1-Mathf.Exp(-dt*10));
            if(airTime>0){
                airTime+=dt;
                if(airTime>=Hang){airTime=0;sound.Play(2);}
            }
            float jump=airTime/Hang;
            // Keep the same footprint in the air so hopping cannot cross water or walls.
            float rise=3.48f*jump*(1-jump);
            actor.position=World(player.x,player.y+rise,player.z);
            Shader.SetGlobalVector(Foot,actor.position);
            student.Apply(dt,speed,jump);
            if(student.Footstep)sound.Play(0,Mathf.Lerp(.65f,1.16f,Mathf.Clamp01(speed/5.2f)));
            if(Mathf.Abs(turnLean)>.003f){
                // Turn the shoulders and pack around the waist, leaving the planted legs alone.
                Quaternion lean=Quaternion.Euler(0,turnLean*6,-turnLean*7);
                Vector3 waist=joints[19].localPosition;
                for(int i=0;i<=12;i++){
                    var t=joints[i];
                    t.SetLocalPositionAndRotation(waist+lean*(t.localPosition-waist),lean*t.localRotation);
                }
            }
            cameraBoom=Mathf.Lerp(cameraBoom,StandDistance+.47f*Mathf.InverseLerp(2.25f,5.2f,speed),1-Mathf.Exp(-dt*4));
            if(portrait){PortraitView();return;}
            UpdateCamera(dt);
            crowd.Tick(dt,view.transform.position,actor.position);
            UpdateGuide();
        }
        void UpdateCamera(float dt)
        {
            Quaternion rotation=Quaternion.Euler(pitch,yaw,0);
            cameraHeight=Mathf.Lerp(cameraHeight,(float)player.y,1-Mathf.Exp(-dt*19));
            Vector3 focus=World(player.x,cameraHeight+1.31,player.z);
            focus.y+=(actor.position.y-(float)player.y)*.35f;
            Vector3 dir=rotation*Vector3.back;
            float boom=cameraBoom;
            Vector3 end=focus+dir*boom;
            float clear=(float)map.Clip(new WalkSurface.Point(focus.x,focus.y,-focus.z),
                new WalkSurface.Point(end.x,end.y,-end.z))*boom;
            float limit=Mathf.Max(.18f,clear-.16f);
            distance=Mathf.Min(distance+dt*6,limit);
            view.transform.SetPositionAndRotation(focus+dir*distance,rotation);
            if(actor.gameObject.activeSelf!=(distance>.75f))actor.gameObject.SetActive(distance>.75f);
        }
        void UpdateGuide()
        {
            float min=float.MaxValue;
            for(int i=0;i<stops.Length;i++){
                float x=stops[i].x-(float)player.x,z=stops[i].z-(float)player.z;
                float d=x*x+z*z;
                if(d<min){nearest=i;min=d;}
                if(d<=36&&(visited&(1<<i))==0){
                    visited|=1<<i;PlayerPrefs.SetInt("campus.visited",visited);
                    hud.Stamp(stops[i].name);sound.Play(3);
                }
            }
            var goal=stops[target];
            UpdateLocator((float)player.x,(float)player.z,goal.x,goal.z);
            var offset=new Vector2(goal.x-(float)player.x,(float)player.z-goal.z);
            hud.Refresh(nearest,target,offset.magnitude,Mathf.Atan2(offset.x,offset.y)*Mathf.Rad2Deg-yaw,visited);
        }
    }
}
