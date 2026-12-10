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

        static string SlotName(string id) => Yard.SlotName(id);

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
        string FitError(Mount mount, Mount source, out Mount replaced)
        {
            replaced = Ship.mounts.FirstOrDefault(m => m != source && Yard.Occupied(m).Contains(mount.socket));
            var stockError = Yard.StockError(Ship, Store.Current, mount.part, source);
            if (stockError != "") return stockError;
            if (Ship.Hull == null && mount.socket != "CORE") return "请先安装船架";
            var reason = Yard.Check(Ship, mount, source, replaced);
            if (reason == "节点已占用")
                return "新部件还需要其他安装座，请先移开对应位置的部件。";
            if (reason != "" || mount.socket != "CORE" || replaced == null) return reason;

            var refitted = new Blueprint();
            foreach (var other in Ship.mounts)
                if (other != source && other != replaced) refitted.mounts.Add(other);
            refitted.mounts.Add(mount);
            foreach (var other in refitted.mounts)
            {
                if (other == mount) continue;
                var conflict = Yard.Check(refitted, other);
                if (conflict != "")
                    return $"{SlotName(other.socket)}的{PartName(other)}无法保留在新船架上，请先移开。";
            }
            return "";
        }
        static string PartName(Mount mount) => Catalog.Find(mount.part)?.name ?? "旧版部件";
        static string DropHint(DockTarget target) => target.occupant == null
            ? "可吸附，松开左键安装" : "松开左键替换" + PartName(target.occupant);
        void UpdateTooling()
        {
            ClearTooling();
            if(candidate==null||page!=0)return;
            var part=Catalog.Find(candidate.part);
            dockTargets=Yard.Sockets(Ship.Hull).Select(node=>{
                var probe=candidate.Copy();probe.socket=node.id;
                bool matching=Yard.Matches(part,node)&&Yard.IsStart(part,node);
                var reason = FitError(probe, moving, out var occupant);
                return new DockTarget{node=node,error=reason,matching=matching,occupant=occupant};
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
            selectionHint=available.Length>0?"将"+part.name+"拖到高亮槽位，松开可安装或替换":
                Ship.Hull==null?"请先从目录选择船架":blocked!=null?SlotName(blocked.node.id)+" · "+blocked.error:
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
        DockTarget[] categoryTargets = Array.Empty<DockTarget>();
        internal bool CategoryMarks(string node, bool available) =>
            categoryTargets.Any(t => t.node.id == node && (t.error == "") == available);

        void RefreshCategoryTargets()
        {
            categoryTargets = Array.Empty<DockTarget>();
            if (page != 0 || workbenchCategory == 0) return;
            var parts = WorkbenchParts.ToArray();
            categoryTargets = Yard.Sockets(Ship.Hull)
                .Where(node => Ship.Hull != null || node.id == "CORE")
                .Select(node => {
                    var compatible = parts.Where(p => Yard.Matches(p,node) && Yard.IsStart(p,node)).ToArray();
                    if (compatible.Length == 0) return null;
                    bool fits = compatible.Any(p => FitError(new Mount(p.id,node.id),null,out _) == "");
                    return new DockTarget { node=node, matching=true, error=fits ? "" : "受限" };
                }).Where(t => t != null).ToArray();
        }

        void DrawTargets()
        {
            if(page!=0)return;
            bool browsing=candidate==null;
            foreach(var t in browsing ? categoryTargets : dockTargets){
                if(!browsing && t.error!=""&&!t.linked&&(!t.matching||t.occupant==null)&&t!=hovered)continue;
                var pixel=Project(t.node);
                float x=pixel.x/Scale,y=(Screen.height-pixel.y)/Scale;
                if(x<246||x>W-275||y<88||y>H-91)continue;
                bool free=t.error=="";
                Color color=free?Brass:browsing||t.linked||t.occupant!=null?Steel:new Color(1,.42f,.26f);
                float r=free||t.linked?25:15;
                for(int sx=-1;sx<=1;sx+=2)for(int sy=-1;sy<=1;sy+=2){
                    Bar(x+sx*r-(sx>0?6:0),y+sy*r,7,2,color);
                    Bar(x+sx*r,y+sy*r-(sy>0?6:0),2,7,color);
                }
                Bar(x-4,y-1,9,2,color);
                if(free)Bar(x-1,y-4,2,9,color);
                if(browsing && categoryTargets.Length!=1)continue;
                if(!browsing && t!=hovered&&(hovered!=null||t!=singleAvailable))continue;
                string state=free?DropHint(t):t.linked?"随起始座联动":t.error;
                var label=t==hovered?SlotName(t.node.id)+" · "+state:SlotName(t.node.id);
                var width=Mathf.Min(W-521,GUI.skin.label.CalcSize(new GUIContent(label)).x+20);
                GUI.Box(new Rect(Mathf.Clamp(x-width*.5f,236,W-265-width),Mathf.Clamp(y-r-42,86,H-121),width,32),label);
            }
        }
    }
}
