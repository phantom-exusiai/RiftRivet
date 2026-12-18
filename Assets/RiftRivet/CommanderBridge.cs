using System;
using System.Linq;
using UnityEngine;
using Unity.XR.PXR;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using static RiftRivet.CommanderFleet;
using static RiftRivet.BridgePanel;

namespace RiftRivet
{
    public sealed partial class CommanderBridge : MonoBehaviour
    {
        readonly BridgeInput input = new();
        BridgeHandView leftView,rightView;
        readonly HeadsetTimings performance = new();
        Blueprint measured;
        ShipStats cachedStats;
        Profile lastProfile;
        BridgePanel ui;
        VoyageAudio sound;
        Camera eye;
        ProfileStore store;
        Profile Data => store.Current;
#if UNITY_EDITOR
        public Profile PreviewProfile => Data;
        public StarChart PreviewChart => chart;
        public CommanderBattle PreviewBattle => battle;
        public CabinRadio PreviewRadio => radio;
        public VoyageAudio PreviewSound => sound;
        public int PreviewGuide => guide;
        public void PreviewPointer(bool enabled,BridgeHand hand=default)
        {
            if(enabled!=input.SimulatedPointer) input.Reset();
            input.SimulatedPointer=enabled;
            input.right=hand;
            if(!enabled) input.pointer=default;
        }
#endif
        Blueprint Ship => Data.flagship;
        StarChart chart;
        CommanderBattle battle;
        Receipt receipt;
        Transform station, bench, radar, shipRoot;
        GameObject cursor, ghost;
        const float SocketReach=.042f;
        LineRenderer pointerBeam;
        int tab, page, yaw, sensitivity, motion;
        string group="全部";
        Profile listed;
        Part[] parts;
        bool locating, paused, suspended, snap, follow, options, dragging;
        // Older builds saved the snap default even when only unrelated preferences changed.
        const string SnapPreference="SnapTurnV2";
        string notice = "", selected, source, hoverSlot, lastError;
        Blueprint candidate;
        float orbit;
        readonly Transform[] anchors=new Transform[Capacity(4)+1];
        readonly Vector3[] handlePositions=new Vector3[Capacity(4)+1];
        readonly Transform[] fitted=new Transform[Capacity(4)+1];
        Material projection;
        Transform plinth;
        Material dial, columns;
        EngineGlow[] engines;
        Transform outlined;
        float zoom=1, tilt=34;
        bool orbiting;
        float ShipScale => SpatialAssembly ? .057f-.004f*Data.hullRank :
            zoom*(Data.hullRank switch {0=>.093f,1=>.055f,2=>.05f,3=>.042f,_=>.034f});
        void FrameDesktop()
        {
            if (BridgeInput.Headset) return;
            eye.fieldOfView=Mathf.Max(58,2*Mathf.Rad2Deg*Mathf.Atan(.79f/eye.aspect));
            var mouse=Mouse.current;
            if (input.pointer.valid || mouse==null || crossing!=Crossing.None || chart!=null || tab!=0 || selected!=null || suspended) { orbiting=false; return; }
            var ray=input.pointer.ray;
            Vector3 point=station.InverseTransformPoint(ray.GetPoint(1/Mathf.Max(.1f,ray.direction.z)));
            bool overShip=Mathf.Abs(point.x)<.37f && point.y>-.4f && point.y<.34f;
            var keyboard=Keyboard.current;
            if(keyboard!=null)
            {
                if(keyboard.equalsKey.wasPressedThisFrame || keyboard.numpadPlusKey.wasPressedThisFrame)
                    zoom=Mathf.Min(1.52f,zoom+.1f);
                if(keyboard.minusKey.wasPressedThisFrame || keyboard.numpadMinusKey.wasPressedThisFrame)
                    zoom=Mathf.Max(.68f,zoom-.1f);
            }
            if(overShip) zoom=Mathf.Clamp(zoom*Mathf.Exp(mouse.scroll.y.ReadValue()*.001f),.68f,1.52f);
            if(!mouse.leftButton.isPressed) orbiting=false;
            else if(input.pressed) orbiting=overShip;
            else if(orbiting)
            {
                var delta=mouse.delta.ReadValue();
                orbit+=delta.x*.38f;
                tilt=Mathf.Clamp(tilt+delta.y*.28f,14,75);
            }
        }
        Vector3 center;
        Quaternion facing;

