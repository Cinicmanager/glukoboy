using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Bubliklyuk
{
    internal sealed class NightWindowState
    {
        internal bool Exists, Visible, Minimized, FillsScreen, TopMost, Foreground;
        internal bool? Cloaked;
        internal string ProbeError;
        internal bool NeedsNewWindow { get { return !Exists || Cloaked == true; } }
        internal bool NeedsRestore
        {
            get { return NeedsNewWindow || !Visible || Minimized || !FillsScreen || !TopMost || !Foreground || Cloaked == null; }
        }
        internal string Describe()
        {
            return "exists=" + Exists + "; visible=" + Visible + "; minimized=" + Minimized +
                "; cloaked=" + (Cloaked.HasValue ? Cloaked.Value.ToString() : "unknown") +
                "; full_screen=" + FillsScreen + "; topmost=" + TopMost + "; foreground=" + Foreground +
                (String.IsNullOrEmpty(ProbeError) ? "" : "; probe=" + ProbeError);
        }
    }

    internal enum NightRepair { None, Restore, Recreate }

    internal sealed class NightGuardResult
    {
        internal NightWindowState Before, After;
        internal NightRepair Repair;
        internal bool Cancelled;
        internal Exception Error;
    }

    internal sealed class NightVisibilityGuard
    {
        // Shared by night screens and unfinished daytime attacks; only the
        // owner decides whether to recreate a form or its existing HWND.
        internal const long IntervalMilliseconds = 20000;
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long nextCheck;

        internal void Reset() { clock.Restart(); nextCheck = 0; }
        internal NightGuardResult Check(Func<bool> enabled, Func<NightWindowState> read, Action restore, Action recreate)
        {
            return CheckAt(clock.ElapsedMilliseconds, enabled, read, restore, recreate);
        }
        // Clock and operations are injected so checks never need a real lock screen.
        internal NightGuardResult CheckAt(long elapsed, Func<bool> enabled, Func<NightWindowState> read, Action restore, Action recreate)
        {
            if (elapsed < nextCheck || !enabled()) return null;
            nextCheck = elapsed + IntervalMilliseconds;
            NightGuardResult result = new NightGuardResult();
            try
            {
                result.Before = read();
                result.After = result.Before;
                if (!enabled()) { result.Cancelled = true; return result; }
                if (result.Before.NeedsNewWindow)
                {
                    result.Repair = NightRepair.Recreate;
                    recreate();
                }
                else if (result.Before.NeedsRestore)
                {
                    result.Repair = NightRepair.Restore;
                    restore();
                }
                else return result;

                if (!enabled()) { result.Cancelled = true; return result; }
                result.After = read();
                // At most one replacement. Foreground denial alone must never
                // create a loop of new windows or override a parent skip.
                if (result.Repair == NightRepair.Restore && result.After.NeedsNewWindow)
                {
                    if (!enabled()) { result.Cancelled = true; return result; }
                    result.Repair = NightRepair.Recreate;
                    recreate();
                    if (!enabled()) { result.Cancelled = true; return result; }
                    result.After = read();
                }
            }
            catch (Exception error) { result.Error = error; }
            return result;
        }
    }

    internal static class NightWindowNative
    {
        private const int DwmwaCloaked = 14;
        private const int GwlExStyle = -20;
        private const int WsExTopmost = 8;
        private static readonly IntPtr HwndTopmost = new IntPtr(-1);

        internal static NightWindowState Read(IntPtr handle, Rectangle screen)
        {
            NightWindowState state = new NightWindowState();
            state.Exists = handle != IntPtr.Zero && IsWindow(handle);
            if (!state.Exists) return state;
            state.Visible = IsWindowVisible(handle);
            state.Minimized = IsIconic(handle);
            state.TopMost = (GetWindowLong(handle, GwlExStyle) & WsExTopmost) != 0;
            state.Foreground = GetForegroundWindow() == handle;
            NativeRect bounds;
            if (GetWindowRect(handle, out bounds))
                state.FillsScreen = bounds.Left == screen.Left && bounds.Top == screen.Top &&
                    bounds.Right == screen.Right && bounds.Bottom == screen.Bottom;
            else state.ProbeError = "GetWindowRect=" + Marshal.GetLastWin32Error();
            try
            {
                int cloak;
                int result = DwmGetWindowAttribute(handle, DwmwaCloaked, out cloak, sizeof(int));
                if (result >= 0) state.Cloaked = cloak != 0;
                else state.ProbeError = "DWM HRESULT=" + result;
            }
            catch (DllNotFoundException) { state.ProbeError = "DWM unavailable"; }
            catch (EntryPointNotFoundException) { state.ProbeError = "DWM entry unavailable"; }
            return state;
        }
        internal static bool Raise(IntPtr handle)
        {
            // Reassert native Z order even if WinForms.TopMost is already true.
            // This changes only our window; Windows still controls activation.
            return SetWindowPos(handle, HwndTopmost, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { internal int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool GetWindowRect(IntPtr window, out NativeRect rectangle);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    }
}
