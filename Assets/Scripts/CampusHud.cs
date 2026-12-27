using System;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace WestTaihu
{
    // The HUD exclusively owns these button scales. Avoid a native transform
    // read every frame once a press or release has finished animating.
    internal struct ButtonPulse
    {
        readonly RectTransform rect;
        Vector3 scale;
        public ButtonPulse(RectTransform rect){this.rect=rect;scale=Vector3.one;}
        public void Tick(bool down,float step)
        {
            var target=Vector3.one*(down?.9f:1);
            if(scale!=target)rect.localScale=scale=Vector3.MoveTowards(scale,target,step);
        }
    }

    // One coordinate space for rendering and hit tests, including display cutouts.
    public sealed class CampusHud : IDisposable
    {
        readonly Canvas canvas;
        readonly RectTransform root;
        readonly Font font;
        readonly Stop[] stops;
        readonly Action<int> travel,guide;
        readonly CampusGlass art=new CampusGlass();
        readonly Color ink=new Color32(12,27,55,255),glass=new Color32(48,74,116,205),
            white=new Color32(246,250,255,255),ice=new Color32(135,233,255,255),muted=new Color32(181,209,240,255);
        Rect arena,safe,stick,runBtn,jumpBtn,book,portraitBtn,soundBtn,previous,next,close,go,point;
        readonly Rect[] spots=new Rect[9];
        RectTransform thumb,pointer,modal,normal,toolbar,bookGroup,fullBar,compactBar,
            location,notification,runGroup,jumpGroup;
        Image runPanel,jumpPanel,check,portraitIcon,soundIcon;
        ButtonPulse soundPulse,portraitPulse,jumpPulse,runPulse,thumbPulse;
        Text where,destination,metres,stamp,tally,details,selectedName,pages;
        readonly Text[] names=new Text[9];
        readonly Text[] numbers=new Text[9];
        readonly Image[] tiles=new Image[9];
        float scale,w,h,stampUntil,jumpUntil,runUntil,portraitUntil,soundUntil;
        int jumpId=-1,runId=-1,pinchId=-1;
        int moveId=-1,lookId=-1,page,selected,width,height,lastNearest=-1,lastTarget=-1,lastMetres=-1,lastBits=-1;
        Vector2 lastLook,moveTouch,secondTouch;
        float lastSpan,lastBearing;
        public RectTransform MapRoot {get;private set;}
        public bool EnterBattle {get;private set;}
        public bool Portrait {get;private set;}
        public bool Muted {get;private set;}
        public float Pinch {get;private set;}
        public int UiEvent {get;private set;}
        public bool IsOpen {get;private set;}
        public bool Run {get;private set;}
        public bool Jump {get;private set;}
        public Vector2 Move {get;private set;}
        public Vector2 Look {get;private set;}

        public CampusHud(Transform owner,Font font,Stop[] stops,Action<int> travel,Action<int> guide)
        {
            this.font=font;this.stops=stops;this.travel=travel;this.guide=guide;
            Muted=PlayerPrefs.GetInt("campus.muted",0)!=0;
            var go=new GameObject("校园漫游",typeof(RectTransform),typeof(Canvas));
            go.transform.SetParent(owner,false);
            canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=20;
            root=Node(canvas.transform,"Safe area",new Rect());
            MapRoot=Node(root,"Campus map",new Rect(0,0,200,200));
            Layout();
        }
        static RectTransform Node(Transform parent,string name,Rect r)
        {
            var t=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            t.SetParent(parent,false);t.anchorMin=t.anchorMax=Vector2.zero;t.pivot=new Vector2(.5f,.5f);
            t.anchoredPosition=r.center;t.sizeDelta=r.size;
            return t;
        }
        Image Box(Transform parent,Rect r,Color color,bool circle=false,bool square=false)
        {
            var img=Node(parent,"Panel",r).gameObject.AddComponent<Image>();
            img.color=color;img.raycastTarget=false;
            if(!square){
                img.sprite=art.Round;img.type=circle?Image.Type.Simple:Image.Type.Sliced;
                img.pixelsPerUnitMultiplier=2.8f;
            }
            return img;
        }
        static Rect Around(float x,float y,float size)=>new Rect(x-size/2,y-size/2,size,size);
        Image Icon(Transform parent,Rect r,Sprite sprite,Color color)
        {
            var img=Box(parent,r,color,false,true);
            img.sprite=sprite;
            return img;
        }
        RectTransform Capsule(Transform parent,Rect r)
        {
            var img=Icon(parent,r,art.Panel,Color.white);
            img.type=Image.Type.Sliced;img.pixelsPerUnitMultiplier=160/r.height;
            return img.rectTransform;
        }
        Text Label(Transform parent,Rect r,string value,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter)
        {
            var t=Node(parent,"Label",r).gameObject.AddComponent<Text>();
            t.font=font;t.fontSize=size;t.text=value;t.color=color;t.raycastTarget=false;
            t.alignment=align;t.supportRichText=false;t.resizeTextForBestFit=true;t.resizeTextMinSize=Mathf.Min(13,size);
            t.resizeTextMaxSize=size;t.verticalOverflow=VerticalWrapMode.Truncate;
            return t;
        }
        static Rect SafeArea(int width,int height)
        {
            var r=Screen.safeArea;
            return r.width<1||r.height<1?new Rect(0,0,Mathf.Max(1,width),Mathf.Max(1,height)):r;
        }
        void Layout()
        {
            ResetPointers();
            width=Screen.width;height=Screen.height;safe=SafeArea(width,height);
            scale=Mathf.Min(safe.height/680,safe.width/1120);
            w=safe.width/scale;h=safe.height/scale;
            canvas.scaleFactor=scale;
            root.pivot=Vector2.zero;root.anchoredPosition=safe.position/scale;root.sizeDelta=new Vector2(w,h);
            // Keep the externally owned map intact across display changes.
            for(int i=root.childCount-1;i>=0;i--){
                var child=root.GetChild(i);
                if(child==MapRoot)continue;
                child.gameObject.SetActive(false);Object.Destroy(child.gameObject);
            }
            MapRoot.anchoredPosition=new Vector2(122,h-122);
            normal=Node(root,"Navigation and movement",new Rect(0,0,w,h));
            location=Capsule(normal,new Rect(19,h-263,206,41));
            where=Label(location,new Rect(10,0,186,41),"",18,white);
            float mid=w*.5f;
            Capsule(normal,new Rect(mid-151,h-89,302,62));
            pointer=Icon(normal,Around(mid-114,h-58,42),art.Arrow,ice).rectTransform;
            destination=Label(normal,new Rect(mid-82,h-82,158,48),"",21,white,TextAnchor.MiddleLeft);
            metres=Label(normal,new Rect(mid+60,h-82,70,48),"",19,ice,TextAnchor.MiddleRight);

            toolbar=Node(root,"Tools",new Rect(0,0,w,h));
            fullBar=Capsule(toolbar,new Rect(w-312,h-95,292,74));
            compactBar=Capsule(toolbar,new Rect(w-171,h-95,151,74));
            book=new Rect(w-312,h-101,142,86);
            portraitBtn=Around(w-133,h-58,74);
            soundBtn=Around(w-58,h-58,76);
            bookGroup=Node(toolbar,"Guide",new Rect(w-310,h-95,140,74));
            Icon(bookGroup,Around(41,37,42),art.Book,white);
            tally=Label(bookGroup,new Rect(64,13,65,48),"",18,white);
            Box(bookGroup,new Rect(139,22,1.2f,30),new Color(1,1,1,.34f),false,true);
            Box(toolbar,new Rect(w-96,h-73,1.2f,30),new Color(1,1,1,.34f),false,true);
            portraitIcon=Icon(toolbar,Around(w-133,h-58,44),art.Frame,white);
            soundIcon=Icon(toolbar,Around(w-58,h-58,41),art.Speaker,white);

            arena=new Rect(w-214,h-166,194,57);
            var port=Capsule(normal,arena);
            Icon(port,Around(31,28,28),art.Arrow,ice).rectTransform.localRotation=Quaternion.Euler(0,0,-45);
            Label(port,new Rect(53,2,123,53),"校园枪战",22,white);

            stick=Around(164,148,250);
            Icon(normal,stick,art.Pad,Color.white);
            for(int i=0;i<4;i++){
                Vector2 axis=i==0?Vector2.up:i==1?Vector2.right:i==2?Vector2.down:Vector2.left;
                Vector2 p=stick.center+axis*90;
                var mark=Icon(normal,Around(p.x,p.y,24),art.Chevron,new Color(1,1,1,.81f));
                mark.rectTransform.localRotation=Quaternion.Euler(0,0,-90*i);
            }
            thumb=Icon(normal,Around(164,148,83),art.Thumb,Color.white).rectTransform;
            jumpBtn=Around(w-126,146,144);
            jumpGroup=Node(normal,"Jump",jumpBtn);
            jumpPanel=Icon(jumpGroup,new Rect(0,0,144,144),art.Button,Color.white);
            Icon(jumpGroup,Around(72,86,70),art.Jump,white);
            Label(jumpGroup,new Rect(25,24,94,31),"跳跃",20,white);
            runBtn=Around(w-247,92,116);
            runGroup=Node(normal,"Run",runBtn);
            runPanel=Icon(runGroup,new Rect(0,0,116,116),art.Button,Color.white);
            Icon(runGroup,Around(58,70,57),art.Run,white);
            Label(runGroup,new Rect(18,19,80,27),"奔跑",18,white);
            check=Box(runGroup,Around(96,91,26),ice,true);
            Icon(check.transform,Around(13,13,21),art.Tick,ink);
            notification=Capsule(normal,new Rect(w/2-174,59,348,58));
            Icon(notification,Around(36,29,28),art.Tick,ice);
            stamp=Label(notification,new Rect(57,4,266,50),"",21,white,TextAnchor.MiddleLeft);
            notification.gameObject.SetActive(false);
            BuildGuide();
            lastNearest=lastTarget=lastMetres=lastBits=-1;
            lastBearing=float.NaN;stampUntil=0;
            soundPulse=new ButtonPulse(soundIcon.rectTransform);portraitPulse=new ButtonPulse(portraitIcon.rectTransform);
            jumpPulse=new ButtonPulse(jumpGroup);runPulse=new ButtonPulse(runGroup);thumbPulse=new ButtonPulse(thumb);
            SetRun(Run);
            Visibility();
        }
        void BuildGuide()
        {
            modal=Node(root,"校园手册",new Rect(0,0,w,h));
            Box(modal,new Rect(-safe.x/scale,-safe.y/scale,width/scale,height/scale),new Color(.015f,.05f,.12f,.56f),false,true);
            float l=(w-1016)/2,b=(h-566)/2;
            Box(modal,new Rect(l-1,b-1,1018,568),new Color32(183,216,255,181));
            Box(modal,new Rect(l,b,1016,566),new Color32(12,29,57,246));
            Icon(modal,Around(l+60,b+510,49),art.Book,ice);
            Label(modal,new Rect(l+99,b+476,700,65),"校园手册   /   西太湖校区",28,white,TextAnchor.MiddleLeft);
            close=new Rect(l+884,b+485,100,50);Box(modal,close,glass);Label(modal,close,"返回",21,white);
            Box(modal,new Rect(l+36,b+461,948,1),new Color(1,1,1,.19f),false,true);
            for(int i=0;i<9;i++){
                spots[i]=new Rect(l+36+i%3*198,b+343-i/3*112,184,98);
                tiles[i]=Box(modal,spots[i],glass);
                numbers[i]=Label(tiles[i].transform,new Rect(14,54,156,32),"",16,muted);
                names[i]=Label(tiles[i].transform,new Rect(8,12,168,43),"",20,white);
            }
            previous=new Rect(l+36,b+38,132,55);next=new Rect(l+480,b+38,132,55);
            Box(modal,previous,glass);Box(modal,next,glass);
            Label(modal,previous,"上一页",20,white);Label(modal,next,"下一页",20,white);
            pages=Label(modal,new Rect(l+170,b+38,300,55),"",20,muted);
            Box(modal,new Rect(l+638,b+38,2,404),new Color(1,1,1,.12f),false,true);
            selectedName=Label(modal,new Rect(l+673,b+348,308,94),"",28,ice,TextAnchor.MiddleLeft);
            details=Label(modal,new Rect(l+673,b+130,308,206),"",20,white,TextAnchor.UpperLeft);
            point=new Rect(l+670,b+38,149,65);go=new Rect(l+835,b+38,149,65);
            Box(modal,point,glass);Label(modal,point,"步行导航",22,ice);
            Box(modal,go,ice);Label(modal,go,"直接前往",22,ink);
            modal.gameObject.SetActive(IsOpen);
        }
        void Fill(int bits)
        {
            for(int i=0;i<9;i++){
                int j=i+page*9;bool active=j==selected,seen=(bits&(1<<j))!=0;
                tiles[i].color=active?ice:(Color)new Color32(36,57,91,240);
                names[i].color=active?ink:white;
                names[i].text=stops[j].name;
                numbers[i].color=active?ink:seen?ice:muted;
                numbers[i].text=seen?"已打卡":(j+1).ToString("00");
            }
            pages.text=(page+1)+"   /   3";
            selectedName.text=stops[selected].name;
            details.text=stops[selected].type+"\n\n"+stops[selected].detail;
        }
        public void Stamp(string name)
        {
            stamp.text="已打卡   ·   "+name;stampUntil=Time.time+2;
            notification.gameObject.SetActive(true);
        }
        public void Refresh(int nearest,int target,float distance,float bearing,int bits)
        {
            if(lastNearest!=nearest||lastTarget!=target)location.gameObject.SetActive(nearest!=target);
            if(lastNearest!=nearest){lastNearest=nearest;where.text=stops[nearest].name;}
            if(lastTarget!=target){lastTarget=target;destination.text=stops[target].name;}
            int d=distance<=6?0:Mathf.CeilToInt(distance);
            if(d!=lastMetres){lastMetres=d;metres.text=d==0?"到达":d+" m";}
            if(lastBearing!=bearing){lastBearing=bearing;pointer.localRotation=Quaternion.Euler(0,0,-bearing);}
            if(stampUntil>0&&Time.time>stampUntil){stampUntil=0;notification.gameObject.SetActive(false);}
            if(lastBits!=bits){
                lastBits=bits;int count=0;
                for(int i=0;i<stops.Length;i++)count+=(bits>>i)&1;
                tally.text=count+" / "+stops.Length;
            }
        }
        void SetRun(bool run)
        {
            Run=run;
            runPanel.sprite=Run?art.Pressed:art.Button;
            check.gameObject.SetActive(Run);
        }
        void Visibility()
        {
            bool roam=!Portrait&&!IsOpen;
            normal.gameObject.SetActive(roam);
            MapRoot.gameObject.SetActive(roam);
            toolbar.gameObject.SetActive(!IsOpen);
            fullBar.gameObject.SetActive(!Portrait);
            compactBar.gameObject.SetActive(Portrait);
            bookGroup.gameObject.SetActive(!Portrait);
            portraitIcon.sprite=Portrait?art.Close:art.Frame;
            soundIcon.sprite=Muted?art.Silent:art.Speaker;
            soundIcon.color=Muted?(Color)new Color32(255,193,164,255):white;
            modal.gameObject.SetActive(IsOpen);
        }
        void TogglePortrait()
        {
            ResetPointers();
            Portrait=!Portrait;
            portraitUntil=Time.unscaledTime+.15f;
            UiEvent=Portrait?1:3;
            Visibility();
        }
        public void Display(bool visible)
        {
            ResetPointers();EnterBattle=false;canvas.gameObject.SetActive(visible);
        }
        public void ToggleSound()
        {
            Muted=!Muted;PlayerPrefs.SetInt("campus.muted",Muted?1:0);
            soundUntil=Time.unscaledTime+.15f;
            UiEvent=1;Visibility();
        }
        void Open(int bits)
        {
            ResetPointers();selected=Mathf.Max(0,lastTarget);page=selected/9;
            IsOpen=true;Visibility();Fill(bits);UiEvent=1;
        }
        public void Close()
        {
            if(IsOpen)UiEvent=3;
            IsOpen=false;Visibility();ResetPointers();
        }
        public void ResetPointers()
        {
            jumpId=runId=moveId=lookId=pinchId=-1;moveTouch=Look=Move=Vector2.zero;Jump=false;
            lastSpan=Pinch=0;
            jumpUntil=runUntil=0;
            if(thumb)thumb.anchoredPosition=stick.center;
        }
        static bool InCircle(Rect r,Vector2 p)=>(p-r.center).sqrMagnitude<=r.width*r.width*.25f;
        void Begin(int id,Vector2 p,int bits)
        {
            if(IsOpen){
                if(close.Contains(p)){Close();return;}
                if(go.Contains(p)){travel(selected);UiEvent=2;return;}
                if(point.Contains(p)){guide(selected);UiEvent=2;return;}
                if(previous.Contains(p)||next.Contains(p)){
                    page=(page+(previous.Contains(p)?2:1))%3;selected=page*9;
                    Fill(bits);UiEvent=1;return;
                }
                for(int i=0;i<9;i++)if(spots[i].Contains(p)){
                    selected=page*9+i;Fill(bits);UiEvent=1;break;
                }
                return;
            }
            if(portraitBtn.Contains(p)){TogglePortrait();return;}
            if(soundBtn.Contains(p)){ToggleSound();return;}
            if(!Portrait){
                if(arena.Contains(p)){EnterBattle=true;return;}
                if(book.Contains(p)){Open(bits);return;}
                if(InCircle(runBtn,p)){
                    if(runId==-1){
                        runId=id;runUntil=Time.unscaledTime+.13f;SetRun(!Run);UiEvent=1;
                    }
                    return;
                }
                if(InCircle(jumpBtn,p)){
                    if(jumpId==-1){
                        jumpId=id;jumpUntil=Time.unscaledTime+.15f;Jump=true;
                    }
                    return;
                }
                if((p-stick.center).sqrMagnitude<145*145){
                    if(moveId==-1)moveId=id;
                    return;
                }
            }
            if(lookId==-1){lookId=id;lastLook=p;}
            else if(Portrait&&pinchId==-1){pinchId=id;secondTouch=p;lastSpan=0;}
        }
        void Contact(int id,Vector2 pixel,bool begin,bool end,int bits)
        {
            var p=(pixel-safe.position)/scale;
            if(begin)Begin(id,p,bits);
            if(end&&jumpId==id)jumpId=-1;
            if(end&&runId==id)runId=-1;
            if(id==moveId){
                moveTouch=end?Vector2.zero:Vector2.ClampMagnitude((p-stick.center)/70,1);
                if(end)moveId=-1;
            }
            if(id==pinchId){
                if(end){pinchId=-1;lastSpan=0;}
                else secondTouch=p;
            }else if(id==lookId){
                if(end){
                    // Continue the drag with the remaining finger, without a jump.
                    lookId=pinchId;pinchId=-1;lastSpan=0;lastLook=secondTouch;
                }else{
                    if(pinchId==-1)Look+=p-lastLook;
                    lastLook=p;
                }
            }
        }
        void Feedback()
        {
            float now=Time.unscaledTime,step=Time.unscaledDeltaTime*3.8f;
            soundPulse.Tick(now<soundUntil,step);
            portraitPulse.Tick(now<portraitUntil,step);
            if(Portrait)return;
            bool jumping=jumpId!=-1||now<jumpUntil;
            var sprite=jumping?art.Pressed:art.Button;
            if(jumpPanel.sprite!=sprite)jumpPanel.sprite=sprite;
            jumpPulse.Tick(jumping,step);
            runPulse.Tick(runId!=-1||now<runUntil,step);
            thumbPulse.Tick(Move.sqrMagnitude>.01f,step);
        }
        static int Axis(KeyCode plus,KeyCode minus)=>(Input.GetKey(plus)?1:0)-(Input.GetKey(minus)?1:0);
        public void Poll(int bits)
        {
            UiEvent=0;Pinch=0;EnterBattle=false;
            if(width!=Screen.width||height!=Screen.height||safe!=SafeArea(width,height)){
                Layout();
                if(IsOpen)Fill(bits);
            }
            Jump=false;Look=Vector2.zero;
            if(Input.GetKeyDown(KeyCode.M)||Input.GetKeyDown(KeyCode.Escape)){
                if(Portrait)TogglePortrait();else if(IsOpen)Close();else Open(bits);
            }else if(!IsOpen){
                if(Input.GetKeyDown(KeyCode.C))TogglePortrait();
                if(Input.GetKeyDown(KeyCode.V))ToggleSound();
                if(!Portrait&&Input.GetKeyDown(KeyCode.B))EnterBattle=true;
                if(!Portrait&&Input.GetKeyDown(KeyCode.Space)){
                    Jump=true;jumpUntil=Time.unscaledTime+.15f;
                }
            }
            for(int i=0;i<Input.touchCount;i++){
                var t=Input.GetTouch(i);
                Contact(t.fingerId,t.position,t.phase==TouchPhase.Began,t.phase==TouchPhase.Ended||t.phase==TouchPhase.Canceled,bits);
            }
            if(Input.touchCount==0&&(Input.GetMouseButton(0)||Input.GetMouseButtonUp(0)))
                Contact(-2,Input.mousePosition,Input.GetMouseButtonDown(0),Input.GetMouseButtonUp(0),bits);
            if(IsOpen)return;
            if(pinchId!=-1){
                float span=Vector2.Distance(lastLook,secondTouch);
                Pinch=lastSpan>0?span-lastSpan:0;
                lastSpan=span;
                Look=Vector2.zero;
            }
            if(!Portrait){
                var nextMove=Vector2.ClampMagnitude(moveTouch+new Vector2(Axis(KeyCode.D,KeyCode.A),Axis(KeyCode.W,KeyCode.S)),1);
                if(nextMove.sqrMagnitude<.012f)nextMove=Vector2.zero;
                if(!Move.Equals(nextMove)){Move=nextMove;thumb.anchoredPosition=stick.center+Move*64;}
            }
            Look+=new Vector2(Axis(KeyCode.RightArrow,KeyCode.LeftArrow),Axis(KeyCode.UpArrow,KeyCode.DownArrow))*Time.deltaTime*510;
            Feedback();
        }
        public void Dispose()
        {
            art.Dispose();
            if(canvas)Object.Destroy(canvas.gameObject);
        }
    }
}
