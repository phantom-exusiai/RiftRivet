using UnityEngine;
using static RiftRivet.BridgePanel;

namespace RiftRivet
{
    public sealed partial class CommanderBridge
    {
        static readonly string[] SightNames={"涡状星系 M51","红超巨星 · 参宿四","M87 中心黑洞","创生之柱 · M16","英仙座流星雨","超新星 · SN 1987A"};
        static readonly string[] Narration={
            "哈勃拍到的两条旋臂，点缀着粉红色的亮斑。\n那里炽热的氢气正在发光，标出了新恒星诞生的位置。",
            "二零一九年，参宿四抛出了大量表层物质。\n哈勃的观测帮助科学家追踪这次喷发。\n物质冷却形成尘埃，遮住了部分星光。",
            "哈勃用了十三年追踪这股喷流的变化。\n黑洞附近的等离子体沿喷流向外运动，速度接近光速。",
            "在七千光年外的鹰状星云，冷气体和尘埃构成高耸的柱子。\n哈勃用红外光穿透部分尘埃，让我们看见藏在其中的恒星。",
            "每年八月，地球穿过斯威夫特塔特尔彗星留下的碎屑带。\n微小的碎屑冲进大气层，划出一道道明亮的流星。",
            "超新星爆发的冲击波撞上周围的气体环，把气体加热。\n哈勃拍到环上数十个亮点，记录了这场爆发的余波。"
        };
        readonly GameObject[] sights=new GameObject[6];
        readonly StellarModels stellar=new();
        readonly Quaternion[] sightAxes=new Quaternion[6];
        StarChart sightChart;
        int sightSector=-1;
        float arrivalUntil;
        string arrival;
        int guide=-1;
        int visited=-1;
        void StopTour()
        {
            arrivalUntil=0;
            guide=-1;
            sound?.Explain(-1);
        }
        bool StartRoute(int index)
        {
            if(index<6 && chart.Nearby==index)
            {
                Cross(Crossing.Gate,index);
                return true;
            }
            StopTour();
            SelectWaypoint(index);
            if(index>=6) visited=-1;
            cruise=0;
            chart.Approach(index);
            sound.Cue("Scan");
            return false;
        }
        bool TourControls()
        {
            if(ui.Button(-.55f,.277f,.256f,.072f,radio.Sending?"电台 · 正在发言":radio.Music?"电台 · 播放中":"宇宙电台",radio.Connected || radio.Music))
            {
                radioPanel=true;
                chart.Stop();
                cruise=0;
                StopTour();
                input.Reset();
                return true;
            }
            if(ui.Button(-.55f,.182f,.256f,.072f,chart.Nearby==StarChart.Warp?"确认跃迁":"前往跃迁虫洞",waypoint==StarChart.Warp))
                if(StartRoute(StarChart.Warp)) return true;
            if(ui.Button(.55f,.277f,.256f,.072f,"切换观测点",waypoint>=6))
            {
                StopTour();
                SelectWaypoint(6+(waypoint<6?chart.Featured:(waypoint-5)%6));
            }
            if(ui.Button(.55f,.182f,.256f,.072f,"自动观测"))
                StartRoute(waypoint<6?6+chart.Featured:waypoint);
            if(visited>=0 && chart.Local(6+visited).magnitude>25) visited=-1;
            if(guide>=0 && (guide!=waypoint-6 || chart.Local(6+guide).magnitude>25)) StopTour();
            if(chart.Nearby<0 && chart.Route<0 && guide<0)
            {
                for(int i=0;i<sights.Length;i++)
                {
                    if(chart.Local(i+6).magnitude>20 || visited==i) continue;
                    visited=guide=i;
                    SelectWaypoint(6+i);
                    sound.Explain(i);
                    break;
                }
            }
            return false;
        }
        readonly TextMesh[] markers=new TextMesh[12];
        readonly int[] ranges=new int[12];
        readonly Vector3[] occupied=new Vector3[12];

