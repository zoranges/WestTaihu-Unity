using UnityEngine;
using static WestTaihu.ArenaMesh;

namespace WestTaihu
{
    sealed class CloudDrone
    {
        public Vector3 position;
        public int hp;
        public float cooldown,flash;
        public bool Live=>hp>0;
        public float Radius {get;private set;}
        readonly Transform body,motor,lens,charge,gauge,fill;
        readonly Material baseMat;
        readonly MeshRenderer shell;
        int maxHP;
        Vector3 home;
        float blocked,course;
        public int Id=>id;
        readonly int id;
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        public CloudDrone(Transform root,Material surface,Material glow,int index,CloudDrone template)
        {
            id=index;baseMat=surface;
            if(template==null){
                var armor=new ArenaMesh();
                var hot=new ArenaMesh();
                var fan=new ArenaMesh();
                var dark=Paint(0x1b2838);var red=Paint(0xe34522);var pearl=Paint(0xffede1);
                var amber=Paint(0xff993e);var gray=Paint(0x48566b);
                armor.Sphere(Vector3.zero,V(.61f,.51f,.47f),dark,18,11);
                armor.Sphere(V(0,.185f,0),V(.665f,.416f,.47f),red,18,10);
                armor.Cylinder(V(0,0,.31f),V(0,0,.54f),.375f,dark,20);
                armor.Ring(V(0,0,.51f),Vector3.forward,.383f,.061f,.084f,pearl,20);
                hot.Ring(V(0,0,.566f),Vector3.forward,.276f,.071f,.035f,Paint(0xff4723),24);
                hot.Sphere(V(0,0,.572f),V(.148f,.148f,.064f),Paint(0xffeb85),14,8);
                armor.Cylinder(V(0,-.365f,0),V(0,-.57f,0),.26f,gray);
                hot.Cylinder(V(0,-.57f,0),V(0,-.61f,0),.23f,amber);
                for(int s=-1;s<=1;s+=2){
                    var tip=V(s*.865f,.13f,0);
                    armor.Beam(V(s*.4f,-.065f,0),tip,.25f,.16f,gray);
                    armor.Ring(tip,Vector3.up,.362f,.106f,.186f,dark,18);
                    armor.Ring(tip+Vector3.up*.09f,Vector3.up,.381f,.064f,.102f,pearl,18);
                    hot.Ring(tip-Vector3.up*.059f,Vector3.up,.414f,.019f,.044f,Paint(0xff4721),18);
                    armor.Cylinder(tip-Vector3.up*.17f,tip+Vector3.up*.166f,.101f,red);
                    armor.Beam(V(s*.33f,.32f,-.16f),V(s*.5f,.72f,-.31f),.105f,.135f,pearl);
                    hot.Sphere(V(s*.5f,.72f,-.31f),Vector3.one*.065f,amber,8,4);
                    armor.Beam(V(s*.34f,-.21f,.25f),V(s*.51f,-.52f,.26f),.12f,.11f,red);
                    armor.Box(V(s*.525f,-.524f,.27f),V(.12f,.105f,.36f),dark);
                    armor.Box(V(s*.545f,.083f,.295f),V(.148f,.24f,.069f),pearl);
                }
                for(int i=0;i<3;i++){
                    var rot=Quaternion.Euler(0,i*120,0);
                    fan.Box(rot*V(.168f,0,0),V(.244f,.032f,.077f),gray,rot);
                }
                body=armor.Build(root,"Interceptor",surface);
                hot.Build(body,"Lens",glow);
                motor=fan.Build(body,"Fan",surface);
                motor.localPosition=V(-.865f,.162f,0);
                var second=Object.Instantiate(motor,body,false);
                second.localPosition=V(.865f,.162f,0);
                var orb=new ArenaMesh();
                orb.Sphere(Vector3.zero,Vector3.one,Paint(0xff7a47),12,6);
                orb.Build(body,"Charging",glow).localPosition=V(0,0,.68f);
                var frame=new ArenaMesh();
                frame.Box(Vector3.zero,V(1.32f,.122f,.04f),dark);
                var bar=frame.Build(root,"Shield",surface);
                var stripe=new ArenaMesh();
                stripe.Box(V(.61f,0,0),V(1.22f,.071f,.019f),Paint(0xff5331));
                stripe.Build(bar,"Fill",glow).localPosition=V(-.61f,0,.032f);
                gauge=bar;
            }else{
                body=Object.Instantiate(template.body,root,false);
                gauge=Object.Instantiate(template.gauge,root,false);
            }
            motor=body.GetChild(1);lens=body.GetChild(2);charge=body.GetChild(3);
            fill=gauge.GetChild(0);
            shell=body.GetComponent<MeshRenderer>();
            Hide();
        }
        public void Hide(){hp=0;body.gameObject.SetActive(false);gauge.gameObject.SetActive(false);}
        public void Sync(SquadWire.Target d,int wave,float dt)
        {
            if(!Live){
                bool elite=wave>1&&id==wave+1;
                Radius=elite?1.04f:.8f;
                body.localScale=Vector3.one*(elite?1.3f:1);
                body.gameObject.SetActive(true);position=d.pos;flash=0;
            }else{
                if(d.hp<hp)flash=.068f;
                position=(d.pos-position).sqrMagnitude>9?d.pos:Vector3.Lerp(position,d.pos,1-Mathf.Exp(-dt*25));
            }
            maxHP=d.maxHp;hp=d.hp;cooldown=d.charge;
        }
        public void Spawn(int wave,Vector3 player,float yaw,CampusField field)
        {
            bool elite=wave>1&&id==wave+1;
            maxHP=hp=elite?156:wave==1?92:108;
            Radius=elite?1.04f:.8f;
            body.localScale=Vector3.one*(elite?1.3f:1);
            blocked=0;course=yaw;
            home=field.Find(id,wave,player,yaw);
            position=home;
            cooldown=3.55f+id*1.43f;flash=0;
            body.gameObject.SetActive(true);gauge.gameObject.SetActive(true);
        }
        public void Fly(float dt,float time,int wave,Vector3 player,float yaw,CampusField field)
        {
            float phase=time*(.65f+.09f*wave)+id*1.68f;
            var target=home+Quaternion.Euler(0,course,0)*V(Mathf.Sin(phase)*2.41f,.54f*Mathf.Sin(phase*1.22f),Mathf.Sin(phase*.65f)*3.1f);
            var gap=player-target;gap.y=0;
            if(gap.magnitude>13)target+=gap.normalized*(gap.magnitude-13)*.51f;
            else if(gap.magnitude<4)target-=gap.normalized*(4-gap.magnitude);
            var eye=player+Vector3.up*1.25f;
            bool visible=field.Clear(position,eye);
            blocked=visible?0:blocked+dt;
            if(!visible)target.y=Mathf.Max(player.y+4.55f,target.y);
            // Re-enter the encounter with a fresh warning if the player
            // leaves this street or takes a turn behind a building.
            if(blocked>3.2f||(eye-position).sqrMagnitude>32*32){
                home=position=field.Find(id,wave,player,yaw);
                blocked=0;course=yaw;
                cooldown=2.5f+id*.47f;
                return;
            }
            var to=target-position;
            float step=Mathf.Min(to.magnitude,dt*(1.5f+.29f*wave)*(cooldown<.92f?.17f:1));
            if(step>0){
                var dir=to.normalized;
                position+=dir*field.Trace(position,dir,step,.89f);
            }
            field.Track(id,position,true);
        }
        public void Show(float dt,float time,Vector3 player,Camera cam,Material hurt,CampusField field)
        {
            var aim=player+Vector3.up*1.22f-position;
            var rotation=Quaternion.LookRotation(aim)*Quaternion.Euler(0,0,5*Mathf.Sin(time*1.8f+id));
            body.SetPositionAndRotation(position,rotation);
            motor.localRotation=lens.localRotation=Quaternion.Euler(0,time*1180,0);
            flash=Mathf.MoveTowards(flash,0,dt);
            var mat=flash>0?hurt:baseMat;
            if(shell.sharedMaterial!=mat)shell.sharedMaterial=mat;
            float windup=Mathf.Clamp01(1-cooldown/.92f);
            charge.localScale=Vector3.one*windup*(.29f+.056f*Mathf.Sin(time*36));
            var camPos=cam.transform.position;
            var offset=position-camPos;
            float size=Mathf.Clamp(offset.magnitude*.056f,.69f,1.52f);
            gauge.SetPositionAndRotation(position+Vector3.up*(Radius+.35f*size),Quaternion.LookRotation(-cam.transform.forward));
            gauge.localScale=V(size*(windup>0?1.08f:1),size*(1+windup),size);
            fill.localScale=V(hp/(float)maxHP,1,1);
            bool visible=field.Clear(camPos,position);
            if(gauge.gameObject.activeSelf!=visible)gauge.gameObject.SetActive(visible);
        }
    }
}