        void Start()
        {
            store = new ProfileStore(Hangar.SavePath);
            eye = new GameObject("BridgeCamera").AddComponent<Camera>();
            eye.transform.SetParent(transform,false);
            eye.tag = "MainCamera";
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = Color.clear;
            eye.allowHDR = false;
            eye.nearClipPlane = .025f;
            eye.farClipPlane = 520;
            eye.gameObject.AddComponent<AudioListener>();
            if (BridgeInput.Headset)
            {
                eye.stereoTargetEye = StereoTargetEyeMask.Both;
                eye.GetUniversalAdditionalCameraData().allowXRRendering = true;
                eye.allowMSAA = true;
                gameObject.AddComponent<PXR_Manager>();
                leftView=new BridgeHandView(transform,true);
                rightView=new BridgeHandView(transform,false);
                Application.targetFrameRate = 72;
                Application.onBeforeRender += LatePose;
            }
            else eye.fieldOfView = Mathf.Max(58,2*Mathf.Rad2Deg*Mathf.Atan(.78f/eye.aspect));
            var light = new GameObject("HangarKey").AddComponent<Light>();
            light.transform.SetParent(transform,false);
            light.transform.rotation = Quaternion.Euler(48,145,0);
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            station = Root("FlightDeck",transform);
            bench = Root("Tabletop",station);
            BuildPlinth();
            radar = Root("TacticalGlobe",station);
            ui = new BridgePanel(station,input);
            sound=new VoyageAudio(transform);
            ui.Feedback=sound.Click;
            radio=new CabinRadio(transform);
            cursor = Mark(transform,"Pointer",Vector3.zero,.012f,BridgePanel.Aqua);
            snap = PlayerPrefs.GetInt(SnapPreference,0)==1;
            follow = PlayerPrefs.GetInt("Follow",0)==1;
            motion = PlayerPrefs.GetInt("Motion",1);
            sensitivity = PlayerPrefs.GetInt("Sensitivity",1);
            if(!BridgeInput.Headset) orbit=16;
            BuildSky();
            Dock();
        }
        static Transform Root(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }
        static GameObject Mark(Transform t,string name,Vector3 p,float size,Color tint)
            => DeckView.Marker(t,name,PrimitiveType.Sphere,p,Vector3.one*size,tint);
        void LatePose() => BridgeInput.Pose(eye);
        void OnDestroy()
        {
            radio?.Dispose();
            Application.onBeforeRender -= LatePose;
            BridgeInput.Passthrough(false);
            ui?.Dispose();
            leftView?.Dispose();
            rightView?.Dispose();
            if(dial) Destroy(dial);
            if(columns) Destroy(columns);
            if(projection) Destroy(projection);
            if (skyMat) Destroy(skyMat);
            stellar.Dispose();
            if(moteMaterial) Destroy(moteMaterial);
            cockpit?.Dispose();
            if (vaneMesh) Destroy(vaneMesh);
            if (gateFunnel) Destroy(gateFunnel);
            if (globeMaterial) Destroy(globeMaterial);
            if (lenses != null) foreach (var m in lenses) if (m) Destroy(m);
        }
        void LayoutPlinth(bool xr)
        {
            // The tabletop origin is the ship centre, 115 mm above the measured desk.
            plinth.localPosition=xr ? Vector3.down*.115f : new Vector3(0,-.125f,.10f);
            plinth.localScale=Vector3.one*(xr?.336f:.374f);
            plinth.localRotation=xr?Quaternion.identity:Quaternion.Euler(-6,0,0);
        }
        void BuildPlinth()
        {
            plinth=Root("AssemblyPlinth",bench);
            LayoutPlinth(SpatialAssembly);
            var metal=Resources.Load<Material>("PartMeshes/Graphite");
            var trim=Resources.Load<Material>("PartMeshes/Titanium");
            dial=new Material(Resources.Load<Shader>("AssemblyPlinth"));
            columns=new Material(dial);
            columns.SetFloat("_Veil",1);
            void Layer(string id,float y,float width,float height,Material material,Color tint)
            {
                var item=DeckView.Marker(plinth,id,PrimitiveType.Cylinder,Vector3.up*y,
                    new Vector3(width,height*.5f,width),tint);
                if(material)
                {
                    var renderer=item.GetComponent<Renderer>();
                    renderer.sharedMaterial=material;
                    renderer.SetPropertyBlock(null);
                }
            }
            Layer("Foot",.019f,1,.038f,metal,default);
            Layer("Edge",.041f,.965f,.008f,trim,default);
            Layer("Emitter",.052f,.921f,.014f,null,new Color(.05f,.73f,1));
            Layer("Housing",.074f,.978f,.03f,metal,default);
            Layer("CalibrationDial",.09f,.955f,.001f,dial,default);
            Layer("ProjectionField",.34f,.852f,.49f,columns,default);
        }
        void Place()
        {
            center = eye.transform.position;
            facing = Quaternion.Euler(0,eye.transform.eulerAngles.y,0);
            station.SetPositionAndRotation(center,facing);
            ui.root.localPosition = Vector3.forward;
            radar.localPosition = new Vector3(0,-.088f,.55f);
            radar.localScale = Vector3.one*.78f;
            bench.localPosition = new Vector3(0,-.06f,.62f);
        }
        // Tracking-space coordinates are valid for this session only.
        Pose? deskPose;
        void RememberDesk() => deskPose=new Pose(bench.position,station.rotation);
        void RestoreDesk()
        {
            Place();
            locating=SpatialAssembly && !deskPose.HasValue;
            if(SpatialAssembly && deskPose.HasValue)
            {
                station.rotation=deskPose.Value.rotation;
                bench.position=deskPose.Value.position;
            }
            BridgeInput.Passthrough(BridgeInput.Headset);
        }
        void Dock()
        {
            lessonStep=0;
            radio?.Close();
            radioPanel=false;
            StopTour();
            chart = null;
            receipt = null;
            battle = null;
            tab = page = 0;
            group = Ship.Hull==null ? "船体" : "全部";
            listed = null;
            options = false;
            notice = "";
            RestoreDesk();
            radar.gameObject.SetActive(false);
            ClearEnemies();
            DrawShip();
            input.Reset();
        }
        void Depart()
        {
            notice = Preflight(Ship,Data);
            if (notice != "") { sound.Cue("Deny"); return; }
            CancelFit();
            cruise = waypoint = 0;
            flightSpeed = Measure(Ship,Data).speed;
            Cross(Crossing.Launch);
        }
        void CancelFit()
        {
            RestoreGrab();
            if (ghost) { ghost.SetActive(false); Destroy(ghost); ghost=null; }
            if(outlined)
            {
                foreach(var child in outlined.GetComponentsInChildren<Renderer>())
                    if(child.name=="SelectionContour") child.enabled=false;
                outlined=null;
            }
            orbiting=false;
            selected = source = hoverSlot = lastError = null;
            candidate = null;
            dragging = false;
        }
        void Interrupt()
        {
            radio?.Silence();
            sound?.Explain(-1);
            leftView?.Show(default);
            rightView?.Show(default);
            if(crossing!=Crossing.None)
            {
                if(Launching) { launchGate.gameObject.SetActive(false); DrawShip(); }
                tunnel.gameObject.SetActive(false);
                crossing=Crossing.None;
            }
            if(movingTable) EndTableMove(true);
            suspended = true;
            if(cursor) ShowPointer(false);
            input.Reset();
            CancelFit();
            battle?.Abort();
            cruise = 0;
            if (chart != null) { chart.speed=0; chart.ResetSteering(); }
        }
        void OnApplicationPause(bool pause) { paused = pause; if (pause) Interrupt(); else if (eye) BridgeInput.Passthrough(chart==null); }
        void OnApplicationFocus(bool focus)
        {
            if (focus || !eye) return;
            if (BridgeInput.Headset || chart!=null || crossing!=Crossing.None) Interrupt();
            else { input.Reset(); CancelFit(); notice=""; }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime,.05f);
            if (paused) return;
            bool piloting=chart!=null && battle==null && crossing==Crossing.None && !suspended && !options && !radioPanel;
            bool tracked = input.Read(eye,piloting);
            if (!tracked && !locating && !suspended) Interrupt();
            if (suspended && !tracked) input.Reset();
            if (!tracked && locating) input.Reset();
            if (locating || suspended) Place();
            bool assembling=chart==null && !suspended && !locating && tab==0 && !options && crossing==Crossing.None;
            directFrame=assembling && SpatialAssembly && DirectAssembly();
            if(!assembling || !SpatialAssembly) ResetGrip();
            if(directFrame) ui.nearAssembly=true;
            else if(assembling && input.pointer.valid)
            {
                for(int k=0;k<=Capacity(Data.hullRank);k++)
                {
                    // With nothing selected, an empty socket has no near-field action.
                    if(!fitted[k] && selected==null) continue;
                    if((anchors[k].position-input.pointer.tip).sqrMagnitude<SocketReach*SocketReach) { ui.nearAssembly=true; break; }
                }
            }
            FrameDesktop();
            bool tabletop=SpatialAssembly && chart==null && !locating && !suspended && crossing==Crossing.None;
            // PICO composites passthrough behind the eye buffer. Shade only uncovered pixels.
            var background=tabletop?new Color(0,0,0,.8f):Color.clear;
            if(eye.backgroundColor!=background) eye.backgroundColor=background;
            // Anchor all dock panels to the measured table, including off-centre calibration.
            ui.root.localPosition=tabletop ? station.InverseTransformPoint(plinth.position)+new Vector3(0,.263f,.062f) : Vector3.forward;
            ui.root.localScale=Vector3.one*(tabletop?.54f:1);
            bool wasAtHelm=atHelm;
            atHelm=input.Helm(radar,piloting && tracked);
            if(wasAtHelm && !atHelm && chart!=null && lessonStep==0)
            {
                // Brake once on release, before processing a new click. Keep gate mooring intact.
                cruise=chart.speed=0;
                chart.ResetSteering();
            }
            ui.Begin();
            if (crossing!=Crossing.None && !suspended) Transit(dt);
            else if (locating)
            {
                ui.Info(0,.08f,.75f,.17f,$"桌面定位   /   {input.Progress:P0}\n双手张开，平放桌面，保持同高 1.2 秒",.029f);
                if (tracked && input.Locate(dt,out var point))
                {
                    bench.position = point + Vector3.up*.115f;
                    RememberDesk();
                    locating = suspended = false;
                    input.Reset();
                }
            }
            else if (suspended)
            {
                if (!tracked) ui.Info(0,0,.64f,.12f,"追踪暂停   /   请将手移回视野");
                else if (ui.Button(0,0,.48f,.09f,chart!=null?"继续航行":SpatialAssembly && deskPose.HasValue?"继续组装":"重新定位桌面",true))
                {
                    suspended = false;
                    if(chart==null) RestoreDesk();
                    input.Reset();
                }
            }
            else if (options) Comfort();
            else if (chart == null) BaseUI();
            else if (radioPanel) RadioPanel();
            else if (battle == null) Pilot(dt);
            else Fight(dt);
            bench.gameObject.SetActive(!locating && !suspended && (Launching || (crossing==Crossing.None && chart==null && tab==0 && !options)));
            plinth.gameObject.SetActive(crossing==Crossing.None);
            if(rack && crossing!=Crossing.None) rack.gameObject.SetActive(false);
            atHelm &= chart!=null && !options && !radioPanel && crossing==Crossing.None;
            leftView?.Show(input.left,atHelm);
            rightView?.Show(input.right,atHelm);
            Space();
            radio.Tick(sound.Speaking);
            sound.Mix(dt,chart==null?"Dock":battle==null || battle.Ended?"Orbit":"Battle"+battle.tier,
                chart==null || battle!=null || suspended?0:chart.speed/Mathf.Max(1,flightSpeed),radio.Music,radio.Talking,suspended || options);
            string stage = chart==null ? (Ship.mounts.Count>=10 ? "assembly" : null) :
                battle?.phase==CommanderBattle.Phase.Fighting ? (battle.wave==battle.Total ? "boss" :
                battle.enemies.Count>=5 ? "swarm" : null) : null;
            performance.Observe(options || suspended || locating ? null : stage ?? (chart!=null && battle==null ? "voyage" : null));
            ui.End();
            ShowPointer(tracked);
        }

