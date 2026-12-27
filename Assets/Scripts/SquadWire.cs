using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace WestTaihu
{
    // One framed, little-endian protocol for the in-phone host and the standalone server.
    // Clients send controls, never health, positions, scores, damage or target IDs.
    internal static class SquadWire
    {
        public const int Port=31687, MaxPacket=4096, Version=8, Slots=4;
        public const byte Hello=1,Controls=2,Ready=3,Begin=4,Say=5,Back=6,Place=7,Bye=8,
            Welcome=20,Snapshot=21,Reject=22;
        public const byte Waiting=0,Playing=1,Victory=2,Defeat=3;
        public const byte Trigger=1,Scope=2,Leap=4,Load=8,Change=16;
        public const string Discovery="WestTaihu/8 ";
        public static string Clean(string value,int limit)
        {
            if(String.IsNullOrEmpty(value))return "";
            var b=new StringBuilder(limit);
            foreach(char c in value){
                if(b.Length==limit)break;
                if((c>=' '&&c<='~')||(c>='\u4e00'&&c<='\u9fff')||"。，！、？·…：".IndexOf(c)>=0)b.Append(c);
            }
            return b.ToString().Trim();
        }
        public static string Key()=>Guid.NewGuid().ToString("N");
        public static byte[] Packet(byte kind,Action<BinaryWriter> encode=null)
        {
            using(var m=new MemoryStream(256))
            using(var b=new BinaryWriter(m)){
                b.Write(kind);encode?.Invoke(b);
                if(m.Length>MaxPacket)throw new InvalidDataException();
                return m.ToArray();
            }
        }
        public static BinaryReader Reader(byte[] data)=>new BinaryReader(new MemoryStream(data,false),new UTF8Encoding(false,true));
        public static void End(BinaryReader r)
        {
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException();
        }
        public static string Text(BinaryReader r,int limit)
        {
            int n=r.ReadByte();
            if(n>limit*3)throw new InvalidDataException();
            var data=r.ReadBytes(n);
            if(data.Length!=n)throw new EndOfStreamException();
            string s=new UTF8Encoding(false,true).GetString(data);
            if(s.Length>limit)throw new InvalidDataException();
            return s;
        }
        public static void Text(BinaryWriter b,string s)
        {
            byte[] data=Encoding.UTF8.GetBytes(s??"");
            if(data.Length>255)throw new InvalidDataException();
            b.Write((byte)data.Length);b.Write(data);
        }
        public static float Number(BinaryReader r,float limit)
        {
            float value=r.ReadSingle();
            if(!(value>=-limit&&value<=limit))throw new InvalidDataException();
            return value;
        }
        static Vector3 Vec(BinaryReader r)=>new Vector3(Number(r,5000),Number(r,5000),Number(r,5000));
        static void Vec(BinaryWriter b,Vector3 v){b.Write(v.x);b.Write(v.y);b.Write(v.z);}

        public struct InputState
        {
            public int seq;
            public float x,z,yaw,pitch;
            public byte buttons;
            public void Write(BinaryWriter b)
            {
                b.Write(seq);b.Write(x);b.Write(z);b.Write(yaw);b.Write(pitch);b.Write(buttons);
            }
            public static InputState Read(BinaryReader r)
            {
                var v=new InputState{seq=r.ReadInt32(),x=Number(r,1),z=Number(r,1),
                    yaw=Number(r,720),pitch=Number(r,56),buttons=r.ReadByte()};
                if(v.seq<1||v.pitch>47||v.buttons>31)throw new InvalidDataException();
                return v;
            }
        }
        public sealed class Member
        {
            public string name="";
            public bool connected,ready;
            public int hp=100,weapon,ammo=24,reserve=120,kills,ack,shots,hit,hitKind;
            public float yaw,pitch=-1.4f,air,aim,reload,swap,kick,revive;
            public Vector3 ground,velocity,end;
            public Vector3 Body=>ground+Vector3.up*(3.72f*air*(1-air));
            public void Write(BinaryWriter b)
            {
                Text(b,name);b.Write(connected);b.Write(ready);b.Write((byte)hp);b.Write((byte)weapon);
                b.Write((byte)ammo);b.Write((byte)reserve);b.Write((byte)kills);
                b.Write(ack);b.Write(shots);b.Write(hit);b.Write((byte)hitKind);
                b.Write(yaw);b.Write(pitch);b.Write(air);b.Write(aim);b.Write(reload);
                b.Write(swap);b.Write(kick);b.Write(revive);
                Vec(b,ground);Vec(b,velocity);Vec(b,end);
            }
            public void Read(BinaryReader r)
            {
                name=Text(r,10);connected=r.ReadBoolean();ready=r.ReadBoolean();
                hp=r.ReadByte();weapon=r.ReadByte();ammo=r.ReadByte();reserve=r.ReadByte();kills=r.ReadByte();
                ack=r.ReadInt32();shots=r.ReadInt32();hit=r.ReadInt32();hitKind=r.ReadByte();
                yaw=Number(r,720);pitch=Number(r,56);air=Number(r,1);aim=Number(r,1);
                reload=Number(r,1);swap=Number(r,1);kick=Number(r,1);revive=Number(r,8);
                ground=Vec(r);velocity=Vec(r);end=Vec(r);
                if(weapon>1||hp>100||ammo>24||reserve>120||kills>12||hitKind>6)throw new InvalidDataException();
            }
        }
        public struct Target {public Vector3 pos; public int hp,maxHp,focus;public float charge;}
        public struct Shot {public Vector3 pos,vel;public float life;}
        public sealed class World
        {
            public int tick,epoch,leader,place,phase,wave=1,kills,remaining=3;
            public float time=120;
            public readonly Member[] players=new Member[Slots];
            public readonly Target[] drones=new Target[5];
            public readonly Shot[] bolts=new Shot[12];
            public readonly string[] chat=new string[4];
            public int chatId;
            public int Online {get {int n=0;foreach(var p in players)if(p!=null&&p.connected)n++;return n;}}
            public bool CanStart {
                get {
                    if(phase!=Waiting||Online<2)return false;
                    for(int i=0;i<Slots;i++)if(i!=leader&&players[i]!=null&&players[i].connected&&!players[i].ready)return false;
                    return true;
                }
            }
            public byte[] Encode()=>Packet(Snapshot,b=>{
                b.Write(tick);b.Write(epoch);b.Write((byte)leader);b.Write((byte)place);
                b.Write((byte)phase);b.Write((byte)wave);b.Write((byte)kills);b.Write((byte)remaining);
                b.Write(time);
                foreach(var p in players){b.Write(p!=null);p?.Write(b);}
                foreach(var d in drones){
                    b.Write((ushort)d.hp);if(d.hp<=0)continue;
                    b.Write((ushort)d.maxHp);Vec(b,d.pos);b.Write((byte)d.focus);b.Write(d.charge);
                }
                foreach(var s in bolts){
                    b.Write(s.life>0);if(s.life<=0)continue;
                    Vec(b,s.pos);Vec(b,s.vel);b.Write(s.life);
                }
                b.Write(chatId);foreach(var msg in chat)Text(b,msg);
            });
            public void Read(BinaryReader r)
            {
                tick=r.ReadInt32();epoch=r.ReadInt32();leader=r.ReadByte();place=r.ReadByte();
                phase=r.ReadByte();wave=r.ReadByte();kills=r.ReadByte();remaining=r.ReadByte();time=Number(r,120);
                if(leader>=Slots||place>1||phase>Defeat||wave<1||wave>3||kills>12||remaining>5||time<0)throw new InvalidDataException();
                for(int i=0;i<Slots;i++){
                    if(!r.ReadBoolean()){players[i]=null;continue;}
                    (players[i]??(players[i]=new Member())).Read(r);
                }
                for(int i=0;i<drones.Length;i++){
                    int hp=r.ReadUInt16();
                    drones[i]=hp==0?default:new Target{hp=hp,maxHp=r.ReadUInt16(),pos=Vec(r),focus=r.ReadByte(),charge=Number(r,16)};
                    if(hp>0&&(drones[i].focus>=Slots||drones[i].maxHp<hp))throw new InvalidDataException();
                }
                for(int i=0;i<bolts.Length;i++)bolts[i]=!r.ReadBoolean()?default:
                    new Shot{pos=Vec(r),vel=Vec(r),life=Number(r,5)};
                chatId=r.ReadInt32();for(int i=0;i<chat.Length;i++)chat[i]=Text(r,56);
                End(r);
            }
        }
    }
}
