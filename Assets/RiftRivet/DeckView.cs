using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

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
                        var plume=Marker(nozzle.transform,"PulseExhaust",PrimitiveType.Sphere,new Vector3(0,0,-body.GetComponent<Renderer>().bounds.extents.z-.08f),new Vector3(.10f,.10f,.24f),Cyan);
                        plume.AddComponent<EngineGlow>();
                        if(location!=m.socket)Support(root.transform,port.position+m.offset+Vector3.up*.08f);
                    }
                }
                if(installed && Catalog.Find(m.part)?.kind=="Engine" && m.part!="12")
                {
                    int jets=1;
                    for(int j=0;j<jets;j++)
                    {
                        var nozzle=Marker(installed.transform,"EngineExhaust",PrimitiveType.Sphere,
                            new Vector3(jets==1?0:(j-.5f)*.35f,Catalog.Find(m.part).size.y*.5f,-Catalog.Find(m.part).size.z*.52f),
                            new Vector3(.15f,.15f,.52f),m.part=="13"?Gold:Cyan);
                        nozzle.AddComponent<EngineGlow>();
                    }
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
        public static Camera Rig(float size, Transform parent)
        {
            var cam = new GameObject("ViewCamera").AddComponent<Camera>(); cam.transform.SetParent(parent, false); cam.tag = "MainCamera";
            var render=cam.GetUniversalAdditionalCameraData();render.renderPostProcessing=true;render.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;render.antialiasingQuality=AntialiasingQuality.High;
            cam.orthographic = true; cam.orthographicSize = size; cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.025f, .052f, .084f); cam.gameObject.AddComponent<AudioListener>();
            var light = new GameObject("DeckLight").AddComponent<Light>(); light.transform.SetParent(parent, false); light.type = LightType.Directional;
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
            var ps = new GameObject("Starfield").AddComponent<ParticleSystem>(); ps.transform.SetParent(parent, false); ps.Stop(); var em = ps.emission; em.enabled = false;
            var main = ps.main; main.maxParticles = stars.Length; main.startSpeed = 0; ps.Play(); ps.SetParticles(stars, stars.Length);
            if (!unlit) unlit = Resources.Load<Material>("FlightUnlit");
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = unlit;
            return cam;
        }
    }
    public class EngineGlow : MonoBehaviour
    {
        float length;
        void Awake(){length=transform.localScale.z;}
        public void SetLoad(float load){var s=transform.localScale;s.z=length*(.32f+1.55f*load);transform.localScale=s;}
        void Update(){var s=transform.localScale;s.z=length*(1+.18f*Mathf.Sin(Time.time*14));transform.localScale=s;}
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
        protected static void Heading(string s)
        {
            var title=new GUIStyle(GUI.skin.label){fontSize=19,fontStyle=FontStyle.Bold};
            GUI.contentColor=DeckView.Cyan;GUILayout.Label(s,title);GUI.contentColor=Color.white;
        }
        protected static void Gauge(string title,float current,float max,Color tint)
        {
            var rect=GUILayoutUtility.GetRect(10,21,GUILayout.ExpandWidth(true));
            GUI.Label(new Rect(rect.x,rect.y,44,20),title,BridgeStyle.Caption);
            float width=rect.width-106;
            GUI.color=new Color(.12f,.19f,.22f);GUI.DrawTexture(new Rect(rect.x+42,rect.y+7,width,6),Texture2D.whiteTexture);
            GUI.color=tint;GUI.DrawTexture(new Rect(rect.x+42,rect.y+7,width*Mathf.Clamp01(current/max),6),Texture2D.whiteTexture);GUI.color=Color.white;
            GUI.Label(new Rect(rect.xMax-60,rect.y,60,20),$"{current:0}/{max:0}",BridgeStyle.Caption);
        }
        protected static bool Button(string s) => GUILayout.Button(s, GUILayout.MinHeight(25));
    }
}
