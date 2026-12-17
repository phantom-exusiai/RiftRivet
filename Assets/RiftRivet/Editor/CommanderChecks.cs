using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Phase = RiftRivet.CommanderBattle.Phase;

namespace RiftRivet.Editor
{
    public static class CommanderChecks
    {
        static void Expect(bool value,string reason)
        {
            if (!value) throw new InvalidOperationException(reason);
        }

        static void CheckSteering()
        {
            foreach(int hz in new[]{30,72,120})
            {
                float dt=1f/hz;
                var map=new StarChart(418,true);
                void Tick(Vector2 input) => map.Pilot(dt,input,0,16,false);
                Tick(Vector2.right);
                Expect(map.yaw>0 && map.yaw<5*dt,"Soft steering start");
                for(int i=1;i<hz;i++) Tick(Vector2.right);
                Expect(Mathf.Abs(map.yaw-51)<.01f && map.Bank>1,"Ramp and bank");
                Expect((map.WorldToView*Vector3.up).x<0,"Right turn banks right");
                Tick(Vector2.left);
                Expect(map.yaw>51,"Reversal brakes first");
                for(int i=1;i<hz;i++) Tick(Vector2.left);
                float before=map.yaw;
                for(int i=0;i<hz*2;i++) Tick(Vector2.zero);
                Expect(Mathf.Abs(before-map.yaw-6.6f)<.01f && map.Bank==0,"Coast and level");
                float rest=map.yaw;
                Tick(new Vector2(.1f,-.1f));
                Expect(map.yaw==rest && map.pitch==0,"Ignore drift");
                map.gates[1]=Quaternion.Euler(-12,rest-30,0)*Vector3.forward*100;
                map.BeginAlignment(1);
                Expect(map.yaw==rest && map.Aligning,"No teleport");
                for(int i=0;i<hz && map.Aligning;i++)
                {
                    float prior=map.yaw;
                    map.Pilot(dt,Vector2.zero,1,16,true);
                    Expect(map.position==Vector3.zero && map.speed==0,"Throttle waits for alignment");
                    Expect(map.yaw<=prior && prior-map.yaw<=60*dt+.001f,"Shortest bounded arc across zero");
                }
                Expect(!map.Aligning && map.Local(1).normalized.z>.99999f,"Center gate");
                map.Pilot(dt,Vector2.zero,1,16,true);
                Expect(map.speed>0,"Resume queued thrust");
                map.BeginAlignment(2);
                Tick(Vector2.zero);
                Tick(Vector2.left);
                Expect(!map.Aligning,"Manual override");
                map.BeginAlignment(3);
                map.Stop();
                float stopped=map.yaw;
                Tick(Vector2.zero);
                Expect(!map.Aligning && map.yaw==stopped && map.Bank==0,"Stop cancels turn");
            }
            var snap=new StarChart(418,true);
            for(int i=0;i<30;i++) snap.Pilot(.02f,Vector2.left,0,16,true);
            Expect(snap.yaw==-20 && snap.Bank==0,"One step per hold");
            snap.Pilot(.02f,Vector2.zero,0,16,true);
            snap.Pilot(.02f,Vector2.right,0,16,true,1.5f);
            Expect(snap.yaw==10,"Rearm and sensitivity");
            var steady=new StarChart(418,true);
            for(int i=0;i<50;i++) steady.Pilot(.02f,Vector2.right,0,16,false,.5f,0);
            Expect(steady.Bank==0 && Mathf.Abs(steady.yaw-25.5f)<.01f,"Disable bank");
        }

