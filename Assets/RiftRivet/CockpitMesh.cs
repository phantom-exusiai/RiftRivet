using UnityEngine;
using UnityEngine.Rendering;

namespace RiftRivet
{
    // Only the cockpit for the selected hull is bound. Start loading in the hangar,
    // while the player is still at the assembly table.
    sealed class CockpitMesh : System.IDisposable
    {
        readonly MeshFilter frame;
        readonly Material instruments;
        readonly int speedId=Shader.PropertyToID("_Speed"), bearingId=Shader.PropertyToID("_Bearing");
        ResourceRequest pending;
        int tier=-1;

        public CockpitMesh(Transform parent)
        {
            var node=new GameObject("CockpitFrame");
            node.transform.SetParent(parent,false);
            node.SetActive(false);
            frame=node.AddComponent<MeshFilter>();
            instruments=new Material(Resources.Load<Shader>("FlightCabin"));
            var renderer=node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=instruments;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }

        public void Display(int rank,bool sailing,float speed,float bearing)
        {
            if(tier!=rank)
            {
                tier=rank;
                pending=Resources.LoadAsync<Mesh>("Cabins/CabinTier"+tier);
            }
            if(pending!=null && pending.isDone)
            {
                frame.sharedMesh=(Mesh)pending.asset;
                pending=null;
            }
            if(frame.gameObject.activeSelf!=sailing) frame.gameObject.SetActive(sailing);
            if(!sailing) return;
            instruments.SetFloat(speedId,speed);
            instruments.SetFloat(bearingId,bearing);
        }

        // Imported meshes are owned by Unity, only the per-ship material is transient.
        public void Dispose() => Object.Destroy(instruments);
    }
}
