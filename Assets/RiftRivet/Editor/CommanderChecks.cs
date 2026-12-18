using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Unity.XR.PXR;
using Phase = RiftRivet.CommanderBattle.Phase;

namespace RiftRivet.Editor
{
    public static class CommanderChecks
    {
        static void Expect(bool value,string reason)
        {
            if (!value) throw new InvalidOperationException(reason);
        }

        static void CheckCabins()
        {
            for(int rank=0;rank<CommanderFleet.Classes.Length;rank++)
            {
                var mesh=Resources.Load<Mesh>("Cabins/CabinTier"+rank);
                Expect(mesh && mesh.subMeshCount==1 && mesh.vertexCount<20000 && mesh.GetIndexCount(0)<=36000 &&
                    !mesh.isReadable && mesh.GetVertexBufferStride(0)<=24,"Mobile cabin geometry "+rank);
                var points=mesh.vertices;
                var uv=mesh.uv;
                Expect(uv.Length==points.Length && mesh.colors32.Length==points.Length,"Cabin baked channels");
                int port=0,starboard=0;
                for(int i=0;i<points.Length;i++)
                {
                    var p=points[i];
                    if(uv[i].x>6 && p.x>.23f && p.z>.7f) starboard++;
                    else if(uv[i].x>2 && p.x<-.23f && p.z>.7f) port++;
                    // Two eye positions, central windscreen and the radar grip volume.
                    float x=Mathf.Abs(p.x);
                    Expect(p.z<=0 || x>.28f*p.z+.034f || p.y<-.18f*p.z || p.y>.33f*p.z,
                        "Unobstructed central flight path");
                    Expect(x>.34f || p.z<.30f || p.z>.76f || p.y<-.34f || p.y>.09f,"Radar hand clearance");
                }
                Expect(port>=20 && starboard>=20,"Speed and compass faces");
            }
        }

