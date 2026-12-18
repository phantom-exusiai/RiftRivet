using System.Collections.Generic;
using UnityEngine;

namespace RiftRivet
{
    // All artwork lives in the same metre-scale coordinates as the hand and ray targets.
    public sealed class BridgePanel
    {
        enum Style { Art, Console, Key, Gauge }
        class Surface
        {
            public MeshFilter filter;
            public Renderer renderer;
            public Vector4 layout, area;
            public Color accent;
            public Texture texture;
        }
        public readonly Transform root;
        public bool focus, consumed, nearAssembly;
        public System.Action<bool> Feedback;
        public Vector3 cursor;
        public static readonly Color Ink = new(.033f,.086f,.133f), Aqua = new(.39f,.94f,.97f),
            Gold = new(1,.75f,.32f), Muted = new(.61f,.76f,.79f), Paper = new(.93f,.96f,.97f);
        readonly Font font;
        readonly List<Surface> surfaces = new();
        readonly Dictionary<Vector2,Mesh> caps = new();
        Mesh flat;
        Quaternion rotation=Quaternion.identity;
        Vector3 offset;
        readonly List<TextMesh> captions = new();
        readonly MaterialPropertyBlock block = new();
        readonly BridgeInput input;
        readonly Material material;
        readonly Material textMaterial;
        internal readonly Material markerMaterial;
        readonly Texture2D shell, normal, active, hover, facilities, panorama, instruments;
        int used, written;
        static Texture2D Load(string name) => Resources.Load<Texture2D>("Interface/"+name);
        public BridgePanel(Transform parent, BridgeInput input)
        {
            this.input = input;
            root = new GameObject("HolographicConsole").transform;
            root.SetParent(parent,false);
            font = Resources.Load<Font>("RivetConsole");
            textMaterial = new Material(Resources.Load<Shader>("StereoText"));
            markerMaterial = new Material(textMaterial);
            markerMaterial.EnableKeyword("_OUTLINE");
            UpdateFont(font);
            Font.textureRebuilt+=UpdateFont;
            material = new Material(Resources.Load<Shader>("BridgeSurface"));
            material.SetTexture("_Grid",Load("ConsoleGrid"));
            shell=Load("ConsoleShell");
            normal=Load("Button");
            active=Load("Active");
            hover=Load("Hover");
            facilities=Load("FacilityIcons");
            panorama=Load("SalvageAtlas");
            instruments=Load("InstrumentAtlas");
        }
        void UpdateFont(Font changed)
        {
            if(changed==font) markerMaterial.mainTexture=textMaterial.mainTexture=font.material.mainTexture;
        }
        public void Dispose()
        {
            Font.textureRebuilt-=UpdateFont;
            Object.Destroy(textMaterial);
            Object.Destroy(markerMaterial);
            Object.Destroy(material);
            foreach(var mesh in caps.Values) Object.Destroy(mesh);
        }
        // Keep the drawing coordinates and the hit volume in the same local frame.
        public void Panel(float pivot=0,float yaw=0,float depth=0)
        {
            rotation=Quaternion.Euler(0,yaw,0);
            offset=new Vector3(pivot,0,depth)-rotation*new Vector3(pivot,0,0);
        }
        Vector3 Position(float x,float y,float z) => offset+rotation*new Vector3(x,y,z);

