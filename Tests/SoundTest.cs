// pwsh -File Tests/SoundTest.ps1
// Use the production synthesis and event controller. Only the audio sink is
// simulated: mono sources, linear pitch interpolation, equal-power stereo pan.
// The WAV does not include Android's resampler, native mixer or speaker response.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using WestTaihu;

namespace UnityEngine
{
    public class Object
    {
        public bool destroyed;
        public static implicit operator bool(Object o)=>o!=null&&!o.destroyed;
        public static void Destroy(Object o){o.destroyed=true;}
    }
    public class GameObject
    {
        public readonly List<AudioSource> voices=new List<AudioSource>();
        public T AddComponent<T>() where T:AudioSource,new(){
            var s=new T();voices.Add(s);return s;
        }
    }
    public static class Mathf
    {
        public static float Clamp01(float x)=>Math.Min(1,Math.Max(0,x));
        public static float Exp(float x)=>(float)Math.Exp(x);
    }
    public class AudioClip:Object
    {
        public string name;
        public float[] data;
        public static readonly List<AudioClip> all=new List<AudioClip>();
        public static AudioClip Create(string name,int n,int channels,int rate,bool stream){
            if(channels!=1||rate!=CampusFoley.Rate||stream)throw new Exception("Unexpected clip format");
            var clip=new AudioClip{name=name,data=new float[n]};all.Add(clip);return clip;
        }
        public bool SetData(float[] samples,int offset){
            samples.CopyTo(data,offset);return true;
        }
    }
    public class AudioSource:Object
    {
        public bool playOnAwake,isPlaying,loop;
        public float spatialBlend,dopplerLevel,volume,panStereo,pitch=1;
        public AudioClip clip;
        public int plays;
        public readonly List<string> log=new List<string>();
        double cursor;
        bool paused;
        public void Play(){cursor=0;isPlaying=true;paused=false;plays++;log.Add(clip.name);}
        public void Stop(){isPlaying=paused=false;}
        public void Pause(){paused=isPlaying||paused;isPlaying=false;}
        public void UnPause(){if(paused)isPlaying=true;paused=false;}
        public void Mix(float[] stereo){
            if(!isPlaying)return;
            var data=clip.data;
            float l=volume*(float)Math.Sqrt(.5*(1-panStereo)),r=volume*(float)Math.Sqrt(.5*(1+panStereo));
            for(int i=0;i<stereo.Length;i+=2){
                int j=(int)cursor,k=j+1<data.Length?j+1:loop?0:j;
                float v=data[j]+(data[k]-data[j])*(float)(cursor-j);
                stereo[i]+=v*l;stereo[i+1]+=v*r;
                cursor+=pitch;
                if(cursor>=data.Length){
                    if(loop)cursor-=data.Length;
                    else{isPlaying=false;break;}
                }
            }
        }
    }
}

