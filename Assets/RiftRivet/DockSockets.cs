using System;
using System.Linq;
using UnityEngine;

namespace RiftRivet
{
    public partial class Hangar
    {
        sealed class DockTarget
        {
            public Socket node;
            public Mount occupant;
            public string error;
            public bool matching,linked;
        }

        DockTarget[] dockTargets=Array.Empty<DockTarget>();
        DockTarget hovered;
        GameObject tooling;
        string selectionHint;
        DockTarget singleAvailable;
        Mount inspectOccupant;
        static GameObject coupler;
        static Material[] couplerSurfaces;
        static readonly Color Brass=new Color(.96f,.70f,.30f), Steel=new Color(.72f,.79f,.81f);

        static string SlotName(string id)=>id switch {
            "CORE"=>"船架基座","COCKPIT"=>"座舱接口","ENGINE"=>"主引擎座","WEAPON"=>"主武器槽","AUX"=>"副武器槽",
            "ENGINE_L"=>"左引擎座","ENGINE_R"=>"右引擎座","WING_L"=>"左翼武器槽","WING_R"=>"右翼武器槽",
            "ARMOR_L"=>"左舷装甲座","ARMOR_R"=>"右舷装甲座","ARMOR_FRONT"=>"舰艏装甲座","UTILITY"=>"背部设备槽",
            "UTILITY_LOW"=>"腹部设备槽","POWER"=>"供能接口","CARGO"=>"货舱接口","THRUSTER_FL"=>"左前喷口座",
            "THRUSTER_FR"=>"右前喷口座","THRUSTER_RL"=>"左后喷口座","THRUSTER_RR"=>"右后喷口座",_=>id};

        static string SocketMessage(string message)
        {
            int firstSpace=message.IndexOf(' ');
            return firstSpace<0?message:SlotName(message.Substring(0,firstSpace))+message.Substring(firstSpace);
        }

        void ClearTooling()
        {
            if(tooling){tooling.SetActive(false);Destroy(tooling);}
            tooling=null;hovered=null;singleAvailable=null;inspectOccupant=null;dockTargets=Array.Empty<DockTarget>();
        }
        string FitError(Mount mount)=>Ship.Hull==null && mount.socket!="CORE"?"请先安装船架":Yard.Check(Ship,mount,moving);
        void UpdateTooling()
        {
            ClearTooling();
            if(candidate==null||page!=0)return;
            var part=Catalog.Find(candidate.part);
            dockTargets=Yard.Sockets(Ship.Hull).Select(node=>{
                var probe=candidate.Copy();probe.socket=node.id;
                bool matching=Yard.Matches(part,node)&&Yard.IsStart(part,node);
                var footprint=matching?Yard.Occupied(probe).ToArray():new[]{node.id};
                return new DockTarget{node=node,error=FitError(probe),matching=matching,
                    occupant=Ship.mounts.FirstOrDefault(m=>m!=moving&&Yard.Occupied(m).Intersect(footprint).Any())};
            }).ToArray();
            tooling=new GameObject("DockFixtures");tooling.transform.SetParent(display.transform,false);
            var available=dockTargets.Where(t=>t.error=="").ToArray();
            singleAvailable=available.Length==1?available[0]:null;
            foreach(var target in available){
                var probe=candidate.Copy();probe.socket=target.node.id;
                foreach(var location in Yard.Occupied(probe)){
                    var t=Array.Find(dockTargets,item=>item.node.id==location);
                    if(t==null||tooling.transform.Find("Coupler_"+location))continue;
                    t.linked=location!=target.node.id;
                    AddCoupler(t.node);
                }
            }
            var blocked=dockTargets.FirstOrDefault(t=>t.matching&&t.occupant!=null);
            if(available.Length==0)inspectOccupant=blocked?.occupant;
            var related=dockTargets.FirstOrDefault(t=>t.matching);
            selectionHint=available.Length>0?"将"+part.name+"移到带加号的安装座，松开左键安装":
                Ship.Hull==null?"请先从目录选择船架":blocked!=null?OccupiedHint(blocked):
                related!=null?SlotName(related.node.id)+" · "+related.error:"当前船架没有匹配接口";
            Notice=selectionHint;
        }
        void AddCoupler(Socket node)
        {
            if(!coupler){
                coupler=Resources.Load<GameObject>("Dock/DockCoupler");
                couplerSurfaces=coupler.GetComponentInChildren<MeshRenderer>().sharedMaterials
                    .Select(m=>Resources.Load<Material>("PartMeshes/"+m.name)).ToArray();
            }
            var model=Instantiate(coupler,tooling.transform,false);
            model.name="Coupler_"+node.id;model.transform.localPosition=node.position;
            model.GetComponentInChildren<MeshRenderer>().sharedMaterials=couplerSurfaces;
            if(Ship.Hull!=null&&node.id!="CORE")DeckView.Support(tooling.transform,node.position-Vector3.up*.12f);
        }
        string OccupiedHint(DockTarget t)=>SlotName(t.occupant.socket)+"已装"+Catalog.Find(t.occupant.part).name+"，可查看已装部件";
        Vector2 Project(Socket s)=>view.WorldToScreenPoint(display.transform.TransformPoint(s.position));
        DockTarget PickTarget(Vector2 mouse)
        {
            DockTarget picked=null;float best=float.PositiveInfinity;
            foreach(var t in dockTargets){
                float distance=Vector2.Distance(mouse,Project(t.node))/Scale;
                if(distance>38)continue;
                // Give a usable socket precedence only where hit regions nearly coincide.
                float score=distance+(t.error==""?0:t.matching?4:8);
                if(score<best){picked=t;best=score;}
            }
            return picked;
        }
        void HidePreview()
        {
            hovered=null;candidate.socket="";
            if(ghost)ghost.SetActive(false);
            Notice=selectionHint;
        }
        static void Bar(float x,float y,float w,float h,Color tint)
        {
            var old=GUI.color;GUI.color=tint;GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);GUI.color=old;
        }
        void DrawTargets()
        {
            if(candidate==null||page!=0)return;
            foreach(var t in dockTargets){
                if(t.error!=""&&!t.linked&&(!t.matching||t.occupant==null)&&t!=hovered)continue;
                var pixel=Project(t.node);
                float x=pixel.x/Scale,y=(Screen.height-pixel.y)/Scale;
                if(x<246||x>W-275||y<88||y>H-91)continue;
                bool free=t.error=="";
                Color color=free?Brass:t.linked||t.occupant!=null?Steel:new Color(1,.42f,.26f);
                float r=free||t.linked?25:15;
                for(int sx=-1;sx<=1;sx+=2)for(int sy=-1;sy<=1;sy+=2){
                    Bar(x+sx*r-(sx>0?6:0),y+sy*r,7,2,color);
                    Bar(x+sx*r,y+sy*r-(sy>0?6:0),2,7,color);
                }
                Bar(x-4,y-1,9,2,color);
                if(free)Bar(x-1,y-4,2,9,color);
                if(t!=hovered&&(hovered!=null||t!=singleAvailable))continue;
                string state=free?"松开左键安装":t.linked?"随起始座联动":t.matching&&t.occupant!=null?"已装"+Catalog.Find(t.occupant.part).name:t.error;
                var label=t==hovered?SlotName(t.node.id)+" · "+state:SlotName(t.node.id);
                var width=Mathf.Min(W-521,GUI.skin.label.CalcSize(new GUIContent(label)).x+20);
                GUI.Box(new Rect(Mathf.Clamp(x-width*.5f,236,W-265-width),Mathf.Clamp(y-r-42,86,H-121),width,32),label);
            }
        }
    }
}
