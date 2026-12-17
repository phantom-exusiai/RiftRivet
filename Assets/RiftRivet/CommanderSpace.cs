using System.Collections.Generic;
using UnityEngine;

namespace RiftRivet
{
    public sealed partial class CommanderBridge
    {
        Material skyMat, cabinMaterial, globeMaterial;
        Mesh cabinMesh;
        int cabinRank=-1;
        Material[] lenses;
        GameObject backdrop, sky, pulseRing, hull;
        GameObject[] gates, pips;
        Transform cosmos;
        int lastSector=-1;
        sealed class Contact
        {
            public GameObject craft, ping, beam, wake, flash;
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
        void BuildSky()
        {
            var shader=Resources.Load<Shader>("StarLens");
            cosmos=Root("StarSystem",transform);
            sky=Mark(cosmos,"CelestialSphere",Vector3.zero,790,Color.white);
            if(!BridgeInput.Headset)
            {
                BridgeStyle.DockScenery(eye);
                backdrop=eye.GetComponentInChildren<DockBackdrop>().gameObject;
            }
            skyMat=new Material(shader);
            skyMat.SetTexture("_Space",Resources.Load<Texture2D>("Interface/DeepNebula"));
            skyMat.SetTexture("_Orbit",Resources.Load<Texture2D>("Interface/OrbitalScenery"));
            sky.GetComponent<Renderer>().sharedMaterial=skyMat;
            gates=new GameObject[6]; pips=new GameObject[6]; lenses=new Material[2];
            var corona=Resources.Load<Shader>("GateCorona");
            for(int i=0;i<lenses.Length;i++)
            {
                lenses[i]=new Material(corona);
                lenses[i].SetFloat("_Jump",i);
                lenses[i].SetTexture("_Space",skyMat.GetTexture("_Space"));
            }
            for(int i=0;i<6;i++)
            {
                var color=StarChart.Colors[i];
                bool jump=i==StarChart.Warp;
                gates[i]=DeckView.Marker(cosmos,jump?"JumpGate":"CombatGate",PrimitiveType.Quad,Vector3.zero,Vector3.one,color);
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
            hull=Root("CockpitFrame",station).gameObject;
            cabinMesh=new Mesh();
            cabinMaterial=new Material(Resources.Load<Shader>("FlightCabin"));
            hull.AddComponent<MeshFilter>().sharedMesh=cabinMesh;
            var cabin=hull.AddComponent<MeshRenderer>();
            cabin.sharedMaterial=cabinMaterial;
            cabin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            pulseRing=Ring(radar,"Discharge",.15f,Quaternion.identity,Color.white);
        }
        GameObject Beam(Color color) => DeckView.Marker(cosmos,"Tracer",PrimitiveType.Cube,Vector3.zero,Vector3.one,color);
        static void Trace(GameObject beam,Vector3 from,Vector3 to)
        {
            beam.transform.localPosition=(from+to)*.5f;
            beam.transform.localRotation=Quaternion.LookRotation(to-from);
            beam.transform.localScale=new Vector3(.012f,.012f,(to-from).magnitude);
        }
        void ClearEnemies()
        {
            foreach(var c in contacts.Values) { Destroy(c.craft); Destroy(c.ping); Destroy(c.beam); }
            contacts.Clear();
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
                if(model.TryGetComponent<LODGroup>(out var lod)) lod.ForceLOD(e.formation>5?1:0);
                return model.transform;
            }
            var core=Part(root,(5+e.nation%6).ToString("D2"),Vector3.zero,1);
            Part(core,(1+e.nation%4).ToString("D2"),new Vector3(0,.45f,.25f),.91f);
            foreach(int side in new[]{-1,1})
            {
                var wing=Part(core,(27+e.nation%6).ToString("D2"),new Vector3(side*.84f,.18f,-.32f),1);
                wing.localRotation=Quaternion.Euler(0,side*16,side*(e.nation-4)*9);
                Part(core,(17+e.nation).ToString(),new Vector3(side*.82f,.22f,.56f),.86f);
                DeckView.Marker(core,"RunningLight",PrimitiveType.Cube,new Vector3(side*.83f,.43f,.78f),
                    new Vector3(.37f,.12f,.18f),tint);
                if(e.rank>=4) Part(core,"13",new Vector3(side*.93f,.29f,-.98f),.9f);
                if(e.rank>=7) Part(core,"28",new Vector3(side*1.22f,.18f,.04f),1);
            }
            var wake=Ring(root,"ArrivalArc",1.6f,Quaternion.Euler(90,0,0),tint);
            wake.GetComponent<LineRenderer>().widthMultiplier=.052f;
            var flash=Mark(root,"HullImpact",new Vector3(0,.2f,1.31f),.46f,BridgePanel.Gold);
            return new Contact { craft=root.gameObject,ping=Mark(radar,"Contact",Vector3.zero,.012f,tint),
                beam=Beam(new Color(1,.18f,.08f)),tint=tint,wake=wake,flash=flash };
        }
        void Space()
        {
            bool sailing=chart!=null;
            UpdateStreaks(suspended || options?0:Time.unscaledDeltaTime);
            if(sailing) SpaceDust();
            radar.localPosition=new Vector3(0,-.132f,.55f);
            radar.localScale=Vector3.one*(battle==null?.645f:.575f);
            globeMaterial.SetFloat("_Helm",atHelm?1:0);
            if(sailing)
            {
                if(cabinRank!=Data.hullRank)
                {
                    cabinRank=Data.hullRank;
                    CockpitMesh.Build(cabinMesh,cabinRank);
                }
                cabinMaterial.SetFloat("_Speed",chart.speed/Mathf.Max(1,flightSpeed));
                cabinMaterial.SetFloat("_Bearing",chart.yaw/360);
            }
            hull.SetActive(sailing);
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
            sky.transform.localRotation=sailing?chart.WorldToView:Quaternion.identity;
            int sector=chart?.sector??0;
            if(sector!=lastSector)
            {
                skyMat.SetFloat("_Theme",sector);
                skyMat.SetColor("_Tint",Color.HSVToRGB(Mathf.Repeat(.57f+sector*.163f,1),.67f,1));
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
            pulseRing.SetActive(false);
            if(battle==null || battle.Ended) { if(contacts.Count>0) ClearEnemies(); return; }
            expired.Clear();
            foreach(var pair in contacts) if(!battle.enemies.Contains(pair.Key)) expired.Add(pair.Key);
            foreach(var e in expired)
            {
                var c=contacts[e];
                Destroy(c.ping); Destroy(c.beam); contacts.Remove(e);
                Destroy(c.flash); Destroy(c.wake);
                Bursts(e.Position,e.Size*2.25f,e.boss,BridgePanel.Gold);
                c.craft.AddComponent<ShipBreakup>().Begin(new Vector3(e.angularSpeed*.05f,.35f,-1.4f),e.boss);
            }
            foreach(var e in battle.enemies)
            {
                if(!contacts.TryGetValue(e,out var c)) contacts.Add(e,c=Create(e));
                c.craft.transform.localPosition=e.Position;
                c.craft.transform.localRotation=Quaternion.LookRotation(-e.Position)*
                    Quaternion.Euler(22,10*Mathf.Sin(e.age),9*Mathf.Sin(e.age*1.8f+e.nation));
                c.craft.transform.localScale=Vector3.one*(e.Size*Mathf.Lerp(.035f,1,e.Entry));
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
                c.beam.SetActive(e.beam>0);
                if(e.beam>0) Trace(c.beam,e.Position,new Vector3(0,-.37f,1.08f));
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
