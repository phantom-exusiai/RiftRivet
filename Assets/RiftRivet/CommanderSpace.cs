using System.Collections.Generic;
using UnityEngine;

namespace RiftRivet
{
    public sealed partial class CommanderBridge
    {
        Material skyMat, globeMaterial;
        Mesh gateFunnel;
        CockpitMesh cockpit;
        Material[] lenses;
        GameObject backdrop, pulseRing;
        Transform sky;
        readonly Transform[] landmarks=new Transform[5];
        GameObject[] gates, pips;
        Transform cosmos;
        int lastSector=-1;
        sealed class Contact
        {
            public GameObject craft, ping, wake, flash;
            public Transform port, starboard;
            public int shots;
            public Color tint;
            public int state=-1;
        }
        readonly Dictionary<Encounter,Contact> contacts=new();
        readonly List<Encounter> expired=new();
        GameObject Ring(Transform parent,string name,float radius,Quaternion rotation,Color tint)
        {
            var node=Root(name,parent);
            node.localRotation=rotation;
            var line=node.gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace=false;
            line.sharedMaterial=Resources.Load<Material>("FlightUnlit");
            line.widthMultiplier=.0016f;
            line.loop=true;
            line.positionCount=72;
            for(int i=0;i<72;i++)
                line.SetPosition(i,Quaternion.Euler(0,i*5,0)*Vector3.forward*radius);
            DeckView.Tint(line.gameObject,tint);
            return line.gameObject;
        }
        // Palette follows StarChart.Skies in groups of five.
        static readonly float[] skyHues={.60f,.026f,.55f,.095f,.53f, .76f,.63f,.43f,.57f,.074f, .11f,.043f,.94f,.87f,.49f};
        void BuildSky()
        {
            var shader=Resources.Load<Shader>("StarLens");
            cosmos=Root("StarSystem",transform);
            sky=Root("SectorSky",cosmos);
            if(!BridgeInput.Headset)
            {
                BridgeStyle.DockScenery(eye);
                backdrop=eye.GetComponentInChildren<DockBackdrop>().gameObject;
            }
            skyMat=new Material(shader);
            stellar.Sky(sky,skyMat);
            gates=new GameObject[6]; pips=new GameObject[6]; lenses=new Material[2];
            var corona=Resources.Load<Shader>("GateCorona");
            gateFunnel=WormholeVeil.Aperture();
            for(int i=0;i<lenses.Length;i++)
            {
                lenses[i]=new Material(corona);
                lenses[i].SetFloat("_Jump",i);
            }
            for(int i=0;i<6;i++)
            {
                var color=StarChart.Colors[i];
                bool jump=i==StarChart.Warp;
                gates[i]=DeckView.Marker(cosmos,jump?"JumpGate":"CombatGate",PrimitiveType.Quad,Vector3.zero,Vector3.one,color);
                gates[i].GetComponent<MeshFilter>().sharedMesh=gateFunnel;
                gates[i].GetComponent<Renderer>().sharedMaterial=lenses[jump?1:0];
                pips[i]=Mark(radar,"GateSignal",Vector3.zero,.012f,color);
            }
            Ring(radar,"Equator",.15f,Quaternion.identity,new Color(.16f,.54f,.65f));
            Ring(radar,"Latitude",.15f,Quaternion.Euler(90,0,0),new Color(.10f,.38f,.52f));
            Ring(radar,"Meridian",.15f,Quaternion.Euler(0,0,90),new Color(.12f,.46f,.59f));
            Ring(radar,"InnerRange",.075f,Quaternion.identity,new Color(.14f,.42f,.49f));
            Ring(radar,"OuterRange",.16f,Quaternion.identity,new Color(.27f,.82f,.86f));
            // A single repeated contour, including longer cardinal ticks.
            var scale=Ring(radar,"AzimuthScale",.16f,Quaternion.identity,BridgePanel.Aqua).GetComponent<LineRenderer>();
            scale.positionCount=216;
            for(int i=0;i<72;i++)
            {
                var axis=Quaternion.Euler(0,5*i,0)*Vector3.forward;
                scale.SetPosition(3*i,axis*.16f);
                scale.SetPosition(3*i+1,axis*(i%9==0?.141f:.154f));
                scale.SetPosition(3*i+2,axis*.16f);
            }
            globeMaterial=new Material(Resources.Load<Shader>("HelmGlobe"));
            Mark(radar,"HelmGlobe",Vector3.zero,.30f,Color.white).GetComponent<Renderer>().sharedMaterial=globeMaterial;
            Mark(radar,"OwnShip",Vector3.zero,.017f,BridgePanel.Gold);
            DeckView.Marker(radar,"Bow",PrimitiveType.Cube,Vector3.forward*.018f,new Vector3(.004f,.004f,.028f),BridgePanel.Gold);
            radar.localRotation=Quaternion.Euler(-28,0,0);
            cockpit=new CockpitMesh(station);
            pulseRing=Ring(radar,"Discharge",.15f,Quaternion.identity,Color.white);
        }
        void ClearEnemies()
        {
            foreach(var c in contacts.Values) { Destroy(c.craft); Destroy(c.ping); }
            contacts.Clear();
        }
        Mesh vaneMesh;
        Material[] vaneFinish;
        // A tapered, swept foil shared by the interceptors, rail fins and the four vanes on a raider.
        void Vane(Transform parent,Vector3 root,float roll,Vector3 size,int side)
        {
            if(!vaneMesh)
            {
                var vertices=new List<Vector3>();
                var shell=new List<int>();
                var trim=new List<int>();
                var section=new Vector2[]{new(-.5f,-.36f),new(-.36f,-.5f),new(.31f,-.5f),new(.5f,-.28f),
                    new(.5f,.25f),new(.23f,.5f),new(-.22f,.5f),new(-.5f,.32f)};
                Vector3 At(float x,int n)
                {
                    var p=section[n%8];
                    return new Vector3(x,p.x*(1-.73f*x),p.y*(1-.76f*x)-.87f*x*x);
                }
                void Face(List<int> indices,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
                {
                    int i=vertices.Count;
                    vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                    indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                    if(d!=a) { indices.Add(i); indices.Add(i+2); indices.Add(i+3); }
                }
                float[] spans={0,.32f,.57f,.7f,.78f,.88f,.97f,1};
                for(int j=0;j<8;j++)
                {
                    for(int i=1;i<spans.Length;i++)
                    {
                        float x=spans[i-1],y=spans[i];
                        Face(i==4 || j==5?trim:shell,At(x,j),At(x,j+1),At(y,j+1),At(y,j));
                    }
                    Face(shell,Vector3.zero,At(0,j+1),At(0,j),Vector3.zero);
                    var tip=new Vector3(1,0,-.87f);
                    Face(trim,tip,At(1,j),At(1,j+1),tip);
                }
                vaneMesh=new Mesh{name="SweptVane",subMeshCount=2};
                vaneMesh.SetVertices(vertices);
                vaneMesh.SetTriangles(shell,0);
                vaneMesh.SetTriangles(trim,1);
                vaneMesh.RecalculateNormals();
                vaneFinish=new[]{Resources.Load<Material>("PartMeshes/Graphite"),Resources.Load<Material>("PartMeshes/Amber")};
            }
            var vane=Root("ArmoredVane",parent);
            vane.localPosition=root;
            vane.localRotation=Quaternion.Euler(0,0,side*roll);
            vane.localScale=new Vector3(side*size.x,size.y,size.z);
            vane.gameObject.AddComponent<MeshFilter>().sharedMesh=vaneMesh;
            var renderer=vane.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=vaneFinish;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Contact Create(Encounter e)
        {
            Color tint=Color.HSVToRGB(e.nation*.097f,.72f,1);
            var root=Root("Hostile_"+e.nation+"_"+e.rank,cosmos);
            // Keep the original materials. Nation and rank change the silhouette and lights.
            Transform Part(Transform parent,string id,Vector3 pos,float scale)
            {
                var model=Instantiate(Resources.Load<GameObject>(Catalog.Find(id).model),parent,false);
                model.transform.localPosition=pos;
                model.transform.localScale=Vector3.one*scale;
                if(model.TryGetComponent<LODGroup>(out var lod)) lod.ForceLOD(0);
                return model.transform;
            }
            var contact=new Contact {craft=root.gameObject,tint=tint,ping=Mark(radar,"Contact",Vector3.zero,.012f,tint)};
            // The silhouette, gun model and firing ports share the same loadout.
            var hullId=e.weapon switch {
                Encounter.Arsenal.Burst=>"05",Encounter.Arsenal.Lance=>"07",Encounter.Arsenal.Scatter=>"08",
                Encounter.Arsenal.Arc=>"06",_=>"10"};
            var gunId=e.weapon switch {
                Encounter.Arsenal.Burst=>"17",Encounter.Arsenal.Lance=>"22",Encounter.Arsenal.Scatter=>"18",
                Encounter.Arsenal.Arc=>"21",_=>"26"};
            var spine=Part(root,hullId,Vector3.zero,1);
            Part(root,(1+e.nation%4).ToString("D2"),new Vector3(0,.38f,-.21f),e.boss?.93f:.68f);
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 mount;
                switch(e.weapon)
                {
                    case Encounter.Arsenal.Burst:
                        Vane(spine,new Vector3(.28f*side,.21f,.24f),-13,new Vector3(1.54f,.21f,1.16f),side);
                        var swept=Part(root,"27",new Vector3(side*.79f,.14f,-.3f),1.1f);
                        swept.localRotation=Quaternion.Euler(0,-side*32,side*18);
                        mount=new Vector3(side*.69f,.22f,.44f);
                        break;
                    case Encounter.Arsenal.Lance:
                        Vane(spine,new Vector3(side*.46f,.22f,.21f),79,new Vector3(1.62f,.31f,.94f),side);
                        var fin=Part(root,"28",new Vector3(side*.48f,.52f,-.41f),1.24f);
                        fin.localRotation=Quaternion.Euler(12,0,side*74);
                        mount=new Vector3(side*.33f,.25f,.75f);
                        break;
                    case Encounter.Arsenal.Scatter:
                        Part(root,"30",new Vector3(side*.78f,.14f,.24f),1.28f);
                        Part(root,"13",new Vector3(side*.8f,.14f,-.79f),1.08f);
                        mount=new Vector3(side*.84f,.36f,.59f);
                        break;
                    case Encounter.Arsenal.Arc:
                        for(int deck=-1;deck<=1;deck+=2)
                        {
                            Vane(spine,new Vector3(side*.42f,.18f,.14f),deck*37,new Vector3(1.39f,.24f,.97f),side);
                            Part(root,"27",new Vector3(side*.83f,.2f+deck*.35f,-.22f),1.18f)
                                .localRotation=Quaternion.Euler(0,side*8,side*deck*36);
                        }
                        mount=new Vector3(side*.96f,.23f,.38f);
                        break;
                    default:
                        Vane(spine,new Vector3(side*.76f,.24f,.2f),49,new Vector3(1.31f,.47f,.96f),side);
                        Part(root,"08",new Vector3(side*1.03f,.14f,-.38f),.94f);
                        Part(root,"32",new Vector3(side*1.37f,.36f,-.09f),1.1f);
                        Part(root,"13",new Vector3(side*1.05f,.18f,-1.25f),1.08f);
                        mount=new Vector3(side*1.06f,.53f,.41f);
                        break;
                }
                var gun=Part(root,gunId,mount,e.boss?1.25f:.94f);
                var muzzle=gun.Find("Muzzle_01") ?? gun;
                if(side<0) contact.port=muzzle; else contact.starboard=muzzle;
                Mark(root,"NavigationLight",mount+Vector3.up*.31f,.145f,tint);
            }
            contact.wake=Ring(root,"ArrivalArc",1.6f,Quaternion.Euler(90,0,0),tint);
            contact.wake.GetComponent<LineRenderer>().widthMultiplier=.052f;
            contact.flash=Mark(root,"HullImpact",new Vector3(0,.2f,1.31f),.46f,BridgePanel.Gold);
            return contact;
        }
        LineRenderer palmBar,helmArrow;
        static readonly Color HelmAmber=new(1,.56f,.105f);
        LineRenderer GuideLine(string id,int count,float width,Color tint)
        {
            var line=Root(id,station).gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace=false;
            line.sharedMaterial=Resources.Load<Material>("FlightUnlit");
            line.widthMultiplier=width;
            line.positionCount=count;
            line.numCapVertices=4;
            line.numCornerVertices=4;
            DeckView.Tint(line.gameObject,tint);
            return line;
        }

        void HelmDisplay()
        {
            if(!atHelm)
            {
                if(palmBar) palmBar.enabled=helmArrow.enabled=false;
                return;
            }
            if(!palmBar)
            {
                palmBar=GuideLine("PalmAxis",2,.0025f,HelmAmber);
                helmArrow=GuideLine("HelmDirection",5,.004f,BridgePanel.Gold);
            }
            palmBar.enabled=helmArrow.enabled=true;
            // Radar plan view. Centre the palm midpoint on the ship and map forward to up.
            var centre=new Vector3(0,-.096f,.44f);
            var normal=input.PalmForward;
            var forward=new Vector3(normal.x,normal.z,0).normalized;
            var across=new Vector3(forward.y,-forward.x,0);
            var tip=centre+forward*.054f;
            palmBar.SetPosition(0,centre-across*.05f);
            palmBar.SetPosition(1,centre+across*.05f);
            helmArrow.SetPosition(0,centre);
            helmArrow.SetPosition(1,tip);
            helmArrow.SetPosition(2,tip-forward*.013f+across*.010f);
            helmArrow.SetPosition(3,tip);
            helmArrow.SetPosition(4,tip-forward*.013f-across*.010f);
            string action=input.throttle>0?"前进":input.throttle<0?(lessonStep==0 && chart.speed>0?"反推制动":"后退"):
                input.left.open && input.right.open?"请将掌心朝前":
                Mathf.Abs(normal.x)>.12f?(normal.x>0?"右转":"左转"):
                Mathf.Abs(normal.y)>.12f?(normal.y>0?"抬头":"低头"):"保持航向";
            ui.Panel(depth:-.56f);
            ui.Label(0,-.135f,"手动接管",.013f,HelmAmber);
            ui.Label(0,-.151f,action,.011f,BridgePanel.Gold);
            ui.Panel();
        }

        void Space()
        {
            bool sailing=chart!=null;
            UpdateStreaks(suspended || options?0:Time.unscaledDeltaTime);
            if(sailing) SpaceDust();
            radar.localPosition=new Vector3(0,-.132f,.55f);
            radar.localScale=Vector3.one*(battle==null?.645f:.575f);
            globeMaterial.SetFloat("_Helm",atHelm?1:0);
            HelmDisplay();
            cockpit.Display(Data.hullRank,sailing,sailing?chart.speed/Mathf.Max(1,flightSpeed):0,
                sailing?chart.yaw/360:0);
            if(backdrop) backdrop.SetActive(!sailing);
            cosmos.gameObject.SetActive(sailing);
            bool inControl=!radioPanel && (battle==null || battle.phase==CommanderBattle.Phase.Fighting);
            radar.gameObject.SetActive(sailing && !options && !suspended && inControl);
            if(sailing && !suspended)
            {
                var target=follow?Quaternion.Euler(0,eye.transform.eulerAngles.y,0):facing;
                station.rotation=Quaternion.Slerp(station.rotation,target,Time.deltaTime*3);
                station.position=follow?eye.transform.position:center;
            }
            cosmos.SetPositionAndRotation(station.position,station.rotation);
            sky.position=eye.transform.position;
            sky.localRotation=sailing?chart.WorldToView:Quaternion.identity;
            int sector=chart?.sector??0;
            if(sailing && sector!=lastSector)
            {
                skyMat.SetFloat("_Theme",sector);
                skyMat.SetColor("_Tint",Color.HSVToRGB(skyHues[sector],.78f,1));
                if(lastSector>=0) landmarks[lastSector%5].gameObject.SetActive(false);
                int style=sector%5;
                var landmark=landmarks[style];
                if(!landmark)
                {
                    landmark=landmarks[style]=Root("Landmark"+style,sky);
                    stellar.Landscape(landmark,style);
                }
                landmark.gameObject.SetActive(true);
                var bearing=Quaternion.Euler(-17+sector%3*5,sector<5?32:sector<10?-42:48,-24+sector*9);
                landmark.localPosition=bearing*Vector3.forward*340;
                landmark.localRotation=bearing;
                landmark.localScale=Vector3.one*(style==3?132:187);
                if(style==0) landmark.localRotation*=Quaternion.Euler(49,0,0);
                lastSector=sector;
            }
            for(int i=0;i<6;i++)
            {
                bool visible=sailing && battle==null && chart.Local(i).magnitude<=StarChart.Scan;
                gates[i].SetActive(visible);
                pips[i].SetActive(visible);
                if(!visible) continue;
                Vector3 delta=chart.Local(i);
                gates[i].transform.localPosition=delta;
                if(delta.sqrMagnitude>.0001f)
                    gates[i].transform.localRotation=Quaternion.LookRotation(delta,Mathf.Abs(delta.normalized.y)>.999f?Vector3.forward:Vector3.up);
                gates[i].transform.localScale=Vector3.one*Mathf.Min(14,delta.magnitude*.69f);
                pips[i].transform.localPosition=delta.normalized*(.025f+.12f*delta.magnitude/StarChart.Scan);
                pips[i].transform.localScale=Vector3.one*(i==waypoint?.019f:.011f);
            }
            ShowSights(sailing && battle==null);
            ShowMarkers(sailing && lessonStep==0 && battle==null && !suspended && !options && !radioPanel && crossing==Crossing.None);
            pulseRing.SetActive(false);
            if(battle==null || battle.Ended) { if(contacts.Count>0) ClearEnemies(); return; }
            expired.Clear();
            foreach(var pair in contacts) if(!battle.enemies.Contains(pair.Key)) expired.Add(pair.Key);
            foreach(var e in expired)
            {
                var c=contacts[e];
                Destroy(c.ping); contacts.Remove(e);
                Destroy(c.flash); Destroy(c.wake);
                Bursts(e.Position,e.Size*2.25f,e.boss,BridgePanel.Gold);
                c.craft.AddComponent<ShipBreakup>().Begin(Vector3.ClampMagnitude(e.Velocity,5),e.boss);
            }
            foreach(var e in battle.enemies)
            {
                if(!contacts.TryGetValue(e,out var c)) contacts.Add(e,c=Create(e));
                c.craft.transform.localPosition=e.Position;
                var towards=-e.Position.normalized;
                var strafe=Vector3.ProjectOnPlane(e.Velocity,towards);
                c.craft.transform.localRotation=Quaternion.LookRotation(towards+Vector3.ClampMagnitude(strafe*.035f,.72f))*
                    Quaternion.Euler(17,13*Mathf.Sin(e.age*.71f+e.slot),12*Mathf.Sin(e.age*1.8f+e.nation));
                c.craft.transform.localScale=Vector3.one*e.Size;
                c.wake.SetActive(e.Entry<1);
                c.wake.transform.localScale=Vector3.one*Mathf.Lerp(2.7f,.64f,e.Entry);
                c.flash.SetActive(e.flash>0);
                c.ping.transform.localPosition=e.Signal;
                bool locked=e==battle.Target;
                int state=e.flash>0?4:e.Warning?3:e.Weak?2:locked?1:0;
                if(c.state!=state)
                {
                    var tint=state==4?Color.white:state==3?Color.red:state==2?BridgePanel.Aqua:state==1?BridgePanel.Gold:c.tint;
                    DeckView.Tint(c.ping,tint);

                    c.state=state;
                }
                c.ping.transform.localScale=Vector3.one*(locked?.021f:.013f);
                if(c.shots!=e.shots)
                {
                    c.shots=e.shots;
                    EnemyFire(e,cosmos.InverseTransformPoint(c.port.position),cosmos.InverseTransformPoint(c.starboard.position));
                }
                if(e.Warning && e.beam<=0)
                {
                    c.flash.SetActive(true);
                    c.flash.transform.localScale=Vector3.one*(.25f+.26f*Mathf.Sin(e.clock*18)*Mathf.Sin(e.clock*18));
                }
            }
            pulseRing.SetActive(battle.pulse>0);
            pulseRing.transform.localScale=Vector3.one*Mathf.Clamp01(1-2*battle.pulse);
        }
    }
}
