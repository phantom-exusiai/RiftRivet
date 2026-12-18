using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace RiftRivet
{
    // All distances are in model space. Each population is one static mesh, animated on the GPU.
    internal sealed class StellarModels : System.IDisposable
    {
        enum Motion { Drift, Meteor, Shock, Orbit }
        readonly Dictionary<string,Mesh> meshes=new();
        readonly Dictionary<Motion,Material> lights=new();
        readonly List<Material> surfaces=new();
        static readonly Color Amber=new(1,.42f,.10f), Ice=new(.23f,.54f,1), Pearl=new(1,.85f,.63f);

        public void Dispose()
        {
            foreach(var mesh in meshes.Values) Object.Destroy(mesh);
            foreach(var mat in lights.Values) Object.Destroy(mat);
            foreach(var mat in surfaces) Object.Destroy(mat);
        }

        static Transform Layer(Transform parent,string name,Mesh mesh,Material material)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return go.transform;
        }

        static Mesh Globe()
        {
            const int width=128,height=80;
            var points=new Vector3[width*(height+1)];
            var faces=new int[width*height*6];
            for(int y=0;y<=height;y++)
            for(int x=0;x<width;x++)
            {
                float lat=PI*(y/(float)height-.5f), lon=2*PI*x/width;
                int a=y*width+x, b=y*width+(x+1)%width;
                points[a]=new Vector3(Cos(lat)*Sin(lon),Sin(lat),Cos(lat)*Cos(lon));
                if(y==height) continue;
                int k=6*a;
                faces[k]=a; faces[k+1]=b; faces[k+2]=a+width;
                faces[k+3]=b; faces[k+4]=b+width; faces[k+5]=a+width;
            }
            return new Mesh{name="StellarGlobe",vertices=points,triangles=faces};
        }

        Transform Sphere(Transform parent,string name,float radius,int kind,Color color)
        {
            if(!meshes.TryGetValue("Globe",out var mesh)) meshes["Globe"]=mesh=Globe();
            var mat=new Material(Resources.Load<Shader>("Observatory"));
            mat.SetFloat("_Kind",kind);
            mat.SetColor("_Tint",color);
            surfaces.Add(mat);
            var body=Layer(parent,name,mesh,mat);
            body.localScale=Vector3.one*radius;
            return body;
        }

        sealed class Cloud
        {
            System.Random random;
            readonly List<Vector3> centers=new();
            readonly List<Color> colors=new();
            readonly List<Vector4> shapes=new();
            readonly List<int> indices=new();
            float padding;
            public void Reset(int seed)
            {
                centers.Clear();
                colors.Clear();
                shapes.Clear();
                indices.Clear();
                random=new System.Random(seed);
                padding=0;
            }
            public float U => (float)random.NextDouble();
            public float Signed => 2*U-1;
            public float Angle => U*2*PI;
            public Vector3 Direction()
            {
                float z=Signed, r=Sqrt(1-z*z), a=Angle;
                return new Vector3(r*Cos(a),r*Sin(a),z);
            }
            public void Add(Vector3 center,float radius,Color energy,float phase=-1)
            {
                if(phase<0) phase=U;
                padding=Max(padding,radius);
                int k=centers.Count;
                for(int j=0;j<4;j++)
                {
                    centers.Add(center);
                    colors.Add(energy);
                    shapes.Add(new Vector4((j&1)==0?-1:1,j<2?-1:1,radius,phase));
                }
                indices.Add(k); indices.Add(k+2); indices.Add(k+1);
                indices.Add(k+1); indices.Add(k+2); indices.Add(k+3);
            }
            public Mesh Bake(string name,Motion motion)
            {
                var mesh=new Mesh{name=name};
                if(centers.Count>65535) mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(centers);
                mesh.SetColors(colors);
                mesh.SetUVs(0,shapes);
                mesh.SetTriangles(indices,0);
                var bounds=mesh.bounds;
                bounds.Expand(2*padding);
                if(motion!=Motion.Drift) bounds.Encapsulate(new Bounds(Vector3.zero,Vector3.one*2));
                mesh.bounds=bounds;
                mesh.UploadMeshData(true);
                return mesh;
            }
        }

        readonly Cloud cloud=new();
        Transform Population(Transform parent,string name,System.Action<Cloud> generate,Motion motion=Motion.Drift)
        {
            if(!meshes.TryGetValue(name,out var mesh))
            {
                cloud.Reset(1973+name.Length*47);
                generate(cloud);
                meshes[name]=mesh=cloud.Bake(name,motion);
            }
            if(!lights.TryGetValue(motion,out var material))
            {
                lights[motion]=material=new Material(Resources.Load<Shader>("StellarLight"));
                material.SetFloat("_Motion",(float)motion);
            }
            return Layer(parent,name,mesh,material);
        }

        public void Build(Transform root,int kind)
        {
            switch(kind)
            {
                case 0:
                    Population(root,"Whirlpool",Galaxy).localRotation=Quaternion.Euler(18,-3,14);
                    break;
                case 1:
                    Sphere(root,"Photosphere",.247f,1,new Color(1,.205f,.038f));
                    Population(root,"Prominences",Corona);
                    break;
                case 2:
                    Sphere(root,"EventHorizon",.131f,2,Color.black);
                    Population(root,"AccretionDisk",Disk,Motion.Orbit).localRotation=Quaternion.Euler(72,0,0);
                    Population(root,"PolarJets",Jets).localRotation=Quaternion.Euler(-18,0,0);
                    break;
                case 3: Population(root,"Pillars",Pillars); break;
                case 4: Population(root,"Perseids",Meteors,Motion.Meteor); break;
                case 5:
                    Population(root,"Ejecta",Remnant);
                    Population(root,"ShockFront",Shock,Motion.Shock);
                    break;
            }
        }

        public void Sky(Transform parent,Material sky)
        {
            if(!meshes.TryGetValue("Globe",out var mesh)) meshes["Globe"]=mesh=Globe();
            var shell=Layer(parent,"CelestialSphere",mesh,sky);
            shell.localScale=Vector3.one*490;
            Population(parent,"Starfield",Stars);
        }

        public void Landscape(Transform root,int style)
        {
            if(style<3) Build(root,style==0?0:style==1?2:3);
            if(style==3)
            {
                Build(root,1);
                var companion=Sphere(root,"Companion",.14f,1,new Color(.25f,.51f,1));
                companion.localPosition=new Vector3(.52f,.1f,0);
            }
            if(style==4)
            {
                Sphere(root,"GasGiant",.249f,0,new Color(.27f,.59f,.94f));
                Population(root,"IceRings",Rings).localRotation=Quaternion.Euler(68,0,0);
            }
        }

        static void Stars(Cloud c)
        {
            for(int i=0;i<11800;i++)
            {
                var p=c.Direction()*(428+44*c.U);
                var tint=Color.Lerp(Ice,Pearl,c.U);
                float bright=Pow(c.U,7);
                c.Add(p,.46f+1.25f*bright,tint*(.28f+1.33f*bright));
                if(bright>.88f) c.Add(p,4.6f,tint*.038f);
            }
        }

        static void Rings(Cloud c)
        {
            for(int i=0;i<12800;i++)
            {
                float a=c.Angle,r=.29f+.217f*c.U;
                if(r>.413f && r<.43f) continue;
                float dust=.6f+.24f*Sin(323*r)+.14f*Cos(725*r);
                var tint=Color.Lerp(Ice,Pearl,c.U);
                c.Add(new Vector3(Cos(a)*r,Sin(a)*r,.004f*c.Signed),.012f,tint*(dust*.14f));
            }
        }

        static void Galaxy(Cloud c)
        {
            for(int i=0;i<2300;i++)
            {
                float r=.175f*Pow(c.U,1.48f);
                var p=c.Direction()*r;
                p.z*=.63f;
                c.Add(p,.006f+.063f*c.U,Pearl*(.003f+.008f*r/.175f));
            }
            c.Add(Vector3.zero,.129f,Pearl*1.18f);
            for(int i=0;i<12700;i++)
            {
                float r=.042f+.408f*Sqrt(c.U);
                float arm=i%2*PI-2.95f*Log(r+.037f);
                float lane=(c.Signed+c.Signed)*.24f;
                if(i%5==0) lane*=3;
                float a=arm+lane+.092f*Sin(64*r)+.038f*Sin(127*r)+.06f*Sin(arm*13);
                var p=new Vector3(r*Cos(a),r*Sin(a),(.032f-.047f*r)*c.Signed);
                float fade=Clamp01((.447f-r)*12);
                var tint=Color.Lerp(Pearl,Ice,Clamp01(r*3+lane));
                if(i%17==0) tint=new Color(1,.09f,.25f);
                if(i%3==0) c.Add(p,.012f+c.U*.063f,tint*(.016f*fade));
                else c.Add(p,.0014f+.0045f*Pow(c.U,5),tint*((.14f+c.U*1.19f)*fade));
            }
            var companion=new Vector3(.31f,.29f,-.034f);
            c.Add(companion,.146f,Pearl*1.4f);
            for(int i=0;i<700;i++) c.Add(companion+c.Direction()*c.U*.09f,.005f,c.U*Pearl);
        }

        static void Corona(Cloud c)
        {
            for(int i=0;i<2100;i++)
            {
                var n=c.Direction();
                c.Add(n*(.248f+.016f*c.U),.036f+.12f*c.U,Amber*.025f);
            }
            for(int arc=0;arc<52;arc++)
            {
                var n=c.Direction();
                var tangent=Vector3.Cross(n,c.Direction()).normalized;
                float height=.013f+.094f*Pow(c.U,2);
                for(int i=0;i<92;i++)
                {
                    float a=PI*i/91;
                    var p=n*(.244f+height*Sin(a))+tangent*height*.57f*Cos(a);
                    c.Add(p+c.Direction()*.004f,.004f+.01f*c.U,Amber*(.06f+.34f*c.U));
                }
            }
        }

        static void Disk(Cloud c)
        {
            for(int i=0;i<8700;i++)
            {
                float r=.149f+.321f*Pow(c.U,1.42f),a=c.Angle;
                float flow=.52f+.28f*Sin(223*r+3*a)+.19f*Sin(491*r+5*a);
                var p=new Vector3(Cos(a)*r,Sin(a)*r,c.Signed*.005f);
                c.Add(p,.006f+.017f*c.U,Color.Lerp(Pearl,Amber,(r-.145f)*8)*(.117f*flow*Clamp01((.47f-r)*6)));
            }
        }

        static void Jets(Cloud c)
        {
            for(int i=0;i<1900;i++)
            {
                float t=c.U;
                var p=Vector3.up*((i%2==0?1:-1)*(.125f+.38f*t));
                c.Add(p+c.Direction()*c.U*(.01f+.049f*t),.008f+.024f*c.U,Ice*(.05f*(1-t)));
            }
        }

        static void Pillars(Cloud c)
        {
            for(int i=0;i<175;i++)
            {
                var origin=c.Direction()*.32f;
                origin.z*=.6f;
                var tint=Color.Lerp(new Color(1,.19f,.065f),new Color(.08f,.52f,.88f),origin.y*2+.53f);
                for(int j=0;j<21;j++)
                    c.Add(origin+c.Direction()*c.U*.137f,.061f+.125f*c.U,tint*.0031f);
            }
            for(int column=0;column<3;column++)
            for(int k=0;k<94;k++)
            {
                float t=k/93f, r=(.093f-.059f*t)*(.95f+.26f*Sin(17*t+column));
                float y=-.36f+t*(.765f-.14f*column);
                var axis=new Vector3(.18f*(column-1)+.198f*y+.018f*Sin(t*9),y,.13f*(column-1));
                var origin=axis+c.Direction()*r;
                float edge=Clamp01((origin.x-axis.x)/r+.14f+.58f*t);
                var tint=Color.Lerp(new Color(.22f,.061f,.12f),new Color(1,.43f,.128f),edge);
                for(int j=0;j<23;j++)
                    c.Add(origin+c.Direction()*r*.54f,.006f+.033f*c.U,tint*(.009f+.043f*edge)*Clamp01(6*t));
                if(k>88) c.Add(origin,.025f,Pearl*(c.U*2));
            }
            for(int i=0;i<460;i++) c.Add(c.Direction()*c.U*.52f,.003f+.006f*c.U,Pearl*c.U);
        }

        static void Meteors(Cloud c)
        {
            for(int i=0;i<67;i++)
            {
                var p=c.Direction()*.31f;
                float seed=c.U, extent=.044f+.178f*c.U;
                var tint=i%7==0?Amber:Ice;
                c.Add(p,.019f,tint*.92f,seed);
                c.Add(p,.007f,Color.white*2,seed);
                for(int j=0;j<62;j++)
                {
                    float t=j/62f;
                    c.Add(p+new Vector3(.94f,.55f,-.15f)*t*extent,.003f+.004f*t,
                        Color.Lerp(Color.white,tint,t*5)*(.64f*(1-t)*(1-t)),seed);
                }
            }
        }

        static void Remnant(Cloud c)
        {
            for(int i=0;i<4800;i++)
            {
                int ring=i%3-1;
                float a=c.Angle,r=ring==0?.278f:.342f;
                var p=new Vector3(r*Cos(a),.62f*r*Sin(a)+ring*.185f,.78f*r*Sin(a)-ring*.15f);
                float knots=Pow(.5f+.5f*Cos(28*a),5);
                c.Add(p+c.Direction()*c.U*.022f,.009f+.025f*c.U,
                    Color.Lerp(new Color(1,.12f,.095f),Pearl,knots)*((ring==0?.071f:.016f)*(1+knots)));
            }
            for(int i=0;i<2300;i++)
            {
                var p=c.Direction()*(.035f+.14f*c.U);
                c.Add(p,.008f+c.U*.034f,Color.Lerp(Ice,Amber,p.y*5+.5f)*.034f);
            }
            c.Add(Vector3.zero,.17f,Ice*1.5f);
            c.Add(Vector3.zero,.052f,Color.white*4);
        }

        static void Shock(Cloud c)
        {
            for(int i=0;i<3700;i++) c.Add(c.Direction()*(.42f+.027f*c.U),.018f,Ice*.079f);
        }
    }
}
