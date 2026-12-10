using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;

namespace RiftRivet.Editor
{
    public static class DesktopAcceptance
    {
        public const string Version = "0.3.8";
        public static readonly string Report = "Library/RiftRivet-desktop-edit.txt";
        static void Assert(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        public static void Edit()
        {
            string dir=Path.Combine(Application.temporaryCachePath,"desktop-checks",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);File.WriteAllText(Report,"");
            void Log(string s)=>File.AppendAllText(Report,s+Environment.NewLine);
            var catalog=Catalog.Data.parts;
            Assert(catalog.Length==40&&catalog.Select(p=>p.id).Distinct().Count()==40,"目录数量");
            foreach(var p in catalog)
            {
                Assert(p.name!=""&&p.mass>0&&p.draw>=0&&p.size.x>0&&p.size.y>0&&p.size.z>0&&p.effect!=""&&p.rarity>=0&&p.rarity<5,p.id+" 数据");
                var model=Resources.Load<GameObject>(p.model);
                Assert(model&&model.transform.Find("Mount")&&model.GetComponent<BoxCollider>().size==p.size,p.id+" 模型原点/碰撞");
                var levels=model.GetComponent<LODGroup>().GetLODs();
                Assert(levels.Length>=2&&levels.All(l=>l.renderers.All(r=>r.sharedMaterials.All(m=>m)&&r.GetComponent<MeshFilter>().sharedMesh)),p.id+" LOD/材质");
                int number=int.Parse(p.id);
                if(number>=17&&number<=26){
                    int count=number==18||number==20?2:number==25?3:1;
                    for(int i=1;i<=count;i++)Assert(model.transform.Find("Muzzle_"+i.ToString("D2")),p.id+" 炮口 "+i);
                }
                Assert(AssetDatabase.GetAssetPath(levels[0].renderers[0].GetComponent<MeshFilter>().sharedMesh).EndsWith("P"+p.id+".fbx"),p.id+" FBX");
                Assert(Resources.Load<Texture2D>(p.icon)&&Resources.Load<Texture2D>(p.thumbnail),p.id+" 图标");
                var candidate=Blueprint.Sample(0);candidate.At("CORE").part="07";
                var socket=Yard.Sockets(candidate.Hull).FirstOrDefault(n=>{
                    var probe=candidate.Copy();probe.mounts.RemoveAll(m=>m.socket==n.id);
                    return Yard.Check(probe,new Mount(p.id,n.id))=="";});
                Assert(socket!=null,p.id+" 合法安装");
                Log(p.id+" "+p.name+" · "+socket.id+" · "+p.mass+" MU · "+p.draw+" EU/s · 模型/材质/LOD/连接/图标/缩略图 PASS");
            }
            var db=new ProfileStore(Path.Combine(dir,"test.json"));
            foreach(var b in db.Current.slots.Where(b=>b!=null&&b.id!=null))Assert(Yard.Problems(b,db.Current).Count==0,b.name+string.Join("/",Yard.Problems(b,db.Current)));
            var legacy=Profile.Fresh();legacy.version=1;legacy.stock.RemoveAll(s=>!Catalog.Find(s.id).starter);legacy.ore=80;
            File.WriteAllText(Path.Combine(dir,"old.json"),JsonUtility.ToJson(legacy));
            var old=new ProfileStore(Path.Combine(dir,"old.json"));
            Assert(old.Current.stock.Count==40&&old.Current.ore==80&&old.Current.slots[0].id==legacy.slots[0].id,"旧档迁移");
            string path=Path.Combine(dir,"test.json");
            Assert(!Progression.Research(db,0,0),"不足额");db.Change(p=>p.ore=50);
            for(int i=0;i<5;i++)
            {
                var before=Yard.Stats(Blueprint.Sample(0),db.Current);
                Assert(Progression.Research(db,i,0)&&!Progression.Research(db,i,0),"重复研究");
                db=new ProfileStore(path);var after=Yard.Stats(Blueprint.Sample(0),db.Current);
                Assert(new[]{after.hp>before.hp,after.atk>before.atk,after.speed>before.speed,after.regen>before.regen,after.scan>before.scan}[i],"科技效果 "+i);
            }
            Assert(db.Current.tech.All(i=>i==1)&&db.Current.ore==40,"重启研究");
            var sunday=new DateTime(2026,12,7,3,59,59,DateTimeKind.Utc);
            var receipt=Receipt.Freeze("interrupted",true,7,6,1,2,1,Blueprint.Sample(0));receipt.utcTicks=sunday.Ticks;
            File.WriteAllText(path+".pending",JsonUtility.ToJson(receipt));db=new ProfileStore(path);
            File.WriteAllText(path+".pending",JsonUtility.ToJson(receipt));db=new ProfileStore(path);
            Assert(db.Current.records.Count==1&&db.Current.ore==46&&db.Current.kills==2,"提交前后恢复");
            for(int i=0;i<2;i++)Assert(Progression.Claim(db,i,sunday)&&!Progression.Claim(db,i,sunday),"重复领奖");
            var monday=sunday.AddSeconds(1);
            Assert(Progression.Read(db.Current,0,monday).progress==0&&Progression.Read(db.Current,1,monday).progress==0&&Progression.Read(db.Current,2,monday).progress==1,"周期边界");
            receipt=Receipt.Freeze("next",true,42,6,0,1,1,Blueprint.Sample(0));receipt.utcTicks=monday.Ticks;db.Commit(receipt);
            for(int i=0;i<3;i++)Assert(Progression.Claim(db,i,monday)&&!Progression.Claim(db,i,monday),"新周期领奖");
            Assert(new ProfileStore(path).Current.ore==88,"结算总账");
            Log("五分支研究与重启、日周边界、阶段任务双领、v1 迁移、结算提交前后恢复 PASS");
            CheckGroups(Log);
            var seen=new HashSet<int>();int[] counts=new int[8];
            for(int seed=0;seed<256;seed++){
                var a=new RunEffects(Blueprint.Sample(2),seed);a.Offer();
                Assert(a.Choices.Length==3&&a.Choices.Distinct().Count()==3,"三选一");
                foreach(var choice in a.Choices){seen.Add(choice);counts[choice]++;}
            }
            Assert(seen.Count==8,"技能可达");Log("256 个种子，技能次数 "+string.Join("/",counts));
            Log("EDIT PASS");
        }
        static void CheckGroups(Action<string> log)
        {
            var loadouts=new[]{
                "07:CORE 11:ENGINE_L 11:ENGINE_R","05:CORE 01:COCKPIT 11:ENGINE","07:CORE 02:COCKPIT 27:ARMOR_L 28:ARMOR_FRONT",
                "07:CORE 35:POWER 21:AUX","07:CORE 33:UTILITY 38:UTILITY_LOW 37:CARGO","07:CORE 25:AUX 34:UTILITY",
                "07:CORE 19:WEAPON","07:CORE 16:THRUSTER_RL 32:ARMOR_R"};
            for(int i=0;i<8;i++){
                var b=new Blueprint();
                foreach(string pair in loadouts[i].Split(' ')){
                    var fields=pair.Split(':');var mount=new Mount(fields[0],fields[1]);
                    Assert(Yard.Check(b,mount)=="",pair+" "+Yard.Check(b,mount));b.mounts.Add(mount);}
                Assert(Yard.Stats(b).synergy[i],"触发 "+i);
                b.mounts.RemoveAt(b.mounts.Count-1);Assert(!Yard.Stats(b).synergy[i],"解除 "+i);
                if(i==0){b.mounts.Add(new Mount("13","ENGINE_R"));Assert(!Yard.Stats(b).synergy[0],"异型号");}
                log(ShipStats.Groups[i]+" · 组合合法、触发及解除 PASS");
            }
        }
        [MenuItem("RiftRivet/构建桌面交付版")]
        public static void Build()
        {
            const string directory = "build";
            Directory.CreateDirectory(directory);
            string location=Path.Combine(directory,"RiftRivet.app");
            PlayerSettings.bundleVersion=Version;
            PlayerSettings.defaultScreenWidth=1440;PlayerSettings.defaultScreenHeight=900;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.runInBackground=true;PlayerSettings.enableFrameTimingStats=true;
            EditorUserBuildSettings.SetPlatformSettings("Standalone", "OSXUniversal", "Architecture", "x64ARM64");
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/RivetHangar.unity"},locationPathName=location,target=BuildTarget.StandaloneOSX,options=BuildOptions.None});
            File.WriteAllText("Library/RiftRivet-desktop-build.txt",report.summary.result+" "+report.summary.totalSize);
            if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("桌面构建失败");
#if UNITY_EDITOR_OSX
            // The local player contains architecture-thinned native plug-ins. Seal their final bytes.
            Sign("--force --deep --sign -", location);
            Sign("--verify --deep --strict", location);
#endif
        }
        static void Sign(string arguments,string app)
        {
            using var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName="/usr/bin/codesign",Arguments=arguments+" \""+app+"\"",UseShellExecute=false
            });
            process.WaitForExit();
            if(process.ExitCode!=0)throw new InvalidOperationException("macOS 本地签名校验失败");
        }
    }
}
