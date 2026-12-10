using UnityEngine;

namespace RiftRivet
{
    public sealed class WormholeVeil : MonoBehaviour
    {
        internal const float Handoff = .45f;
        Material surface;

        internal static WormholeVeil Attach(Camera camera, bool dockEntrance = false)
        {
            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "WormholeTransit";
            var collider = screen.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            screen.transform.SetParent(camera.transform, false);
            screen.transform.localPosition = Vector3.forward * (camera.nearClipPlane + 1);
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
