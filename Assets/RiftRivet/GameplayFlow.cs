using UnityEngine;

namespace RiftRivet
{
    public class GameplayFlow : MonoBehaviour
    {
        [SerializeField] Hangar hangar;
        [SerializeField] GameObject wormhole;
        Expedition current;

        public bool Depart(Blueprint ship, bool trial, int tier = 0)
        {
            if (current || !hangar.isActiveAndEnabled) return false;
            hangar.Cancel();
            hangar.gameObject.SetActive(false);
            wormhole.SetActive(true);
            var session = new GameObject("ExpeditionSession");
            session.transform.SetParent(wormhole.transform, false);
            current = session.AddComponent<Expedition>();
            current.Begin(ship, trial, hangar.Store, tier, DesktopRunCheck.Enabled ? 418 : (int?)null);
            return true;
        }

        public void ReturnToHangar()
        {
            if (!current) return;
            current.gameObject.SetActive(false);
            Destroy(current.gameObject);
            current = null;
            wormhole.SetActive(false);
            hangar.gameObject.SetActive(true);
        }
    }
}
