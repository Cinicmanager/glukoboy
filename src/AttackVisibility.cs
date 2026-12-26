using System;
using System.Drawing;
using System.Windows.Forms;

namespace Bubliklyuk
{
    internal sealed partial class AttackForm
    {
        private bool attackShown;
        internal bool MixerMode { get; private set; }

        internal void SetMixerMode(bool enabled)
        {
            if (MixerMode == enabled) return;
            MixerMode = enabled;
            if (enabled)
            {
                StopTimers();
                TopMost = false;
                Hide();
            }
            else
            {
                animationTimer.Start();
                focusTimer.Start();
            }
        }
        private bool recoveringVisibility;

        internal bool HasWon { get { return completed >= taskCount; } }
        internal bool CanRecoverVisibility { get { return !stopping && !IsDisposed && !Disposing && !HasWon; } }

        internal NightWindowState InspectVisibility()
        {
            if (!CanRecoverVisibility || !IsHandleCreated) return new NightWindowState();
            return NightWindowNative.Read(Handle, Screen.PrimaryScreen.Bounds);
        }

        internal void EnsureVisible()
        {
            if (MixerMode || !CanRecoverVisibility) return;
            int selectionStart = answer.SelectionStart, selectionLength = answer.SelectionLength;
            bool wasRecovering = recoveringVisibility;
            recoveringVisibility = true;
            try
            {
                if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
                Rectangle expected = Screen.PrimaryScreen.Bounds;
                if (Bounds != expected) Bounds = expected;
                if (!Visible) Show();
                if (MixerMode || !CanRecoverVisibility) return;
                ResumeDictation();
                TopMost = true;
                if (!NightWindowNative.Raise(Handle)) Diag.Info("attack: could not restore native window order");
                ForceFocus();
            }
            // A denied activation or failed restore is retried by the guard; it
            // must not release the attack, its progress, or application audio.
            catch (Exception ex) { Diag.Log("AttackForm.EnsureVisible", ex); }
            finally
            {
                RestoreAnswerSelection(selectionStart, selectionLength);
                recoveringVisibility = wasRecovering;
            }
        }

        internal void RecreateWindow()
        {
            if (MixerMode || !CanRecoverVisibility) return;
            try
            {
                RecreateWindowHandle();
                EnsureVisible();
            }
            catch (Exception ex) { Diag.Log("AttackForm.RecreateWindow", ex); }
        }

        private void RecreateWindowHandle()
        {
            if (MixerMode || !CanRecoverVisibility) return;
            int selectionStart = answer.SelectionStart, selectionLength = answer.SelectionLength;
            bool wasRecovering = recoveringVisibility;
            recoveringVisibility = true;
            try
            {
                // Keep this form, exercise, choice round and controls. Only the
                // native window is replaced to leave a cloaked desktop window.
                RecreateHandle();
                if (!IsHandleCreated) CreateHandle();
            }
            finally
            {
                RestoreAnswerSelection(selectionStart, selectionLength);
                recoveringVisibility = wasRecovering;
            }
        }

        private void RestoreAnswerSelection(int start, int length)
        {
            if (answer.IsDisposed) return;
            try { answer.Select(start, length); }
            catch (Exception ex) { Diag.Log("AttackForm.RestoreAnswerSelection", ex); }
        }
    }
}
