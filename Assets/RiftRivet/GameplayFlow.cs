using UnityEngine;

namespace RiftRivet
{
    public class GameplayFlow : MonoBehaviour
    {
        [SerializeField] Hangar hangar;
        [SerializeField] GameObject wormhole;
        Expedition current;

        public bool Depart(Blueprint ship, bool trial)
        {
            if (current || !hangar.isActiveAndEnabled) return false;
            hangar.Cancel();
            hangar.gameObject.SetActive(false);
            wormhole.SetActive(true);
            var session = new GameObject("当次远征");
            session.transform.SetParent(wormhole.transform, false);
            current = session.AddComponent<Expedition>();
            current.Begin(ship, trial, hangar.Store);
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
