using System;
using UnityEngine;

namespace RiftRivet
{
    public sealed class StarChart
    {
        public static readonly string[] Skies = {
            "银心旋臂","赤道黑洞","鹰羽星云","双日黄昏","冰环天穹",
            "紫晶星河","蓝移奇点","翡翠之柱","白矮双星","尘埃巨行星",
            "流金星带","炽热吸积盘","玫瑰星云","红蓝伴星","极光冰卫"
        };
        public static readonly string[] Names = { "浅滩", "潮汐", "风暴", "断层", "深渊", "跃迁" };
        public static readonly Color[] Colors = { Color.white, new Color(.32f,1,.55f), new Color(.2f,.72f,1),
            new Color(1,.56f,.14f), new Color(.82f,.37f,1), Color.cyan };
        public const int Warp = 5;
        public const float Radius = 10, Scan = 240;
        const float ApproachRadius = 15;
        public readonly Vector3[] gates = new Vector3[6];
        public readonly Vector3[] sights=new Vector3[6];
        public const int FirstSight=6;
        public int Featured => sector switch { 1 or 6 or 11=>2,2 or 7=>3,3 or 8 or 13=>1,4 or 9 or 14=>4,10 or 12=>5,_=>0 };
        public int Route {get; private set;}=-1;
        public Vector3 position;
        public int sector;
        public float speed;
        public float yaw { get; private set; }
        public float pitch { get; private set; }
        public float Bank { get; private set; }
        public bool Aligning => alignment >= 0;
        const float YawSpeed=60, PitchSpeed=40;
        float yawRate, pitchRate, elapsed, duration;
        Vector2 start, arc;
        int alignment=-1;
        bool latched;
        Quaternion? helmOrigin;
        public bool Moored { get; private set; }
        bool neutral;
        public void Stop()
        {
            speed=0;
            Moored=false;
            ResetSteering();
        }
        public void ResetSteering()
        {
            CancelAlignment();
            yawRate=pitchRate=Bank=0;
            helmOrigin=null;
            latched=false;
        }
        public void Release() { neutral=true; }
        public Quaternion Heading => Quaternion.Euler(pitch,yaw,0);
        // A positive right turn lowers the starboard wing, lifting the horizon on the right.
        public Quaternion WorldToView => Quaternion.Inverse(Quaternion.Euler(pitch,yaw,-Bank));
        readonly System.Random random;
        public StarChart(int seed, bool tutorial)
        {
            random = new System.Random(seed);
            Populate(tutorial);
        }
        void Populate(bool tutorial,bool arrived=false)
        {
            Stop();
            yaw = pitch = 0;
            for (int i = 0; i < gates.Length; i++)
            {
                float angle = new[] { 0, -35, 55, -95, 125, 28 }[i]+(arrived?74:0);
                gates[i] = position + Quaternion.Euler(i == 0 ? 0 : random.Next(-12,13),angle,0) *
                    Vector3.forward * (i == 0 && tutorial ? 26 : i == Warp ? 65 : 54 + 24 * i);
            }
            for(int i=0;i<sights.Length;i++)
            {
                int slot=(i+6-Featured)%6;
                float yawOffset=slot==0?(arrived?0:-19):60*slot+Mathf.Sin(sector+i)*9;
                float rise=slot==0?(arrived?-4:-16):slot%2==0?-26:26;
                sights[i]=position+Quaternion.Euler(rise,yawOffset,0)*Vector3.forward*
                    (slot==0 && arrived?44:72+((sector*7+i*11)%42));
            }
        }
        Vector3 Destination(int index) => index<FirstSight?gates[index]:sights[index-FirstSight];
        public Vector3 Local(int index) => WorldToView * (Destination(index)-position);
        public int Nearby
        {
            get
            {
                for (int i = 0; i < gates.Length; i++)
                    if ((gates[i] - position).sqrMagnitude <= Radius * Radius) return i;
                return -1;
            }
        }
        public bool Jump()
        {
            if (Nearby != Warp) return false;
            sector = (sector + random.Next(1, Skies.Length)) % Skies.Length;
            position = new Vector3(random.Next(-20000,20001), sector * 8000,random.Next(-20000,20001));
            Populate(false,true);
            return true;
        }
        public void LeaveEncounter(int gate)
        {
            Stop();
            Vector3 outward=position-gates[gate];
            if(outward.sqrMagnitude<.001f) outward=Heading*Vector3.back;
            position=gates[gate]+outward.normalized*(Radius+12);
        }
        public void BeginAlignment(int index)
        {
            speed=0;
            Moored=false;
            // Only close the last few metres. Distant alignment remains a turn in place.
            Route=index<FirstSight && (gates[index]-position).sqrMagnitude<=ApproachRadius*ApproachRadius ? index : -1;
            alignment=index;
            duration=elapsed=0;
        }
        public void Approach(int index)
        {
            BeginAlignment(index);
            Route=index;
        }
        public void CancelAlignment() => Route=alignment=-1;

