using UnityEngine;

namespace WestTaihu
{
    // The twenty student joints are siblings, so all motion below is solved in
    // actor space. Run after StudentMotion.Apply, without changing its samples.
    public sealed class CombatRig
    {
        const int Eyes=0, Head=1, Charm=2, Pack=3, Left=7, Right=11, Chest=12;
        const float Unit=.00981f, Upper=30.9f*Unit, Lower=25.88f*Unit;
        readonly Transform[] joints;
        readonly Transform mount;
        readonly Blaster[] models;
        bool active;
        int selected;
        float clock,priorKick,flashTime,roll,shotPhase,landing,previousReload;
        bool airborne,posed;
        Quaternion packFollow,neckFollow;
        Response drive,focus,bodyPitch,footSwing,footLift,pressure,shoulderKick,twist;

        // Exact critically damped response over one frame. Preserve velocity
        // if the player reverses an input partway through an animation.
        struct Response
        {
            float value,velocity;
            public float Follow(float target,float rate,float dt)
            {
                if(dt<=0){value=target;velocity=0;return value;}
                float offset=value-target,advance=(velocity+rate*offset)*dt;
                float decay=Mathf.Exp(-rate*dt);
                value=target+(offset+advance)*decay;
                velocity=(velocity-rate*advance)*decay;
                return value;
            }
        }

        sealed class Blaster
        {
            public Transform frame,cell,flash,slide;
            public Vector3 tip,socket;
        }
        public Vector3 Muzzle => models[selected].frame.TransformPoint(models[selected].tip);

