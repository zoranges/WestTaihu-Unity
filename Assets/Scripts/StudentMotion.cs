using UnityEngine;
using System.IO;

namespace WestTaihu
{
    // All twenty transforms are siblings. Clips store positions in actor space.
    public sealed class StudentMotion
    {
        struct Pose
        {
            public Vector3 p,s;
            public Quaternion q;
            public static Pose Blend(Pose a,Pose b,float t) => new Pose {
                p=Vector3.Lerp(a.p,b.p,t), q=Quaternion.Slerp(a.q,b.q,t), s=Vector3.Lerp(a.s,b.s,t)
            };
        }
        readonly Pose[] samples;
        readonly Transform[] joints;
        readonly int frames;
        readonly bool hero;
        const int Chest=12,Pelvis=19;
        const float Unit=.00981f,WalkStride=161*Unit,RunStride=287*Unit;
        readonly Pose[] pose=new Pose[20];
        readonly Vector3[] offsets;
        // Children precede their parents in the mesh export.
        static readonly int[] Parent={1,12,3,12,5,6,7,12,9,10,11,12,19,14,15,19,17,18,19,-1};
        float stride,idle,amount,run,landing;
        struct Plant
        {
            public Quaternion rotation;
            public float x,z,offset,sideOffset;
            public bool contact;
        }
        Plant left,right;
        Vector3 travelDirection;
        bool airborne;
        public bool Footstep { get; private set; }
        public StudentMotion(Transform[] bones,byte[] bytes,float initialPhase=0f)
        {
            joints=bones;hero=true;
            using(var r=new BinaryReader(new MemoryStream(bytes,false))){
                if(r.ReadInt32()!=joints.Length||joints.Length!=Parent.Length)throw new InvalidDataException("Rig joint count");
                frames=r.ReadInt32();
                if(frames<2||bytes.Length!=8+40L*joints.Length*frames*4)throw new InvalidDataException("Animation length");
                samples=new Pose[joints.Length*frames*4];
                for(int i=0;i<samples.Length;i++)samples[i]=new Pose{
                    p=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()),
                    q=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()),
                    s=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle())
                };
                if(r.BaseStream.Position!=bytes.Length)throw new InvalidDataException("Animation length");
            }
            offsets=new Vector3[joints.Length];
            for(int i=0;i<Pelvis;i++){
                Pose parent=samples[Parent[i]];
                offsets[i]=Quaternion.Inverse(parent.q)*(samples[i].p-parent.p);
            }
            Reset(initialPhase);
        }
        public StudentMotion(Transform[] bones,StudentMotion source,float initialPhase=0f)
        {
            if(bones.Length!=Parent.Length)throw new InvalidDataException("Rig joint count");
            hero=false; // Shared clips, independent crowd posture.
            joints=bones;frames=source.frames;samples=source.samples;offsets=source.offsets;
            Reset(initialPhase);
        }
        public void Reset(float initialPhase=0f)
        {
            stride=idle=Mathf.Repeat(initialPhase,1);
            amount=run=0;landing=1;Footstep=airborne=false;
            left=right=default;
            travelDirection=default;
        }
        Pose Sample(int track,int bone,float phase)
        {
            float frame=phase*(track==3?frames-1:frames);
            int i=(int)frame,offset=track*frames;
            return Pose.Blend(samples[(offset+i%frames)*joints.Length+bone],
                              samples[(offset+(i+1)%frames)*joints.Length+bone],frame-i);
        }
        static float Ease(float x)=>Mathf.SmoothStep(0f,1f,Mathf.Clamp01(x));

        // A rolling shoe changes its pivot from heel to toe. Compare the
        // same point on the sole in both poses, not the two ankle origins.
        // The three cross sections match the original tread and midsole.
        static float Sole(Quaternion rotation)
        {
            Vector3 up=Quaternion.Inverse(rotation)*Vector3.up;
            float tread=9.4f*up.y+Mathf.Max(7.43f*up.z,-16.79f*up.z);
            float mid=8.6f*up.y+Mathf.Max(8.37f*up.z,-18.77f*up.z);
            float rim=8.26f*up.y+Mathf.Max(8.48f*up.z,-18.88f*up.z);
            return Unit*Mathf.Max(tread,Mathf.Max(mid,rim));
        }
        void PlantFoot(ref Pose foot,ref Plant last,Vector3 delta,float dt,bool combat)
        {
            if(airborne){last=default;return;}
            float sole=Sole(foot.q);
            foot.p.y=Mathf.Max(foot.p.y,sole+.0004f);
            bool contact=foot.p.y<sole+.004f;
            if(contact&&last.contact&&amount>.05f){
                Vector3 up=Quaternion.Inverse(foot.q)*Vector3.up;
                Vector3 pivot=new Vector3(0,-9.4f,up.z>0?-7.43f:16.79f)*Unit;
                Vector3 correction=last.rotation*pivot-foot.q*pivot-delta;
                last.offset=Mathf.Clamp(last.z+correction.z-foot.p.z,-.075f,.075f);
                last.sideOffset=combat?Mathf.Clamp(last.x+correction.x-foot.p.x,-.075f,.075f):0;
            }else{
                float release=Mathf.Exp(-dt*20);
                last.offset*=release;last.sideOffset*=release;
            }
            foot.p.z+=last.offset;foot.p.x+=last.sideOffset;
            last.contact=contact;last.rotation=foot.q;last.z=foot.p.z;last.x=foot.p.x;
        }

        // Preserve limb lengths through crossfades. Aim the knee in its
        // sampled bend plane and keep the IK target at the sampled ankle.
        void Leg(int foot,bool combat)
        {
            const float thigh=44.8f*Unit,shin=44f*Unit;
            int knee=foot+1,hip=foot+2;
            Pose pelvis=pose[Pelvis];
            Vector3 h=pelvis.p+pelvis.q*offsets[hip];
            Vector3 axis=pose[foot].p-h;
            float length=Mathf.Max(.0001f,axis.magnitude);
            axis/=length;
            float d=Mathf.Clamp(length,thigh-shin+.0001f,thigh+shin-.0001f);
            float along=(thigh*thigh-shin*shin+d*d)/(2*d);
            Vector3 pole=Vector3.ProjectOnPlane(combat?pose[hip].q*Vector3.forward:pose[knee].p-h,axis);
            if(pole.sqrMagnitude<.000001f)pole=Vector3.ProjectOnPlane(Vector3.forward,axis);
            Vector3 k=h+axis*along+pole.normalized*Mathf.Sqrt(Mathf.Max(0,thigh*thigh-along*along));
            Vector3 f=h+axis*d;
            pose[hip].q=Quaternion.FromToRotation(pose[hip].q*Vector3.down,k-h)*pose[hip].q;
            pose[knee].q=Quaternion.FromToRotation(pose[knee].q*Vector3.down,f-k)*pose[knee].q;
            pose[hip].p=h;pose[knee].p=k;pose[foot].p=f;
        }
        // Combat keeps the sight facing forward. Move the stance anchors
        // along the velocity vector instead of rotating either leg backwards.
        void CombatFoot(int foot,float side,float cycle,float contact,float yaw,float flight,float jump)
        {
            float phase=Mathf.Repeat(stride+(side<0?.5f:0),1);
            float lateral=Mathf.Abs(travelDirection.x),forward=travelDirection.z;
            float lift=0,roll,reach;
            if(phase<contact){
                float t=phase/contact;
                reach=contact*.5f-phase;
                roll=.37f*Ease((t-.68f)/.32f)-.115f*(1-Ease(t/.23f));
            }else{
                float t=(phase-contact)/(1-contact),arc=t*(1-t);
                // Match ground speed at both ends, keeping swing overshoot
                // short enough that the trailing foot never crosses its mate.
                reach=contact*(Ease(t)-.5f)-(1-contact)*arc*(1-2*t)/(1+14*arc);
                lift=16*arc*arc*(1.9f-3.6f*arc);
                roll=Mathf.Lerp(.37f,-.115f,Ease(t))+.36f*run*lift;
            }
            float lane=.151f+amount*(.160f*lateral-.027f);
            float stagger=.081f-.063f*amount;
            var anchor=new Vector3(side*lane,0,-side*stagger)+travelDirection*(cycle*reach);
            var heading=Quaternion.AngleAxis(yaw*.72f+side*7,Vector3.up);
            var tilt=Quaternion.AngleAxis(roll*forward*amount*57.29578f,new Vector3(1,0,0));
            var rot=heading*tilt;
            Vector3 pivot=new Vector3(0,-9.4f,roll*forward<0?-7.43f:16.79f)*Unit;
            anchor+=heading*pivot-rot*pivot;
            anchor.x=side*Mathf.Max(.074f,side*anchor.x);
            anchor.y=Sole(rot)+.00045f+lift*amount*(.086f+.173f*run)*(1-.38f*lateral);
            pose[foot].p=anchor;pose[foot].q=rot;
            if(flight>0)pose[foot]=Pose.Blend(pose[foot],Sample(3,foot,jump),flight);
            pose[foot+2].q=pose[foot+1].q=heading;
        }
        void CombatStance(float cycle,float contact,float flight,float jump)
        {
            float lateral=Mathf.Abs(travelDirection.x);
            float yaw=(10+travelDirection.x*8)*(1-flight);
            var pelvis=pose[Pelvis];
            var p=pelvis.p;
            // A braced stance keeps enough knee flexion for the lateral reach.
            float brace=.052f+.057f*lateral*amount;
            p.y-=brace*(1-flight);
            float sway=Mathf.Cos(stride*6.283185f)*3*amount*(1-flight);
            pose[Pelvis].q=Quaternion.AngleAxis(yaw+sway,Vector3.up);
            CombatFoot(13,-1,cycle,contact,yaw,flight,jump);
            CombatFoot(16,1,cycle,contact,yaw,flight,jump);
            pose[3].p+=p-pelvis.p;
            pose[Pelvis].p=p;
        }
        void RestPose(float weight)
        {
            // Shift towards the right foot and counterbalance through the chest.
            // The two rotations leave the gaze alone and keep the pack seated.
            float phase=idle*6.283185f;
            float breath=Mathf.Cos(phase-1.57f),lag=Mathf.Cos(phase-2.13f);
            var shift=new Vector3(.015f+.003f*breath,-.0015f,0)*weight;
            var tilt=Quaternion.AngleAxis((1.22f+.24f*breath)*weight,Vector3.forward);
            var waist=pose[Pelvis].p;
            pose[Pelvis].p+=shift;
            pose[Chest].q=tilt*pose[Chest].q;
            pose[3].p=waist+shift+tilt*(pose[3].p-waist);
            pose[3].q=tilt*pose[3].q;
            pose[2].q=tilt*pose[2].q;
            // Relax each arm by a different amount. The hand and fingers
            // follow the forearm and the usual hierarchy rebuilds all sockets.
            var axis=new Vector3(1,0,0);
            for(int shoulder=7;shoulder<=11;shoulder+=4){
                bool leftArm=shoulder==7;
                float swing=leftArm?2.3f+.55f*breath:-1.7f-.38f*lag;
                var forearm=Quaternion.AngleAxis(weight*(leftArm?-4.1f-.72f*lag:1.35f+.4f*breath),axis);
                pose[shoulder].q=Quaternion.AngleAxis(swing*weight,axis)*pose[shoulder].q;
                for(int i=shoulder-1;i>=shoulder-3;i--)pose[i].q=forearm*pose[i].q;
            }
        }
        public void Apply(float dt,float actualSpeed,float jump)
            =>Advance(dt,new Vector3(0,0,Mathf.Max(0,actualSpeed)),jump,false);
        public void ApplyCombat(float dt,Vector3 localVelocity,float jump)
        {
            localVelocity.y=0;
            Advance(dt,localVelocity,jump,true);
        }
        void Advance(float dt,Vector3 velocity,float jump,bool combat)
        {
            jump=Mathf.Clamp01(jump);
            float speed=combat?velocity.magnitude:velocity.z;
            bool landed=airborne&&jump==0;
            airborne=jump>0;
            landing=airborne?1:(landed?dt:landing+dt);
            float compress=Ease(landing/.065f)*(1-Ease((landing-.065f)/.165f));
            float flight=Ease(jump/.20f)*Ease((1-jump)/.27f);

            // Smooth the pose weights but always integrate the measured distance.
            // A partial step has proportionally less travel in the blended pose.
            amount=Mathf.Lerp(amount,Mathf.Clamp01(speed/1.34f),1-Mathf.Exp(-dt*(speed>.1f?18:13)));
            run=Mathf.Lerp(run,Ease(Mathf.InverseLerp(2.25f,5.2f,speed)),1-Mathf.Exp(-dt*15));
            if(amount<.001f&&speed<.01f)amount=0;
            float amplitude=Mathf.Max(Mathf.Clamp(speed/2.25f,.1f,.5f),amount);
            float cycle=Mathf.Lerp(WalkStride,RunStride,run)*amplitude,contact=0;
            if(combat){
                var dir=speed>.025f?velocity/speed:default;
                travelDirection=Vector3.Lerp(travelDirection,dir,1-Mathf.Exp(-dt*20));
                float lateral=Mathf.Abs(travelDirection.x),back=Mathf.Max(0,-travelDirection.z);
                float length=Mathf.Lerp(1.46f,2.64f,run)-(.24f+.16f*run)*lateral-(.21f+.13f*run)*back;
                cycle=Mathf.Max(speed/2.72f,length*amplitude);
                float span=Mathf.Lerp(.613f,.774f,run)-(.252f+.146f*run)*lateral-(.11f+.076f*run)*back;
                contact=Mathf.Clamp(span*amplitude/cycle,.13f,.52f);
            }
            float advance=speed*dt/cycle;
            float next=stride+advance;
            Footstep=!airborne&&landing>.09f&&speed>.24f&&Mathf.FloorToInt(next*2)>Mathf.FloorToInt(stride*2);
            stride=Mathf.Repeat(next,1);
            idle=Mathf.Repeat(idle+dt/5.5f,1);
            for(int i=0;i<joints.Length;i++){
                Pose p=default;
                if(amount>0){
                    p=run>.999f?Sample(2,i,stride):Sample(1,i,stride);
                    if(run>.001f&&run<=.999f)p=Pose.Blend(p,Sample(2,i,stride),run);
                }
                if(amount<.999f)p=amount==0?Sample(0,i,idle):Pose.Blend(Sample(0,i,idle),p,amount);
                if(flight>0)p=Pose.Blend(p,Sample(3,i,jump),flight);
                pose[i]=p;
            }
            if(combat)CombatStance(cycle,contact,flight,jump);
            else if(hero&&amount<1)RestPose(Ease(1-amount)*(1-flight));
            // Absorb landing at the hips, allowing planted soles to stay put.
            float sink=compress*Mathf.Lerp(.095f,.052f,amount);
            pose[Pelvis].p.y-=sink;
            pose[3].p.y-=sink; // keep the independently animated bag bounce
            for(int i=Chest;i>=0;i--){
                if(i==3)continue;
                Pose parent=pose[Parent[i]];
                pose[i].p=parent.p+parent.q*offsets[i];
            }
            PlantFoot(ref pose[13],ref left,velocity*dt,dt,combat);
            PlantFoot(ref pose[16],ref right,velocity*dt,dt,combat);
            Leg(13,combat);Leg(16,combat);
            float blink=Mathf.Repeat(idle*2,1)*2.75f;
            pose[0].s.y*=1-.94f*Ease((blink-.8f)/.06f)*Ease((.96f-blink)/.09f);
            for(int i=0;i<joints.Length;i++){
                joints[i].SetLocalPositionAndRotation(pose[i].p,pose[i].q);
                joints[i].localScale=pose[i].s;
            }
        }
    }
}
