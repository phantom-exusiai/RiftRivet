using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiftRivet
{
    [Serializable]
    public class Part
    {
        public string id, name, kind, model, category, icon, thumbnail, effect;
        public int rarity;
        public bool starter;
        public Vector3 size;
        public int grade, pellets, cargo, capacity, power;
        public float mass, draw, hp, energy, regen, thrust, range, rate, damage, defense, magnet;
        public bool wide;
        [NonSerialized] Texture2D iconTexture, previewTexture;
        public Texture2D Icon => iconTexture ? iconTexture : iconTexture = Resources.Load<Texture2D>(icon);
        public Texture2D PreviewImage => previewTexture ? previewTexture : previewTexture = Resources.Load<Texture2D>(thumbnail);
    }
    [Serializable]
    public class Catalog
    {
        public Part[] parts;
        static Catalog instance;
        public static Catalog Data => instance ??= JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("PartsCatalog").text);
        public static void Reload() => instance = null;
        Dictionary<string, Part> byId;
        public static Part Find(string id)
        {
            if (id == null) return null;
            var catalog = Data;
            catalog.byId ??= catalog.parts.ToDictionary(p => p.id);
            return catalog.byId.TryGetValue(id, out var part) ? part : null;
        }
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
        public Mount At(string socket)
        {
            foreach (var mount in mounts) if (mount.socket == socket) return mount;
            return null;
        }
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
            var frame = Catalog.Find(hull);
            float deck = (frame?.size.y ?? .7f) / 2;
            float side = (frame?.size.x ?? 1) / 2 + .42f;
            float stern = -(frame?.size.z ?? 2.2f) / 2 - .77f;
            bool light = hull == "05";
            var nodes = new List<Socket> {
                new Socket("CORE","Hull",Vector3.zero,new Vector3(2.6f,1.85f,3.25f),200,3),
                new Socket("COCKPIT","Cockpit",new Vector3(0,deck,.56f), light ? Vector3.one : new Vector3(1.25f,1.15f,1.35f),light ? 60 : 85,light ? 1 : 2),
                new Socket("ENGINE","Engine",new Vector3(0,-.18f,stern),new Vector3(1.4f,1.2f,1.5f),130,2),
                new Socket("WEAPON","Main",new Vector3(-side,deck,.8f),new Vector3(1.2f,1,1.55f),light ? 110 : 125,light ? 2 : 3),
                new Socket("AUX","Aux",new Vector3(side,deck,.8f),new Vector3(1,1,1.2f),82,light ? 1 : 2),
                new Socket("ARMOR_L","Armor",new Vector3(-side,deck,-.45f),new Vector3(1.4f,.6f,1.5f),80,2,"UTILITY"),
                new Socket("ARMOR_R","Armor",new Vector3(side,deck,-.45f),new Vector3(1.4f,.6f,1.5f),80,2),
                new Socket("UTILITY","Utility",new Vector3(0,deck,-.58f),new Vector3(1,1,1.3f),85,2)
            };
            void Add(string id, string kind, float x, float y, float z) =>
                nodes.Add(new Socket(id,kind,new Vector3(x,y,z),new Vector3(1.4f,1.2f,1.55f),130,2));
            Add("ENGINE_L","Engine",-side,-.18f,stern);
            Add("ENGINE_R","Engine",side,-.18f,stern);
            Add("ARMOR_FRONT","Armor",0,deck,(frame?.size.z ?? 2.2f)/2 + .7f);
            Add("POWER","Power",0,-deck-1,0);
            Add("CARGO","Cargo",side,-deck-.9f,-1);
            Add("UTILITY_LOW","Utility",0,-deck-.85f,1.25f);
            foreach (var corner in new[] {"FL","FR","RL","RR"})
                Add("THRUSTER_"+corner,"Thruster",corner[1]=='L' ? -side-.65f : side+.65f,0,corner[0]=='F' ? 1.4f : -1.4f);
            if (hull == "08") { Add("WING_L","Main",-side-1.1f,deck,0); Add("WING_R","Main",side+1.1f,deck,0); }
            return nodes.ToArray();
        }
        public static IEnumerable<string> Occupied(Mount m)
        {
            yield return m.socket;
            if (m.part == "12") yield return "ENGINE_R";
            if (m.part == "15") foreach (string corner in new[] {"FR","RL","RR"}) yield return "THRUSTER_"+corner;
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
        public static bool IsStart(Part p,Socket s)=>(p.id!="12"||s.id=="ENGINE_L")&&(p.id!="15"||s.id=="THRUSTER_FL");
        public static bool Matches(Part p,Socket s)=>s.kind==p.kind || p.id=="37"&&s.id=="UTILITY" || p.kind=="Either"&&(s.kind=="Main"||s.kind=="Aux");
        public static string Check(Blueprint b, Mount m, Mount moving = null, Mount replaced = null)
        {
            var p = Catalog.Find(m.part);
            if (p == null) return "失效部件 " + m.part;
            var sockets = Sockets(m.socket == "CORE" ? m.part : b.Hull);
            var s = Array.Find(sockets, n => n.id == m.socket);
            if (s == null) return "失效节点 " + m.socket;
            if (!IsStart(p,s)) return "多点部件需从左侧首节点安装";
            if (!Matches(p,s)) return "区域 / 接口类别不匹配";
            if (s.grade < p.grade) return "接口等级不足";
            if (m.offset.magnitude > .151f || m.yaw % 15 != 0 || (s.id == "CORE" && (m.offset != Vector3.zero || m.yaw != 0))) return "超出微调范围";
            var size = Size(p, m.yaw);
            if (size.x > s.limit.x + .001f || size.y > s.limit.y + .001f || size.z > s.limit.z + .001f) return "尺寸超限";
            if (p.mass > s.load) return "节点超承重";
            foreach (var other in b.mounts)
            {
                if (other == moving || other == replaced || other == m) continue;
                if (Occupied(other).Intersect(Occupied(m)).Any()) return "节点已占用";
                var op = Catalog.Find(other.part);
                var os = Array.Find(sockets, n => n.id == other.socket);
                if (op == null || os == null) continue;
                if ((p.wide && s.neighbor == os.id) || (op.wide && os.neighbor == s.id)) return "相邻节点已占用";
                if (Proxy(s, m, p).Intersects(Proxy(os, other, op))) return "代理体碰撞";
            }
            return "";
        }
        public static ShipStats Stats(Blueprint b, Profile profile = null)
        {
            var v = new ShipStats(); var nodes = Sockets(b.Hull); Vector3 moment = Vector3.zero;
            foreach (var m in b.mounts)
            {
                var p = Catalog.Find(m.part); var s = Array.Find(nodes, n => n.id == m.socket);
                if (p == null || (s == null && !m.socket.StartsWith("BAY"))) continue;
                v.hp += p.hp; v.mass += p.mass; v.energy += p.energy; v.regen += p.regen; v.draw += p.draw;
                v.atk += p.damage * p.rate * p.pellets; v.def += p.defense; v.thrust += p.thrust; v.cargo += p.cargo;
                v.capacity += p.capacity; v.power += p.power; v.magnet += p.magnet;
                if (m.socket == "WEAPON") v.main = p.range;
                if (m.socket == "AUX") v.aux = p.range;
                moment += (s == null ? CommanderFleet.Position(m.socket) : Origin(s, m)) * p.mass;
            }
            float mass = Mathf.Max(1, v.mass);
            v.speed = 6 + 120 * v.thrust / mass;
            v.center = moment / mass;
            v.turn = Mathf.Clamp(230 - .22f * mass - 45 * v.center.magnitude, 55, 210);
            v.def = Mathf.Min(.65f, v.def);
            bool Has(string id) => b.mounts.Any(m => m.part == id);
            var left = b.At("ENGINE_L");
            v.synergy = new[] { left != null && left.part == b.At("ENGINE_R")?.part,
                Has("01") && Has("05") && Has("11"), Has("02") && Has("07") && b.mounts.Count(m => Catalog.Find(m.part)?.kind == "Armor") >= 2,
                (Has("21") || Has("26")) && Has("35"), Has("33") && Has("38") && Has("37"),
                Has("25") && Has("34"), Has("07") && (Has("19") || Has("26")), Has("16") && Has("32") };
            v.scan = (18 + (Has("33") ? 25 : 0)) * (Has("01") ? 1.1f : 1) * (Has("09") ? 1.08f : 1) *
                (v.synergy[1] ? 1.1f : 1) * (v.synergy[4] ? 1.15f : 1);
            v.sight = Has("01") ? 1.08f : 1;
            v.eventRange = Has("04") ? 1.15f : 1;
            v.acceleration = (Has("12") ? 1.1f : 1) * (v.synergy[0] ? 1.08f : 1);
            v.turn *= (Has("02") ? .96f : 1) * (Has("14") ? 1.12f : 1) * (Has("15") ? 1.08f : 1) * (v.synergy[0] ? 1.05f : 1);
            v.speed *= (Has("07") ? .95f : Has("10") ? .92f : 1) * (Has("11") ? 1.08f : 1) *
                (v.synergy[1] ? 1.05f : 1) * (v.synergy[2] ? .97f : 1);
            if (Has("02")) v.hp *= 1.25f;
            if (Has("09")) v.cargo = Mathf.CeilToInt(v.cargo * 1.05f);
            if (v.synergy[4]) { v.cargo += 10; v.magnet += 5; }
            v.weaponPower = Has("36") ? .92f : 1;
            v.extractTime = Has("40") ? .85f : 1;
            if (profile != null)
            {
                var t = profile.tech;
                v.hp += 12 * t[0]; v.weaponDamage += .08f * t[1]; v.atk *= v.weaponDamage;
                v.speed *= 1 + .04f * t[2]; v.turn *= 1 + .04f * t[2];
                v.energy += 8 * t[3]; v.regen += t[3];
                v.scan += 3 * t[4]; v.extractTime *= 1 - .04f * t[4];
            }
            return v;
        }
        public static string SlotName(string id)=>id switch {
            "CORE"=>"船架基座","COCKPIT"=>"座舱接口","ENGINE"=>"主引擎座","WEAPON"=>"主武器槽","AUX"=>"副武器槽",
            "ENGINE_L"=>"左引擎座","ENGINE_R"=>"右引擎座","WING_L"=>"左翼武器槽","WING_R"=>"右翼武器槽",
            "ARMOR_L"=>"左舷装甲座","ARMOR_R"=>"右舷装甲座","ARMOR_FRONT"=>"舰艏装甲座","UTILITY"=>"背部设备槽",
            "UTILITY_LOW"=>"腹部设备槽","POWER"=>"供能接口","CARGO"=>"货舱接口","THRUSTER_FL"=>"左前喷口座",
            "THRUSTER_FR"=>"右前喷口座","THRUSTER_RL"=>"左后喷口座","THRUSTER_RR"=>"右后喷口座",_=>id};

        public static int FreeCopies(Blueprint ship, Profile profile, string id, Mount moving = null)
        {
            var stock = profile.stock.Find(s => s.id == id);
            if (stock == null || !stock.unlocked) return 0;
            return Math.Max(0, stock.count - ship.mounts.Count(m => m.part == id && m != moving));
        }

        static string Locations(IEnumerable<Mount> mounts) =>
            string.Join("、", mounts.Select(m => SlotName(m.socket)).Distinct());

        public static string StockError(Blueprint ship, Profile profile, string id, Mount moving)
        {
            if (FreeCopies(ship,profile,id,moving)>0) return "";
            var part = Catalog.Find(id);
            if (part == null) return "这个部件已失效，请拆下后换装。";
            var stock = profile.stock.Find(s => s.id == id);
            if (stock == null || !stock.unlocked) return $"{part.name}尚未解锁，请先推进虫洞探索。";
            if (stock.count == 0) return $"{part.name}尚无实物。去仓库制作 1 件后即可装配。";
            var fitted = ship.mounts.Where(m => m.part == id && m != moving);
            return $"{part.name}共拥有 {stock.count} 件，已装在{Locations(fitted)}。可移动已装部件，或去仓库再制作 1 件。";
        }

        public static List<string> Problems(Blueprint b, Profile profile)
        {
            var problems = new List<string>();
            foreach (var slot in new[] { "CORE", "COCKPIT", "ENGINE", "WEAPON" })
                if (b.At(slot) == null && !(slot == "ENGINE" && b.At("ENGINE_L") != null)) problems.Add(slot + " 缺件");
            foreach (var m in b.mounts)
            {
                var reason = Check(b, m);
                if (reason != "") problems.Add(m.socket + " " + reason);
            }
            foreach (var group in b.mounts.GroupBy(m => m.part))
            {
                var part = Catalog.Find(group.Key);
                if (part == null) continue;
                var stock = profile.stock.Find(i => i.id == part.id);
                string positions = Locations(group);
                if (stock == null || !stock.unlocked)
                    problems.Add($"{part.name}（{positions}）尚未解锁，可换装已解锁部件。");
                else if (stock.count < group.Count())
                    problems.Add($"{part.name}（{positions}）需要 {group.Count()} 件，拥有 {stock.count} 件。请制作或替换缺少的 {group.Count()-stock.count} 件。");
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
        public bool[] synergy;
        public static readonly string[] Groups = { "双引擎对称推进", "轻型侦察", "重装堡垒", "能量武器", "拾荒专家", "无人机支援", "重炮稳定", "相位机动" };
        public float scan, sight, eventRange, acceleration, weaponPower, extractTime, weaponDamage = 1;
        public string Role => hp >= 300 ? "防御" : magnet > 0 ? "探索" : "机动";
        public override string ToString() => $"{Role}型   HP {hp}   ATK {atk:0.#}\nDEF {def * 100:0}%   CARGO {cargo}\nSPD {speed:0.0} m/s   TURN {turn:0}°/s\nENERGY {energy}   REGEN {regen}/s\nRANGE 主 {main} / 副 {aux} m\nWEIGHT {mass}/{capacity} MU\n供能 {draw}/{power} EU/s\n扫描 {scan:0.#} m · {string.Join("、", Groups.Where((g,i) => synergy[i]))}";
    }
}
