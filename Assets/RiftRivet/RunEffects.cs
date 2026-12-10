using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiftRivet
{
    public class RunEffects
    {
        public static readonly string[] Names = { "脉冲增幅", "偏转护盾", "矢量推进", "能量回流", "远距牵引", "应急修复", "矿物精炼", "勘探测绘" };
        static readonly string[] Descriptions = { "武器伤害 +20%", "来袭伤害 -8%", "飞行速度 +10%", "每秒恢复 +2 EU", "拾取半径 +4 m", "维修脉冲 +8 HP", "每次击破矿料 +1/层", "资源探测距离 +6m" };
        static readonly string[] Supplies = { "紧急修补 · 立即恢复 25 HP", "能源补给 · 立即充满能量", "快速整备 · 重置武器与维修冷却" };
        public string Describe(int skill) => skill < Names.Length
            ? $"{Names[skill]}  Lv.{Levels[skill] + 1}   {Descriptions[skill]}"
            : Supplies[skill - Names.Length];
        public readonly int[] Levels = new int[Names.Length];
        readonly System.Random rng;
        readonly Blueprint launch;
        readonly Dictionary<string, string> overrides = new Dictionary<string, string>();
        public static int Cap => ExpeditionRules.Data.skillCap;
        public int[] Choices { get; private set; } = Array.Empty<int>();
        public RunEffects(Blueprint b, int seed) { launch = b.Copy(); rng = new System.Random(seed); }
        public int Weight(int i) => i == 0 && Weapon("WEAPON") == "17" || i == 1 && launch.Hull == "07" || (i == 4 || i == 6 || i == 7) && launch.mounts.Any(m => m.part == "38" || m.part=="33") ? ExpeditionRules.Data.matchingWeight : 1;
        public bool Offer()
        {
            if (Choices.Length > 0) return true;
            var pool = Enumerable.Range(0, Names.Length).Where(i => Levels[i] < Cap).ToList();
            if (pool.Count < 3)
            {
                // Instant general skills fill the remaining slots without upgrading a capped skill.
                Choices = pool.Concat(Enumerable.Range(Names.Length, 3 - pool.Count)).ToArray();
                return true;
            }
            var chosen = new List<int>();
            // Reserve one broadly useful candidate before weighted sampling.
            var general = pool.Where(i => i == 2 || i == 3 || i == 5).ToList();
            if (general.Count > 0) { int i = general[rng.Next(general.Count)]; chosen.Add(i); pool.Remove(i); }
            while (chosen.Count < 3)
            {
                int roll = rng.Next(pool.Sum(Weight)); int i = pool.First(n => (roll -= Weight(n)) < 0);
                chosen.Add(i); pool.Remove(i);
            }
            Choices = chosen.OrderBy(i => i).ToArray(); return true;
        }
        public bool Choose(int skill)
        {
            if (!Choices.Contains(skill)) return false;
            if (skill < Levels.Length) Levels[skill]++;
            Choices = Array.Empty<int>(); return true;
        }
        public string Weapon(string slot) => overrides.TryGetValue(slot, out string id) ? id : launch.At(slot)?.part;
        public bool Replace(string slot, string id)
        {
            var kind = Catalog.Find(id)?.kind;
            if (launch.At(slot) == null || !(kind == "Either" && (slot == "WEAPON" || slot == "AUX") || kind == "Main" && slot == "WEAPON")) return false;
            overrides[slot] = id; return true;
        }
        public void Clear() { overrides.Clear(); Array.Clear(Levels, 0, Levels.Length); Choices = Array.Empty<int>(); }
    }
}
