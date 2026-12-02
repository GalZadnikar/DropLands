using Unity.Cinemachine;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// The game's camera on Cinemachine. Two cameras under "Cameras" in the scene (made at start if missing):
    ///   CM Shot    - the scripted shots (behind the slingshot, aiming, the flight chase cam, the carry home). The game
    ///                computes these like the HTML did and places this camera on them.
    ///   CM Explore - the walking view: a Position Composer follows "CM Hero Target" with damping, a small dead zone
    ///                and look-ahead in the walking direction, at the walking view's fixed angle and distance.
    /// The Brain blends between them when the mode changes. Shake goes through a Cinemachine Camera Offset on each.
    /// The Brain is updated by hand right after the game moves things, so the HUD's world labels never lag a frame.
    /// Feel values (damping, look-ahead, blend) are in the CameraShots asset.
    /// </summary>
    public sealed class CinemachineRig
    {
        public const string RootName = "Cameras";
        public CinemachineBrain Brain { get; private set; }
        public CinemachineCamera Shot { get; private set; }
        public CinemachineCamera Explore { get; private set; }
        public Transform Target { get; private set; }
        CinemachinePositionComposer composer;
        CinemachineCameraOffset shotOffset, exploreOffset;
        bool exploreLive;

        public bool Ready => Brain != null && Shot != null && Explore != null && composer != null;

        public static CinemachineRig Setup(Camera cam)
        {
            if (cam == null) return null;
            var rig = new CinemachineRig();
            rig.Brain = cam.GetComponent<CinemachineBrain>();
            if (rig.Brain == null) rig.Brain = cam.gameObject.AddComponent<CinemachineBrain>();
            rig.Brain.UpdateMethod = CinemachineBrain.UpdateMethods.ManualUpdate;
            rig.Brain.IgnoreTimeScale = true;

            var rootGo = GameObject.Find(RootName);
            var root = rootGo != null ? rootGo.transform : new GameObject(RootName).transform;
            rig.Target = Child(root, "CM Hero Target");
            rig.Shot = Vcam(root, "CM Shot", 10);
            rig.Explore = Vcam(root, "CM Explore", 0);
            rig.composer = rig.Explore.GetComponent<CinemachinePositionComposer>();
            if (rig.composer == null) rig.composer = rig.Explore.gameObject.AddComponent<CinemachinePositionComposer>();
            rig.Explore.Follow = rig.Target;
            rig.Explore.LookAt = null;
            rig.shotOffset = Offset(rig.Shot);
            rig.exploreOffset = Offset(rig.Explore);
            return rig;
        }

        static Transform Child(Transform root, string name)
        {
            var t = root.Find(name);
            if (t == null) { t = new GameObject(name).transform; t.SetParent(root, false); }
            return t;
        }

        static CinemachineCamera Vcam(Transform root, string name, int priority)
        {
            var t = Child(root, name);
            var v = t.GetComponent<CinemachineCamera>();
            if (v == null) { v = t.gameObject.AddComponent<CinemachineCamera>(); v.Priority = priority; }
            return v;
        }

        static CinemachineCameraOffset Offset(CinemachineCamera v)
        {
            var o = v.GetComponent<CinemachineCameraOffset>();
            if (o == null) o = v.gameObject.AddComponent<CinemachineCameraOffset>();
            o.ApplyAfter = CinemachineCore.Stage.Finalize;
            return o;
        }

        /// <summary>One frame. eye/look: the scripted shot (Unity space). When walking, the follow camera takes over:
        /// target to follow, its fixed rotation and distance. shake: a random offset (m, camera space).</summary>
        public void Frame(CameraConfig cs, bool walking, Vector3 eye, Vector3 look, Vector3 walkTarget, Quaternion walkRot, float walkDist, Vector3 shake, bool snap, float dt)
        {
            if (!Ready) return;
            Brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, cs.cmBlendTime);

            // lens on both
            SetLens(Shot, cs); SetLens(Explore, cs);

            // the scripted shot
            Shot.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));

            // the follow camera
            Target.position = walkTarget;
            Explore.transform.rotation = walkRot;
            composer.CameraDistance = Mathf.Max(1f, walkDist);
            composer.Damping = cs.cmExploreDamping;
            composer.Lookahead.Enabled = cs.cmLookaheadTime > 0;
            composer.Lookahead.Time = cs.cmLookaheadTime;
            composer.Lookahead.Smoothing = cs.cmLookaheadSmoothing;
            composer.Lookahead.IgnoreY = true;
            composer.Composition.ScreenPosition = cs.cmScreenPosition;
            composer.Composition.DeadZone.Enabled = cs.cmDeadZone > 0;
            composer.Composition.DeadZone.Size = new Vector2(cs.cmDeadZone, cs.cmDeadZone);

            // who is live
            if (walking && !exploreLive) Explore.PreviousStateIsValid = false; // start the follow cam on the target, not where it was last time
            exploreLive = walking;
            Explore.Priority = walking ? 20 : 0;
            Shot.Priority = 10;

            shotOffset.Offset = shake;
            exploreOffset.Offset = shake;

            if (snap) { Shot.PreviousStateIsValid = false; Explore.PreviousStateIsValid = false; Brain.ResetState(); }
            Brain.ManualUpdate();
        }

        static void SetLens(CinemachineCamera v, CameraConfig cs)
        {
            v.Lens.FieldOfView = cs.verticalFov;
            v.Lens.NearClipPlane = cs.near;
            v.Lens.FarClipPlane = cs.far;
        }
    }
}
