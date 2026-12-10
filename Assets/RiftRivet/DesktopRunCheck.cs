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
                Require(h.Launch(false),"重启后再出征");Log("RESTART PASS");yield break;
            }
            foreach(int page in new[]{0,2,3,4,5,6,1}){h.OpenFacility(page);yield return null;}
            h.OpenFacility(2);yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(DirectoryPath,"warehouse.png"));yield return null;
            h.OpenFacility(5);yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(DirectoryPath,"navigation.png"));yield return null;
            h.OpenFacility(6);h.Orbit(30);h.Inspect("WEAPON");yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(DirectoryPath,"showroom.png"));yield return null;
            keyboard=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();
            h.OpenFacility(0);h.Remove("WEAPON");h.SelectPart("17");h.Preview("ENGINE");Require(!h.Install(),"非法安装");
            var deck=h.ShipDisplay;
            var position=deck.TransformPoint(Yard.Sockets(h.Ship.Hull).First(s=>s.id=="WEAPON").position);
            Vector2 socket=Camera.main.WorldToScreenPoint(position);
            InputSystem.QueueStateEvent(mouse,new MouseState{position=socket});yield return null;yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState{position=socket,buttons=1});yield return null;yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState{position=socket});yield return null;yield return null;
            Require(h.Ship.At("WEAPON")?.part=="17","鼠标松开完成合法安装 "+h.Notice+" 目标 "+socket+" 读数 "+InputSystem.actions.FindAction("UI/Point").ReadValue<Vector2>()+" 窗口 "+Screen.width+"/"+Screen.height);h.RequestSave(3);h.SetDefault();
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
                InputFrame(Vector2.zero,false);InputFrame(Vector2.zero,false,Key.Enter);h.ReadControls();
                var g=FindAnyObjectByType<Expedition>();Require(g!=null,"远征");
                int initial=g.foes.Count;Require(initial==Wormhole.All[tier].count,"导航与实战");
                if(run==0)
                {
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(DirectoryPath,"expedition.png"));yield return null;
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
                        var pos=g.NextDrop??g.foes[0].model.transform.position;
                        Pilot(g,Ahead(pos-g.Player.transform.position),pos,!g.NextDrop.HasValue);
                    }
                    Require(g.ore>0,"战败样本携带实际掉落");
                    for(int i=0;i<12000&&g.Result==null;i++)Pilot(g,Vector2.zero,Vector3.forward,false);
                    Require(g.Result!=null&&!g.Result.success,"敌舰击毁");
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
                g.GetComponentInParent<GameplayFlow>().ReturnToHangar();yield return null;
                if(run==0){h.OpenFacility(3);InputFrame(Vector2.zero,false,Key.Digit1);h.ReadControls();InputFrame(Vector2.zero,false,Key.Enter);h.ReadControls();
                    Require(db.Current.tech[0]==1,"采矿后研究");Require(Progression.Claim(db,0,DateTime.UtcNow),"任务领奖");}
            }
            Require(db.Current.records.Count==7&&db.Current.returns==6&&db.Current.openTier==4&&db.Current.tutorial==6,"双结局/五档/教学");
            InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keyboard);
            File.WriteAllText(snapshot,JsonUtility.ToJson(db.Current));Log($"PLAY PASS · 矿料 {db.Current.ore} · 科技 {string.Join("/",db.Current.tech)} · 蓝图 {db.Current.slots.Count(b=>b!=null&&!string.IsNullOrEmpty(b.id))} · 结算 {db.Current.records.Count}");
        }
    }
}
