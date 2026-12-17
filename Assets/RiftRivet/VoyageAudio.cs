using System.Collections.Generic;
using UnityEngine;

namespace RiftRivet
{
    public sealed class VoyageAudio
    {
        readonly Dictionary<string,AudioClip> clips=new();
        readonly Dictionary<string,float> deadlines=new();
        readonly AudioSource[] music=new AudioSource[2], effects=new AudioSource[12];
        readonly AudioSource voice, engine;
        int active, next;
        string score="";
        float previous;
        public string Score => score;
        public bool Speaking => voice.isPlaying;
        public static AudioSource Source(Transform parent,string name,bool loop=false)
        {
            var node=new GameObject(name);
            node.transform.SetParent(parent,false);
            var channel=node.AddComponent<AudioSource>();
            channel.playOnAwake=false;
            channel.loop=loop;
            channel.spatialBlend=0;
            return channel;
        }
        public VoyageAudio(Transform root)
        {
            voice=Source(root,"Narrator");
            voice.priority=10;
            engine=Source(root,"Thrusters",true);
            engine.clip=Clip("Drive");
            for(int i=0;i<2;i++) music[i]=Source(root,"Score"+i,true);
            for(int i=0;i<effects.Length;i++) effects[i]=Source(root,"Cue"+i);
        }
        AudioClip Clip(string name)
        {
            if(!clips.TryGetValue(name,out var clip)) clips[name]=clip=Resources.Load<AudioClip>("Voyage/"+name);
            return clip;
        }
        public void Cue(string name,float gain=.42f,float interval=.08f,float pan=0)
        {
            float now=Time.unscaledTime;
            if(deadlines.TryGetValue(name,out float until) && now<until) return;
            deadlines[name]=now+interval;
            var src=effects[next++%effects.Length];
            src.Stop();
            src.panStereo=Mathf.Clamp(pan,-.72f,.72f);
            src.volume=gain;
            src.clip=Clip(name);
            src.Play();
        }
        public void Click(bool ok) => Cue(ok?"Tap":"Deny",.32f);
        public void Explain(int id)
        {
            voice.Stop();
            if(id<0) return;
            voice.clip=Clip("Guide"+id);
            voice.Play();
        }
        public void Mix(float dt,string name,float velocity,bool radio,bool talking,bool paused)
        {
            if(name!=score)
            {
                score=name;
                active=1-active;
                var src=music[active];
                src.volume=0;
                src.clip=Clip(name);
                src.Play();
            }
            for(int i=0;i<2;i++)
            {
                var channel=music[i];
                float target=i!=active || radio?0:paused?.04f:Speaking || talking?.085f:.31f;
                channel.volume=Mathf.MoveTowards(channel.volume,target,dt*.42f);
                if(i!=active && channel.volume==0 && channel.isPlaying) channel.Stop();
            }
            if(previous==0 && velocity!=0) Cue(velocity>0?"Boost":"Reverse",.3f,.7f);
            if(previous!=0 && velocity==0 && name=="Orbit") Cue("Stop",.22f);
            previous=velocity;
            float load=Mathf.Clamp01(Mathf.Abs(velocity));
            engine.pitch=.81f+load*.55f;
            engine.volume=Mathf.MoveTowards(engine.volume,load*.104f,dt*.38f);
            if(engine.volume>0 && !engine.isPlaying) engine.Play();
            if(engine.volume==0 && engine.isPlaying) engine.Stop();
        }
    }
}
