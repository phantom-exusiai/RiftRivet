using UnityEngine;
using static RiftRivet.CommanderFleet;
using static RiftRivet.BridgePanel;

namespace RiftRivet
{
    public sealed partial class CommanderBridge
    {
        const int RackSize=6;
        readonly Transform[] samples=new Transform[RackSize];
        readonly Pick[] mountedParts=new Pick[Capacity(4)+1];
        readonly string[] sampleSources=new string[RackSize];
        Transform rack;
        Part[] displayedParts;
        int displayedPage;

#if UNITY_EDITOR
        bool previewHands;
        public void PreviewAssemblyHands(bool enabled,BridgeHand left=default,BridgeHand right=default)
        {
            if(previewHands!=enabled) LayoutPlinth(enabled);
            previewHands=enabled;
            if(enabled && chart!=null && left.valid && right.valid)
            {
                leftView??=new BridgeHandView(transform,true);
                rightView??=new BridgeHandView(transform,false);
            }
            input.left=left;
            input.right=right;
        }
        bool SpatialAssembly => BridgeInput.Headset || previewHands;
#else
        bool SpatialAssembly => BridgeInput.Headset;
#endif

        static Vector3 ModelCenter(Transform model,Part part) =>
            model.TransformPoint(Vector3.up*part.size.y*.45f);

        void DisplayRack()
        {
            if(!SpatialAssembly)
            {
                if(rack) rack.gameObject.SetActive(false);
                return;
            }
            if(rack && displayedParts==parts && displayedPage==page)
            {
                rack.gameObject.SetActive(true);
                return;
            }
            if(rack)
            {
                rack.gameObject.SetActive(false);
                Destroy(rack.gameObject);
            }
            rack=Root("PartRack",bench);
            displayedPage=page;
            displayedParts=parts;
            System.Array.Clear(samples,0,samples.Length);
            int count=Mathf.Min(RackSize,parts.Length-page*RackSize);
            for(int i=0;i<count;i++)
            {
                var part=parts[page*RackSize+i];
                sampleSources[i]=PartSource(part,out _);
                bool installed=sampleSources[i]!=null;
                var pad=Root("Cradle"+i,rack);
                // A partial page remains centred on the near arc.
                float angle=(i-(count-1)*.5f)*23;
                pad.localPosition=plinth.localPosition+Vector3.up*.008f+
                    Quaternion.Euler(0,-angle,0)*Vector3.back*.246f;
                DeckView.Marker(pad,"Tray",PrimitiveType.Cylinder,Vector3.zero,
                    new Vector3(.09f,.004f,.09f),Ink);
                var hex=Ring(pad,"CradleEdge",.043f,Quaternion.identity,installed?Gold:Aqua)
                    .GetComponent<LineRenderer>();
                hex.transform.localPosition=Vector3.up*.005f;
                hex.positionCount=6;
                for(int j=0;j<6;j++) hex.SetPosition(j,Quaternion.Euler(0,60*j,0)*Vector3.forward*.043f);
                var model=samples[i]=Instantiate(Resources.Load<GameObject>(part.model),pad,false).transform;
                model.name="Sample"+part.id;
                model.localRotation=Quaternion.Euler(0,-angle*.52f,0);
                model.localScale=Vector3.one*(.064f/Mathf.Max(part.size.x,Mathf.Max(part.size.y,part.size.z)));
                model.localPosition=Vector3.up*.012f;
                if(model.TryGetComponent<LODGroup>(out var lod)) lod.ForceLOD(0);
            }
        }

        // Stock includes installed items. A gold sample moves an existing mount.
        string PartSource(Part part,out int available)
        {
            available=Data.stock.Find(s=>s.id==part.id)?.count??0;
            string first=null;
            foreach(var m in Ship.mounts)
            {
                if(m.part!=part.id) continue;
                first??=m.socket;
                available--;
            }
            return available>0?null:first;
        }