        void ShowPointer(bool tracked)
        {
            var hand=input.pointer;
            bool show=tracked && hand.valid && hand.ray.direction.sqrMagnitude>.9f &&
                !locating && crossing==Crossing.None && !directFrame && !atHelm;
            cursor.SetActive(show);
            if(!show)
            {
                if(pointerBeam) pointerBeam.enabled=false;
                return;
            }
            if(!pointerBeam)
            {
                pointerBeam=Root("PointerBeam",transform).gameObject.AddComponent<LineRenderer>();
                pointerBeam.sharedMaterial=Resources.Load<Material>("FlightUnlit");
                pointerBeam.useWorldSpace=true;
                pointerBeam.positionCount=2;
                pointerBeam.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                DeckView.Tint(pointerBeam.gameObject,Aqua);
            }
            cursor.transform.position=ui.cursor;
            cursor.transform.localScale=Vector3.one*(ui.focus?.012f:.007f);
            var from=hand.tip;
            // With direct touch the fingertip itself is the target. Keep a contact dot there.
            pointerBeam.enabled=(ui.cursor-from).sqrMagnitude>.000004f;
            pointerBeam.startWidth=ui.focus?.0018f:.0011f;
            pointerBeam.endWidth=ui.focus?.0025f:.0015f;
            pointerBeam.SetPosition(0,from);
            pointerBeam.SetPosition(1,ui.cursor);
        }

