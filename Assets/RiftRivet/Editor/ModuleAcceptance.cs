using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace RiftRivet.Editor
{
    public static class ModuleAcceptance
    {
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        static void Close(float a,float b){Check(Mathf.Abs(a-b)<.015f,$"{a} != {b}");}
        static object Call(Expedition g,string name,params object[] args)=>typeof(Expedition).GetMethod(name,Private).Invoke(g,args);
        static T Get<T>(Expedition g,string name)=>(T)typeof(Expedition).GetField(name,Private).GetValue(g);
        static Blueprint Load(string id)
        {
            var b=Blueprint.Sample(1);b.mounts.RemoveAll(m=>m.socket=="ARMOR_L");
            var part=Catalog.Find(id);string slot=part.kind switch{
                "Hull"=>"CORE","Main" or "Either"=>"WEAPON","Aux"=>"AUX","Cockpit"=>"COCKPIT","Engine"=>id=="12"?"ENGINE_L":"ENGINE",
                "Power"=>"POWER","Cargo"=>"CARGO","Armor"=>id=="28"?"ARMOR_FRONT":"ARMOR_R","Thruster"=>id=="15"?"THRUSTER_FL":"THRUSTER_RL",_=>"UTILITY"};
            b.mounts.RemoveAll(m=>m.socket==slot||id=="12"&&m.socket=="ENGINE");
            if(part.kind=="Hull"){b.At("WEAPON").part="17";b.At("ENGINE").part="11";}
            b.mounts.Add(new Mount(id,slot));return b;
        }
        public static void Run()
        {
            Check(Application.isPlaying,"请在 Play Mode 运行");
            var file="Library/RiftRivet-modules.txt";File.WriteAllText(file,"");
            var temp=Path.Combine(Application.temporaryCachePath,"module-check",Guid.NewGuid().ToString("N"),"profile.json");
            var db=new ProfileStore(temp);
            db.Change(p=>{foreach(var s in p.stock){s.unlocked=true;s.count=4;}});
            foreach(var part in Catalog.Data.parts)
            {
                var b=Load(part.id);Check(Yard.Problems(b,db.Current).Count==0,part.id+" "+string.Join("/",Yard.Problems(b,db.Current)));
                var root=new GameObject("ModuleTest_"+part.id);var g=root.AddComponent<Expedition>();
                try{
                    g.Begin(b,true,db,0,418);var f=g.foes[0];var n=g.foes[1];f.hp=n.hp=1000;
                    foreach(var foe in g.foes){foe.clock=1000;foe.model.transform.position=new Vector3(40,0,40);}
                    var mount=b.mounts.Last();var origin=g.Player.transform.Find(mount.socket).position;origin.y=0;
                    f.model.transform.position=origin+Vector3.forward*9;n.model.transform.position=f.model.transform.position+Vector3.right*3;
                    var aim=origin+Vector3.forward*25;var s=g.Stats;
                    void Fire(string slot= null){object[] args={slot??mount.socket,aim,0f};Call(g,"Fire",args);}
                    void Hit()=>Call(g,"Incoming",f,10f);
                    float start=g.HP;
                    switch(part.id)
                    {
                        case "01": Check(s.sight>1&&s.scan>18,"视距");break;
                        case "02": Close(s.hp,(240+50)*1.25f);Check(s.turn<Yard.Stats(Blueprint.Sample(1)).turn+35,"转向");break;
                        case "03": g.Energy=0;g.Tick(1,Vector2.zero,aim,false);Close(g.Energy,15.5f);break;
                        case "04":
                            typeof(Expedition).GetField("pendingEvent",Private).SetValue(g,"gate");
                            typeof(Expedition).GetField("pendingEventPosition",Private).SetValue(g,Vector3.forward*26);
                            Call(g,"DetectEvent");Check(g.EventPart=="gate","探测距离");break;
                        case "05":case "06":case "07":case "08":case "09":case "10":
                            Check(s.hp==part.hp+50&&s.speed>0,"船架耐久");
                            if(part.id=="08"){
                                foreach(string side in new[]{"WING_L","WING_R"}){var gun=new Mount("17",side);Check(Yard.Check(b,gun)=="","翼位");b.mounts.Add(gun);}}
                            if(part.id=="09")Check(s.cargo>part.cargo&&s.scan>19.8f,"扫描/货舱");
                            if(part.id=="10")Check(s.cargo>=40,"货舱");break;
                        case "11":case "12":case "13":case "14":case "15":
                            for(int t=0;t<100;t++)g.Tick(.02f,Vector2.right,aim,false);
                            float speed=Get<Vector3>(g,"velocity").magnitude;Close(speed,s.speed*(part.id=="14"?1.15f:1));
                            if(part.kind=="Engine")Check(g.Player.transform.Find(mount.socket).GetComponentsInChildren<EngineGlow>().Length==(part.id=="12"?2:1),"尾焰");
                            if(part.id=="12"||part.id=="15")Check(Yard.Occupied(mount).Count()==(part.id=="12"?2:4),"多点");
                            if(part.id=="15"){g.Tick(.1f,Vector2.zero,aim,false);Check(Get<Vector3>(g,"velocity").magnitude<speed*.8f,"急停");}break;
                        case "16": Call(g,"Dash");Call(g,"ModuleTick",.1f);Check(g.Player.transform.position.z>1&&Get<float>(g,"phaseCooldown")>17,"冲刺");Hit();Close(start-g.HP,9);break;
                        case "17":for(int i=0;i<5;i++)Fire();Close(1000-f.hp,9*(1+1.05f+1.10f+1.15f+1.15f));break;
                        case "18":f.kind=3;f.model.transform.position=origin+Vector3.forward*4;Fire();Close(1000-f.hp,40);break;
                        case "19":n.model.transform.position=origin+Vector3.forward*14;Fire();Close(f.hp,1000);Fire();Close(f.hp,952);Close(n.hp,952);break;
                        case "20":Fire();Check(Get<IList>(g,"seekers").Count==2,"导弹数量");for(int i=0;i<80;i++)Call(g,"ModuleTick",.02f);Close(f.hp,976);Close(n.hp,976);break;
                        case "21":Fire();Close(f.hp,982);Close(n.hp,991);break;
                        case "22":var rocks=Get<List<GameObject>>(g,"rocks");rocks[0].transform.position=origin+Vector3.forward*3;Fire();Fire();Check(rocks.Count==0&&g.NextDrop.HasValue,"矿脉");Fire();Close(f.hp,993);break;
                        case "23":Fire();Close(f.hp,964);Close(n.hp,964);n.model.transform.position=f.model.transform.position+Vector3.right*4.1f;Fire();Close(n.hp,964);break;
                        case "24":Fire();Close(f.slow,3);Call(g,"EnemyTick",f,1f);Close(f.slow,2);break;
                        case "25":Fire();Check(Get<IList>(g,"seekers").Count==3,"无人机数量");for(int i=0;i<65;i++)Call(g,"ModuleTick",.1f);Check(f.hp<1000&&Get<IList>(g,"seekers").Count==0,"自主攻击/退场");break;
                        case "26":Fire();var before=n.model.transform.position;Call(g,"ModuleTick",.2f);Check(n.model.transform.position.x<before.x,"牵引");break;
                        case "27":Close(part.hp,35);Close(part.mass,24);break;
                        case "28":Hit();Close(start-g.HP,9.2f);f.model.transform.position=Vector3.right*9;Hit();Close(start-g.HP,19.2f);break;
                        case "29":Call(g,"Deploy");Hit();Close(g.HP,start);Close(Get<float>(g,"shield"),50);Call(g,"Deploy");Close(Get<float>(g,"shield"),50);break;
                        case "30":Hit();f.kind=3;Hit();Close(start-g.HP,19);break;
                        case "31":f.model.transform.position=Vector3.forward*3;Hit();Hit();Close(f.hp,988);break;
                        case "32":Hit();Close(start,g.HP);Hit();Close(start-g.HP,10);break;
                        case "33":var rock=Get<List<GameObject>>(g,"rocks")[0];rock.transform.position=Vector3.forward*40;Call(g,"Scan");Check(Get<string>(g,"status").Contains("1 处"),"扫描");break;
                        case "34":g.HP-=50;Call(g,"ModuleTick",29f);Close(start-g.HP,50);Call(g,"ModuleTick",1f);Close(start-g.HP,25);break;
                        case "35":Close(s.energy,115);Close(s.regen,16);break;
                        case "36":Fire("WEAPON");Close(s.energy-g.Energy,6/1.2f*.92f);Close(s.regen,14.5f);break;
                        case "37":Close(s.cargo,50);break;
                        case "38":f.hp=1;f.model.transform.position=Vector3.forward*10;Call(g,"Damage",f,10f);int ore=g.ore;Call(g,"Collect",1f);Call(g,"Collect",1f);Check(g.ore>ore,"吸附");break;
                        case "39":Call(g,"Deploy");var decoy=Get<GameObject>(g,"decoy");f.clock=0;f.model.transform.position=Vector3.forward*4;Call(g,"EnemyTick",f,.1f);Check(f.aim==decoy.transform.position,"转移目标");Call(g,"ModuleTick",5f);Check(Get<float>(g,"decoyCooldown")>19,"诱饵冷却");break;
                        case "40":Close(s.extractTime,.85f);break;
                    }
                    foreach(bool success in new[]{false,true})
                    {
                        var receipt=Receipt.Freeze(Guid.NewGuid().ToString("N"),success,21,2,0,1,1,b);
                        int count=db.Current.stock.Find(x=>x.id==part.id).count;db.Commit(receipt);
                        Check(db.Current.stock.Find(x=>x.id==part.id).count==count&&receipt.protection.Contains(part.name),"永久保护");
                    }
                    File.AppendAllText(file,part.id+" "+part.name+" · PASS"+Environment.NewLine);
                }finally{UnityEngine.Object.DestroyImmediate(root);}
            }
            WeaponMisses(db,file);
            Groups(db,file);
            Signals(db,file);
            File.AppendAllText(file,"MODULE PASS"+Environment.NewLine);
        }
        static void WeaponMisses(ProfileStore db,string report)
        {
            for(int id=17;id<=26;id++){
                var b=Load(id.ToString());var mount=b.mounts.Last();
                var root=new GameObject("WeaponMissTest");var g=root.AddComponent<Expedition>();
                try{
                    g.Begin(b,true,db,0,418);
                    foreach(var f in g.foes){f.model.transform.position=Vector3.back*120;f.hp=1000;}
                    foreach(var rock in Get<List<GameObject>>(g,"rocks"))rock.transform.position=Vector3.back*120;
                    Call(g,"Fire",mount.socket,Vector3.forward*20,0f);
                    if(id==19)Call(g,"Fire",mount.socket,Vector3.forward*20,0f);
                    for(int step=0;step<90;step++){Call(g,"ModuleTick",.1f);Call(g,"UpdateWeaponArt",.1f);}
                    Check(g.foes.All(f=>f.hp==1000&&f.slow<=0),"脱靶伤害/状态 "+id);
                    Check(!Get<GameObject>(g,"field")&&Get<IList>(g,"seekers").Count==0&&g.GetComponentsInChildren<LineRenderer>().All(r=>r.name!="WeaponRibbon"),"脱靶消散 "+id);
                    if(id==17){
                        var original=g.Player.transform.Find("WEAPON");
                        typeof(Expedition).GetProperty("EventPart").SetValue(g,"gate");g.ResolveEvent(true);
                        Check(original && g.Player.transform.Find("WEAPON")==original && g.Effects.Weapon("WEAPON")=="17","中继保留原武器");
                    }
                }finally{UnityEngine.Object.DestroyImmediate(root);}
            }
            File.AppendAllText(report,"10 款武器脱靶、消散及中继锁装 PASS"+Environment.NewLine);
        }
        static void Groups(ProfileStore db,string report)
        {
            string[] builds={"11:ENGINE_L 11:ENGINE_R","01:COCKPIT 05:CORE 11:ENGINE","02:COCKPIT 27:ARMOR_L 28:ARMOR_FRONT",
                "21:AUX 35:POWER","33:UTILITY 38:UTILITY_LOW 37:CARGO","25:AUX 34:UTILITY","19:WEAPON","16:THRUSTER_RL 32:ARMOR_R"};
            for(int group=0;group<builds.Length;group++)
            {
                var b=Blueprint.Sample(1);b.mounts.RemoveAll(m=>m.socket=="ARMOR_L");
                foreach(var pair in builds[group].Split(' '))
                {
                    var fields=pair.Split(':');b.mounts.RemoveAll(m=>m.socket==fields[1] || group==0&&m.socket=="ENGINE");
                    b.mounts.Add(new Mount(fields[0],fields[1]));
                }
                if(group==1)b.At("WEAPON").part="17";
                Check(Yard.Problems(b,db.Current).Count==0,"组合装配 "+group+string.Join("/",Yard.Problems(b,db.Current)));
                for(int connected=1;connected>=0;connected--)
                {
                    if(connected==0)
                    {
                        switch(group){
                            case 0:b.At("ENGINE_R").part="13";break;
                            case 1:b.At("ENGINE").part="13";break;
                            case 6:b.At("CORE").part="06";break;
                            default:b.mounts.RemoveAt(b.mounts.Count-1);break;
                        }
                    }
                    var root=new GameObject("SynergyTest");var g=root.AddComponent<Expedition>();
                    try{
                        g.Begin(b,true,db,0,418);Check(g.Stats.synergy[group]==(connected==1),"协同开关");
                        var f=g.foes[0];f.model.transform.position=Vector3.forward*4;f.hp=2000;
                        var aim=Vector3.forward*40;
                        switch(group)
                        {
                            case 0:Close(g.Stats.acceleration,connected==1?1.08f:1);Check(g.Player.GetComponentsInChildren<EngineGlow>().Length==2,"双喷焰");break;
                            case 1:Close(g.Stats.scan,18*1.1f*(connected==1?1.1f:1));break;
                            case 2:float hp=g.HP;Call(g,"Incoming",f,10f);Close(hp-g.HP,(connected==1?10*.92f*.95f:10)*(1-g.Stats.def));break;
                            case 3:object[] args={"AUX",aim,0f};Call(g,"Fire",args);Close(g.Stats.energy-g.Energy,8*(connected==1?.9f:1));
                                Check((g.Player.transform.Find("AUX/StabilizedPowerConduit")!=null)==(connected==1),"炮口反馈");break;
                            case 4:Close(g.Stats.magnet,connected==1?17:12);Close(g.Stats.cargo,connected==1?60:20);break;
                            case 5:Call(g,"Fire","AUX",aim,0f);Call(g,"ModuleTick",6.2f);Check((Get<IList>(g,"seekers").Count==3)==(connected==1),"无人机续时");
                                hp=g.HP;g.HP-=50;Call(g,"ModuleTick",24f);Close(hp-g.HP,connected==1?20:50);break;
                            case 6:Call(g,"Fire","WEAPON",aim,0f);object[] fire={"WEAPON",aim,0f};Call(g,"Fire",fire);
                                Close((float)fire[2],1/.45f);Close(Get<Vector3>(g,"velocity").magnitude,connected==1?1:3);break;
                            case 7:Call(g,"Dash");hp=g.HP;Call(g,"Incoming",f,10f);Close(hp-g.HP,connected==1?0:9);
                                Call(g,"Incoming",f,10f);Close(hp-g.HP,connected==1?9:18);break;
                        }
                    }finally{UnityEngine.Object.DestroyImmediate(root);}
                }
                File.AppendAllText(report,ShipStats.Groups[group]+" · 飞行/战斗实效及解除 PASS"+Environment.NewLine);
            }
        }
        static void Signals(ProfileStore db,string report)
        {
            var root=new GameObject("TelegraphTest");var g=root.AddComponent<Expedition>();
            try
            {
                g.Begin(Blueprint.Sample(1),true,db,4,418);
                var foes=g.foes.ToArray();Check(foes.Any(f=>f.elite),"精英样本");
                foreach(var f in foes)
                {
                    f.clock=0;f.model.transform.position=Vector3.forward*3;Call(g,"EnemyTick",f,.01f);
                    Check(f.warning&&f.signal.activeSelf,"敌群预警");
                }
                Call(g,"SpawnFoe",3,Vector3.forward*3);var boss=g.foes.Last();boss.hp=boss.max*.45f;boss.clock=0;Call(g,"EnemyTick",boss,.01f);
                Check(boss.phase&&boss.warning,"阶段预警");Call(g,"EnemyTick",boss,1.3f);Check(boss.Weak,"弱点窗口");
                var ship=Blueprint.Sample(1);Check(Yard.Check(ship,new Mount("38","UTILITY")).Contains("相邻"),"大装甲相邻预留");
                var small=Blueprint.Sample(0);var canopy=small.At("COCKPIT").Copy();canopy.offset=Vector3.down*.1f;
                Check(Yard.Check(small,canopy,small.At("COCKPIT")).Contains("碰撞"),"座舱与船架的穿插");
                File.AppendAllText(report,"普通/远程/突袭/精英/Boss 的可见预警、二阶段弱点、大件相邻与下沉碰撞 PASS"+Environment.NewLine);
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