        const string GrabGuide="抓取部件，靠近挂位松手   /   捏住底座边缘移动组装台";
        const float SnapRange=.043f, ReleaseRange=.059f;
        bool leftReady,rightReady,directFrame;
        bool movingTable,tableLeft,tableController;
        Vector3 tableOrigin,gripOrigin;
        LineRenderer gripCue;
        Color cueColor;
        string hoverMessage;
        struct Pick
        {
            public Part part;
            public Transform model;
            public string slot;
        }
        sealed class Carry
        {
            public Pick pick;
            public bool left,controller;
            public Transform model,original,replaced;
            public Quaternion relativeRotation;
            public Vector3 lastPoint,lastPalm;
            public int target=-1;
        }
        Carry carried;

        void RestoreGrab()
        {
            if(gripCue) gripCue.enabled=false;
            if(carried==null) return;
            if(carried.target>=0 && anchors[carried.target]) anchors[carried.target].gameObject.SetActive(true);
            if(carried.original) carried.original.gameObject.SetActive(true);
            if(carried.replaced) carried.replaced.gameObject.SetActive(true);
            if(carried.pick.model) carried.pick.model.gameObject.SetActive(true);
            carried.model.gameObject.SetActive(false);
            Destroy(carried.model.gameObject);
            carried=null;
        }

        void ResetGrip()
        {
            leftReady=rightReady=false;
            if(movingTable) EndTableMove(true);
            if(gripCue && gripCue.enabled) dial.SetFloat("_Grip",0);
            if(carried!=null) CancelFit();
            if(gripCue) gripCue.enabled=false;
        }

        void Cue(Vector3 point,float radius,Color tint)
        {
            if(!gripCue)
            {
                gripCue=Ring(bench,"GrabGuide",1,Quaternion.identity,Aqua).GetComponent<LineRenderer>();
                gripCue.widthMultiplier=.0022f;
                gripCue.positionCount=6;
                for(int i=0;i<6;i++) gripCue.SetPosition(i,Quaternion.Euler(0,60*i,0)*Vector3.forward);
            }
            gripCue.enabled=true;
            gripCue.transform.SetPositionAndRotation(point,eye.transform.rotation*Quaternion.Euler(90,0,0));
            gripCue.transform.localScale=Vector3.one*radius*(1+.045f*Mathf.Sin(Time.unscaledTime*8));
            if(cueColor!=tint) DeckView.Tint(gripCue.gameObject,cueColor=tint);
        }

        // Distance to the actual model, independent of the eye-facing ray handles.
        Pick Nearest(BridgeHand hand)
        {
            Pick best=default;
            float score=float.MaxValue;
            Vector3 point=hand.Closed?hand.GripPoint:hand.tip;
            void Test(Transform model,Part part,string slot)
            {
                var center=ModelCenter(model,part);
                var delta=Quaternion.Inverse(model.rotation)*(point-center);
                var half=Vector3.Scale(part.size,model.lossyScale)*.5f;
                float distance=new Bounds(Vector3.zero,half*2).SqrDistance(delta);
                if(distance>.025f*.025f) return;
                float cost=distance+.12f*delta.sqrMagnitude;
                if(cost>=score) return;
                best=new Pick{model=model,part=part,slot=slot};
                score=cost;
            }
            if(rack && rack.gameObject.activeInHierarchy && listed==Data && displayedParts==parts)
                for(int i=0;i<samples.Length && samples[i];i++)
                    Test(samples[i],parts[displayedPage*RackSize+i],sampleSources[i]);
            for(int i=0;i<=Capacity(Data.hullRank);i++)
            {
                var mount=mountedParts[i];
                if(mount.model) Test(mount.model,mount.part,mount.slot);
            }
            return best;
        }

        static bool JustClosed(BridgeHand hand,ref bool ready)
        {
            bool began=ready && hand.valid && hand.gripTracked && hand.Closed;
            ready=hand.valid && hand.gripTracked && !hand.Closed;
            return began;
        }

        bool OnRim(BridgeHand hand)
        {
            if(!hand.valid || !hand.gripTracked || (hand.fist && !hand.controller)) return false;
            var local=plinth.InverseTransformPoint(hand.Closed?hand.GripPoint:hand.tip);
            // Unit-diameter plinth. Accept a fingertip just above the lip, not the raised ship.
            float r2=local.x*local.x+local.z*local.z;
            return local.y>=-.055f && local.y<=.175f && r2>=.415f*.415f && r2<=.57f*.57f;
        }

