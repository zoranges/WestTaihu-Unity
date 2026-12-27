// QA teammate for the APK on the dedicated emulator. Only contacts the local
// adb forward by default, or the configured game server with --cloud.
using System;
using System.Diagnostics;
using System.Threading;
using WestTaihu;
using static WestTaihu.SquadWire;

static class SquadPeer
{
    static int Main(string[] args)
    {
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        bool cloud=Array.IndexOf(args,"--cloud")>=0;
        args=Array.FindAll(args,a=>a!="--cloud");
        if(args.Length<1||args.Length>2||args[0].Length!=6)throw new ArgumentException("Supply the six digit QA room code");
        var clock=Stopwatch.StartNew();
        int role=args.Length==2?int.Parse(args[1]):0;
        string[] names={"南风23","南风23","松影16","湖光52"};
        string[] radio={"准备出发","准备出发","我守左侧","右侧交给我"};
        using(var peer=new SquadLink(names[role],args[0],"127.0.0.1",cloud:cloud)){
            int seq=0,kills=-1;
            bool joined=false,started=false,won=false;
            double t0=0;
            while(clock.Elapsed.TotalSeconds<170){
                if(peer.Problem>0)throw new Exception("Peer error "+peer.Problem);
                var w=peer.world;
                if(peer.Poll()&&peer.Online){
                    if(w.phase==Waiting){
                        if(won){Console.WriteLine("RETURN");peer.Dispose();Thread.Sleep(300);return 0;}
                        if(!joined){
                            if(w.leader==peer.Slot)throw new Exception("Expected an Android host");
                            joined=true;peer.Send(Say,radio[role]);peer.Send(Ready);
                        }
                        if(w.CanStart&&!started&&(role==0||w.Online==4))Console.WriteLine("READY");
                    }
                    if(w.phase==Playing){
                        if(!started){t0=clock.Elapsed.TotalSeconds;started=true;Console.WriteLine("START "+w.place);}
                        double t=clock.Elapsed.TotalSeconds-t0;
                        var cmd=SquadTest.AimAt(w,peer.Slot,++seq,Math.Max(0,role-1));
                        if(role>0){
                            cmd.buttons=0;
                            if(t<1.6){
                                cmd.yaw=0;cmd.z=.97f;cmd.x=peer.Slot==1?-.21f:peer.Slot==2?-.15f:.12f;
                                if(t>.48*role&&t<.48*role+.13)cmd.buttons=Leap;
                            }else if(t>3.35&&t<4.3&&role==2)cmd.buttons=Scope;
                            else if(t>=4.3+.33*role)cmd.buttons=Trigger;
                        }else if(t<1.35){cmd.yaw=0;cmd.z=.94f;cmd.x=-.28f;cmd.buttons=(byte)(t>.55&&t<.68?Leap:0);}
                        else if(t<2.25){cmd.yaw=0;cmd.buttons=0;}
                        peer.Control(cmd);
                        if(w.kills!=kills){
                            kills=w.kills;
                            Console.WriteLine("wave={0} kills={1} time={2:F2} shots={3}+{4}",w.wave,kills,w.time,
                                w.players[w.leader].shots,w.players[peer.Slot].shots);
                            if(kills==7&&role<=1)peer.Send(Say,"最后一波，一起守住！");
                        }
                    }
                    if(w.phase==Defeat)throw new Exception("Defeat");
                    if(!won&&w.phase==Victory){
                        if(w.kills!=12||w.Online!=(role==0?2:4)||w.players[peer.Slot].shots<1){
                            Console.Error.WriteLine("Unexpected victory");
                            return 2;
                        }
                        if(role>0)Console.WriteLine("SCORE {0} {1} {2} {3}",w.players[0].kills,w.players[1].kills,w.players[2].kills,w.players[3].kills);
                        won=true;Console.WriteLine("VICTORY {0} host {1} peer {2} remaining {3:F2}",w.kills,
                            w.players[w.leader].kills,w.players[peer.Slot].kills,w.time);
                    }
                }
                Thread.Sleep(12);
            }
            throw new TimeoutException("Round not completed");
        }
    }
}
