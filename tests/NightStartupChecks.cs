using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;

namespace Bubliklyuk
{
    internal static class NightStartupChecks
    {
        private static readonly DateTime Evening = new DateTime(2026, 11, 25, 21, 0, 0);
        private static readonly BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        internal static void Run(Action<bool, string> check)
        {
            foreach (bool testMode in new bool[] { false, true })
            {
                Boundaries(check, new Settings { TestMode = testMode });
                CustomSchedule(check, testMode);
            }
            LegacyState(check);
            LaunchSignals(check);
            HeartbeatDispatch(check);
            DisposedNightWindow(check);
            CloseAttemptDiagnostics(check);
        }

        private static void CloseAttemptDiagnostics(Action<bool, string> check)
        {
            using (NightForm form = new NightForm(Evening, Evening.AddHours(10), new Settings(), delegate(Exception error) { throw error; }))
            {
                System.Windows.Forms.FormClosingEventArgs closing = new System.Windows.Forms.FormClosingEventArgs(
                    System.Windows.Forms.CloseReason.UserClosing, false);
                typeof(NightForm).GetMethod("OnFormClosing", PrivateInstance).Invoke(form, new object[] { closing });
                check(closing.Cancel, "Diagnostic logging preserves the blocked night close");
                string log = File.ReadAllText(Settings.FilePath("errors.log"), Encoding.UTF8);
                check(log.Contains("night: close requested; reason=UserClosing; cancelled=True"),
                    "Blocked night close is recorded without keyboard contents");
                check(log.Contains(" | pid=") && log.Contains("; session="), "Events identify the process and session");
            }
        }

        private delegate bool NightCheck(DateTime now, out DateTime start, out DateTime end);

        private static GameContext DormantContext(Settings settings)
        {
            // Bypass the constructor and prevent scheduling windows or audio.
            GameContext context = (GameContext)FormatterServices.GetUninitializedObject(typeof(GameContext));
            GC.SuppressFinalize(context);
            typeof(GameContext).GetField("settings", PrivateInstance).SetValue(context, settings);
            typeof(GameContext).GetField("exiting", PrivateInstance).SetValue(context, true);
            return context;
        }

        private static NightCheck Schedule(GameContext context)
        {
            return (NightCheck)Delegate.CreateDelegate(typeof(NightCheck), context,
                typeof(GameContext).GetMethod("IsBlocked", PrivateInstance));
        }

        private static void Boundaries(Action<bool, string> check, Settings settings)
        {
            NightCheck blocked = Schedule(DormantContext(settings));
            DateTime morning = Evening.AddHours(10), start, end;
            check(!blocked(Evening.AddTicks(-1), out start, out end), "Launch before 21:00 is daytime");
            // Include the timestamps from the reported evening incident.
            foreach (DateTime now in new DateTime[] {
                Evening, Evening.AddMinutes(1).AddSeconds(9), Evening.AddMinutes(16).AddSeconds(10),
                Evening.AddMinutes(35), Evening.AddMinutes(74), Evening.AddHours(3),
                Evening.AddHours(4), morning.AddTicks(-1) })
            {
                check(blocked(now, out start, out end), "Launch enforces night at " + now.ToString("s"));
                check(start == Evening && end == morning, "Night boundaries survive midnight and TestMode");
                check(NightSchedule.PauseAttacks(settings, now), "Attacks stay paused at " + now.ToString("s"));
            }
            check(!blocked(morning, out start, out end), "07:00 ends night exactly");
            check(!blocked(morning.AddTicks(1), out start, out end), "Launch after 07:00 stays daytime");
            check(blocked(Evening.AddDays(1), out start, out end), "Following evening starts a new night");
        }

        private static void CustomSchedule(Action<bool, string> check, bool testMode)
        {
            Settings settings = new Settings { TestMode = testMode, NightFrom = new TimeSpan(22, 30, 0), NightTo = new TimeSpan(6, 15, 0) };
            NightCheck blocked = Schedule(DormantContext(settings));
            DateTime start, end;
            check(!blocked(Evening, out start, out end), "Launch follows custom NightFrom instead of 21:00");
            CheckWindow(check, settings, Evening.Date.Add(settings.NightFrom), Evening.Date.AddDays(1).Add(settings.NightTo));

            settings.NightFrom = new TimeSpan(0, 5, 0);
            settings.NightTo = new TimeSpan(0, 45, 0);
            DateTime day = Evening.Date.AddDays(1);
            CheckWindow(check, settings, day.Add(settings.NightFrom), day.Add(settings.NightTo));
        }

        private static void CheckWindow(Action<bool, string> check, Settings settings, DateTime from, DateTime to)
        {
            NightCheck blocked = Schedule(DormantContext(settings));
            DateTime start, end;
            check(!blocked(from.AddTicks(-1), out start, out end), "Custom night has a lower boundary");
            foreach (DateTime now in new DateTime[] { from, from.AddMinutes(1), to.AddTicks(-1) })
            {
                check(blocked(now, out start, out end) && start == from && end == to, "Custom night at " + now.ToString("s"));
                check(NightSchedule.PauseAttacks(settings, now), "No attacks during custom night at " + now.ToString("s"));
            }
            check(!blocked(to, out start, out end) && !NightSchedule.PauseAttacks(settings, to), "Custom NightTo is excluded");
        }

