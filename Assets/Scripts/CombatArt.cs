using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace WestTaihu
{
    // Original monochrome HUD symbols, generated once in a single atlas.
    // Coordinates inside each icon run from the top left in texture pixels.
    sealed class CombatArt : IDisposable
    {
        public readonly Sprite Fire,Scope,Reload,Pause,Switch,Shield,Sun,Carbine,Scatter,Ring,Damage,Threat;
        const int Width=768,Height=512;
        readonly Texture2D texture=new Texture2D(Width,Height,TextureFormat.RGBA32,true);
        readonly List<Sprite> sprites=new List<Sprite>();
        Color32[] pixels=new Color32[Width*Height];
        int left,bottom,w,h;

        public CombatArt()
        {
            texture.name="Campus defence symbols";
            texture.wrapMode=TextureWrapMode.Clamp;
            texture.filterMode=FilterMode.Trilinear;
            Fire=Make(0,0,120,120,()=>{
                // Slanted charge cartridge and two speed lines.
                Fill(25,77,64,28,96,16,87,49,48,95);
                Fill(16,88,21,81,45,100,40,107);
                Stroke(5,18,61,41,32);
                Stroke(5,65,93,95,57);
                Stroke(3,15,46,22,37);
            });
            Scope=Make(128,0,120,120,()=>{
                Arc(60,60,38,6,0,360);
                for(int i=0;i<4;i++){
                    float x=Mathf.Cos(i*Mathf.PI*.5f),y=Mathf.Sin(i*Mathf.PI*.5f);
                    Stroke(6,60+x*21,60+y*21,60+x*49,60+y*49);
                }
                Stroke(11,60,60,60,60);
            });
            Reload=Make(256,0,120,120,()=>{
                Arc(60,60,39,8,-45,226);
                Fill(24,15,48,46,12,44);
                Stroke(7,51,55,51,74);
                Stroke(7,68,50,68,74);
            });
            Pause=Make(384,0,120,120,()=>{
                Stroke(16,41,28,41,92);
                Stroke(16,79,28,79,92);
            });
            Switch=Make(512,0,120,120,()=>{
                Stroke(8,18,41,98,41,77,20);
                Stroke(8,102,79,22,79,43,100);
            });
            Shield=Make(640,0,120,120,()=>{
                Stroke(7,60,12,99,26,97,60,88,82,60,105,32,82,23,60,21,26,60,12);
                Stroke(9,60,39,60,77);Stroke(9,41,58,79,58);
            });
            Sun=Make(0,128,120,120,()=>{
                Arc(60,66,31,7,180,360);
                for(int i=0;i<=6;i++){
                    float theta=i*Mathf.PI/6;
                    float x=Mathf.Cos(theta),y=-Mathf.Sin(theta);
                    Stroke(5,60+40*x,66+40*y,60+48*x,66+48*y);
                }
                Stroke(7,14,79,106,79);
                Stroke(6,30,94,90,94);
            });
            Carbine=Make(128,128,248,120,()=>{
                Fill(9,44,47,44,63,52,63,62,39,62,12,80);
                Fill(66,39,146,39,158,53,140,69,65,69);
                Fill(78,65,98,65,86,101,66,97);
                Stroke(5,93,82,111,82,114,69);
                Fill(116,66,136,63,148,94,128,100);
                Stroke(8,88,32,124,32);
                Stroke(7,96,30,98,21,116,21,119,30);
                Fill(144,41,187,41,188,60,150,60);
                Stroke(6,177,41,177,31);
                Stroke(8,189,50,228,50);
                Stroke(15,226,50,234,50);
            });
            Scatter=Make(384,128,248,120,()=>{
                Fill(10,41,47,41,64,50,62,71,40,71,12,85);
                Fill(65,36,137,36,144,61,121,70,65,70);
                Stroke(8,79,29,116,29);
                Fill(76,68,99,68,87,99,67,97);
                Stroke(5,94,82,109,82,113,70);
                Fill(118,71,136,65,134,86,119,86);
                Stroke(10,138,43,231,43);Stroke(10,142,59,231,59);
                Stroke(11,229,38,229,65);
                for(int i=0;i<4;i++)Stroke(8,153+i*12,36,150+i*12,70);
            });
            Ring=Make(0,256,248,248,()=>{
                Arc(124,124,114,4,0,360);
                for(int i=0;i<4;i++)Arc(124,124,106,3,90*i+37,90*i+53);
            });
            Damage=Make(256,256,248,248,()=>{
                for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                    float x=(i+.5f)/124-1,y=(j+.5f)/124-1;
                    float v=Mathf.Clamp01((x*x*x*x+y*y*y*y)*.92f);
                    Pixel(i,j,v*v);
                }
            });
            Threat=Make(512,256,248,248,()=>{
                for(int j=0;j<68;j++)for(int i=0;i<w;i++){
                    float x=i-123.5f,y=j-123.5f;
                    float r=Mathf.Sqrt(x*x+y*y);
                    float a=Mathf.Clamp01((72-Mathf.Abs(x))/54);
                    Pixel(i,j,a*Mathf.Clamp01(116-r)*Mathf.Clamp01((r-95)/16));
                }
            });
            texture.SetPixels32(pixels);texture.Apply(true,true);pixels=null;
        }
        Sprite Make(int x,int y,int width,int height,Action draw)
        {
            left=x;bottom=y;w=width;h=height;
            draw();
            var sprite=Sprite.Create(texture,new Rect(x,y,w,h),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
            sprites.Add(sprite);
            return sprite;
        }
        void Pixel(int x,int y,float a)
        {
            int i=(bottom+h-1-y)*Width+left+x;
            if(a*255>pixels[i].a)pixels[i]=new Color(1,1,1,a);
        }
        void Arc(float x,float y,float radius,float width,int start,int end)
        {
            for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                float u=i+.5f-x,v=j+.5f-y;
                float alpha=width*.5f+.5f-Mathf.Abs(Mathf.Sqrt(u*u+v*v)-radius);
                if(alpha<=0)continue;
                float t=Mathf.Repeat(Mathf.Atan2(v,u)*Mathf.Rad2Deg-start,360);
                if(t<=end-start)Pixel(i,j,Mathf.Min(alpha,1));
            }
        }
        void Stroke(float width,params float[] p)
        {
            for(int n=2;n<p.Length;n+=2){
                float x=p[n-2],y=p[n-1],dx=p[n]-x,dy=p[n+1]-y;
                float inv=1/Mathf.Max(.001f,dx*dx+dy*dy),r=width*.5f;
                int l=Mathf.Max(0,Mathf.FloorToInt(x+Mathf.Min(0,dx)-r-1));
                int t=Mathf.Max(0,Mathf.FloorToInt(y+Mathf.Min(0,dy)-r-1));
                int right=Mathf.Min(w,Mathf.CeilToInt(x+Mathf.Max(0,dx)+r+1));
                int end=Mathf.Min(h,Mathf.CeilToInt(y+Mathf.Max(0,dy)+r+1));
                for(int j=t;j<end;j++)for(int i=l;i<right;i++){
                    float u=i+.5f-x,v=j+.5f-y,k=Mathf.Clamp01((u*dx+v*dy)*inv);
                    u-=k*dx;v-=k*dy;
                    Pixel(i,j,Mathf.Clamp01(r+.5f-Mathf.Sqrt(u*u+v*v)));
                }
            }
        }
        void Fill(params float[] p)
        {
            for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                bool inside=false;
                for(int a=0,b=p.Length-2;a<p.Length;b=a,a+=2){
                    if((p[a+1]>j)==(p[b+1]>j))continue;
                    if(i<p[a]+(p[b]-p[a])*(j-p[a+1])/(p[b+1]-p[a+1]))inside=!inside;
                }
                if(inside)Pixel(i,j,1);
            }
        }
        public void Dispose()
        {
            foreach(var s in sprites)Object.Destroy(s);
            Object.Destroy(texture);
        }
    }
}
