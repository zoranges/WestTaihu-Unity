using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using static WestTaihu.ArenaMesh;

namespace WestTaihu
{
    // World-space events, stored relative to the encounter origin. Only the two
    // shared renderers touch Unity objects after the pools have been created.
    public sealed class CombatFx
    {
        const int Rails=32,Sparks=192,Shards=64,Waves=10,Segments=28;
        static readonly Color32 Ice=Paint(0x84faff),Blue=Paint(0x21aafb),Hot=Paint(0xfff3bf),
            White=Paint(0xf2ffff),Orange=Paint(0xff751d),Gold=Paint(0xffbc45);
        readonly Transform root;
        readonly System.Random rng=new System.Random(11385);
        readonly Batch light,metal;
        struct Effect
        {
            public Vector3 p,v;
            public float age,life,size,spin;
            public Color32 color;
        }
        readonly Effect[] traces=new Effect[Rails],sparks=new Effect[Sparks],
            fragments=new Effect[Shards],rings=new Effect[Waves];
        int rail,spark,shard,ring;
        bool disposed;

        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 p,n;
            public Color32 color;
            public Vertex(Vector3 p,Vector3 n,Color32 c){this.p=p;this.n=n;color=c;}
        }
        sealed class Batch
        {
            readonly Vertex[] vertices;
            readonly Mesh mesh;
            readonly MeshRenderer renderer;
            readonly bool lit;
            int count;
            const MeshUpdateFlags Flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
            public Batch(Transform root,Material mat,string name,int quads)
            {
                var obj=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)){layer=29};
                obj.transform.SetParent(root,false);
                lit=mat.GetFloat("_Glow")<.5f;
                renderer=obj.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=mat;renderer.enabled=false;
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                mesh=new Mesh{name=name};mesh.MarkDynamic();
                vertices=new Vertex[4*quads];
                mesh.SetVertexBufferParams(vertices.Length,
                    new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                    new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.Float32,3),
                    new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4));
                var ix=new ushort[6*quads];
                for(int i=0;i<quads;i++){
                    int j=i*6,k=i*4;
                    ix[j]=(ushort)k;ix[j+1]=(ushort)(k+1);ix[j+2]=ix[j+4]=(ushort)(k+2);
                    ix[j+3]=(ushort)k;ix[j+5]=(ushort)(k+3);
                }
                mesh.SetIndexBufferParams(ix.Length,IndexFormat.UInt16);
                mesh.SetIndexBufferData(ix,0,0,ix.Length,Flags);
                mesh.subMeshCount=1;
                mesh.bounds=new Bounds(Vector3.zero,new Vector3(200,160,200));
                obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            }
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 start,Color32 end)
            {
                Vector3 n=lit?Vector3.Cross(b-a,c-a).normalized:Vector3.up;
                if(n.sqrMagnitude<.5f)n=Vector3.up;
                vertices[count++]=new Vertex(a,n,start);vertices[count++]=new Vertex(b,n,start);
                vertices[count++]=new Vertex(c,n,end);vertices[count++]=new Vertex(d,n,end);
            }
            public void Flush()
            {
                if(count==0){if(renderer.enabled)renderer.enabled=false;return;}
                mesh.SetVertexBufferData(vertices,0,0,count,0,Flags);
                mesh.SetSubMesh(0,new SubMeshDescriptor(0,count/4*6){vertexCount=count,bounds=mesh.bounds},Flags);
                renderer.enabled=true;count=0;
            }
            public void Dispose()
            {
                if(renderer)UnityEngine.Object.Destroy(renderer.gameObject);
                UnityEngine.Object.Destroy(mesh);
            }
        }
        public CombatFx(Transform root,Material surface,Material glow)
        {
            this.root=root;
            light=new Batch(root,glow,"Pulse trails and shock fronts",2*(Rails+Sparks+Waves*Segments));
            metal=new Batch(root,surface,"Armour fragments",Shards*6);
        }
        float Range(float a,float b)=>a+(b-a)*(float)rng.NextDouble();
        Vector3 Direction()
        {
            float y=Range(-1,1),r=Mathf.Sqrt(1-y*y),t=Range(0,Mathf.PI*2);
            return new Vector3(Mathf.Cos(t)*r,y,Mathf.Sin(t)*r);
        }
        static Vector3 Side(Vector3 n)=>Vector3.Cross(n,Mathf.Abs(n.y)<.91f?Vector3.up:Vector3.right).normalized;
        public void Trace(Vector3 a,Vector3 b,int weapon)
        {
            if((a-b).sqrMagnitude<.0001f)return;
            bool heavy=weapon==1;
            traces[rail]=new Effect{p=root.InverseTransformPoint(a),v=root.InverseTransformVector(b-a),
                life=heavy?Range(.082f,.105f):.115f,size=heavy?.012f:.022f,color=heavy?Orange:Blue};
            rail=(rail+1)%Rails;
        }
        void Spark(Vector3 p,Vector3 v,Color32 color,float size,float life)
        {
            sparks[spark]=new Effect{p=p,v=v,color=color,size=size,life=life};
            spark=(spark+1)%Sparks;
        }
        void Ring(Vector3 p,Vector3 axis,float size,float life,Color32 color)
        {
            rings[ring]=new Effect{p=p,v=axis,size=size,life=life,color=color};
            ring=(ring+1)%Waves;
        }
        public void Impact(Vector3 p,Vector3 normal,bool target)
        {
            var n=normal.sqrMagnitude<.0001f?Vector3.up:root.InverseTransformDirection(normal).normalized;
            p=root.InverseTransformPoint(p)+n*.034f;
            if(target)Ring(p,n,.33f,.126f,Ice);
            for(int i=0;i<(target?9:5);i++){
                var d=Direction();
                if(Vector3.Dot(n,d)<0)d=-d;
                Spark(p,(d+n*.18f)*Range(2.1f,target?6.8f:4.4f),target&&i%2==0?Ice:Gold,
                    Range(.008f,.019f),Range(.105f,target?.262f:.195f));
            }
        }
        public void Burst(Vector3 p)
        {
            p=root.InverseTransformPoint(p);
            Ring(p,Vector3.up,1.68f,.358f,Ice);
            Ring(p,new Vector3(.18f,.42f,.89f).normalized,1.08f,.256f,Gold);
            for(int i=0;i<27;i++)Spark(p,Direction()*Range(3.5f,11.5f),i%3==0?Ice:Orange,
                Range(.012f,.032f),Range(.17f,.48f));
            for(int i=0;i<13;i++){
                var d=Direction();
                fragments[shard]=new Effect{p=p+d*.17f,v=d*Range(1.7f,5.4f)+Vector3.up*2.45f,
                    size=Range(.036f,.106f),life=Range(.54f,.92f),spin=Range(-910,910),
                    color=i%4==0?Orange:i%3==0?Paint(0xc0d1dc):Paint(0x33495c)};
                shard=(shard+1)%Shards;
            }
        }
        // Crossed tapered fins keep a thin streak visible from grazing angles.
        void Streak(Vector3 tail,Vector3 head,float width,Color32 color)
        {
            Vector3 n=(head-tail).normalized;
            if(n.sqrMagnitude<.5f)return;
            var x=Side(n)*width;var y=Vector3.Cross(n,x);
            Color32 tip=color.b>color.r?White:Hot;
            light.Quad(tail-x*.18f,tail+x*.18f,head+x,head-x,color,tip);
            light.Quad(tail-y*.18f,tail+y*.18f,head+y,head-y,color,tip);
        }
        void Ripple(ref Effect e,float t)
        {
            Vector3 x=Side(e.v),y=Vector3.Cross(e.v,x);
            float radius=e.size*(.11f+.89f*t*(2-t)),w=e.size*.032f*(1-t);
            Vector3 prev=x;
            for(int i=1;i<=Segments;i++){
                float angle=i*(Mathf.PI*2/Segments);
                Vector3 next=x*Mathf.Cos(angle)+y*Mathf.Sin(angle);
                var a=e.p+prev*radius;var b=e.p+next*radius;
                var z=e.v*w*.68f;
                light.Quad(a-prev*w,a+prev*w,b+next*w,b-next*w,e.color,e.color);
                light.Quad(a-z,a+z,b+z,b-z,e.color,e.color);
                prev=next;
            }
        }
        void Shard(ref Effect e,float t)
        {
            float size=e.size*Mathf.Clamp01((1-t)*3.7f);
            Quaternion q=Quaternion.Euler(e.spin*e.age,t*425,e.spin*.4f);
            var x=q*Vector3.right*size;var y=q*Vector3.up*(size*.27f);var z=q*Vector3.forward*(size*.57f);
            for(int s=-1;s<=1;s+=2){
                var a=e.p+x*s;
                metal.Quad(a-y-z*s,a+y-z*s,a+y+z*s,a-y+z*s,e.color,e.color);
                a=e.p+y*s;
                metal.Quad(a-z-x*s,a+z-x*s,a+z+x*s,a-z+x*s,e.color,e.color);
                a=e.p+z*s;
                metal.Quad(a-x-y*s,a+x-y*s,a+x+y*s,a-x+y*s,e.color,e.color);
            }
        }
        void Fly(Effect[] pool,float dt,bool solid)
        {
            for(int i=0;i<pool.Length;i++){
                ref var e=ref pool[i];
                if(e.age>=e.life)continue;
                float t=e.age/e.life;
                if(solid)Shard(ref e,t);
                else Streak(e.p-e.v*Mathf.Min(e.age,.011f),e.p+e.v*.011f,e.size*(1-t),e.color);
                e.p+=e.v*dt;e.v.y-=dt*13;
                e.v*=1/(1+dt*(solid?.68f:3.5f));
                if(e.p.y<.045f&&e.v.y<0){
                    e.p.y=.045f;e.v.y*=-.38f;e.v*=.72f;
                }
                e.age+=dt;
            }
        }
        public void Tick(float dt)
        {
            if(disposed)return;
            dt=Mathf.Max(0,dt);
            for(int i=0;i<Rails;i++){
                ref var e=ref traces[i];
                if(e.age>=e.life)continue;
                float t=e.age/e.life;
                float head=Mathf.Min(1,.3f+t*1.19f),tail=t*t;
                Streak(e.p+e.v*tail,e.p+e.v*head,e.size*(1-t*t),e.color);
                e.age+=dt;
            }
            for(int i=0;i<Waves;i++){
                ref var e=ref rings[i];
                if(e.age>=e.life)continue;
                Ripple(ref e,e.age/e.life);e.age+=dt;
            }
            Fly(sparks,dt,false);Fly(fragments,dt,true);
            light.Flush();metal.Flush();
        }
        public void Reset()
        {
            if(disposed)return;
            Array.Clear(traces,0,Rails);Array.Clear(rings,0,Waves);
            Array.Clear(sparks,0,Sparks);Array.Clear(fragments,0,Shards);
            rail=spark=shard=ring=0;
            light.Flush();metal.Flush();
        }
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            light.Dispose();metal.Dispose();
        }
    }
}
