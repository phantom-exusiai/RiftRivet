using UnityEngine;

namespace RiftRivet
{
    public sealed class WormholeVeil : MonoBehaviour
    {
        internal const float Handoff = .45f;
        Material surface;
        Mesh funnel;

        internal static WormholeVeil Attach(Camera camera, bool dockEntrance = false, bool stellar = false)
        {
            var veil = Create(camera.transform, dockEntrance, stellar);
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

        // The throat recedes behind the lip so lateral head motion reveals its depth.
        static Mesh Aperture()
        {
            const int count=96;
            float[] radii={0,.14f,.29f,.36f,.40f,.44f,.5f,.66f,.84f,1};
            float[] depth={.39f,.32f,.18f,.071f,.026f,0,-.009f,.013f,.036f,.052f};
            var points=new Vector3[count*radii.Length];
            var faces=new int[count*(radii.Length-1)*6];
            for(int i=0;i<radii.Length;i++)
            for(int j=0;j<count;j++)
            {
                int k=i*count+j,next=i*count+(j+1)%count;
                float a=2*Mathf.PI*j/count;
                points[k]=new Vector3(Mathf.Cos(a)*radii[i]*.5f,Mathf.Sin(a)*radii[i]*.5f,depth[i]);
                if(i==0) continue;
                int s=(k-count)*6;
                faces[s]=k; faces[s+1]=k-count; faces[s+2]=next;
                faces[s+3]=next; faces[s+4]=k-count; faces[s+5]=next-count;
            }
            return new Mesh{name="AccretionFunnel",vertices=points,triangles=faces};
        }

        static WormholeVeil Create(Transform parent, bool dockEntrance, bool stellar=false)
        {
            var screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "WormholeTransit";
            var collider = screen.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            screen.transform.SetParent(parent, false);
            var veil = screen.AddComponent<WormholeVeil>();
            veil.surface = new Material(Resources.Load<Shader>(stellar?"StellarPassage":"WormholeTransit"));
            if(stellar)
            {
                veil.surface.SetTexture("_Cloud",Resources.Load<Texture2D>("Interface/DeepNebula"));
                if(dockEntrance) screen.GetComponent<MeshFilter>().sharedMesh=veil.funnel=Aperture();
            }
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

        void OnDestroy()
        {
            if (surface) Destroy(surface);
            if (funnel) Destroy(funnel);
        }
    }
}
