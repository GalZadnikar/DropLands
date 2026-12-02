using System;
using System.Collections.Generic;

namespace DropLands
{
    /// <summary>
    /// The slingshot pull, ported from config.js (pullCurve, pullLanding, pullSlope, pullAt, aimMove, slackMove,
    /// aimGain). Full power is always pullPx px of finger away; out of the 14 m "changed your mind" zone it aims like
    /// Slingshot 1, then each px covers a little more ground, smoothly, so long ranges still fit the same finger
    /// distance. Finger units are the HTML game's CSS px (the game converts screen pixels).
    /// </summary>
    public sealed class AimModel
    {
        const int N = 208;

        public sealed class Curve
        {
            public double P, x0, W, kb, A, cut, range, h, c, amp;
            public readonly double[] s = new double[N + 1];
            public readonly double[] d = new double[N + 1];
        }

        /// <summary>One pull in progress (HTML G.aim).</summary>
        public sealed class State
        {
            public float sx, sy;          // where the finger pressed (CSS px, y down)
            public float lx, ly; public double lt; // last finger position and time (ms)
            public float vx, vy;          // the elastic's pull (px)
            public float pull, power, side, dx, dz = -1;
            public int lastStep;
        }

        readonly AimConfig C;
        readonly Dictionary<double, Curve> cache = new Dictionary<double, Curve>();

        public AimModel(AimConfig config) { C = config; }

        static double Softplus(double z) => z > 30 ? z : Math.Log(1 + Math.Exp(z));
        static double BendD(double c, double t) => c < 1e-4 ? 2 * t : c * (Math.Exp(c * t) - 1) / (Math.Exp(c) - 1 - c);

        public Curve PullCurve(double range)
        {
            if (cache.TryGetValue(range, out var k)) return k;
            double P = C.pullPx, cut = Math.Min(C.cancelM, range * 0.5);
            double x0 = Math.Min(P * 0.6, Math.Max(C.deadMin, cut * P / range)), W = P - x0;
            double kb = Math.Min(C.nearMetresPerPx, (range - cut) / W), A = Math.Max(0, range - cut - kb * W), h = W / N;
            k = new Curve { P = P, x0 = x0, W = W, kb = kb, A = A, cut = cut, range = range, h = h, c = 0, amp = A };
            double cap = A > 0 ? C.steep * A / W : 0, w = 0.15 * cap, off = cap > 0 ? w * Softplus(cap / w) - cap : 0;
            Func<double, double> extra = e => cap > 0 ? cap - w * Softplus((cap - e) / w) + off : 0;
            var kk = k;
            Func<double, double, double> fill = (c, amp) =>
            {
                for (int i = 0; i <= N; i++) kk.s[i] = kb + extra(amp * BendD(c, i / (double)N) / W);
                kk.d[0] = 0;
                for (int i = 1; i <= N; i++) kk.d[i] = kk.d[i - 1] + (kk.s[i - 1] + kk.s[i]) * h / 2;
                return kk.d[N];
            };
            Action<double> solve = c =>
            {
                double lo = 0, hi = A * 60;
                for (int i = 0; i < 30; i++) { double m = (lo + hi) / 2; if (fill(c, m) < range - cut) lo = m; else hi = m; }
                kk.c = c; kk.amp = hi; fill(c, hi);
            };
            double band = Math.Min(C.bandM, cut + (range - cut) * 0.5);
            Func<double, double> ratio = c => { solve(c); return PullSlope(PullAt(kk, band), range, kk) / kb; };
            if (A > 0 && ratio(0) > C.bandX)
            {
                double lo = 0, hi = 40;
                for (int i = 0; i < 20; i++) { double m = (lo + hi) / 2; if (ratio(m) > C.bandX) lo = m; else hi = m; }
                solve(hi);
            }
            else solve(0);
            cache[range] = k;
            return k;
        }

