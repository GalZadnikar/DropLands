using UnityEngine;

namespace DropLands
{
    /// <summary>The camp fire's flames (drawBase): they flicker and turn; the warm glow breathes.</summary>
    public class CampFire : MonoBehaviour
    {
        public Transform flameOuter, flameInner, glow;
        Vector3 so, si, sg;

        void Start()
        {
            if (flameOuter != null) so = flameOuter.localScale;
            if (flameInner != null) si = flameInner.localScale;
            if (glow != null) sg = glow.localScale;
        }

        void Update()
        {
            float t = Time.time, f = 0.8f + 0.2f * Mathf.Sin(t * 17) + 0.1f * Mathf.Sin(t * 29);
            if (flameOuter != null) { flameOuter.localScale = new Vector3(so.x, so.y * f / 0.8f, so.z); flameOuter.localRotation = Quaternion.Euler(0, -t * 3 * Mathf.Rad2Deg, 0); }
            if (flameInner != null) { flameInner.localScale = new Vector3(si.x, si.y * f / 0.8f, si.z); flameInner.localRotation = Quaternion.Euler(0, t * 4 * Mathf.Rad2Deg, 0); }
            if (glow != null) glow.localScale = sg * (0.95f + 0.05f * f);
        }
    }
}
