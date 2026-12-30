using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Bubliklyuk
{
    internal sealed partial class AttackForm
    {
        private readonly ChoiceTile[] choiceButtons = new ChoiceTile[4];
        private ActionButton help;
        private ChoiceRound choiceRound;
        private int previousChoiceIndex = -1;
        private long replaceChoiceAt = -1;
        private int pauseLevel;
        private int lastPauseLine = -1;
        private long lastCountdown = -1;
        private long typedAvailableAt;
        private bool IsChoice { get { return exercise != null && exercise.Choice != null; } }

        private void CreateChoiceControls()
        {
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                ChoiceTile tile = new ChoiceTile();
                tile.TabIndex = i;
                tile.Visible = false;
                tile.Click += delegate { Choose(index); };
                choiceButtons[i] = tile;
                Controls.Add(tile);
            }
            help = new ActionButton { Text = "Помоги", TabIndex = 5, AccessibleName = "Подсказка без штрафа" };
            help.Click += delegate {
                if (stage != Stage.Asking || replaceChoiceAt >= 0) return;
                resultText = IsSafe ? "Начни с цифры " + exercise.Answer[0] + ". Середина — второе окошко." : IsChoice ? exercise.Choice.Hint : exercise.Kind == "spelling" ?
                    "Прочитай все три слова. Напечатай одно без ошибки." :
                    "Начни со слога «" + exercise.Answer.Substring(0, Math.Min(2, exercise.Answer.Length)) + "». Напиши слово слитно.";
                wrongAnswer = false;
                SetPhrase("Давай подумаем вместе");
                Invalidate();
            };
            Controls.Add(help);
        }
        private void SetUpChoice()
        {
            replaceChoiceAt = -1;
            lastCountdown = -1;
            choiceRound = IsChoice ? new ChoiceRound(exercise.Choice, random, previousChoiceIndex, clock.ElapsedMilliseconds) : null;
            if (choiceRound != null) previousChoiceIndex = choiceRound.CorrectIndex;
            answer.Visible = submit.Visible = !IsChoice;
            AcceptButton = IsChoice ? null : submit;
            for (int i = 0; i < 4; i++)
            {
                ChoiceTile tile = choiceButtons[i];
                tile.Visible = IsChoice;
                tile.Enabled = !IsChoice;
                if (IsChoice)
                {
                    tile.Token = choiceRound.Options[i];
                    tile.Picture = ChoiceArt.IsPicture(tile.Token) ? GetImage("pic_" + tile.Token + ".png") : null;
                    tile.AccessibleName = ChoiceArt.Label(tile.Token);
                    tile.Invalidate();
                }
            }
            help.Enabled = true;
            LayoutChoiceControls();
        }
        private void LayoutChoiceControls()
        {
            if (help == null) return;
            help.Font = buttonFont;
            help.Bounds = Rectangle.Round(R(1556, 884, 220, 50));
            bool sequence = IsChoice && exercise.Choice.Sequence.Length > 0;
            for (int i = 0; i < 4; i++)
                choiceButtons[i].Bounds = Rectangle.Round(R(755 + i * 261, sequence ? 518 : 506, 249, 216));
        }
        private void Choose(int index)
        {
            if (stopping || stage != Stage.Asking || !IsChoice || choiceRound == null || replaceChoiceAt >= 0 ||
                index < 0 || index >= choiceButtons.Length || !choiceButtons[index].Enabled) return;
            try
            {
                ChoiceResult result = choiceRound.Answer(index, clock.ElapsedMilliseconds);
                if (result == ChoiceResult.Ignored) return;
                if (result == ChoiceResult.Correct)
                {
                    SubmitAnswer(exercise.Answer);
                    foreach (ChoiceTile button in choiceButtons) button.Enabled = false;
                    help.Enabled = false;
                }
                else
                {
                    correctStreak = 0;
                    angryStarted = clock.ElapsedMilliseconds;
                    virusImage = "virus_think.png";
                    wrongAnswer = true;
                    cardShakeStarted = animationLevel == 0 ? -1 : clock.ElapsedMilliseconds;
                    SetPhrase("Давай посмотрим внимательно");
                    resultText = "Прочитай ещё раз. Можно нажать «Помоги».";
                    if (result == ChoiceResult.Replace)
                    {
                        BeginReadingPause(clock.ElapsedMilliseconds);
                    }
                    Invalidate();
                }
            }
            catch (Exception ex) { Diag.Log("AttackForm.Choose", ex); Fail(ex); }
        }
        private void BeginReadingPause(long now)
        {
            int minutes = 1 << pauseLevel;
            pauseLevel = Math.Min(2, pauseLevel + 1);
            replaceChoiceAt = now + minutes * 60000L;
            lastCountdown = -1;
            foreach (ChoiceTile button in choiceButtons) button.Enabled = button.Visible = false;
            help.Enabled = help.Visible = false;
            resultText = "";
            SetPhrase("Даня, не спеши. Читай!");
            if (!attackShown || !dictationPlaybackEnabled) return;
            int line = lastPauseLine < 0 ? random.Next(4) : (lastPauseLine + 1 + random.Next(3)) % 4;
            lastPauseLine = line;
            SayOnce("bubli-pause-" + (line + 1) + ".wav");
        }

        private void TickChoices(long now)
        {
            if (stopping || stage != Stage.Asking || choiceRound == null) return;
            if (replaceChoiceAt >= 0 && now >= replaceChoiceAt)
            {
                // Replacement keeps both progress and the scheduled task mix.
                NewExercise(generator.NextChoice(exercise.Choice.Kind));
                SetPhrase("Новая карточка. Не спеши!");
                return;
            }
            long left = replaceChoiceAt >= 0 ? replaceChoiceAt - now : choiceRound.Remaining(now);
            if (replaceChoiceAt < 0 && choiceButtons[0].Enabled != (left == 0))
                foreach (ChoiceTile tile in choiceButtons) tile.Enabled = left == 0;
            long seconds = (left + 999) / 1000;
            if (lastCountdown != seconds)
            {
                lastCountdown = seconds;
                Invalidate(Rectangle.Ceiling(R(690, 280, 1160, 660)));
            }
        }

        private void DrawChoiceQuestion(Graphics g)
        {
            long now = clock.ElapsedMilliseconds;
            if (replaceChoiceAt >= 0)
            {
                long seconds = (Math.Max(0, replaceChoiceAt - now) + 999) / 1000;
                DrawText(g, "Пауза после двух ошибок", 44, FontStyle.Bold, Ink, R(745, 334, 1050, 84), true);
                DrawText(g, String.Format("{0}:{1:00}", seconds / 60, seconds % 60), 142, FontStyle.Bold,
                    Color.FromArgb(106, 52, 164), R(746, 428, 1050, 210), true);
                DrawText(g, "Потом появится новая карточка.", 38, FontStyle.Regular, Ink, R(746, 664, 1050, 94), true);
                DrawText(g, "Твои верные ответы сохранены", 30, FontStyle.Bold, Color.FromArgb(24,103,86), R(746, 775, 1050, 82), true);
                return;
            }
            DrawText(g, exercise.Choice.Prompt, 39, FontStyle.Bold, Ink, R(744, 288, 1054, 204), true);
            if (stage == Stage.Asking && choiceRound.Errors == 0 && choiceRound.Remaining(now) > 0)
                DrawText(g, "Сначала прочитай  ·  " + (choiceRound.Remaining(now) + 999) / 1000 + " с",
                    32, FontStyle.Bold, Color.FromArgb(106,52,164), R(746, 722, 1050, 65), true);
            string[] sequence = exercise.Choice.Sequence;
            if (sequence.Length > 0)
            {
                float width = Math.Min(140, 1000f / sequence.Length);
                float left = 1271 - sequence.Length * width / 2;
                for (int i = 0; i < sequence.Length; i++)
                    ChoiceArt.DrawSymbol(g, sequence[i], R(left + i * width, 410, width, 92));
            }
        }
    }

    internal sealed class ChoiceTile : Button
    {
        internal string Token = "?";
        internal Image Picture;
        internal ChoiceTile()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.FromArgb(255, 248, 232);
            Cursor = Cursors.Hand;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(BackColor);
            RectangleF box = new RectangleF(2, 2, Math.Max(1, Width - 5), Math.Max(1, Height - 5));
            using (GraphicsPath path = AttackForm.Rounded(box, 14))
            using (SolidBrush fill = new SolidBrush(Enabled ? Color.White : Color.FromArgb(230, 232, 229)))
            using (Pen border = new Pen(Focused ? Color.FromArgb(65, 170, 150) : Color.FromArgb(115, 100, 148), Focused ? 4 : 2))
            { g.FillPath(fill, path); g.DrawPath(border, path); }
            RectangleF art = new RectangleF(10, 10, Math.Max(1, Width - 20), Math.Max(1, Height - 54));
            if (Picture != null)
            {
                float ratio = Math.Min(art.Width / Picture.Width, art.Height / Picture.Height);
                g.DrawImage(Picture, art.X + (art.Width - Picture.Width * ratio) / 2,
                    art.Y + (art.Height - Picture.Height * ratio) / 2, Picture.Width * ratio, Picture.Height * ratio);
            }
            else if (Token.Length > 0 && Token[0] >= 'А')
            {
                string text = Token.Replace('\u00a0', '\n').Replace(' ', '\n');
                using (StringFormat fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                using (SolidBrush ink = new SolidBrush(Color.FromArgb(48, 32, 90)))
                {
                    float size = Width * .19f;
                    using (Font probe = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel))
                        size *= Math.Min(1, (Width - 14) / g.MeasureString(text, probe).Width);
                    using (Font face = new Font("Segoe UI", Math.Max(12, size), FontStyle.Bold, GraphicsUnit.Pixel))
                        g.DrawString(text, face, ink, box, fmt);
                }
                return;
            }
            else ChoiceArt.DrawSymbol(g, Token, art);
            string label = ChoiceArt.IsPicture(Token) ? ChoiceArt.Label(Token) : "";
            using (Font font = new Font("Segoe UI", Math.Max(17, Math.Min(30, Width / 7f)), FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush brush = new SolidBrush(Color.FromArgb(32, 36, 58)))
            using (StringFormat format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(label, font, brush, new RectangleF(4, Height - 44, Width - 8, 38), format);
        }
    }
}
