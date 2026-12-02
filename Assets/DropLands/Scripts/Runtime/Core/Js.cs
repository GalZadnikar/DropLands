using System;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// The game simulates in the HTML prototype's own coordinates (x right, y up, the valley runs toward -z, angles as
    /// in its code), so every formula ports 1:1. Only views convert: Unity is left-handed, so z flips.
    /// Plus the small helpers the HTML code uses everywhere (damp, smoothstep, JS rounding, short numbers).
    /// </summary>
    public static class Js
    {
        public static Vector3 ToUnity(float x, float y, float z) => new Vector3(x, y, -z);
        public static Vector3 ToUnity(Vector3 js) => new Vector3(js.x, js.y, -js.z);
        public static Vector3 FromUnity(Vector3 u) => new Vector3(u.x, u.y, -u.z);

        /// <summary>The HTML trs() rotation (Ry * Rx * Rz, radians) as a Unity rotation.</summary>
        public static Quaternion Euler(float rx, float ry, float rz) =>
            Quaternion.Euler(-rx * Mathf.Rad2Deg, -ry * Mathf.Rad2Deg, rz * Mathf.Rad2Deg);

        public static Quaternion Yaw(float ry) => Quaternion.Euler(0f, -ry * Mathf.Rad2Deg, 0f);

        /// <summary>The HTML trs(): translation, rotation, scale, as a Unity matrix (meshes are z-flipped at import).</summary>
        public static Matrix4x4 Trs(float px, float py, float pz, float rx, float ry, float rz, float sx, float sy, float sz) =>
            Matrix4x4.TRS(new Vector3(px, py, -pz), Euler(rx, ry, rz), new Vector3(sx, sy, sz));

        /// <summary>faceYaw(dx, dz): the yaw that faces a direction.</summary>
        public static float FaceYaw(float dx, float dz) => Mathf.Atan2(-dx, -dz);

        public static float Damp(float a, float b, float k, float dt) => a + (b - a) * (1f - Mathf.Exp(-k * dt));
        public static float DampAngle(float a, float b, float k, float dt) => a + WrapPi(b - a) * (1f - Mathf.Exp(-k * dt));
        public static float WrapPi(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a));

        public static float Smooth01(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        public static float Hypot(float x, float z) => Mathf.Sqrt(x * x + z * z);
        public static float Hypot(float x, float y, float z) => Mathf.Sqrt(x * x + y * y + z * z);
        public static float Dist(float ax, float az, float bx, float bz) => Hypot(ax - bx, az - bz);
        public static float Rand(float a, float b) => a + UnityEngine.Random.value * (b - a);
        public static float EaseOut(float x) => 1f - (1f - x) * (1f - x);

        /// <summary>JavaScript's Math.round (halves round up).</summary>
        public static int Round(double v) => (int)Math.Floor(v + 0.5);
        public static double RoundTo(double v, int decimals)
        {
            double p = Math.Pow(10, decimals);
            return Math.Floor(v * p + 0.5) / p;
        }

        /// <summary>fmt(): short numbers for the UI: 999, 1.2k, 15k, 1.5m, 2.3b (rounded down).</summary>
        public static string Fmt(double n)
        {
            double v = Math.Floor(n + 0.5), a = Math.Abs(v);
            string sg = v < 0 ? "-" : "";
            if (a < 1000) return (Math.Floor(n * 10 + 0.5) / 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
            (double d, string u)[] units = { (1e9, "b"), (1e6, "m"), (1e3, "k") };
            foreach (var (d, u) in units)
            {
                if (a < d) continue;
                double x = a / d;
                double shown = x < 10 ? Math.Floor(x * 10) / 10 : Math.Floor(x);
                return sg + shown.ToString(System.Globalization.CultureInfo.InvariantCulture) + u;
            }
            return v.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        public static double NowMs => (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
    }

    /// <summary>mulberry32, bit for bit as in the HTML code (the same seeds give the same numbers).</summary>
    public sealed class Mulberry32
    {
        uint s;
        public Mulberry32(int seed) { s = unchecked((uint)seed); }
        public double Next()
        {
            unchecked
            {
                s += 0x6D2B79F5u;
                uint t = (s ^ (s >> 15)) * (1u | s);
                t = (t + ((t ^ (t >> 7)) * (61u | t))) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
    }

    /// <summary>Raw colour numbers as the HTML code writes them ([r, g, b, a], 0..1, never colour-space converted).</summary>
    [Serializable]
    public struct Rgba
    {
        public float r, g, b, a;
        public Rgba(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static implicit operator Vector4(Rgba c) => new Vector4(c.r, c.g, c.b, c.a);
        public static implicit operator Rgba(Color c) => new Rgba(c.r, c.g, c.b, c.a);
        public Rgba WithA(float alpha) => new Rgba(r, g, b, alpha);
        public Rgba Scale(float k) => new Rgba(r * k, g * k, b * k, a);
    }
}
