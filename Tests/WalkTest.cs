using System;
using System.IO;
using System.Globalization;
using System.Linq;
using WestTaihu;
using Point=WestTaihu.WalkSurface.Point;
static class WalkTest
{
    static bool Combat(WalkSurface map)
    {
        int checkedRays=0;
        bool Ray(Point a,Point b,double expected,double roaming){
            double hit=map.CombatClip(a,b),camera=map.Clip(a,b);
            checkedRays++;
            if(Math.Abs(hit-expected)<.00002&&Math.Abs(camera-roaming)<.00002)return true;
            Console.WriteLine("Combat ray {0} failed: got {1} / {2}, expected {3} / {4}",
                checkedRays,hit,camera,expected,roaming);
            return false;
        }
        // A real south-bank tree from the current bake: r=.1541 m, h=9.17 m.
        var west=new Point(374.3,2,782.3);var east=new Point(376.3,2,782.3);
        var plaza=new Point(384,2,698);
        if(!Ray(west,east,.42295,1)||!Ray(east,west,.42295,1)||
           !Ray(new Point(375.3,5,780.3),new Point(375.3,5,784.3),.461475,1)||
           !Ray(new Point(375.3,12,782.3),new Point(375.3,8,782.3),.7075,1)||
           !Ray(new Point(375.3,5,782.3),new Point(375.3,2,782.3),0,1)||
           !Ray(new Point(374.3,10,782.3),new Point(376.3,10,782.3),1,1)||
           !Ray(new Point(374.3,2,782.5),new Point(376.3,2,782.5),1,1)||
           !Ray(plaza,plaza,1,1)||!Ray(plaza,new Point(384,3,703),1,1)||
           !Ray(plaza,new Point(384,-1,698),(2-.319)/3,(2-.319)/3)||
           !Ray(plaza,new Point(384,2,210),.10741787,.10741787)||
           !Ray(plaza,new Point(100,2,414),.12396536,.12396536)||
           !Ray(plaza,new Point(668,2,414),.12718341,.12718341)||
           !Ray(new Point(384,60,698),new Point(384,60,210),.29899825,.29899825))return false;
        // Trace well above the tree line in both directions. Start points lie
        // exactly on grid corners. Compare the DDA with the old rectangle scan.
        for(int i=0;i<48;i++){
            double angle=i*Math.PI/24;
            var p=new Point(384,26,696);
            var q=new Point(384+132*Math.Cos(angle),42,696+132*Math.Sin(angle));
            double f=map.Clip(p,q),r=map.Clip(q,p);
            if(!Ray(p,q,f,f)||!Ray(q,p,r,r))return false;
        }
        Console.WriteLine("Combat visibility: {0} rays passed, including long walls and finite tree trunks",checkedRays);
        return true;
    }
    static int Main()
    {
        var map = new WalkSurface(File.ReadAllBytes("Assets/Campus/terrain.bytes"));
        if(!Combat(map))return 1;
        int passed=0,failed=0;
        if(map.Footing(new WalkSurface.Point(384,.319,698))!=1||
           map.Footing(new WalkSurface.Point(377,.29,698))!=0)return 1;
        foreach(int x in new[]{161,364,411,608})
            if(map.Footing(new WalkSurface.Point(x,.59,755))!=2)return 1;
        Console.WriteLine("Footing: south lawn, pavement and all four bridges passed");
        foreach(var line in File.ReadLines("Tests/routes.txt")){
            double[] v=line.Split(' ').Select(x=>double.Parse(x,CultureInfo.InvariantCulture)).ToArray();
            var p=new WalkSurface.Point(v[0],v[1],v[2]);
            var q=map.Move(p,v[3],v[4]);
            if(Math.Abs(v[5]-q.x)+Math.Abs(v[6]-q.y)+Math.Abs(v[7]-q.z)<.002)passed++;
            else if(++failed<=5)Console.WriteLine("Mismatch: {0} got {1} {2} {3}",line,q.x,q.y,q.z);
        }
        // Exercise both approaches, including the relocated paint on all four bridges.
        int crossings=0,approaches=0;
        double maxRise=0;
        foreach(int x in new[]{161,364,411,608})
        foreach(int offset in new[]{-3,-1,0,1,3})
        foreach(int sign in new[]{-1,1}){
            // Include the approaches and check that no single 10 cm step
            // encounters the original 43 cm vertical ledge.
            var previous=new WalkSurface.Point(x+offset,.16,755-sign*23);
            double rise=0;
            for(int step=0;step<460;step++){
                var current=map.Move(previous,0,.1*sign);
                rise=Math.Max(rise,Math.Abs(current.y-previous.y));
                previous=current;
            }
            maxRise=Math.Max(maxRise,rise);
            if(Math.Abs(previous.z-755-sign*23)<.002&&rise<.075)approaches++;
            var a=new WalkSurface.Point(x+offset,.59,755-sign*15.2);
            var end=map.Move(a,0,sign*30.4);
            if(Math.Abs(end.z-755-sign*15.2)<.002&&Math.Abs(end.x-a.x)<.002&&Math.Abs(end.y-.59)<.025)
                crossings++;
            else Console.WriteLine("Crossing failed {0} {1} {2} -> {3} {4} {5}",x,offset,sign,end.x,end.y,end.z);
        }
        Console.WriteLine("Full crossings with grades {0}/40, max height increment {1:F4}m",approaches,maxRise);
        var stairs=map.Move(new WalkSurface.Point(384,.319,698),0,-49);
        Console.WriteLine("Bridge crossings {0}/40. Library approach z={1:F3}, height={2:F3}",crossings,stairs.z,stairs.y);
        int samples=0,blocked=0;
        double gap=0;
        foreach(string line in File.ReadLines("Logs/visitor-segments.txt")){
            var v=line.Split(' ').Select(s=>double.Parse(s,CultureInfo.InvariantCulture)).ToArray();
            foreach(int a in new[]{0,3}){
                int b=3-a;
                var p=new WalkSurface.Point(v[a],v[a+1],v[a+2]);
                double dx=(v[b]-p.x)/18,dz=(v[b+2]-p.z)/18;
                for(int n=1;n<=18;n++){
                    p=map.Move(p,dx,dz);
                    if(Math.Abs(v[a]+n*dx-p.x)+Math.Abs(v[a+2]+n*dz-p.z)>.001)blocked++;
                    double y=v[a+1]+(v[b+1]-v[a+1])*n/18;
                    gap=Math.Max(gap,Math.Abs(p.y-y));samples++;
                }
            }
        }
        Console.WriteLine("Visitor paths: {0} samples, {1} blocked, max height error {2:F4}m",samples,blocked,gap);
        if(samples==0||blocked>0||gap>.025)return 1;
        var plaza=new WalkSurface.Point(384,2,698);
        double open=map.Clip(plaza,new WalkSurface.Point(384,3,703));
        double down=map.Clip(plaza,new WalkSurface.Point(384,-1,698));
        Console.WriteLine("Routes {0} passed, {1} failed. Camera clearance {2}, pavement hit {3}",passed,failed,open,down);
        return approaches==40&&crossings==40&&Math.Abs(stairs.z-649)<.002&&Math.Abs(stairs.y-1.075)<.02&&failed==0&&passed==324&&open>.99&&Math.Abs(down-(2-.319)/3)<.001?0:1;
    }
}