        static readonly string[] Tabs = { "飞船组装","技能树","每日任务","出发" };
        static readonly int[] Facilities = { 0,3,4,5 };
        void BaseUI()
        {
            ui.Frame(-.61f,.431f,.286f,.115f);
            ui.Frame(.61f,.431f,.286f,.115f);
            ui.Label(-.616f,.45f,"RIFT RIVET",.038f,Aqua);
            ui.Label(-.616f,.407f,Classes[Data.hullRank]+"   /   LV.0"+(Data.hullRank+1),.019f,Muted);
            ui.Label(.606f,.449f,$"金币   {Data.ore}",.026f,Gold);
            ui.Label(.606f,.408f,$"击破 {Data.kills}     返航 {Data.returns}",.018f,Muted);
            for(int i=0;i<Tabs.Length;i++)
            {
                float x=(i-1.5f)*.225f;
                if(!SpatialAssembly) ui.Panel(x,x*32,.021f-Mathf.Abs(x)*.085f);
                if (ui.Button(x,.431f,.209f,.086f,Tabs[i],i==tab,true,.024f,Facilities[i]))
                {
                    CancelFit(); notice = "";
                    if (i==3) { Depart(); return; }
                    tab = i; page = 0;
                }
            }
            ui.Panel();
            if (tab==2)
            {
                var task=Progression.Read(Data,0,DateTime.UtcNow);
                ui.Frame(0,.039f,.84f,.484f);
                ui.Banner(0,.197f,.792f,.12f,BridgeStyle.SceneArt.Cargo);
                ui.Label(-.274f,.199f,"每日巡逻",.037f,Paper);
                ui.Instrument(0,.019f,.583f,true);
                ui.Label(-.103f,.049f,$"击败敌舰   {task.progress} / 1",.028f,Paper);
                ui.Label(-.103f,-.012f,$"奖励   {Progression.Rewards[0]} 金币",.024f,Gold);
                if (ui.Button(0,-.14f,.34f,.074f,task.claimed?"已领取":"领取奖励",true,!task.claimed))
                    notice=Progression.Claim(store,0,DateTime.UtcNow)?"已领取金币":"完成巡逻后领取";
            }
            else if (tab==1) Tree();
            else Workbench();
            ui.Panel();
            if(tab==0 && SpatialAssembly)
            {
                if(gripCue && gripCue.enabled)
                    ui.GrabLabel(gripCue.transform.position,eye.transform,notice,cueColor);
                else if(notice!="") ui.Info(0,.293f,.67f,.067f,notice,.0195f,notice!=GrabGuide);
            }
            else if (notice!="") ui.Info(0,-.452f,1.51f,.081f,notice,.022f,selected!=null || notice!=Guide);
        }