        // Choose the position once for the pair of eyes. The actual glyphs are projected in each eye.
        void ShowMarkers(bool visible)
        {
            int used=0;
            for(int step=0;step<markers.Length;step++)
            {
                int id=(waypoint+step)%markers.Length;
                bool sight=id>=StarChart.FirstSight;
                var body=sight?sights[id-6]:gates[id];
                var label=markers[id];
                if(!visible || !body || !body.activeSelf)
                {
                    if(label) label.gameObject.SetActive(false);
                    continue;
                }
                Vector3 ray=body.transform.position-eye.transform.position;
                float depth=ray.magnitude;
                if(depth<1 || Vector3.Dot(ray,eye.transform.forward)<depth*.25f)
                {
                    if(label) label.gameObject.SetActive(false);
                    continue;
                }
                var axis=ray/depth;
                var rotation=Quaternion.LookRotation(axis,station.up);
                float radius=body.transform.localScale.x/depth*(sight?.39f:.32f);
                var local=station.InverseTransformDirection(axis);
                // Reserve space for the side instruments, roof controls and central radar.
                // Test in flight deck coordinates, so turning the head never flips label sides.
                float side=local.x<-.04f?-1:1;
                Vector3 direction=default;
                for(int k=0;k<8;k++)
                {
                    float sign=k%2==0?side:-side;
                    Vector3 candidate;
                    if(local.z>.72f && Mathf.Abs(local.y)<.47f)
                    {
                        float u=local.x/local.z, v=local.y/local.z;
                        // Non-selected targets hidden by the instruments must not label a different object.
                        if(id!=waypoint && (Mathf.Abs(u)>.48f || v<-.19f)) break;
                        bool upper=Mathf.Abs(u)>.25f && v>.20f && guide<0;
                        float x=upper?side*.305f:Mathf.Clamp(u+sign*(radius+.088f),-.205f,.205f);
                        float y=upper?.176f:Mathf.Clamp(v+.082f,-.015f,.116f)-.071f*(k/2);
                        if(y<-.048f) continue;
                        candidate=station.TransformDirection(new Vector3(x,y,1).normalized);
                        if(Vector3.Dot(candidate,axis)<(id==waypoint?.906f:.963f)) continue;
                    }
                    else
                    {
                        candidate=(axis+rotation*new Vector3(sign*(.10f+radius),.06f-.073f*(k/2),0)).normalized;
                    }
                    bool clash=false;
                    for(int n=0;n<used && !clash;n++)
                    {
                        var offset=Quaternion.Inverse(rotation)*(candidate-occupied[n]);
                        clash=Mathf.Abs(offset.x)<.186f && Mathf.Abs(offset.y)<.062f && Mathf.Abs(offset.z)<.1f;
                    }
                    if(clash) continue;
                    direction=candidate;
                    break;
                }
                if(direction==Vector3.zero)
                {
                    if(label) label.gameObject.SetActive(false);
                    continue;
                }
                occupied[used++]=direction;
                if(!label)
                {
                    label=markers[id]=Root("TargetLabel"+id,cosmos).gameObject.AddComponent<TextMesh>();
                    label.font=Resources.Load<Font>("RivetConsole");
                    label.fontSize=48;
                    label.anchor=TextAnchor.MiddleCenter;
                    label.alignment=TextAlignment.Center;
                    label.lineSpacing=.92f;
                    var renderer=label.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial=ui.markerMaterial;
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    ranges[id]=-1;
                }
                if(!label.gameObject.activeSelf) label.gameObject.SetActive(true);
                int meters=Mathf.RoundToInt(body.transform.localPosition.magnitude);
                if(ranges[id]!=meters)
                {
                    ranges[id]=meters;
                    string title=sight?SightNames[id-6]:id==StarChart.Warp?"跃迁虫洞":StarChart.Names[id]+" · 副本";
                    label.text=title+"\n"+meters+" m";
                }
                Color tint=(Color32)(id==waypoint?Aqua:Gold);
                if(label.color!=tint) label.color=tint;
                label.transform.SetPositionAndRotation(eye.transform.position+direction*depth,
                    Quaternion.LookRotation(direction,station.up));
                label.transform.localScale=Vector3.one*(depth*(id==waypoint?.022f:.019f)/4.8f);
            }
        }

        void PointAtMarker()
        {
            if(ui.focus || ui.consumed || atHelm) return;
            for(int i=0;i<markers.Length;i++)
            {
                var text=markers[i];
                if(!text || !text.gameObject.activeInHierarchy) continue;
                var node=text.transform;
                float d=Vector3.Distance(node.position,eye.transform.position);
                if(!Point(input.pointer,node.position,node.rotation,new Vector3(.091f,.029f,.004f)*d,out var hit)) continue;
                ui.focus=true;
                ui.cursor=hit;
                if(input.pressed)
                {
                    if(i>=StarChart.FirstSight) StartRoute(i);
                    else { SelectWaypoint(i); sound.Cue("Scan"); }
                }
                return;
            }
        }

        void SightAction()
        {
            int i=waypoint-6;
            if(guide==i)
            {
                ui.Frame(0,.264f,.776f,.18f);
                string source=i==4?"NASA 流星资料":i==1 || i==2 || i==5?"哈勃资料 · 模拟演示":"哈勃观测";
                ui.Label(0,.325f,SightNames[i]+"   /   "+source,.024f,Gold);
                ui.Label(0,.248f,Narration[i],.020f,Paper);
                if(ui.Button(.55f,.094f,.253f,.06f,"重听讲解")) sound.Explain(i);
            }
            else if(ui.Button(0,.298f,.397f,.076f,"接近   /   "+SightNames[i],true))
            {
                StartRoute(waypoint);
            }
        }
        void ShowSights(bool visible)
        {
            bool arrived=visible && (sightChart!=chart || sightSector!=chart.sector);
            if(arrived)
            {
                sightChart=chart;
                sightSector=chart.sector;
            }
            for(int i=0;i<sights.Length;i++)
            {
                if(arrived)
                {
                    Vector3 axis=chart.sights[i]-chart.position;
                    sightAxes[i]=axis.sqrMagnitude>.001f?Quaternion.LookRotation(axis):Quaternion.identity;
                    if(!sights[i])
                    {
                        sights[i]=Root("Observation"+i,cosmos).gameObject;
                        stellar.Build(sights[i].transform,i);
                    }
                }
                if(!sights[i]) continue;
                var delta=visible?chart.Local(6+i):Vector3.zero;
                float d=delta.magnitude;
                bool show=visible && d>.1f && d<StarChart.Scan;
                sights[i].SetActive(show);
                if(!show) continue;
                var node=sights[i].transform;
                node.localPosition=delta;
                node.localRotation=chart.WorldToView*sightAxes[i];
                float extent=i switch { 1=>.50f, 2=>.49f, 4=>.52f, _=>.37f };
                node.localScale=Vector3.one*Mathf.Min(d*extent,i==chart.Featured?23:17);
            }
        }
    }
}
