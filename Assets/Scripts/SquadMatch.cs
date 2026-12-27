using System;
using System.IO;
using UnityEngine;
using static WestTaihu.SquadWire;

namespace WestTaihu
{
    // The simulator runs at 40 Hz on one network thread. It owns a separate
    // WalkSurface (its query caches are mutable) and never touches scene objects.
    internal sealed class SquadMatch
    {
        public const float Step=.025f;
        public readonly World state=new World();
        readonly CampusField field;
        readonly Match timer=new Match();
        readonly Match[] weapons=new Match[Slots];
        readonly InputState[] input=new InputState[Slots];
        readonly bool[] triggerDown=new bool[Slots],firing=new bool[Slots];
        readonly float[] sinceInput=new float[Slots],invulnerable=new float[Slots];
        readonly Vector3[] home=new Vector3[5];
        readonly float[] hidden=new float[5];
        readonly int[] cycle=new int[5];
        static float Sin(float a)=>(float)Math.Sin(a);
        static float Cos(float a)=>(float)Math.Cos(a);
        static float Dot(Vector3 a,Vector3 b)=>a.x*b.x+a.y*b.y+a.z*b.z;
        static float Saturate(float x)=>Math.Max(0,Math.Min(1,x));
        const float Rad=.01745329252f;
        public SquadMatch(WalkSurface map){field=new CampusField(map);}
        public static Vector3 Spawn(int map,int index)
        {
            var p=map==0?new Vector3(384,.319f,-698):new Vector3(367,.589844f,-770);
            return p+new Vector3(index==0?0:index==1?2.6f:index==2?-2.6f:4.3f,0,index==0?0:1.1f);
        }
        public void Add(int index,string name)
        {
            state.players[index]=new Member{name=name,connected=true,ground=Spawn(state.place,index)};
            input[index]=default;triggerDown[index]=false;
        }
        public bool Action(int i,byte kind,BinaryReader r)
        {
            var m=state.players[i];
            if(m==null||!m.connected)return false;
            if(kind==Controls){
                var cmd=InputState.Read(r);End(r);
                if(state.phase!=Playing||cmd.seq<=input[i].seq)return false;
                // Press and release can both arrive in the same simulation step.
                triggerDown[i]|=(cmd.buttons&Trigger)!=0&&(input[i].buttons&Trigger)==0;
                cmd.buttons|=(byte)(input[i].buttons&(Leap|Load|Change));
                input[i]=cmd;sinceInput[i]=0;return false;
            }
            if(kind==Say){
                var line=Clean(Text(r,36),36);End(r);
                if(line.Length==0)return false;
                Array.Copy(state.chat,1,state.chat,0,3);
                state.chat[3]=m.name+"  ·  "+line;
                state.chatId++;return true;
            }
            End(r);
            if(kind==Ready&&i!=state.leader&&state.phase==Waiting){m.ready=!m.ready;return true;}
            if(i!=state.leader)return false;
            if(kind==Place&&state.phase==Waiting){
                state.place=1-state.place;
                foreach(var p in state.players)if(p!=null)p.ready=false;
                return true;
            }
            if(kind==Begin&&state.CanStart){
                state.phase=Playing;state.epoch++;state.kills=0;
                state.time=120;state.wave=1;state.remaining=3;
                timer.Reset();
                for(int n=0;n<Slots;n++){
                    var p=state.players[n];
                    if(p==null)continue;
                    if(!p.connected){state.players[n]=null;continue;}
                    Add(n,p.name);
                    weapons[n]=new Match();weapons[n].Reset();
                    invulnerable[n]=0;sinceInput[n]=0;
                    state.players[n].ground=field.Move(Spawn(state.place,0),Spawn(state.place,n)-Spawn(state.place,0));
                }
                SpawnWave();return true;
            }
            if(kind==Back&&state.phase>=Victory){
                state.phase=Waiting;
                foreach(var p in state.players)if(p!=null)p.ready=false;
                return true;
            }
            return false;
        }
        public void Detach(int i)
        {
            var m=state.players[i];
            if(m!=null){m.connected=m.ready=false;m.velocity=default;}
            input[i]=default;triggerDown[i]=false;
        }
        int Focus(int offset)
        {
            for(int i=0;i<Slots;i++){
                int id=(i+offset)%Slots;var m=state.players[id];
                if(m!=null&&m.connected&&m.hp>0)return id;
            }
            return -1;
        }
        void SpawnWave()
        {
            field.BeginWave();
            Array.Clear(state.bolts,0,state.bolts.Length);
            var lead=state.players[Focus(0)];
            for(int i=0;i<5;i++){
                if(i>=state.remaining){state.drones[i]=default;continue;}
                int hp=(state.wave==1?92:i==state.wave+1?156:108);
                hp+=(state.Online-1)*hp/3;
                home[i]=field.Find(i,state.wave,lead.ground,lead.yaw);
                state.drones[i]=new Target{pos=home[i],hp=hp,maxHp=hp,charge=3.55f+i*1.43f,focus=Focus(i)};
                hidden[i]=0;cycle[i]=i;
            }
        }
        public static Vector3 Velocity(InputState cmd,bool busy)
        {
            float sq=cmd.x*cmd.x+cmd.z*cmd.z;
            bool aiming=(cmd.buttons&Scope)!=0;
            float speed=aiming?2.2f:sq>.88f&&!busy&&(cmd.buttons&Trigger)==0?5.55f:3.3f;
            float yaw=cmd.yaw*Rad;
            return new Vector3(cmd.x*Cos(yaw)+cmd.z*Sin(yaw),0,cmd.z*Cos(yaw)-cmd.x*Sin(yaw))
                *(speed/Math.Max(1,(float)Math.Sqrt(sq)));
        }
        public void Tick()
        {
            state.tick++;
            if(state.phase!=Playing||state.Online==0)return;
            if(Focus(0)<0){state.phase=Defeat;return;}
            timer.Tick(Step,true,false,false,false);
            state.time=timer.TimeLeft;
            if(timer.State==Match.Lost){state.phase=Defeat;return;}
            if(timer.NewWave){
                state.wave=timer.Wave;state.remaining=timer.Remaining;
                foreach(var p in state.players)if(p!=null&&p.hp>0)p.hp=Math.Min(100,p.hp+24);
                SpawnWave();
            }
            for(int i=0;i<Slots;i++){
                var p=state.players[i];
                if(p==null)continue;
                var gun=weapons[i];
                invulnerable[i]-=Step;
                sinceInput[i]+=Step;
                if(sinceInput[i]>.35f){input[i].buttons=0;input[i].x=input[i].z=0;}
                var cmd=input[i];
                if(triggerDown[i])cmd.buttons|=Trigger;
                triggerDown[i]=false;
                input[i].buttons&=(Trigger|Scope);
                p.ack=cmd.seq;
                if(cmd.seq>0){p.yaw=cmd.yaw;p.pitch=cmd.pitch;}
                bool alive=p.connected&&p.hp>0;
                if(!alive){
                    p.velocity=default;
                    if(p.hp==0&&p.connected&&(p.revive-=Step)<=0){
                        var buddy=state.players[Focus(0)];
                        float a=buddy.yaw*Rad;
                        var side=new Vector3(Cos(a),0,-Sin(a))*1.45f;
                        p.ground=field.Move(buddy.ground,side);
                        if((p.ground-buddy.ground).sqrMagnitude<.64f)p.ground=field.Move(buddy.ground,side*(-1f));
                        p.revive=0;p.hp=75;invulnerable[i]=2;
                    }
                }else{
                    p.aim=Saturate(p.aim+((cmd.buttons&Scope)!=0?1:-1)*5.8f*Step);
                    if((cmd.buttons&Leap)!=0&&p.air<=0)p.air=.001f;
                    if(p.air>0){p.air+=Step/.68f;if(p.air>=1)p.air=0;}
                    var speed=Velocity(cmd,p.reload>0||p.swap>0);
                    var v=speed-p.velocity;
                    var goal=p.velocity+v.normalized*Math.Min(v.magnitude,Step*(p.air>0?10:27));
                    var old=p.ground;
                    p.ground=field.Move(old,goal*Step);
                    p.velocity=(p.ground-old)/Step;p.velocity.y=0;
                }
                firing[i]=gun.Tick(Step,true,alive&&(cmd.buttons&Trigger)!=0,alive&&(cmd.buttons&Load)!=0,alive&&(cmd.buttons&Change)!=0);
                p.ammo=gun.Ammo;p.reserve=gun.Reserve;p.weapon=gun.Weapon;p.reload=gun.Reload;p.swap=gun.Swap;p.kick=gun.Kick;
            }
            // Advance every weapon clock before a shared kill starts intermission.
            for(int i=0;i<Slots;i++){
                if(firing[i]&&state.players[i]!=null)Shoot(state.players[i]);
                if(state.phase!=Playing)return;
            }
            for(int i=0;i<5;i++)if(state.drones[i].hp>0)Fly(i);
            Projectiles();
        }
        static float Radius(int i,int wave)=>wave>1&&i==wave+1?1.04f:.8f;
        void Shoot(Member p)
        {
            p.shots++;p.hitKind=0;
            float a=p.yaw*Rad,b=p.pitch*Rad;
            var forward=new Vector3(Sin(a)*Cos(b),-Sin(b),Cos(a)*Cos(b));
            var right=new Vector3(Cos(a),0,-Sin(a));
            var up=new Vector3(Sin(a)*Sin(b),Cos(b),Cos(a)*Sin(b));
            var eye=p.Body+Vector3.up*(1.60f-.10f*p.aim);
            var sight=eye+right*(.765f-.255f*p.aim);
            var start=p.Body+Vector3.up*1.37f;
            float max=p.weapon==0?65:24;
            float best=1;
            var target=sight+forward*field.Trace(sight,forward,max);
            for(int i=0;i<5;i++){
                var d=state.drones[i];if(d.hp<=0)continue;
                var v=d.pos-sight;float t=Dot(v,forward);
                if(t<=0||t>max)continue;
                float score=(v-forward*t).magnitude/(Radius(i,state.wave)+Math.Min(1.1f,t*.06f));
                if(score>=best||!field.Clear(sight,d.pos)||!field.Clear(start,d.pos))continue;
                best=score;target=d.pos;
            }
            forward=(target-start).normalized;
            int cue=0;
            for(int j=0;j<(p.weapon==0?1:9);j++){
                float angle=p.shots*2.4f+j*2.39996f;
                float spread=(p.weapon==0?.006f*(1+.15f*p.velocity.magnitude):.096f*(float)Math.Sqrt(j/8f))*(1-.32f*p.aim);
                var dir=(forward+(right*Cos(angle)+up*Sin(angle))*spread).normalized;
                float dist=field.Trace(start,dir,max);
                int id=-1;
                for(int i=0;i<5;i++){
                    var d=state.drones[i];if(d.hp<=0)continue;
                    float contact=ArenaRules.Sphere(start,dir,d.pos,Radius(i,state.wave),dist);
                    if(contact<dist){dist=contact;id=i;}
                }
                if(j==0)p.end=start+dir*dist;
                if(id<0)continue;
                ref var victim=ref state.drones[id];
                victim.hp=Math.Max(0,victim.hp-(p.weapon==0?27:(int)Math.Round(26-15*Saturate((dist-6)/12))));
                if(victim.hp==0){
                    field.Track(id,victim.pos,false);
                    p.kills++;timer.DestroyDrone();
                    foreach(var gun in weapons)gun?.DestroyDrone();
                    state.remaining=timer.Remaining;state.kills=timer.Kills;cue=6;
                    if(timer.State==Match.Won){state.phase=Victory;break;}
                }else if(cue==0)cue=5;
            }
            if(cue>0){p.hit++;p.hitKind=cue;}
        }
        void Fly(int i)
        {
            ref var d=ref state.drones[i];
            var focus=state.players[d.focus];
            if(focus==null||!focus.connected||focus.hp<=0){d.focus=Focus(i);focus=state.players[d.focus];}
            float t=(120-state.time)*(.65f+.09f*state.wave)+i*1.68f;
            var goal=home[i]+new Vector3(2.41f*Sin(t),.54f*Sin(t*1.22f),3.1f*Sin(t*.65f));
            var eye=focus.Body+Vector3.up*1.14f;
            hidden[i]=field.Clear(d.pos,eye)?0:hidden[i]+Step;
            if(hidden[i]>3.2f||(eye-d.pos).sqrMagnitude>32*32){
                home[i]=d.pos=field.Find(i,state.wave,focus.ground,focus.yaw);
                hidden[i]=0;d.charge=2.65f+i*.3f;
            }
            var delta=goal-d.pos;
            var dir=delta.normalized;
            d.pos+=dir*field.Trace(d.pos,dir,Math.Min(delta.magnitude,Step*(d.charge<.92f?.3f:1.9f)),.89f);
            field.Track(i,d.pos,true);
            d.charge-=Step;
            if(d.charge>0)return;
            var v=(eye-d.pos).normalized;
            if(field.Trace(d.pos,v,.65f)>=.65f)for(int j=0;j<state.bolts.Length;j++)if(state.bolts[j].life<=0){
                state.bolts[j]=new Shot{life=4.7f,pos=d.pos+v*.65f,vel=v*(7.45f+state.wave*1.4f)};
                break;
            }
            d.charge=5.95f-.52f*state.wave+.48f*Sin(t);
            d.focus=Focus(++cycle[i]);
        }
        void Projectiles()
        {
            for(int j=0;j<state.bolts.Length;j++){
                ref var s=ref state.bolts[j];
                if(s.life<=0)continue;
                var dir=s.vel.normalized;
                float step=s.vel.magnitude*Step,dist=field.Trace(s.pos,dir,step,.105f);
                int victim=-1;
                for(int i=0;i<Slots;i++){
                    var p=state.players[i];if(p==null||p.hp==0||!p.connected)continue;
                    for(int k=0;k<3;k++){
                        float contact=ArenaRules.Sphere(s.pos,dir,p.Body+Vector3.up*(.36f+.52f*k),.47f,dist);
                        if(contact<dist){dist=contact;victim=i;}
                    }
                }
                if(victim>=0&&invulnerable[victim]<=0){
                    var p=state.players[victim];p.hp=Math.Max(0,p.hp-11-state.wave);
                    invulnerable[victim]=.42f;
                    if(p.hp==0){p.revive=5;p.air=0;}
                }
                s.pos+=s.vel*Step;
                s.life=dist<step||state.remaining==0?0:s.life-Step;
            }
            if(Focus(0)<0)state.phase=Defeat;
        }
    }
}
