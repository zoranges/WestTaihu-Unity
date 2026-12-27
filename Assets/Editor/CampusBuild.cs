using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace WestTaihu.Editor
{
    public static class CampusBuild
    {
        const string SceneFile="Assets/Scenes/WestTaihu.unity";
        const string Folder="Assets/Settings/";
        const string Input="Assets/Campus/";
        static string ReadString(BinaryReader r)=>Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
        static Vector3 Vec(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        static T Load<T>(string file) where T:UnityEngine.Object
        {
            var asset=AssetDatabase.LoadAssetAtPath<T>(file);
            if(!asset)throw new FileNotFoundException(file);
            return asset;
        }
        static T Persist<T>(T value,string name) where T:UnityEngine.Object
        {
            string path=Folder+name;
            value.name=Path.GetFileNameWithoutExtension(name);
            var existing=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!existing){AssetDatabase.CreateAsset(value,path);return value;}
            EditorUtility.CopySerialized(value,existing);EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(value);
            return existing;
        }
        static Texture2D Texture(string name)
        {
            string path=Input+name+".png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture=name!="Grain";importer.mipmapEnabled=true;importer.isReadable=false;
            importer.alphaIsTransparency=name=="Rooftops"||name=="Canopy"||name=="Details"||name=="Forecourt";
            importer.wrapMode=name=="sky"||name=="Grain"?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
            importer.maxTextureSize=name=="walls"||name=="terrain"?4096:2048;
            importer.npotScale=TextureImporterNPOTScale.None;
            importer.anisoLevel=name=="Grain"||name=="plaza"||name=="Details"?4:2;
            var android=importer.GetPlatformTextureSettings("Android");
            android.overridden=true;android.maxTextureSize=importer.maxTextureSize;
            android.format=name=="Grain"?TextureImporterFormat.RGBA32:importer.alphaIsTransparency?TextureImporterFormat.ETC2_RGBA8:TextureImporterFormat.ETC2_RGB4;
            importer.SetPlatformTextureSettings(android);
            if(AssetDatabase.WriteImportSettingsIfDirty(path))AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            return Load<Texture2D>(path);
        }
        static void Pipeline()
        {
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Folder+"Mobile.asset");
            if(!pipeline){
                var renderer=Persist(ScriptableObject.CreateInstance<UniversalRendererData>(),"Forward.asset");
                pipeline=UniversalRenderPipelineAsset.Create(renderer);

                pipeline=Persist(pipeline,"Mobile.asset");
            }
            pipeline.supportsHDR=false;pipeline.msaaSampleCount=2;
            pipeline.renderScale=1;pipeline.upscalingFilter=UpscalingFilterSelection.Linear;
            pipeline.shadowDistance=39;pipeline.shadowCascadeCount=2;
            pipeline.cascade2Split=.27f;
            pipeline.mainLightShadowmapResolution=1024;
            var options=new SerializedObject(pipeline);
            options.FindProperty("m_SoftShadowsSupported").boolValue=true;
            options.FindProperty("m_AdditionalLightsRenderingMode").intValue=(int)LightRenderingMode.Disabled;
            options.FindProperty("m_SoftShadowQuality").intValue=(int)SoftShadowQuality.Low;
            options.ApplyModifiedPropertiesWithoutUndo();
            pipeline.shadowDepthBias=.52f;pipeline.shadowNormalBias=.34f;
            EditorUtility.SetDirty(pipeline);
            GraphicsSettings.defaultRenderPipeline=pipeline;
            QualitySettings.renderPipeline=pipeline;
            QualitySettings.vSyncCount=0;
            PlayerSettings.colorSpace=ColorSpace.Linear;
            PlayerSettings.companyName="West Taihu";
            PlayerSettings.productName="西太湖·极速漫游";
            PlayerSettings.bundleVersion="0.8.1";
            PlayerSettings.Android.forceInternetPermission=true;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,"com.zoranges.westtaihu");
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft=true;
            PlayerSettings.allowedAutorotateToLandscapeRight=true;
            PlayerSettings.allowedAutorotateToPortrait=false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
            PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion=(AndroidSdkVersions)36;
            PlayerSettings.Android.bundleVersionCode=9;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android,Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.Android.targetArchitectures=AndroidArchitecture.ARM64|AndroidArchitecture.X86_64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,new[]{GraphicsDeviceType.OpenGLES3});
        }

        [Serializable] sealed class Visitor
        {
            public float x=0,y=0,z=0,yaw=0,scale=1;
            public int look=0;
            public Vector3[] path=null;
        }
        [Serializable] sealed class Joint
        {
            public string name="";
            public Vector3 position=Vector3.zero,scale=Vector3.one;
            public Quaternion rotation=Quaternion.identity;
        }
        [Serializable] sealed class Population { public Visitor[] people=null; public Joint[] bind=null; }
        static MeshRenderer Place(Transform parent,Mesh mesh,Material material,string label)
        {
            var obj=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(parent,false);
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            return renderer;
        }
        static void Bind(Mesh mesh,Vector2[] ownership,Joint[] joints)
        {
            var inverse=new Matrix4x4[joints.Length];
            for(int i=0;i<joints.Length;i++){
                Joint j=joints[i];
                inverse[i]=Matrix4x4.TRS(j.position,j.rotation,j.scale).inverse;
            }
            var weights=new BoneWeight[ownership.Length];
            for(int i=0;i<weights.Length;i++){
                int id=(int)ownership[i].x;
                if(id<0||id>=joints.Length||ownership[i].x!=id)throw new InvalidDataException("Visitor joint");
                weights[i].boneIndex0=id;
                weights[i].weight0=1;
            }
            mesh.bindposes=inverse;mesh.boneWeights=weights;
            mesh.uv=null;
        }
        static SkinnedMeshRenderer Outfit(Transform parent,Transform[] joints,Mesh mesh,Material material,string name)
        {
            var obj=new GameObject(name,typeof(SkinnedMeshRenderer));
            obj.transform.SetParent(parent,false);
            var renderer=obj.GetComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh=mesh;
            renderer.bones=joints;
            renderer.rootBone=parent;
            renderer.sharedMaterial=material;
            renderer.quality=SkinQuality.Bone1;
            renderer.localBounds=new Bounds(new Vector3(0,.95f,0),new Vector3(1.5f,2.2f,1.95f));
            renderer.skinnedMotionVectors=false;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            return renderer;
        }
        static void PlaceVisitors(CampusGame game,Population population,Transform scenery,Dictionary<string,Mesh> templates,Material surface)
        {
            var crowd=new GameObject("校园行人").transform;
            crowd.SetParent(scenery,false);
            game.visitors=new CampusVisitor[population.people.Length];
            int index=0,walking=0;
            foreach(var person in population.people){
                var body=new GameObject("Student "+(index+1)).transform;
                body.SetParent(crowd,false);
                body.SetPositionAndRotation(CampusGame.World(person.x,person.y,person.z),Quaternion.Euler(0,person.yaw,0));
                body.localScale=Vector3.one*person.scale;
                var joints=new Transform[population.bind.Length];
                for(int i=0;i<joints.Length;i++){
                    var j=population.bind[i];
                    if(j.name!=game.joints[i].name)throw new InvalidDataException("Skeleton order");
                    var t=joints[i]=new GameObject(j.name).transform;
                    t.SetParent(body,false);
                    t.SetLocalPositionAndRotation(j.position,j.rotation);
                    t.localScale=j.scale;
                }
                var path=person.path??Array.Empty<Vector3>();
                for(int i=0;i<path.Length;i++)path[i].z=-path[i].z;
                if(path.Length>1)walking++;
                game.visitors[index++]=new CampusVisitor{body=body,joints=joints,lane=path};
                string nearName="Visitor close "+person.look,farName="Visitor distant "+person.look;
                var near=Outfit(body,joints,templates[nearName],surface,nearName);
                var far=Outfit(body,joints,templates[farName],surface,farName);
                var lod=body.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.10f,new Renderer[]{near}),new LOD(.0125f,new Renderer[]{far})});
                lod.localReferencePoint=new Vector3(0,.9f,0);lod.size=1.82f;
            }
            Debug.Log("WestTaihu animated "+index+" students using "+templates.Count+" mesh templates, paths "+walking);
        }

        static void ReadMeshes(CampusGame game,Material surface,Material glazing)
        {
            // Alpha discard, foliage lighting and garment skinning only belong to
            // their own renderers. Keep the common opaque shader free of them.
            Material Variant(string label,string keyword,bool alphaTest=false){
                var copy=new Material(surface);
                copy.EnableKeyword(keyword);
                if(alphaTest)copy.renderQueue=(int)RenderQueue.AlphaTest;
                return Persist(copy,label+".mat");
            }
            var actorSurface=Variant("Student","CAMPUS_ACTOR");
            var leaves=Variant("Canopy","CAMPUS_TREE",true);
            var signs=Variant("Cutouts","CAMPUS_MASKED",true);
            var population=JsonUtility.FromJson<Population>(File.ReadAllText("Sources/visitors.json"));
            var meshes=new List<Transform>();
            var templates=new Dictionary<string,Mesh>();
            var scenery=game.scenery=new GameObject("西太湖校区");
            var avatar=game.actor=new GameObject("学生").transform;
            using(var file=File.OpenRead("Sources/campus.bin.gz"))
            using(var r=new BinaryReader(new GZipStream(file,CompressionMode.Decompress))){
                if(ReadString(r)!="WTU1")throw new InvalidDataException("Campus mesh version");
                int count=r.ReadInt32();
                for(int i=0;i<count;i++){
                    string name=ReadString(r);
                    int bone=r.ReadInt32(),n=r.ReadInt32(),len=r.ReadInt32();
                    bool cutout=false,tree=false;
                    var v=new Vector3[n];var normal=new Vector3[n];
                    var uv=new Vector2[n];var type=new Vector2[n];var rgb=new Color32[n];
                    for(int j=0;j<n;j++){
                        v[j]=Vec(r);normal[j]=Vec(r);
                        uv[j]=new Vector2(r.ReadSingle(),r.ReadSingle());
                        type[j].x=r.ReadSingle();
                        rgb[j]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
                        tree|=rgb[j].a==23;
                        cutout|=rgb[j].a==22||rgb[j].a==25;
                    }
                    var ix=new int[len];
                    for(int j=0;j<len;j++)ix[j]=r.ReadInt32();
                    // CopySerialized can retain an old skinned vertex stream while
                    // applying new indices. Rebuild the existing asset in place
                    // so its GUID and all references to the shared outfit survive.
                    string meshName="Mesh"+i.ToString("000");
                    string meshPath=Folder+meshName+".asset";
                    var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    bool create=mesh==null;
                    if(create)mesh=new Mesh{name=meshName};
                    else{
                        mesh.Clear(false);
                        mesh.bindposes=Array.Empty<Matrix4x4>();
                    }
                    mesh.indexFormat=n>65535?IndexFormat.UInt32:IndexFormat.UInt16;
                    // Only the hero uses articulated cloth. Positive slots are
                    // above a hinge, negative slots below. Leave the crowd
                    // and scenery at zero and preserve all material IDs in X.
                    int bend=bone switch {7=>1,6=>-1,11=>2,10=>-2,15=>3,14=>-3,18=>4,17=>-4,12=>-5,_=>0};
                    if(bend!=0)for(int j=0;j<n;j++)type[j].y=bend;
                    mesh.vertices=v;mesh.normals=normal;mesh.uv=uv;mesh.uv2=type;mesh.colors32=rgb;mesh.triangles=ix;
                    if(name.StartsWith("Visitor "))Bind(mesh,uv,population.bind);
                    mesh.RecalculateBounds();
                    if(mesh.vertexCount!=n||mesh.GetIndexCount(0)!=(uint)len||
                       (name.StartsWith("Visitor ")&&mesh.boneWeights.Length!=n))
                        throw new InvalidDataException("Incomplete mesh "+name);
                    if(create)AssetDatabase.CreateAsset(mesh,meshPath);
                    else EditorUtility.SetDirty(mesh);
                    if(name=="Portrait Eyes"){game.portraitEyes=mesh;continue;}
                    if(name=="Portrait Head"){game.portraitHead=mesh;continue;}
                    if(name=="Scale figures")continue;
                    if(name.StartsWith("Visitor ")){templates.Add(name,mesh);continue;}
                    bool pane=name.StartsWith("Boya rail");
                    if(tree&&Array.Exists(rgb,vertex=>vertex.a!=23))throw new InvalidDataException("Mixed foliage "+name);
                    Material draw=bone>=0?actorSurface:tree?leaves:cutout?signs:pane?glazing:surface;
                    var renderer=Place(bone<0?scenery.transform:avatar,mesh,draw,name);
                    // All illumination here comes from the sun and the shader's sky.
                    renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    renderer.lightProbeUsage=LightProbeUsage.Off;
                    var obj=renderer.gameObject;
                    // Detail props have small silhouettes at long range. Ground,
                    // paths, building shells and the skyline keep the far plane.
                    if(tree||name.StartsWith("Boya entrance")||name.StartsWith("Boya rail")||
                       name=="Graduates"||name.StartsWith("Gehu -")||name=="Academic buildings | details")
                        obj.layer=28;
                    if(pane||name.EndsWith(" - turf")||name.EndsWith(" - clover"))
                        renderer.shadowCastingMode=ShadowCastingMode.Off;
                    if(bone>=0){
                        if(bone!=meshes.Count)throw new InvalidDataException("Rig order");
                        meshes.Add(obj.transform);
                    }else if(bone<-1){
                        // The source encodes distance from the near edge. LODGroup
                        // works with the angular size of the whole bounds instead.
                        var lod=obj.AddComponent<LODGroup>();
                        float size=Mathf.Max(mesh.bounds.size.x,mesh.bounds.size.y,mesh.bounds.size.z);
                        float threshold=Mathf.Clamp(.90f*size/(-1-bone+size*.5f),.003f,.65f);
                        lod.SetLODs(new[]{new LOD(threshold,new Renderer[]{renderer})});
                        lod.RecalculateBounds();
                    }else if(name.StartsWith("Canopy ")||name.StartsWith("Boya entrance")||name.StartsWith("Gehu -")||name=="Graduates"){
                        var lod=obj.AddComponent<LODGroup>();
                        lod.SetLODs(new[]{new LOD(name.StartsWith("Canopy ")?.16f:.025f,new Renderer[]{obj.GetComponent<MeshRenderer>()})});
                        lod.RecalculateBounds();
                    }
                }
                if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Mesh trailer");
                Debug.Log("WestTaihu loaded "+count+" meshes and "+meshes.Count+" joints");
            }
            if(!game.portraitHead||!game.portraitEyes)throw new InvalidDataException("Missing portrait");
            game.joints=meshes.ToArray();
            PlaceVisitors(game,population,scenery.transform,templates,actorSurface);
            avatar.position=CampusGame.World(384,.319,698);
            new StudentMotion(game.joints,game.motion.bytes).Apply(0,0,0);
        }
        [MenuItem("West Taihu/Rebuild campus scene")]
        public static void Prepare()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Directory.CreateDirectory(Folder);Directory.CreateDirectory("Assets/Scenes");AssetDatabase.Refresh();
            Pipeline();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var material=new Material(Load<Shader>("Assets/Shaders/Campus.shader"));
            material.SetTexture("_Walls",Texture("walls"));material.SetTexture("_Terrain",Texture("terrain"));
            material.SetTexture("_Plaza",Texture("plaza"));material.SetTexture("_Doors",Texture("Doors"));
            material.SetTexture("_Rooftops",Texture("Rooftops"));material.SetTexture("_Canopy",Texture("Canopy"));
            var panorama=Texture("sky");
            material.SetTexture("_Details",Texture("Details"));material.SetTexture("_Grain",Texture("Grain"));
            material.SetTexture("_Environment",panorama);
            material.SetTexture("_Forecourt",Texture("Forecourt"));
            material=Persist(material,"Campus.mat");
            var glass=new Material(material);
            glass.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);
            glass.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
            glass.SetInt("_ZWrite",0);
            glass.renderQueue=(int)RenderQueue.Transparent;
            glass.SetOverrideTag("RenderType","Transparent");
            glass=Persist(glass,"Glazing.mat");
            var sky=new Material(Load<Shader>("Assets/Shaders/Sky.shader"));
            sky.SetTexture("_Sky",panorama);RenderSettings.skybox=Persist(sky,"Sky.mat");
            var game=new GameObject("West Taihu").AddComponent<CampusGame>();
            game.mapTexture=Texture("Locator");
            game.combatShader=Load<Shader>("Assets/Shaders/Arena.shader");
            game.grain=material.GetTexture("_Grain") as Texture2D;
            game.mapShader=Load<Shader>("Assets/Shaders/Locator.shader");
            game.places=Load<TextAsset>(Input+"places.json");game.terrain=Load<TextAsset>(Input+"terrain.bytes");
            game.motion=Load<TextAsset>(Input+"motion.bytes");game.typeface=Load<Font>(Input+"CampusUI.ttf");
            var light=new GameObject("午后日光").AddComponent<Light>();
            light.type=LightType.Directional;light.intensity=1.27f;light.color=new Color(1,.891f,.758f);
            light.shadows=LightShadows.Soft;light.shadowStrength=.88f;
            light.transform.rotation=Quaternion.Euler(32,56,0);RenderSettings.sun=light;
            var cam=game.view=new GameObject("Main Camera",typeof(AudioListener)).AddComponent<Camera>();
            cam.tag="MainCamera";cam.clearFlags=CameraClearFlags.Skybox;cam.fieldOfView=58;
            cam.nearClipPlane=.06f;cam.farClipPlane=1050;cam.allowHDR=false;
            cam.transform.SetPositionAndRotation(new Vector3(384,2.7f,-702.5f),Quaternion.Euler(12,0,0));
            cam.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            ReadMeshes(game,material,glass);
            if(!EditorSceneManager.SaveScene(scene,SceneFile))throw new IOException("Save scene");
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(SceneFile,true)};
            AssetDatabase.SaveAssets();
            Debug.Log("WESTTAIHU_SCENE_OK");
        }
        public static void RebuildAndroid(){Prepare();Android();}
        [MenuItem("West Taihu/Build Android APK")]
        public static void Android()
        {
            if(!File.Exists(SceneFile))Prepare();
            Pipeline();EditorUserBuildSettings.buildAppBundle=false;
            Build(BuildTarget.Android,"Builds/WestTaihu.apk");
        }
        public static void Desktop()
        {
            if(!File.Exists(SceneFile))Prepare();
            Build(BuildTarget.StandaloneWindows64,"Builds/Windows/WestTaihu.exe");
        }
        static void Build(BuildTarget target,string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report=BuildPipeline.BuildPlayer(new[]{SceneFile},path,target,BuildOptions.None);
            if(report.summary.result!=BuildResult.Succeeded)throw new Exception(target+" failed: "+report.summary.totalErrors);
            Debug.Log("WESTTAIHU_BUILD_OK "+path+" "+report.summary.totalSize);
        }
    }
}
