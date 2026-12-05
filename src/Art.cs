using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BeyondVN
{
    enum Expr { Neutral, Think, Puzzled, Smile, Serious, Sad, Closed }

    /// <summary>Everything is drawn with GDI+ shapes; the game ships no image files.</summary>
    static class Art
    {
        static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
        static Color A(Color c, float a) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(a * 255))), c); }

        // ------------------------------------------------------------------ character

        /// <summary>Anton: a generic young man in a dark coat. cx = horizontal centre, alpha 0..1. masked = wears the domino mask he takes up at 40.</summary>
        public static void DrawCharacter(Graphics g, float cx, Expr e, bool talking, float t, float alpha, float blinkPhase, bool masked)
        {
            if (alpha <= 0.01f) return;
            Color skin = A(C(0xF1D1B5), alpha), skinShade = A(C(0xDDB394), alpha);
            Color hair = A(C(0x3A2A21), alpha), hairHi = A(C(0x5A4334), alpha);
            Color coat = A(C(0x2C374A), alpha), coatDark = A(C(0x202938), alpha);
            Color shirt = A(C(0xECE8E1), alpha), line = A(C(0x3B2A22), alpha);

            float bob = (float)Math.Sin(t * 1.7) * 1.6f;
            float hy = bob * 0.6f;   // head offset

            // ---- body
            using (var p = new GraphicsPath())
            {
                p.AddBezier(cx - 190, 720, cx - 186, 470, cx - 170, 360 + bob, cx - 60, 338 + bob);
                p.AddLine(cx - 60, 338 + bob, cx + 60, 338 + bob);
                p.AddBezier(cx + 60, 338 + bob, cx + 170, 360 + bob, cx + 186, 470, cx + 190, 720);
                p.CloseFigure();
                using (var b = new SolidBrush(coat)) g.FillPath(b, p);
            }
            // neck
            using (var b = new SolidBrush(skin)) g.FillRectangle(b, cx - 21, 268 + hy, 42, 80 + bob);
            using (var b = new SolidBrush(skinShade)) g.FillEllipse(b, cx - 24, 278 + hy, 48, 26);
            // shirt V
            using (var b = new SolidBrush(shirt))
                g.FillPolygon(b, new[] { new PointF(cx - 40, 336 + bob), new PointF(cx + 40, 336 + bob), new PointF(cx, 430 + bob) });
            using (var b = new SolidBrush(skin))
                g.FillPolygon(b, new[] { new PointF(cx - 21, 336 + bob), new PointF(cx + 21, 336 + bob), new PointF(cx, 372 + bob) });
            // lapels
            using (var b = new SolidBrush(coatDark))
            {
                g.FillPolygon(b, new[] { new PointF(cx - 62, 338 + bob), new PointF(cx - 40, 336 + bob), new PointF(cx, 440 + bob), new PointF(cx - 30, 520) , new PointF(cx - 78, 380 + bob) });
                g.FillPolygon(b, new[] { new PointF(cx + 62, 338 + bob), new PointF(cx + 40, 336 + bob), new PointF(cx, 440 + bob), new PointF(cx + 30, 520), new PointF(cx + 78, 380 + bob) });
            }
            using (var pen = new Pen(A(C(0x161C27), alpha), 2f))
            {
                g.DrawLine(pen, cx - 120, 420 + bob, cx - 132, 720);
                g.DrawLine(pen, cx + 120, 420 + bob, cx + 132, 720);
            }

            // ---- head
            float y = hy;
            // back hair
            using (var p = new GraphicsPath())
            {
                p.AddClosedCurve(new[] {
                    new PointF(cx - 86, 215 + y), new PointF(cx - 94, 140 + y), new PointF(cx - 66, 86 + y), new PointF(cx, 66 + y),
                    new PointF(cx + 66, 86 + y), new PointF(cx + 94, 140 + y), new PointF(cx + 86, 215 + y), new PointF(cx, 190 + y) }, 0.5f);
                using (var b = new SolidBrush(hair)) g.FillPath(b, p);
            }
            // ears
            using (var b = new SolidBrush(skin))
            {
                g.FillEllipse(b, cx - 86, 192 + y, 20, 40);
                g.FillEllipse(b, cx + 66, 192 + y, 20, 40);
            }
            // face
            using (var p = new GraphicsPath())
            {
                p.AddClosedCurve(new[] {
                    new PointF(cx - 72, 165 + y), new PointF(cx - 70, 222 + y), new PointF(cx - 44, 272 + y), new PointF(cx, 292 + y),
                    new PointF(cx + 44, 272 + y), new PointF(cx + 70, 222 + y), new PointF(cx + 72, 165 + y), new PointF(cx + 52, 112 + y),
                    new PointF(cx, 98 + y), new PointF(cx - 52, 112 + y) }, 0.5f);
                using (var b = new SolidBrush(skin)) g.FillPath(b, p);
            }
            // cheeks
            using (var b = new SolidBrush(A(C(0xF0A898), alpha * 0.25f)))
            {
                g.FillEllipse(b, cx - 60, 236 + y, 26, 12);
                g.FillEllipse(b, cx + 34, 236 + y, 26, 12);
            }

            // ---- eyes
            bool blink = blinkPhase < 0.12f || e == Expr.Closed;
            float look = e == Expr.Think ? -5 : 0;   // look up-left when thinking
            float lookY = e == Expr.Think ? -3 : (e == Expr.Sad ? 2 : 0);
            for (int side = -1; side <= 1; side += 2)
            {
                float ex = cx + side * 32, ey = 212 + y;
                if (blink)
                {
                    using (var pen = new Pen(line, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawArc(pen, ex - 15, ey - 6, 30, 12, 20, 140);
                    continue;
                }
                float open = e == Expr.Smile ? 0.8f : 1f;
                using (var b = new SolidBrush(A(Color.White, alpha))) g.FillEllipse(b, ex - 15, ey - 9 * open, 30, 18 * open);
                using (var b = new SolidBrush(A(C(0x5A3B26), alpha))) g.FillEllipse(b, ex - 8 + look, ey - 8 * open + lookY, 16, 16 * open);
                using (var b = new SolidBrush(A(C(0x1A120D), alpha))) g.FillEllipse(b, ex - 4 + look, ey - 4 * open + lookY, 8, 8 * open);
                using (var b = new SolidBrush(A(Color.White, alpha))) g.FillEllipse(b, ex + 1 + look, ey - 5 + lookY, 4, 4);
                using (var pen = new Pen(line, 3.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, ex - 16, ey - 10 * open, 32, 20 * open, 195, 150);
            }

            // ---- the mask (taken up at aphorism 40): a domino with eye holes
            if (masked)
            {
                using (var p = new GraphicsPath(FillMode.Alternate))
                {
                    p.AddClosedCurve(new[] {
                        new PointF(cx - 80, 196 + y), new PointF(cx - 62, 182 + y), new PointF(cx - 20, 186 + y), new PointF(cx, 194 + y),
                        new PointF(cx + 20, 186 + y), new PointF(cx + 62, 182 + y), new PointF(cx + 80, 196 + y), new PointF(cx + 66, 232 + y),
                        new PointF(cx + 30, 238 + y), new PointF(cx, 226 + y), new PointF(cx - 30, 238 + y), new PointF(cx - 66, 232 + y) }, 0.45f);
                    p.AddEllipse(cx - 32 - 14, 212 + y - 9, 28, 18);
                    p.AddEllipse(cx + 32 - 14, 212 + y - 9, 28, 18);
                    using (var b = new SolidBrush(A(C(0x1C1518), alpha))) g.FillPath(b, p);
                    using (var pen = new Pen(A(C(0xB8925A), alpha * 0.8f), 1.6f)) g.DrawPath(pen, p);
                }
                using (var pen = new Pen(A(C(0x1C1518), alpha), 2f))
                {
                    g.DrawLine(pen, cx - 80, 198 + y, cx - 92, 186 + y);
                    g.DrawLine(pen, cx + 80, 198 + y, cx + 92, 186 + y);
                }
            }

            // ---- brows: (inner lift, outer lift) per side
            float inL = 0, outL = 0, inR = 0, outR = 0;
            switch (e)
            {
                case Expr.Think: inL = 2; outL = 4; inR = 6; outR = 9; break;
                case Expr.Puzzled: inL = -2; outL = -1; inR = 7; outR = 10; break;
                case Expr.Smile: inL = inR = 4; outL = outR = 3; break;
                case Expr.Serious: inL = inR = -5; outL = outR = 1; break;
                case Expr.Sad: inL = inR = 7; outL = outR = -2; break;
                case Expr.Closed: inL = inR = 1; outL = outR = 0; break;
            }
            using (var pen = new Pen(hair, 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, cx - 50, 190 + y - outL, cx - 18, 188 + y - inL);
                g.DrawLine(pen, cx + 18, 188 + y - inR, cx + 50, 190 + y - outR);
            }

            // ---- nose
            using (var pen = new Pen(A(C(0xC9987A), alpha), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLines(pen, new[] { new PointF(cx + 2, 226 + y), new PointF(cx - 4, 246 + y), new PointF(cx + 4, 249 + y) });

            // ---- mouth
            float my = 268 + y;
            using (var pen = new Pen(A(C(0x8A4B3E), alpha), 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (talking)
                {
                    float open = 3 + 6 * (float)Math.Abs(Math.Sin(t * 14));
                    using (var b = new SolidBrush(A(C(0x7A3530), alpha))) g.FillEllipse(b, cx - 9, my - open / 2, 18, open);
                }
                else if (e == Expr.Smile || e == Expr.Closed)
                    g.DrawArc(pen, cx - 13, my - 9, 26, 14, 20, 140);
                else if (e == Expr.Sad)
                    g.DrawArc(pen, cx - 11, my - 1, 22, 12, 200, 140);
                else if (e == Expr.Puzzled)
                    g.DrawEllipse(pen, cx + 2, my - 3, 9, 7);
                else if (e == Expr.Serious)
                    g.DrawLine(pen, cx - 12, my, cx + 12, my);
                else
                    g.DrawLine(pen, cx - 10, my, cx + 10, my + 1);
            }

            // ---- fringe (over the forehead)
            using (var p = new GraphicsPath())
            {
                p.AddClosedCurve(new[] {
                    new PointF(cx - 84, 182 + y), new PointF(cx - 86, 120 + y), new PointF(cx - 50, 80 + y), new PointF(cx + 10, 70 + y),
                    new PointF(cx + 64, 86 + y), new PointF(cx + 90, 128 + y), new PointF(cx + 84, 184 + y),
                    new PointF(cx + 72, 150 + y), new PointF(cx + 52, 166 + y), new PointF(cx + 40, 134 + y), new PointF(cx + 18, 160 + y),
                    new PointF(cx + 2, 130 + y), new PointF(cx - 18, 156 + y), new PointF(cx - 32, 128 + y), new PointF(cx - 52, 160 + y),
                    new PointF(cx - 64, 138 + y), new PointF(cx - 76, 172 + y) }, 0.35f);
                using (var b = new SolidBrush(hair)) g.FillPath(b, p);
            }
            using (var pen = new Pen(hairHi, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawArc(pen, cx - 50, 84 + y, 70, 40, 200, 70);
                g.DrawArc(pen, cx + 6, 86 + y, 60, 40, 220, 60);
            }
        }

        // ------------------------------------------------------------------ backgrounds

        static readonly Random rng = new Random(7);
        static readonly PointF[] stars = new PointF[140];
        static readonly float[] starPh = new float[140];
        static readonly PointF[] drops = new PointF[160];
        static readonly PointF[] sheep = new PointF[34];
        static readonly PointF[] masksAt = new PointF[9];

        static Art()
        {
            for (int i = 0; i < stars.Length; i++) { stars[i] = new PointF(rng.Next(1280), rng.Next(470)); starPh[i] = (float)rng.NextDouble() * 6.28f; }
            for (int i = 0; i < drops.Length; i++) drops[i] = new PointF(rng.Next(1400), rng.Next(760));
            for (int i = 0; i < sheep.Length; i++) sheep[i] = new PointF(rng.Next(1300) - 10, 470 + (float)Math.Pow(rng.NextDouble(), 0.7) * 230);
            for (int i = 0; i < masksAt.Length; i++) masksAt[i] = new PointF(80 + i * 130 + rng.Next(40), 70 + rng.Next(300));
        }

        static void Grad(Graphics g, Color top, Color bottom, float y0, float y1)
        {
            using (var b = new LinearGradientBrush(new RectangleF(0, y0 - 1, 1280, y1 - y0 + 2), top, bottom, 90f))
                g.FillRectangle(b, 0, y0, 1280, y1 - y0);
        }

        static void Fill(Graphics g, Color c, params PointF[] pts) { using (var b = new SolidBrush(c)) g.FillPolygon(b, pts); }

        static void Ridge(Graphics g, Color c, float baseY, float amp, int seed, float step)
        {
            var pts = new System.Collections.Generic.List<PointF>();
            var r = new Random(seed);
            pts.Add(new PointF(-20, 760));
            float last = baseY;
            for (float x = -20; x <= 1300; x += step) { last = baseY - (float)r.NextDouble() * amp; pts.Add(new PointF(x, last)); }
            pts.Add(new PointF(1300, last));
            pts.Add(new PointF(1300, 760));
            using (var b = new SolidBrush(c)) g.FillPolygon(b, pts.ToArray());
        }

        public static readonly string[] ChapterNames = {
            "The study", "I  Prejudices of philosophers", "II  The free spirit", "III  The religious mood",
            "IV  Apophthegms and interludes", "V  The natural history of morals", "VI  We scholars",
            "VII  Our virtues", "VIII  Peoples and countries", "IX  What is noble?", "From the heights" };

        /// <summary>Chapters whose background is light, so the HUD switches to dark ink.</summary>
        public static bool IsLight(int chapter) { return chapter == 10; }

        /// <summary>chapter 0 = study (title/preface), 1..9 = the nine parts, 10 = the closing poem.</summary>
        public static void DrawBackground(Graphics g, int chapter, float t, float white)
        {
            switch (chapter)
            {
                case 1: // the Sphinx at night (aphorism 1: "Which of us is the Oedipus here? Which the Sphinx?")
                    Grad(g, C(0x0E1028), C(0x3A2C4A), 0, 400);
                    for (int i = 0; i < stars.Length; i++)
                    {
                        float a = 0.3f + 0.6f * (float)Math.Abs(Math.Sin(t * 0.7 + starPh[i]));
                        using (var b = new SolidBrush(A(Color.White, a))) g.FillEllipse(b, stars[i].X, stars[i].Y * 0.75f, 2f, 2f);
                    }
                    Grad(g, C(0x4A3A3A), C(0x1E1714), 400, 720);
                    Fill(g, C(0x241B24), new PointF(640, 170), new PointF(860, 400), new PointF(420, 400));   // pyramid
                    Fill(g, C(0x2C2129), new PointF(640, 170), new PointF(860, 400), new PointF(690, 400));
                    {
                        // the Sphinx in profile, facing left: haunches, long back, raised head with headdress, forepaws
                        Color s = C(0x17111A);
                        Fill(g, s, new PointF(470, 410), new PointF(470, 350), new PointF(430, 318), new PointF(300, 318),
                                   new PointF(250, 300), new PointF(250, 250), new PointF(236, 214), new PointF(196, 206),
                                   new PointF(164, 216), new PointF(156, 250), new PointF(146, 262), new PointF(158, 272),
                                   new PointF(160, 300), new PointF(180, 330), new PointF(186, 380), new PointF(100, 390),
                                   new PointF(100, 410));
                        // the headdress falling to the shoulders
                        Fill(g, s, new PointF(236, 214), new PointF(268, 300), new PointF(222, 304), new PointF(200, 236));
                    }
                    using (var b = new SolidBrush(A(C(0xF3D38B), 0.25f + 0.3f * (float)Math.Abs(Math.Sin(t * 0.4)))))
                        g.FillEllipse(b, 172, 236, 9, 5);
                    break;

                case 2: // the free spirit: a dark stage hung with masks
                    Grad(g, C(0x2A0E14), C(0x14070A), 0, 720);
                    for (int i = 0; i < 14; i++)
                        using (var pen = new Pen(A(C(0x5A1A24), 0.5f), 18)) g.DrawLine(pen, i * 96 + 20, 0, i * 96 + 30 + (float)Math.Sin(t * 0.5 + i) * 6, 720);
                    for (int i = 0; i < masksAt.Length; i++)
                    {
                        float mx = masksAt[i].X, my = masksAt[i].Y + (float)Math.Sin(t * 0.6 + i) * 8;
                        float a = 0.35f + 0.2f * (float)Math.Sin(t * 0.3 + i * 2);
                        using (var b = new SolidBrush(A(C(0xEDE3D0), a))) g.FillEllipse(b, mx, my, 54, 70);
                        using (var b = new SolidBrush(A(C(0x14070A), a + 0.2f)))
                        {
                            g.FillEllipse(b, mx + 10, my + 22, 12, 8);
                            g.FillEllipse(b, mx + 32, my + 22, 12, 8);
                        }
                        using (var pen = new Pen(A(C(0x14070A), a + 0.2f), 2.4f))
                            if (i % 2 == 0) g.DrawArc(pen, mx + 15, my + 38, 24, 14, 20, 140); else g.DrawArc(pen, mx + 15, my + 46, 24, 14, 200, 140);
                    }
                    using (var b = new SolidBrush(C(0x0E0507))) g.FillRectangle(b, 0, 600, 1280, 120);
                    break;

                case 3: // the religious mood: a nave, light through a rose window
                    Grad(g, C(0x101218), C(0x22242C), 0, 720);
                    using (var b = new SolidBrush(A(C(0xE8D8A8), 0.06f + 0.02f * (float)Math.Sin(t * 0.5))))
                        g.FillPolygon(b, new[] { new PointF(590, 150), new PointF(690, 150), new PointF(900, 720), new PointF(380, 720) });
                    for (int i = 0; i < 12; i++)
                    {
                        double ang = i * Math.PI / 6 + t * 0.03;
                        using (var b = new SolidBrush(A(i % 3 == 0 ? C(0x5B7FD0) : i % 3 == 1 ? C(0xC84B4B) : C(0xE8C268), 0.55f)))
                            g.FillEllipse(b, 640 + (float)Math.Cos(ang) * 46 - 16, 150 + (float)Math.Sin(ang) * 46 - 16, 32, 32);
                    }
                    using (var pen = new Pen(C(0x3A3A44), 6)) g.DrawEllipse(pen, 640 - 72, 150 - 72, 144, 144);
                    for (int i = 0; i < 5; i++)
                    {
                        float px = 80 + i * 140, qx = 1200 - i * 140, w = 46 - i * 6;
                        using (var b = new SolidBrush(C(0x0B0C10)))
                        {
                            g.FillRectangle(b, px, 90 + i * 30, w, 720);
                            g.FillRectangle(b, qx - w, 90 + i * 30, w, 720);
                        }
                    }
                    using (var pen = new Pen(C(0x0B0C10), 14))
                    {
                        g.DrawArc(pen, 80, -260, 1120, 700, 180, 180);
                        g.DrawArc(pen, 360, -60, 560, 420, 180, 180);
                    }
                    break;

                case 4: // apophthegms: a hailstorm, lightning now and then
                    Grad(g, C(0x1D2430), C(0x3A4352), 0, 720);
                    {
                        float flash = (float)Math.Max(0, Math.Sin(t * 0.9) * Math.Sin(t * 3.7) - 0.86) * 5f;
                        if (flash > 0) using (var b = new SolidBrush(A(Color.White, flash * 0.5f))) g.FillRectangle(b, 0, 0, 1280, 720);
                        using (var pen = new Pen(A(C(0xD8E2F0), 0.35f), 1.6f))
                            for (int i = 0; i < drops.Length; i++)
                            {
                                float yy = (drops[i].Y + t * (420 + i % 7 * 40)) % 760 - 20;
                                float xx = (drops[i].X - t * 120 - yy * 0.25f) % 1400; if (xx < -60) xx += 1400;
                                if (i % 5 == 0) using (var b = new SolidBrush(A(C(0xE8EEF6), 0.55f))) g.FillEllipse(b, xx, yy, 5, 5);
                                else g.DrawLine(pen, xx, yy, xx - 6, yy + 22);
                            }
                    }
                    Ridge(g, C(0x161B24), 640, 50, 4, 80);
                    break;

                case 5: // natural history of morals: the herd at dusk
                    Grad(g, C(0x6E7FA0), C(0xE3B27C), 0, 300);
                    Grad(g, C(0x55703C), C(0x2C3D22), 300, 720);
                    Ridge(g, C(0x4B6236), 310, 40, 5, 120);
                    for (int i = 0; i < sheep.Length; i++)
                    {
                        float s = 0.5f + (sheep[i].Y - 470) / 230f * 0.9f;
                        float sx = sheep[i].X + (float)Math.Sin(t * 0.2 + i) * 6, sy = sheep[i].Y - 150;
                        using (var b = new SolidBrush(C(0xE9E4D6))) g.FillEllipse(b, sx, sy, 46 * s, 28 * s);
                        using (var b = new SolidBrush(C(0x2E2A26)))
                        {
                            g.FillEllipse(b, sx + (i % 2 == 0 ? 38 : -10) * s, sy + 2 * s, 16 * s, 14 * s);
                            g.FillRectangle(b, sx + 10 * s, sy + 24 * s, 3 * s, 10 * s);
                            g.FillRectangle(b, sx + 32 * s, sy + 24 * s, 3 * s, 10 * s);
                        }
                    }
                    break;

                case 6: // we scholars: shelves of books
                    Grad(g, C(0x2B2016), C(0x17110B), 0, 720);
                    for (int shelf = 0; shelf < 5; shelf++)
                    {
                        float sy = 40 + shelf * 135;
                        var r = new Random(shelf * 31 + 6);
                        float x = 20;
                        while (x < 1260)
                        {
                            float w = 14 + r.Next(22), h = 80 + r.Next(36);
                            int[] cols = { 0x5A2E22, 0x2F4A3A, 0x3B3552, 0x6B5530, 0x4A2430, 0x2C3E50 };
                            using (var b = new SolidBrush(A(C(cols[r.Next(cols.Length)]), 0.85f))) g.FillRectangle(b, x, sy + 118 - h, w, h);
                            using (var pen = new Pen(A(C(0xC8A672), 0.25f), 1)) g.DrawLine(pen, x + 3, sy + 128 - h, x + w - 3, sy + 128 - h);
                            x += w + 2;
                        }
                        using (var b = new SolidBrush(C(0x3A2A1A))) g.FillRectangle(b, 0, sy + 118, 1280, 14);
                    }
                    using (var b = new SolidBrush(A(Color.Black, 0.45f))) g.FillRectangle(b, 0, 0, 1280, 720);
                    break;

                case 7: // our virtues: a labyrinth seen from above (Ariadne, 295)
                    Grad(g, C(0x1E1630), C(0x2E2244), 0, 720);
                    using (var pen = new Pen(A(C(0xB9A5E8), 0.16f), 10))
                        for (int i = 1; i < 9; i++)
                        {
                            float rr = i * 60;
                            float gap = (float)((i * 67 + t * 4) % 360);
                            g.DrawArc(pen, 640 - rr, 300 - rr, rr * 2, rr * 2, gap + 24, 312);
                        }
                    using (var b = new SolidBrush(A(C(0xF3D38B), 0.5f + 0.3f * (float)Math.Sin(t)))) g.FillEllipse(b, 634, 294, 12, 12);
                    break;

                case 8: // peoples and countries: rooftops and spires at dusk
                    Grad(g, C(0x2A3550), C(0xC98A6A), 0, 560);
                    Grad(g, C(0x1A1820), C(0x121016), 560, 720);
                    {
                        var r = new Random(8);
                        float x = -10;
                        while (x < 1290)
                        {
                            float w = 50 + r.Next(80), h = 90 + r.Next(170);
                            using (var b = new SolidBrush(C(0x1A1820)))
                            {
                                g.FillRectangle(b, x, 560 - h, w, h + 2);
                                if (r.Next(3) == 0) g.FillPolygon(b, new[] { new PointF(x, 560 - h), new PointF(x + w / 2, 560 - h - 30 - r.Next(70)), new PointF(x + w, 560 - h) });
                            }
                            for (int k = 0; k < 4; k++)
                                if (r.Next(3) == 0)
                                    using (var b = new SolidBrush(A(C(0xF3C878), 0.35f + 0.2f * (float)Math.Sin(t + x)))) g.FillRectangle(b, x + 10 + r.Next((int)w - 20), 560 - h + 20 + r.Next((int)h - 30), 7, 10);
                            x += w + 4;
                        }
                    }
                    break;

                case 9: // what is noble: peaks above the clouds before sunrise
                    Grad(g, C(0x1B2242), C(0xD99A84), 0, 520);
                    Ridge(g, C(0x8A8FB0), 380, 170, 9, 140);
                    Ridge(g, C(0x5E6488), 470, 120, 19, 90);
                    using (var b = new SolidBrush(A(Color.White, 0.55f)))
                        for (int i = 0; i < 9; i++) g.FillEllipse(b, (i * 170 + t * 6) % 1500 - 160, 520 + (i % 3) * 22, 320, 70);
                    Grad(g, A(C(0xE6E2EE), 0.9f), C(0xA9A6C2), 560, 720);
                    break;

                case 10: // from the heights: midday on the glacier
                    Grad(g, C(0x4F8FD8), C(0xBFE0FA), 0, 470);
                    using (var b = new SolidBrush(A(C(0xFFF6D8), 0.9f))) g.FillEllipse(b, 590, 40, 100, 100);
                    using (var b = new SolidBrush(A(C(0xFFF6D8), 0.18f))) g.FillEllipse(b, 520, -30, 240, 240);
                    Ridge(g, C(0xF2F6FA), 420, 200, 10, 160);
                    Ridge(g, C(0xD6E2EE), 520, 120, 21, 110);
                    Grad(g, C(0xEEF3F8), C(0xC9D6E4), 600, 720);
                    break;

                default: // the study: dark wood, a window with the moon
                    Grad(g, C(0x2A2019), C(0x16110D), 0, 720);
                    using (var b = new SolidBrush(C(0x0D1630))) g.FillRectangle(b, 520, 90, 300, 290);
                    Ridge(g, C(0x1A2340), 380, 60, 3, 50);
                    using (var b = new SolidBrush(A(C(0xF6F1D8), 0.95f))) g.FillEllipse(b, 700, 125, 56, 56);
                    using (var pen = new Pen(C(0x4A3828), 12)) { g.DrawRectangle(pen, 520, 90, 300, 290); g.DrawLine(pen, 670, 90, 670, 380); g.DrawLine(pen, 520, 235, 820, 235); }
                    using (var b = new SolidBrush(A(C(0xC9D6FF), 0.05f))) g.FillPolygon(b, new[] { new PointF(520, 380), new PointF(820, 380), new PointF(1000, 720), new PointF(300, 720) });
                    using (var b = new SolidBrush(C(0x3B2B1E))) g.FillRectangle(b, 0, 560, 1280, 160);
                    break;
            }
            if (white > 0) using (var b = new SolidBrush(A(Color.White, white))) g.FillRectangle(b, 0, 0, 1280, 720);
        }

        /// <summary>146: "when thou gazest long into an abyss, the abyss will also gaze into thee." open 0..1</summary>
        public static void DrawAbyss(Graphics g, float open, float t)
        {
            if (open <= 0.01f) return;
            using (var b = new SolidBrush(A(Color.Black, 0.55f * open))) g.FillRectangle(b, 0, 0, 1280, 720);
            float h = 150 * open;
            var r = new RectangleF(640 - 230, 250 - h / 2, 460, h);
            using (var b = new SolidBrush(A(C(0xD8D0C0), 0.85f * open))) g.FillEllipse(b, r);
            float look = (float)Math.Sin(t * 0.37) * 60;
            float ir = Math.Min(64, h / 2 - 2);
            if (ir > 2)
            {
                using (var b = new SolidBrush(A(C(0x3A2A20), open))) g.FillEllipse(b, 640 + look - ir, 250 - ir, ir * 2, ir * 2);
                using (var b = new SolidBrush(A(Color.Black, open))) g.FillEllipse(b, 640 + look - ir * 0.45f, 250 - ir * 0.45f, ir * 0.9f, ir * 0.9f);
            }
        }

        // ------------------------------------------------------------------ altitude

        /// <summary>Progress on the left: "6000 feet beyond man and time". frac 0..1 of aphorisms read.</summary>
        public static void DrawAltitude(Graphics g, float frac, float t, bool light)
        {
            Color ink = light ? C(0x4A5A70) : C(0xC8A672);
            float x = 44, top = 70, bottom = 450;
            using (var pen = new Pen(A(ink, 0.5f), 2)) g.DrawLine(pen, x, top, x, bottom);
            for (int i = 0; i <= 6; i++)
            {
                float y = bottom - (bottom - top) * i / 6f;
                using (var pen = new Pen(A(ink, 0.5f), 2)) g.DrawLine(pen, x - 6, y, x + 6, y);
            }
            float my = bottom - (bottom - top) * Math.Min(1, frac);
            using (var p = new GraphicsPath())
            {
                p.AddPolygon(new[] { new PointF(x - 11, my + 8), new PointF(x, my - 10), new PointF(x + 11, my + 8) });
                using (var b = new SolidBrush(A(light ? C(0x2E3A4A) : C(0xF3D38B), 0.8f + 0.2f * (float)Math.Sin(t * 2)))) g.FillPath(b, p);
            }
        }
    }
}
