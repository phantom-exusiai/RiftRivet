using UnityEngine;

namespace RiftRivet
{
    public sealed class WormholeVeil : MonoBehaviour
    {
        internal const float Handoff = .45f;
        Material surface;

        internal static WormholeVeil Attach(Camera camera, bool dockEntrance = false)
        {
            var veil = Create(camera.transform, dockEntrance);
            veil.transform.localPosition = Vector3.forward * (camera.nearClipPlane + 1);
            return veil;
        }

        internal static WormholeVeil FieldEntrance(Transform beacon)
        {
            var veil = Create(beacon, true);
            veil.name = "SectorAperture";
            veil.transform.localRotation = Quaternion.Euler(90, 0, 0);
            veil.surface.SetFloat("_FieldEntrance", 1);
            veil.ShowEntrance(beacon.position + Vector3.down * 1.3f, 3.65f, 1, 0, 0, 1);
            return veil;
        }

        static WormholeVeil Create(Transform parent, bool dockEntrance)
        {
            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "WormholeTransit";
            var collider = screen.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            screen.transform.SetParent(parent, false);
            var veil = screen.AddComponent<WormholeVeil>();
            veil.surface = new Material(Resources.Load<Shader>("WormholeTransit"));
            if (dockEntrance)
            {
                veil.surface.SetFloat("_WorldGate", 1);
                veil.surface.SetInt("_DepthTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
                // Draw behind the ship's transparent exhaust and in front of the distant dock scenery.
                veil.surface.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 1;
            }
            var renderer = screen.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = veil.surface;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return veil;
        }

        internal void Show(float progress)
        {
            gameObject.SetActive(true);
            surface.SetFloat("_Progress", progress);
        }

        internal void ShowEntrance(Vector3 center, float radius, float visibility, float expansion, float time, float cameraSize)
        {
            transform.position = center;
            transform.localScale = Vector3.one * (2 * radius);
            surface.SetVector("_Gate", new Vector4(visibility, expansion, Mathf.Lerp(1, radius / cameraSize, expansion), 0));
            surface.SetFloat("_Progress", time * Handoff);
        }

        void OnDestroy() { if (surface) Destroy(surface); }
    }
}
