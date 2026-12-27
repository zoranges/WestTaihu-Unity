// Opt-in smoke test for the configured public endpoint, in fresh isolated rooms.
using System;
using System.Diagnostics;
using System.Threading;
using WestTaihu;
using static WestTaihu.SquadWire;

static class SquadCloudTest
{
    static void Wait(Func<bool> ok,string label,int timeout=12500){
        var w=Stopwatch.StartNew();
        while(!ok()){
            if(w.ElapsedMilliseconds>timeout)throw new TimeoutException(label);
            Thread.Sleep(16);
        }
        Console.WriteLine("OK "+label);
    }
    static bool Connected(SquadLink link){
        link.Poll();
        if(link.Problem>0)throw new Exception("room error "+link.Problem);
        return link.HasWorld&&link.Online;
    }
    static SquadLink Join(string name,string pin="")=>new SquadLink(name,pin,"",cloud:true);
    static int Main(){
        try{Run();return 0;}
        catch(Exception e){Console.Error.WriteLine(e.GetType().Name+" "+e.Message);return 1;}
    }
    static void Run(){
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        Console.WriteLine(SquadLink.Endpoint);
        using(var captain=Join("云端甲")){
            Wait(()=>Connected(captain)&&captain.Slot==0&&captain.code.Length==6,"encrypted create");
            using(var isolated=Join("独立小队")){
                Wait(()=>Connected(isolated)&&captain.code!=isolated.code&&isolated.world.Online==1,"second isolated room");
                using(var friend=Join("云端乙",captain.code)){
                    Wait(()=>Connected(friend)&&Connected(captain)&&captain.world.Online==2,"join");
                    using(var c=Join("云端丙",captain.code))
                    using(var d=Join("云端丁",captain.code)){
                        Wait(()=>Connected(c)&&Connected(d)&&Connected(captain)&&captain.world.Online==4,"four public connections");
                        using(var fifth=Join("测试",captain.code))Wait(()=>fifth.Problem==3,"capacity limit");
                    }
                    Wait(()=>Connected(captain)&&captain.world.Online==2,"two peers offline");
                    Wait(()=>Connected(captain)&&captain.world.players[2]==null&&captain.world.players[3]==null,"both seats released",38500);
                    captain.Send(Place);
                    Wait(()=>Connected(friend)&&friend.world.place==1,"bridge selected");
                    friend.Send(Say,"守住文思桥");friend.Send(Ready);
                    Wait(()=>Connected(captain)&&captain.world.chat[3].Contains("守住文思桥")&&captain.world.CanStart,"ready and chat");
                    if(!Connected(isolated)||isolated.world.chatId!=0||isolated.world.Online!=1)throw new Exception("cross-room data");
                    captain.Send(Begin);
                    Wait(()=>Connected(captain)&&Connected(friend)&&friend.world.phase==Playing&&captain.world.phase==Playing,"start");
                    int slot=friend.Slot,seq=0;
                    friend.Control(new InputState{seq=++seq,buttons=Change|Leap,z=1});
                    Wait(()=>Connected(captain)&&captain.world.players[slot].weapon==1,"remote weapon change");
                    friend.Interrupt=true;
                    Wait(()=>Connected(captain)&&!captain.world.players[slot].connected,"disconnect");
                    Wait(()=>Connected(captain)&&Connected(friend)&&captain.world.players[slot].connected&&friend.Slot==slot&&friend.world.players[slot].weapon==1,"auto-rejoin");
                    friend.Control(new InputState{seq=++seq,buttons=Change});
                    Wait(()=>Connected(captain)&&captain.world.players[slot].weapon==0,"return to carbine");
                    Wait(()=>{
                        Connected(captain);Connected(friend);
                        if(friend.world.phase==Playing)friend.Control(SquadTest.AimAt(friend.world,slot,++seq));
                        if(captain.world.phase==Playing)captain.Control(SquadTest.AimAt(captain.world,0,++seq));
                        Thread.Sleep(37);
                        return captain.world.phase==Victory&&friend.world.phase==Victory&&captain.world.kills==12&&friend.world.kills==12;
                    },"12 kills and shared victory",75000);
                    captain.Send(Back);
                    Wait(()=>Connected(friend)&&friend.world.phase==Waiting&&!friend.world.CanStart,"lobby reset");
                    captain.Dispose();
                    Wait(()=>friend.Problem==10,"closed by captain");
                }
            }
        }
        Thread.Sleep(260);
    }
}
