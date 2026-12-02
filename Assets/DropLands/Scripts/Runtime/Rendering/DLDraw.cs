using System.Collections.Generic;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// Immediate-mode drawing, the HTML renderer's put() / decal() / beam(): effects are queued every frame as
    /// (primitive, transform, rgba, emissive) and drawn instanced at the end of the frame. Particles, blast rings,
    /// craters, blob shadows, the aim guide, the slingshot bands, bite markers, slashes and beams all go through here,
    /// so they look exactly like the prototype. All positions are in HTML coordinates.
    /// </summary>
    public sealed class DLDraw
    {
        const int Chunk = 500;

        sealed class Batch
        {
            public readonly List<Matrix4x4> m = new List<Matrix4x4>(64);
            public readonly List<Vector4> col = new List<Vector4>(64);
            public readonly List<float> emit = new List<float>(64);
        }

        readonly PrimitiveLibrary lib;
        readonly Batch[,] batches; // [prim, transparent]
        readonly List<MaterialPropertyBlock> blocks = new List<MaterialPropertyBlock>();
        readonly Matrix4x4[] mBuf = new Matrix4x4[Chunk];
        readonly Vector4[] cBuf = new Vector4[Chunk];
        readonly float[] eBuf = new float[Chunk];
        static readonly int InstColor = Shader.PropertyToID("_InstColor");
        static readonly int InstEmit = Shader.PropertyToID("_InstEmit");
        public System.Func<float, float, float> Ground = (x, z) => 0f;
        /// <summary>Multiplies blob shadows (VisualTheme.blobShadowStrength).</summary>
        public float ShadowScale = 1f;

        public DLDraw(PrimitiveLibrary lib)
        {
            this.lib = lib;
            int n = System.Enum.GetValues(typeof(Prim)).Length;
            batches = new Batch[n, 2];
            for (int i = 0; i < n; i++) { batches[i, 0] = new Batch(); batches[i, 1] = new Batch(); }
        }

        public void PutM(Prim mesh, Matrix4x4 unityMatrix, Vector4 col, float emit = 0)
        {
            var b = batches[(int)mesh, col.w < 1f ? 1 : 0];
            b.m.Add(unityMatrix); b.col.Add(col); b.emit.Add(emit);
        }

        /// <summary>put(name, px, py, pz, rx, ry, rz, sx, sy, sz, col, emit), in HTML coordinates.</summary>
        public void Put(Prim mesh, float px, float py, float pz, float rx, float ry, float rz, float sx, float sy, float sz, Vector4 col, float emit = 0)
            => PutM(mesh, Js.Trs(px, py, pz, rx, ry, rz, sx, sy, sz), col, emit);

        /// <summary>decal(): a flat disc/ring laid on the terrain, tilted to the local slope.</summary>
        public void Decal(Prim mesh, float x, float z, float rad, Vector4 col, float emit = 0, float lift = 0.06f)
        {
            float e = Mathf.Max(0.8f, Mathf.Min(rad * 0.6f, 5f));
            float gx = (Ground(x + e, z) - Ground(x - e, z)) / (2 * e);
            float gz = (Ground(x, z + e) - Ground(x, z - e)) / (2 * e);
            if (Js.Hypot(gx, gz) > 0.6f) { gx = 0; gz = 0; }
            float l = Js.Hypot(gx, 1, gz), nx = -gx / l, nz = -gz / l;
            float rz = -Mathf.Asin(nx), rx = Mathf.Asin(Mathf.Clamp(nz / Mathf.Cos(rz), -1f, 1f));
            Put(mesh, x, Ground(x, z) + lift + rad * 0.015f, z, rx, 0, rz, rad, 1, rad, col, emit);
        }

        /// <summary>beam(): a box stretched between two points (HTML coordinates).</summary>
        public void Beam(Vector3 a, Vector3 b, float th, Vector4 col, float emit = 0)
        {
            float dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z;
            float len = Js.Hypot(dx, dy, dz); if (len < 0.001f) len = 0.001f;
            float yaw = Mathf.Atan2(dx, dz), pitch = -Mathf.Asin(dy / len);
            Put(Prim.Box, (a.x + b.x) / 2, (a.y + b.y) / 2, (a.z + b.z) / 2, pitch, yaw, 0, th, th, len, col, emit);
        }

        public void Shadow(float x, float z, float rad, float a = 0.28f) => Decal(Prim.Disc, x, z, rad, new Vector4(0, 0, 0, a * ShadowScale), 0, 0.05f);

        /// <summary>Draws everything queued this frame (opaque first, then see-through) and clears the queue.</summary>
        public void Flush()
        {
            if (lib == null || lib.fxOpaque == null || lib.fxTransparent == null) { Clear(); return; }
            int blockIndex = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                var mat = pass == 0 ? lib.fxOpaque : lib.fxTransparent;
                for (int p = 0; p < batches.GetLength(0); p++)
                {
                    var b = batches[p, pass];
                    if (b.m.Count == 0) continue;
                    var mesh = lib.meshes[p];
                    if (mesh == null) continue;
                    for (int start = 0; start < b.m.Count; start += Chunk)
                    {
                        int n = Mathf.Min(Chunk, b.m.Count - start);
                        b.m.CopyTo(start, mBuf, 0, n); b.col.CopyTo(start, cBuf, 0, n); b.emit.CopyTo(start, eBuf, 0, n);
                        if (blockIndex >= blocks.Count) blocks.Add(new MaterialPropertyBlock());
                        var mpb = blocks[blockIndex++];
                        mpb.Clear();
                        mpb.SetVectorArray(InstColor, cBuf);
                        mpb.SetFloatArray(InstEmit, eBuf);
                        var rp = new RenderParams(mat)
                        {
                            matProps = mpb,
                            worldBounds = new Bounds(Vector3.zero, Vector3.one * 6000f),
                            shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                            receiveShadows = false,
                        };
                        Graphics.RenderMeshInstanced(rp, mesh, 0, mBuf, n);
                    }
                }
            }
            Clear();
        }

        void Clear()
        {
            foreach (var b in batches) { b.m.Clear(); b.col.Clear(); b.emit.Clear(); }
        }
    }
}