        public CombatRig(Transform actor,Transform[] joints,Material surface,Material glow)
        {
            this.joints=joints;
            mount=Node(actor,"Sport emitters");
            models=new[]{Build(false,surface,glow),Build(true,surface,glow)};
            models[1].frame.gameObject.SetActive(false);
            SetActive(false);
        }
        public void SetActive(bool value)
        {
            active=value;
            mount.gameObject.SetActive(value);
            if(value)return;
            priorKick=flashTime=clock=roll=shotPhase=previousReload=0;
            landing=1;
            posed=airborne=false;
            drive=focus=bodyPitch=footSwing=footLift=pressure=shoulderKick=twist=default;
            foreach(var model in models)model.flash.gameObject.SetActive(false);
        }
        static Transform Node(Transform parent,string name)
        {
            var obj=new GameObject(name){layer=29};
            obj.transform.SetParent(parent,false);
            return obj.transform;
        }
        static float Smooth(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        static float Interval(float t,float a,float b,float c,float d)=>Smooth(t,a,b)*(1-Smooth(t,c,d));
        static Vector3 M(float x,float y,float z)=>new Vector3(x,y,z)*.001f;
        static Quaternion R(float x,float y=0,float z=0)=>Quaternion.Euler(x,y,z);

        public void Apply(float dt,int weapon,float aim,float pitch,float speed,float jump,
                          float kick,float reload,float swap,bool sprint)
        {
            if(!active)return;
            int next=weapon==1?1:0;
            if(selected!=next){
                models[selected].frame.gameObject.SetActive(false);
                selected=next;
                models[selected].frame.gameObject.SetActive(true);
                priorKick=flashTime=0;
            }
            var gun=models[selected];
            bool heavy=selected==1;
            dt=Mathf.Max(0,dt);
            kick=Mathf.Clamp01(kick);
            clock=Mathf.Repeat(clock+dt,2*Mathf.PI/3.1f);
            if(airborne&&jump<=0)landing=0;
            airborne=jump>0;
            landing+=dt;
            float air=Interval(jump,0,.19f,.71f,1);
            float lift=Interval(jump,0,.13f,.18f,.46f);
            float fall=Interval(jump,.48f,.79f,.87f,1);
            float land=Interval(landing,0,.075f,.089f,.25f);
            float moving=Smooth(speed,0,2.4f)*(1-air);
            // The feet have already been planted and turned for strafing.
            // Measure separation along that heading, so arms cannot drift
            // out of phase with the walk cycle or keep bobbing at a wall.
            var heading=Vector3.Cross(joints[18].localPosition-joints[15].localPosition,Vector3.up).normalized;
            var feet=joints[16].localPosition-joints[13].localPosition;
            float separation=(feet.x*heading.x+feet.z*heading.z)/Mathf.Lerp(.5f,.76f,Smooth(speed,2,5));
            float step=Mathf.Clamp(separation,-1,1);
            float stride=footSwing.Follow(step*moving,35,dt);
            float bounce=footLift.Follow((step*step*2-1)*moving,42,dt);

            // The game cancels the reload immediately on swap. Keep its last
            // pose until the stowing motion has taken the weight of the gun.
            if(swap<=0)previousReload=reload;
            float latch=1-Smooth(swap,0,.45f);
            reload=previousReload;
            float load=Interval(reload,0,.21f,.78f,1)*latch;
            float stow=Interval(swap,0,.48f,.52f,1);
            float sight=focus.Follow(Mathf.Clamp01(aim),72,dt)*(1-load)*(1-stow);
            float dash=drive.Follow(sprint?moving*(1-aim):0,23,dt);
            float ready=Mathf.Clamp01(1-sight-dash-stow);

            // A shot has a fast optical pulse and a slower weighted return.
            // Do not touch Unity's global random stream for camera-independent kick.
            if(kick>priorKick+.001f){
                shotPhase=Mathf.Repeat(shotPhase+2.39996f,Mathf.PI*2);
                roll=Mathf.Sin(shotPhase);
                flashTime=heavy?.082f:.052f;
            }else flashTime=Mathf.Max(0,flashTime-dt);
            priorKick=kick;
            // Light appears on the shot frame. The slide and hands move next,
            // with the heavier shoulder girdle and pack following the impact.
            float impulse=pressure.Follow(kick,heavy?39:57,dt);
            float absorb=shoulderKick.Follow(impulse,33,dt);
            float shake=twist.Follow(roll*kick,48,dt);
            float hold=1-sight*.85f;
            float look=Mathf.Clamp(pitch,-65,70);
            float torsoLook=bodyPitch.Follow(look,42,posed?dt:0);
            float lean=5+5*sight+6*dash+torsoLook*.28f+1.7f*air+1.4f*lift-1.3f*fall
                       +3.6f*land-absorb*(heavy?3:1.55f);
            // Right shoulder back, left shoulder forward. Carry the independent
            // pack bounce and eyelid scale through the chest rotation.
            var chest=joints[Chest];
            var basePos=chest.localPosition;
            var chestQ=R(lean,21+5*sight+4*ready+13*load-5*dash+stride*(2+dash)*hold+1.9f*absorb,
                         -2-sight*2+stride*1.8f*hold+.75f*shake+1.4f*load);
            chestQ=Quaternion.Slerp(chestQ,chest.localRotation,.09f);
            var delta=chestQ*Quaternion.Inverse(chest.localRotation);
            var head=joints[Head];
            var eye=joints[Eyes];
            var headAt=basePos+delta*(head.localPosition-basePos);
            // Lead the sight with the eyes. Reduce neck twist on reload by
            // following the hand, and counter-roll the shoulders on each step.
            var headQ=R(look*.52f+torsoLook*.16f+4+6*load+3*sight+1.85f*land-.8f*absorb,
                        1-2*sight+9*load+2*dash-.74f*stride,
                        -2-10*sight-.76f*stride*hold+2.5f*load);
            headQ=Quaternion.Slerp(headQ,head.localRotation,.06f);
            neckFollow=posed?Quaternion.Slerp(neckFollow,headQ,1-Mathf.Exp(-dt*40)):headQ;
            headQ=neckFollow;
            var neck=headQ*Quaternion.Inverse(head.localRotation);
            eye.SetLocalPositionAndRotation(headAt+neck*(eye.localPosition-head.localPosition),neck*eye.localRotation);
            head.SetLocalPositionAndRotation(headAt,headQ);
            // Retain the original pack contact and bounce. Only its rotation
            // trails the torso; carry the charm through that same rotation.
            packFollow=posed?Quaternion.Slerp(packFollow,chestQ,1-Mathf.Exp(-dt*14)):chestQ;
            var inertia=Quaternion.Slerp(chestQ,packFollow,.34f)*Quaternion.Inverse(chestQ);
            var packTurn=inertia*R(1.4f*lift-1.2f*fall-2.3f*land,.6f*stride,.74f*stride)*delta;
            var pack=joints[Pack];
            var charm=joints[Charm];
            var packAt=basePos+delta*(pack.localPosition-basePos);
            charm.SetLocalPositionAndRotation(packAt+packTurn*(charm.localPosition-pack.localPosition),
                packTurn*charm.localRotation);
            pack.SetLocalPositionAndRotation(packAt,packTurn*pack.localRotation);
            posed=true;
            chest.localRotation=chestQ;
            Vector3 Shoulder(int index)=>basePos+delta*(joints[index].localPosition-basePos);
            var right=Shoulder(Right);
            var left=Shoulder(Left);
            float breath=Mathf.Sin(clock*3.1f);
            // High ready exposes the receiver over the shoulder. On reload
            // roll the socket out to the right, toward the follow camera.
            float weight=heavy?1.18f:1;
            var tilt=R(look*(1-.24f*load-.6f*stow-.24f*dash)
                       +hold*(2+2.4f*lift-1.8f*fall+3*land+.95f*bounce+.49f*breath)*weight
                       +13*dash-25*load+40*stow-impulse*(heavy?8.8f:4.2f)+absorb*1.7f,
                       -17*dash+4*load-8*stow+stride*hold*1.56f+shake*1.48f,
                       -4*hold+13*dash+61*load+21*stow+shake*3.4f+.8f*stride);
            var butt=right+M(-14-39*sight+42*ready-28*load+8*stride*hold,
                         -71+144*sight+122*ready-4*load-25*stow
                         +hold*(7*bounce+3*breath-9*lift+9*fall+11*land),88+43*load+45*dash+25*stow);
            var origin=butt+tilt*M(0,0,215-(heavy?42:22)*impulse);
            var rightGrip=M(28,-96,-93);
            var support=M(-29,heavy?-91:-88,heavy?133:147);
            // Move the support hand from the foregrip to the cartridge before
            // drawing it clear, then seat the replacement before releasing it.
            float grasp=Interval(reload,.06f,.23f,.76f,.95f)*latch;
            float extract=Interval(reload,.22f,.42f,.58f,.765f)*latch;
            float arc=Interval(reload,.30f,.5f,.51f,.71f)*latch;
            float tuck=(Interval(reload,.12f,.18f,.18f,.235f)+Interval(reload,.77f,.82f,.84f,.945f))*latch;
            var socket=gun.socket+M(-54*arc,-137*extract-26*arc,-24*arc);
            var cellQ=R(-17*arc,22*arc,-19*arc);
            gun.cell.SetLocalPositionAndRotation(socket,cellQ);
            var hand=Vector3.Lerp(support,socket+cellQ*M(heavy?-48:-28,-37,-57),grasp)+M(-32*tuck,-55*tuck,0);
            var lw=tilt*hand;
            var rw=tilt*rightGrip;
            // At a steep look angle slide the stock against the shoulder
            // rather than stretching either arm away from its contact point.
            const float reach=Upper+Lower-.009f;
            var excess=origin+lw-left;
            if(excess.sqrMagnitude>reach*reach)origin+=excess.normalized*reach-excess;
            excess=origin+rw-right;
            if(excess.sqrMagnitude>reach*reach)origin+=excess.normalized*reach-excess;
            gun.frame.SetLocalPositionAndRotation(origin,tilt);
            Arm(Right,right,origin+rw,tilt*R(-75),new Vector3(.77f-.34f*ready+.11f*absorb,-1,-.32f),-18-4*impulse);
            Arm(Left,left,origin+lw,tilt*Quaternion.Slerp(R(-82),cellQ*R(-76),grasp),
                new Vector3(-.56f-.093f*absorb,-1,-.37f),23-grasp*18+3*impulse);
            gun.slide.localPosition=M(0,0,-impulse*(heavy?67:34));
            var flash=gun.flash;
            if(flash.gameObject.activeSelf!=(flashTime>0))flash.gameObject.SetActive(flashTime>0);
            if(flashTime>0){
                float f=flashTime/(heavy?.082f:.052f);
                flash.localRotation=R(0,0,heavy?roll*6:shotPhase*Mathf.Rad2Deg);
                flash.localScale=new Vector3(.59f+.41f*f,.59f+.41f*f,.12f+f*(.87f+.14f*roll));
            }
        }
        // A two-link solve using the exported shoulder and elbow segment
        // lengths. The shared hinge axis keeps cuff stripes and watch upright.
        void Arm(int index,Vector3 shoulder,Vector3 target,Quaternion wrist,Vector3 pole,float curl)
        {
            var axis=target-shoulder;
            float d=Mathf.Clamp(axis.magnitude,Upper-Lower+.001f,Upper+Lower-.001f);
            axis=axis.normalized;
            var bend=Vector3.ProjectOnPlane(pole,axis);
            if(bend.sqrMagnitude<.00001f)bend=Vector3.ProjectOnPlane(Vector3.up,axis);
            float along=(Upper*Upper-Lower*Lower+d*d)/(2*d);
            var elbow=shoulder+axis*along+bend.normalized*Mathf.Sqrt(Mathf.Max(0,Upper*Upper-along*along));
            var palm=shoulder+axis*d;
            var upper=shoulder-elbow;
            var fore=elbow-palm;
            var hinge=Vector3.Cross(fore,upper).normalized;
            joints[index].SetLocalPositionAndRotation(shoulder,Quaternion.LookRotation(Vector3.Cross(hinge,upper),upper));
            joints[index-1].SetLocalPositionAndRotation(elbow,Quaternion.LookRotation(Vector3.Cross(hinge,fore),fore));
            joints[index-2].SetLocalPositionAndRotation(palm,wrist);
            joints[index-3].SetLocalPositionAndRotation(palm+wrist*(Vector3.down*(7.1f*Unit)),wrist*R(0,0,curl));
        }

        // Millimetres in the emitter frame: +Z down the optic axis, grip
        // directly below zero. Bake each material and moving part only once.
        static Color32 C(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static readonly Color32 Rubber=C(0x121725),Dark=C(0x222c3e),Alloy=C(0x53647a),Steel=C(0xaabdc9),
            Ceramic=C(0xe8eff1),Blue=C(0x2165cb),Orange=C(0xff6518),Copper=C(0xad4826),
            Ice=C(0x76faff),Amber=C(0xffb837);
        static void Box(ArenaMesh m,Color32 col,float x,float y,float z,float w,float h,float d,float pitch=0)
            =>m.Box(M(x,y,z),M(w,h,d),col,R(pitch));
        static void Rod(ArenaMesh m,Color32 col,float x,float y,float z,float end,float r,int sides=12)
            =>m.Cylinder(M(x,y,z),M(x,y,end),r*.001f,col,sides);
        static void Pin(ArenaMesh m,Color32 col,float halfWidth,float y,float z,float r,int sides=8)
            =>m.Cylinder(M(-halfWidth,y,z),M(halfWidth,y,z),r*.001f,col,sides);
        static void Quad(ArenaMesh m,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)
        {
            m.Tri(a,b,c,color);
            m.Tri(a,c,d,color);
        }
        // A bevelled extrusion, with an optional swept leading edge.
        static void Shell(ArenaMesh m,Color32 col,float y,float z0,float z1,float w,float h,float bevel,
                          float sweep=0,float x=0)
        {
            float a=w*.5f,b=h*.5f,c=bevel;
            var section=new Vector3[]{
                M(a-c,b,0),M(-a+c,b,0),M(-a,b-c,0),M(-a,-b+c,0),
                M(-a+c,-b,0),M(a-c,-b,0),M(a,-b+c,0),M(a,b-c,0)
            };
            Vector3 End(int i,bool front){
                var p=section[i];
                return M(x,y,(front?z1:z0)+sweep*p.y*1000/h)+p;
            }
            for(int i=0;i<8;i++){
                int j=(i+1)%8;
                Quad(m,End(i,false),End(j,false),End(j,true),End(i,true),col);
                if(i<=0||i>=7)continue;
                m.Tri(End(0,true),End(i,true),End(j,true),col);
                m.Tri(End(0,false),End(j,false),End(i,false),col);
            }
        }
        Blaster Build(bool heavy,Material surface,Material glow)
        {
            var gun=new Blaster{
                frame=Node(mount,heavy?"赤曜":"流光"),
                tip=M(0,0,heavy?494:567),
                socket=M(0,heavy?-86:-101,heavy?95:105)
            };
            var body=new ArenaMesh();
            var lights=new ArenaMesh();
            var cell=new ArenaMesh();
            var slide=new ArenaMesh();
            var burst=new ArenaMesh();
            Color32 main=heavy?Dark:Ceramic,accent=heavy?Orange:Blue,light=heavy?Amber:Ice;
            // Heel, cheek rest and open shoulder brace. Bright rear tabs
            // keep the silhouette legible in the over-the-shoulder view.
            Shell(body,Rubber,-12,-224,-206,heavy?68:52,141,10,9);
            Shell(body,main,-12,-207,-176,heavy?69:56,133,12,9);
            Shell(body,Alloy,4,-188,-45,40,40,6);
            Shell(body,accent,22,-191,-76,55,45,10,-27);
            Shell(body,Rubber,43,-180,-83,51,12,5,-5);
            Box(body,accent,0,-42,-132,34,17,145,-25);
            Pin(body,Steel,32,20,-167,5);
            for(int i=-2;i<=2;i++)Box(body,Alloy,0,21*i-12,-225+1.34f*i,37,4,3);
            for(int s=-1;s<=1;s+=2){
                Box(lights,light,s*21,29,-209,7,28,7,5);
                Box(body,Dark,s*28,21,-116,3,8,54);
                Box(lights,light,s*30,21,-120,3,4,33);
            }
            // Palm swell, ribbed grips and arched guard.
            Box(body,Rubber,0,-89,-8,35,134,43,14);
            Box(body,Alloy,0,-144,-21,40,15,51,14);
            for(int i=0;i<6;i++)Box(body,Dark,0,-75-i*10,-5-i*2.5f,39,5,46,14);
            Box(body,Dark,0,-97,33,15,10,63);
            Box(body,Dark,0,-71,63,15,55,10,-7);
            Box(body,Orange,0,-64,33,11,33,9,21);
            var grip=heavy?209:223;
            Box(body,Rubber,0,-81,grip,36,88,42,7);
            Box(body,accent,0,-121,grip-5,42,13,51,7);
            for(int i=0;i<4;i++)Box(body,Alloy,0,-65-12*i,grip+1-1.48f*i,39,4,45,7);
            // A suspended reflex dot framed by a polygonal open hood.
            float rail=heavy?63:53;
            Box(body,Rubber,0,rail,20,41,13,186);
            for(int i=0;i<11;i++)Box(body,Alloy,0,rail+8,-60+16*i,47,6,10);
            Box(body,Dark,0,rail+16,9,63,16,72);
            for(int s=-1;s<=1;s+=2){
                Box(body,main,29*s,rail+41,7,9,47,34);
                body.Box(M(23*s,rail+67,7),M(9,22,34),main,R(0,0,43*s));
                Box(lights,light,s*28,rail+38,-11,4,12,4);
            }
            Box(body,accent,0,rail+74,7,34,9,34);
            Box(lights,heavy?Orange:Ice,0,rail+45,5,6,6,2);
            Box(lights,light,0,rail+26,-12,14,4,4);
            if(heavy)Scatter(body,lights,cell,slide);
            else Carbine(body,lights,cell,slide);
            Flash(burst,heavy);
            body.Build(gun.frame,"Cladding",surface);
            lights.Build(gun.frame,"Energy channels",glow);
            gun.cell=cell.Build(gun.frame,"Charge cell",surface);
            gun.cell.localPosition=gun.socket;
            gun.slide=slide.Build(gun.frame,"Induction sleeve",surface);
            gun.flash=burst.Build(gun.frame,"Discharge",glow);
            gun.flash.localPosition=gun.tip;
            gun.flash.gameObject.SetActive(false);
            return gun;
        }

        static void Carbine(ArenaMesh body,ArenaMesh lights,ArenaMesh cell,ArenaMesh slide)
        {
            Shell(body,Dark,0,-87,197,75,99,14);
            Shell(body,Ceramic,2,-65,160,82,94,15,-23);
            Shell(body,Blue,2,-76,-43,86,95,15,-23);
            Shell(body,Orange,2,-36,-25,86,95,15,-23);
            Shell(body,Alloy,-48,62,147,73,31,7,6);
            Shell(body,Blue,-6,157,301,79,81,14,-31);
            Shell(body,Dark,0,277,417,56,63,10);
            Shell(body,Ceramic,3,270,394,71,69,13,28);
            Shell(body,Blue,3,386,411,75,70,14,28);
            Pin(body,Alloy,44,18,-56,9);
            Pin(body,Steel,45,18,-56,4,6);
            for(int s=-1;s<=1;s+=2){
                Box(body,Dark,s*42,11,55,5,25,146);
                Box(body,Blue,s*45,11,104,4,16,37);
                for(int j=0;j<5;j++)Box(lights,Ice,s*45,11,-4+j*18,3,10,12,-12);
                Box(body,Steel,s*42,-19,42,4,5,82);
                Box(body,Orange,s*42,-19,104,4,6,24);
                Box(body,Dark,s*40,-2,226,4,22,110);
                Box(lights,Ice,s*43,-2,241,3,5,68);
                for(int j=0;j<4;j++)Box(body,Dark,s*36,7,309+j*19,4,32,9,-22);
                Box(body,Ceramic,s*40,-21,169,5,25,8,27);
                Box(body,Ceramic,s*40,-2,169,5,22,8,-27);
            }
            Pin(body,Dark,43,-19,139,5,6);
            Pin(body,Steel,41,18,178,5,6);
            Box(body,Dark,0,46,380,14,29,14);
            Box(lights,Orange,0,63,380,7,8,6);
            Rod(body,Rubber,0,0,392,553,20,16);
            for(int j=0;j<5;j++)Rod(body,Alloy,0,0,421+j*12,426+j*12,25,16);
            Rod(lights,Ice,0,0,483,497,23,16);
            Rod(body,Blue,0,0,497,511,31,16);
            Rod(body,Orange,0,0,511,519,32,16);
            Rod(body,Dark,0,0,519,564,31,16);
            for(int i=0;i<8;i++){
                float a=i*Mathf.PI*.25f;
                body.Box(M(30*Mathf.Cos(a),30*Mathf.Sin(a),541),M(5,11,31),Alloy,R(0,0,i*45));
            }
            Rod(lights,Ice,0,0,563,565,20,16);
            Rod(body,Rubber,0,0,565,567,14,16);
            Shell(slide,Blue,40,157,267,66,23,6,-7);
            Box(slide,Orange,0,52,207,42,5,66);
            for(int i=0;i<3;i++)Box(slide,Dark,0,54,186+i*19,57,4,8);
            Shell(cell,Dark,0,-36,36,54,147,8,-25);
            Shell(cell,Blue,-24,-38,38,58,65,8,-11);
            Shell(cell,Orange,-54,-34,44,61,11,4,-2);
            Shell(cell,Alloy,-68,-30,53,63,19,6,-3);
            for(int s=-1;s<=1;s+=2){
                Box(cell,Rubber,29*s,-18,5,4,44,28,-10);
                for(int i=0;i<3;i++)Box(cell,Ice,32*s,-3-i*12,2+i*2,3,6,14,-10);
            }
        }

        static void Scatter(ArenaMesh body,ArenaMesh lights,ArenaMesh cell,ArenaMesh slide)
        {
            Shell(body,Rubber,0,-94,201,95,119,18);
            Shell(body,Dark,0,-72,172,105,112,19,21);
            Shell(body,Orange,0,-73,-42,111,115,20,21);
            Shell(body,Copper,0,-42,-34,110,114,20,21);
            Shell(body,Alloy,-51,39,149,101,41,8);
            Shell(body,Orange,1,145,236,104,119,16,-27);
            Pin(body,Rubber,57,4,81,34,16);
            Pin(body,Alloy,59,4,81,27,16);
            Pin(body,Orange,60,4,81,21,16);
            Pin(lights,Amber,61,4,81,16,16);
            Pin(body,Rubber,62,4,81,11,8);
            for(int s=-1;s<=1;s+=2){
                for(int i=0;i<3;i++)Box(body,Alloy,53*s,8,-14+17*i,5,46,8,-18);
                Box(body,Rubber,52*s,3,188,4,59,79);
                for(int i=0;i<3;i++)Box(lights,Amber,55*s,3,170+i*19,3,37,9,-19);
                Box(body,Copper,s*41,0,331,11,13,214);
                Box(lights,Orange,s*47,0,352,3,5,167);
                float h=31*s;
                Rod(body,Rubber,0,h,219,469,34,16);
                Rod(body,Alloy,0,h,360,455,29,16);
                Rod(body,Dark,0,h,431,489,37,16);
                Rod(body,Orange,0,h,437,454,39,16);
                Rod(body,Alloy,0,h,479,490,38,16);
                Rod(lights,Amber,0,h,490,492,25,16);
                Rod(body,Rubber,0,h,492,494,19,16);
            }
            Box(body,Dark,0,72,429,28,27,19);
            Box(lights,Amber,0,83,418,13,7,5);
            for(int i=0;i<4;i++){
                Shell(slide,i==0?Orange:Dark,0,257+i*27,273+i*27,95,142,17,9);
                Box(slide,Alloy,0,72,265+i*27,40,5,11);
            }
            Box(slide,Orange,0,-71,298,64,16,117);
            Pin(cell,Rubber,48,-18,0,63,20);
            Pin(cell,Alloy,52,-18,0,54,20);
            Pin(cell,Orange,54,-18,0,42,20);
            Pin(cell,Dark,56,-18,0,32,16);
            Pin(cell,Steel,58,-18,0,13,8);
            for(int s=-1;s<=1;s+=2)for(int i=0;i<8;i++){
                float a=i*Mathf.PI*.25f;
                cell.Box(M(53*s,-18+48*Mathf.Cos(a),48*Mathf.Sin(a)),M(5,8,7),Rubber,R(i*45));
            }
        }

        // A small faceted plume with a hot core. Every spike points out
        // from the virtual emitter, with no particles or extra lights.
        static void Flash(ArenaMesh mesh,bool heavy)
        {
            Color32 core=C(0xfff8d8),outer=heavy?Orange:C(0x42caff);
            void Spike(Vector3 start,Vector3 end,float width,Color32 col)
            {
                var dir=(end-start).normalized;
                var u=Vector3.Cross(dir,Vector3.up).normalized*width;
                var v=Vector3.Cross(dir,u);
                var m=Vector3.Lerp(start,end,.24f);
                var rim=new[]{m+u,m+v,m-u,m-v};
                for(int i=0;i<4;i++){
                    var a=rim[i];
                    var b=rim[(i+1)%4];
                    mesh.Tri(start,b,a,col);
                    mesh.Tri(a,b,end,col);
                }
            }
            for(int s=heavy?-1:0;s<=1;s+=2){
                var p=M(0,s*31,-7);
                Spike(p,p+M(0,s*22,heavy?294:216),heavy?.039f:.026f,core);
                for(int i=0;i<7;i++){
                    float a=i*Mathf.PI*2/7+.33f*s;
                    float r=(heavy?119:74)*(i%2==0?1:.65f);
                    Spike(p,p+M(r*Mathf.Cos(a),r*Mathf.Sin(a),72+23*(i%4)),.012f,i%3==1?core:outer);
                }
            }
        }
    }
}
