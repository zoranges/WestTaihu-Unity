using System;
using System.IO;
using System.Diagnostics;
using System.Net;
using System.Threading;
using UnityEngine;
using WestTaihu;
using static WestTaihu.SquadWire;

static class SquadTest
{
    static int checks;
    static void Check(bool ok,string label){
        if(!ok)throw new Exception("FAILED "+label);
        checks++;
    }
    static void Wait(Func<bool> ok,string label,int ms=5500){
        var w=Stopwatch.StartNew();
        while(!ok()){if(w.ElapsedMilliseconds>ms)throw new Exception("timeout "+label);Thread.Sleep(12);}
        Console.WriteLine("OK "+label);
    }
    static bool Poll(SquadLink link){link.Poll();return link.HasWorld&&link.Online;}
    internal static InputState AimAt(World w,int slot,int seq,int offset=0){
        var p=w.players[slot];
        var cmd=new InputState{seq=seq,buttons=Trigger};
        for(int k=0;k<w.drones.Length;k++){
            var d=w.drones[(k+offset)%w.drones.Length];
            if(d.hp<=0)continue;
            var v=d.pos-(p.Body+Vector3.up*1.6f);
            float length=(float)Math.Sqrt(v.x*v.x+v.z*v.z);
            cmd.yaw=(float)((Math.Atan2(v.x,v.z)-Math.Atan2(.765,length))*180/Math.PI);
            cmd.pitch=(float)Math.Max(-52,Math.Min(45,-Math.Atan2(v.y,length)*180/Math.PI));
            break;
        }
        return cmd;
    }
    static void Sim(byte[] terrain,int place){
        var sim=new SquadMatch(new WalkSurface(terrain));
        var s=sim.state;
        sim.Add(0,"南风");sim.Add(1,"北风");
        using(var empty=Reader(Array.Empty<byte>())){
            if(place==1)Check(sim.Action(0,Place,empty),"bridge");
            Check(!sim.Action(0,Begin,empty),"unready");
            Check(sim.Action(1,Ready,empty),"ready");
            Check(!sim.Action(1,Begin,empty),"only host");
            Check(sim.Action(0,Begin,empty),"start");
            int shots=0;
            for(int tick=1;tick<=5000&&s.phase==Playing;tick++){
                for(int slot=0;slot<2;slot++){
                    var cmd=AimAt(s,slot,tick);
                    using(var r=Reader(Packet(Controls,cmd.Write))){r.ReadByte();sim.Action(slot,Controls,r);}
                }
                sim.Tick();
                if(tick==1)shots=s.players[0].shots;
                if(tick==4)Check(s.players[0].shots==shots,"rate limit");
                if(tick%21==0){
                    var snapshot=s.Encode();
                    Check(snapshot.Length<=MaxPacket,"snapshot budget");
                    using(var r=Reader(snapshot)){r.ReadByte();new World().Read(r);}
                }
            }
            Console.WriteLine("Map {0} kills {1} + {2}, {3} seconds left",place,s.players[0].kills,s.players[1].kills,s.time);
            Check(s.phase==Victory&&s.kills==12&&s.players[0].kills+s.players[1].kills==12,"3 waves team victory");
            Check(sim.Action(0,Back,empty)&&!s.CanStart,"replay clears ready");
            sim.Action(1,Ready,empty);sim.Action(0,Begin,empty);
            for(int n=0;n<4900&&s.phase==Playing;n++)sim.Tick();
            Check(s.phase==Defeat,"unattended failure");
        }
    }
    static void Edges(byte[] terrain){
        var map=new WalkSurface(terrain);
        var sim=new SquadMatch(map);
        var s=sim.state;
        sim.Add(0,"队长");sim.Add(1,"队友");
        using(var empty=Reader(Array.Empty<byte>())){
            sim.Action(1,Ready,empty);
            Check(s.CanStart,"both ready");
            Check(sim.Action(0,Place,empty)&&!s.CanStart,"changing the map clears ready");
            sim.Action(1,Ready,empty);sim.Action(0,Begin,empty);
        }
        foreach(var cmd in new[]{new InputState{seq=1,buttons=Trigger},new InputState{seq=2}}){
            using(var r=Reader(Packet(Controls,cmd.Write))){r.ReadByte();sim.Action(0,Controls,r);}
        }
        for(int j=0;j<12;j++)sim.Tick();
        Check(s.players[0].shots==1&&s.players[0].ammo==23,"one quick tap between ticks");
        var guest=s.players[1];
        guest.hp=0;guest.revive=5;
        for(int j=0;j<195;j++)sim.Tick();
        Check(guest.hp==0&&guest.revive>0,"no early respawn");
        for(int j=0;j<8;j++)sim.Tick();
        Check(guest.hp==75&&guest.revive==0&&(guest.ground-s.players[0].ground).magnitude>.65f,"respawn beside ally");
        s.players[0].hp=guest.hp=0;sim.Tick();
        Check(s.phase==Defeat,"squad wiped");
        var room=new SquadRoom(map,"432101");
        int index=-1;
        using(var r=Reader(Packet(Hello,w=>{w.Write((byte)SquadWire.Version);Text(w,"432101");Text(w,"好友");Text(w,"");}))){
            r.ReadByte();room.Join(r,ref index,0);
        }
        room.Leave(index,1,false);room.Tick(35.9);
        Check(room.State.players[index]!=null&&!room.State.players[index].connected,"seat retained");
        room.Tick(36.1);Check(room.State.players[index]==null,"seat expired");
        Check(SquadLan.Private(IPAddress.Parse("192.168.43.1"))&&!SquadLan.Private(IPAddress.Parse("192.0.2.1")),"LAN only");
        Check(Clean("  A\n中0123456789",6)=="A中01","filter controls and length");
        var full=new World();
        for(int i=0;i<Slots;i++){
            full.players[i]=new Member{name=new string('湖',10)};
            full.chat[i]=new string('文',52);
        }
        for(int j=0;j<full.drones.Length;j++)full.drones[j]=new Target{hp=312,maxHp=312};
        for(int j=0;j<full.bolts.Length;j++)full.bolts[j]=new Shot{life=4.7f};
        var packet=full.Encode();
        Check(packet.Length<=MaxPacket,"max payload");
        using(var r=Reader(packet)){r.ReadByte();new World().Read(r);}
        Console.WriteLine("Four players, chat, five drones, twelve projectiles: {0} bytes",packet.Length);
    }
    static int seq;
    static void RealSockets(byte[] terrain){
        const int port=31883;
        using(var host=new SquadHost(terrain,"584120",port,true)){
            Wait(()=>host.ReadyToJoin,"room listens");
            Check(SquadLan.Discover("584120",()=>false,new IPEndPoint(IPAddress.Loopback,port))=="127.0.0.1","UDP discovery response");
            using(var a=new SquadLink("听风","584120","127.0.0.1",null,port)){
                Wait(()=>Poll(a),"first player");
                using(var bad=new SquadLink("过客","123456","127.0.0.1",null,port))Wait(()=>bad.Problem==2,"wrong PIN rejected");
                using(var b=new SquadLink("追光","584120","127.0.0.1",null,port)){
                    Wait(()=>Poll(b)&&Poll(a)&&a.world.Online==2,"second player");
                    using(var c=new SquadLink("C","584120","127.0.0.1",null,port))
                    using(var d=new SquadLink("D","584120","127.0.0.1",null,port)){
                        Wait(()=>Poll(c)&&Poll(d)&&Poll(a)&&a.world.Online==4,"4 clients");
                        using(var e=new SquadLink("E","584120","127.0.0.1",null,port))Wait(()=>e.Problem==3,"capacity limit");
                    }
                    Wait(()=>Poll(a)&&a.world.Online==2,"party restored");
                    b.Send(Say,"准备出发");b.Send(Ready);
                    Wait(()=>Poll(a)&&a.world.CanStart&&a.world.chat[3].Contains("准备出发"),"chat and ready");
                    a.Send(Begin);
                    Wait(()=>Poll(a)&&Poll(b)&&b.world.phase==Playing&&a.world.phase==Playing,"synchronized start");
                    using(var late=new SquadLink("late","584120","127.0.0.1",null,port))Wait(()=>late.Problem==4,"late join rejected");
                    int slot=b.Slot;
                    var initial=b.world.players[slot].ground;
                    b.Control(new InputState{seq=++seq,z=1,buttons=Leap|Change});
                    Wait(()=>Poll(a)&&a.world.players[slot].air>0&&(a.world.players[slot].ground-initial).magnitude>.15,"jump and movement");
                    Wait(()=>Poll(a)&&a.world.players[slot].weapon==1,"switch");
                    b.Interrupt=true;
                    Wait(()=>Poll(a)&&!a.world.players[slot].connected,"lost connection");
                    Wait(()=>Poll(a)&&Poll(b)&&b.Slot==slot&&a.world.players[slot].connected&&b.world.players[slot].weapon==1,"reconnect keeps slot and loadout");
                    b.Control(new InputState{seq=++seq,buttons=Change});
                    Wait(()=>Poll(a)&&a.world.players[slot].weapon==0,"swap back");
                    Wait(()=>{
                        if(!Poll(b)||!Poll(a))return false;
                        b.Control(AimAt(b.world,slot,++seq));Thread.Sleep(40);
                        return a.world.kills>=1&&a.world.kills==b.world.kills&&a.world.players[slot].ammo<24;
                    },"same kill, shot and ammo",8500);
                    b.Control(new InputState{seq=++seq,buttons=Load});
                    Wait(()=>Poll(a)&&a.world.players[slot].reload>0,"reload");
                }
                Wait(()=>Poll(a)&&a.world.Online==1,"leave");
                host.Dispose();
                Wait(()=>a.Problem==10,"room disband notification");
            }
        }
    }
    static void Main(){
        var data=File.ReadAllBytes("Assets/Campus/terrain.bytes");
        bool refused=false;
        try{
            using(var r=Reader(Packet(Controls,new InputState{seq=1,yaw=float.NaN}.Write))){r.ReadByte();InputState.Read(r);}
        }catch(InvalidDataException){refused=true;}
        Check(refused,"non-finite direction");
        Edges(data);RealSockets(data);
        Sim(data,0);Sim(data,1);
        Console.WriteLine("Squad regression passed {0} checks",checks);
    }
}
