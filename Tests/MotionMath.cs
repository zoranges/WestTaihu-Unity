// Standalone test doubles. No Unity native calls, scene, renderer or physics.
// System.Numerics implements the quaternion operations used by StudentMotion.
using System;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;

namespace UnityEngine
{
    public class Transform
    {
        public Vector3 p,localScale;
        public Quaternion q;
        public void SetLocalPositionAndRotation(Vector3 position,Quaternion rotation){p=position;q=rotation;}
    }
    public struct Vector3
    {
        public float x,y,z;
        public Vector3(float x,float y,float z){this.x=x;this.y=y;this.z=z;}
        public static Vector3 up=>new Vector3(0,1,0);
        public static Vector3 down=>new Vector3(0,-1,0);
        public static Vector3 forward=>new Vector3(0,0,1);
        public V value=>new V(x,y,z);
        public static Vector3 From(V a)=>new Vector3(a.X,a.Y,a.Z);
        public float sqrMagnitude=>value.LengthSquared();
        public float magnitude=>value.Length();
        public Vector3 normalized=>magnitude>1e-5f?this/magnitude:default;
        public static Vector3 Lerp(Vector3 a,Vector3 b,float t)=>From(V.Lerp(a.value,b.value,Mathf.Clamp01(t)));
        public static Vector3 ProjectOnPlane(Vector3 a,Vector3 n)=>a-n*(V.Dot(a.value,n.value)/n.sqrMagnitude);
        public static Vector3 operator +(Vector3 a,Vector3 b)=>From(a.value+b.value);
        public static Vector3 operator -(Vector3 a,Vector3 b)=>From(a.value-b.value);
        public static Vector3 operator *(Vector3 a,float b)=>From(a.value*b);
        public static Vector3 operator /(Vector3 a,float b)=>From(a.value/b);
    }
    public struct Quaternion
    {
        public Q value;
        public Quaternion(float x,float y,float z,float w){value=new Q(x,y,z,w);}
        static Quaternion From(Q q)=>new Quaternion{value=q};
        public static Quaternion AngleAxis(float degrees,Vector3 axis)=>From(Q.CreateFromAxisAngle(axis.normalized.value,degrees*(float)Math.PI/180));
        public static Quaternion Slerp(Quaternion a,Quaternion b,float t)=>From(Q.Slerp(a.value,b.value,Mathf.Clamp01(t)));
        public static Quaternion Inverse(Quaternion a)=>From(Q.Inverse(a.value));
        public static Quaternion FromToRotation(Vector3 a,Vector3 b){
            var x=a.normalized.value;var y=b.normalized.value;
            var r=new Q(V.Cross(x,y),1+V.Dot(x,y));
            if(r.LengthSquared()<1e-10f)throw new Exception("Indeterminate leg rotation");
            return From(Q.Normalize(r));
        }
        public static Quaternion operator *(Quaternion a,Quaternion b)=>From(a.value*b.value);
        public static Vector3 operator *(Quaternion a,Vector3 b)=>Vector3.From(V.Transform(b.value,a.value));
    }
    public static class Mathf
    {
        public static float Clamp(float x,float l,float r)=>Math.Min(r,Math.Max(l,x));
        public static float Clamp01(float x)=>Clamp(x,0,1);
        public static float Max(float x,float y)=>Math.Max(x,y);
        public static float Abs(float x)=>Math.Abs(x);
        public static float Cos(float x)=>(float)Math.Cos(x);
        public static float Sqrt(float x)=>(float)Math.Sqrt(x);
        public static float Exp(float x)=>(float)Math.Exp(x);
        public static int FloorToInt(float x)=>(int)Math.Floor(x);
        public static float Repeat(float x,float l)=>Clamp(x-FloorToInt(x/l)*l,0,l);
        public static float Lerp(float x,float y,float t)=>x+(y-x)*Clamp01(t);
        public static float InverseLerp(float x,float y,float v)=>Clamp01((v-x)/(y-x));
        public static float SmoothStep(float x,float y,float t){t=Clamp01(t);return Lerp(x,y,t*t*(3-2*t));}
    }
}
