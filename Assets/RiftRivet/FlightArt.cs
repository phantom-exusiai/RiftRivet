using UnityEngine;

namespace RiftRivet
{
    public static class FlightArt
    {
        static Mesh ring, rock;
        public static void Background(Camera camera,int tier)
        {
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name=$"Sector{tier + 1}Backdrop";Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(camera.transform,false);quad.transform.localPosition=Vector3.forward*62;
            var mat=new Material(Resources.Load<Material>("FlightUnlit"));
            mat.mainTexture=Resources.Load<Texture2D>("Interface/Sector"+tier);
            mat.color=new Color(.29f,.34f,.42f);
            quad.GetComponent<MeshRenderer>().sharedMaterial=mat;
            var layout=quad.AddComponent<DockBackdrop>();layout.cam=camera;layout.material=mat;
        }
        public static GameObject Beacon(Transform parent,Vector3 position,bool relay)
        {
            var root=new GameObject(relay?"ExtractionRelay":"ExtractionBeacon");root.transform.SetParent(parent,false);root.transform.localPosition=position;
            if(!ring)
            {
                const int count=64;var vertices=new Vector3[count*2];var faces=new int[count*6];
                for(int i=0;i<count;i++)
                {
                    float a=2*Mathf.PI*i/count;var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    vertices[2*i]=radial*2.7f;vertices[2*i+1]=radial*3;
                    int j=(i+1)%count;
                    int[] indices={2*i,2*j+1,2*i+1,2*i,2*j,2*j+1};
                    indices.CopyTo(faces,6*i);
                }
                ring=new Mesh{name="信标分段光环",vertices=vertices,triangles=faces};ring.RecalculateNormals();
            }
            var rim=new GameObject("BeaconRing");rim.transform.SetParent(root.transform,false);rim.AddComponent<MeshFilter>().sharedMesh=ring;
            rim.AddComponent<MeshRenderer>().sharedMaterial=Resources.Load<Material>("FlightUnlit");DeckView.Tint(rim,relay?DeckView.Gold:DeckView.Cyan);
            for(int i=0;i<3;i++){
                float angle=i*2*Mathf.PI/3;var pos=3*new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Place(root.transform,"39",pos,Vector3.one*.85f,i*120);
            }
            return root;
        }
        public static void Outfit(GameObject root,int kind,bool elite)
        {
            root.GetComponent<MeshRenderer>().enabled=false;
            string hull=kind==3?"07":kind==2?"05":kind==1?"08":"06";
            float scale=kind==3?.75f:.60f;
            var model=Place(root.transform,hull,Vector3.zero,Vector3.one*scale,0);
            Place(model,"02",new Vector3(0,.45f,.23f),Vector3.one*.78f,0);
            foreach(int side in new[]{-1,1})
            {
                Place(model,kind==3?"26":kind==1?"19":"17",new Vector3(side*.78f,.06f,.39f),Vector3.one*.76f,0);
                Place(model,kind==3?"13":"11",new Vector3(side*.48f,.04f,-1.22f),Vector3.one*.70f,0);
            }
            if(elite||kind==3)Place(model,"40",new Vector3(0,.56f,-.6f),Vector3.one*.78f,0);
        }
        static Transform Place(Transform parent,string id,Vector3 at,Vector3 scale,float yaw)
        {
            var go=Object.Instantiate(Resources.Load<GameObject>(Catalog.Find(id).model),parent,false);
            go.transform.localPosition=at;go.transform.localScale=scale;go.transform.localRotation=Quaternion.Euler(0,yaw,0);
            foreach(var collider in go.GetComponentsInChildren<Collider>())collider.enabled=false;
            return go.transform;
        }
        public static GameObject OreNode(Transform parent,Vector3 pos,int index)
        {
            var go=new GameObject("OreVein");go.transform.SetParent(parent,false);go.transform.localPosition=pos;
            if(!rock)
            {
                Vector3[] axis={Vector3.up,Vector3.right,Vector3.forward,Vector3.left,Vector3.back,Vector3.down};
                var vertices=new System.Collections.Generic.List<Vector3>();var indices=new System.Collections.Generic.List<int>();
                void Triangle(Vector3 a,Vector3 b,Vector3 c){int n=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);indices.AddRange(new[]{n,n+1,n+2});}
                for(int i=0;i<4;i++)
                {
                    var a=axis[i+1];var b=axis[(i+1)%4+1];var ridge=(a+b).normalized*(.8f+i*.035f);
                    var top=axis[0]*.75f+Vector3.right*.23f;var basePoint=axis[5]*.63f-Vector3.forward*.13f;
                    var seam=(a+top)*.61f;Triangle(top,seam,ridge);Triangle(top,ridge,b);Triangle(seam,a,ridge);
                    Triangle(basePoint,ridge,a);Triangle(basePoint,b,ridge);
                }
                rock=new Mesh{name="矿脉晶面",vertices=vertices.ToArray(),triangles=indices.ToArray()};rock.RecalculateNormals();
            }
            go.AddComponent<MeshFilter>().sharedMesh=rock;go.AddComponent<MeshRenderer>().sharedMaterial=Resources.Load<Material>("PartMeshes/Surface0");
            go.transform.localScale=new Vector3(2.2f,1,1.5f);go.transform.rotation=Quaternion.Euler(0,index*41,0);
            Place(go.transform,"24",new Vector3(.1f,.25f,0),Vector3.one*.48f,80);
            return go;
        }
    }
}
