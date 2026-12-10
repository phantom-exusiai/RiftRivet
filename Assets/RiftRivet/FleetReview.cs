using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace RiftRivet
{
    // Deterministic visual regression capture, explicitly enabled by a command-line session.
    public sealed class FleetReview : MonoBehaviour
    {
        static readonly string Session = Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith("-fleet-review="))?.Substring("-fleet-review=".Length);
        public static bool Active => Guid.TryParse(Session,out _);
        public static string Folder => Path.Combine(Application.temporaryCachePath,"FleetReview",Session);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){if(Active)new GameObject("FleetReview").AddComponent<FleetReview>();}
        static Blueprint Sample(string id)
        {
            var b=Blueprint.Sample(1);b.mounts.RemoveAll(m=>m.socket=="ARMOR_L");var p=Catalog.Find(id);
            string slot=p.kind switch{
                "Hull"=>"CORE","Main" or "Either"=>"WEAPON","Aux"=>"AUX","Cockpit"=>"COCKPIT","Engine"=>id=="12"?"ENGINE_L":"ENGINE",
                "Power"=>"POWER","Cargo"=>"CARGO","Armor"=>id=="28"?"ARMOR_FRONT":"ARMOR_R","Thruster"=>id=="15"?"THRUSTER_FL":"THRUSTER_RL",_=>"UTILITY"};
            b.mounts.RemoveAll(m=>m.socket==slot || id=="12"&&m.socket=="ENGINE");
            if(p.kind=="Hull"){b.At("WEAPON").part="17";b.At("ENGINE").part="11";}
            b.mounts.Add(new Mount(id,slot));return b;
        }
        void Frame(string file)
        {
            var tex=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(Folder,file+".jpg"),tex.EncodeToJPG(85));Destroy(tex);
        }
        IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);Application.runInBackground=true;
            while(!UnityEngine.Rendering.SplashScreen.isFinished)yield return null;
            var h=FindAnyObjectByType<Hangar>();while(!h || h.Ship==null){yield return null;h=FindAnyObjectByType<Hangar>();}
            var end=new WaitForEndOfFrame();
            h.OpenFacility(6);yield return end;Frame("Showroom");h.OpenFacility(2);yield return end;Frame("Warehouse");
            var db=new ProfileStore(Path.Combine(Folder,"review.json"));db.Change(p=>{foreach(var s in p.stock){s.count=4;s.unlocked=true;}});
            h.OpenFacility(6);
            foreach(var part in Catalog.Data.parts)
            {
                var b=Sample(part.id);var errors=Yard.Problems(b,db.Current);if(errors.Count>0)throw new InvalidDataException(part.id+string.Join("/",errors));
                h.Ship.mounts=b.mounts;h.Inspect(b.mounts.Last().socket);yield return end;Frame("Fit"+part.id);
            }
            h.gameObject.SetActive(false);
            for(int id=17;id<=26;id++)
            {
                var ship=Sample(id.ToString());var mount=ship.mounts.Last();var root=new GameObject("WeaponReview");
                var game=root.AddComponent<Expedition>();game.Begin(ship,true,db,0,418);
                game.PrepareReview(mount);string folder="Weapon"+id;Directory.CreateDirectory(Path.Combine(Folder,folder));
                for(int i=0;i< (id==25?172:id==24?110:id==26?84:60);i++)
                {
                    game.StepReview(mount,i);yield return end;Frame(folder+"/"+i.ToString("D3"));
                }
                Destroy(root);yield return null;
            }
            var handling=Sample("29");var demo=new GameObject("HandlingReview").AddComponent<Expedition>();
            demo.Begin(handling,true,db,0,418);demo.PrepareReview(handling.At("WEAPON"));
            Directory.CreateDirectory(Path.Combine(Folder,"Handling"));
            for(int i=0;i<106;i++){
                demo.StepHandlingReview(i);yield return end;Frame("Handling/"+i.ToString("D3"));
            }
            Destroy(demo.gameObject);yield return null;
            // Measure without image readback. All three auxiliary mounts are fired by the regular tick.
            var dense=Sample("18");dense.mounts.Add(new Mount("21","AUX"));var stress=new GameObject("StressReview").AddComponent<Expedition>();
            stress.Begin(dense,true,db,4,418);stress.PrepareReview(dense.At("WEAPON"));
            var times=new System.Collections.Generic.List<double>();var gpu=new System.Collections.Generic.List<double>();
            var timing=new FrameTiming[1];int peak=0,peakRibbons=0,peakParticles=0;
            for(int i=0;i<300;i++)
            {
                stress.Energy=stress.Stats.energy;stress.Tick(1f/24,Vector2.zero,Vector3.forward*12,true);
                FrameTimingManager.CaptureFrameTimings();yield return null;
                if(i>=60){times.Add(Time.unscaledDeltaTime*1000);if(FrameTimingManager.GetLatestTimings(1,timing)>0&&timing[0].gpuFrameTime>0)gpu.Add(timing[0].gpuFrameTime);}
                peak=Math.Max(peak,stress.GetComponentsInChildren<Renderer>().Length);peakRibbons=Math.Max(peakRibbons,stress.ActiveRibbons);peakParticles=Math.Max(peakParticles,stress.FeedbackParticles);
            }
            stress.DrainReviewArt();
            if(peakParticles==0||stress.FeedbackParticles!=0)throw new InvalidDataException("粒子发射或消散失败 "+peakParticles+"/"+stress.FeedbackParticles);
            times.Sort();gpu.Sort();
            File.WriteAllText(Path.Combine(Folder,"metrics.txt"),$"{SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height} N={times.Count} frame median={times[times.Count/2]:F2}ms p95={times[(int)(times.Count*.95)]:F2}ms GPU median={(gpu.Count>0?gpu[gpu.Count/2].ToString("F2")+"ms":"unavailable")} peak active renderers={peak} peak active ribbons={peakRibbons} after cooldown={stress.ActiveRibbons} peak particles={peakParticles} after cooldown particles={stress.FeedbackParticles}\n");
            File.WriteAllText(Path.Combine(Folder,"done.txt"),"PASS");Application.Quit();
        }
    }
    public partial class Expedition
    {
        internal int ActiveRibbons=>liveArt.Count;
        internal int FeedbackParticles=>embers.particleCount+ions.particleCount;
        internal void DrainReviewArt(){UpdateWeaponArt(10);AdvanceParticles(1);}
        internal void StepHandlingReview(int frame)
        {
            var target=foes[0];
            var motion=frame>=6&&frame<26?new Vector2(.7f,.7f):frame>=76&&frame<91?Vector2.left:Vector2.zero;
            Tick(1f/24,motion,target.model.transform.position,frame>=8&&frame<35);
            if(frame==38)Deploy();
            if(frame>=40 && frame<=82 && (frame-40)%6==0){
                // Schedule a volley through the regular enemy warning, fire and damage path.
                target.aim=Player.transform.position;target.warning=true;target.clock=.10f;
                target.signal.SetActive(true);Line(target.signal,target.model.transform.position,target.aim,.18f);
            }
            if(frame==45&&(shield>=60||HP<Stats.hp) || frame==87&&HP>=Stats.hp)
                throw new System.InvalidOperationException("护盾与装甲受击校验失败");
        }
        internal void PrepareReview(Mount mount)
        {
            var origin=Player.transform.Find(mount.socket).position;origin.y=0;
            for(int i=0;i<foes.Count;i++)
            {
                var f=foes[i];Arrive(f, ArrivalDuration(f));f.hp=f.max=10000;f.clock=10000;
                f.model.transform.position=origin+new Vector3(i==1&&mount.part!="19"?3:0,0,8+2*i);
            }
            foreach(var rock in rocks)rock.transform.position=mount.part=="22"?origin+Vector3.forward*4:Vector3.right*38;
        }
        internal void StepReview(Mount mount,int frame)
        {
            var aim=foes[0].model.transform.position;
            Tick(1f/24,Vector2.zero,aim,false);
            if(frame==4||mount.part=="19"&&frame==22||mount.part=="22"&&frame%13==4||mount.part=="17"&&frame%8==4)
            {float wait=0;Fire(mount.socket,aim,ref wait);}
        }
    }
}
