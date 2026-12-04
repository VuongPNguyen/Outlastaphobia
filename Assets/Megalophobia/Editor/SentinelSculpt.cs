// Outlastaphobia - Megalophobia level: the Sentinel's sculpted meshes (face, jaw, teeth, eyes, hands).
//
// Everything is modelled as signed distance fields (spheres, ellipsoids and capsules blended with smooth
// minimum / maximum), turned into meshes with "surface nets", and painted in vertex colours with ambient
// occlusion baked in. No third-party models.
//
// The face is designed to sit in the uncanny valley:
//   - nearly human proportions, but the eyes are a little too big and a little too far apart;
//   - lidless, wide-open eyes with pale irises and small pupils, in dark, sunken sockets;
//   - a smile that is too wide and pushes the cheeks up, while the eyes do not smile at all;
//   - pale, waxy, slightly blotchy skin, pale lips;
//   - the jaw is cut like a puppet's, along lines running down from the corners of the mouth, so when it
//     opens the face splits and shows too many small teeth.
// Hand fingers are a little too long and thin, with long nails.
//
// Units are the Sentinel's model units (the level scales the whole model). Head space: origin at the centre
// of the head, +Z forward, +Y up. Hand space: origin at the palm centre, fingers along +Y, palm facing +Z.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Outlastaphobia.Megalophobia.EditorTools
{
    public static class SentinelSculpt
    {
        // ------------------------------------------------------------------ layout shared with the builder

        /// <summary>Centre of the right eye (x > 0) in head space; the left eye is mirrored.</summary>
        public static readonly Vector3 EyeCentre = new Vector3(0.15f, 0.018f, 0.314f);
        public const float EyeRadius = 0.068f;
        /// <summary>Hinge of the jaw in head space (behind the mouth, so the chin swings down and back).</summary>
        public static readonly Vector3 JawPivot = new Vector3(0f, -0.25f, -0.06f);
        /// <summary>Bottom of the chin and top of the skull in head space.</summary>
        public const float HeadBottom = -0.58f, HeadTop = 0.5f;

        /// <summary>Finger base positions in hand space for a hand whose thumb is on +X (mirror x for the other).</summary>
        public static readonly float[] FingerX = { 0.105f, 0.035f, -0.035f, -0.105f };
        public const float KnuckleY = 0.175f;
        /// <summary>Thumb base in hand space (thumb on +X), and its splay angle about Z.</summary>
        public static readonly Vector3 ThumbBase = new Vector3(0.13f, -0.075f, 0.035f);
        public const float ThumbSplay = 50f;

        /// <summary>Total finger lengths: index, middle, ring, little, thumb.</summary>
        public static readonly float[] FingerLength = { 0.37f, 0.43f, 0.4f, 0.32f, 0.27f };
        static readonly float[] FingerBaseRadius = { 0.03f, 0.031f, 0.029f, 0.025f, 0.035f };
        static readonly float[] FingerTipRadius = { 0.021f, 0.022f, 0.021f, 0.018f, 0.025f };
        /// <summary>Share of the length taken by each of the three segments.</summary>
        public static readonly float[] SegmentShare = { 0.45f, 0.31f, 0.24f };
        static readonly float[] ThumbShare = { 0.4f, 0.33f, 0.27f };

        public static float SegmentLength(int finger, int segment)
        {
            float[] share = finger == 4 ? ThumbShare : SegmentShare;
            return FingerLength[finger] * share[segment];
        }

        // ------------------------------------------------------------------ meshes

        public static Mesh HeadUpper()
        {
            return Build("Sentinel_Head", p => Mathf.Max(HeadField(p), CutY(p) + 0.002f - p.y),
                new Vector3(-0.42f, HeadBottom - 0.04f, -0.53f), new Vector3(0.42f, HeadTop + 0.04f, 0.53f), 0.0105f,
                (p, n, ao) => PaintHead(p, n, ao, HeadField(p) < -0.003f), 0.06f, Vector3.zero);
        }

        public static Mesh Jaw()
        {
            return Build("Sentinel_Jaw", p => Mathf.Max(HeadField(p), p.y - (CutY(p) - 0.002f)),
                new Vector3(-0.36f, HeadBottom - 0.04f, -0.25f), new Vector3(0.36f, -0.12f, 0.5f), 0.0095f,
                (p, n, ao) => PaintHead(p, n, ao, HeadField(p) < -0.003f), 0.06f, JawPivot);
        }

        /// <summary>A row of teeth behind the lips. The lower row is placed relative to the jaw's hinge.</summary>
        public static Mesh Teeth(bool upper)
        {
            float y0 = upper ? -0.33f : -0.36f, y1 = upper ? -0.19f : -0.25f;
            return Build(upper ? "Sentinel_TeethUpper" : "Sentinel_TeethLower", p => TeethField(p, upper),
                new Vector3(-0.21f, y0, 0.2f), new Vector3(0.21f, y1, 0.42f), 0.004f,
                (p, n, ao) => Paint(new Color(0.86f, 0.82f, 0.68f) * Mathf.Lerp(0.45f, 1f, ao)), 0.012f,
                upper ? Vector3.zero : JawPivot);
        }

        /// <summary>
        /// An eyeball centred on the origin, looking along +Z: veined, yellowish sclera, a large pale iris
        /// with a dark ring, a small pupil. Vertex alpha marks the iris (it glows when the Sentinel is alert).
        /// </summary>
        public static Mesh Eyeball()
        {
            const int rings = 40, segments = 56;
            const float pupilAngle = 7.5f, irisAngle = 31f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float theta = Mathf.PI * r / rings; // 0 at the front (+Z)
                float deg = theta * Mathf.Rad2Deg;
                for (int s = 0; s <= segments; s++)
                {
                    float phi = 2f * Mathf.PI * s / segments;
                    var dir = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Sin(theta) * Mathf.Sin(phi), Mathf.Cos(theta));
                    // A slight bulge of the cornea over the iris.
                    float bulge = 1f + 0.07f * Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(deg / (irisAngle + 6f)));
                    vertices.Add(dir * (EyeRadius * bulge));
                    normals.Add(dir);

                    Color c;
                    float alpha = 0f;
                    if (deg < pupilAngle)
                    {
                        c = new Color(0.015f, 0.012f, 0.012f);
                    }
                    else if (deg < irisAngle)
                    {
                        float k = (deg - pupilAngle) / (irisAngle - pupilAngle);
                        float streak = Mathf.PerlinNoise(phi * 9f, k * 3f) * 0.35f + Mathf.PerlinNoise(phi * 23f, 4.2f) * 0.2f;
                        // Very pale grey-green iris: almost no colour, which reads as wrong.
                        c = Color.Lerp(new Color(0.42f, 0.44f, 0.4f), new Color(0.72f, 0.75f, 0.7f), k * 0.7f + streak);
                        c *= Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 0.25f, k)); // dark collar round the pupil
                        c = Color.Lerp(c, new Color(0.14f, 0.14f, 0.15f), Mathf.SmoothStep(0.82f, 1f, k)); // limbal ring
                        alpha = 1f;
                    }
                    else
                    {
                        float k = Mathf.InverseLerp(irisAngle, 100f, deg);
                        c = Color.Lerp(new Color(0.9f, 0.87f, 0.78f), new Color(0.82f, 0.7f, 0.62f), k);
                        float vein = Mathf.Abs(Mathf.PerlinNoise(phi * 6f, deg * 0.11f) - 0.5f);
                        float veins = Mathf.SmoothStep(0.035f, 0.0f, vein) * Mathf.SmoothStep(0.15f, 0.8f, k);
                        c = Color.Lerp(c, new Color(0.7f, 0.22f, 0.2f), veins * 0.85f);
                    }
                    colors.Add(Linear(c, alpha));
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * (segments + 1) + s, b = a + segments + 1;
                    triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                    triangles.Add(a + 1); triangles.Add(b + 1); triangles.Add(b);
                }
            }
            var mesh = new Mesh { name = "Sentinel_Eyeball" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            FixWinding(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The palm, back and wrist of a hand. side: -1 left hand, +1 right hand.</summary>
        public static Mesh Palm(float side)
        {
            float thumb = ThumbSide(side);
            return Build(side < 0 ? "Sentinel_Palm_L" : "Sentinel_Palm_R", p => PalmField(new Vector3(p.x * thumb, p.y, p.z)),
                new Vector3(-0.21f, -0.47f, -0.1f), new Vector3(0.21f, 0.25f, 0.11f), 0.008f,
                (p, n, ao) => PaintPalm(new Vector3(p.x * thumb, p.y, p.z), n, ao), 0.03f, Vector3.zero);
        }

        /// <summary>One segment of a finger, from its joint (origin) along +Y. finger 0..3 = index..little, 4 = thumb.</summary>
        public static Mesh FingerSegment(int finger, int segment)
        {
            float length = SegmentLength(finger, segment);
            float t0 = 0f;
            float[] share = finger == 4 ? ThumbShare : SegmentShare;
            for (int i = 0; i < segment; i++) t0 += share[i];
            float t1 = t0 + share[segment];
            float r0 = Mathf.Lerp(FingerBaseRadius[finger], FingerTipRadius[finger], t0);
            float r1 = Mathf.Lerp(FingerBaseRadius[finger], FingerTipRadius[finger], t1);
            bool tip = segment == 2;
            float pad = r0 + 0.012f;
            return Build("Sentinel_Finger" + finger + "_" + segment, p => FingerField(p, length, r0, r1, tip),
                new Vector3(-pad, -pad, -pad), new Vector3(pad, length + r1 + 0.03f, pad), 0.0058f,
                (p, n, ao) => PaintFinger(p, n, ao, length, r0, r1, tip), 0.02f, Vector3.zero);
        }

        /// <summary>
        /// Which way the thumb points (hand space x) for a hand. With the palm facing +Z and the fingers along
        /// +Y, a right hand's thumb is on -X and a left hand's on +X.
        /// </summary>
        public static float ThumbSide(float side)
        {
            return -side;
        }

        // ------------------------------------------------------------------ the face

        const float MouthHalfWidth = 0.205f;

        static float MouthY(float ax)
        {
            float t = Mathf.Min(ax, MouthHalfWidth) / MouthHalfWidth;
            return -0.3f + 0.08f * t * t; // a wide, up-turned smile
        }

        /// <summary>Depth of the face's surface at mouth height, as a function of |x|.</summary>
        static float MouthZ(float ax)
        {
            return 0.07f + 0.33f * Mathf.Sqrt(Mathf.Max(0f, 0.95f - (ax / 0.285f) * (ax / 0.285f)));
        }

        /// <summary>The line the jaw is cut along: the mouth, then down from its corners, dropping away behind.</summary>
        static float CutY(Vector3 p)
        {
            float ax = Mathf.Abs(p.x);
            float y = ax <= MouthHalfWidth ? MouthY(ax) : MouthY(MouthHalfWidth) - (ax - MouthHalfWidth) * 2.2f;
            return y - Mathf.Max(0f, 0.24f - p.z) * 0.9f;
        }

        static float HeadField(Vector3 p)
        {
            var q = new Vector3(Mathf.Abs(p.x), p.y, p.z); // the face is symmetrical

            // Skull, lower face, jaw line and chin.
            float d = Ellipsoid(p, new Vector3(0f, 0.08f, -0.05f), new Vector3(0.355f, 0.42f, 0.44f));
            d = SMin(d, Ellipsoid(p, new Vector3(0f, -0.2f, 0.07f), new Vector3(0.285f, 0.34f, 0.33f)), 0.1f);
            d = SMin(d, Capsule(q, new Vector3(0.255f, -0.26f, -0.06f), new Vector3(0.09f, -0.5f, 0.21f), 0.062f), 0.08f);
            d = SMin(d, Ellipsoid(p, new Vector3(0f, -0.5f, 0.24f), new Vector3(0.105f, 0.075f, 0.1f)), 0.06f);

            // Hollow temples, high cheekbones, and the cheeks pushed up by the smile.
            d = SMax(d, -Ellipsoid(q, new Vector3(0.375f, 0.08f, 0.14f), new Vector3(0.06f, 0.11f, 0.1f)), 0.06f);
            d = SMin(d, Ellipsoid(q, new Vector3(0.215f, -0.045f, 0.245f), new Vector3(0.1f, 0.065f, 0.1f)), 0.06f);
            d = SMin(d, Ellipsoid(q, new Vector3(0.165f, -0.18f, 0.305f), new Vector3(0.075f, 0.055f, 0.06f)), 0.05f);

            // Brow ridge.
            d = SMin(d, Capsule(q, new Vector3(0f, 0.115f, 0.352f), new Vector3(0.2f, 0.122f, 0.3f), 0.048f), 0.07f);

            // Nose: bridge, tip, wings and nostrils.
            // Narrow and a little too long: a thin, pinched nose reads as human but slightly wrong.
            d = SMin(d, Capsule(p, new Vector3(0f, 0.035f, 0.383f), new Vector3(0f, -0.125f, 0.447f), 0.019f), 0.035f);
            d = SMin(d, Ellipsoid(p, new Vector3(0f, -0.138f, 0.443f), new Vector3(0.03f, 0.027f, 0.03f)), 0.022f);
            d = SMin(d, Ellipsoid(q, new Vector3(0.029f, -0.153f, 0.414f), new Vector3(0.021f, 0.018f, 0.022f)), 0.018f);
            d = SMax(d, -Ellipsoid(q, new Vector3(0.016f, -0.166f, 0.426f), new Vector3(0.009f, 0.006f, 0.014f)), 0.006f);

            // Lips, the line between them, deep smile creases and dimples at the corners.
            d = SMin(d, LipField(p), 0.022f);
            d = SMax(d, -MouthSlit(p), 0.004f);
            d = SMax(d, -Capsule(q, new Vector3(0.062f, -0.135f, 0.43f), new Vector3(0.21f, -0.25f, 0.325f), 0.009f), 0.025f);
            d = SMax(d, -Sphere(q, new Vector3(MouthHalfWidth + 0.004f, MouthY(MouthHalfWidth) + 0.002f, MouthZ(MouthHalfWidth) + 0.004f), 0.012f), 0.012f);

            // Eyes: the opening, a pocket the eyeball sits in, and thin lids around a too-wide opening.
            Vector3 e = EyeCentre;
            d = SMax(d, -Ellipsoid(q, e + new Vector3(0f, -0.002f, 0.07f), new Vector3(0.088f, 0.064f, 0.062f)), 0.022f);
            d = Mathf.Max(d, -Sphere(q, e, EyeRadius + 0.004f));
            float shell = Mathf.Abs(Sphere(q, e, EyeRadius + 0.013f)) - 0.0075f;
            float upperLid = Mathf.Max(Mathf.Max(shell, e.y + 0.036f - q.y), e.z + 0.008f - q.z);
            float lowerLid = Mathf.Max(Mathf.Max(shell, q.y - (e.y - 0.05f)), e.z + 0.014f - q.z);
            d = SMin(d, Mathf.Min(upperLid, lowerLid), 0.014f);

            // Ears, set a little low.
            float ear = Ellipsoid(q, new Vector3(0.343f, -0.05f, -0.03f), new Vector3(0.036f, 0.115f, 0.07f));
            ear = SMax(ear, -Ellipsoid(q, new Vector3(0.378f, -0.04f, -0.02f), new Vector3(0.02f, 0.07f, 0.042f)), 0.01f);
            d = SMin(d, ear, 0.02f);
            return d;
        }

        static float LipField(Vector3 p)
        {
            float ax = Mathf.Abs(p.x);
            if (ax > MouthHalfWidth + 0.04f) return 1f;
            float t = Mathf.Clamp01(ax / MouthHalfWidth);
            float y = MouthY(ax), z = MouthZ(ax);
            float taper = Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)) * 0.8f + 0.2f;
            float upper = new Vector2(p.y - (y + 0.021f), p.z - (z + 0.003f)).magnitude - 0.022f * taper;
            float lower = new Vector2(p.y - (y - 0.025f), p.z - (z - 0.001f)).magnitude - 0.026f * taper;
            return Mathf.Max(Mathf.Min(upper, lower), ax - MouthHalfWidth - 0.01f);
        }

        static float MouthSlit(Vector3 p)
        {
            float ax = Mathf.Abs(p.x);
            float slab = Mathf.Abs(p.y - MouthY(ax)) - 0.0035f;
            return Mathf.Max(Mathf.Max(slab, MouthZ(ax) - 0.04f - p.z), ax - MouthHalfWidth);
        }

        const int TeethPerRow = 22;

        static float TeethField(Vector3 p, bool upper)
        {
            const float span = MouthHalfWidth * 0.86f;
            float step = 2f * span / (TeethPerRow - 1);
            int nearest = Mathf.RoundToInt((p.x + span) / step);
            float d = 1f;
            for (int i = nearest - 1; i <= nearest + 1; i++)
            {
                if (i < 0 || i >= TeethPerRow) continue;
                float x = -span + i * step;
                float ax = Mathf.Abs(x) / MouthHalfWidth;
                float y = MouthY(Mathf.Abs(x));
                float z = MouthZ(Mathf.Abs(x)) - 0.03f - 0.012f * ax * ax;
                float half = 0.021f * (1f - 0.3f * ax);
                Vector3 c = upper ? new Vector3(x, y + 0.008f, z) : new Vector3(x, y - 0.006f, z - 0.004f);
                d = Mathf.Min(d, Ellipsoid(p, c, new Vector3(step * 0.46f, upper ? half : half * 0.85f, 0.008f)));
            }
            // A strip of gum the teeth grow out of.
            float gumY = upper ? MouthY(Mathf.Min(Mathf.Abs(p.x), MouthHalfWidth)) + 0.028f : MouthY(Mathf.Min(Mathf.Abs(p.x), MouthHalfWidth)) - 0.026f;
            float gum = Mathf.Max(new Vector2(p.y - gumY, p.z - (MouthZ(Mathf.Abs(p.x)) - 0.034f)).magnitude - 0.011f, Mathf.Abs(p.x) - span - 0.01f);
            return Mathf.Min(d, gum);
        }

        static Color PaintHead(Vector3 p, Vector3 n, float ao, bool cap)
        {
            if (cap)
            {
                // Inside the mouth: dark, wet red, darker deeper in.
                float deep = Mathf.Clamp01((0.36f - p.z) / 0.25f);
                return Linear(Color.Lerp(new Color(0.42f, 0.09f, 0.09f), new Color(0.12f, 0.02f, 0.03f), deep) * Mathf.Lerp(0.5f, 1f, ao), 0f);
            }

            var q = new Vector3(Mathf.Abs(p.x), p.y, p.z);
            // Pale, waxy skin with faint blotches.
            float blotch = Noise(p * 7f);
            float fine = Noise(p * 31f + new Vector3(3.1f, 1.7f, 9.2f));
            var c = new Color(0.8f, 0.74f, 0.67f);
            c = Color.Lerp(c, new Color(0.7f, 0.63f, 0.66f), Mathf.SmoothStep(0.5f, 0.75f, blotch) * 0.55f);
            c *= 0.95f + 0.1f * fine;

            // Dark, sunken rings round the eyes.
            float eye = (q - EyeCentre).magnitude;
            c = Color.Lerp(c, new Color(0.42f, 0.33f, 0.36f), Mathf.SmoothStep(0.135f, 0.075f, eye) * 0.75f);

            // A little colour on the nose tip and the ears; grey-blue veins at the temples.
            c = Color.Lerp(c, new Color(0.83f, 0.6f, 0.56f), Mathf.SmoothStep(0.07f, 0.02f, (p - new Vector3(0f, -0.14f, 0.47f)).magnitude) * 0.6f);
            c = Color.Lerp(c, new Color(0.78f, 0.58f, 0.56f), Mathf.SmoothStep(0.06f, 0.0f, Mathf.Abs(q.x - 0.36f)) * Mathf.SmoothStep(0.2f, 0.05f, Mathf.Abs(p.y + 0.04f)) * 0.5f);
            float vein = Mathf.Abs(Noise(p * 11f + new Vector3(5f, 0f, 2f)) - 0.5f);
            float temple = Mathf.SmoothStep(0.22f, 0.32f, q.x) * Mathf.SmoothStep(-0.15f, 0.05f, p.y) * Mathf.SmoothStep(0.3f, 0.2f, p.y);
            c = Color.Lerp(c, new Color(0.5f, 0.55f, 0.7f), Mathf.SmoothStep(0.03f, 0f, vein) * temple * 0.6f);

            // Pale, bloodless lips.
            float lips = LipField(p);
            c = Color.Lerp(c, new Color(0.6f, 0.45f, 0.46f), Mathf.SmoothStep(0.008f, -0.004f, lips));

            c *= Mathf.Lerp(0.35f, 1f, ao);
            return Linear(c, 0f);
        }

        // ------------------------------------------------------------------ the hands

        /// <summary>Palm field for a hand with its thumb on +X.</summary>
        static float PalmField(Vector3 q)
        {
            float d = RoundBox(q, new Vector3(0f, 0.005f, 0f), new Vector3(0.12f, 0.16f, 0.021f), 0.03f);
            d = SMax(d, -Ellipsoid(q, new Vector3(0f, 0.01f, 0.072f), new Vector3(0.1f, 0.12f, 0.05f)), 0.03f);   // hollow of the palm
            d = SMin(d, Ellipsoid(q, new Vector3(0.082f, -0.075f, 0.022f), new Vector3(0.065f, 0.095f, 0.045f)), 0.03f); // ball of the thumb
            d = SMin(d, Ellipsoid(q, new Vector3(-0.09f, -0.05f, 0.018f), new Vector3(0.045f, 0.1f, 0.035f)), 0.03f);
            for (int i = 0; i < 4; i++)
            {
                float x = FingerX[i];
                d = SMin(d, Sphere(q, new Vector3(x, KnuckleY, -0.01f), 0.034f), 0.02f);                           // knuckles
                d = SMin(d, Capsule(q, new Vector3(x * 0.45f, -0.14f, -0.033f), new Vector3(x, KnuckleY - 0.01f, -0.034f), 0.012f), 0.018f); // tendons
            }
            // Thumb root.
            d = SMin(d, Capsule(q, new Vector3(0.05f, -0.12f, 0.01f), ThumbBase, 0.04f), 0.03f);
            // The wrist, flattened, tapering away to a rounded stump: there is no arm.
            var w = new Vector3(q.x, q.y, q.z * 1.6f);
            d = SMin(d, TaperedCapsule(w, new Vector3(0f, -0.15f, 0f), new Vector3(0f, -0.42f, -0.03f), 0.1f, 0.04f) / 1.3f, 0.05f);
            return d;
        }

        static Color PaintPalm(Vector3 q, Vector3 n, float ao)
        {
            var c = new Color(0.76f, 0.69f, 0.62f);
            c *= 0.94f + 0.12f * Noise(q * 25f);
            // Reddened knuckles.
            float knuckle = 1f;
            for (int i = 0; i < 4; i++) knuckle = Mathf.Min(knuckle, (q - new Vector3(FingerX[i], KnuckleY, -0.03f)).magnitude);
            c = Color.Lerp(c, new Color(0.7f, 0.5f, 0.48f), Mathf.SmoothStep(0.045f, 0.01f, knuckle) * 0.7f);
            // Palm creases.
            if (q.z > 0.01f)
            {
                float crease = Mathf.Min(Mathf.Abs(q.y - (0.06f - 0.25f * q.x)), Mathf.Abs(q.y - (-0.01f + 0.12f * q.x)));
                crease = Mathf.Min(crease, Mathf.Abs(q.x - (0.04f + 0.4f * (q.y + 0.12f) * (q.y + 0.12f))));
                c *= 1f - 0.3f * Mathf.SmoothStep(0.006f, 0f, crease);
            }
            // The stump of the wrist darkens, bruised.
            c = Color.Lerp(c, new Color(0.45f, 0.33f, 0.38f), Mathf.SmoothStep(-0.28f, -0.44f, q.y) * 0.8f);
            c *= Mathf.Lerp(0.4f, 1f, ao);
            return Linear(c, 0f);
        }

        static float FingerField(Vector3 p, float length, float r0, float r1, bool tip)
        {
            var q = new Vector3(p.x, p.y, p.z / 0.86f); // a little flat, like a real finger
            float h = Mathf.Clamp01(q.y / length);
            float d = (q - new Vector3(0f, h * length, 0f)).magnitude - Mathf.Lerp(r0, r1, h);
            d = SMin(d, Sphere(p, new Vector3(0f, 0f, -r0 * 0.25f), r0 * 1.05f), r0 * 0.5f); // knuckle
            if (tip)
            {
                d = SMin(d, Ellipsoid(p, new Vector3(0f, length * 0.72f, r1 * 0.25f), new Vector3(r1, length * 0.32f, r1 * 0.85f)), r1 * 0.5f);
                // A long nail, a little past the fingertip.
                d = SMin(d, RoundBox(p, new Vector3(0f, length * 0.8f + 0.007f, -r1 * 0.7f), new Vector3(r1 * 0.7f, length * 0.3f + 0.007f, 0.003f), 0.003f), 0.004f);
            }
            return d;
        }

        static Color PaintFinger(Vector3 p, Vector3 n, float ao, float length, float r0, float r1, bool tip)
        {
            var c = new Color(0.76f, 0.69f, 0.62f);
            c *= 0.94f + 0.12f * Noise(p * 40f + new Vector3(length * 10f, 0f, 0f));
            // Wrinkles over the joint on the back of the finger.
            if (p.z < -r0 * 0.2f && Mathf.Abs(p.y) < r0 * 0.9f)
                c *= 1f - 0.18f * (0.5f + 0.5f * Mathf.Sin(p.y * 900f)) * Mathf.SmoothStep(r0 * 0.9f, 0f, Mathf.Abs(p.y));
            c = Color.Lerp(c, new Color(0.7f, 0.52f, 0.5f), Mathf.SmoothStep(r0 * 1.2f, 0f, new Vector2(p.y, Mathf.Min(0f, p.z + r0 * 0.6f)).magnitude) * 0.45f);
            if (tip && p.z < -r1 * 0.45f && p.y > length * 0.42f)
            {
                // Yellowed nail, dirty at the end.
                c = Color.Lerp(new Color(0.7f, 0.66f, 0.54f), new Color(0.38f, 0.33f, 0.26f), Mathf.SmoothStep(length * 0.95f, length * 1.08f, p.y));
            }
            c *= Mathf.Lerp(0.4f, 1f, ao);
            return Linear(c, 0f);
        }

        // ------------------------------------------------------------------ distance functions

        static float Sphere(Vector3 p, Vector3 c, float r)
        {
            return (p - c).magnitude - r;
        }

        static float Ellipsoid(Vector3 p, Vector3 c, Vector3 r)
        {
            Vector3 q = p - c;
            float k0 = new Vector3(q.x / r.x, q.y / r.y, q.z / r.z).magnitude;
            float k1 = new Vector3(q.x / (r.x * r.x), q.y / (r.y * r.y), q.z / (r.z * r.z)).magnitude;
            return k1 < 1e-6f ? -Mathf.Min(r.x, Mathf.Min(r.y, r.z)) : k0 * (k0 - 1f) / k1;
        }

        static float Capsule(Vector3 p, Vector3 a, Vector3 b, float r)
        {
            Vector3 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector3.Dot(pa, ba) / Vector3.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        static float TaperedCapsule(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
        {
            Vector3 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector3.Dot(pa, ba) / Vector3.Dot(ba, ba));
            return (pa - ba * h).magnitude - Mathf.Lerp(ra, rb, h);
        }

        static float RoundBox(Vector3 p, Vector3 c, Vector3 half, float r)
        {
            Vector3 q = p - c;
            q = new Vector3(Mathf.Abs(q.x), Mathf.Abs(q.y), Mathf.Abs(q.z)) - half + Vector3.one * r;
            var outside = new Vector3(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f), Mathf.Max(q.z, 0f));
            return outside.magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f) - r;
        }

        static float SMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        static float SMax(float a, float b, float k)
        {
            return -SMin(-a, -b, k);
        }

        static float Noise(Vector3 p)
        {
            return (Mathf.PerlinNoise(p.x, p.y) + Mathf.PerlinNoise(p.y + 3.1f, p.z + 7.3f) + Mathf.PerlinNoise(p.z + 11.7f, p.x + 5.9f)) / 3f;
        }

        static Color Paint(Color c)
        {
            return Linear(c, 0f);
        }

        /// <summary>Colours above are picked as seen on screen; vertex colours are used as they are, so convert.</summary>
        static Color Linear(Color c, float alpha)
        {
            Color l = QualitySettings.activeColorSpace == ColorSpace.Linear ? new Color(c.r, c.g, c.b).linear : c;
            l.a = alpha;
            return l;
        }

        // ------------------------------------------------------------------ surface nets

        delegate float Field(Vector3 p);
        delegate Color Painter(Vector3 p, Vector3 n, float ao);

        // The 12 edges of a cell, as pairs of corners (corner bits: x = 1, y = 2, z = 4).
        static readonly int[,] CellEdges =
        {
            { 0, 1 }, { 2, 3 }, { 4, 5 }, { 6, 7 },
            { 0, 2 }, { 1, 3 }, { 4, 6 }, { 5, 7 },
            { 0, 4 }, { 1, 5 }, { 2, 6 }, { 3, 7 },
        };

        /// <summary>
        /// Meshes the surface field(p) = 0 inside the box [min, max] with cells of size h. One vertex per cell
        /// the surface passes through (the average of the edge crossings, then pulled onto the surface), one
        /// quad per grid edge the surface crosses. Normals come from the field's gradient; 'aoReach' is how far
        /// the baked ambient occlusion looks. Vertices are stored relative to 'origin'.
        /// </summary>
        static Mesh Build(string name, Field field, Vector3 min, Vector3 max, float h, Painter painter, float aoReach, Vector3 origin)
        {
            int nx = Mathf.CeilToInt((max.x - min.x) / h) + 1;
            int ny = Mathf.CeilToInt((max.y - min.y) / h) + 1;
            int nz = Mathf.CeilToInt((max.z - min.z) / h) + 1;
            var values = new float[nx * ny * nz];
            for (int k = 0; k < nz; k++)
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                        values[(k * ny + j) * nx + i] = field(new Vector3(min.x + i * h, min.y + j * h, min.z + k * h));

            int cx = nx - 1, cy = ny - 1, cz = nz - 1;
            var cellVertex = new int[cx * cy * cz];
            var positions = new List<Vector3>();
            var corner = new float[8];
            for (int k = 0; k < cz; k++)
            {
                for (int j = 0; j < cy; j++)
                {
                    for (int i = 0; i < cx; i++)
                    {
                        int mask = 0;
                        for (int m = 0; m < 8; m++)
                        {
                            corner[m] = values[((k + (m >> 2 & 1)) * ny + j + (m >> 1 & 1)) * nx + i + (m & 1)];
                            if (corner[m] < 0f) mask |= 1 << m;
                        }
                        int cell = (k * cy + j) * cx + i;
                        if (mask == 0 || mask == 255)
                        {
                            cellVertex[cell] = -1;
                            continue;
                        }
                        Vector3 sum = Vector3.zero;
                        int count = 0;
                        for (int e = 0; e < 12; e++)
                        {
                            int a = CellEdges[e, 0], b = CellEdges[e, 1];
                            if ((corner[a] < 0f) == (corner[b] < 0f)) continue;
                            float t = corner[a] / (corner[a] - corner[b]);
                            sum += Vector3.Lerp(CornerOffset(a), CornerOffset(b), t);
                            count++;
                        }
                        cellVertex[cell] = positions.Count;
                        positions.Add(min + (new Vector3(i, j, k) + sum / count) * h);
                    }
                }
            }

            var triangles = new List<int>();
            for (int k = 0; k < nz; k++)
            {
                for (int j = 0; j < ny; j++)
                {
                    for (int i = 0; i < nx; i++)
                    {
                        bool inside = values[(k * ny + j) * nx + i] < 0f;
                        if (i < nx - 1 && j > 0 && k > 0 && j < ny - 1 && k < nz - 1 && inside != values[(k * ny + j) * nx + i + 1] < 0f)
                            Quad(triangles, positions, Cell(i, j - 1, k - 1), Cell(i, j, k - 1), Cell(i, j, k), Cell(i, j - 1, k), Vector3.right, inside);
                        if (j < ny - 1 && i > 0 && k > 0 && i < nx - 1 && k < nz - 1 && inside != values[(k * ny + j + 1) * nx + i] < 0f)
                            Quad(triangles, positions, Cell(i - 1, j, k - 1), Cell(i, j, k - 1), Cell(i, j, k), Cell(i - 1, j, k), Vector3.up, inside);
                        if (k < nz - 1 && i > 0 && j > 0 && i < nx - 1 && j < ny - 1 && inside != values[((k + 1) * ny + j) * nx + i] < 0f)
                            Quad(triangles, positions, Cell(i - 1, j - 1, k), Cell(i, j - 1, k), Cell(i, j, k), Cell(i - 1, j, k), Vector3.forward, inside);
                    }
                }
            }

            int Cell(int i, int j, int k)
            {
                return cellVertex[(k * cy + j) * cx + i];
            }

            // Pull every vertex onto the surface, then take its normal, occlusion and colour.
            var normals = new List<Vector3>(positions.Count);
            var colors = new List<Color>(positions.Count);
            float e2 = h * 0.5f;
            for (int v = 0; v < positions.Count; v++)
            {
                Vector3 p = positions[v];
                Vector3 start = p;
                for (int it = 0; it < 3; it++)
                {
                    float d = field(p);
                    Vector3 g = Gradient(field, p, e2);
                    float gg = g.sqrMagnitude;
                    if (gg < 1e-10f) break;
                    p -= g * (d / gg);
                }
                if ((p - start).magnitude > h) p = start + (p - start).normalized * h;
                Vector3 n = Gradient(field, p, e2).normalized;

                float occlusion = 0f, weight = 1f;
                for (int s = 1; s <= 5; s++)
                {
                    float dist = aoReach * s / 5f;
                    occlusion += (dist - field(p + n * dist)) * weight;
                    weight *= 0.7f;
                }
                float ao = Mathf.Clamp01(1f - occlusion * 1.4f / aoReach);

                positions[v] = p - origin;
                normals.Add(n);
                colors.Add(painter(p, n, ao));
            }

            var mesh = new Mesh { name = name };
            if (positions.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Vector3 CornerOffset(int m)
        {
            return new Vector3(m & 1, m >> 1 & 1, m >> 2 & 1);
        }

        static void Quad(List<int> triangles, List<Vector3> positions, int a, int b, int c, int d, Vector3 axis, bool insideAtLowEnd)
        {
            if (a < 0 || b < 0 || c < 0 || d < 0) return;
            Vector3 pa = positions[a], pb = positions[b], pc = positions[c], pd = positions[d];
            // Unity's front faces: normal = Cross(b - a, c - a). It must point out of the solid, which is
            // along +axis when the inside is at the low end of the crossed edge.
            Vector3 normal = Vector3.Cross(pc - pa, pd - pb);
            if (Vector3.Dot(normal, axis) * (insideAtLowEnd ? 1f : -1f) < 0f)
            {
                int t = b;
                b = d;
                d = t;
                Vector3 tp = pb;
                pb = pd;
                pd = tp;
            }
            // Split along the shorter diagonal.
            if ((pa - pc).sqrMagnitude <= (pb - pd).sqrMagnitude)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(a); triangles.Add(c); triangles.Add(d);
            }
            else
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(d);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        }

        static Vector3 Gradient(Field field, Vector3 p, float e)
        {
            return new Vector3(
                field(p + new Vector3(e, 0f, 0f)) - field(p - new Vector3(e, 0f, 0f)),
                field(p + new Vector3(0f, e, 0f)) - field(p - new Vector3(0f, e, 0f)),
                field(p + new Vector3(0f, 0f, e)) - field(p - new Vector3(0f, 0f, e))) / (2f * e);
        }

        /// <summary>Makes every triangle face the way its vertex normals point.</summary>
        static void FixWinding(Mesh mesh)
        {
            Vector3[] v = mesh.vertices;
            Vector3[] n = mesh.normals;
            int[] t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (Vector3.Dot(face, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < 0f)
                {
                    int s = t[i + 1];
                    t[i + 1] = t[i + 2];
                    t[i + 2] = s;
                }
            }
            mesh.triangles = t;
        }
    }
}
