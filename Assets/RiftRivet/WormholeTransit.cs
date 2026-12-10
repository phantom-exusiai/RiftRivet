using System.Collections;
using UnityEngine;

namespace RiftRivet
{
    public partial class Expedition
    {
        const float TransitDuration = 1.15f;
        WormholeVeil transitScreen;
        float transitTime;
        bool swapField;
        int nextFoe;
        public bool InTransit => transitScreen && transitScreen.gameObject.activeSelf;

        bool leavingField;

        internal IEnumerator LeaveThroughBeacon()
        {
            leavingField = true;
            var ship = Player.transform;
            var start = ship.position;
            var beacon = Gate;
            if (extraGate && (start - extraGate.transform.position).sqrMagnitude < (start - Gate).sqrMagnitude)
                beacon = extraGate.transform.position;
            var entry = beacon + Vector3.down * 1.3f;
            var portal = WormholeVeil.Attach(view, dockEntrance: true);
            portal.name = "ExtractionAperture";
            Vector3 cameraStart = view.transform.position;
            Vector3 cameraEnd = new Vector3(beacon.x, cameraStart.y, beacon.z);
            Quaternion initialRotation = ship.rotation;
            Quaternion dive = Quaternion.LookRotation((entry - start).normalized, ship.forward);
            Vector3 scale = ship.localScale;
            float initialSize = view.orthographicSize;
            const float duration = 1.95f;
            float elapsed = 0;
            while (true)
            {
                float aim = Mathf.SmoothStep(0, 1, elapsed / .72f);
                float travel = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.58f, 1.40f, elapsed));
                float engulf = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.40f, duration, elapsed));
                view.transform.position = Vector3.Lerp(cameraStart, cameraEnd, aim);
                view.orthographicSize = Mathf.Lerp(initialSize, initialSize * .57f, aim);
                ship.rotation = Quaternion.Slerp(initialRotation, dive, aim);
                ship.position = Vector3.Lerp(start, entry, travel);
                ship.localScale = scale * Mathf.Lerp(1, .015f, travel);
                if (travel >= 1 && Player.activeSelf) Player.SetActive(false);
                float cover = view.orthographicSize * Mathf.Sqrt(1 + view.aspect * view.aspect) * 1.38f;
                portal.ShowEntrance(entry, Mathf.Lerp(3.1f, cover, engulf), aim, engulf, elapsed / duration, view.orthographicSize);
                if (engulf > 0)
                {
                    if (!transitScreen) transitScreen = WormholeVeil.Attach(view);
                    transitScreen.Show(engulf * WormholeVeil.Handoff);
                }
                yield return null;
                if (elapsed >= duration) break;
                elapsed = Mathf.Min(duration, elapsed + Mathf.Min(Time.unscaledDeltaTime, .1f));
            }
        }

        void StartTransit(bool deeper)
        {
            if (!transitScreen) transitScreen = WormholeVeil.Attach(view);
            swapField = deeper;
            nextFoe = 0;
            transitTime = deeper ? 0 : WormholeVeil.Handoff;
            transitScreen.Show(transitTime);
        }

        void AdvanceTransit(float dt)
        {
            transitTime += dt / TransitDuration;
            if (swapField && transitTime >= WormholeVeil.Handoff)
            {
                swapField = false;
                EnterNextDepth();
                transitTime = WormholeVeil.Handoff;
            }
            if (!swapField && nextFoe <= region.count)
            {
                if (nextFoe < region.count) SpawnEncounterFoe(nextFoe);
                else SpawnResources();
                nextFoe++;
                transitTime = WormholeVeil.Handoff;
            }
            transitScreen.Show(transitTime);
            if (transitTime >= 1) transitScreen.gameObject.SetActive(false);
        }

    }
}