        [MenuItem("RiftRivet/PICO 4/验证共享规则")]
        public static void Run()
        {
            string dir=Path.Combine(Application.temporaryCachePath,Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var path=Path.Combine(dir,"check.json");
                var db=new ProfileStore(path);
                var p=db.Current;
                var inventory=Profile.Fresh();
                inventory.stock.RemoveAll(s=>s.id=="02");
                Expect(CommanderFleet.OwnedParts(inventory,"全部").Length==12,"Owned inventory only");
                Expect(CommanderFleet.OwnedParts(inventory,"武器").Select(x=>x.id).SequenceEqual(new[]{"17","18","22"}),"Weapons");
                Expect(CommanderFleet.OwnedParts(inventory,"护盾").Length==0,"Empty group");
                foreach(var stock in inventory.stock) stock.count=1;
                Expect(CommanderFleet.OwnedParts(inventory,"引擎").Length==6,"Engines and thrusters");
                foreach(var group in new[]{"护盾","装甲","功能"})
                    Expect(CommanderFleet.OwnedParts(inventory,group).Any(x=>x.id=="29"),"Dual use shield");
                Expect(CommanderFleet.Groups.Skip(1).SelectMany(g=>CommanderFleet.OwnedParts(inventory,g))
                    .Distinct().Count()==39,"All owned parts reachable");
                Expect(CommanderFleet.Preflight(p.flagship,p)=="","Starter");
                Expect(CommanderFleet.Fit(p,"17","BAY4",0,null,out _)!="","Inventory");
                Expect(CommanderFleet.Fit(p,"18","BAY4",0,null,out var modified)=="","Universal bay");
                Expect(CommanderFleet.Fit(p,"18","BAY10",0,null,out _)!="","Capacity");
                modified.mounts.RemoveAll(m=>m.part=="11");
                Expect(CommanderFleet.Preflight(modified,p).Contains("动力"),"Thrust");
                var old=Profile.Fresh();
                old.defaultSlot=1;
                old.ore=100;
                File.WriteAllText(path,JsonUtility.ToJson(old));
                var migrated=new ProfileStore(path);
                Expect(migrated.Current.flagship.Hull=="07" && migrated.Current.ore==100,"Migration");
                Expect(CommanderFleet.Learn(migrated,null) && CommanderFleet.Learn(migrated,"17"),"Research");
                Expect(new ProfileStore(path).Current.ore==76,"Persistence");
                CheckSteering();
                var map=new StarChart(418,true);
                Expect(!map.Jump() && map.Nearby==-1,"Range");
                for(int i=0;i<120 && map.Nearby<0;i++) map.Pilot(.05f,Vector2.zero,1,16,false);
                Expect(map.Nearby==0 && map.Moored,"Tutorial");
                for(int i=0;i<120;i++) map.Pilot(.05f,Vector2.zero,1,16,false);
                Expect(map.Nearby==0 && map.speed==0,"Held thrust cannot skip gate");
                map.Pilot(.05f,Vector2.zero,0,16,false);
                for(int i=0;i<12;i++) map.Pilot(.05f,Vector2.zero,-1,16,false);
                Expect(map.Nearby==-1 && map.speed<0,"Leave by reversing");
                var fast=new StarChart(418,true){speed=1000};
                fast.Pilot(.05f,Vector2.zero,1,1000,false);
                Expect(fast.Moored && fast.Nearby==0,"Swept gate detection");
                for(int i=0;i<50;i++)
                {
                    int from=map.sector;
                    var entry=map.position=map.gates[StarChart.Warp];
                    Expect(map.Jump() && from!=map.sector && map.Nearby==-1 &&
                        Vector3.Distance(entry,map.position)>7900 && map.speed==0,"Distant jump");
                }
                Expect(StarChart.Skies.Distinct().Count()>=15,"Themes");
                Expect(CabinRadio.Valid("000123") && !CabinRadio.Valid("01234") && !CabinRadio.Valid("01234X"),"Radio codes");
                Expect(CabinRadio.Titles.Distinct().Count()==50,"50 tracks");
                Expect(Shader.Find("RiftRivet/Observatory") && !ShaderUtil.ShaderHasError(Shader.Find("RiftRivet/Observatory")),"Observatory shader");
                for(int i=0;i<50;i++)
                {
                    var clip=Resources.Load<AudioClip>("Classics/"+i.ToString("D2"));
                    Expect(clip && clip.length>30 && clip.loadType==AudioClipLoadType.Streaming,"Streaming track "+i);
                }
                for(int i=0;i<6;i++) Expect(Resources.Load<AudioClip>("Voyage/Guide"+i).length>5,"Narration "+i);
                for(int i=0;i<5;i++) Expect(Resources.Load<AudioClip>("Voyage/Battle"+i).length>30,"Score "+i);
                for(int i=0;i<15;i++)
                {
                    int target=6+i%6;
                    map.Approach(target);
                    for(int step=0;step<1200 && map.Route>=0;step++) map.Pilot(.05f,Vector2.zero,0,18,false);
                    Expect(map.Route<0 && Mathf.Abs(map.Local(target).magnitude-15)<.12f,"Observe");
                    map.Approach(StarChart.Warp);
                    for(int step=0;step<1200 && map.Route>=0;step++) map.Pilot(.05f,Vector2.zero,0,18,false);
                    Expect(map.Moored && map.Jump(),"Route to warp");
                }
                var hand=new BridgeInput();
                hand.left=new BridgeHand { valid=true,open=true,palm=Vector3.left*.18f };
                hand.right=new BridgeHand { valid=true,open=true,palm=Vector3.right*.18f };
                for(int i=0;i<26;i++) hand.Locate(.05f,out _);
                Expect(hand.Progress==1,"Calibration");
                hand.right.palm+=Vector3.up*.1f;
                Expect(!hand.Locate(.05f,out _) && hand.Progress==0,"Reject tilted plane");

                var globe=new GameObject("SteeringTest");
                try
                {
                    hand.right.palm=Vector3.right*.18f;
                    Expect(hand.Helm(globe.transform) && hand.throttle<0,"Brake");
                    hand.left.fist=hand.right.fist=true;
                    hand.left.open=hand.right.open=false;
                    hand.right.palm+=Vector3.back*.09f;
                    Expect(hand.Helm(globe.transform) && hand.throttle>0 && hand.PalmForward.x>0,"Steering");
                    globe.transform.localRotation=Quaternion.Euler(-28,0,0);
                    globe.transform.localScale=Vector3.one*.645f;
                    hand.left.palm=new Vector3(-.12f,0,.045f);
                    hand.right.palm=-hand.left.palm;
                    Expect(hand.Helm(globe.transform) && hand.PalmForward.x>0 && Mathf.Abs(hand.PalmForward.y)<.001f,"Level palm normal");
                    var helm=new StarChart(121,true);
                    helm.BeginAlignment(1);
                    for(int i=0;i<72;i++) helm.PilotHands(1f/72,hand.PalmForward,0,20,false);
                    Expect(!helm.Aligning && Vector3.Angle(helm.Heading*Vector3.forward,hand.PalmForward)<.7f,"Palm normal held without drift");
                    helm.PilotHands(.2f,hand.PalmForward,hand.throttle,20,false);
                    Expect(helm.speed>0 && helm.yaw>0,"Fists accelerate and turn right");
                    hand.right.palm=new Vector3(.12f,.04f,.045f);
                    hand.left.palm=new Vector3(-.12f,.04f,-.045f);
                    hand.left.fist=hand.right.fist=false;
                    hand.left.open=hand.right.open=true;
                    Expect(hand.Helm(globe.transform) && hand.PalmForward.x<0 && hand.PalmForward.y>0 &&
                        Mathf.Abs(Vector3.Dot(hand.PalmForward,hand.right.palm-hand.left.palm))<.0001f,"Left and lift");
                    helm.PilotHands(.05f,hand.PalmForward,hand.throttle,20,false);
                    Expect(helm.speed>0 && helm.speed<2.6f,"Palms brake");
                    helm.PilotHands(.2f,hand.PalmForward,hand.throttle,20,false);
                    Expect(helm.speed<0,"Palms reverse");
                    hand.left.palm=Vector3.left;
                    Expect(!hand.Helm(globe.transform),"Out of reach");
                    hand.left.palm=Vector3.left*.12f;
                    hand.right.controller=true;
                    hand.steering=Vector2.left;
                    Expect(!hand.Helm(globe.transform) && hand.steering==Vector2.left,"Stick priority");
                    hand.right.controller=false;
                    hand.right.valid=false;
                    Expect(!hand.Helm(globe.transform),"Lost hand");
                }
                finally { UnityEngine.Object.DestroyImmediate(globe); }
                var probe=new BridgeHand { valid=true,tip=Vector3.forward,ray=new Ray(Vector3.zero,Vector3.left) };
                Expect(BridgePanel.Point(probe,Vector3.forward,Quaternion.identity,Vector3.one*.02f,out _),"Touch");
                probe.tip=Vector3.zero;
                probe.ray=new Ray(Vector3.zero,Vector3.forward);
                Expect(BridgePanel.Point(probe,Vector3.forward,Quaternion.identity,Vector3.one*.02f,out _),"Ray");
                for(int i=0;i<100;i++)
                {
                    var unit=new Encounter(i/10,i%10,0,false,0);
                    if(i%10>0) Expect(unit.maxHp>new Encounter(i/10,i%10-1,0,false,0).maxHp,"Ranks");
                }
                // Use a legal late-game inventory so every wave, event and boss can be replayed.
                var late=Profile.Fresh();
                CommanderFleet.Migrate(late);
                late.hullRank=4;
                late.mastery[21]=3;
                late.flagship.mounts.RemoveAll(m=>m.part=="11" || m.part=="17");
                late.flagship.mounts.Add(new Mount("13","BAY1"));
                late.flagship.mounts.Add(new Mount("13","BAY2"));
                late.flagship.mounts.Add(new Mount("22","BAY3"));
                for (int i=4;i<22;i++) late.flagship.mounts.Add(new Mount("18","BAY"+i));
                foreach (var s in late.stock) { s.count=20; s.unlocked=true; }
                Expect(CommanderFleet.Preflight(late.flagship,late)=="","Late-game loadout");
                int prior=0;
                for(int tier=0;tier<5;tier++)
                {
                    var run=new CommanderBattle(late,tier,418);
                    bool eventAccepted=false;
                    for(int tick=0;tick<50000 && !run.Ended;tick++)
                    {
                        if(run.phase==Phase.Upgrade)
                        {
                            foreach (var id in run.choices.Where(id=>Catalog.Find(id)!=null))
                            {
                                Expect(run.ship.mounts.Any(m=>m.part==id),"Inactive upgrade");
                                Expect(!run.stacks.TryGetValue(id,out var used) || used<run.Limit(id),"Cap");
                            }
                            bool laser=run.choices.Contains("22");
                            run.Choose(laser ? run.choices.IndexOf("22") : 0);
                            if(laser) Expect(run.Beams==2,"Dual beams");
                        }
                        else if(run.phase==Phase.Salvage)
                        {
                            var slot=run.eventSlot;
                            var offered=run.offer;
                            var other=run.ship.mounts.Where(m=>m.socket!=slot).Select(m=>m.part).ToArray();
                            run.Respond(!eventAccepted);
                            if(!eventAccepted)
                            {
                                Expect(run.ship.At(slot).part==offered && other.SequenceEqual(run.ship.mounts.Where(m=>m.socket!=slot).Select(m=>m.part)),"Slot isolation");
                                eventAccepted=true;
                            }
                        }
                        else if(run.phase==Phase.Clear && !run.extracting) run.ToggleExit();
                        run.Tick(.05f,true);
                    }
                    Expect(eventAccepted && run.phase==Phase.Home && run.wave==Encounter.Waves[tier],"Tier "+tier);
                    Expect(run.coins>prior && run.stacks.Count==0 && run.ship.At("BAY3").part=="22","Settlement reset");
                    prior=run.coins;
                }

                var manual=new CommanderBattle(p,0,418);
                int shots=0;
                manual.Shot+=(i,gun,victim)=>shots++;
                for(int frame=0;frame<30;frame++) manual.Tick(.05f,false);
                Expect(shots==0 && manual.enemies.Count==3,"Manual firing idle");
                manual.Tick(.05f,true);
                Expect(shots==1 && manual.Target.hp<manual.Target.maxHp,"Manual fire");
                manual.Discharge();
                Expect(manual.pulse>0 && manual.energy<manual.stats.energy,"Pulse feedback");
                var b=new CommanderBattle(p,0,418);
                for(int frame=0;frame<5000 && !b.Ended;frame++)
                {
                    if(b.phase==Phase.Upgrade)
                    {
                        Expect(b.choices.Count==3 && b.choices.Distinct().Count()==3,"Draft");
                        foreach(string id in b.choices)
                            Expect(Catalog.Find(id)==null || b.ship.mounts.Any(m=>m.part==id),"Equipped only");
                        b.Choose(0);
                    }
                    if(b.phase==Phase.Salvage)
                    {
                        var before=JsonUtility.ToJson(b.ship);
                        b.Respond(false);
                        Expect(JsonUtility.ToJson(b.ship)==before,"Cancel");
                    }
                    if(b.phase==Phase.Clear && !b.extracting) b.ToggleExit();
                    b.Tick(.05f,true);
                }
                Expect(b.phase==Phase.Home && b.wave==3 && b.stacks.Count==0,"Victory");
                var win=b.Settle(db);
                int balance=db.Current.ore;
                b.Settle(db);
                Expect(db.Current.ore==balance && balance>0 && db.Current.records.Count==1,"Idempotence");
                Expect(Progression.Claim(db,0,DateTime.UtcNow) && !Progression.Claim(db,0,DateTime.UtcNow),"Daily");
                var loss=new CommanderBattle(db.Current,4,418);
                loss.enemies[0].clock=.05f;
                loss.ToggleExit(); loss.Tick(.1f,false);
                Expect(loss.interrupted && !loss.extracting,"Interrupted");
                for(int i=0;i<3000 && !loss.Ended;i++) loss.Tick(.05f,false);
                Expect(loss.phase==Phase.Lost && !loss.Settle(db).success,"Defeat");
                Expect(new ProfileStore(path).Current.records.Count==2,"Reload");
                File.WriteAllText("Library/CommanderChecks.txt",$"PASS | owned groups / missing stock / dual use · steering 30/72/120 Hz · reversal / coast / bank / snap / stick priority · smooth alignment / throttle / override · migration · stock · mass · research · calibration · two-palm helm / turn / lift / brake / reverse / release · gate hold / reverse / sweep · manual fire / pulse · 50 distant jumps · 100 ships · 5 tiers / 60 waves · dual beams · caps · events · draft · cancel · win {win.kills} kills {balance} coins · interrupted · defeat · daily · reload");
            }
            finally { Directory.Delete(dir,true); }
        }
    }
}
