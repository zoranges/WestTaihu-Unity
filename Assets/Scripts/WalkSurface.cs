using System;
using System.IO;
using System.Collections.Generic;
using static System.Math;

namespace WestTaihu
{
    // Campus coordinates remain in metres, +Z south. Reflect Z only at Unity's render boundary.
    public sealed class WalkSurface
    {
        public struct Point
        {
            public double x,y,z;
            public Point(double x,double y,double z) { this.x=x; this.y=y; this.z=z; }
        }

        struct Triangle
        {
            public Point a,b,c;
            public double low,high;
            public int material;
            public bool water=>material==4;
        }
        struct Tree { public double x,z,r,h; }
        sealed class Cell
        {
            public List<int> floors, solids, upper, trees;
        }
        const double Radius=.34, Step=.56, Body=1.8;
        readonly Dictionary<int, Cell> grid=new Dictionary<int, Cell>();
        readonly Triangle[][] layers=new Triangle[3][];
        readonly Tree[] trunks;
        readonly float[] boundary;
        // Main-thread combat queries reuse these stamps. The padded cell
        // lists often reference the same wall, floor or trunk many times.
        readonly uint[][] tested=new uint[4][];
        readonly double[] layerMin=new double[3],layerMax=new double[3];
        uint ray;
        double nx,nz;
        // The baked mesh is immutable. Reuse only exact repeats, never a
        // neighbouring position near a wall, step or material boundary.
        Point lastFoot,lastStart,lastEnd;
        int lastMaterial=-1;
        double lastClip=double.NaN;
        static bool Same(in Point a,in Point b)=>a.x==b.x&&a.y==b.y&&a.z==b.z;

        static int Key(int x,int z) => x+1024*z;
        static int CellAt(double x) => (int)Floor(x/6);
        Cell Get(double x,double z) => grid.TryGetValue(Key(CellAt(x),CellAt(z)),out var c)?c:null;

        void Add(int layer,int index,double left,double right,double top,double bottom)
        {
            for(int j=CellAt(top-.72);j<=CellAt(bottom+.72);j++)
            for(int i=CellAt(left-.72);i<=CellAt(right+.72);i++)
            {
                int key=Key(i,j);
                if(!grid.TryGetValue(key,out var c))grid.Add(key,c=new Cell());
                switch(layer){
                    case 0:(c.floors??(c.floors=new List<int>())).Add(index);break;
                    case 1:(c.solids??(c.solids=new List<int>())).Add(index);break;
                    case 2:(c.upper??(c.upper=new List<int>())).Add(index);break;
                    case 3:(c.trees??(c.trees=new List<int>())).Add(index);break;
                }
            }
        }

