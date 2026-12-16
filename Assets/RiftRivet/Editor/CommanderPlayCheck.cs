using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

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

        static IEnumerator Verify()
        {
            yield return null;
            yield return null;
            string path=SessionState.GetString(Save,"");
            var mouse=InputSystem.AddDevice<Mouse>();
            var keyboard=InputSystem.AddDevice<Keyboard>();
            void Check(bool value,string stage)
            {
                File.AppendAllText(Report,(value?"PASS ":"FAIL ")+stage+"\n");
                if(!value) throw new InvalidOperationException(stage);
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
                var left=Camera.main.WorldToScreenPoint(GameObject.Find("AnchorBAY2").transform.position);
                var right=Camera.main.WorldToScreenPoint(GameObject.Find("AnchorBAY3").transform.position);
                Check(Vector3.Distance(left,right)>Screen.height*.2f,"assembly fills viewport");
                ScreenCapture.CaptureScreenshot("Temp/BridgeLayout.png");
                yield return null;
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
                Check(Find("超级星舰"),"tree");
                ScreenCapture.CaptureScreenshot("Temp/BridgeTree.png");
                yield return Click("每日任务");
                Check(Find("每日巡逻"),"daily");
                ScreenCapture.CaptureScreenshot("Temp/BridgeDaily.png");
                yield return Click("飞船组装");
                yield return Click("出发");
                yield return new WaitForSecondsRealtime(.62f);
                ScreenCapture.CaptureScreenshot("Temp/BridgeLaunch.png");
                yield return Await("首航");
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
                ScreenCapture.CaptureScreenshot("Temp/BridgeReturn.png");
                yield return Click("返回基地");
                yield return Await("飞船组装");
                Check(new ProfileStore(path).Current.records.Count==1,"return");
                yield return Click("出发");
                yield return Await("信标导航");
                for(int gate=0;gate<5;gate++) yield return Click("切换信标");
                yield return Click("对准   /   跃迁");
                Check(Find("取消对准"),"warp alignment in progress");
                yield return Click("取消对准");
                yield return Click("对准   /   跃迁");
                yield return Click("推进");
                yield return Await("跃迁至未知星域");
                yield return Click("跃迁至未知星域");
                yield return Await("信标导航");
                Check(!Find("银心旋臂") && !Find("指挥官") && new ProfileStore(path).Current.records.Count==1,"jump without settlement");
                ScreenCapture.CaptureScreenshot("Temp/BridgeWarp.png");
                yield return Click("返回基地");
                File.AppendAllText(Report,"COMPLETE\n");
            }
            finally
            {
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
