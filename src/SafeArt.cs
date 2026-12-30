using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Bubliklyuk
{
    internal sealed partial class AttackForm
    {
        private void DrawSafe(Graphics g, long now, Color ink)
        {
            DrawText(g, exercise.Instruction, 43, FontStyle.Bold, ink, R(755, 281, 1032, 65), true);
            string[] clues = exercise.Text.Split(new char[] { '.', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (clues.Length == 3)
            {
                for (int i = 0; i < 3; i++)
                    DrawText(g, clues[i].Trim() + ".", 41, FontStyle.Bold, ink,
                        R(799, 347 + i * 58, 516, 58), false);
            }
            else DrawParagraph(g, exercise.Text, Math.Max(18, 38 * scale), ink, R(794, 348, 520, 177));

            // Keep the large combination readout in the same order as the input field.
            bool open = stage == Stage.Hit;
            string code = open ? exercise.Answer : answer.Text;
            Color steel = Color.FromArgb(95, 116, 164);
            Color trim = open ? Mint : Color.FromArgb(162, 191, 235);
            SafePanel(g, 1326, 355, 422, 174, 28, Navy);
            SafePanel(g, 1326, 347, 422, 173, 28, trim);
            SafePanel(g, 1341, 362, 392, 143, 17, steel);
            SafePanel(g, 1341, 367, 392, 138, 17, Color.FromArgb(62, 76, 118));
            for (int i = 0; i < 2; i++)
            {
                float y = 376 + i * 79;
                SafePanel(g, 1319, y, 29, 38, 6, Yellow);
                SafePanel(g, 1324, y + 6, 19, 6, 3, Cream);
            }

            SafePanel(g, 1363, 384, 218, 104, 13, Navy);
            for (int i = 0; i < 3; i++)
            {
                float x = 1373 + i * 68;
                bool filled = i < code.Length && code[i] >= '0' && code[i] <= '9';
                SafePanel(g, x, 395, 62, 82, 9, open ? Mint : filled ? Cream : steel);
                if (filled)
                    DrawText(g, code[i].ToString(), 52, FontStyle.Bold, Ink, R(x, 392, 62, 82), true);
                else SafePanel(g, x + 17, 449, 28, 6, 3, code.Length == i ? Yellow : Cream);
            }

            // The spindle turns only on a correct submission, giving no per-digit hints.
            float turn = open ? (animationLevel == 0 ? 1 : Unit((now - stageStarted) / 400f)) : 0;
            RectangleF ring = R(1595, 379, 114, 114);
            using (SolidBrush black = new SolidBrush(Navy))
            using (SolidBrush rim = new SolidBrush(open ? Lime : trim))
            using (Pen handle = new Pen(Yellow, 14 * scale))
            {
                g.FillEllipse(black, ring);
                g.FillEllipse(rim, R(1600, 384, 104, 104));
                g.FillEllipse(black, R(1607, 391, 90, 90));
                PointF center = R(1652, 436, 0, 0).Location;
                handle.EndCap = LineCap.Round;
                for (int i = 0; i < 3; i++)
                {
                    double angle = (i * 120 - 90 + 90 * turn * (2 - turn)) * Math.PI / 180;
                    g.DrawLine(handle, center, new PointF(center.X + 32 * scale * (float)Math.Cos(angle),
                        center.Y + 32 * scale * (float)Math.Sin(angle)));
                }
                g.FillEllipse(black, R(1634, 418, 36, 36));
                g.FillEllipse(rim, R(1640, 424, 24, 24));
            }
        }

        private void SafePanel(Graphics g, float x, float y, float width, float height, float radius, Color fill)
        {
            using (GraphicsPath path = Rounded(R(x, y, width, height), radius * scale))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen outline = new Pen(Ink, 4 * scale))
            {
                g.FillPath(brush, path);
                if (height > 10) g.DrawPath(outline, path);
            }
        }
    }
}
