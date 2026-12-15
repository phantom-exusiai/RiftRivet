using System.Collections;
using UnityEngine;

namespace RiftRivet
{
    public class GameplayFlow : MonoBehaviour
    {
        [SerializeField] Hangar hangar;
        [SerializeField] GameObject wormhole;
        Expedition current;

        void Awake()
        {
            if (!hangar || DesktopRunCheck.Enabled || FleetReview.Active) return;
            hangar.gameObject.SetActive(false);
            gameObject.AddComponent<CommanderBridge>();
        }

        public bool Depart(Blueprint ship, bool trial, int tier = 0)
        {
            if (current || hangar.Launching || !hangar.isActiveAndEnabled) return false;
            var loadout = ship.Copy();
            hangar.BeginLaunch();
            StartCoroutine(LaunchFlight(loadout, trial, tier));
            return true;
        }

        IEnumerator LaunchFlight(Blueprint ship, bool trial, int tier)
        {
            float elapsed = 0;
            while (elapsed < Hangar.LaunchDuration)
            {
                yield return null;
                elapsed += Mathf.Min(Time.unscaledDeltaTime, .1f);
                hangar.PresentLaunch(elapsed);
            }
            // Render one fully covered dock frame before switching cameras.
            yield return null;
            hangar.EndLaunch();
            hangar.gameObject.SetActive(false);
            wormhole.SetActive(true);
            var session = new GameObject("ExpeditionSession");
            session.transform.SetParent(wormhole.transform, false);
            current = session.AddComponent<Expedition>();
            current.Begin(ship, trial, hangar.Store, tier, DesktopRunCheck.Enabled ? 418 : (int?)null, fromDock: true);
        }

        Coroutine extraction;

        internal void StartExtraction(Expedition session)
        {
            if (current == session && extraction == null)
                extraction = StartCoroutine(ExtractFlight(session));
        }

        IEnumerator ExtractFlight(Expedition session)
        {
            yield return session.LeaveThroughBeacon();
            wormhole.SetActive(false);
            hangar.gameObject.SetActive(true);
            hangar.BeginLaunch();
            float elapsed = Hangar.LaunchDuration;
            while (elapsed > 0)
            {
                hangar.PresentLaunch(elapsed, arriving: true);
                yield return null;
                elapsed -= Mathf.Min(Time.unscaledDeltaTime, .1f);
            }
            hangar.EndLaunch();
            hangar.DockedReceipt = session;
            extraction = null;
        }

        void OnDisable()
        {
            StopAllCoroutines();
            extraction = null;
            if (hangar && hangar.Launching) hangar.EndLaunch();
        }

        public void ReturnToHangar()
        {
            if (!current) return;
            if (extraction != null)
            {
                StopCoroutine(extraction);
                extraction = null;
                if (hangar.Launching) hangar.EndLaunch();
            }
            hangar.DockedReceipt = null;
            current.gameObject.SetActive(false);
            Destroy(current.gameObject);
            current = null;
            wormhole.SetActive(false);
            hangar.gameObject.SetActive(true);
        }
    }
}
