using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace Bubliklyuk
{
    internal static class Regression
    {
        private static int checks;
        private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Check(bool value, string message) { checks++; if (!value) throw new Exception(message); }
        private static object Get(object obj, string name) { return obj.GetType().GetField(name, Flags).GetValue(obj); }
        private static void Set(object obj, string name, object value) { obj.GetType().GetField(name, Flags).SetValue(obj, value); }
        private static object Call(object obj, string name, params object[] args) { return obj.GetType().GetMethod(name, Flags).Invoke(obj, args); }
        [STAThread]
        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                ArchivedBankChecks(); ChoiceChecks(); NightChecks(); NightStartupChecks.Run(Check); SettingsChecks();
                NightVisibilityChecks.Run(Check);
                GameShortcutChecks.Run(Check);
                ControlKeyTraceChecks.Run(Check);
                AttackVisibilityChecks.Run(Check);
                DayCycleChecks.Run(Check);
                LearningChecks.Run(Check, args[1]);
                ReadingBank bank = ReadingBank.Load();
                Check(bank.Warning.Length == 0, "Reading bank: " + bank.Warning);
                Q2ReadingChecks.Run(Check, bank);
                DictationChecks.Run(Check);
                ReadingPauseChecks.Run(Check);
                DictationHistoryChecks.Run(Check);
                ReadingHistoryChecks.Run(Check);
                MissionChecks(args[0]);
                StartupHelperChecks.Run(Check, args[0]);
                OutputRouteChecks.Run(Check);
                AudioChecks.Run(Check);
                AttackAudioLifecycleChecks.Run(Check);
                NightAudioLifecycleChecks.Run(Check);
                AudioChecks.RunNativeReadOnly(Check);
                AttackLengthChecks(bank);
                MixChecks(); RenderChecks(bank, args[0]);
                Console.WriteLine("PASS: " + checks + " assertions; renders: " + args[0]); return 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        }
        private static void ArchivedBankChecks()
        {
            Check(ChoiceBank.All.Count == 60, "Exactly 60 archived picture and pattern cards");
            foreach (string kind in new string[] { "odd", "describe", "pattern" })
                Check(ChoiceBank.All.FindAll(delegate(ChoiceQuestion c) { return c.Kind == kind; }).Count == (kind == "odd" ? 30 : 15), "Card distribution");
            HashSet<string> ids = new HashSet<string>(), signatures = new HashSet<string>();
            foreach (ChoiceQuestion card in ChoiceBank.All)
            {
                Check(ids.Add(card.Id), "Unique ID");
                Check(card.Options.Length == 4 && new HashSet<string>(card.Options).Count == 4, "Four distinct choices");
                Check(Array.IndexOf(card.Options, card.Correct) >= 0, "Answer exists");
                string[] sorted = (string[])card.Options.Clone(); Array.Sort(sorted);
                Check(signatures.Add(card.Prompt + String.Join(" ", sorted) + String.Join(" ", card.Sequence)), "Duplicate card " + card.Id);
                foreach (string token in card.Options) if (ChoiceArt.IsPicture(token))
                    Check(Assembly.GetExecutingAssembly().GetManifestResourceInfo("pic_" + token + ".png") != null, "Missing image " + token);
            }
        }
        private static void ChoiceChecks()
        {
            Random random = new Random(24);
            foreach (ChoiceQuestion card in ReadingPractice.Choices) for (int old = 0; old < 4; old++)
            {
                ChoiceRound round = new ChoiceRound(card, random, old, 0);
                Check(round.CorrectIndex != old, "Replacement changes position");
                int wrong = (round.CorrectIndex + 1) % 4;
                Check(round.Answer(wrong, 100) == ChoiceResult.Ignored, "No click-through");
                Check(round.Answer(round.CorrectIndex, 2999) == ChoiceResult.Ignored && round.Errors == 0,
                    "No scoring or errors before the full three-second reading delay");
                Check(round.Answer(wrong, 3000) == ChoiceResult.Wrong, "First error retains card");
                Check(round.Answer(wrong, 3799) == ChoiceResult.Ignored && round.Errors == 1, "Double click ignored");
                Check(round.Answer(wrong, 3800) == ChoiceResult.Replace, "Second error replaces");
                Check(round.Answer(round.CorrectIndex, 5000) == ChoiceResult.Ignored, "Exhausted card cannot score");
                ChoiceRound success = new ChoiceRound(card, random, -1, 0);
                Check(success.Answer(success.CorrectIndex, 3000) == ChoiceResult.Correct, "Correct choice accepted");
                Check(success.Answer(success.CorrectIndex, 4000) == ChoiceResult.Ignored, "No duplicate scoring");
            }
            foreach (string kind in new string[] { "odd", "describe", "pattern" })
            {
                ChoiceDeck deck = new ChoiceDeck(new Random(5)); Queue<string> recent = new Queue<string>();
                for (int i = 0; i < 300; i++)
                {
                    string id = deck.Next(kind).Id; Check(!recent.Contains(id), "Recent repeat " + id);
                    recent.Enqueue(id); if (recent.Count > 12) recent.Dequeue();
                }
            }
            Exercise typed = new Exercise("reading", "", "", "ёж|ежа", false, "");
            Check(!typed.Matches("кот") && !typed.Matches("пёс") && typed.Matches(" ЁЖ "), "Typed retry and ё/е");
        }
        private static void NightChecks()
        {
            DateTime date = new DateTime(2026, 11, 16, 21, 0, 0), start, end;
            foreach (bool testMode in new bool[] { false, true })
            {
                Settings settings = new Settings { TestMode = testMode };
                Check(!NightSchedule.PauseAttacks(settings, date.AddMinutes(-15).AddTicks(-1)), "Attack pause starts exactly at 20:45");
                foreach (double minutes in new double[] { -15, -10, -5, -1 })
                    Check(NightSchedule.PauseAttacks(settings, date.AddMinutes(minutes)), "No attacks in the last 15 minutes, including TestMode");
                Check(NightSchedule.PauseAttacks(settings, date.AddTicks(-1)), "Pause includes the last instant before 21:00");
                Check(NightSchedule.PauseAttacks(settings, date), "Attack pause continues at 21:00");
                Check(NightSchedule.Current(settings, date, out start, out end), "Night still starts at 21:00");
                Check(!NightSchedule.PauseAttacks(settings, date.AddHours(10)), "No stale pause in the morning");
                settings.NightFrom = new TimeSpan(22, 30, 0);
                DateTime custom = date.Date.Add(settings.NightFrom);
                Check(!NightSchedule.PauseAttacks(settings, custom.AddMinutes(-15).AddTicks(-1)), "Custom pause lower boundary");
                Check(NightSchedule.PauseAttacks(settings, custom.AddMinutes(-15)), "Custom night pauses at 22:15");
                Check(!NightSchedule.PauseAttacks(settings, date.AddMinutes(-10)), "Pause follows configured NightFrom");
                settings.NightFrom = new TimeSpan(0, 5, 0);
                custom = date.Date.AddDays(1).Add(settings.NightFrom);
                Check(!NightSchedule.PauseAttacks(settings, custom.AddMinutes(-15).AddTicks(-1)), "Midnight pause lower boundary");
                Check(NightSchedule.PauseAttacks(settings, custom.AddMinutes(-15)), "00:05 night pauses at 23:50");
                Check(NightSchedule.PauseAttacks(settings, custom.Date), "Pause survives midnight");
                Check(NightSchedule.PauseAttacks(settings, custom), "Midnight pause continues at night start");
            }
            Check(TimeWindow.Current(TimeSpan.FromHours(21), TimeSpan.FromHours(7), date, out start, out end), "21:00 enters night");
            string story = NightStories.Select(NightStories.DefaultModes, start).Id;
            Check(TimeWindow.Current(TimeSpan.FromHours(21), TimeSpan.FromHours(7), date.AddHours(6), out start, out end), "Night crosses midnight");
            Check(story == NightStories.Select(NightStories.DefaultModes, start).Id, "Same story after midnight/restart");
            Check(!TimeWindow.Current(TimeSpan.FromHours(21), TimeSpan.FromHours(7), date.AddHours(10), out start, out end), "07:00 exits night");
            for (int i = 0; i < 366; i++)
            {
                Check(NightStories.Select(NightStories.DefaultModes, date.AddDays(i)).Id != NightStories.Select(NightStories.DefaultModes, date.AddDays(i+1)).Id, "No consecutive repeats");
                Check(NightStories.Select("overheat", date.AddDays(i)).Id == "overheat", "Overheat-only mode");
            }
            Check(NightStories.Normalize("repair,REPAIR,invalid,update") == "repair,update", "Normalize modes");
            Check(NightStories.Normalize("invalid") == NightStories.DefaultModes, "Fallback modes");
        }
        private static void SettingsChecks()
        {
            string path = Settings.FilePath("settings.ini");
            File.WriteAllText(path, "Grade=1\nLevel=2\nAutoUpdate=1\n", Encoding.UTF8);
            Settings old = Settings.Load();
            Check(old.Level == 2 && old.NightModes == NightStories.DefaultModes && old.AnimationLevel == 1, "Legacy INI defaults");
            File.WriteAllText(path, "NightModes=overheat\nAnimationLevel=0\n", Encoding.UTF8);
            Check(Settings.Load().NightModes == "overheat" && Settings.Load().AnimationLevel == 0, "New settings");
            File.WriteAllText(path, "AnimationLevel=9\n", Encoding.UTF8);
            Check(Settings.Load().AnimationLevel == 1, "Invalid animation fallback");
        }
        private static void MixChecks()
        {
            var answers = new HashSet<string>();
            foreach (var word in DictationBank.All) Check(answers.Add(Exercise.Normalize(word.Text)), "Unique dictation");
            foreach (var row in ReadingPractice.Assemble) Check(answers.Add(Exercise.Normalize(row.Replace(" ", ""))), "Duplicate assembly " + row);
            foreach (var row in ReadingPractice.Spelling) Check(answers.Add(Exercise.Normalize(row.Split(' ')[0])), "Duplicate spelling " + row);
            foreach (var card in ReadingPractice.Choices) Check(answers.Add(Exercise.Normalize(card.Correct)), "Duplicate answer " + card.Correct);
            HashSet<string> ids = new HashSet<string>();
            foreach (ChoiceQuestion card in ReadingPractice.Choices)
            {
                Check(ids.Add(card.Id) && card.Prompt.Trim().Length > 0, "Unique reading prompt ID " + card.Id);
                Check(card.Options.Length == 4 && card.Sequence.Length == 0, "Four reading options without patterns");
                HashSet<string> options = new HashSet<string>();
                foreach (string option in card.Options)
                {
                    string value = AnswerRules.Normalize(option);
                    Check(value.Length > 0 && options.Add(value), "Four distinct non-empty options for " + card.Id);
                    Check(!ChoiceArt.IsPicture(option), "Reading answers use text");
                }
                Check(Array.IndexOf(card.Options, card.Correct) >= 0, "Correct reading option is present");
            }
            TaskGenerator gen = new TaskGenerator(new Settings(), new Random(378));
            HashSet<int> positions = new HashSet<int>();
            for (int attack = 0; attack < 80; attack++)
            {
                gen.BeginAttack(8);
                for (int i = 0; i < 8; i++)
                {
                    Exercise card = gen.Next();
                    if (card.Choice != null)
                    {
                        Exercise replacement = gen.NextChoice(card.Choice.Kind);
                        Check(replacement.Choice.Kind == card.Choice.Kind && replacement.Choice.Id != card.Choice.Id,
                            "Replacement is another reading card of the same kind");
                    }
                    else if (card.Kind == "spelling")
                    {
                        string[] words = card.Text.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        Check(words.Length == 3 && !card.Matches("1"), "Three spellings, no numerical shortcut");
                        int matches = 0;
                        for (int j = 0; j < words.Length; j++) if (card.Matches(words[j])) { positions.Add(j); matches++; }
                        Check(matches == 1, "Only one displayed spelling is accepted for " + card.Answer);
                    }
                    else if (card.Kind == "assemble")
                    {
                        string[] parts = card.Text.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        Check(parts.Length > 1 && !card.Matches(String.Concat(parts)), "Syllables are shuffled");
                        char[] letters = AnswerRules.Normalize(String.Concat(parts)).ToCharArray();
                        char[] expected = AnswerRules.Normalize(card.Answer).ToCharArray();
                        Array.Sort(letters); Array.Sort(expected);
                        Check(new string(letters) == new string(expected), "Syllables preserve all letters");
                    }
                }
            }
            Check(positions.Count == 3, "The correctly spelled word appears in every position");
        }

        private static void AttackLengthChecks(ReadingBank bank)
        {
            foreach (int count in new int[] { 8, 9, 10, 11, 12 })
            {
                Settings settings = new Settings { Grade = 1, Level = 2 };
                TaskGenerator generator = new TaskGenerator(settings, bank);
                generator.BeginAttack(count);
                using (AttackForm form = new AttackForm(settings, generator, count, delegate(Exception ex) { throw ex; }))
                {
                    form.TopMost = false;
                    Call(form, "NewExercise", new object[] { null });
                    for (int answer = 1; answer <= count; answer++)
                    {
                        Check((int)Get(form, "currentTaskIndex") == answer, "Progress shows the actual task number");
                        Exercise exercise = (Exercise)Get(form, "exercise");
                        if (exercise.Choice == null) Call(form, "SubmitAnswer", exercise.Answer.Split('|')[0]);
                        else
                        {
                            ChoiceRound round = (ChoiceRound)Get(form, "choiceRound");
                            Set(round, "availableAt", 0L); Call(form, "TickChoices", 0L); Call(form, "Choose", round.CorrectIndex);
                        }
                        Check((int)Get(form, "completed") == answer, "Exactly one completed task per answer");
                        Set(form, "stageStarted", -2000L);
                        Call(form, "AnimationTick", null, EventArgs.Empty);
                        Check(Get(form, "stage").ToString() == (answer == count ? "Defeated" : "Asking"), "Victory only after all scheduled tasks");
                    }
                    Check((float)Get(form, "barTarget") == 0f, "Final health target is zero");
                }
            }
        }
        private static void MissionChecks(string output)
        {
            string path = Path.Combine(output, "mission-fixture.txt");
            File.WriteAllText(path, "damaged");
            for (int i = 0; i < 31; i++)
            {
                var progress = new MissionProgress(path);
                Check(progress.Boss == (i % 10 == 0), "Boss follows wins across restarts");
                Check(progress.Safe == (i % 10 == 0 || i % 10 == 3 || i % 10 == 6), "Safe spacing");
                Check(progress.SafeIndex == (progress.Safe ? i / 10 * 3 + i % 10 / 3 : -1), "Saved vault position");
                progress.Win();
            }
            Settings settings = new Settings();
            var generator = new TaskGenerator(settings, new Random(301));
            var codes = new HashSet<string>();
            var rng = new Random(2);
            for (int p = 0; p < 720; p++)
                Check(codes.Add(SafePuzzle.Create(rng, p).Answer), "No repeated safe codes");
            Check(codes.Contains("012") && codes.Contains("503"), "Codes retain zeros");
            File.WriteAllText(path, "2399");
            new MissionProgress(path).Win();
            Check(new MissionProgress(path).SafeIndex == 0, "Vault cycle resets at win 2400");
            for (int i = 0; i < 250; i++)
            {
                int count = 8 + i % 5, words = 0, safes = 0, choices = 0;
                generator.BeginAttack(count, i);
                for (int n = 0; n < count; n++)
                {
                    Exercise card = generator.Next();
                    if (card.Kind == "dictation") words++;
                    if (card.Choice != null) choices++;
                    if (card.Kind != "safe") continue;
                    safes++;
                    string code = card.Answer;
                    Check(code.Length == 3 && new HashSet<char>(code).Count == 3 && card.Matches(code) &&
                        !card.Matches(code.Substring(1)) && !card.Matches(code + "0"), "Exact lock code");
                    int k = 0;
                    foreach (string prefix in new string[] {"В начале ", "В середине ", "В конце "})
                        Check(card.Text.Contains(prefix + SafePuzzle.Words[code[k++] - '0'] + "."), "Readable clue");
                }
                Check(words == 2 && safes == 1 && choices == count / 2, "No extra slots or lost dictations");
            }
        }

        private static void Save(Form form, string path)
        {
            form.CreateControl();
            using (Bitmap bitmap = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
            {
                form.DrawToBitmap(bitmap, form.ClientRectangle);
                // The form is never shown (no screen capture, audio mute or focus
                // changes). Render the visible child painters explicitly because
                // WinForms skips children of an invisible top-level form.
                using (Graphics graphics = Graphics.FromImage(bitmap))
                    foreach (Control control in form.Controls)
                    {
                        bool visible = (bool)typeof(Control).GetMethod("GetState", Flags).Invoke(control, new object[] { 2 });
                        if (!visible) continue;
                        using (Bitmap child = new Bitmap(control.Width, control.Height))
                        {
                            control.DrawToBitmap(child, control.ClientRectangle);
                            graphics.DrawImageUnscaled(child, control.Left, control.Top);
                        }
                    }
                bitmap.Save(path, ImageFormat.Png);
            }
            Check(new FileInfo(path).Length > 10000, "Rendered " + path);
        }
        private static Dictionary<string, Exercise> LongReadingSamples()
        {
            // Use generated cards so the text, prompts, and labels match the active UI.
            Dictionary<string, Exercise> best = new Dictionary<string, Exercise>();
            TaskGenerator generator = new TaskGenerator(new Settings(), new Random(127));
            for (int i = 0; i < 60; i++)
            {
                generator.BeginAttack(8);
                for (int step = 0; step < 8; step++)
                {
                    Exercise card = generator.Next(), old;
                    if (card.Kind == "dictation") continue;
                    string kind = card.Choice == null ? card.Kind : card.Choice.Kind;
                    if (!best.TryGetValue(kind, out old) || ReadingLength(card) > ReadingLength(old)) best[kind] = card;
                }
            }
            Check(best.Count == 6, "All six non-dictation reading modes can be drawn");
            return best;
        }

        private static int ReadingLength(Exercise card)
        {
            if (card.Choice == null) return card.Text.Length;
            if (card.Choice.Kind != "silly") return card.Choice.Prompt.Length;
            int longest = 0;
            foreach (string answer in card.Choice.Options) longest = Math.Max(longest, answer.Length);
            return longest;
        }

        private static void RenderChecks(ReadingBank bank, string output)
        {
            Dictionary<string, Exercise> samples = LongReadingSamples();
            Action<Exception> fail = delegate(Exception ex) { throw new Exception("UI rendering failure", ex); };
            foreach (Size size in new Size[] { new Size(1366,768), new Size(1920,1080), new Size(1024,768) })
            {
                Settings settings = new Settings { Grade = 1, Level = 2 }; TaskGenerator gen = new TaskGenerator(settings, bank);
                int wins = 0;
                using (AttackForm form = new AttackForm(settings, gen, 10, fail, true, delegate { wins++; }))
                {
                    form.TopMost = false; form.Size = size;
                    var safe = new Exercise("safe", "Открой сейф", "В начале пять. В конце три. В середине ноль.", "503", false, "");
                    Call(form, "NewExercise", safe);
                    Set(form, "cardShownAt", -1000L); Set(form, "appearanceStarted", -2000L);
                    var field = (TextBox)Get(form, "answer");
                    field.Text = "5";
                    Check(field.MaxLength == 3 && form.ClientRectangle.Contains(field.Bounds), "Safe input");
                    Save(form, Path.Combine(output, "boss-safe-" + size.Width + ".png"));
                    Call(form, "SubmitAnswer", "530");
                    Check((int)Get(form,"completed") == 0 && wins == 0, "Incorrect code cannot damage boss");
                    field.Text = "503";
                    Set(form,"completed",5);
                    Call(form, "SubmitAnswer", "503");
                    Set(form, "stageStarted", -460L);
                    Save(form, Path.Combine(output, "boss-hit-" + size.Width + ".png"));
                    Call(form, "NewExercise", DictationBank.All[0].ToExercise());
                    Check(field.MaxLength > 3 && field.Text == "", "Restored input after safe");
                    Set(form,"completed",9);
                    Call(form, "SubmitAnswer", DictationBank.All[0].Text);
                    Call(form, "SubmitAnswer", DictationBank.All[0].Text);
                    Check(wins == 1, "Victory is recorded exactly once");
                    Set(form, "stageStarted", -850L);
                    Save(form, Path.Combine(output, "boss-final-" + size.Width + ".png"));
                }
                using (AttackForm form = new AttackForm(settings, gen, 12, fail))
                {
                    form.TopMost = false; form.Size = size;
                    Exercise dictation = DictationBank.All[0].ToExercise();
                    string wrongDictation = dictation.Answer.Substring(0, dictation.Answer.Length - 1) +
                        (dictation.Answer.EndsWith("а", StringComparison.Ordinal) ? "о" : "а");
                    int correctionCaret = wrongDictation.Length - 1;
                    Call(form, "NewExercise", dictation);
                    Set(form, "cardShownAt", -1000L); Set(form, "appearanceStarted", -2000L);
                    Save(form, Path.Combine(output, "dictation-ready-" + size.Width + ".png"));
                    Set(form, "completed", 10);
                    Call(form, "NewExercise", dictation);
                    TextBox field = (TextBox)Get(form, "answer");
                    field.Text = wrongDictation;
                    field.SelectionStart = correctionCaret;
                    Check(field.MaxLength == 64 && form.ClientRectangle.Contains(field.Bounds), "Dictation word field fits the viewport");
                    Check(Get(form, "dictationPlayer") == null && !(bool)Get(form, "dictationIntroPlayed"), "Hidden dictation render never creates audio");
                    Call(form, "RepeatDictationClicked", null, EventArgs.Empty);
                    Check(Get(form, "dictationPlayer") == null, "Hidden Repeat cannot start sound");
                    Call(form, "SubmitAnswer", field.Text); Call(form, "SubmitAnswer", field.Text);
                    Check(Object.ReferenceEquals(dictation, Get(form, "exercise")) && field.Text == wrongDictation && field.SelectionStart == correctionCaret,
                        "Dictation errors preserve word, caret and current task");
                    Check((int)Get(form, "completed") == 10 && (string)Get(form, "resultText") == "Послушай ещё раз", "Dictation errors neither replace nor score");
                    field.Text = dictation.Answer.ToUpperInvariant() + ".";
                    Set(form, "cardShownAt", -1000L); Set(form, "appearanceStarted", -2000L);
                    Save(form, Path.Combine(output, "dictation-" + size.Width + ".png"));
                    Check(form.ClientRectangle.Contains(((Control)Get(form, "repeatDictation")).Bounds), "Repeat button within viewport");
                    Call(form, "SubmitAnswer", "  " + dictation.Answer.ToUpperInvariant() + ". ");
                    Check((int)Get(form, "completed") == 11 && !((Control)Get(form, "repeatDictation")).Enabled, "Correct dictation scores and stops repetition control");
                    Call(form, "NewExercise", samples["spelling"]);
                    Check(field.MaxLength == AnswerRules.MaxLength, "Other exercises retain their original input rules");
                }
                using (AttackForm form = new AttackForm(settings, gen, 8, fail))
                {
                    form.TopMost = false; form.Size = size;
                    foreach (string kind in new string[] { "story", "finish", "instruction", "silly" })
                    {
                        Call(form, "NewExercise", samples[kind]);
                        Set(form, "cardShownAt", -1000L); Set(form, "appearanceStarted", -2000L);
                        Check((int)Get(form, "completed") == 0, "Replacement cannot score");
                        foreach (ChoiceTile tile in (ChoiceTile[])Get(form, "choiceButtons"))
                            Check(form.ClientRectangle.Contains(tile.Bounds) && !tile.Enabled, "Choice within viewport, initially locked");
                        if (kind == "story") Save(form, Path.Combine(output, "reading-delay-" + size.Width + ".png"));
                        Set(Get(form, "choiceRound"), "availableAt", 0L);
                        Call(form, "TickChoices", 0L);
                        Save(form, Path.Combine(output, kind + "-" + size.Width + ".png"));
                    }
                    // Register the original card in this generator's deck before asking it for a replacement.
                    Call(form, "NewExercise", gen.NextChoice("story"));
                    Set(form, "cardShownAt", -1000L); Set(form, "appearanceStarted", -2000L);
                    ChoiceRound round = (ChoiceRound)Get(form, "choiceRound");
                    string oldId = round.Question.Id;
                    int oldIndex = round.CorrectIndex;
                    Set(round, "availableAt", 0L); Call(form, "TickChoices", 0L); Call(form, "Choose", (round.CorrectIndex + 1) % 4);
                    Check(Object.ReferenceEquals(round, Get(form, "choiceRound")), "UI retains first-error card");
                    Set(round, "availableAt", 0L); Call(form, "TickChoices", 0L); Call(form, "Choose", (round.CorrectIndex + 1) % 4);
                    Save(form, Path.Combine(output, "reading-pause-" + size.Width + ".png"));
                    Call(form, "TickChoices", (long)Get(form, "replaceChoiceAt"));
                    ChoiceRound replacement = (ChoiceRound)Get(form, "choiceRound");
                    Check(replacement.Question.Id != oldId && replacement.CorrectIndex != oldIndex, "UI replaces card and position");
                    Check((int)Get(form, "completed") == 0 && (int)Get(form, "currentTaskIndex") == 1, "UI preserves progress after two errors");
                    Set(replacement, "availableAt", 0L); Call(form, "TickChoices", 0L); Call(form, "Choose", replacement.CorrectIndex);
                    Check((int)Get(form, "completed") == 1, "UI choice accepted");
                    foreach (string kind in new string[] { "assemble", "spelling" })
                    {
                        Exercise typed = samples[kind];
                        int initial = (int)Get(form, "completed");
                        Call(form, "NewExercise", typed);
                        Set(form, "cardShownAt", -1000L); Set(form, "appearanceStarted", -2000L);
                        TextBox field = (TextBox)Get(form, "answer");
                        Check(Get(form, "choiceRound") == null && field.Enabled && form.ClientRectangle.Contains(field.Bounds),
                            "Typed answers use a text box without choices");
                        Save(form, Path.Combine(output, kind + "-" + size.Width + ".png"));
                        Call(form, "SubmitAnswer", "ошибка"); Call(form, "SubmitAnswer", "ошибка");
                        Check(Object.ReferenceEquals(typed, Get(form, "exercise")) && (int)Get(form, "completed") == initial &&
                            (long)Get(form, "replaceChoiceAt") < 0 && field.Enabled, "Two typed errors never activate the pause");
                        Call(form, "SubmitAnswer", typed.Answer);
                        Check((int)Get(form, "completed") == initial + 1, "Typed correction still scores");
                    }
                }
                // Compatibility renders for archived cards. These are never scheduled by TaskGenerator.
                GradedCard storyCard = GradedContent.FirstGradeSecondQuarterStory(6, 3, true, 2);
                List<GradedCard> pairs = GradedContent.Russian(1, 2, "syll");
                pairs.Sort(delegate(GradedCard a, GradedCard b) { return b.Answers.Length.CompareTo(a.Answers.Length); });
                GradedCard pairCard = pairs[0];
                Exercise[] updated = {
                    new Exercise("math", storyCard.Instruction, storyCard.Text, storyCard.Answers, true, storyCard.Question),
                    new Exercise("math", "Реши пример", "9 + 4 = □", "13", true, ""),
                    new Exercise("syllables", pairCard.Instruction, pairCard.Text, pairCard.Answers, false, ""),
                    new Exercise("reading", "Прочитай", "Оса села на розу. Жук сел на лук.", "розе|роза|на розе", false, "Где оса?", "roza")
                };
                string[] updatedNames = { "archive-story", "archive-addition", "archive-syllables", "archive-phrase" };
                for (int sample = 0; sample < updated.Length; sample++)
                    using (AttackForm form = new AttackForm(settings, gen, 8, fail))
                    {
                        form.TopMost = false; form.Size = size;
                        Call(form, "NewExercise", updated[sample]);
                        Set(form, "cardShownAt", -1000L); Set(form, "appearanceStarted", -2000L);
                        if (sample == 2)
                        {
                            TextBox pairAnswer = (TextBox)Get(form, "answer");
                            pairAnswer.Text = pairCard.Answers;
                            Check(pairAnswer.Text == pairCard.Answers && pairAnswer.MaxLength >= pairCard.Answers.Length,
                                "Two-word answer is retained in full");
                            Check(TextRenderer.MeasureText(pairAnswer.Text, pairAnswer.Font, Size.Empty,
                                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width <= pairAnswer.ClientSize.Width,
                                "Longest two-word answer fits without horizontal scrolling");
                        }
                        if (sample == 3)
                        {
                            ((TextBox)Get(form, "answer")).Text = "на розе";
                            Check(((TextBox)Get(form, "answer")).Text == "на розе", "Answer field retains the prepositional phrase");
                        }
                        Save(form, Path.Combine(output, updatedNames[sample] + "-" + size.Width + ".png"));
                        if (sample == 2)
                        {
                            Call(form, "SubmitAnswer", pairCard.Answers);
                            Check((int)Get(form, "completed") == 1, "UI accepts both assembled words separated by a space");
                        }
                        if (sample == 3)
                        {
                            Call(form, "SubmitAnswer", "На розе");
                            Check((int)Get(form, "completed") == 1, "UI accepts a prepositional phrase");
                        }
                    }
                foreach (NightStory story in NightStories.All)
                {
                    settings.NightModes = story.Id;
                    using (NightForm night = new NightForm(new DateTime(2026,11,16,21,0,0), new DateTime(2026,11,17,7,0,0), settings, fail))
                    { night.TopMost = false; night.Size = size; Save(night, Path.Combine(output, story.Id + "-" + size.Width + ".png")); }
                }
                List<GradedCard> readingSamples = bank.Data.Get(1, 2);
                readingSamples.Sort(delegate(GradedCard a, GradedCard b) { return b.Text.Length.CompareTo(a.Text.Length); });
                GradedCard[] threePhrases = {
                    readingSamples.Find(delegate(GradedCard c) { return c.Picture != null; }),
                    readingSamples.Find(delegate(GradedCard c) { return c.Picture == null; }),
                    readingSamples.Find(delegate(GradedCard c) { return c.Question == "Что взяла Таня?"; })
                };
                for (int sample = 0; sample < threePhrases.Length; sample++)
                    using (AttackForm form = new AttackForm(settings, gen, 10, fail))
                    {
                        GradedCard card = threePhrases[sample];
                        if (sample == 2)
                        {
                            Random order = new Random(12);
                            do { card = ReadingSentenceOrder.Shuffle(card, order); }
                            while (!card.Text.EndsWith("Таня взяла шапку.", StringComparison.Ordinal));
                        }
                        form.TopMost = false; form.Size = size;
                        Set(form, "completed", 8);
                        Set(form, "displayedBar", 20f); Set(form, "barFrom", 20f); Set(form, "barTarget", 20f);
                        Call(form, "NewExercise", new Exercise("reading", "Прочитай", card.Text, card.Answers, false, card.Question, card.Picture));
                        Set(form, "cardShownAt", -1000L); Set(form, "appearanceStarted", -2000L);
                        Save(form, Path.Combine(output, "three-phrases-" + sample + "-" + size.Width + ".png"));
                    }
                if (size.Width == 1366)
                    for (int variant = 0; variant < 3; variant++)
                        using (AttackForm form = new AttackForm(settings, gen, 12, fail))
                        {
                            form.TopMost = false; form.Size = size;
                            Call(form, "NewExercise", samples["assemble"]);
                            Set(form, "cardShownAt", -1000L);
                            Set(form, "appearanceStarted", -2000L);
                            Set(form, "finaleVariant", variant);
                            Set(form, "completed", 12); Set(form, "currentTaskIndex", 12); Set(form, "displayedBar", 0f);
                            Call(form, "ShowVictory", -1000L);
                            Save(form, Path.Combine(output, "finale-" + variant + ".png"));
                            Set(form, "stage", Enum.Parse(Get(form, "stage").GetType(), "Hit"));
                            Set(form, "virusImage", "hit.png"); Set(form, "hitVariant", variant); Set(form, "stageStarted", -500L);
                            Save(form, Path.Combine(output, "hit-" + variant + ".png"));
                        }
            }
        }
    }
}
