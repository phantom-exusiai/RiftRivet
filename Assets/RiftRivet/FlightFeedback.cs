using System.Collections.Generic;
using UnityEngine;

namespace RiftRivet
{
    public partial class Expedition
    {
        ParticleSystem embers,ions;
        static Material moteMaterial;
        readonly System.Random artRandom=new System.Random(57);
        EngineGlow[] jets;
        LineRenderer[] plumes;
        Collider[] hullBounds;
        float throttle,exhaustBudget;
        Vector3 cameraLead,cameraKick;
        readonly List<GunSlide> slides=new List<GunSlide>();
        sealed class GunSlide
        {
            public Transform mount;
            public Transform[] pieces;
            public Vector3[] rest;
            public float offset;
        }

        ParticleSystem ParticleBatch(string label,bool stretch)
        {
            var node=new GameObject(label);node.transform.SetParent(transform,false);
            var ps=node.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.playOnAwake=false;main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=stretch?192:128;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var emission=ps.emission;emission.enabled=false;
            var shape=ps.shape;shape.enabled=false;
            var size=ps.sizeOverLifetime;size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,.15f));
            var color=ps.colorOverLifetime;color.enabled=true;var fade=new Gradient();
            fade.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.85f,.35f),new GradientAlphaKey(0,1)});
            color.color=fade;
            var renderer=ps.GetComponent<ParticleSystemRenderer>();
            if(!moteMaterial)moteMaterial=new Material(Resources.Load<Shader>("FlightMote")){name="Flight motes"};
            renderer.sharedMaterial=moteMaterial;
            renderer.renderMode=stretch?ParticleSystemRenderMode.Stretch:ParticleSystemRenderMode.Billboard;
            renderer.lengthScale=1.3f;renderer.velocityScale=.075f;renderer.maxParticleSize=.12f;
            ps.useAutoRandomSeed=false;ps.randomSeed=stretch?37u:71u;
            return ps;
        }
        void BeginFeedback()
        {
            embers=ParticleBatch("ImpactSparks",true);ions=ParticleBatch("IonAfterglow",false);
            jets=Player.GetComponentsInChildren<EngineGlow>();
            hullBounds=Player.GetComponentsInChildren<BoxCollider>();
            plumes=new LineRenderer[jets.Length];
            for(int i=0;i<jets.Length;i++){
                jets[i].enabled=false;jets[i].SetLoad(0);
                var node=new GameObject("ExhaustCone");node.transform.SetParent(transform,false);
                var plume=node.AddComponent<LineRenderer>();plume.sharedMaterial=RibbonMaterial;
                plume.positionCount=3;plume.endWidth=.015f;plume.numCornerVertices=2;
                plume.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;plume.receiveShadows=false;
                plume.startColor=new Color(.39f,.91f,1,.95f);plume.endColor=new Color(.10f,.50f,.95f,0);
                plume.enabled=false;plumes[i]=plume;
            }
        }
        float Sample(float min,float max)=>Mathf.Lerp(min,max,(float)artRandom.NextDouble());
        void Emit(ParticleSystem batch,Vector3 at,Vector3 motion,Color color,float diameter,float life)
        {
            batch.Emit(new ParticleSystem.EmitParams{position=at,velocity=motion,startColor=color,startSize=diameter,startLifetime=life},1);
        }
        void Burst(Vector3 at,Vector3 normal,Color color,int count,float speed,float spread)
        {
            for(int i=0;i<count;i++){
                float a=Sample(0,Mathf.PI*2);
                var scatter=new Vector3(Mathf.Cos(a),Sample(.12f,.7f),Mathf.Sin(a));
                var direction=(normal+scatter*spread).normalized;
                Emit(embers,at,direction*speed*Sample(.5f,1.25f),color,Sample(.22f,.40f),Sample(.15f,.35f));
            }
        }
        void Blast(Vector3 at,float size)
        {
            Emit(ions,at+Vector3.up*.35f,Vector3.up*.4f,new Color(1,.63f,.18f),2.8f*size,.24f);
            Burst(at,Vector3.zero,new Color(1,.47f,.16f),15,8*size,1);
        }
        void MuzzleKick(Transform gun,string id)
        {
            if(id=="20"||id=="25")return; // Launch bays release independent vehicles.
            GunSlide slide=null;
            foreach(var entry in slides)if(entry.mount==gun){slide=entry;break;}
            if(slide==null){
                var parts=new List<Transform>();
                foreach(Transform child in gun)
                    if(child.name=="SurfacePanels"||child.name=="LowDetailHull"||child.name.StartsWith("Muzzle_"))parts.Add(child);
                slide=new GunSlide{mount=gun,pieces=parts.ToArray(),rest=parts.ConvertAll(t=>t.localPosition).ToArray()};
                slides.Add(slide);
            }
            slide.offset=Mathf.Min(.24f,slide.offset+(id=="19"||id=="23"?.19f:id=="18"?.12f:.06f));
            ApplySlide(slide);
        }
        static void ApplySlide(GunSlide slide)
        {
            for(int i=0;i<slide.pieces.Length;i++)slide.pieces[i].localPosition=slide.rest[i]-Vector3.forward*slide.offset;
        }
        GameObject ShieldOutline()
        {
            var node=new GameObject("ShieldField");node.transform.SetParent(Player.transform,false);
            var line=node.AddComponent<LineRenderer>();line.useWorldSpace=false;line.loop=true;
            line.sharedMaterial=RibbonMaterial;line.positionCount=64;
            line.startWidth=line.endWidth=.11f;line.startColor=line.endColor=new Color(.13f,.76f,.9f,.5f);
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;
            for(int i=0;i<64;i++){
                float a=i*Mathf.PI/32;
                line.SetPosition(i,new Vector3(Mathf.Cos(a)*1.85f,.38f,Mathf.Sin(a)*1.85f));
            }
            return node;
        }
        void HullContact(Vector3 outward,float damage,bool shielded)
        {
            if(damage<=0)return;
            var center=Player.transform.position+Vector3.up*.38f;
            var impact=center+outward*1.85f;
            if(!shielded){
                // Pick the first armour face on the incoming centreline, including offset loadouts.
                var ray=new Ray(Player.transform.position+Vector3.up*.15f+outward*12,-outward);
                float closest=24;
                foreach(var box in hullBounds){
                    if(!box||!box.enabled||!box.Raycast(ray,out var hit,closest))continue;
                    closest=hit.distance;impact=hit.point;impact.y=box.bounds.max.y+.10f;
                }
            }
            if(shielded){
                var arc=Stroke(Motion.Fade,impact,impact,DeckView.Cyan,.31f,.24f,15);
                arc.line.transform.SetParent(Player.transform,false);arc.line.useWorldSpace=false;
                var local=Player.transform.InverseTransformDirection(outward);
                for(int i=0;i<15;i++)
                    arc.line.SetPosition(i,Vector3.up*.38f+Quaternion.Euler(0,(i-7)*8,0)*local*1.85f);
                Emit(ions,impact,outward*.6f,DeckView.Cyan,.95f,.22f);
            }else{
                Burst(impact+outward*.14f,outward,new Color(1,.53f,.17f),11,7.2f,.95f);
                Emit(ions,impact,outward*.4f,DeckView.Gold,1.45f,.18f);
                cameraKick=Vector3.ClampMagnitude(cameraKick-outward*Mathf.Min(.26f,damage*.012f),.32f);
            }
        }
        void FlyFeedback(float dt,Vector3 intended,Vector3 acceleration)
        {
            float blend=1-Mathf.Exp(-9*dt);
            cameraLead=Vector3.Lerp(cameraLead,Vector3.ClampMagnitude(velocity*.065f,.95f),blend);
            cameraKick*=Mathf.Exp(-13*dt);
            for(int i=slides.Count-1;i>=0;i--){
                var slide=slides[i];
                if(!slide.mount){slides.RemoveAt(i);continue;}
                if(slide.offset==0)continue;
                slide.offset*=Mathf.Exp(-19*dt);if(slide.offset<.001f)slide.offset=0;
                ApplySlide(slide);
            }
            float load=phase>0?1:Mathf.Clamp01(intended.magnitude/Mathf.Max(1,Stats.speed));
            throttle=Mathf.Lerp(throttle,load,blend);
            for(int i=0;i<jets.Length;i++){
                var jet=jets[i];jet.SetLoad(throttle);
                var cone=plumes[i];cone.enabled=throttle>.025f;
                if(!cone.enabled)continue;
                var origin=jet.transform.position;var back=-jet.transform.forward;
                float length=.14f+throttle*(phase>0?2.5f:1.65f);
                var slip=Vector3.ClampMagnitude(-velocity*.035f,.46f);
                cone.startWidth=.16f+.25f*throttle;
                cone.SetPosition(0,origin);cone.SetPosition(1,origin+back*length*.43f+slip*.10f);
                cone.SetPosition(2,origin+back*length+slip);
            }
            if(throttle>.035f){
                exhaustBudget+=Mathf.Min(dt,.1f)*throttle*28;
                int count=(int)exhaustBudget;exhaustBudget-=count;
                foreach(var jet in jets){
                    var back=-jet.transform.forward;var drift=velocity*.34f+back*(3+throttle*3);
                    for(int i=0;i<count;i++)Emit(ions,jet.transform.position+back*.12f+drift*Sample(0,.025f),drift,
                        phase>0?WeaponTint("26"):DeckView.Cyan,Sample(.32f,.56f)*(.5f+.5f*throttle),Sample(.18f,.34f));
                }
            }
            // The side jet vents opposite the requested acceleration, including braking.
            float lateral=Vector3.Dot(acceleration,Player.transform.right);
            if(Mathf.Abs(lateral)>Stats.speed*.7f && Sample(0,1)<Mathf.Min(1,dt*22)){
                var side=-Player.transform.right*Mathf.Sign(lateral);
                Emit(ions,Player.transform.position+side*.85f+Vector3.up*.2f,velocity*.5f+side*4,DeckView.Cyan,.38f,.17f);
            }
        }
        void AdvanceParticles(float dt)
        {
            embers.Simulate(dt,false,false,false);
            ions.Simulate(dt,false,false,false);
        }
        void ClearFeedback()
        {
            foreach(var plume in plumes)plume.enabled=false;
            embers.Clear();ions.Clear();cameraKick=cameraLead=Vector3.zero;
            foreach(var slide in slides)if(slide.mount){slide.offset=0;ApplySlide(slide);}
            UpdateWeaponArt(10);
        }
    }
}
