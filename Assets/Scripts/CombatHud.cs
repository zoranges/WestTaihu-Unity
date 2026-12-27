using System;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace WestTaihu
{
    public sealed partial class CombatHud : IDisposable
    {
        public Vector2 Move {get;private set;}
        public Vector2 Look {get;private set;}
        public bool Fire {get;private set;}
        public bool Aim {get;private set;}
        public bool Jump {get;private set;}
        public bool Reload {get;private set;}
        public bool Swap {get;private set;}
        public bool Pause {get;private set;}
        public bool Restart {get;private set;}
        public bool Exit {get;private set;}
        public bool Sound {get;private set;}

        static readonly Color white=new Color32(248,252,255,255),cyan=new Color32(122,241,255,255),
            gold=new Color32(255,205,116,255),red=new Color32(255,108,83,255),navy=new Color32(10,26,51,254),
            mist=new Color32(191,218,242,255),night=new Color32(7,20,43,202);
        readonly CampusGlass glass=new CampusGlass();
        readonly CombatArt art=new CombatArt();
        readonly Font font;
        readonly Canvas canvas;
        readonly RectTransform root;
        readonly RectTransform[] hairs=new RectTransform[4];
        readonly Image[] marks=new Image[4];
        readonly Image[] stages=new Image[3];
        const float RadarSize=146, RadarSpan=100;
        static readonly int MapPos=Shader.PropertyToID("_PlayerMap"),MapGoal=Shader.PropertyToID("_GoalMap");
        readonly RectTransform[] contacts=new RectTransform[5];
        readonly Vector2?[] contactOffsets=new Vector2?[5];
        Vector3 radarPose;
        bool radarReady;
        RawImage radar;
        Material radarMaterial;
        RectTransform play,menu,stick,thumb,reticle,flash,hint,menuHelp,summary;
        Image trigger,scope,reloadButton,jumpButton,weaponPanel,weaponIcon,toggleSound,ammoBar,hpBar,
            hitGlow,threat,heading,charge,menuStripe;
        Text healthLabel,waveLabel,remainingLabel,killsLabel,clock,ammoLabel,reserveLabel,weaponLabel,
            menuTitle,menuSubtitle,statOne,statTwo,statThree,lastScore;
        RectTransform resumeButton;
        ButtonPulse triggerPulse,jumpPulse,soundPulse,reloadPulse,swapPulse;
        Rect safe,screen,fireBox,scopeBox,reloadBox,jumpBox,swapBox,pauseBox,soundBox,resumeBox,restartBox,exitBox;
        float w,h,scale,jumpUntil,reloadUntil,swapUntil,soundUntil;
        int lastState=-1,lastWave,lastRemaining,lastKills,lastHealth,lastWeapon,lastAmmo,lastReserve,lastTime,lastStatus;
        readonly string[] ammoText=new string[25],reserveText=new string[121],timeText=new string[121];
        float lastGap,lastHit,lastHurt,lastBearing,lastRatio,lastReload;
        bool lastFire,lastAim,lastMuted,lastHint;
        Vector2 lastMove;
        const int None=int.MinValue;
        int moveFinger=None,fireFinger=None,lookFinger=None,enteredFrame,pixelWidth,pixelHeight;
        bool resultPending;
        bool active,mouseReady,mouseFire,captured,oldVisible;
        CursorLockMode oldLock;
        Vector2 moveTouch;
        static bool Desktop=>!Application.isMobilePlatform&&!Application.isEditor;

        public CombatHud(Transform owner,Font font)
        {
            this.font=font;
            var obj=new GameObject("校园防卫",typeof(RectTransform),typeof(Canvas));
            obj.transform.SetParent(owner,false);
            canvas=obj.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=30;
            root=Node(canvas.transform,new Rect(),"Safe area");
            root.pivot=Vector2.zero;
            obj.SetActive(false);
        }
        public void SetActive(bool value)
        {
            if(active==value)return;
            active=value;
            ResetPointers();
            if(!value)SetCursor(false);
            canvas.gameObject.SetActive(value);
            if(value){enteredFrame=Time.frameCount;Layout();lastState=-1;}
        }
        void SetCursor(bool locked)
        {
            if(captured==locked||!Desktop)return;
            if(locked){
                oldLock=Cursor.lockState;oldVisible=Cursor.visible;
                Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
            }else{
                Cursor.lockState=oldLock;Cursor.visible=oldVisible;
            }
            captured=locked;
        }
        static RectTransform Node(Transform parent,Rect r,string name="Element")
        {
            var t=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            t.SetParent(parent,false);
            t.anchorMin=t.anchorMax=Vector2.zero;t.pivot=Vector2.one*.5f;
            t.sizeDelta=r.size;t.anchoredPosition=r.center;
            return t;
        }
        static Rect Center(float x,float y,float width,float height)=>new Rect(x-width/2,y-height/2,width,height);
        static Rect Circle(float x,float y,float size)=>Center(x,y,size,size);
        static Image Draw(Transform parent,Rect r,Color color,Sprite sprite=null)
        {
            var image=Node(parent,r).gameObject.AddComponent<Image>();
            image.raycastTarget=false;image.color=color;image.sprite=sprite;
            return image;
        }
        Image Plate(Transform parent,Rect r,Color tint)
        {
            var image=Draw(parent,r,tint,glass.Round);
            image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=3.4f;
            return image;
        }
        Image Capsule(Transform parent,Rect r)
        {
            var image=Draw(parent,r,Color.white,glass.Panel);
            image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=160/r.height;
            return image;
        }
        Text Label(Transform parent,Rect r,string value,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter)
        {
            var t=Node(parent,r,"Text").gameObject.AddComponent<Text>();
            t.raycastTarget=false;t.font=font;t.fontSize=size;t.text=value;t.color=color;
            t.alignment=align;t.supportRichText=false;t.resizeTextForBestFit=true;
            t.resizeTextMinSize=Mathf.Min(size,13);t.resizeTextMaxSize=size;
            return t;
        }
        Image Bar(Transform parent,Rect r,Color color)
        {
            Draw(parent,r,new Color(1,1,1,.21f));
            var bar=Draw(parent,r,color);
            bar.rectTransform.pivot=new Vector2(0,.5f);
            bar.rectTransform.anchoredPosition=new Vector2(r.x,r.center.y);
            return bar;
        }
        static void SetRatio(Image bar,float ratio)
        {
            bar.rectTransform.localScale=new Vector3(Mathf.Clamp01(ratio),1,1);
        }
        static void Show(Transform rect,bool on)
        {
            if(rect.gameObject.activeSelf!=on)rect.gameObject.SetActive(on);
        }
        static Rect SafeArea()
        {
            Rect r=Screen.safeArea;
            return r.width>0&&r.height>0?r:new Rect(0,0,Mathf.Max(Screen.width,1),Mathf.Max(Screen.height,1));
        }
        void Layout()
        {
            ResetPointers();
            for(int i=root.childCount-1;i>=0;i--){
                GameObject old=root.GetChild(i).gameObject;
                old.SetActive(false);Object.Destroy(old);
            }
            safe=SafeArea();scale=Mathf.Min(safe.height/680,safe.width/1120);
            w=safe.width/scale;h=safe.height/scale;
            pixelWidth=Screen.width;pixelHeight=Screen.height;
            screen=new Rect(-safe.x/scale,-safe.y/scale,pixelWidth/scale,pixelHeight/scale);
            canvas.scaleFactor=scale;
            root.anchoredPosition=safe.position/scale;root.sizeDelta=new Vector2(w,h);
            play=Node(root,new Rect(0,0,w,h),"Battle");
            hitGlow=Draw(play,screen,Color.clear,art.Damage);
            BuildReticle();
            BuildStatus();
            BuildControls();
            BuildMenu();
            LayoutSquad();
            lastWave=lastRemaining=lastKills=lastHealth=lastWeapon=lastAmmo=lastReserve=lastTime=lastStatus=-1;
            lastGap=lastHit=lastHurt=lastBearing=lastRatio=lastReload=float.NaN;
            lastFire=lastAim=lastMuted=false;lastHint=true;
            lastState=-1;
        }
        void BuildReticle()
        {
            // Camera aim is the physical viewport centre, independent of cutouts.
            reticle=Node(play,Circle(screen.center.x,screen.center.y,0),"Reticle");
            threat=Draw(reticle,Circle(0,0,218),Color.clear,art.Threat);
            heading=Draw(reticle,Circle(0,0,25),gold,glass.Chevron);
            Draw(reticle,Circle(0,0,6),night,glass.Round);
            Draw(reticle,Circle(0,0,3.7f),white,glass.Round);
            flash=Node(reticle,new Rect(),"Hit");
            for(int i=0;i<4;i++){
                hairs[i]=Node(reticle,new Rect());
                hairs[i].localRotation=Quaternion.Euler(0,0,90*i);
                Draw(hairs[i],Center(0,0,4.4f,11.4f),night);
                Draw(hairs[i],Center(0,0,2.2f,9),white);
                var arm=Node(flash,new Rect());
                arm.localRotation=Quaternion.Euler(0,0,45+90*i);
                marks[i]=Draw(arm,Center(0,17,3.3f,12),Color.clear);
            }
        }
        void BuildRadar()
        {
            radar=Node(play,new Rect(22,h-109-RadarSize,RadarSize,RadarSize),"Campus radar")
                .gameObject.AddComponent<RawImage>();
            radar.raycastTarget=false;
            radar.enabled=radarReady=false;
            Array.Clear(contactOffsets,0,contactOffsets.Length);
            for(int i=0;i<contacts.Length;i++){
                var pin=Draw(radar.transform,Circle(0,0,12),navy,glass.Round);
                contacts[i]=pin.rectTransform;
                Draw(pin.transform,Circle(6,6,9),new Color32(255,60,55,255),glass.Round);
                Draw(pin.transform,Circle(6,6,3),white,glass.Round);
                Show(contacts[i],false);
            }
        }
        internal void Radar(Material map,Texture mapTexture,Atlas atlas,float yaw,Vector3 player,CloudDrone[] drones)
        {
            if(!active||lastState!=0)return;
            // The campus locator draws its own frame, north marker and arrow.
            // Keep the walking destination and the combat zoom independent.
            if(!radarMaterial)radarMaterial=new Material(map);
            var pose=new Vector3(player.x,player.z,yaw);
            if(!radarReady){
                radar.texture=mapTexture;radar.material=radarMaterial;radar.enabled=true;
                radarMaterial.SetVector(MapGoal,new Vector4(0,0,0,RadarSpan/(200*atlas.mapSpan)));
            }
            if(!radarReady||!pose.Equals(radarPose)){
                radarReady=true;radarPose=pose;
                float theta=yaw*Mathf.Deg2Rad;
                radarMaterial.SetVector(MapPos,new Vector4((player.x-atlas.mapX)/atlas.mapSpan,
                    1+(player.z+atlas.mapZ)/atlas.mapSpan,Mathf.Sin(theta),Mathf.Cos(theta)));
            }
            for(int i=0;i<contacts.Length;i++){
                var drone=i<drones.Length?drones[i]:null;
                bool live=drone!=null&&drone.Live;
                var delta=live?drone.position-player:Vector3.zero;
                // World +Z points north. Only the central arrow rotates.
                var dir=new Vector2(delta.x,delta.z);
                var previous=contactOffsets[i];
                if(live&&previous.HasValue&&previous.Value.Equals(dir))continue;
                float range=dir.magnitude;
                bool visible=live&&range<=40;
                if(previous.HasValue!=visible)contacts[i].gameObject.SetActive(visible);
                contactOffsets[i]=visible?dir:(Vector2?)null;
                if(!visible)continue;
                // Leave the avatar and north label readable at close range.
                var offset=(range>.001f?dir/range:Vector2.up)*Mathf.Max(17,range*RadarSize/RadarSpan);
                if(offset.y>44&&Mathf.Abs(offset.x)<12)offset*=44/offset.y;
                contacts[i].anchoredPosition=Vector2.one*(RadarSize*.5f)+offset;
            }
        }
        void BuildStatus()
        {
            float mid=w/2;
            var strip=Capsule(play,new Rect(20,h-95,294,72)).rectTransform;
            Draw(strip,Circle(42,36,46),gold,art.Shield);
            BuildRadar();
            waveLabel=Label(strip,new Rect(77,33,195,34),"",21,white,TextAnchor.MiddleLeft);
            remainingLabel=Label(strip,new Rect(78,8,99,28),"",16,cyan,TextAnchor.MiddleLeft);
            killsLabel=Label(strip,new Rect(170,8,105,28),"",16,mist,TextAnchor.MiddleRight);
            var timer=Capsule(play,Center(mid,h-57,150,66)).rectTransform;
            clock=Label(timer,new Rect(12,12,126,49),"",30,white);
            for(int i=0;i<3;i++)stages[i]=Draw(timer,new Rect(31+30*i,11,27,3),cyan);
            pauseBox=Circle(w-59,h-59,78);soundBox=Circle(w-139,h-59,76);
            Capsule(play,new Rect(w-179,h-95,160,72));
            Draw(play,Center(w-99,h-59,1,30),new Color(1,1,1,.4f));
            Draw(play,Circle(w-59,h-59,39),white,art.Pause);
            toggleSound=Draw(play,Circle(w-139,h-59,39),white,glass.Speaker);

            var hp=Plate(play,new Rect(mid-243,27,222,66),night).rectTransform;
            Draw(hp,Circle(29,34,36),cyan,art.Shield);
            Label(hp,new Rect(54,24,59,34),"护盾",17,mist,TextAnchor.MiddleLeft);
            healthLabel=Label(hp,new Rect(124,23,81,37),"",25,white,TextAnchor.MiddleRight);
            hpBar=Bar(hp,new Rect(55,14,150,6),cyan);
            for(int i=1;i<5;i++)Draw(hp,new Rect(54+i*30,14,2,6),night);

            swapBox=Center(mid+127,60,246,76);
            weaponPanel=Plate(play,swapBox,night);
            var weapon=weaponPanel.rectTransform;
            weaponIcon=Draw(weapon,new Rect(10,25,81,39),cyan,art.Carbine);
            weaponLabel=Label(weapon,new Rect(4,6,92,24),"",15,white);
            ammoLabel=Label(weapon,new Rect(93,21,45,48),"",31,white,TextAnchor.MiddleRight);
            reserveLabel=Label(weapon,new Rect(142,20,55,37),"",18,mist,TextAnchor.MiddleLeft);
            ammoBar=Bar(weapon,new Rect(100,13,93,4),cyan);
            Draw(weapon,Circle(219,38,31),white,art.Switch);

            hint=Plate(play,Center(mid,h-164,392,90),night).rectTransform;
            Draw(hint,Circle(47,45,55),gold,art.Scope);
            Draw(hint,new Rect(88,20,1,50),new Color(1,1,1,.35f));
            Label(hint,new Rect(110,44,275,39),"校园防卫   /   击破 12 架无人机",21,white,TextAnchor.MiddleLeft);
            Label(hint,new Rect(110,10,275,35),"滑动瞄准   按住开火",19,cyan,TextAnchor.MiddleLeft);
        }
        Image ActionButton(Rect area,Sprite glyph,float size,Color color)
        {
            var baseImage=Draw(play,area,Color.white,glass.Button);
            Draw(baseImage.transform,Circle(area.width/2,area.height/2,size),color,glyph);
            return baseImage;
        }
        void BuildControls()
        {
            stick=Draw(play,Circle(164,148,229),Color.white,glass.Pad).rectTransform;
            for(int i=0;i<4;i++){
                Vector2 d=Quaternion.Euler(0,0,i*90)*Vector3.up;
                var t=Draw(stick,Circle(114.5f+d.x*81,114.5f+d.y*81,22),mist,glass.Chevron);
                t.rectTransform.localRotation=Quaternion.Euler(0,0,i*90);
            }
            thumb=Draw(play,Circle(164,148,78),Color.white,glass.Thumb).rectTransform;
            fireBox=Circle(w-151,168,155);
            scopeBox=Circle(w-68,292,96);
            jumpBox=Circle(w-66,67,96);
            reloadBox=Circle(Mathf.Max(w-277,w/2+300),111,88);
            trigger=ActionButton(fireBox,art.Fire,76,gold);
            Draw(trigger.transform,Circle(77.5f,77.5f,136),gold,art.Ring);
            scope=ActionButton(scopeBox,art.Scope,53,white);
            jumpButton=ActionButton(jumpBox,glass.Jump,55,white);
            reloadButton=ActionButton(reloadBox,art.Reload,52,white);
            charge=Draw(reloadButton.transform,Circle(44,44,80),cyan,art.Ring);
            charge.type=Image.Type.Filled;charge.fillMethod=Image.FillMethod.Radial360;
            charge.fillOrigin=(int)Image.Origin360.Top;
            triggerPulse=new ButtonPulse(trigger.rectTransform);jumpPulse=new ButtonPulse(jumpButton.rectTransform);
            soundPulse=new ButtonPulse(toggleSound.rectTransform);reloadPulse=new ButtonPulse(reloadButton.rectTransform);
            swapPulse=new ButtonPulse(weaponPanel.rectTransform);
        }
        void Help(int slot,Sprite icon,string title,string value)
        {
            float x=slot%2*305,y=(2-slot/2)*58;
            Draw(menuHelp,Circle(x+20,y+26,32),cyan,icon);
            Label(menuHelp,new Rect(x+49,y+10,80,32),title,18,white,TextAnchor.MiddleLeft);
            Label(menuHelp,new Rect(x+130,y+10,167,32),value,16,mist,TextAnchor.MiddleLeft);
        }
        Text Metric(int slot,string title)
        {
            float x=slot*200;
            Label(summary,new Rect(x,16,200,33),title,18,mist);
            return Label(summary,new Rect(x,53,200,76),"",42,white);
        }
        RectTransform Option(Rect r,string text,bool primary)
        {
            var t=Plate(menu,r,primary?cyan:(Color)new Color32(42,69,108,247)).rectTransform;
            Label(t,new Rect(0,0,r.width,r.height),text,21,primary?navy:white);
            return t;
        }
        void BuildMenu()
        {
            float x=w/2,y=h/2;
            menu=Node(root,new Rect(0,0,w,h),"Pause and results");
            Draw(menu,screen,new Color(.016f,.036f,.083f,.62f));
            Plate(menu,Center(x,y,658,414),new Color32(147,211,255,187));
            Plate(menu,Center(x,y,656,412),navy);
            menuStripe=Draw(menu,Center(x,y+204,140,4),cyan);
            Draw(menu,Circle(x-262,y+145,58),gold,art.Shield);
            menuTitle=Label(menu,new Rect(x-211,y+112,249,66),"",36,white,TextAnchor.MiddleLeft);
            menuSubtitle=Label(menu,new Rect(x+48,y+115,237,54),"",19,mist,TextAnchor.MiddleRight);
            Draw(menu,Center(x,y+94,590,1),new Color(1,1,1,.23f));
            menuHelp=Node(menu,new Rect(x-294,y-88,588,172));
            Help(0,glass.Pad,"移动","左摇杆 / WASD");
            Help(1,art.Fire,"开火","按住拖动 / 左键");
            Help(2,art.Scope,"瞄准","轻触切换 / 右键");
            Help(3,art.Reload,"换弹","换弹键 / R");
            Help(4,glass.Jump,"跳跃","跳跃键 / 空格");
            Help(5,art.Switch,"切枪","轻触武器 / Q");
            summary=Node(menu,new Rect(x-300,y-67,600,134));
            statOne=Metric(0,"击破");statTwo=Metric(1,"波次");statThree=Metric(2,"剩余时间");
            resumeBox=Center(x-200,y-147,184,61);restartBox=Center(x,y-147,184,61);exitBox=Center(x+200,y-147,184,61);
            resumeButton=Option(resumeBox,"继续",true);
            Option(restartBox,"重新开始",false);
            Option(exitBox,"返回漫游",false);
            lastScore=Label(menu,resumeBox,"",18,cyan);
        }
        static string FormatTime(int seconds)=>(seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
        string Duration(int seconds)=>seconds<timeText.Length?(timeText[seconds]??=FormatTime(seconds)):FormatTime(seconds);
        void ChangeState(int state)
        {
            if(lastState==state)return;
            ResetPointers();
            lastState=state;resultPending=state>1;
            Show(play,state==0);Show(menu,state!=0);
            SetCursor(state==0&&Application.isFocused);
            if(state==0)return;
            menuTitle.text=state==1?"战斗暂停":state==2?"防卫成功":"防卫失败";
            menuSubtitle.text=state==1?"滑动或方向键转向\n摇杆推满自动冲刺":"西太湖校区    /    校园防卫";
            menuStripe.color=state==3?red:state==2?gold:cyan;
            Show(menuHelp,state==1);Show(resumeButton,state==1);
            Show(summary,state>1);Show(lastScore.rectTransform,state>1);
        }
        public void Refresh(int state,int wave,int kills,int remaining,int health,int weapon,int ammo,int reserve,
            float reload,float swap,float kick,float hit,float hurt,float dangerBearing,float timeLeft,bool muted)
        {
            if(!active)return;
            ChangeState(state);
            int seconds=Mathf.Max(0,Mathf.CeilToInt(timeLeft));
            if(state!=0){
                if(resultPending){
                    resultPending=false;
                    statOne.text=kills+" / 12";statTwo.text=wave+" / 3";statThree.text=Duration(seconds);
                    lastScore.text=state==2?"目标已清除":health<=0?"护盾耗尽":"时间耗尽";
                }
                return;
            }
            bool showHint=timeLeft>=120&&kills==0;
            if(showHint!=lastHint){lastHint=showHint;hint.gameObject.SetActive(showHint);}
            if(wave!=lastWave){
                waveLabel.text="校园防卫   /   第 "+wave+" 波";
                for(int i=0;i<3;i++)stages[i].color=i<wave?cyan:new Color(1,1,1,.23f);
                lastWave=wave;
            }
            if(lastRemaining!=remaining){lastRemaining=remaining;remainingLabel.text="剩余 "+remaining+" 架";}
            if(lastKills!=kills){lastKills=kills;killsLabel.text="击破 "+kills+" / 12";}
            if(lastTime!=seconds){
                lastTime=seconds;clock.text=Duration(seconds);clock.color=seconds<=15?red:white;
            }
            if(lastHealth!=health){
                lastHealth=health;healthLabel.text=health.ToString();
                hpBar.color=health>50?cyan:health>25?gold:red;healthLabel.color=health>25?white:red;
                SetRatio(hpBar,health*.01f);
            }
            bool scatter=weapon==1,weaponChanged=lastWeapon!=weapon;
            int status=swap>0?1:reload>0?2:ammo==0&&reserve==0?3:0;
            if(weaponChanged||lastStatus!=status){
                lastWeapon=weapon;lastStatus=status;
                weaponIcon.sprite=scatter?art.Scatter:art.Carbine;
                weaponIcon.color=scatter?gold:cyan;
                ammoBar.color=status!=0?gold:weaponIcon.color;
                weaponLabel.text=status==1?"切换中":status==2?"换弹中":status==3?"弹药耗尽":scatter?"赤曜":"流光";
            }
            if(weaponChanged||lastAmmo!=ammo)ammoLabel.color=ammo<=(scatter?1:5)?gold:white;
            if(lastAmmo!=ammo){
                lastAmmo=ammo;
                ammoLabel.text=(uint)ammo<ammoText.Length?(ammoText[ammo]??=ammo.ToString()):ammo.ToString();
            }
            if(lastReserve!=reserve){
                lastReserve=reserve;
                reserveLabel.text=(uint)reserve<reserveText.Length?(reserveText[reserve]??="/ "+reserve):"/ "+reserve;
            }
            float ratio=swap>0?swap:reload>0?reload:ammo/(scatter?6f:24f);
            if(lastRatio!=ratio){lastRatio=ratio;SetRatio(ammoBar,ratio);}
            if(lastReload!=reload)charge.fillAmount=lastReload=reload;
            if(lastMuted!=muted){
                lastMuted=muted;
                toggleSound.sprite=muted?glass.Silent:glass.Speaker;
                toggleSound.color=muted?gold:white;
            }
            if(lastFire!=Fire){lastFire=Fire;trigger.sprite=Fire?glass.Pressed:glass.Button;}
            if(lastAim!=Aim)scope.sprite=Aim?glass.Pressed:glass.Button;
            float now=Time.unscaledTime,step=4*Time.unscaledDeltaTime;
            triggerPulse.Tick(Fire,step);jumpPulse.Tick(now<jumpUntil,step);soundPulse.Tick(now<soundUntil,step);
            reloadPulse.Tick(now<reloadUntil,step);swapPulse.Tick(now<swapUntil,step);
            if(!lastMove.Equals(Move)){lastMove=Move;thumb.anchoredPosition=stick.anchoredPosition+Move*60;}
            Reticle(scatter,kick,hit,hurt,dangerBearing);
            lastAim=Aim;
        }
        void Reticle(bool scatter,float kick,float hit,float hurt,float bearing)
        {
            float gap=(scatter?22:13)*(Aim?.64f:1)+kick*(scatter?16:9);
            if(lastGap!=gap){
                lastGap=gap;
                for(int i=0;i<4;i++)
                    hairs[i].anchoredPosition=(i==0?Vector2.up:i==1?Vector2.left:i==2?Vector2.down:Vector2.right)*gap;
            }
            if(lastHit!=hit){
                lastHit=hit;
                float strength=Mathf.Clamp01(Mathf.Abs(hit));
                Color tint=hit<0?gold:white;tint.a=Mathf.Clamp01(strength*2);
                for(int i=0;i<4;i++)marks[i].color=tint;
                flash.localScale=Vector3.one*((hit<0?1.24f:1)+.4f*strength);
            }
            if(lastHurt==hurt&&lastBearing==bearing&&lastAim==Aim)return;
            var damage=red;
            if(lastHurt!=hurt){lastHurt=hurt;damage.a=.61f*hurt;hitGlow.color=damage;}
            lastBearing=bearing;
            bool known=Mathf.Abs(bearing)<=180;
            bool offscreen=known&&Mathf.Abs(bearing)>(Aim?22:41);
            Show(heading.rectTransform,offscreen);
            Show(threat.rectTransform,known&&hurt>0);
            if(!offscreen&&(!known||hurt<=0))return;
            var direction=Quaternion.Euler(0,0,-bearing);
            if(offscreen){
                heading.rectTransform.localRotation=direction;
                heading.rectTransform.anchoredPosition=direction*Vector3.up*116;
                heading.color=hurt>.1f?red:gold;
            }
            if(hurt>0){
                threat.rectTransform.localRotation=direction;
                damage.a=Mathf.Clamp01(hurt*1.65f);threat.color=damage;
            }
        }
        void ClearEvents()
        {
            Move=Look=Vector2.zero;
            TeamPress=Fire=Jump=Reload=Swap=Pause=Restart=Exit=Sound=false;
        }
        public void ResetPointers()
        {
            ClearEvents();
            moveFinger=lookFinger=fireFinger=None;
            lastMove=moveTouch=Vector2.zero;
            mouseReady=mouseFire=Aim=false;
            jumpUntil=reloadUntil=swapUntil=soundUntil=0;
            if(thumb)thumb.anchoredPosition=stick.anchoredPosition;
            SetCursor(false);
        }
        static bool Over(Rect area,Vector2 p)=>(area.center-p).sqrMagnitude<=area.width*area.width*.25f;
        Vector2 Local(Vector2 p)=>(p-safe.position)/scale;
        void MenuPress(int state,Vector2 p)
        {
            if(state==1&&resumeBox.Contains(p))Pause=true;
            else if(restartBox.Contains(p))Restart=true;
            else if(exitBox.Contains(p))Exit=true;
        }
        bool Button(Vector2 p)
        {
            if(teamBox.Contains(p))TeamPress=true;
            else if(pauseBox.Contains(p))Pause=true;
            else if(soundBox.Contains(p))Sound=true;
            else if(swapBox.Contains(p))Swap=true;
            else if(Over(scopeBox,p))Aim=!Aim;
            else if(Over(jumpBox,p))Jump=true;
            else if(Over(reloadBox,p))Reload=true;
            else return false;
            return true;
        }
        void TouchInput(int state)
        {
            // Ownership is assigned on touch-down. A thumb sliding off the
            // trigger keeps aiming and firing until its own contact ends.
            bool moving=false,looking=false,firing=false;
            Vector2 triggerDelta=Vector2.zero,dragDelta=Vector2.zero;
            for(int i=0;i<Input.touchCount;i++){
                var t=Input.GetTouch(i);
                int id=t.fingerId;
                if(t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled)continue;
                var p=Local(t.position);
                if(t.phase==TouchPhase.Began){
                    if(state!=0){MenuPress(state,p);continue;}
                    if(Button(p))continue;
                    if(Over(fireBox,p)){
                        if(fireFinger==None)fireFinger=id;
                    }else if((p-stick.anchoredPosition).sqrMagnitude<140*140){
                        if(moveFinger==None)moveFinger=id;
                    }else if(lookFinger==None)lookFinger=id;
                }
                if(state!=0)continue;
                if(id==moveFinger){
                    moving=true;
                    moveTouch=Vector2.ClampMagnitude((p-stick.anchoredPosition)/72,1);
                }else if(id==fireFinger){
                    firing=true;
                    if(t.phase==TouchPhase.Moved)triggerDelta=t.deltaPosition/scale;
                }else if(id==lookFinger){
                    looking=true;
                    if(t.phase==TouchPhase.Moved)dragDelta=t.deltaPosition/scale;
                }
            }
            // Some Android drivers drop an entire touch list on focus changes.
            if(!moving){moveFinger=None;moveTouch=Vector2.zero;}
            if(!looking)lookFinger=None;
            if(!firing)fireFinger=None;
            Fire=firing;
            Look=triggerDelta.sqrMagnitude>dragDelta.sqrMagnitude?triggerDelta:dragDelta;
        }
        void MouseInput(int state)
        {
            // Suppress mouse events synthesized from the first mobile contact,
            // and do not inherit a held shot across resume or restart.
            if(Input.touchCount>0){mouseReady=mouseFire=false;return;}
            if(!mouseReady){
                mouseReady=!Input.GetMouseButton(0)&&!Input.GetMouseButton(1);
                return;
            }
            if(state!=0){
                if(Input.GetMouseButtonDown(0))MenuPress(state,Local(Input.mousePosition));
                return;
            }
            if(Input.GetMouseButtonDown(1))Aim=!Aim;
            if(Input.GetMouseButtonDown(0))
                mouseFire=captured||!Button(Local(Input.mousePosition));
            if(!Input.GetMouseButton(0))mouseFire=false;
            Fire|=mouseFire;
            if(captured||mouseFire||!Application.isMobilePlatform)
                Look+=new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"))*(10/scale);
        }
        static int Axis(KeyCode plus,KeyCode minus)=>(Input.GetKey(plus)?1:0)-(Input.GetKey(minus)?1:0);
        public void Poll(int state)
        {
            ClearEvents();
            if(!active)return;
            if(pixelWidth!=Screen.width||pixelHeight!=Screen.height||safe!=SafeArea())Layout();
            ChangeState(state);
            if(!Application.isFocused||Time.frameCount==enteredFrame)return;
            SetCursor(state==0);
            TouchInput(state);
            MouseInput(state);
            if(state!=0){
                if(state==1)Pause|=Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.Return);
                else{
                    Restart|=Input.GetKeyDown(KeyCode.Return);
                    Exit|=Input.GetKeyDown(KeyCode.Escape);
                }
                Restart|=Input.GetKeyDown(KeyCode.R);
                return;
            }
            TeamPress|=Input.GetKeyDown(KeyCode.Tab);
            Pause|=Input.GetKeyDown(KeyCode.Escape);
            Jump|=Input.GetKeyDown(KeyCode.Space);
            Reload|=Input.GetKeyDown(KeyCode.R);
            Swap|=Input.GetKeyDown(KeyCode.Q);
            Sound|=Input.GetKeyDown(KeyCode.V);
            Move=Vector2.ClampMagnitude(moveTouch+new Vector2(Axis(KeyCode.D,KeyCode.A),Axis(KeyCode.W,KeyCode.S)),1);
            if(Move.sqrMagnitude<.012f)Move=Vector2.zero;
            Look+=new Vector2(Axis(KeyCode.RightArrow,KeyCode.LeftArrow),Axis(KeyCode.UpArrow,KeyCode.DownArrow))
                *(510*Mathf.Min(.067f,Time.unscaledDeltaTime));
            float until=Time.unscaledTime+.14f;
            if(Jump)jumpUntil=until;
            if(Reload)reloadUntil=until;
            if(Swap)swapUntil=until;
            if(Sound)soundUntil=until;
        }
        public void Dispose()
        {
            EndEdit(false);
            SetCursor(false);
            if(canvas)Object.Destroy(canvas.gameObject);
            if(radarMaterial)Object.Destroy(radarMaterial);
            art.Dispose();glass.Dispose();
        }
    }
}
