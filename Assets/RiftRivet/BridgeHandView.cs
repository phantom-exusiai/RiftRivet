using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using Unity.XR.PXR;

namespace RiftRivet
{
    // Both the displayed skeleton and the interaction tests use the same tracking frame.
    public sealed class BridgeHandView : System.IDisposable
    {
        readonly GameObject model;
        readonly Transform[] bones;
        readonly Pose[] bind;
        readonly Material surface;
        readonly XRInputDeviceFloatValueReader trigger, grip;
        readonly float side;

        public BridgeHandView(Transform parent,bool left)
        {
            side=left?1:-1;
            model=Object.Instantiate(Resources.Load<GameObject>(left?"Prefabs/HandLeft":"Prefabs/HandRight"),parent,false);
            model.name=left?"PilotHandLeft":"PilotHandRight";
            model.SetActive(false);
            var rig=model.GetComponent<PXR_Hand>();
            rig.enabled=false; // Suppress the SDK's second pose update and default laser.
            model.transform.Find("RayPose").gameObject.SetActive(false);
            bones=rig.handJoints.ToArray();
            bind=new Pose[bones.Length];
            for(int i=0;i<bones.Length;i++)
                bind[i]=new Pose(bones[i].localPosition,bones[i].localRotation);
            surface=new Material(Resources.Load<Shader>("PilotHand"));
            foreach(var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                renderer.sharedMaterial=surface;
                renderer.updateWhenOffscreen=true;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            XRInputDeviceFloatValueReader Reader(string usage)
            {
                var reader=ScriptableObject.CreateInstance<XRInputDeviceFloatValueReader>();
                reader.characteristics=InputDeviceCharacteristics.Controller |
                    (left?InputDeviceCharacteristics.Left:InputDeviceCharacteristics.Right);
                reader.usage=new InputFeatureUsageString<float>(usage);
                return reader;
            }
            trigger=Reader(CommonUsages.trigger.name);
            grip=Reader(CommonUsages.grip.name);
        }

        public void Show(BridgeHand hand,bool manual=false)
        {
#if UNITY_EDITOR
            // Simulated palm samples have no joint stream. Pose the preview rig from grip state.
            if(hand.valid && hand.joints==null && !hand.controller)
            {
                hand.controller=true;
                hand.grab=hand.fist;
            }
#endif
            bool visible=hand.valid && (hand.controller || hand.joints?.Length>=bones.Length);
            if(model.activeSelf!=visible) model.SetActive(visible);
            if(!visible) return;
            surface.SetFloat("_Helm",manual?1:0);
            if(hand.controller)
            {
                float index=trigger.TryReadValue(out float pull)?Mathf.Clamp01(pull):hand.grab?1:0;
                float curl=grip.TryReadValue(out float squeeze)?Mathf.Clamp01(squeeze):hand.fist?1:0;
                Controller(hand,index,curl);
                return;
            }

            // OpenXR order starts with palm, wrist, then each finger from root to tip.
            // Apply the wrist first since the palm is its child on the PICO rig.
            for(int n=0;n<bones.Length;n++)
            {
                int i=n<2?1-n:n;
                var sample=hand.joints[i];
                var bone=bones[i];
                if((sample.locationStatus & HandLocationStatus.PositionValid)!=0)
                    bone.position=sample.pose.Position.ToVector3();
                else bone.localPosition=bind[i].position;
                if((sample.locationStatus & HandLocationStatus.OrientationValid)!=0)
                    bone.rotation=sample.pose.Orientation.ToQuat();
                else bone.localRotation=bind[i].rotation;
            }
        }

        void Controller(BridgeHand hand,float index,float curl)
        {
            var q=hand.rotation*Quaternion.Euler(4,0,side*28);
            bones[1].SetPositionAndRotation(hand.palm-q*bind[0].position,q);
            for(int i=0;i<bones.Length;i++)
            {
                if(i==1) continue;
                var delta=Quaternion.identity;
                if(i==2) delta=Quaternion.Euler(18*curl,-side*(15+27*index),0);
                else if(i==3 || i==4) delta=Quaternion.Euler(32*Mathf.Max(index,curl),0,0);
                else if(i>=6)
                {
                    float degrees=((i-6)%5) switch {1=>68,2=>86,3=>48,_=>0};
                    delta=Quaternion.Euler(degrees*(i<=10?index:curl),0,0);
                }
                bones[i].SetLocalPositionAndRotation(bind[i].position,bind[i].rotation*delta);
            }
        }
        public void Dispose()
        {
            Object.Destroy(trigger);
            Object.Destroy(grip);
            Object.Destroy(surface);
            Object.Destroy(model);
        }
    }
}
