using System;
using UnityEngine;

namespace WestTaihu
{
    // Battle and free roam use one campus collision grid. The only coordinate
    // conversion is between the survey's south-positive Z and Unity's north.
    public sealed class CampusField
    {
        readonly WalkSurface map;
        readonly Vector3[] formation=new Vector3[5];
        readonly bool[] occupied=new bool[5];
        public CampusField(WalkSurface surface){map=surface;}
        static WalkSurface.Point Point(Vector3 p)=>new WalkSurface.Point(p.x,p.y,-p.z);
        public int Footing(Vector3 p)=>map.Footing(Point(p));
        public Vector3 Move(Vector3 p,Vector3 delta)
        {
            var q=map.Move(Point(p),delta.x,-delta.z);
            return new Vector3((float)q.x,(float)q.y,(float)-q.z);
        }
        public float Trace(Vector3 start,Vector3 direction,float limit,float pad=0)
        {
            if(limit<=0)return 0;
            float length=limit+pad;
            double f=map.CombatClip(Point(start),Point(start+direction*length));
            if(f>=1)return limit;
            return Math.Max(0,length*(float)f-pad);
        }
        public bool Clear(Vector3 from,Vector3 to)
            =>map.CombatClip(Point(from),Point(to))>=.99998;
        public void BeginWave(){Array.Clear(occupied,0,occupied.Length);}
        public void Track(int slot,Vector3 position,bool live)
        {
            formation[slot]=position;occupied[slot]=live;
        }
        bool Apart(int slot,Vector3 p)
        {
            for(int i=0;i<occupied.Length;i++)
                if(i!=slot&&occupied[i]&&(p-formation[i]).sqrMagnitude<10.24f)return false;
            return true;
        }
        // Cast from the player's eye into open space. Shorten the formation
        // at walls, then try other bearings in a courtyard or under a canopy.
        public Vector3 Find(int slot,int wave,Vector3 ground,float yaw)
        {
            float x=slot==0?.88f:slot==1?-5.3f:slot==2?7.9f:slot==3?-13.2f:14.2f;
            float z=slot==0?12.5f+wave:slot==1?17:slot==2?18.8f:slot==3?14:12;
            float y=slot==0?2.07f:slot<3?3.4f:4.7f;
            var eye=ground+Vector3.up*1.52f;
            var best=eye;
            float score=-100;
            for(int k=0;k<36;k++){
                int step=k%18;
                float turn=yaw+(step%2==1?1:-1)*((step+1)/2)*20;
                double rad=turn*(Math.PI/180);
                float cs=(float)Math.Cos(rad),sn=(float)Math.Sin(rad);
                var ray=new Vector3(x*cs+z*sn,k<18?y-1.52f:.25f,z*cs-x*sn);
                float dist=Trace(eye,ray.normalized,ray.magnitude,1.35f);
                var p=eye+ray.normalized*dist;
                bool apart=Apart(slot,p);
                bool room=dist>2.4f&&Clear(p,p+Vector3.up*.82f)&&Clear(p,p+Vector3.down*.92f)
                    &&Clear(p,p+new Vector3(cs,0,-sn)*1.22f)&&Clear(p,p-new Vector3(cs,0,-sn)*1.22f);
                float rank=dist+(apart?20:0)+(room?13:0)-k*.12f;
                if(rank>score){best=p;score=rank;}
                if(dist>=8&&apart&&room)break;
            }
            Track(slot,best,true);
            return best;
        }
    }
}