        /// <summary>Landing distance (m, 0..range) for a pull of px.</summary>
        public double PullLanding(double px, double range, Curve k = null)
        {
            k ??= PullCurve(range);
            if (px <= 0) return 0;
            if (px <= k.x0) return k.cut * px / k.x0;
            if (px >= k.P) return range;
            double u = (px - k.x0) / k.h; int i = Math.Min(N - 1, (int)Math.Floor(u)); double t = (u - i) * k.h;
            return Math.Min(range, k.cut + k.d[i] + k.s[i] * t + (k.s[i + 1] - k.s[i]) * t * t / (2 * k.h));
        }

        public double PullSlope(double px, double range, Curve k = null)
        {
            k ??= PullCurve(range);
            if (px < k.x0) return px < 0 ? 0 : k.cut / k.x0;
            if (px >= k.P) return 0;
            double u = (px - k.x0) / k.h; int i = Math.Min(N - 1, (int)Math.Floor(u));
            return k.s[i] + (k.s[i + 1] - k.s[i]) * (u - i);
        }

        public double PullAt(Curve k, double m)
        {
            if (m <= k.cut) return Math.Max(0, m) / k.cut * k.x0;
            double lo = k.x0, hi = k.P;
            for (int i = 0; i < 50; i++) { double mid = (lo + hi) / 2; if (PullLanding(mid, k.range, k) < m) lo = mid; else hi = mid; }
            return (lo + hi) / 2;
        }

        public float AimGain(float shot, float speed)
        {
            float far = Js.Smooth01(C.fineFrom, C.fineTo, shot), slow = 1 - Js.Smooth01(C.fineSlow.x, C.fineSlow.y, speed);
            return 1 - (1 - C.fineGain) * far * slow;
        }

        static float SlackMove(float v, float move, float g, float f, float S)
        {
            if (S <= 1e-6f) return f;
            float slip = (f - move) - v;
            if (move * slip > 0)
            {
                float t = Math.Max(0, Math.Min(1, (Math.Abs(slip) - 0.4f * S) / (0.6f * S)));
                g += (1 - g) * t * t * (3 - 2 * t);
            }
            return Math.Max(f - S, Math.Min(f + S, v + move * g));
        }

        public State Begin(float x, float y, double nowMs) => new State { sx = x, sy = y, lx = x, ly = y, lt = nowMs };

        /// <summary>One finger move (aimMove): updates pull, power, side and direction. Returns the sideways pull -1..1 (for the knob).</summary>
        public float Move(State a, float x, float y, double nowMs, float range)
        {
            float P = C.pullPx, SW = C.sidePx;
            float mdx = x - a.lx, mdy = y - a.ly;
            float speed = Js.Hypot(mdx, mdy) / (float)Math.Max(0.008, (nowMs - a.lt) / 1000.0);
            a.lx = x; a.ly = y; a.lt = nowMs;
            float gain = AimGain(Math.Max(10, a.power * range), speed);
            float fx = x - a.sx, fy = y - a.sy, S = C.slack;
            a.vx = SlackMove(a.vx, mdx, gain, fx, S * Math.Max(0, 1 - Math.Abs(fx) / SW));
            a.vy = SlackMove(a.vy, mdy, gain, fy, S);
            a.vx = Math.Max(-SW, Math.Min(SW, a.vx)); a.vy = Math.Max(-20, Math.Min(P, a.vy));
            float ox = x - a.sx, oy = y - a.sy;
            if (a.vy >= P && oy > a.vy) a.sy += oy - a.vy;
            else if (a.vy <= -20 && oy < a.vy) a.sy += oy - a.vy;
            if (Math.Abs(a.vx) >= SW && ox * a.vx > 0 && Math.Abs(ox) > Math.Abs(a.vx)) a.sx += ox - a.vx;
            a.pull = Math.Max(0, Math.Min(1, a.vy / P));
            a.power = (float)(PullLanding(a.vy, range) / range);
            float sx = Math.Max(-1, Math.Min(1, a.vx / SW));
            a.side = Math.Sign(sx) * (float)Math.Pow(Math.Abs(sx), 1.6);
            float ang = -a.side * C.MaxAngle;
            a.dx = (float)Math.Sin(ang); a.dz = -(float)Math.Cos(ang);
            return sx;
        }
    }
}
