using UnityEngine;

namespace RiftRivet
{
    public partial class Hangar
    {
        internal const float LaunchDuration = 2.86f;
        internal bool Launching { get; private set; }
        const float FramedTime = .62f;
        const float ReleaseTime = 1.40f;
        const float EntryTime = 2.24f;
        float launchUiAlpha;
        Vector3 berth, entrance, cameraAtRest, shipScale;
        Quaternion dockRotation;
        EngineGlow[] launchJets;
        WormholeVeil launchVeil;
        Material dockScenery;
        static readonly int EyeOffset = Shader.PropertyToID("_EyeOffset");

        static readonly int FramingScale = Shader.PropertyToID("_FramingScale");
        const float GateRadius = 1.23f;

        void PlaceStargate()
        {
            var away = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            entrance = transform.position + away * 2.45f + Vector3.up * .24f;
            launchVeil = WormholeVeil.Attach(view, dockEntrance: true);
            launchVeil.gameObject.name = "DockStargate";
            ResetStargate();
        }

        void ResetStargate()
        {
            launchVeil.ShowEntrance(entrance, GateRadius, 0, 0, 0, view.orthographicSize);
        }

        internal void BeginLaunch()
        {
            Cancel();
            EndMouseOrbit();
            Launching = true;
            berth = display.transform.position;
            dockRotation = display.transform.rotation;
            shipScale = display.transform.localScale;
            cameraAtRest = view.transform.position;
            launchJets = display.GetComponentsInChildren<EngineGlow>();
            foreach (var jet in launchJets) jet.enabled = false;
            PresentLaunch(0);
        }

        internal void PresentLaunch(float elapsed, bool arriving = false)
        {
            launchUiAlpha = arriving ? 0 : 1 - Mathf.SmoothStep(0, 1, elapsed / .27f);
            float align = Mathf.SmoothStep(0, 1, elapsed / .78f);
            float release = Mathf.InverseLerp(ReleaseTime, EntryTime, elapsed);
            float travel = release * release;
            Vector3 lifted = berth + Vector3.up * (.26f * align);
            Quaternion heading = Quaternion.LookRotation(arriving ? lifted - entrance : entrance - lifted);
            display.transform.rotation = Quaternion.Slerp(dockRotation, heading, align);
            display.transform.position = Vector3.Lerp(lifted, entrance, travel);
            // Orthographic projection needs an explicit recession cue as the ship enters the throat.
            display.transform.localScale = shipScale * Mathf.Lerp(1, .015f, Mathf.SmoothStep(0, 1, travel));
            if (display.activeSelf != (elapsed < EntryTime)) display.SetActive(elapsed < EntryTime);
            foreach (var jet in launchJets) jet.SetLoad(Mathf.Lerp(.22f, 1, align), Vector3.zero, false);

            // Pan parallel to the image plane until the entrance lies on the camera's central ray.
            Vector3 offset = Vector3.ProjectOnPlane(entrance - cameraAtRest, view.transform.forward);
            float frame = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / FramedTime));
            view.transform.position = cameraAtRest + offset * frame;
            // Crop toward the top of the painting so its far wall follows the gate during framing.
            var image = dockScenery.mainTexture;
            float paintingHeight = 2 * view.orthographicSize * Mathf.Max(1, view.aspect * image.height / image.width);
            float gateHeight = Vector3.Dot(offset, view.transform.up) / paintingHeight;
            float crop = (.5f - gateHeight) / (.5f - gateHeight * (1 - frame));
            dockScenery.SetFloat(FramingScale, crop);
            float open = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(FramedTime, 1.30f, elapsed));
            float engulf = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(EntryTime, LaunchDuration, elapsed));
            // Follow the lift, then move the viewpoint down the bay with the accelerating ship.
            float lift = .007f * frame + .017f * travel + .004f * engulf;
            float advance = .024f * frame + .102f * travel + .022f * engulf;
            dockScenery.SetVector(EyeOffset, new Vector4(0, lift, advance, 0));
            float fillRadius = view.orthographicSize * Mathf.Sqrt(1 + view.aspect * view.aspect) * 1.38f;
            float radius = Mathf.Lerp(GateRadius / crop, fillRadius, engulf);
            launchVeil.ShowEntrance(entrance, radius, open, engulf, elapsed / LaunchDuration, view.orthographicSize);
        }

        internal void EndLaunch()
        {
            display.transform.SetPositionAndRotation(berth, dockRotation);
            display.transform.localScale = shipScale;
            display.SetActive(true);
            view.transform.position = cameraAtRest;
            dockScenery.SetVector(EyeOffset, Vector4.zero);
            dockScenery.SetFloat(FramingScale, 1);
            foreach (var jet in launchJets)
            {
                jet.SetLoad(.22f, Vector3.zero, false);
                jet.enabled = true;
            }
            ResetStargate();
            Launching = false;
        }
    }
}
