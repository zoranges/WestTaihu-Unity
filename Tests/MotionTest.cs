// Run from the project root with pwsh -File Tests/MotionTest.ps1.
// Exercise production playback on a level surface at 60 Hz. Combat movement
// is in the aiming frame, without the view rig, root rotation or collision.
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using WestTaihu;

class MotionTest
{
    const float Dt=1f/60,Unit=.00981f;
    static readonly Transform[] bones=Enumerable.Range(0,20).Select(_=>new Transform()).ToArray();
    static StudentMotion actor;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    // Probe the tread and the two midsole edges in the shoe's own frame.
    static readonly Vector3[] Sole={
        new Vector3(0,-9.4f,-7.43f),new Vector3(0,-9.4f,16.79f),
        new Vector3(0,-8.6f,-8.37f),new Vector3(0,-8.6f,18.77f),
        new Vector3(0,-8.26f,-8.48f),new Vector3(0,-8.26f,18.88f)
    };
    static float Height(Transform b)=>Sole.Min(v=>b.p.y+(b.q*(v*Unit)).y);
    static void Advance(float v,float jump=0){
        actor.Apply(Dt,v,jump);
        Validate();
    }
    static void Validate(){
        foreach(var b in bones){
            Check(b.p.magnitude<3&&Math.Abs(b.q.value.LengthSquared()-1)<.001f,"Invalid transform");
            Check(b.localScale.x>0&&b.localScale.y>0&&b.localScale.z>0,"Invalid scale");
        }
        foreach(int i in new[]{13,16}){
            Check(Math.Abs((bones[i].p-bones[i+1].p).magnitude-44*Unit)<.0001f,"Shin stretched");
            Check(Math.Abs((bones[i+1].p-bones[i+2].p).magnitude-44.8f*Unit)<.0001f,"Thigh stretched");
        }
    }
    static void Gait(float speed,float stride){
        actor.Reset(.37f);
        for(int i=0;i<90;i++)Advance(speed);
        int steps=0,last=-1,contacts=0;
        float maxDelta=0,slip=0,peak=0,maxAngle=0;
        for(int i=0;i<600;i++){
            var prev=bones.Select(b=>new Transform{p=b.p,q=b.q}).ToArray();
            Advance(speed);
            if(actor.Footstep){
                if(last>=0)Check(Math.Abs(i-last-stride/(2*speed*Dt))<=1.01,"Step interval");
                last=i;steps++;
            }
            // Includes every clip wrap and the two half-cycle crossings.
            for(int k=0;k<20;k++){
                maxDelta=Math.Max(maxDelta,(bones[k].p-prev[k].p).magnitude);
                float dot=Math.Abs(System.Numerics.Quaternion.Dot(bones[k].q.value,prev[k].q.value));
                maxAngle=Math.Max(maxAngle,(float)(2*Math.Acos(Math.Min(1,dot))*180/Math.PI));
            }
            foreach(int k in new[]{13,16}){
                var b=bones[k];var a=prev[k];
                Check(Height(b)>-.002f,"Sole penetrated floor");
                if(Height(b)>=.004f||Height(a)>=.004f)continue;
                // Follow the same tread point across both frames, including heel roll.
                Vector3 pivot=((b.q*Sole[0]).y<(b.q*Sole[1]).y?Sole[0]:Sole[1])*Unit;
                float dz=Math.Abs((b.p+b.q*pivot).z-(a.p+a.q*pivot).z+speed*Dt);
                contacts++;slip+=dz;peak=Math.Max(peak,dz);
            }
        }
        float mean=1000*slip/(contacts*Dt);
        Console.WriteLine($"{speed:F3} m/s, 10 s: {steps} steps, {contacts} foot-frame pairs, slip {mean:F4} mm/s, peak {peak*1000:F4} mm/frame, max joint change {maxDelta*1000:F1} mm, {maxAngle:F2} deg");
        Check(contacts>260&&mean<1&&peak<.002,"Stance drift");
        Check(Math.Abs(steps-20*speed/stride)<=1,"Step count");
        Check(maxDelta<.29f&&maxAngle<55,"Cycle discontinuity");
    }
    static void Transitions(){
        actor.Reset();
        for(int i=0;i<180;i++){
            float v=Mathf.Clamp(Math.Min(i,90-i)*22*Dt,0,5.2f);
            Advance(v);
            if(v==0)Check(!actor.Footstep,"Idle step");
        }
        Check(Math.Abs(Height(bones[13]))<.003&&Math.Abs(Height(bones[16]))<.003,"Idle feet");
        float standing=bones[19].p.y,lift=0,sink=0;
        for(int i=1;i<=37;i++){
            Advance(0,i*Dt/.62f);
            lift=Math.Max(lift,Math.Max(Height(bones[13]),Height(bones[16])));
        }
        for(int i=0;i<60;i++){
            Advance(0);sink=Math.Max(sink,standing-bones[19].p.y);
        }
        Check(lift>.10f&&sink>.06f&&sink<.12f&&Math.Abs(standing-bones[19].p.y)<.005f,"Jump recovery");
        for(int i=0;i<90;i++)Advance(5.2f);
        for(int i=1;i<=37;i++){Advance(5.2f,i*Dt/.62f);Check(!actor.Footstep,"Airborne step");}
        for(int i=0;i<5;i++){Advance(5.2f);Check(!actor.Footstep,"Double landing sound");}
        Console.WriteLine($"Start/stop OK, jump foot clearance relative to actor {lift*1000:F1} mm, landing compression {sink*1000:F1} mm, airborne steps 0");
    }
    static void Combat(){
        float maxSlip=0,maxYaw=0,maxAngle=0,minGap=1;
        int cases=0;
        var prev=bones.Select(_=>new Transform()).ToArray();
        foreach(float speed in new[]{2.2f,3.3f,5.55f})for(int dir=0;dir<8;dir++){
            double angle=dir*Math.PI/4;
            var velocity=new Vector3((float)Math.Sin(angle),0,(float)Math.Cos(angle))*speed;
            actor.Reset(.19f);
            int contacts=0,steps=0;
            float slip=0;
            for(int frame=0;frame<510;frame++){
                float jump=frame>=360&&frame<400?(frame-359)*Dt/.68f:0;
                var v=frame<410?velocity:frame<448?velocity*(-1):default;
                for(int i=13;i<20;i++){prev[i].p=bones[i].p;prev[i].q=bones[i].q;}
                actor.ApplyCombat(Dt,v,jump);
                Validate();
                if(jump>0||frame>=448)Check(!actor.Footstep,"Combat sound while idle or jumping");
                var facing=bones[19].q*Vector3.forward;
                maxYaw=Math.Max(maxYaw,(float)(Math.Abs(Math.Atan2(facing.x,facing.z))*180/Math.PI));
                Check((bones[12].p-bones[19].p).magnitude<.0001f,"Waist separation");
                minGap=Math.Min(minGap,bones[16].p.x-bones[13].p.x);
                if(frame>0)for(int i=13;i<20;i++){
                    float dot=Math.Abs(System.Numerics.Quaternion.Dot(prev[i].q.value,bones[i].q.value));
                    maxAngle=Math.Max(maxAngle,(float)(2*Math.Acos(Math.Min(1,dot))*180/Math.PI));
                }
                if(frame>=60&&frame<360&&actor.Footstep)steps++;
                foreach(int foot in new[]{13,16}){
                    var b=bones[foot];var a=prev[foot];
                    var hip=bones[foot+2].p;
                    var axis=(b.p-hip).normalized;
                    var knee=Vector3.ProjectOnPlane(bones[foot+1].p-hip,axis);
                    Check(knee.z>0,"Knee folded away from sight");
                    Check(Math.Abs((hip-bones[19].p).magnitude-8.4f*Unit)<.0001f,"Hip detached");
                    if(jump>0)continue;
                    Check(Height(b)>-.002f,"Combat foot penetration");
                    Check((b.q*Vector3.forward).z>.42f,"Shoe flipped backwards");
                    if(frame<60||frame>=360||Height(b)>=.004f||Height(a)>=.004f)continue;
                    var pivot=((b.q*Sole[0]).y<(b.q*Sole[1]).y?Sole[0]:Sole[1])*Unit;
                    var delta=b.p+b.q*pivot-(a.p+a.q*pivot)+v*Dt;
                    delta.y=0;slip+=delta.magnitude;contacts++;
                }
            }
            float mean=1000*slip/(Dt*contacts);
            if(mean>1)Console.WriteLine($"Drift speed={speed} dir={dir} mean={mean} contacts={contacts}");
            Check(contacts>55&&steps>=12&&steps<30,"Combat gait cadence");
            Check(Height(bones[13])<.003&&Height(bones[16])<.003,"Combat idle after reversing");
            maxSlip=Math.Max(maxSlip,mean);cases++;
        }
        Console.WriteLine($"Combat {cases} cases, max mean slip {maxSlip:F3} mm/s, max pelvis yaw {maxYaw:F1} deg, min ankle gap {minGap*100:F1} cm, peak joint change {maxAngle:F1} deg");
        Check(maxSlip<1&&maxYaw<22&&minGap>.1f&&maxAngle<55,"Combat transitions");
    }
    static void Main(){
        var bytes=File.ReadAllBytes("Assets/Campus/motion.bytes");
        Console.WriteLine($"Offline simulation, System.Numerics, 60 Hz, {BitConverter.ToInt32(bytes,4)} frames/track. No Unity runtime.");
        actor=new StudentMotion(bones,bytes);
        Gait(1.6f,161*Unit);Gait(2.25f,161*Unit);Gait(5.2f,287*Unit);
        Transitions();
        Combat();
    }
}
