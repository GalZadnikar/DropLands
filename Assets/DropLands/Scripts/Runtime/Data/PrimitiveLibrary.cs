using UnityEngine;

namespace DropLands
{
    public enum Prim { Box, Cyl, Cone, PeakBase, Sphere, Disc, Ring, ThinRing, Stone0, Stone1, Stone2, Stone3 }

    /// <summary>The HTML renderer's primitive meshes (exact copies, imported) and the effect materials. Generated; no need to edit.</summary>
    [CreateAssetMenu(menuName = "DropLands/Internal/Primitive Library", fileName = "Primitives")]
    public class PrimitiveLibrary : ScriptableObject
    {
        [Tooltip("In Prim enum order.")]
        public Mesh[] meshes = new Mesh[12];
        public Material fxOpaque;
        public Material fxTransparent;

        public Mesh Get(Prim p) => meshes != null && (int)p < meshes.Length ? meshes[(int)p] : null;
    }
}
