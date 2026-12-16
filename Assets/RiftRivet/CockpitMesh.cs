using System.Collections.Generic;
using UnityEngine;

namespace RiftRivet
{
    // All cabin panels and live displays share one draw call. Local +Z points out the windscreen.
    static class CockpitMesh
    {
        static readonly Color Ink=Rgb(0x080f1a), Carbon=Rgb(0x132131), Armor=Rgb(0x293e50),
            Steel=Rgb(0x587084), Ice=Rgb(0x78faff), Amber=Rgb(0xffae56);
        static readonly Color[] Trims={Rgb(0x24ddff),Rgb(0x43ffba),Rgb(0x809fff),Rgb(0xff9e44),Rgb(0xffdb88)};
        static Color Rgb(int hex) => new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);

        sealed class Builder
        {
            readonly List<Vector3> vertices=new();
            readonly List<Color32> colors=new();
            readonly List<Vector3> uv=new();
            readonly List<int> triangles=new();
            readonly Vector3[] outline=new Vector3[8];

            void Vertex(Vector3 p,Color c,float u=0,float v=0,int mode=0)
            {
                vertices.Add(p);
                colors.Add(c);
                uv.Add(new Vector3(u,v,mode));
            }
            void Quad(int a,int b,int c,int d)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(c); triangles.Add(d); triangles.Add(a);
            }