        void Align(float dt)
        {
            if(duration==0)
            {
                // Finish braking before plotting the shortest arc from the new heading.
                if(yawRate!=0 || pitchRate!=0)
                {
                    Turn(dt,Vector2.zero,1);
                    return;
                }
                Vector3 delta=Destination(alignment)-position;
                float horizontal=new Vector2(delta.x,delta.z).magnitude;
                float bearing=horizontal<.0001f?yaw:Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
                start=new Vector2(yaw,pitch);
                // Frame observation targets in the clear window between the radar and the guide.
                float framing=alignment>=FirstSight?2.7f:0;
                arc=new Vector2(Mathf.DeltaAngle(yaw,bearing),framing-Mathf.Atan2(delta.y,horizontal)*Mathf.Rad2Deg-pitch);
                // Cubic smoothstep reaches 1.5 times its average speed at the midpoint.
                duration=Mathf.Max(.35f,1.5f*Mathf.Max(Mathf.Abs(arc.x)/YawSpeed,Mathf.Abs(arc.y)/PitchSpeed));
            }
            elapsed+=dt;
            float t=Mathf.Clamp01(elapsed/duration);
            Vector2 angles=start+arc*Mathf.SmoothStep(0,1,t);
            yaw=angles.x;
            pitch=angles.y;
            float rate=6*t*(1-t)/duration;
            yawRate=arc.x*rate;
            pitchRate=arc.y*rate;
            if(t>=1) alignment=-1;
        }

