using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RiftRivet
{
    public sealed class CommanderBattle
    {
        public enum Phase { Fighting, Upgrade, Clear, Home, Lost }
        public Phase phase;
        public int tier, wave, kills, coins, seed, target;
        public float hp, energy, extraction, pulse, hit, shot, recovery;
        public bool extracting, interrupted;
        public Encounter firedAt;
        public float waveTime;
        public bool Incoming => Target!=null && Target.distance>44;
        int waiting, deployed;
        float nextArrival;
        public int Remaining => enemies.Count+waiting;
        static readonly Vector2[] Lanes={new(0,.086f),new(-.249f,.008f),new(.25f,.047f),new(-.123f,-.086f),new(.134f,-.082f)};
        public bool Shielded => shield>0;
        public readonly List<string> firingParts=new();
        readonly List<float> cooldowns=new();
        public ShipStats stats { get; private set; }
        public readonly List<Encounter> enemies = new();
        public readonly List<string> choices = new();
        public readonly Dictionary<string,int> stacks = new();
        public readonly Blueprint ship;
        public readonly Profile profile;
        public readonly string runId = Guid.NewGuid().ToString("N");
        public int Total => Encounter.Waves[tier];
        public Encounter Target => enemies.Count == 0 ? null : enemies[target];
        public float Duration => (3 + tier * .3f) * stats.extractTime;
        public bool Ended => phase == Phase.Home || phase == Phase.Lost;
        readonly System.Random rng;
        readonly Blueprint initial;
        public event Action<int,Part,Encounter> Shot;
        float shield, income, mobility, power, recharge;
        public int Beams { get; private set; }
        public CommanderBattle(Profile p, int tier, int seed)
        {
            profile = p;
            initial = p.flagship;
            ship = initial.Copy();
            this.seed = seed;
            this.tier = tier;
            rng = new System.Random(seed);
            stats = CommanderFleet.Measure(ship,p);
            hp = stats.hp;
            energy = stats.energy;
            Recalculate();
            NextWave();
        }
        void Recalculate()
        {
            shield = income = mobility = power = recharge = 0;
            Beams = 1;
            firingParts.Clear();
            cooldowns.Clear();
            foreach (var m in ship.mounts)
            {
                var part = Catalog.Find(m.part);
                int level = CommanderFleet.Level(profile,m.part);
                stacks.TryGetValue(m.part,out int n);
                float boost = n * (.1f + .1f * level);
                if (part.damage > 0)
                {
                    bool twin = part.id == "22" && level == 3 && n > 0;
                    if (twin) Beams = 2;
                    firingParts.Add(part.id);
                    cooldowns.Add(0);
                    power += part.damage * part.rate * part.pellets * (1 + boost) * (twin ? 2 : 1);
                }
                else if (part.kind == "Engine") mobility += boost;
                else if (part.kind == "Cargo") income += boost;
                else if (part.kind == "Power") recharge += boost;
                else shield += boost + (part.id == "29" ? .32f : 0);
            }
            power *= stats.weaponDamage;
        }
        void NextWave()
        {
            wave++;
            waveTime=0;
            firedAt=null;
            shot=0;
            Abort();
            waiting=Encounter.Count(tier,wave);
            deployed=0;
            phase = Phase.Fighting;
            target = 0;
            hp = Mathf.Min(stats.hp,hp + stats.hp * .1f);
            Deploy();
        }

        void Deploy()
        {
            // Assign only a vacant lane. Reinforcements remain outside targeting and pulse range.
            int taken=0;
            foreach(var enemy in enemies) taken|=1<<enemy.slot;
            int slot=0;
            while(slot<Lanes.Length && (taken & (1<<slot))!=0) slot++;
            if(slot==Lanes.Length) return;
            bool boss=wave==Total && waiting==1;
            bool elite=!boss && deployed%5==2 && (wave>1 || tier>0);
            int rank=boss?9:Mathf.Min(9,rng.Next(2+tier)+(wave-1)*5/Total);
            var weapon=elite?Encounter.Arsenal.Arc:(Encounter.Arsenal)((deployed+wave-1+tier)%3);
            var lane=Lanes[slot];
            enemies.Add(new Encounter(rng.Next(10),rank,tier,boss,Mathf.Atan(lane.x)*Mathf.Rad2Deg,slot,lane.y,weapon));
            waiting--;
            deployed++;
            nextArrival=waveTime+(deployed<3?.96f:1.35f);
        }
        public int Limit(string id) => 1 + CommanderFleet.Level(profile,id);
        void Draft()
        {
            choices.Clear();
            var pool = ship.mounts.Select(m=>m.part).Distinct()
                .Where(id=>!stacks.TryGetValue(id,out var n) || n < Limit(id)).ToList();
            while (choices.Count < 3 && pool.Count > 0)
            {
                int index = rng.Next(pool.Count);
                choices.Add(pool[index]);
                pool.RemoveAt(index);
            }
            // Once equipment is capped, offer immediate supplies, never a phantom module.
            foreach (string supply in new[] { "repair","charge","gold" })
                if (choices.Count < 3) choices.Add(supply);
            phase = Phase.Upgrade;
        }
        public void Choose(int index)
        {
            if (phase != Phase.Upgrade || index < 0 || index >= choices.Count) return;
            string id = choices[index];
            if (id == "repair") hp = Mathf.Min(stats.hp, hp + stats.hp * .3f);
            else if (id == "charge") energy = stats.energy;
            else if (id == "gold") coins += 5 * (tier+1);
            else
            {
                stacks.TryGetValue(id,out var n);
                stacks[id] = n + 1;
                Recalculate();
            }
            choices.Clear();
            NextWave();
        }
        void DestroyEnemy(int index)
        {
            enemies.RemoveAt(index);
            if (target > index || target >= enemies.Count) target = Mathf.Max(0,target - 1);
            kills++;
            if (enemies.Count != 0) return;
            if(waiting>0) { Deploy(); return; }
            coins += Mathf.RoundToInt(Encounter.Bounty(tier,wave) * (1 + income));
            if (wave == Total) phase = Phase.Clear;
            else { Abort(); Draft(); }
        }
        public void Discharge()
        {
            if (Incoming || phase != Phase.Fighting || energy < 35 || recovery > 0) return;
            energy -= 35;
            pulse = .5f;
            recovery = 3;
            for (int i=enemies.Count-1;i>=0;i--)
            {
                var e = enemies[i];
                e.hp -= 10 + power * .18f;
                e.flash = .15f;
                if (e.hp <= 0) DestroyEnemy(i);
            }
        }
        public void Abort()
        {
            extracting = false;
            extraction = 0;
        }
        public void ToggleExit()
        {
            if (phase != Phase.Fighting && phase != Phase.Clear) return;
            if (extracting) Abort();
            else { extracting = true; interrupted = false; }
        }
        public void Tick(float dt,bool fire)
        {
            if (phase != Phase.Fighting && phase != Phase.Clear) return;
            waveTime+=dt;
            if(waiting>0 && waveTime>=nextArrival && enemies.Count<Lanes.Length) Deploy();
            hit -= dt; pulse -= dt; shot -= dt; recovery -= dt;
            energy = Mathf.Min(stats.energy,energy + stats.regen * dt * (1 + recharge));
            foreach (var e in enemies)
            {
                e.flash -= dt;
                e.beam -= dt;
                float aggression = e.boss && e.hp < e.maxHp * .5f ? 1.5f : 1;
                e.clock -= dt * aggression / (1 + mobility * .5f);
                e.Advance(dt);
                if (e.clock <= 0)
                {
                    if(e.rounds==0) e.rounds=e.Salvo;
                    e.shots++;
                    hit=e.beam=.18f;
                    hp=Mathf.Max(0,hp-e.damage/e.Salvo*(1-stats.def)/(1+shield));
                    e.rounds--;
                    e.clock=e.rounds==0?e.period:e.weapon==Encounter.Arsenal.Burst?.16f:.36f;
                    if (extracting) { interrupted = true; Abort(); }
                    if (hp <= 0) { Finish(false); return; }
                }
            }
            if (extracting)
            {
                extraction += dt;
                if (extraction >= Duration) Finish(true);
                return;
            }
            for(int i=0;i<cooldowns.Count;i++) cooldowns[i]=Mathf.Max(0,cooldowns[i]-dt);
            if (!fire || Incoming || Target==null) return;
            // Each actual mount fires at its own cadence. A lethal hit still targets
            // the destroyed ship for its final tracer, never the next living contact.
            var victim=Target;
            for(int i=0;i<firingParts.Count;i++)
            {
                if(cooldowns[i]>0) continue;
                var part=Catalog.Find(firingParts[i]);
                cooldowns[i]=1/Mathf.Max(.01f,part.rate);
                stacks.TryGetValue(part.id,out int n);
                float bonus=1+n*.1f*(1+CommanderFleet.Level(profile,part.id));
                float damage=part.damage*part.pellets*stats.weaponDamage*bonus*(part.id=="22"?Beams:1);
                victim.hp-=damage*(victim.Weak?2:1);
                victim.flash=.12f;
                shot=.14f;
                firedAt=victim;
                Shot?.Invoke(i,part,victim);
                if(victim.hp>0) continue;
                DestroyEnemy(target);
                break;
            }
        }
        void Finish(bool success)
        {
            phase = success ? Phase.Home : Phase.Lost;
            stacks.Clear();
            choices.Clear();
            stats=CommanderFleet.Measure(ship,profile);
            Recalculate();
            Abort();
        }
        public Receipt Settle(ProfileStore store)
        {
            if (!Ended) throw new InvalidOperationException("Combat is active");
            var r = Receipt.Freeze(runId,phase == Phase.Home,seed,coins,0,kills,wave,initial);
            r.tier = tier;
            if (r.success && kills > 0)
            {
                r.prizeCount = 1 + tier;
                r.prizeId = new System.Random(seed ^ kills).Next(1,41).ToString("D2");
            }
            return store.Commit(r);
        }
    }
}
