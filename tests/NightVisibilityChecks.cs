using System;
using System.Drawing;

namespace Bubliklyuk
{
    internal static class NightVisibilityChecks
    {
        private static NightWindowState Healthy()
        {
            return new NightWindowState { Exists = true, Visible = true, Minimized = false,
                FillsScreen = true, TopMost = true, Foreground = true, Cloaked = false };
        }
        internal static void Run(Action<bool, string> check)
        {
            NightVisibilityGuard guard = new NightVisibilityGuard();
            int reads = 0, restores = 0, recreates = 0;
            bool enabled = true;
            NightWindowState state = Healthy();
            Func<bool> active = delegate { return enabled; };
            Func<NightWindowState> read = delegate { reads++; return state; };
            Action restore = delegate { restores++; state = Healthy(); };
            Action recreate = delegate { recreates++; state = Healthy(); };
            NightGuardResult result = guard.CheckAt(0, active, read, restore, recreate);
            check(result != null && result.Repair == NightRepair.None && reads == 1, "Night is inspected immediately on entry");
            check(guard.CheckAt(19999, active, read, restore, recreate) == null && reads == 1, "No repeated visibility probe before twenty seconds");
            check(guard.CheckAt(20000, active, read, restore, recreate) != null && reads == 2, "Visibility check becomes due at twenty seconds");
            check(guard.CheckAt(20000, active, read, restore, recreate) == null, "Duplicate heartbeat does not repeat the audit");

            foreach (string problem in new string[] { "hidden", "minimized", "offscreen", "not-topmost", "not-foreground", "unknown-cloak" })
            {
                guard.Reset(); state = Healthy(); reads = restores = recreates = 0;
                if (problem == "hidden") state.Visible = false;
                if (problem == "minimized") state.Minimized = true;
                if (problem == "offscreen") state.FillsScreen = false;
                if (problem == "not-topmost") state.TopMost = false;
                if (problem == "not-foreground") state.Foreground = false;
                if (problem == "unknown-cloak") { state.Cloaked = null; state.ProbeError = "injected unsupported DWM"; }
                result = guard.CheckAt(0, active, read, restore, recreate);
                check(result.Repair == NightRepair.Restore && restores == 1 && recreates == 0, "Ordinary own-window repair: " + problem);
                check(reads == 2 && !result.After.NeedsRestore, "Re-probe verifies repaired window: " + problem);
            }
            foreach (string problem in new string[] { "destroyed", "cloaked" })
            {
                guard.Reset(); state = Healthy(); reads = restores = recreates = 0;
                if (problem == "destroyed") state.Exists = false; else state.Cloaked = true;
                result = guard.CheckAt(0, active, read, restore, recreate);
                check(result.Repair == NightRepair.Recreate && recreates == 1 && restores == 0 && reads == 2,
                    "Missing or cloaked own window is replaced once: " + problem);
                check(!result.After.NeedsRestore, "Replacement is inspected: " + problem);
            }

            guard.Reset(); state = Healthy(); state.Foreground = false; reads = restores = recreates = 0;
            result = guard.CheckAt(0, active, read, delegate { restores++; }, recreate);
            check(result.After.Foreground == false && recreates == 0 && restores == 1 && reads == 2,
                "Denied foreground activation is visible in result and never loops through replacements");
            check(guard.CheckAt(19999, active, read, restore, recreate) == null, "Failed activation respects twenty-second retry boundary");

            guard.Reset(); state = Healthy(); state.Visible = false; reads = restores = recreates = 0;
            result = guard.CheckAt(0, active, read, delegate { restores++; state.Cloaked = true; }, recreate);
            check(restores == 1 && recreates == 1 && reads == 3 && !result.After.NeedsRestore,
                "Cloaking detected after repair causes one bounded replacement and verification");
            guard.Reset(); state = Healthy(); state.Cloaked = true; reads = restores = recreates = 0;
            result = guard.CheckAt(0, active, read, restore, delegate { recreates++; });
            check(recreates == 1 && reads == 2 && result.After.Cloaked == true, "Persisting cloak never creates an unbounded replacement loop");

            guard.Reset(); reads = restores = recreates = 0; enabled = false;
            check(guard.CheckAt(0, active, read, restore, recreate) == null && reads == 0,
                "Morning boundary or parent skip prevents any visibility work");
            enabled = true; state = Healthy(); state.Visible = false;
            result = guard.CheckAt(0, active, delegate { reads++; enabled = false; return state; }, restore, recreate);
            check(result.Cancelled && restores == 0 && recreates == 0, "Schedule is checked again after the probe before repair");
            guard.Reset(); enabled = true; state = Healthy(); state.Visible = false; reads = restores = recreates = 0;
            result = guard.CheckAt(0, active, read, delegate { restores++; enabled = false; }, recreate);
            check(result.Cancelled && reads == 1 && recreates == 0, "Morning or skip arriving during repair prevents another probe/replacement");

            guard.Reset(); enabled = true; reads = 0;
            result = guard.CheckAt(0, active, delegate { reads++; throw new InvalidOperationException("injected probe failure"); }, restore, recreate);
            check(result.Error != null && result.Repair == NightRepair.None, "Probe failure does not close the night or trigger a replacement");
            check(guard.CheckAt(19999, active, read, restore, recreate) == null && reads == 1, "Probe exceptions are throttled too");
            guard.Reset(); state = Healthy(); state.Visible = false;
            result = guard.CheckAt(0, active, read, delegate { throw new InvalidOperationException("injected restoration failure"); }, recreate);
            check(result.Error != null, "Repair exception is returned without escaping the guard");

            NightWindowState missing = NightWindowNative.Read(IntPtr.Zero, new Rectangle(0, 0, 100, 100));
            check(!missing.Exists && missing.NeedsNewWindow, "Zero HWND is checked without creating or changing any real window");
            DateTime evening = new DateTime(2026, 12, 5, 21, 0, 0);
            using (NightForm form = new NightForm(evening, evening.AddHours(10), new Settings(), delegate(Exception error) { }))
            {
                check(!form.InspectVisibility().Exists && !form.IsHandleCreated && !form.Visible,
                    "Inspecting an unshown form cannot create a lock-screen handle");
                form.Dispose();
                check(!form.InspectVisibility().Exists, "Disposed night is reported absent without resurrection");
            }
        }
    }
}
