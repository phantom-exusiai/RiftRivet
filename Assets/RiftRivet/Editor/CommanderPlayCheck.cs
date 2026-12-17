using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Unity.XR.PXR;

namespace RiftRivet.Editor
{
    [InitializeOnLoad]
    public static class CommanderPlayCheck
    {
        const string Key="RiftRivet.CommanderTest";
        const string Save="RiftRivet.AcceptancePath";
        const string Report="Library/CommanderPlay.txt";
        static CommanderPlayCheck()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (!SessionState.GetBool(Key,false)) return;
                if (state==PlayModeStateChange.EnteredPlayMode)
                {
                    var bridge=UnityEngine.Object.FindAnyObjectByType<CommanderBridge>();
                    if (bridge) bridge.StartCoroutine(Verify());
                    else { File.WriteAllText(Report,"FAIL bridge"); EditorApplication.ExitPlaymode(); }
                }
                if (state==PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.EraseBool(Key);
                    SessionState.EraseString(Save);
                }
            };
        }

        [MenuItem("RiftRivet/PICO 4/验证驾驶舱交互")]
        public static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode ||
               UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!="Assets/Scenes/RivetHangar.unity" ||
               SessionState.GetString(Save,"")!="") throw new InvalidOperationException("请在 RivetHangar 编辑模式中单独运行");
            SessionState.SetBool(Key,true);
            SessionState.SetString(Save,Path.GetFullPath("Temp/BridgeTest-"+Guid.NewGuid().ToString("N")+"/profile.json"));
            // Reproduce a rotated layout saved by an earlier build on an isolated profile.
            var seed=new ProfileStore(SessionState.GetString(Save,""));
            seed.Change(profile=>profile.flagship.At("BAY0").socket="BAY4");
            File.WriteAllText(Report,"Started\n");
            EditorApplication.EnterPlaymode();
        }

        static IEnumerator VerifyGrab(CommanderBridge bridge,string path,Action<bool,string> check)
        {
            var ship=GameObject.Find("Flagship").transform;
            var item=Catalog.Find("18");
            Vector3 Center(Transform model) => model.TransformPoint(Vector3.up*item.size.y*.45f);
            var sample=GameObject.Find("Sample18").transform;
            var start=Center(sample);
            var free=start+new Vector3(.086f,.135f,.01f);
            var slot=ship.TransformPoint(CommanderFleet.Point(3));
            var target=slot+Vector3.up*.015f;
            var initial=File.ReadAllText(path);
            BridgeHand Hand(Vector3 p,bool closed=false) => new BridgeHand{
                valid=true,gripTracked=true,palm=p,tip=p,pinchPoint=p,grab=closed,
                rotation=Quaternion.identity,ray=new Ray(p,Vector3.back)
            };
            void Pose(BridgeHand left,BridgeHand right=default) => bridge.PreviewAssemblyHands(true,left,right);

            Pose(Hand(start));
            yield return null;
            check(GameObject.Find("GrabGuide").GetComponent<LineRenderer>().enabled,"direct hover");
            Pose(Hand(start,true));
            yield return null;
            var held=GameObject.Find("HeldPart").transform;
            check(!sample.gameObject.activeInHierarchy,"grab from rack without ray");
            var old=held.rotation;
            var moving=Hand(free,true);
            moving.rotation=Quaternion.Euler(0,56,0);
            Pose(moving,Hand(target));
            yield return null;
            check(Vector3.Distance(Center(held),free)<.001f && Quaternion.Angle(old,held.rotation)>50,"hand follows translation and rotation");
            Pose(moving,Hand(target,true));
            yield return null;
            check(Vector3.Distance(Center(held),free)<.001f,"other hand cannot steal");

            var cam=Camera.main.transform;
            var origin=new Pose(cam.position,cam.rotation);
            using(var view=new BridgeHandView(bridge.transform,true))
            {
                cam.position=ship.position+new Vector3(0,.34f,-.385f);
                cam.LookAt(ship.position-Vector3.up*.035f);
                moving.controller=true;
                moving.rotation=Quaternion.Euler(22,19,0);
                moving.fist=true;
                view.Show(moving);
                yield return new WaitForSecondsRealtime(.35f);
                ScreenCapture.CaptureScreenshot("Temp/BridgeGrab.png");
                yield return null;
                Pose(Hand(target,true));
                moving.palm=target;
                view.Show(moving);
                yield return null;
                check(Vector3.Distance(held.position,slot)<.001f && held.rotation==ship.rotation,"magnetic alignment");
                ScreenCapture.CaptureScreenshot("Temp/BridgeSnap.png");
                yield return null;
            }
            cam.SetPositionAndRotation(origin.position,origin.rotation);
            Pose(Hand(target+Vector3.up*.05f,true));
            yield return null;
            check(Vector3.Distance(held.position,slot)<.001f,"snap holds at exit margin");
            Pose(Hand(free,true));
            yield return null;
            check(Vector3.Distance(Center(held),free)<.001f,"pull away to unsnap");
            Pose(Hand(ship.position,true));
            yield return null;
            check(UnityEngine.Object.FindObjectsByType<TextMesh>().Any(t=>t.text.Contains("船体放在中央")),"reject hull socket");
            var spread=Hand(ship.position);
            spread.pinchPoint=slot;
            Pose(spread);
            yield return null;
            check(!GameObject.Find("HeldPart") && sample.gameObject.activeSelf && File.ReadAllText(path)==initial,"invalid release restored");

            Pose(default,Hand(start));
            yield return null;
            var grip=Hand(start);
            grip.controller=grip.fist=true;
            Pose(default,grip);
            yield return null;
            grip.palm=target;
            Pose(default,grip);
            yield return null;
            check(GameObject.Find("HeldPart") && File.ReadAllText(path)==initial,"right grip preview has no writes");
            grip.fist=false;
            Pose(default,grip);
            yield return null;
            yield return null;
            var saved=new ProfileStore(path).Current;
            check(saved.flagship.At("BAY3")?.part=="18" && saved.flagship.mounts.Count(m=>m.part=="18")==1 &&
                saved.stock.Find(s=>s.id=="18").count==1 && File.ReadAllText(path+".bak")==initial,"release commits once");
            string installed=File.ReadAllText(path);
            var body=GameObject.Find("Flagship/BAY3");
            var at=Center(body.transform);
            Pose(Hand(at));
            yield return null;
            Pose(Hand(at,true));
            yield return null;
            check(!body.activeSelf,"lift fitted model");
            Pose(Hand(free,true));
            yield return null;
            Pose(Hand(free));
            yield return null;
            check(body.activeSelf && !GameObject.Find("HeldPart"),"miss returns to ship");
            Pose(Hand(at,true));
            yield return null;
            var other=GameObject.Find("Flagship/BAY2");
            Pose(Hand(Center(other.transform),true));
            yield return null;
            check(!other.activeSelf,"replacement preview");
            Pose(default,Hand(free));
            yield return null;
            check(body.activeSelf && other.activeSelf && File.ReadAllText(path)==installed,"tracking loss restores both mounts");
            Pose(Hand(at,true));
            yield return null;
            check(!GameObject.Find("HeldPart"),"recovered closed hand cannot regrab");
            Pose(Hand(at));
            yield return null;
            Pose(Hand(at,true));
            yield return null;
            var back=Hand(target,true);
            back.back=true;
            Pose(back);
            yield return null;
            check(body.activeSelf && !GameObject.Find("HeldPart") && File.ReadAllText(path)==installed,"cancel leaves save untouched");
            var marker=GameObject.Find("Sample18");
            var from=Center(marker.transform);
            Pose(Hand(from));
            yield return null;
            Pose(Hand(from,true));
            yield return null;
            check(!body.activeSelf && !marker.activeSelf,"gold sample moves existing mount");
            var destination=body.transform.parent.TransformPoint(CommanderFleet.Point(5));
            Pose(Hand(destination,true));
            yield return null;
            var opening=Hand(destination);
            opening.pinchPoint=free;
            Pose(opening);
            yield return null;
            saved=new ProfileStore(path).Current;
            check(saved.flagship.At("BAY3")==null && saved.flagship.At("BAY5")?.part=="18" &&
                saved.flagship.mounts.Count(m=>m.part=="18")==1,"finger spread preserves contact and moves one part");
            bridge.PreviewAssemblyHands(false);
            yield return null;
        }

        static IEnumerator Verify()
        {
            yield return null;
            yield return null;
            string path=SessionState.GetString(Save,"");
            var mouse=InputSystem.AddDevice<Mouse>();
            var keyboard=InputSystem.AddDevice<Keyboard>();
            // Physical mouse motion can make another device current between test frames.
            void SelectTestDevices()
            {
                if(Mouse.current!=mouse) mouse.MakeCurrent();
                if(Keyboard.current!=keyboard) keyboard.MakeCurrent();
            }
            InputSystem.onAfterUpdate+=SelectTestDevices;
            void Check(bool value,string stage)
            {
                File.AppendAllText(Report,(value?"PASS ":"FAIL ")+stage+"\n");
                if(!value)
                {
                    File.AppendAllText(Report,string.Join(" | ",UnityEngine.Object.FindObjectsByType<TextMesh>().Select(t=>t.text))+"\n");
                    throw new InvalidOperationException(stage);
                }
            }
            TextMesh Find(string title) => UnityEngine.Object.FindObjectsByType<TextMesh>().FirstOrDefault(x=>x.text.Contains(title));
            IEnumerator Await(string title,float seconds=12)
            {
                float until=Time.realtimeSinceStartup+seconds;
                while(!Find(title) && Time.realtimeSinceStartup<until) yield return null;
                Check(Find(title)!=null,title);
            }
            IEnumerator Click(string title)
            {
                var text=UnityEngine.Object.FindObjectsByType<TextMesh>().FirstOrDefault(x=>x.text==title) ?? Find(title);
                Check(text!=null,title);
                Vector2 at=Camera.main.WorldToScreenPoint(text.transform.position);
                foreach(ushort button in new ushort[]{0,1,0,0})
                {
                    InputSystem.QueueStateEvent(mouse,new MouseState { position=at,buttons=button });
                    yield return null;
                }
            }
            try
            {
                Check(Camera.main.name=="BridgeCamera","camera");
                var ship=GameObject.Find("Flagship");
                Check(ship && ship.GetComponentInChildren<EngineGlow>(),"visible ship with exhaust");
                var baseRing=GameObject.Find("AssemblyPlinth");
                Check(baseRing && !baseRing.transform.IsChildOf(ship.transform),"independent plinth");
                Check(ship.transform.position.y>baseRing.transform.position.y,"ship above plinth");
                Check(Find("旋转整船").transform.forward.x>.2f && Find("部件库").transform.forward.x<-.2f,"angled controls");
                Check(GameObject.Find("HolographicConsole").GetComponentsInChildren<MeshFilter>()
                    .Any(x=>x.sharedMesh.name=="BevelKey" && x.sharedMesh.bounds.size.z>.02f),"solid buttons");
                var left=Camera.main.WorldToScreenPoint(GameObject.Find("AnchorBAY2").transform.position);
                var right=Camera.main.WorldToScreenPoint(GameObject.Find("AnchorBAY3").transform.position);
                Check(Vector3.Distance(left,right)>Screen.height*.2f,"assembly fills viewport");
                ScreenCapture.CaptureScreenshot("Temp/BridgeLayout.png");
                yield return null;
                Check(!Find("库存 ×0") && !Find("重装指挥座舱"),"hide missing inventory");
                var bridge=UnityEngine.Object.FindAnyObjectByType<CommanderBridge>();
                bridge.PreviewAssemblyHands(true);
                Check(bridge.PreviewRadio.CheckReceiver(),"UDP loopback PCM, channel isolation and duplicate rejection");
                Check(bridge.PreviewSound.Score=="Dock","dock score");
                yield return null;
                Check(GameObject.Find("Sample01") && GameObject.Find("Sample11") && !GameObject.Find("Sample02"),"rack matches owned page");
                yield return Click("下页");
                Check(Find("2 / 3"),"owned inventory pagination");
                Check(!GameObject.Find("Sample01") && GameObject.Find("Sample18"),"physical rack page change");
                yield return Click("护盾");
                Check(Find("暂无部件") && !Find("下页"),"empty category");
                Check(GameObject.Find("PartRack").transform.childCount==0,"no samples in empty category");
                yield return Click("武器");
                Check(Find("采矿激光炮") && !Find("轻型侦察座舱"),"weapon filter");
                yield return VerifyGrab(bridge,path,Check);
                yield return Click("双管散射炮");
                yield return Click("拆下选中部件");
                ship=GameObject.Find("Flagship");
                Check(new ProfileStore(path).Current.flagship.At("BAY5")==null,"desktop dismantles grabbed part");
                yield return Click("座舱");
                Check(Find("已安装"),"installed part retained");
                var testInput=new BridgeInput();
                var keys=new BridgePanel(ship.transform.root,testInput);
                keys.root.localScale=Vector3.one*.69f;
                bool ProbeKey(bool enabled=true)
                {
                    keys.Begin();
                    keys.Panel(.55f,20,.035f);
                    bool hit=keys.Button(.55f,0,.08f,.06f,"A",false,enabled);
                    keys.End();
                    return hit;
                }
                testInput.pointer=new BridgeHand{valid=true,tip=keys.root.TransformPoint(new Vector3(.55f,0,.021f)),
                    ray=new Ray(Vector3.zero,Vector3.back)};
                var cap=keys.root;
                ProbeKey();
                Check(keys.focus,"near hover on scaled wing");
                var face=cap.GetChild(0);
                Vector3 raised=face.position;
                testInput.pressed=testInput.held=true;
                Check(ProbeKey() && Vector3.Dot(face.position-raised,face.forward)>.01f,"near press travel");
                testInput.pressed=false;
                Check(!ProbeKey(),"held once");
                testInput.pressed=true;
                Check(!ProbeKey(false) && !keys.focus,"disabled key");
                keys.root.gameObject.SetActive(false);
                keys.Dispose();
                UnityEngine.Object.Destroy(keys.root.gameObject);
                Check(!GameObject.Find("PilotHandLeft"),"desktop has no synthetic hands");
                using(var leftHand=new BridgeHandView(ship.transform.root,true))
                using(var rightHand=new BridgeHandView(ship.transform.root,false))
                {
                    var probe=new BridgeHand{valid=true,controller=true,rotation=Quaternion.Euler(-20,18,0),
                        palm=new Vector3(-.19f,-.14f,.405f)};
                    leftHand.Show(probe);
                    var rig=GameObject.Find("PilotHandLeft").GetComponent<PXR_Hand>();
                    var finger=rig.handJoints[(int)HandJoint.JointIndexTip];
                    var open=finger.position;
                    probe.fist=probe.grab=true;
                    leftHand.Show(probe);
                    Check(Vector3.Distance(finger.position,open)>.045f,"controller grip and trigger");
                    probe.palm.x=.19f;
                    probe.rotation=Quaternion.Euler(-20,-18,0);
                    probe.grab=probe.fist=false;
                    rightHand.Show(probe);
                    yield return new WaitForSecondsRealtime(.35f);
                    ScreenCapture.CaptureScreenshot("Temp/BridgeHands.png");
                    yield return null;
                    var joints=new HandJointLocation[(int)HandJoint.JointMax];
                    joints[1].locationStatus=joints[10].locationStatus=HandLocationStatus.PositionValid;
                    joints[1].pose.Position=new Vector3f{x=-.2f,z=-.3f};
                    joints[10].pose.Position=new Vector3f{x=-.16f,y=.03f,z=-.45f};
                    leftHand.Show(new BridgeHand{valid=true,joints=joints});
                    Check(Vector3.Distance(finger.position,new Vector3(-.16f,.03f,.45f))<.001f,"tracked fingertip");
                    leftHand.Show(default);
                    Check(!rig.gameObject.activeSelf && GameObject.Find("PilotHandRight"),"independent hand tracking loss");
                }
                var atWing=Camera.main.WorldToScreenPoint(GameObject.Find("AnchorBAY4").transform.position);
                foreach(ushort down in new ushort[]{0,1,0,0})
                {
                    InputSystem.QueueStateEvent(mouse,new MouseState {position=atWing,buttons=down});
                    yield return null;
                }
                Check(Find("轻型侦察座舱   /"),"select mounted cockpit by handle");
                yield return Click("取消选择");
                yield return Click("轻型侦察座舱");
                Check(GameObject.Find("SelectionContour"),"selected outline");
                yield return Click("拆下选中部件");
                Check(new ProfileStore(path).Current.flagship.At("BAY4")==null,"cockpit removed before preflight");
                yield return Click("出发");
                Check(Find("请安装驾驶舱"),"preflight blocks missing cockpit");
                yield return Click("轻型侦察座舱");
                var anchor=GameObject.Find("AnchorBAY0");
                Vector2 mount=Camera.main.WorldToScreenPoint(anchor.transform.position);
                foreach(ushort button in new ushort[]{0,1,0,0})
                {
                    InputSystem.QueueStateEvent(mouse,new MouseState { position=mount,buttons=button });
                    yield return null;
                }
                Check(Find("装配已保存"),"install");
                yield return null;
                Check(new ProfileStore(path).Current.flagship.At("BAY0")?.part=="01","restore and reload cockpit");
                ScreenCapture.CaptureScreenshot("Temp/BridgeDock.png");
                yield return Click("技能树");
                Check(!baseRing.activeInHierarchy,"hide plinth outside assembly");
                Check(Find("超级星舰"),"tree");
                ScreenCapture.CaptureScreenshot("Temp/BridgeTree.png");
                yield return Click("每日任务");
                Check(Find("每日巡逻"),"daily");
                ScreenCapture.CaptureScreenshot("Temp/BridgeDaily.png");
                yield return Click("飞船组装");
                yield return Click("出发");
                yield return new WaitForSecondsRealtime(.62f);
                var gateObject=GameObject.Find("FlightDeck/WormholeTransit");
                Check(!baseRing.activeInHierarchy && gateObject &&
                    gateObject.GetComponent<MeshFilter>().sharedMesh.bounds.size.z>.3f,"volumetric departure gate");
                ScreenCapture.CaptureScreenshot("Temp/BridgeLaunch.png");
                yield return Await("首航");
                Check(Find("副本虫洞") && GameObject.Find("HelmGlobe"),"combat type and helm");
                var cabin=GameObject.Find("CockpitFrame").GetComponent<MeshFilter>();
                var globe=GameObject.Find("TacticalGlobe").transform;
                var helmOrigin=globe.localPosition;
                var profile=bridge.PreviewProfile;
                BridgeHand Palm(float side) => new BridgeHand { valid=true,palm=globe.position+globe.right*side*.123f };
                int initialRank=profile.hullRank;
                try
                {
                    for(int rank=0;rank<CommanderFleet.Classes.Length;rank++)
                    {
                        profile.hullRank=rank;
                        yield return null;
                        Check(cabin.sharedMesh.name=="CabinTier"+rank && cabin.sharedMesh.bounds.size.z>2.8f &&
                            globe.localPosition==helmOrigin && Find(CommanderFleet.Classes[rank]),"cockpit tier "+rank);
                        ScreenCapture.CaptureScreenshot("Temp/BridgeCabin"+rank+".png");
                        yield return null;
                        bridge.PreviewAssemblyHands(true,Palm(-1),Palm(1));
                        yield return null;
                        Check(Find("双手接管"),"same helm tier "+rank);
                        bridge.PreviewAssemblyHands(false);
                        yield return null;
                    }
                }
                finally { profile.hullRank=initialRank; bridge.PreviewAssemblyHands(false); }
                yield return null;
                ScreenCapture.CaptureScreenshot("Temp/BridgeFlight.png");
                yield return Click("舒适设置");
                bool continuous=Find("转向   /   连续");
                Check(continuous || Find("转向   /   分段"),"steering mode visible");
                yield return Click("继续");
                if(continuous)
                {
                    var sky=GameObject.Find("CelestialSphere").transform;
                    Quaternion origin=sky.localRotation;
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(UnityEngine.InputSystem.Key.D));
                    yield return null;
                    yield return null;
                    Check(Quaternion.Angle(origin,sky.localRotation)<3,"no first-frame snap");
                    yield return new WaitForSecondsRealtime(.45f);
                    Quaternion held=sky.localRotation;
                    Check(Quaternion.Angle(origin,held)>3,"keyboard turns ship");
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(UnityEngine.InputSystem.Key.A));
                    yield return null;
                    yield return null;
                    Check(Quaternion.Angle(origin,sky.localRotation)>Quaternion.Angle(origin,held),"brake before reversal");
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                    yield return new WaitForSecondsRealtime(.65f);
                    yield return Click("对准   /   浅滩");
                    Check(Find("取消对准"),"smooth return to tutorial gate");
                    yield return Click("推进");
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(UnityEngine.InputSystem.Key.D));
                    yield return null;
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                    yield return new WaitForSecondsRealtime(.35f);
                    Check(!Find("取消对准") && Find("航速   0"),"manual takeover cancels queued thrust");
                    yield return Click("对准   /   浅滩");
                    yield return Await("对准   /   浅滩");
                }
                yield return Click("推进");
                float deadline=Time.realtimeSinceStartup+15;
                while(!Find("进入浅滩") && Time.realtimeSinceStartup<deadline) yield return null;
                yield return new WaitForSecondsRealtime(1.6f);
                Check(Find("进入浅滩"),"approach holds for confirmation");
                ScreenCapture.CaptureScreenshot("Temp/BridgeGate.png");
                yield return Click("进入浅滩");
                yield return new WaitForSecondsRealtime(.55f);
                ScreenCapture.CaptureScreenshot("Temp/BridgeTransit.png");
                yield return Await("指挥官");
                Check(bridge.PreviewSound.Score=="Battle0","combat score");
                yield return Click("自动开火");
                yield return new WaitForSecondsRealtime(1.23f);
                var foes=GameObject.Find("StarSystem").GetComponentsInChildren<Transform>()
                    .Where(x=>x.name.StartsWith("Hostile_")).ToArray();
                Check(foes.Length==3 && foes.All(x=>x.GetComponentsInChildren<MeshRenderer>().Any(m=>m.isVisible)
                    && Camera.main.WorldToViewportPoint(x.position).z>0
                    && x.lossyScale.x/Camera.main.WorldToScreenPoint(x.position).z>.035f),"three visible exterior ships");
                yield return Click("切换目标");
                Check(Find("手动开火"),"manual mode retained");
                yield return Click("手动开火");
                ScreenCapture.CaptureScreenshot("Temp/BridgeBattle.png");
                for(int wave=0;wave<2;wave++)
                {
                    deadline=Time.realtimeSinceStartup+25;
                    while(!Find("本局强化") && Time.realtimeSinceStartup<deadline) yield return null;
                    Check(Find("本局强化"),"draft");
                    if(wave==0) ScreenCapture.CaptureScreenshot("Temp/BridgeDraft.png");
                    yield return Click(" +");
                }
                yield return Click("保留原件");
                yield return new WaitForSecondsRealtime(1.39f);
                ScreenCapture.CaptureScreenshot("Temp/BridgeBoss.png");
                deadline=Time.realtimeSinceStartup+25;
                while(!Find("航道安全") && Time.realtimeSinceStartup<deadline) yield return null;
                Check(Find("航道安全"),"boss defeated");
                yield return Click("启动撤离");
                deadline=Time.realtimeSinceStartup+12;
                while(!Find("成功撤离") && Time.realtimeSinceStartup<deadline) yield return null;
                Check(Find("成功撤离"),"receipt");
                Check(Find("返回基地") && Find("继续航行"),"success actions");
                string settled=File.ReadAllText(path);
                ScreenCapture.CaptureScreenshot("Temp/BridgeReturn.png");
                yield return Click("继续航行");
                yield return Await("信标导航");
                Check(Find("银心旋臂") && Find("航速   0") && !Find("进入浅滩") &&
                    !Find("成功撤离") && File.ReadAllText(path)==settled,"resume clear of gate, same sector, no reward replay");
                ScreenCapture.CaptureScreenshot("Temp/BridgeResume.png");
                for(int gate=0;gate<5;gate++) yield return Click("切换信标");
                yield return Click("对准   /   跃迁");
                Check(Find("取消对准"),"warp alignment in progress");
                yield return Click("取消对准");
                yield return Click("对准   /   跃迁");
                yield return Click("推进");
                yield return Await("跃迁至未知星域");
                Check(Find("跃迁虫洞") && Find("随机传送"),"warp type and travel cue");
                ScreenCapture.CaptureScreenshot("Temp/BridgeJump.png");
                yield return Click("跃迁至未知星域");
                yield return Await("信标导航");
                Check(!Find("银心旋臂") && !Find("指挥官") && new ProfileStore(path).Current.records.Count==1,"jump without settlement");
                ScreenCapture.CaptureScreenshot("Temp/BridgeWarp.png");
                Check(Find("跃迁完成") && Find("接近   /") && bridge.PreviewSound.Score=="Orbit","arrival feedback");
                yield return Click("自动观测");
                yield return Await("重听讲解",18);
                yield return new WaitForSecondsRealtime(.38f);
                Check(bridge.PreviewSound.Speaking,"proximity narration");
                ScreenCapture.CaptureScreenshot("Temp/BridgeStudy.png");
                var seen=new System.Collections.Generic.HashSet<int>();
                for(int count=0;count<6;count++)
                {
                    if(count>0)
                    {
                        yield return Click("切换观测点");
                        yield return Click("自动观测");
                        yield return Await("重听讲解",25);
                        yield return new WaitForSecondsRealtime(.25f);
                    }
                    int id=bridge.PreviewGuide;
                    Check(id>=0 && seen.Add(id) && bridge.PreviewSound.Speaking &&
                        GameObject.Find("Narrator").GetComponent<AudioSource>().clip.name=="Guide"+id,"observation and offline guide "+id);
                    ScreenCapture.CaptureScreenshot("Temp/BridgeSight"+id+".png");
                    yield return null;
                }
                yield return Click("宇宙电台");
                yield return Await("搜索并加入");
                foreach(char digit in "001234") yield return Click(digit.ToString());
                Check(Find("001234"),"six digit leading zeros");
                yield return Click("自动搜索");
                yield return new WaitForSecondsRealtime(.7f);
                AudioSource player=GameObject.Find("ClassicalRadio").GetComponent<AudioSource>();
                Check(player.clip && player.isPlaying,"classical stream starts");
                var song=player.clip;
                ScreenCapture.CaptureScreenshot("Temp/BridgeRadio.png");
                yield return Click("下一首");
                Check(player.clip!=song,"next different track");
                yield return Click("关闭电台");
                Check(!player.isPlaying,"stop radio");
                yield return Click("返回驾驶");
                yield return Click("前往跃迁虫洞");
                yield return Await("确认跃迁",26);
                yield return Click("确认跃迁");
                yield return Await("信标导航");
                Check(Find("跃迁完成") && File.ReadAllText(path)==settled,"quick jump no extra settlement");
                yield return Click("返回基地");
                yield return Await("飞船组装");
                Check(new ProfileStore(path).Current.records.Count==1,"return");
                yield return Click("出发");
                yield return Await("信标导航");
                yield return Click("推进");
                yield return Await("进入浅滩");
                yield return Click("进入浅滩");
                yield return Await("指挥官");
                bridge.PreviewBattle.hp=.01f;
                bridge.PreviewBattle.enemies[0].clock=0;
                yield return Await("战败返航");
                Check(!Find("继续航行") && Find("返回基地"),"defeat only permits return");
                yield return Click("返回基地");
                yield return Await("飞船组装");
                Check(new ProfileStore(path).Current.records.Count==2,"separate defeat settled once");
                File.AppendAllText(Report,"COMPLETE\n");
            }
            finally
            {
                InputSystem.onAfterUpdate-=SelectTestDevices;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                if (path.StartsWith(Path.GetFullPath("Temp/BridgeTest-")) && File.Exists(path))
                {
                    File.Delete(path);
                    if(File.Exists(path+".bak")) File.Delete(path+".bak");
                    Directory.Delete(Path.GetDirectoryName(path));
                }
                EditorApplication.ExitPlaymode();
            }
        }
    }
}
