using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Bubliklyuk
{
    // Called only on the UI thread; the Forms timer keeps COM calls/disposal in
    // the same apartment. Dependencies let tests cover restoration without audio.
    internal sealed class AudioMute
    {
        private readonly IAttackAudioDevices devices;
        private readonly bool useTimer;
        private readonly Dictionary<string, DeviceState> saved = new Dictionary<string, DeviceState>(StringComparer.Ordinal);
        private System.Windows.Forms.Timer timer;
        private bool active, attack;

        internal AudioMute() : this(new CoreAudioDevices(), true) { }
        internal AudioMute(IAttackAudioDevices devices, bool useTimer) { this.devices = devices; this.useTimer = useTimer; }
        internal void Begin() { SetMode(false); }
        internal void BeginAttack() { SetMode(true); }
        internal bool HasPendingRestore { get { return !active && saved.Count != 0; } }

        private void SetMode(bool isAttack)
        {
            // A failed release from the preceding attack must not become the
            // next attack's "original" state.
            if (!active && saved.Count != 0)
            {
                Restore();
                foreach (DeviceState state in saved.Values)
                {
                    // A new active mode owns the endpoint again. Keep its
                    // unfinished target, but use the normal attack release order.
                    state.QuietMutePending = false;
                    state.Rebase = true;
                    foreach (SessionState session in state.Sessions.Values) session.Rebase = true;
                }
            }
            // Attack -> night retains the ORIGINAL snapshot until Restore().
            active = true;
            attack = isAttack;
            Refresh();
            UpdateTimer();
        }

        private void UpdateTimer()
        {
            if (!useTimer) return;
            if (!active && saved.Count == 0)
            {
                if (timer != null) { timer.Stop(); timer.Dispose(); timer = null; }
                return;
            }
            if (timer == null)
            {
                timer = new System.Windows.Forms.Timer();
                timer.Tick += delegate { Refresh(); };
            }
            timer.Interval = active ? 500 : 1000;
            timer.Start();
        }

        internal void Refresh()
        {
            if (!active)
            {
                if (saved.Count != 0) { RestorePass(); DiscardRestored(); }
                UpdateTimer();
                return;
            }
            IList<IAttackAudioDevice> current;
            try { current = devices.OpenActiveDevices(); }
            catch (Exception ex) { Diag.Log("AudioMute.EnumerateDevices", ex); return; }
            foreach (IAttackAudioDevice device in current)
            {
                bool retained = false;
                try
                {
                    DeviceState state;
                    if (!saved.TryGetValue(device.Id, out state))
                    {
                        state = new DeviceState(device);
                        saved.Add(device.Id, state);
                    }
                    else { ReplaceDevice(state, device); }
                    retained = true;
                    if (state.Rebase)
                    {
                        // Already released properties may have been changed by
                        // the user between attacks; only unfinished ones retain
                        // the preceding cycle's original.
                        if (!state.MuteChanged) state.Mute = device.Mute;
                        if (!state.VolumeChanged) state.Volume = device.Volume;
                        state.Rebase = false;
                    }
                    if (attack)
                    {
                        // Silence other sessions BEFORE unmuting the master.
                        if (!device.IsDefault)
                        {
                            // Release the former output even if its session list is unavailable.
                            try { UpdateSessions(state, true); }
                            finally { RestoreMaster(state); }
                            continue;
                        }
                        UpdateSessions(state, true);
                        float volume = device.Volume;
                        if (volume <= 0.0001f)
                        {
                            if (!state.VolumeChanged) state.Volume = volume;
                            state.VolumeChanged = true;
                            device.Volume = 0.25f;
                        }
                        if (device.Mute)
                        {
                            if (!state.MuteChanged) state.Mute = true;
                            state.MuteChanged = true;
                            device.Mute = false;
                        }
                    }
                    else if (!device.Mute) { state.MuteChanged = true; device.Mute = true; }
                }
                catch (Exception ex) { Diag.Log("AudioMute.Refresh", ex); }
                finally { if (!retained) Release(device); }
            }
        }

        private static bool UpdateSessions(DeviceState state, bool enforce)
        {
            IList<IAttackAudioSession> current = state.Device.OpenSessions();
            AudioSessionList nativeList = current as AudioSessionList;
            bool complete = nativeList == null || nativeList.Complete;
            // Identity is scoped to this endpoint. Two simultaneous instances
            // of one application may intentionally have different mute settings.
            HashSet<string> live = new HashSet<string>(StringComparer.Ordinal);
            foreach (IAttackAudioSession session in current)
                if (!session.IsExpired) live.Add(session.Id);
            foreach (IAttackAudioSession session in current)
            {
                bool retained = false;
                try
                {
                    // FxSound renders the mix on a second endpoint. Leave that
                    // session alone, but still mute individual sources on both devices.
                    if (session.IsFxSound) continue;
                    SessionState snapshot;
                    if (!state.Sessions.TryGetValue(session.Id, out snapshot))
                    {
                        snapshot = new SessionState(session);
                        InheritOriginal(state, snapshot, current, live);
                        // At release, touch only sessions whose inherited state
                        // belongs to us; an unrelated app may have appeared.
                        if (!enforce && !snapshot.Pending) continue;
                        state.Sessions.Add(session.Id, snapshot);
                    }
                    else
                    {
                        if (!Object.ReferenceEquals(snapshot.Session, session)) Release(snapshot.Session);
                        snapshot.Session = session;
                    }
                    retained = true;
                    if (enforce && snapshot.Rebase)
                    {
                        if (!snapshot.MuteChanged)
                        {
                            bool currentMute = session.Mute;
                            if (snapshot.Mute != currentMute) snapshot.MuteOwned = false;
                            snapshot.Mute = currentMute;
                        }
                        if (session.IsOwn && !snapshot.VolumeChanged)
                        {
                            float currentVolume = session.Volume;
                            if (snapshot.Volume != currentVolume) snapshot.VolumeOwned = false;
                            snapshot.Volume = currentVolume;
                        }
                        snapshot.Rebase = false;
                    }
                    // Expired external streams need no new mute. In particular,
                    // do not re-acquire a retired ancestor's transferred restore
                    // obligation when it happens to follow its successor in the list.
                    if (!enforce || (session.IsExpired && !session.IsOwn)) continue;
                    if (session.IsOwn && session.Volume <= 0.0001f)
                    {
                        snapshot.VolumeChanged = snapshot.VolumeOwned = true;
                        session.Volume = 1.0f;
                    }
                    bool desired = !session.IsOwn;
                    if (snapshot.Mute != desired || session.Mute != desired)
                        snapshot.MuteChanged = snapshot.MuteOwned = true;
                    if (session.Mute != desired) session.Mute = desired;
                }
                catch (Exception ex) { complete = false; Diag.Log("AudioMute.Session", ex); }
                finally { if (!retained) Release(session); }
            }
            return complete;
        }

        private static void InheritOriginal(DeviceState state, SessionState replacement,
            IList<IAttackAudioSession> current, HashSet<string> live)
        {
            if (String.IsNullOrEmpty(replacement.Identifier)) return;
            foreach (IAttackAudioSession session in current)
                if (session.Id != replacement.Session.Id && !session.IsExpired &&
                    session.SessionIdentifier == replacement.Identifier) return;

            List<SessionState> predecessors = new List<SessionState>();
            SessionState original = null;
            bool muteOwned = false, volumeOwned = false;
            foreach (KeyValuePair<string, SessionState> entry in state.Sessions)
            {
                SessionState candidate = entry.Value;
                if (live.Contains(entry.Key) || candidate.Identifier != replacement.Identifier ||
                    candidate.IsOwn != replacement.IsOwn) continue;
                // Ambiguous histories must not unmute an intentionally muted
                // instance. Instance identity always wins while it is present.
                if (original != null && (original.Mute != candidate.Mute ||
                    (replacement.IsOwn && original.Volume != candidate.Volume))) return;
                original = candidate;
                predecessors.Add(candidate);
                muteOwned |= candidate.MuteOwned;
                volumeOwned |= candidate.VolumeOwned;
            }
            if (original == null) return;
            // Rendering-session mute/volume persist across new instances:
            // https://learn.microsoft.com/windows/win32/coreaudio/audio-sessions
            // Carry ownership only from an unambiguous retired instance, never
            // by executable name/PID or across different output endpoints.
            if (muteOwned)
            {
                bool inherited = replacement.Mute != original.Mute;
                replacement.Mute = original.Mute;
                replacement.MuteOwned = true;
                replacement.MuteChanged = inherited;
                foreach (SessionState predecessor in predecessors) predecessor.MuteChanged = false;
            }
            if (volumeOwned && (replacement.Volume == 1.0f || replacement.Volume == original.Volume))
            {
                bool inherited = replacement.Volume != original.Volume;
                replacement.Volume = original.Volume;
                replacement.VolumeOwned = true;
                replacement.VolumeChanged = inherited;
                foreach (SessionState predecessor in predecessors) predecessor.VolumeChanged = false;
            }
        }

        internal void RestoreKeepingMuted()
        {
            // Repeated release must not re-acquire a mute the user has already
            // cleared. Only the transition from an active mode changes targets.
            if (active)
            {
                if (!attack) Refresh(); // Include outputs added since the last night tick.
                foreach (DeviceState state in saved.Values)
                {
                    state.Mute = true;
                    state.MuteChanged = true;
                    state.QuietMutePending = true;
                }
            }
            Restore();
        }

        internal void Restore()
        {
            active = false;
            if (timer != null) timer.Stop();
            // Re-enumerate on BOTH attempts: retrying an invalid COM handle
            // twice cannot recover a replaced session or a reconnected device.
            RestorePass();
            RestorePass();
            DiscardRestored();
            UpdateTimer();
        }

        private void RestorePass()
        {
            if (saved.Count == 0) return;
            foreach (DeviceState state in saved.Values) state.RestoreEnumerated = false;
            IList<IAttackAudioDevice> current = null;
            try { current = devices.OpenActiveDevices(); }
            catch (Exception ex) { Diag.Log("AudioMute.Restore.EnumerateDevices", ex); }
            if (current != null)
            {
                foreach (IAttackAudioDevice device in current)
                {
                    DeviceState state;
                    if (!saved.TryGetValue(device.Id, out state)) { Release(device); continue; }
                    ReplaceDevice(state, device);
                    try { state.RestoreEnumerated = UpdateSessions(state, false); }
                    catch (Exception ex) { Diag.Log("AudioMute.Restore.EnumerateSessions", ex); }
                }
            }
            foreach (DeviceState state in saved.Values)
            {
                // Morning release must establish silence before restoring any
                // volume or app session. Once confirmed, release this property
                // permanently: later retries must respect a user's manual unmute.
                if (state.QuietMutePending)
                {
                    if (!TryRestore(delegate
                    {
                        state.Device.Mute = true;
                        return state.Device.Mute;
                    })) continue;
                    state.QuietMutePending = false;
                    state.MuteChanged = false;
                }
                // Restore original volume/mute before releasing the other sessions.
                RestoreMaster(state);
                foreach (SessionState session in state.Sessions.Values)
                {
                    if (session.VolumeChanged && TryRestore(delegate
                    {
                        session.Session.Volume = session.Volume;
                        return Near(session.Session.Volume, session.Volume);
                    })) session.VolumeChanged = false;
                    if (session.MuteChanged && TryRestore(delegate
                    {
                        session.Session.Mute = session.Mute;
                        return session.Session.Mute == session.Mute;
                    })) session.MuteChanged = false;
                }
            }
        }

        private static void RestoreMaster(DeviceState state)
        {
            if (state.VolumeChanged && TryRestore(delegate
            {
                state.Device.Volume = state.Volume;
                return Near(state.Device.Volume, state.Volume);
            })) state.VolumeChanged = false;
            if (state.MuteChanged && TryRestore(delegate
            {
                state.Device.Mute = state.Mute;
                return state.Device.Mute == state.Mute;
            })) state.MuteChanged = false;
        }

        private void DiscardRestored()
        {
            bool hadSaved = saved.Count != 0;
            List<string> completedDevices = new List<string>();
            foreach (KeyValuePair<string, DeviceState> entry in saved)
            {
                DeviceState state = entry.Value;
                // Successful writes to an old handle do not prove that a
                // replacement session was released if enumeration failed.
                if (!state.RestoreEnumerated) continue;
                List<string> completedSessions = new List<string>();
                foreach (KeyValuePair<string, SessionState> session in state.Sessions)
                    if (!session.Value.Pending) { Release(session.Value.Session); completedSessions.Add(session.Key); }
                foreach (string id in completedSessions) state.Sessions.Remove(id);
                if (!state.MuteChanged && !state.VolumeChanged && state.Sessions.Count == 0)
                {
                    Release(state.Device);
                    completedDevices.Add(entry.Key);
                }
            }
            foreach (string id in completedDevices) saved.Remove(id);
            if (hadSaved && saved.Count == 0) Diag.Info("AudioMute.Restore: complete; no pending audio changes.");
        }

        private static bool TryRestore(Func<bool> restore)
        {
            try
            {
                if (restore()) return true;
                Diag.Info("AudioMute.Restore: state read-back differs; keeping original for retry.");
            }
            catch (Exception ex) { Diag.Log("AudioMute.Restore", ex); }
            return false;
        }

        private static bool Near(float first, float second) { return Math.Abs(first - second) <= 0.0001f; }

        private static void ReplaceDevice(DeviceState state, IAttackAudioDevice device)
        {
            if (!Object.ReferenceEquals(state.Device, device)) Release(state.Device);
            state.Device = device;
        }

        private static void Release(IDisposable value)
        {
            try { value.Dispose(); }
            catch (Exception ex) { Diag.Log("AudioMute.Dispose", ex); }
        }

        private sealed class DeviceState
        {
            internal IAttackAudioDevice Device;
            internal bool Mute;
            internal float Volume;
            internal bool MuteChanged, VolumeChanged, RestoreEnumerated, Rebase, QuietMutePending;
            internal readonly Dictionary<string, SessionState> Sessions = new Dictionary<string, SessionState>(StringComparer.Ordinal);
            internal DeviceState(IAttackAudioDevice device) { Mute = device.Mute; Volume = device.Volume; Device = device; }
        }

        private sealed class SessionState
        {
            internal IAttackAudioSession Session;
            internal readonly string Identifier;
            internal readonly bool IsOwn;
            internal bool Mute;
            internal float Volume;
            internal bool MuteChanged, VolumeChanged, MuteOwned, VolumeOwned, Rebase;
            internal bool Pending { get { return MuteChanged || VolumeChanged; } }
            internal SessionState(IAttackAudioSession session)
            {
                Mute = session.Mute; Volume = session.IsOwn ? session.Volume : 0; Session = session;
                Identifier = session.SessionIdentifier; IsOwn = session.IsOwn;
            }
        }
    }

    internal interface IAttackAudioDevices { IList<IAttackAudioDevice> OpenActiveDevices(); }
    internal interface IAttackAudioDevice : IDisposable
    {
        string Id { get; }
        bool IsDefault { get; }
        bool Mute { get; set; }
        float Volume { get; set; }
        IList<IAttackAudioSession> OpenSessions();
    }
    internal interface IAttackAudioSession : IDisposable
    {
        string Id { get; }
        string SessionIdentifier { get; }
        bool IsExpired { get; }
        bool IsOwn { get; }
        bool IsFxSound { get; }
        bool Mute { get; set; }
        float Volume { get; set; }
    }

    // A partial native enumeration is useful during an attack but cannot prove
    // that all replacement instances were inspected when releasing the mute.
    internal sealed class AudioSessionList : List<IAttackAudioSession>
    {
        internal bool Complete = true;
    }

    internal sealed class CoreAudioDevices : IAttackAudioDevices
    {
        public IList<IAttackAudioDevice> OpenActiveDevices()
        {
            List<IAttackAudioDevice> result = new List<IAttackAudioDevice>();
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection collection = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
                string defaultId = DefaultAudioOutput.EndpointId(enumerator);
                Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(0, 1, out collection));
                uint count;
                Marshal.ThrowExceptionForHR(collection.GetCount(out count));
                for (uint index = 0; index < count; index++)
                {
                    IMMDevice device = null;
                    try
                    {
                        Marshal.ThrowExceptionForHR(collection.Item(index, out device));
                        string id;
                        Marshal.ThrowExceptionForHR(device.GetId(out id));
                        result.Add(new CoreAudioDevice(device, id, String.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase)));
                    }
                    catch (Exception ex) { Diag.Log("AudioMute.OpenDevice", ex); }
                    finally { Release(device); }
                }
                return result;
            }
            catch
            {
                foreach (IAttackAudioDevice device in result) device.Dispose();
                throw;
            }
            finally { Release(collection); Release(enumerator); }
        }

        internal static void Release(object value)
        {
            if (value == null) return;
            try { if (Marshal.IsComObject(value)) Marshal.ReleaseComObject(value); }
            catch (Exception ex) { Diag.Log("AudioMute.Release", ex); }
        }
    }

    internal sealed class CoreAudioDevice : IAttackAudioDevice
    {
        private IAudioEndpointVolume endpoint;
        private IAudioSessionManager2 sessions;
        public string Id { get; private set; }
        public bool IsDefault { get; private set; }

        internal CoreAudioDevice(IMMDevice device, string id, bool isDefault)
        {
            Id = id; IsDefault = isDefault;
            object volume = null, manager = null;
            try
            {
                Guid volumeId = typeof(IAudioEndpointVolume).GUID, managerId = typeof(IAudioSessionManager2).GUID;
                Marshal.ThrowExceptionForHR(device.Activate(ref volumeId, 23, IntPtr.Zero, out volume));
                endpoint = (IAudioEndpointVolume)volume;
                Marshal.ThrowExceptionForHR(device.Activate(ref managerId, 23, IntPtr.Zero, out manager));
                sessions = (IAudioSessionManager2)manager;
            }
            catch { CoreAudioDevices.Release(volume); CoreAudioDevices.Release(manager); throw; }
        }

        public bool Mute
        {
            get { bool value; Marshal.ThrowExceptionForHR(endpoint.GetMute(out value)); return value; }
            set { Guid context = Guid.Empty; Marshal.ThrowExceptionForHR(endpoint.SetMute(value, ref context)); }
        }
        public float Volume
        {
            get { float value; Marshal.ThrowExceptionForHR(endpoint.GetMasterVolumeLevelScalar(out value)); return value; }
            set { Guid context = Guid.Empty; Marshal.ThrowExceptionForHR(endpoint.SetMasterVolumeLevelScalar(value, ref context)); }
        }

        public IList<IAttackAudioSession> OpenSessions()
        {
            AudioSessionList result = new AudioSessionList();
            IAudioSessionEnumerator list = null;
            try
            {
                // Create this process's default session before playback, so persisted
                // per-app mute/zero volume cannot swallow the start of the introduction.
                IAudioSessionControl own = null;
                try
                {
                    Marshal.ThrowExceptionForHR(sessions.GetAudioSessionControl(IntPtr.Zero, 0, out own));
                    result.Add(new CoreAudioSession(own, true));
                    own = null;
                }
                finally { CoreAudioDevices.Release(own); }
                string ownId = result[0].Id;
                Marshal.ThrowExceptionForHR(sessions.GetSessionEnumerator(out list));
                int count;
                Marshal.ThrowExceptionForHR(list.GetCount(out count));
                for (int index = 0; index < count; index++)
                {
                    IAudioSessionControl control = null;
                    try
                    {
                        Marshal.ThrowExceptionForHR(list.GetSession(index, out control));
                        CoreAudioSession session = new CoreAudioSession(control, false);
                        control = null;
                        if (session.Id == ownId) session.Dispose();
                        else result.Add(session);
                    }
                    catch (Exception ex) { result.Complete = false; Diag.Log("AudioMute.OpenSession", ex); }
                    finally { CoreAudioDevices.Release(control); }
                }
                return result;
            }
            catch
            {
                foreach (IAttackAudioSession session in result) session.Dispose();
                throw;
            }
            finally { CoreAudioDevices.Release(list); }
        }

        public void Dispose()
        {
            CoreAudioDevices.Release(sessions); sessions = null;
            CoreAudioDevices.Release(endpoint); endpoint = null;
        }
    }

    internal static class FxSoundRoute
    {
        // Query the session owner, never the editable mixer display name.
        // PROCESS_QUERY_LIMITED_INFORMATION works across 32/64-bit processes.
        [DllImport("kernel32.dll")]
        private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags,
            System.Text.StringBuilder path, ref int length);
        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        internal static bool Matches(uint pid, string identifier)
        {
            if (pid != 0)
            {
                IntPtr handle = OpenProcess(0x1000, false, pid);
                if (handle != IntPtr.Zero)
                {
                    try
                    {
                        int length = 1024;
                        var path = new System.Text.StringBuilder(length);
                        if (QueryFullProcessImageName(handle, 0, path, ref length))
                            return IsImage(path.ToString());
                    }
                    finally { CloseHandle(handle); }
                }
            }
            // Some inaccessible or inactive streams only expose a session ID.
            if (String.IsNullOrEmpty(identifier)) return false;
            int separator = identifier.IndexOf('|');
            if (separator < 0) return false;
            int end = identifier.IndexOf('%', separator + 1);
            if (end < 0) end = identifier.Length;
            return IsImage(identifier.Substring(separator + 1, end - separator - 1));
        }

        internal static bool IsImage(string path)
        {
            return path != null && path.EndsWith(@"\FxSound.exe", StringComparison.OrdinalIgnoreCase);
        }
    }

    internal sealed class CoreAudioSession : IAttackAudioSession
    {
        private IAudioSessionControl control;
        private ISimpleAudioVolume volume;
        private static readonly uint ProcessId = (uint)Process.GetCurrentProcess().Id;
        public string Id { get; private set; }
        public string SessionIdentifier { get; private set; }
        public bool IsExpired { get; private set; }
        public bool IsOwn { get; private set; }
        public bool IsFxSound { get; private set; }
        internal CoreAudioSession(IAudioSessionControl control, bool own)
        {
            IAudioSessionControl2 details = (IAudioSessionControl2)control;
            uint processId; string id, identifier; int state;
            Marshal.ThrowExceptionForHR(details.GetProcessId(out processId));
            Marshal.ThrowExceptionForHR(details.GetSessionInstanceIdentifier(out id));
            Marshal.ThrowExceptionForHR(details.GetSessionIdentifier(out identifier));
            Marshal.ThrowExceptionForHR(details.GetState(out state));
            volume = (ISimpleAudioVolume)control;
            this.control = control;
            Id = id;
            SessionIdentifier = identifier;
            IsExpired = state == 2;
            IsOwn = own || processId == ProcessId;
            IsFxSound = !IsOwn && FxSoundRoute.Matches(processId, identifier);
        }
        public bool Mute
        {
            get { bool value; Marshal.ThrowExceptionForHR(volume.GetMute(out value)); return value; }
            set { Guid context = Guid.Empty; Marshal.ThrowExceptionForHR(volume.SetMute(value, ref context)); }
        }
        public float Volume
        {
            get { float value; Marshal.ThrowExceptionForHR(volume.GetMasterVolume(out value)); return value; }
            set { Guid context = Guid.Empty; Marshal.ThrowExceptionForHR(volume.SetMasterVolume(value, ref context)); }
        }
        public void Dispose()
        {
            // Both interfaces belong to the SAME RCW; release its owned reference once.
            volume = null;
            CoreAudioDevices.Release(control); control = null;
        }
    }

    // Exact Windows SDK vtable order, including inherited slots before new methods:
    // https://raw.githubusercontent.com/microsoft/win32metadata/main/generation/WinSDK/RecompiledIdlHeaders/um/audiopolicy.h
    // https://raw.githubusercontent.com/microsoft/win32metadata/main/generation/WinSDK/RecompiledIdlHeaders/um/mmdeviceapi.h
    // https://raw.githubusercontent.com/microsoft/win32metadata/main/generation/WinSDK/RecompiledIdlHeaders/um/Audioclient.h
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(IntPtr sessionGuid, uint flags, out IAudioSessionControl control);
        [PreserveSig] int GetSimpleAudioVolume(IntPtr sessionGuid, uint flags, out ISimpleAudioVolume volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator enumerator);
        [PreserveSig] int RegisterSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterSessionNotification(IntPtr notification);
        [PreserveSig] int RegisterDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string sessionId, IntPtr notification);
        [PreserveSig] int UnregisterDuckNotification(IntPtr notification);
    }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, out IAudioSessionControl control);
    }
    [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionControl
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string value);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string value, ref Guid context);
        [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string value);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string value, ref Guid context);
        [PreserveSig] int GetGroupingParam(out Guid value);
        [PreserveSig] int SetGroupingParam(ref Guid value, ref Guid context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr notification);
    }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string value);
        [PreserveSig] int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string value, ref Guid context);
        [PreserveSig] int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string value);
        [PreserveSig] int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string value, ref Guid context);
        [PreserveSig] int GetGroupingParam(out Guid value);
        [PreserveSig] int SetGroupingParam(ref Guid value, ref Guid context);
        [PreserveSig] int RegisterAudioSessionNotification(IntPtr notification);
        [PreserveSig] int UnregisterAudioSessionNotification(IntPtr notification);
        [PreserveSig] int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string value);
        [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string value);
        [PreserveSig] int GetProcessId(out uint processId);
        [PreserveSig] int IsSystemSoundsSession();
        [PreserveSig] int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
    }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float volume, ref Guid context);
        [PreserveSig] int GetMasterVolume(out float volume);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }
}
