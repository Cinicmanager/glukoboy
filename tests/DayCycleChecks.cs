using System;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows.Forms;

namespace Bubliklyuk
{
    internal static class DayCycleChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        internal static void Run(Action<bool, string> check)
        {
            RecoveryChecks(check);
            PauseChecks(check);
            MessageLoopChecks(check);
        }

        private static void RecoveryChecks(Action<bool, string> check)
        {
            using (Fixture fixture = new Fixture())
            {
                fixture.Settings.TestMode = false;
                for (int i = 0; i < 50; i++)
                {
                    fixture.Repair();
                    int delay = fixture.Cycle.Interval;
                    check(fixture.Cycle.Enabled && delay >= 55 * 60000 && delay <= 65 * 60000 && delay % 60000 == 0,
                        "Production daytime delay is 55-65 whole minutes");
                    fixture.Cycle.Stop();
                }
                fixture.Settings.TestMode = true;
                fixture.Repair();
                check(fixture.Cycle.Enabled && fixture.Cycle.Interval == 60000,
                    "Stopped daytime cycle is restored with the next-attack delay");
                fixture.Cycle.Interval = 47123;
                fixture.Repair();
                check(fixture.Cycle.Enabled && fixture.Cycle.Interval == 47123,
                    "Heartbeat does not postpone an already running daytime timer");
            }
            foreach (string flag in new string[] { "exiting", "recovering", "openingAttack" })
            {
                using (Fixture fixture = new Fixture())
                {
                    fixture.Set(flag, true);
                    fixture.Repair();
                    check(!fixture.Cycle.Enabled, "Cycle recovery respects " + flag);
                }
            }
            using (Fixture fixture = new Fixture())
            {
                fixture.Set("initialized", false);
                fixture.Repair();
                check(!fixture.Cycle.Enabled, "Cycle recovery waits for startup initialization");
            }
            using (Fixture fixture = new Fixture())
            using (AttackForm form = fixture.NewAttack())
            {
                fixture.Set("attack", form);
                fixture.Repair();
                check(!fixture.Cycle.Enabled && Object.ReferenceEquals(fixture.Get("attack"), form),
                    "An unfinished attack retains ownership instead of starting another attack");
                // Dispose without FormClosed models a stale reference, not a victory.
                form.Dispose();
                fixture.Repair();
                check(fixture.Get("attack") == null && fixture.Cycle.Enabled,
                    "Unexpectedly disposed attack releases its stale reference and restores scheduling");
            }
        }

        private static void PauseChecks(Action<bool, string> check)
        {
            foreach (string flag in new string[] { "waitingForInput", "waitingForMorning", "waitingForSchool" })
            {
                using (Fixture fixture = new Fixture())
                {
                    fixture.Set(flag, true);
                    fixture.Repair();
                    check(!fixture.Cycle.Enabled && (bool)fixture.Get(flag),
                        "Cycle recovery preserves intentional pause " + flag);
                }
            }
            foreach (string window in new string[] { "night", "school" })
            {
                using (Fixture fixture = new Fixture())
                {
                    // Only the occupied-window reference is needed. No constructor,
                    // native handle, lock screen, sound or focus is created.
                    Type type = window == "night" ? typeof(NightForm) : typeof(SchoolForm);
                    object occupied = FormatterServices.GetUninitializedObject(type);
                    GC.SuppressFinalize(occupied);
                    fixture.Set(window, occupied);
                    fixture.Repair();
                    check(!fixture.Cycle.Enabled, "Cycle recovery respects the active " + window + " window");
                    fixture.Set(window, null);
                }
            }
            using (Fixture fixture = new Fixture())
            {
                fixture.Settings.NightFrom = fixture.Settings.NightTo = DateTime.Now.AddMinutes(5).TimeOfDay;
                fixture.Repair();
                check(!fixture.Cycle.Enabled && (bool)fixture.Get("waitingForMorning"),
                    "Recovering a stopped timer still respects the pre-night grace period");
            }
            using (Fixture fixture = new Fixture())
            {
                DateTime now = DateTime.Now;
                fixture.Settings.FreeFrom = now.AddMinutes(-2).TimeOfDay;
                fixture.Settings.FreeTo = now.AddMinutes(2).TimeOfDay;
                fixture.Repair();
                check(fixture.Cycle.Enabled && fixture.Cycle.Interval > 120000 && fixture.Cycle.Interval <= 181000,
                    "Recovered timer waits until the free period ends plus the normal delay");
            }
            using (Fixture fixture = new Fixture())
            {
                DateTime now = DateTime.Now, start, end;
                fixture.Settings.SchoolFrom = now.AddMinutes(-2).TimeOfDay;
                fixture.Settings.SchoolTo = now.AddMinutes(2).TimeOfDay;
                fixture.Settings.SchoolDays = "1234567";
                TimeWindow.Current(fixture.Settings.SchoolFrom, fixture.Settings.SchoolTo, now, out start, out end);
                fixture.Set("schoolSkipUntil", end);
                fixture.Repair();
                check(!fixture.Cycle.Enabled && (bool)fixture.Get("waitingForSchool"),
                    "Parent-skipped school window remains free from daytime attacks");
            }
        }

