using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiftRivet
{
    internal static class WorkbenchOutline
    {
        static Material mask, edge;
        static readonly int PixelOffset = Shader.PropertyToID("_PixelOffset");
        static readonly Vector2[] Offsets = {
            Vector2.zero, new Vector2(-1,-1), new Vector2(-1,1), new Vector2(1,-1), new Vector2(1,1)
        };

        internal static void Attach(Transform part,Color? tint=null)
        {
            if (!mask)
            {
                var shader = Resources.Load<Shader>("Dock/WorkbenchOutline");
                mask = new Material(shader) { renderQueue = 2970 };
                mask.SetInt("_ColorMask", 0);
                mask.SetInt("_StencilPass", (int)StencilOp.Replace);
                edge = new Material(shader) { renderQueue = 2971 };
                edge.SetInt("_StencilComp", (int)CompareFunction.NotEqual);
            }

            var copies = new Dictionary<Renderer, List<Renderer>>();
            foreach (var source in part.GetComponentsInChildren<MeshRenderer>())
            {
                if (!source.enabled || !source.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                var mesh = FlightArt.OutlineMesh(filter.sharedMesh);
                var passes = new List<Renderer>(Offsets.Length);
                copies.Add(source, passes);
                foreach (var offset in Offsets)
                {
                    var overlay = new GameObject("SelectionContour");
                    overlay.layer = source.gameObject.layer;
                    overlay.transform.SetParent(source.transform, false);
                    overlay.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = overlay.AddComponent<MeshRenderer>();
                    var materials = new Material[mesh.subMeshCount];
                    System.Array.Fill(materials, offset == Vector2.zero ? mask : edge);
                    renderer.sharedMaterials = materials;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    var parameters = new MaterialPropertyBlock();
                    if(tint.HasValue) parameters.SetColor("_EdgeColor",tint.Value);
                    parameters.SetVector(PixelOffset, new Vector4(offset.x, offset.y, 0, 0));
                    renderer.SetPropertyBlock(parameters);
                    passes.Add(renderer);
                }
            }

            // The contour must use the same silhouette as the LOD currently on screen.
            foreach (var group in part.GetComponentsInChildren<LODGroup>())
            {
                var levels = group.GetLODs();
                for (int i = 0; i < levels.Length; i++)
                {
                    var renderers = new List<Renderer>(levels[i].renderers);
                    foreach (var source in levels[i].renderers)
                        if (source && copies.TryGetValue(source, out var passes)) renderers.AddRange(passes);
                    levels[i].renderers = renderers.ToArray();
                }
                group.SetLODs(levels);
            }
        }
    }
}
