using System;
using UnityEngine;
using Object=UnityEngine.Object;

namespace WestTaihu
{
    // One small runtime atlas. Surfaces use signed distances and directional
    // reflections. The glyphs are stroked paths in a 96-unit, top-down grid.
    sealed class CampusGlass : IDisposable
    {
        public readonly Sprite Pad,Button,Pressed,Thumb,Panel,Round;
        public readonly Sprite Jump,Run,Book,Frame,Speaker,Silent,Close,Tick,Arrow,Chevron;
        const int Width=1024,Height=768;
        readonly Texture2D texture;
        Color32[] pixels=new Color32[Width*Height];
        readonly System.Collections.Generic.List<Sprite> sprites=new System.Collections.Generic.List<Sprite>();
        int gx,gy;

        public CampusGlass()
        {
            texture=new Texture2D(Width,Height,TextureFormat.RGBA32,true);
            texture.name="Campus HUD";
            texture.wrapMode=TextureWrapMode.Clamp;
            texture.filterMode=FilterMode.Trilinear;
            Pad=Surface(0,0,384,0);
            Button=Surface(384,0,256,1);
            Pressed=Surface(640,0,256,2);
            Thumb=Surface(384,256,192,3);
            Panel=Surface(576,256,160,4);
            Round=Surface(736,256,80,5);

            Jump=Glyph(0,()=>{
                Dot(47,19,9);
                Stroke(8, 37,34,20,38,10,51);
                Stroke(8, 46,35,65,28,77,8);
                Stroke(16, 42,37,37,55);
                Stroke(11, 41,57,64,48,82,62);
                Stroke(10, 36,55,40,68,22,86);
                Stroke(3, 17,61,8,72);
                Stroke(3, 25,64,12,79);
            });
            Run=Glyph(1,()=>{
                Dot(66,17,9);
                Stroke(8, 52,31,36,25,21,36);
                Stroke(15, 53,34,38,52);
                Stroke(8, 54,33,66,47,85,40);
                Stroke(11, 41,54,64,60,54,82);
                Stroke(10, 37,53,26,70,8,81);
                Stroke(3, 9,47,25,47);
                Stroke(3, 4,56,19,56);
            });
            Book=Glyph(2,()=>{
                Stroke(5, 48,27,37,21,25,18,10,18,10,72,25,72,37,75,48,81,
                         59,75,71,72,86,72,86,18,71,18,59,21,48,27,48,81);
                Stroke(4, 21,33,30,34,37,37);
                Stroke(4, 21,45,30,46,37,49);
                Stroke(4, 59,37,66,34,75,33);
            });
            Frame=Glyph(3,()=>{
                for(int a=0;a<2;a++)for(int b=0;b<2;b++){
                    int x=a==0?10:86,y=b==0?10:86;
                    Stroke(5,x+(a==0?17:-17),y,x,y,x,y+(b==0?17:-17));
                }
                Dot(48,37,13);
                Stroke(7, 26,70,30,62,39,58,48,57,57,58,66,62,70,70);
            });
            Speaker=Glyph(4,()=>{
                Horn();
                Stroke(6, 60,34,65,40,66,48,65,56,60,62);
                Stroke(6, 72,21,79,30,83,40,84,48,83,56,79,66,72,75);
            });
            Silent=Glyph(5,()=>{
                Horn();
                Stroke(6, 61,37,83,59);
                Stroke(6, 61,59,83,37);
            });
            Close=Glyph(6,()=>{Stroke(7,20,20,76,76);Stroke(7,76,20,20,76);});
            Tick=Glyph(7,()=>Stroke(13,15,48,36,69,81,23));
            Arrow=Glyph(8,()=>{
                for(int j=10;j<84;j++){
                    float dx=(j-10)*.395f,inner=Mathf.Max(0,(j-66)*1.64f);
                    Stroke(3,48-dx,j,48-inner,j);
                    Stroke(3,48+dx,j,48+inner,j);
                }
            });
            Chevron=Glyph(9,()=>Stroke(11,15,61,48,32,81,61));
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            pixels=null;
        }
        void Horn()
        {
            Stroke(6,12,35,26,35,46,18,46,78,26,61,12,61,12,35);
            Stroke(5,23,36,23,60);
        }
        Sprite SpriteAt(int x,int y,int size,int border=0)
        {
            var sprite=Sprite.Create(texture,new Rect(x,y,size,size),new Vector2(.5f,.5f),
                100,0,SpriteMeshType.FullRect,new Vector4(border,border,border,border));
            sprites.Add(sprite);return sprite;
        }
        Sprite Glyph(int id,Action draw)
        {
            gx=10+(id%8)*128;gy=480+(id/8)*128;
            draw();
            return SpriteAt(gx,gy,108);
        }
        void Dot(float x,float y,float r)=>Stroke(2*r,x,y,x,y);
        void Stroke(float width,params float[] points)
        {
            float r=width/2;
            for(int i=2;i<points.Length;i+=2){
                float ax=points[i-2],ay=points[i-1],bx=points[i],by=points[i+1];
                float dx=bx-ax,dy=by-ay,inv=1/Mathf.Max(.001f,dx*dx+dy*dy);
                int l=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(ax,bx)-r-1));
                int b=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(ay,by)-r-1));
                int right=Mathf.Min(96,Mathf.CeilToInt(Mathf.Max(ax,bx)+r+1));
                int top=Mathf.Min(96,Mathf.CeilToInt(Mathf.Max(ay,by)+r+1));
                for(int y=b;y<top;y++)for(int x=l;x<right;x++){
                    float u=x+.5f-ax,v=y+.5f-ay,t=Mathf.Clamp01((u*dx+v*dy)*inv);
                    u-=dx*t;v-=dy*t;
                    float alpha=Mathf.Clamp01(r+.5f-Mathf.Sqrt(u*u+v*v));
                    int index=(gy+101-y)*Width+gx+6+x;
                    if(alpha*255>pixels[index].a)pixels[index]=new Color(1,1,1,alpha);
                }
            }
        }
        static float Glow(float x){x=Mathf.Clamp01(1-Mathf.Abs(x));return x*x;}
        Sprite Surface(int ox,int oy,int size,int mode)
        {
            bool pad=mode==0,active=mode==2,knob=mode==3,panel=mode==4;
            Color bottom=active?new Color32(25,112,174,245):knob?new Color32(90,128,186,235):
                new Color32(15,34,73,pad?(byte)101:(byte)190);
            Color top=active?new Color32(53,188,223,242):knob?new Color32(170,199,239,212):
                new Color32(43,74,125,pad?(byte)121:(byte)191);
            float radius=size*(pad?.445f:panel?.481f:.452f);
            for(int j=0;j<size;j++)for(int i=0;i<size;i++){
                float x=i+.5f-size*.5f,y=j+.5f-size*.5f;
                float d=Mathf.Sqrt(x*x+y*y);
                int index=(oy+j)*Width+ox+i;
                if(mode==5){
                    pixels[index]=new Color(1,1,1,Mathf.Clamp01(size*.5f-1-d));
                    continue;
                }
                float edge=radius-d;
                float arc=Glow((x*.64f+y*.77f)/(radius*.32f));
                float glint=Glow((x*.64f+y*.77f)/(radius*.065f));
                float rim=Glow(edge/(pad?2.6f:3.6f));
                Color c=Color.Lerp(bottom,top,.5f+y/(2*radius));
                float reflection=Glow((edge-2)/(radius*.27f))*(.1f+.32f*arc+.08f*Mathf.Abs(y/radius));
                if(!panel)reflection+=Glow((edge-radius*.18f)/1.8f)*(knob||pad?0:.12f);
                c=Color.Lerp(c,new Color(.72f,.84f,1,1),reflection);
                c.a*=Mathf.Clamp01(edge+.5f);
                if(edge<0){
                    c=new Color(.075f,.14f,.3f,.29f*Glow(edge/(size*.046f)));
                    if(pad)c=Color.Lerp(c,new Color(.77f,.87f,1,.72f),Glow((edge+10)/2));
                }
                float light=rim*(.64f+.16f*y/radius+.34f*arc)+glint*Glow(edge/(size*.042f));
                pixels[index]=Color.Lerp(c,Color.white,light);
            }
            return SpriteAt(ox,oy,size,mode>=4?size/2-2:0);
        }
        public void Dispose()
        {
            foreach(var sprite in sprites)Object.Destroy(sprite);
            Object.Destroy(texture);
        }
    }
}
