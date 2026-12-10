using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiftRivet
{
    [Serializable]
    public class Part
    {
        public string id, name, kind, model;
        public Vector3 size;
        public int grade, pellets, cargo, capacity, power;
        public float mass, draw, hp, energy, regen, thrust, range, rate, damage, defense, magnet;
        public bool wide;
    }
    [Serializable]
    public class Catalog
    {
        public Part[] parts;
        static Catalog instance;
        public static Catalog Data => instance ??= JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("PartsCatalog").text);
        public static void Reload() => instance = null;
        public static Part Find(string id) => Data.parts.FirstOrDefault(p => p.id == id);
    }
    public class Socket
    {
        public readonly string id, kind, neighbor;
        public readonly Vector3 position, limit;
        public readonly float load;
        public readonly int grade;
        public Socket(string id, string kind, Vector3 position, Vector3 limit, float load, int grade, string neighbor = null)
        {
            this.id = id; this.kind = kind; this.position = position; this.limit = limit;
            this.load = load; this.grade = grade; this.neighbor = neighbor;
        }
    }
    [Serializable]
    public class Mount
    {
        public string part, socket;
        public Vector3 offset;
        public int yaw, variant;
        public Mount(string part, string socket) { this.part = part; this.socket = socket; }
        public Mount Copy() => (Mount)MemberwiseClone();
    }
    [Serializable]
    public class Blueprint
    {
        public string id, name, created, updated;
        public int version = 1;
        public List<Mount> mounts = new List<Mount>();
        public Blueprint Copy() => JsonUtility.FromJson<Blueprint>(JsonUtility.ToJson(this));
        public Mount At(string socket) => mounts.Find(m => m.socket == socket);
        public string Hull => At("CORE")?.part;
        public static Blueprint Sample(int i)
        {
            var b = new Blueprint { id = Guid.NewGuid().ToString("N"), name = new[] { "游隼", "堡垒", "拾荒蜂" }[i], created = DateTime.UtcNow.ToString("o") };
            b.updated = b.created;
            b.mounts.Add(new Mount(i == 1 ? "07" : "05", "CORE"));
            b.mounts.Add(new Mount("01", "COCKPIT"));
            b.mounts.Add(new Mount(i == 1 ? "13" : "11", "ENGINE"));
            b.mounts.Add(new Mount(i == 1 ? "18" : "17", "WEAPON"));
            if (i == 1) b.mounts.Add(new Mount("28", "ARMOR_L"));
            if (i == 2) { b.mounts.Add(new Mount("38", "UTILITY")); b.mounts.Add(new Mount("22", "AUX")); }
            return b;
        }
    }
    public static class Yard
    {
        public static Socket[] Sockets(string hull)
        {
            bool heavy = hull == "07";
            float deck = heavy ? .60f : .35f, side = heavy ? 1.36f : .86f;
            return new[]{
                new Socket("CORE","Hull",Vector3.zero,new Vector3(2,1.2f,3),200,2),
                new Socket("COCKPIT","Cockpit",new Vector3(0,deck,.56f),new Vector3(1,1,1),60,1),
                new Socket("ENGINE","Engine",new Vector3(0,-.18f,heavy?-2.22f:-1.83f),new Vector3(1.4f,1.2f,1.5f),130,2),
                new Socket("WEAPON","Main",new Vector3(-side,deck,.8f),new Vector3(1.2f,1,1.4f),110,2),
                new Socket("AUX","Aux",new Vector3(side,deck,.8f),new Vector3(1,1,1.2f),80,1),
                new Socket("ARMOR_L","Armor",new Vector3(-side,deck,-.45f),new Vector3(1.4f,.6f,1.5f),80,2,"UTILITY"),
                new Socket("ARMOR_R","Armor",new Vector3(side,deck,-.45f),new Vector3(1.4f,.6f,1.5f),80,2),
                new Socket("UTILITY","Utility",new Vector3(0,deck,-.58f),new Vector3(1,1,1.3f),80,2)};
        }
        public static Vector3 Size(Part p, int yaw)
        {
            float a = Mathf.Deg2Rad * yaw, c = Mathf.Abs(Mathf.Cos(a)), s = Mathf.Abs(Mathf.Sin(a));
            return new Vector3(c * p.size.x + s * p.size.z, p.size.y, c * p.size.z + s * p.size.x);
        }
        public static Vector3 Origin(Socket s, Mount m) => s.position + m.offset;
        public static Bounds Proxy(Socket s, Mount m, Part p)
        {
            Vector3 center = Origin(s, m) + Vector3.up * (s.id == "CORE" ? 0 : p.size.y * .5f);
            return new Bounds(center, Size(p, m.yaw) * .998f);
        }
        public static string Check(Blueprint b, Mount m, Mount moving = null)
        {
            var p = Catalog.Find(m.part);
            if (p == null) return "失效部件 " + m.part;
            var sockets = Sockets(m.socket == "CORE" ? m.part : b.Hull);
            var s = Array.Find(sockets, n => n.id == m.socket);
            if (s == null) return "失效节点 " + m.socket;
            if (s.kind != p.kind && !(p.kind == "Either" && (s.kind == "Main" || s.kind == "Aux"))) return "区域 / 接口类别不匹配";
            if (s.grade < p.grade) return "接口等级不足";
            if (m.offset.magnitude > .151f || m.yaw % 15 != 0 || (s.id == "CORE" && (m.offset != Vector3.zero || m.yaw != 0))) return "超出微调范围";
            var size = Size(p, m.yaw);
            if (size.x > s.limit.x + .001f || size.y > s.limit.y + .001f || size.z > s.limit.z + .001f) return "尺寸超限";
            if (p.mass > s.load) return "节点超承重";
            foreach (var other in b.mounts)
            {
                if (other == moving || other == m) continue;
                if (other.socket == m.socket) return "节点已占用";
                var op = Catalog.Find(other.part);
                var os = Array.Find(sockets, n => n.id == other.socket);
                if (op == null || os == null) continue;
                if ((p.wide && s.neighbor == os.id) || (op.wide && os.neighbor == s.id)) return "相邻节点已占用";
                if (Proxy(s, m, p).Intersects(Proxy(os, other, op))) return "代理体碰撞";
            }
            return "";
        }
        public static ShipStats Stats(Blueprint b)
        {
            var v = new ShipStats(); var nodes = Sockets(b.Hull); Vector3 moment = Vector3.zero;
            foreach (var m in b.mounts)
            {
                var p = Catalog.Find(m.part); var s = Array.Find(nodes, n => n.id == m.socket);
                if (p == null || s == null) continue;
                v.hp += p.hp; v.mass += p.mass; v.energy += p.energy; v.regen += p.regen; v.draw += p.draw;
                v.atk += p.damage * p.rate * p.pellets; v.def += p.defense; v.thrust += p.thrust; v.cargo += p.cargo;
                v.capacity += p.capacity; v.power += p.power; v.magnet += p.magnet;
                if (m.socket == "WEAPON") v.main = p.range;
                if (m.socket == "AUX") v.aux = p.range;
                moment += Origin(s, m) * p.mass;
            }
            float mass = Mathf.Max(1, v.mass);
            v.speed = 6 + 120 * v.thrust / mass;
            v.center = moment / mass;
            v.turn = Mathf.Clamp(230 - .22f * mass - 45 * v.center.magnitude, 55, 210);
            v.def = Mathf.Min(.65f, v.def);
            return v;
        }
        public static List<string> Problems(Blueprint b, Profile profile)
        {
            var problems = new List<string>();
            foreach (var slot in new[] { "CORE", "COCKPIT", "ENGINE", "WEAPON" })
                if (b.At(slot) == null) problems.Add(slot + " 缺件");
            foreach (var m in b.mounts)
            {
                var reason = Check(b, m);
                if (reason != "") problems.Add(m.socket + " " + reason);
                var stock = profile.stock.Find(i => i.id == m.part);
                if (stock == null || !stock.unlocked) problems.Add(m.part + " 未解锁");
                if ((stock?.count ?? 0) < b.mounts.Count(x => x.part == m.part)) problems.Add(m.part + " 实物不足 / 重复占用");
            }
            var v = Stats(b);
            if (v.mass > v.capacity) problems.Add($"超重 {v.mass - v.capacity} MU");
            if (v.draw > v.power) problems.Add($"超能耗 {v.draw - v.power} EU/s");
            return problems.Distinct().ToList();
        }
    }
    public class ShipStats
    {
        public float hp, atk, def, speed, turn, energy, regen, main, aux, mass, thrust, draw, magnet;
        public int cargo, capacity, power;
        public Vector3 center;
        public string Role => hp >= 300 ? "防御" : magnet > 0 ? "探索" : "机动";
        public override string ToString() => $"{Role}型   HP {hp}   ATK {atk:0.#}\nDEF {def * 100:0}%   CARGO {cargo}\nSPD {speed:0.0} m/s   TURN {turn:0}°/s\nENERGY {energy}   REGEN {regen}/s\nRANGE 主 {main} / 副 {aux} m\nWEIGHT {mass}/{capacity} MU\n供能 {draw}/{power} EU/s";
    }
}
