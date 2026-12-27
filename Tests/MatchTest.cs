// Exercise the same movement, ray and round logic as the player build.
// Run with pwsh -File Tests/MatchTest.ps1 from the project root.
using System;
using UnityEngine;
using WestTaihu;

static class MatchTest
{
    const float Frame=1f/60;
    static int checks;
    static void Check(bool ok,string label)
    {
        if(!ok)throw new Exception(label);
        checks++;
    }
    static void Near(float actual,float expected,string label,float eps=.0002f)
        =>Check(Math.Abs(actual-expected)<eps,$"{label}: expected {expected}, got {actual}");

    static void Movement()
    {
        var campus=new CampusField(new WalkSurface(System.IO.File.ReadAllBytes("Assets/Campus/terrain.bytes")));
        var p=new Vector3(384,.319f,-698);
        Check(campus.Footing(p)==1,"south lawn");
        var north=campus.Move(p,Vector3.forward*49);
        Near(north.z,-649,"library approach");
        Near(north.y,1.075f,"library steps",.02f);
        Near(campus.Trace(p+Vector3.up,Vector3.down,10,.1f),.9f,"floor padding");
        Near(campus.Trace(p+Vector3.up,Vector3.forward,10),10,"clear campus shot");
        Check(campus.Trace(p+Vector3.up*2,Vector3.forward,80)<65,"library wall");
        var stops=System.IO.File.ReadAllLines("Logs/battle-stops.txt");
        Check(stops.Length==27,"all landmarks");
        float closest=100,spacing=100;
        int count=0;
        foreach(var stop in stops){
            var v=Array.ConvertAll(stop.Split(' '),s=>float.Parse(s,System.Globalization.CultureInfo.InvariantCulture));
            var at=new Vector3(v[0],v[1],-v[2]);
            for(int wave=1;wave<=3;wave++){
                campus.BeginWave();
                var targets=new Vector3[wave+2];
                for(int slot=0;slot<targets.Length;slot++){
                    var spot=targets[slot]=campus.Find(slot,wave,at,v[3]);
                    float dist=(spot-at).magnitude;
                    closest=Math.Min(closest,dist);
                    Check(dist>3.5f,"minimum distance "+stop+" "+slot+" "+dist);
                    Check(campus.Clear(at+Vector3.up*1.52f,spot),"spawn occlusion "+stop);
                    for(int other=0;other<slot;other++){
                        float delta=(targets[other]-spot).magnitude;
                        spacing=Math.Min(spacing,delta);
                        Check(delta>=3.19f,"drone separation "+stop+" "+slot+" "+delta);
                    }
                    count++;
                }
            }
        }
        Console.WriteLine($"Campus: {stops.Length} stops, {count} spawns, min range {closest:F2} m, min separation {spacing:F2} m");
    }

    static void Raycasts()
    {
        var f=Vector3.forward;
        Near(ArenaRules.Sphere(default,f,new Vector3(0,0,6),1,9),5,"sphere hit");
        Near(ArenaRules.Sphere(default,f,new Vector3(1,0,6),1,9),6,"sphere tangent");
        Near(ArenaRules.Sphere(default,f,new Vector3(0,0,6),1,4),4,"sphere behind cover");
        Near(ArenaRules.Sphere(default,f,new Vector3(.1f,0,-.5f),1,9),0,"inside sphere");
        Near(ArenaRules.Sphere(default,f,new Vector3(.95f,0,-.5f),1,9),9,"sphere behind origin");
    }