        void Tree()
        {
            int rank = Data.hullRank;
            ui.Frame(0,-.02f,1.268f,.733f);
            ui.Banner(0,.264f,1.22f,.12f,BridgeStyle.SceneArt.Dock);
            ui.Label(-.56f,.288f,"船体   /   "+Classes[rank],.029f,Gold,TextAnchor.MiddleLeft);
            ui.Label(-.56f,.24f,"小型飞船 6   →   护卫舰 10   →   巡洋舰 14   →   战列舰 18   →   超级星舰 22",.019f,Paper,TextAnchor.MiddleLeft);
            if (ui.Button(-.373f,.15f,.47f,.068f,rank==4?"船体已满级":$"扩建至 {Classes[rank+1]}    {Price(rank)} 金币",true,rank<4))
            {
                notice = Learn(store,null) ? "船体已扩建" : "金币不足";
                DrawShip();
            }
            ui.Label(.241f,.166f,"装备强化   10% → 20% → 30% → 40%",.021f,Aqua);
            ui.Label(.241f,.133f,"每级增加一次可抽次数     激光满级解锁双束",.018f,Muted);
            for(int i=0;i<8;i++)
            {
                var p = Catalog.Data.parts[page*8+i];
                int level = Level(Data,p.id);
                string price = level==3 ? "满级" : Price(level)+" 金币";
                if (ui.Button(i%2==0?-.308f:.308f,.047f-.098f*(i/2),.598f,.088f,
                    $"{p.name}     {Effect(p,level)}    /    {price}",level==3,level<3,.021f,part:p))
                    notice = Learn(store,p.id) ? p.name + " 已升级" : "金币不足";
            }
            Pages(0,-.33f,5);
        }
        void Pages(float x,float y,int total)
        {
            if (ui.Button(x-.103f,y,.093f,.058f,"上页",false,true,.019f)) page=(page+total-1)%total;
            ui.Label(x,y,$"{page+1} / {total}",.019f,Aqua);
            if (ui.Button(x+.103f,y,.093f,.058f,"下页",false,true,.019f)) page=(page+1)%total;
        }
        Vector3 HullScale => new(1.27f+Data.hullRank*.23f,1.1f,1.16f+Data.hullRank*.32f);
        void DrawShip()
        {
            if (shipRoot) { shipRoot.gameObject.SetActive(false); Destroy(shipRoot.gameObject); }
            shipRoot = Root("Flagship",bench);
            System.Array.Clear(fitted,0,fitted.Length);
            float unit=ShipScale;
            shipRoot.localScale = Vector3.one * unit;
            foreach(var m in Ship.mounts)
            {
                var p = Catalog.Find(m.part);
                if (p==null) continue;
                var pos = Position(m.socket);
                var body = Instantiate(Resources.Load<GameObject>(p.model),shipRoot,false);
                body.name = m.socket;
                body.transform.localPosition = pos;
                body.transform.localRotation = Quaternion.Euler(0,m.yaw,0);
                if (m.socket=="CORE")
                    body.transform.localScale = HullScale;
                else DeckView.Support(shipRoot,pos);
                if(p.kind=="Engine")
                    EngineGlow.Attach(body.transform,new Vector3(0,p.size.y*.48f,-p.size.z*.47f),1);
                if(body.TryGetComponent<LODGroup>(out var group)) group.ForceLOD(0);
            }
            engines=shipRoot.GetComponentsInChildren<EngineGlow>();
            for(int i=-1;i<Capacity(Data.hullRank);i++)
            {
                string key = i<0 ? "CORE" : "BAY"+i;
                fitted[i+1]=shipRoot.Find(key);
                mountedParts[i+1]=new Pick{part=Catalog.Find(Ship.At(key)?.part),model=fitted[i+1],slot=key};
                var socket=anchors[i+1]=Root("Anchor"+key,shipRoot);
                socket.localPosition=handlePositions[i+1]=SocketPoint(key);
                bool free=Ship.At(key)==null;
                var rim=Ring(socket,"SocketRing",free?.154f:.115f,Quaternion.Euler(90,0,0),free?Aqua:Gold);
                // LineRenderer width is world space even when its vertices are local.
                rim.GetComponent<LineRenderer>().widthMultiplier=.032f*unit;
                if(free)
                {
                    DeckView.Marker(socket,"PlusX",PrimitiveType.Cube,Vector3.zero,new Vector3(.165f,.027f,.027f),Aqua);
                    DeckView.Marker(socket,"PlusY",PrimitiveType.Cube,Vector3.zero,new Vector3(.027f,.165f,.027f),Aqua);
                }
                else Mark(socket,"SocketIndicator",Vector3.zero,.083f,Gold);
            }
        }
        Vector3 SocketPoint(string key)
        {
            var item=Catalog.Find(Ship.At(key)?.part);
            float height=item==null?.3f:Mathf.Max(.38f,item.size.y*.74f);
            return Position(key)+Vector3.up*height;
        }

