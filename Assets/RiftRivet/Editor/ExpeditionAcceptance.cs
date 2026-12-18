using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace RiftRivet.Editor
{
    // Uses a disposable profile and the same scene actions and simulation tick as desktop input.
    [InitializeOnLoad]
    [NoAutoStaticsCleanup] // ExitingPlayMode releases the test device and resets per-play state.
    public static class ExpeditionAcceptance
    {
        const string PathKey = "RiftRivet.AcceptancePath", StageKey = "RiftRivet.AcceptanceStage";
        static string LogPath => Path.Combine(Application.dataPath, "../Library/RiftRivet-acceptance.txt");
        static void Log(string line) => File.AppendAllText(LogPath, line + Environment.NewLine);
        static void Require(bool condition, string label)
        { if (!condition) throw new InvalidOperationException(label); }
        static void Equal(float value, float expected, string label) => Require(Mathf.Abs(value - expected) < .01f, label + " " + value + " ≠ " + expected);
        static ExpeditionAcceptance()
        {
            EditorApplication.update += Advance;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingPlayMode)
                {
                    if (pointer != null && pointer.added) InputSystem.RemoveDevice(pointer);
                    pointer = null;
                    gameplayScene = default;
                    inputStep = inputFrame = 0;
                    if (SessionState.GetInt(StageKey, 0) != 15) ClearRun();
                }
                if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetInt(StageKey, 0) == 15)
                    EditorApplication.delayCall += EditorApplication.EnterPlaymode;
            };
        }
        [MenuItem("RiftRivet/运行第一部分验收")]
        public static void Begin()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请在编辑模式运行");
            string dir = Path.Combine(Application.temporaryCachePath, "RiftRivet-acceptance", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir); File.WriteAllText(LogPath, "");
            Catalog.Reload(); EditChecks(dir);
            SessionState.SetString(PathKey, Path.Combine(dir, "play.json"));
            SessionState.SetInt(StageKey, 1);
            EditorSceneManager.OpenScene("Assets/Scenes/RivetHangar.unity"); EditorApplication.EnterPlaymode();
        }
        static void EditChecks(string dir)
        {
            var stock = Profile.Fresh(); var samples = Enumerable.Range(0, 3).Select(Blueprint.Sample).ToArray();
            var legal = new HashSet<string>();
            for (int i = 0; i < samples.Length; i++)
            {
                var b = samples[i]; var errors = Yard.Problems(b, stock); Require(errors.Count == 0, b.name + string.Join("/", errors));
                var s = Yard.Stats(b);
                Equal(s.mass, new[] { 180, 450, 270 }[i], "质量"); Equal(s.hp, new[] { 130, 390, 130 }[i], "HP");
                Equal(s.atk, new[] { 36, 48, 50 }[i], "ATK"); Equal(s.def, i == 1 ? .18f : 0, "DEF");
                Equal(s.speed, 6 + 120 * (i == 1 ? 38 : 12) / s.mass, "SPD"); Equal(s.energy, 80, "能量"); Equal(s.regen, 14, "恢复");
                Equal(s.main, i == 1 ? 28 : 55, "主射程"); Equal(s.aux, i == 2 ? 42 : 0, "副射程"); Equal(s.cargo, i == 1 ? 20 : 12, "货舱");
                var moment = Vector3.zero;
                foreach (var m in b.mounts) moment += Yard.Sockets(b.Hull).First(n => n.id == m.socket).position * Catalog.Find(m.part).mass;
                Equal(s.turn, Mathf.Clamp(230 - .22f * s.mass - 45 * moment.magnitude / s.mass, 55, 210), "TURN");
                Log(b.name + " " + s.ToString().Replace("\n", " | "));
            }
            foreach (var part in Catalog.Data.parts)
            {
                var b = new Blueprint(); if (part.kind != "Hull") b.mounts.Add(new Mount("05", "CORE"));
                Require(Yard.Sockets(b.Hull).Any(n => Yard.Check(b, new Mount(part.id, n.id)) == ""), part.name);
                Require(Resources.Load<GameObject>(part.model) != null && legal.Add(part.id), "重复 ID 或模型缺失");
            }
            var boat = samples[0]; var cockpit = boat.At("COCKPIT");
            Require(Yard.Check(boat, new Mount("17", "ENGINE")).Contains("类别"), "错接口");
            var part01 = Catalog.Find("01"); float original = part01.mass; Vector3 size = part01.size; int grade = part01.grade;
            try
            {
                part01.mass = 61; Require(Yard.Check(boat, cockpit).Contains("承重"), "承重"); part01.mass = original;
                part01.size = Vector3.one * 2; Require(Yard.Check(boat, cockpit).Contains("尺寸"), "尺寸"); part01.size = size;
                part01.grade = 2; Require(Yard.Check(boat, cockpit).Contains("等级"), "等级");
            }
            finally { part01.mass = original; part01.size = size; part01.grade = grade; }
            Require(Yard.Check(samples[1], new Mount("38", "UTILITY")).Contains("相邻"), "相邻占位");
            var lowered = cockpit.Copy(); lowered.offset = Vector3.down * .1f;
            Require(Yard.Check(boat, lowered, cockpit).Contains("碰撞"), "船体碰撞");
            var bad = boat.Copy(); bad.mounts.Add(new Mount("17", "AUX")); bad.mounts.Add(new Mount("retired", "OLD"));
            stock.stock.Find(x => x.id == "11").unlocked = false;
            var why = string.Join("|", Yard.Problems(bad, stock)); Require(why.Contains("需要 2 件，拥有 1 件") && why.Contains("未解锁") && why.Contains("retired"), why);
            var frame = Catalog.Find("05"); int cap = frame.capacity, power = frame.power;
            try
            {
                frame.capacity = 180; frame.power = 10; Require(Yard.Problems(boat, Profile.Fresh()).Count == 0, "临界预算");
                frame.capacity--; frame.power--; var reasons = string.Join("/", Yard.Problems(boat, Profile.Fresh()));
                Require(reasons.Contains("超重 1") && reasons.Contains("超能耗 1"), reasons);
            }
            finally { frame.capacity = cap; frame.power = power; }
            var armor = Catalog.Find("27"); var old = armor.defense;
            try { armor.defense = 2; var arm = boat.Copy(); arm.mounts.Add(new Mount("27", "ARMOR_R")); Equal(Yard.Stats(arm).def, .65f, "减伤上限"); }
            finally { armor.defense = old; }
            string path = Path.Combine(dir, "edit.json");
            var db = new ProfileStore(path);
            db.Change(p =>
            {
                for (int i = 0; i < 5; i++)
                {
                    var b = Blueprint.Sample(i % 3); b.name = "验收 " + i; b.At("WEAPON").yaw = 15;
                    b.At("WEAPON").offset = Vector3.right * .05f; b.At("WEAPON").variant = 1; p.slots[i] = b;
                }
                p.defaultSlot = 4;
            });
            var persisted = JsonUtility.ToJson(db.Current); db = new ProfileStore(path);
            Require(persisted == JsonUtility.ToJson(db.Current), "五槽往返");
            db.Change(p => p.slots[3] = bad);
            Require(new ProfileStore(path).Current.slots[3].At("OLD").part == "retired", "保留原始 ID");
            db.Change(p => p.slots[3] = boat.Copy());
            Require(Yard.Problems(new ProfileStore(path).Current.slots[3], db.Current).Count == 0, "修复重载");
            var before = File.ReadAllText(path + ".bak"); File.WriteAllText(path, "{broken");
            db = new ProfileStore(path); Require(JsonUtility.ToJson(db.Current) == before, "损坏恢复");
            var r = Receipt.Freeze("known", false, 100, 9, 3, 4, 2, boat);
            File.WriteAllText(path + ".pending", JsonUtility.ToJson(r)); db = new ProfileStore(path);
            int received = db.Current.ore; Require(received == r.OreHome && r.lostOre + r.OreHome == 9 && r.lostGear + r.GearHome == 3, "日志恢复");
            int events = 0; void Count(Receipt receipt) { events++; }
            ProfileStore.ProgressCommitted += Count;
            try { db.Commit(r); var second = Receipt.Freeze("event", true, 22, 0, 0, 0, 1, boat); db.Commit(second); db.Commit(second); }
            finally { ProfileStore.ProgressCommitted -= Count; }
            Require(events == 1, "任务进度事件只发布一次"); Require(db.Current.records.Count == 2 && db.Current.ore == received && db.Current.kills == 4, "重放");
            var effects = new RunEffects(boat, 100);
            Require(effects.Weight(0) > effects.Weight(3) && effects.Weapon("ENGINE")==boat.At("ENGINE").part, "构筑权重与槽位");
            for (int i = 0; i < 32; i++)
            {
                if (!effects.Offer()) break; Require(effects.Choices.Distinct().Count() == 3, "三项候选");
                int sum = effects.Levels.Sum(); int n = effects.Choices[0]; effects.Choose(n);
                Require(effects.Levels.Sum() == sum + (n < effects.Levels.Length ? 1 : 0) && effects.Levels.Max() <= RunEffects.Cap, "等级边界");
            }
            Require(effects.Levels.Max() == RunEffects.Cap, "满级覆盖");
            Require(effects.Weapon("WEAPON") == "17", "强化不换装");
            effects.Clear(); Require(effects.Weapon("WEAPON") == "17" && effects.Levels.Sum() == 0, "清理");
            Log("EDIT PASS · 12 件、3 套属性、接口/占位/碰撞、预算、库存、五槽、损坏备份、待提交恢复、固定种子及重复结算。");
        }
        static void Advance()
        {
            int stage = SessionState.GetInt(StageKey, 0); if (stage == 0 || !Application.isPlaying) return;
            try
            {
                if (stage == 15)
                {
                    var hangar = UnityEngine.Object.FindAnyObjectByType<Hangar>();
                    if (hangar == null || hangar.Ship == null) return;
                    Require(JsonUtility.ToJson(hangar.Store.Current) == SessionState.GetString("RiftRivet.RestartSnapshot", ""), "退出 Play Mode 后五槽、仓库、结算与任务全量比对");
                    SessionState.EraseString("RiftRivet.RestartSnapshot");
                    Log("RESTART PASS · 退出并重新启动 Play Mode，五槽与两份结算逐字段一致。");
                    Log("PLAY PASS · 两种结局，重载并再次出征，同船架独立换装"); End(); return;
                }
                if (stage == 1 || stage == 3 || stage == 5 || (stage >= 7 && stage % 2 == 1))
                {
                    var h = UnityEngine.Object.FindAnyObjectByType<Hangar>();
                    if (h == null || h.Ship == null) return;
                    if (stage == 1) { if (!PointerChecks(h)) return; HangarChecks(h); gameplayScene = h.gameObject.scene; }
                    CheckMode(h.gameObject);
                    if (stage == 5)
                    {
                        var p = h.Store.Current;
                        Require(p.records.Count == 2 && p.returns == 1 && p.ore == p.records.Sum(r => r.OreHome) && p.kills == p.records.Sum(r => r.kills), "返回基地重载对账");
                        Require(p.stock.Find(s => s.id == "27").count == 1 + p.records.Sum(r => r.GearHome), "装备入库");
                    }
                    h.LoadSlot(stage == 3 ? 1 : 0);
                    if (stage == 7) Swap(h, "ENGINE", "13");
                    if (stage == 9) Swap(h, "WEAPON", "18");
                    if (stage == 13) { h.LoadSlot(2); h.RequestSave(4); h.SetDefault(); }
                    if (stage == 11) { h.SelectPart("27"); h.Preview("ARMOR_R"); Require(h.Install(), "试飞换甲"); }
                    Require(h.Launch(stage >= 7), "出征或试飞入口");
                    SessionState.SetInt(StageKey, stage + 1); return;
                }
                var game = UnityEngine.Object.FindAnyObjectByType<Expedition>();
                if (!game || !game.Player || game.InTransit) return;
                CheckMode(game.gameObject);
                Require(game.depth == 1 && game.kills == 0 && game.Result == null, "出征状态重置");
                if (stage >= 6)
                {
                    if (stage == 14) MagnetBench(game); else FlightBench(game, stage);
                    if (stage == 14)
                    {
                        var p = new ProfileStore(Hangar.SavePath).Current;
                        Require(Enumerable.Range(0, 5).All(p.Filled), "重启前五槽已满");
                        SessionState.SetString("RiftRivet.RestartSnapshot", JsonUtility.ToJson(p));
                        SessionState.SetInt(StageKey, 15); EditorApplication.ExitPlaymode(); return;
                    }
                    SessionState.SetInt(StageKey, stage + 1); game.GetComponentInParent<GameplayFlow>().ReturnToHangar(); return;
                }
                Fly(game, stage == 2);
                SessionState.SetInt(StageKey, stage + 1); game.GetComponentInParent<GameplayFlow>().ReturnToHangar();
            }
            catch (Exception e) { Log("FAIL " + e); End(); }
        }
        static Scene gameplayScene;
        static void CheckMode(GameObject mode)
        {
            Require(SceneManager.sceneCount == 1 && SceneManager.GetActiveScene() == gameplayScene
                && mode.scene == SceneManager.GetActiveScene(), "单场景内切换");
            Require(Camera.allCamerasCount == 1 && UnityEngine.Object.FindObjectsByType<AudioListener>().Length == 1, "相机与监听器互斥");
        }
        static void ClearRun()
        {
            SessionState.EraseInt(StageKey);
            SessionState.EraseString(PathKey);
        }
        static void End()
        {
            ClearRun();
            EditorApplication.ExitPlaymode();
        }
        static int inputStep, inputFrame;
        static Mouse pointer;
        static bool PointerChecks(Hangar h)
        {
            if (Time.frameCount < inputFrame) return false;
            inputFrame = Time.frameCount + 3;
            var ship = h.ShipDisplay;
            Vector2 ScreenPoint(string id) => Camera.main.WorldToScreenPoint(ship.TransformPoint(Yard.Sockets(h.Ship.Hull).First(n => n.id == id).position));
            void Move(string id, ushort buttons) => InputSystem.QueueStateEvent(pointer, new MouseState { position = ScreenPoint(id), buttons = buttons });
            switch (inputStep++)
            {
                case 0:
                    pointer = InputSystem.AddDevice<Mouse>(); h.Remove("WEAPON"); h.SelectPart("17"); Move("ENGINE", 0); return false;
                case 1:
                    Require(h.Notice.Contains("类别"), "指针非法红色预览 " + h.Notice); Move("WEAPON", 0); return false;
                case 2:
                    Require(h.Notice.Contains("可吸附"), "指针合法预览 " + h.Notice); Move("WEAPON", 1); return false;
                case 3: Move("WEAPON", 0); return false;
                default:
                    Require(h.Ship.At("WEAPON")?.part == "17", "鼠标释放安装 " + h.Notice);
                    InputSystem.RemoveDevice(pointer); pointer = null; Log("INPUT PASS · 错接口预览、合法预览、鼠标按下与释放安装"); return true;
            }
        }
        static void Swap(Hangar h, string slot, string id)
        {
            h.Remove(slot); h.SelectPart(id); Require(h.Preview(slot) == "" && h.Install(), "同船架换装 " + slot);
        }
        static void FlightBench(Expedition g, int stage)
        {
            float expectedSpeed = stage == 8 ? 6 + 4560f / 260 : stage == 10 ? 6 + 1440f / 203 : stage == 12 ? 6 + 1440f / 204 : 14;
            var foe = g.foes[0]; var origin = g.Player.transform.Find("WEAPON").position; origin.y = 0;
            var aim = origin + Vector3.forward * 100;
            for (int i = 0; i < g.foes.Count; i++) g.foes[i].model.transform.position = new Vector3(-40 - i, 0, -40);
            float reach = stage == 10 ? 28 : 55; foe.model.transform.position = origin + Vector3.forward * (reach + .2f);
            g.Tick(0, Vector2.zero, aim, true); Equal(foe.hp, foe.max, "射程外");
            float afterShot = g.Energy; Require(afterShot < g.Stats.energy, "开火消耗");
            foe.model.transform.position = origin + Vector3.forward * (reach - .2f);
            g.Tick(.01f, Vector2.zero, aim, true); Equal(foe.hp, foe.max, "射速冷却");
            g.Tick(stage == 10 ? .84f : .25f, Vector2.zero, aim, true); Require(foe.hp < foe.max, "射程内");
            float before = g.HP; g.Hit(10); Equal(before - g.HP, stage == 12 ? 9.4f : 10, "装甲承伤");
            for (int i = 0; i < 50; i++) g.Tick(.02f, Vector2.up, aim, false);
            var a = g.Player.transform.position; g.Tick(.02f, Vector2.up, aim, false);
            float measured = Vector3.Distance(a, g.Player.transform.position) / .02f; Equal(measured, expectedSpeed, "直线测速");
            Log($"同船架 {stage} 直线 {measured:F2} m/s，射程 {reach} m，单次耗能 {g.Stats.energy - afterShot:F2}，10 点来袭实扣 {before - g.HP:F1}");
        }
        static void MagnetBench(Expedition g)
        {
            g.CycleTarget(); int first = g.TargetIndex; g.CycleTarget(); Require(first != g.TargetIndex, "切换目标");
            g.Extract(); Require(!g.Near && g.channel == 0, "范围外撤离");
            var f = g.foes[0]; f.model.transform.position = new Vector3(0, 0, 10);
            f.hp = 1;
            g.Tick(.02f, Vector2.zero, f.model.transform.position, true); Require(g.NextDrop.HasValue, "掉落");
            if (g.Effects.Choices.Length > 0) g.ChooseSkill(g.Effects.Choices[0]);
            float initial = Vector3.Distance(g.Player.transform.position, g.NextDrop.Value);
            Require(initial > 2 && initial < g.Stats.magnet, "磁吸起点");
            g.ore = g.Stats.cargo - 1;
            for (int i = 0; i < 90; i++) g.Tick(.02f, Vector2.zero, Vector3.forward * 30, false);
            Require(g.ore == g.Stats.cargo && g.NextDrop.HasValue, "磁吸及货舱封顶，超额掉落保留");
            Log($"拾荒蜂在 {initial:F1} m 外收集，货舱 {g.ore}/{g.Stats.cargo}，超额资源留场。");
        }
        static void HangarChecks(Hangar h)
        {
            foreach (int i in new[] { 0, 1, 2 })
            {
                h.LoadSlot(i);
                var before = new MaterialPropertyBlock();
                h.ShipDisplay.Find("WEAPON").GetComponentInChildren<MeshRenderer>().GetPropertyBlock(before);
                h.Inspect("WEAPON"); h.Orbit(120);
                var obj = h.ShipDisplay.Find("WEAPON");
                var block = new MaterialPropertyBlock(); obj.GetComponentInChildren<Renderer>().GetPropertyBlock(block);
                Require(block.GetColor("_BaseColor") == before.GetColor("_BaseColor") &&
                    obj.GetComponentsInChildren<MeshRenderer>().Any(r => r.name == "SelectionContour"), "环视选件保留涂装并显示描边");
            }
            h.LoadSlot(0);
            foreach (var pair in new[] { ("01", "COCKPIT"), ("11", "ENGINE"), ("17", "WEAPON") })
            {
                h.Remove(pair.Item2); h.SelectPart(pair.Item1);
                Require(h.Preview("CORE") != "" && !h.Install(), "非法预览 / 拒绝提交");
                h.Cancel(); Require(h.Ship.At(pair.Item2) == null, "取消");
                h.SelectPart(pair.Item1); Require(h.Preview(pair.Item2) == "" && h.Install(), "节点复用");
            }
            var m = h.Ship.At("WEAPON"); var old = h.Ship.Copy();
            h.SelectPart(m.part, m); h.Adjust(15, Vector3.right * .1f); h.Preview("WEAPON"); Require(h.Install(), "移动");
            Require(h.Ship.At("WEAPON").yaw == 15 && h.Ship.At("WEAPON").offset.x == .1f, "旋转与平移");
            h.UndoEdit(); Require(JsonUtility.ToJson(h.Ship) == JsonUtility.ToJson(old), "撤销");
            h.RequestSave(3); h.RequestSave(4); Require(h.Store.Current.slots.All(b => b != null && !string.IsNullOrEmpty(b.id)), "五槽界面保存");
            h.SetDefault(); Require(new ProfileStore(Hangar.SavePath).Current.defaultSlot == 4, "默认项重载");
            h.LoadSlot(0);
            var baseline = JsonUtility.ToJson(h.Store.Current);
            h.RequestSave(1); h.CancelDialog(); h.RequestDelete(2); h.CancelDialog();
            Require(baseline == JsonUtility.ToJson(h.Store.Current), "取消覆盖和删除");
            h.RequestSave(3); h.ApplySlot(); Require(h.Store.Current.slots[3].name == h.Ship.name, "确认覆盖");
            h.RequestDelete(4); h.ApplySlot(); Require(!h.Store.Current.Filled(4) && h.Store.Current.slots[1].name == "堡垒", "确认删除只影响目标");
            h.LoadSlot(0); h.SetDefault();
            h.Remove("ENGINE"); Require(!h.Launch(false) && h.Notice.Contains("缺件"), "缺件预检"); h.UndoEdit();
            h.LoadSlot(0);
        }
        static void Fly(Expedition g, bool success)
        {
            var before = new ProfileStore(Hangar.SavePath); var snap = JsonUtility.ToJson(before.Current);
            Require(UnityEngine.Object.FindAnyObjectByType<Hangar>() == null, "远征锁装");
            Vector3 origin = g.Player.transform.position;
            for (int i = 0; i < 60; i++) g.Tick(.02f, Vector2.right, Vector3.forward * 100, false);
            var a = g.Player.transform.position; g.Tick(.02f, Vector2.right, Vector3.forward * 100, false);
            float measured = Vector3.Distance(a, g.Player.transform.position) / .02f; Equal(measured, g.Stats.speed, "横移测速");
            var heading = g.Player.transform.rotation; g.Tick(.02f, Vector2.zero, g.Player.transform.position + Vector3.back * 80, false);
            Require(Mathf.Abs(Quaternion.Angle(heading, g.Player.transform.rotation) / .02f - g.Stats.turn) < .05f, "转向测速");
            Expedition.Foe focus = null;
            var warnings = new HashSet<int>(); bool phase = false, weak = false; int events = 0;
            for (int i = 0; i < 22000 && g.Result == null; i++)
            {
                if (g.Effects.Choices.Length > 0) { g.ChooseSkill(g.Effects.Choices[0]); continue; }
                if (g.EventPart != null) { Require(g.EventPart=="gate","仅撤离中继"); g.ResolveEvent(events++ == 0 || success); continue; }
                if (g.foes.Count == 0) break;
                if (focus == null || !g.foes.Contains(focus)) focus = g.foes.OrderByDescending(x => x.kind).First();
                var f = focus;
                var at = f.model.transform.position; var diff = at - g.Player.transform.position;
                // Close to salvage distance between bursts, letting each telegraph appear.
                var axis = new Vector2(diff.x, diff.z).normalized;
                Vector2 motion = diff.magnitude > 8 ? axis : diff.magnitude < 4 ? -axis : Vector2.zero;
                if (g.foes.Any(e => e.warning && Vector3.Distance(e.aim, g.Player.transform.position) < 2.5f)) motion = new Vector2(axis.y, -axis.x);
                bool fire = warnings.Contains(f.kind) && (f.kind != 3 || !f.phase || weak);
                g.Tick(.02f, motion, at, fire);
                foreach (var enemy in g.foes) { if (enemy.warning) warnings.Add(enemy.kind); phase |= enemy.phase; weak |= enemy.Weak; }
                if (g.HP < g.Stats.hp * .85f) g.ActivateSkill();
            }
            Require(g.Result == null && g.kills == 4 && g.Effects.Weapon("WEAPON")==g.LaunchShip.At("WEAPON").part && phase && weak, "遭遇 / Boss / 事件 " + g.kills + " HP " + g.HP + " warnings " + string.Join(",", warnings) + " remaining " + string.Join(",", g.foes.Select(f => f.kind + "=" + f.hp)) + " events " + events + " phase " + phase + " weak " + weak);
            for (int i = 0; i < 500; i++)
            {
                var loot = g.NextDrop; if (!loot.HasValue) break;
                var d = loot.Value - g.Player.transform.position;
                g.Tick(.025f, new Vector2(d.x, d.z).normalized, loot.Value, false);
                // Deferred destruction is processed after this editor callback.
                if (g.ore > 0 && g.gear > 0) break;
            }
            Require(JsonUtility.ToJson(new ProfileStore(Hangar.SavePath).Current) == snap, "永久档隔离");
            for (int i = 0; i < 2000 && !g.Near; i++)
            {
                var d = Expedition.Gate - g.Player.transform.position;
                g.Tick(.02f, new Vector2(d.x, d.z).normalized, Expedition.Gate, false);
            }
            Require(g.Near, "靠近信标"); g.Extract(); g.Hit(1); Require(g.channel == 0 && g.Result == null, "撤离中断");
            int cargo = g.ore + g.gear;
            if (!success)
            {
                g.Deeper();
                Require(g.InTransit && g.depth == 1, "深入前显示虫洞");
                g.Deeper();
                for (int i = 0; i < 80 && g.InTransit; i++)
                    g.Tick(.02f, Vector2.zero, Expedition.Gate, false);
                Require(!g.InTransit && g.depth == 2 && g.ore + g.gear == cargo, "深入背包");
            }
            if (success)
            {
                g.Extract();
                for (int i = 0; i < 300 && g.Result == null; i++) g.Tick(.02f, Vector2.zero, Expedition.Gate, false);
            }
            else for (int i = 0; i < 32000 && g.Result == null; i++) g.Tick(.02f, Vector2.zero, Expedition.Gate, false);
            Require(g.Result != null && g.Result.success == success, "真实结局 " + success + " 距离 " + Vector3.Distance(g.Player.transform.position, Expedition.Gate) + " 读条 " + g.channel + " HP " + g.HP);
            Require(g.Effects.Weapon("WEAPON") == g.LaunchShip.At("WEAPON").part && g.Effects.Levels.Sum() == 0, "真实终局清理");
            g.Hit(999); Require(new ProfileStore(Hangar.SavePath).Current.records.Count == before.Current.records.Count + 1, "终局互斥");
            Log(g.LaunchShip.name + " 实测横移 " + measured + " m/s；预警 " + string.Join(",", warnings) + "；Boss II/弱点；" + g.Result.Details.Replace("\n", " | "));
        }
    }
}