        static void CheckGateApproach()
        {
            foreach(int index in new[]{0,1,2,3,4,StarChart.Warp})
            {
                var map=new StarChart(418,true);
                foreach(float range in new[]{9f,10f})
                {
                    map.gates[index]=Vector3.forward*range;
                    Expect(map.Nearby==index,"Confirm without thrust at "+range);
                }
                map.gates[index]=Vector3.right*15.01f;
                map.BeginAlignment(index);
                Expect(map.Route<0 && map.Aligning,"Distant alignment stays manual");
                map.gates[index]=Vector3.right*15;
                map.BeginAlignment(index);
                map.Pilot(.02f,Vector2.left,0,16,false);
                Expect(!map.Aligning && map.Route<0,"Take over close alignment");
                map.BeginAlignment(index);
                Expect(map.Route==index && map.Nearby<0,"Near alignment locks intended gate");
                for(int frame=0;frame<360 && map.Route>=0;frame++)
                    map.Pilot(1f/72,Vector2.zero,0,16,false);
                Expect(map.Moored && map.Nearby==index && map.speed==0 && map.Local(index).normalized.z>.999f,
                    "Align and hold for confirmation without thrust");
                if(index==StarChart.Warp) Expect(map.Jump() && !map.Jump(),"Confirm warp once");
            }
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
                CheckGateApproach();
                CheckCabins();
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
                PicoBuild.CheckStereo();
                foreach(string name in new[]{"StarLens","Observatory","FlightMote","GateCorona","StellarPassage","FlightCabin","BridgeSurface","StellarLight","StereoText"})
                {
                    var shader=Resources.Load<Shader>(name);
                    Expect(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader),name+" shader");
                }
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
                var tracking=new BridgeHand{valid=true};
                tracking.ResolveAim(default,new Ray(Vector3.up,Vector3.forward),Vector3.right,1);
                var gap=new BridgeHand{valid=true};
                gap.ResolveAim(tracking,default,Vector3.right,1.05f);
                Expect(gap.ray.origin==Vector3.up && gap.ray.direction==Vector3.forward,"Brief aim dropout");
                var fallback=new BridgeHand{valid=true};
                fallback.ResolveAim(gap,default,Vector3.right,1.2f);
                Expect(fallback.ray.direction==Vector3.right,"Aim expires to joint ray");
                var pinch=new BridgeHand{valid=true,grab=true};
                pinch.ResolveAim(tracking,new Ray(Vector3.left,Vector3.down),Vector3.down,1.03f);
                Expect(pinch.ray.direction==Vector3.forward,"Pinch uses last pointing pose");
                pinch.valid=false;
                pinch.ResolveAim(tracking,default,Vector3.down,1.04f);
                Expect(pinch.ray.direction==Vector3.zero,"Lost hand has no ray");
                var samples=new HandJointLocation[(int)HandJoint.JointMax];
                foreach(var joint in new[]{HandJoint.JointWrist,HandJoint.JointPalm,HandJoint.JointRingTip,HandJoint.JointThumbTip})
                    samples[(int)joint].locationStatus=HandLocationStatus.PositionValid;
                samples[(int)HandJoint.JointRingTip].pose.Position=new Vector3f{x=.041f};
                var occluded=BridgeInput.FromJoints(samples,default,true,false);
                Expect(occluded.valid && occluded.fist && !occluded.grab && !occluded.gripTracked &&
                    !BridgeInput.FromJoints(samples,default,false,false).valid,"Occluded fist steers without triggering pinch or assembly");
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
                    Expect(hand.Helm(globe.transform) && hand.throttle==0,"Unknown palms cannot reverse");
                    Vector3 OpenNormal(bool left)
                    {
                        float side=left?-1:1;
                        foreach(var id in new[]{HandJoint.JointIndexProximal,HandJoint.JointLittleProximal})
                            samples[(int)id].locationStatus=HandLocationStatus.PositionValid;
                        samples[(int)HandJoint.JointRingTip].pose.Position=new Vector3f{y=.12f};
                        samples[(int)HandJoint.JointIndexProximal].pose.Position=new Vector3f{x=-side*.033f,y=.08f};
                        samples[(int)HandJoint.JointLittleProximal].pose.Position=new Vector3f{x=side*.033f,y=.08f};
                        return BridgeInput.FromJoints(samples,default,true,left).palmNormal;
                    }
                    hand.left.palmNormal=OpenNormal(true);
                    hand.right.palmNormal=Vector3.down;
                    Expect(hand.Helm(globe.transform) && hand.throttle==0,"Both palms must face forward");
                    hand.right.palmNormal=OpenNormal(false);
                    Expect(hand.Helm(globe.transform) && hand.throttle<0,"Mirrored knuckles yield forward palms");
                    hand.left.fist=hand.right.fist=true;
                    hand.left.open=hand.right.open=false;
                    hand.right.palm+=Vector3.back*.09f;
                    Expect(hand.Helm(globe.transform) && hand.throttle>0 && hand.PalmForward.x>0,"Steering");
                    globe.transform.localRotation=Quaternion.Euler(-28,0,0);
                    globe.transform.localScale=Vector3.one*.645f;
                    hand.left.palm=new Vector3(-.12f,0,.045f);
                    hand.right.palm=-hand.left.palm;
                    Expect(hand.Helm(globe.transform) && hand.PalmForward.x>0 && Mathf.Abs(hand.PalmForward.y)<.001f,"Level palm normal");
                    hand.Reset();
                    hand.left.palm=new Vector3(-.245f,0,.065f);
                    hand.right.palm=-hand.left.palm;
                    Expect(hand.Helm(globe.transform),"World-space palm reach on reduced radar");
                    hand.right.palm=Vector3.right*.31f;
                    Expect(hand.Helm(globe.transform),"Hold at boundary");
                    hand.right.grab=true;
                    Expect(!hand.Helm(globe.transform),"Pinch releases the helm");
                    hand.right.grab=false;
                    Expect(!hand.Helm(globe.transform),"Must reenter after release");
                    hand.left.palm=new Vector3(-.12f,.005f,.045f);
                    hand.right.palm=new Vector3(.12f,.005f,-.045f);
                    Expect(hand.Helm(globe.transform) && Mathf.Abs(hand.PalmForward.y)<.001f,"Pitch dead zone");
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
                var defense=new CommanderBattle(late,3,18);
                for(int frame=0;frame<120;frame++) defense.Tick(.05f,false);
                Expect(defense.enemies.Count==5 && defense.Remaining==9 &&
                    defense.enemies.Select(e=>e.slot).Distinct().Count()==5,"Staggered limited lanes");
                var elite=defense.enemies.Single(e=>e.Elite);
                bool aft=false,returned=false;
                for(int frame=0;frame<220;frame++)
                {
                    defense.Tick(.05f,false);
                    if(elite.Position.z<0) aft=true;
                    if(aft && elite.InWindow) returned=true;
                    Expect(elite.Signal.magnitude<.15f && Mathf.Sign(elite.Position.z)==Mathf.Sign(elite.Signal.z),"Radar hemisphere");
                }
                Expect(aft && returned && defense.enemies.All(e=>e.shots>0),"Elite orbit and hostile shots");
                defense.Discharge();
                Expect(defense.phase==Phase.Fighting && defense.Remaining>=4,"Pulse cannot clear reserves");
                int prior=0;
                for(int tier=0;tier<5;tier++)
                {
                    var run=new CommanderBattle(late,tier,418);
                    var loadout=JsonUtility.ToJson(run.ship);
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
                            Expect(run.phase==Phase.Fighting && JsonUtility.ToJson(run.ship)==loadout,"Wave choice keeps all mounts");
                        }
                        else if(run.phase==Phase.Clear && !run.extracting) run.ToggleExit();
                        run.Tick(.05f,true);
                    }
                    Expect(run.phase==Phase.Home && run.wave==Encounter.Waves[tier],"Tier "+tier);
                    Expect(run.coins>prior && run.stacks.Count==0 && run.ship.At("BAY3").part=="22","Settlement reset");
                    prior=run.coins;
                }

                var manual=new CommanderBattle(p,0,418);
                int shots=0;
                manual.Shot+=(i,gun,victim)=>shots++;
                Expect(manual.enemies.Count==1 && manual.Target.distance>80,"Single distant leader");
                for(int frame=0;frame<30;frame++) manual.Tick(.05f,false);
                Expect(manual.enemies.Count==2 && manual.enemies[0].distance<manual.enemies[1].distance,"Staggered approach");
                for(int frame=0;frame<34;frame++) manual.Tick(.05f,false);
                Expect(manual.enemies.Select(e=>e.weapon).Distinct().Count()==3,"Different weapons in first wave");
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
                File.WriteAllText("Library/CommanderChecks.txt",$"PASS | owned groups / missing stock / dual use · steering 30/72/120 Hz · reversal / coast / bank / snap / stick priority · smooth alignment / throttle / override · migration · stock · mass · research · aim dropout / joint fallback / pinch / tracking loss · calibration · two-palm helm / turn / lift / brake / reverse / release · gate hold / reverse / sweep / near alignment / 10 m entry · manual fire / pulse · 50 distant jumps · 100 ships · phased arrival / orbit / radar / attack patterns · 5 tiers / 60 waves · dual beams · caps · locked loadout · draft · win {win.kills} kills {balance} coins · interrupted · defeat · daily · reload");
            }
            finally { Directory.Delete(dir,true); }
        }
    }
}