        Mesh Keycap(float w,float h)
        {
            var size=new Vector2(w,h);
            if(caps.TryGetValue(size,out var mesh)) return mesh;
            // Chamfered face, bevel and skirt. UV2 is the distance down the skirt.
            var vertices=new Vector3[24];
            var uv=new Vector2[24];
            var sides=new Vector2[24];
            var indices=new List<int>(114);
            for(int layer=0;layer<3;layer++)
            {
                float inset=layer==0?.003f:0, cut=layer==0?.005f:.007f;
                float a=w*.5f-inset,b=h*.5f-inset;
                Vector2[] ring={new(-a+cut,b),new(a-cut,b),new(a,b-cut),new(a,-b+cut),
                    new(a-cut,-b),new(-a+cut,-b),new(-a,-b+cut),new(-a,b-cut)};
                for(int i=0;i<8;i++)
                {
                    int k=layer*8+i,j=layer*8+(i+1)%8;
                    float z=layer==0?0:layer==1?.004f:.027f;
                    vertices[k]=new Vector3(ring[i].x/w,ring[i].y/h,z);
                    uv[k]=new Vector2(vertices[k].x+.5f,vertices[k].y+.5f);
                    sides[k]=new Vector2(z*1000,0);
                    if(layer>0) indices.AddRange(new[]{k-8,k,j,j,j-8,k-8});
                    else if(i>0 && i<7) indices.AddRange(new[]{0,i,i+1});
                }
            }
            mesh=new Mesh{name="BevelKey",vertices=vertices,uv=uv,uv2=sides,triangles=indices.ToArray()};
            caps.Add(size,mesh);
            return mesh;
        }
        public void Begin()
        {
            used = written = 0;
            Panel();
            focus = consumed = false;
            var ray=input.pointer.ray;
            // A miss still has a visible endpoint close to the console, without claiming focus.
            var plane=new Plane(root.forward,root.position-root.forward*.025f);
            float reach=plane.Raycast(ray,out float distance)?Mathf.Clamp(distance,.035f,1.2f):.7f;
            cursor=ray.GetPoint(reach);
        }
        public void End()
        {
            nearAssembly=false;
            for(int i=used;i<surfaces.Count;i++) surfaces[i].renderer.enabled=false;
            for(int i=written;i<captions.Count;i++)
                if(captions[i].gameObject.activeSelf) captions[i].gameObject.SetActive(false);
        }
        void Paint(float x,float y,float w,float h,float z,Texture tex,Style style,
            Color accent,float state=0,Rect uv=default)
        {
            if(used==surfaces.Count)
            {
                var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name="ConsoleSurface";
                var collider=quad.GetComponent<Collider>();
                collider.enabled=false;
                Object.Destroy(collider);
                quad.transform.SetParent(root,false);
                var renderer=quad.GetComponent<Renderer>();
                renderer.sharedMaterial=material;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                var filter=quad.GetComponent<MeshFilter>();
                flat=filter.sharedMesh;
                surfaces.Add(new Surface{renderer=renderer,filter=filter});
            }
            var s=surfaces[used++];
            var t=s.renderer.transform;
            s.renderer.enabled=true;
            var pos=Position(x,y,z);
            if(t.localRotation!=rotation) t.localRotation=rotation;
            if(t.localPosition!=pos) t.localPosition=pos;
            var layout=new Vector4(w,h,(int)style,state);
            var area=uv.width>0?new Vector4(uv.x,uv.y,uv.width,uv.height):new Vector4(0,0,1,1);
            if(s.texture==tex && s.layout==layout && s.area==area && s.accent==accent) return;
            s.filter.sharedMesh=style==Style.Key?Keycap(w,h):flat;
            t.localScale=new Vector3(w,h,1);
            block.SetTexture("_MainTex",s.texture=tex);
            block.SetVector("_Layout",s.layout=layout);
            block.SetVector("_Area",s.area=area);
            block.SetColor("_Tint",s.accent=accent);
            s.renderer.SetPropertyBlock(block);
        }
        public void Frame(float x,float y,float w,float h)
            => Paint(x,y,w,h,.008f,shell,Style.Console,Color.white);
        public void Gauge(float x,float y,float w,float value,Color tint)
            => Paint(x,y,w,.011f,0,Texture2D.whiteTexture,Style.Gauge,tint,Mathf.Clamp01(value));
        public void Banner(float x,float y,float w,float h,BridgeStyle.SceneArt art)
            => Paint(x,y,w,h,.003f,panorama,Style.Art,Color.white,0,BridgeStyle.BannerUV(w,h,art));
        public void Instrument(float x,float y,float w,bool cargo=false)
            => Paint(x,y,w,w/3,0,instruments,Style.Art,Color.white,0,new Rect(0,cargo?0:.5f,1,.5f));
        public void Icon(float x,float y,float size,Texture2D image,float z=-.003f)
            => Paint(x,y,size,size,z,image,Style.Art,Color.white);
        void Facility(float x,float y,float size,int index,float z)
            => Paint(x,y,size,size,z,facilities,Style.Art,Color.white,0,
                new Rect((index%4)*.25f,index<4?.5f:0,.25f,.5f));

