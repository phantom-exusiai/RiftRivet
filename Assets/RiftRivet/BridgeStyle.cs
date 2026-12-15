using UnityEngine;

namespace RiftRivet
{
    public static class BridgeStyle
    {
        static GUISkin skin;
        public static GUIStyle Caption {get;private set;}
        public static GUIStyle ItemName {get;private set;}
        static Texture2D Texture(string name)=>Resources.Load<Texture2D>("Interface/"+name);
        public enum SceneArt { Dock, Cargo, Gate, Return }
        static Texture2D atlas, instruments, facilities;
        static GUIStyle shell;
        static Texture2D grid;
        public static void DrawConsole(Rect rect)
        {
            var screen=new Rect(rect.x+3, rect.y+3, rect.width-6, rect.height-6);
            GUI.DrawTextureWithTexCoords(screen,grid,new Rect(0,0,screen.width/64f,screen.height/64f));
            GUI.Box(rect,GUIContent.none,shell);
        }
        public static GUIStyle ListButton { get; private set; }

        public static void Rule(Rect rect, Color tint)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, tint * GUI.color, 0, 0);
        }

        static readonly Color[] QualityColors = {
            new Color(.48f,.54f,.58f), new Color(.24f,.65f,.41f), new Color(.22f,.51f,.85f),
            new Color(.64f,.36f,.81f), new Color(.92f,.60f,.20f)
        };

        public static Color Quality(int rarity) => QualityColors[Mathf.Clamp(rarity,0,QualityColors.Length-1)];

        public static void ItemBacking(Rect area,int rarity)
        {
            if(Event.current.type!=EventType.Repaint)return;
            Color accent=Quality(rarity);
            GUI.DrawTextureWithTexCoords(area,grid,new Rect(0,0,area.width/64f,area.height/64f));
            var wash=accent*.44f; wash.a=.48f;
            Rule(area,wash);
            Rule(new Rect(area.x,area.y,2,area.height),accent);
        }

        public static void ItemRow(string label,int rarity)
        {
            var area=GUILayoutUtility.GetRect(1,24,GUILayout.ExpandWidth(true));
            ItemBacking(area,rarity);
            GUI.Label(new Rect(area.x+7,area.y,area.width-8,area.height),label);
        }

        public static void PartPortrait(Part part,float height)
        {
            var area=GUILayoutUtility.GetRect(1,height,GUILayout.ExpandWidth(true));
            ItemBacking(area,part.rarity);
            GUI.DrawTexture(area,part.PreviewImage,ScaleMode.ScaleToFit);
        }

        public static bool FacilityTab(Rect rect,int index,string label,bool selected)
        {
            bool pressed=GUI.Button(rect,GUIContent.none,GUIStyle.none);
            float left=rect.center.x-34;
            GUI.DrawTextureWithTexCoords(new Rect(left,rect.center.y-18,36,36),facilities,
                new Rect((index%4)*.25f,index<4 ? .5f : 0,.25f,.5f));
            GUI.Label(new Rect(left+38,rect.center.y-12,36,26),label);
            if(selected || rect.Contains(Event.current.mousePosition))
                Rule(new Rect(rect.x+5,rect.yMax-3,rect.width-10,2),selected ? DeckView.Gold : DeckView.Cyan);
            return pressed;
        }
        public static void Instrument(Rect area,bool cargo)
        {
            GUI.DrawTextureWithTexCoords(area,instruments,new Rect(0,cargo ? 0 : .5f,1,.5f));
            GUILayout.BeginArea(new Rect(area.x+16,area.y+8,area.width*.66f-19,area.height-16));
        }
        // Bounds exclude the dividing lines painted into the four panoramas.
        static readonly int[] stripTop = { 2, 254, 473, 696 };
        static readonly int[] stripBottom = { 249, 468, 691, 939 };
        static GUIStyle title, subtitle;
        public static Rect BannerUV(float width,float height,SceneArt art)
        {
            int i=(int)art;
            float strip=stripBottom[i]-stripTop[i];
            float visibleWidth=Mathf.Min(1672,strip*width/height);
            float visibleHeight=Mathf.Min(strip,1672*height/width);
            return new Rect((1672-visibleWidth)*.65f/1672,1-(stripTop[i]+(strip+visibleHeight)*.5f)/941,
                visibleWidth/1672,visibleHeight/941);
        }
        public static void Banner(Rect area, SceneArt art, string heading, string detail = "")
        {
            var uv=BannerUV(area.width,area.height,art);
            GUI.DrawTextureWithTexCoords(area, atlas, uv);
            // Reserve a dark title plate over the left edge of the panorama.
            var shade = new Color(.025f,.065f,.085f,.88f);
            float cover = Mathf.Min(area.width, Mathf.Max(title.CalcSize(new GUIContent(heading)).x,
                subtitle.CalcSize(new GUIContent(detail)).x)+24);
            GUI.DrawTexture(new Rect(area.x,area.y,cover,area.height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill,true,0,shade * GUI.color,0,0);
            GUI.Label(new Rect(area.x+10,area.center.y-(detail.Length>0?22:15),area.width-16,30),heading,title);
            if(detail.Length>0) GUI.Label(new Rect(area.x+11,area.center.y+3,area.width-16,22),detail,subtitle);
        }
        public static void Apply()
        {
            if(!skin)
            {
                skin=Object.Instantiate(GUI.skin);
                atlas=Texture("SalvageAtlas");
                instruments=Texture("InstrumentAtlas");
                facilities=Texture("FacilityIcons");
                // Only the uniform rail between the 21-pixel corner brackets stretches.
                shell=new GUIStyle(GUIStyle.none){border=new RectOffset(21,21,21,21)};
                shell.normal.background=Texture("ConsoleShell");
                grid=Texture("ConsoleGrid");
                var font=Font.CreateDynamicFontFromOSFont(new[]{"PingFang SC","Microsoft YaHei","Noto Sans CJK SC","Arial Unicode MS"},16);
                if(font)skin.font=font;
                var normal=Texture("Button");var hover=Texture("Hover");var active=Texture("Active");
                skin.box.normal.background=Texture("Panel");skin.box.border=new RectOffset(12,12,12,12);
                foreach(var style in new[]{skin.button,skin.textField})
                {
                    style.normal.background=normal;style.hover.background=hover;style.active.background=active;
                    style.onNormal.background=active;style.onHover.background=active;style.onActive.background=active;style.onFocused.background=active;style.focused.background=hover;
                    style.border=new RectOffset(10,10,10,10);style.padding=new RectOffset(6,6,5,5);
                    style.fontSize=14;style.normal.textColor=new Color(.85f,.94f,.94f);
                }
                skin.label.fontSize=14;skin.label.normal.textColor=new Color(.82f,.89f,.89f);
                skin.label.wordWrap=true;
                ListButton=new GUIStyle(skin.label){
                    alignment=TextAnchor.MiddleLeft, padding=new RectOffset(5,5,3,3),
                    hover=skin.button.hover, active=skin.button.active, focused=skin.button.focused,
                    onNormal=skin.button.onNormal, onHover=skin.button.onHover, onActive=skin.button.onActive,
                    onFocused=skin.button.onFocused
                };
                title=new GUIStyle(skin.label){fontSize=21,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleLeft,padding=new RectOffset()};
                title.normal.textColor=new Color(.99f,.95f,.84f);
                subtitle=new GUIStyle(skin.label){fontSize=13,alignment=TextAnchor.MiddleLeft,padding=new RectOffset()};
                subtitle.normal.textColor=new Color(.95f,.78f,.53f);
                ItemName=new GUIStyle(skin.label){fontSize=13,alignment=TextAnchor.MiddleCenter,wordWrap=false,padding=new RectOffset()};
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
            float h=cam.orthographic ? 2*cam.orthographicSize : 2*transform.localPosition.z*Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f);
            float aspect=material.mainTexture.width/(float)material.mainTexture.height;
            h*=Mathf.Max(1,cam.aspect/aspect);transform.localScale=new Vector3(h*aspect,h,1);
        }
        void OnDestroy(){if(material)Destroy(material);}
    }
}