        const float DeadZone=.16f;
        static float Axis(float value) => Mathf.Sign(value)*Mathf.InverseLerp(DeadZone,1,Mathf.Abs(value));
        bool StepRequested(float horizontal) => !latched && Mathf.Abs(horizontal)>=.24f;
        public bool SteeringRequested(Vector2 steer,bool snap) =>
            Mathf.Abs(steer.y)>DeadZone || (snap?StepRequested(steer.x):Mathf.Abs(steer.x)>DeadZone);
        static float Advance(ref float rate,float target,float acceleration,float dt)
        {
            // Integrate the ramp, then any remaining time at constant angular speed.
            float ramp=Mathf.Min(dt,Mathf.Abs(target-rate)/acceleration);
            float before=rate;
            rate=Mathf.MoveTowards(rate,target,acceleration*dt);
            return (before+rate)*.5f*ramp+rate*(dt-ramp);
        }
        void Turn(float dt,Vector2 input,float sensitivity)
        {
            float horizontal=YawSpeed*sensitivity, vertical=PitchSpeed*sensitivity;
            yaw+=Advance(ref yawRate,input.x*horizontal,horizontal/(input.x==0?.22f:.30f),dt);
            // After aligning to a steep target, allow the pilot to fly back into the manual range.
            float next=pitch+Advance(ref pitchRate,-input.y*vertical,vertical/(input.y==0?.22f:.30f),dt);
            pitch=Mathf.Clamp(next,Mathf.Min(-80,pitch),Mathf.Max(80,pitch));
            if(pitch!=next) pitchRate=0;
        }
        // Hold the desired bearing relative to takeover. A stationary pair of hands
        // must stop turning once the bow reaches the normal to the palm axis.
        public void PilotHands(float dt,Vector3 normal,float thrust,float limit,bool snap,float sensitivity=1)
        {
            if(!helmOrigin.HasValue)
            {
                ResetSteering();
                helmOrigin=Heading;
            }
            Vector3 target=helmOrigin.Value*normal;
            float desiredYaw=Mathf.Atan2(target.x,target.z)*Mathf.Rad2Deg;
            float desiredPitch=-Mathf.Asin(Mathf.Clamp(target.y,-1,1))*Mathf.Rad2Deg;
            float delta=Mathf.DeltaAngle(yaw,desiredYaw);
            if(snap)
            {
                if(Mathf.Abs(delta)>12) yaw+=Mathf.Sign(delta)*20;
            }
            else if(Mathf.Abs(delta)>.6f)
                yaw+=Mathf.Clamp(delta,-YawSpeed*dt*sensitivity,YawSpeed*dt*sensitivity);
            if(Mathf.Abs(desiredPitch-pitch)>.6f)
                pitch=Mathf.MoveTowards(pitch,Mathf.Clamp(desiredPitch,-80,80),PitchSpeed*dt*sensitivity);
            if(Moored && thrust<0) Release();
            Move(dt,thrust,limit);
        }
        public void Pilot(float dt, Vector2 steer, float thrust, float limit, bool snap, float sensitivity=1, int motion=1)
        {
            helmOrigin=null;
            var input=new Vector2(Axis(steer.x),Axis(steer.y));
            if(input.x==0) latched=false;
            bool step=snap && StepRequested(steer.x);
            if(snap) input.x=0;
            if((Aligning || Route>=0) && (SteeringRequested(steer,snap) || Route>=0 && thrust!=0)) CancelAlignment();
            bool aligning=Aligning;
            if(aligning) Align(dt);
            else
            {
                if(step)
                {
                    latched=true;
                    yawRate=0;
                    yaw+=Mathf.Sign(steer.x)*20*sensitivity;
                }
                Turn(dt,input,sensitivity);
            }
            float bankTarget=Mathf.Clamp(yawRate/YawSpeed,-1,1)*motion*1.5f;
            Bank=Mathf.Lerp(Bank,bankTarget,1-Mathf.Exp(-dt*9));
            if(Mathf.Abs(Bank)<.001f && bankTarget==0) Bank=0;
            if(!aligning) Move(dt,thrust,limit);
        }
        void Move(float dt,float thrust,float limit)
        {
            // A selected destination stays locked through unrelated gate volumes.
            if(Route>=0)
            {
                var delta=Destination(Route)-position;
                float remaining=delta.magnitude-(Route<FirstSight?Radius-.08f:15);
                speed=Mathf.MoveTowards(speed,Mathf.Min(limit*1.6f,Mathf.Sqrt(38*Mathf.Max(0,remaining))),dt*19);
                if(remaining<=Mathf.Max(.02f,speed*dt))
                {
                    position+=delta.normalized*Mathf.Max(0,remaining);
                    Moored=Route<FirstSight;
                    neutral=false;
                    speed=0;
                    Route=-1;
                }
                else position+=delta.normalized*(speed*dt);
                return;
            }
            if(Moored)
            {
                if(Mathf.Abs(thrust)<.1f) neutral=true;
                if(!neutral || Mathf.Abs(thrust)<.1f) return;
                Moored=false;
            }
            speed = Mathf.MoveTowards(speed, thrust * limit, dt * (speed * thrust < 0 ? 28 : 13));
            Vector3 move=Heading*Vector3.forward*(speed*dt);
            // Sweep even a very fast multi-engine ship to the first entry surface.
            float length=move.magnitude;
            if(length<.00001f) return;
            if(Nearby<0)
            {
                var ray=new Ray(position,move);
                float first=length;
                foreach(var gate in gates)
                {
                    Vector3 to=gate-position;
                    float along=Vector3.Dot(ray.direction,to);
                    float d=Radius*Radius-(to.sqrMagnitude-along*along);
                    if(along<0 || d<=0) continue;
                    float enter=along-Mathf.Sqrt(d);
                    if(enter>first) continue;
                    first=Mathf.Min(length,enter+Mathf.Min(.03f,Mathf.Sqrt(d)));
                    Moored=true;
                }
                if(Moored)
                {
                    position=ray.GetPoint(first);
                    speed=0;
                    neutral=false;
                    return;
                }
            }
            position+=move;
        }
    }

