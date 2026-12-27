// Reuse the offline stereo sink from SoundTest.cs. Both production sound
// controllers run at 60 Hz, without Unity's native mixer or Android latency.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using WestTaihu;

class CombatSoundTest
{
    const int Rate=CampusFoley.Rate;
    static readonly GameObject owner=new GameObject();
    static readonly CombatSound fx=new CombatSound(owner);
    static readonly float[] frame=new float[Rate/60*2];
    static readonly List<short> pcm=new List<short>();
    static CampusSound campus;
    static float peak,stressPeak;
    static int simultaneous;
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static void Render(bool stress=false,bool silent=false){
        Array.Clear(frame,0,frame.Length);
        simultaneous=Math.Max(simultaneous,owner.voices.Count(s=>s.isPlaying));
        foreach(var s in owner.voices)s.Mix(frame);
        foreach(float x in frame){
            Check(Math.Abs(x)<1,"Mix clipped or invalid");
            if(silent)Check(x==0,"Sound while paused or muted");
            if(stress)stressPeak=Math.Max(stressPeak,Math.Abs(x));
            else{
                peak=Math.Max(peak,Math.Abs(x));
                pcm.Add((short)Math.Round(32767*x));
            }
        }
    }
    static void Inspect(){
        Console.WriteLine("Offline simulation. CombatSound + CampusSound, simulated stereo sink.");
        var clips=AudioClip.all;
        foreach(var c in clips){
            Check(c.data.All(x=>Math.Abs(x)<1)&&c.data.Max(x=>Math.Abs(x))>.9f,c.name);
            Check(c.data[0]==0&&c.data[c.data.Length-1]==0,"Clip edges");
            Check(Math.Abs(c.data.Average())<.012f,"Excess DC in "+c.name);
            if(c.name.StartsWith("Campus defence 0.")||c.name.StartsWith("Campus defence 13."))
                Check(c.data.Take(Rate/500).Any(x=>Math.Abs(x)>.1f),"Silent attack");
        }
        Console.WriteLine($"{clips.Count} combat clips, {clips.Sum(c=>c.data.Length)*4/1024} KiB mono PCM, {owner.voices.Count} combat voices");
        campus=new CampusSound(owner);
        Check(owner.voices.Count<=32,"Unity voice budget");
    }
    static void Preview(){
        Console.WriteLine("0 s wave, 1 s carbine (24), 3.75 s empty/reload, 5.55 s draw, 5.83 s lock/shot/damage");
        Console.WriteLine("7 s scattergun (6), 11.5 s empty/reload, 13.4 s draw, 14 s clear, 15.5 s failure");
        for(int f=0;f<1014;f++){
            fx.Tick(1f/60,false,false);campus.Tick(1f/60,0,1.6f,false,false);
            if(f==0)fx.Play(10);
            for(int j=0;j<24;j++){
                int shot=60+j*60/9;
                if(f==shot)fx.Play(0);
                if(f==shot+2&&j>=5)fx.Play(j%6==5?6:5,0,(j%9-4)*.15f);
            }
            if(f==225)fx.Play(4);
            if(f==238)fx.Play(1);
            if(f==294)fx.Play(2);
            if(f==333)fx.Play(3,1);
            if(f==350||f==513)fx.Play(8,0,-.72f);
            if(f==373||f==535)fx.Play(9,0,-.72f);
            if(f==390||f==551)fx.Play(7,0,-.28f);
            for(int j=0;j<6;j++){
                int shot=420+j*45;
                if(f==shot)fx.Play(0,1);
                if(f==shot+3&&j>0){
                    for(int pellet=0;pellet<7;pellet++)fx.Play(5,1,.6f);
                    if(j%2==1)fx.Play(6,1,.6f);
                }
            }
            if(f>=420&&f<684&&f%30==0)campus.Play(0,.77f);
            if(f==690)fx.Play(4,1);
            if(f==705)fx.Play(1,1);
            if(f==777)fx.Play(2,1);
            if(f==804)fx.Play(3);
            if(f==840)fx.Play(11);
            if(f==930)fx.Play(12);
            Render();
        }
        var events=owner.voices.SelectMany(v=>v.log).ToArray();
        int Count(int id)=>events.Count(e=>e.StartsWith("Campus defence "+id+"."));
        for(int id=0;id<18;id++)Check(Count(id)>0,"Missing cue "+id);
        Check(Count(0)==24&&Count(13)==6,"Dropped or duplicated shots");
        Check(Count(5)==20&&Count(6)==7,"Pellet deduplication or break feedback");
        Check(Count(8)==2&&Count(9)==2&&Count(7)==2,"Drone interaction");
        const string path="Logs/CombatSound-preview.wav";
        using(var w=new BinaryWriter(File.Create(path))){
            w.Write("RIFF".ToCharArray());w.Write(36+pcm.Count*2);w.Write("WAVEfmt ".ToCharArray());
            w.Write(16);w.Write((short)1);w.Write((short)2);
            w.Write(Rate);w.Write(Rate*4);w.Write((short)4);w.Write((short)16);
            w.Write("data".ToCharArray());w.Write(pcm.Count*2);
            foreach(short y in pcm)w.Write(y);
        }
        Console.WriteLine($"{path}, 24 kHz stereo, {pcm.Count/(2f*Rate):F2} s, peak {20*Math.Log10(peak):F1} dBFS");
    }
    static void Stress(){
        for(int i=0;i<601;i++){
            bool paused=i>=100&&i<160,muted=i>=390&&i<440;
            fx.Tick(1f/60,muted,paused);
            campus.SetPaused(paused);
            campus.Tick(1f/60,i%3,5.2f,muted,paused);
            if(i%7==0||i==160||i==440)fx.Play(0);
            if(i==160||i==440)Check(owner.voices.Take(4).Any(s=>s.isPlaying),"Resume");
            if(i%16==0)campus.Play(0,1.16f);
            if(i%61==0)campus.Play(2);
            for(int k=5;k<=10;k++)fx.Play(k,0,i%2==0?2:-2);
            Render(true,muted||paused);
        }
        Check(stressPeak>.1f&&stressPeak<.96f,"Stress headroom");
        Console.WriteLine($"Stress peak {20*Math.Log10(stressPeak):F1} dBFS, up to {simultaneous} active sources including campus, mute/pause/resume OK");
        fx.Dispose();fx.Dispose();campus.Dispose();
        Check(owner.voices.All(v=>v.destroyed)&&AudioClip.all.All(c=>c.destroyed),"Dispose");
    }
    static int Main(){
        try{Inspect();Preview();Stress();return 0;}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