        void EndTableMove(bool cancel)
        {
            if(cancel) station.position=tableOrigin;
            else RememberDesk();
            movingTable=false;
            dial.SetFloat("_Grip",0);
            notice=cancel?"已取消移动":"组装台已固定";
        }

        bool MoveTable()
        {
            var hand=tableLeft?input.left:input.right;
            if(!hand.valid || !hand.gripTracked || hand.controller!=tableController || input.left.back || input.right.back)
                EndTableMove(true);
            else if(!hand.Closed || (!hand.controller && !hand.grab))
                EndTableMove(false);
            else
            {
                // Track the displacement. The pinch midpoint jumps as the fingers spread on release.
                station.position=tableOrigin+(hand.GripPoint-gripOrigin);
                dial.SetFloat("_Grip",1);
                Cue(hand.GripPoint,.026f,Gold);
                notice="移动组装台   /   松手固定";
            }
            return true;
        }

        bool DirectAssembly()
        {
            bool left=JustClosed(input.left,ref leftReady);
            bool right=JustClosed(input.right,ref rightReady);
            if(gripCue) gripCue.enabled=false;
            if(hoverMessage!=null && notice==hoverMessage) notice="";
            hoverMessage=null;
            if(movingTable) return MoveTable();
            dial.SetFloat("_Grip",0);
            if(carried==null)
            {
                Pick pick=default;
                if(left) pick=Nearest(input.left);
                bool useLeft=pick.model;
                if(!useLeft && right) pick=Nearest(input.right);
                if(!pick.model)
                {
                    bool rimLeft=left && OnRim(input.left);
                    if(rimLeft || (right && OnRim(input.right)))
                    {
                        CancelFit();
                        movingTable=true;
                        tableLeft=rimLeft;
                        var owner=rimLeft?input.left:input.right;
                        tableController=owner.controller;
                        tableOrigin=station.position;
                        gripOrigin=owner.GripPoint;
                        return MoveTable();
                    }
                    if(selected!=null || input.held) return false;
                    if(input.right.valid && !input.right.Closed) pick=Nearest(input.right);
                    if(!pick.model && input.left.valid && !input.left.Closed) pick=Nearest(input.left);
                    if(pick.model)
                    {
                        Cue(ModelCenter(pick.model,pick.part),.045f,Aqua);
                        notice=hoverMessage=pick.part.name+" / 捏合或握住";
                    }
                    else
                    {
                        var rim=!input.right.Closed && OnRim(input.right)?input.right:input.left;
                        if(!rim.Closed && OnRim(rim))
                        {
                            dial.SetFloat("_Grip",.55f);
                            Cue(rim.tip,.023f,Aqua);
                            notice=hoverMessage="捏住边缘移动组装台";
                        }
                    }
                    return false;
                }
                Take(pick,useLeft);
            }
            var hand=carried.left?input.left:input.right;
            if(!hand.valid || !hand.gripTracked || carried.controller!=hand.controller ||
               input.left.back || input.right.back)
            {
                CancelFit();
                notice="已取消";
                return true;
            }
            MovePart(hand);
            return true;
        }

        void Take(Pick pick,bool left)
        {
            CancelFit();
            var hand=left?input.left:input.right;
            selected=pick.part.id;
            source=pick.slot;
            yaw=Ship.At(source)?.yaw??0;
            var model=Instantiate(Resources.Load<GameObject>(pick.part.model),bench,false).transform;
            model.name="HeldPart";
            sound.Cue("Lift");
            if(model.TryGetComponent<LODGroup>(out var lod)) lod.ForceLOD(0);
            carried=new Carry{
                pick=pick, left=left, controller=hand.controller, model=model,
                original=source==null?null:shipRoot.Find(source),
                relativeRotation=Quaternion.Inverse(hand.rotation)*pick.model.rotation,
                lastPoint=hand.GripPoint,lastPalm=hand.palm
            };
            pick.model.gameObject.SetActive(false);
            if(carried.original) carried.original.gameObject.SetActive(false);
        }

