using System;
using System.Windows.Forms;

namespace Bubliklyuk
{
    internal static class ControlKeyTraceChecks
    {
        internal static void Run(Action<bool, string> check)
        {
            foreach (Keys key in new Keys[] { Keys.A, Keys.Z, Keys.D0, Keys.D9, Keys.NumPad0, Keys.NumPad9, Keys.Space, Keys.OemPeriod, Keys.OemQuestion })
                foreach (Keys modifiers in new Keys[] { Keys.None, Keys.Control, Keys.Alt, Keys.Shift, Keys.Control | Keys.Alt })
                    check(ControlKeyTrace.Describe(0x100, (int)key, 0, modifiers, true) == null, "Never record letters, digits or punctuation, even with modifiers");
            check(ControlKeyTrace.Describe(0x102, (int)'x', 0, Keys.None, true) == null, "Character messages never enter the log");
            check(ControlKeyTrace.Describe(0x100, (int)Keys.Escape, 0, Keys.None, false) == null, "Outside focused game windows no events are recorded");
            check(ControlKeyTrace.Describe(0x100, (int)Keys.Escape, 1L << 30, Keys.None, true) == null, "Held-key autorepeat is suppressed");
            check(ControlKeyTrace.Describe(0x104, (int)Keys.F4, 0, Keys.Alt, true) == "down F4; modifiers=Alt ", "Alt-F4 is diagnostic, not discarded as text");
            check(ControlKeyTrace.Describe(0x101, (int)Keys.Tab, 0, Keys.Control, true) == "up Tab; modifiers=Ctrl ", "Release and modifiers remain distinguishable");
            Message message = Message.Create(IntPtr.Zero, 0x100, new IntPtr((int)Keys.Escape), IntPtr.Zero);
            check(!new ControlKeyTrace().PreFilterMessage(ref message), "Filter never blocks input");
        }
    }
}
