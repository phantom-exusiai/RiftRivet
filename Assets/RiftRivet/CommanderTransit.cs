using UnityEngine;

namespace RiftRivet
{
    public sealed partial class CommanderBridge
    {
        enum Crossing { None, Launch, Gate, Return }
        Crossing crossing;
        WormholeVeil tunnel, launchGate;
        float elapsed;
        int destination;
        bool handedOff;
        Vector3 origin;
        Quaternion orientation;
        float departureScale;
        bool Launching => crossing==Crossing.Launch && !handedOff;

        void Cross(Crossing kind,int gate=-1)
        {
            if(!tunnel)
            {
                tunnel=WormholeVeil.Attach(eye,stellar:true);
                launchGate=WormholeVeil.Attach(eye,true,true);
                launchGate.transform.SetParent(station,false);
                launchGate.gameObject.SetActive(false);
            }
            crossing=kind;
            StopTour();
            visited=-1;
            sound.Cue(kind==Crossing.Launch?"Ignite":"Fold",.56f);
            destination=gate;
            elapsed=0;
            handedOff=false;
            input.Reset();
            cruise=0;
            chart?.ResetSteering();
            if(kind!=Crossing.Launch) return;
            // Launch from the moved ship, but centre the gate and cockpit on the pilot.
            var shipPosition=bench.position;
            station.SetPositionAndRotation(center,facing);
            bench.position=shipPosition;
            origin=bench.localPosition;
            orientation=shipRoot.localRotation;
            departureScale=shipRoot.localScale.x;
            foreach(var socket in anchors) if(socket) socket.gameObject.SetActive(false);
            foreach(var engine in engines) engine.enabled=false;
            launchGate.gameObject.SetActive(true);
        }

        void Transit(float dt)
        {
            elapsed+=dt;
            float t=Mathf.Clamp01(elapsed/(crossing==Crossing.Launch?2.65f:1.25f));
            bool launch=crossing==Crossing.Launch;
            if(Launching)
            {
                float turn=Mathf.SmoothStep(0,1,t*5);
                float travel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.20f,.54f,t));
                float engulf=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,.70f,t));
                Vector3 gate=new Vector3(0,.26f*(1-engulf),2.35f);
                float radius=Mathf.Lerp(.34f,1.24f,turn)+2.8f*engulf;
                launchGate.ShowEntrance(station.TransformPoint(gate),radius,turn,engulf,t,1);
                launchGate.transform.rotation=station.rotation;
                bench.localPosition=Vector3.Lerp(origin,gate,travel);
                shipRoot.localRotation=Quaternion.Slerp(orientation,Quaternion.Euler(-11,0,0),turn);
                shipRoot.localScale=Vector3.one*Mathf.Lerp(departureScale,.002f,travel*travel);
                foreach(var engine in engines) engine.SetLoad(.45f+.54f*turn,Vector3.zero,true);
            }
            if(launch) t=Mathf.InverseLerp(.50f,1,t);
            tunnel.Show(t);
            if(!handedOff && t>=WormholeVeil.Handoff)
            {
                handedOff=true;
                launchGate.gameObject.SetActive(false);
                waypoint=0;
                if(crossing==Crossing.Launch)
                {
                    chart=new StarChart(System.Environment.TickCount,!Data.navigated);
                    Place();
                    BridgeInput.Passthrough(false);
                }
                else if(crossing==Crossing.Return) Dock();
                else if(destination==StarChart.Warp)
                {
                    bool jumped=chart.Jump();
                    waypoint=jumped?StarChart.FirstSight+chart.Featured:StarChart.Warp;
                    arrival=jumped?"跃迁完成   /   "+StarChart.Skies[chart.sector]:"跃迁失败，请重新靠近跃迁虫洞";
                    arrivalUntil=Time.unscaledTime+5;
                    sound.Cue(jumped?"Scan":"Deny");
                }
                else
                {
                    if(!Data.navigated) store.Change(p=>p.navigated=true);
                    radio.Silence();
                    battle=new CommanderBattle(Data,destination,System.Environment.TickCount);
                    battle.Shot+=FireEffect;
                    auto=true;
                }
            }
            if(t<1) return;
            crossing=Crossing.None;
            tunnel.gameObject.SetActive(false);
            input.Reset();
        }
    }
}
