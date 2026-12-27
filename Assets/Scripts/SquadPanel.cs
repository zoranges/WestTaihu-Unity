using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace WestTaihu
{
    internal enum SquadPage { Off, Setup, Join, Connecting, Lobby, Game, Options, Results }
    internal enum SquadAction { None,Cancel,Host,Join,Connect,Start,Ready,Place,Leave,Return,Chat,Resume,EditName,EditIP,Send,Again,ConfirmLeave,Shuffle,Delete,Digit,Cloud,Lan }

    public sealed partial class CombatHud
    {
        internal bool TeamPress {get;private set;}
        Rect teamBox;
        RectTransform modalTeam;
        Text teamStatus,toastText,entryName,addressField,pinLabel,errorLabel,mainAction,mapTitle,roomCode,teamSummary,editText;
        Image mainButton;
        readonly Text[] memberNames=new Text[4],memberStates=new Text[4],chatRows=new Text[4],tagNames=new Text[4];
        readonly Image[] tags=new Image[4],shields=new Image[4],teammateDots=new Image[4];
        readonly List<(Rect rect,SquadAction action,string arg)> teamButtons=new List<(Rect,SquadAction,string)>();
        SquadPage panelPage;
        SquadLink session;
        public bool PublicRoom {get;private set;}=true;
        public string Nick {get;private set;}
        public string JoinPin {get;private set;}="";
        public string DirectIP {get;private set;}="";
        string note="",pending="",outgoing="";
        int editor,teamFrame,lastChat=-1;
        float untilToast,nextPanel;
        TouchScreenKeyboard keyboard;
        bool askingExit;
        readonly Color ice=new Color32(128,242,220,255),ink=new Color32(10,25,42,255),
            card=new Color32(29,51,75,255),dim=new Color32(142,174,196,255);
        static readonly Color[] colors={new Color32(255,201,109,255),new Color32(112,245,221,255),
            new Color32(150,194,255,255),new Color32(242,167,217,255)};
        static readonly string[] prefixes={"晴空","南风","桂香","湖光","晚星","追光","朝阳","松影","小满","逐浪"};
        static string RandomNick()=>prefixes[UnityEngine.Random.Range(0,prefixes.Length)]+UnityEngine.Random.Range(10,100);
        void People(Transform parent,float x,float y,float k,Color c)
        {
            for(int i=-1;i<=1;i+=2){
                Draw(parent,Circle(x+12*k*i,y+4*k,9*k),c,glass.Round);
                Plate(parent,Center(x+12*k*i,y-6*k,11*k,9*k),c);
            }
            Draw(parent,Circle(x,y+7*k,13*k),c,glass.Round);
            Plate(parent,Center(x,y-6*k,18*k,12*k),c);
        }
        void LayoutSquad()
        {
            if(Nick==null)Nick=PlayerPrefs.GetString("squad.nick",RandomNick());
            teamBox=Center(w-278,h-59,172,66);
            var top=Capsule(play,teamBox).rectTransform;
            People(top,35,33,.98f,ice);
            teamStatus=Label(top,new Rect(61,8,101,50),"组队联机",20,ice,TextAnchor.MiddleLeft);
            var toast=Plate(play,Center(w/2,h-127,525,43),night);
            toastText=Label(toast.transform,new Rect(10,1,505,41),"",18,white);
            Show(toast.transform,false);
            var shade=toastText.gameObject.AddComponent<Shadow>();shade.effectDistance=new Vector2(1,-1);
            shade.effectColor=new Color(0,0,0,.96f);
            for(int i=0;i<4;i++){
                var tag=tags[i]=Plate(play,Center(0,0,152,37),night);
                tagNames[i]=Label(tag.transform,new Rect(5,7,142,28),"",16,colors[i]);
                shields[i]=Bar(tag.transform,new Rect(12,5,128,3),colors[i]);
                teammateDots[i]=Draw(radar.transform,Circle(0,0,10),colors[i],glass.Round);
                Show(tag.transform,false);Show(teammateDots[i].transform,false);
            }
            modalTeam=Node(root,new Rect(0,0,w,h),"Squad");
            Draw(modalTeam,screen,new Color(.018f,.042f,.077f,.73f));
            DrawTeamPanel();
        }
        RectTransform pane;
        float cx=>w*.5f;
        float cy=>h*.5f;
        Rect Box(float x,float y,float width,float height)=>new Rect(cx-450+x,cy+264-y-height,width,height);
        Text Line(float x,float y,float width,float height,string text,int size,Color col,TextAnchor align=TextAnchor.MiddleLeft)
            =>Label(pane,Box(x,y,width,height),text,size,col,align);
        Image Tile(float x,float y,float width,float height,Color col)=>Plate(pane,Box(x,y,width,height),col);
        Text Choice(float x,float y,float width,float height,string title,SquadAction act,bool primary=false,string val=null)
        {
            Rect r=Box(x,y,width,height);
            var bg=Plate(pane,r,primary?ice:card);
            var text=Label(pane,r,title,21,primary?ink:white);
            teamButtons.Add((r,act,val));
            if(act==SquadAction.Start||act==SquadAction.Ready||act==SquadAction.Again)mainButton=bg;
            return text;
        }
        internal void SetTeam(SquadPage page,SquadLink link,string message="")
        {
            if(page==SquadPage.Setup&&panelPage==SquadPage.Off){JoinPin="";DirectIP="";}
            if(page==SquadPage.Lobby){lastChat=link.world.chatId;untilToast=0;}
            panelPage=page;session=link;note=message;askingExit=false;
            ResetPointers();EndEdit(false);DrawTeamPanel();
        }
        internal void Notice(string value){note=value;if(errorLabel)errorLabel.text=value;}
        void DrawTeamPanel()
        {
            if(!modalTeam)return;
            if(pane){pane.gameObject.SetActive(false);Object.Destroy(pane.gameObject);}
            bool overlay=panelPage!=SquadPage.Off&&panelPage!=SquadPage.Game;
            teamFrame=Time.frameCount;
            teamButtons.Clear();nextPanel=0;
            Show(play,!overlay&&lastState==0);Show(menu,!overlay&&lastState!=0);
            Show(modalTeam,overlay);
            if(panelPage!=SquadPage.Game){
                for(int i=0;i<4;i++){Show(tags[i].transform,false);Show(teammateDots[i].transform,false);}
                Show(toastText.transform.parent,false);toastText.text="";teamStatus.text="组队联机";
            }
            if(!overlay)return;
            pane=Node(modalTeam,new Rect(0,0,w,h),"Room");
            Tile(0,0,900,528,new Color32(105,150,178,255));
            Tile(1,1,898,526,ink);
            Tile(34,1,104,4,ice);
            bool setup=panelPage==SquadPage.Setup,joining=panelPage==SquadPage.Join;
            bool waiting=panelPage==SquadPage.Connecting,results=panelPage==SquadPage.Results;
            bool room=panelPage==SquadPage.Lobby;
            if(askingExit){
                Line(54,62,780,68,session.Hosting?"解散小队？":"离开小队？",36,white);
                Line(54,165,790,90,session.Hosting?"你是房主，退出后所有队员都会离开房间。":"退出后不再保留席位，战斗开始后无法重新加入。",23,mist);
                Choice(54,382,375,74,"留在小队",SquadAction.Cancel,true);
                Choice(470,382,375,74,session.Hosting?"解散房间":"确认退出",SquadAction.ConfirmLeave);
                return;
            }
            string title=setup?"组队联机":joining?"加入房间":waiting?(session!=null&&session.HasWorld?"正在重新连接":"正在连接房间"):
                results?(session.world.phase==SquadWire.Victory?"防卫成功":"防卫失败"):room?"小队集结":"小队通讯";
            People(pane,cx-391,cy+207,1.28f,ice);
            Line(100,24,316,60,title,33,white);
            if(setup||joining||waiting){
                Line(433,28,303,48,PublicRoom?"公网   /   2–4 人合作":"局域网   /   2–4 人合作",18,dim,TextAnchor.MiddleRight);
                Choice(764,26,102,52,waiting?"取消":"返回",SquadAction.Cancel);
            }else{
                roomCode=Line(411,24,244,60,"房间  "+session.code,24,gold,TextAnchor.MiddleRight);
                Choice(680,26,186,52,"退出房间",SquadAction.Leave);
            }
            Draw(pane,Box(34,100,832,1),new Color32(55,80,100,255));
            if(waiting){
                Line(44,204,812,64,session!=null&&session.HasWorld?"已保留原席位，正在重连…":"正在联系房主…",27,ice,TextAnchor.MiddleCenter);
                Line(44,280,812,48,"请保持网络连接",20,mist,TextAnchor.MiddleCenter);return;
            }
            if(setup){
                Choice(35,119,228,55,"公网组队",SquadAction.Cloud,PublicRoom);
                Choice(270,119,228,55,"局域网",SquadAction.Lan,!PublicRoom);
                Line(38,188,108,56,"昵称",18,dim);
                entryName=Choice(110,188,262,56,Nick,SquadAction.EditName);
                Choice(385,188,113,56,"换一个",SquadAction.Shuffle);
                Line(543,128,325,42,"西太湖   /   联合防卫",20,gold);
                Line(543,180,322,68,"与好友共同击破三波无人机\n可选南广场或文思桥",19,white);
                Line(39,273,817,42,PublicRoom?"不在同一地点也能玩。好友选择公网组队，输入六位房间码即可加入。":"连到同一 Wi-Fi 或手机热点，好友选择局域网后输入房间码。",19,mist);
                Choice(35,333,403,90,"创建房间",SquadAction.Host,true);
                Choice(462,333,403,90,"输入房间码",SquadAction.Join);
                errorLabel=Line(36,450,830,52,note==""?"无需注册，退出后回到单人模式":note,18,note==""?dim:gold,TextAnchor.MiddleCenter);
            }else if(joining){
                Line(36,122,387,41,"六位房间码",18,dim);
                Tile(35,168,387,72,card);
                pinLabel=Line(42,168,372,72,Pin(),35,white,TextAnchor.MiddleCenter);
                if(PublicRoom){
                    Line(36,254,387,43,"公网组队",20,ice);
                    Line(36,297,387,54,"请确认房主也选择了公网组队",17,mist);
                }else{
                    Line(36,253,390,38,"房主 IP   /   自动查找失败时填写",17,mist);
                    addressField=Choice(35,300,387,57,DirectIP==""?"自动查找":DirectIP,SquadAction.EditIP);
                }
                errorLabel=Line(37,359,386,64,note,16,gold);
                Choice(35,428,387,65,"加入房间",SquadAction.Connect,true);
                for(int i=0;i<12;i++){
                    var v=i==9?"清空":i==10?"0":i==11?"退格":(i+1).ToString();
                    Choice(458+(i%3)*139,136+(i/3)*92,128,79,v,(i==9||i==11)?SquadAction.Delete:SquadAction.Digit,false,v);
                }
            }else{
                bool lead=session.Slot==session.world.leader;
                mapTitle=Line(36,114,370,45,"",21,ice);
                if(room&&lead)Choice(295,112,118,48,"切换",SquadAction.Place);
                for(int i=0;i<4;i++){
                    float y=175+i*58;
                    Tile(34,y,382,49,card);
                    Line(46,y,40,49,"0"+(i+1),17,colors[i]);
                    memberNames[i]=Line(92,y,194,49,"",18,white);
                    memberStates[i]=Line(286,y,116,49,"",16,mist,TextAnchor.MiddleRight);
                }
                teamSummary=Line(440,109,427,53,"",17,dim);
                Tile(439,175,426,168,new Color32(17,36,57,255));
                for(int i=0;i<4;i++)chatRows[i]=Line(454,181+39*i,396,38,"",17,mist);
                Choice(439,354,130,45,"跟上我",SquadAction.Chat,false,"跟上我");
                Choice(578,354,130,45,"需要支援",SquadAction.Chat,false,"需要支援");
                Choice(717,354,148,45,"发消息",SquadAction.Send);
                errorLabel=Line(38,424,390,76,note,17,gold);
                if(room)mainAction=Choice(439,430,426,65,lead?"开始战斗":"准备",lead?SquadAction.Start:SquadAction.Ready,true);
                else if(results)mainAction=Choice(439,430,426,65,lead?"返回房间":"等待队长返回房间",SquadAction.Again,true);
                else Choice(439,430,426,65,"继续战斗",SquadAction.Resume,true);
                FillParty();
            }
            if(editor!=0)EditOverlay();
        }
        string Pin(){
            string s=JoinPin.PadRight(6,'_');
            return s[0]+"  "+s[1]+"  "+s[2]+"  "+s[3]+"  "+s[4]+"  "+s[5];
        }
        void FillParty()
        {
            var s=session.world;
            bool lobby=panelPage==SquadPage.Lobby;
            bool lead=s.leader==session.Slot;
            mapTitle.text=s.place==0?"图文中心 · 南广场":"文思桥";
            teamSummary.text=lobby?(session.Cloud?"公网组队":"房主 IP   "+session.Address)+"     /     "+s.Online+" 人在线":
                "第 "+s.wave+" 波     /     全队击破 "+s.kills+" 架     /     "+Duration(Mathf.CeilToInt(s.time));
            for(int i=0;i<4;i++){
                var p=s.players[i];
                memberNames[i].text=p==null?"空位":p.name+(i==session.Slot?"  (我)":"");
                memberNames[i].color=p==null?dim:white;
                memberStates[i].text=p==null?"":!p.connected?"重连中":!lobby?p.kills+" 击破":i==s.leader?"队长":p.ready?"已准备":"未准备";
                memberStates[i].color=p!=null&&p.connected&&(i==s.leader||p.ready)?ice:dim;
                chatRows[i].text=s.chat[i]??"";
            }
            if(s.chatId==0)chatRows[0].text="小队聊天   /   仅本房间可见";
            if(lobby){
                mainAction.text=lead?"开始战斗":s.players[session.Slot].ready?"取消准备":"准备";
                mainButton.color=lead&&!s.CanStart?dim:ice;
                errorLabel.text=s.Online<2?"等待好友加入，至少 2 人开战":s.CanStart?"全员就绪":lead?"等待队友准备":"准备后由队长开战";
            }else if(panelPage==SquadPage.Options)errorLabel.text="联机对局会继续计时";
            else errorLabel.text=s.phase==SquadWire.Victory?"三波无人机已全部击破":s.time<=0?"时间耗尽":"全队护盾耗尽";
        }
        void BeginEdit(int type)
        {
            editor=type;pending=type==1?Nick:type==2?DirectIP:"";
            if(TouchScreenKeyboard.isSupported){
                keyboard=TouchScreenKeyboard.Open(pending,type==2?TouchScreenKeyboardType.NumbersAndPunctuation:TouchScreenKeyboardType.Default,
                    false,false,false,false,type==1?"我的昵称":type==2?"房主 IP":"小队消息",type==1?10:type==2?15:36);
            }
            EditOverlay();
        }
        void EditOverlay()
        {
            teamButtons.Clear();
            Draw(pane,screen,new Color(0,0,0,.7f));
            // Leave the lower part of the screen to the landscape IME.
            Tile(14,2,872,142,ink);
            Line(37,10,820,42,editor==1?"修改昵称":editor==2?"房主 IP  /  留空自动查找":"发送小队消息",20,mist);
            Tile(34,60,510,62,card);
            editText=Line(44,60,490,62,pending+"|",20,white);
            Choice(557,60,95,62,"取消",SquadAction.Cancel);
            Choice(664,60,95,62,"清空",SquadAction.Delete);
            Choice(771,60,95,62,"确认",SquadAction.Send,true);
        }
        void EndEdit(bool save)
        {
            if(keyboard!=null){keyboard.active=false;keyboard=null;}
            if(save){
                string value=SquadWire.Clean(pending,editor==1?10:editor==2?15:36);
                if(editor==1&&value!=""){Nick=value;PlayerPrefs.SetString("squad.nick",Nick);}
                else if(editor==2)DirectIP=value;
                else if(editor==3)outgoing=value;
            }
            editor=0;
        }
        internal string TakeMessage(){var s=outgoing;outgoing="";return s;}
        internal SquadAction PollTeam()
        {
            if(pixelWidth!=Screen.width||pixelHeight!=Screen.height||safe!=SafeArea())Layout();
            if(!Application.isFocused||Time.frameCount==teamFrame)return SquadAction.None;
            if(!askingExit&&session!=null&&panelPage!=SquadPage.Connecting&&Time.unscaledTime>=nextPanel){
                nextPanel=Time.unscaledTime+.18f;FillParty();
            }
            bool back=Input.GetKeyDown(KeyCode.Escape);
            var action=back?SquadAction.Cancel:SquadAction.None;string arg="";
            bool touch=Input.touchCount>0;
            if(!back&&(touch?Input.GetTouch(0).phase==TouchPhase.Began:Input.GetMouseButtonDown(0))){
                var p=Local(touch?Input.GetTouch(0).position:(Vector2)Input.mousePosition);
                foreach(var b in teamButtons)if(b.rect.Contains(p)){action=b.action;arg=b.arg;break;}
            }
            if(editor!=0){
                if(keyboard!=null){
                    pending=keyboard.text??"";
                    if(keyboard.status==TouchScreenKeyboard.Status.Done)action=SquadAction.Send;
                    if(keyboard.status==TouchScreenKeyboard.Status.Canceled||keyboard.status==TouchScreenKeyboard.Status.LostFocus)action=SquadAction.Cancel;
                }else{
                    foreach(char c in Input.inputString){
                        if(c=='\b'){if(pending.Length>0)pending=pending.Substring(0,pending.Length-1);}
                        else if(c=='\n'||c=='\r')action=SquadAction.Send;
                        else if(!char.IsControl(c)&&pending.Length<(editor==1?10:editor==2?15:36))pending+=c;
                    }
                }
                if(action==SquadAction.Delete){pending="";if(keyboard!=null)keyboard.text="";}
                editText.text=pending+"|";
                if(action==SquadAction.Send||action==SquadAction.Cancel){
                    EndEdit(action==SquadAction.Send);DrawTeamPanel();
                    if(outgoing!="")return SquadAction.Chat;
                }
                return SquadAction.None;
            }
            if(action==SquadAction.Cancel&&askingExit){askingExit=false;DrawTeamPanel();return SquadAction.None;}
            if(action==SquadAction.Cancel&&(panelPage==SquadPage.Lobby||panelPage==SquadPage.Results))action=SquadAction.Leave;
            if(action==SquadAction.Leave){askingExit=true;DrawTeamPanel();return SquadAction.None;}
            if(action==SquadAction.Cloud||action==SquadAction.Lan){
                PublicRoom=action==SquadAction.Cloud;note="";JoinPin="";DirectIP="";DrawTeamPanel();return SquadAction.None;
            }
            if(action==SquadAction.Shuffle){Nick=RandomNick();entryName.text=Nick;PlayerPrefs.SetString("squad.nick",Nick);}
            if(action==SquadAction.EditName||action==SquadAction.EditIP||action==SquadAction.Send){
                BeginEdit(action==SquadAction.EditName?1:action==SquadAction.EditIP?2:3);
                return SquadAction.None;
            }
            if(action==SquadAction.Chat)outgoing=arg;
            if(panelPage==SquadPage.Join){
                if(action==SquadAction.Digit&&JoinPin.Length<6)JoinPin+=arg;
                if(action==SquadAction.Delete&&JoinPin.Length>0)JoinPin=arg=="清空"?"":JoinPin.Substring(0,JoinPin.Length-1);
                foreach(char c in Input.inputString){
                    if(c>='0'&&c<='9'&&JoinPin.Length<6)JoinPin+=c;
                    if(c=='\b'&&JoinPin.Length>0)JoinPin=JoinPin.Substring(0,JoinPin.Length-1);
                    if(c=='\r'||c=='\n')action=SquadAction.Connect;
                }
                pinLabel.text=Pin();
            }
            return action;
        }
        internal void TeamLabels(Camera camera,SquadWire.World state,int slot,Vector3 local)
        {
            var me=state.players[slot];
            if(Time.unscaledTime>=nextPanel){
                nextPanel=Time.unscaledTime+.15f;
                teamStatus.text="小队  "+state.Online+"/4";
                if(state.chatId!=lastChat){
                    lastChat=state.chatId;untilToast=Time.unscaledTime+4;
                }
                toastText.text=me.hp==0?"护盾恢复中   "+Mathf.CeilToInt(me.revive)+" 秒":
                    Time.unscaledTime<untilToast&&state.chatId>0?state.chat[3]:"";
                Show(toastText.transform.parent,toastText.text.Length>0);
            }
            for(int i=0;i<4;i++){
                var p=state.players[i];
                bool show=i!=slot&&p!=null&&p.connected;
                var v=show?camera.WorldToScreenPoint(p.Body+Vector3.up*2.18f):Vector3.zero;
                var at=Local(v);
                bool onScreen=show&&v.z>.45f&&at.y<h-108&&at.y>60&&at.x>50&&at.x<w-50;
                Show(tags[i].transform,onScreen);
                Show(teammateDots[i].transform,show);
                if(!show)continue;
                Vector2 pos=new Vector2(p.ground.x-local.x,p.ground.z-local.z);
                teammateDots[i].rectTransform.anchoredPosition=Vector2.one*(RadarSize*.5f)+pos.normalized*Mathf.Clamp(pos.magnitude*RadarSize/RadarSpan,13,57);
                if(!onScreen)continue;
                tags[i].rectTransform.anchoredPosition=at;
                tags[i].rectTransform.localScale=Vector3.one*Mathf.Clamp(14/v.z,.7f,1);
                tagNames[i].text=p.hp==0?"恢复中":p.name;
                SetRatio(shields[i],p.hp*.01f);
            }
        }
    }
}