        private static void LegacyState(Action<bool, string> check)
        {
            // run.ps1 places Regression.exe in a private temporary directory.
            // Never overwrite a real installation's saved state if run manually.
            string directory = Path.GetDirectoryName(Settings.FilePath("night-state.txt"));
            if (!Path.GetFileName(directory).StartsWith("glukoboy-tests-", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Night state checks must run through tests/run.ps1 in its isolated directory.");
            string path = Settings.FilePath("night-state.txt");
            byte[] previous = File.Exists(path) ? File.ReadAllBytes(path) : null;
            try
            {
                string saved = Evening.AddHours(10).ToString("s", CultureInfo.InvariantCulture);
                File.WriteAllText(path, saved, new UTF8Encoding(true));
                DateTime start, end;
                NightCheck launch = Schedule(DormantContext(new Settings()));
                check(launch(Evening.AddHours(2), out start, out end), "Legacy night-state.txt cannot bypass a fresh launch");
                NightCheck restart = Schedule(DormantContext(new Settings()));
                check(restart(Evening.AddHours(4), out start, out end), "Legacy night-state.txt cannot bypass a restart after midnight");
                check(File.ReadAllText(path, Encoding.UTF8) == saved, "Night check does not modify legacy persisted state");
                File.Delete(path);
                check(restart(Evening.AddHours(5), out start, out end), "Night remains enforced without legacy state");
                check(!File.Exists(path), "Night check does not recreate legacy state");
            }
            finally
            {
                if (previous != null) File.WriteAllBytes(path, previous);
                else if (File.Exists(path)) File.Delete(path);
            }
        }

        private static string UniqueEventName()
        {
            return "Local\\Glukoboy.Regression." + Guid.NewGuid().ToString("N");
        }

        private static void LaunchSignals(Action<bool, string> check)
        {
            string name = UniqueEventName();
            using (LaunchRequest owner = new LaunchRequest(name))
            {
                check(!owner.TakePending(), "New launch event starts empty");
                owner.Request();
                using (LaunchRequest anotherHandle = new LaunchRequest(name))
                {
                    check(anotherHandle.TakePending(), "Request survives until a listener attaches during startup");
                    check(!owner.TakePending(), "Auto-reset request is consumed once across handles");
                    anotherHandle.Request();
                    check(owner.TakePending(), "Second launch notifies the running instance");
                    anotherHandle.Request();
                    anotherHandle.Request();
                    check(owner.TakePending() && !owner.TakePending(), "Repeated pending launches coalesce into one schedule check");
                    anotherHandle.Request();
                }
                check(owner.TakePending(), "Request survives the requesting instance's disposal");
                owner.Request();
            }
            using (LaunchRequest fresh = new LaunchRequest(name))
                check(!fresh.TakePending(), "Disposed instance handles cannot leave a stale request");
        }

        private static void HeartbeatDispatch(Action<bool, string> check)
        {
            // Test actual event -> CheckOnLaunch -> reset routing without the
            // GameContext ctor or active scheduling (audio/forms/focus).
            // exiting=true deliberately leaves window creation/restoration untested.
            using (LaunchRequest listener = new LaunchRequest(UniqueEventName()))
            {
                GameContext context = DormantContext(new Settings());
                NightCheck blocked = Schedule(context);
                NightVisibilityGuard guard = new NightVisibilityGuard();
                typeof(GameContext).GetField("nightGuard", PrivateInstance).SetValue(context, guard);
                typeof(GameContext).GetField("launchRequest", PrivateInstance).SetValue(context, listener);
                MethodInfo heartbeat = typeof(GameContext).GetMethod("OnHeartbeat", PrivateInstance);
                DateTime start, end;
                heartbeat.Invoke(context, new object[] { null, EventArgs.Empty });
                check(blocked(Evening, out start, out end), "Ordinary heartbeat keeps night active");
                Func<bool> enabled = delegate { return true; };
                Func<NightWindowState> healthy = delegate { return new NightWindowState {
                    Exists = true, Visible = true, FillsScreen = true, TopMost = true, Foreground = true, Cloaked = false }; };
                Action unused = delegate { throw new Exception("Healthy guard must not repair"); };
                check(guard.CheckAt(1000, enabled, healthy, unused, unused) != null, "Night guard has a pending cooldown before relaunch");
                check(guard.CheckAt(1001, enabled, healthy, unused, unused) == null, "Night guard skips an early check before relaunch");
                listener.Request();
                heartbeat.Invoke(context, new object[] { null, EventArgs.Empty });
                check(blocked(Evening, out start, out end), "Relaunch keeps night active");
                check(guard.CheckAt(0, enabled, healthy, unused, unused) != null, "Actual relaunch resets the night guard cooldown immediately");
                check(!listener.TakePending(), "Actual heartbeat consumes the launch request");
                heartbeat.Invoke(context, new object[] { null, EventArgs.Empty });
                check(guard.CheckAt(1, enabled, healthy, unused, unused) == null, "Consumed launch does not reset the guard twice");
            }
        }

        private static void DisposedNightWindow(Action<bool, string> check)
        {
            int failures = 0;
            using (NightForm form = new NightForm(Evening, Evening.AddHours(10), new Settings(), delegate(Exception ex) { failures++; }))
            {
                form.Dispose();
                form.EnsureVisible();
                check(form.IsDisposed && !form.Visible && !form.IsHandleCreated, "EnsureVisible cannot resurrect a disposed night window");
                check(failures == 0, "Disposed window visibility check is a harmless no-op");
            }
        }
    }
}
