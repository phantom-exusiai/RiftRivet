using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RiftRivet.Editor
{
    // Local design coordinates in metres after fitting each sculpt to its catalog envelope.
    public class LaunchModels
    {
        const string Root = "Assets/RiftRivet/Resources/";
        static readonly Color[] Palette = { new Color(.18f,.26f,.31f), new Color(.65f,.69f,.62f),
            new Color(.08f,.48f,.57f), new Color(.96f,.42f,.09f), new Color(.026f,.043f,.059f), new Color(.48f,.25f,.72f) };
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<int>[] triangles = Palette.Select(_ => new List<int>()).ToArray();
        void Face(Vector3 a, Vector3 b, Vector3 c, int mat)
        {
            int n = points.Count; points.Add(a); points.Add(b); points.Add(c);
            triangles[mat].AddRange(new[]{n,n+1,n+2});
        }
        // A sequence of bevelled elliptical sections along a spine, with flat panels and end caps.
        void Shell(float x,float y,float z,float w,float h,float l,int material,int sides=8,float nose=.66f,float sweep=0)
        {
            float[] scale = {.68f,1,.94f,nose};
            float[] stations = {-.5f,-.34f,.23f,.5f};
            Vector3 At(int ring,int k)
            {
                float a = (k+.5f)*2*Mathf.PI/sides;
                return new Vector3(x+Mathf.Cos(a)*w*.5f*scale[ring]+sweep*stations[ring],
                    y+Mathf.Sin(a)*h*.5f*scale[ring],z+l*stations[ring]);
            }
            for(int k=0;k<sides;k++)
            {
                Face(new Vector3(x-sweep*.5f,y,z-l*.5f),At(0,k+1),At(0,k),material);
                Face(new Vector3(x+sweep*.5f,y,z+l*.5f),At(3,k),At(3,k+1),material);
                for(int j=0;j<3;j++)
                {
                    var a=At(j,k);var b=At(j,k+1);var c=At(j+1,k+1);var d=At(j+1,k);
                    Face(a,b,c,material);Face(a,c,d,material);
                }
            }
        }
        void Ring(float x,float y,float z,float w,float h,int mat,float depth=.11f)
        {
            int n=16;
            Vector3 V(int i,float radius,float dz) => new Vector3(x+w*radius*Mathf.Cos(i*2*Mathf.PI/n),
                y+h*radius*Mathf.Sin(i*2*Mathf.PI/n),z+dz);
            for(int i=0;i<n;i++)
            {
                foreach(var side in new[]{-1,1})
                {
                    float dz=side*depth*.5f;
                    var a=V(i,.5f,dz);var b=V(i+1,.5f,dz);var c=V(i+1,.34f,dz);var d=V(i,.34f,dz);
                    if(side>0){Face(a,b,c,mat);Face(a,c,d,mat);}else{Face(a,c,b,mat);Face(a,d,c,mat);}
                }
                foreach(float r in new[]{.34f,.5f})
                {
                    var a=V(i,r,-depth*.5f);var b=V(i+1,r,-depth*.5f);var c=V(i+1,r,depth*.5f);var d=V(i,r,depth*.5f);
                    if(r>.4f){Face(a,b,c,mat);Face(a,c,d,mat);}else{Face(a,c,b,mat);Face(a,d,c,mat);}
                }
            }
        }
        void Vent(float x,float y,float z,int count,float width)
        {
            for(int i=0;i<count;i++) Shell(x,y,z+i*.09f,width,.05f,.055f,4,4);
        }
        void Sculpt(int id)
        {
            if(id<=4)
            {
                Shell(0,-.17f,0,1,.46f,1,0,8,.34f);
                Shell(0,.10f,.03f,id==2?.94f:.78f,id==4?.95f:.66f,.85f,2,id==2?6:10,.26f);
                foreach(int side in new[]{-1,1}){
                    Shell(side*.37f,.02f,-.06f,.17f,.4f,.85f,1,6,.45f,-side*.22f);
                    if(id==3) Ring(side*.46f,.06f,-.18f,.28f,.28f,3);}
                if(id==2) Vent(0,.37f,-.38f,3,.62f);
                if(id==4) Ring(0,.1f,-.12f,1,1,5);
            }
            else if(id<=10)
            {
                Shell(0,0,0,id==5?.5f:.75f,.64f,1,0,8,id==7?.93f:.23f);
                foreach(int side in new[]{-1,1}){
                    Shell(side*.31f,-.09f,-.06f,id==8?.65f:.3f,.46f,.84f,1,6,.24f,-side*(id==8?.54f:.2f));
                    Shell(side*.27f,.21f,-.10f,.13f,.12f,.66f,3,6);
                    for(int i=0;i<(id==10?4:2);i++)Shell(side*.36f,.11f,-.39f+i*.19f,.37f,.35f,.17f,id==10?3:0,4);
                }
                if(id==9)Shell(0,.34f,-.18f,.44f,.62f,.45f,1,6);
                Vent(0,.31f,-.38f,4,.35f);
            }
            else if(id<=16)
            {
                int count=id==15?4:id==12?2:1;
                for(int i=0;i<count;i++)
                {
                    float x=count==1?0:(i%2-.5f)*.57f;float y=count==4?(i/2-.5f)*.55f:0;
                    float w=count==1?.9f:.5f;
                    Shell(x,y,0,w,w,.91f,0,10,.51f);
                    for(int j=0;j<4;j++)Ring(x,y,-.42f+j*.19f,w*(1-j*.05f),w*(1-j*.05f),j==0?(id==13?3:id==16?5:2):1,.09f);
                    Shell(x,y,-.43f,w*.56f,w*.56f,.09f, id==13?3:2,12);
                    if(id==14||id==16)Ring(x,y,0,w*1.22f,w*1.22f,id==14?3:5);
                }
            }
            else if(id<=26)
            {
                Shell(0,-.19f,-.14f,.86f,.43f,.71f,0,6);
                int count=id==18||id==20||id==21||id==19?2:id==25?3:1;
                for(int i=0;i<count;i++){
                    float x=(i-(count-1)*.5f)*(.85f/count);
                    float w=(id==23?.93f:.72f)/count;
                    Shell(x,.05f,.05f,w,.45f,.94f,id==21?2:id==24?5:1,id==24?5:8,id==21?.12f:.85f);
                    Ring(x,.05f,.49f,w,.4f,id==26?5:id==23?3:0);
                    Shell(x,.05f,.485f,w*.56f,.22f,.05f,id==22?2:id==19?3:4);
                    if(id==25)Shell(x,.29f,-.1f,w*.85f,.18f,.42f,3);
                }
                Vent(0,.29f,-.37f,4,.67f);
                if(id==26)for(int j=0;j<3;j++)Ring(0,.06f,.05f+j*.15f,.97f,.9f,5);
            }
            else if(id==29||id==33||id==35||id==38||id==40)
            {
                Shell(0,-.29f,0,.91f,.3f,.85f,0);
                int count=id==40?2:id==35?3:1;
                for(int j=0;j<count;j++)Ring(0,.1f,-.28f+(j+1)*.6f/(count+1),1,.92f,id==40?5:id==35?3:2,.16f);
                if(id==33){Shell(0,.14f,-.1f,.86f,.19f,.64f,1,10);Shell(0,.24f,.12f,.08f,.3f,.12f,3);}
                else Shell(0,.05f,0,.32f,.35f,.65f,2,8,.28f);
            }
            else if(id<=32)
            {
                int rows=id==30?3:id==31?2:1;
                for(int j=0;j<rows;j++)for(int i=0;i<3;i++)
                    Shell((i-1)*.3f,(1-Mathf.Abs(i-1))*.09f,(j-(rows-1)*.5f)*.78f/rows,.38f,.28f,.96f/rows,id==32?5:id==31&&i==1?3:1,id==30?6:8,id==28?.25f:.83f);
                Shell(0,-.12f,0,1,.19f,.98f,0,8,.66f);
            }
            else
            {
                Shell(0,-.08f,0,1,.68f,.97f,0,8,.86f);
                int count=id==34?6:id==37?3:id==36?4:1;
                for(int i=0;i<count;i++){
                    float x=(i%3-1)*.28f;float z=(i/3-.5f)*.35f;
                    if(id==37)Shell(x,.14f,0,.29f,.51f,.94f,3,6,.8f);
                    else Shell(x,.24f,z,.28f,.3f,.35f,id==39?3:2,6);
                }
                if(id==39)Ring(0,.32f,0,.55f,.52f,3);
                Vent(0,.26f,-.4f,2,.62f);
            }
        }
        void Fittings(int id)
        {
            // Manufactured hardpoints, inspection lights and weapon-specific breech assemblies.
            float width=id<=10?.37f:.29f;
            foreach(int side in new[]{-1,1})
            {
                Shell(side*width,-.25f,-.21f,.12f,.12f,.38f,4,6);
                Shell(side*width,-.24f,-.30f,.14f,.13f,.06f,3,6);
            }
            switch(id)
            {
                case 1:Shell(0,.32f,-.13f,.05f,.09f,.65f,1,6);break;
                case 2:foreach(int s in new[]{-1,1})Shell(s*.46f,.28f,-.15f,.12f,.28f,.46f,0,4);break;
                case 3:for(int j=0;j<3;j++)Ring(.39f,.05f,-.26f+j*.16f,.22f,.32f,3,.06f);break;
                case 4:Ring(0,.12f,-.35f,.72f,.7f,1);break;
                case 5:for(int j=0;j<3;j++)Shell(0,.25f,-.32f+j*.18f,.45f,.12f,.08f,1,6);break;
                case 6:Shell(0,.22f,-.18f,.63f,.18f,.54f,1,6);break;
                case 7:foreach(int s in new[]{-1,1})Shell(s*.23f,.28f,.10f,.42f,.26f,.69f,1,6,.75f);break;
                case 8:foreach(int s in new[]{-1,1})Shell(s*.56f,0,-.17f,.19f,.25f,.55f,3,6,.4f);break;
                case 9:Ring(0,.53f,-.21f,.48f,.48f,2,.05f);break;
                case 10:for(int j=0;j<3;j++)Shell(0,.23f,-.35f+j*.24f,.85f,.12f,.06f,1,4);break;
                case 11:foreach(int s in new[]{-1,1})Shell(s*.40f,0,.09f,.19f,.18f,.61f,1);break;
                case 12:Shell(0,.16f,.13f,.62f,.16f,.24f,1);break;
                case 13:for(int j=0;j<6;j++){float a=j*Mathf.PI/3;Shell(.43f*Mathf.Cos(a),.43f*Mathf.Sin(a),-.1f,.14f,.14f,.6f,3);}break;
                case 14:Shell(0,.42f,0,.22f,.26f,.32f,3);break;
                case 15:Shell(0,0,.18f,.74f,.19f,.25f,1);break;
                case 16:Ring(0,0,.23f,1.13f,1.13f,5,.08f);break;
                case 17:Shell(0,.10f,.43f,.29f,.27f,.60f,4);Ring(0,.10f,.72f,.33f,.31f,2);break;
                case 18:foreach(int s in new[]{-1,1})Ring(s*.22f,.05f,.36f,.39f,.44f,3);break;
                case 19:foreach(int s in new[]{-1,1})Shell(s*.23f,.12f,.48f,.12f,.18f,.94f,3,4);break;
                case 20:foreach(int s in new[]{-1,1}){Shell(s*.23f,.22f,.02f,.46f,.37f,.69f,0,6);Shell(s*.23f,.22f,.38f,.24f,.22f,.26f,3,8,.05f);}break;
                case 21:foreach(int s in new[]{-1,1})Shell(s*.28f,.12f,.42f,.13f,.19f,.66f,2,6,.2f,s*.15f);break;
                case 22:for(int j=0;j<3;j++)Ring(0,.06f,.32f+j*.11f,.48f-j*.08f,.45f-j*.06f,2,.06f);break;
                case 23:Ring(0,.06f,.32f,1,.73f,3,.20f);break;
                case 24:Shell(0,.13f,.36f,.52f,.64f,.72f,2,5,.02f);break;
                case 25:foreach(int s in new[]{-1,1})Shell(s*.38f,.28f,-.08f,.17f,.22f,.77f,1,4);break;
                case 26:Ring(0,.10f,.52f,.94f,.94f,5,.1f);break;
                case 27:foreach(int s in new[]{-1,1})Shell(s*.39f,0,.09f,.08f,.13f,.68f,2,4);break;
                case 28:Shell(0,.13f,.12f,.68f,.32f,.76f,1,6,.07f);break;
                case 29:Shell(0,.05f,0,.54f,.54f,.13f,2,12);break;
                case 30:for(int i=0;i<6;i++)Ring((i%3-1)*.27f,.09f,(i/3-.5f)*.4f,.18f,.17f,3,.04f);break;
                case 31:for(int j=0;j<3;j++)Shell((j-1)*.28f,.22f,-.19f,.13f,.10f,.16f,3,4);break;
                case 32:Shell(0,.18f,0,.75f,.14f,.7f,5,6,.22f);break;
                case 33:Shell(0,.44f,.02f,.08f,.42f,.07f,1);break;
                case 34:for(int i=0;i<3;i++)Ring((i-1)*.27f,.15f,.4f,.23f,.24f,3);break;
                case 35:Shell(0,.08f,0,.37f,.38f,.88f,3,10);break;
                case 36:for(int i=0;i<3;i++)Shell((i-1)*.22f,.13f,.3f,.08f,.1f,.42f,2);break;
                case 37:for(int j=0;j<2;j++)Shell(0,.32f,(j-.5f)*.52f,.98f,.14f,.1f,4,4);break;
                case 38:foreach(int s in new[]{-1,1})Shell(s*.29f,-.1f,.34f,.17f,.22f,.47f,2,6);break;
                case 39:Shell(0,.47f,-.08f,.12f,.41f,.14f,3);break;
                case 40:Shell(0,.16f,0,.18f,.21f,.78f,5,8);break;
            }
        }
        Mesh MeshFor(Part part,bool distant)
        {
            int id=int.Parse(part.id);Sculpt(id);Fittings(id);
            var bounds=new Bounds(points[0],Vector3.zero);foreach(var v in points)bounds.Encapsulate(v);
            var size=part.size;var center=part.kind=="Hull"?Vector3.zero:Vector3.up*size.y*.5f;
            var mesh=new Mesh { name="P"+part.id+(distant?" 远景":" 面板") };
            mesh.SetVertices(points.Select(v=>center+Vector3.Scale(v-bounds.center,new Vector3(size.x/bounds.size.x,size.y/bounds.size.y,size.z/bounds.size.z))).ToList());
            var uv=new Vector2[points.Count];
            for(int i=0;i<points.Count;i+=3)
            {
                var normal=Vector3.Cross(points[i+1]-points[i],points[i+2]-points[i]);
                for(int j=i;j<i+3;j++)
                {
                    var p=points[j];
                    uv[j]=(Mathf.Abs(normal.y)>=Mathf.Max(Mathf.Abs(normal.x),Mathf.Abs(normal.z))?new Vector2(p.x,p.z):
                        Mathf.Abs(normal.x)>Mathf.Abs(normal.z)?new Vector2(p.z,p.y):new Vector2(p.x,p.y))*.85f+Vector2.one*.5f;
                }
            }
            mesh.uv=uv;
            mesh.subMeshCount=Palette.Length;
            for(int i=0;i<Palette.Length;i++)mesh.SetTriangles(triangles[i],i);
            mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static T Save<T>(T next,string path) where T:Object
        {
            var existing=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!existing){AssetDatabase.CreateAsset(next,path);return next;}
            EditorUtility.CopySerialized(next,existing);Object.DestroyImmediate(next);EditorUtility.SetDirty(existing);return existing;
        }
        public static void Generate()
        {
            foreach(string dir in new[]{"PartMeshes","PartIcons","PartPreviews"})
                if(!AssetDatabase.IsValidFolder(Root+dir))AssetDatabase.CreateFolder(Root.TrimEnd('/'),dir);
            var mats=Palette.Select((c,i)=> {
                var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=c};
                if(i==0||i==1)mat.mainTexture=Resources.Load<Texture2D>("PartMeshes/HullPlating");
                mat.SetFloat("_Metallic",i==2?.51f:.45f);mat.SetFloat("_Smoothness",i==2?.85f:.45f);
                if(i==2||i==3||i==5){mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",c*.38f);}
                return Save(mat,Root+"PartMeshes/Surface"+i+".mat");}).ToArray();
            Save(new Material(Shader.Find("Universal Render Pipeline/Unlit")),Root+"FlightUnlit.mat");
            Catalog.Reload();
            foreach(var p in Catalog.Data.parts)
            {
                var mesh=Save(new LaunchModels().MeshFor(p,false),Root+"PartMeshes/P"+p.id+".asset");
                var root=new GameObject("P"+p.id);var box=root.AddComponent<BoxCollider>();box.size=p.size;
                box.center=p.kind=="Hull"?Vector3.zero:Vector3.up*p.size.y*.5f;
                var detail=new GameObject("SurfacePanels");detail.transform.SetParent(root.transform,false);
                detail.AddComponent<MeshFilter>().sharedMesh=mesh;var r=detail.AddComponent<MeshRenderer>();r.sharedMaterials=mats;
                var far=Object.Instantiate(detail,root.transform);far.name="LowDetailHull";
                // Keep the major hull surfaces and discard small emissive inserts and vent faces.
                var lod=Object.Instantiate(mesh);foreach(int index in new[]{3,4})lod.SetTriangles(Array.Empty<int>(),index);
                far.GetComponent<MeshFilter>().sharedMesh=Save(lod,Root+"PartMeshes/P"+p.id+"L.asset");
                var group=root.AddComponent<LODGroup>();group.SetLODs(new[]{new LOD(.045f,new Renderer[]{r}),new LOD(.002f,new Renderer[]{far.GetComponent<Renderer>()})});group.RecalculateBounds();
                new GameObject("Mount").transform.SetParent(root.transform,false);
                if(p.kind=="Hull")foreach(var n in Yard.Sockets(p.id).Where(n=>n.id!="CORE"))
                {var t=new GameObject(n.id).transform;t.SetParent(root.transform,false);t.localPosition=n.position;}
                PrefabUtility.SaveAsPrefabAsset(root,Root+p.model+".prefab");
                far.SetActive(false);group.enabled=false;
                Portrait(root,p,192,Root+p.thumbnail+".png");Portrait(root,p,48,Root+p.icon+".png");
                Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        }
        static void Portrait(GameObject go,Part part,int size,string path)
        {
            var preview=new PreviewRenderUtility();
            try {
                var copy=Object.Instantiate(go);preview.AddSingleGO(copy);
                var aim=copy.GetComponent<BoxCollider>().center;
                preview.camera.transform.position=aim+new Vector3(1.25f,1.05f,1.6f)*part.size.magnitude;
                preview.camera.transform.LookAt(aim);preview.camera.orthographic=true;preview.camera.orthographicSize=.60f*part.size.magnitude;
                preview.camera.clearFlags=CameraClearFlags.SolidColor;preview.camera.backgroundColor=new Color(.04f,.074f,.095f);
                preview.lights[0].intensity=2.5f;preview.lights[0].transform.rotation=Quaternion.Euler(35,-45,0);
                preview.lights[1].intensity=1.5f;preview.lights[1].transform.rotation=Quaternion.Euler(60,130,0);
                preview.ambientColor=Color.gray;preview.BeginStaticPreview(new Rect(0,0,size,size));
                preview.Render(true);var tex=preview.EndStaticPreview();System.IO.File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);
            }finally{preview.Cleanup();}
        }
    }
}
