using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RiftRivet
{
    public partial class Expedition : ConsoleScreen
    {
        public class Foe
        {
            public GameObject model, signal;
            public int kind; public float hp, max, clock, slow, weakTime;
            public Vector3 aim;
            public Renderer outline;
            internal DamageTrail damageTrail;
            public Color lastTint;
            public float flash, arrival;
            public Vector3 fullScale, approach;
            internal Vector3 flightVelocity, passDirection, lastPlayerPosition;
            internal float flightTime, orbitSign, passRemaining;
            internal bool passHit;
            public bool warning, phase, elite;
            public bool Weak => kind == 3 && phase && !warning && weakTime > 0;
        }
        class Drop { public GameObject model; public int ore, gear; }
        class Shot { public float life; public GameObject model; }
        const float BossAlertDuration = 1.65f;
        float bossAlert;
        static readonly string[] EnemyNodeNames = { "PatrolShip", "RangedSentry", "Raider", "Gatekeeper" };
        static readonly string[] Types = { "巡逻艇", "远程哨舰", "突袭机", "守门者" };
        static readonly Color[] Colors = { new Color(.91f, .44f, .26f), new Color(.75f, .4f, .99f), new Color(.97f, .27f, .40f), new Color(.86f, .68f, .26f) };
        public static readonly Vector3 Gate = new Vector3(0, 0, -8);
        public readonly List<Foe> foes = new List<Foe>();
        readonly List<Foe> updatingFoes = new List<Foe>();
        readonly List<Drop> drops = new List<Drop>();
        readonly List<Shot> shots = new List<Shot>();
        public GameObject Player { get; private set; }
        public ShipStats Stats { get; private set; }
        public RunEffects Effects { get; private set; }
        public Receipt Result { get; private set; }
        public Blueprint LaunchShip { get; private set; }
        public float HP, Energy, channel;
        public int depth = 1, kills, ore, gear, xp;
        public string EventPart { get; private set; }
        public Vector3? NextDrop => drops.Count > 0 ? drops[0].model.transform.position : (Vector3?)null;
        public int TargetIndex => target;
        public void CycleTarget() { if (bossAlert <= 0 && foes.Count > 0) target = (target + 1) % foes.Count; }
        public bool Near => Player && Vector3.Distance(Player.transform.position, Gate) < 4 || extraGate && Vector3.Distance(Player.transform.position, extraGate.transform.position) < 4;
        public bool Paused => InTransit || Result != null || EventPart != null || Effects.Choices.Length > 0;
        string runId, status = "前往信标可撤离";
        int seed, target = -1, level = 1;
        float mainWait, auxWait, skillWait;
        Vector3 velocity;
        Camera view;
        MaterialPropertyBlock enemyTint;
        InputAction move, attack, point, interact;
        ProfileStore store;
        bool trial;
        public void Begin(Blueprint ship, bool isTrial, ProfileStore profile, int difficulty = 0, int? replaySeed = null, bool fromDock = false)
        {
            LaunchShip = ship.Copy();
            trial = isTrial;
            store = profile;
            runId = Guid.NewGuid().ToString("N"); seed = replaySeed ?? Guid.NewGuid().GetHashCode();
            tier = difficulty; region = Wormhole.All[tier]; random = new System.Random(seed);
            Stats = Yard.Stats(LaunchShip, profile.Current); Effects = new RunEffects(LaunchShip, seed);
            HP = Stats.hp; Energy = Stats.energy; Player = DeckView.Ship(LaunchShip, transform);
            view = DeckView.Rig(20 * Stats.sight, transform); view.transform.rotation = Quaternion.Euler(90, 0, 0);
            BeginFeedback();enemyTint=new MaterialPropertyBlock();
            primaryBeacon = FlightArt.Beacon(transform,Gate,false);
            FlightArt.Background(view,tier);
            move = Action("Player/Move"); attack = Action("Player/Attack"); interact = Action("Player/Interact"); point = Action("UI/Point");
            view.backgroundColor = RegionColors[tier]; Follow();
            if (fromDock || !trial) StartTransit(false);
            else Spawn();
        }
        static InputAction Action(string name) { var a = InputSystem.actions.FindAction(name, true); a.Enable(); return a; }
        void Spawn()
        {
            for (int i = 0; i < region.count; i++) SpawnEncounterFoe(i);
            SpawnResources();
        }
        void SpawnEncounterFoe(int index) => SpawnFoe(index % 3, new Vector3((index % 4 - 1) * 9, 0, 10 + index * 2));

        void SpawnFoe(int i, Vector3 pos)
        {
            float size = i == 3 ? 3.8f : 1.8f;
            var f = new Foe { kind = i, clock = 1 + i * .5f, max = (i == 3 ? 145 : 28 + 6 * i) * (1 + .4f * (depth - 1)) };
            f.elite = i != 3 && random.NextDouble() < region.eliteChance;
            f.max *= region.health * (f.elite ? 1.45f : 1);
            f.hp = f.max;
            int flightIndex = flightSequence++;
            f.orbitSign = ((flightIndex + seed) & 1) == 0 ? 1 : -1;
            f.flightTime = (seed & 255) * .1f + flightIndex * 2.4f;
            f.model = new GameObject(EnemyNodeNames[i]);
            f.model.transform.SetParent(transform, false);
            f.model.transform.localPosition = pos;
            f.model.transform.localScale = new Vector3(size, i == 1 ? 1 : .7f, size * (i == 2 ? 1.7f : 1));
            f.outline = FlightArt.Outfit(f.model,i,f.elite);
            PaintFoe(f);
            f.signal = new GameObject("AimWarning");
            f.signal.transform.SetParent(transform, false);
            var warning = f.signal.AddComponent<LineRenderer>();
            warning.sharedMaterial = RibbonMaterial;
            warning.numCapVertices = 4;
            warning.startColor = new Color(1, .45f, .18f, .7f);
            warning.endColor = new Color(1, .23f, .10f, .45f);
            f.signal.SetActive(false);
            foes.Add(f);
            f.arrival = 1;
            f.fullScale = f.model.transform.localScale;
            f.approach = new Vector3(i % 2 == 0 ? 1 : -1, 0, 2).normalized * (i == 3 ? 7 : 4);
            if (i == 3) f.approach = new Vector3(5, 1.4f, 11);
            f.model.transform.position += f.approach;
            f.model.transform.rotation = Quaternion.LookRotation(-f.approach);
            f.model.transform.localScale = f.fullScale * .12f;
            if (i == 3)
            {
                bossAlert = BossAlertDuration;
                f.model.SetActive(false);
                return;
            }
            float duration = ArrivalDuration(f);
            Round(Motion.Ring, pos, new Color(.93f,.20f,.17f), size * .9f, duration);
            Stroke(Motion.Fade, pos + f.approach, pos, new Color(.98f,.37f,.23f), .24f, duration);
        }
        static float ArrivalDuration(Foe f) => f.kind == 3 ? 1.12f : .55f;
        static void Arrive(Foe f, float dt)
        {
            float previous = f.arrival;
            f.arrival = Mathf.Max(0, previous - dt / ArrivalDuration(f));
            f.model.transform.position += f.approach * (f.arrival * f.arrival - previous * previous);
            f.model.transform.localScale = f.fullScale * Mathf.Lerp(1, .12f, f.arrival * f.arrival);
            if (f.kind == 3)
                f.model.transform.rotation = Quaternion.LookRotation(-f.approach) *
                    Quaternion.Euler(0, 0, 32 * Mathf.Sin(Mathf.PI * f.arrival));
        }
        void Follow() { view.transform.position = Player.transform.position + Vector3.up * 38 + cameraLead + cameraKick; }
        void Update() { if(!FleetReview.Active) ReadControls(Time.deltaTime); }
        public void ReadControls(float step)
        {
            if (!Player || Result!=null) return;
            if (InTransit) { AdvanceTransit(step); return; }
            if (Paused) AdvanceParticles(step);
            var k = Keyboard.current;
            if (Effects.Choices.Length>0)
            {
                for(int i=0;i<Effects.Choices.Length;i++)
                    if(k!=null && k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame){ChooseSkill(Effects.Choices[i]);break;}
                return;
            }
            if(EventPart!=null)
            {
                if(k!=null && k.enterKey.wasPressedThisFrame)ResolveEvent(true);
                else if(k!=null && k.escapeKey.wasPressedThisFrame)ResolveEvent(false);
                return;
            }
            var mouse = point.ReadValue<Vector2>(); var ray = view.ScreenPointToRay(mouse);
            new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance);
            if (k != null && k.hKey.wasPressedThisFrame) showControls = !showControls;
            if (k != null && k.tabKey.wasPressedThisFrame) CycleTarget();
            if (k != null && k.escapeKey.wasPressedThisFrame) target = -1;
            if (interact.WasPressedThisFrame()) Extract();
            if (k != null && k.leftShiftKey.wasPressedThisFrame) Dash();
            if (k != null && k.fKey.wasPressedThisFrame) Deploy();
            if (k != null && k.rKey.wasPressedThisFrame) Scan();
            if (k != null && k.spaceKey.wasPressedThisFrame) ActivateSkill();
            var aim = target >= 0 && target < foes.Count ? foes[target].model.transform.position : ray.GetPoint(distance);
            Tick(step, move.ReadValue<Vector2>(), aim, attack.IsPressed());
        }
        public void ActivateSkill()
        {
            if (Paused || skillWait > 0 || Energy < 8) return;
            Energy -= 8; HP = Mathf.Min(Stats.hp, HP + CurrentSkill(5)); skillWait = 6; status = "维修脉冲";
        }
        public void Tick(float dt, Vector2 stick, Vector3 aim, bool fire)
        {
            if (InTransit) { AdvanceTransit(dt); return; }
            if (Paused) return;
            float speed = CurrentSkill(2);
            Vector3 desired = Vector3.ClampMagnitude(new Vector3(stick.x, 0, stick.y), 1) * speed;
            if (Has("14")) desired.x *= 1.15f;
            var previousVelocity=velocity;
            velocity = Vector3.MoveTowards(velocity, desired, speed * 2 * Stats.acceleration * (stick == Vector2.zero && Has("15") ? 1.1f : 1) * dt);
            UpdateRewardFeedback(dt);
            AdvanceParticles(dt);
            UpdateWeaponArt(dt);
            ModuleTick(dt);
            if (Paused) return;
            Player.transform.position = Vector3.ClampMagnitude(Player.transform.position + velocity * dt, 44);
            var dir = aim - Player.transform.position; dir.y = 0;
            if (dir.sqrMagnitude > .001f) Player.transform.rotation = Quaternion.RotateTowards(Player.transform.rotation, Quaternion.LookRotation(dir), Stats.turn * dt);
            FlyFeedback(dt,desired,(velocity-previousVelocity)/Mathf.Max(.001f,dt));
            Energy = Mathf.Min(Stats.energy, Energy + CurrentSkill(3) * dt);
            mainWait -= dt; auxWait -= dt; skillWait -= dt;
            if (fire) { Fire("WEAPON", aim, ref mainWait); if (!Paused) Fire("AUX", aim, ref auxWait);
                if (!Paused) Fire("WING_L", aim, ref wingLeft);
                if (!Paused) Fire("WING_R", aim, ref wingRight); }
            Follow(); AnimateShots(dt);
            if (Paused) return;
            // A reactive hit can remove enemies and spawn the boss during this loop.
            updatingFoes.Clear();
            updatingFoes.AddRange(foes);
            foreach (var f in updatingFoes) { EnemyTick(f, dt); if (Result != null) return; }
            Collect(dt);
            if (channel > 0)
            {
                if (!Near) { channel = 0; status = "离开信标 · 可重新交互"; }
                else if ((channel += dt) >= ChannelTime) Finish(true);
            }
        }
        void Fire(string slot, Vector3 aim, ref float wait)
        {
            var p = Catalog.Find(Effects.Weapon(slot)); if (p == null || wait > 0) return;
            if (p.id == "19" && !charged) { Charge(Player.transform.Find(slot)); charged = true; wait = .7f; status = "轨道炮蓄力"; return; }
            float cost = p.draw / Mathf.Max(.5f,p.rate) * Stats.weaponPower * (Stats.synergy[3] && (p.id=="21" || p.id=="26") ? .9f : 1); if (Energy < cost) { status = "能量不足"; return; }
            wait = p.id == "20" ? 6 : p.id == "24" || p.id == "25" ? 8 : 1 / p.rate; Energy -= cost;
            if (p.id == "19") charged = false;
            var muzzle = Player.transform.Find(slot);
            var origin = muzzle.position; origin.y = 0;
            var bore = Vector3.RotateTowards(Player.transform.forward, (aim - origin).normalized, 18 * Mathf.Deg2Rad, 0);
            MuzzleKick(muzzle,p.id);
            if (SpecialFire(p,origin,bore,muzzle)) return;
            for (int i = 0; i < p.pellets; i++)
            {
                var dir = Quaternion.Euler(0, (i - (p.pellets - 1) * .5f) * 5, 0) * bore;
                Foe hit = null; float length = p.range;
                foreach (var f in foes)
                {
                    if (!f.model.activeSelf) continue;
                    var diff = f.model.transform.position - origin; float along = Vector3.Dot(diff, dir);
                    if (along < 0 || along > length || (diff - dir * along).magnitude > (f.kind == 3 ? 2.4f : 1.35f)) continue;
                    length = along; hit = f;
                }
                ShotPath(p.id,Port(muzzle,p.id=="18"?i%2:0).position,origin+dir*length,hit!=null);
                if (hit != null)
                {
                    Impact(p,hit);
                }
            }
        }
        static void Line(GameObject line, Vector3 a, Vector3 b, float width)
        {
            var warning = line.GetComponent<LineRenderer>();
            warning.SetPosition(0, a + Vector3.up * .25f);
            warning.SetPosition(1, b + Vector3.up * .25f);
            warning.startWidth = width;
            warning.endWidth = width * .48f;
        }
        void Beam(Vector3 a, Vector3 b, Color color, float width)
        {
            Stroke(Motion.Fade,a,b,color,width*1.45f,.15f);
        }
        void AnimateShots(float dt)
        {
            for (int i = shots.Count - 1; i >= 0; i--) if ((shots[i].life -= dt) <= 0) { Destroy(shots[i].model); shots.RemoveAt(i); }
        }
        void EnemyTick(Foe f, float dt)
        {
            if (!foes.Contains(f)) return;
            if (f.kind == 3 && bossAlert > 0)
            {
                bossAlert = Mathf.Max(0, bossAlert - dt);
                if (bossAlert > 0) return;
                var end = Player.transform.position + Vector3.forward * Mathf.Min(9, view.orthographicSize * .45f);
                f.model.transform.position = end + f.approach;
                f.model.SetActive(true);
                Round(Motion.Ring, end + f.approach, new Color(1,.20f,.08f), 3.8f, .75f);
                Stroke(Motion.Fade, end + f.approach, end, new Color(1,.30f,.14f), .53f, .72f);
                Burst(end + f.approach, -f.approach.normalized, new Color(1,.45f,.17f), 14, 6, .8f);
            }
            if (f.arrival > 0) { Arrive(f, dt); return; }
            var pos = f.model.transform.position; var player = decoy && !f.elite && f.kind != 3 && Vector3.Distance(pos,decoy.transform.position) <= 20 ? decoy.transform.position : Player.transform.position;
            float range = f.kind == 1 ? 24 : f.kind == 2 ? 9 : 14;
            f.phase = f.kind == 3 && f.hp <= f.max * .5f;
            f.slow = Mathf.Max(0, f.slow-dt); f.weakTime=Mathf.Max(0,f.weakTime-dt);
            f.flash = Mathf.Max(0, f.flash-dt);
            if (f.passRemaining > 0)
            {
                AdvancePass(f, dt);
                f.clock -= dt;
                PaintFoe(f);
                return;
            }
            FlyEnemy(f, player, range, dt);
            pos = f.model.transform.position;
            if (Vector3.Distance(player, pos) > range && !f.warning){PaintFoe(f);return;}
            f.clock -= dt;
            if (f.clock <= 0)
            {
                if (!f.warning)
                {
                    f.warning = true; f.aim = player; f.signal.SetActive(true);
                    f.clock = f.kind == 2 ? .65f : 1.15f; status = (f.elite ? "精英锁定 · " : f.kind == 3 ? region.boss + " · " : "") + Types[f.kind] + " · " + new[] { "脉冲预热", "射线瞄准", "冲刺蓄力", "核心过载" }[f.kind];
                }
                else
                {
                    f.warning = false; f.signal.SetActive(false); if(f.phase)f.weakTime=.65f; f.clock = (f.phase ? 1.9f : 3.2f) / (f.kind == 3 ? 1 + .1f * tier : f.elite ? 1.25f : 1);
                    if (f.kind == 2)
                    {
                        BeginPass(f);
                        PaintFoe(f);
                        return;
                    }
                    Beam(pos, f.aim, Colors[f.kind], .26f);
                    if (f.kind==3 && tier>=1 && f.phase)
                    {
                        var direction=(f.aim-pos).normalized;
                        for(int j=1;j<=tier;j++)
                        {
                            var path=Quaternion.Euler(0,(j%2==0?-1:1)*((j+1)/2)*12,0)*direction;
                            Beam(pos,pos+path*22,Colors[3],.18f);
                            var offset=Player.transform.position-pos;float along=Vector3.Dot(offset,path);
                            if(along>0&&along<22&&(offset-path*along).magnitude<1) Incoming(f,6*region.damage);
                        }
                    }
                    if (Vector3.Distance(Player.transform.position, f.aim) < (f.kind == 3 ? 3 + tier*.4f : 1.8f))
                        Incoming(f, EnemyDamage(f));
                }
            }
            if (f.warning)
            {
                Vector3 end = f.kind == 2 ? f.aim + PassDirection(f) * 3 : f.aim;
                Line(f.signal, pos, end, f.kind == 1 ? .14f : .45f);
            }
            PaintFoe(f);
        }
        void PaintFoe(Foe f)
        {
            Color color=f.warning?new Color(1,.29f,.10f):f.Weak?DeckView.Cyan:f.elite?new Color(1,.17f,.12f):new Color(.80f,.075f,.10f);
            if(!f.warning&&!f.Weak)color=Color.Lerp(color,new Color(1,.94f,.75f),Mathf.Clamp01(f.flash/.13f)*.82f);
            if(color==f.lastTint)return;
            f.lastTint=color;enemyTint.SetColor("_BaseColor",color);
            f.outline.SetPropertyBlock(enemyTint);
        }
        public void Hit(float damage)=>ReceiveHullDamage(damage,Player.transform.forward);
        void ReceiveHullDamage(float damage,Vector3 outward)
        {
            if (Result != null) return; float before=HP;HP = Mathf.Max(0, HP - damage * (1 - Stats.def) * CurrentSkill(1));
            if (HP < before) hullDamage.Hit(before);
            HullContact(outward,before-HP,false);
            if (channel > 0) { channel = 0; status = "受击中断 · 重新交互"; }
            if (HP <= 0) Finish(false);
        }
        void Defeat(Foe f)
        {
            var pos = f.model.transform.position;Blast(pos,f.kind==3?1.7f:1f);
            f.outline.enabled = false;
            f.model.AddComponent<ShipBreakup>().Begin(f.flightVelocity, f.kind == 3);
            f.signal.SetActive(false);
            var locked = target>=0 && target<foes.Count ? foes[target] : null;
            Destroy(f.signal); foes.Remove(f);
            target = locked==null || locked==f ? -1 : foes.IndexOf(locked);
            kills++;
            var drop = new Drop { ore = (int)CurrentSkill(6), gear = f.kind == 3 ? 1 : 0 };
            drop.model = FlightArt.Salvage(transform, "LootDrop", pos); drops.Add(drop);
            if (foes.Count == 0 && f.kind != 3) SpawnFoe(3, new Vector3(0, 0, 15));
            if (f.kind == 3) { if (random.NextDouble() < region.prizeChance + (Has("40") ? .08f : 0)) AwardPrize(); }
            if (f.kind == 1 || f.kind == 3)
            {
                pendingEventPosition = pos;
                pendingEvent = random.NextDouble() < .18 + tier*.06 + (Has("04") ? .15 : 0) ? "gate" : f.kind == 1 ? "22" : "18";
                DetectEvent();
            }
            xp += 2; if (xp >= level * ExpeditionRules.Data.xpStep) { xp -= level * ExpeditionRules.Data.xpStep; level++; Effects.Offer(); }
            status = Types[f.kind] + " 已击败";
        }
        void Collect(float dt)
        {
            for (int i = 0; i < drops.Count; i++)
            {
                var d = drops[i];
                var t = d.model.transform; float dist = Vector3.Distance(t.position, Player.transform.position);
                if (dist < CurrentSkill(4)) t.position = Vector3.MoveTowards(t.position, Player.transform.position, dt * 12);
                if (dist > 2) continue;
                int space = Stats.cargo - ore - gear; int equip = Math.Min(space, d.gear); gear += equip; d.gear -= equip;
                int take = Math.Min(space - equip, d.ore); ore += take; d.ore -= take;
                if (d.ore + d.gear == 0) { Destroy(d.model); drops.RemoveAt(i--); }
            }
        }
        public void ChooseSkill(int skill)
        {
            if (!Effects.Choose(skill)) return;
            if (!trial && store.Current.tutorial == 4) store.Change(p => p.tutorial++);
            float beforeHP=HP, beforeEnergy=Energy;
            switch (skill - RunEffects.Names.Length)
            {
                case 0: HP = Mathf.Min(Stats.hp, HP + 25); break;
                case 1: Energy = Stats.energy; break;
                case 2: mainWait = auxWait = skillWait = 0; break;
            }
            QueueRewardFeedback(skill,beforeHP,beforeEnergy);
            status = skill < RunEffects.Names.Length ? RunEffects.Names[skill] + " 已强化" : "补给已生效";
        }
        public void ResolveEvent(bool accept)
        {
            if (EventPart == null || Effects.Choices.Length > 0) return;
            if (accept && EventPart == "gate") OpenExtraGate();
            else if (accept) {
                Effects.Replace("WEAPON",EventPart);
                var previousGun=Player.transform.Find("WEAPON");
                if(previousGun){
                    var gun=Instantiate(Resources.Load<GameObject>(Catalog.Find(EventPart).model),Player.transform,false);
                    gun.transform.SetLocalPositionAndRotation(previousGun.localPosition,previousGun.localRotation);
                    previousGun.name="RetiredWeapon";previousGun.gameObject.SetActive(false);Destroy(previousGun.gameObject);gun.name="WEAPON";
                }
            }
            EventPart = null;
            shownEvent = null;
        }
        public void Extract() { if (!Paused && Near && channel <= 0) { channel = .001f; status = "信标连接中"; } }
        public void Deeper()
        {
            if (Paused || !Near) return;
            StartTransit(true);
        }
        void EnterNextDepth()
        {
            foreach (var f in foes) { Destroy(f.model); Destroy(f.signal); }
            foes.Clear(); bossAlert = 0;
            foreach (var d in drops) Destroy(d.model); drops.Clear(); target = -1; channel = 0;
            pendingEvent=null;ClearField();ClearFeedback(); depth++; status = "进入深层 · 风险与掉落提升";
        }
        void Finish(bool success)
        {
            if (Result != null) return;
            Result = Receipt.Freeze(runId, success, seed, ore, gear, kills, depth, LaunchShip);
            Result.tier = tier; Result.material = Mathf.Min(ore, Result.OreHome) / 2;
            Result.prizeId = prizeId; Result.prizeCount = prizeId != null && (success || random.NextDouble() >= ExpeditionRules.Data.gearLossChance) ? 1 : 0;
            ClearFeedback();Effects.Clear(); EventPart = null; channel = 0;
            if (!trial) SaveResult();
            if (success) GetComponentInParent<GameplayFlow>()?.StartExtraction(this);
        }
        bool saved;
        void SaveResult()
        {
            try { Result = store.Commit(Result); saved = true; }
            catch (System.IO.IOException e) { status = "保存失败：" + e.Message; }
        }
        bool showControls;
        Vector2 receiptScroll;

        Rect HelpArea => new Rect((W-310)/2,H-232,310,156);

        void DrawFlightInstruments()
        {
            BridgeStyle.Banner(new Rect(14,14,305,58),BridgeStyle.SceneArt.Gate,
                trial ? "试飞航线" : region.theme,$"当前深度   /   第 {depth} 层");
            Panel(new Rect(W-236,14,222,Near ? 112 : 72));
            Heading(channel > 0 ? "正在撤离" : Near ? "已抵达入口" : "虫洞入口");
            if(channel > 0) Gauge("传输",channel,ChannelTime,DeckView.Gold);
            else GUILayout.Label(Near ? "按 E 启动撤离" :
                $"信标距离    {Vector3.Distance(Player.transform.position,NearestBeacon.transform.position):0} m");
            if (Near && Button($"穿过虫洞  ·  第 {depth+1} 层")) Deeper();
            GUILayout.EndArea();

            BridgeStyle.Instrument(new Rect(14,H-140,354,126),false);
            Heading(LaunchShip.name);
            var hullRow=GUILayoutUtility.GetRect(1,21,GUILayout.ExpandWidth(true));
            GUI.Label(new Rect(hullRow.x,hullRow.y,40,20),"耐久",BridgeStyle.Caption);
            HealthBar(new Rect(hullRow.x+42,hullRow.y+2,hullRow.width-42,17),HP,Stats.hp,hullDamage,HP<Stats.hp*.3f ? new Color(.64f,.25f,.17f) : new Color(.13f,.46f,.43f));
            Gauge("能量", Energy, Stats.energy, new Color(.35f,.75f,.94f));
            var primary=Catalog.Find(Effects.Weapon("WEAPON"));
            BridgeStyle.ItemRow(primary.name+(mainWait>0?"  冷却":"  就绪"),primary.rarity);
            GUILayout.EndArea();

            BridgeStyle.Instrument(new Rect(W-318,H-124,304,110),true);
            Heading("回收货舱");
            Gauge("载荷",ore+gear,Stats.cargo,DeckView.Gold);
            GUILayout.Label($"矿料 {ore}    装甲 {gear}    击败 {kills}");
            GUILayout.EndArea();

            const float width=310;
            float x=(W-width)/2;
            if(showControls)
            {
                Panel(HelpArea);
                Heading("飞行操作");
                GUILayout.Label("WASD 飞行　鼠标瞄准　左键开火");
                GUILayout.Label("Tab 锁定　Esc 解锁　Shift 冲刺");
                GUILayout.Label("空格维修　F 防御 / 诱饵");
                GUILayout.Label("R 扫描　E 撤离");
                GUILayout.EndArea();
            }
            Panel(new Rect(x,H-70,width,56));
            string aimMode=target >= 0 && target < foes.Count ? "锁定  "+FoeName(foes[target]) : "自由瞄准";
            GUILayout.Label(aimMode + (LaunchShip.At("AUX") == null ? "" : auxWait > 0 ? "    副炮冷却" : "    副炮就绪"),BridgeStyle.Caption);
            GUILayout.BeginHorizontal();
            GUILayout.Label(status); GUILayout.FlexibleSpace();
            GUILayout.Label(showControls ? "H  收起" : "H  操作",BridgeStyle.Caption);
            GUILayout.EndHorizontal(); GUILayout.EndArea();
        }

        void OnGUI()
        {
            if (!Player || InTransit || leavingField) return; BeginUI();
            if (!Paused)
            {
                DrawGateDestination(primaryBeacon);
                if (extraGate) DrawGateDestination(extraGate);
                DrawEnemyContacts();
                DrawFlightInstruments();
                DrawRewardFeedback();
            }
            else if (Result != null) DrawReceipt();
            else DrawDecision();
            if (!Paused && bossAlert > 0) DrawBossAlert();
        }

        internal void DrawReceipt()
        {
            BeginUI();
            Fill(new Rect(0,0,W,H),new Color(.015f,.035f,.045f,.60f));
            ConsolePanel(new Rect((W-590)/2,(H-442)/2,590,442));
            var cover=GUILayoutUtility.GetRect(1,89,GUILayout.ExpandWidth(true));
            BridgeStyle.Banner(cover,Result.success ? BridgeStyle.SceneArt.Return : BridgeStyle.SceneArt.Gate,
                trial ? "试飞报告" : Result.success ? "撤离成功" : "飞船失去动力",
                $"{Wormhole.All[Result.tier].name}   /   第 {Result.depth} 层   /   击败 {Result.kills}");
            receiptScroll=GUILayout.BeginScrollView(receiptScroll);
            Heading(trial ? "模拟收益" : "回收清单");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"矿料    {Result.OreHome} / {Result.ore}    ·    损失 {Result.lostOre}");
            GUILayout.Label($"装甲    {Result.GearHome} / {Result.gear}    ·    损失 {Result.lostGear}");
            GUILayout.EndHorizontal();
            GUILayout.Label(Result.success ? "货舱内物品全部带回" : Result.lossRule ?? ExpeditionRules.Data.LossRule);
            BridgeStyle.ItemRow($"{Wormhole.All[Result.tier].material} ×{Result.material}",Result.tier);
            var prize=Result.prizeCount>0 ? Catalog.Find(Result.prizeId) : null;
            if(prize!=null)BridgeStyle.ItemRow($"额外部件  {prize.name}  ·  {Progression.Rarities[prize.rarity]}",prize.rarity);
            else GUILayout.Label("额外部件  无");
            GUILayout.Space(7); Heading("永久保留"); GUILayout.Label(Result.protection);
            GUILayout.Label("蓝图与解锁保留，局内技能与武器覆盖已结束。",BridgeStyle.Caption);
            GUILayout.EndScrollView();
            if (!trial && !saved) { GUILayout.Label(status); if (Button("重试保存")) SaveResult(); }
            else if (Button("返回基地")) GetComponentInParent<GameplayFlow>().ReturnToHangar();
            GUILayout.EndArea();
        }
    }
}
