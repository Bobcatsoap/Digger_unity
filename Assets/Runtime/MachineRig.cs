using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using V3=UnityEngine.Vector3;

namespace DiggerPC
{
    public sealed class MachineRig
    {
        public readonly RigConfig Spec;
        public readonly RigMath Kinematics;
        public readonly Transform Base,Upper;
        public readonly Material Metal,HoseMaterial,Gravel;
        readonly Dictionary<string,Transform> nodes=new Dictionary<string,Transform>();
        readonly Dictionary<string,V3> origins=new Dictionary<string,V3>();
        readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
        readonly List<BendHose> hoses=new List<BendHose>();
        readonly Matrix4x4[] tracks;
        readonly Mesh shoe;
        readonly Material[] shoeMaterials;
        readonly bool instanced;
        readonly Transform[] trackRenderers;
        public V3 ToolTarget { get; private set; }
        public RigResult Solve { get; private set; }

        public MachineRig(Transform parent,RigConfig spec,CatGeometry source)
        {
            Spec=spec; Kinematics=spec.ToMath();
            Base=Node("Crawler assembly",parent);Upper=Node("Slew assembly",Base);
            origins.Add("Upper",V3.zero); nodes.Add("Upper",Upper);
            foreach(var p in Spec.pivots)origins[p.name]=RigConfig.Vector(p.point);
            Metal=GetMaterial("machine");
            HoseMaterial=GetMaterial("rubber");
            Gravel=GetMaterial("gravel");
            foreach (var section in source.Sections)
            {
                if (section.name=="Shoe")
                {
                    shoe=section.mesh;
                    shoeMaterials=Array.ConvertAll(section.materials,GetMaterial);
                    continue;
                }
                if (!nodes.TryGetValue(section.name,out var part))
                {
                    part=Node(section.name,section.name=="Base"?Base:Upper);
                    part.localPosition=origins[section.name];
                    nodes.Add(section.name,part);
                }
                AddMesh(part.gameObject,section.mesh,Array.ConvertAll(section.materials,GetMaterial),section.name);
            }
            if(shoe==null || Spec.shoeCount!=49 || Spec.track?.Length<300 || Spec.cylinders.Length!=4 || Spec.hoses.Length<10)
                throw new InvalidOperationException("CAT 320 runtime asset is incomplete");
            tracks=new Matrix4x4[Spec.shoeCount*2];
            instanced=SystemInfo.supportsInstancing;
            if (!instanced)
            {
                trackRenderers=new Transform[tracks.Length];
                var shoeProps=new MaterialPropertyBlock();
                for(int i=0;i<tracks.Length;i++)
                {
                    trackRenderers[i]=Node("Shoe "+(i+1).ToString("D2"),Base);
                    var renderer=AddMesh(trackRenderers[i].gameObject,shoe,shoeMaterials,"Shoe");
                    shoeProps.SetFloat("_ShoeSeed",i+1);
                    renderer.SetPropertyBlock(shoeProps);
                }
            }

            foreach(var jack in Spec.cylinders)
            {
                Transform rod=nodes[jack.rod];
                var axis=(RigConfig.Vector(jack.b)-RigConfig.Vector(jack.a)).normalized;
                // The constant-length chrome shaft slides into the tube instead of stretching.
                float length=jack.label=="Crowd"?1.848f:jack.label=="Tool"?1.368f:1.522f;
                var shaft=Node("Sliding chrome shaft",rod);
                AddMesh(shaft.gameObject,Tube.Straight(-axis*length,-axis*.042f,jack.radius,22,
                    new Color32(206,217,224,0),.186f,.80f),new[]{Metal},"Rod shaft");
            }
            foreach(var h in Spec.hoses)
            {
                var node=Node(h.name,Upper);
                var tube=new BendHose(h,nodes[h.parentA],nodes[h.parentB],origins[h.parentA],origins[h.parentB],Upper);
                AddMesh(node.gameObject,tube.Geometry,new[]{HoseMaterial},h.name);
                hoses.Add(tube);
            }
        }

