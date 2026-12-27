using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WestTaihu
{
    // World units are metres. Batch the solids of each rigid part together.
    public sealed class ArenaMesh
    {
        readonly List<Vector3> p=new List<Vector3>(),n=new List<Vector3>();
        readonly List<Color32> rgb=new List<Color32>();
        readonly List<int> indices=new List<int>();
        public static Color32 Paint(int hex)=>new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
        void Point(Vector3 pos,Vector3 normal,Color32 col){p.Add(pos);n.Add(normal);rgb.Add(col);}
        void Face(int a,int b,int c){indices.Add(a);indices.Add(b);indices.Add(c);}
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Color32 color)
        {
            var normal=Vector3.Cross(b-a,c-a).normalized;
            int i=p.Count;
            Point(a,normal,color);Point(b,normal,color);Point(c,normal,color);
            Face(i,i+1,i+2);
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)
        {
            var normal=Vector3.Cross(b-a,c-a).normalized;
            int i=p.Count;
            Point(a,normal,color);Point(b,normal,color);Point(c,normal,color);Point(d,normal,color);
            Face(i,i+1,i+2);Face(i,i+2,i+3);
        }
        public void Box(Vector3 center,Vector3 size,Color32 color,Quaternion rotation=default)
        {
            if(rotation.x==0&&rotation.y==0&&rotation.z==0&&rotation.w==0)rotation=Quaternion.identity;
            Vector3 x=rotation*Vector3.right*(size.x*.5f),y=rotation*Vector3.up*(size.y*.5f),z=rotation*Vector3.forward*(size.z*.5f);
            for(int s=-1;s<=1;s+=2){
                var a=center+x*s;
                Quad(a-y-z*s,a+y-z*s,a+y+z*s,a-y+z*s,color);
                a=center+y*s;
                Quad(a-z-x*s,a+z-x*s,a+z+x*s,a-z+x*s,color);
                a=center+z*s;
                Quad(a-x-y*s,a+x-y*s,a+x+y*s,a-x+y*s,color);
            }
        }
        public void Beam(Vector3 a,Vector3 b,float width,float height,Color32 col)
        {
            var dir=b-a;
            Box((a+b)*.5f,new Vector3(width,height,dir.magnitude),col,
                Quaternion.LookRotation(dir,Mathf.Abs(dir.normalized.y)>.99f?Vector3.forward:Vector3.up));
        }
        static Vector3 Tangent(Vector3 normal)=>Vector3.Cross(normal,Mathf.Abs(normal.y)>.94f?Vector3.right:Vector3.up).normalized;
        public void Cylinder(Vector3 a,Vector3 b,float radius,Color32 color,int sides=12)
        {
            Vector3 axis=(b-a).normalized,u=Tangent(axis),v=Vector3.Cross(axis,u);
            int first=p.Count;
            Point(a,-axis,color);Point(b,axis,color);
            for(int j=0;j<sides;j++){
                float t=j*(2*Mathf.PI/sides);
                var dir=u*Mathf.Cos(t)+v*Mathf.Sin(t);
                int i=p.Count,k=first+2+4*((j+1)%sides);
                Point(a+dir*radius,dir,color);Point(b+dir*radius,dir,color);
                Point(a+dir*radius,-axis,color);Point(b+dir*radius,axis,color);
                Face(first,k+2,i+2);Face(first+1,i+3,k+3);
                Face(i,k,i+1);Face(k,k+1,i+1);
            }
        }
        public void Ring(Vector3 center,Vector3 axis,float radius,float thickness,float depth,Color32 color,int steps=24)
        {
            axis.Normalize();
            var x=Tangent(axis);
            var y=Vector3.Cross(axis,x);
            var z=axis*(depth*.5f);
            for(int i=0;i<steps;i++){
                float step=2*Mathf.PI/steps;
                var a=x*Mathf.Cos(i*step)+y*Mathf.Sin(i*step);
                var b=x*Mathf.Cos((i+1)*step)+y*Mathf.Sin((i+1)*step);
                var outer=center+a*(radius+thickness*.5f);
                var outer2=center+b*(radius+thickness*.5f);
                var inner=center+a*(radius-thickness*.5f);
                var inner2=center+b*(radius-thickness*.5f);
                Quad(outer-z,outer2-z,outer2+z,outer+z,color);
                Quad(inner+z,inner2+z,inner2-z,inner-z,color);
                Quad(inner+z,outer+z,outer2+z,inner2+z,color);
                Quad(inner-z,inner2-z,outer2-z,outer-z,color);
            }
        }
        public void Sphere(Vector3 center,Vector3 radii,Color32 color,int sides=12,int rows=8)
        {
            int start=p.Count;
            for(int r=0;r<=rows;r++){
                float lat=(r/(float)rows-.5f)*Mathf.PI,rad=Mathf.Cos(lat);
                for(int k=0;k<sides;k++){
                    float phi=k*(2*Mathf.PI/sides);
                    var d=new Vector3(rad*Mathf.Sin(phi),Mathf.Sin(lat),rad*Mathf.Cos(phi));
                    Point(center+Vector3.Scale(d,radii),new Vector3(d.x/radii.x,d.y/radii.y,d.z/radii.z).normalized,color);
                    if(r==rows)continue;
                    int a=start+r*sides+k,b=start+r*sides+(k+1)%sides;
                    if(r>0)Face(a,b,a+sides);
                    if(r<rows-1)Face(b,b+sides,a+sides);
                }
            }
        }
        public Transform Build(Transform parent,string name,Material material)
        {
            var obj=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            obj.layer=29;
            obj.transform.SetParent(parent,false);
            var mesh=new Mesh{name=name};
            if(p.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetColors(rgb);
            mesh.SetTriangles(indices,0,true);
            mesh.UploadMeshData(true);
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=obj.GetComponent<MeshRenderer>();
            r.sharedMaterial=material;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            if(material.GetFloat("_Glow")>.5f)r.shadowCastingMode=ShadowCastingMode.Off;
            return obj.transform;
        }
    }
}
