using System;
using UnityEngine;

namespace WestTaihu
{
    public static class ArenaRules
    {
        public static float Sphere(Vector3 p,Vector3 dir,Vector3 center,float radius,float limit)
        {
            var d=center-p;
            float t=d.x*dir.x+d.y*dir.y+d.z*dir.z;
            float disc=t*t+radius*radius-d.sqrMagnitude;
            if(disc<0||(t<0&&d.sqrMagnitude>radius*radius))return limit;
            return Math.Min(limit,Math.Max(0,t-(float)Math.Sqrt(disc)));
        }
    }

    // All ammunition transfers, including the magazine latch and weapon handoff,
    // are independent of the renderer. The view reads progress, never writes it.
    public sealed class Match
    {
        public const int Live=0,Paused=1,Won=2,Lost=3;
        readonly int[] loaded=new int[2],supply=new int[2];
        public int State {get;private set;}
        public int Weapon {get;private set;}
        public int Health {get;private set;}
        public int Kills {get;private set;}
        public int Wave {get;private set;}
        public int Remaining {get;private set;}
        public float TimeLeft {get;private set;}
        public int Ammo=>loaded[Weapon];
        public int Reserve=>supply[Weapon];
        public int Capacity=>Weapon==0?24:6;
        public float Reload {get;private set;}
        public float Swap {get;private set;}
        public float Kick {get;private set;}
        public bool Started {get;private set;}
        public bool NewWave {get;private set;}
        public int Event {get;private set;}
        float delay,intermission,shield,emptyDelay;
        public void Reset()
        {
            State=Live;Weapon=Kills=0;Health=100;TimeLeft=120;
            Remaining=3;Wave=1;Started=NewWave=false;
            Reload=Swap=Kick=delay=intermission=shield=emptyDelay=0;Event=-1;
            loaded[0]=24;loaded[1]=6;supply[0]=120;supply[1]=36;
        }
        public void Pause(bool pause)
        {
            if(State==Live||State==Paused)State=pause?Paused:Live;
        }
        public bool Damage(int amount)
        {
            if(State!=Live||!Started||shield>0||Remaining==0||amount<=0)return false;
            Health=Math.Max(0,Health-amount);shield=.42f;
            if(Health==0)State=Lost;
            return true;
        }
        public void DestroyDrone()
        {
            if(State!=Live||!Started||Remaining==0)return;
            Kills++;Remaining--;
            if(Remaining!=0)return;
            if(Wave==3){State=Won;return;}
            intermission=1.85f;
        }
        public bool Tick(float dt,bool active,bool fire,bool reload,bool swap)
        {
            NewWave=false;Event=-1;
            if(State!=Live)return false;
            Started|=active||fire||reload||swap;
            if(!Started)return false;
            TimeLeft=Math.Max(0,TimeLeft-dt);
            if(TimeLeft<=0){State=Lost;return false;}
            if(intermission>0){
                intermission-=dt;
                if(intermission<=0){
                    Wave++;Remaining=Wave+2;NewWave=true;
                    Health=Math.Min(100,Health+24);
                    supply[0]=Math.Min(120,supply[0]+24);supply[1]=Math.Min(36,supply[1]+6);
                }
            }
            shield-=dt;emptyDelay-=dt;
            Kick=Math.Max(0,Kick-dt/(Weapon==0?.105f:.25f));
            delay=Math.Max(-dt,delay-dt);
            if(Swap>0){
                float old=Swap;
                Swap+=dt/.54f;
                if(Swap>=.5f&&old<.5f){Weapon=1-Weapon;Kick=0;}
                if(Swap>=1)Swap=0;
                return false;
            }
            if(swap){
                Reload=0;Swap=.0001f;Event=3;return false;
            }
            if(Reload>0){
                float old=Reload;
                Reload+=dt/(Weapon==0?1.42f:1.92f);
                if(Reload>=.72f&&old<.72f){
                    int fill=Math.Min(Capacity-Ammo,Reserve);
                    loaded[Weapon]+=fill;supply[Weapon]-=fill;Event=2;
                }
                if(Reload>=1)Reload=0;
                return false;
            }
            if((reload||Ammo==0&&delay<=0)&&Ammo<Capacity&&Reserve>0){
                Reload=.0001f;Event=1;return false;
            }
            if(!fire||delay>0)return false;
            if(Ammo==0){
                if(emptyDelay<=0){emptyDelay=.5f;Event=4;}
                return false;
            }
            loaded[Weapon]--;Kick=1;Event=0;
            delay=(Weapon==0?1f/9:.75f)+(delay>-dt?delay:0);
            return true;
        }
    }
}
