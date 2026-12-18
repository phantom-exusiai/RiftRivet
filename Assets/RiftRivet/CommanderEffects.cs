using System.Collections.Generic;
using UnityEngine;

namespace RiftRivet
{
    public sealed partial class CommanderBridge
    {
        sealed class Trail
        {
            public LineRenderer line;
            public float left, duration;
            public Vector3 start,end;
            public bool traveling;
        }
        readonly List<Trail> effects=new();
        MaterialPropertyBlock trailTint;
        readonly Vector3[] dust=new Vector3[80];
        ParticleSystem motes;
        Material moteMaterial;
        readonly ParticleSystem.Particle[] particles=new ParticleSystem.Particle[80];
        Vector3 lastPosition;

        void Streak(Vector3 a,Vector3 b,float width,Color tint,float time,bool traveling=false)
        {
            Trail trail=null;
            foreach(var effect in effects) if(effect.left<=0) { trail=effect; break; }
            if(trail==null)
            {
                if(effects.Count>=80) return;
                var line=Root("FlightStreak",cosmos).gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial=Resources.Load<Material>("FlightUnlit");
                line.useWorldSpace=false;
                line.positionCount=2;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                trail=new Trail{line=line};
                effects.Add(trail);
            }
            trailTint ??= new MaterialPropertyBlock();
            trailTint.SetColor("_BaseColor",tint);
            trail.line.SetPropertyBlock(trailTint);
            trail.start=a;
            trail.end=b;
            trail.line.enabled=true;
            trail.line.startWidth=width;
            trail.line.endWidth=width*1.6f;
            trail.left=trail.duration=time;
            trail.traveling=traveling;
        }
        void Bursts(Vector3 center,float radius,bool heavy,Color tint)
        {
            int count=heavy?16:8;
            for(int i=0;i<count;i++)
            {
                Vector3 ray=Quaternion.Euler(i*23,i*17,i*137.5f)*Vector3.right;
                Streak(center,center+ray*(radius*(.7f+.17f*(i%4))),radius*.048f,
                    i%3==0?Color.white:tint,.26f+.048f*(i%5),true);
            }
        }
        void EnemyFire(Encounter enemy,Vector3 a,Vector3 b)
        {
            float pan=enemy.Position.x/enemy.distance;
            var impact=enemy.Position.normalized*1.16f+Vector3.down*.24f;
            var start=enemy.shots%2==0?a:b;
            var amber=new Color(1,.48f,.12f);
            var red=new Color(1,.14f,.09f);
            switch(enemy.weapon)
            {
                case Encounter.Arsenal.Burst:
                    Streak(start,impact,.046f,amber,.14f,true);
                    break;
                case Encounter.Arsenal.Scatter:
                    for(int i=-2;i<=2;i++)
                        Streak(i<0?a:b,impact+new Vector3(.12f*i,.048f*(i%2),0),.034f,amber,.18f,true);
                    break;
                case Encounter.Arsenal.Arc:
                    var last=start;
                    for(int i=1;i<=8;i++)
                    {
                        var next=Vector3.Lerp(start,impact,i/8f);
                        if(i<8) next+=new Vector3(.25f*Mathf.Sin(i*7),i%2==0?.18f:-.18f,0);
                        Streak(last,next,.035f,new Color(.73f,.36f,1),.19f);
                        last=next;
                    }
                    break;
                default:
                    Streak(a,impact,.042f,red,.32f);
                    Streak(b,impact,.042f,red,.32f);
                    Streak(a,impact,.013f,Color.white,.25f);
                    Streak(b,impact,.013f,Color.white,.25f);
                    if(enemy.boss) Streak((a+b)*.5f,impact,.115f,amber,.34f,true);
                    break;
            }
            sound.Cue(enemy.Elite?"Arc":enemy.weapon==Encounter.Arsenal.Lance?"Laser":"Cannon",.24f,.09f,pan);
        }
        void FireEffect(int mount,Part gun,Encounter target)
        {
            float pan=target.Position.x/target.distance;
            sound.Cue(gun.id switch {"19" or "22" or "26"=>"Laser","21" or "24"=>"Arc",_=>"Cannon"},.30f,.115f,pan);
            sound.Cue("Fly",.18f,.17f,-pan);
            if(target.hp>0) sound.Cue("Impact",.17f,.16f,pan);
            else sound.Cue(target.boss?"Heavy":"Blast",.58f,.13f,pan);
            int shells=gun.id=="22"?battle.Beams:Mathf.Min(gun.pellets,5);
            Color tint=gun.id switch {
                "18" => BridgePanel.Gold, "19"=>Color.white, "20"=>new Color(1,.51f,.12f),
                "21"=>new Color(.67f,.41f,1), "22"=>new Color(1,.25f,.16f),
                "23"=>new Color(.27f,1,.54f), "24"=>new Color(.38f,.61f,1),
                "25"=>new Color(1,.93f,.3f), "26"=>new Color(1,.24f,.7f), _=>BridgePanel.Aqua };
            Vector3 contact=target.Position-target.Position.normalized*target.Size;
            for(int i=0;i<shells;i++)
            {
                float side=(mount+i)%2==0?-1:1;
                float offset=i-(shells-1)*.5f;
                var start=new Vector3(side*.36f,-.31f+.024f*(mount%4),1.16f);
                var end=contact+new Vector3(.32f*offset,.12f*(i%2),0);
                if(gun.id=="21")
                {
                    for(int j=1;j<=6;j++)
                    {
                        var next=Vector3.Lerp(start,end,1f/(7-j));
                        if(j!=6) next.y+=(j%2==0?.25f:-.25f);
                        Streak(start,next,.027f,tint,.16f);
                        start=next;
                    }
                }
                else if(gun.id=="19" || gun.id=="22" || gun.id=="26")
                {
                    Streak(start,end,gun.id=="26"?.036f:.015f,tint,.21f);
                    Streak(start,end,.005f,Color.white,.13f);
                }
                else Streak(start,end,gun.id=="17"?.027f:.048f,tint,.115f,true);
            }
            if(target.hp>0) Bursts(contact,.48f,false,tint);
        }
        void UpdateStreaks(float dt)
        {
            foreach(var trail in effects)
            {
                if(trail.left<=0) continue;
                float t=1-trail.left/trail.duration;
                if(chart==null || battle==null) trail.left=0;
                trail.line.SetPosition(0,Vector3.Lerp(trail.start,trail.end,trail.traveling?t:0));
                trail.line.SetPosition(1,Vector3.Lerp(trail.start,trail.end,trail.traveling?t+.24f:1));
                trail.left-=dt;
                if(trail.left<=0) trail.line.enabled=false;
            }
        }