        public void Place(DrivePose drive,JointPose pose,float slew,bool redrawHoses=true)
        {
            Base.SetLocalPositionAndRotation(RigConfig.Vector(drive.Position),Quaternion.Euler(0,drive.Heading,0));
            Upper.localRotation=Quaternion.Euler(0,slew,0);
            Solve=Kinematics.Solve(pose);
            Put("Boom",Kinematics.A,pose.Boom);
            Put("Stick",Solve.B,pose.Boom+pose.Stick);
            Put("Bucket",Solve.D,pose.Pitch);
            Put("Rocker",Solve.J,Solve.Rocker);
            Put("Link",Solve.E,Solve.Link);
            foreach(var jack in Spec.cylinders)
            {
                var a=FromOriginal(jack.parentA,RigConfig.Vector(jack.a));
                var b=FromOriginal(jack.parentB,RigConfig.Vector(jack.b));
                var rest=RigConfig.Vector(jack.b)-RigConfig.Vector(jack.a);
                var q=b-a;
                float pitch=(Mathf.Atan2(q.y,q.z)-Mathf.Atan2(rest.y,rest.z))*Mathf.Rad2Deg;
                nodes[jack.barrel].SetLocalPositionAndRotation(a,Pitch(pitch));
                nodes[jack.rod].SetLocalPositionAndRotation(b,Pitch(pitch));
            }
            if(redrawHoses)foreach(var hose in hoses)hose.Update();
            ToolTarget=nodes["Bucket"].TransformPoint(new V3(0,-.69f,.23f));
            UpdateTracks(drive.LeftDistance,drive.RightDistance);
        }

        V3 FromOriginal(string node,V3 x) => Upper.InverseTransformPoint(nodes[node].TransformPoint(x-origins[node]));
        void Put(string key,P p,float angle) => nodes[key].SetLocalPositionAndRotation(RigConfig.Vector(p),Pitch(angle));
        static Quaternion Pitch(float a) => Quaternion.AngleAxis(-a,V3.right);
        public (V3,Quaternion) DriverView(float yaw,float pitch) =>
            (Upper.TransformPoint(RigConfig.Vector(Spec.eye)),Upper.rotation*Quaternion.Euler(pitch,yaw,0));

        void UpdateTracks(float left,float right)
        {
            var p=Base.localToWorldMatrix;
            for(int k=0;k<2;k++)
            {
                float x=(k==0?-.5f:.5f)*Spec.gauge;
                for(int i=0;i<Spec.shoeCount;i++)
                {
                    float d=Spec.phases[i]-(k==0?left:right);
                    Track(d,x,out var v,out var a);
                    int index=k*Spec.shoeCount+i;
                    if(instanced)tracks[index]=p*Matrix4x4.TRS(v,a,V3.one);
                    else trackRenderers[index].SetLocalPositionAndRotation(v,a);
                }
            }
        }

        void Track(float distance,float x,out V3 pos,out Quaternion rotation)
        {
            var table=Spec.track;float len=table[table.Length-1].distance;
            V3 At(float s)
            {
                float m=RigMath.Wrap(s,len)/len*(table.Length-1);
                int i=Mathf.Min(table.Length-2,Mathf.FloorToInt(m));
                float t=m-i;
                var a=table[i];var b=table[i+1];
                return new V3(x,Mathf.Lerp(a.height,b.height,t),Mathf.Lerp(a.forward,b.forward,t));
            }
            // Follow the chord of a 190 mm track link, not the point tangent.
            V3 a=At(distance-.095f),b=At(distance+.095f);
            pos=(a+b)*.5f;
            V3 v=b-a;
            rotation=Pitch(Mathf.Atan2(v.y,v.z)*Mathf.Rad2Deg);
        }

        public void DrawTracks()
        {
            if(!instanced)return;
            for(int i=0;i<shoe.subMeshCount;i++)
            {
                var rp=new RenderParams(shoeMaterials[i]){worldBounds=new Bounds(Base.position+V3.up*.43f,new V3(6f,1.4f,6f)),
                    layer=Base.gameObject.layer,shadowCastingMode=ShadowCastingMode.On,receiveShadows=true,lightProbeUsage=LightProbeUsage.BlendProbes};
                Graphics.RenderMeshInstanced(rp,shoe,i,tracks);
            }
        }

