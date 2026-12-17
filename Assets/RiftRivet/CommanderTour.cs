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
        readonly Material[] sightMaterials=new Material[6];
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
            // Anchor the nearest forward label to the object, outside the central action row.
            float best=.4f;
            int selected=-1;
            Vector2 screen=default;
            for(int i=0;i<6;i++)
            {
                Vector3 pos=chart.Local(6+i);
                if(pos.z<1 || pos.magnitude>StarChart.Scan) continue;
                Vector2 projection=new Vector2(pos.x,pos.y)/pos.z;
                if(Mathf.Abs(projection.x)>.251f || projection.y<-.135f || projection.y>.143f) continue;
                float priority=i==waypoint-6?0:projection.magnitude;
                if(priority>=best) continue;
                selected=i;
                screen=projection;
                best=priority;
            }
            if(selected>=0 && guide<0 && selected!=waypoint-6)
            {
                if(ui.Button(screen.x,Mathf.Clamp(screen.y+.086f,.04f,.145f),.238f,.047f,SightNames[selected],false,size:.0175f))
                    StartRoute(6+selected);
            }
            return false;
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
            for(int i=0;i<6;i++)
            {
                if(!sights[i] && visible)
                {
                    var mat=sightMaterials[i]=new Material(Resources.Load<Shader>("Observatory"));
                    mat.SetFloat("_Kind",i);
                    int image=i switch { 0=>0,2=>2,3=>1,5=>3,_=>-1 };
                    if(image>=0) mat.SetTexture("_Plate",Resources.Load<Texture2D>("Voyage/Hubble"+image));
                    var go=sights[i]=DeckView.Marker(cosmos,"Observation"+i,PrimitiveType.Quad,Vector3.zero,Vector3.one,Color.white);
                    go.GetComponent<Renderer>().sharedMaterial=mat;
                }
                if(!sights[i]) continue;
                var delta=visible?chart.Local(6+i):Vector3.zero;
                float d=delta.magnitude;
                bool show=visible && d>.1f && d<StarChart.Scan;
                sights[i].SetActive(show);
                if(!show) continue;
                var node=sights[i].transform;
                node.localPosition=delta;
                node.localRotation=Quaternion.LookRotation(delta,Mathf.Abs(delta.y/d)>.99f?Vector3.forward:Vector3.up);
                node.localScale=Vector3.one*Mathf.Min(d*.64f,i==chart.Featured?20:14);
            }
        }
    }
}
