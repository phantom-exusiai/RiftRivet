using System;
using System.Linq;
using UnityEngine;

namespace RiftRivet
{
    [Serializable]
    public class Mission
    {
        public string key;
        public int progress;
        public bool claimed;
    }

    public static class Progression
    {
        public static readonly string[] Branches = { "船体", "武器", "推进", "工程", "探索" };
        public static readonly string[] Benefits = { "耐久 +12", "武器伤害 +8%", "速度及转向 +4%", "能量 +8，恢复 +1/s", "扫描 +3m，撤离时间 -4%" };
        public static readonly string[] Missions = { "每日 · 击败 1 艘敌舰", "周常 · 带回 6 份矿料", "阶段 · 成功撤离 2 次" };
        public static readonly string[] Rarities = { "普通", "优秀", "稀有", "史诗", "传说" };
        public static readonly int[] Goals = { 1, 6, 2 }, Rewards = { 4, 8, 12 };
        public static int Cost(int level) => 2 + level * 3;
        public static string Period(int task, DateTime utc, int resetHour = 4)
        {
            var day = utc.AddHours(-resetHour).Date;
            if (task == 1) day = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
            return task == 2 ? "stage-1" : day.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
        }
        public static Mission Read(Profile p, int task, DateTime utc)
        {
            string key = Period(task, utc, ExpeditionRules.Data.resetHourUtc);
            var record = p.missions[task];
            return record != null && record.key == key ? record : new Mission { key = key };
        }
        public static void Advance(Profile p, Receipt r)
        {
            var when = new DateTime(r.utcTicks, DateTimeKind.Utc);
            int[] gains = { r.kills, r.OreHome, r.success ? 1 : 0 };
            for (int i = 0; i < gains.Length; i++)
            {
                var task = Read(p, i, when);
                if (p.missions[i] != null && string.CompareOrdinal(p.missions[i].key, task.key) > 0) continue;
                task.progress = Math.Min(Goals[i], task.progress + gains[i]);
                p.missions[i] = task;
            }
        }
        public static bool Research(ProfileStore store, int branch, int expected)
        {
            var p = store.Current;
            if (branch < 0 || branch >= Branches.Length || expected != p.tech[branch] || expected >= 5 || p.ore < Cost(expected)) return false;
            store.Change(next => { next.ore -= Cost(expected); next.tech[branch]++; });
            return true;
        }
        public static bool Claim(ProfileStore store, int task, DateTime now)
        {
            var record = Read(store.Current, task, now);
            if (record.claimed || record.progress < Goals[task]) return false;
            store.Change(p => { p.missions[task].claimed = true; p.ore += Rewards[task]; });
            return true;
        }
        public static void Migrate(Profile p)
        {
            p.tech ??= new int[5];
            p.missions ??= new Mission[3];
            if (p.version == 1 && p.returns > 0) p.openTier = 1;
            p.materials ??= new int[5];
            foreach (var part in Catalog.Data.parts)
                if (!p.stock.Any(s => s.id == part.id)) p.stock.Add(new Stock { id = part.id, unlocked = part.rarity <= 1 });
            p.version = 2;
        }
        public static bool Fabricate(ProfileStore store, Part part)
        {
            var stock = store.Current.stock.Find(s => s.id == part.id);
            int cost = 2 + 2 * part.rarity;
            if (!stock.unlocked || store.Current.ore < cost) return false;
            store.Change(p => { p.ore -= cost; p.stock.Find(s => s.id == part.id).count++; });
            return true;
        }
    }
}
