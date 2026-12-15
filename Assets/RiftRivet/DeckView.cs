using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace RiftRivet
{
    public static class DeckView
    {
        public static readonly Color Cyan = new Color(.13f, .88f, .91f), Gold = new Color(1, .69f, .25f);
        static Material unlit, starMaterial;
        public static GameObject Marker(Transform parent, string label, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type); go.name = label;
            var col = go.GetComponent<Collider>(); col.enabled = false; Object.Destroy(col);
            go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localScale = scale;
            if (!unlit) unlit = Resources.Load<Material>("FlightUnlit");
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
            var root = new GameObject("ShipAssembly"); root.transform.SetParent(parent, false); var nodes = Yard.Sockets(ship.Hull);
            foreach (var m in ship.mounts)
            {
                var node = nodes.FirstOrDefault(s => s.id == m.socket);
                var installed=Model(root.transform, node, m);
                if(installed && (m.part=="12" || m.part=="15"))
                {
                    foreach(var renderer in installed.GetComponentsInChildren<MeshRenderer>())renderer.enabled=false;
                    foreach(var location in Yard.Occupied(m))
                    {
                        var port=nodes.First(n=>n.id==location);
                        var nozzle=new GameObject();nozzle.transform.SetParent(installed.transform,false);
                        var body=Object.Instantiate(installed.transform.Find("NozzleUnit"),nozzle.transform,false);body.gameObject.SetActive(true);
                        nozzle.name=location+"_Nozzle";nozzle.transform.position=root.transform.TransformPoint(port.position+m.offset+Vector3.up*Catalog.Find(m.part).size.y*.5f);
                        nozzle.transform.localScale=Vector3.one;
                        foreach(var collider in nozzle.GetComponentsInChildren<Collider>())collider.enabled=false;
                        var bounds = body.GetComponent<MeshFilter>().sharedMesh.bounds;
                        var rear = float.PositiveInfinity;
                        for (int corner = 0; corner < 8; corner++)
                        {
                            var sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
                            var point = body.TransformPoint(bounds.center + Vector3.Scale(bounds.extents, sign));
                            rear = Mathf.Min(rear, nozzle.transform.InverseTransformPoint(point).z);
                        }
                        EngineGlow.Attach(nozzle.transform, new Vector3(0, 0, rear), .7f);
                        if(location!=m.socket)Support(root.transform,port.position+m.offset+Vector3.up*.08f);
                    }
                }
                if(installed && Catalog.Find(m.part)?.kind=="Engine" && m.part!="12")
                {
                    var size = Catalog.Find(m.part).size;
                    EngineGlow.Attach(installed.transform, new Vector3(0, size.y * .5f, -size.z * .5f), 1);
                }
                if (node == null || m.socket == "CORE" || m.socket == "COCKPIT") continue;
                Support(root.transform,node.position+m.offset+Vector3.up*.08f);
            }
            var stats=Yard.Stats(ship);
            if(stats.synergy[2] || stats.synergy[6])
                Marker(root.transform,"ArmorStabilizer",PrimitiveType.Cube,new Vector3(-.5f,.58f,.83f),new Vector3(.85f,.16f,.3f),Gold);
            if(stats.synergy[3])
            {
                foreach(var m in ship.mounts.Where(m=>m.part=="21"||m.part=="26"))
                {
                    var gun=root.transform.Find(m.socket);if(gun)Marker(gun,"StabilizedPowerConduit",PrimitiveType.Capsule,new Vector3(0,.38f,.25f),new Vector3(.06f,.18f,.06f),Cyan);
                }
            }
            return root;
        }
        internal static void Support(Transform parent,Vector3 end)
        {
            var start=new Vector3(0,.02f,Mathf.Clamp(end.z,-.7f,.7f));
            var direction=end-start;if(direction.sqrMagnitude<.001f)return;
            var rotation=Quaternion.LookRotation(direction);
            var spine=Marker(parent,"MountStrut",PrimitiveType.Cube,(end+start)*.5f,
                new Vector3(.22f,.12f,direction.magnitude),Color.white);
            spine.transform.localRotation=rotation;
            spine.GetComponent<Renderer>().sharedMaterial=Resources.Load<Material>("PartMeshes/Graphite");
            spine.GetComponent<Renderer>().SetPropertyBlock(null);
            var collar=Marker(parent,"MountCollar",PrimitiveType.Cube,Vector3.Lerp(start,end,.78f),
                new Vector3(.28f,.17f,.14f),Color.white);
            collar.transform.localRotation=rotation;
            collar.GetComponent<Renderer>().sharedMaterial=Resources.Load<Material>("PartMeshes/Titanium");
            collar.GetComponent<Renderer>().SetPropertyBlock(null);
        }
        public static Camera Rig(float size, Transform parent, bool starfield = true)
        {
            var cam = new GameObject("ViewCamera").AddComponent<Camera>(); cam.transform.SetParent(parent, false); cam.tag = "MainCamera";
            var render=cam.GetUniversalAdditionalCameraData();render.renderPostProcessing=true;render.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;render.antialiasingQuality=AntialiasingQuality.High;
            cam.orthographic = true; cam.orthographicSize = size; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.025f, .052f, .084f); cam.gameObject.AddComponent<AudioListener>();
            var light = new GameObject("DeckLight").AddComponent<Light>(); light.transform.SetParent(parent, false); light.type = LightType.Directional;
            light.intensity = 2; light.transform.rotation = Quaternion.Euler(45, -30, 0);
            RenderSettings.ambientLight = new Color(.65f, .72f, .8f);
            if (!starfield) return cam;
            var rng = new System.Random(519);
            var stars = new ParticleSystem.Particle[620];
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].position = new Vector3((float)(rng.NextDouble() - .5) * 150, -3, (float)(rng.NextDouble() - .5) * 150);
                stars[i].startSize = .10f + (float)rng.NextDouble() * .19f;
                stars[i].startColor = i % 9 == 0 ? new Color(1,.83f,.62f) : Color.Lerp(new Color(.62f,.80f,1),Color.white,(i%7)/7f); stars[i].randomSeed = (uint)(i + 1); stars[i].remainingLifetime = stars[i].startLifetime = 99999;
            }
            var ps = new GameObject("Starfield").AddComponent<ParticleSystem>(); ps.transform.SetParent(parent, false); ps.Stop(); var em = ps.emission; em.enabled = false;
            var main = ps.main; main.maxParticles = stars.Length; main.startSpeed = 0; ps.Play(); ps.SetParticles(stars, stars.Length);
            if (!starMaterial) starMaterial = new Material(Resources.Load<Shader>("DeepSpaceStars"));
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = starMaterial;
            renderer.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream>{
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomX
            });
            return cam;
        }
    }
    public class EngineGlow : MonoBehaviour
    {
        static Material flameMaterial;
        LineRenderer flame;
        float nozzleScale;

        public static void Attach(Transform nozzle, Vector3 outlet, float scale)
        {
            // The aperture shares its original ion material with unrelated equipment.
            var ion = Resources.Load<Material>("PartMeshes/Ion");
            var amber = Resources.Load<Material>("PartMeshes/Amber");
            foreach (var surface in nozzle.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = surface.sharedMaterials;
                if (System.Array.IndexOf(slots, ion) < 0) continue;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] == ion) slots[i] = amber;
                surface.sharedMaterials = slots;
            }
            var node = new GameObject("EngineExhaust");
            node.transform.SetParent(nozzle, false);
            node.transform.localPosition = outlet;
            var glow = node.AddComponent<EngineGlow>();
            glow.nozzleScale = scale;
            glow.flame = node.AddComponent<LineRenderer>();
            if (!flameMaterial) flameMaterial = new Material(Resources.Load<Shader>("EngineFlame"));
            glow.flame.sharedMaterial = flameMaterial;
            glow.flame.useWorldSpace = false;
            glow.flame.positionCount = 3;
            glow.flame.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glow.flame.receiveShadows = false;
            glow.SetLoad(.22f, Vector3.zero, false);
        }

        public void SetLoad(float load, Vector3 slip, bool boost)
        {
            float length = (.19f + load * (boost ? 2.25f : 1.5f)) * nozzleScale;
            var drift = transform.InverseTransformVector(slip) * load;
            flame.startWidth = transform.lossyScale.x * nozzleScale * (.13f + .18f * load);
            flame.endWidth = flame.startWidth * .23f;
            flame.SetPosition(0, Vector3.zero);
            flame.SetPosition(1, Vector3.back * (length * .42f) + drift * .1f);
            flame.SetPosition(2, Vector3.back * length + drift);
        }
        void Update() => SetLoad(.22f + .025f * Mathf.Sin(Time.time * 9), Vector3.zero, false);
    }
    public abstract class ConsoleScreen : MonoBehaviour
    {
        protected float Scale => Mathf.Min(Screen.width / 1060f, Screen.height / 645f);
        protected float W => Screen.width / Scale;
        protected float H => Screen.height / Scale;
        protected void BeginUI()
        {
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
            BridgeStyle.Apply();
        }
        protected static void Panel(Rect r) { GUI.Box(r, ""); GUILayout.BeginArea(new Rect(r.x + 10, r.y + 7, r.width - 20, r.height - 14)); }
        protected static void ConsolePanel(Rect r)
        {
            BridgeStyle.DrawConsole(r);
            GUILayout.BeginArea(new Rect(r.x+15,r.y+22,r.width-30,r.height-47));
        }
        static GUIStyle headingStyle;
        protected static void Heading(string s)
        {
            headingStyle ??= new GUIStyle(GUI.skin.label){fontSize=19,fontStyle=FontStyle.Bold};
            GUI.contentColor=new Color(1,.94f,.80f);GUILayout.Label(s,headingStyle);GUI.contentColor=Color.white;
        }
        protected static void Gauge(string title,float current,float max,Color tint)
        {
            var rect=GUILayoutUtility.GetRect(10,21,GUILayout.ExpandWidth(true));
            GUI.Label(new Rect(rect.x,rect.y,44,20),title,BridgeStyle.Caption);
            float width=rect.width-106;
            GUI.color=new Color(.12f,.19f,.22f);GUI.DrawTexture(new Rect(rect.x+42,rect.y+7,width,6),Texture2D.whiteTexture);
            GUI.color=tint;GUI.DrawTexture(new Rect(rect.x+42,rect.y+7,width*(max>0 ? Mathf.Clamp01(current/max) : 0),6),Texture2D.whiteTexture);GUI.color=Color.white;
            GUI.Label(new Rect(rect.xMax-60,rect.y,60,20),$"{current:0}/{max:0}",BridgeStyle.Caption);
        }
        protected static bool Button(string s) => GUILayout.Button(s, GUILayout.MinHeight(25));
    }
}
