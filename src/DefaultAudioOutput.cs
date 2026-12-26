using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Bubliklyuk
{
    // Wave device numbers can be reused after unplugging a USB device.
    // Always compare endpoint identities, even if the wave index stayed the same.
    internal static class DefaultAudioOutput
    {
        internal static string EndpointId(IMMDeviceEnumerator enumerator)
        {
            // eRender: ordinary Windows output first, multimedia fallback, never communications.
            for (int role = 0; role <= 1; role++)
            {
                IMMDevice device = null;
                try
                {
                    if (enumerator.GetDefaultAudioEndpoint(0, role, out device) < 0 || device == null) continue;
                    string id;
                    if (device.GetId(out id) >= 0 && !String.IsNullOrEmpty(id)) return id;
                }
                finally { CoreAudioDevices.Release(device); }
            }
            return null;
        }

        internal static string Current()
        {
            IMMDeviceEnumerator devices = null;
            try
            {
                devices = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(
                    new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
                return EndpointId(devices);
            }
            catch (COMException) { return null; } // Audio service is restarting.
            finally { CoreAudioDevices.Release(devices); }
        }

        internal static uint? Resolve() { return Find(Current()); }

        internal static uint? Find(string endpoint)
        {
            if (String.IsNullOrEmpty(endpoint)) return null;
            uint count = waveOutGetNumDevs();
            for (uint index = 0; index < count; index++)
                if (String.Equals(endpoint, WaveEndpoint(index), StringComparison.OrdinalIgnoreCase)) return index;
            return null;
        }

        // https://learn.microsoft.com/windows/win32/coreaudio/device-roles-for-legacy-windows-multimedia-applications
        private const uint QueryId = 0x0800 + 17, QuerySize = 0x0800 + 18;
        internal static string WaveEndpoint(uint index)
        {
            IntPtr device = new IntPtr((long)index);
            uint bytes;
            if (GetSize(device, QuerySize, out bytes, UIntPtr.Zero) != 0 ||
                bytes < 4 || bytes > 65536 || bytes % 2 != 0) return null;
            IntPtr buffer = Marshal.AllocHGlobal((int)bytes);
            try
            {
                if (waveOutMessage(device, QueryId, buffer, new UIntPtr(bytes)) != 0) return null;
                return Marshal.PtrToStringUni(buffer, (int)bytes / 2).TrimEnd('\0');
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        [DllImport("winmm.dll")] private static extern uint waveOutGetNumDevs();
        [DllImport("winmm.dll", EntryPoint = "waveOutMessage")]
        private static extern uint GetSize(IntPtr device, uint msg, out uint size, UIntPtr unused);
        [DllImport("winmm.dll")] private static extern uint waveOutMessage(IntPtr device, uint msg, IntPtr value, UIntPtr size);
    }

    internal static class DictationRoute
    {
        internal static void Play(WaitHandle cancel, Func<string> current, Func<string, uint?> find,
            Func<uint, Func<bool>, bool> play)
        {
            bool reported = false;
            while (!cancel.WaitOne(0))
            {
                string endpoint = current();
                uint? index = find(endpoint);
                if (index.HasValue)
                {
                    Func<bool> changed = delegate {
                        return !String.Equals(endpoint, current(), StringComparison.OrdinalIgnoreCase);
                    };
                    try
                    {
                        if (play(index.Value, changed)) return;
                        if (cancel.WaitOne(0)) return;
                        if (changed()) continue;
                    }
                    catch (InvalidOperationException ex)
                    {
                        if (cancel.WaitOne(0)) return;
                        if (!reported) Diag.Log("DictationRoute.retry", ex);
                    }
                }
                if (!reported) Diag.Info("audio: waiting for default output");
                reported = true;
                if (cancel.WaitOne(500)) return;
            }
        }
    }
}
