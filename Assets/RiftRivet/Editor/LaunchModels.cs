using System;
using System.Linq;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RiftRivet.Editor
{
    [NoAutoStaticsCleanup] // The fixed material palette is shared by all imports.
    public static class LaunchModels
    {
        const string Root="Assets/RiftRivet/Resources/";
        static readonly Dictionary<string,string> Swatches=new Dictionary<string,string>{
            {"Graphite","#344650"},{"Bone","#D8CDB0"},{"Rescue","#ED5B28"},{"Titanium","#9BA8AA"},
            {"Seal","#182328"},{"Canopy","#14748A"},{"Ion","#6CFFE0"},{"Amber","#FFBA40"},
            {"Phase","#AB75FF"},{"Copper","#AF6746"},{"Marking","#F4EDD6"}
        };
        static Material Surface(string key)
        {
            var path=Root+"PartMeshes/"+key+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            ColorUtility.TryParseHtmlString(Swatches[key],out var color);
            mat.color=color;
            mat.SetFloat("_Metallic",key=="Titanium"||key=="Copper"?.72f:.34f);
            mat.SetFloat("_Smoothness",key=="Canopy"?.92f:key=="Seal"?.22f:.51f);
            if(key=="Bone"||key=="Graphite")mat.mainTexture=Resources.Load<Texture2D>("PartMeshes/HullPlating");
            if(key=="Ion"||key=="Amber"||key=="Phase"){
                mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",color*1.7f);
            }
            EditorUtility.SetDirty(mat);return mat;
        }
        [MenuItem("RiftRivet/从 Blender 导出物重建部件")]
        public static void Generate()=>GenerateSet(Catalog.Data.parts);
        public static void GenerateStarter()=>GenerateSet(Catalog.Data.parts.Where(p=>new[]{"01","05","11","17"}.Contains(p.id)));
        static void GenerateSet(IEnumerable<Part> parts)
        {
            var surfaces=Swatches.Keys.ToDictionary(k=>k,Surface);
            foreach(var part in parts)Import(part,surfaces);
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        }
        static void Import(Part p, Dictionary<string,Material> surfaces)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/RiftRivet/Models/P"+p.id+".fbx");
            if(!source)throw new InvalidOperationException("缺少 Blender 导出 P"+p.id);
            var from=source.transform;
            var basis=Quaternion.Inverse(Quaternion.LookRotation(from.Find("AxisFore").position,from.Find("AxisUp").position));
            var root=new GameObject("P"+p.id);
            try{
                var box=root.AddComponent<BoxCollider>();box.size=p.size;
                box.center=p.kind=="Hull"?Vector3.zero:Vector3.up*p.size.y*.5f;
                MeshRenderer Geometry(string sourceName,string targetName)
                {
                    var imported=from.Find(sourceName);
                    var node=new GameObject(targetName);node.transform.SetParent(root.transform,false);
                    node.transform.localPosition=basis*imported.position;node.transform.localRotation=basis*imported.rotation;
                    node.transform.localScale=imported.lossyScale;
                    node.AddComponent<MeshFilter>().sharedMesh=imported.GetComponent<MeshFilter>().sharedMesh;
                    var renderer=node.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials=imported.GetComponent<MeshRenderer>().sharedMaterials.Select(m=>surfaces[m.name]).ToArray();
                    return renderer;
                }
                var detail=Geometry("Detail","SurfacePanels");var far=Geometry("Distant","LowDetailHull");
                if((detail.bounds.size-p.size).magnitude>.015f || (detail.bounds.center-box.center).magnitude>.015f)
                    throw new InvalidOperationException(p.id+" 导入尺寸 "+detail.bounds+" 目录 "+box.bounds);
                var group=root.AddComponent<LODGroup>();
                group.SetLODs(new[]{new LOD(.045f,new Renderer[]{detail}),new LOD(.001f,new Renderer[]{far})});group.RecalculateBounds();
                void Locator(string name,Vector3 position){
                    var t=new GameObject(name).transform;t.SetParent(root.transform,false);t.localPosition=position;
                }
                Locator("Mount",Vector3.zero);
                foreach(Transform t in from)if(t.name.StartsWith("Muzzle_"))Locator(t.name,basis*t.position);
                foreach(string child in new[]{"FlightBody","NozzleUnit"})if(from.Find(child)){
                    var extra=Geometry(child,child);
                    var offset=extra.bounds.center;extra.transform.localPosition-=offset;
                    extra.gameObject.SetActive(false);
                }
                if(p.kind=="Hull")foreach(var node in Yard.Sockets(p.id).Where(n=>n.id!="CORE"))Locator(node.id,node.position);
                PrefabUtility.SaveAsPrefabAsset(root,Root+p.model+".prefab");
                group.enabled=false;far.gameObject.SetActive(false);
                Portrait(root,p,256,Root+p.thumbnail+".png");Portrait(root,p,64,Root+p.icon+".png");
            }finally{Object.DestroyImmediate(root);}
        }
        // Static previews contain a uniform camera clear colour, including gaps between meshes.
        public static byte[] EncodePortrait(Texture2D source)
        {
            var pixels=source.GetPixels32();
            var clear=pixels[0];
            for(int i=0;i<pixels.Length;i++)
            {
                var p=pixels[i];
                if(p.r==clear.r && p.g==clear.g && p.b==clear.b) pixels[i].a=0;
            }
            var rgba=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false);
            try
            {
                rgba.SetPixels32(pixels);
                rgba.Apply();
                return rgba.EncodeToPNG();
            }
            finally { Object.DestroyImmediate(rgba); }
        }

        static void Portrait(GameObject go,Part part,int size,string path)
        {
            var preview=new PreviewRenderUtility();
            try {
                var copy=Object.Instantiate(go);preview.AddSingleGO(copy);
                var aim=copy.GetComponent<BoxCollider>().center;
                preview.camera.transform.position=aim+new Vector3(1.25f,1.05f,1.6f)*part.size.magnitude;
                preview.camera.nearClipPlane=.01f;preview.camera.farClipPlane=100f;preview.camera.transform.LookAt(aim);preview.camera.orthographic=true;preview.camera.orthographicSize=.60f*part.size.magnitude;
                preview.camera.clearFlags=CameraClearFlags.SolidColor;preview.camera.backgroundColor=new Color(.04f,.074f,.095f);
                preview.lights[0].intensity=2.5f;preview.lights[0].transform.rotation=Quaternion.Euler(35,-45,0);
                preview.lights[1].intensity=1.5f;preview.lights[1].transform.rotation=Quaternion.Euler(60,130,0);
                preview.ambientColor=Color.gray;preview.BeginStaticPreview(new Rect(0,0,size,size));
                preview.Render(true);var tex=preview.EndStaticPreview();System.IO.File.WriteAllBytes(path,EncodePortrait(tex));Object.DestroyImmediate(tex);
            }finally{preview.Cleanup();}
        }
    }
}
