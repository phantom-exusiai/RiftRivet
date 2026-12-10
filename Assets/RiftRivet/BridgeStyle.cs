using UnityEngine;

namespace RiftRivet
{
    public static class BridgeStyle
    {
        static GUISkin skin;
        public static GUIStyle Caption {get;private set;}
        static Texture2D Texture(string name)=>Resources.Load<Texture2D>("Interface/"+name);
        public static void Apply()
        {
            if(!skin)
            {
                skin=Object.Instantiate(GUI.skin);
                var font=Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Microsoft YaHei","Noto Sans CJK SC","Arial Unicode MS"},16);
                if(font)skin.font=font;
                var normal=Texture("Button");var hover=Texture("Hover");var active=Texture("Active");
                skin.box.normal.background=Texture("Panel");skin.box.border=new RectOffset(12,12,12,12);
                foreach(var style in new[]{skin.button,skin.textField})
                {
                    style.normal.background=normal;style.hover.background=hover;style.active.background=active;
                    style.onNormal.background=active;style.onHover.background=hover;style.focused.background=hover;
                    style.border=new RectOffset(10,10,10,10);style.padding=new RectOffset(6,6,5,5);
                    style.fontSize=14;style.normal.textColor=new Color(.85f,.94f,.94f);
                }
                skin.label.fontSize=14;skin.label.normal.textColor=new Color(.82f,.89f,.89f);
                skin.label.wordWrap=true;
                Caption=new GUIStyle(skin.label){fontSize=11};Caption.normal.textColor=new Color(.56f,.75f,.78f);
            }
            GUI.skin=skin;GUI.backgroundColor=Color.white;GUI.contentColor=Color.white;
        }
        public static Material DockScenery(Camera cam)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Quad);go.name="OrbitalDock";
            Object.Destroy(go.GetComponent<Collider>());go.transform.SetParent(cam.transform,false);
            go.transform.localPosition=Vector3.forward*24;
            var image=Resources.Load<Texture2D>("HangarBackdrop");
            var mat=new Material(Resources.Load<Shader>("DockParallax"));mat.mainTexture=image;
            go.GetComponent<Renderer>().sharedMaterial=mat;
            var background=go.AddComponent<DockBackdrop>();background.cam=cam;background.material=mat;
            return mat;
        }
    }
    public class DockBackdrop:MonoBehaviour
    {
        public Camera cam;public Material material;
        void LateUpdate()
        {
            float h=2*cam.orthographicSize;
            float aspect=material.mainTexture.width/(float)material.mainTexture.height;
            h*=Mathf.Max(1,cam.aspect/aspect);transform.localScale=new Vector3(h*aspect,h,1);
        }
        void OnDestroy(){if(material)Destroy(material);}
    }
}
