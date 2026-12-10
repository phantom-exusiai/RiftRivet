using UnityEngine;

namespace RiftRivet
{
    // The remaining wreck is visual only. Its clock keeps running while the pilot chooses a reward.
    public sealed class ShipBreakup : MonoBehaviour
    {
        LODGroup[] sections;
        Vector3[] drift;
        Vector3 originalScale;
        float age;
        const float Lifetime = .68f;

        void Awake()
        {
            originalScale = transform.localScale;
            sections = GetComponentsInChildren<LODGroup>();
            drift = new Vector3[sections.Length];
            for (int i = 0; i < sections.Length; i++)
            {
                var offset = sections[i].transform.position - transform.position;
                drift[i] = (offset.normalized + Quaternion.Euler(0, i * 137, 0) * Vector3.forward * .55f) * 4;
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            age += dt;
            if (age >= Lifetime) { Destroy(gameObject); return; }
            float t = age / Lifetime;
            transform.localScale = originalScale * (1 - Mathf.SmoothStep(0, 1, t));
            for (int i = 0; i < sections.Length; i++)
            {
                var piece = sections[i].transform;
                piece.position += drift[i] * dt * (1 - t);
                piece.Rotate(Vector3.up, ((i & 1) == 0 ? 95 : -110) * dt, Space.World);
            }
        }
    }
}