        public Material GetMaterial(string key)
        {
            if(materials.TryGetValue(key,out var exists))return exists;
            if(key.StartsWith("baked_",StringComparison.Ordinal))
            {
                var path="Cat320/PBR/"+key.Substring(6);
                var albedo=Resources.Load<Texture2D>(path+"_color");
                var normal=Resources.Load<Texture2D>(path+"_normal");
                var surface=Resources.Load<Texture2D>(path+"_surface");
                var fallback=GetMaterial("machine");
                if(!albedo||!normal||!surface)
                {
                    Debug.LogWarning("Incomplete CAT wear atlas: "+path+". Using standard machine material.");
                    materials.Add(key,fallback);
                    return fallback;
                }
                var baked=new Material(fallback){name="CAT baked / "+key.Substring(6)};
                baked.SetTexture("_BakedColor",albedo);
                baked.SetTexture("_BakedNormal",normal);
                baked.SetTexture("_BakedSurface",surface);
                baked.SetFloat("_PbrAtlas",1);
                if(key=="baked_shoe")baked.SetFloat("_TrackShoe",1);
                materials.Add(key,baked);
                return baked;
            }
            Shader shader;
            if(key=="machine"||key=="gravel"||key=="rubber")
            {
                shader=Resources.Load<Shader>("Cat320/MachineSurface");
                if(!shader)throw new InvalidOperationException("MachineSurface shader is missing.");
                var m=new Material(shader){name="CAT / "+key,enableInstancing=true};
                m.SetTexture("_Detail",Resources.Load<Texture2D>("Cat320/QuarryGravel"));
                m.SetFloat("_Soil",key=="gravel"?1:0);
                m.SetFloat("_Wear",key=="rubber"?.14f:.87f);
                materials.Add(key,m);return m;
            }
            string template=key=="glass"?"GlassBase":key.Contains("monitor")||key.Contains("ccd")?"MonitorBase":"TransferBase";
            var sourceMaterial=Resources.Load<Material>("Cat320/"+template);
            if(!sourceMaterial)throw new InvalidOperationException("Missing URP material "+template);
            var material=new Material(sourceMaterial){name="CAT / "+key,enableInstancing=true};
            if(key=="glass")
            {
                material.SetColor("_BaseColor",new Color(.255f,.378f,.406f,.145f));
                material.SetFloat("_Smoothness",.87f);material.SetFloat("_Metallic",.03f);
                material.SetFloat("_Surface",1);material.SetFloat("_ZWrite",0f);material.SetFloat("_Cull",0f);
                material.SetFloat("_SrcBlend",(int)BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_SrcBlendAlpha",(int)BlendMode.One);material.SetFloat("_DstBlendAlpha",(int)BlendMode.OneMinusSrcAlpha);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.SetShaderPassEnabled("ShadowCaster",false);material.SetOverrideTag("RenderType","Transparent");
                material.renderQueue=(int)RenderQueue.Transparent+4;
            }
            else if(key.StartsWith("decal_",StringComparison.Ordinal))
            {
                var t=Resources.Load<Texture2D>("Cat320/Decals/"+key.Substring(6));
                if(!t)throw new InvalidOperationException("Missing packed transfer "+key);
                material.SetTexture("_BaseMap",t); material.SetColor("_BaseColor",Color.white);
                material.SetFloat("_AlphaClip",1f);material.SetFloat("_Cutoff",.44f);material.SetFloat("_Cull",0f);
                material.SetFloat("_Smoothness",.38f); material.EnableKeyword("_ALPHATEST_ON");
                material.SetShaderPassEnabled("ShadowCaster",false);
                material.SetOverrideTag("RenderType","TransparentCutout");material.renderQueue=(int)RenderQueue.AlphaTest+3;
                if(key.Contains("monitor")||key.Contains("ccd"))
                {
                    material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",new Color(.37f,.39f,.40f));
                    material.SetTexture("_EmissionMap",t);
                }
            }
            materials.Add(key,material);
            return material;
        }

        internal static Transform Node(string name,Transform parent)
        {
            var t=new GameObject(name).transform;t.SetParent(parent,false);return t;
        }

        public static MeshRenderer AddMesh(GameObject o,Mesh mesh,Material[] m,string name)
        {
            o.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=o.AddComponent<MeshRenderer>();r.sharedMaterials=m;
            return r;
        }
    }