        int SnapTarget(Vector3 point)
        {
            // Retain a captured socket through small tremors, but allow an intentional
            // move onto an adjacent socket even if their release volumes overlap.
            int best=-1;
            float nearest=float.MaxValue;
            var local=shipRoot.InverseTransformPoint(point);
            for(int i=0;i<=Capacity(Data.hullRank);i++)
            {
                var top=handlePositions[i];
                var bottom=i==0?Vector3.zero:CommanderFleet.Point(i-1);
                top.y=Mathf.Clamp(local.y,bottom.y,top.y);
                float distance=Vector3.Distance(local,top)*shipRoot.lossyScale.x;
                bool locked=carried.target==i && candidate!=null;
                if(distance>(locked?ReleaseRange:SnapRange)) continue;
                float score=distance-(locked?.010f:0);
                if((i==0)!=(carried.pick.part.kind=="Hull")) score+=.008f;
                if(score>=nearest) continue;
                nearest=score;
                best=i;
            }
            return best;
        }

        void MovePart(BridgeHand hand)
        {
            var item=carried;
            var part=item.pick.part;
            // On release only the palm translation is reliable. Opening fingers moves
            // the pinch midpoint even when the hand is stationary.
            var point=hand.Closed?hand.GripPoint:item.lastPoint+(hand.palm-item.lastPalm);
            item.lastPoint=point;
            item.lastPalm=hand.palm;
            int target=SnapTarget(point);
            if(target!=item.target || lastError==null)
            {
                if(item.target>=0) anchors[item.target].gameObject.SetActive(true);
                if(item.replaced) item.replaced.gameObject.SetActive(true);
                item.replaced=null;
                item.target=target;
                hoverSlot=target<0?null:target==0?"CORE":"BAY"+(target-1);
                candidate=null;
                lastError=target<0?"":Fit(Data,selected,hoverSlot,yaw,source,out candidate);
                if(lastError!="") candidate=null;
                // Swap once on entry, keeping the opaque model out of the translucent silhouette.
                bool preview=candidate!=null && hoverSlot!=source;
                if(preview)
                {
                    if(!ghost)
                    {
                        CreateProjection(part);
                        DeckView.Tint(ghost,Aqua);
                        WorkbenchOutline.Attach(ghost.transform,new Color(.55f,.97f,1));
                    }
                    ghost.transform.localPosition=Position(hoverSlot);
                    ghost.transform.localRotation=Quaternion.Euler(0,yaw,0);
                    anchors[target].gameObject.SetActive(false);
                }
                if(ghost) ghost.SetActive(preview);
                item.model.gameObject.SetActive(!preview);
                if(preview && fitted[target] && fitted[target]!=item.original)
                {
                    item.replaced=fitted[target];
                    item.replaced.gameObject.SetActive(false);
                }
            }
            if(!hand.Closed)
            {
                if(candidate!=null && source!=hoverSlot) CommitFit();
                else
                {
                    notice=lastError!=""?lastError:"已取消";
                    sound.Cue("Deny");
                    CancelFit();
                }
                return;
            }
            var model=item.model;
            if(candidate!=null)
            {
                model.localScale=ShipScale*(target==0?HullScale:Vector3.one);
                model.SetPositionAndRotation(shipRoot.TransformPoint(Position(hoverSlot)),
                    shipRoot.rotation*Quaternion.Euler(0,yaw,0));
                Cue(ModelCenter(model,part),.042f,Aqua);
                notice=part.name+(item.replaced?" / 松手替换":source==hoverSlot?" / 已在原位":" / 已吸附，松手安装");
            }
            else
            {
                model.localScale=item.pick.model.lossyScale;
                model.rotation=hand.rotation*item.relativeRotation;
                model.position=point-model.TransformVector(Vector3.up*part.size.y*.45f);
                Cue(point,.046f,target<0?Aqua:Color.red);
                notice=target<0?part.name+" / 靠近挂位":lastError;
            }
        }
    }
}