    public sealed class Encounter
    {
        public static readonly int[] Waves = { 3, 6, 10, 16, 25 };
        public static readonly string[] Nations = { "虫群", "灵能族", "硅基议会", "机械蜂巢", "棱镜族",
            "浮游星民", "深空遗族", "炽羽族", "潮汐氏族", "虚境王庭" };
        public static readonly string[] Ranks = { "斥候","截击机","突袭艇","炮艇","驱逐舰","护卫舰","巡洋舰","战列舰","母舰","泰坦" };
        public static int Count(int tier,int wave) => 3 + tier * 2 + (wave - 1) / 3;
        public static int Bounty(int tier, int wave) => (tier + 1) * (3 + wave);
        public enum Arsenal { Burst, Lance, Scatter, Arc, Siege }
        public readonly int nation, rank, slot;
        public readonly float maxHp, damage, period, angularSpeed;
        public readonly Arsenal weapon;
        public readonly bool boss;
        public bool Elite => weapon==Arsenal.Arc;
        public float hp, clock, distance, flash, beam, age;
        public int rounds, shots;
        public int Salvo => weapon switch { Arsenal.Burst=>3, Arsenal.Arc=>2, Arsenal.Siege=>2, _=>1 };
        public bool Warning => rounds==0 && clock<.82f;
        public bool Weak => rounds==0 && clock>period-1.2f;
        public string Armament => weapon switch {
            Arsenal.Burst=>"连射炮", Arsenal.Lance=>"重激光", Arsenal.Scatter=>"霰弹炮",
            Arsenal.Arc=>"电弧", _=>"攻城炮" };
        public string Name => (boss?"首领":Elite?"精英":Nations[nation])+" · "+Ranks[rank];
        readonly float angle, lane, range, approachTime;
        public float Entry => Mathf.SmoothStep(0,1,age/approachTime);
        public float Size => (boss?2.03f:Elite?1.36f:1.04f+rank*.041f);
        public Vector3 Position {get; private set;}
        public Vector3 Velocity {get; private set;}
        public bool InWindow => Position.z>0 && Mathf.Abs(Position.x)<.36f*Position.z;
        public string Bearing => (Position.x<0?"左":"右")+(Position.z<0?"后方":"侧");
        public Vector3 Signal
        {
            get
            {
                var p=Position/distance;
                // Preserve the sign of depth through a full orbit and keep every contact inside the globe.
                var v=new Vector3(p.x*.34f,(p.y-.04f)*.39f,p.z*Mathf.Lerp(.052f,.127f,Mathf.InverseLerp(13,98,distance)));
                return Vector3.ClampMagnitude(v,.143f);
            }
        }
        public Encounter(int nation,int rank,int tier,bool boss,float angle,int slot=0,float lane=.09f,Arsenal weapon=Arsenal.Burst)
        {
            this.nation=nation; this.rank=rank; this.boss=boss; this.angle=angle; this.slot=slot; this.lane=lane;
            this.weapon=boss?Arsenal.Siege:weapon;
            maxHp=hp=(11+rank*4+tier*4)*(1+nation*.075f)*(boss?3:Elite?1.45f:1);
            damage=(2+tier*.6f+rank*.36f)*(boss?2:1);
            period=this.weapon switch { Arsenal.Burst=>4.7f,Arsenal.Lance=>6.4f,Arsenal.Scatter=>5.5f,Arsenal.Arc=>4.4f,_=>5.2f };
            angularSpeed=(slot%2==0?1:-1)*(1+nation*.08f);
            range=this.weapon switch { Arsenal.Burst=>17,Arsenal.Lance=>26,Arsenal.Scatter=>19,Arsenal.Arc=>16,_=>24 };
            approachTime=this.weapon switch { Arsenal.Burst=>3.2f,Arsenal.Lance=>4.2f,Arsenal.Scatter=>3.8f,Arsenal.Arc=>2.8f,_=>4.6f };
            clock=approachTime+.65f+nation*.085f;
            Advance(0);
        }

        public void Advance(float dt)
        {
            age+=dt;
            float approach=1-Entry;
            float t=Mathf.Max(0,age-approachTime);
            float side=angle<0?-1:1;
            float yaw=angle+side*approach*(slot==0?7:15)+Mathf.Sin(age*angularSpeed)*1.7f;
            float height=lane+approach*(slot%2==0?.058f:-.065f)+.014f*Mathf.Sin(age*1.4f+slot);
            float run=0;
            if(Elite)
            {
                // Return to the same lane after a complete pass, then line up for the next run.
                float orbit=Mathf.Repeat(t,11);
                yaw+=side*360*Mathf.SmoothStep(0,1,orbit/8);
                height+=.08f*Mathf.Sin(orbit*Mathf.PI*.5f)*Mathf.Clamp01(8-orbit);
            }
            else if(weapon==Arsenal.Scatter) run=-4.2f*Mathf.Sin(t*1.45f);
            else if(weapon==Arsenal.Lance) yaw+=3*Mathf.Sin(t*.73f);
            else run=1.5f*Mathf.Sin(t*1.15f);
            distance=Mathf.Lerp(range,88+slot*6,approach)+run;
            var next=Quaternion.Euler(0,yaw,0)*new Vector3(0,height,1).normalized*distance;
            Velocity=dt>0?(next-Position)/dt:Vector3.zero;
            Position=next;
        }
    }
}
