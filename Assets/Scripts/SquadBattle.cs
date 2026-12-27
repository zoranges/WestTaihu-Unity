using UnityEngine;
using Object=UnityEngine.Object;
using Net=WestTaihu.SquadWire;

namespace WestTaihu
{
    public sealed partial class CloudBattle
    {
        // Clone only the twenty mesh joints. The camera, audio listener, local
        // weapon and input scripts must never be cloned into a remote avatar.
        sealed class Partner
        {
            readonly Transform actor;
            readonly Transform[] bones=new Transform[20];
            readonly StudentMotion walk;
            readonly Material fabric;
            readonly Vector4[] bends=new Vector4[5];
            public readonly CombatRig rig;
            float yaw;
            public Partner(CloudBattle b)
            {
                actor=new GameObject("Squad member").transform;actor.SetParent(b.root,false);
                fabric=new Material(b.joints[0].GetComponent<MeshRenderer>().sharedMaterial);
                for(int i=0;i<bones.Length;i++){
                    var joint=Object.Instantiate(b.joints[i],actor,false);
                    joint.GetComponent<MeshRenderer>().sharedMaterial=fabric;
                    bones[i]=joint;
                }
                walk=new StudentMotion(bones,b.motion);
                rig=new CombatRig(actor,bones,b.surface,b.glow);rig.SetActive(true);Hide();
            }
            public void Hide(){if(actor.gameObject.activeSelf)actor.gameObject.SetActive(false);}
            public void Draw(Net.Member p,float dt,float lag)
            {
                var pos=p.Body+p.velocity*lag;
                bool snap=!actor.gameObject.activeSelf||(pos-actor.position).sqrMagnitude>16;
                if(snap){actor.gameObject.SetActive(true);walk.Reset();}
                float t=snap?1:1-Mathf.Exp(-18*dt);
                yaw=Mathf.LerpAngle(yaw,p.yaw,t);
                var rotation=Quaternion.Euler(0,yaw,0);
                actor.SetPositionAndRotation(Vector3.Lerp(actor.position,pos,t),rotation);
                walk.ApplyCombat(dt,Quaternion.Inverse(rotation)*p.velocity,p.air);
                rig.Apply(dt,p.weapon,p.aim,p.pitch,p.velocity.magnitude,p.air,p.kick,p.reload,p.swap,p.velocity.sqrMagnitude>16);
                CampusGame.SetCloth(bones,bends);
                fabric.SetVectorArray("_PlayerBends",bends);
            }
            public void Dispose(){Object.Destroy(fabric);}
        }

