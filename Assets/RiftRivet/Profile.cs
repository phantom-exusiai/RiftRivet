using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace RiftRivet
{
    [Serializable] public class Stock { public string id; public bool unlocked; public int count; }
    [Serializable]
    public class Receipt
    {
        public string id, protection, lossRule;
        public bool success;
        public int ore, gear, lostOre, lostGear, kills, depth, seed;
        public int OreHome => ore - lostOre;
        public int GearHome => gear - lostGear;
        public string Details => $"{(success ? "撤离成功" : "飞船失去动力")} · 第 {depth} 层\n矿料带回 {OreHome}/{ore}，损失 {lostOre}（{(ore == 0 ? 0 : (float)lostOre / ore):P0}）\n拾取装甲带回 {GearHome}/{gear}，损失 {lostGear}（{(gear == 0 ? 0 : (float)lostGear / gear):P0}）\n{(success ? "货舱内物品全部带回" : (lossRule ?? ExpeditionRules.Data.LossRule))}\n永久保留 · {protection}\n蓝图与解锁保留，局内技能与武器覆盖已结束。";
        public static Receipt Freeze(string id, bool success, int seed, int ore, int gear, int kills, int depth, Blueprint ship)
        {
            var rng = new System.Random(seed);
            var r = new Receipt
            {
                id = id,
                success = success,
                seed = seed,
                ore = ore,
                gear = gear,
                kills = kills,
                depth = depth,
                lossRule = ExpeditionRules.Data.LossRule,
                protection = string.Join("、", ship.mounts.Select(m => Catalog.Find(m.part).name + " ×1"))
            };
            if (!success)
            {
                r.lostOre = Mathf.CeilToInt(ore * Mathf.Lerp(ExpeditionRules.Data.oreLossMin, ExpeditionRules.Data.oreLossMax, (float)rng.NextDouble()));
                for (int i = 0; i < gear; i++) if (rng.NextDouble() < ExpeditionRules.Data.gearLossChance) r.lostGear++;
            }
            return r;
        }
    }
    [Serializable]
    public class Profile
    {
        public int version = 1, defaultSlot, ore, kills, returns;
        public Blueprint[] slots = new Blueprint[5];
        public List<Stock> stock = new List<Stock>();
        public List<Receipt> records = new List<Receipt>();
        public bool Filled(int i) => slots[i] != null && !string.IsNullOrEmpty(slots[i].id);
        public static Profile Fresh()
        {
            var p = new Profile();
            foreach (var part in Catalog.Data.parts) p.stock.Add(new Stock { id = part.id, count = 1, unlocked = true });
            for (int i = 0; i < 3; i++) p.slots[i] = Blueprint.Sample(i);
            return p;
        }
    }
    public class ProfileStore
    {
        public static event Action<Receipt> ProgressCommitted;
        readonly string path;
        bool fromBackup;
        public Profile Current { get; private set; }
        public ProfileStore(string path)
        {
            this.path = path;
            foreach (string file in new[] { path, path + ".bak" })
            {
                if (!File.Exists(file)) continue;
                try
                {
                    var p = JsonUtility.FromJson<Profile>(File.ReadAllText(file));
                    if (p == null || p.version != 1 || p.slots?.Length != 5 || p.stock == null || p.records == null) continue;
                    Current = p; fromBackup = file.EndsWith(".bak"); break;
                }
                catch (ArgumentException) { }
            }
            if (Current == null && (File.Exists(path) || File.Exists(path + ".bak"))) throw new InvalidDataException("存档及备份均无法读取，请保留原件以便修复。");
            Current ??= Profile.Fresh();
            if (File.Exists(path + ".pending")) Commit(JsonUtility.FromJson<Receipt>(File.ReadAllText(path + ".pending")));
        }
        public void Change(Action<Profile> edit)
        {
            var next = JsonUtility.FromJson<Profile>(JsonUtility.ToJson(Current));
            edit(next);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp"; File.WriteAllText(temp, JsonUtility.ToJson(next));
            if (File.Exists(path)) File.Replace(temp, path, fromBackup ? null : path + ".bak"); else File.Move(temp, path);
            Current = next; fromBackup = false;
        }
        public Receipt Commit(Receipt r)
        {
            var saved = Current.records.Find(x => x.id == r.id);
            if (saved != null) { File.Delete(path + ".pending"); return saved; }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (!File.Exists(path + ".pending"))
            {
                File.WriteAllText(path + ".pending.tmp", JsonUtility.ToJson(r));
                File.Move(path + ".pending.tmp", path + ".pending");
            }
            Change(p =>
            {
                p.ore += r.OreHome; p.stock.Find(s => s.id == "27").count += r.GearHome;
                p.kills += r.kills; if (r.success) p.returns++;
                p.records.Add(r);
            });
            File.Delete(path + ".pending");
            ProgressCommitted?.Invoke(r);
            return r;
        }
    }
}
