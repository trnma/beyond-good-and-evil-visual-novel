using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace BeyondVN
{
    enum Ins { Piano, Pad, Organ, Bell, Pluck, Flute, Horn, Box, Bass }

    enum Sfx { Click, Page, Chapter, MaskOn, MaskOff, Keep, Pass, Abyss, Heights }

    /// <summary>
    /// A small additive / plucked-string synthesizer. Everything the game plays is
    /// generated here at run time; the game ships no audio files.
    /// </summary>
    static class Synth
    {
        public const int Rate = 22050;
        static readonly float[] sine = new float[4096];

        static Synth()
        {
            for (int i = 0; i < sine.Length; i++) sine[i] = (float)Math.Sin(2 * Math.PI * i / sine.Length);
        }

        /// <summary>sin(2π·phase), phase in cycles.</summary>
        public static float Sin(double phase)
        {
            double f = phase - Math.Floor(phase);
            return sine[(int)(f * 4096) & 4095];
        }

        public static double Hz(double midi) { return 440 * Math.Pow(2, (midi - 69) / 12.0); }

        static void Add(float[] buf, int i, float v)
        {
            int n = buf.Length;
            i %= n; if (i < 0) i += n;
            buf[i] += v;
        }

        /// <summary>Adds a note into buf, wrapping around its end so loops are seamless.</summary>
        public static void Note(float[] buf, double t0, double dur, double midi, float amp, Ins ins, Random rng)
        {
            double f = Hz(midi);
            int n0 = (int)(t0 * Rate);
            if (ins == Ins.Pluck) { Pluck(buf, n0, dur, f, amp, rng); return; }

            double[] r, a, tau;   // partial ratios, amplitudes, decay time constants (0 = sustained)
            double att, rel, vib = 0, tail;
            switch (ins)
            {
                case Ins.Piano: r = new[] { 1.0, 2, 3, 4, 5 }; a = new[] { 1, .45, .22, .12, .06 }; tau = new[] { 1.1, .7, .45, .3, .2 }; att = .004; rel = .18; tail = 3; break;
                case Ins.Pad: r = new[] { 1.0, 1.004, 2, 2.996, 3 }; a = new[] { .6, .6, .3, .1, .08 }; tau = new double[5]; att = .9; rel = 1.4; vib = .0015; tail = 1.4; break;
                case Ins.Organ: r = new[] { .5, 1, 2, 3, 4 }; a = new[] { .45, 1, .55, .22, .18 }; tau = new double[5]; att = .06; rel = .35; tail = .35; break;
                case Ins.Bell: r = new[] { 1.0, 2, 2.76, 5.4, 8.93 }; a = new[] { 1, .5, .45, .22, .12 }; tau = new[] { 3.0, 2, 1.5, .7, .4 }; att = .002; rel = 2.5; tail = 5; break;
                case Ins.Flute: r = new[] { 1.0, 2, 3 }; a = new[] { 1, .14, .05 }; tau = new double[3]; att = .12; rel = .22; vib = .004; tail = .22; break;
                case Ins.Horn: r = new[] { 1.0, 2, 3, 4, 5, 6 }; a = new[] { 1, .62, .4, .22, .11, .05 }; tau = new double[6]; att = .09; rel = .3; vib = .002; tail = .3; break;
                case Ins.Box: r = new[] { 1.0, 1.003, 4.2, 9.8 }; a = new[] { .7, .5, .25, .08 }; tau = new[] { .8, .8, .2, .1 }; att = .002; rel = .5; tail = 1.6; break;
                default: r = new[] { 1.0, 2, 3 }; a = new[] { 1, .32, .1 }; tau = new[] { 1.4, .8, .4 }; att = .01; rel = .2; tail = 1.5; break; // Bass
            }
            bool decays = tau[0] > 0;
            double total = decays ? Math.Min(dur + rel, tail) : dur + rel;
            int len = (int)(total * Rate);
            double vibPhase = rng.NextDouble();
            var ph = new double[r.Length];
            int fadeN = (int)(.03 * Rate);
            for (int i = 0; i < len; i++)
            {
                double t = (double)i / Rate;
                double env = t < att ? t / att : 1;
                if (t > dur) env *= Math.Exp(-(t - dur) / (rel * 0.2));
                if (len - i < fadeN) env *= (double)(len - i) / fadeN;   // no click where the note is cut
                double fm = vib > 0 ? 1 + vib * Synth.Sin(4.8 * t + vibPhase) : 1;
                double s = 0;
                for (int k = 0; k < r.Length; k++)
                {
                    double pk = a[k];
                    if (tau[k] > 0) pk *= Math.Exp(-t / tau[k]);
                    s += pk * Sin(ph[k]);
                    ph[k] += f * r[k] * fm / Rate;
                }
                if (ins == Ins.Flute) s += (rng.NextDouble() - .5) * .04;
                Add(buf, n0 + i, (float)(amp * env * s));
            }
        }

        /// <summary>Karplus-Strong plucked string (harpsichord, music-box hail, shepherd's lute).</summary>
        static void Pluck(float[] buf, int n0, double dur, double f, float amp, Random rng)
        {
            int N = Math.Max(2, (int)Math.Round(Rate / f));
            var d = new float[N];
            for (int i = 0; i < N; i++) d[i] = (float)(rng.NextDouble() * 2 - 1);
            int len = (int)(Math.Min(dur + .25, 2.5) * Rate);
            int idx = 0;
            for (int i = 0; i < len; i++)
            {
                float o = d[idx];
                int nx = idx + 1 == N ? 0 : idx + 1;
                d[idx] = 0.4985f * (d[idx] + d[nx]);
                idx = nx;
                double t = (double)i / Rate;
                float env = t > dur ? (float)Math.Exp(-(t - dur) / .05) : 1f;
                Add(buf, n0 + i, amp * o * env);
            }
        }

        /// <summary>Freeverb-style reverb. loop: treat dry as a loop, so the tail wraps around seamlessly.</summary>
        public static float[] Reverb(float[] dry, float wet, float room, bool loop)
        {
            int[] combLen = { 558, 638, 711, 808 };
            int[] apLen = { 278, 170 };
            var combs = new float[4][]; var cIdx = new int[4]; var store = new float[4];
            for (int k = 0; k < 4; k++) combs[k] = new float[combLen[k]];
            var aps = new float[2][]; var aIdx = new int[2];
            for (int k = 0; k < 2; k++) aps[k] = new float[apLen[k]];
            int n = dry.Length, passes = loop ? 2 : 1;
            var outb = new float[n];
            const float damp = .3f;
            for (int p = 0; p < passes; p++)
                for (int i = 0; i < n; i++)
                {
                    float x = dry[i] * .25f, y = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        float o = combs[k][cIdx[k]];
                        store[k] = o * (1 - damp) + store[k] * damp;
                        combs[k][cIdx[k]] = x + store[k] * room;
                        if (++cIdx[k] == combLen[k]) cIdx[k] = 0;
                        y += o;
                    }
                    for (int k = 0; k < 2; k++)
                    {
                        float b = aps[k][aIdx[k]];
                        aps[k][aIdx[k]] = y + b * .5f;
                        y = b - y;
                        if (++aIdx[k] == apLen[k]) aIdx[k] = 0;
                    }
                    if (p == passes - 1) outb[i] = dry[i] + wet * y;
                }
            return outb;
        }

        public static void Normalize(float[] b, float peak)
        {
            float m = 1e-6f;
            foreach (float v in b) m = Math.Max(m, Math.Abs(v));
            float g = peak / m;
            for (int i = 0; i < b.Length; i++) b[i] *= g;
        }

        /// <summary>Scales to an RMS loudness, but never past a peak, so the loops sit at a similar level.</summary>
        public static void Level(float[] b, float rms, float peak)
        {
            double sum = 0; float m = 1e-6f;
            foreach (float v in b) { sum += v * (double)v; m = Math.Max(m, Math.Abs(v)); }
            float r = (float)Math.Sqrt(sum / Math.Max(1, b.Length)) + 1e-6f;
            float g = Math.Min(rms / r, peak / m);
            for (int i = 0; i < b.Length; i++) b[i] *= g;
        }

        public static short[] ToShort(float[] b)
        {
            var s = new short[b.Length];
            for (int i = 0; i < b.Length; i++) s[i] = (short)Math.Max(-32767, Math.Min(32767, b[i] * 32767));
            return s;
        }
    }

    /// <summary>Original music, one loop for the study and each part of the book. Composed by rules, rendered at run time.</summary>
    static class Music
    {
        const int R = Synth.Rate;
        static Random rng;

        static int[] Chord(string name)
        {
            int root = "C D EF G A B".IndexOf(name[0]);
            int i = 1;
            if (i < name.Length && name[i] == 'b') { root--; i++; }
            else if (i < name.Length && name[i] == '#') { root++; i++; }
            string q = name.Substring(i);
            int third = 4, fifth = 7, sev = -1;
            if (q.StartsWith("maj")) { if (q.EndsWith("7")) sev = 11; }
            else if (q.StartsWith("dim")) { third = 3; fifth = 6; }
            else if (q.StartsWith("aug")) { fifth = 8; }
            else if (q.StartsWith("sus")) { third = 5; }
            else if (q.StartsWith("m")) { third = 3; if (q.EndsWith("7")) sev = 10; }
            else if (q.EndsWith("7")) sev = 10;
            root = ((root % 12) + 12) % 12 + 48;
            return sev < 0 ? new[] { root, root + third, root + fifth } : new[] { root, root + third, root + fifth, root + sev };
        }

        static List<int> Scale(int rootPc, int[] steps)
        {
            var l = new List<int>();
            for (int m = 24; m <= 108; m++)
            {
                int pc = ((m - rootPc) % 12 + 12) % 12;
                if (Array.IndexOf(steps, pc) >= 0) l.Add(m);
            }
            return l;
        }

        static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 }, Minor = { 0, 2, 3, 5, 7, 8, 10 }, Harmonic = { 0, 2, 3, 5, 7, 8, 11 },
            Phrygian = { 0, 1, 3, 5, 7, 8, 10 }, Lydian = { 0, 2, 4, 6, 7, 9, 11 }, Whole = { 0, 2, 4, 6, 8, 10 }, Dorian = { 0, 2, 3, 5, 7, 9, 10 };

        static int Nearest(List<int> scale, int m)
        {
            int best = 0;
            for (int i = 0; i < scale.Count; i++) if (Math.Abs(scale[i] - m) < Math.Abs(scale[best] - m)) best = i;
            return best;
        }

        static bool InChord(int m, int[] ch)
        {
            foreach (int c in ch) if (((m - c) % 12 + 12) % 12 == 0) return true;
            return false;
        }

        /// <summary>A melody over a chord progression: chord tones on strong beats, steps in between.</summary>
        static void Melody(float[] buf, double spb, string[] prog, int beatsPer, List<int> scale, int lo, int hi,
                           Ins ins, float amp, double[][] rhythms, double offsetBeats, ref int cur)
        {
            double beat = offsetBeats;
            foreach (string name in prog)
            {
                int[] ch = Chord(name);
                double[] rh = rhythms[rng.Next(rhythms.Length)];
                double b = 0;
                for (int k = 0; k < rh.Length; k++)
                {
                    double d = rh[k];
                    if (d < 0) { b -= d; continue; }
                    int idx = Nearest(scale, cur);
                    if (k == 0 || Math.Abs(b - Math.Round(b)) < 1e-6 && rng.NextDouble() < .6)
                    {
                        // nearest chord tone around the current pitch
                        int best = -1;
                        for (int j = Math.Max(0, idx - 4); j < Math.Min(scale.Count, idx + 5); j++)
                            if (InChord(scale[j], ch) && scale[j] >= lo && scale[j] <= hi && (best < 0 || Math.Abs(scale[j] - cur) < Math.Abs(scale[best] - cur) || rng.NextDouble() < .25))
                                best = j;
                        if (best >= 0) idx = best;
                    }
                    else
                    {
                        int step = rng.Next(-2, 3); if (step == 0) step = rng.Next(2) == 0 ? -1 : 1;
                        idx = Math.Max(0, Math.Min(scale.Count - 1, idx + step));
                    }
                    if (scale[idx] < lo) idx = Nearest(scale, lo + 2);
                    if (scale[idx] > hi) idx = Nearest(scale, hi - 2);
                    cur = scale[idx];
                    float acc = Math.Abs(b) < 1e-6 ? 1f : .8f;
                    Synth.Note(buf, (beat + b) * spb, d * spb * .92, cur, amp * acc, ins, rng);
                    b += d;
                }
                beat += beatsPer;
            }
        }

        static void Chords(float[] buf, double spb, string[] prog, int beatsPer, int octave, Ins ins, float amp, double offsetBeats)
        {
            double beat = offsetBeats;
            foreach (string name in prog)
            {
                foreach (int m in Chord(name)) Synth.Note(buf, beat * spb, beatsPer * spb, m + octave, amp, ins, rng);
                beat += beatsPer;
            }
        }

        static void BassLine(float[] buf, double spb, string[] prog, int beatsPer, int[] hits, Ins ins, float amp, double offsetBeats)
        {
            double beat = offsetBeats;
            foreach (string name in prog)
            {
                int root = Chord(name)[0] - 12;
                for (int h = 0; h < hits.Length; h++)
                {
                    double len = (h + 1 < hits.Length ? hits[h + 1] : beatsPer) - hits[h];
                    Synth.Note(buf, (beat + hits[h]) * spb, len * spb * .9, h % 2 == 1 && hits.Length > 2 ? root + 7 : root, amp, ins, rng);
                }
                beat += beatsPer;
            }
        }

        static void Arp(float[] buf, double spb, string[] prog, int beatsPer, double step, int[] pattern, int octave, Ins ins, float amp, double offsetBeats)
        {
            double beat = offsetBeats;
            foreach (string name in prog)
            {
                int[] ch = Chord(name);
                int count = (int)Math.Round(beatsPer / step);
                for (int k = 0; k < count; k++)
                {
                    int p = pattern[k % pattern.Length];
                    int m = ch[p % ch.Length] + 12 * (p / ch.Length) + octave;
                    Synth.Note(buf, (beat + k * step) * spb, step * spb * 1.6, m, amp * (k % 4 == 0 ? 1f : .78f), ins, rng);
                }
                beat += beatsPer;
            }
        }

        static float[] Buffer(double bpm, int beats) { return new float[(int)Math.Round(beats * 60.0 / bpm * R)]; }

        static string[] Twice(string[] p) { var l = new List<string>(p); l.AddRange(p); return l.ToArray(); }

        static readonly double[][] Slow = { new[] { 2.0, 2 }, new[] { 3.0, 1 }, new[] { 1.0, 1, 2 }, new[] { -1.0, 1, 2 }, new[] { 4.0 } };
        static readonly double[][] Walk = { new[] { 1.0, 1, 1, 1 }, new[] { 2.0, 1, 1 }, new[] { 1.5, .5, 2 }, new[] { 1.0, 1, 2 }, new[] { -1.0, 1, 1, 1 } };
        static readonly double[][] Waltz = { new[] { 2.0, 1 }, new[] { 1.0, 1, 1 }, new[] { 3.0 }, new[] { 1.5, .5, 1 } };
        static readonly double[][] SixEight = { new[] { 2.0, 1, 2, 1 }, new[] { 3.0, 3 }, new[] { 1.0, 1, 1, 3 }, new[] { 2.0, 1, 3 } };

        public static float[] Compose(int id)
        {
            rng = new Random(1886 + id * 31);
            float[] b; double spb; int cur;
            switch (id)
            {
                case 1: // the Sphinx: E phrygian, a drone and a slow flute
                    {
                        var prog = new[] { "Em", "Em", "F", "Em", "Dm", "Em", "F", "Em", "Em", "F", "Dm", "Em" };
                        b = Buffer(54, prog.Length * 4); spb = 60 / 54.0;
                        foreach (int m in new[] { 40, 47 }) for (int k = 0; k < prog.Length; k += 4) Synth.Note(b, k * 4 * spb, 16 * spb, m, .18f, Ins.Pad, rng);
                        BassLine(b, spb, prog, 4, new[] { 0 }, Ins.Bass, .22f, 0);
                        cur = 71;
                        Melody(b, spb, prog, 4, Scale(4, Phrygian), 64, 81, Ins.Flute, .2f, Slow, 0, ref cur);
                        for (int k = 2; k < prog.Length; k += 5) Synth.Note(b, (k * 4 + 3) * spb, 2 * spb, 88, .06f, Ins.Bell, rng);
                        return Synth.Reverb(b, .5f, .8f, true);
                    }
                case 2: // the stage of masks: a slightly crooked waltz on a music box
                    {
                        var prog = Twice(new[] { "Am", "E", "Am", "Dm", "G", "C", "F", "E", "Am", "Dm", "G", "C", "F", "Dm", "E", "E7" });
                        b = Buffer(138, prog.Length * 3); spb = 60 / 138.0;
                        BassLine(b, spb, prog, 3, new[] { 0 }, Ins.Pluck, .3f, 0);
                        double beat = 0;
                        foreach (string name in prog)
                        {
                            int[] ch = Chord(name);
                            for (int k = 1; k <= 2; k++) foreach (int m in ch) Synth.Note(b, (beat + k) * spb, .5 * spb, m + 12, .07f, Ins.Box, rng);
                            beat += 3;
                        }
                        cur = 76;
                        Melody(b, spb, prog, 3, Scale(9, Harmonic), 69, 88, Ins.Box, .26f, Waltz, 0, ref cur);
                        return Synth.Reverb(b, .3f, .75f, true);
                    }
                case 3: // the religious mood: organ, plagal, in a large room
                    {
                        var prog = new[] { "F", "Bb", "F", "C", "Dm", "Bb", "F", "C", "Dm", "Gm", "Bb", "F", "Bb", "Gm", "C", "F" };
                        b = Buffer(50, prog.Length * 4); spb = 60 / 50.0;
                        Chords(b, spb, prog, 4, 0, Ins.Organ, .13f, 0);
                        BassLine(b, spb, prog, 4, new[] { 0 }, Ins.Organ, .16f, 0);
                        cur = 72;
                        Melody(b, spb, prog, 4, Scale(5, Major), 65, 79, Ins.Organ, .12f, Slow, 0, ref cur);
                        Chords(b, spb, prog, 4, 12, Ins.Pad, .04f, 0);
                        return Synth.Reverb(b, .7f, .86f, true);
                    }
                case 4: // the hailstorm: plucked ostinato over rain
                    {
                        var prog = Twice(new[] { "Cm", "Ab", "Fm", "G", "Cm", "Ab", "Bb", "G" });
                        b = Buffer(96, prog.Length * 4); spb = 60 / 96.0;
                        BassLine(b, spb, prog, 4, new[] { 0, 2 }, Ins.Bass, .3f, 0);
                        double beat = 0;
                        foreach (string name in prog)
                        {
                            int[] ch = Chord(name);
                            for (int k = 0; k < 16; k++)
                            {
                                if (rng.NextDouble() < .28) continue;
                                int m = ch[rng.Next(ch.Length)] + 12 * (1 + rng.Next(2));
                                Synth.Note(b, (beat + k * .25) * spb, .12 * spb, m, k % 4 == 0 ? .2f : .12f, Ins.Pluck, rng);
                            }
                            beat += 4;
                        }
                        // rain bed (rendered a little past the end and crossfaded into the start, so the loop has no seam) and hail ticks
                        int n = b.Length, xf = R / 4;
                        var rain = new float[n + xf];
                        float lp = 0;
                        for (int i = 0; i < rain.Length; i++)
                        {
                            lp += .08f * ((float)rng.NextDouble() * 2 - 1 - lp);
                            rain[i] = lp * .25f * (1 + .3f * Synth.Sin(i / (double)R * .1));
                        }
                        for (int i = 0; i < xf; i++) { float w = i / (float)xf; rain[i] = rain[i] * w + rain[n + i] * (1 - w); }
                        for (int i = 0; i < n; i++) b[i] += rain[i];
                        for (double t = 0; t < n / (double)R; t += .02 + rng.NextDouble() * .09)
                        {
                            int i0 = (int)(t * R); float a = .03f + (float)rng.NextDouble() * .07f;
                            for (int i = 0; i < 60; i++) b[(i0 + i) % n] += a * (float)Math.Exp(-i / 9.0) * ((float)rng.NextDouble() * 2 - 1);
                        }
                        return Synth.Reverb(b, .25f, .7f, true);
                    }
                case 5: // the herd: pastoral 6/8, a flute over a drone, a sheep bell now and then
                    {
                        var prog = Twice(new[] { "G", "C", "G", "D", "G", "Em", "C", "D" });
                        b = Buffer(150, prog.Length * 6); spb = 60 / 150.0;   // the beat is an eighth note
                        for (int k = 0; k < prog.Length; k += 4) { Synth.Note(b, k * 6 * spb, 24 * spb, 43, .14f, Ins.Pad, rng); Synth.Note(b, k * 6 * spb, 24 * spb, 50, .1f, Ins.Pad, rng); }
                        Arp(b, spb, prog, 6, 1, new[] { 0, 1, 2, 3, 2, 1 }, 0, Ins.Pluck, .12f, 0);
                        cur = 74;
                        Melody(b, spb, prog, 6, Scale(7, Major), 67, 86, Ins.Flute, .2f, SixEight, 0, ref cur);
                        for (int k = 0; k < 7; k++) Synth.Note(b, rng.NextDouble() * b.Length / R, .3, 93 + rng.Next(3), .035f, Ins.Bell, rng);
                        return Synth.Reverb(b, .3f, .72f, true);
                    }
                case 6: // we scholars: harpsichord arpeggios, a little Baroque
                    {
                        var prog = new[] { "Cm", "Fm", "G", "Cm", "Ab", "Fm", "Ddim", "G", "Cm", "Eb", "Ab", "Fm", "Cm", "Fm", "G7", "Cm" };
                        b = Buffer(84, prog.Length * 4); spb = 60 / 84.0;
                        Arp(b, spb, prog, 4, .25, new[] { 0, 1, 2, 3, 2, 1, 2, 1 }, 12, Ins.Pluck, .16f, 0);
                        BassLine(b, spb, prog, 4, new[] { 0, 2 }, Ins.Bass, .25f, 0);
                        return Synth.Reverb(b, .2f, .7f, true);
                    }
                case 7: // our virtues: the labyrinth, whole-tone, circling
                    {
                        var prog = new[] { "Caug", "Daug", "Caug", "Bbaug", "Caug", "Daug", "Eaug", "Daug", "Caug", "Bbaug", "Abaug", "Bbaug" };
                        b = Buffer(70, prog.Length * 4); spb = 60 / 70.0;
                        Arp(b, spb, prog, 4, .5, new[] { 0, 1, 2, 3, 4, 3, 2, 1 }, 12, Ins.Piano, .16f, 0);
                        Chords(b, spb, prog, 4, -12, Ins.Pad, .07f, 0);
                        cur = 79;
                        Melody(b, spb, prog, 4, Scale(0, Whole), 72, 88, Ins.Box, .1f, Slow, 0, ref cur);
                        return Synth.Reverb(b, .5f, .82f, true);
                    }
                case 8: // peoples and countries: a march heard from far off at dusk
                    {
                        var prog = Twice(new[] { "Bb", "F", "Gm", "Eb", "Bb", "Eb", "F", "Bb" });
                        b = Buffer(92, prog.Length * 4); spb = 60 / 92.0;
                        BassLine(b, spb, prog, 4, new[] { 0, 2 }, Ins.Bass, .28f, 0);
                        double beat = 0;
                        foreach (string name in prog)
                        {
                            foreach (int k in new[] { 1, 3 }) foreach (int m in Chord(name)) Synth.Note(b, (beat + k) * spb, .3 * spb, m, .07f, Ins.Pluck, rng);
                            foreach (int k in new[] { 1, 3 })
                            {
                                int i0 = (int)((beat + k) * spb * R);
                                for (int i = 0; i < 2600; i++) b[(i0 + i) % b.Length] += .08f * (float)Math.Exp(-i / 500.0) * ((float)rng.NextDouble() * 2 - 1);
                            }
                            beat += 4;
                        }
                        cur = 70;
                        Melody(b, spb, prog, 4, Scale(10, Major), 62, 79, Ins.Horn, .17f, Walk, 0, ref cur);
                        return Synth.Reverb(b, .35f, .75f, true);
                    }
                case 9: // what is noble: broad strings and a horn
                    {
                        var prog = new[] { "E", "B", "C#m", "A", "E", "G#m", "A", "B", "C#m", "A", "E", "B", "A", "E", "F#m", "B" };
                        b = Buffer(60, prog.Length * 4); spb = 60 / 60.0;
                        Chords(b, spb, prog, 4, 0, Ins.Pad, .12f, 0);
                        BassLine(b, spb, prog, 4, new[] { 0 }, Ins.Bass, .25f, 0);
                        cur = 68;
                        Melody(b, spb, prog, 4, Scale(4, Major), 59, 76, Ins.Horn, .15f, Slow, 0, ref cur);
                        return Synth.Reverb(b, .45f, .82f, true);
                    }
                case 10: // the heights: midday, D lydian, bells
                    {
                        var prog = Twice(new[] { "D", "E", "Bm", "E", "D", "E", "G", "A" });
                        b = Buffer(72, prog.Length * 4); spb = 60 / 72.0;
                        Chords(b, spb, prog, 4, 0, Ins.Pad, .1f, 0);
                        Arp(b, spb, prog, 4, .5, new[] { 0, 2, 4, 5, 4, 2 }, 12, Ins.Bell, .06f, 0);
                        cur = 78;
                        Melody(b, spb, prog, 4, Scale(2, Lydian), 69, 90, Ins.Piano, .16f, Slow, 0, ref cur);
                        return Synth.Reverb(b, .5f, .84f, true);
                    }
                default: // the study: a quiet piano in D minor
                    {
                        var prog = Twice(new[] { "Dm", "Bb", "F", "C", "Dm", "Gm", "Bb", "A" });
                        b = Buffer(66, prog.Length * 4); spb = 60 / 66.0;
                        Arp(b, spb, prog, 4, .5, new[] { 0, 2, 4, 2, 1, 2, 4, 2 }, -12, Ins.Piano, .12f, 0);
                        cur = 74;
                        Melody(b, spb, prog, 4, Scale(2, Dorian), 65, 84, Ins.Piano, .2f, Slow, 0, ref cur);
                        Chords(b, spb, prog, 4, 0, Ins.Pad, .03f, 0);
                        return Synth.Reverb(b, .35f, .78f, true);
                    }
            }
        }
    }

    static class SoundFx
    {
        const int R = Synth.Rate;

        static float[] Noise(double sec, Random rng) { var b = new float[(int)(sec * R)]; for (int i = 0; i < b.Length; i++) b[i] = (float)(rng.NextDouble() * 2 - 1); return b; }

        /// <summary>Noise through a one-pole low-pass whose cutoff sweeps from f0 to f1, under a rise/fall envelope.</summary>
        static float[] Whoosh(double sec, double f0, double f1, Random rng)
        {
            var b = Noise(sec, rng);
            float y = 0;
            for (int i = 0; i < b.Length; i++)
            {
                double p = (double)i / b.Length;
                double fc = f0 * Math.Pow(f1 / f0, p);
                float a = (float)(1 - Math.Exp(-2 * Math.PI * fc / R));
                y += a * (b[i] - y);
                b[i] = y * (float)Math.Sin(Math.PI * p);
            }
            return b;
        }

        static void Thump(float[] b, double t0, double f, double dec, float amp)
        {
            int i0 = (int)(t0 * R);
            for (int i = 0; i0 + i < b.Length && i < dec * 6 * R; i++)
            {
                double t = (double)i / R;
                b[i0 + i] += amp * (float)(Math.Exp(-t / dec) * Math.Sin(2 * Math.PI * f * t * (1 + .5 * Math.Exp(-t / .02))));
            }
        }

        public static float[] Make(Sfx s)
        {
            var rng = new Random(77 + (int)s);
            float[] b; float level;
            switch (s)
            {
                case Sfx.Click:
                    b = Noise(.03, rng); { float prev = 0; for (int i = 0; i < b.Length; i++) { float x = b[i]; b[i] = (x - prev) * (float)Math.Exp(-i / 60.0); prev = x; } }
                    level = .16f; break;
                case Sfx.Page:
                    b = Whoosh(.22, 1800, 700, rng); level = .22f; break;
                case Sfx.Chapter:
                    b = new float[(int)(4.5 * R)];
                    Synth.Note(b, 0, .2, 45, .6f, Ins.Bell, rng); Synth.Note(b, .02, .2, 52, .35f, Ins.Bell, rng);
                    b = Synth.Reverb(b, .5f, .8f, false); level = .42f; break;
                case Sfx.MaskOn:
                    b = Whoosh(.7, 250, 3500, rng); Thump(b, .55, 70, .12, 2.5f); level = .5f; break;
                case Sfx.MaskOff:
                    b = Whoosh(.6, 3500, 300, rng);
                    { var c = new float[(int)(2.5 * R)]; Synth.Note(c, 0, .1, 79, .3f, Ins.Bell, rng); for (int i = 0; i < c.Length && i < b.Length; i++) c[i] += b[i]; b = c; }
                    level = .4f; break;
                case Sfx.Keep:
                    b = new float[(int)(3 * R)];
                    Synth.Note(b, 0, .1, 84, .5f, Ins.Bell, rng); Synth.Note(b, .09, .1, 91, .4f, Ins.Bell, rng);
                    b = Synth.Reverb(b, .35f, .7f, false); level = .32f; break;
                case Sfx.Pass:
                    b = Whoosh(.45, 1400, 400, rng); level = .18f; break;
                case Sfx.Abyss:
                    b = new float[(int)(7 * R)];
                    for (int i = 0; i < b.Length; i++)
                    {
                        double t = (double)i / R;
                        double env = Math.Min(1, t / 2.5) * Math.Min(1, (7 - t) / 1.5);
                        b[i] = (float)(env * (.5 * Math.Sin(2 * Math.PI * 41 * t) + .35 * Math.Sin(2 * Math.PI * 55.2 * t) + .12 * Math.Sin(2 * Math.PI * 82.5 * t)));
                    }
                    foreach (double hb in new[] { 1.2, 2.4, 3.6, 4.8 }) { Thump(b, hb, 58, .09, .9f); Thump(b, hb + .24, 52, .09, .6f); }
                    b = Synth.Reverb(b, .3f, .75f, false); level = .7f; break;
                default: // Heights: a bright bell chord, staggered
                    b = new float[(int)(5 * R)];
                    int[] ch = { 74, 78, 81, 86, 88 };
                    for (int k = 0; k < ch.Length; k++) Synth.Note(b, k * .09, .2, ch[k], .35f, Ins.Bell, rng);
                    b = Synth.Reverb(b, .5f, .82f, false); level = .45f; break;
            }
            Synth.Normalize(b, level);
            return b;
        }
    }

    /// <summary>
    /// Mixes the music loop and any sound effects into one 22 kHz mono stream through
    /// winmm waveOut. If there is no audio device the game simply stays silent.
    /// </summary>
    static class Audio
    {
        public static readonly float[] Levels = { 0f, .35f, .7f, 1f };
        public static readonly string[] LevelNames = { "Off", "Quiet", "Normal", "Loud" };
        public static int MusicLevel = 2, SfxLevel = 2;
        /// <summary>Silences music and effects together (with a short fade), without touching the levels.</summary>
        public static bool Muted;
        static float master = 1;
        public static bool Enabled { get; private set; }

        const int BufSamples = 1024, NumBufs = 4;
        const int CALLBACK_EVENT = 0x50000, WHDR_DONE = 1;

        [StructLayout(LayoutKind.Sequential)]
        struct WaveFormat { public short wFormatTag, nChannels; public int nSamplesPerSec, nAvgBytesPerSec; public short nBlockAlign, wBitsPerSample, cbSize; }

        [StructLayout(LayoutKind.Sequential)]
        struct WaveHdr { public IntPtr lpData; public int dwBufferLength, dwBytesRecorded; public IntPtr dwUser; public int dwFlags, dwLoops; public IntPtr lpNext, reserved; }

        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr hwo, IntPtr device, ref WaveFormat fmt, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr hwo, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr hwo, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr hwo, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr hwo);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr hwo);

        static IntPtr hwo;
        static AutoResetEvent evt;
        static Thread thread;
        static volatile bool running;
        static readonly IntPtr[] hdr = new IntPtr[NumBufs], mem = new IntPtr[NumBufs];
        static int hdrSize, flagsOffset;
        static readonly short[] mixOut = new short[BufSamples];

        static readonly object lk = new object();
        static readonly short[][] tracks = new short[11][];
        static readonly bool[] queued = new bool[11];
        static short[] music;
        static int musicPos, musicId = -1, wantId = -1;
        static float musicGain;

        class Voice { public float[] D; public int P; public float G; }
        static readonly List<Voice> voices = new List<Voice>();
        static readonly Dictionary<Sfx, float[]> sfxCache = new Dictionary<Sfx, float[]>();

        public static void Init()
        {
            try
            {
                var fmt = new WaveFormat { wFormatTag = 1, nChannels = 1, nSamplesPerSec = Synth.Rate, nAvgBytesPerSec = Synth.Rate * 2, nBlockAlign = 2, wBitsPerSample = 16 };
                evt = new AutoResetEvent(false);
                if (waveOutOpen(out hwo, new IntPtr(-1), ref fmt, evt.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, CALLBACK_EVENT) != 0) return;
                hdrSize = Marshal.SizeOf(typeof(WaveHdr));
                flagsOffset = (int)Marshal.OffsetOf(typeof(WaveHdr), "dwFlags");
                for (int i = 0; i < NumBufs; i++)
                {
                    mem[i] = Marshal.AllocHGlobal(BufSamples * 2);
                    hdr[i] = Marshal.AllocHGlobal(hdrSize);
                    Marshal.StructureToPtr(new WaveHdr { lpData = mem[i], dwBufferLength = BufSamples * 2 }, hdr[i], false);
                    waveOutPrepareHeader(hwo, hdr[i], hdrSize);
                }
                Enabled = true;
                running = true;
                for (int i = 0; i < NumBufs; i++) { Fill(i); waveOutWrite(hwo, hdr[i], hdrSize); }
                thread = new Thread(Loop) { IsBackground = true, Name = "audio", Priority = ThreadPriority.AboveNormal };
                thread.Start();
            }
            catch (Exception) { Enabled = false; }
        }

        public static void Shutdown()
        {
            if (!Enabled) return;
            running = false;
            evt.Set();
            if (thread != null) thread.Join(500);
            try
            {
                waveOutReset(hwo);
                for (int i = 0; i < NumBufs; i++) { waveOutUnprepareHeader(hwo, hdr[i], hdrSize); Marshal.FreeHGlobal(hdr[i]); Marshal.FreeHGlobal(mem[i]); }
                waveOutClose(hwo);
            }
            catch (Exception) { }
            Enabled = false;
        }

        static void Loop()
        {
            while (running)
            {
                evt.WaitOne(100);
                for (int i = 0; i < NumBufs && running; i++)
                    if ((Marshal.ReadInt32(hdr[i], flagsOffset) & WHDR_DONE) != 0)
                    {
                        Fill(i);
                        waveOutWrite(hwo, hdr[i], hdrSize);
                    }
            }
        }

        static void Fill(int b)
        {
            float mv = Levels[MusicLevel] * .55f;
            float masterTarget = Muted ? 0 : 1, masterStep = 1f / (.08f * Synth.Rate);
            lock (lk)
            {
                for (int n = 0; n < BufSamples; n++)
                {
                    if (musicId != wantId)
                    {
                        musicGain -= 1f / (.7f * Synth.Rate);
                        if (musicGain <= 0)
                        {
                            musicGain = 0;
                            if (wantId < 0) { music = null; musicId = -1; }
                            else if (tracks[wantId] != null) { music = tracks[wantId]; musicId = wantId; musicPos = 0; }
                        }
                    }
                    else if (music != null && musicGain < 1) musicGain = Math.Min(1, musicGain + 1f / (1.5f * Synth.Rate));

                    float x = 0;
                    if (music != null)
                    {
                        x = music[musicPos] / 32768f * musicGain * mv;
                        if (++musicPos >= music.Length) musicPos = 0;
                    }
                    for (int v = voices.Count - 1; v >= 0; v--)
                    {
                        Voice vo = voices[v];
                        x += vo.D[vo.P] * vo.G;
                        if (++vo.P >= vo.D.Length) voices.RemoveAt(v);
                    }
                    if (master < masterTarget) master = Math.Min(masterTarget, master + masterStep);
                    else if (master > masterTarget) master = Math.Max(masterTarget, master - masterStep);
                    x *= master;
                    // gentle limiter
                    if (x > .8f) x = .8f + (x - .8f) / (1 + (x - .8f) * 5);
                    else if (x < -.8f) x = -.8f + (x + .8f) / (1 - (x + .8f) * 5);
                    mixOut[n] = (short)Math.Max(-32767, Math.Min(32767, x * 32767));
                }
            }
            Marshal.Copy(mixOut, 0, mem[b], BufSamples);
        }

        static void EnsureTrack(int id)
        {
            if (id < 0 || id >= tracks.Length) return;
            lock (lk) { if (queued[id]) return; queued[id] = true; }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                float[] f = Music.Compose(id);
                Synth.Level(f, .2f, .9f);
                short[] s = Synth.ToShort(f);
                lock (lk) tracks[id] = s;
            });
        }

        /// <summary>Crossfades to the loop for a part (0 study, 1..9 parts, 10 heights); -1 fades out.</summary>
        public static void PlayMusic(int id)
        {
            if (!Enabled) return;
            lock (lk) { if (wantId == id) return; wantId = id; }
            EnsureTrack(id);
            if (id >= 0 && id < 10) EnsureTrack(id + 1);   // the next part is usually next
        }

        public static void Play(Sfx s)
        {
            if (!Enabled || SfxLevel == 0 || Muted) return;
            float[] d;
            lock (sfxCache) { if (!sfxCache.TryGetValue(s, out d)) { d = SoundFx.Make(s); sfxCache[s] = d; } }
            lock (lk)
            {
                if (voices.Count > 6) voices.RemoveAt(0);
                voices.Add(new Voice { D = d, G = Levels[SfxLevel] });
            }
        }

        // ---------------------------------------------------------------- test output

        public static void WriteWav(string path, float[] data)
        {
            short[] s = Synth.ToShort(data);
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + s.Length * 2);
                w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' }); w.Write(16);
                w.Write((short)1); w.Write((short)1); w.Write(Synth.Rate); w.Write(Synth.Rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(s.Length * 2);
                foreach (short v in s) w.Write(v);
            }
        }
    }
}
