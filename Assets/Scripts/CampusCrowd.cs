using System;
using UnityEngine;

namespace WestTaihu
{
    // Waypoints are generated on the same walk surfaces as the player's collision
    // data. Every lane is reserved for one person, including the return journey.
    [Serializable]
    public sealed class CampusVisitor
    {
        public Transform body;
        public Transform[] joints;
        public Vector3[] lane;
    }

    public sealed class CampusCrowd
    {
        sealed class Walker
        {
            readonly CampusVisitor rig;
            readonly StudentMotion motion;
            readonly float pace,seed,scale;
            readonly bool mobile;
            Vector3 position;
            float rest,speed,elapsed,poseElapsed,phase,turnProgress,turnStart,heading;
            int index,direction=1;
            bool turning,wasVisible=true;
            public Walker(CampusVisitor visitor,StudentMotion source,int id)
            {
                rig=visitor;
                seed=Mathf.Repeat(.17f+id*.61803399f,1f);
                phase=seed;
                scale=rig.body.localScale.y;
                pace=(1.1f+.46f*Mathf.Repeat(.71f+id*.381f,1))*scale;
                heading=rig.body.localEulerAngles.y;
                // The campus and crowd parents are identity transforms. Only Walk
                // changes the root, so distance checks need no Transform reads.
                position=rig.body.localPosition;
                motion=new StudentMotion(rig.joints,source,seed);
                // Vary both starting place and direction along the reserved corridor.
                mobile=rig.lane.Length>=2;
                if(mobile){
                    index=Mathf.FloorToInt(seed*(rig.lane.Length-1));
                    if(id%2==1&&index>0)direction=-1;
                    position=rig.lane[index];
                    heading=Bearing(rig.lane[index+direction]-rig.lane[index]);
                    rig.body.SetLocalPositionAndRotation(position,Quaternion.Euler(0,heading,0));
                    rest=id%4==0?.45f+seed*1.65f:0;
                }
                motion.Apply(0,0,0);
            }
            static float Bearing(Vector3 d)=>Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
            void Walk(float dt,Vector3 player)
            {
                if(turning){
                    turnProgress=Mathf.Min(1,turnProgress+dt/(.66f+.34f*seed));
                    heading=turnStart+Mathf.SmoothStep(0,1,turnProgress)*(seed<.5f?180:-180);
                    rig.body.localRotation=Quaternion.Euler(0,heading,0);
                    if(turnProgress>=1)turning=false;
                    return;
                }
                if(rest>0){rest-=dt;return;}
                var path=rig.lane;
                Vector3 next=path[index+direction];
                var to=next-position;
                float remaining=to.magnitude;
                var forward=to/Mathf.Max(.0001f,remaining);
                int last=direction>0?path.Length-1:0;
                float target=Mathf.Min(pace,Mathf.Sqrt(4.8f*(path[last]-position).magnitude));
                var gap=player-position;
                // Yield to the player when walking directly towards them.
                float ahead=Vector3.Dot(gap,forward);
                if(ahead>0&&ahead<1.7f&&(gap-forward*ahead).sqrMagnitude<.42f)
                    target*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.75f,1.60f,ahead));
                speed=Mathf.MoveTowards(speed,target,dt*2.5f);
                heading=Mathf.MoveTowardsAngle(heading,Bearing(to),dt*240);
                float step=speed*dt;
                while(step>=remaining){
                    position=next;step-=remaining;index+=direction;
                    if(index==last){
                        direction=-direction;
                        rest=.65f+seed*1.58f;speed=0;step=0;
                        turnProgress=0;turnStart=heading;turning=true;
                        break;
                    }
                    next=path[index+direction];to=next-position;
                    remaining=to.magnitude;forward=to/Mathf.Max(.0001f,remaining);
                }
                position+=forward*step;
                rig.body.SetLocalPositionAndRotation(position,Quaternion.Euler(0,heading,0));
            }
            bool InView(float d2,Plane[] planes,float lodDistance)
            {
                if(planes==null)return d2<=145*145;
                float limit=lodDistance*scale+5;
                if(d2>limit*limit)return false;
                // Allow for outstretched limbs, afternoon shadows and camera pans.
                var center=position+Vector3.up*(.9f*scale);
                for(int i=0;i<planes.Length;i++)
                    if(planes[i].GetDistanceToPoint(center)<-5f)return false;
                return true;
            }
            public void Tick(float dt,Vector3 camera,Vector3 player,Plane[] planes,float lodDistance)
            {
                float d2=(position-camera).sqrMagnitude;
                bool near=d2<22*22;
                bool visible=near||InView(d2,planes,lodDistance);
                bool entering=visible&&!wasVisible;
                wasVisible=visible;
                // A short catch-up settles the blend on return without feeding
                // minutes of hidden travel into a single foot-plant correction.
                poseElapsed=Mathf.Min(.35f,poseElapsed+dt);
                if(!visible&&!mobile)return;
                if(mobile)elapsed+=dt;
                if(!near&&!entering){
                    // Spread the work across frames while retaining the actual
                    // elapsed time for lane travel. Distant idles only breathe.
                    float period=!mobile&&d2>27*27?(d2<53*53?.18f:.32f):
                                 d2<53*53?1f/15:d2<140*140?7f/60:.38f;
                    phase+=dt/period;
                    if(phase<1)return;
                    phase-=Mathf.FloorToInt(phase);
                }
                if(mobile){Walk(elapsed,player);elapsed=0;}
                if(!visible)return;
                motion.Apply(poseElapsed,speed/scale,0);
                poseElapsed=0;
                if(d2>27*27)return;
                // The exported joints share a root. Rotate both head and eyes about
                // the neck, so the gaze follows a passer-by without detaching either.
                var delta=player-position;
                float focus=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,5,delta.magnitude)));
                float look=Mathf.DeltaAngle(heading,Bearing(delta));
                focus*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(42,90,Mathf.Abs(look)));
                float time=Time.time*(.86f+seed*.42f)+seed*29;
                float glance=Mathf.Lerp(Mathf.Sin(time)*5+Mathf.Sin(time*.36f)*7,look*.55f,focus);
                Quaternion q=Quaternion.Euler(Mathf.Sin(time*.6f)*2.4f,glance,0);
                Transform head=rig.joints[1],eye=rig.joints[0];
                head.localRotation=q*head.localRotation;
                eye.localPosition=head.localPosition+q*(eye.localPosition-head.localPosition);
                eye.localRotation=q*eye.localRotation;
            }
        }
        readonly Walker[] walkers;
        readonly Camera view;
        readonly Plane[] planes=new Plane[6];
        public CampusCrowd(CampusVisitor[] visitors,StudentMotion student)
        {
            view=Camera.main;
            walkers=new Walker[visitors?.Length??0];
            for(int i=0;i<walkers.Length;i++)walkers[i]=new Walker(visitors[i],student,i);
        }
        public void Tick(float dt,Vector3 camera,Vector3 player)
        {
            Plane[] frustum=null;
            float lodDistance=0;
            if(view!=null){
                GeometryUtility.CalculateFrustumPlanes(view,planes);
                frustum=planes;
                // Match CampusBuild.PlaceVisitors' LODGroup size and last threshold.
                lodDistance=.5f*1.82f*QualitySettings.lodBias/(.0125f*Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad));
            }
            for(int i=0;i<walkers.Length;i++)walkers[i].Tick(dt,camera,player,frustum,lodDistance);
        }
    }
}