    static Match New()
    {
        var m=new Match();
        m.Reset();
        return m;
    }
    static bool Tick(Match m,float dt=Frame,bool fire=false,bool reload=false,bool swap=false)
        =>m.Tick(dt,false,fire,reload,swap);
    static void Switch(Match m)
    {
        int weapon=m.Weapon;
        Check(!Tick(m,swap:true)&&m.Event==3&&m.Swap>0&&m.Reload==0,"swap initiated");
        Check(!Tick(m,.25f,true)&&m.Weapon==weapon&&m.Swap<.5f,"swap before handoff");
        Check(!Tick(m,.04f,true)&&m.Weapon==1-weapon&&m.Swap>.5f,"swap at midpoint");
        Check(!Tick(m,.26f,true)&&m.Swap==0&&m.Weapon==1-weapon,"swap settles once");
    }
    static void Cadence(int rate,bool heavy)
    {
        var m=New();
        if(heavy)Switch(m);
        int shots=0;
        for(int i=0;i<(heavy?3:1)*rate;i++){
            bool fired=Tick(m,1f/rate,true);
            if(fired){
                shots++;
                Check(m.Event==0&&m.Kick==1,"shot feedback");
            }
            Check(m.Ammo==m.Capacity-shots,"shot costs one round");
        }
        Check(shots==(heavy?4:9),$"cadence at {rate} Hz, weapon {m.Weapon}, shots {shots}");
        Tick(m,.26f);
        Check(m.Kick==0,"recoil recovery");
        int supply=m.Reserve;
        Check(!Tick(m,reload:true)&&m.Reload>0&&m.Event==1,"manual reload");
        float duration=heavy?1.92f:1.42f;
        Check(!Tick(m,duration*.7f,true)&&m.Ammo==m.Capacity-shots,"reload before latch");
        Check(!Tick(m,duration*.04f,true)&&m.Ammo==m.Capacity&&m.Event==2,"reload latch");
        Check(!Tick(m,duration*.29f,true)&&m.Reload==0&&m.Reserve==supply-shots,"reload conservation");
        Check(!Tick(m,reload:true)&&m.Reload==0,"no reload when full");
    }
    static void Ammunition()
    {
        var m=New();
        Check(Tick(m,fire:true),"opening shot");
        Tick(m,reload:true);Tick(m,.4f);
        Switch(m);
        Check(m.Ammo==6&&m.Reserve==36,"separate scatter ammunition");
        Switch(m);
        Check(m.Ammo==23&&m.Reserve==120,"cancel before latch");
        Tick(m,reload:true);Tick(m,1.1f);
        Switch(m);Switch(m);
        Check(m.Ammo==24&&m.Reserve==119,"cancel after latch");
        int shots=0,latches=0;
        for(int frame=0;frame<2400;frame++){
            if(Tick(m,fire:true))shots++;
            if(m.Event==2)latches++;
            Check(m.Ammo+m.Reserve==143-shots&&m.Ammo>=0&&m.Reserve>=0,"ammunition conservation");
            if(m.Event==4)break;
        }
        Check(shots==143&&latches==5&&m.Event==4,"automatic reload and partial final refill");
        Check(!Tick(m,fire:true)&&m.Event==-1,"empty feedback cooldown");
        Check(!Tick(m,.51f,true)&&m.Event==4&&m.Reload==0,"empty feedback repeats");
    }

    static void Round()
    {
        var m=New();
        Tick(m,10);m.DestroyDrone();
        Check(!m.Started&&m.TimeLeft==120&&m.Kills==0&&!m.Damage(100),"idle start");
        m.Tick(Frame,true,false,false,false);
        Check(m.Started&&!m.Damage(0)&&m.Damage(39)&&!m.Damage(2),"damage grace");
        Tick(m,.43f);Check(m.Damage(1)&&m.Health==60,"grace expires");
        Tick(m,fire:true);Tick(m,reload:true);Tick(m,.35f);
        float time=m.TimeLeft,reload=m.Reload;
        m.Pause(true);m.DestroyDrone();
        Check(!Tick(m,180,true,true,true)&&m.State==Match.Paused&&!m.Damage(100),"pause input lock");
        Check(m.TimeLeft==time&&m.Reload==reload&&m.Weapon==0&&m.Kills==0,"pause freezes timers");
        m.Pause(false);Tick(m,1.25f);
        Check(m.State==Match.Live&&m.Ammo==24&&m.Reserve==119,"resume reload");
        for(int wave=1;wave<=3;wave++){
            Check(m.Wave==wave&&m.Remaining==wave+2,"wave size");
            for(int i=0;i<wave+2;i++)m.DestroyDrone();
            Check(m.Remaining==0&&!m.Damage(200),"wave cleared");
            if(wave==3)break;
            m.DestroyDrone();
            Tick(m,1.8f);
            Check(!m.NewWave&&m.Remaining==0,"intermission");
            Tick(m,.06f);
            Check(m.NewWave&&m.Wave==wave+1&&m.Reserve==120,"next wave and restock");
            Check(m.Health==(wave==1?84:100),"health bonus capped");
            Tick(m);Check(!m.NewWave,"one-frame wave event");
        }
        Check(m.Kills==12&&m.State==Match.Won,"three-wave victory");
        m.Pause(true);
        Check(!Tick(m,180,true)&&m.State==Match.Won&&!m.Damage(200),"victory is terminal");
        m.Reset();Tick(m,fire:true);
        Check(m.Damage(150)&&m.Health==0&&m.State==Match.Lost,"defeat");
        m.Pause(false);m.DestroyDrone();
        Check(!Tick(m,fire:true)&&m.State==Match.Lost&&m.Kills==0,"defeat is terminal");
        m.Reset();m.Tick(119.95f,true,false,false,false);
        Check(m.TimeLeft>0&&m.State==Match.Live,"before deadline");
        Check(!Tick(m,.06f,true)&&m.TimeLeft==0&&m.Ammo==24&&m.State==Match.Lost,"timeout before shot");
    }
    static int Main()
    {
        try{
            Movement();
            foreach(int hz in new[]{30,60,120}){
                Cadence(hz,false);Cadence(hz,true);
            }
            Ammunition();Round();Raycasts();
            Console.WriteLine($"Match regression passed: {checks} checks, 30/60/120 Hz");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    }
}
