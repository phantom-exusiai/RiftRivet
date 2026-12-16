using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiftRivet
{
    // The legacy slots remain readable for migration. Only this ship is edited in the new game.
    public static class CommanderFleet
    {
        public static readonly string[] Classes = { "小型飞船", "护卫舰", "巡洋舰", "战列舰", "超级星舰" };
        public static readonly string[] Groups = { "全部", "武器", "引擎", "护盾", "船体", "座舱", "装甲", "功能" };
        public static Part[] OwnedParts(Profile profile, string group)
        {
            bool Matches(Part part) => group switch
            {
                "全部" => true,
                "武器" => part.kind is "Main" or "Aux" or "Either",
                "引擎" => part.kind is "Engine" or "Thruster",
                "护盾" => part.id=="29",
                "座舱" => part.kind=="Cockpit",
                _ => part.category==group || part.category=="装甲/功能" && (group=="装甲" || group=="功能")
            };
            return Catalog.Data.parts.Where(p=>Matches(p) && profile.stock.Exists(s=>s.id==p.id && s.count>0)).ToArray();
        }
        public static int Capacity(int rank) => 6 + 4 * rank;
        public static int Price(int level) => 12 * (level + 1);
        public static int Level(Profile p, string id) => id == null ? p.hullRank : p.mastery[int.Parse(id) - 1];
        public static string Effect(Part p, int rank) =>
            (p.damage > 0 ? "火力" : p.kind == "Engine" ? "机动" : p.kind == "Cargo" ? "金币" :
             p.kind == "Power" ? "回能" : "防护") + " +" + (10 + rank * 10) + "%" +
             (p.id == "22" && rank == 3 ? "  双束" : "");

        public static bool Learn(ProfileStore store, string id)
        {
            int level = Level(store.Current, id), price = Price(level);
            if (level >= (id == null ? 4 : 3) || store.Current.ore < price) return false;
            store.Change(p => {
                p.ore -= price;
                if (id == null) p.hullRank++;
                else p.mastery[int.Parse(id) - 1]++;
            });
            return true;
        }

        public static void Migrate(Profile p)
        {
            if (p.mastery == null || p.mastery.Length != 40) p.mastery = new int[40];
            if (p.flagship != null && !string.IsNullOrEmpty(p.flagship.id)) return;
            var original = p.defaultSlot >= 0 && p.defaultSlot < 5 && p.Filled(p.defaultSlot)
                ? p.slots[p.defaultSlot] : p.slots.FirstOrDefault(b => !string.IsNullOrEmpty(b?.id));
            var ship = p.flagship = new Blueprint { id = Guid.NewGuid().ToString("N"), name = "旗舰" };
            int slot = 0;
            if (original != null)
                foreach (var old in original.mounts)
                {
                    var mount = old.Copy();
                    mount.socket = old.socket == "CORE" ? "CORE" : "BAY" + slot++;
                    ship.mounts.Add(mount);
                }
            while (p.hullRank < 4 && Capacity(p.hullRank) < slot) p.hullRank++;
        }

        public static Vector3 Point(int i)
        {
            // The first pair stays on the centreline. Extra banks grow outwards.
            if(i==0) return new Vector3(0,.39f,.53f);
            if(i==1) return new Vector3(0,.12f,-1.65f);
            int pair=(i-2)/2;
            float x=(i%2==0?-1:1)*(1.35f+1.62f*(pair/4));
            float z=(pair%4) switch { 0=>0, 1=>1.63f, 2=>-1.63f, _=>-3.26f };
            return new Vector3(x,.19f,z);
        }
        public static Vector3 Position(string slot) => slot == "CORE" ? Vector3.zero : Point(int.Parse(slot.Substring(3)));
        public static ShipStats Measure(Blueprint ship, Profile profile)
        {
            var stats = Yard.Stats(ship, profile);
            stats.capacity = Mathf.RoundToInt(stats.thrust * 24);
            stats.hp += 45 * profile.hullRank;
            return stats;
        }
        public static string Preflight(Blueprint ship, Profile profile)
        {
            if (ship.Hull == null) return "请安装船体";
            bool cockpit = false, weapon = false;
            var slots = new HashSet<string>();
            foreach (var mount in ship.mounts)
            {
                var part = Catalog.Find(mount.part);
                if (part == null || !slots.Add(mount.socket)) return "请拆下失效或重复的部件";
                if (mount.socket != "CORE" && (!mount.socket.StartsWith("BAY") ||
                    !int.TryParse(mount.socket.Substring(3),out var i) || i < 0 || i >= Capacity(profile.hullRank))) return "挂位不可用";
                if ((mount.socket == "CORE") != (part.kind == "Hull")) return "船体位置错误";
                if (profile.stock.Find(s => s.id == part.id)?.count < ship.mounts.Count(m => m.part == part.id) ||
                    !profile.stock.Exists(s => s.id == part.id)) return part.name + " 数量不足";
                cockpit |= part.kind == "Cockpit";
                weapon |= part.damage > 0;
            }
            if (!cockpit) return "请安装驾驶舱";
            if (!weapon) return "请安装作战装备";
            var stats = Measure(ship, profile);
            if (stats.mass > stats.capacity) return $"动力不足，还需承载 {stats.mass - stats.capacity:0} MU";
            return "";
        }
        public static string Fit(Profile p, string id, string slot, int yaw, string source, out Blueprint next)
        {
            next = p.flagship.Copy();
            var part = Catalog.Find(id);
            if (part == null || slot == null) return "请指向挂位";
            if ((slot == "CORE") != (part.kind == "Hull")) return "船体放在中央，组件放在两侧";
            if (slot != "CORE" && (!slot.StartsWith("BAY") || !int.TryParse(slot.Substring(3),out var i)
                || i < 0 || i >= Capacity(p.hullRank))) return "升级船体解锁更多挂位";
            if (source != null && next.At(source)?.part != id) return "部件已移动";
            next.mounts.RemoveAll(m => m.socket == source || m.socket == slot);
            if ((p.stock.Find(s => s.id == id)?.count ?? 0) <= next.mounts.Count(m => m.part == id))
                return "库存不足，先拆下已装的部件";
            var size = Yard.Size(part, yaw);
            if (slot != "CORE" && Mathf.Max(size.x,size.z) > 1.85f) return "尺寸超出挂位，请旋转";
            next.mounts.Add(new Mount(id,slot) { yaw = yaw });
            return "";
        }
    }
}