        void SpaceDust()
        {
            if(!motes)
            {
                motes=Root("NavigationDust",cosmos).gameObject.AddComponent<ParticleSystem>();
                motes.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var emission=motes.emission;
                emission.enabled=false;
                var main=motes.main;
                main.simulationSpace=ParticleSystemSimulationSpace.Local;
                main.maxParticles=dust.Length;
                moteMaterial=new Material(Resources.Load<Shader>("FlightMote"));
                motes.GetComponent<ParticleSystemRenderer>().sharedMaterial=moteMaterial;
                var random=new System.Random(413);
                for(int i=0;i<dust.Length;i++)
                    dust[i]=new Vector3((float)random.NextDouble(),(float)random.NextDouble(),(float)random.NextDouble())*36;
            }
            if(chart==null) return;
            if(battle==null) lastPosition=chart.position;
            Quaternion view=chart.WorldToView;
            for(int i=0;i<dust.Length;i++)
            {
                var p=dust[i]-lastPosition;
                p=new Vector3(Mathf.Repeat(p.x,36)-18,Mathf.Repeat(p.y,36)-18,Mathf.Repeat(p.z,36)-18);
                particles[i].position=view*p;
                particles[i].startSize=.041f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,5,p.magnitude));
                particles[i].startColor=Color.white;
                particles[i].remainingLifetime=particles[i].startLifetime=2;
            }
            motes.SetParticles(particles,particles.Length);
        }
    }
}
