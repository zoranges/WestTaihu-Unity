# Run with pwsh -NoProfile -File Tests/CombatRigTest.ps1. The production rig,
# locomotion and mesh builder run in memory against small Unity test doubles.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$motionPath = Join-Path $root 'Assets/Campus/motion.bytes'

# Reuse the movement tests' System.Numerics implementation. Only the test
# doubles are made partial so we can supply the additional Unity APIs below.
$math = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'MotionMath.cs') -Raw
$math = $math -replace '(?m)^([ \t]*public (?:static )?)(class|struct) ', '$1partial $2 '
$doubles = @'
using System;
using System.Collections.Generic;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;

namespace UnityEngine.Rendering
{
    public enum LightProbeUsage { Off }
    public enum ReflectionProbeUsage { Off }
    public enum ShadowCastingMode { Off }
    public enum IndexFormat { UInt16, UInt32 }
}

namespace UnityEngine
{
    using Rendering;

    public partial class Transform
    {
        public readonly List<Transform> children=new List<Transform>();
        public GameObject gameObject;
        Transform parent;
        public Transform(){q=Quaternion.identity;localScale=new Vector3(1,1,1);}
        public Vector3 localPosition {get=>p;set=>p=value;}
        public Quaternion localRotation {get=>q;set=>q=value;}
        public void SetParent(Transform next,bool keepWorld)
        {
            if(keepWorld)throw new NotSupportedException("Only local parenting is supported");
            parent?.children.Remove(this);
            parent=next;
            parent?.children.Add(this);
        }
        public Vector3 TransformPoint(Vector3 point)
        {
            var result=p+q*Vector3.Scale(localScale,point);
            return parent==null?result:parent.TransformPoint(result);
        }
    }
    public partial struct Vector3
    {
        public void Normalize(){this=normalized;}
        public static Vector3 Scale(Vector3 a,Vector3 b)=>From(a.value*b.value);
        public static Vector3 Cross(Vector3 a,Vector3 b)=>From(V.Cross(a.value,b.value));
        public static Vector3 right=>new Vector3(1,0,0);
        public static Vector3 operator -(Vector3 a)=>From(-a.value);
    }
    public partial struct Quaternion
    {
        public float x=>value.X;
        public float y=>value.Y;
        public float z=>value.Z;
        public float w=>value.W;
        public static Quaternion identity=>From(Q.Identity);
        public static Quaternion Euler(float x,float y,float z)
            =>From(Q.CreateFromYawPitchRoll(y/Mathf.Rad2Deg,x/Mathf.Rad2Deg,z/Mathf.Rad2Deg));
        public static Quaternion LookRotation(Vector3 forward,Vector3 up)
        {
            var f=forward.normalized.value;
            var r=V.Normalize(V.Cross(up.value,f));
            var u=V.Cross(f,r);
            return From(Q.CreateFromRotationMatrix(new System.Numerics.Matrix4x4(
                r.X,r.Y,r.Z,0, u.X,u.Y,u.Z,0, f.X,f.Y,f.Z,0, 0,0,0,1)));
        }
    }
    public static partial class Mathf
    {
        public const float PI=(float)Math.PI,Rad2Deg=180f/PI;
        public static float Sin(float f)=>(float)Math.Sin(f);
    }

    // Rendering is replaced at the mesh upload boundary. ArenaMesh.Build
    // executes in full, including its hierarchy and attachment code.
    public class GameObject
    {
        public int layer;
        public readonly string name;
        public bool activeSelf=true;
        public readonly Transform transform=new Transform();
        readonly Dictionary<Type,object> components=new Dictionary<Type,object>();
        public GameObject(string name,params Type[] types)
        {
            this.name=name;
            transform.gameObject=this;
            foreach(var type in types)components[type]=Activator.CreateInstance(type);
        }
        public void SetActive(bool active)=>activeSelf=active;
        public T GetComponent<T>()=>(T)components[typeof(T)];
    }
    public struct Color32 { public Color32(byte r,byte g,byte b,byte a){} }
    public class Material
    {
        public float glow;
        public float GetFloat(string key)=>key=="_Glow"?glow:0;
    }
    public class MeshFilter { public Mesh sharedMesh; }
    public class MeshRenderer
    {
        public Material sharedMaterial;
        public LightProbeUsage lightProbeUsage;
        public ReflectionProbeUsage reflectionProbeUsage;
        public ShadowCastingMode shadowCastingMode;
    }
    public class Mesh
    {
        public string name;
        public IndexFormat indexFormat;
        List<Vector3> positions,normals;
        List<int> indices;
        int colors;
        public void SetVertices(List<Vector3> values)=>positions=values;
        public void SetNormals(List<Vector3> values)=>normals=values;
        public void SetColors(List<Color32> values)=>colors=values.Count;
        public void SetTriangles(List<int> values,int group,bool bounds)=>indices=values;
        public void UploadMeshData(bool release)
        {
            int n=positions.Count;
            if(n==0||colors!=n||normals.Count!=n||indices.Count==0||indices.Count%3!=0)
                throw new InvalidOperationException($"{name}: inconsistent mesh buffers");
            for(int i=0;i<n;i++)
                if(!(Math.Abs(normals[i].magnitude-1)<.01f))
                    throw new InvalidOperationException($"{name}: invalid normal {i}");
            for(int i=0;i<indices.Count;i+=3){
                var a=positions[indices[i]];
                var b=positions[indices[i+1]];
                var c=positions[indices[i+2]];
                if(!(Vector3.Cross(b-a,c-a).magnitude>1e-8f))
                    throw new InvalidOperationException($"{name}: invalid triangle {i/3}");
            }
        }
    }
}
'@

