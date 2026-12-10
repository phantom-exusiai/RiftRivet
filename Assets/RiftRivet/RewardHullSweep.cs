using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiftRivet
{
    public partial class Expedition
    {
        const float HullSweepDuration=1.25f;
        static Material hullSweepMaterial;
        readonly List<(MeshRenderer source,Mesh mesh)> sweepSurfaces=new();
        readonly List<MeshRenderer> mountedSurfaces=new();
        MaterialPropertyBlock sweepProperties;
        Vector2 sweepRange;

        void PrepareHullSweep()
        {
            if(!hullSweepMaterial)
                hullSweepMaterial=new Material(Resources.Load<Shader>("RewardHullSweep"));
            sweepProperties??=new MaterialPropertyBlock();
            sweepSurfaces.Clear();
            Player.GetComponentsInChildren(false,mountedSurfaces);
            float aft=float.PositiveInfinity, fore=float.NegativeInfinity;
            foreach(var surface in mountedSurfaces)
            {
                if(!surface.enabled || !surface.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)continue;
                sweepSurfaces.Add((surface,FlightArt.OutlineMesh(filter.sharedMesh)));
                var toHull=Player.transform.worldToLocalMatrix*surface.localToWorldMatrix;
                var bounds=filter.sharedMesh.bounds;
                float center=toHull.MultiplyPoint3x4(bounds.center).z;
                var e=bounds.extents;
                float radius=Mathf.Abs(toHull.m20)*e.x+Mathf.Abs(toHull.m21)*e.y+Mathf.Abs(toHull.m22)*e.z;
                aft=Mathf.Min(aft,center-radius);
                fore=Mathf.Max(fore,center+radius);
            }
            sweepRange=new Vector2(aft,1/Mathf.Max(.01f,fore-aft));
        }

        void LateUpdate()
        {
            float elapsed=RewardDuration-rewardTime;
            if(elapsed>=HullSweepDuration || !Player || Paused || !Player.activeInHierarchy || leavingField)return;
            sweepProperties.SetMatrix("_WorldToHull",Player.transform.worldToLocalMatrix);
            sweepProperties.SetVector("_Sweep",new Vector4(sweepRange.x,sweepRange.y,elapsed/HullSweepDuration,0));
            sweepProperties.SetColor("_Glow",rewardTint);
            var draw=new RenderParams(hullSweepMaterial) {
                camera=view, matProps=sweepProperties, shadowCastingMode=ShadowCastingMode.Off,
                receiveShadows=false, lightProbeUsage=LightProbeUsage.Off
            };
            foreach(var part in sweepSurfaces)
            {
                if(!part.source || !part.source.isVisible || !part.source.enabled || !part.source.gameObject.activeInHierarchy)continue;
                draw.worldBounds=part.source.bounds;
                for(int submesh=0;submesh<part.mesh.subMeshCount;submesh++)
                    Graphics.RenderMesh(draw,part.mesh,submesh,part.source.localToWorldMatrix);
            }
        }
    }
}
