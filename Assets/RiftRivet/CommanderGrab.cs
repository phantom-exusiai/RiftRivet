using UnityEngine;
using static RiftRivet.CommanderFleet;
using static RiftRivet.BridgePanel;

namespace RiftRivet
{
    public sealed partial class CommanderBridge
    {
        const int RackSize=4;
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
            previewHands=enabled;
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
            for(int i=0;i<RackSize && page*RackSize+i<parts.Length;i++)
            {
                var part=parts[page*RackSize+i];
                sampleSources[i]=PartSource(part,out _);
                bool installed=sampleSources[i]!=null;
                var pad=Root("Cradle"+i,rack);
                // Two rows flank the turntable. Heights are relative to the calibrated desk.
                pad.localPosition=new Vector3(i<2?-.247f:.247f,-.107f,i%2==0?.045f:-.102f);
                DeckView.Marker(pad,"Tray",PrimitiveType.Cylinder,Vector3.zero,
                    new Vector3(.108f,.004f,.108f),Ink);
                var hex=Ring(pad,"CradleEdge",.051f,Quaternion.identity,installed?Gold:Aqua)
                    .GetComponent<LineRenderer>();
                hex.transform.localPosition=Vector3.up*.005f;
                hex.positionCount=6;
                for(int j=0;j<6;j++) hex.SetPosition(j,Quaternion.Euler(0,60*j,0)*Vector3.forward*.051f);
                var model=samples[i]=Instantiate(Resources.Load<GameObject>(part.model),pad,false).transform;
                model.name="Sample"+part.id;
                model.localRotation=Quaternion.Euler(0,i<2?24:-24,0);
                model.localScale=Vector3.one*(.076f/Mathf.Max(part.size.x,Mathf.Max(part.size.y,part.size.z)));
                model.localPosition=Vector3.up*.024f;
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

        const string GrabGuide="直接抓取两侧或船上部件，靠近挂位松手   /   金色表示已安装";
        const float SnapRange=.043f, ReleaseRange=.059f;
        bool leftReady,rightReady,directFrame;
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

        bool DirectAssembly()
        {
            bool left=JustClosed(input.left,ref leftReady);
            bool right=JustClosed(input.right,ref rightReady);
            if(gripCue) gripCue.enabled=false;
            if(hoverMessage!=null && notice==hoverMessage) notice="";
            hoverMessage=null;
            if(carried==null)
            {
                Pick pick=default;
                if(left) pick=Nearest(input.left);
                bool useLeft=pick.model;
                if(!useLeft && right) pick=Nearest(input.right);
                if(!pick.model)
                {
                    if(selected!=null || input.held) return false;
                    if(input.right.valid && !input.right.Closed) pick=Nearest(input.right);
                    if(!pick.model && input.left.valid && !input.left.Closed) pick=Nearest(input.left);
                    if(pick.model)
                    {
                        Cue(ModelCenter(pick.model,pick.part),.045f,Aqua);
                        notice=hoverMessage=pick.part.name+" / 捏合或握住";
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
                if(item.replaced) item.replaced.gameObject.SetActive(true);
                item.replaced=null;
                item.target=target;
                hoverSlot=target<0?null:target==0?"CORE":"BAY"+(target-1);
                candidate=null;
                lastError=target<0?"":Fit(Data,selected,hoverSlot,yaw,source,out candidate);
                if(lastError!="") candidate=null;
                if(candidate!=null && fitted[target] && fitted[target]!=item.original)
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
