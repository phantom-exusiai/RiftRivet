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
        public void CycleTarget() { if (foes.Count > 0) target = (target + 1) % foes.Count; }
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
            FlightArt.Beacon(transform,Gate,false);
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
            f.model.transform.position += f.approach;
            f.model.transform.rotation = Quaternion.LookRotation(-f.approach);
            f.model.transform.localScale = f.fullScale * .12f;
            float duration = ArrivalDuration(f);
            Round(Motion.Ring, pos, new Color(.93f,.20f,.17f), size * .9f, duration);
            Stroke(Motion.Fade, pos + f.approach, pos, new Color(.98f,.37f,.23f), .24f, duration);
        }
        static float ArrivalDuration(Foe f) => f.kind == 3 ? .9f : .55f;
        static void Arrive(Foe f, float dt)
        {
            float previous = f.arrival;
            f.arrival = Mathf.Max(0, previous - dt / ArrivalDuration(f));
            f.model.transform.position += f.approach * (f.arrival * f.arrival - previous * previous);
            f.model.transform.localScale = f.fullScale * Mathf.Lerp(1, .12f, f.arrival * f.arrival);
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
            HullContact(outward,before-HP,false);
            if (channel > 0) { channel = 0; status = "受击中断 · 重新交互"; }
            if (HP <= 0) Finish(false);
        }
        void Defeat(Foe f)
        {
            var pos = f.model.transform.position;Blast(pos,f.kind==3?1.7f:1f);
            f.outline.enabled = false;
            f.model.AddComponent<ShipBreakup>();
            f.signal.SetActive(false);
            Destroy(f.signal); foes.Remove(f); target = -1; kills++;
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
            switch (skill - RunEffects.Names.Length)
            {
                case 0: HP = Mathf.Min(Stats.hp, HP + 25); break;
                case 1: Energy = Stats.energy; break;
                case 2: mainWait = auxWait = skillWait = 0; break;
            }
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
            foes.Clear();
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
        void OnGUI()
        {
            if (!Player || InTransit || leavingField) return; BeginUI();
            Panel(new Rect(12, 12, 336, 236)); Heading((trial ? "试飞" : region.theme) + "  /  第 " + depth + " 层");
            Gauge("耐久", HP, Stats.hp, new Color(.28f,.84f,.68f));
            Gauge("能量", Energy, Stats.energy, new Color(.32f,.67f,.95f));
            GUILayout.Label("主炮 " + Catalog.Find(Effects.Weapon("WEAPON")).name + "  " + (mainWait > 0 ? "冷却" : "就绪") +
                (LaunchShip.At("AUX") != null ? "  副炮 " + (auxWait > 0 ? "冷却" : "就绪") : ""));
            GUILayout.Label(target >= 0 && target < foes.Count ? "锁定 " + Types[foes[target].kind] : "自由瞄准");
            GUILayout.Label($"矿料 {ore}   装甲 {gear}   货舱 {ore + gear}/{Stats.cargo}   击败 {kills}");
            GUILayout.Label(channel > 0 ? $"撤离读条 {channel:0.0}/{ChannelTime:0.0}" : Near ? "信标范围内 · E 撤离" : $"距撤离信标 {Vector3.Distance(Player.transform.position, Gate):0} m");
            GUILayout.EndArea();
            if (!Paused)
            {
                foreach (var f in foes)
                {
                    if (f.arrival > .35f) continue;
                    var at = view.WorldToScreenPoint(f.model.transform.position);
                    GUI.Label(new Rect(at.x / Scale - 56, (Screen.height - at.y) / Scale - 35, 150, 24), (f.kind == 3 ? region.boss : (f.elite ? "精英 " : "") + Types[f.kind]) + (f.Weak ? " 弱点" : f.phase ? " II" : "") + " " + Mathf.CeilToInt(f.hp));
                }
                Panel(new Rect(8, H - 86, W - 16, 78)); GUILayout.Label(status);
                GUILayout.Label("WASD 飞行   鼠标瞄准 / 左键开火   Tab 锁定   Esc 解锁   空格维修   Shift 冲刺   F 防御/诱饵   R 扫描   E 撤离"); GUILayout.EndArea();
                if (Near && GUI.Button(new Rect(W - 175, 15, 160, 38), "继续深入 · 风险提升")) Deeper();
            }
            else if (Result != null) DrawReceipt();
            else DrawDecision();
        }

        internal void DrawReceipt()
        {
            BeginUI();
            Panel(new Rect((W - 490) / 2, (H - 370) / 2, 490, 370));
            Heading(trial ? "试飞结束 · 模拟收益" : "远征结算"); GUILayout.Label(Result.Details);
            if (!trial && !saved) { GUILayout.Label(status); if (Button("重试保存")) SaveResult(); }
            else if (Button("返回基地")) GetComponentInParent<GameplayFlow>().ReturnToHangar();
            GUILayout.EndArea();
        }
    }
}
