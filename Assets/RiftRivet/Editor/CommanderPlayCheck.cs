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
                moving.palm=target+new Vector3(.056f,.006f,-.008f);
                view.Show(moving);
                yield return null;
                check(Vector3.Distance(held.position,slot)<.001f && held.rotation==ship.rotation,"magnetic alignment");
                var preview=GameObject.Find("PlacementPreview");
                check(preview && preview.transform.parent==ship && Vector3.Distance(preview.transform.position,slot)<.001f &&
                    preview.transform.rotation==ship.rotation && !held.gameObject.activeSelf && !GameObject.Find("AnchorBAY3") &&
                    preview.GetComponentsInChildren<MeshRenderer>().Any(r=>r.sharedMaterial.shader.name=="RiftRivet/DockFitProjection" &&
                        r.sharedMaterial.GetFloat("_Hologram")==1) && preview.GetComponentsInChildren<MeshRenderer>().Any(r=>r.name=="SelectionContour"),
                    "hologram aligned with outline and no opaque duplicate");
                ScreenCapture.CaptureScreenshot("Temp/BridgeSnap.png");
                yield return null;
            }
            cam.SetPositionAndRotation(origin.position,origin.rotation);
            Pose(Hand(target+Vector3.up*.05f,true));
            yield return null;
            check(GameObject.Find("PlacementPreview") && Vector3.Distance(held.position,slot)<.001f,"snap holds at exit margin");
            Pose(Hand(free,true));
            yield return null;
            check(held.gameObject.activeSelf && !GameObject.Find("PlacementPreview") && GameObject.Find("AnchorBAY3") && Vector3.Distance(Center(held),free)<.001f,"pull away to unsnap");
            Pose(Hand(ship.position,true));
            yield return null;
            check(!GameObject.Find("PlacementPreview") && UnityEngine.Object.FindObjectsByType<TextMesh>().Any(t=>t.text.Contains("船体放在中央")),"reject hull socket");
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
            check(GameObject.Find("PlacementPreview") && !GameObject.Find("HeldPart") && File.ReadAllText(path)==initial,"right grip preview has no writes");
            grip.fist=false;
            Pose(default,grip);
            yield return null;
            yield return null;
            var saved=new ProfileStore(path).Current;
            check(saved.flagship.At("BAY3")?.part=="18" && saved.flagship.mounts.Count(m=>m.part=="18")==1 &&
                saved.stock.Find(s=>s.id=="18").count==1 && File.ReadAllText(path+".bak")==initial,"release commits once");
            string installed=File.ReadAllText(path);
            var body=GameObject.Find("Flagship/BAY3");
            check(!GameObject.Find("PlacementPreview") && body.GetComponentsInChildren<MeshRenderer>()
                .All(r=>r.sharedMaterial.shader.name!="RiftRivet/DockFitProjection"),"release restores solid materials");
            var at=Center(body.transform);
            Pose(Hand(at));
            yield return null;
            Pose(Hand(at,true));
            yield return null;
            check(!body.activeSelf && !GameObject.Find("PlacementPreview") && GameObject.Find("HeldPart"),"lift fitted model without self-replacement");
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
            check(!other.activeSelf && GameObject.Find("PlacementPreview"),"replacement preview");
            Pose(default,Hand(free));
            yield return null;
            check(!GameObject.Find("PlacementPreview") && body.activeSelf && other.activeSelf && File.ReadAllText(path)==installed,"tracking loss restores both mounts");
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

        static IEnumerator VerifyTable(CommanderBridge bridge,string path,Action<bool,string> check)
        {
            var saved=File.ReadAllText(path);
            bridge.PreviewAssemblyHands(true);
            yield return null;
            var plinth=GameObject.Find("AssemblyPlinth").transform;
            var dial=plinth.Find("CalibrationDial").GetComponent<Renderer>().sharedMaterial;
            var parts=new[]{"AssemblyPlinth","Flagship","AnchorBAY0","PartRack","HolographicConsole"}
                .Select(n=>GameObject.Find(n).transform).ToArray();
            // Simulate the result of a desk calibration away from the headset centreline.
            plinth.parent.position+=new Vector3(-.044f,-.036f,.026f);
            yield return null;
            var leftPanel=UnityEngine.Object.FindObjectsByType<TextMesh>().First(t=>t.text=="部件库").transform;
            var start=parts.Select(t=>t.position).ToArray();
            var turn=parts[1].rotation;
            var rim=plinth.TransformPoint(new Vector3(.42f,.072f,-.25f));
            var offset=new Vector3(.055f,.032f,-.024f);
            // The floating socket indicator adjusts toward the eye as the table moves.
            bool Shifted(Vector3 by) => parts.Select((t,i)=>Vector3.Distance(t.position,start[i]+by)<(i==2?.01f:.001f)).All(ok=>ok);
            var button=UnityEngine.Object.FindObjectsByType<TextMesh>().First(t=>t.text.Contains("旋转整船")).transform;
            check(Mathf.Abs(start[4].x-start[0].x)<.001f && start[4].z>start[0].z &&
                leftPanel.position.x<start[0].x-.17f && button.position.x>start[0].x+.17f &&
                Mathf.Abs(button.position.z-start[0].z)<.02f,"off-centre plinth anchors header and wings");
            BridgeHand Hand(Vector3 p,bool closed=false) => new BridgeHand {
                valid=true,gripTracked=true,palm=p,tip=p,pinchPoint=p,grab=closed,rotation=Quaternion.identity,
                ray=new Ray(p,button.position-p)
            };
            bridge.PreviewPointer(true,Hand(rim));
            yield return null;
            check(dial.GetFloat("_Grip")>0,"hover highlights plinth edge");
            bridge.PreviewPointer(true,Hand(rim,true));
            yield return null;
            check(Shifted(Vector3.zero) && dial.GetFloat("_Grip")==1,"edge capture preserves grab point");
            bridge.PreviewPointer(true,Hand(rim+offset,true));
            yield return null;
            check(Shifted(offset) && parts[1].rotation==turn && !GameObject.Find("HeldPart") &&
                !GameObject.Find("PointerBeam").GetComponent<LineRenderer>().enabled,"drag moves entire console without button click");
            ScreenCapture.CaptureScreenshot("Temp/BridgePlinth.png");
            yield return null;
            bridge.PreviewPointer(true,Hand(rim+offset+Vector3.up*.09f));
            yield return null;
            check(Shifted(offset) && dial.GetFloat("_Grip")==0,"release keeps last closed position");
            bridge.PreviewPointer(false);
            rim+=offset;
            bridge.PreviewAssemblyHands(true,Hand(rim),Hand(rim));
            yield return null;
            bridge.PreviewAssemblyHands(true,Hand(rim,true),Hand(rim));
            yield return null;
            bridge.PreviewAssemblyHands(true,Hand(rim-offset,true),Hand(rim+offset,true));
            yield return null;
            check(Shifted(Vector3.zero),"left grip owns drag despite second pinch");
            bridge.PreviewAssemblyHands(true,default,Hand(rim));
            yield return null;
            check(Shifted(offset) && dial.GetFloat("_Grip")==0,"lost drag hand restores previous placement");
            bridge.PreviewAssemblyHands(true,default,Hand(rim,true));
            yield return null;
            bridge.PreviewAssemblyHands(true,default,Hand(rim-offset,true));
            yield return null;
            var cancel=Hand(rim,true);
            cancel.back=true;
            bridge.PreviewAssemblyHands(true,default,cancel);
            yield return null;
            check(Shifted(offset) && File.ReadAllText(path)==saved,"cancel restores layout without profile writes");
            bridge.PreviewAssemblyHands(true);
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
                Check(Camera.main.name=="BridgeCamera" && Camera.main.backgroundColor==Color.clear,"desktop camera has no dimmer");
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
                {
                    BridgeHand Aim(Vector3 from,Vector3 to,bool pressed=false) => new BridgeHand {
                        valid=true,palm=from,tip=from,grab=pressed,rotation=Quaternion.identity,ray=new Ray(from,to-from)
                    };
                    var button=Find("旋转整船").transform;
                    var target=button.position+button.right*.091f;
                    var tip=new Vector3(.17f,-.125f,.49f);
                    bridge.PreviewPointer(true,Aim(tip,new Vector3(.85f,.28f,1)));
                    yield return null;
                    var beam=GameObject.Find("PointerBeam").GetComponent<LineRenderer>();
                    Check(beam.enabled && Vector3.Distance(tip,beam.GetPosition(1))>.15f,"guidance over empty space");
                    var disabled=Find("拆下选中部件").transform.position;
                    var original=File.ReadAllText(path);
                    bridge.PreviewPointer(true,Aim(tip,disabled,true));
                    yield return null;
                    Check(beam.enabled && File.ReadAllText(path)==original && !GameObject.Find("PlacementPreview"),"disabled button blocks click through");
                    var socket=GameObject.Find("AnchorBAY3").transform.position;
                    bridge.PreviewPointer(true,Aim(socket,target));
                    yield return null;
                    Check(beam.enabled && Vector3.Distance(target,beam.GetPosition(1))<.03f,"empty socket cannot block side buttons");
                    bridge.PreviewPointer(true,Aim(tip,target));
                    yield return null;
                    Check(beam.enabled && Vector3.Distance(target,beam.GetPosition(1))<.03f,"right panel beam endpoint");
                    ScreenCapture.CaptureScreenshot("Temp/BridgePointer.png");
                    yield return null;
                    var close=target-button.forward*.055f;
                    bridge.PreviewPointer(true,Aim(close,target));
                    yield return null;
                    Check(beam.enabled && Vector3.Distance(close,beam.GetPosition(1))<.08f,"near panel ray visible");
                    var before=ship.transform.localRotation;
                    for(int turns=1;turns<=8;turns++)
                    {
                        bridge.PreviewPointer(true,Aim(close,target,true));
                        yield return null;
                        yield return null;
                        yield return null;
                        bridge.PreviewPointer(true,Aim(close,target));
                        yield return null;
                        if(turns==1) Check(Mathf.Abs(Quaternion.Angle(before,ship.transform.localRotation)-45)<.1f,"held pinch rotates once");
                    }
                    Check(Quaternion.Angle(before,ship.transform.localRotation)<.1f,"eight pinches complete one turn");
                    bridge.PreviewPointer(true);
                    yield return null;
                    Check(!beam.enabled && Find("追踪暂停"),"tracking loss clears beam");
                    bridge.PreviewPointer(true,Aim(tip,target,true));
                    yield return null;
                    Check(beam.enabled && Find("重新定位桌面"),"tracking recovery waits for release");
                    bridge.PreviewPointer(false);
                    yield return null;
                    yield return Click("重新定位桌面");
                    Check(!beam.enabled && Find("旋转整船"),"desktop recovery clears beam");
                }
                bridge.PreviewAssemblyHands(true);
                Check(bridge.PreviewRadio.CheckReceiver(),"UDP loopback PCM, channel isolation and duplicate rejection");
                Check(bridge.PreviewSound.Score=="Dock","dock score");
                yield return null;
                Check(GameObject.Find("Sample01") && GameObject.Find("Sample11") && !GameObject.Find("Sample02"),"rack matches owned page");
                var pads=GameObject.Find("PartRack").transform.Cast<Transform>().ToArray();
                Check(pads.Length==6 && pads.All(t=>t.position.z<baseRing.transform.position.z &&
                    Mathf.Abs(Vector3.Distance(t.position,baseRing.transform.position)-.246f)<.002f) &&
                    pads.First().position.x<pads.Last().position.x,"six cradles on near arc");
                ScreenCapture.CaptureScreenshot("Temp/BridgeAssembly.png");
                yield return null;
                yield return Click("下页");
                Check(Find("2 / 2"),"owned inventory pagination");
                Check(!GameObject.Find("Sample01") && GameObject.Find("Sample"+CommanderFleet.OwnedParts(bridge.PreviewProfile,"全部")[6].id),"physical rack page change");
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
                yield return VerifyTable(bridge,path,Check);
                bool Dimmed() => Camera.main.clearFlags==CameraClearFlags.SolidColor &&
                    Camera.main.backgroundColor==new Color(0,0,0,.8f);
                Check(Dimmed(),"spatial dock uses 80 percent black behind virtual objects");
                var desk=baseRing.transform.position;
                var deskTurn=baseRing.transform.rotation;
                bool SameDesk() => Dimmed() && baseRing.activeInHierarchy && Vector3.Distance(baseRing.transform.position,desk)<.001f &&
                    Quaternion.Angle(baseRing.transform.rotation,deskTurn)<.1f && !Find("桌面定位");
                yield return Click("出发");
                yield return new WaitForSecondsRealtime(.62f);
                var gateObject=GameObject.Find("FlightDeck/WormholeTransit");
                Check(!baseRing.activeInHierarchy && gateObject &&
                    gateObject.GetComponent<MeshFilter>().sharedMesh.bounds.size.z>.3f,"volumetric departure gate");
                ScreenCapture.CaptureScreenshot("Temp/BridgeLaunch.png");
                yield return Await("首航");
                Check(Find("副本虫洞") && GameObject.Find("HelmGlobe"),"combat type and helm");
                Check(Camera.main.backgroundColor==Color.clear,"no dimmer in cockpit");
                Check(Vector3.Distance(GameObject.Find("FlightDeck").transform.position,Camera.main.transform.position)<.001f,
                    "departure clears assembly offset");
                bridge.PreviewAssemblyHands(false);
                var firstLabel=GameObject.Find("TargetLabel0").GetComponent<TextMesh>();
                string firstRange=firstLabel.text;
                Check(firstRange.Contains("浅滩") && firstRange.Contains("26 m") && GameObject.Find("TargetLabel6"),
                    "multiple spatial names and ranges");
                Check(GameObject.Find("Starfield").GetComponent<MeshFilter>().sharedMesh.vertexCount>40000 &&
                    GameObject.Find("CelestialSphere").GetComponent<MeshFilter>().sharedMesh.vertexCount>10000,
                    "procedural sky and stellar particles");
                var cabin=GameObject.Find("CockpitFrame").GetComponent<MeshFilter>();
                var globe=GameObject.Find("TacticalGlobe").transform;
                var helmOrigin=globe.localPosition;
                var profile=bridge.PreviewProfile;
                BridgeHand Palm(float side,int motion=0,float turn=0) => new BridgeHand {
                    valid=true,palm=globe.position+globe.parent.TransformDirection(new Vector3(side*.155f,0,-side*turn)),
                    rotation=Quaternion.Euler(motion<0?-92:-15,-side*17,side*26),fist=motion>0,open=motion<0,
                    palmNormal=motion<0?globe.parent.forward:Vector3.zero,
                    tip=globe.position+globe.right*side*.155f,ray=new Ray(globe.position+globe.right*side*.155f,globe.parent.forward)
                };
                void Hands(int motion=0,float turn=0) =>
                    bridge.PreviewAssemblyHands(true,Palm(-1,motion,turn),Palm(1,motion,turn));
                var cockpitBeam=GameObject.Find("PointerBeam").GetComponent<LineRenderer>();
                BridgeHand PointInCabin(Vector3 target,bool pinch=false)
                {
                    var from=globe.parent.TransformPoint(new Vector3(.09f,-.18f,.42f));
                    var ray=new Ray(from,target-from);
                    return new BridgeHand { valid=true,grab=pinch,tip=from,palm=ray.GetPoint(-.09f),
                        ray=ray,rotation=Quaternion.LookRotation(ray.direction) };
                }
                var blank=globe.parent.TransformPoint(new Vector3(-.365f,.135f,1));
                var flightStart=bridge.PreviewChart.position;
                Hands();
                yield return Await("模拟练习",2);
                Check(Find("手动接管") && Find("双手接管"),"beginner guidance and globe status");
                ScreenCapture.CaptureScreenshot("Temp/BridgeLesson.png");
                yield return Await("双手同时握拳",3);
                Hands(1);
                yield return null;
                Check(Find("前进") && bridge.PreviewChart.speed==0,"practice fists");
                yield return Await("双手同时张开",3);
                var flat=Palm(1,-1);
                flat.palmNormal=Vector3.down;
                bridge.PreviewAssemblyHands(true,Palm(-1,-1),flat);
                yield return new WaitForSecondsRealtime(.62f);
                Check(Find("双手同时张开") && !Find("一手前伸"),"lesson rejects a sideways palm");
                Hands(-1);
                yield return Await("一手前伸",3);
                Hands(0,.06f);
                yield return null;
                var axis=GameObject.Find("PalmAxis").GetComponent<LineRenderer>();
                var arrow=GameObject.Find("HelmDirection").GetComponent<LineRenderer>();
                var heading=arrow.GetPosition(1)-arrow.GetPosition(0);
                bool Orange(string name) => GameObject.Find(name).GetComponentInChildren<SkinnedMeshRenderer>()
                    .sharedMaterial.GetFloat("_Helm")==1;
                Check(Orange("PilotHandLeft") && Orange("PilotHandRight") && Find("右转") && heading.x>0 &&
                    Mathf.Abs(Vector3.Dot(heading.normalized,(axis.GetPosition(1)-axis.GetPosition(0)).normalized))<.001f &&
                    Vector3.Distance(arrow.GetPosition(0),(axis.GetPosition(1)+axis.GetPosition(0))*.5f)<.001f,
                    "orange hands and perpendicular midpoint guidance");
                yield return Await("完成教学",3);
                Check(bridge.PreviewChart.position==flightStart && bridge.PreviewChart.yaw==0,"practice preserves voyage");
                bridge.PreviewAssemblyHands(false);
                yield return null;
                Check(!axis.enabled && !arrow.enabled && !Find("手动接管"),"release clears feedback");
                yield return Click("完成教学");
                yield return Click("手势教学");
                yield return Click("跳过教学");
                yield return Await("信标导航");
                bridge.PreviewPointer(true,PointInCabin(blank));
                yield return null;
                Check(cockpitBeam.enabled,"cockpit ray crosses empty space");
                Hands(1);
                yield return null;
                Check(!cockpitBeam.enabled && Find("手动接管"),"manual piloting hides ray");
                ScreenCapture.CaptureScreenshot("Temp/BridgeForward.png");
                yield return new WaitForSecondsRealtime(.24f);
                Check(Find("前进") && bridge.PreviewChart.speed>0,"two fists move forward");
                var releaseAt=bridge.PreviewChart.position;
                bridge.PreviewAssemblyHands(true,Palm(-1),PointInCabin(blank));
                yield return null;
                Check(cockpitBeam.enabled && !Find("手动接管"),"ray returns immediately outside radar");
                Check(bridge.PreviewChart.speed==0 && bridge.PreviewChart.position==releaseAt,"release brakes forward without drift");
                Hands(-1);
                yield return new WaitForSecondsRealtime(.24f);
                Check(Find("后退") && bridge.PreviewChart.speed<0,"outward open palms reverse");
                releaseAt=bridge.PreviewChart.position;
                bridge.PreviewAssemblyHands(true,default,PointInCabin(blank));
                yield return null;
                Check(cockpitBeam.enabled && bridge.PreviewChart.speed==0 &&
                    bridge.PreviewChart.position==releaseAt,"release brakes reverse without drift");
                bridge.PreviewPointer(false);
                bridge.PreviewAssemblyHands(false);
                yield return null;
                int initialRank=profile.hullRank;
                try
                {
                    for(int rank=0;rank<CommanderFleet.Classes.Length;rank++)
                    {
                        profile.hullRank=rank;
                        float readyBy=Time.realtimeSinceStartup+4;
                        do { yield return null; }
                        while((!cabin.sharedMesh || cabin.sharedMesh.name!="CabinTier"+rank) && Time.realtimeSinceStartup<readyBy);
                        var mesh=cabin.sharedMesh;
                        var frame=cabin.GetComponent<MeshRenderer>();
                        Check(mesh && mesh.subMeshCount==1 && mesh.GetIndexCount(0)<=36000 && !mesh.isReadable &&
                            mesh.vertexCount<20000 && frame.sharedMaterials.Length==1 && frame.sharedMaterial.passCount==1 &&
                            !frame.receiveShadows && frame.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.Off,
                            $"single surface cabin {rank} / {mesh?.vertexCount} vertices / {mesh?.GetIndexCount(0)/3} triangles");
                        Check(mesh && cabin.sharedMesh.name=="CabinTier"+rank && cabin.sharedMesh.bounds.size.z>2.8f &&
                            globe.localPosition==helmOrigin && Find(CommanderFleet.Classes[rank]),"cockpit tier "+rank);
                        ScreenCapture.CaptureScreenshot("Temp/BridgeCabin"+rank+".png");
                        yield return null;
                        bridge.PreviewAssemblyHands(true,Palm(-1),Palm(1));
                        yield return null;
                        Check(Find("手动接管"),"same helm tier "+rank);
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
                    var sky=GameObject.Find("SectorSky").transform;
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
                var chart=bridge.PreviewChart;
                chart.position=chart.gates[0]-Vector3.forward*9;
                yield return null;
                Check(Find("进入浅滩") && !Find("对准   /   浅滩"),"9 m gate immediately permits entry");
                chart.position=chart.gates[0]-Vector3.forward*13;
                yield return null;
                yield return Click("对准   /   浅滩");
                Check(Find("取消导航"),"close alignment engages approach without thrust");
                float deadline=Time.realtimeSinceStartup+15;
                while(!Find("进入浅滩") && Time.realtimeSinceStartup<deadline) yield return null;
                yield return new WaitForSecondsRealtime(1.6f);
                Check(Find("进入浅滩") && chart.Moored && chart.speed==0,"approach holds for confirmation");
                Check(firstLabel.text!=firstRange,"range decreases during approach");
                ScreenCapture.CaptureScreenshot("Temp/BridgeGate.png");
                yield return Click("进入浅滩");
                yield return new WaitForSecondsRealtime(.55f);
                ScreenCapture.CaptureScreenshot("Temp/BridgeTransit.png");
                yield return Await("指挥官");
                Check(!firstLabel.gameObject.activeInHierarchy && !GameObject.Find("Observation0"),"no observation markers in combat");
                Check(bridge.PreviewSound.Score=="Battle0","combat score");
                yield return Click("自动开火");
                var skirmish=bridge.PreviewBattle;
                var weapons=skirmish.firingParts.ToArray();
                Check(skirmish.enemies.Count==1 && skirmish.Remaining==3 && skirmish.Target.distance>70,"distant lead ship before reinforcements");
                yield return new WaitForSecondsRealtime(1.22f);
                Check(skirmish.enemies.Count==2 && skirmish.enemies[0].distance<skirmish.enemies[1].distance,"separate approach tracks");
                ScreenCapture.CaptureScreenshot("Temp/BridgeApproach.png");
                yield return new WaitForSecondsRealtime(4.5f);
                var foes=GameObject.Find("StarSystem").GetComponentsInChildren<Transform>()
                    .Where(x=>x.name.StartsWith("Hostile_")).ToArray();
                Check(foes.Length==3 && foes.All(x=>x.GetComponentsInChildren<MeshRenderer>().Any(m=>m.isVisible)
                    && Camera.main.WorldToViewportPoint(x.position).z>0
                    && x.lossyScale.x/Camera.main.WorldToScreenPoint(x.position).z>.035f),"three visible exterior ships");
                Check(skirmish.enemies.Select(e=>e.weapon).Distinct().Count()==3 &&
                    foes.Select(x=>x.GetChild(0).name).Distinct().Count()==3,"three hull models and three weapon types");
                ScreenCapture.CaptureScreenshot("Temp/BridgeFormation.png");
                yield return null;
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
                    Check(skirmish.phase==CommanderBattle.Phase.Fighting && skirmish.firingParts.SequenceEqual(weapons),
                        "upgrade preserves each installed gun");
                    if(wave==0)
                    {
                        yield return Click("自动开火");
                        yield return new WaitForSecondsRealtime(5.15f);
                        var raider=skirmish.enemies.Single(e=>e.Elite);
                        skirmish.target=skirmish.enemies.IndexOf(raider);
                        yield return null;
                        ScreenCapture.CaptureScreenshot("Temp/BridgeRaider.png");
                        deadline=Time.realtimeSinceStartup+7;
                        while(raider.Position.z>=0 && Time.realtimeSinceStartup<deadline) yield return null;
                        yield return null;
                        yield return null;
                        Check(raider.Position.z<0 && raider.Signal.z<0 && Find("后方"),"orbiting elite crosses behind pilot");
                        yield return Click("切换目标");
                        Check(skirmish.Target!=raider,"cycle away from raider");
                        foreach(ushort down in new ushort[]{0,1,0,0})
                        {
                            var at=Camera.main.WorldToScreenPoint(globe.TransformPoint(raider.Signal));
                            InputSystem.QueueStateEvent(mouse,new MouseState {position=new Vector2(at.x,at.y),buttons=down});
                            yield return null;
                        }
                        Check(skirmish.Target==raider && raider.Position.z<0,"radar click locks aft raider");
                        ScreenCapture.CaptureScreenshot("Temp/BridgeAft.png");
                        yield return Click("手动开火");
                    }
                }
                Check(bridge.PreviewBattle.wave==3 && !Find("漂流装备") && !Find("确认换装"),"even wave continues with launch loadout");
                yield return new WaitForSecondsRealtime(5.5f);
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
                var selectedLabel=UnityEngine.Object.FindObjectsByType<TextMesh>().Single(t=>
                    t.name.StartsWith("TargetLabel") && t.color.r<.5f);
                yield return Click(selectedLabel.text);
                Check(Find("取消导航"),"selecting a world label starts the route");
                yield return Await("重听讲解",18);
                yield return new WaitForSecondsRealtime(.38f);
                Check(bridge.PreviewSound.Speaking,"proximity narration");
                ScreenCapture.CaptureScreenshot("Temp/BridgeStudy.png");
                bridge.PreviewPointer(true,PointInCabin(blank));
                yield return null;
                Check(cockpitBeam.enabled && Vector3.Distance(cockpitBeam.GetPosition(1),blank)<.05f,
                    "observation keeps ray over gap between controls");
                var replay=Find("重听讲解").transform.position;
                bridge.PreviewPointer(true,PointInCabin(replay));
                yield return null;
                Check(cockpitBeam.enabled && Vector3.Distance(cockpitBeam.GetPosition(1),replay)<.05f,
                    "observation ray reaches replay button");
                ScreenCapture.CaptureScreenshot("Temp/BridgeObservationRay.png");
                yield return null;
                var narrator=GameObject.Find("Narrator").GetComponent<AudioSource>();
                float beforePinch=narrator.time;
                bridge.PreviewPointer(true,PointInCabin(replay,true));
                yield return null;
                Check(cockpitBeam.enabled && narrator.time<beforePinch,"observation pinch restarts narration");
                bridge.PreviewPointer(false);
                yield return null;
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
                    var target=GameObject.Find("Observation"+id);
                    var label=GameObject.Find("TargetLabel"+(6+id));
                    Check(target && target.GetComponentsInChildren<MeshFilter>().Any(f=>f.sharedMesh.vertexCount>5000 &&
                        f.sharedMesh.bounds.size.z>.04f) && label && label.GetComponent<TextMesh>().text.Contains("15 m"),
                        "3D observation and tracked range "+id);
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
                bridge.PreviewAssemblyHands(true);
                yield return Click("返回基地");
                yield return Await("飞船组装");
                Check(SameDesk(),"return reuses the moved table");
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
                Check(SameDesk(),"defeat restores desk without scanning");
                yield return Click("重新定位");
                yield return Await("桌面定位",2);
                Check(Camera.main.backgroundColor==Color.clear,"calibration uses full passthrough");
                desk=new Vector3(.022f,-.205f,.58f);
                bridge.PreviewAssemblyHands(true,new BridgeHand{valid=true,open=true,palm=desk-Vector3.right*.12f},
                    new BridgeHand{valid=true,open=true,palm=desk+Vector3.right*.12f});
                yield return Await("飞船组装",5);
                Check(SameDesk(),"manual recalibration updates desk");
                bridge.PreviewAssemblyHands(true);
                bridge.PreviewPointer(true);
                yield return null;
                bridge.PreviewPointer(false);
                yield return null;
                yield return Click("继续组装");
                Check(SameDesk(),"resume keeps recalibrated desk");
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
