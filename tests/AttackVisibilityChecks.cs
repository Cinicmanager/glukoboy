using System;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Bubliklyuk
{
    internal static class AttackVisibilityChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static object Get(object target, string name) { return target.GetType().GetField(name, Private).GetValue(target); }
        private static void Set(object target, string name, object value) { target.GetType().GetField(name, Private).SetValue(target, value); }
        private static void Call(object target, string name, params object[] args) { target.GetType().GetMethod(name, Private).Invoke(target, args); }

        internal static void Run(Action<bool, string> check)
        {
            Closing(check);
            Recreating(check);
            Dictation(check);
        }

        private static AttackForm Form()
        {
            Settings settings = new Settings { IdleLeave = 0, AnimationLevel = 0 };
            AttackForm form = new AttackForm(settings, new TaskGenerator(settings, new Random(17)), 8,
                delegate(Exception error) { throw new InvalidOperationException("Unexpected attack failure", error); });
            form.TopMost = false;
            return form;
        }

        private static void Closing(Action<bool, string> check)
        {
            using (AttackForm form = Form())
            {
                check(!form.HasWon && form.CanRecoverVisibility, "Unfinished attack remains recoverable");
                foreach (CloseReason reason in new CloseReason[] { CloseReason.UserClosing, CloseReason.None,
                    CloseReason.TaskManagerClosing, CloseReason.ApplicationExitCall })
                {
                    FormClosingEventArgs closing = new FormClosingEventArgs(reason, false);
                    Call(form, "OnFormClosing", closing);
                    check(closing.Cancel && form.CanRecoverVisibility, "Unfinished attack rejects close: " + reason);
                }
                FormClosingEventArgs shutdown = new FormClosingEventArgs(CloseReason.WindowsShutDown, false);
                Call(form, "OnFormClosing", shutdown);
                check(!shutdown.Cancel, "Windows shutdown can close an unfinished attack");
                Set(form, "completed", 8);
                FormClosingEventArgs victory = new FormClosingEventArgs(CloseReason.UserClosing, false);
                Call(form, "OnFormClosing", victory);
                check(form.HasWon && !form.CanRecoverVisibility && !victory.Cancel,
                    "Final answer permits closing before the victory animation finishes");
            }
            using (AttackForm form = Form())
            {
                int closings = 0;
                form.FormClosing += delegate(object sender, FormClosingEventArgs e) {
                    closings++;
                    check(!e.Cancel && !form.CanRecoverVisibility, "Abort permits the owning context to close an unfinished attack");
                };
                IntPtr handle = form.Handle; // Create a hidden HWND, never show or activate it.
                form.Abort();
                check(form.IsDisposed && !form.CanRecoverVisibility && closings == 1,
                    "Parent, night transition and idle Abort release the attack once");
            }
        }

        private static void Recreating(Action<bool, string> check)
        {
            using (AttackForm form = Form())
            {
                Exercise typed = DictationBank.All[0].ToExercise();
                Call(form, "NewExercise", typed);
                Set(form, "completed", 2);
                TextBox answer = (TextBox)Get(form, "answer");
                answer.Text = "лап";
                IntPtr inputHandle = answer.Handle;
                answer.Select(1, 1);
                int destroyed = 0, created = 0;
                IntPtr handle = form.Handle;
                form.HandleDestroyed += delegate { destroyed++; };
                form.HandleCreated += delegate { created++; };
                Call(form, "RecreateWindowHandle");
                check(destroyed == 1 && created == 1 && form.IsHandleCreated && !form.Visible,
                    "Recovery replaces the native handle while the test window stays hidden");
                check(Object.ReferenceEquals(typed, Get(form, "exercise")) && answer.Text == "лап" &&
                    answer.SelectionStart == 1 && answer.SelectionLength == 1 && (int)Get(form, "completed") == 2,
                    "Native replacement preserves dictation, partial answer, caret selection and progress");
                check(Get(form, "dictationPlayer") == null && !(bool)Get(form, "dictationPlaybackEnabled"),
                    "Hidden recovery does not start real sound");

                TaskGenerator generator = (TaskGenerator)Get(form, "generator");
                Call(form, "NewExercise", generator.NextChoice("story"));
                ChoiceRound round = (ChoiceRound)Get(form, "choiceRound");
                Set(round, "availableAt", 0L); Call(form, "TickChoices", 0L);
                Call(form, "Choose", (round.CorrectIndex + 1) % 4);
                object question = Get(form, "exercise");
                string feedback = (string)Get(form, "resultText");
                Set(form, "attackShown", true);
                Call(form, "RecreateWindowHandle");
                Call(form, "OnShown", EventArgs.Empty);
                check(Object.ReferenceEquals(round, Get(form, "choiceRound")) &&
                    Object.ReferenceEquals(question, Get(form, "exercise")) &&
                    (string)Get(form, "resultText") == feedback && (int)Get(form, "completed") == 2,
                    "Recreated HWND and repeated Shown preserve the same choice round, error and progress");
                Set(form, "attackShown", false); // Never play the real warning in hidden UI tests.
                Set(form, "dictationPlaybackEnabled", false);
                Set(round, "availableAt", 0L); Call(form, "TickChoices", 0L);
                Call(form, "Choose", (round.CorrectIndex + 1) % 4);
                check((long)Get(form, "replaceChoiceAt") >= 0,
                    "First choice error still counts after native replacement");
                Set(form, "completed", 8);
                Call(form, "RecreateWindowHandle");
                check(destroyed == 2 && created == 2, "Victory prevents another native replacement");
            }
        }

        private static void Dictation(Action<bool, string> check)
        {
            FakePlayback playback = new FakePlayback();
            using (AttackForm form = Form())
            using (DictationPlayer player = new DictationPlayer(delegate(Exception error) { throw error; },
                delegate(string name) { return new byte[] { DictationBank.IntroResources.Contains(name) ? (byte)1 : (byte)2 }; }, playback))
            {
                Set(form, "dictationPlayer", player);
                Set(form, "attackShown", true);
                Set(form, "dictationPlaybackEnabled", true);
                Exercise word = DictationBank.All[0].ToExercise();
                Call(form, "NewExercise", word);
                check(playback.Started.WaitOne(2000), "Fake dictation reaches the word after its introduction");
                FormClosingEventArgs closing = new FormClosingEventArgs(CloseReason.UserClosing, false);
                Call(form, "OnFormClosing", closing);
                check(closing.Cancel && (bool)Get(form, "dictationPlaybackEnabled") && !playback.WasCancelled &&
                    ((Control)Get(form, "repeatDictation")).Enabled,
                    "Cancelled close leaves active dictation and Repeat available");
                form.SetMixerMode(true);
                Call(form, "OnVisibleChanged", EventArgs.Empty);
                form.EnsureVisible();
                check(!form.Visible && !form.TopMost && !playback.WasCancelled &&
                    (bool)Get(form, "dictationPlaybackEnabled") && Object.ReferenceEquals(word, Get(form, "exercise")),
                    "Mixer mode keeps dictation alive without raising the overlay");
                form.SetMixerMode(false);
                Call(form, "OnVisibleChanged", EventArgs.Empty); // Hidden test form: pause playback.
                check(playback.Stopped.WaitOne(2000) && !(bool)Get(form, "dictationPlaybackEnabled"),
                    "Hiding the attack stops its current playback");
                Call(form, "ResumeDictation"); // Exercise resume without showing or activating a window.
                check(playback.Started.WaitOne(2000) && playback.Introductions == 1 && playback.Words == 2 &&
                    playback.MaximumActive == 1 && Object.ReferenceEquals(player, Get(form, "dictationPlayer")) &&
                    Object.ReferenceEquals(word, Get(form, "exercise")),
                    "Restoration resumes the same word on one player without another introduction");
                Call(form, "ResumeDictation");
                check(playback.Words == 2 && !playback.WasCancelled,
                    "Repeated restore does not restart or overlap active dictation");
                TextBox input = (TextBox)Get(form, "answer");
                input.Text = "со";
                form.RefreshDictationOutput();
                check(playback.Stopped.WaitOne(2000) && playback.Started.WaitOne(2000) &&
                    playback.Words == 3 && playback.Introductions == 1 && playback.MaximumActive == 1 &&
                    input.Text == "со" && Object.ReferenceEquals(word, Get(form, "exercise")),
                    "Repeat launch reopens the same word without losing input or replaying the intro");
                Set(form, "completed", 8);
                FormClosingEventArgs victory = new FormClosingEventArgs(CloseReason.UserClosing, false);
                Call(form, "OnFormClosing", victory);
                check(!victory.Cancel && playback.Stopped.WaitOne(2000), "Allowed close stops dictation");
            }
            playback.Started.Dispose();
            playback.Stopped.Dispose();
        }

        private sealed class FakePlayback : IWavePlayback
        {
            internal readonly AutoResetEvent Started = new AutoResetEvent(false), Stopped = new AutoResetEvent(false);
            internal int Introductions, Words, MaximumActive;
            private int active;
            private WaitHandle current;
            internal bool WasCancelled { get { return current == null || current.WaitOne(0); } }
            public void Play(byte[] wav, WaitHandle cancelled)
            {
                if (wav[0] == 1) { Interlocked.Increment(ref Introductions); return; }
                int running = Interlocked.Increment(ref active);
                if (running > MaximumActive) MaximumActive = running;
                current = cancelled;
                Interlocked.Increment(ref Words);
                Started.Set();
                cancelled.WaitOne();
                Interlocked.Decrement(ref active);
                Stopped.Set();
            }
        }

#if ATTACK_VISIBILITY_STANDALONE
        [STAThread]
        private static int Main()
        {
            try
            {
                int count = 0;
                Run(delegate(bool ok, string description) {
                    if (!ok) throw new InvalidOperationException(description);
                    count++;
                });
                Console.WriteLine("Attack visibility checks passed: " + count);
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        }
#endif
    }
}