        static Point ReadPoint(BinaryReader r) => new Point(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        static double Low(double a,double b,double c) => Min(a,Min(b,c));
        static double High(double a,double b,double c) => Max(a,Max(b,c));

        public WalkSurface(byte[] bytes)
        {
            using(var r=new BinaryReader(new MemoryStream(bytes,false))){
                if(r.ReadInt32()!=5||new string(r.ReadChars(5))!="WALK1")throw new InvalidDataException("Walk mesh version");
                boundary=new float[r.ReadInt32()*4];
                for(int i=0;i<boundary.Length;i++)boundary[i]=r.ReadSingle();
                trunks=new Tree[r.ReadInt32()];
                tested[3]=new uint[trunks.Length];
                for(int i=0;i<trunks.Length;i++){
                    var t=trunks[i]=new Tree{x=r.ReadSingle(),z=r.ReadSingle(),r=r.ReadSingle(),h=r.ReadSingle()};
                    Add(3,i,t.x-t.r,t.x+t.r,t.z-t.r,t.z+t.r);
                }
                for(int k=0;k<3;k++){
                    var buffer=layers[k]=new Triangle[r.ReadInt32()];
                    tested[k]=new uint[buffer.Length];
                    layerMin[k]=double.PositiveInfinity;layerMax[k]=double.NegativeInfinity;
                    for(int i=0;i<buffer.Length;i++){
                        Point a=ReadPoint(r),b=ReadPoint(r),c=ReadPoint(r);
                        buffer[i]=new Triangle{a=a,b=b,c=c,low=Low(a.y,b.y,c.y),high=High(a.y,b.y,c.y),material=r.ReadInt32()};
                        layerMin[k]=Min(layerMin[k],buffer[i].low);
                        layerMax[k]=Max(layerMax[k],buffer[i].high);
                        Add(k,i,Low(a.x,b.x,c.x),High(a.x,b.x,c.x),Low(a.z,b.z,c.z),High(a.z,b.z,c.z));
                    }
                }
                if(r.BaseStream.Position!=bytes.Length)throw new InvalidDataException("Unexpected walk data");
            }
        }
        bool Inside(double x,double z)
        {
            bool inside=false;
            for(int i=0;i<boundary.Length;i+=4){
                double ax=boundary[i],az=boundary[i+1],bx=boundary[i+2],bz=boundary[i+3];
                if((az>z)!=(bz>z)&&x<ax+(z-az)*(bx-ax)/(bz-az))inside=!inside;
            }
            return inside;
        }
        static bool Covers(in Triangle t,double x,double z)
        {
            double ax=t.a.x-x,az=t.a.z-z,bx=t.b.x-x,bz=t.b.z-z,cx=t.c.x-x,cz=t.c.z-z;
            double u=ax*bz-az*bx,v=bx*cz-bz*cx,w=cx*az-cz*ax;
            return Abs(u+v+w)>1e-8&&(Low(u,v,w)>=-1e-7||High(u,v,w)<=1e-7);
        }
        void Edge(in Point a,in Point b,double x,double z,ref double best)
        {
            double u=b.x-a.x,v=b.z-a.z,dx=x-a.x,dz=z-a.z,l=u*u+v*v;
            double f=Max(0,Min(1,(dx*u+dz*v)/(l==0?1:l)));
            double rx=dx-u*f,rz=dz-v*f,d=rx*rx+rz*rz;
            if(d<best){nx=rx;nz=rz;best=d;}
        }
        bool Touches(in Triangle t,double x,double z,double rr)
        {
            if(x<Low(t.a.x,t.b.x,t.c.x)-.72||x>High(t.a.x,t.b.x,t.c.x)+.72||
               z<Low(t.a.z,t.b.z,t.c.z)-.72||z>High(t.a.z,t.b.z,t.c.z)+.72)return false;
            double best=double.PositiveInfinity;
            Edge(t.a,t.b,x,z,ref best);Edge(t.b,t.c,x,z,ref best);Edge(t.c,t.a,x,z,ref best);
            return best<rr||Covers(t,x,z);
        }
        // Called immediately after Touches, which supplies the edge normal.
        double PanelHeight(in Triangle t,double x,double z)
        {
            double ux=t.b.x-t.a.x,uz=t.b.z-t.a.z,vx=t.c.x-t.a.x,vz=t.c.z-t.a.z,area=ux*vz-uz*vx;
            if(Abs(area)<1e-8)return double.NaN;
            double uy=t.b.y-t.a.y,vy=t.c.y-t.a.y,gx=(uy*vz-vy*uz)/area,gz=(vy*ux-uy*vx)/area;
            if(gx*gx+gz*gz>2.25)return double.NaN;
            bool edge=!Covers(t,x,z);
            return t.a.y+gx*(x-t.a.x-(edge?nx:0))+gz*(z-t.a.z-(edge?nz:0));
        }
        bool FloorAt(double x,double z,double prev,out double y)
        {
            nx=nz=0;y=0;
            if(!Inside(x,z))return false;
            Cell c=Get(x,z);
            if(c==null)return true;
            double water=-1;
            if(c.floors!=null)foreach(int i in c.floors){
                ref readonly var t=ref layers[0][i];
                if(!Covers(t,x,z)&&!(t.a.y>.5&&Touches(t,x,z,.01)))continue;
                if(t.water)water=Max(water,t.a.y);else y=Max(y,t.a.y);
            }
            bool elevated=prev>.4055;
            if(elevated)for(int k=1;k<=2;k++){
                var ids=k==1?c.solids:c.upper;
                if(ids==null)continue;
                foreach(int i in ids){
                    ref readonly var t=ref layers[k][i];
                    if(t.high<=y||t.low>prev+Step||!Touches(t,x,z,Radius*Radius))continue;
                    double h=PanelHeight(t,x,z);
                    if(h<=prev+Step)y=Max(y,h);
                }
            }
            nx=nz=0;
            if((water>=0&&(y<=water||(z>742&&z<768&&y<.22)))||Abs(prev-y)>Step)return false;
            if(c.trees!=null)foreach(int i in c.trees){
                var tree=trunks[i];
                double dx=x-tree.x,dz=z-tree.z,r=Radius+tree.r;
                if(y<tree.h&&dx*dx+dz*dz<r*r){nx=dx;nz=dz;return false;}
            }
            for(int k=1;k<=(elevated?2:1);k++){
                var ids=k==1?c.solids:c.upper;
                if(ids==null)continue;
                foreach(int i in ids){
                    ref readonly var t=ref layers[k][i];
                    if(t.high<=y+(elevated?.002:.14)||t.low>=y+Body||!Touches(t,x,z,Radius*Radius))continue;
                    if(elevated){
                        double h=PanelHeight(t,x,z);
                        if(h<=y+.002||h>=y+Body)continue;
                    }
                    return false;
                }
            }
            return true;
        }
        // Reuse floor classification from the collision bake. Paint on the
        // bridge follows the stone deck rather than the water below it.
        public int Footing(Point p)
        {
            if(lastMaterial>=0&&Same(lastFoot,p))return lastMaterial;
            lastFoot=p;
            return lastMaterial=FindFooting(p);
        }
        int FindFooting(in Point p)
        {
            if(Abs(p.z-755)<15.55&&p.y>.4&&(Abs(p.x-161)<6.5||Abs(p.x-608)<6.5||
                Abs(p.x-364)<8||Abs(p.x-411)<8))return 2;
            var ids=Get(p.x,p.z)?.floors;
            double top=-1;
            int material=0;
            if(ids!=null)foreach(int i in ids){
                ref readonly var t=ref layers[0][i];
                if(t.water||t.high<top||t.high>p.y+.025||!Covers(t,p.x,p.z))continue;
                top=t.high;material=t.material;
            }
            return material==3?1:0;
        }
        public Point Move(Point p,double dx,double dz)
        {
            double m=Max(Abs(dx),Abs(dz));
            if(m==0)return p;
            double sx=dx/m,sz=dz/m;
            int steps=Max(1,(int)Ceiling(m*Sqrt(sx*sx+sz*sz)/.15));
            dx/=steps;dz/=steps;
            for(int i=0;i<steps;i++){
                double u=dx,v=dz;
                if(!FloorAt(p.x+u,p.z+v,p.y,out double h)){
                    double length=nx*nx+nz*nz,scale=(dx*nx+dz*nz)/(length==0?1:length);
                    bool ok=false;
                    if(scale<0){u-=nx*scale;v-=nz*scale;ok=FloorAt(p.x+u,p.z+v,p.y,out h);}
                    if(!ok&&dx!=0&&dz!=0){
                        u=dx;v=0;ok=FloorAt(p.x+u,p.z,p.y,out h);
                        if(!ok){u=0;v=dz;ok=FloorAt(p.x,p.z+v,p.y,out h);}
                    }
                    if(!ok)break;
                }
                p=new Point(p.x+u,h,p.z+v);
            }
            return p;
        }

        // Two-sided segment/triangle intersection for the follow camera.
        static Point Sub(in Point a,in Point b) => new Point(a.x-b.x,a.y-b.y,a.z-b.z);
        static Point Cross(in Point a,in Point b) => new Point(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);
        static double Dot(in Point a,in Point b) => a.x*b.x+a.y*b.y+a.z*b.z;
        static double TriangleHit(in Triangle t,in Point a,in Point d,double nearest,double tolerance)
        {
            Point e=Sub(t.b,t.a),f=Sub(t.c,t.a),p=Cross(d,f);
            double det=Dot(e,p);
            if(Abs(det)<1e-10)return nearest;
            Point s=Sub(a,t.a);
            double u=Dot(s,p)/det;
            if(u< -tolerance||u>1+tolerance)return nearest;
            Point q=Cross(s,e);
            double v=Dot(d,q)/det;
            if(v< -tolerance||u+v>1+tolerance)return nearest;
            double hit=Dot(f,q)/det;
            return hit>0?Min(nearest,hit):nearest;
        }
        public double Clip(Point a, Point b)
        {
            if(Same(lastStart,a)&&Same(lastEnd,b)&&!double.IsNaN(lastClip))return lastClip;
            Point d=Sub(b,a);
            double nearest=b.y<0?-a.y/d.y:1;
            double low=Min(a.y,b.y),high=Max(a.y,b.y);
            int left=CellAt(Min(a.x,b.x)),right=CellAt(Max(a.x,b.x)),bottom=CellAt(Max(a.z,b.z));
            for(int z=CellAt(Min(a.z,b.z));z<=bottom;z++)
            for(int x=left;x<=right;x++){
                if(!grid.TryGetValue(Key(x,z),out var c))continue;
                for(int k=0;k<3;k++){
                    if(high<layerMin[k]||low>layerMax[k])continue;
                    var ids=k==0?c.floors:k==1?c.solids:c.upper;
                    if(ids==null)continue;
                    foreach(int i in ids){
                        ref readonly var t=ref layers[k][i];
                        if(t.high<low||t.low>high)continue;
                        nearest=TriangleHit(t,a,d,nearest,0);
                    }
                }
            }
            lastStart=a;lastEnd=b;
            return lastClip=nearest;
        }

        // Intersect the horizontal disk interval with the finite height slab.
        // This also handles a vertical ray hitting a cap and a start inside.
        static double TrunkHit(in Tree t,in Point a,in Point d,double horizontal,double nearest)
        {
            double enter=0,exit=nearest;
            if(d.y==0){
                if(a.y<0||a.y>t.h)return nearest;
            }else{
                double bottom=-a.y/d.y,top=(t.h-a.y)/d.y;
                enter=Max(enter,Min(bottom,top));exit=Min(exit,Max(bottom,top));
                if(enter>exit)return nearest;
            }
            double x=a.x-t.x,z=a.z-t.z;
            if(horizontal==0){
                if(x*x+z*z>t.r*t.r)return nearest;
            }else{
                double cross=x*d.z-z*d.x,discriminant=t.r*t.r*horizontal-cross*cross;
                if(discriminant<0)return nearest;
                double center=-x*d.x-z*d.z,span=Sqrt(discriminant);
                enter=Max(enter,(center-span)/horizontal);
                exit=Min(exit,(center+span)/horizontal);
            }
            return exit>0&&enter<=exit?enter:nearest;
        }

        // Same segment fraction as Clip. Visit cells front to back along the
        // ray instead of scanning the whole XZ rectangle. The .72 m padding
        // in Add keeps exact corner crossings in both neighbouring lists.
        public double CombatClip(Point a,Point b)
        {
            Point d=Sub(b,a);
            double horizontal=d.x*d.x+d.z*d.z;
            if(horizontal==0&&d.y==0)return 1;
            double nearest=a.y>=0&&b.y<0?-a.y/d.y:1;
            int x=CellAt(a.x),z=CellAt(a.z),sx=Sign(d.x),sz=Sign(d.z);
            double stepX=sx==0?double.PositiveInfinity:6/Abs(d.x);
            double stepZ=sz==0?double.PositiveInfinity:6/Abs(d.z);
            double tx=sx==0?stepX:((sx>0?x+1:x)*6.0-a.x)/d.x;
            double tz=sz==0?stepZ:((sz>0?z+1:z)*6.0-a.z)/d.z;
            if(unchecked(++ray)==0){
                foreach(var stamps in tested)Array.Clear(stamps,0,stamps.Length);
                ray=1;
            }
            double low=Min(a.y,b.y),high=Max(a.y,b.y);
            while(true){
                if(grid.TryGetValue(Key(x,z),out var c)){
                    if(c.trees!=null)foreach(int i in c.trees){
                        if(tested[3][i]==ray)continue;
                        tested[3][i]=ray;
                        nearest=TrunkHit(trunks[i],a,d,horizontal,nearest);
                    }
                    for(int k=0;k<3;k++){
                        if(high<layerMin[k]||low>layerMax[k])continue;
                        var ids=k==0?c.floors:k==1?c.solids:c.upper;
                        if(ids==null)continue;
                        var stamps=tested[k];var buffer=layers[k];
                        foreach(int i in ids){
                            if(stamps[i]==ray)continue;
                            stamps[i]=ray;
                            ref readonly var t=ref buffer[i];
                            if(t.high<low||t.low>high)continue;
                            nearest=TriangleHit(t,a,d,nearest,1e-9);
                        }
                    }
                }
                if(Min(tx,tz)>=nearest)return nearest;
                if(tx<tz){x+=sx;tx+=stepX;}
                else if(tz<tx){z+=sz;tz+=stepZ;}
                else{x+=sx;z+=sz;tx+=stepX;tz+=stepZ;}
            }
        }
    }
}
