using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Bubliklyuk
{
    internal sealed partial class AttackForm
    {
        // A homemade suit: a CRT cockpit, two mice, a keyboard and PC tower boots.
        // Each pair shares its geometry, but the left and right halves break separately.
        private enum RobotPart { Antenna, Mouse, Arm, Speaker, Boot, Keyboard, Monitor }
        private static readonly Color RobotLine = Color.FromArgb(21, 14, 46);
        private static readonly Color RobotShell = Color.FromArgb(99, 83, 171);
        private static readonly Color RobotMetal = Color.FromArgb(199, 215, 255);
        private static readonly Color RobotOrange = Color.FromArgb(255, 119, 49);

        private void DrawBoss(Graphics g, RectangleF box, float opacity, float whiteFlash, bool glitch, long now)
        {
            // The form already applies impact recoil, entrance and rotation. Keep
            // the ejected parts inside its bounded character square, even at 4:3.
            GraphicsState saved = g.Save();
            try
            {
                g.SetClip(box, CombineMode.Intersect);
                g.TranslateTransform(box.X + box.Width / 2, box.Y + box.Height / 2);
                g.ScaleTransform(box.Width / 520, box.Height / 520);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float hit = stage == Stage.Hit ? Unit((now - stageStarted - 320) / 450f) : 1;
                if (animationLevel == 0) hit = hit > 0 ? 1 : 0;
                float bob = animationLevel == 0 ? 0 : (float)Math.Sin(now * .0035);
                using (Pen outline = new Pen(RobotLine, 6))
                {
                    outline.LineJoin = LineJoin.Round;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int n = side < 0 ? 0 : 1;
                        DrawRobotPart(g, outline, RobotPart.Boot, side, 8+n, 79, 190, hit, bob);
                        DrawRobotPart(g, outline, RobotPart.Antenna, side, n, 91, -183, hit, bob);
                        DrawRobotPart(g, outline, RobotPart.Arm, side, 4+n, 196, -6, hit, bob);
                        DrawRobotPart(g, outline, RobotPart.Speaker, side, 6+n, 168, -76, hit, bob);
                        DrawRobotPart(g, outline, RobotPart.Mouse, side, 2+n, 207, 63, hit, bob);
                    }
                    DrawRobotPart(g, outline, RobotPart.Monitor, 1, 11, 0, -26, hit, bob);
                    DrawRobotPart(g, outline, RobotPart.Keyboard, 1, 10, 0, 144, hit, bob);
                }
                // The pilot pops free of the empty shell on the final hit.
                float emerge = completed >= taskCount ? hit : 0;
                float half = 123 + 123 * emerge;
                float center = -30 * (1 - emerge);
                DrawCharacter(g, new RectangleF(-half, center - half, 2 * half, 2 * half),
                    opacity, whiteFlash, glitch, now);
            }
            finally { g.Restore(saved); }
        }

        private void DrawRobotPart(Graphics g, Pen pen, RobotPart part, int side, int order,
            float x, float y, float impact, float bob)
        {
            // Distribute twelve parts across the actual 8-12 rounds. The CRT
            // always survives until the final round, including shorter attacks.
            int breaksAt = 1 + order * taskCount / 12;
            if (completed > breaksAt || (completed == breaksAt && impact >= 1)) return;
            float t = completed == breaksAt ? impact : 0;
            GraphicsState saved = g.Save();
            try
            {
                g.ScaleTransform(side, 1);
                if (part == RobotPart.Mouse) y += 6 * bob * side;
                float outward = part == RobotPart.Monitor ? 0 : part == RobotPart.Keyboard ? -105 : 100;
                g.TranslateTransform(x + outward * t, y + 320 * t * t - 86 * t);
                if (t > 0)
                {
                    g.RotateTransform(t * (part == RobotPart.Monitor ? 50 : 155));
                    float shrink = 1 - t * t;
                    g.ScaleTransform(shrink, shrink);
                }
                switch (part)
                {
                    case RobotPart.Antenna:
                        g.RotateTransform(20 + 4 * bob);
                        RobotPanel(g, pen, RobotMetal, -7, -39, 14, 101, 6);
                        RobotPanel(g, pen, RobotOrange, -18, -57, 36, 36, 18);
                        g.FillEllipse(Brushes.White, -11, -51, 10, 10);
                        break;
                    case RobotPart.Arm:
                        RobotPanel(g, pen, RobotShell, -30, -85, 48, 145, 22);
                        for (int i = 0; i < 3; i++)
                            RobotPanel(g, pen, RobotMetal, -30, -54 + i * 27, 55, 22, 10);
                        break;
                    case RobotPart.Speaker:
                        RobotPanel(g, pen, RobotOrange, -34, -55, 68, 110, 21);
                        RobotPanel(g, pen, RobotLine, -20, -35, 40, 70, 18);
                        RobotPanel(g, null, Yellow, -12, -24, 24, 10, 5);
                        RobotPanel(g, null, Yellow, -12, -5, 24, 10, 5);
                        RobotPanel(g, null, Yellow, -12, 14, 24, 10, 5);
                        break;
                    case RobotPart.Mouse:
                        g.RotateTransform(-12 + 5 * bob);
                        RobotPanel(g, pen, RobotOrange, -38, -57, 76, 116, 37);
                        RobotPanel(g, pen, Yellow, -38, -57, 70, 104, 35);
                        g.DrawLine(pen, -36, -10, 30, -10);
                        g.DrawLine(pen, -3, -55, -3, -11);
                        RobotPanel(g, pen, Mint, -12, -40, 18, 30, 8);
                        RobotPanel(g, null, Cream, -27, 1, 9, 20, 4);
                        break;
                    case RobotPart.Boot:
                        RobotPanel(g, pen, RobotShell, -42, -94, 84, 125, 14);
                        RobotPanel(g, pen, RobotMetal, -46, -29, 98, 56, 12);
                        RobotPanel(g, null, RobotLine, -33, -14, 43, 9, 4);
                        RobotPanel(g, null, RobotLine, -33, 1, 43, 9, 4);
                        RobotPanel(g, pen, Lime, 19, -13, 21, 21, 11);
                        RobotPanel(g, pen, RobotOrange, -55, 21, 135, 38, 13);
                        RobotPanel(g, null, Yellow, -46, 26, 116, 12, 6);
                        break;
                    case RobotPart.Keyboard:
                        RobotPanel(g, pen, RobotShell, -140, -41, 280, 76, 16);
                        RobotPanel(g, pen, Navy, -140, -45, 280, 70, 16);
                        for (int row = 0; row < 2; row++)
                            for (int i = 0; i < 10; i++)
                            {
                                if (row == 1 && i >= 3 && i <= 6) continue;
                                Color key = i == 9 ? Yellow : row == 0 ? Cream : RobotMetal;
                                RobotPanel(g, null, key, -124 + 25 * i, -33 + 25 * row, 20, 18, 4);
                            }
                        RobotPanel(g, null, Mint, -49, -8, 95, 18, 5);
                        break;
                    case RobotPart.Monitor:
                        RobotPanel(g, pen, RobotShell, -156, -149, 312, 304, 40);
                        RobotPanel(g, pen, RobotMetal, -156, -149, 312, 289, 40);
                        RobotPanel(g, null, Cream, -122, -142, 194, 8, 4);
                        RobotPanel(g, pen, Mint, -140, -131, 280, 259, 31);
                        RobotPanel(g, null, Navy, -132, -123, 264, 243, 25);
                        using (Pen scan = new Pen(Color.FromArgb(28, Mint), 3))
                            for (int j = -106; j <= 108; j += 15)
                                g.DrawLine(scan, -119, j, 119, j);
                        break;
                }
            }
            finally { g.Restore(saved); }
        }

        private static void RobotPanel(Graphics g, Pen outline, Color color,
            float x, float y, float w, float h, float radius)
        {
            using (GraphicsPath path = Rounded(new RectangleF(x, y, w, h), radius))
            using (SolidBrush fill = new SolidBrush(color))
            {
                g.FillPath(fill, path);
                if (outline != null) g.DrawPath(outline, path);
            }
        }
    }
}
