using System.Collections.Generic;
using UnityEngine;

namespace DropLands.EditorTools
{
    /// <summary>
    /// Bakes HTML "parts" (primitive mesh + 4x4 matrix + rgba + emissive, in HTML space) into one Unity mesh: vertex
    /// colours carry the part colours, UV2.x the emissive number, z is flipped and the winding reversed. Normals are
    /// mat3(M) * n like the HTML vertex shader. Opaque and see-through parts go to separate submeshes.
    /// </summary>
    public static class MeshBaker
    {
        public struct Part
        {
            public string mesh;
            public Matrix4x4 m; // HTML space
            public Color col;   // rgba as in the HTML code
            public float emit;
        }

        public static Matrix4x4 FromJs(List<object> m)
        {
            var M = new Matrix4x4();
            for (int c = 0; c < 4; c++) for (int r = 0; r < 4; r++) M[r, c] = MiniJson.F(m[c * 4 + r]);
            return M;
        }

        /// <summary>The HTML trs(): T * Ry * Rx * Rz * S, in HTML space.</summary>
        public static Matrix4x4 JsTrs(float px, float py, float pz, float rx, float ry, float rz, float sx, float sy, float sz)
        {
            float cx = Mathf.Cos(rx), sxr = Mathf.Sin(rx), cy = Mathf.Cos(ry), syr = Mathf.Sin(ry), cz = Mathf.Cos(rz), szr = Mathf.Sin(rz);
            float m00 = cy * cz + syr * sxr * szr, m01 = -cy * szr + syr * sxr * cz, m02 = syr * cx;
            float m10 = cx * szr, m11 = cx * cz, m12 = -sxr;
            float m20 = -syr * cz + cy * sxr * szr, m21 = syr * szr + cy * sxr * cz, m22 = cy * cx;
            var M = Matrix4x4.identity;
            M[0, 0] = m00 * sx; M[0, 1] = m01 * sy; M[0, 2] = m02 * sz; M[0, 3] = px;
            M[1, 0] = m10 * sx; M[1, 1] = m11 * sy; M[1, 2] = m12 * sz; M[1, 3] = py;
            M[2, 0] = m20 * sx; M[2, 1] = m21 * sy; M[2, 2] = m22 * sz; M[2, 3] = pz;
            return M;
        }

        /// <summary>primitives: name -> float[] (9 per vertex: pos, normal, colour; triangle list, HTML winding).</summary>
        public static Mesh Bake(string name, IList<Part> parts, Dictionary<string, float[]> primitives, Matrix4x4? relativeTo = null)
        {
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var cols = new List<Color>(); var uv2 = new List<Vector2>();
            var opaque = new List<int>(); var trans = new List<int>();
            Matrix4x4 inv = relativeTo.HasValue ? relativeTo.Value.inverse : Matrix4x4.identity;
            foreach (var p in parts)
            {
                if (!primitives.TryGetValue(p.mesh, out var data)) { Debug.LogWarning($"[DropLands] unknown primitive '{p.mesh}' in {name}"); continue; }
                var M = inv * p.m;
                var idx = p.col.a < 1f ? trans : opaque;
                int nv = data.Length / 9;
                for (int t = 0; t < nv; t += 3)
                {
                    int b = verts.Count;
                    for (int k = 0; k < 3; k++)
                    {
                        int o = (t + k) * 9;
                        var pos = M.MultiplyPoint3x4(new Vector3(data[o], data[o + 1], data[o + 2]));
                        var n = M.MultiplyVector(new Vector3(data[o + 3], data[o + 4], data[o + 5]));
                        n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
                        verts.Add(new Vector3(pos.x, pos.y, -pos.z));
                        norms.Add(new Vector3(n.x, n.y, -n.z));
                        cols.Add(new Color(data[o + 6] * p.col.r, data[o + 7] * p.col.g, data[o + 8] * p.col.b, p.col.a));
                        uv2.Add(new Vector2(p.emit, 0));
                    }
                    // the z flip mirrors the mesh: reverse the winding so faces stay outward
                    idx.Add(b); idx.Add(b + 2); idx.Add(b + 1);
                }
            }
            // smoothed normals (averaged over vertices at the same spot) in UV3: outlines push out along them so
            // faceted meshes don't crack open at their hard edges
            var acc = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 v) => new Vector3Int(Mathf.RoundToInt(v.x * 1000), Mathf.RoundToInt(v.y * 1000), Mathf.RoundToInt(v.z * 1000));
            for (int i = 0; i < verts.Count; i++) { var k = Key(verts[i]); acc.TryGetValue(k, out var sum); acc[k] = sum + norms[i]; }
            // stored as 4 components: Unity's vertex compression packs 3-component UVs into half2 and drops z
            var smooth = new List<Vector4>(verts.Count);
            for (int i = 0; i < verts.Count; i++) { var sn = acc[Key(verts[i])]; Vector3 d = sn.sqrMagnitude > 1e-8f ? sn.normalized : norms[i]; smooth.Add(new Vector4(d.x, d.y, d.z, 0f)); }
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetColors(cols); mesh.SetUVs(1, uv2); mesh.SetUVs(3, smooth);
            if (trans.Count > 0 && opaque.Count > 0) { mesh.subMeshCount = 2; mesh.SetTriangles(opaque, 0); mesh.SetTriangles(trans, 1); }
            else { mesh.subMeshCount = 1; mesh.SetTriangles(opaque.Count > 0 ? opaque : trans, 0); }
            mesh.RecalculateBounds();
            return mesh;
        }

        public static bool HasTransparent(IList<Part> parts) { foreach (var p in parts) if (p.col.a < 1f) return true; return false; }
        public static bool HasOpaque(IList<Part> parts) { foreach (var p in parts) if (p.col.a >= 1f) return true; return false; }
    }
}