class SoundTest
{
    const int Rate=CampusFoley.Rate;
    static readonly GameObject owner=new GameObject();
    static readonly float[] frame=new float[Rate/60*2];
    static readonly List<short> pcm=new List<short>();
    static readonly CampusSound sound=new CampusSound(owner);
    static float peak,stressPeak;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    static void Render(bool save=true,bool silent=false){
        Array.Clear(frame,0,frame.Length);
        Check(owner.voices.Where(v=>v.isPlaying).Sum(v=>v.volume)<1,"Peak reserve exhausted");
        foreach(var v in owner.voices)v.Mix(frame);
        foreach(float y in frame){
            Check(Math.Abs(y)<1,"Invalid or clipped mix");
            if(silent)Check(y==0,"Mute/pause leaked samples");
            if(save){
                peak=Math.Max(peak,Math.Abs(y));
                pcm.Add((short)Math.Round(y*32767));
            }else stressPeak=Math.Max(stressPeak,Math.Abs(y));
        }
    }
    static void WriteWav(){
        const string path="Logs/CampusSound-preview.wav";
        using(var w=new BinaryWriter(File.Create(path))){
            w.Write("RIFF".ToCharArray());w.Write(36+pcm.Count*2);w.Write("WAVEfmt ".ToCharArray());
            w.Write(16);w.Write((short)1);w.Write((short)2);
            w.Write(Rate);w.Write(Rate*4);w.Write((short)4);w.Write((short)16);
            w.Write("data".ToCharArray());w.Write(pcm.Count*2);
            foreach(short y in pcm)w.Write(y);
        }
        Console.WriteLine($"{path}, 24 kHz stereo, {pcm.Count/(2f*Rate):F2} s, peak {20*Math.Log10(peak):F1} dBFS");
    }
    static void Inspect(){
        Console.WriteLine("Offline CampusSound preview. Simulated audio sink, no Unity runtime.");
        var bank=AudioClip.all;
        Check(bank.Count==39&&owner.voices.Count==11,"Clip or voice count changed");
        foreach(var clip in bank){
            var d=clip.data;
            Check(d.All(y=>Math.Abs(y)<1)&&d.Max(y=>Math.Abs(y))>.95f,clip.name);
            Check(Math.Abs(d.Average())<.015f,"Excess DC in "+clip.name);
            if(owner.voices.Any(v=>v.loop&&v.clip==clip)){
                double diff=0;
                for(int i=1;i<d.Length;i++)diff+=Math.Pow(d[i]-d[i-1],2);
                double seam=Math.Abs(d[0]-d[d.Length-1])/Math.Sqrt(diff/d.Length);
                Console.WriteLine($"{clip.name} seam {seam:F2} x RMS sample delta");
                Check(seam<4,"Loop seam");
            }else Check(d[0]==0&&d[d.Length-1]==0,"Transient ends");
        }
        Console.WriteLine($"{bank.Count} clips, {bank.Sum(c=>c.data.Length)*4/1024} KiB mono PCM");
    }
    static void Preview(){
        string[] ground={"Pavement","Grass","Bridge"};
        for(int i=0;i<60;i++){sound.Tick(1f/60,0,0,false,false);Render();}
        for(int s=0;s<3;s++){
            Console.WriteLine($"{pcm.Count/(2f*Rate):F2} s {ground[s]} walk, run, jump, land");
            int first=pcm.Count;
            for(int i=0;i<282;i++){
                bool run=i>=120&&i<216;
                float speed=run?5.2f:1.6f;
                sound.Tick(1f/60,s,speed,false,false);
                if(i<120&&i%30==0||run&&(i-120)%16==0){
                    sound.Play(0,run?1.16f:.81f);sound.Play(0);
                }
                if(i==216)sound.Play(1);
                if(i==253)sound.Play(2);
                Render();
            }
            double rms=Math.Sqrt(pcm.Skip(first).Average(y=>Math.Pow(y/32768.0,2)));
            Console.WriteLine($"  section RMS {20*Math.Log10(rms):F1} dBFS");
            if(s==0)for(int i=0;i<111;i++){sound.Tick(1f/60,0,0,false,false);Render();}
        }
        Console.WriteLine($"{pcm.Count/(2f*Rate):F2} s button, navigation, close, stamp, ambient");
        for(int i=0;i<300;i++){
            sound.Tick(1f/60,1,0,false,i<100);
            if(i==0||i==21)sound.Ui(1);
            if(i==52)sound.Ui(2);
            if(i==98)sound.Ui(3);
            if(i==135)sound.Play(3);
            Render();
        }
        var events=owner.voices.SelectMany(v=>v.log).ToArray();
        for(int i=0;i<3;i++){
            foreach(var mode in new[]{"Step ","Run "}){
                var steps=events.Where(n=>n.StartsWith(mode+i+".")).ToArray();
                Check(steps.Length==(mode=="Step "?4:6),"Missing or duplicate step");
                Check(steps.Distinct().Count()>=2,"Footfall variety");
            }
            Check(events.Any(n=>n.StartsWith("Land "+i+"."))&&events.Contains("Push off "+i),"Jump events");
        }
        Check(events.Any(n=>n.StartsWith("Bird ")),"No bird");
        for(int i=0;i<4;i++)Check(events.Contains("Handbook "+i),"Handbook event");
        WriteWav();
    }
    static void Stress(){
        for(int i=0;i<900;i++){
            bool pause=i>=200&&i<220,mute=i>=420&&i<482;
            sound.SetPaused(pause);sound.Tick(1f/60,i%3,5.2f,mute,false);
            for(int k=0;k<4;k++){sound.Play(k,2);sound.Ui(k);}
            Render(false,mute||pause);
            if(i==235||i==500)Check(owner.voices.Where(v=>v.loop).All(v=>v.isPlaying&&v.volume>0),"Resume");
        }
        Check(stressPeak>.01f&&stressPeak<.93f,"Mix headroom");
        Console.WriteLine($"Stress peak {20*Math.Log10(stressPeak):F1} dBFS, pause/mute/resume OK");
        sound.Dispose();sound.Dispose();
        Check(owner.voices.All(v=>v.destroyed)&&AudioClip.all.All(c=>c.destroyed),"Dispose");
    }
    static int Main(){
        try{Inspect();Preview();Stress();return 0;}
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
