using System;
using System.Collections.Generic;
using UnityEngine;

namespace DropLands
{
    /// <summary>
    /// Plays sound effects from the AudioLibrary. Events without a clip play a placeholder synthesized at startup the
    /// way the HTML game's WebAudio code made them (oscillator sweeps and filtered noise, sfx.js), so the game sounds
    /// right before any audio is made. Assign clips in the AudioLibrary asset to replace them.
    /// </summary>
    public sealed class SfxPlayer : MonoBehaviour
    {
        public AudioLibrary library;
        public bool muted;
        readonly List<AudioSource> pool = new List<AudioSource>();
        readonly Dictionary<Sfx, AudioClip> synth = new Dictionary<Sfx, AudioClip>();
        const int Rate = 44100;

        void Awake()
        {
            for (int i = 0; i < 12; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false; s.spatialBlend = 0;
                pool.Add(s);
            }
            BuildSynth();
        }

        public void Play(Sfx id, float pitch = 1f, float volume = 1f)
        {
            if (muted) return;
            AudioClip clip; float vol = volume, p = pitch;
            var e = library != null ? library.Find(id) : null;
            if (e != null) { clip = e.clips[UnityEngine.Random.Range(0, e.clips.Length)]; vol *= e.volume; p *= UnityEngine.Random.Range(e.pitch.x, e.pitch.y); }
            else if (!synth.TryGetValue(id, out clip)) return;
            AudioSource src = null;
            foreach (var s in pool) if (!s.isPlaying) { src = s; break; }
            if (src == null) src = pool[UnityEngine.Random.Range(0, pool.Count)];
            src.pitch = p;
            src.PlayOneShot(clip, vol * (library != null ? library.masterVolume : 0.5f));
        }

        // ---------------------------------------------------------------- the synthesizer (port of sfx.js tone/noise)
        sealed class Buf
        {
            public float[] d;
            public Buf(float seconds) { d = new float[Mathf.CeilToInt(seconds * Rate)]; }
        }

        static float Env(float t, float a, float peak, float dur)
        {
            if (t < 0 || t > dur) return 0;
            if (t < a) return 0.0001f * Mathf.Pow(peak / 0.0001f, t / a);
            return peak * Mathf.Pow(0.0001f / peak, (t - a) / Mathf.Max(0.0001f, dur - a));
        }

        static void Tone(Buf b, string type, float f0, float f1, float dur, float vol, float delay = 0)
        {
            double ph = 0;
            int s0 = (int)(delay * Rate), n = (int)(dur * Rate);
            for (int i = 0; i < n && s0 + i < b.d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = f0 * Mathf.Pow(Mathf.Max(20, f1) / f0, t / dur);
                ph += f / Rate; ph -= Math.Floor(ph);
                float x = (float)ph, v;
                switch (type)
                {
                    case "square": v = x < 0.5f ? 1 : -1; break;
                    case "triangle": v = 1 - 4 * Mathf.Abs(x - 0.5f); break;
                    case "sawtooth": v = 2 * x - 1; break;
                    default: v = Mathf.Sin((float)(ph * Math.PI * 2)); break;
                }
                b.d[s0 + i] += v * Env(t, 0.01f, vol, dur);
            }
        }

        static void Noise(Buf b, float dur, float vol, float f0, float f1, float q = 1, string type = "lowpass", float delay = 0)
        {
            int s0 = (int)(delay * Rate), n = (int)(dur * Rate);
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            var rnd = new System.Random(1234 + (int)(f0 * 7 + dur * 1000));
            double b0 = 0, b1 = 0, b2 = 0, a1 = 0, a2 = 0;
            for (int i = 0; i < n && s0 + i < b.d.Length; i++)
            {
                float t = i / (float)Rate;
                if ((i & 31) == 0)
                {
                    double f = f0 * Math.Pow(Math.Max(30, f1) / f0, t / dur);
                    double w0 = 2 * Math.PI * Math.Min(f, Rate * 0.45) / Rate, cs = Math.Cos(w0), alpha = Math.Sin(w0) / (2 * Math.Max(0.3, q));
                    double a0;
                    if (type == "bandpass") { b0 = alpha; b1 = 0; b2 = -alpha; }
                    else if (type == "highpass") { b0 = (1 + cs) / 2; b1 = -(1 + cs); b2 = (1 + cs) / 2; }
                    else { b0 = (1 - cs) / 2; b1 = 1 - cs; b2 = (1 - cs) / 2; }
                    a0 = 1 + alpha; a1 = -2 * cs / a0; a2 = (1 - alpha) / a0; b0 /= a0; b1 /= a0; b2 /= a0;
                }
                double x = rnd.NextDouble() * 2 - 1;
                double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                b.d[s0 + i] += (float)y * Env(t, 0.01f, vol, dur);
            }
        }

