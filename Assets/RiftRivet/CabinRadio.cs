using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using RadioSocket=System.Net.Sockets.Socket;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace RiftRivet
{
    // Radio discovery is confined to the local subnet. Only the channel number and
    // session token are broadcast. Microphone samples are unicast to tuned peers.
    public sealed class CabinRadio : IDisposable
    {
        public static readonly string[] Titles={
            "巴赫 · 哥德堡咏叹调","巴赫 · 哥德堡变奏 1","巴赫 · 哥德堡变奏 2","巴赫 · 哥德堡变奏 3",
            "巴赫 · 哥德堡变奏 4","巴赫 · 哥德堡变奏 5","巴赫 · 哥德堡变奏 6","巴赫 · 哥德堡变奏 7",
            "巴赫 · 哥德堡变奏 8","巴赫 · 哥德堡变奏 9",
            "贝多芬 · 科里奥兰序曲","贝多芬 · 埃格蒙特序曲",
            "贝多芬 · 英雄交响曲 I","贝多芬 · 英雄交响曲 II","贝多芬 · 英雄交响曲 III","贝多芬 · 英雄交响曲 IV",
            "鲍罗丁 · 在中亚细亚草原上","鲍罗丁 · 第二弦乐四重奏 I","鲍罗丁 · 第二弦乐四重奏 II",
            "鲍罗丁 · 第二弦乐四重奏 III","鲍罗丁 · 第二弦乐四重奏 IV",
            "勃拉姆斯 · 第三交响曲 I","勃拉姆斯 · 第三交响曲 II","勃拉姆斯 · 第三交响曲 III","勃拉姆斯 · 第三交响曲 IV",
            "德沃夏克 · 美国四重奏 I","德沃夏克 · 美国四重奏 II","德沃夏克 · 美国四重奏 III","德沃夏克 · 美国四重奏 IV",
            "格里格 · 清晨","格里格 · 奥塞之死","格里格 · 安妮特拉之舞","格里格 · 山魔王的宫殿",
            "门德尔松 · 赫布里底群岛","门德尔松 · 意大利交响曲 I","门德尔松 · 意大利交响曲 II",
            "门德尔松 · 意大利交响曲 III","门德尔松 · 意大利交响曲 IV",
            "莫扎特 · 魔笛序曲","莫扎特 · 费加罗的婚礼序曲",
            "莫扎特 · 第四十交响曲 I","莫扎特 · 第四十交响曲 II","莫扎特 · 第四十交响曲 III","莫扎特 · 第四十交响曲 IV",
            "斯美塔那 · 伏尔塔瓦河","苏克 · 冥想曲",
            "柴可夫斯基 · 悲怆交响曲 I","柴可夫斯基 · 悲怆交响曲 II","柴可夫斯基 · 悲怆交响曲 III","柴可夫斯基 · 悲怆交响曲 IV"
        };
        const int Rate=16000, Samples=320, Header=16, Port=47862, Magic=0x31565252;
        readonly int token=Guid.NewGuid().GetHashCode();
        readonly byte[] frame=new byte[Header+Samples*2], incoming=new byte[1500];
        readonly float[] capture=new float[Samples];
        readonly AudioSource player, speaker;
        readonly AudioClip receiver;
        readonly System.Random rng=new();
        RadioSocket socket;
        AudioClip mic;
        int offset,sequence,channel=-1,track=-1;
        float heartbeat,lastSound=-10,nextTrack;
        readonly IPEndPoint beacon=new(IPAddress.Broadcast,Port);
        EndPoint sender=new IPEndPoint(IPAddress.Any,0);
        readonly List<Peer> peers=new();
        readonly object sync=new();
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidJavaObject wifiLock;
#endif
        public bool Music {get; private set;}
        public bool Talking => mic || Time.unscaledTime-lastSound<.34f;
        public bool Sending => mic;
        public bool Connected => socket!=null;
        public string Note {get; private set;}="";
        public string Status => Music?Titles[track]:Connected?$"频道 {channel:D6}   ·   {peers.Count+1} 人   /   "+(Sending?"正在发言":"只收听"):"未连接";
        public static bool Valid(string code) => code!=null && code.Length==6 && System.Text.RegularExpressions.Regex.IsMatch(code,"^[0-9]{6}$");
        public CabinRadio(Transform root)
        {
            player=VoyageAudio.Source(root,"ClassicalRadio");
            speaker=VoyageAudio.Source(root,"RadioReceiver");
            speaker.priority=12;
            receiver=AudioClip.Create("ChannelMix",Rate,1,Rate,true,Read);
            speaker.clip=receiver;
            speaker.loop=true;
        }

        // A bounded jitter buffer per sender. PCMReaderCallback runs on Unity's audio thread.
        sealed class Peer
        {
            public IPEndPoint address;
            public int token,last;
            public float seen;
            public readonly float[] data=new float[Samples*12];
            public int read,count;
            public bool playing;
        }
        void Read(float[] samples)
        {
            Array.Clear(samples,0,samples.Length);
            lock(sync)
            foreach(var p in peers)
            {
                if(!p.playing && p.count<Samples*2) continue;
                int size=Math.Min(samples.Length,p.count);
                for(int j=0;j<size;j++)
                {
                    samples[j]=Math.Clamp(samples[j]+p.data[p.read],-1f,1f);
                    p.read=(p.read+1)%p.data.Length;
                }
                p.count-=size;
                p.playing=p.count>0;
            }
        }
        static void Put(byte[] bytes,int at,int value)
        {
            for(int i=0;i<4;i++) bytes[at+i]=(byte)(value>>(8*i));
        }
        public void Join(string code)
        {
            if(!Valid(code)) { Note="请输入六位数字"; return; }
            Close();
            channel=int.Parse(code);
            Put(frame,0,Magic); Put(frame,4,channel); Put(frame,8,token);
            try
            {
                socket=new RadioSocket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
                socket.SetSocketOption(SocketOptionLevel.Socket,SocketOptionName.ReuseAddress,true);
                socket.EnableBroadcast=true;
                socket.Bind(new IPEndPoint(IPAddress.Any,Port));
                socket.Blocking=false;
#if UNITY_ANDROID && !UNITY_EDITOR
                using var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity=unity.GetStatic<AndroidJavaObject>("currentActivity");
                using var wifi=activity.Call<AndroidJavaObject>("getSystemService","wifi");
                wifiLock=wifi.Call<AndroidJavaObject>("createMulticastLock","VoyageRadio");
                wifiLock.Call("acquire");
#endif
                heartbeat=0;
                speaker.Play();
            }
            catch(Exception e) { Fail(e); }
        }
        void Fail(Exception e)
        {
            Debug.LogWarning("Radio: "+e.Message);
            Close();
            Note="无法连接，请检查局域网";
        }
        public void Silence()
        {
            if(!mic) return;
            Microphone.End(null);
            UnityEngine.Object.Destroy(mic);
            mic=null;
            Array.Clear(capture,0,capture.Length);
        }
        public void ToggleMic()
        {
            if(mic) { Silence(); return; }
            if(!Connected) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if(!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                Permission.RequestUserPermission(Permission.Microphone);
                Note="授权后再次点击开启话筒";
                return;
            }
#endif
            Note="";
            offset=0;
            if(Microphone.devices.Length>0) mic=Microphone.Start(null,true,1,Rate);
            if(!mic || mic.channels!=1 || mic.frequency!=Rate)
            {
                Silence();
                Note="话筒不可用";
            }
        }
#if UNITY_EDITOR
        // Local-only test with generated PCM. Never opens a microphone or broadcasts.
        public bool CheckReceiver()
        {
            using var test=new RadioSocket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
            using var sink=new RadioSocket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
            sink.Bind(new IPEndPoint(IPAddress.Loopback,0));
            sink.ReceiveTimeout=1000;
            int previous=channel;
            channel=123;
            try
            {
                var buffer=new byte[frame.Length];
                Put(buffer,0,Magic); Put(buffer,8,~token);
                void Send(int length)
                {
                    test.SendTo(buffer,length,SocketFlags.None,sink.LocalEndPoint);
                    int received=sink.Receive(incoming);
                    Accept(received,new IPEndPoint(IPAddress.Loopback,Port),1);
                }
                Put(buffer,4,124);
                Send(Header);
                if(peers.Count!=0) return false;
                Put(buffer,4,channel);
                Send(Header);
                if(peers.Count!=1) return false;
                for(int n=0;n<Samples;n++) buffer[Header+2*n+1]=32;
                for(int n=1;n<=3;n++) { Put(buffer,12,n); Send(buffer.Length); }
                Send(buffer.Length);
                float[] mixed=new float[Samples];
                Read(mixed);
                return mixed[0]==.25f && peers[0].count==Samples*2;
            }
            finally { channel=previous; lock(sync) peers.Clear(); lastSound=-10; }
        }
#endif
        void Accept(int size,IPEndPoint source,float now)
        {
            if((size!=Header && size!=frame.Length) || source.Port!=Port || BitConverter.ToInt32(incoming,0)!=Magic ||
                BitConverter.ToInt32(incoming,4)!=channel) return;
            int remote=BitConverter.ToInt32(incoming,8);
            if(remote==token) return;
            Peer peer=null;
            foreach(var p in peers) if(p.token==remote && p.address.Equals(source)) { peer=p; break; }
            if(peer==null)
            {
                if(size!=Header || peers.Count>=12) return;
                peer=new Peer{address=new IPEndPoint(source.Address,Port),token=remote};
                lock(sync) peers.Add(peer);
            }
            peer.seen=now;
            if(size==Header) return;
            int seq=BitConverter.ToInt32(incoming,12);
            if(seq<=peer.last) return;
            peer.last=seq;
            lastSound=now;
            lock(sync)
            {
                if(peer.count+Samples>peer.data.Length) peer.count=0;
                for(int j=0;j<Samples;j++)
                    peer.data[(peer.read+peer.count++)%peer.data.Length]=BitConverter.ToInt16(incoming,Header+j*2)/32768f;
            }
        }

        void Network(float now)
        {
            if(now>=heartbeat)
            {
                heartbeat=now+1;
                socket.SendTo(frame,Header,SocketFlags.None,beacon);
                lock(sync) for(int i=peers.Count-1;i>=0;i--) if(now-peers[i].seen>3.5f) peers.RemoveAt(i);
            }
            for(int n=0;n<48 && socket.Available>0;n++)
            {
                int size=socket.ReceiveFrom(incoming,ref sender);
                Accept(size,(IPEndPoint)sender,now);
            }
            if(!mic) return;
            int pos=Microphone.GetPosition(null);
            if(pos<0) { Silence(); Note="话筒已断开"; return; }
            int pending=(pos-offset+Rate)%Rate;
            if(pending>Samples*6) { offset=(pos+Rate-Samples)%Rate; pending=Samples; }
            while(pending>=Samples)
            {
                bool ready=mic.GetData(capture,offset);
                offset=(offset+Samples)%Rate;
                pending-=Samples;
                if(!ready || peers.Count==0) continue;
                Put(frame,12,++sequence);
                for(int i=0;i<Samples;i++)
                {
                    short sample=(short)(Math.Clamp(capture[i],-1f,1f)*32767);
                    frame[Header+2*i]=(byte)sample;
                    frame[Header+2*i+1]=(byte)(sample>>8);
                }
                foreach(var peer in peers) socket.SendTo(frame,peer.address);
            }
        }
        public void Tune()
        {
            Close();
            int choice=rng.Next(Titles.Length-1);
            track=track<0?rng.Next(Titles.Length):choice>=track?choice+1:choice;
            player.clip=Resources.Load<AudioClip>("Classics/"+track.ToString("D2"));
            if(!player.clip) { Note="曲目加载失败"; return; }
            Music=true;
            player.volume=.38f;
            player.Play();
            nextTrack=Time.unscaledTime+3;
        }
        public void Tick(bool guide)
        {
            if(Music)
            {
                player.volume=Mathf.MoveTowards(player.volume,guide?.065f:.38f,Time.unscaledDeltaTime);
                if(!player.isPlaying && Time.unscaledTime>nextTrack && !AudioListener.pause) Tune();
            }
            if(!Connected) return;
            try { Network(Time.unscaledTime); }
            catch(SocketException e) when(e.SocketErrorCode==SocketError.WouldBlock) {}
            catch(Exception e) { Fail(e); }
        }
        public void Close()
        {
            Note="";
            Silence();
            socket?.Dispose();
            socket=null;
#if UNITY_ANDROID && !UNITY_EDITOR
            if(wifiLock!=null)
            {
                if(wifiLock.Call<bool>("isHeld")) wifiLock.Call("release");
                wifiLock.Dispose();
                wifiLock=null;
            }
#endif
            speaker.Stop();
            lock(sync) peers.Clear();
            player.Stop();
            player.clip=null;
            Music=false;
        }
        public void Dispose()
        {
            Close();
            UnityEngine.Object.Destroy(receiver);
        }
    }

    public sealed partial class CommanderBridge
    {
        CabinRadio radio;
        bool radioPanel;
        string digits="";
        void RadioPanel()
        {
            ui.Frame(0,0,.788f,.844f);
            ui.Label(0,.355f,"宇宙电台     /     "+(radio.Music?"音乐电台":"局域网语音"),.033f,BridgePanel.Aqua);
            ui.Label(0,.287f,radio.Status,.024f,BridgePanel.Gold);
            ui.Label(-.149f,.206f,digits.PadRight(6,'_'),.036f,BridgePanel.Paper);
            if(ui.Button(.191f,.208f,.251f,.062f,"搜索并加入",false,CabinRadio.Valid(digits))) radio.Join(digits);
            for(int i=0;i<12;i++)
            {
                string key=i==9?"退格":i==10?"0":i==11?"清空":(i+1).ToString();
                if(!ui.Button(-.271f+i%3*.125f,.112f-i/3*.084f,.107f,.07f,key,false,
                    i==9 || i==11?digits.Length>0:digits.Length<6)) continue;
                digits=i==9?digits[..^1]:i==11?"":digits+key;
            }
            if(ui.Button(.191f,.112f,.268f,.07f,radio.Sending?"关闭话筒":"开启话筒",radio.Sending,radio.Connected)) radio.ToggleMic();
            if(ui.Button(.191f,.028f,.268f,.07f,"自动搜索",radio.Music)) radio.Tune();
            if(ui.Button(.191f,-.056f,.268f,.07f,"下一首",false,radio.Music)) radio.Tune();
            if(ui.Button(.191f,-.14f,.268f,.07f,"关闭电台",false,radio.Connected || radio.Music)) radio.Close();
            ui.Label(0,-.233f,radio.Note!=""?radio.Note:"输入六位数字加入同频对话   /   自动搜索播放 50 首古典乐",.021f,BridgePanel.Paper);
            if(ui.Button(0,-.334f,.35f,.081f,"返回驾驶",true) || input.cancel)
            {
                radioPanel=false;
                input.Reset();
            }
        }
    }
}
