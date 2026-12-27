using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Threading.Channels;
using WestTaihu;
using static WestTaihu.SquadWire;

var builder=WebApplication.CreateSlimBuilder(args);
builder.WebHost.ConfigureKestrel(k=>{
    k.Listen(IPAddress.Loopback,31708);
    k.Limits.MaxConcurrentConnections=112;
    k.Limits.MaxConcurrentUpgradedConnections=80;
    k.Limits.MaxRequestBodySize=0;
    k.AddServerHeader=false;
});
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.Services.AddSingleton<Rooms>();
builder.Services.AddHostedService<Rooms>(services=>services.GetRequiredService<Rooms>());
var app=builder.Build();
app.UseWebSockets(new WebSocketOptions{KeepAliveInterval=TimeSpan.FromSeconds(15)});
app.MapGet("/westtaihu/squad/health",()=>Results.Text("westtaihu-squad v8 ready\n","text/plain"));
app.MapGet("/westtaihu/squad/v8",async (HttpContext http,Rooms rooms)=>{
    if(!http.WebSockets.IsWebSocketRequest||http.Request.Headers.ContainsKey("Origin")||http.Request.QueryString.HasValue){
        http.Response.StatusCode=400;return;
    }
    using var web=await http.WebSockets.AcceptWebSocketAsync();
    await rooms.Handle(web,http.RequestAborted);
});
app.Run();

