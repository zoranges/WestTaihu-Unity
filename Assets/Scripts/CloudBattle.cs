using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace WestTaihu
{
    public sealed partial class CloudBattle : IDisposable
    {
        sealed class Bolt
        {
            public Transform body;
            public Vector3 velocity;
            public float age;
            public void Clear(){age=0;body.gameObject.SetActive(false);}
        }
        readonly Bolt[] shots=new Bolt[12];
        readonly CloudDrone[] drones=new CloudDrone[5];
        readonly Match round=new Match();
        readonly Transform actor,root;
        readonly Transform[] joints;
        readonly Camera view;
        readonly StudentMotion motion;
        readonly CombatHud hud;
        readonly CampusHud home;
        readonly CampusSound footsteps;
        readonly CombatRig rig;
        readonly CombatSound audio;
        readonly CombatFx fx;
        readonly CampusField field;
        readonly CampusGame game;
        readonly Material surface,glow,damage;
        readonly int foot=Shader.PropertyToID("_Visitor");
        readonly int campusMask;
        Vector3 ground,velocity,player,spawn;
        Vector3 cameraPivot,cameraOffset,cameraEnd;
        float cameraClearance,cameraFov;
        float spawnYaw,hitBearing;
        float turn,pitch,air,aim,elapsed,bob,hit,hurt,stagger,threat,follow,clock;
        int serial;
        bool obscured;
        public bool Active {get;private set;}
        public bool Frozen => teamPage!=SquadPage.Off?teamPage!=SquadPage.Game:round.State!=Match.Live;
        public CloudBattle(CampusGame game,StudentMotion student,CampusHud campus,CampusSound ambient,WalkSurface map)
        {
            this.game=game;
            field=new CampusField(map);
            actor=game.actor;view=game.view;joints=game.joints;
            campusMask=view.cullingMask;
            home=campus;footsteps=ambient;motion=student;
            root=new GameObject("Campus defence").transform;
            root.SetParent(game.transform,false);
            root.gameObject.SetActive(false);
            surface=new Material(game.combatShader);
            surface.SetTexture("_Grain",game.grain);
            glow=new Material(surface);glow.SetFloat("_Glow",1);
            damage=new Material(glow);damage.SetColor("_Tint",new Color(2.9f,2.3f,1.6f));
            rig=new CombatRig(actor,joints,surface,glow);
            for(int i=0;i<drones.Length;i++)drones[i]=new CloudDrone(root,surface,glow,i,drones[0]);
            var mesh=new ArenaMesh();
            mesh.Sphere(Vector3.zero,Vector3.one*.143f,ArenaMesh.Paint(0xff3e2c),10,6);
            mesh.Cylinder(Vector3.zero,Vector3.back*.82f,.065f,ArenaMesh.Paint(0xff8730),8);
            mesh.Cylinder(Vector3.back*.18f,Vector3.back*.63f,.082f,ArenaMesh.Paint(0xffed9a),8);
            for(int i=0;i<shots.Length;i++){
                var bolt=shots[i]=new Bolt();
                bolt.body=i==0?mesh.Build(root,"Plasma",glow):Object.Instantiate(shots[0].body,root,false);
                bolt.Clear();
            }
            fx=new CombatFx(root,surface,glow);
            hud=new CombatHud(game.transform,game.typeface);
            audio=new CombatSound(game.gameObject);
        }
        public void Enter(Vector3 start,float heading)
        {
            spawn=start;spawnYaw=heading;
            Active=true;actor.gameObject.SetActive(true);
            view.cullingMask=campusMask|(1<<29)|(1<<30);
            view.nearClipPlane=.075f;view.farClipPlane=1050;
            home.Display(false);root.gameObject.SetActive(true);
            hud.SetActive(true);Restart();
        }
        void Restart()
        {
            rig.SetActive(false);rig.SetActive(true);
            ground=player=spawn;
            velocity=Vector3.zero;
            turn=spawnYaw;air=aim=clock=elapsed=hit=hurt=bob=stagger=follow=hitBearing=0;
            serial=0;pitch=-1.4f;threat=999;
            cameraClearance=-1;cameraFov=float.NaN;
            hud.ResetPointers();round.Reset();motion.Reset();fx.Reset();
            audio.Tick(0,home.Muted,true);footsteps.SetPaused(obscured);
            Spawn();
            Pose(0);CameraPose(0);Targets(0);Refresh();
        }
        void Spawn()
        {
            field.BeginWave();
            foreach(var bolt in shots)bolt.Clear();
            for(int i=0;i<drones.Length;i++){
                if(i<round.Remaining)drones[i].Spawn(round.Wave,ground,turn,field);
                else drones[i].Hide();
            }
        }
        public void Suspend(bool value)
        {
            obscured=value;
            if(!Active)return;
            if(value){
                hud.ResetPointers();
                if(teamPage==SquadPage.Off&&round.Started)round.Pause(true);
                if(link!=null)SendIdle();
            }
            bool quiet=obscured||round.State==Match.Paused;
            footsteps.SetPaused(quiet);audio.Tick(0,home.Muted,quiet);
        }
        void Leave()
        {
            Active=false;
            rig.SetActive(false);root.gameObject.SetActive(false);
            hud.SetActive(false);home.Display(true);motion.Reset();
            view.cullingMask=campusMask;view.fieldOfView=58;view.farClipPlane=1050;view.nearClipPlane=.06f;
            audio.Tick(0,home.Muted,true);footsteps.SetPaused(obscured);
        }
        public void Tick(float dt)
        {
            if(obscured)return;
            if(teamPage!=SquadPage.Off){TickTeam(dt);return;}
            hud.Poll(round.State);
            if(hud.TeamPress){ShowTeam(SquadPage.Setup);return;}
            if(hud.Exit){Leave();return;}
            if(hud.Restart){Restart();return;}
            if(hud.Sound)home.ToggleSound();
            if(hud.Pause){
                round.Pause(round.State==Match.Live);
                footsteps.SetPaused(round.State==Match.Paused);
                hud.ResetPointers();Refresh();
            }
            bool paused=round.State==Match.Paused;
            audio.Tick(dt,home.Muted,paused);
            if(round.State!=Match.Live){
                if(!paused)fx.Tick(dt);
                Refresh();return;
            }
            clock+=dt;
            float look=Mathf.Lerp(.164f,.106f,aim);
            turn=Mathf.Repeat(turn+hud.Look.x*look,360);
            pitch=Mathf.Clamp(pitch-hud.Look.y*look*.85f,-56,47);
            aim=Mathf.MoveTowards(aim,hud.Aim?1:0,dt*5.8f);
            bool active=hud.Move.sqrMagnitude>0||hud.Look.sqrMagnitude>0||hud.Aim||hud.Jump;
            bool fire=round.Tick(dt,active,hud.Fire,hud.Reload,hud.Swap);
            if(round.NewWave){Spawn();audio.Play(10);}
            if(round.Event>=0)audio.Play(round.Event,round.Weapon);
            hit=Mathf.MoveTowards(hit,0,dt*4.1f);
            hurt=Mathf.MoveTowards(hurt,0,dt*2.4f);
            if(round.Started)elapsed+=dt;
            Pose(dt);
            CameraPose(dt);
            Targets(dt);
            if(fire)Shoot();
            Projectiles(dt);
            fx.Tick(dt);
            if(round.State==Match.Won||round.State==Match.Lost){
                footsteps.SetPaused(true);
                audio.Play(round.State==Match.Won?11:12);
            }
            Refresh();
        }
        void Pose(float dt)
        {
            Quaternion facing=Quaternion.Euler(0,turn,0);
            bool run=hud.Move.sqrMagnitude>.88f&&!hud.Aim&&!hud.Fire&&round.Reload==0&&round.Swap==0;
            var target=facing*new Vector3(hud.Move.x,0,hud.Move.y)*(run?5.55f:hud.Aim?2.2f:3.3f);
            velocity=Vector3.MoveTowards(velocity,target,dt*(air>0?10:27));
            var old=ground;
            ground=field.Move(ground,velocity*dt);
            var stride=ground-old;
            stride.y=0;
            float speed=stride.magnitude/Mathf.Max(dt,.001f);
            footsteps.Tick(dt,field.Footing(ground),speed,home.Muted,false);
            if(hud.Jump&&air<=0){air=.0001f;footsteps.Play(1);}
            if(air>0){
                air+=dt/.68f;
                if(air>=1){air=0;footsteps.Play(2);}
            }
            player=ground+Vector3.up*(3.72f*air*(1-air));
            actor.SetPositionAndRotation(player,facing);
            Shader.SetGlobalVector(foot,player);
            motion.ApplyCombat(dt,Quaternion.Inverse(facing)*stride/Mathf.Max(dt,.001f),air);
            if(motion.Footstep)footsteps.Play(0,Mathf.Lerp(.68f,1,speed/5.2f));
            // Let the view open during travel, without changing the aim axis.
            float moving=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.5f,4.8f,speed));
            float frame=Mathf.Max(moving,air>0?.75f:0)*(hud.Aim?0:hud.Fire?.2f:1);
            follow=Mathf.Lerp(follow,frame,1-Mathf.Exp(-dt*(frame>follow?6.2f:8)));
            rig.Apply(dt,round.Weapon,aim,pitch,speed,air,round.Kick,round.Reload,round.Swap,run);
            bob+=speed*dt*4;
        }
        void CameraPose(float dt)=>CameraPose(dt,round.Weapon,round.Kick);
        void CameraPose(float dt,int gun,float kick)
        {
            stagger=Mathf.MoveTowards(stagger,0,dt*3);
            float recoil=kick*kick*(gun==0?.58f:2.2f)*(1-.45f*aim);
            float rise=(player.y-ground.y)*.72f;
            var pivot=ground+Vector3.up*(Mathf.Lerp(1.60f-.19f*follow,1.50f,aim)+rise+.009f*Mathf.Sin(bob)*follow);
            var orientation=Quaternion.Euler(pitch-recoil,turn,stagger*Mathf.Sin(47*clock));
            var offset=orientation*new Vector3(Mathf.Lerp(.765f+.19f*follow,.51f,aim),0,-Mathf.Lerp(1.88f+1.05f*follow,1.02f,aim));
            // Camera collisions use only the static campus. Drone movement
            // cannot invalidate a stationary camera's clearance.
            if(cameraClearance<0||!pivot.Equals(cameraPivot)||!offset.Equals(cameraOffset)){
                cameraPivot=pivot;cameraOffset=offset;
                var direction=offset.normalized;
                cameraClearance=field.Trace(pivot,direction,offset.magnitude,.115f);
                cameraEnd=pivot+direction*cameraClearance;
                if(actor.gameObject.activeSelf!=(cameraClearance>.56f))actor.gameObject.SetActive(cameraClearance>.56f);
            }
            float fov=Mathf.Lerp(56+4*follow,39,aim);
            if(cameraFov!=fov)view.fieldOfView=cameraFov=fov;
            view.transform.SetPositionAndRotation(cameraEnd,orientation);
        }
        void Targets(float dt)
        {
            float nearest=float.PositiveInfinity;
            Vector3 closest=Vector3.zero;
            foreach(var d in drones){
                if(!d.Live)continue;
                if(round.Started&&round.State==Match.Live){
                    d.Fly(dt,elapsed,round.Wave,ground,turn,field);
                    float old=d.cooldown;
                    d.cooldown-=dt;
                    if(old>.92f&&d.cooldown<=.92f)audio.Play(8,0,Pan(d.position));
                    if(d.cooldown<=0){
                        Launch(d);
                        d.cooldown=5.95f-.52f*round.Wave+.51f*Mathf.Sin(elapsed*2);
                    }
                }
                d.Show(dt,clock,player,view,damage,field);
                var diff=d.position-player;
                float distanceSq=diff.sqrMagnitude;
                if(distanceSq<nearest){nearest=distanceSq;closest=diff;}
            }
            threat=float.IsPositiveInfinity(nearest)?999:Mathf.DeltaAngle(turn,Mathf.Atan2(closest.x,closest.z)*Mathf.Rad2Deg);
        }
        float Pan(Vector3 source)=>Vector3.Dot(view.transform.right,(source-view.transform.position).normalized);
        void Launch(CloudDrone drone)
        {
            var dir=(player+Vector3.up*1.01f-drone.position).normalized;
            if(field.Trace(drone.position,dir,.65f)<.65f)return;
            foreach(var shot in shots)if(shot.age<=0){
                shot.age=4.7f;
                shot.velocity=dir*(7.45f+round.Wave*1.4f);
                shot.body.SetPositionAndRotation(drone.position+dir*.65f,Quaternion.LookRotation(dir));
                shot.body.gameObject.SetActive(true);
                audio.Play(9,0,Pan(drone.position));
                break;
            }
        }
        void Projectiles(float dt)
        {
            foreach(var b in shots){
                if(b.age<=0)continue;
                var p=b.body.position;
                var delta=b.velocity*dt;
                float step=delta.magnitude;
                var dir=delta.normalized;
                float wall=field.Trace(p,dir,step,.105f);
                float contact=wall;
                for(int i=0;i<3;i++)contact=ArenaRules.Sphere(p,dir,player+Vector3.up*(.36f+i*.52f),.47f,contact);
                b.age-=dt;
                if(contact<wall){
                    if(round.Damage(11+round.Wave)){
                        hitBearing=Mathf.Atan2(-dir.x,-dir.z)*Mathf.Rad2Deg;
                        stagger=hurt=1;audio.Play(7,0,Pan(p));
                    }
                    b.Clear();
                }else if(wall<step||b.age<=0||round.Remaining==0){
                    if(wall<step)fx.Impact(p+dir*wall,-dir,false);
                    b.Clear();
                }else b.body.position=p+delta;
            }
        }
        Vector3 Sight()
        {
            Vector3 start=view.transform.position,forward=view.transform.forward;
            float limit=field.Trace(start,forward,65);
            Vector3 target=start+forward*limit;
            // A small angular allowance helps thumb aim. It cannot lock on
            // through walls and never turns the camera on behalf of the player.
            float best=1;
            foreach(var drone in drones)if(drone.Live){
                Vector3 diff=drone.position-start;
                float t=Vector3.Dot(diff,forward);
                if(t<=0||t>=limit+drone.Radius)continue;
                float offset=(diff-forward*t).magnitude;
                float score=offset/(drone.Radius+Mathf.Min(1.1f,t*(hud.Aim?.048f:.062f)));
                if(score>=best||field.Trace(start,diff.normalized,diff.magnitude)<diff.magnitude-.02f)continue;
                best=score;target=drone.position;
            }
            return target;
        }
        void Shoot()
        {
            int weapon=round.Weapon;
            var muzzle=rig.Muzzle;
            var chest=player+Vector3.up*1.32f;
            var barrel=muzzle-chest;
            float stop=field.Trace(chest,barrel.normalized,barrel.magnitude,.02f);
            if(stop<barrel.magnitude){
                fx.Impact(chest+barrel.normalized*stop,-barrel.normalized,false);
                return;
            }
            var forward=(Sight()-muzzle).normalized;
            var right=Vector3.Cross(Vector3.up,forward).normalized;
            var up=Vector3.Cross(forward,right);
            int count=weapon==0?1:9;
            int result=-1;
            serial++;
            for(int j=0;j<count;j++){
                float angle=serial*2.4f+j*2.39996f;
                float spread=(weapon==0?.006f*(1+.15f*velocity.magnitude):.096f*Mathf.Sqrt(j/8f))*(1-.32f*aim);
                var dir=(forward+(right*Mathf.Cos(angle)+up*Mathf.Sin(angle))*spread).normalized;
                float reach=weapon==0?65:24;
                float length=field.Trace(muzzle,dir,reach);
                CloudDrone victim=null;
                foreach(var d in drones)if(d.Live){
                    float contact=ArenaRules.Sphere(muzzle,dir,d.position,d.Radius,length);
                    if(contact<length){length=contact;victim=d;}
                }
                var end=muzzle+dir*length;
                fx.Trace(muzzle,end,weapon);
                if(victim==null){
                    if(length<reach)fx.Impact(end,-dir,false);
                    continue;
                }
                fx.Impact(end,(end-victim.position).normalized,true);
                victim.hp-=weapon==0?27:Mathf.RoundToInt(Mathf.Lerp(26,11,Mathf.InverseLerp(6,18,length)));
                victim.flash=.068f;
                if(victim.hp<=0){
                    victim.Hide();field.Track(victim.Id,victim.position,false);round.DestroyDrone();result=6;
                    fx.Burst(victim.position);
                }else if(result<0)result=5;
            }
            if(result>=0){hit=result==6?-1:1;audio.Play(result,weapon);}
        }
        void Refresh()
        {
            hud.Refresh(round.State,round.Wave,round.Kills,round.Remaining,round.Health,round.Weapon,
                round.Ammo,round.Reserve,round.Reload,round.Swap,round.Kick,hit,hurt,hurt>0?Mathf.DeltaAngle(turn,hitBearing):threat,round.TimeLeft,home.Muted);
            hud.Radar(game.locator,game.mapTexture,game.atlas,turn,ground,drones);
        }
        public void Dispose()
        {
            link?.Dispose();
            foreach(var friend in partners)friend?.Dispose();
            hud.Dispose();audio.Dispose();
            var unique=new HashSet<Mesh>();
            foreach(var t in new[]{root,actor})foreach(var filter in t.GetComponentsInChildren<MeshFilter>(true))
                if(filter.gameObject.layer==29&&filter.sharedMesh&&!filter.sharedMesh.isReadable)unique.Add(filter.sharedMesh);
            foreach(var mesh in unique)Object.Destroy(mesh);
            fx.Dispose();
            Object.Destroy(surface);Object.Destroy(glow);Object.Destroy(damage);
        }
    }
}
