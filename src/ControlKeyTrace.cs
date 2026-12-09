using System;
using System.IO;
using System.Windows.Forms;

namespace Bubliklyuk
{
    // Opt-in diagnostics of our own WinForms message queue. No keyboard hooks,
    // WM_CHAR, text fields, clipboard, or messages belonging to other programs.
    internal sealed class ControlKeyTrace : IMessageFilter
    {
        internal const string MarkerName = "diagnostic-keys.enabled";

        internal static ControlKeyTrace InstallIfEnabled()
        {
            try
            {
                if (!File.Exists(Settings.FilePath(MarkerName))) return null;
                ControlKeyTrace trace = new ControlKeyTrace();
                Application.AddMessageFilter(trace);
                Diag.Info("diagnostics: own-window control-key trace enabled; text keys excluded");
                return trace;
            }
            catch (Exception error) { Diag.Log("ControlKeyTrace.Install", error); return null; }
        }

        internal static string Describe(int message, int virtualKey, long flags, Keys modifiers, bool ownFocusedWindow)
        {
            if (!ownFocusedWindow) return null;
            bool down = message == 0x0100 || message == 0x0104;
            bool up = message == 0x0101 || message == 0x0105;
            if (!down && !up) return null; // Never read WM_CHAR / WM_UNICHAR.
            if (down && (flags & (1L << 30)) != 0) return null; // Held-key autorepeat.
            Keys key = (Keys)virtualKey;
            string name = null;
            if (key >= Keys.F1 && key <= Keys.F12) name = key.ToString();
            else switch (key)
            {
                case Keys.Back: name = "Backspace"; break;
                case Keys.Tab: name = "Tab"; break;
                case Keys.Return: name = "Enter"; break;
                case Keys.Escape: name = "Esc"; break;
                case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey: name = "Shift"; break;
                case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey: name = "Ctrl"; break;
                case Keys.Menu: case Keys.LMenu: case Keys.RMenu: name = "Alt"; break;
                case Keys.LWin: case Keys.RWin: name = "Win"; break;
                case Keys.Prior: case Keys.Next: case Keys.Home: case Keys.End:
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down:
                case Keys.Insert: case Keys.Delete: case Keys.Pause: case Keys.Capital:
                case Keys.NumLock: case Keys.Scroll: case Keys.Apps: case Keys.Snapshot:
                    name = key.ToString(); break;
            }
            if (name == null) return null;
            return (down ? "down " : "up ") + name + "; modifiers=" +
                ((modifiers & Keys.Control) != 0 ? "Ctrl " : "") +
                ((modifiers & Keys.Alt) != 0 ? "Alt " : "") +
                ((modifiers & Keys.Shift) != 0 ? "Shift" : "");
        }

        public bool PreFilterMessage(ref Message message)
        {
            try
            {
                Control control = Control.FromChildHandle(message.HWnd);
                Form form = control == null ? null : control.FindForm();
                bool own = (form is AttackForm || form is NightForm || form is SchoolForm) && form.Visible && form.ContainsFocus;
                string detail = Describe(message.Msg, unchecked((int)message.WParam.ToInt64()), message.LParam.ToInt64(), Control.ModifierKeys, own);
                if (detail != null) Diag.Info("control-key: " + form.GetType().Name + "; " + detail);
            }
            catch (Exception error) { Diag.Log("ControlKeyTrace.Message", error); }
            return false; // Observation never consumes or changes input.
        }
    }
}