    internal sealed class BendHose
    {
        readonly HoseConfig spec;readonly Transform a,b,root;
        readonly V3 originA,originB;
        readonly V3[] rest,path;
        readonly Tube tube;
        public Mesh Geometry => tube.Geometry;
        public BendHose(HoseConfig h,Transform A,Transform B,V3 pa,V3 pb,Transform parent)
        {
            spec=h;a=A;b=B;originA=pa;originB=pb;root=parent;
            rest=Array.ConvertAll(h.points,q=>q.Vector);path=new V3[rest.Length];
            tube=new Tube(h.name,rest.Length,8,new Color32(47,44,38,62),.66f,.04f);
        }
        public void Update()
        {
            Matrix4x4 ma=root.worldToLocalMatrix*a.localToWorldMatrix,mb=root.worldToLocalMatrix*b.localToWorldMatrix;
            for(int i=0;i<rest.Length;i++)
            {
                float w=Mathf.SmoothStep(0f,1f,spec.weights[i]);
                path[i]=V3.LerpUnclamped(ma.MultiplyPoint3x4(rest[i]-originA),mb.MultiplyPoint3x4(rest[i]-originB),w);
            }
            tube.Set(path,spec.radius);
        }
    }

    internal sealed class Tube
    {
        readonly int rings,sides;
        readonly V3[] vertices,normals;
        public readonly Mesh Geometry;
        public Tube(string name,int n,int edges,Color32 tint,float rough,float metal)
        {
            rings=n;sides=edges;
            vertices=new V3[n*edges];normals=new V3[vertices.Length];
            var colors=new Color32[vertices.Length];var sm=new Vector2[vertices.Length];
            for(int i=0;i<vertices.Length;i++){colors[i]=tint;sm[i]=new Vector2(rough,metal);}
            var ids=new int[(n-1)*edges*6];int k=0;
            for(int r=0;r<n-1;r++)for(int j=0;j<edges;j++)
            {
                int a=r*edges+j,b=r*edges+(j+1)%edges,c=b+edges,d=a+edges;
                ids[k++]=a;ids[k++]=b;ids[k++]=c;ids[k++]=a;ids[k++]=c;ids[k++]=d;
            }
            Geometry=new Mesh{name=name}; Geometry.MarkDynamic();
            Geometry.vertices=vertices;Geometry.normals=normals;Geometry.uv2=sm;Geometry.colors32=colors;Geometry.triangles=ids;
        }
        public void Set(V3[] path,float radius)
        {
            V3 u=V3.zero;
            for(int i=0;i<rings;i++)
            {
                V3 tangent=(path[Mathf.Min(rings-1,i+1)]-path[Mathf.Max(0,i-1)]).normalized;
                if(tangent.sqrMagnitude<.1f)tangent=V3.forward;
                u=V3.ProjectOnPlane(u,tangent).normalized;
                if(u.sqrMagnitude<.1f)u=V3.Cross(Mathf.Abs(tangent.x)>.84f?V3.up:V3.right,tangent).normalized;
                V3 v=V3.Cross(tangent,u);
                for(int j=0;j<sides;j++)
                {
                    float h=j*2*Mathf.PI/sides;
                    V3 n=u*Mathf.Cos(h)+v*Mathf.Sin(h);int k=i*sides+j;
                    vertices[k]=path[i]+radius*n;normals[k]=n;
                }
            }
            Geometry.SetVertices(vertices);Geometry.SetNormals(normals);Geometry.RecalculateBounds();
        }
        public static Mesh Straight(V3 a,V3 b,float r,int n,Color32 tint,float rough,float metal)
        {
            var shape=new Tube("Chromium rod",2,n,tint,rough,metal);
            shape.Set(new[]{a,b},r);return shape.Geometry;
        }
    }
}
