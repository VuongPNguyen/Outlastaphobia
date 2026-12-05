// Outlastaphobia - Acrophobia level: every sound in the level is synthesised here and written
// to .wav files, so the level needs no downloaded audio and has no licensing strings attached.
// Menu: Tools > Outlastaphobia > Acrophobia > Regenerate Sounds

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Outlastaphobia.Acrophobia.EditorTools
{
    public static class AcrophobiaAudioSynth
    {
        const int SampleRate = 32000;

        public static readonly string[] ClipNames =
        {
            "wind_low_loop", "wind_whistle_loop", "city_loop", "heartbeat_loop", "hoist_motor_loop",
            "hoist_clunk", "hoist_ding", "gate_rattle", "creak_1", "creak_2", "creak_3", "creak_4",
            "plank_crack", "gust_1", "gust_2", "fall_whoosh", "wing_flutter", "success_chime", "metal_groan",
        };

        /// <summary>Makes sure every clip exists in 'directory' (an Assets/... path) and returns them by name.</summary>
        public static Dictionary<string, AudioClip> EnsureClips(string directory, bool regenerate)
        {
            bool wroteAny = false;
            foreach (string name in ClipNames)
            {
                string path = directory + "/" + name + ".wav";
                if (!regenerate && File.Exists(path)) continue;
                WriteWav(path, Render(name));
                wroteAny = true;
            }
            if (wroteAny) AssetDatabase.Refresh();

            var clips = new Dictionary<string, AudioClip>();
            foreach (string name in ClipNames)
            {
                string path = directory + "/" + name + ".wav";
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) Debug.LogWarning("[Acrophobia] Could not load generated sound " + path);
                clips[name] = clip;
            }
            return clips;
        }

        static float[] Render(string name)
        {
            switch (name)
            {
                case "wind_low_loop": return WindLow();
                case "wind_whistle_loop": return WindWhistle();
                case "city_loop": return City();
                case "heartbeat_loop": return Heartbeat();
                case "hoist_motor_loop": return HoistMotor();
                case "hoist_clunk": return Clunk();
                case "hoist_ding": return Ding();
                case "gate_rattle": return GateRattle();
                case "creak_1": return Creak(11, 0.55f, 28f, 70f, 620f, 1500f);
                case "creak_2": return Creak(23, 0.8f, 40f, 95f, 780f, 1900f);
                case "creak_3": return Creak(37, 0.45f, 55f, 30f, 540f, 1350f);
                case "creak_4": return Creak(51, 0.7f, 22f, 60f, 880f, 2100f);
                case "plank_crack": return PlankCrack();
                case "gust_1": return GustClip(5, 4.0f, 320f, 950f);
                case "gust_2": return GustClip(9, 3.4f, 420f, 1250f);
                case "fall_whoosh": return FallWhoosh();
                case "wing_flutter": return WingFlutter();
                case "success_chime": return SuccessChime();
                case "metal_groan": return MetalGroan();
                default: throw new ArgumentException("Unknown sound " + name);
            }
        }

        // ------------------------------------------------------------------ the sounds

        static float[] WindLow()
        {
            var rng = new Rng(101);
            int n = Samples(13f);
            float[] rumble = Brown(n, rng);
            LowPass(rumble, 320f);
            LowPass(rumble, 320f);
            float[] body = White(n, rng);
            BandPass(body, 480f, 0.7f);
            var x = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float swell = 0.62f + 0.38f * SmoothNoise(t * 0.33f, 7);
                x[i] = (rumble[i] * 1.0f + body[i] * 0.28f) * swell;
            }
            x = MakeLoop(x, Samples(1f));
            Normalize(x, 0.85f);
            return x;
        }

        static float[] WindWhistle()
        {
            var rng = new Rng(202);
            int n = Samples(15f);
            float[] noiseA = White(n, rng);
            float[] noiseB = White(n, rng);
            var x = new float[n];
            var a = new Svf();
            var b = new Svf();
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                // Two narrow resonances that wander: that is what makes wind "whistle" through gaps.
                float fa = 650f + 520f * SmoothNoise(t * 0.45f, 3);
                float fb = 1450f + 700f * SmoothNoise(t * 0.31f, 5);
                float amp = 0.45f + 0.55f * SmoothNoise(t * 0.52f, 9);
                x[i] = (a.Band(noiseA[i], fa, 11f) + 0.55f * b.Band(noiseB[i], fb, 14f)) * amp;
            }
            x = MakeLoop(x, Samples(1f));
            Normalize(x, 0.8f);
            return x;
        }

        static float[] City()
        {
            var rng = new Rng(303);
            int n = Samples(17f);
            float[] traffic = Brown(n, rng);
            LowPass(traffic, 170f);
            float[] hiss = White(n, rng);
            BandPass(hiss, 900f, 0.5f);
            var x = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                x[i] = traffic[i] * (0.8f + 0.2f * SmoothNoise(t * 0.2f, 13)) + hiss[i] * 0.05f;
            }
            Normalize(x, 0.7f);

            // A few far-away car horns and one slow siren, softened as if heard from 200 m up.
            var distant = new float[n];
            AddHorn(distant, 2.1f, 0.7f, 392f, 466f, 0.5f);
            AddHorn(distant, 7.4f, 0.35f, 415f, 523f, 0.35f);
            AddHorn(distant, 7.95f, 0.5f, 415f, 523f, 0.4f);
            AddHorn(distant, 12.6f, 0.9f, 349f, 440f, 0.3f);
            int sirenStart = Samples(9f), sirenLength = Samples(5f);
            double phase = 0;
            for (int i = 0; i < sirenLength; i++)
            {
                float k = (float)i / sirenLength;
                float freq = 640f + 190f * Mathf.Sin(k * Mathf.PI * 2f * 4f);
                phase += 2.0 * Math.PI * freq / SampleRate;
                distant[sirenStart + i] += (float)Math.Sin(phase) * 0.16f * Mathf.Sin(k * Mathf.PI);
            }
            LowPass(distant, 1100f);
            AddEcho(distant, 0.27f, 0.45f);
            for (int i = 0; i < n; i++) x[i] += distant[i] * 0.22f;

            x = MakeLoop(x, Samples(1.2f));
            Normalize(x, 0.8f);
            return x;
        }

        static void AddHorn(float[] x, float start, float length, float f1, float f2, float amp)
        {
            int s = Samples(start), n = Samples(length);
            for (int i = 0; i < n && s + i < x.Length; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((length - t) / 0.12f);
                float tone = Mathf.Sin(2f * Mathf.PI * f1 * t) + Mathf.Sin(2f * Mathf.PI * f2 * t)
                           + 0.4f * Mathf.Sin(2f * Mathf.PI * f1 * 2f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * f2 * 2f * t);
                x[s + i] += tone * env * amp * 0.3f;
            }
        }

        static float[] Heartbeat()
        {
            // Exactly one second long so it loops cleanly at 60 beats per minute (pitch speeds it up).
            int n = Samples(1f);
            var x = new float[n];
            AddThump(x, 0.02f, 62f, 40f, 0.10f, 1f);
            AddThump(x, 0.30f, 72f, 46f, 0.08f, 0.68f);
            LowPass(x, 220f);
            Normalize(x, 0.9f);
            return x;
        }

        static void AddThump(float[] x, float start, float f0, float f1, float decay, float amp)
        {
            int s = Samples(start), n = Samples(decay * 6f);
            double phase = 0;
            for (int i = 0; i < n && s + i < x.Length; i++)
            {
                float t = (float)i / SampleRate;
                float freq = Mathf.Lerp(f1, f0, Mathf.Exp(-t / (decay * 0.5f)));
                phase += 2.0 * Math.PI * freq / SampleRate;
                float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t / decay);
                x[s + i] += (float)Math.Sin(phase) * env * amp;
            }
        }

        static float[] HoistMotor()
        {
            // Every frequency completes a whole number of cycles in 4 s, so the loop has no click.
            var rng = new Rng(404);
            int n = Samples(4f);
            float[] rattle = White(n, rng);
            BandPass(rattle, 2100f, 1.4f);
            var x = new float[n];
            double phase = 0, whine = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float vibrato = 1f + 0.012f * Mathf.Sin(2f * Mathf.PI * 5.5f * t);
                phase += 2.0 * Math.PI * 48.0 * vibrato / SampleRate;
                whine += 2.0 * Math.PI * 420.0 * vibrato / SampleRate;
                float saw = 0f;
                for (int k = 1; k <= 7; k++) saw += (float)Math.Sin(phase * k) / k;
                float gate = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 12f * t)), 3f);
                x[i] = saw * 0.5f + (float)Math.Sin(whine) * 0.07f + rattle[i] * 0.10f * (0.3f + gate);
            }
            LowPass(x, 2600f);
            Normalize(x, 0.75f);
            return x;
        }

        static float[] Clunk()
        {
            var rng = new Rng(505);
            int n = Samples(0.8f);
            var x = new float[n];
            AddThump(x, 0f, 85f, 42f, 0.11f, 1f);
            AddPartial(x, 0f, 310f, 0.16f, 0.22f);
            AddPartial(x, 0f, 547f, 0.12f, 0.18f);
            AddPartial(x, 0f, 823f, 0.10f, 0.13f);
            AddPartial(x, 0f, 1290f, 0.07f, 0.09f);
            float[] click = White(Samples(0.02f), rng);
            for (int i = 0; i < click.Length; i++) x[i] += click[i] * 0.35f * (1f - (float)i / click.Length);
            Fade(x, 0, Samples(0.05f));
            Normalize(x, 0.9f);
            return x;
        }

        static float[] Ding()
        {
            int n = Samples(1.8f);
            var x = new float[n];
            const float f = 1174.7f; // D6
            AddPartial(x, 0f, f, 0.55f, 0.6f);
            AddPartial(x, 0f, f * 2.76f, 0.28f, 0.22f);
            AddPartial(x, 0f, f * 5.4f, 0.13f, 0.09f);
            AddPartial(x, 0f, f * 0.5f, 0.6f, 0.12f);
            Fade(x, Samples(0.002f), Samples(0.2f));
            Normalize(x, 0.8f);
            return x;
        }

        /// <summary>A decaying sine partial (bells, metal rings).</summary>
        static void AddPartial(float[] x, float start, float freq, float decay, float amp)
        {
            int s = Samples(start);
            for (int i = 0; s + i < x.Length; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t / decay);
                if (env < 0.0005f) break;
                x[s + i] += Mathf.Sin(2f * Mathf.PI * freq * t) * env * amp;
            }
        }

        static float[] GateRattle()
        {
            var rng = new Rng(606);
            float length = 2.5f;
            int n = Samples(length);
            // A train of sharp clacks (rollers over the guide rail joints), slightly irregular.
            var impulses = new float[n];
            float time = 0.05f;
            while (time < length - 0.25f)
            {
                int s = Samples(time);
                int burst = Samples(0.008f);
                float amp = 0.5f + 0.5f * rng.Next01();
                for (int i = 0; i < burst && s + i < n; i++) impulses[s + i] += rng.Next() * amp * (1f - (float)i / burst);
                time += 0.055f + 0.03f * rng.Next01();
            }
            float[] a = (float[])impulses.Clone();
            float[] b = (float[])impulses.Clone();
            BandPass(a, 1700f, 3f);
            BandPass(b, 3300f, 4f);
            float[] rumble = Brown(n, rng);
            LowPass(rumble, 140f);
            var x = new float[n];
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / n;
                float env = Mathf.Clamp01(k / 0.05f) * Mathf.Clamp01((1f - k) / 0.08f);
                x[i] = (a[i] * 1.4f + b[i] * 0.9f) * env + rumble[i] * 0.5f * env;
            }
            // The gate hits its stop.
            AddThump(x, length - 0.22f, 90f, 50f, 0.07f, 0.9f);
            AddPartial(x, length - 0.22f, 430f, 0.09f, 0.25f);
            Normalize(x, 0.85f);
            return x;
        }

        /// <summary>
        /// Wood creak: stick-slip friction is a train of tiny clicks whose rate glides up or down,
        /// ringing through the resonances of the board.
        /// </summary>
        static float[] Creak(uint seed, float length, float rate0, float rate1, float res1, float res2)
        {
            var rng = new Rng(seed);
            int n = Samples(length + 0.15f);
            var clicks = new float[n];
            double phase = 0;
            int body = Samples(length);
            for (int i = 0; i < body; i++)
            {
                float k = (float)i / body;
                float rate = Mathf.Lerp(rate0, rate1, k) * (1f + 0.25f * SmoothNoise(k * 9f, (int)seed));
                phase += rate / SampleRate;
                if (phase >= 1.0)
                {
                    phase -= 1.0;
                    int burst = Samples(0.0015f);
                    float amp = 0.6f + 0.4f * rng.Next01();
                    for (int j = 0; j < burst && i + j < n; j++) clicks[i + j] += amp * (1f - (float)j / burst);
                }
            }
            float[] a = (float[])clicks.Clone();
            float[] b = (float[])clicks.Clone();
            float[] c = (float[])clicks.Clone();
            BandPass(a, res1, 13f);
            BandPass(b, res2, 16f);
            BandPass(c, res2 * 1.63f, 9f);
            var x = new float[n];
            for (int i = 0; i < n; i++)
            {
                float k = Mathf.Clamp01((float)i / body);
                float env = Mathf.Clamp01(k / 0.08f) * Mathf.Pow(Mathf.Clamp01((1f - k) / 0.35f), 0.7f);
                x[i] = (a[i] + b[i] * 0.7f + c[i] * 0.35f + clicks[i] * 0.05f) * env;
            }
            Fade(x, 0, Samples(0.1f));
            Normalize(x, 0.85f);
            return x;
        }

        static float[] PlankCrack()
        {
            var rng = new Rng(707);
            int n = Samples(0.7f);
            var x = new float[n];
            int snap = Samples(0.005f);
            for (int i = 0; i < snap; i++) x[i] += rng.Next() * (1f - (float)i / snap);
            AddPartial(x, 0f, 930f, 0.05f, 0.5f);
            AddPartial(x, 0f, 1720f, 0.04f, 0.4f);
            AddPartial(x, 0f, 2650f, 0.03f, 0.3f);
            AddThump(x, 0.004f, 110f, 60f, 0.09f, 0.9f);
            // A short groan as the board settles.
            float[] tail = Creak(88, 0.35f, 70f, 28f, 700f, 1600f);
            int offset = Samples(0.08f);
            for (int i = 0; i < tail.Length && offset + i < n; i++) x[offset + i] += tail[i] * 0.45f;
            Fade(x, 0, Samples(0.08f));
            Normalize(x, 0.95f);
            return x;
        }

        static float[] GustClip(uint seed, float length, float lowFreq, float highFreq)
        {
            var rng = new Rng(seed);
            int n = Samples(length);
            float[] noise = White(n, rng);
            float[] rumble = Brown(n, rng);
            LowPass(rumble, 260f);
            var filter = new Svf();
            var x = new float[n];
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / n;
                float swell = Mathf.Sin(Mathf.Pow(k, 0.6f) * Mathf.PI);
                float freq = Mathf.Lerp(lowFreq, highFreq, swell) * (1f + 0.15f * SmoothNoise(k * 14f, (int)seed));
                x[i] = (filter.Band(noise[i], freq, 1.3f) * 1.2f + rumble[i] * 0.7f) * swell * swell;
            }
            Fade(x, Samples(0.05f), Samples(0.3f));
            Normalize(x, 0.85f);
            return x;
        }

        static float[] FallWhoosh()
        {
            var rng = new Rng(808);
            int n = Samples(1.4f);
            float[] noise = White(n, rng);
            var filter = new Svf();
            var x = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / n;
                float freq = Mathf.Lerp(220f, 3200f, k * k);
                float env = Mathf.Clamp01(k / 0.04f) * Mathf.Pow(k, 0.5f) * Mathf.Clamp01((1f - k) / 0.12f);
                float drop = Mathf.Lerp(330f, 55f, Mathf.Pow(k, 0.6f));
                phase += 2.0 * Math.PI * drop / SampleRate;
                x[i] = filter.Band(noise[i], freq, 1.6f) * env * 1.3f + (float)Math.Sin(phase) * 0.22f * (1f - k);
            }
            Normalize(x, 0.9f);
            return x;
        }

        static float[] WingFlutter()
        {
            var rng = new Rng(909);
            int n = Samples(2.2f);
            float[] noise = White(n, rng);
            BandPass(noise, 1500f, 0.8f);
            var x = new float[n];
            float[] rates = { 9.3f, 10.9f, 12.4f, 8.1f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float k = (float)i / n;
                float flaps = 0f;
                for (int b = 0; b < rates.Length; b++)
                    flaps += Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * rates[b] * t + b * 1.7f)), 5f);
                // Loudest in the middle: the flock approaches, passes and recedes.
                float pass = Mathf.Exp(-Mathf.Pow((k - 0.5f) / 0.22f, 2f));
                x[i] = noise[i] * flaps * pass;
            }
            Fade(x, Samples(0.05f), Samples(0.2f));
            Normalize(x, 0.8f);
            return x;
        }

        static float[] SuccessChime()
        {
            int n = Samples(3.2f);
            var x = new float[n];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f }; // C5 E5 G5 C6
            for (int k = 0; k < notes.Length; k++)
            {
                float start = 0.02f + k * 0.13f;
                AddPartial(x, start, notes[k], 0.9f, 0.5f);
                AddPartial(x, start, notes[k] * 2f, 0.5f, 0.16f);
                AddPartial(x, start, notes[k] * 3f, 0.3f, 0.06f);
            }
            AddPartial(x, 0.02f, 261.63f, 1.3f, 0.22f); // a low C underneath for warmth
            AddEcho(x, 0.19f, 0.34f);
            Fade(x, Samples(0.004f), Samples(0.5f));
            Normalize(x, 0.8f);
            return x;
        }

        static float[] MetalGroan()
        {
            var rng = new Rng(1010);
            int n = Samples(2.8f);
            var source = new float[n];
            float[] friction = White(n, rng);
            BandPass(friction, 900f, 4f);
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / n;
                float freq = Mathf.Lerp(86f, 68f, k) * (1f + 0.04f * SmoothNoise(k * 6f, 21));
                phase += freq / SampleRate;
                phase -= Math.Floor(phase);
                source[i] = (float)(phase * 2.0 - 1.0) + friction[i] * 0.3f;
            }
            float[] a = (float[])source.Clone();
            float[] b = (float[])source.Clone();
            BandPass(a, 236f, 9f);
            BandPass(b, 612f, 11f);
            var x = new float[n];
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / n;
                float env = Mathf.Sin(Mathf.Pow(k, 0.8f) * Mathf.PI);
                x[i] = (a[i] + b[i] * 0.6f) * env;
            }
            Fade(x, Samples(0.1f), Samples(0.4f));
            Normalize(x, 0.8f);
            return x;
        }

        // ------------------------------------------------------------------ DSP helpers

        static int Samples(float seconds)
        {
            return Mathf.RoundToInt(seconds * SampleRate);
        }

        /// <summary>Small deterministic random generator, so regenerating gives identical files.</summary>
        class Rng
        {
            uint state;

            public Rng(uint seed)
            {
                state = seed * 2654435761u + 12345u;
            }

            public float Next01()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (state & 0xFFFFFF) / 16777216f;
            }

            /// <summary>-1 .. 1</summary>
            public float Next()
            {
                return Next01() * 2f - 1f;
            }
        }

        static float[] White(int n, Rng rng)
        {
            var x = new float[n];
            for (int i = 0; i < n; i++) x[i] = rng.Next();
            return x;
        }

        static float[] Brown(int n, Rng rng)
        {
            var x = new float[n];
            float v = 0f;
            for (int i = 0; i < n; i++)
            {
                v = v * 0.996f + rng.Next() * 0.06f;
                x[i] = v;
            }
            return x;
        }

        /// <summary>Smooth random value in 0..1 that changes about once per unit of 't'.</summary>
        static float SmoothNoise(float t, int seed)
        {
            return Mathf.PerlinNoise(t, seed * 17.13f + 0.37f);
        }

        static void LowPass(float[] x, float cutoff)
        {
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
            float y = 0f;
            for (int i = 0; i < x.Length; i++)
            {
                y += a * (x[i] - y);
                x[i] = y;
            }
        }

        static void BandPass(float[] x, float freq, float q)
        {
            var filter = new Svf();
            for (int i = 0; i < x.Length; i++) x[i] = filter.Band(x[i], freq, q);
        }

        /// <summary>State-variable filter; the centre frequency may change every sample.</summary>
        class Svf
        {
            float low, band;

            public float Band(float input, float freq, float q)
            {
                float f = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(freq, SampleRate / 6.5f) / SampleRate);
                float damping = 1f / Mathf.Max(0.5f, q);
                low += f * band;
                float high = input - low - damping * band;
                band += f * high;
                return band;
            }
        }

        static void AddEcho(float[] x, float delaySeconds, float feedback)
        {
            int d = Samples(delaySeconds);
            for (int i = d; i < x.Length; i++) x[i] += x[i - d] * feedback;
        }

        static void Fade(float[] x, int fadeIn, int fadeOut)
        {
            for (int i = 0; i < fadeIn && i < x.Length; i++) x[i] *= (float)i / fadeIn;
            for (int i = 0; i < fadeOut && i < x.Length; i++) x[x.Length - 1 - i] *= (float)i / fadeOut;
        }

        static void Normalize(float[] x, float peak)
        {
            float max = 0f;
            for (int i = 0; i < x.Length; i++) max = Mathf.Max(max, Mathf.Abs(x[i]));
            if (max < 0.00001f) return;
            float gain = peak / max;
            for (int i = 0; i < x.Length; i++) x[i] *= gain;
        }

        /// <summary>Cross-fades the tail of the sound into its head so it repeats without a seam.</summary>
        static float[] MakeLoop(float[] x, int overlap)
        {
            int n = x.Length - overlap;
            var y = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (i < overlap)
                {
                    float k = (float)i / overlap;
                    // Equal-power cross-fade keeps the loudness steady through the join.
                    y[i] = x[i] * Mathf.Sqrt(k) + x[n + i] * Mathf.Sqrt(1f - k);
                }
                else
                {
                    y[i] = x[i];
                }
            }
            return y;
        }

        static void WriteWav(string path, float[] samples)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var stream = new FileStream(path, FileMode.Create))
            using (var writer = new BinaryWriter(stream))
            {
                int dataBytes = samples.Length * 2;
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + dataBytes);
                writer.Write(new[] { 'W', 'A', 'V', 'E' });
                writer.Write(new[] { 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);              // PCM
                writer.Write((short)1);              // mono
                writer.Write(SampleRate);
                writer.Write(SampleRate * 2);        // bytes per second
                writer.Write((short)2);              // block align
                writer.Write((short)16);             // bits per sample
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(dataBytes);
                for (int i = 0; i < samples.Length; i++)
                    writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * 32767f));
            }
        }
    }
}
