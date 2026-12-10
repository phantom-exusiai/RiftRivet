using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RiftRivet
{
    public static class DeckView
    {
        public static readonly Color Cyan = new Color(.13f, .88f, .91f), Gold = new Color(1, .69f, .25f);
        static Material unlit;
        public static GameObject Marker(Transform parent, string label, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type); go.name = label;
            var col = go.GetComponent<Collider>(); col.enabled = false; Object.Destroy(col);
            go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localScale = scale;
            if (!unlit) unlit = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            go.GetComponent<Renderer>().sharedMaterial = unlit; Tint(go, color);
            return go;
        }
        public static void Tint(GameObject go, Color color)
        {
            var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", color);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.SetPropertyBlock(block);
        }
        public static GameObject Model(Transform parent, Socket node, Mount m)
        {
            var p = Catalog.Find(m.part); if (p == null || node == null) return null;
            var go = Object.Instantiate(Resources.Load<GameObject>(p.model), parent, false);
            go.name = m.socket; go.transform.localPosition = Yard.Origin(node, m);
            go.transform.localRotation = Quaternion.Euler(0, m.yaw, 0);
            if (m.variant != 0) Tint(go, Gold);
            return go;
        }
        public static GameObject Ship(Blueprint ship, Transform parent)
        {
            var root = new GameObject(ship.name); root.transform.SetParent(parent, false); var nodes = Yard.Sockets(ship.Hull);
            foreach (var m in ship.mounts)
            {
                var node = nodes.FirstOrDefault(s => s.id == m.socket);
                Model(root.transform, node, m);
                if (node == null || m.socket == "CORE" || m.socket == "COCKPIT") continue;
                var end = node.position + Vector3.up * .06f;
                var start = new Vector3(0, .02f, Mathf.Clamp(end.z, -.7f, .7f));
                var strut = Marker(root.transform, "安装支架", PrimitiveType.Cube, (end + start) * .5f,
                    new Vector3(.23f, .14f, (end - start).magnitude), new Color(.22f, .34f, .41f));
                strut.transform.localRotation = Quaternion.LookRotation(end - start);
            }
            return root;
        }
        public static Camera Rig(float size, Transform parent)
        {
            var cam = new GameObject("观察相机").AddComponent<Camera>(); cam.transform.SetParent(parent, false); cam.tag = "MainCamera";
            cam.orthographic = true; cam.orthographicSize = size; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.025f, .052f, .084f); cam.gameObject.AddComponent<AudioListener>();
            var light = new GameObject("甲板照明").AddComponent<Light>(); light.transform.SetParent(parent, false); light.type = LightType.Directional;
            light.intensity = 2; light.transform.rotation = Quaternion.Euler(45, -30, 0);
            RenderSettings.ambientLight = new Color(.65f, .72f, .8f);
            var rng = new System.Random(519);
            var stars = new ParticleSystem.Particle[620];
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].position = new Vector3((float)(rng.NextDouble() - .5) * 150, -3, (float)(rng.NextDouble() - .5) * 150);
                stars[i].startSize = .045f + (float)rng.NextDouble() * .1f;
                stars[i].startColor = new Color(.45f, .70f, .85f); stars[i].randomSeed = (uint)(i + 1); stars[i].remainingLifetime = stars[i].startLifetime = 99999;
            }
            var ps = new GameObject("星图").AddComponent<ParticleSystem>(); ps.transform.SetParent(parent, false); ps.Stop(); var em = ps.emission; em.enabled = false;
            var main = ps.main; main.maxParticles = stars.Length; main.startSpeed = 0; ps.Play(); ps.SetParticles(stars, stars.Length);
            if (!unlit) unlit = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = unlit;
            return cam;
        }
    }
    public abstract class ConsoleScreen : MonoBehaviour
    {
        protected float Scale => Mathf.Min(Screen.width / 1060f, Screen.height / 645f);
        protected float W => Screen.width / Scale;
        protected float H => Screen.height / Scale;
        protected void BeginUI()
        {
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
            GUI.skin.button.fontSize = 15; GUI.skin.label.fontSize = 15; GUI.skin.textField.fontSize = 16;
            GUI.backgroundColor = new Color(.48f, .72f, .83f); GUI.contentColor = Color.white;
        }
        protected static void Panel(Rect r) { GUI.Box(r, ""); GUILayout.BeginArea(new Rect(r.x + 10, r.y + 7, r.width - 20, r.height - 14)); }
        protected static void Heading(string s) { GUI.contentColor = DeckView.Cyan; GUILayout.Label(s); GUI.contentColor = Color.white; }
        protected static bool Button(string s) => GUILayout.Button(s, GUILayout.MinHeight(25));
    }
}
