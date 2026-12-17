using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using static RiftRivet.CommanderFleet;
using static RiftRivet.BridgePanel;
using Phase = RiftRivet.CommanderBattle.Phase;

namespace RiftRivet
{
    public sealed partial class CommanderBridge
    {
        bool auto, atHelm;
        float cruise;
        int waypoint;
        void Comfort()
        {
            ui.Frame(0,0,.63f,.716f);
            ui.Banner(0,.29f,.58f,.09f,BridgeStyle.SceneArt.Gate);
            ui.Label(-.189f,.29f,"驾驶偏好",.028f,Paper);
            bool changed=false;
            if(ui.Button(0,.19f,.48f,.08f,snap?"转向   /   分段":"转向   /   连续")) { snap=!snap; changed=true; }
            if(ui.Button(0,.09f,.48f,.08f,"镜头运动   /   "+motion*50+"%")) { motion=(motion+1)%3; changed=true; }
            if(ui.Button(0,-.01f,.48f,.08f,follow?"仪表跟随":"仪表固定")) { follow=!follow; changed=true; }
            if(ui.Button(0,-.11f,.48f,.08f,"灵敏度   /   "+(50+sensitivity*50)+"%")) { sensitivity=(sensitivity+1)%3; changed=true; }
            if(changed)
            {
                PlayerPrefs.SetInt(SnapPreference,snap?1:0);
                PlayerPrefs.SetInt("Follow",follow?1:0);
                PlayerPrefs.SetInt("Motion",motion);
                PlayerPrefs.SetInt("Sensitivity",sensitivity);
                PlayerPrefs.Save();
            }
            if(ui.Button(0,-.25f,.36f,.086f,"继续",true) || input.cancel) { options=false; input.Reset(); }
        }
        bool Settings()
        {
            ui.Frame(0,.43f,1.464f,.122f);
            if (!ui.Button(.585f,.43f,.23f,.074f,"舒适设置",false,true,.022f,0)) return false;
            if(chart.Aligning) cruise=0;
            chart.ResetSteering();
            options=true; input.Reset(); return true;
        }
        void SelectWaypoint(int index)
        {
            if(chart.Aligning || chart.Route>=0) { chart.CancelAlignment(); cruise=0; }
            waypoint=index;
        }
        void Pilot(float dt)
        {
            if (Settings()) return;
            if (ui.Button(-.585f,.43f,.23f,.074f,"返回基地",facility:6)) { Dock(); return; }
            ui.Banner(-.211f,.43f,.45f,.079f,BridgeStyle.SceneArt.Gate);
            ui.Label(-.413f,.43f,StarChart.Skies[chart.sector],.026f,Paper,TextAnchor.MiddleLeft);
            ui.Label(.125f,.43f,$"航速   {chart.speed:+0.0;-0.0;0}",.023f,Aqua);
            ui.Label(.333f,.43f,$"航向   {Mathf.RoundToInt(Mathf.Repeat(chart.yaw,360))%360:000}°",.023f,Gold);
            ui.Frame(-.55f,-.123f,.313f,.36f);
            ui.Frame(.55f,-.123f,.313f,.36f);
            ui.Label(-.55f,.014f,atHelm?"双手接管":Classes[Data.hullRank],.023f,atHelm?Gold:Aqua);
            ui.Label(.55f,.014f,"信标导航",.023f,Aqua);
            if(atHelm) chart.CancelAlignment();
            if(TourControls()) return;
            if (ui.Button(-.55f,-.06f,.25f,.072f,"推进",cruise>0)) { chart.Release(); cruise=cruise>0?0:1; }
            if (ui.Button(-.55f,-.15f,.25f,.072f,"制动 / 倒车",cruise<0)) { chart.Release(); cruise=cruise<0?0:-1; }
            if (ui.Button(-.55f,-.24f,.25f,.072f,"停车")) { cruise=0; chart.Stop(); return; }
            if (ui.Button(.55f,-.06f,.25f,.072f,"切换信标",facility:7)) SelectWaypoint(waypoint>=6?0:(waypoint+1)%6);
            var local = chart.Local(waypoint);
            float bearing = Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
            float tilt = Mathf.Atan2(local.y,new Vector2(local.x,local.z).magnitude)*Mathf.Rad2Deg;
            bool warp=waypoint==StarChart.Warp;
            bool sight=waypoint>=StarChart.FirstSight;
            string target=sight?SightNames[waypoint-6]:warp?"跃迁虫洞":"副本虫洞 · "+StarChart.Names[waypoint];
            if(ui.Button(.55f,-.145f,.284f,.065f,$"{target}   {local.magnitude:0} m",warp || sight,size:.019f))
            {
                if(StartRoute(waypoint)) return;
            }
            ui.Label(.55f,-.21f,$"水平 {bearing:+0;-0;0}°    俯仰 {tilt:+0;-0;0}°",.021f,Paper);
            ui.Gauge(.55f,-.255f,.238f,1-local.magnitude/StarChart.Scan,Aqua);
            int nearby = chart.Nearby;
            string help="W / S 加减速    A / D 转向    ↑ / ↓ 俯仰";
            if(BridgeInput.Headset)
                help=input.left.controller || input.right.controller
                    ?"左摇杆前后推进或倒车   /   右摇杆转向和俯仰"
                    :"双手置于球体两侧   /   握拳推进，张手制动倒车，绕球转向";
            if(chart.Route>=0) help="自动接近   /   "+target+"   /   手动转向可接管";
            else if(chart.Aligning) help="正在对准"+target+"   /   手动转向可接管"+(cruise!=0?"   /   对准后启动":"");
            else if(nearby>=0) help="已到达   /   点选上方入口，或倒车离开";
            else if(!Data.navigated && waypoint==0) help+="\n首航  ·  点选推进，接近浅滩至 8 米后点选进入";
            if(atHelm && nearby<0) help=input.throttle>0?"双手接管   /   推进":input.throttle<0?
                (chart.speed>0?"双手接管   /   制动":"双手接管   /   倒车"):"双手接管   /   绕球转向";
            if(Time.unscaledTime<arrivalUntil) help=arrival;
            ui.Info(0,-.466f,.64f,.09f,help,.019f);
            if(chart.Route>=0)
            {
                if(ui.Button(0,.296f,.34f,.071f,"取消导航")) chart.Stop();
            }
            else if (nearby>=0)
            {
                bool jump=nearby==StarChart.Warp;
                string action=jump?"跃迁虫洞   /   跃迁至未知星域":$"副本虫洞   /   进入{StarChart.Names[nearby]}   /   {Encounter.Waves[nearby]} 波";
                if(ui.Button(0,.284f,.54f,.079f,action,true))
                {
                    Cross(Crossing.Gate,nearby);
                    return;
                }
            }
            if(chart.Route<0 && (nearby<0 || nearby==StarChart.Warp && waypoint==nearby) && !sight)
            {
                string kind=warp?"随机传送至远方星域   ·   无战斗":$"副本虫洞   ·   {StarChart.Names[waypoint]}   /   {Encounter.Waves[waypoint]} 波";
                ui.Info(0,.215f,.387f,.043f,kind,.021f,!warp);
            }
            if(chart.Route<0 && sight && nearby<0) SightAction();
            if(chart.Route<0 && !sight && (nearby<0 || waypoint!=nearby) && ui.Button(0,nearby<0?.296f:.176f,.337f,.068f,
                chart.Aligning?"取消对准":"对准   /   "+StarChart.Names[waypoint]))
            {
                cruise=0;
                if(chart.Aligning) chart.CancelAlignment();
                else chart.BeginAlignment(waypoint);
            }
            if(!ui.focus && input.pressed)
            {
                for(int i=0;i<pips.Length;i++)
                {
                    if(!pips[i].activeSelf || !Point(input.pointer,pips[i].transform.position,radar.rotation,
                        Vector3.one*.009f,out _)) continue;
                    SelectWaypoint(i);
                    break;
                }
            }
            float throttle=Mathf.Abs(input.throttle)>.1f?input.throttle:0;
            if(atHelm || throttle!=0 || (chart.Aligning && chart.SteeringRequested(input.steering,snap))) cruise=0;
            float response=.5f+sensitivity*.5f;
            if(atHelm) chart.PilotHands(dt,input.PalmForward,throttle,flightSpeed,snap,response);
            else chart.Pilot(dt,input.steering,cruise!=0?cruise:throttle,flightSpeed,snap,response,motion);
            if(chart.Moored) { cruise=0; if(chart.Nearby>=0 && nearby<0) waypoint=chart.Nearby; }
        }
        float flightSpeed;
        void Fight(float dt)
        {
            var b=battle;
            if (b.Ended)
            {
                receipt ??= b.Settle(store);
                string part = receipt.prizeCount>0?Catalog.Find(receipt.prizeId).name+" ×"+receipt.prizeCount:"无";
                ui.Frame(0,receipt.success?-.015f:.03f,.862f,receipt.success?.655f:.565f);
                ui.Banner(0,.221f,.81f,.131f,BridgeStyle.SceneArt.Return);
                ui.Label(-.257f,.231f,receipt.success?"成功撤离":"战败返航",.038f,Paper);
                ui.Instrument(0,.016f,.702f,true);
                ui.Label(-.124f,.076f,$"第 {b.wave} 波     击破 {b.kills}",.024f,Aqua);
                ui.Label(-.124f,.019f,$"带回 {receipt.OreHome} 金币    ·    损失 {receipt.lostOre}",.026f,Gold);
                ui.Label(-.124f,-.042f,$"部件   {part}",.021f,Paper);
                ui.Label(0,-.128f,"局内强化已清空，永久装配已保留",.019f,Muted);
                if(ui.Button(0,-.194f,.37f,.073f,"返回基地",true,facility:6)) Cross(Crossing.Return);
                else if(receipt.success && ui.Button(0,-.282f,.37f,.073f,"继续航行",facility:7))
                {
                    chart.LeaveEncounter(b.tier);
                    waypoint=b.tier;
                    cruise=0;
                    b.Shot-=FireEffect;
                    battle=null;
                    receipt=null;
                    ClearEnemies();
                    input.Reset();
                }
                return;
            }
            if(Settings()) return;
            ui.Label(-.561f,.448f,$"指挥官   /   {StarChart.Names[b.tier]}",.025f,Aqua);
            ui.Label(-.561f,.412f,$"第 {b.wave} / {b.Total} 波",.02f,Paper);
            ui.Label(-.267f,.448f,$"HP   {b.hp:0} / {b.stats.hp:0}",.021f,Paper);
            ui.Gauge(-.267f,.411f,.25f,b.hp/b.stats.hp,b.hit>0?Color.red:new Color(.34f,.92f,.64f));
            ui.Label(.044f,.448f,$"能量   {b.energy:0} / {b.stats.energy:0}",.021f,Paper);
            ui.Gauge(.044f,.411f,.25f,b.energy/Mathf.Max(1,b.stats.energy),new Color(.27f,.68f,1));
            ui.Label(.324f,.43f,$"金币   {b.coins}",.025f,Gold);
            if(b.phase==Phase.Upgrade)
            {
                ui.Frame(0,.112f,.81f,.454f);
                ui.Banner(0,.263f,.76f,.104f,BridgeStyle.SceneArt.Cargo);
                ui.Label(-.349f,.263f,"波次清除   /   选择一项本局强化",.025f,Paper,TextAnchor.MiddleLeft);
                for(int i=0;i<3;i++)
                {
                    string id=b.choices[i];
                    string label=id switch { "repair"=>"修复 30% 耐久","charge"=>"补满能量","gold"=>"+ "+5*(b.tier+1)+" 金币",
                        _=>Catalog.Find(id).name+"   /   "+Effect(Catalog.Find(id),Level(Data,id)) };
                    if(ui.Button(0,.15f-i*.098f,.753f,.085f,label,part:Catalog.Find(id)))
                    { sound.Cue("Prize"); b.Choose(i); input.Reset(); return; }
                }
                return;
            }
            if(b.phase==Phase.Salvage)
            {
                ui.Frame(0,.127f,.81f,.356f);
                ui.Banner(0,.232f,.76f,.095f,BridgeStyle.SceneArt.Cargo);
                ui.Label(-.34f,.232f,$"漂流装备    /    {b.eventSlot}   本局替换",.023f,Paper,TextAnchor.MiddleLeft);
                ui.Label(0,.125f,$"{Catalog.Find(b.ship.At(b.eventSlot).part).name}  →  {Catalog.Find(b.offer).name}",.025f,Aqua);
                bool accept=ui.Button(-.18f,.028f,.34f,.08f,"确认换装",true);
                if(accept || ui.Button(.18f,.028f,.34f,.08f,"保留原件") || input.cancel)
                { b.Respond(accept); input.Reset(); }
                return;
            }
            var t=b.Target;
            if(t!=null)
            {
                if(!ui.focus && input.pressed)
                {
                    float nearest=float.MaxValue;
                    for(int i=0;i<b.enemies.Count;i++)
                    {
                        var ship=b.enemies[i];
                        var center=cosmos.TransformPoint(ship.Position);
                        var signal=radar.TransformPoint(ship.Signal);
                        float delta=Vector3.Angle(input.pointer.ray.direction,signal-input.pointer.ray.origin);
                        if(Point(input.pointer,signal,radar.rotation,Vector3.one*.011f,out _) && delta<nearest)
                        { nearest=delta; b.target=i; }
                        if(Point(input.pointer,center,cosmos.rotation,Vector3.one*ship.Size*1.18f,out _))
                        { b.target=i; break; }
                    }
                    t=b.Target;
                }
                foreach(var ship in b.enemies)
                {
                    if(ship.Entry<.2f) continue;
                    Vector3 pos=ship.Position/ship.Position.z;
                    float width=ship.boss?.14f:b.enemies.Count>5?.082f:.107f;
                    float y=Mathf.Min(.218f,pos.y+Mathf.Min(.107f,.023f+ship.Size/ship.distance*1.02f));
                    ui.Gauge(pos.x,y,width,ship.hp/ship.maxHp,ship.Warning?Color.red:ship==t?Gold:new Color(.93f,.31f,.19f));
                    if(ship==t && b.enemies.Count<=5)
                        ui.Label(pos.x,y+.022f,$"{ship.hp:0} / {ship.maxHp:0}",.017f,Gold);
                }
                string warning=b.Incoming && b.wave==b.Total?"首领即将进入":b.enemies.Any(e=>e.Warning)?"敌方蓄能":t.Weak?"弱点暴露":t.boss?"首领接近":"锁定目标";
                ui.Info(0,.305f,.794f,.081f,$"{warning}    /    {t.Name}    HP {t.hp:0} / {t.maxHp:0}    /    剩余 {b.enemies.Count}",.023f,t.Weak || b.hit>0 || warning=="敌方蓄能");
                ui.Frame(-.565f,-.121f,.322f,.389f);
                ui.Label(-.565f,.03f,"战斗操作",.023f,Aqua);
                if(ui.Button(-.565f,-.05f,.265f,.078f,"切换目标")) b.target=(b.target+1)%b.enemies.Count;
                if(ui.Button(-.565f,-.146f,.265f,.078f,auto?"自动开火":"手动开火",auto)) auto=!auto;
                if(ui.Button(-.565f,-.242f,.265f,.078f,b.recovery>0?$"冷却 {b.recovery:0.0}s":"脉冲  /  35",false,!b.Incoming && b.energy>=35 && b.recovery<=0) || input.skill)
                {
                    float energy=b.energy;
                    b.Discharge();
                    sound.Cue(b.energy<energy?"Pulse":"Deny");
                }
                ui.Frame(.56f,-.121f,.338f,.389f);
                var gun=Catalog.Find(b.firingParts[Mathf.FloorToInt(b.waveTime*.4f)%b.firingParts.Count]);
                ui.Label(.56f,.03f,$"当前装备   ×{b.firingParts.Count}",.023f,Aqua);
                ui.Icon(.56f,-.056f,.11f,gun.Icon);
                ui.Label(.56f,-.132f,gun.name,.022f,Paper);
                if(b.hit>0) ui.Label(0,-.034f,b.Shielded?"护盾受击":"受击",.024f,Gold);
                else if(b.pulse>0) ui.Label(0,-.034f,"脉冲",.023f,Aqua);
            }
            else ui.Info(0,.195f,.68f,.087f,"航道安全   /   请启动撤离",.028f);
            if(ui.Button(.56f,-.232f,.279f,.081f,b.extracting?$"取消撤离  {b.extraction/b.Duration:P0}":"启动撤离",true)) b.ToggleExit();
            if(input.cancel) b.Abort();
            ui.Info(0,-.456f,.64f,.082f,b.interrupted?"受击中断撤离，请重新启动": "点选雷达目标   /   长按开火   /   受击中断撤离",.02f,b.interrupted);
            if(b.extracting) ui.Gauge(.56f,-.289f,.265f,b.extraction/b.Duration,Gold);
            float hp=b.hp;
            b.Tick(dt,auto || input.fire || input.held && !ui.focus && !ui.consumed);
            if(b.hp<hp) sound.Cue("Damage",.46f,.21f);
            if(b.interrupted && b.hp<hp) sound.Cue("Alert",.28f,2);
            if(b.Ended)
            {
                receipt=b.Settle(store);
                sound.Cue(receipt.success?"Success":"Loss",.6f);
            }
        }
    }
}