            // A recessed octagonal panel with separate chamfer, side wall and back cap.
            public void Panel(Vector3 p,float w,float h,float depth,Color col,Quaternion rot=default,float bevel=.008f,int mode=0)
            {
                if(rot==default) rot=Quaternion.identity;
                float x=w*.5f,y=h*.5f,b=Mathf.Min(bevel,Mathf.Min(x,y)*.34f,depth*.5f);
                float cut=Mathf.Min(b*2.5f,Mathf.Min(x,y)*.55f);
                outline[0]=new(-x+cut,y); outline[1]=new(x-cut,y);
                outline[2]=new(x,y-cut); outline[3]=new(x,-y+cut);
                outline[4]=new(x-cut,-y); outline[5]=new(-x+cut,-y);
                outline[6]=new(-x,-y+cut); outline[7]=new(-x,y-cut);
                int start=vertices.Count;
                for(int layer=0;layer<3;layer++)
                for(int k=0;k<8;k++)
                {
                    Vector3 pt=outline[k];
                    float u=pt.x/x,v=pt.y/y;
                    if(layer==0) { pt.x-=b*u; pt.y-=b*v; }
                    pt.z=layer==0?0:layer==1?b:depth;
                    float shade=layer==0?1+.22f*v:layer==1?.68f+.32f*v:.33f;
                    Vertex(p+rot*pt,col*shade,u,v,layer==0?mode:0);
                }
                for(int k=1;k<7;k++)
                {
                    triangles.Add(start); triangles.Add(start+k); triangles.Add(start+k+1);
                    triangles.Add(start+16); triangles.Add(start+k+17); triangles.Add(start+k+16);
                }
                for(int k=0;k<8;k++)
                {
                    int a=start+k,n=start+(k+1)%8;
                    // Split the bevel so display coordinates never bleed into its edges.
                    int idx=vertices.Count;
                    Color rim=Color.Lerp(col,Steel,.28f)*(k==0?1.28f:k<4?.84f:.56f);
                    Vertex(vertices[a],rim); Vertex(vertices[n],rim);
                    Quad(idx,idx+1,n+8,a+8);
                    Quad(a+8,n+8,n+16,a+16);
                }
            }
            public void Rail(Vector3 a,Vector3 b,float width,float depth,Color color,float bevel=.006f)
            {
                Vector3 direction=(b-a).normalized;
                Vector3 normal=Mathf.Abs(direction.z)>.94f?Vector3.down:Vector3.forward;
                Panel((a+b)*.5f,width,Vector3.Distance(a,b)+width*.25f,depth,color,
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(normal,direction),direction),bevel);
            }
            public void Finish(Mesh mesh)
            {
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(triangles,0);
            }
        }

        public static void Build(Mesh mesh,int rank)
        {
            var b=new Builder();
            Color trim=Trims[rank],shell=rank switch { 1=>Rgb(0x294950),2=>Rgb(0x41527a),3=>Rgb(0x53434a),4=>Rgb(0x687989),_=>Armor };
            mesh.name="CabinTier"+rank;
            // Floor, ceiling, pressure door and dorsal spine continue behind the pilot.
            b.Panel(new(0,-1.14f,.06f),2.58f,3.26f,.1f,Carbon,Quaternion.Euler(90,0,0));
            b.Panel(new(0,.89f,-.24f),2.55f,2.58f,.12f,Carbon,Quaternion.Euler(-90,0,0));
            b.Panel(new(0,0,-1.4f),2.55f,2.33f,.14f,Carbon,Quaternion.Euler(0,180,0));
            b.Panel(new(0,-.21f,-1.36f),1.26f,1.89f,.1f,Ink,Quaternion.Euler(0,180,0),.05f);
            b.Panel(new(0,.76f,-.16f),.58f,2.2f,.16f,shell,Quaternion.Euler(-90,0,0),.044f);
            b.Panel(new(0,.622f,1.16f),2.13f,.14f,.26f,Armor,default,.025f);
            b.Panel(new(0,.627f,1.137f),1.76f,.046f,.04f,Ink);
            b.Panel(new(0,.627f,1.129f),.74f,.008f,.02f,trim);
            b.Panel(new(0,-.887f,1.45f),2.52f,1.16f,.17f,Ink);
            b.Panel(new(0,-.82f,1.048f),.69f,.91f,.45f,Carbon,default,.043f);
            b.Panel(new(0,-.614f,1.071f),.75f,.418f,.18f,shell,Quaternion.Euler(19,0,0),.034f);
            b.Panel(new(0,-.498f,1.027f),.692f,.18f,.085f,Ink,Quaternion.Euler(12,0,0),.022f);
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 P(float x,float y,float z) => new Vector3(x*side,y,z);
                Quaternion wall=Quaternion.Euler(0,side*90,0);
                b.Panel(P(1.21f,-.67f,0),3.08f,1.05f,.12f,Carbon,wall);
                b.Panel(P(1.21f,.36f,-.9f),1.18f,1.27f,.12f,Armor,wall);
                b.Panel(P(1.21f,.79f,.33f),1.97f,.31f,.12f,shell,wall);
                b.Panel(P(.28f,-.2f,-1.31f),.55f,1.7f,.06f,shell,Quaternion.Euler(0,180,0),.025f);
                b.Panel(P(.06f,-.21f,-1.3f),.012f,1.39f,.02f,trim);
                b.Panel(P(.96f,-.51f,-.06f),1.85f,.46f,.34f,Armor,wall,.046f);
                b.Panel(P(.936f,-.265f,-.08f),.48f,1.84f,.077f,Carbon,Quaternion.Euler(90,0,0),.022f);
                for(int k=0;k<6;k++)
                {
                    float z=-1.18f+.44f*k;
                    b.Panel(P(.62f,-1.116f,z),1.2f,.425f,.04f,Armor,Quaternion.Euler(90,0,0));
                    b.Panel(P(.95f,-.246f,z*.63f),.38f,.224f,.029f,Ink,Quaternion.Euler(90,0,0));
                    b.Panel(P(.79f,-.238f,z*.63f),.014f,.18f,.015f,k==3?Amber:trim,Quaternion.Euler(90,0,0));
                }
                for(int k=0;k<3;k++)
                {
                    float z=-1.2f+k*.86f;
                    b.Rail(P(1.13f,-.27f,z),P(1.13f,.65f,z),.11f,.14f,Carbon);
                    b.Rail(P(1.13f,.65f,z),P(.76f,.82f,z),.14f,.14f,shell);
                    b.Rail(P(.76f,.82f,z),P(.19f,.82f,z),.135f,.15f,Armor);
                }
                b.Rail(P(.32f,.784f,-1.22f),P(.32f,.784f,.91f),.018f,.03f,trim);
                b.Rail(P(1.12f,.636f,-.43f),P(.82f,.58f,1.21f),.15f,.13f,shell);
                b.Rail(P(.46f,.82f,.56f),P(.46f,.61f,1.21f),.14f,.14f,Carbon);
                b.Rail(P(1.16f,-.14f,-.6f),P(.93f,-.19f,1.2f),.1f,.09f,shell);
                // Raked canopy. Each class has its own break angle, gussets and reinforcement.
                float bend=new[]{.84f,.96f,.875f,.972f,.815f}[rank];
                Vector3 foot=P(.985f,-.365f,1.19f),joint=P(bend,.19f+.03f*rank,1.075f),top=P(.72f+.034f*rank,.65f,1.14f);
                void Strut(Vector3 a,Vector3 end)
                {
                    b.Rail(a,end,.113f+rank*.009f,.143f,shell,.021f);
                    b.Rail(a-P(.018f,0,.012f),end-P(.018f,0,.012f),.059f,.025f,Ink);
                    b.Rail(a-P(.03f,0,.017f),end-P(.03f,0,.017f),.008f,.012f,trim);
                    b.Rail(a+P(.037f,0,-.006f),end+P(.037f,0,-.006f),.009f,.012f,Steel);
                }
                Strut(foot,joint); Strut(joint,top);
                if(rank>0) b.Rail(joint,P(1.162f,.58f,.23f),.105f,.11f,Armor);
                if(rank>=2) b.Rail(P(.83f,.25f,1.16f),P(.45f,.597f,1.18f),.086f,.085f,shell);
                if(rank>=3) b.Rail(P(.81f,-.25f,1.16f),P(1.16f,.32f,.65f),.117f,.11f,shell);
                b.Panel(joint-Vector3.forward*.04f,.147f,.113f,.09f,Carbon,default,.017f);
                for(int k=0;k<=rank;k++) b.Panel(joint+P(-.042f+.021f*k,0,-.044f),.011f,.045f,.009f,trim);
                b.Panel(P(.84f,.49f,1.086f),.39f,.144f,.12f,Carbon,Quaternion.Euler(0,0,side*14),.022f);
                for(int k=0;k<8;k++) b.Panel(P(.823f+.019f*k,.466f+.005f*k,1.025f),.013f,.031f,.064f,k<6?trim:Amber,Quaternion.Euler(0,0,side*14));

                // Sloped instrument pods wrap around the radar without intersecting its grip zone.
                b.Panel(P(.73f,-.682f,1.09f),.99f,.81f,.42f,Carbon,default,.046f);
                b.Rail(P(.21f,-.34f,1.16f),P(1.17f,-.2f,1.16f),.11f,.29f,shell,.02f);
                b.Rail(P(.21f,-.316f,1.147f),P(1.17f,-.176f,1.147f),.013f,.026f,trim);
                b.Panel(P(.56f,-.092f,1.053f),.365f,.427f,.12f,Armor,default,.018f);
                b.Panel(P(.56f,.11f,1.043f),.277f,.008f,.016f,trim);
                Quaternion tilt=Quaternion.Euler(17,side*(15+rank*2),0);
                Vector3 pod=P(.585f,-.42f,1.019f);
                void Console(float x,float y,float z,float w,float h,float depth,Color color,float bevel=.006f,int mode=0)
                    => b.Panel(pod+tilt*P(x,y,z),w,h,depth,color,tilt,bevel,mode);
                Console(0,0,0,.534f,.32f,.196f,shell,.03f);
                Console(0,0,-.016f,.468f,.276f,.042f,Ink,.016f);
                float dialX=rank%2==0?-.078f:.044f;
                Console(dialX,0,-.031f,.244f,.246f,.03f,Steel,.013f);
                Console(dialX,0,-.035f,.229f,.231f,.01f,rank==0?Ice:trim,.003f,side<0?1:2);
                float bankX=rank%2==0?.134f:-.143f;
                for(int k=0;k<12;k++)
                {
                    Console(bankX,.1f-.018f*k,-.023f,.123f,.012f,.012f,Armor);
                    Console(bankX-.041f,.1f-.018f*k,-.026f,.033f,.009f,.006f,k<3?Amber:trim);
                }
                for(int k=0;k<5;k++) Console(.243f,.064f-k*.032f,-.004f,.014f,.02f,.009f,k<rank+1?Amber:Carbon);
                b.Panel(P(.865f,-.355f,.91f),.286f,.348f,.175f,shell,tilt,.025f);
                b.Panel(P(.85f,-.35f,.877f),.244f,.263f,.07f,Ink,tilt,.019f);
                if(rank>=1) b.Panel(P(.837f,-.334f,.865f),.20f,.208f,.04f,trim,tilt,.007f,1);
                else for(int k=0;k<6;k++)
                    b.Panel(P(.85f,-.35f,.866f)+tilt*Vector3.up*(.086f-.034f*k),.187f,.019f,.026f,k<2?trim:Armor,tilt);
                if(rank==4)
                {
                    b.Panel(P(.796f,.176f,.99f),.201f,.215f,.168f,shell,default,.025f);
                    b.Panel(P(.79f,.175f,.985f),.169f,.169f,.03f,Ice,default,.008f,2);
                }
            }
            b.Finish(mesh);
        }
    }
}
