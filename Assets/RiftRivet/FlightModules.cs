using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace RiftRivet
{
    public partial class Expedition
    {
        static readonly Color[] RegionColors={ new Color(.026f,.05f,.08f),new Color(.10f,.07f,.05f),new Color(.045f,.06f,.15f),new Color(.11f,.04f,.11f),new Color(.045f,.025f,.085f) };
        int tier,streak;
        string pendingEvent;
        Vector3 pendingEventPosition;
        bool dashDeflect;
        void DetectEvent()
        {
            if(pendingEvent==null || EventPart!=null || Vector3.Distance(Player.transform.position,pendingEventPosition)>24*Stats.eventRange)return;
            EventPart=pendingEvent;pendingEvent=null;
        }
        Wormhole region;
        System.Random random;
        Foe previous;
        GameObject extraGate,decoy,field,shieldRing;
        bool charged;
        string prizeId;
        float phase,phaseCooldown,shield,shieldCooldown,repair,reactive,deflect,decoyTime,decoyCooldown,scanTime,scanCooldown,pullTime,wingLeft,wingRight;
        readonly List<GameObject> rocks=new List<GameObject>();
        class Seeker { public GameObject model; public Foe target; public float life, next; public bool drone; public Part part; }
        readonly List<Seeker> seekers=new List<Seeker>();
        bool Has(string id)=>LaunchShip.mounts.Any(m=>m.part==id);
        float ChannelTime=>region.channel*Stats.extractTime;
        void SpawnResources()
        {
            for(int i=0;i<region.density;i++)
            {
                var pos=new Vector3(random.Next(-22,23),0,random.Next(-18,18));
                rocks.Add(FlightArt.OreNode(transform,pos,i));
            }
        }
        void Scan()
        {
            if(scanCooldown>0)return;
            scanTime=4;scanCooldown=Has("33")?14:18;
            int count=0;
            foreach(var rock in rocks)
                if(Vector3.Distance(rock.transform.position,Player.transform.position)<=Stats.scan+6*Effects.Levels[7])
                {DeckView.Tint(rock,DeckView.Gold);count++;Beam(Player.transform.position,rock.transform.position,DeckView.Cyan,.06f);}
            if(Stats.synergy[1] || Has("33"))
            {
                float radius=Stats.scan+6*Effects.Levels[7];var center=Player.transform.position;
                for(int i=0;i<32;i++)
                {
                    float a=i*Mathf.PI/16,b=(i+1)*Mathf.PI/16;
                    Beam(center+radius*new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),center+radius*new Vector3(Mathf.Cos(b),0,Mathf.Sin(b)),DeckView.Cyan,.1f);
                }
            }
            status=$"扫描发现 {count} 处矿脉";
        }
        void OpenExtraGate()
        {
            if(extraGate)return;
            var p=Player.transform.position+Player.transform.right*3;
            if(Vector3.Distance(p,Gate)<8)p=Gate+Vector3.right*10;
            extraGate=FlightArt.Beacon(transform,p,true);
        }
        void AwardPrize()
        {
            int rarity=new[]{0,2,2,3,4}[tier];
            var pool=Catalog.Data.parts.Where(p=>p.rarity==rarity).ToArray();
            prizeId=pool[random.Next(pool.Length)].id;
        }
        void ClearField()
        {
            foreach(var rock in rocks)Destroy(rock);rocks.Clear();
            if(extraGate)Destroy(extraGate);extraGate=null;
            foreach(var s in seekers)Destroy(s.model);seekers.Clear();
            if(field)Destroy(field);field=null;
        }
        void Dash()
        {
            if(!Has("16")||phaseCooldown>0)return;
            phase=.65f;phaseCooldown=18;
            if(Stats.synergy[7]&&deflect<=0)
            {
                deflect=20;phase=1;dashDeflect=true;
                var at=Player.transform.position;var tail=at-Player.transform.forward*3;
                Beam(at+Player.transform.right*.7f,tail+Player.transform.right*.7f,new Color(.58f,.35f,1),.2f);
                Beam(at-Player.transform.right*.7f,tail-Player.transform.right*.7f,new Color(.58f,.35f,1),.2f);
            }
            DeckView.Tint(Player,new Color(.66f,.32f,1));status="相位冲刺";
        }
        void Deploy()
        {
            if(Has("29")&&shieldCooldown<=0){shield=60;shieldCooldown=12;if(!shieldRing)shieldRing=DeckView.Marker(Player.transform,"ShieldField",PrimitiveType.Cylinder,Vector3.down*.2f,new Vector3(3.6f,.04f,4.2f),new Color(.07f,.45f,.58f));status="护盾展开 · 60";}
            if(Has("39")&&decoyCooldown<=0)
            {
                decoy=DeckView.Marker(transform,"Decoy",PrimitiveType.Sphere,Player.transform.position+Player.transform.right*4,Vector3.one,DeckView.Gold);
                decoyTime=5;decoyCooldown=25;
            }
        }
        void Incoming(Foe f,float damage)
        {
            bool front=Vector3.Dot(Player.transform.forward,(f.model.transform.position-Player.transform.position).normalized)>.5f;
            if(front && Has("28"))damage*=.92f;
            if(front && Stats.synergy[2])damage*=.95f;
            if(f.kind==3 && Has("30"))damage*=.9f;
            if(f.kind==0 && Has("32") && (deflect<=0 || phase>0&&dashDeflect)){deflect=20;dashDeflect=false;return;}
            if(phase>0)damage*=.9f;
            if(Has("31")&&reactive<=0&&Vector3.Distance(Player.transform.position,f.model.transform.position)<7)
            {
                reactive=15;
                foreach(var near in foes.Where(e=>Vector3.Distance(Player.transform.position,e.model.transform.position)<7).ToArray()) Damage(near,12);
            }
            float absorbed=Mathf.Min(shield,damage);shield-=absorbed;
            if(shield<=0 && shieldRing)Destroy(shieldRing);
            Hit(damage-absorbed);
        }
        void Damage(Foe foe,float damage)
        {
            if(!foes.Contains(foe))return;
            foe.hp-=damage*(foe.Weak?2:1);if(foe.hp<=0)Defeat(foe);
        }
        float Power(Part part)=>part.damage*Stats.weaponDamage*(1+.2f*Effects.Levels[0]);
        void Impact(Part part,Foe hit)
        {
            var at=hit.model.transform.position;
            float damage=Power(part);
            if(part.id=="17"){streak=previous==hit?Math.Min(3,streak+1):0;previous=hit;damage*=1+.05f*streak;}
            if(part.id=="24")hit.slow=3;
            if(part.id=="21")
            {
                var next=foes.Where(f=>f!=hit&&Vector3.Distance(at,f.model.transform.position)<=9).OrderBy(f=>(f.model.transform.position-at).sqrMagnitude).FirstOrDefault();
                if(next!=null){Beam(at,next.model.transform.position,Color.magenta,.16f);Damage(next,damage*.5f);}
            }
            if(part.id=="23")foreach(var near in foes.Where(f=>f!=hit&&Vector3.Distance(at,f.model.transform.position)<=4).ToArray())
            {Beam(at,near.model.transform.position,DeckView.Gold,.24f);Damage(near,damage);}
            if(part.id=="26")
            {
                velocity-=Player.transform.forward*(Stats.synergy[6]?1:3);
                if(field)Destroy(field);
                field=DeckView.Marker(transform,"GravityField",PrimitiveType.Cylinder,at,new Vector3(5,.1f,5),new Color(.49f,.21f,.69f));pullTime=2;
            }
            if(hit.Weak)status="弱点击中 ×2";
            Damage(hit,damage);
        }
        bool SpecialFire(Part part,Vector3 origin,Vector3 dir)
        {
            if(part.id=="19")
            {
                Beam(origin,origin+dir*part.range,Color.red,.15f);
                foreach(var foe in foes.ToArray())
                {
                    var d=foe.model.transform.position-origin;float along=Vector3.Dot(d,dir);
                    if(along>=0&&along<=part.range&&(d-dir*along).magnitude<1.6f)Impact(part,foe);
                }
                velocity-=dir*(Stats.synergy[6]?1:3);return true;
            }
            if(part.id=="20"||part.id=="25")
            {
                var targets=foes.Where(f=>Vector3.Distance(f.model.transform.position,origin)<=part.range).OrderBy(f=>(f.model.transform.position-origin).sqrMagnitude).Take(2).ToArray();
                bool drone=part.id=="25";
                for(int i=0;i<(drone?3:targets.Length);i++)
                {
                    var sz=drone?new Vector3(.6f,.2f,.7f):new Vector3(.18f,.18f,.65f);
                    seekers.Add(new Seeker{model=DeckView.Marker(transform,drone?"AttackDrone":"Missile",PrimitiveType.Capsule,origin,sz,drone?DeckView.Gold:DeckView.Cyan),
                        drone=drone,life=drone?(Stats.synergy[5]?7:6):5,target=targets.Length==0?null:targets[i%targets.Length],part=part});
                }
                return true;
            }
            foreach(var rock in rocks.ToArray())
            {
                var d=rock.transform.position-origin;float along=Vector3.Dot(d,dir);
                if(along<0||along>part.range||(d-dir*along).magnitude>1.5f)continue;
                var obstacle=foes.Any(f=>{var v=f.model.transform.position-origin;float t=Vector3.Dot(v,dir);return t>0&&t<along&&(v-dir*t).magnitude<1.5f;});
                if(obstacle)continue;
                Beam(origin,rock.transform.position,Color.green,.14f);
                float health=rock.transform.localScale.x-(part.id=="22"?1.4f:.4f);
                if(health>.25f)rock.transform.localScale=new Vector3(health,1,1.5f);
                else{drops.Add(new Drop{model=DeckView.Marker(transform,"OreDrop",PrimitiveType.Cube,rock.transform.position,Vector3.one*.6f,DeckView.Gold),ore=3+tier+Effects.Levels[6]});rocks.Remove(rock);Destroy(rock);}
                return true;
            }
            return false;
        }
        void ModuleTick(float dt)
        {
            DetectEvent();
            phaseCooldown-=dt;shieldCooldown-=dt;reactive-=dt;deflect-=dt;decoyCooldown-=dt;scanCooldown-=dt;wingLeft-=dt;wingRight-=dt;
            if(phase>0){Player.transform.position+=Player.transform.forward*18*dt;phase-=dt;if(phase<=0){dashDeflect=false;foreach(var renderer in Player.GetComponentsInChildren<Renderer>())renderer.SetPropertyBlock(null);}}
            if(decoy&&(decoyTime-=dt)<=0)Destroy(decoy);
            if(scanTime>0&&(scanTime-=dt)<=0)foreach(var rock in rocks)DeckView.Tint(rock,new Color(.38f,.32f,.22f));
            if(Has("34")&&(repair+=dt)>=30){repair-=30;HP=Mathf.Min(Stats.hp,HP+(Stats.synergy[5]?30:25));var service=DeckView.Marker(transform,"RepairDrone",PrimitiveType.Sphere,Player.transform.position+Vector3.up*.9f,new Vector3(.38f,.26f,.38f),DeckView.Cyan);
                shots.Add(new Shot{model=service,life=1.5f});status="维修蜂巢完成修复";}
            if(field)
            {
                foreach(var foe in foes.Where(f=>f.kind!=3&&Vector3.Distance(f.model.transform.position,field.transform.position)<6))
                    foe.model.transform.position=Vector3.MoveTowards(foe.model.transform.position,field.transform.position,dt*4);
                if((pullTime-=dt)<=0)Destroy(field);
            }
            for(int i=seekers.Count-1;i>=0;i--)
            {
                var s=seekers[i];s.life-=dt;s.next-=dt;
                if(s.drone)
                {
                    float angle=s.life*2+i*2;s.model.transform.position=Player.transform.position+new Vector3(Mathf.Cos(angle),.6f,Mathf.Sin(angle))*2;
                    var foe=foes.FirstOrDefault(f=>Vector3.Distance(s.model.transform.position,f.model.transform.position)<=s.part.range);
                    if(foe!=null&&s.next<=0){s.next=2;Beam(s.model.transform.position,foe.model.transform.position,DeckView.Gold,.08f);Damage(foe,Power(s.part));}
                }
                else if(!foes.Contains(s.target))s.life=0;
                else{
                    var dest=s.target.model.transform.position;s.model.transform.LookAt(dest);s.model.transform.position=Vector3.MoveTowards(s.model.transform.position,dest,dt*28);
                    if(Vector3.Distance(s.model.transform.position,dest)<.4f){Damage(s.target,Power(s.part));s.life=0;}
                }
                if(s.life<=0){Destroy(s.model);seekers.RemoveAt(i);}
            }
        }
    }
}