$tests = @'
using System;
using System.Linq;
using UnityEngine;
using WestTaihu;
using Q=System.Numerics.Quaternion;

public sealed class RigChecks
{
    const float Dt=1f/60,Unit=.00981f;
    const int Head=1,LeftHand=5,Left=7,RightHand=9,Right=11,Chest=12;
    static readonly int[] Shoulders={Left,Right};
    enum Pose { Walk, Sprint, Jump, Shoot, Reload, Switch, Aim }
    enum Action { Aim, Fire, RunToFire, Sprint, Reload, Jump, CancelReload }
    readonly Transform[] joints=Enumerable.Range(0,20).Select(_=>new Transform()).ToArray();
    readonly StudentMotion motion;
    readonly CombatRig rig;
    readonly Transform mount;

    public RigChecks(byte[] samples)
    {
        var actor=new GameObject("Student").transform;
        actor.localRotation=Quaternion.Euler(0,67,0);
        motion=new StudentMotion(joints,samples);
        rig=new CombatRig(actor,joints,new Material(),new Material{glow=1});
        mount=actor.children.Single();
        if(mount.gameObject.activeSelf||mount.children.Count!=2)
            throw new InvalidOperationException("Expected two holstered weapons");
    }
    void Reset()
    {
        motion.Reset();
        rig.SetActive(false);
        rig.SetActive(true);
    }
    static float Angle(Q a,Q b)
        =>2*Mathf.Rad2Deg*(float)Math.Acos(Math.Min(1,Math.Abs(Q.Dot(a,b))));
    void CheckSegment(int start,float length)
    {
        var joint=joints[start];
        var end=joint.p+joint.q*(Vector3.down*(length*Unit));
        if(!((end-joints[start-1].p).magnitude<.0001f))
            throw new InvalidOperationException($"Detached joint {start-1}");
    }

    // The two wrist targets are measured independently in the visible
    // weapon's local frame. Do not constrain the support hand during reload.
    public void CheckPoses()
    {
        var before=new Vector3[joints.Length];
        int samples=0;
        float drift=0;
        foreach(float pitch in new float[]{-65,-40,-15,0,13,30,52,70})
        foreach(Pose pose in Enum.GetValues(typeof(Pose)))
        for(int weapon=0;weapon<2;weapon++){
            Reset();
            float speed=pose==Pose.Sprint?5.2f:pose==Pose.Walk||pose==Pose.Jump?2:0;
            for(int i=0;i<120;i++){
                float u=(i+1f)/120;
                float jump=pose==Pose.Jump?u:0;
                float kick=pose==Pose.Shoot?1f-i%11/10f:0;
                float reload=pose==Pose.Reload?u:0;
                float swap=pose==Pose.Switch?u:0;
                int gun=swap>=.5f?1-weapon:weapon;
                motion.ApplyCombat(Dt,Vector3.forward*speed,jump);
                for(int j=13;j<joints.Length;j++)before[j]=joints[j].p;
                rig.Apply(Dt,gun,pose==Pose.Aim?1:0,pitch,speed,jump,kick,reload,swap,pose==Pose.Sprint);
                for(int j=0;j<joints.Length;j++){
                    var t=joints[j];
                    if(!(t.p.magnitude<3&&Math.Abs(t.q.value.LengthSquared()-1)<.001f))
                        throw new InvalidOperationException($"{pose}: invalid joint {j}, frame {i}");
                    if(j>=13&&(t.p-before[j]).magnitude>.00001f)
                        throw new InvalidOperationException($"{pose}: moved lower body joint {j}");
                }
                foreach(int shoulder in Shoulders){
                    CheckSegment(shoulder,30.9f);
                    CheckSegment(shoulder-1,25.88f);
                    CheckSegment(shoulder-2,7.1f);
                }
                var frame=mount.children[gun];
                if(!mount.gameObject.activeSelf||!frame.gameObject.activeSelf||mount.children[1-gun].gameObject.activeSelf)
                    throw new InvalidOperationException($"{pose}: incorrect active weapon at frame {i}");
                var muzzle=frame.TransformPoint(Vector3.forward*(gun==0?.567f:.494f));
                if(!((muzzle-rig.Muzzle).magnitude<.0001f&&muzzle.magnitude<3&&muzzle.magnitude>.35f))
                    throw new InvalidOperationException($"{pose}: invalid muzzle at frame {i}");
                float Error(Vector3 grip,int hand)=>(frame.p+frame.q*grip-joints[hand].p).magnitude;
                drift=Math.Max(drift,Error(new Vector3(.028f,-.096f,-.093f),RightHand));
                if(reload==0)
                    drift=Math.Max(drift,Error(new Vector3(-.029f,gun==1?-.091f:-.088f,gun==1?.133f:.147f),LeftHand));
                if(!(drift<.0001f))
                    throw new InvalidOperationException($"{pose}: grip drift {drift*1000:F3} mm, weapon {gun}, pitch {pitch}, frame {i}");
                samples++;
            }
        }
        Console.WriteLine($"Combat poses passed: {samples} samples, maximum grip drift {drift*1000:F4} mm");
    }

