using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DiggerPC
{
    public sealed class YardArt
    {
        public static readonly Vector3 Dock = new Vector3(-1.6f,0,2.5f);
        public static readonly Vector3 Spot = new Vector3(4.4f,.74f,4.6f);
        static readonly Color32 Chalk = new Color32(206,202,182,86);
        static readonly Color32 Paint = new Color32(199,149,55,80);
        static readonly Color32 Cool = new Color32(97,115,98,100);
        readonly MeshRenderer marker, dock;
        readonly Material active,idle,complete;
        readonly Transform parent;
        readonly MachineRig machine;

        [Serializable]
        sealed class QuarryProfile
        {
            public Vector3 sunDirection=Vector3.zero;
            public Color sky=Color.gray,equator=Color.gray,ground=Color.gray,fog=Color.gray;
            public float visibleGain=.718f;
        }

        public YardArt(Transform root,MachineRig model)
        {
            machine=model;parent=MachineRig.Node("Slate Cut | practice yard",root);
            var sun=MachineRig.Node("Sun / diffuse afternoon",parent).gameObject.AddComponent<Light>();
            sun.type=LightType.Directional;sun.intensity=2.4f;sun.useColorTemperature=true;sun.colorTemperature=5480;
            sun.shadows=LightShadows.Soft;sun.shadowStrength=.82f;sun.shadowNormalBias=.24f;sun.shadowBias=.058f;
            sun.transform.rotation=Quaternion.Euler(49,146,0);
            Light sky=MachineRig.Node("Diffuse fill",parent).gameObject.AddComponent<Light>();
            sky.type=LightType.Directional;sky.color=new Color(.60f,.73f,.86f);sky.intensity=.46f;
            sky.transform.rotation=Quaternion.Euler(26,-45,0);
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.68f,.74f,.80f);
            RenderSettings.ambientEquatorColor=new Color(.48f,.49f,.47f);
            RenderSettings.ambientGroundColor=new Color(.35f,.32f,.27f);
            RenderSettings.sun=sun;RenderSettings.ambientIntensity=1.08f;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=new Color(.65f,.71f,.72f);RenderSettings.fogDensity=.0108f;
            Shader skyShader=Resources.Load<Shader>("Cat320/YardSky");
            var daylight=Resources.Load<Texture2D>("Cat320/PBR/QuarrySky");
            var lightSource=Resources.Load<TextAsset>("Cat320/PBR/QuarryProfile");
            var quarry=Resources.Load<Cubemap>("Cat320/PBR/QuarryReflection");
            var profile=lightSource?JsonUtility.FromJson<QuarryProfile>(lightSource.text):null;
            bool useQuarry=skyShader&&daylight&&profile!=null&&profile.sunDirection.sqrMagnitude>.9f;
            if(skyShader)
            {
                var skyMaterial=new Material(skyShader){name="CAT / Practice yard sky"};
                if(useQuarry)
                {
                    skyMaterial.SetFloat("_UseQuarry",1);
                    skyMaterial.SetTexture("_QuarrySky",daylight);
                    skyMaterial.SetFloat("_QuarryGain",profile.visibleGain);
                    skyMaterial.SetColor("_QuarryHaze",profile.fog);
                }
                RenderSettings.skybox=skyMaterial;
            }
            if(useQuarry)
            {
                // One coherent sun direction: the HDR solar disc and real-time shadow.
                sun.transform.rotation=Quaternion.LookRotation(-profile.sunDirection,Vector3.up);
                RenderSettings.ambientSkyColor=profile.sky;
                RenderSettings.ambientEquatorColor=profile.equator;
                RenderSettings.ambientGroundColor=profile.ground;
                RenderSettings.fogColor=profile.fog;
            }
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture=quarry ? quarry : Reflection();
            RenderSettings.reflectionIntensity=quarry ? .79f : .57f;

            Geometry floor=new Geometry();
            floor.Quad(new Vector3(-92,0,-92),new Vector3(-92,0,92),new Vector3(92,0,92),new Vector3(92,0,-92),Chalk,0,.8f);
            Attach("Compacted gravel surface",floor,model.Gravel);
            Geometry hints=new Geometry();
            for(int i=-16;i<=16;i+=2)
            {
                float u=i;
                hints.Stripe(u,-18.7f,u+.65f,-18.7f,.085f,Paint);
                hints.Stripe(u,18.7f,u+.65f,18.7f,.085f,Paint);
                hints.Stripe(18.7f,u,18.7f,u+.65f,.085f,Paint);
                hints.Stripe(-18.7f,u,-18.7f,u+.65f,.085f,Paint);
            }
            for(int i=0;i<7;i++)hints.Stripe(-3.2f,-9+i*1.53f,-3.2f,-8.45f+i*1.53f,.046f,Chalk);
            hints.Stripe(7.1f,-6.1f,7.1f,10.5f,.046f,Chalk);
            hints.Stripe(6.9f,-2f,7.38f,-2f,.06f,Chalk);
            hints.Stripe(6.9f,4f,7.38f,4f,.06f,Chalk);
            hints.Stripe(6.9f,10f,7.38f,10f,.06f,Chalk);
            Attach("Yard striping",hints,model.Metal);

            var stone=new Geometry();
            var props=new Geometry();
            var rng=new System.Random(32007);
            var rock=new Color32(119,122,113,150);
            // Tiered quarry walls skirt the playable pad. No ground or prop overlaps its travel limits.
            for(int side=0;side<3;side++)
            {
                float angle=(side*106f+20f)*Mathf.Deg2Rad;
                Vector3 forward=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle)),across=new Vector3(forward.z,0,-forward.x);
                const int seg=18;
                var low=new Vector3[seg+1];var middle=new Vector3[seg+1];var high=new Vector3[seg+1];var ridge=new Vector3[seg+1];
                for(int i=0;i<=seg;i++)
                {
                    float t=(float)i/seg;float s=Mathf.Lerp(-44,44,t);
                    low[i]=forward*(26f+R(rng,-3.7f,3.8f))+across*(s+R(rng,-.65f,.65f));
                    middle[i]=low[i]+forward*R(rng,4,6)+Vector3.up*R(rng,2.1f,4.8f);
                    high[i]=middle[i]+forward*R(rng,5,9)+Vector3.up*R(rng,2.6f,4.8f);
                    ridge[i]=high[i]+forward*R(rng,5,9)+Vector3.up*R(rng,.5f,3.8f);
                }
                for(int i=0;i<seg;i++)
                {
                    stone.Quad(low[i],middle[i],middle[i+1],low[i+1],Tint(rock,R(rng,.75f,1.22f)),.06f,.92f,true);
                    stone.Quad(middle[i],high[i],high[i+1],middle[i+1],Tint(rock,R(rng,.73f,1.28f)),.06f,.87f,true);
                    stone.Quad(high[i],ridge[i],ridge[i+1],high[i+1],Tint(rock,R(rng,.71f,1.31f)),.06f,.86f,true);
                }
            }
            for(int i=0;i<135;i++)
            {
                float theta=R(rng,0,2*Mathf.PI),d=R(rng,24,41),r=R(rng,.16f,1.02f);
                Vector3 p=new Vector3(d*Mathf.Cos(theta),0,d*Mathf.Sin(theta));
                stone.Stone(p,new Vector3(r*R(rng,.78f,1.7f),r*R(rng,.53f,.96f),r*R(rng,.73f,1.56f)),Tint(rock,R(rng,.76f,1.20f)),rng);
            }
            Attach("Surrounds / graded shale and slate",stone,model.Metal);
            for(int row=0;row<2;row++)for(int i=0;i<7;i++)
            {
                float x=21.3f* (row==0?1:-1),z=-13+4.1f*i;
                props.Box(new Vector3(x,.35f,z),new Vector3(.38f,.7f,2.75f),new Color32(134,135,127,196));
                for(int j=0;j<2;j++)
                {
                    var c=(i+j)%2==0?Paint:Cool;
                    props.Box(new Vector3(x+ (row==0?-.2f:.2f),.36f,z+(j-.5f)*1.31f),new Vector3(.03f,.136f,1.245f),c);
                }
            }
            // A two-tone transport container and weathered retaining courses establish scale.
            Container(props,new Vector3(10.2f,0,24.3f),0,new Color32(91,113,108,196));
            Container(props,new Vector3(17.5f,0,24.3f),1,new Color32(128,117,82,196));
            for(int n=0;n<10;n++)
            {
                props.Box(new Vector3(-12.6f+n*2.2f,.34f,-21.3f),new Vector3(2.0f,.64f,.78f),Tint(rock,1.11f));
                if(n!=4&&n!=5)props.Box(new Vector3(-12.6f+n*2.2f,1.0f,-21.3f),new Vector3(2.0f,.62f,.78f),Tint(rock,1.22f));
            }
            Attach("Surrounds / site obstacles beyond operating zone",props,model.Metal);

            idle=StatusColor("marker muted",new Color(.50f,.45f,.23f));
            active=StatusColor("marker target",new Color(.92f,.62f,.18f));
            complete=StatusColor("marker complete",new Color(.21f,.61f,.45f));
            var bay=new Geometry();
            float dX=1.66f,dZ=2.42f;
            bay.Stripe(Dock.x-dX,Dock.z-dZ,Dock.x+dX,Dock.z-dZ,.072f,Paint);
            bay.Stripe(Dock.x-dX,Dock.z+dZ,Dock.x+dX,Dock.z+dZ,.072f,Paint);
            bay.Stripe(Dock.x-dX,Dock.z-dZ,Dock.x-dX,Dock.z+dZ,.072f,Paint);
            bay.Stripe(Dock.x+dX,Dock.z-dZ,Dock.x+dX,Dock.z+dZ,.072f,Paint);
            dock=Attach("01 / parking box",bay,active);
            var target=new Geometry();
            for(int i=0;i<46;i++)
            {
                float a=i*2*Mathf.PI/46,b=(i+.72f)*2*Mathf.PI/46;
                target.Stripe(Spot.x+.82f*Mathf.Cos(a),Spot.z+.82f*Mathf.Sin(a),Spot.x+.82f*Mathf.Cos(b),Spot.z+.82f*Mathf.Sin(b),.061f,Paint);
            }
            for(int j=0;j<2;j++)
            {
                float l=j==0?Spot.x-.27f:Spot.x+.27f;
                target.Stripe(l,Spot.z,l+(j==0?-.30f:.30f),Spot.z,.046f,Paint);
            }
            target.Stripe(Spot.x,Spot.z-.51f,Spot.x,Spot.z-.24f,.047f,Paint);
            target.Stripe(Spot.x,Spot.z+.25f,Spot.x,Spot.z+.51f,.047f,Paint);
            marker=Attach("02 / bucket position",target,idle);
            marker.shadowCastingMode=ShadowCastingMode.Off;dock.shadowCastingMode=ShadowCastingMode.Off;
            SetStage(0);
        }

        public void SetStage(int stage)
        {
            dock.sharedMaterial=stage==0?active:complete;
            marker.sharedMaterial=stage<1?idle:stage==1?active:complete;
        }

        static Color32 Tint(Color32 c,float f)=>new Color32((byte)Mathf.Clamp(c.r*f,0,255),(byte)Mathf.Clamp(c.g*f,0,255),(byte)Mathf.Clamp(c.b*f,0,255),c.a);
        static float R(System.Random t,float a,float b)=>Mathf.Lerp(a,b,(float)t.NextDouble());
        static Material StatusColor(string name,Color c)
        {
            var source=Resources.Load<Material>("Cat320/MarkerBase");
            var m=new Material(source){name=name}; m.SetColor("_BaseColor",c);return m;
        }
        MeshRenderer Attach(string name,Geometry geo,Material mat)
        {
            var t=MachineRig.Node(name,parent);
            return MachineRig.AddMesh(t.gameObject,geo.ToMesh(name),new[]{mat},name);
        }

        static void Container(Geometry g,Vector3 p,int seed,Color32 c)
        {
            g.Box(p+new Vector3(0,1.14f,0),new Vector3(6.0f,2.27f,2.32f),c);
            for(int i=0;i<24;i++)
            {
                float x=-2.72f+i*.236f;
                g.Box(p+new Vector3(x,1.20f,-1.171f),new Vector3(.035f,1.98f,.044f),Tint(c,i%3==0?1.16f:.86f));
            }
            for(int k=0;k<4;k++)
            {
                float x=k<2?-2.968f:2.968f,z=k%2==0?-1.161f:1.161f;
                g.Box(p+new Vector3(x,1.17f,z),new Vector3(.12f,2.38f,.135f),Tint(c,.73f));
            }
            g.Box(p+new Vector3(0,.16f,-1.17f),new Vector3(6.04f,.059f,.08f),Tint(c,.76f));
            g.Box(p+new Vector3(0,2.13f,-1.17f),new Vector3(6.04f,.067f,.08f),Tint(c,.86f));
        }

        static Cubemap Reflection()
        {
            const int size=32;
            var cube=new Cubemap(size,TextureFormat.RGBAHalf,true){name="Procedural overcast reflection"};
            for (int j=0;j<6;j++)
            {
                var tex=new Color[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    float u=2*(x+.5f)/size-1,v=2*(y+.5f)/size-1;
                    var p=j==0?new Vector3(1,-v,-u):j==1?new Vector3(-1,-v,u):j==2?new Vector3(u,1,v):j==3?new Vector3(u,-1,-v):j==4?new Vector3(u,-v,1):new Vector3(-u,-v,-1);
                    p.Normalize();
                    Color sky=Color.Lerp(new Color(.71f,.75f,.77f),new Color(.29f,.47f,.64f),Mathf.Max(0,p.y));
                    Color dark=new Color(.26f,.24f,.19f);
                    Color color=Color.Lerp(dark,sky,Mathf.SmoothStep(0,1,p.y*4+.52f));
                    float sun=Mathf.Pow(Mathf.Clamp01(Vector3.Dot(p,new Vector3(-.34f,.73f,.43f).normalized)),70);
                    tex[y*size+x]=color+new Color(1.6f,1.38f,1.02f,0)*sun;
                }
                cube.SetPixels(tex,(CubemapFace)j);
            }
            cube.Apply(true,true);return cube;
        }
    }

    internal sealed class Geometry
    {
        readonly List<Vector3> verts=new List<Vector3>(),normals=new List<Vector3>();
        readonly List<Vector2> prop=new List<Vector2>();
        readonly List<Color32> colors=new List<Color32>();
        readonly List<int> indices=new List<int>();
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Color32 tint,float metal,float rough)
        {
            Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            if(n.sqrMagnitude<.01f)return;
            indices.Add(verts.Count);indices.Add(verts.Count+1);indices.Add(verts.Count+2);
            verts.Add(a);verts.Add(b);verts.Add(c);
            for(int j=0;j<3;j++){normals.Add(n);prop.Add(new Vector2(rough,metal));colors.Add(tint);}
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 tint,float metal,float rough,bool flipToCenter=false)
        {
            if(flipToCenter&&Vector3.Dot(Vector3.Cross(b-a,c-a),-.25f*(a+b+c+d))<0)
            {
                Tri(a,c,b,tint,metal,rough);Tri(a,d,c,tint,metal,rough);
            }
            else
            {
                Tri(a,b,c,tint,metal,rough);Tri(a,c,d,tint,metal,rough);
            }
        }
        public void Box(Vector3 p,Vector3 d,Color32 c)
        {
            var r=d*.5f;
            var a=p+new Vector3(-r.x,-r.y,-r.z);var b=p+new Vector3(r.x,-r.y,-r.z);
            var e=p+new Vector3(-r.x,r.y,-r.z);var f=p+new Vector3(r.x,r.y,-r.z);
            var j=Vector3.forward*d.z;
            Quad(a,e,f,b,c,.20f,.71f);Quad(a+j,b+j,f+j,e+j,c,.20f,.71f);
            Quad(a,a+j,e+j,e,c,.20f,.71f);Quad(b,f,f+j,b+j,c,.20f,.71f);
            Quad(e,e+j,f+j,f,c,.20f,.71f);
        }
        public void Stone(Vector3 p,Vector3 r,Color32 c,System.Random rng)
        {
            var points=new Vector3[8];
            for(int i=0;i<8;i++)
            {
                float a=i*.25f*Mathf.PI;float m=.62f+.38f*(float)rng.NextDouble();
                points[i]=p+new Vector3(Mathf.Cos(a)*r.x*m,.22f*r.y,Mathf.Sin(a)*r.z*m);
            }
            Vector3 top=p+new Vector3(r.x*.14f,r.y,r.z*.04f);
            for(int i=0;i<8;i++)Tri(points[i],top,points[(i+1)%8],c,.03f,.86f);
        }
        public void Stripe(float a,float b,float x,float z,float width,Color32 c)
        {
            var p=new Vector3(a,.003f,b);var q=new Vector3(x,.003f,z);
            var side=Vector3.Cross(Vector3.up,q-p).normalized*width*.5f;
            Quad(p-side,q-side,q+side,p+side,c,0,.9f);
        }
        public Mesh ToMesh(string name)
        {
            var m=new Mesh{name=name,indexFormat=verts.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            m.SetVertices(verts);m.SetNormals(normals);m.SetColors(colors);m.SetUVs(1,prop);m.SetTriangles(indices,0);
            m.RecalculateBounds();
            return m;
        }
    }
}
