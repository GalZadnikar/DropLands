using UnityEngine;

namespace DropLands
{
    /// <summary>Slingshot aiming and the flight (HTML: config.js AIM, AIM_CURVE, AIM_FINE, FLIGHT; main.js launch()).</summary>
    [CreateAssetMenu(menuName = "DropLands/Config/Aim & Flight", fileName = "AimFlight")]
    public class AimConfig : ScriptableObject
    {
        [Header("Screen")]
        [Tooltip("Finger distances below are in the HTML game's CSS px. One CSS px = Screen.height / this (a phone is about 844 px tall).")]
        public float referenceScreenHeight = 844f;

        [Header("Pull")]
        [Tooltip("Widest left/right launch angle (degrees).")]
        public float maxAngleDeg = 18f;
        [Tooltip("Finger distance (px) straight down for full power.")]
        public float pullPx = 140f;
        [Tooltip("Finger distance (px) sideways for the widest angle.")]
        public float sidePx = 130f;
        [Tooltip("How far the on-screen knob travels (px).")]
        public float knobPx = 56f;
        [Tooltip("A landing closer than this (m) is no jump: letting go puts the slingshot down.")]
        public float cancelM = 14f;

        [Header("Curved pull (aims like Slingshot 1 at every level)")]
        public float deadMin = 36f;
        public float bandM = 20f;
        public float bandX = 1.3f;
        public float steep = 3f;
        [Tooltip("Fine aiming lets the finger get at most this far ahead of the elastic (px).")]
        public float slack = 20f;
        [Tooltip("Slingshot 1's precision: m of landing per px (32 m over 140 px).")]
        public float nearMetresPerPx = 32f / 140f;

        [Header("Fine aiming for long shots")]
        public float fineFrom = 60f;
        public float fineTo = 150f;
        public float fineGain = 0.3f;
        public Vector2 fineSlow = new Vector2(180f, 700f);

        [Header("Flight")]
        [Tooltip("Air time never goes past this; long shots fly faster instead.")]
        public float maxAir = 2.8f;
        public float baseSpeed = 65f;
        [Tooltip("Each slingshot evolution adds this share of flight speed.")]
        public float speedPerEvolve = 0.35f;
        public float minShot = 10f;
        public float arcBase = 6f;
        public float arcPerM = 0.28f;
        public float arcCapM = 200f;
        public Vector2 spin = new Vector2(8f, 12f);

        public float MaxAngle => maxAngleDeg * Mathf.Deg2Rad;

        public float FlightTime(float d, int slingMajors)
        {
            float speed = baseSpeed * (1f + speedPerEvolve * slingMajors);
            return Mathf.Min(maxAir, 0.9f + d / speed);
        }

        public bool Launches(float power, float range) => power * range >= cancelM;
    }
}