// One simulation worker owns the spatial query caches. Socket I/O and stalled
// players never hold the room lock. Slow clients keep the newest full snapshot.
sealed class Rooms : BackgroundService
{
    sealed class Player
    {
        public int slot=-1;
        public Game game;
        public readonly Channel<byte[]> send=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(1){
            FullMode=BoundedChannelFullMode.DropOldest,SingleReader=true,AllowSynchronousContinuations=false
        });
    }
    sealed class Game(SquadRoom room)
    {
        public readonly SquadRoom room=room;
        public readonly HashSet<Player> peers=new();
        public double nextPublish;
        public int rev=-1;
        public bool closed;
    }

    readonly Dictionary<string,Game> games=new();
    readonly object gate=new();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly WalkSurface terrain=new(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"terrain.bytes")));
    double Now=>clock.Elapsed.TotalSeconds;
    static byte[] Error(byte id)=>Packet(Reject,w=>w.Write(id));

    byte[] Enter(Player p,byte[] bytes)
    {
        using var r=Reader(bytes);
        if(r.ReadByte()!=Hello||r.ReadByte()!=SquadWire.Version)return Error(1);
        string pin=Text(r,6);
        r.BaseStream.Position=1;
        lock(gate){
            bool create=pin=="";
            Game game;
            if(create){
                if(games.Count>=16)return Error(11);
                do{pin=SquadRoom.NewCode();}while(games.ContainsKey(pin));
                game=new Game(new SquadRoom(terrain,pin));
            }else if(!games.TryGetValue(pin,out game)){
                r.ReadByte();Text(r,6);Text(r,10);
                return Text(r,32).Length==0?Error((byte)2):Error((byte)5);
            }
            int id=-1;
            var response=game.room.Join(r,ref id,Now,create);
            if(id>=0){
                if(create)games.Add(pin,game);
                p.game=game;p.slot=id;game.peers.Add(p);
            }
            return response;
        }
    }
    void Disband(Game game)
    {
        if(game.closed)return;
        game.closed=true;
        games.Remove(game.room.code);
        foreach(var p in game.peers){
            p.send.Writer.TryWrite(Error(10));
            p.send.Writer.TryComplete();
        }
    }
    void Detach(Player p,bool voluntary)
    {
        lock(gate){
            var game=p.game;
            if(game==null)return;
            game.peers.Remove(p);
            if(!game.closed){
                game.room.Leave(p.slot,Now,voluntary);
                if(p.slot==0&&voluntary)Disband(game);
            }
            p.send.Writer.TryComplete();
        }
    }
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromMilliseconds(25));
        double next=Now;
        while(await timer.WaitForNextTickAsync(stopping)){
            double t=Now;
            if(t-next>.25)next=t;
            lock(gate){
                while(t>=next){
                    foreach(var game in games.Values.ToArray()){
                        try{
                            game.room.Tick(t);
                            if(game.room.State.players[0]==null){Disband(game);continue;}
                            if(game.peers.Count==0||t<game.nextPublish&&game.rev==game.room.revision)continue;
                            game.rev=game.room.revision;
                            game.nextPublish=t+(game.room.State.phase==Playing?.042:.30);
                            var data=game.room.State.Encode();
                            foreach(var player in game.peers)player.send.Writer.TryWrite(data);
                        }catch(Exception e){
                            Console.Error.WriteLine("Room stopped: "+e.GetType().Name);Disband(game);
                        }
                    }
                    next+=.025;
                }
            }
        }
    }

    static async Task<byte[]> ReadPacket(WebSocket ws,byte[] buffer,CancellationToken token)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(7));
        int n=0;
        for(int j=0;j<16&&n<buffer.Length;j++){
            var m=await ws.ReceiveAsync(buffer.AsMemory(n),timeout.Token);
            if(m.MessageType!=WebSocketMessageType.Binary)throw new EndOfStreamException();
            n+=m.Count;
            if(m.EndOfMessage&&n>0)return buffer.AsSpan(0,n).ToArray();
        }
        throw new InvalidDataException();
    }
    static async Task WritePacket(WebSocket ws,byte[] packet,CancellationToken token)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(4));
        await ws.SendAsync(packet.AsMemory(),WebSocketMessageType.Binary,true,timeout.Token);
    }
    static async Task Finish(WebSocket ws,CancellationToken token)
    {
        if(ws.State!=WebSocketState.Open&&ws.State!=WebSocketState.CloseReceived)return;
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(2000);
        await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"",timeout.Token);
    }
    static async Task SendLoop(Player p,WebSocket ws,CancellationTokenSource session)
    {
        try{
            await foreach(byte[] packet in p.send.Reader.ReadAllAsync(session.Token)){
                await WritePacket(ws,packet,session.Token);
            }
            // Complete the WS close handshake after the final room event.
            // Cancelling a pending read here would abort the socket prematurely.
            await Finish(ws,session.Token);
        }catch(Exception e)when(e is IOException or WebSocketException or OperationCanceledException or InvalidOperationException){
            session.Cancel();
        }
    }
    public async Task Handle(WebSocket ws,CancellationToken request)
    {
        using var session=CancellationTokenSource.CreateLinkedTokenSource(request);
        session.CancelAfter(TimeSpan.FromHours(4));
        var p=new Player();
        bool voluntary=false;
        Task sender=null;
        var buffer=new byte[256];
        try{
            var greeting=await ReadPacket(ws,buffer,session.Token);
            var answer=Enter(p,greeting);
            await WritePacket(ws,answer,session.Token);
            if(p.slot<0){await Finish(ws,session.Token);return;}
            sender=SendLoop(p,ws,session);
            double end=Now+1;
            int count=0;
            while(!session.IsCancellationRequested){
                var msg=await ReadPacket(ws,buffer,session.Token);
                if(Now>=end){count=0;end=Now+1;}
                if(++count>75)break;
                using var r=Reader(msg);
                byte kind=r.ReadByte();
                if(kind==Bye){End(r);voluntary=true;break;}
                if(kind>Place)break;
                lock(gate){
                    if(p.game.closed)break;
                    p.game.room.Receive(p.slot,kind,r,Now);
                }
            }
        }catch(Exception e)when(e is IOException or InvalidDataException or WebSocketException or OperationCanceledException
                                   or ArgumentException or InvalidOperationException){}
        finally{
            Detach(p,voluntary);
            if(sender!=null)await sender;
        }
    }
}