        private static void MessageLoopChecks(Action<bool, string> check)
        {
            Exception failure = null;
            Thread worker = new Thread(delegate()
            {
                try { RunMessageLoop(check); }
                catch (Exception error) { failure = error; }
            });
            worker.IsBackground = true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            check(worker.Join(10000), "Invisible daytime cycle test completes without a blocked message loop");
            if (failure != null) throw new Exception("Invisible daytime cycle failed", failure);
        }

        private static void RunMessageLoop(Action<bool, string> check)
        {
            using (Fixture fixture = new Fixture())
            using (System.Windows.Forms.Timer watchdog = new System.Windows.Forms.Timer())
            {
                int ticks = 0, closed = 0;
                Exception failure = null;
                Action stop = delegate
                {
                    fixture.Set("exiting", true);
                    fixture.Cycle.Stop();
                    watchdog.Stop();
                    fixture.Context.ExitThread();
                };
                watchdog.Interval = 3000;
                watchdog.Tick += delegate
                {
                    failure = new Exception("Next timer tick did not arrive after a completed attack");
                    stop();
                };
                FormClosedEventHandler onClosed = (FormClosedEventHandler)Delegate.CreateDelegate(
                    typeof(FormClosedEventHandler), fixture.Context,
                    typeof(GameContext).GetMethod("OnAttackClosed", Private));
                // Substitute only the Tick consumer: the actual AttackNow method
                // would show a lock screen, mute sessions and take foreground focus.
                fixture.Cycle.Tick += delegate
                {
                    try
                    {
                        ticks++;
                        fixture.Cycle.Stop();
                        if (ticks == 4) { stop(); return; }
                        using (AttackForm form = fixture.NewAttack())
                        {
                            fixture.Set("attack", form);
                            form.FormClosed += onClosed;
                            form.FormClosed += delegate { closed++; };
                            typeof(AttackForm).GetField("completed", Private).SetValue(form, 8);
                            // Creating only a handle leaves the form invisible and
                            // never executes OnShown (playback/focus/animation).
                            IntPtr handle = form.Handle;
                            form.Close();
                            check(closed == ticks && fixture.Get("attack") == null,
                                "Real FormClosed releases completed attack " + ticks);
                            check(fixture.Cycle.Enabled && fixture.Cycle.Interval == 60000,
                                "Completed attack " + ticks + " schedules the next real timer tick");
                            check(fixture.Context.MainForm == null,
                                "First attack form does not become ApplicationContext.MainForm");
                        }
                        fixture.Cycle.Interval = 25; // Advance only the fixture's waiting time.
                    }
                    catch (Exception error) { failure = error; stop(); }
                };
                fixture.Cycle.Interval = 25;
                fixture.Cycle.Start();
                watchdog.Start();
                Application.Run(fixture.Context);
                if (failure != null) throw failure;
                check(ticks == 4 && closed == 3,
                    "Message loop survives three completed attacks and receives their following ticks");
            }
        }

        private sealed class Fixture : IDisposable
        {
            internal readonly Settings Settings;
            internal readonly GameContext Context;
            internal readonly System.Windows.Forms.Timer Cycle;

            internal Fixture()
            {
                Settings = new Settings { TestMode = true, IdleLeave = 0 };
                // Equal endpoints disable windows in an in-memory fixture, and a
                // start twelve hours away cannot accidentally enter the grace period.
                Settings.NightFrom = Settings.NightTo = DateTime.Now.AddHours(12).TimeOfDay;
                Settings.SchoolFrom = Settings.SchoolTo = Settings.FreeFrom = Settings.FreeTo = TimeSpan.Zero;
                Context = (GameContext)FormatterServices.GetUninitializedObject(typeof(GameContext));
                GC.SuppressFinalize(Context);
                Cycle = new System.Windows.Forms.Timer();
                Set("settings", Settings);
                Set("random", new Random(7));
                // Empty saved state makes Restore inert; no native audio provider.
                Set("audio", new AudioMute(null, false));
                Set("cycleTimer", Cycle);
                Set("heartbeat", new System.Windows.Forms.Timer());
                Set("initialized", true);
            }

            internal object Get(string name) { return typeof(GameContext).GetField(name, Private).GetValue(Context); }
            internal void Set(string name, object value) { typeof(GameContext).GetField(name, Private).SetValue(Context, value); }
            internal void Repair() { typeof(GameContext).GetMethod("CheckDayCycle", Private).Invoke(Context, null); }
            internal AttackForm NewAttack()
            {
                AttackForm form = new AttackForm(Settings, new TaskGenerator(Settings), 8,
                    delegate(Exception error) { throw error; });
                form.TopMost = false;
                form.ShowInTaskbar = false;
                return form;
            }

            public void Dispose()
            {
                Set("exiting", true);
                // Shutdown exits immediately; no hotkey registration or real forms
                // were created by GameContext's skipped constructor.
                Context.Dispose();
            }
        }
    }
}
