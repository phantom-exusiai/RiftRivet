using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace RiftRivet
{
    // Measure contiguous samples only. Never treat missing GPU timestamps as zero.
    public sealed class HeadsetTimings
    {
        const float Warmup=10, Window=60;
        readonly List<XRDisplaySubsystem> displays=new();
        readonly List<float> cpu=new(5400), gpu=new(5400);
        readonly FrameTiming[] timings=new FrameTiming[1];
        string stage;
        float elapsed;
        int frames;
        public void Observe(string scenario)
        {
            if (!BridgeInput.Headset) return;
            if (stage!=scenario)
            {
                stage=scenario;
                elapsed=0;
                frames=0;
                cpu.Clear(); gpu.Clear();
                SubsystemManager.GetSubsystems(displays);
            }
            if(stage==null || elapsed>=Window+Warmup) return;
            elapsed+=Time.unscaledDeltaTime;
            if(elapsed<Warmup) return;
            frames++;
            FrameTimingManager.CaptureFrameTimings();
            bool valid=FrameTimingManager.GetLatestTimings(1,timings)>0;
            if(valid && timings[0].cpuFrameTime>0) cpu.Add((float)timings[0].cpuFrameTime);
            if(valid && timings[0].gpuFrameTime>0) gpu.Add((float)timings[0].gpuFrameTime);
            else if(displays.Count>0 && displays[0].TryGetAppGPUTimeLastFrame(out float seconds) && seconds>0)
                gpu.Add(seconds*1000);
            if(elapsed>=Window+Warmup)
                Debug.Log($"RiftRivet {SystemInfo.deviceModel} {SystemInfo.operatingSystem} build={Application.version} quality={QualitySettings.GetQualityLevel()} {stage} frames={frames} CPU {Result(cpu)} GPU {Result(gpu)}");
        }
        static string Result(List<float> samples)
        {
            if(samples.Count==0) return "unavailable";
            samples.Sort();
            float p95=samples[Mathf.CeilToInt(samples.Count*.95f)-1];
            return $"n={samples.Count} p95={p95:F2}ms delta={p95-1000f/72:+0.00;-0.00;0}ms";
        }
    }
}
