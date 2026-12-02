using System;
using System.Collections.Generic;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// The valley's ground, a port of world.js (baseHeight, lakes in dips, plateaus with wobbly cliffs, ramps) and its
    /// mesh builders (groundMesh, plateauMesh). Heights in HTML coordinates. Built from the WorldLayout.
    /// </summary>
    public sealed class DLTerrain
    {
        readonly WorldRules W;
        readonly List<WorldLayout.Lake> lakes;
        readonly List<WorldLayout.Plateau> plateaus;
        readonly List<WorldLayout.Ramp> ramps = new List<WorldLayout.Ramp>();

        public IReadOnlyList<WorldLayout.Lake> Lakes => lakes;
        public IReadOnlyList<WorldLayout.Plateau> Plateaus => plateaus;
        public IReadOnlyList<WorldLayout.Ramp> Ramps => ramps;

        public DLTerrain(WorldLayout layout, WorldRules rules)
        {
            W = rules;
            lakes = layout.lakes;
            plateaus = layout.plateaus;
            foreach (var p in plateaus) ramps.AddRange(p.ramps);
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        static float Smooth(float a, float b, float x) { float t = Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        static double Hash2(int ix, int iz)
        {
            unchecked
            {
                uint h = (uint)ix * 374761393u + (uint)iz * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / 4294967296.0;
            }
        }

        static float ValueNoise(float x, float z)
        {
            int ix = (int)Math.Floor(x), iz = (int)Math.Floor(z);
            float fx = x - ix, fz = z - iz;
            float ux = fx * fx * (3 - 2 * fx), uz = fz * fz * (3 - 2 * fz);
            float a = (float)Hash2(ix, iz), b = (float)Hash2(ix + 1, iz), c = (float)Hash2(ix, iz + 1), d = (float)Hash2(ix + 1, iz + 1);
            return Lerp(Lerp(a, b, ux), Lerp(c, d, ux), uz) * 2 - 1;
        }

        /// <summary>Flat valley floor; the ground rises into rolling walls outside the play area.</summary>
        public float BaseHeight(float x, float z)
        {
            float side = Mathf.Abs(x);
            float o = Mathf.Max(Smooth(W.maxX - 4, W.maxX + 20, side), Mathf.Max(Smooth(W.maxZ - 6, W.maxZ + 30, z), Smooth(-W.minZ - 6, -W.minZ + 30, -z)));
            if (o <= 0) return 0;
            float hills = 10 * ValueNoise(x / 40 + 11.3f, z / 40 - 4.1f) + 4 * ValueNoise(x / 15 - 7.7f, z / 15 + 2.9f) + 8;
            return o * hills + Smooth(W.maxX, W.maxX + 60, side) * 30
                + Smooth(W.maxZ, W.maxZ + 60, z) * 18 + Smooth(-W.minZ, -W.minZ + 60, -z) * 24;
        }

        public float GroundAt(float x, float z)
        {
            float h = BaseHeight(x, z);
            foreach (var l in lakes)
            {
                float d = Js.Hypot(x - l.x, z - l.z);
                if (d < l.r + 4) h = Lerp(l.y, h, Smooth(l.r + 1, l.r + 4, d));
            }
            return h;
        }

        public static float EdgeRadius(WorldLayout.Plateau p, float x, float z)
        {
            float a = Mathf.Atan2(z - p.z, x - p.x);
            return p.r * (1 + 0.12f * Mathf.Sin(3 * a + p.ph) + 0.06f * Mathf.Sin(5 * a + 2 * p.ph));
        }

        static bool InsidePlateau(WorldLayout.Plateau p, float x, float z)
        {
            float d = Js.Hypot(x - p.x, z - p.z);
            return d < p.r * 1.2f && d < EdgeRadius(p, x, z);
        }

        public static float RampHeight(WorldLayout.Ramp r, float x, float z, float pad = 0)
        {
            float dx = r.bx - r.ax, dz = r.bz - r.az, len = Js.Hypot(dx, dz);
            float ux = dx / len, uz = dz / len;
            float t = ((x - r.ax) * ux + (z - r.az) * uz) / len;
            float side = Mathf.Abs((x - r.ax) * -uz + (z - r.az) * ux);
            if (t < -pad / len || t > 1 + (2.5f + pad) / len || side > r.w / 2 + pad) return float.NegativeInfinity;
            return Lerp(r.h0, r.h1, Clamp01(t));
        }

        public float PlateauTop(float x, float z)
        {
            float top = float.NegativeInfinity;
            foreach (var p in plateaus) if (p.h > top && InsidePlateau(p, x, z)) top = p.h;
            return top;
        }

        /// <summary>The walkable height at (x, z): valley floor, plateau tops and ramps.</summary>
        public float HeightAt(float x, float z)
        {
            float h = Mathf.Max(GroundAt(x, z), PlateauTop(x, z));
            foreach (var r in ramps) { float rh = RampHeight(r, x, z); if (rh > h) h = rh; }
            return h;
        }

        public bool InLake(float x, float z, float pad = 2)
        {
            foreach (var l in lakes) if (Js.Hypot(x - l.x, z - l.z) < l.r + pad) return true;
            return false;
        }

        /// <summary>Where the blue water starts (the disc of r + 0.6 under a sand ring).</summary>
        public static float WaterEdge(WorldLayout.Lake l) => 0.86f * 1.05f * (l.r + 0.6f);

        /// <summary>How deep into a lake (x, z) is: 0 on dry land or sand, 1 once sinkIn m into the water.</summary>
        public float WaterAt(float x, float z, float sinkIn, out WorldLayout.Lake lake)
        {
            foreach (var l in lakes)
            {
                float d = Js.Hypot(x - l.x, z - l.z), e = WaterEdge(l);
                if (d < e) { lake = l; return Clamp01((e - d) / sinkIn); }
            }
            lake = null;
            return 0;
        }

        public Vector2 ShoreOf(float x, float z, float pad = 1.2f)
        {
            foreach (var l in lakes)
            {
                float dx = x - l.x, dz = z - l.z, d = Js.Hypot(dx, dz);
                if (d < l.r + pad)
                {
                    float k = (l.r + pad) / (d > 0 ? d : 1);
                    return new Vector2(l.x + (d > 0 ? dx * k : l.r + pad), l.z + (d > 0 ? dz * k : 0));
                }
            }
            return new Vector2(x, z);
        }

        // ------------------------------------------------------------------ meshes (HTML MeshBuilder: flat triangles)

        /// <summary>Collects flat-shaded triangles in HTML space and converts them to a Unity mesh (z flipped).</summary>
        public sealed class TriBuilder
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector3> n = new List<Vector3>();
            readonly List<Color> c = new List<Color>();

            public void Tri(Vector3 a, Vector3 b, Vector3 cc, Color col)
            {
                Vector3 nn = Vector3.Cross(b - a, cc - a);
                float l = nn.magnitude; nn = l > 0 ? nn / l : Vector3.up;
                // to Unity: flip z of points and normal, and reverse the winding
                Vector3 fa = Js.ToUnity(a), fb = Js.ToUnity(b), fc = Js.ToUnity(cc), fn = Js.ToUnity(nn);
                v.Add(fa); v.Add(fc); v.Add(fb);
                n.Add(fn); n.Add(fn); n.Add(fn);
                c.Add(col); c.Add(col); c.Add(col);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col) { Tri(a, b, cc, col); Tri(a, cc, d, col); }

            /// <summary>orientTri: wind so the face points along `want`.</summary>
            public void OrientTri(Vector3 a, Vector3 b, Vector3 cc, Vector3 want, Color col)
            {
                Vector3 nn = Vector3.Cross(b - a, cc - a);
                if (Vector3.Dot(nn, want) < 0) Tri(a, cc, b, col); else Tri(a, b, cc, col);
            }

            public void OrientQuad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 want, Color col) { OrientTri(a, b, cc, want, col); OrientTri(a, cc, d, want, col); }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(v); m.SetNormals(n); m.SetColors(c);
                var idx = new int[v.Count];
                for (int i = 0; i < idx.Length; i++) idx[i] = i;
                m.SetTriangles(idx, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        /// <summary>groundMesh(): 4 m quads, zone colours by distance, a little per-quad noise, hilltops lighter.</summary>
        public Mesh BuildGround(VisualTheme theme, int seed = 7)
        {
            if (theme.groundSmooth) return BuildGroundSmooth(theme, seed);
            var rnd = new Mulberry32(seed);
            var m = new TriBuilder();
            const float step = 4;
            float x0 = W.minX - 92, x1 = W.maxX + 92, z0 = W.minZ - 92, z1 = W.maxZ + 72;
            Color[] zc = theme.zoneColors;
            for (float x = x0; x < x1; x += step)
                for (float z = z0; z < z1; z += step)
                {
                    float cx = x + step / 2, cz = z + step / 2;
                    float d = Js.Hypot(cx, cz);
                    float t = Mathf.Min(zc.Length - 1, d / theme.zoneSpan);
                    int i = (int)Mathf.Floor(t); float f = t - i;
                    Color a = zc[i], b = zc[Mathf.Min(zc.Length - 1, i + 1)];
                    float blend = Mathf.Max(0, (f - 0.75f) / 0.25f);
                    float nz = 0.93f + (float)rnd.Next() * theme.groundNoise;
                    bool outside = cx < W.minX || cx > W.maxX || cz < W.minZ || cz > W.maxZ;
                    float hc = HeightAt0(cx, cz);
                    float lift = Clamp01(0.5f + hc * 0.045f);
                    float k = (outside ? 0.8f : 1f) * (0.86f + 0.24f * lift);
                    var col = new Color(
                        (a.r + (b.r - a.r) * blend) * nz * k + 0.04f * lift,
                        (a.g + (b.g - a.g) * blend) * nz * k,
                        (a.b + (b.b - a.b) * blend) * nz * k, 1);
                    m.Quad(P(x, z + step), P(x + step, z + step), P(x + step, z), P(x, z), col);
                }
            return m.ToMesh("DL_Ground");
        }

        /// <summary>The same ground with shared vertices: smooth normals and zone colours that blend across squares.</summary>
        Mesh BuildGroundSmooth(VisualTheme theme, int seed)
        {
            var rnd = new Mulberry32(seed);
            const float step = 4;
            float x0 = W.minX - 92, x1 = W.maxX + 92, z0 = W.minZ - 92, z1 = W.maxZ + 72;
            int nx = Mathf.CeilToInt((x1 - x0) / step) + 1, nz = Mathf.CeilToInt((z1 - z0) / step) + 1;
            var v = new Vector3[nx * nz]; var c = new Color[nx * nz];
            Color[] zc = theme.zoneColors;
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                {
                    float x = x0 + ix * step, z = z0 + iz * step, h = GroundAt(x, z);
                    v[ix * nz + iz] = Js.ToUnity(x, h, z);
                    float t = Mathf.Min(zc.Length - 1, Js.Hypot(x, z) / theme.zoneSpan);
                    int i = (int)Mathf.Floor(t); float f = t - i;
                    Color a = zc[i], b = zc[Mathf.Min(zc.Length - 1, i + 1)];
                    float blend = Js.Smooth01(0.55f, 1f, f);
                    float n = 1f - theme.groundNoise * 0.5f + (float)rnd.Next() * theme.groundNoise;
                    bool outside = x < W.minX || x > W.maxX || z < W.minZ || z > W.maxZ;
                    float lift = Clamp01(0.5f + h * 0.045f);
                    float k = (outside ? 0.8f : 1f) * (0.9f + 0.16f * lift) * n;
                    c[ix * nz + iz] = new Color((a.r + (b.r - a.r) * blend) * k, (a.g + (b.g - a.g) * blend) * k, (a.b + (b.b - a.b) * blend) * k, 1);
                }
            var tris = new int[(nx - 1) * (nz - 1) * 6];
            int ti = 0;
            for (int ix = 0; ix < nx - 1; ix++)
                for (int iz = 0; iz < nz - 1; iz++)
                {
                    int i00 = ix * nz + iz, i01 = i00 + 1, i10 = i00 + nz, i11 = i10 + 1;
                    // HTML z runs toward the camera, Unity z away: this winding faces up after the flip
                    tris[ti++] = i00; tris[ti++] = i10; tris[ti++] = i01;
                    tris[ti++] = i01; tris[ti++] = i10; tris[ti++] = i11;
                }
            var m = new Mesh { name = "DL_Ground", indexFormat = v.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.vertices = v; m.colors = c; m.triangles = tris;
            m.RecalculateNormals();
            if (m.normals.Length > 0 && m.normals[0].y < 0) { System.Array.Reverse(tris); m.triangles = tris; m.RecalculateNormals(); }
            m.RecalculateBounds();
            return m;
        }

        Vector3 P(float x, float z) => new Vector3(x, GroundAt(x, z), z);
        float HeightAt0(float x, float z) => GroundAt(x, z);

        /// <summary>plateauMesh(): grassy tops, a grass lip, banded rock cliffs, dirt ramps with stone steps.</summary>
        public Mesh BuildPlateaus(VisualTheme theme)
        {
            var m = new TriBuilder();
            Color[] zc = theme.zoneColors, bandsC = theme.cliffBands;
            foreach (var p in plateaus)
            {
                const int N = 30;
                var ring = new Vector2[N];
                for (int i = 0; i < N; i++)
                {
                    float a = i / (float)N * Mathf.PI * 2, x = p.x + Mathf.Cos(a), z = p.z + Mathf.Sin(a);
                    float r = EdgeRadius(p, x, z);
                    ring[i] = new Vector2(p.x + Mathf.Cos(a) * r, p.z + Mathf.Sin(a) * r);
                }
                float t = Mathf.Min(zc.Length - 1, Js.Hypot(p.x, p.z) / theme.zoneSpan);
                Color z0 = zc[(int)Mathf.Floor(t)];
                var top = new Color(z0.r * 1.08f + 0.03f, z0.g * 1.08f, z0.b * 1.08f, 1);
                int bands = Mathf.Max(2, Js.Round(p.h / 2));
                var lip = new Color(top.r * 0.8f, top.g * 0.8f, top.b * 0.8f, 1);
                for (int i = 0; i < N; i++)
                {
                    Vector2 r0 = ring[i], r1 = ring[(i + 1) % N];
                    m.OrientTri(new Vector3(p.x, p.h, p.z), new Vector3(r0.x, p.h, r0.y), new Vector3(r1.x, p.h, r1.y), Vector3.up, top);
                    var o = new Vector3((r0.x + r1.x) / 2 - p.x, 0, (r0.y + r1.y) / 2 - p.z);
                    m.OrientQuad(new Vector3(r0.x, p.h, r0.y), new Vector3(r1.x, p.h, r1.y), new Vector3(r1.x, p.h - 0.45f, r1.y), new Vector3(r0.x, p.h - 0.45f, r0.y), o, lip);
                    for (int b = 0; b < bands; b++)
                    {
                        float y0 = p.h - 0.45f - (p.h - 0.45f + 1) * b / bands, y1 = p.h - 0.45f - (p.h - 0.45f + 1) * (b + 1) / bands;
                        float k = 0.92f + 0.08f * Mathf.Sin(i * 2.3f + b);
                        Color bc = bandsC[(b + p.id) % bandsC.Length];
                        var c = new Color(bc.r * k, bc.g * k, bc.b * k, 1);
                        m.OrientQuad(new Vector3(r0.x, y0, r0.y), new Vector3(r1.x, y0, r1.y), new Vector3(r1.x, y1, r1.y), new Vector3(r0.x, y1, r0.y), o, c);
                    }
                }
            }
            foreach (var r in ramps)
            {
                float dx = r.bx - r.ax, dz = r.bz - r.az, len = Js.Hypot(dx, dz), px = -dz / len * r.w / 2, pz = dx / len * r.w / 2;
                var fl = new Vector3(r.ax + px, r.h0 + 0.03f, r.az + pz); var fr = new Vector3(r.ax - px, r.h0 + 0.03f, r.az - pz);
                var tl = new Vector3(r.bx + px, r.h1 + 0.03f, r.bz + pz); var tr = new Vector3(r.bx - px, r.h1 + 0.03f, r.bz - pz);
                m.OrientQuad(fl, fr, tr, tl, Vector3.up, theme.rampTop);
                float lo = Mathf.Min(r.h0, r.h1) - 1;
                m.OrientQuad(fl, tl, new Vector3(tl.x, lo, tl.z), new Vector3(fl.x, lo, fl.z), new Vector3(px, 0, pz), theme.rampSide);
                m.OrientQuad(fr, tr, new Vector3(tr.x, lo, tr.z), new Vector3(fr.x, lo, fr.z), new Vector3(-px, 0, -pz), theme.rampSide);
                int steps = (int)Mathf.Floor(len / 2.2f);
                for (int i = 1; i < steps; i++)
                {
                    float u = i / (float)steps, cx = r.ax + dx * u, cz = r.az + dz * u, y = Lerp(r.h0, r.h1, u) + 0.05f;
                    float ex = dx / len * 0.35f, ez = dz / len * 0.35f;
                    m.OrientQuad(new Vector3(cx + px * 0.9f - ex, y, cz + pz * 0.9f - ez), new Vector3(cx + px * 0.9f + ex, y, cz + pz * 0.9f + ez),
                        new Vector3(cx - px * 0.9f + ex, y, cz - pz * 0.9f + ez), new Vector3(cx - px * 0.9f - ex, y, cz - pz * 0.9f - ez), Vector3.up, theme.rampSteps);
                }
            }
            return m.ToMesh("DL_Plateaus");
        }
    }
}
