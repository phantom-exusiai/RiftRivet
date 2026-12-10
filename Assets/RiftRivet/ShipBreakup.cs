using UnityEngine;

namespace RiftRivet
{
    public sealed class ShipBreakup : MonoBehaviour
    {
        struct Fragment
        {
            public Transform part;
            public Vector3 scale, velocity, spin;
            public float release, lifetime;
        }

        Fragment[] fragments;
        Vector3 momentum;
        float age, duration;

        internal void Begin(Vector3 flight, bool heavy)
        {
            momentum = flight;
            var sections = GetComponentsInChildren<LODGroup>();
            fragments = new Fragment[sections.Length];
            for (int i = 0; i < sections.Length; i++)
            {
                var part = sections[i].transform;
                var offset = part.position - transform.position;
                var debrisAxis = Quaternion.Euler(0, i * 137.5f, 0) * transform.forward;
                bool hull = part.parent == transform;
                part.SetParent(transform, true);
                float lifetime = (heavy ? 1.7f : 1.25f) + .09f * (i % 4);
                fragments[i] = new Fragment {
                    part = part, scale = part.localScale,
                    velocity = (offset.normalized + debrisAxis * .45f) * (hull ? .65f : 3.2f),
                    spin = (debrisAxis + Vector3.up * .65f) * (hull ? 48 : 120 + i * 9),
                    release = hull ? .04f : .035f * (i % 5), lifetime = lifetime
                };
                duration = Mathf.Max(duration, lifetime);
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            age += dt;
            if (age >= duration) { Destroy(gameObject); return; }
            transform.position += momentum * dt;
            for (int i = 0; i < fragments.Length; i++)
            {
                ref var f = ref fragments[i];
                if (age < f.release || !f.part.gameObject.activeSelf) continue;
                if (age >= f.lifetime) { f.part.gameObject.SetActive(false); continue; }
                f.part.position += f.velocity * dt;
                f.part.Rotate(f.spin * dt, Space.World);
                float fade = Mathf.InverseLerp(.65f * f.lifetime, f.lifetime, age);
                f.part.localScale = f.scale * (1 - Mathf.SmoothStep(0, 1, fade));
            }
        }
    }
}
