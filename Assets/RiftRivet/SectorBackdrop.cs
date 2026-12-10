using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RiftRivet
{
    public sealed class SectorBackdrop : MonoBehaviour
    {
        const float NebulaTravel = .065f, PlanetTravel = .24f, WreckTravel = .63f;
        static readonly Color[] SkyColors = {
            new Color(.84f,.94f,1), new Color(1,.67f,.48f), new Color(.55f,.81f,1),
            new Color(.89f,.57f,.99f), new Color(.56f,.95f,.76f)
        };
        readonly List<(Transform surface, Vector3 home, float travel)> layers = new();
        Camera eye;
        Transform sky;
        float skyAspect;
        Material skyMaterial, sceneryMaterial;

        internal void Initialize(Camera camera,int tier)
        {
            eye=camera;
            var cloud=Resources.Load<Texture2D>("Interface/DeepNebula");
            skyAspect=(float)cloud.width/cloud.height;
            var landmark=Resources.Load<Texture2D>("Interface/Sector"+tier);
            skyMaterial=new Material(Resources.Load<Shader>("SectorSky"));
            skyMaterial.mainTexture=cloud;
            skyMaterial.SetTexture("_Landmark",landmark);
            float panoramaAspect=(float)landmark.width/landmark.height;
            skyMaterial.SetVector("_LandmarkScale",new Vector4(Mathf.Min(1,skyAspect/panoramaAspect),
                Mathf.Min(1,panoramaAspect/skyAspect),0,0));
            skyMaterial.SetColor("_SkyTint",SkyColors[tier]);
            skyMaterial.SetFloat("_LandmarkWeight",tier==0 ? 0 : tier==4 ? .86f : .56f);
            sky=Surface("Nebula",Vector2.zero,70,1,0,NebulaTravel,skyMaterial);

            var atlas=Resources.Load<Texture2D>("Interface/OrbitalScenery");
            sceneryMaterial=new Material(Resources.Load<Shader>("OrbitalScenery"));
            sceneryMaterial.mainTexture=atlas;
            // Cell coordinates start at the lower-left of the atlas.
            float side=tier%2==0 ? 1 : -1;
            AddScenery("DistantPlanet",new Vector2(side*(18-tier),9-tier*.8f),57,tier==4 ? 9 : 18+tier,0,
                PlanetTravel,new Vector2(tier==2 || tier==3 ? 1 : 0,1),SkyColors[tier]*.70f);
            AddScenery("OrbitalRingWreck",new Vector2(-side*22,-6),49,17,15+tier*24,
                WreckTravel,Vector2.zero,new Color(.49f,.54f,.56f));
            AddScenery("DriftingStern",new Vector2(side*28,-17),48,12,-18-tier*17,
                WreckTravel,Vector2.right,new Color(.51f,.54f,.58f));
            AddScenery("OuterWreck",new Vector2(-side*7,34),50,10,124+tier*20,
                WreckTravel,Vector2.right,new Color(.42f,.49f,.52f));
            LateUpdate();
        }

        Transform Surface(string label,Vector2 anchor,float depth,float size,float rotation,float travel,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name=label;
            var collider=go.GetComponent<Collider>(); collider.enabled=false; Destroy(collider);
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            var t=go.transform;
            t.SetParent(transform,false);
            t.localRotation=Quaternion.Euler(0,0,rotation);
            t.localScale=new Vector3(size,size,1);
            var home=new Vector3(anchor.x,anchor.y,depth);
            layers.Add((t,home,travel));
            return t;
        }

        void AddScenery(string label,Vector2 anchor,float depth,float size,float rotation,float travel,Vector2 cell,Color tint)
        {
            var t=Surface(label,anchor,depth,size,rotation,travel,sceneryMaterial);
            var properties=new MaterialPropertyBlock();
            properties.SetVector("_Cell",new Vector4(cell.x,cell.y,0,0));
            properties.SetColor("_Tint",tint);
            t.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
        }

        void LateUpdate()
        {
            // Camera shake, travel and reversing all use the same absolute position.
            var travel=new Vector3(transform.position.x,transform.position.z,0);
            foreach(var layer in layers) layer.surface.localPosition=layer.home-travel*layer.travel;
            float viewportHeight=2*eye.orthographicSize;
            float guard=2*(44+2)*NebulaTravel;
            float height=Mathf.Max(viewportHeight+guard,(viewportHeight*eye.aspect+guard)/skyAspect);
            sky.localScale=new Vector3(height*skyAspect,height,1);
        }

        void OnDestroy()
        {
            Destroy(skyMaterial);
            Destroy(sceneryMaterial);
        }
    }
}
