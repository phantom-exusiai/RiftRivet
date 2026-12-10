using System.Collections.Generic;
using UnityEngine;

namespace RiftRivet
{
    // Ribbons use the simulation clock and share a material across an expedition.
    public partial class Expedition
    {
        enum Motion { Fade, Pulse, PulseCore, Ring, Spiral, Frost, Charge, RewardArc }
        sealed class Ribbon
        {
            public LineRenderer line;
            public Motion motion;
            public float age,lifetime,width,radius,phase;
            public Vector3 start,end;
            public Color tint;
            public Transform anchor;
        }
        readonly List<Ribbon> liveArt=new List<Ribbon>();
        readonly Stack<Ribbon> idleArt=new Stack<Ribbon>();
        static Material ribbonMaterial;
        static Material RibbonMaterial=>ribbonMaterial?ribbonMaterial:ribbonMaterial=new Material(Resources.Load<Shader>("FleetRibbon")){name="Weapon light"};
        static Color WeaponTint(string id)=>id switch {
            "18"=>new Color(1,.59f,.17f),"19"=>new Color(1,.25f,.12f),"20"=>new Color(1,.47f,.12f),
            "21"=>new Color(.66f,.34f,1),"22"=>new Color(.30f,1,.39f),"23"=>new Color(1,.35f,.13f),
            "24"=>new Color(.40f,.82f,1),"25"=>new Color(1,.83f,.28f),"26"=>new Color(.76f,.25f,1),_=>DeckView.Cyan};
        Ribbon Stroke(Motion motion,Vector3 a,Vector3 b,Color color,float width,float life,int points=2)
        {
            Ribbon r;
            if(idleArt.Count>0){r=idleArt.Pop();r.line.gameObject.SetActive(true);}
            else{
                var go=new GameObject("WeaponRibbon");go.transform.SetParent(transform,false);
                var line=go.AddComponent<LineRenderer>();line.sharedMaterial=RibbonMaterial;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;
                line.numCapVertices=2;line.numCornerVertices=2;r=new Ribbon{line=line};
            }
            r.motion=motion;r.start=a;r.end=b;r.width=width;r.lifetime=life;r.age=0;r.radius=0;r.phase=0;r.anchor=null;r.tint=color;
            r.line.positionCount=points;r.line.startColor=color;r.line.endColor=color;r.line.startWidth=width;r.line.endWidth=width;
            r.line.SetPosition(0,a);r.line.SetPosition(points-1,b);liveArt.Add(r);return r;
        }
        static Transform Port(Transform gun,int index=0)
        {
            var port=gun.Find(index==0?"Muzzle_01":index==1?"Muzzle_02":"Muzzle_03");
            return port?port:gun;
        }
        void Sparks(Vector3 at,Color c,int count,float spread)
        {
            Burst(at+Vector3.up*.64f,Vector3.up*.25f,c,count,4.8f*spread,1);
        }
        void Bolt(Vector3 a,Vector3 b,bool secondary)
        {
            int n=secondary?7:12;var r=Stroke(Motion.Fade,a,b,WeaponTint("21"),secondary?.19f:.32f,secondary?.18f:.26f,n);
            var side=Vector3.Cross(Vector3.up,(b-a).normalized);
            for(int i=1;i<n-1;i++){float u=(float)i/(n-1);r.line.SetPosition(i,Vector3.Lerp(a,b,u)+side*(Mathf.Sin(i*8.3f+a.z)*.43f));}
        }
        void Round(Motion motion,Vector3 at,Color tint,float radius,float duration,Transform anchor=null,float phase=0)
        {
            var r=Stroke(motion,at,at,tint,motion==Motion.Frost?.16f:.26f,duration,33);
            r.radius=radius;r.anchor=anchor;r.phase=phase;Shape(r,0);
        }
        void Charge(Transform gun)
        {
            var r=Stroke(Motion.Charge,Vector3.zero,Vector3.zero,WeaponTint("19"),.28f,.7f);
            r.anchor=Port(gun);Shape(r,0);
        }
        void ShotPath(string id,Vector3 a,Vector3 b,bool contact,bool ore=false)
        {
            if(contact)b+=Vector3.up*.64f;
            var c=WeaponTint(id);var dir=(b-a).normalized;
            Stroke(Motion.Fade,a,a+dir*(id=="18"?.5f:.85f),c,.42f,.12f);
            Emit(ions,a+dir*.15f,dir*1.8f,c,id=="19"||id=="23"?1.35f:.8f,.105f);
            if(id=="21")Bolt(a,b,false);
            else{
                bool pulse=id=="17"||id=="18"||id=="23"||id=="25";
                var r=Stroke(pulse?Motion.Pulse:Motion.Fade,a,b,c,id=="19"?.42f:id=="22"?.30f:.21f,id=="19"?.27f:id=="22"?.3f:.19f);
                Shape(r,0);
                if (pulse)
                {
                    var core = Stroke(Motion.PulseCore, a, b, Color.Lerp(c, Color.white, .82f),
                        r.width * .62f, r.lifetime);
                    Shape(core, 0);
                }
            }
            if(contact){
                Burst(b,-dir,ore?DeckView.Gold:Color.Lerp(c,Color.white,.3f),ore?10:5,ore?6.6f:4.9f,ore?1.8f:1.25f);
                Emit(ions,b,-dir*.6f,c,ore?.74f:1.05f,.13f);
            }
        }
        void Shape(Ribbon r,float t)
        {
            var line=r.line;
            var color=r.tint;color.a=r.motion==Motion.Frost?Mathf.Clamp01((1-t)*8):1-t*t;
            line.startColor=color;line.endColor=color;
            if(r.motion==Motion.Pulse || r.motion==Motion.PulseCore){
                bool core = r.motion == Motion.PulseCore;
                var path = r.end - r.start;
                float length = path.magnitude;
                float tail = core ? .52f : 2.35f;
                float head = Mathf.Lerp(Mathf.Min(length, .55f), length, Mathf.Clamp01(t * 1.14f));
                var direction = path.normalized;
                line.SetPosition(0, r.start + direction * Mathf.Max(0, head - tail));
                line.SetPosition(1, r.start + direction * head);
                line.startWidth = r.width * (core ? .55f : .08f);
                line.endWidth = r.width * (core ? 1 : 1.8f);
                line.startColor = new Color(color.r,color.g,color.b,color.a * (core ? .85f : .12f));
            }else if(r.motion==Motion.RewardArc && r.anchor){
                // Three broken arcs spiral inward, then release radially from the hull.
                float gather=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.48f));
                float release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,1,t));
                float radius=r.radius*Mathf.Lerp(1,.32f,gather)+release*2.5f;
                var center=r.anchor.position+Vector3.up*.95f;
                for(int i=0;i<line.positionCount;i++){
                    float u=(float)i/(line.positionCount-1);
                    float angle=r.phase+gather*1.5f+release*.42f+u*1.35f;
                    line.SetPosition(i,center+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius);
                }
                line.startWidth=.025f;
                line.endWidth=r.width*(1-release);
            }else if(r.motion==Motion.Charge&&r.anchor){
                line.SetPosition(0,r.anchor.position-r.anchor.forward*(1-t)*1.3f);
                line.SetPosition(1,r.anchor.position-r.anchor.forward*(1-t)*1.05f);
                line.startWidth=r.width*(.4f+t);
            }else if(r.motion==Motion.Spiral||r.motion==Motion.Ring||r.motion==Motion.Frost){
                var center=r.anchor?r.anchor.position:r.start;
                for(int i=0;i<line.positionCount;i++){
                    float u=(float)i/(line.positionCount-1);float angle=u*Mathf.PI*2+r.phase;
                    float radius=r.radius;
                    if(r.motion==Motion.Spiral){angle+=t*7+u*2;radius*=u*(1-Mathf.Pow(t,5));}
                    if(r.motion==Motion.Ring)radius*=Mathf.Sqrt(t);
                    if(r.motion==Motion.Frost)radius*=(i%4==0?1.22f:.92f);
                    line.SetPosition(i,center+new Vector3(Mathf.Cos(angle)*radius,.22f+(r.motion==Motion.Frost&&i%4==0?.32f:0),Mathf.Sin(angle)*radius));
                }
            }
        }
        void UpdateWeaponArt(float dt)
        {
            for(int i=liveArt.Count-1;i>=0;i--){
                var r=liveArt[i];r.age+=dt;
                if(r.age>=r.lifetime || ((r.motion==Motion.Frost||r.motion==Motion.Spiral||r.motion==Motion.Charge)&&!r.anchor)){
                    liveArt.RemoveAt(i);r.line.gameObject.SetActive(false);
                    if(!r.line.useWorldSpace){r.line.transform.SetParent(transform,false);r.line.useWorldSpace=true;}
                    idleArt.Push(r);
                }else Shape(r,r.age/r.lifetime);
            }
        }
        GameObject Vehicle(Part part,string name,Vector3 at,Quaternion rotation)
        {
            var root=new GameObject(name);root.transform.SetParent(transform,false);root.transform.SetPositionAndRotation(at,rotation);
            var template=Resources.Load<GameObject>(part.model).transform.Find("FlightBody");
            var mesh=Instantiate(template,root.transform,false);mesh.gameObject.SetActive(true);
            root.transform.localScale=Vector3.one*(part.id=="20"?2.1f:2.7f);return root;
        }
    }
}