        AudioClip Clip(string name, Buf b)
        {
            var c = AudioClip.Create(name, b.d.Length, 1, Rate, false);
            c.SetData(b.d, 0);
            return c;
        }

        void Add(Sfx id, float seconds, Action<Buf> build) { var b = new Buf(seconds); build(b); synth[id] = Clip(id.ToString(), b); }

        void BuildSynth()
        {
            Add(Sfx.Stretch, 0.1f, b => Tone(b, "triangle", 160, 175, 0.06f, 0.05f));
            Add(Sfx.Launch, 0.8f, b => { Noise(b, 0.7f, 0.35f, 300, 2400, 2, "bandpass"); Tone(b, "sine", 180, 520, 0.35f, 0.15f); });
            Add(Sfx.Boom, 1.2f, b => { Noise(b, 1.1f, 0.9f, 900, 60); Tone(b, "sine", 90, 30, 0.9f, 0.7f); });
            Add(Sfx.BoomBig, 1.2f, b => { Noise(b, 1.1f, 0.9f, 900, 60); Tone(b, "sine", 90, 30, 0.9f, 0.7f); Noise(b, 0.5f, 0.4f, 3000, 400, 0.7f, "lowpass", 0.05f); });
            Add(Sfx.Pick, 0.12f, b => Tone(b, "sine", 660, 990, 0.09f, 0.12f));
            Add(Sfx.Hit, 0.15f, b => { Noise(b, 0.12f, 0.35f, 2500, 500); Tone(b, "square", 160, 80, 0.08f, 0.06f); });
            Add(Sfx.Chop, 0.12f, b => Noise(b, 0.1f, 0.3f, 1800, 700, 3, "bandpass"));
            Add(Sfx.Hurt, 0.25f, b => Tone(b, "square", 300, 120, 0.2f, 0.12f));
            Add(Sfx.Upgrade, 0.5f, b => { float[] f = { 523, 659, 784, 1047 }; for (int i = 0; i < 4; i++) Tone(b, "triangle", f[i], f[i], 0.18f, 0.18f, i * 0.07f); });
            Add(Sfx.Deposit, 0.1f, b => Tone(b, "triangle", 520, 540, 0.08f, 0.12f));
            Add(Sfx.Death, 1.3f, b => Tone(b, "sawtooth", 300, 60, 1.2f, 0.25f));
            Add(Sfx.Treasure, 0.5f, b => { float[] f = { 784, 988, 1175, 1568 }; for (int i = 0; i < 4; i++) Tone(b, "sine", f[i], f[i], 0.25f, 0.18f, i * 0.06f); });
            Add(Sfx.Kill, 0.3f, b => Tone(b, "triangle", 400, 900, 0.25f, 0.2f));
            Add(Sfx.Growl, 0.3f, b => Tone(b, "sawtooth", 190, 150, 0.25f, 0.08f));
            Add(Sfx.Bite, 0.12f, b => { Noise(b, 0.08f, 0.5f, 3500, 900, 2, "bandpass"); Tone(b, "square", 520, 260, 0.06f, 0.06f); });
            Add(Sfx.Deny, 0.15f, b => Tone(b, "square", 180, 150, 0.12f, 0.08f));
            Add(Sfx.Howl, 0.8f, b => { Tone(b, "sine", 420, 760, 0.35f, 0.09f); Tone(b, "sine", 760, 520, 0.4f, 0.08f, 0.35f); });
            Add(Sfx.Heavy, 0.35f, b => { Noise(b, 0.3f, 0.6f, 1600, 120); Tone(b, "sine", 110, 45, 0.3f, 0.45f); Tone(b, "square", 220, 90, 0.12f, 0.08f); });
            Add(Sfx.Splash, 0.8f, b => { Noise(b, 0.5f, 0.4f, 5200, 900, 0.7f, "bandpass"); Noise(b, 0.3f, 0.3f, 900, 180, 0.8f); Tone(b, "sine", 220, 90, 0.16f, 0.16f); });
            Add(Sfx.Horn, 1.1f, b => { for (float t = 0; t < 0.9f; t += 0.55f) { Tone(b, "sine", 1500, 2100, 0.16f, 0.07f, t); Tone(b, "sine", 2050, 2350, 0.2f, 0.07f, t + 0.2f); } });
        }
    }
}