        readonly Partner[] partners=new Partner[Net.Slots];
        readonly int[] lastShots=new int[Net.Slots];
        SquadPage teamPage;
        SquadLink link;
        int epoch=-1,sequence,lastImpact,oldHealth,teamWave;
        bool joining,wasReloading,wasSwitching;
        float sentAt,receivedAt;
        byte pendingButtons;
        Vector3 prediction;
        void ShowTeam(SquadPage page,string message="")
        {
            teamPage=page;
            hud.SetTeam(page,link,message);
            bool stop=page!=SquadPage.Game&&page!=SquadPage.Off;
            footsteps.SetPaused(stop||obscured);
            audio.Tick(0,home.Muted,stop||obscured);
            if(stop)SendIdle();
        }
        void SendIdle()
        {
            pendingButtons=0;
            if(link!=null&&link.Online&&link.world.phase==Net.Playing)
                link.Control(new Net.InputState{seq=++sequence,yaw=turn,pitch=pitch});
        }
        void CloseRoom(SquadPage page,string reason="")
        {
            link?.Dispose();link=null;
            if(epoch>=0){
                foreach(var friend in partners)friend?.Hide();
                epoch=-1;Restart();
            }
            ShowTeam(page,reason);
        }
        string RoomError(int code)
        {
            switch(code){
                case 1:return "游戏版本不一致，请安装相同版本";
                case 2:return hud.PublicRoom?"未找到房间，请确认房间码和组队模式":"未找到房间，请核对房间码或填写房主 IP";
                case 3:return "房间已满，最多 4 人";
                case 4:return "队伍正在战斗，请等待本轮结束";
                case 5:return "原房间已关闭或席位已过期";
                case 6:return "开房失败，请检查端口是否被占用";
                case 7:return "房间数据无效，请重新连接";
                case 8:return "请填写局域网 IPv4 地址";
                case 10:return "房主已解散房间";
                case 11:return "公网房间暂时已满，请稍后再试";
                default:return hud.PublicRoom?"无法连接公网房间，请检查网络后重试":"连接失败，请检查 Wi-Fi、房主 IP 和网络权限";
            }
        }
        void TickTeam(float dt)
        {
            if(link!=null){
                bool fresh=link.Poll();
                if(link.Problem!=0){CloseRoom(joining?SquadPage.Join:SquadPage.Setup,RoomError(link.Problem));return;}
                if(!link.Online||!link.HasWorld){
                    if(teamPage!=SquadPage.Connecting)ShowTeam(SquadPage.Connecting);
                }else{
                    var state=link.world;
                    if(fresh)receivedAt=Time.unscaledTime;
                    if(state.phase==Net.Waiting){
                        if(teamPage!=SquadPage.Lobby){
                            foreach(var friend in partners)friend?.Hide();
                            ShowTeam(SquadPage.Lobby);
                        }
                    }else if(state.phase==Net.Playing){
                        if(state.epoch!=epoch||teamPage==SquadPage.Connecting){
                            EnterMatch(state);
                            ShowTeam(SquadPage.Game);
                        }
                    }else if(teamPage!=SquadPage.Results){
                        ShowTeam(SquadPage.Results);
                        audio.Tick(0,home.Muted,false);audio.Play(state.phase==Net.Victory?11:12);
                    }
                    if(teamPage==SquadPage.Game){
                        hud.Poll(Match.Live);
                        if(hud.TeamPress||hud.Pause){ShowTeam(SquadPage.Options);return;}
                        if(hud.Sound)home.ToggleSound();
                        PlayTeam(dt,state);return;
                    }
                }
            }
            var action=hud.PollTeam();
            switch(action){
                case SquadAction.Cancel:
                    if(teamPage==SquadPage.Options)ShowTeam(SquadPage.Game);
                    else if(teamPage==SquadPage.Join)ShowTeam(SquadPage.Setup);
                    else if(teamPage==SquadPage.Connecting)CloseRoom(joining?SquadPage.Join:SquadPage.Setup);
                    else CloseRoom(SquadPage.Off);
                    break;
                case SquadAction.Host:
                    joining=false;sequence=0;
                    link=hud.PublicRoom?new SquadLink(hud.Nick,"","",cloud:true):new SquadLink(hud.Nick,SquadRoom.NewCode(),"",game.terrain.bytes);
                    ShowTeam(SquadPage.Connecting);break;
                case SquadAction.Join:ShowTeam(SquadPage.Join);break;
                case SquadAction.Connect:
                    if(hud.JoinPin.Length!=6){hud.Notice("请输入六位房间码");break;}
                    joining=true;sequence=0;
                    link=new SquadLink(hud.Nick,hud.JoinPin,hud.DirectIP,cloud:hud.PublicRoom);
                    ShowTeam(SquadPage.Connecting);break;
                case SquadAction.Ready:link.Send(Net.Ready);break;
                case SquadAction.Start:if(link.world.CanStart)link.Send(Net.Begin);break;
                case SquadAction.Place:link.Send(Net.Place);break;
                case SquadAction.ConfirmLeave:CloseRoom(SquadPage.Off);break;
                case SquadAction.Resume:ShowTeam(SquadPage.Game);break;
                case SquadAction.Chat:link.Send(Net.Say,hud.TakeMessage());break;
                case SquadAction.Again:if(link.world.leader==link.Slot)link.Send(Net.Back);break;
            }
        }
        void EnterMatch(Net.World s)
        {
            epoch=s.epoch;teamWave=0;
            field.BeginWave();
            foreach(var drone in drones)drone.Hide();
            foreach(var shot in shots)shot.Clear();
            foreach(var p in partners)p?.Hide();
            for(int i=0;i<Net.Slots;i++){
                lastShots[i]=s.players[i]?.shots??0;
            }
            var self=s.players[link.Slot];
            ground=prediction=self.ground;player=self.Body;velocity=default;
            turn=self.yaw;pitch=self.pitch;air=self.air;aim=self.aim;
            lastImpact=self.hit;oldHealth=self.hp;
            clock=hit=hurt=bob=stagger=follow=0;
            wasReloading=wasSwitching=false;
            sentAt=-5;pendingButtons=lastHeld=0;
            threat=999;cameraClearance=-1;cameraFov=float.NaN;
            motion.Reset();fx.Reset();rig.SetActive(false);rig.SetActive(true);
            actor.gameObject.SetActive(true);
        }
        void PlayTeam(float dt,Net.World s)
        {
            var self=s.players[link.Slot];
            clock+=dt;
            audio.Tick(dt,home.Muted,false);
            float look=Mathf.Lerp(.164f,.106f,aim);
            turn=Mathf.Repeat(turn+hud.Look.x*look,360);
            pitch=Mathf.Clamp(pitch-hud.Look.y*look*.85f,-56,47);
            aim=Mathf.MoveTowards(aim,hud.Aim?1:0,dt*5.8f);
            byte held=(byte)((hud.Fire?Net.Trigger:0)|(hud.Aim?Net.Scope:0));
            if(hud.Jump)pendingButtons|=Net.Leap;
            if(hud.Reload)pendingButtons|=Net.Load;
            if(hud.Swap)pendingButtons|=Net.Change;
            var cmd=new Net.InputState{x=hud.Move.x,z=hud.Move.y,yaw=turn,pitch=pitch,buttons=(byte)(held|pendingButtons)};
            if(Time.unscaledTime-sentAt>=.047f||pendingButtons!=0||held!=lastHeld){
                cmd.seq=++sequence;link.Control(cmd);sentAt=Time.unscaledTime;pendingButtons=0;lastHeld=held;
            }
            float lag=Mathf.Clamp(Time.unscaledTime-receivedAt+.025f,0,.105f);
            // Local steering responds immediately. Pull small errors back toward
            // the authoritative trajectory, and snap only for respawn or a warp.
            var desired=self.hp>0?SquadMatch.Velocity(cmd,self.reload>0||self.swap>0):Vector3.zero;
            velocity=Vector3.MoveTowards(velocity,desired,dt*(air>0?10:27));
            prediction=field.Move(prediction,velocity*dt);
            var goal=field.Move(self.ground,self.velocity*lag);
            prediction=(goal-prediction).sqrMagnitude>1?goal:Vector3.Lerp(prediction,goal,1-Mathf.Exp(-dt*10));
            var stride=prediction-ground;stride.y=0;
            if(stride.sqrMagnitude>.18f)stride=default;
            ground=prediction;
            if(air<=0&&self.air>0)footsteps.Play(1);
            if(air>0&&self.air==0)footsteps.Play(2);
            air=self.air>0?Mathf.Min(1,self.air+Mathf.Max(0,lag-.025f)/.68f):0;
            player=ground+Vector3.up*(3.72f*air*(1-air));
            var facing=Quaternion.Euler(0,turn,0);
            actor.SetPositionAndRotation(player,facing);Shader.SetGlobalVector(foot,player);
            float speed=stride.magnitude/Mathf.Max(dt,.001f);
            footsteps.Tick(dt,field.Footing(ground),speed,home.Muted,false);
            motion.ApplyCombat(dt,Quaternion.Inverse(facing)*stride/Mathf.Max(dt,.001f),air);
            if(motion.Footstep)footsteps.Play(0,Mathf.Lerp(.68f,1,speed/5.2f));
            follow=Mathf.Lerp(follow,hud.Aim?0:Mathf.Max(air>0?.75f:0,Mathf.InverseLerp(.5f,4.8f,speed)),1-Mathf.Exp(-dt*6));
            rig.Apply(dt,self.weapon,aim,pitch,speed,air,self.kick,self.reload,self.swap,speed>4);
            bob+=speed*dt*4;CameraPose(dt,self.weapon,self.kick);
            hit=Mathf.MoveTowards(hit,0,dt*4.1f);hurt=Mathf.MoveTowards(hurt,0,dt*2.4f);
            if(self.hp<oldHealth){stagger=hurt=1;audio.Play(7);hitBearing=turn;}
            oldHealth=self.hp;
            if(self.hit!=lastImpact){hit=self.hitKind==6?-1:1;lastImpact=self.hit;audio.Play(self.hitKind,self.weapon);}
            if(self.reload>0&&!wasReloading)audio.Play(1,self.weapon);
            if(self.reload<=0&&wasReloading&&self.swap==0)audio.Play(2,self.weapon);
            if(self.swap>0&&!wasSwitching)audio.Play(3,self.weapon);
            wasReloading=self.reload>0;wasSwitching=self.swap>0;
            for(int i=0;i<Net.Slots;i++){
                var p=s.players[i];
                if(p==null||!p.connected||p.hp==0){partners[i]?.Hide();continue;}
                CombatRig gun=rig;
                if(i!=link.Slot){
                    var partner=partners[i]??(partners[i]=new Partner(this));
                    partner.Draw(p,dt,lag);gun=partner.rig;
                }
                if(p.shots!=lastShots[i]){
                    audio.Play(0,p.weapon,i==link.Slot?0:Pan(p.Body));
                    fx.Trace(gun.Muzzle,p.end,p.weapon);
                    if((p.end-p.Body).sqrMagnitude<23*23)fx.Impact(p.end,(p.Body-p.end).normalized,p.hitKind>0);
                    lastShots[i]=p.shots;
                }
            }
            if(teamWave!=s.wave){teamWave=s.wave;audio.Play(10);}
            float near=float.PositiveInfinity;threat=999;
            for(int i=0;i<drones.Length;i++){
                var model=drones[i];var d=s.drones[i];
                if(d.hp==0){if(model.Live){fx.Burst(model.position);model.Hide();}continue;}
                if(model.Live&&model.cooldown>.92f&&d.charge<=.92f)audio.Play(8,0,Pan(d.pos));
                model.Sync(d,s.wave,dt);
                var focus=s.players[d.focus];
                model.Show(dt,clock,focus==null?player:focus.Body,view,damage,field);
                var dir=model.position-player;
                if(dir.sqrMagnitude<near){near=dir.sqrMagnitude;threat=Mathf.DeltaAngle(turn,Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg);}
            }
            for(int i=0;i<shots.Length;i++){
                var b=shots[i];var p=s.bolts[i];
                if(p.life<=0){if(b.age>0)b.Clear();continue;}
                if(b.age<=0){
                    b.body.gameObject.SetActive(true);
                    b.body.rotation=Quaternion.LookRotation(p.vel);audio.Play(9,0,Pan(p.pos));
                }
                b.age=p.life;b.body.position=p.pos+p.vel*(lag-.025f);
            }
            fx.Tick(dt);
            hud.Refresh(Match.Live,s.wave,s.kills,s.remaining,self.hp,self.weapon,self.ammo,self.reserve,self.reload,
                self.swap,self.kick,hit,hurt,threat,s.time,home.Muted);
            hud.Radar(game.locator,game.mapTexture,game.atlas,turn,ground,drones);
            hud.TeamLabels(view,s,link.Slot,ground);
        }
        byte lastHeld;
    }
}
