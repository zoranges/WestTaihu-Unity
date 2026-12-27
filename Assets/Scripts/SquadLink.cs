using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using static WestTaihu.SquadWire;

namespace WestTaihu
{
    internal sealed class SquadLink : IDisposable
    {
        public readonly World world=new World();
        public string code {get;private set;}
        readonly string name;
        readonly Queue<byte[]> queue=new Queue<byte[]>();
        readonly object gate=new object();
        readonly SquadHost host;
        readonly int port;
        string address,ticket="";
        volatile bool stop,online;
        volatile int slot=-1,problem;
        byte[] newest;
        public bool Online=>online;
        public bool HasWorld {get;private set;}
        public int Slot=>slot;
        public int Problem=>problem;
        public bool Hosting {get;private set;}
        public bool Cloud {get;private set;}
        public const string Endpoint="wss://8.155.137.222/westtaihu/squad/v8";
        public string Address {get;private set;}
        public SquadLink(string name,string code,string address,byte[] terrain=null,int port=Port,bool cloud=false)
        {
            this.name=name;this.code=code;this.address=address;this.port=port;
            Cloud=cloud;
            Hosting=cloud?code=="":terrain!=null;
            if(!cloud&&terrain!=null){
                host=new SquadHost(terrain,code,port);this.address="127.0.0.1";
            }
            new Thread(Run){Name="WestTaihu client",IsBackground=true}.Start();
        }
        public void Send(byte type,string message=null)
        {
            if(!online)return;
            Push(Packet(type,message==null?(Action<BinaryWriter>)null:b=>Text(b,message)));
        }
        public void Control(InputState cmd)
        {
            if(online)Push(Packet(Controls,cmd.Write));
        }
        void Push(byte[] data)
        {
            lock(gate){if(queue.Count<32)queue.Enqueue(data);}
        }
        public bool Poll()
        {
            byte[] data=Interlocked.Exchange(ref newest,null);
            if(data==null)return false;
            try{
                using(var r=Reader(data)){
                    if(r.ReadByte()!=Snapshot)throw new InvalidDataException();
                    world.Read(r);
                    if(slot<0||world.players[slot]==null)throw new InvalidDataException();
                }
                HasWorld=true;return true;
            }catch(Exception){problem=7;Dispose();return false;}
        }
        public void Dispose(){stop=true;host?.Dispose();}
        // Used by tests to interrupt a real socket without quitting the room.
        internal volatile bool Interrupt;
        ISquadPipe Connect(IPAddress ip)
        {
            if(Cloud)return new SquadWebPipe(new Uri(Endpoint));
            var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp);
            try{
                var pending=socket.BeginConnect(ip,port,null,null);
                using(var signal=pending.AsyncWaitHandle){
                    if(!signal.WaitOne(2400))throw new TimeoutException();
                    socket.EndConnect(pending);
                }
                return new SquadPipe(socket);
            }catch{socket.Dispose();throw;}
        }
        void Run()
        {
            var timer=Stopwatch.StartNew();
            try{
                if(host!=null){
                    Address=SquadLan.LocalAddress();
                    while(!host.ReadyToJoin&&!stop){
                        if(host.Stopped||timer.Elapsed.TotalSeconds>12){problem=6;return;}
                        Thread.Sleep(10);
                    }
                }else if(!Cloud&&String.IsNullOrEmpty(address)){
                    address=SquadLan.Discover(code,()=>stop);
                    if(address==""){problem=2;return;}
                }
                IPAddress ip=null;
                if(!Cloud&&(!IPAddress.TryParse(address,out ip)||!SquadLan.Private(ip))){problem=8;return;}
                if(host==null)Address=address;
                double disconnected=timer.Elapsed.TotalSeconds;
                while(!stop){
                    try{
                        using(var pipe=Connect(ip)){
                                pipe.Send(Packet(Hello,b=>{b.Write((byte)SquadWire.Version);Text(b,code);Text(b,name);Text(b,ticket);}));
                                double last=timer.Elapsed.TotalSeconds,heartbeat=0;
                                bool accepted=false;
                                while(!stop){
                                    if(Interrupt){Interrupt=false;throw new IOException();}
                                    double now=timer.Elapsed.TotalSeconds;
                                    if(now-last>4)throw new TimeoutException();
                                    for(int j=0;j<6;j++){
                                        var data=pipe.Receive();if(data==null)break;
                                        last=now;
                                        using(var r=Reader(data)){
                                            var kind=r.ReadByte();
                                            if(kind==Reject){
                                                int err=r.ReadByte();
                                                if(err==5&&ticket!=""&&now-disconnected<9)throw new IOException();
                                                problem=err;return;
                                            }
                                            if(kind==Welcome&&!accepted){
                                                int index=r.ReadByte();
                                                string assigned=Text(r,6);
                                                if(index>=Slots||assigned.Length!=6||(code!=""&&assigned!=code))throw new InvalidDataException();
                                                code=assigned;
                                                ticket=Text(r,32);End(r);
                                                slot=index;accepted=true;
                                            }else if(kind==Snapshot&&accepted){
                                                Interlocked.Exchange(ref newest,data);
                                                online=true;disconnected=now;
                                            }else throw new InvalidDataException();
                                        }
                                    }
                                    if(pipe.Flush()&&accepted){
                                        byte[] data=null;
                                        lock(gate){if(queue.Count>0)data=queue.Dequeue();}
                                        if(data!=null){pipe.Send(data);heartbeat=now+1;}
                                        else if(now>=heartbeat){pipe.Send(Packet(0));heartbeat=now+1;}
                                    }
                                    Thread.Sleep(4);
                                }
                                if(accepted&&pipe.Flush()){
                                    pipe.Send(Packet(Bye));
                                    for(int i=0;i<35&&!pipe.Flush();i++)Thread.Sleep(5);
                                }
                        }
                    }catch(Exception reason){
                        if(!stop&&Cloud){
#if UNITY_5_3_OR_NEWER
                            UnityEngine.Debug.LogWarning("Squad connection: "+reason.GetBaseException().GetType().Name+" "+reason.GetBaseException().Message);
#else
                            Console.Error.WriteLine("Squad: "+reason.GetBaseException().Message);
#endif
                        }
                        online=false;
                        lock(gate)queue.Clear();
                        if(stop)return;
                        if(ticket==""){problem=9;return;}
                        if(timer.Elapsed.TotalSeconds-disconnected>32){problem=5;return;}
                        for(int j=0;j<7&&!stop;j++)Thread.Sleep(100);
                    }
                }
            }catch(Exception){if(!stop)problem=9;}
            finally{online=false;host?.Dispose();}
        }
    }

    // Use platform TLS validation and WebSocket framing. One read and one write
    // in flight, independent of the Unity synchronization context.
    internal sealed class SquadWebPipe : ISquadPipe
    {
        readonly ClientWebSocket ws=new ClientWebSocket();
        readonly byte[] buffer=new byte[MaxPacket];
        Task<WebSocketReceiveResult> incoming;
        Task outgoing;
        int used;
        public SquadWebPipe(Uri uri)
        {
            try{
                using(var timeout=new CancellationTokenSource(8500)){
                    ws.ConnectAsync(uri,timeout.Token).GetAwaiter().GetResult();
                }
            }catch{ws.Dispose();throw;}
        }
        public bool Flush()
        {
            if(outgoing==null)return true;
            if(!outgoing.IsCompleted)return false;
            outgoing.GetAwaiter().GetResult();outgoing=null;
            return true;
        }
        public void Send(byte[] packet)
        {
            if(!Flush()||packet.Length>MaxPacket)throw new InvalidDataException();
            outgoing=ws.SendAsync(new ArraySegment<byte>(packet),WebSocketMessageType.Binary,true,CancellationToken.None);
        }
        public byte[] Receive()
        {
            if(incoming==null)incoming=ws.ReceiveAsync(new ArraySegment<byte>(buffer,used,buffer.Length-used),CancellationToken.None);
            if(!incoming.IsCompleted)return null;
            var result=incoming.GetAwaiter().GetResult();incoming=null;
            if(result.MessageType!=WebSocketMessageType.Binary)throw new EndOfStreamException();
            used+=result.Count;
            if(!result.EndOfMessage){
                if(used>=MaxPacket)throw new InvalidDataException();
                return null;
            }
            if(used==0)throw new InvalidDataException();
            var data=new byte[used];Buffer.BlockCopy(buffer,0,data,0,used);used=0;
            return data;
        }
        public void Dispose(){ws.Dispose();}
    }
}
