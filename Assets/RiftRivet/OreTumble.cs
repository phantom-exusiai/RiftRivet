using UnityEngine;

namespace RiftRivet
{
    public sealed class OreTumble : MonoBehaviour
    {
        Vector3 axis;
        float degreesPerSecond;
        Expedition field;

        void Awake()
        {
            var position = transform.localPosition;
            float phase = position.x * .73f + position.z * 1.17f;
            axis = new Vector3(Mathf.Cos(phase), .7f, Mathf.Sin(phase)).normalized;
            degreesPerSecond = Mathf.Lerp(7f, 15f, Mathf.Repeat(phase * .27f, 1f));
            field = GetComponentInParent<Expedition>();
        }

        void Update()
        {
            if (field && field.Paused) return;
            transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
