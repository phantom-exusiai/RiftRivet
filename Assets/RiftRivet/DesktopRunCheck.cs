using System;
using System.IO;
using System.Linq;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RiftRivet
{
    // Replays desktop acceptance in a separate profile across two launches.
    public sealed class DesktopRunCheck : MonoBehaviour
    {
        static string Session
        {
            get {
#if UNITY_EDITOR
                return UnityEditor.SessionState.GetString("RiftRivet.DesktopVerification","");
#else
                var option=Environment.GetCommandLineArgs().FirstOrDefault(s=>s.StartsWith("-rift-verify="));
                return option!=null && Guid.TryParse(option.Substring(13),out var id) ? id.ToString("N") : "";
#endif
            }
        }
        public static bool Enabled=>Session!="";
        public static string DirectoryPath=>Path.Combine(Application.temporaryCachePath,"DesktopVerification",Session);
        public static string ProfilePath=>Path.Combine(DirectoryPath,"profile.json");
        void Log(string s)=>File.AppendAllText(Path.Combine(DirectoryPath,"results.txt"),s+Environment.NewLine);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){if(Enabled)new GameObject("DesktopAcceptance").AddComponent<DesktopRunCheck>();}
        void Start(){Application.runInBackground=true;Directory.CreateDirectory(DirectoryPath);StartCoroutine(Guard());}
        IEnumerator Guard()
        {
            var steps=Run();
            while(true)
            {
                object current;
                try{if(!steps.MoveNext())break;current=steps.Current;}
                catch(Exception e){Log("FAIL "+e);break;}
                yield return current;
            }
#if UNITY_EDITOR
            UnityEditor.SessionState.EraseString("RiftRivet.DesktopVerification");UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }
        static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        static Vector2 Ahead(Vector3 delta)=>new Vector2(delta.x,delta.z).normalized;
        Keyboard keyboard; Mouse mouse;
        void InputFrame(Vector2 point,bool fire,params Key[] keys)
        {
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
            InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=(ushort)(fire?1:0)});
            InputSystem.Update();
        }
        void Pilot(Expedition g,Vector2 motion,Vector3 aim,bool fire,params Key[] extra)
        {
            var keys=extra.ToList();
            if(motion.x>.35f)keys.Add(Key.D);
            if(motion.x<-.35f)keys.Add(Key.A);
            if(motion.y>.35f)keys.Add(Key.W);
            if(motion.y<-.35f)keys.Add(Key.S);
            InputFrame(Camera.main.WorldToScreenPoint(aim),fire,keys.ToArray());
            g.ReadControls(.035f);
        }
        void DockPhoto(string name)
        {
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(DirectoryPath,name+".png"),image.EncodeToPNG());
            Destroy(image);
        }
        IEnumerator InspectDock(Hangar h)
        {
            var end=new WaitForEndOfFrame();
            h.OpenFacility(0);h.LoadSlot(0);
            Require(!h.ShipDisplay.Find("DockFixtures"),"空闲工装");
            yield return end;DockPhoto("DockIdle");
            h.SelectPart("17");
            Require(h.Notice.Contains("速射脉冲炮") && h.Notice.Contains("主武器槽") &&
                !h.Install() && !h.ShipDisplay.Find("DockFixtures"),"库存已用完时当场说明位置");
            yield return null;yield return end;DockPhoto("StockInUse");
            h.SelectPart("17",h.Ship.At("WEAPON"));
            Require(h.Preview("WEAPON")=="" && h.Install(),"移动原件复用同一件库存");
            h.Cancel();h.Remove("WEAPON");h.SelectPart("17");
            var fixture=h.ShipDisplay.Find("DockFixtures/Coupler_WEAPON");
            Require(fixture&&fixture.GetComponentInChildren<MeshRenderer>().sharedMaterials.All(m=>m&&m.shader.name.Contains("Universal Render Pipeline")),"金属安装座");
            InputSystem.QueueStateEvent(mouse,new MouseState{position=Vector2.zero});yield return null;yield return end;DockPhoto("DockCoupler");
            // Exercise the closest screen projection against the same ship at competing yaw angles.
            float nearest=float.PositiveInfinity;int overlapAngle=0;
            var nodes=Yard.Sockets(h.Ship.Hull);
            Vector2 Project(Socket n)=>Camera.main.WorldToScreenPoint(h.ShipDisplay.TransformPoint(n.position));
            for(int angle=0;angle<360;angle+=5){
                var origin=Project(nodes.First(n=>n.id=="WEAPON"));
                float distance=nodes.Where(n=>n.id!="WEAPON").Min(n=>Vector2.Distance(origin,Project(n)));
                if(distance<nearest){nearest=distance;overlapAngle=angle;}
                h.Orbit(5);
            }
            h.Orbit(overlapAngle);
            Vector2 crowded=Project(nodes.First(n=>n.id=="WEAPON"));
            InputSystem.QueueStateEvent(mouse,new MouseState{position=crowded});yield return null;yield return null;
            Require(h.Notice.StartsWith("主武器槽")&&h.Notice.Contains("可吸附"),"相邻投影选择 "+h.Notice);
            Log("相邻槽投影间距 "+nearest.ToString("F1")+" px，选择正确");
            h.Orbit(14-overlapAngle);
            var center=new Vector2(Screen.width*.5f,Screen.height*.5f);
            var initial=h.ShipDisplay.rotation;
            IEnumerator MouseEvent(Vector2 pos,ushort buttons){
                InputSystem.QueueStateEvent(mouse,new MouseState{position=pos,buttons=buttons});
                yield return null;yield return null;
            }
            foreach(var step in new[]{MouseEvent(center,2),MouseEvent(center+Vector2.right*62,2)}){
                while(step.MoveNext())yield return step.Current;
            }
            var yawed=h.ShipDisplay.rotation;
            Require(Quaternion.Angle(initial,yawed)>5,"右键横向转船");
            var raised=center+new Vector2(62,35);
            var pitch=MouseEvent(raised,2);while(pitch.MoveNext())yield return pitch.Current;
            var tilted=h.ShipDisplay.rotation;
            Require(Vector3.Angle(yawed*Vector3.up,tilted*Vector3.up)>4,"右键查看船腹");
            var release=MouseEvent(raised,0);while(release.MoveNext())yield return release.Current;
            Require(h.Ship.At("WEAPON")==null && Quaternion.Angle(tilted,h.ShipDisplay.rotation)<.1f,"释放保持视角及蓝图");
            Log("ORBIT PASS · 鼠标横转、俯仰与释放");
            var node=Yard.Sockets(h.Ship.Hull).First(n=>n.id=="WEAPON");
            Vector2 point=Camera.main.WorldToScreenPoint(h.ShipDisplay.TransformPoint(node.position));
            InputSystem.QueueStateEvent(mouse,new MouseState{position=point});yield return null;yield return null;
            Require(h.Notice.Contains("可吸附"),"旋转后目标投影 "+h.Notice);
            yield return end;DockPhoto("DockFit");
            InputSystem.QueueStateEvent(mouse,new MouseState{position=point,buttons=1});yield return null;yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState{position=point});yield return null;yield return null;
            Require(h.Ship.At("WEAPON")?.part=="17"&&h.Store.Current.tutorial==3,"直接成功推进教学");
            h.SelectPart("17",h.Ship.At("WEAPON"));Require(h.Preview("ENGINE").Contains("类别")&&!h.Install(),"错槽拦截");h.Cancel();
            h.LoadSlot(1);
            var originalLoadout=JsonUtility.ToJson(h.Ship);
            var inventory=JsonUtility.ToJson(h.Store.Current);
            h.SelectPart("17");
            var occupiedPoint=Project(Yard.Sockets(h.Ship.Hull).First(n=>n.id=="WEAPON"));
            var hoverReplacement=MouseEvent(occupiedPoint,1);
            while(hoverReplacement.MoveNext()) yield return hoverReplacement.Current;
            Require(h.Notice.Contains("替换双管散射炮") && JsonUtility.ToJson(h.Ship)==originalLoadout,"替换前预告原件并保留蓝图");
            yield return end;DockPhoto("DockReplace");
            var dropReplacement=MouseEvent(occupiedPoint,0);
            while(dropReplacement.MoveNext()) yield return dropReplacement.Current;
            Require(h.Ship.At("WEAPON")?.part=="17" && h.Ship.mounts.Count(m=>m.socket=="WEAPON")==1 &&
                JsonUtility.ToJson(h.Store.Current)==inventory,"松开替换且库存总量保持");
            h.UndoEdit();
            Require(JsonUtility.ToJson(h.Ship)==originalLoadout,"一次撤销恢复原件");
            h.Remove("ENGINE");
            h.Store.Change(p=>{var item=p.stock.Find(s=>s.id=="12");item.unlocked=true;item.count=0;p.ore+=2+2*Catalog.Find("12").rarity;});
            h.SelectPart("12");Require(h.Notice.Contains("尚无实物") && !h.Install(),"缺件时提示制作");
            Require(Progression.Fabricate(h.Store,Catalog.Find("12")),"制作缺少的引擎");
            h.SelectPart("12");
            Require(h.ShipDisplay.Find("DockFixtures/Coupler_ENGINE_L")&&h.ShipDisplay.Find("DockFixtures/Coupler_ENGINE_R"),"双座联动");
            h.OpenFacility(6);Require(!h.ShipDisplay.Find("DockFixtures"),"切页清理");
            h.OpenFacility(0);h.LoadSlot(4);
            Require(h.WorkbenchParts.First().id=="05" && h.WorkbenchParts.All(p=>p.category=="船体"),"空槽默认船体");
            Require(h.CategoryMarks("CORE",true),"空方案高亮船架基座");
            yield return end;DockPhoto("WorkbenchHullCatalog");
            int[] expectedCounts={40,6,4,6,5,6,3,3,9};
            for(int i=0;i<expectedCounts.Length;i++){
                h.SelectWorkbenchCategory(i);
                Require(h.WorkbenchParts.Count()==expectedCounts[i],"目录分类 "+Hangar.WorkbenchCategories[i]);
            }
            h.LoadSlot(4);
            h.SelectPart(h.WorkbenchParts.First().id);
            Require(h.Preview("CORE")=="" && h.Install(),"从空槽目录安装首个船体");
            h.SelectWorkbenchCategory(3);
            Require(h.CategoryMarks("WEAPON",true) && !h.CategoryMarks("CORE",true),"主武器安装座提示");
            yield return null;yield return end;DockPhoto("WorkbenchWeaponCatalog");
            h.SelectWorkbenchCategory(1);
            Require(h.CategoryMarks("CORE",true),"已有船体可换装");
            h.UndoEdit();
            h.SelectPart("17");Require(h.Notice.Contains("船架"),"空蓝图提示");
            h.SelectPart("05");Require(h.ShipDisplay.Find("DockFixtures/Coupler_CORE"),"空蓝图船架基座");
            h.Cancel();yield return null;Require(!h.ShipDisplay.Find("DockFixtures"),"取消清理");
            h.OpenFacility(1);h.LoadSlot(0);
            var savedShip=JsonUtility.ToJson(h.Ship);
            var before=h.ShipDisplay.rotation;
            var sidebar=new Vector2(249*Mathf.Min(Screen.width/1060f,Screen.height/645f),center.y);
            IEnumerator Drag(Vector2 from,Vector2 to){
                foreach(var e in new[]{MouseEvent(from,2),MouseEvent(to,2),MouseEvent(to,0)})
                    while(e.MoveNext())yield return e.Current;
            }
            var sideDrag=Drag(sidebar,center);while(sideDrag.MoveNext())yield return sideDrag.Current;
            Require(Quaternion.Angle(before,h.ShipDisplay.rotation)<.1f,"蓝图侧栏输入");
            h.RequestDelete(0);var blocked=Drag(center,raised);while(blocked.MoveNext())yield return blocked.Current;
            Require(Quaternion.Angle(before,h.ShipDisplay.rotation)<.1f,"确认删除期间视角");h.CancelDialog();
            var turn=Drag(center,raised);while(turn.MoveNext())yield return turn.Current;
            var after=h.ShipDisplay.rotation;
            Require(Quaternion.Angle(before,after)>5&&Vector3.Angle(before*Vector3.up,after*Vector3.up)>3,"蓝图双轴环视");
            Require(savedShip==JsonUtility.ToJson(h.Ship),"环视保持蓝图");
            h.LoadSlot(1);Require(Quaternion.Angle(after,h.ShipDisplay.rotation)<.1f,"换方案保持视角");
            h.LoadSlot(0);Log("BLUEPRINT ORBIT PASS · 双轴、侧栏、确认提示、换方案及蓝图数据");
            Log("DOCK PASS · 空闲、材质、满槽、直接安装、旋转投影、错槽、多点、空蓝图、取消及切页");
        }
        IEnumerator Run()
        {
            yield return null;
            while(!Application.isEditor && !UnityEngine.Rendering.SplashScreen.isFinished)yield return null;
            yield return new WaitForSecondsRealtime(.4f);
            var h=FindAnyObjectByType<Hangar>();Require(h&&h.Ship!=null,"船坞场景");
            var db=h.Store;string snapshot=Path.Combine(DirectoryPath,"snapshot.json");
            if(File.Exists(snapshot))
            {
                Require(File.ReadAllText(snapshot)==JsonUtility.ToJson(db.Current),"跨启动档案");
                Require(h.Launch(false),"重启后再出征");
                while(h.Launching) yield return null;
                Log("RESTART PASS");
                if(Environment.GetCommandLineArgs().Contains("-verify-return")){
                    var flight=FindAnyObjectByType<Expedition>();var beacon=Expedition.Gate;
                    while(flight.InTransit) yield return null;
                    for(int i=0;i<45000&&flight.Result==null&&flight.foes.Count>0;i++){
                        if(flight.Effects.Choices.Length>0){flight.ChooseSkill(flight.Effects.Choices[0]);continue;}
                        if(flight.EventPart!=null){flight.ResolveEvent(false);continue;}
                        var target=flight.foes.OrderBy(f=>(f.model.transform.position-flight.Player.transform.position).sqrMagnitude).First();
                        var delta=target.model.transform.position-flight.Player.transform.position;var direction=Ahead(delta);
                        var stick=delta.magnitude>12?direction:delta.magnitude<6?-direction:Vector2.zero;
                        if(flight.foes.Any(f=>f.warning&&Vector3.Distance(f.aim,flight.Player.transform.position)<4))stick=new Vector2(direction.y,-direction.x);
                        flight.Tick(.035f,stick,target.model.transform.position,true);
                        if(flight.HP<flight.Stats.hp*.85f)flight.ActivateSkill();
                        if(i%100==0)yield return null;
                    }
                    if(flight.Effects.Choices.Length>0)flight.ChooseSkill(flight.Effects.Choices[0]);
                    if(flight.EventPart!=null)flight.ResolveEvent(false);
                    for(int i=0;i<5000&&Vector3.Distance(beacon,flight.Player.transform.position)>1.5f;i++)flight.Tick(.025f,Ahead(beacon-flight.Player.transform.position),beacon,false);
                    flight.Extract();
                    for(int i=0;i<400&&flight.Result==null;i++)flight.Tick(.025f,Vector2.zero,beacon,false);
                    Require(flight.Result!=null&&flight.Result.success,"旧档实飞结算");
                    flight.GetComponentInParent<GameplayFlow>().ReturnToHangar();Log("LEGACY RETURN PASS");
                }
                yield break;
            }
            foreach(int page in new[]{0,2,3,4,5,6,1}){h.OpenFacility(page);yield return null;}
            h.OpenFacility(2);yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(DirectoryPath,"warehouse.png"));yield return null;
            h.OpenFacility(5);yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(DirectoryPath,"navigation.png"));yield return null;
            h.OpenFacility(6);h.Orbit(30);h.Inspect("WEAPON");yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(DirectoryPath,"showroom.png"));yield return null;
            keyboard=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();
            var dock=InspectDock(h);
            while(dock.MoveNext())yield return dock.Current;
            h.RequestSave(3);h.SetDefault();
            Require(db.Current.tutorial==4,"真实教学进度");
            for(int run=0;run<7;run++)
            {
                int tier=run<=1?0:Math.Min(4,run-2);
                h.OpenFacility(5);Require(h.SelectTier(tier),"难度未开放 "+tier);
                h.LoadSlot(run<2?3:1);
                if(run==6)
                {
                    // Fly the last sector with a built and saved heavy loadout.
                    var item=Catalog.Find("35");Require(Progression.Fabricate(db,item),"反应堆制作");
                    h.SelectPart("35");h.Preview("POWER");Require(h.Install(),"反应堆安装");
                    h.RequestSave(4);h.SetDefault();
                }
                // Let Hangar.Update see a release and a new press on separate input frames.
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Enter));
                yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                Require(h.Launching,$"航次 {run+1} 导航未启动：{h.Notice}");
                while(h.Launching) yield return null;
                var g=FindAnyObjectByType<Expedition>();Require(g!=null,"远征");
                while(g.InTransit) yield return null;
                int initial=g.foes.Count;Require(initial==Wormhole.All[tier].count,"导航与实战");
                if(run==0)
                {
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(DirectoryPath,"expedition.png"));yield return null;
                }
                // The accelerated replay drives ReadControls/Tick itself between yields.
                g.enabled=false;
                if(run==0)
                {
                    var origin=g.Player.transform.position;
                    for(int i=0;i<8;i++)Pilot(g,Vector2.right,Vector3.forward*30,false);
                    Require(Vector3.Distance(origin,g.Player.transform.position)>.1f,"WASD 实际输入");
                }
                if(run==1)
                {
                    for(int i=0;i<2000&&g.ore==0&&g.Result==null;i++)
                    {
                        if(g.Effects.Choices.Length>0){g.ChooseSkill(g.Effects.Choices[0]);continue;}
                        if(g.EventPart!=null){g.ResolveEvent(false);continue;}
                        var drop=g.NextDrop;
                        if(drop.HasValue)
                        {
                            Pilot(g,Ahead(drop.Value-g.Player.transform.position),drop.Value,false);
                            continue;
                        }
                        var foe=g.foes.OrderBy(f=>(f.model.transform.position-g.Player.transform.position).sqrMagnitude).First();
                        var pos=foe.model.transform.position;
                        var delta=pos-g.Player.transform.position;
                        // Keep the gun on target while the fighter crosses our bow.
                        var motion=delta.magnitude>12 ? Ahead(delta) : Vector2.zero;
                        Pilot(g,motion,pos,true);
                    }
                    Require(g.ore>0,$"战败样本未拾取矿料：击破 {g.kills}，耐久 {g.HP:0}");
                    for(int i=0;i<12000&&g.Result==null;i++)Pilot(g,Vector2.zero,Vector3.forward,false);
                    Require(g.Result!=null&&!g.Result.success && g.Result.ore==g.ore,"敌舰击毁且战败结算记录实际矿料");
                }
                else
                {
                    int offers=0,events=0;bool weak=false;
                    for(int i=0;i<45000&&g.Result==null;i++)
                    {
                        if(g.Effects.Choices.Length>0){if(run==0){Pilot(g,Vector2.zero,Vector3.forward,false);Pilot(g,Vector2.zero,Vector3.forward,false,Key.Digit1);}
                            else g.ChooseSkill(g.Effects.Choices.Contains(0)?0:g.Effects.Choices[0]);offers++;continue;}
                        if(g.EventPart!=null){if(run==0){Pilot(g,Vector2.zero,Vector3.forward,false);Pilot(g,Vector2.zero,Vector3.forward,false,g.EventPart=="gate"?Key.Enter:Key.Escape);}
                            else g.ResolveEvent(g.EventPart=="gate");events++;continue;}
                        if(g.foes.Count==0)break;
                        var foe=g.foes.OrderBy(f=>(f.model.transform.position-g.Player.transform.position).sqrMagnitude).First();
                        var pos=foe.model.transform.position;var delta=pos-g.Player.transform.position;
                        var direction=Ahead(delta);
                        var stick=delta.magnitude>12?direction:delta.magnitude<6?-direction:Vector2.zero;
                        if(g.foes.Any(f=>f.warning&&Vector3.Distance(f.aim,g.Player.transform.position)<4))
                            stick=new Vector2(direction.y,-direction.x);
                        weak|=foe.Weak;if(run==0)Pilot(g,stick,pos,true);else g.Tick(.035f,stick,pos,true);
                        if(g.HP<g.Stats.hp*.85f)g.ActivateSkill();
                        if(i%100==0)yield return null;
                    }
                    Require(g.Result==null&&g.foes.Count==0,"未打通 "+tier+" HP "+g.HP+" 击败 "+g.kills);
                    for(int i=0;i<2500&&g.NextDrop.HasValue&&g.ore+g.gear<g.Stats.cargo;i++)
                    {
                        var pos=g.NextDrop.Value;if(run==0)Pilot(g,Ahead(pos-g.Player.transform.position),pos,false);else g.Tick(.035f,Ahead(pos-g.Player.transform.position),pos,false);
                    }
                    var gate=Expedition.Gate;
                    var relay=g.transform.Find("ExtractionRelay");if(run%2==0&&relay)gate=relay.position;
                    for(int i=0;i<5000&&Vector3.Distance(gate,g.Player.transform.position)>1.5f;i++){if(run==0)Pilot(g,Ahead(gate-g.Player.transform.position),gate,false);else g.Tick(.025f,Ahead(gate-g.Player.transform.position),gate,false);}
                    if(run==0)Pilot(g,Vector2.zero,gate,false,Key.E);else g.Extract();for(int i=0;i<400&&g.Result==null;i++)g.Tick(.025f,Vector2.zero,gate,false);
                    Require(g.Result!=null&&g.Result.success,"撤离 "+tier);
                    Log($"第 {tier+1} 档 · 初始敌群 {initial} · 弱点 {weak} · 升级 {offers} · 事件 {events} · 撤离点 {gate}");
                }
                Log($"航次 {run+1} {g.LaunchShip.name} {g.Stats.speed:F2}m/s · "+g.Result.Details.Replace("\n"," / "));
                g.enabled=true;
                var flow=g.GetComponentInParent<GameplayFlow>();
                if(g.Result.success)
                {
                    float deadline=Time.realtimeSinceStartup+30;
                    while(h.DockedReceipt!=g && Time.realtimeSinceStartup<deadline) yield return null;
                    Require(h.DockedReceipt==g,$"航次 {run+1} 未到达返航结算");
                }
                flow.ReturnToHangar();yield return null;
                if(run==0){h.OpenFacility(3);InputFrame(Vector2.zero,false,Key.Digit1);h.ReadControls();InputFrame(Vector2.zero,false,Key.Enter);h.ReadControls();
                    Require(db.Current.tech[0]==1,"采矿后研究");Require(Progression.Claim(db,0,DateTime.UtcNow),"任务领奖");}
            }
            Require(db.Current.records.Count==7&&db.Current.returns==6&&db.Current.openTier==4&&db.Current.tutorial==6,"双结局/五档/教学");
            InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keyboard);
            File.WriteAllText(snapshot,JsonUtility.ToJson(db.Current));Log($"PLAY PASS · 矿料 {db.Current.ore} · 科技 {string.Join("/",db.Current.tech)} · 蓝图 {db.Current.slots.Count(b=>b!=null&&!string.IsNullOrEmpty(b.id))} · 结算 {db.Current.records.Count}");
        }
    }
}
