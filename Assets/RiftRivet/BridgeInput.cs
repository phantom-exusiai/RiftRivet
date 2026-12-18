using UnityEngine;
using UnityEngine.XR;
using UnityEngine.InputSystem;
using Unity.XR.PXR;
using XRUsage = UnityEngine.XR.CommonUsages;

namespace RiftRivet
{
    public struct BridgeHand
    {
        public bool valid, grab, fist, open, back, controller;
        public Vector3 palm, tip, palmNormal;
        public Quaternion rotation;
        public bool gripTracked;
        public Vector3 pinchPoint;
        public bool Closed => grab || fist;
        public Vector3 GripPoint => controller ? palm : fist ? palm+rotation*Vector3.forward*.032f : pinchPoint;
        public HandJointLocation[] joints;
        public Ray ray;
        public Vector2 stick;
        float aimExpires;

        // A pinch can bend the index finger just as the SDK loses its aim pose.
        // Retain the last tracked ray briefly, never across a tracking or device change.
        public void ResolveAim(BridgeHand previous,Ray native,Vector3 fallback,float now)
        {
            if(!valid) { ray=default; aimExpires=0; return; }
            bool stable=previous.valid && !previous.controller && previous.ray.direction.sqrMagnitude>.9f &&
                (previous.palm-palm).sqrMagnitude<.035f*.035f;
            bool available=native.direction.sqrMagnitude>.9f;
            if(stable && ((!available && now<previous.aimExpires) || (grab && !previous.grab)))
            {
                ray=previous.ray;
                aimExpires=previous.aimExpires;
                return;
            }
            aimExpires=available?now+.10f:0;
            ray=available?native:new Ray(palm,fallback);
        }
    }

    public sealed class BridgeInput
    {
        public static bool Headset => Application.platform == RuntimePlatform.Android;
        public BridgeHand left, right, pointer;
        public bool held, pressed, released, cancel, skill, fire;
        public float throttle;
        public Vector2 steering;
        public Vector3 PalmForward { get; private set; }
        bool controlling;
        bool waitRelease = true, useLeft, preferLeft;
        HandJointLocations leftData, rightData;
        float stable;
        Vector3 plane;
        public float Progress => Mathf.Clamp01(stable / 1.2f);

