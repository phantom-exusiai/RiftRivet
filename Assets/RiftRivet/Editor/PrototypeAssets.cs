using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RiftRivet.Editor
{
    public static class PrototypeAssets
    {
        const string Folder = "Assets/RiftRivet/Resources/Parts/";
        static Material MaterialFor(string name, Color color)
        {
            string path = Folder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
        public static void Generate()
        {
            var steel = MaterialFor("Titanium", new Color(.32f, .46f, .55f));
            var glass = MaterialFor("Canopy", new Color(.03f, .60f, .70f));
            var trim = MaterialFor("Beacon", new Color(1, .56f, .12f));
            foreach (var p in Catalog.Data.parts)
            {
                var root = new GameObject("P" + p.id + " " + p.name);
                var box = root.AddComponent<BoxCollider>(); box.size = p.size;
                box.center = p.kind == "Hull" ? Vector3.zero : Vector3.up * p.size.y * .5f;
                void Piece(string label, PrimitiveType primitive, Vector3 norm, Vector3 scale, Material mat)
                {
                    var mesh = GameObject.CreatePrimitive(primitive); mesh.name = label;
                    Object.DestroyImmediate(mesh.GetComponent<Collider>());
                    mesh.transform.SetParent(root.transform, false);
                    mesh.transform.localPosition = box.center + Vector3.Scale(norm, p.size);
                    mesh.transform.localScale = Vector3.Scale(scale, p.size);
                    mesh.GetComponent<Renderer>().sharedMaterial = mat;
                }
                bool rounded = p.kind == "Cockpit" || p.kind == "Engine" || p.id == "38";
                Piece("Body", rounded ? PrimitiveType.Sphere : PrimitiveType.Cube, Vector3.zero,
                    new Vector3(1, .75f, 1), p.kind == "Cockpit" ? glass : steel);
                Piece("Forward +Z", PrimitiveType.Cube, new Vector3(0, .36f, .32f), new Vector3(.22f, .23f, .28f), trim);
                if (p.kind == "Engine" || p.kind == "Main" || p.kind == "Either")
                {
                    int barrels = p.id == "18" || p.id == "13" ? 2 : 1;
                    for (int i = 0; i < barrels; i++) Piece("Emitter", PrimitiveType.Sphere,
                        new Vector3(barrels == 1 ? 0 : (i - .5f) * .52f, 0, p.kind == "Engine" ? -.4f : .4f),
                        new Vector3(.42f, .64f, .22f), glass);
                }
                new GameObject("Mount").transform.SetParent(root.transform, false);
                if (p.kind == "Hull") foreach (var n in Yard.Sockets(p.id).Where(n => n.id != "CORE"))
                    {
                        var t = new GameObject(n.id).transform; t.SetParent(root.transform, false); t.localPosition = n.position;
                    }
                PrefabUtility.SaveAsPrefabAsset(root, Folder + "P" + p.id + ".prefab");
                Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