        public void Label(float x,float y,string label,float size,Color color,TextAnchor anchor=TextAnchor.MiddleCenter,float z=-.005f)
        {
            if(written==captions.Count)
            {
                var text=new GameObject("Caption").AddComponent<TextMesh>();
                text.transform.SetParent(root,false);
                text.font=font;
                text.fontSize=48;
                text.characterSize=1;
                text.GetComponent<Renderer>().sharedMaterial=textMaterial;
                captions.Add(text);
            }
            var caption=captions[written++];
            if(!caption.gameObject.activeSelf) caption.gameObject.SetActive(true);
            if(caption.text!=label) caption.text=label;
            if(caption.color!=color) caption.color=color;
            if(caption.anchor!=anchor)
            {
                caption.anchor=anchor;
                caption.alignment=anchor==TextAnchor.MiddleLeft ? TextAlignment.Left :
                    anchor==TextAnchor.MiddleRight ? TextAlignment.Right : TextAlignment.Center;
            }
            var position=Position(x,y,z);
            if(caption.transform.localRotation!=rotation) caption.transform.localRotation=rotation;
            if(caption.transform.localPosition!=position) caption.transform.localPosition=position;
            var scale=Vector3.one*(size/4.8f);
            if(caption.transform.localScale!=scale) caption.transform.localScale=scale;
        }
        public static bool Point(BridgeHand hand,Vector3 center,Quaternion orientation,Vector3 half,out Vector3 hit,
            float proximity=.02f)
        {
            var inverse = Quaternion.Inverse(orientation);
            var box = new Bounds(Vector3.zero,half*2);
            if (hand.valid && box.SqrDistance(inverse*(hand.tip-center)) < proximity*proximity)
            { hit = hand.tip; return true; }
            var local = new Ray(inverse*(hand.ray.origin-center),inverse*hand.ray.direction);
            bool ok = box.IntersectRay(local,out var dist);
            hit = hand.ray.GetPoint(dist);
            return ok;
        }

        public bool Button(float x,float y,float w,float h,string label,bool selected=false,bool enabled=true,
            float size=.023f,int facility=-1,Part part=null,string detail=null)
        {
            Vector3 hit=default;
            float scale=root.lossyScale.x;
            bool over=(enabled || input.pressed) && !nearAssembly && !focus && Point(input.pointer,root.TransformPoint(Position(x,y,-.009f)),
                root.rotation*rotation,new Vector3(w*.5f,h*.5f,.016f)*scale,out hit,.003f);
            if(over && !enabled)
            {
                if(!consumed) Feedback?.Invoke(false);
                consumed=true;
                over=false;
            }
            if(over) { focus=true; cursor=hit; }
            float z=over ? (input.held?-.006f:-.026f) : selected?-.022f:-.018f;
            var texture=over?hover:selected?active:normal;
            Paint(x,y,w,h,z,texture,Style.Key,part==null?Color.clear:BridgeStyle.Quality(part.rarity),
                !enabled?-1:selected?2:over?1:0);
            var tint=over?Color.white:selected?Gold:enabled?Paper:Muted;
            if(part!=null)
            {
                float icon=h*.79f, left=x-w*.5f;
                Icon(left+.014f+icon*.5f,y,icon,part.Icon,z-.002f);
                float start=left+.029f+icon;
                Label(start,y+(detail==null?0:.015f),label,size,tint,TextAnchor.MiddleLeft,z-.003f);
                if(detail!=null) Label(start,y-.016f,detail,.018f,Muted,TextAnchor.MiddleLeft,z-.003f);
            }
            else
            {
                if(facility>=0)
                {
                    Facility(x-w*.31f,y,h*.8f,facility,z-.002f);
                    x+=w*.123f;
                }
                Label(x,y,label,size,tint,TextAnchor.MiddleCenter,z-.003f);
            }
            if(!over || !input.pressed || consumed) return false;
            consumed=true;
            Feedback?.Invoke(true);
            return true;
        }
        public void Info(float x,float y,float w,float h,string label,float size=.021f,bool warn=false)
        {
            Frame(x,y,w,h);
            Label(x,y,label,size,warn?Gold:Paper);
        }
        public void GrabLabel(Vector3 point,Transform eye,string caption,Color tint)
        {
            // A short tag above the held model stays legible when looking down at the desk.
            rotation=Quaternion.Inverse(root.rotation)*eye.rotation;
            float scale=root.lossyScale.x;
            float size=Mathf.Clamp(Vector3.Distance(point,eye.position)*.023f,.009f,.016f)/scale;
            offset=root.InverseTransformPoint(point+eye.up*.078f-eye.forward*.014f);
            float width=(caption.Length+2)*size;
            Frame(0,0,width,size*2.65f);
            Label(0,0,caption,size,tint);
            Panel();
        }
    }
}