        public void Reset()
        {
            controlling=false;
            waitRelease = true;
            held = pressed = released = false;
            stable = 0;
            cancel=fire=skill=false;
            steering=Vector2.zero; throttle=0;
        }
        public static void Passthrough(bool enabled)
        {
            if (Headset) PXR_Manager.EnableVideoSeeThrough = enabled;
        }
        public static bool Pose(Camera cam)
        {
            if (!Headset) return true;
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!head.TryGetFeatureValue(XRUsage.isTracked,out bool tracked) || !tracked ||
                (!head.TryGetFeatureValue(XRUsage.centerEyePosition,out var p) &&
                 !head.TryGetFeatureValue(XRUsage.devicePosition,out p)) ||
                (!head.TryGetFeatureValue(XRUsage.centerEyeRotation,out var q) &&
                 !head.TryGetFeatureValue(XRUsage.deviceRotation,out q))) return false;
            cam.transform.SetPositionAndRotation(p,q);
            return true;
        }
        public static BridgeHand FromJoints(HandJointLocation[] joints,BridgeHand previous,bool piloting,bool isLeft)
        {
            bool Has(HandJoint id) => (joints[(int)id].locationStatus & HandLocationStatus.PositionValid)!=0;
            if(joints==null || joints.Length<(int)HandJoint.JointMax || !Has(HandJoint.JointWrist) ||
               !Has(HandJoint.JointPalm) || (!piloting && !Has(HandJoint.JointIndexTip))) return default;
            var h=new BridgeHand();
            h.joints = joints;
            Vector3 At(HandJoint joint) => joints[(int)joint].pose.Position.ToVector3();
            h.palm = At(HandJoint.JointPalm);
            // A fist often hides the index tip. Never synthesize a pinch from a palm.
            bool index=Has(HandJoint.JointIndexTip);
            h.tip = index?At(HandJoint.JointIndexTip):h.palm;
            h.rotation = joints[(int)HandJoint.JointPalm].pose.Orientation.ToQuat();
            h.gripTracked = index && Has(HandJoint.JointThumbTip) &&
                Has(HandJoint.JointMiddleTip) && Has(HandJoint.JointRingTip) &&
                (joints[(int)HandJoint.JointPalm].locationStatus & HandLocationStatus.OrientationValid)!=0;
            h.pinchPoint = (h.tip+At(HandJoint.JointThumbTip))*.5f;
            h.valid = true;
            bool middle=Has(HandJoint.JointMiddleTip);
            bool ring=Has(HandJoint.JointRingTip);
            float curl=(middle?Vector3.Distance(h.palm,At(HandJoint.JointMiddleTip)):0) +
                       (ring?Vector3.Distance(h.palm,At(HandJoint.JointRingTip)):0);
            if(middle && ring) curl*=.5f;
            bool curlTracked=piloting ? middle || ring : middle && ring;
            h.fist = curlTracked && curl < (previous.fist?.066f:.055f);
            h.open = curlTracked && curl > (piloting && previous.open?.073f:.083f);
            if(piloting && h.open && Has(HandJoint.JointIndexProximal) &&
               (Has(HandJoint.JointLittleProximal) || Has(HandJoint.JointRingProximal)))
            {
                // In Unity tracking space the knuckle order is mirrored between hands.
                var inner=At(HandJoint.JointIndexProximal);
                var outer=At(Has(HandJoint.JointLittleProximal)?HandJoint.JointLittleProximal:HandJoint.JointRingProximal);
                var across=outer-inner;
                var along=(inner+outer)*.5f-At(HandJoint.JointWrist);
                var normal=Vector3.Cross(across,along);
                if(normal.sqrMagnitude>1e-7f) h.palmNormal=isLeft?-normal.normalized:normal.normalized;
            }
            h.grab = index && !h.fist && Has(HandJoint.JointThumbTip) &&
                Vector3.Distance(h.tip,At(HandJoint.JointThumbTip)) < (previous.grab ? .038f : .024f);
            return h;
        }
        static BridgeHand Hand(bool isLeft, ref HandJointLocations data, BridgeHand previous,bool piloting)
        {
            var side = isLeft ? HandType.HandLeft : HandType.HandRight;
            var h=PXR_HandTracking.GetJointLocations(side,ref data) && data.isActive!=0
                ? FromJoints(data.jointLocations,previous,piloting,isLeft) : default;
            if(h.valid)
            {
                var aim = new HandAimState();
                Ray native = PXR_HandTracking.GetAimState(side,ref aim) && (aim.aimStatus & HandAimStatus.AimRayValid) != 0
                    ? new Ray(aim.aimRayPose.Position.ToVector3(),aim.aimRayPose.Orientation.ToQuat()*Vector3.forward)
                    : default;
                h.ResolveAim(previous,native,h.tip-h.joints[(int)HandJoint.JointWrist].pose.Position.ToVector3(),Time.unscaledTime);
                return h;
            }
            var device = InputDevices.GetDeviceAtXRNode(isLeft ? XRNode.LeftHand : XRNode.RightHand);
            if (!device.TryGetFeatureValue(XRUsage.isTracked,out h.valid) || !h.valid ||
                !device.TryGetFeatureValue(XRUsage.devicePosition,out h.palm) ||
                !device.TryGetFeatureValue(XRUsage.deviceRotation,out var q)) return default;
            h.controller = true;
            h.gripTracked = true;
            h.rotation = q;
            h.tip = h.palm;
            h.ray = new Ray(h.palm,q*Vector3.forward);
            device.TryGetFeatureValue(XRUsage.triggerButton,out h.grab);
            device.TryGetFeatureValue(XRUsage.gripButton,out h.fist);
            device.TryGetFeatureValue(XRUsage.secondaryButton,out h.back);
            device.TryGetFeatureValue(XRUsage.primary2DAxis,out h.stick);
            h.open = !h.fist;
            return h;
        }

#if UNITY_EDITOR
        internal bool SimulatedPointer {get;set;}
#else
        const bool SimulatedPointer=false;
#endif
        public bool Read(Camera camera,bool piloting=false)
        {
            bool down;
            skill = fire = cancel = false;
            throttle = 0;
            steering = Vector2.zero;
            if (Headset || SimulatedPointer)
            {
                if(Headset)
                {
                    if (!Pose(camera)) { left=right=pointer=default; return false; }
                    left = Hand(true,ref leftData,left,piloting);
                    right = Hand(false,ref rightData,right,piloting);
                }
                if(!held)
                {
                    // A temporary fallback to the other hand must not change the preferred pointer.
                    if(left.grab!=right.grab) preferLeft=left.grab;
                    useLeft=left.valid && (preferLeft || !right.valid);
                }
                pointer = useLeft ? left : right;
                if (!pointer.valid) { Reset(); return false; }
                down = pointer.grab;
                cancel = left.back || right.back || (held && (useLeft ? right.grab : left.grab));
                steering = right.stick;
                throttle = left.stick.y;
            }
            else
            {
                var k = Keyboard.current;
                var m = Mouse.current;
                if (m == null) return false;
                pointer = new BridgeHand { ray = camera.ScreenPointToRay(m.position.ReadValue()) };
                down = m.leftButton.isPressed;
                cancel = m.rightButton.wasPressedThisFrame;
                if (k != null)
                {
                    cancel |= k.escapeKey.wasPressedThisFrame;
                    fire = k.spaceKey.isPressed;
                    skill = k.qKey.wasPressedThisFrame;
                    steering = new Vector2(k.dKey.ReadValue()-k.aKey.ReadValue(),k.upArrowKey.ReadValue()-k.downArrowKey.ReadValue());
                    throttle = k.wKey.ReadValue()-k.sKey.ReadValue();
                }
            }
            if (waitRelease)
            {
                if (down || cancel || fire || skill) { skill = fire = cancel = false; steering = Vector2.zero; throttle = 0; return true; }
                waitRelease = false;
            }
            pressed = down && !held;
            released = !down && held;
            held = down;
            return true;
        }
        public bool Locate(float dt,out Vector3 table)
        {
            table = (left.palm + right.palm)*.5f;
            float span = Vector3.Distance(left.palm,right.palm);
            if (!left.valid || !right.valid || !left.open || !right.open ||
                Mathf.Abs(left.palm.y-right.palm.y) > .035f || span < .15f || span > .72f)
            { stable = 0; return false; }
            if (Vector3.Distance(plane,table) > .032f || stable == 0) { plane = table; stable = 0; }
            stable += dt;
            table = plane;
            return Progress >= 1;
        }
        public bool Helm(Transform radar,bool enabled=true)
        {
            if(!enabled || !left.valid || !right.valid || left.controller || right.controller || left.grab || right.grab)
                return controlling=false;

            // Reach is measured in metres, independent of display scale and globe tilt.
            var local=radar.parent?Quaternion.Inverse(radar.parent.rotation):Quaternion.identity;
            var a=local*(left.palm-radar.position);
            var b=local*(right.palm-radar.position);
            float radius=controlling?.175f:.135f;
            float side=controlling?.03f:.05f;
            var offset=Vector3.right*.155f;
            if(a.x>-side || b.x<side || (a+offset).sqrMagnitude>radius*radius || (b-offset).sqrMagnitude>radius*radius)
                return controlling=false;

            var axis=(b-a).normalized;
            var level=Vector3.Cross(axis,Vector3.up).normalized;
            float height=(a.y+b.y)*.5f;
            float lift=Mathf.Sign(height)*Mathf.InverseLerp(.012f,.115f,Mathf.Abs(height));
            PalmForward=(level+Vector3.Cross(level,axis)*lift).normalized;
            bool reverse=left.open && right.open && (local*left.palmNormal).z>=.6f && (local*right.palmNormal).z>=.6f;
            throttle=left.fist && right.fist?1:reverse?-1:0;
            return controlling=true;
        }
    }
}