        void Select(string id,string slot)
        {
            CancelFit();
            selected = id;
            source = slot;
            yaw = Ship.At(slot)?.yaw ?? 0;
            var p = Catalog.Find(id);
            if (p == null) { notice = "部件已失效，请拆下"; return; }
            if(slot!=null && (outlined=shipRoot.Find(slot)))
            {
                var edges=outlined.GetComponentsInChildren<Renderer>().Where(x=>x.name=="SelectionContour").ToArray();
                if(edges.Length==0) WorkbenchOutline.Attach(outlined);
                else foreach(var edge in edges) edge.enabled=true;
            }
            CreateProjection(p);
            dragging = true;
            notice = p.name + "   /   指向挂位松手，或再次点选确认";
        }
        void CreateProjection(Part p)
        {
            ghost = Instantiate(Resources.Load<GameObject>(p.model),shipRoot,false);
            ghost.name = "PlacementPreview";
            if(ghost.TryGetComponent<LODGroup>(out var lod)) lod.ForceLOD(0);
            if(!projection)
            {
                projection=new Material(Resources.Load<Shader>("Dock/FitProjection"));
                projection.SetFloat("_Hologram",1);
            }
            ghost.transform.localScale=p.kind=="Hull"?HullScale:Vector3.one;
            foreach(var renderer in ghost.GetComponentsInChildren<MeshRenderer>())
            {
                var slots=renderer.sharedMaterials;
                System.Array.Fill(slots,projection);
                renderer.sharedMaterials=slots;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        const string Guide="点选或抓取部件，放到青色挂位   /   金色表示已安装";
        void Workbench()
        {
            const float side=.548f;
            float wingAngle=SpatialAssembly?0:20;
            float wingDepth=SpatialAssembly?-.085f:.035f;
            ui.Panel(-side,-wingAngle,wingDepth);
            ui.Frame(-side,-.02f,.373f,.732f);
            ui.Banner(-side,.287f,.327f,.07f,BridgeStyle.SceneArt.Dock);
            ui.Label(-.656f,.287f,"部件库",.026f,Paper);
            shipRoot.localScale=Vector3.one*ShipScale;
            shipRoot.localRotation = Quaternion.Euler(SpatialAssembly?0:-tilt,0,0)*Quaternion.Euler(0,orbit,0);
            for(int i=0;i<=Capacity(Data.hullRank);i++)
            {
                var anchor=anchors[i];
                anchor.rotation=eye.transform.rotation;
                var point=shipRoot.TransformPoint(handlePositions[i]);
                // Shift the handle towards the eye on its own sightline, keeping the
                // pointer target on the same pixel even when the deck hides the ring.
                var offset=eye.transform.position-point;
                float lift=fitted[i]?ShipScale*.68f:0;
                anchor.position=point+offset.normalized*Mathf.Min(lift,offset.magnitude*.19f);
                anchor.localScale=Vector3.one;
            }
            for(int i=0;i<Groups.Length;i++)
            {
                string name=Groups[i];
                if(ui.Button(-side+(i%4-1.5f)*.084f,.212f-i/4*.063f,.077f,.054f,name,name==group,true,.020f))
                {
                    CancelFit();
                    notice="";
                    group=name;
                    listed=null;
                    page=0;
                }
            }
            if(listed!=Data)
            {
                parts=OwnedParts(Data,group);
                listed=Data;
            }
            int rows=SpatialAssembly?RackSize:4;
            int pages=Mathf.Max(1,(parts.Length+rows-1)/rows);
            page=Mathf.Clamp(page,0,pages-1);
            if(parts.Length==0) ui.Label(-side,-.067f,"暂无部件",.025f,Muted);
            for(int i=0;i<rows && page*rows+i<parts.Length;i++)
            {
                var p=parts[page*rows+i];
                string mounted=PartSource(p,out int count);
                string stock=count>0?$"库存 ×{count}":"已安装";
                if (ui.Button(-side,.108f-(i+.5f)*(.392f/rows),.327f,.392f/rows-.008f,p.name,selected==p.id,true,SpatialAssembly?.019f:.023f,
                    part:p,detail:$"{p.mass} MU      {stock}"))
                {
                    Select(p.id,mounted);
                }
            }
            if(pages>1) Pages(-side,-.33f,pages);
            DisplayRack();
            if (measured != (candidate??Ship) || lastProfile != Data)
            {
                measured = candidate??Ship;
                lastProfile = Data;
                cachedStats = Measure(measured,Data);
            }
            var stats = cachedStats;
            ui.Panel(side,wingAngle,wingDepth);
            ui.Frame(side,-.02f,.373f,.732f);
            ui.Instrument(side,.265f,.329f);
            ui.Label(.517f,.282f,Classes[Data.hullRank],.024f,Aqua);
            ui.Label(.517f,.246f,$"挂位   {Ship.mounts.Count(m=>m.socket!="CORE")} / {Capacity(Data.hullRank)}",.019f,Muted);
            ui.Label(side-.15f,.169f,"动力承载",.021f,Paper,TextAnchor.MiddleLeft);
            ui.Label(side+.15f,.169f,$"{stats.mass:0} / {stats.capacity} MU",.021f,Gold,TextAnchor.MiddleRight);
            ui.Gauge(side,.143f,.3f,stats.mass/Mathf.Max(1,stats.capacity),stats.mass>stats.capacity?Color.red:Gold);
            ui.Label(side,.108f,$"耐久 {stats.hp:0}     火力 {stats.atk:0}     航速 {stats.speed:0.0}",.019f,Paper);
            if(ui.Button(side,.042f,.32f,.067f,"旋转整船  45°")) orbit+=45;
            if(ui.Button(side,-.04f,.32f,.067f,"旋转组件  90°",false,selected!=null)) yaw=(yaw+90)%360;
            if(ui.Button(side,-.122f,.32f,.067f,"拆下选中部件",false,source!=null))
            {
                store.Change(p=>p.flagship.mounts.RemoveAll(m=>m.socket==source));
                sound.Cue("Lift");
                CancelFit(); DrawShip(); notice="部件已归库";
            }
            if(ui.Button(side,-.204f,.32f,.067f,"取消选择") || !directFrame && input.cancel)
            { CancelFit(); notice=""; return; }
            if(ui.Button(side,-.302f,.32f,.067f,SpatialAssembly?"重新定位":"重置视角"))
            {
                CancelFit(); orbit=0; zoom=1; tilt=34;
                if(SpatialAssembly)
                {
                    deskPose=null;
                    locating=true;
                    input.Reset();
                }
                return;
            }
            ui.Panel();
            if(directFrame) return;
            if (notice=="" || notice==Guide || notice==GrabGuide) notice=SpatialAssembly?GrabGuide:Guide;
            if(!SpatialAssembly && (notice==Guide || notice=="装配已保存"))
                ui.Label(0,.308f,"拖动空白处旋转    /    ＋ / － 调整大小",.019f,Paper);
            string hit=null;
            float nearest=float.MaxValue;
            var ray=input.pointer.ray;
            if(!ui.focus)
            for(int i=-1;i<Capacity(Data.hullRank);i++)
            {
                string key=i<0?"CORE":"BAY"+i;
                var socket=anchors[i+1];
                Vector3 pos=socket.position;
                float depth=Vector3.Dot(pos-ray.origin,ray.direction);
                float delta=ui.nearAssembly?float.MaxValue:Vector3.Distance(pos,ray.GetPoint(depth));
                if(input.pointer.valid) delta=Mathf.Min(delta,Vector3.Distance(pos,input.pointer.tip));
                // The visible part as well as its handle can be picked.
                var body=fitted[i+1];
                if(body && selected==null && !ui.nearAssembly)
                {
                    var part=Catalog.Find(Ship.At(key).part);
                    var center=ModelCenter(body,part);
                    var extent=Vector3.Scale(part.size,body.lossyScale)*.52f;
                    if(Point(input.pointer,center,body.rotation,extent,out var surface))
                    {
                        delta=Mathf.Min(delta,.008f+Vector3.Distance(ray.origin,surface)*.003f);
                        pos=surface;
                    }
                }
                float reach=BridgeInput.Headset?SocketReach:Mathf.Clamp(ShipScale*.48f,.017f,.046f);
                if((ui.nearAssembly || depth>=-.04f) && delta<reach && delta<nearest) { hit=key; nearest=delta; ui.cursor=pos; }
            }
            if(hit!=null) shipRoot.Find("Anchor"+hit).localScale=Vector3.one*1.38f;
            if(ui.consumed) return;
            if (selected==null)
            {
                if(hit!=null && input.pressed && Ship.At(hit) is Mount m) Select(m.part,hit);
                else return;
            }
            if (!ghost) return;
            if(hit==null) notice=Catalog.Find(selected).name+"   /   指向挂位松手，或再次点选确认";
            if (lastError==null || hit!=hoverSlot || ghost.transform.localRotation != Quaternion.Euler(0,yaw,0))
            {
                hoverSlot=hit;
                lastError=Fit(Data,selected,hit,yaw,source,out candidate);
                if(lastError!="") candidate=null;
                DeckView.Tint(ghost,hit==null || lastError==""?Aqua:Color.red);
            }
            ghost.transform.localRotation=Quaternion.Euler(0,yaw,0);
            ghost.transform.position=hit!=null ? shipRoot.TransformPoint(Position(hit)) :
                input.pointer.valid ? input.pointer.tip : ray.GetPoint(.65f);
            ghost.SetActive((hit!=null && (hit!=source || yaw!=Ship.At(source)?.yaw)) || (dragging && !ui.focus && hit==null));
            if(hit!=null)
            {
                notice=lastError=="" ? Catalog.Find(selected).name+"   /   已吸附，可确认" : lastError;
                if(candidate!=null && ((dragging && input.released && source!=hit) || (!dragging && input.pressed)))
                {
                    CommitFit();
                }
            }
            if(input.released) dragging=false;
        }
        void CommitFit()
        {
            store.Change(p=>p.flagship=candidate);
            CancelFit();
            DrawShip();
            notice="装配已保存";
            sound.Cue("Latch");
        }
    }
}
