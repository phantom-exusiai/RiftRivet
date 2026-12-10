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

        GameObject primaryBeacon;
        GameObject NearestBeacon => extraGate &&
            (Player.transform.position - extraGate.transform.position).sqrMagnitude <
            (Player.transform.position - primaryBeacon.transform.position).sqrMagnitude ? extraGate : primaryBeacon;
        Vector3 approachStart, approachEnd, approachScale, approachEye;
        bool leavingField;

        void DrawGateDestination(GameObject beacon)
        {
            var at = view.WorldToScreenPoint(beacon.transform.position + Vector3.back * 3.9f);
            if (at.z <= 0) return;
            float x = at.x / Scale, y = (Screen.height - at.y) / Scale;
            var tag = new Rect(x-84,y,168,24);
            if (x < 84 || x > W-84 || y < 0 || y > H-24 ||
                tag.Overlaps(new Rect(14,14,305,58)) || tag.Overlaps(new Rect(W-236,14,222,Near ? 112 : 72)) ||
                tag.Overlaps(new Rect(14,H-140,354,126)) || tag.Overlaps(new Rect(W-318,H-124,304,110)) ||
                (showControls && tag.Overlaps(HelpArea)) || tag.Overlaps(new Rect((W-310)/2,H-70,310,56))) return;
            Fill(new Rect(x-84,y,168,24), new Color(.08f,.042f,.06f,.86f));
            Label(new Rect(x-75,y,155,24), $"虫洞入口  ·  第 {depth+1} 层", 14, new Color(1,.82f,.58f));
        }

        internal IEnumerator LeaveThroughBeacon()
        {
            leavingField = true;
            var ship = Player.transform;
            var start = ship.position;
            var beacon = NearestBeacon.transform.position;
            var portal = NearestBeacon.GetComponentInChildren<WormholeVeil>();
            var entry = portal.transform.position;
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
                portal.ShowEntrance(entry, Mathf.Lerp(3.65f, cover, engulf), 1, engulf, elapsed / duration, view.orthographicSize);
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
            if (deeper)
            {
                approachStart = Player.transform.position;
                approachEnd = NearestBeacon.GetComponentInChildren<WormholeVeil>().transform.position;
                approachScale = Player.transform.localScale;
                approachEye = view.transform.position;
            }
            nextFoe = 0;
            transitTime = deeper ? 0 : WormholeVeil.Handoff;
            transitScreen.Show(transitTime);
        }

        void AdvanceTransit(float dt)
        {
            transitTime += dt / (swapField ? 1.58f : TransitDuration);
            if (swapField)
            {
                float t = Mathf.SmoothStep(0, 1, transitTime / WormholeVeil.Handoff);
                Player.transform.position = Vector3.Lerp(approachStart, approachEnd, t);
                Player.transform.localScale = approachScale * Mathf.Lerp(1, .04f, t);
                view.transform.position = Vector3.Lerp(approachEye,
                    new Vector3(approachEnd.x, approachEye.y, approachEnd.z), t);
            }
            if (swapField && transitTime >= WormholeVeil.Handoff)
            {
                swapField = false;
                Player.transform.position = approachStart;
                Player.transform.localScale = approachScale;
                view.transform.position = approachEye;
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
