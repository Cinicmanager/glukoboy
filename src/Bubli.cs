using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Bubliklyuk
{
    internal sealed partial class AttackForm
    {
        private static readonly Color Rose = Color.FromArgb(245, 50, 154);
        private void LoadBubli()
        {
            // The four poses share one transparent atlas with hand-aligned cells.
            using (Bitmap atlas = LoadImage("bubli.png") as Bitmap)
            {
                if (atlas == null) return;
                images["attack.png"] = atlas.Clone(new Rectangle(0, 0, 620, 620), PixelFormat.Format32bppPArgb);
                images["virus_think.png"] = atlas.Clone(new Rectangle(625, 0, 560, 620), PixelFormat.Format32bppPArgb);
                images["hit.png"] = atlas.Clone(new Rectangle(0, 620, 620, 626), PixelFormat.Format32bppPArgb);
                images["virus_laugh.png"] = atlas.Clone(new Rectangle(625, 620, 623, 626), PixelFormat.Format32bppPArgb);
            }
        }

        // Orbiting sparks turn into flying letters as the shield takes a hit.
        private void DrawSpell(Graphics g, long now)
        {
            if (animationLevel == 0 || stage == Stage.Defeated) return;
            float age = Unit((now - appearanceStarted) / 1350f);
            float hit = stage == Stage.Hit ? Unit((now - stageStarted - 300) / 480f) : 0;
            float power = Unit((float)Math.Sin(age * Math.PI) + (float)Math.Sin(hit * Math.PI));
            if (power < .01f && replaceChoiceAt >= 0) return;
            GraphicsState saved = g.Save();
            g.SetClip(R(10, 178, 650, 602), CombineMode.Intersect);
            try
            {
                for (int i = 0; i < 10; i++)
                {
                    double theta = Math.PI * 2 * i / 10 + now * .00031 + age * 1.8 + hit * .65;
                    float radius = 261 + 39 * power + (float)Math.Sin(now * .002 + i) * 9;
                    float x = 344 + (float)Math.Cos(theta) * radius;
                    float y = 476 + (float)Math.Sin(theta) * radius;
                    Color color = i % 3 == 0 ? Yellow : i % 3 == 1 ? Mint : Rose;
                    if (power > .1f && i % 2 == 0)
                    {
                        DrawText(g, "БУКВЫ"[i / 2].ToString(), 38, FontStyle.Bold,
                            Color.FromArgb((int)(220 * power), color), R(x - 30, y - 30, 60, 60), true);
                    }
                    else
                    {
                        float r = 5 + power * 8 + 2 * (float)Math.Sin(i + now * .004);
                        using (SolidBrush brush = new SolidBrush(Color.FromArgb((int)(105 + 138 * power), color)))
                            g.FillRectangle(brush, R(x - r/2, y - r/2, r, r));
                    }
                }
            }
            finally { g.Restore(saved); }
        }

        private void DrawReadingWords(Graphics g, Color ink)
        {
            string[] parts = exercise.Text.Split(' ');
            bool spelling = exercise.Kind == "spelling";
            DrawText(g, exercise.Instruction, 42, FontStyle.Bold, ink, R(752, 297, 1038, 74), true);
            for (int i = 0; i < parts.Length; i++)
            {
                float width = spelling ? 338 : 218;
                float center = 1271 + (i - (parts.Length - 1) / 2f) * width;
                Color tone = spelling ? Ink : i == 0 ? Color.FromArgb(98,49,163) :
                    i == 1 ? Color.FromArgb(15,107,99) : Color.FromArgb(165,36,96);
                DrawText(g, parts[i], spelling ? 53 : 76, FontStyle.Bold, Color.FromArgb(ink.A, tone),
                    R(center - width/2, 384, width, 107), true);
                using (SolidBrush line = new SolidBrush(Color.FromArgb(ink.A / 3, tone)))
                    g.FillRectangle(line, R(center - width * .39f, 495, width * .78f, 5));
            }
        }
    }
}
