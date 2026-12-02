using UnityEngine;

namespace DropLands
{
    /// <summary>Camera shots (HTML: main.js CAM_BASE, CAM_CHASE, CAM_AIM, LAND_ZOOM; config.js CAM_WALK).</summary>
    [CreateAssetMenu(menuName = "DropLands/Config/Camera", fileName = "CameraShots")]
    public class CameraConfig : ScriptableObject
    {
        [Tooltip("Vertical field of view (degrees).")]
        public float verticalFov = 55f;
        public float near = 0.5f;
        public float far = 2000f;

        [Header("Base / aim: behind the slingshot")]
        public float baseHeight = 8.2f;
        public float baseBack = 15f;
        public float baseAhead = 24f;
        public float baseLookY = 0f;
        [Tooltip("Pulling backs the camera off this much (x pull) and raises it this much.")]
        public float pullBack = 3f;
        public float pullRise = 1.2f;
        [Tooltip("Longer shots raise the view (m of shot from..to, up to rise m up and back m back).")]
        public float aimFrom = 40f, aimTo = 560f, aimRise = 8f, aimBack = 2f;
        public float baseFollow = 5f;

        [Header("Flight: chase cam, then the walking view")]
        public float chaseHeight = 5.5f;
        public float chaseBack = 13f;
        public float chaseAhead = 14f;
        public float chaseDrop = 4f;
        [Tooltip("Flight progress where the camera pulls out to the walking view.")]
        public Vector2 landZoom = new Vector2(0.66f, 0.96f);

        [Header("Walking view")]
        [Tooltip("Metres across the view.")]
        public float walkWidth = 24f;
        public float walkPitch = 0.98f;
        public float walkFollow = 3.5f;
        [Tooltip("At impact the view pulls out to show the whole blast: its diameter x pad, at least min m wider.")]
        public float pullPad = 1.35f;
        public float pullMin = 4f;
        public float pullRiseT = 0.22f, pullHold = 0.3f, pullSettle = 0.9f;

        [Header("Cinemachine (the walking view follows the hero; the other shots are scripted)")]
        [Tooltip("Off: the old hand-made camera moves the Main Camera directly.")]
        public bool useCinemachine = true;
        [Tooltip("Blend time (s) when the camera switches between the scripted shots and the walking view.")]
        public float cmBlendTime = 0.45f;
        [Tooltip("Walking view: how long the camera takes to catch up (s) in x / y / distance.")]
        public Vector3 cmExploreDamping = new Vector3(0.4f, 0.4f, 0.3f);
        [Tooltip("Walking view: leads this far ahead (s) in the walking direction. 0 = off.")]
        public float cmLookaheadTime = 0.3f;
        [Range(0, 30)] public float cmLookaheadSmoothing = 6f;
        [Tooltip("Walking view: the hero can move this much (share of the screen) before the camera follows.")]
        [Range(0, 0.5f)] public float cmDeadZone = 0.04f;
        [Tooltip("Walking view: where the hero sits on screen (0,0 = centre; y up).")]
        public Vector2 cmScreenPosition = Vector2.zero;

        [Header("Shake")]
        public float shakeDecay = 1.8f;
        public float shakeScale = 1.2f;
    }
}
