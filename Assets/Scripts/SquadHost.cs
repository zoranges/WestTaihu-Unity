using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Text;
using static WestTaihu.SquadWire;

namespace WestTaihu
{
    // LAN is deliberately local. No public listener is opened by a single-player game.
    internal static class SquadLan
    {
        public static bool Private(IPAddress ip)
        {
            if(ip.AddressFamily!=AddressFamily.InterNetwork)return false;
            var b=ip.GetAddressBytes();
            return b[0]==10||b[0]==127||(b[0]==192&&b[1]==168)||(b[0]==172&&b[1]>=16&&b[1]<=31)
                ||(b[0]==169&&b[1]==254);
        }
        public static string LocalAddress()
        {
            // A hotspot can keep the mobile uplink as its default route.
            // Prefer the address that guests can use on the wireless interface.
            try{
                foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
                    string name=nic.Name.ToLowerInvariant();
                    if(!name.StartsWith("wlan")&&!name.StartsWith("ap")&&!name.StartsWith("swlan")&&!name.StartsWith("softap"))continue;
                    foreach(var addr in nic.GetIPProperties().UnicastAddresses)
                        if(Private(addr.Address)&&!IPAddress.IsLoopback(addr.Address))return addr.Address.ToString();
                }
            }catch(Exception){} // Android versions vary in their interface access.
            // UDP connect selects the outgoing route without sending a datagram.
            try{
                using(var s=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp)){
                    s.Connect(IPAddress.Parse("192.0.2.1"),Port);
                    var ip=((IPEndPoint)s.LocalEndPoint).Address;
                    if(Private(ip))return ip.ToString();
                }
            }catch(SocketException){}
            return "127.0.0.1";
        }
        public static string Discover(string code,Func<bool> stop,IPEndPoint testTarget=null)
        {
            using(var search=new UdpClient(0)){
                search.EnableBroadcast=true;
                var data=Encoding.ASCII.GetBytes(Discovery+code);
                var answer=Discovery+"ok "+code;
                var endpoint=new IPEndPoint(IPAddress.Any,0);
                var targets=new List<IPEndPoint>();
                int port=testTarget?.Port??Port;
                if(testTarget!=null)targets.Add(testTarget);
                else{
                    targets.Add(new IPEndPoint(IPAddress.Broadcast,port));
                    var address=IPAddress.Parse(LocalAddress()).GetAddressBytes();
                    if(address[0]!=127){
                        address[3]=255;targets.Add(new IPEndPoint(new IPAddress(address),port));
                    }
                }
                for(int j=0;j<5&&!stop();j++){
                    foreach(var target in targets)try{search.Send(data,data.Length,target);}catch(SocketException){}
                    for(int i=0;i<12&&!stop();i++){
                        if(search.Client.Poll(40000,SelectMode.SelectRead)){
                            var reply=search.Receive(ref endpoint);
                            if(endpoint.Port==port&&Private(endpoint.Address)&&reply.Length==answer.Length&&Encoding.ASCII.GetString(reply)==answer)
                                return endpoint.Address.ToString();
                        }
                    }
                }
            }
            return "";
        }
    }

    // All sockets are nonblocking on the worker. Keep partial reads/writes and bound
    // both packet size and queues so a stalled receiver cannot freeze the match.
    internal interface ISquadPipe : IDisposable
    {
        bool Flush();
        void Send(byte[] data);
        byte[] Receive();
    }
    internal sealed class SquadPipe : ISquadPipe
    {
        readonly Socket s;
        readonly byte[] buf=new byte[MaxPacket+2];
        byte[] frame;
        int n,sent;
        public SquadPipe(Socket socket){s=socket;s.NoDelay=true;s.Blocking=false;}
        public void Dispose(){s.Close();}
        public bool Free=>frame==null;
        static bool Again(SocketException e)=>e.SocketErrorCode==SocketError.WouldBlock||e.SocketErrorCode==SocketError.TryAgain;
        public bool Flush()
        {
            if(frame==null)return true;
            try{
                int written=s.Send(frame,sent,frame.Length-sent,SocketFlags.None);
                if(written==0)throw new EndOfStreamException();
                sent+=written;
                if(sent==frame.Length){frame=null;sent=0;}
            }catch(SocketException e)when(Again(e)){}
            return Free;
        }
        public void Send(byte[] data)
        {
            if(!Free||data.Length<1||data.Length>MaxPacket)throw new InvalidDataException();
            frame=new byte[data.Length+2];frame[0]=(byte)data.Length;frame[1]=(byte)(data.Length>>8);
            Buffer.BlockCopy(data,0,frame,2,data.Length);Flush();
        }
        public byte[] Receive()
        {
            for(;;){
                int len=n>=2?buf[0]+(buf[1]<<8):0;
                if(n>=2&&(len<1||len>MaxPacket))throw new InvalidDataException();
                if(n>=2+len){
                    var data=new byte[len];Buffer.BlockCopy(buf,2,data,0,len);
                    n-=len+2;Buffer.BlockCopy(buf,len+2,buf,0,n);
                    return data;
                }
                if(!s.Poll(0,SelectMode.SelectRead))return null;
                try{
                    int count=s.Receive(buf,n,buf.Length-n,SocketFlags.None);
                    if(count<=0)throw new EndOfStreamException();
                    n+=count;
                }catch(SocketException e)when(Again(e)){return null;}
            }
        }
    }
    internal sealed class SquadRoom
    {
        public readonly SquadMatch sim;
        public readonly string code;
        readonly string[] tickets=new string[Slots];
        readonly double[] expires=new double[Slots],talk=new double[Slots];
        public int revision;
        public World State=>sim.state;
        public SquadRoom(WalkSurface surface,string code){sim=new SquadMatch(surface);this.code=code;}
        public static string NewCode()=>(100000+BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(),0)%900000).ToString();
        public byte[] Join(BinaryReader r,ref int index,double now,bool creating=false)
        {
            if(r.ReadByte()!=SquadWire.Version)return Packet(Reject,b=>b.Write((byte)1));
            var pin=Text(r,6);var nick=Clean(Text(r,10),10);var key=Text(r,32);End(r);
            if((creating?pin!=""||key!="":pin!=code)||nick.Length==0)return Packet(Reject,b=>b.Write((byte)2));
            if(key.Length>0){
                for(int i=0;i<Slots;i++)if(tickets[i]==key&&State.players[i]!=null&&!State.players[i].connected&&now<=expires[i]){
                    index=i;State.players[i].connected=true;break;
                }
                if(index<0)return Packet(Reject,b=>b.Write((byte)5));
            }else{
                if(State.phase!=Waiting)return Packet(Reject,b=>b.Write((byte)4));
                for(int i=0;i<Slots;i++)if(State.players[i]==null){index=i;break;}
                if(index<0)return Packet(Reject,b=>b.Write((byte)3));
                sim.Add(index,nick);tickets[index]=Key();talk[index]=0;
                if(State.players[State.leader]==null)State.leader=index;
            }
            revision++;
            int slot=index;
            return Packet(Welcome,b=>{b.Write((byte)slot);Text(b,code);Text(b,tickets[slot]);});
        }
        public void Receive(int i,byte kind,BinaryReader r,double now)
        {
            if(kind==Say){if(now<talk[i])return;talk[i]=now+.65;}
            if(sim.Action(i,kind,r))revision++;
        }
        public void Leave(int i,double now,bool explicitLeave)
        {
            if(i<0)return;
            sim.Detach(i);
            expires[i]=explicitLeave?now:now+35;
            if(explicitLeave)Remove(i);
            revision++;
        }
        void Remove(int i)
        {
            State.players[i]=null;tickets[i]=null;expires[i]=0;
            if(i==State.leader)for(int n=0;n<Slots;n++)if(State.players[n]!=null&&State.players[n].connected){
                State.leader=n;State.players[n].ready=false;break;
            }
        }
        public void Tick(double now)
        {
            for(int i=0;i<Slots;i++)if(State.players[i]!=null&&!State.players[i].connected&&now>=expires[i])Remove(i);
            if(State.players[State.leader]==null&&State.Online>0)Remove(State.leader);
            sim.Tick();
        }
    }
    internal sealed class SquadHost : IDisposable
    {
        sealed class Guest
        {
            public SquadPipe pipe;
            public int slot=-1;
            public double last,nextBudget;
            public int count;
            public bool closing;
        }
        readonly List<Guest> guests=new List<Guest>();
        readonly byte[] terrain;
        readonly string pin;
        readonly int port;
        readonly bool loopback;
        volatile bool stop;
        public volatile bool ReadyToJoin,Stopped;
        public string Failure {get;private set;}
        public SquadHost(byte[] bytes,string pin,int port=Port,bool loopback=false)
        {
            this.pin=pin;this.port=port;this.loopback=loopback;terrain=bytes;
            new Thread(Run){IsBackground=true,Name="WestTaihu room"}.Start();
        }
        public void Dispose(){stop=true;}
        void Run()
        {
            TcpListener listener=null;
            UdpClient discovery=null;
            try{
                var room=new SquadRoom(new WalkSurface(terrain),pin);
                var ip=loopback?IPAddress.Loopback:IPAddress.Any;
                listener=new TcpListener(ip,port);listener.Start(8);
                try{discovery=new UdpClient(new IPEndPoint(ip,port));}catch(SocketException){}
                var reply=Encoding.ASCII.GetBytes(Discovery+"ok "+pin);
                var request=Discovery+pin;
                var timer=Stopwatch.StartNew();
                double next=0,publish=0;
                int seen=-1;
                ReadyToJoin=true;
                while(!stop){
                    double now=timer.Elapsed.TotalSeconds;
                    if(listener.Pending()){
                        var s=listener.AcceptSocket();
                        if(guests.Count>=10||!SquadLan.Private(((IPEndPoint)s.RemoteEndPoint).Address))s.Close();
                        else guests.Add(new Guest{pipe=new SquadPipe(s),last=now,nextBudget=now+1});
                    }
                    if(discovery!=null)try{
                        for(int i=0;i<6&&discovery.Available>0;i++){
                            var addr=new IPEndPoint(IPAddress.Any,0);
                            var bytes=discovery.Receive(ref addr);
                            if(bytes.Length==request.Length&&SquadLan.Private(addr.Address)&&Encoding.ASCII.GetString(bytes)==request)
                                discovery.Send(reply,reply.Length,addr);
                        }
                    }catch(SocketException){}
                    for(int j=guests.Count-1;j>=0;j--){
                        var g=guests[j];bool intentional=false;
                        try{
                            if(now-g.last>(g.slot<0?5:6))throw new TimeoutException();
                            if(now>=g.nextBudget){g.nextBudget=now+1;g.count=0;}
                            if(!g.pipe.Flush())continue;
                            if(g.closing)throw new EndOfStreamException();
                            for(int k=0;k<6;k++){
                                byte[] data=g.pipe.Receive();if(data==null)break;
                                if(++g.count>75)throw new InvalidDataException();
                                g.last=now;
                                using(var r=Reader(data)){
                                    var kind=r.ReadByte();
                                    if(g.slot<0){
                                        if(kind!=Hello)throw new InvalidDataException();
                                        var response=room.Join(r,ref g.slot,now);
                                        g.pipe.Send(response);g.closing=g.slot<0;break;
                                    }
                                    if(kind==Bye){intentional=true;throw new EndOfStreamException();}
                                    room.Receive(g.slot,kind,r,now);
                                }
                            }
                        }catch(Exception){
                            room.Leave(g.slot,now,intentional);g.pipe.Dispose();guests.RemoveAt(j);
                        }
                    }
                    if(now-next>.25)next=now;
                    while(now>=next){room.Tick(now);next+=SquadMatch.Step;}
                    if(now>=publish||seen!=room.revision){
                        seen=room.revision;publish=now+(room.State.phase==Playing?.049:.32);
                        var packet=room.State.Encode();
                        foreach(var g in guests)if(g.slot>=0&&!g.closing&&g.pipe.Free){
                            try{g.pipe.Send(packet);}catch(Exception){g.closing=true;}
                        }
                    }
                    Thread.Sleep(room.State.phase==Playing?3:10);
                }
            }catch(Exception e){Failure=e.GetType().Name;}
            finally{
                // An explicit disband should not leave peers retrying for 32 s.
                var closed=Packet(Reject,b=>b.Write((byte)10));
                foreach(var g in guests){
                    try{if(stop&&g.slot>=0&&g.pipe.Flush())g.pipe.Send(closed);}catch(Exception){}
                    g.pipe.Dispose();
                }
                discovery?.Close();listener?.Stop();Stopped=true;
            }
        }
    }
}