    // Warm up for one second before each action, then measure two seconds
    // of frame-to-frame changes at 60 Hz, including interrupted reloads.
    public void CheckTransitions()
    {
        var previous=new Q[joints.Length];
        int cases=0;
        float maxTravel=0,maxShoulder=0;
        foreach(Action action in Enum.GetValues(typeof(Action)))
        foreach(float pitch in new float[]{-56,-35,-10,0,19,33,47})
        for(int weapon=0;weapon<2;weapon++){
            Reset();
            Vector3 lastTip=default;
            float aim=0;
            for(int i=0;i<180;i++){
                float time=(i-60)*Dt;
                bool sprint=action==Action.RunToFire&&time<0||action==Action.Sprint&&time>0||action==Action.Jump;
                bool aiming=(action==Action.Aim||action==Action.RunToFire)&&time>=0||action==Action.Fire||action==Action.Reload;
                aim=Mathf.Clamp01(aim+(aiming?1:-1)*Dt*5.8f);
                float speed=action==Action.RunToFire?Mathf.Clamp(5.55f-27*time,2.2f,5.55f):
                    action==Action.Sprint?Mathf.Clamp(time*27,0,5.55f):action==Action.Jump?5.55f:0;
                float kick=(action==Action.Fire||action==Action.RunToFire)&&time>=0?
                    Mathf.Clamp01(1-time/(weapon==0?.105f:.25f)):0;
                float reload=action==Action.Reload||action==Action.CancelReload?time/(weapon==0?1.42f:1.92f):0;
                float swap=action==Action.CancelReload?(time-.68f)/.54f:0;
                int gun=swap>=.5f?1-weapon:weapon;
                if(swap>0||reload>=1)reload=0;
                if(swap>=1)swap=0;
                float jump=action==Action.Jump&&time>0&&time<.68f?time/.68f:0;
                motion.ApplyCombat(Dt,Vector3.forward*speed,jump);
                rig.Apply(Dt,gun,aim,pitch,speed,jump,kick,Mathf.Clamp01(reload),Mathf.Clamp01(swap),sprint);
                if(i>=60){
                    float Turn(int j)=>Angle(previous[j],joints[j].q.value);
                    float tip=(rig.Muzzle-lastTip).magnitude;
                    float shoulder=Math.Max(Turn(Left),Turn(Right));
                    if(!(tip<.2f&&Turn(Head)<4&&Turn(Chest)<5&&shoulder<20))
                        throw new InvalidOperationException($"{action}, weapon {weapon}, pitch {pitch}, frame {i}: "+
                            $"muzzle {tip*1000:F1} mm, head {Turn(Head):F1}, chest {Turn(Chest):F1}, shoulder {shoulder:F1} degrees");
                    maxTravel=Math.Max(maxTravel,tip);
                    maxShoulder=Math.Max(maxShoulder,shoulder);
                }
                lastTip=rig.Muzzle;
                for(int j=0;j<joints.Length;j++)previous[j]=joints[j].q.value;
            }
            cases++;
        }
        Console.WriteLine($"Combat transitions passed: {cases} cases, peak per frame {maxTravel*1000:F1} mm at muzzle, {maxShoulder:F1} degrees at shoulder");
    }
}
'@

# Separate namespace blocks preserve each source file's own using directives.
# Keep production sources intact, including access modifiers and mesh uploads.
$units = @($math, $doubles, $tests)
foreach ($name in 'StudentMotion.cs', 'CombatRig.cs', 'ArenaMesh.cs') {
    $units += Get-Content -LiteralPath (Join-Path $root "Assets/Scripts/$name") -Raw
}
$blocks = foreach ($unit in $units) { "namespace CombatTests {" + [Environment]::NewLine + $unit + [Environment]::NewLine + "}" }
Add-Type -TypeDefinition ($blocks -join [Environment]::NewLine)
$samples = [System.IO.File]::ReadAllBytes($motionPath)
[CombatTests.RigChecks]::new($samples).CheckPoses()
[CombatTests.RigChecks]::new($samples).CheckTransitions()


