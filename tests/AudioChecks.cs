using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace Bubliklyuk
{
    internal static class AudioChecks
    {
        internal static void Run(Action<bool, string> check)
        {
            Introductions(check);
            Playback(check);
            Failure(check);
            Restoration(check);
            SwitchDefault(check);
            FxSoundRoute(check);
            RecreatedSession(check);
            AudioRestoreChecks.Run(check);
        }

        private static void Introductions(Action<bool, string> check)
        {
            DictationIntros intros = new DictationIntros(new Random(7321));
            HashSet<string> seen = new HashSet<string>();
            string previous = null;
            bool adjacent = false;
            for (int i = 0; i < 100; i++)
            {
                string name = intros.Next();
                if (name == previous) adjacent = true;
                if (i % 5 == 0) seen.Clear();
                check(seen.Add(name), "Every greeting occurs once per cycle");
                previous = name;
            }
            check(!adjacent, "Consecutive introductions differ");
            check(seen.SetEquals(new string[] {
                "dictation-intro-01.wav", "dictation-intro-02.wav", "dictation-intro-03.wav",
                "dictation-intro-04.wav", "dictation-intro-05.wav"
            }), "All five introductions are reachable");
        }

        private static void Playback(Action<bool, string> check)
        {
            FakePlayback fake = new FakePlayback();
            int failures = 0;
            DictationPlayer player = new DictationPlayer(delegate { Interlocked.Increment(ref failures); }, Resource, fake);
            try
            {
                player.Start("one", true);
                check(fake.WaitCalls(1) && IsIntro(fake.At(0)), "Dictation starts with introduction");
                fake.Advance.Set();
                check(fake.WaitCalls(2) && fake.At(1) == 1, "Introduction is followed by selected phrase");
                fake.Advance.Set(); check(fake.WaitCalls(3) && fake.At(2) == 1, "Second automatic dictation loop");
                fake.Advance.Set(); check(fake.WaitCalls(4) && fake.At(3) == 1, "Third automatic dictation loop");
                player.Repeat();
                check(fake.WaitCalls(5) && fake.At(4) == 1, "Repeat restarts phrase without introduction");
                player.Stop();
                check(SpinWait.SpinUntil(delegate { return fake.Active == 0; }, 2000), "Stop cancels active phrase");
                int stoppedCount = fake.Count;
                Thread.Sleep(25);
                check(fake.Count == stoppedCount, "Stop prevents another loop");
                player.Start("one", true);
                check(fake.WaitCalls(6) && IsIntro(fake.At(5)) && fake.At(5) != fake.At(0), "New introduction begins");
                player.Start("two", false);
                check(fake.WaitCalls(7) && fake.At(6) == 2, "Replacing request during introduction plays only new phrase");
                player.Start("one", true);
                check(fake.WaitCalls(8) && IsIntro(fake.At(7)) && fake.At(7) != fake.At(5), "Introduction can be cancelled");
                player.Stop();
                check(SpinWait.SpinUntil(delegate { return fake.Active == 0; }, 2000), "Stop cancels introduction");
                Thread.Sleep(25);
                check(fake.Count == 8, "Cancelled introduction cannot launch phrase");
                player.Start("two", false);
                check(fake.WaitCalls(9) && fake.At(8) == 2, "Second dictation starts without introduction after Stop");
                player.Dispose();
                check(SpinWait.SpinUntil(delegate { return fake.Active == 0; }, 2000), "Dispose cancels active playback");
                player.Stop(); player.Repeat(); player.Start("one", true); player.Dispose();
                Thread.Sleep(25);
                check(fake.Count == 9 && failures == 0 && fake.MaximumActive == 1,
                    "No voices overlap; disposed player and repeated Stop/Dispose are inert");
            }
            finally { player.Dispose(); }
        }

        private static bool IsIntro(byte id) { return id >= 3 && id <= 7; }

        private static byte[] Resource(string name)
        {
            if (name == "one") return new byte[] { 1 };
            if (name == "two") return new byte[] { 2 };
            int index = DictationIntros.Resources.IndexOf(name);
            if (index < 0) throw new ArgumentException("Unexpected resource " + name);
            return new byte[] { (byte)(3 + index) };
        }

        private static void Failure(Action<bool, string> check)
        {
            using (ManualResetEvent failed = new ManualResetEvent(false))
            {
                FakePlayback fake = new FakePlayback { Throw = true };
                int failures = 0;
                using (DictationPlayer player = new DictationPlayer(delegate { Interlocked.Increment(ref failures); failed.Set(); }, Resource, fake))
                {
                    player.Start("one", false);
                    check(failed.WaitOne(2000), "Playback failure reaches callback without blocking caller");
                    Thread.Sleep(25);
                    check(failures == 1 && fake.Count == 1, "Playback failure ends loop rather than spinning");
                    player.Stop();
                }
            }
        }

        private static void Restoration(Action<bool, string> check)
        {
            FakeDevices source = new FakeDevices();
            FakeDevice first = new FakeDevice { Id = "first", IsDefault = true, Mute = true, Volume = 0 };
            FakeSession own = new FakeSession { Id = "own", IsOwn = true, Mute = true, Volume = 0 };
            FakeSession other = new FakeSession { Id = "other", Mute = false, Volume = 0.8f };
            FakeSession alreadyMuted = new FakeSession { Id = "already-muted", Mute = true, Volume = 0.4f };
            first.Sessions.Add(own); first.Sessions.Add(other); first.Sessions.Add(alreadyMuted); source.Items.Add(first);
            AudioMute mute = new AudioMute(source, false);
            mute.BeginAttack();
            check(!first.Mute && first.Volume == 0.25f && !own.Mute && own.Volume == 1,
                "Attack makes muted/zero master and own session audible");
            check(other.Mute && alreadyMuted.Mute && other.Volume == 0.8f, "Attack mutes other sessions without changing volume");
            FakeSession later = new FakeSession { Id = "later", Mute = false, Volume = 0.6f };
            first.Sessions.Add(later); mute.Refresh();
            check(later.Mute, "Refresh catches newly appearing sessions");
            mute.BeginAttack(); mute.Begin();
            check(first.Mute && other.Mute, "Attack to night mutes master and retains session ownership");
            mute.Restore();
            check(first.Mute && first.Volume == 0 && own.Mute && own.Volume == 0,
                "Restore preserves original master and own-session zero volume/mute across mode transition");
            check(!other.Mute && alreadyMuted.Mute && !later.Mute, "Restore keeps each original session mute separately");
            mute.Restore(); mute.Refresh();
            check(!other.Mute, "Restore is idempotent and stops polling changes");

            first.Mute = false; first.Volume = 0.7f;
            mute.Begin();
            check(first.Mute && !other.Mute, "Night uses master mute without rewriting app sessions");
            mute.Restore();
            check(!first.Mute && first.Volume == 0.7f, "Night restores original unmuted state and volume");

            mute.BeginAttack();
            first.IsDefault = false;
            FakeDevice second = new FakeDevice { Id = "second", IsDefault = true, Mute = true, Volume = 0 };
            source.Items.Add(second); mute.Refresh();
            check(!second.Mute && second.Volume == 0.25f, "New default device is captured and made audible");
            source.Items.Remove(first); mute.Begin(); mute.Restore();
            check(!first.Mute && first.Volume == 0.7f && second.Mute && second.Volume == 0 && !other.Mute,
                "Device changes retain and restore independent original snapshots");

            first.IsDefault = true; source.Items.Clear(); source.Items.Add(first);
            other.ThrowAfterMuteOnce = true;
            mute.BeginAttack(); mute.Restore();
            check(!other.Mute, "Snapshot precedes mutation even when setter changes state and then throws");
        }

        private static void SwitchDefault(Action<bool, string> check)
        {
            FakeDevices source = new FakeDevices();
            FakeDevice speakers = new FakeDevice { Id = "speakers", IsDefault = true, Volume = 0 };
            FakeDevice headset = new FakeDevice { Id = "headset", Mute = true, Volume = 0 };
            source.Items.Add(speakers);
            source.Items.Add(headset);
            AudioMute mute = new AudioMute(source, false);
            mute.BeginAttack();
            check(speakers.Volume == 0.25f && !speakers.Mute && headset.Mute && headset.Volume == 0,
                "Only the selected device is made audible");
            speakers.IsDefault = false;
            headset.IsDefault = true;
            mute.Refresh();
            check(speakers.Volume == 0 && !speakers.Mute && headset.Volume == 0.25f && !headset.Mute,
                "A volume-only change is released as soon as the default output changes");
            speakers.Volume = 0.6f;
            speakers.Mute = true;
            mute.Refresh();
            check(speakers.Volume == 0.6f && speakers.Mute, "Released output respects user changes");
            speakers.IsDefault = true;
            headset.IsDefault = false;
            mute.Refresh();
            check(!speakers.Mute && speakers.Volume == 0.6f && headset.Mute && headset.Volume == 0,
                "Returning to the first output restores both properties of the second");
            headset.Mute = false;
            headset.Volume = 0.2f;
            mute.Refresh();
            mute.Restore();
            check(speakers.Mute && speakers.Volume == 0.6f && !headset.Mute && headset.Volume == 0.2f,
                "Final restore preserves changes made while outputs were released");
        }

        private static void FxSoundRoute(Action<bool, string> check)
        {
            FakeDevices source = new FakeDevices();
            FakeDevice mixer = new FakeDevice { Id = "virtual", IsDefault = true, Volume = 0.6f };
            FakeDevice speakers = new FakeDevice { Id = "speakers", Volume = 0.5f };
            source.Items.Add(mixer); source.Items.Add(speakers);
            FakeSession voice = new FakeSession { Id = "voice", IsOwn = true, Volume = 0.9f };
            FakeSession browser = new FakeSession { Id = "browser", Volume = 0.3f };
            FakeSession fx = new FakeSession { Id = "fx", IsFxSound = true, Volume = 0.7f };
            FakeSession game = new FakeSession { Id = "roblox", Volume = 0.8f };
            mixer.Sessions.Add(voice); mixer.Sessions.Add(browser);
            speakers.Sessions.Add(fx); speakers.Sessions.Add(game);
            AudioMute mute = new AudioMute(source, false);
            mute.BeginAttack();
            check(!mixer.Mute && !speakers.Mute && !voice.Mute && !fx.Mute && browser.Mute && game.Mute,
                "FxSound route passes dictation and mutes other apps on both endpoints");
            browser.Mute = game.Mute = false;
            fx.Volume = 0.4f;
            FakeSession lateFx = new FakeSession { Id = "new-fx", IsFxSound = true, Volume = 0.2f };
            FakeSession silentFx = new FakeSession { Id = "silent-fx", IsFxSound = true, Mute = true, Volume = 0 };
            FakeSession video = new FakeSession { Id = "video", Volume = 0.6f };
            speakers.Sessions.Add(lateFx); mixer.Sessions.Add(silentFx); mixer.Sessions.Add(video);
            mute.Refresh(); mute.Refresh();
            check(browser.Mute && game.Mute && video.Mute && !fx.Mute && !lateFx.Mute && fx.Volume == 0.4f,
                "Repeated refresh enforces source mute and preserves existing and newly attached FxSound sessions");
            check(silentFx.Mute && silentFx.Volume == 0, "Manual FxSound mute and zero volume remain in force");
            mute.Restore();
            check(!browser.Mute && !game.Mute && !video.Mute && browser.Volume == 0.3f && game.Volume == 0.8f &&
                !fx.Mute && fx.Volume == 0.4f && silentFx.Mute && silentFx.Volume == 0 && !lateFx.Mute,
                "Mixer and victory restore source audio without reverting manual FxSound changes");
            mute.BeginAttack();
            check(!voice.Mute && !fx.Mute && browser.Mute && game.Mute, "Returning from mixer keeps FxSound audible");
            mute.Begin(); mute.Refresh();
            check(mixer.Mute && speakers.Mute && !fx.Mute, "Night silences the entire FxSound route at both masters");
            mute.RestoreKeepingMuted();
            check(mixer.Mute && speakers.Mute && !browser.Mute && !game.Mute && !video.Mute && !fx.Mute &&
                fx.Volume == 0.4f && silentFx.Mute && silentFx.Volume == 0,
                "Morning restores app states under muted masters without changing FxSound");
        }

        private static void RecreatedSession(Action<bool, string> check)
        {
            FakeDevices source = new FakeDevices();
            FakeDevice device = new FakeDevice { Id = "speakers", IsDefault = true, Volume = 0.7f };
            FakeSession original = new FakeSession { Id = "roblox-1", SessionIdentifier = "roblox", Volume = 0.8f };
            source.Items.Add(device); device.Sessions.Add(original);
            AudioMute mute = new AudioMute(source, false);
            mute.BeginAttack();
            FakeSession replacement = new FakeSession { Id = "roblox-2", SessionIdentifier = "roblox", Mute = original.Mute, Volume = 0.8f };
            device.Sessions.Clear(); device.Sessions.Add(replacement);
            mute.Refresh(); mute.Restore();
            check(!replacement.Mute && replacement.Volume == 0.8f,
                "Recreated session inherits original unmuted state, not the temporary attack mute");
        }

        // Optional integration probe: reads existing state only. It never invokes
        // AudioMute.Begin, any COM setter, waveOutWrite, or opens a playback stream.
        internal static void RunNativeReadOnly(Action<bool, string> check)
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection devices = null;
            int sessionsRead = 0;
            try
            {
                enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
                Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(0, 1, out devices));
                uint count;
                Marshal.ThrowExceptionForHR(devices.GetCount(out count));
                for (uint index = 0; index < count; index++)
                {
                    IMMDevice device = null;
                    object endpoint = null, manager = null;
                    IAudioSessionEnumerator list = null;
                    try
                    {
                        Marshal.ThrowExceptionForHR(devices.Item(index, out device));
                        string deviceId; Marshal.ThrowExceptionForHR(device.GetId(out deviceId));
                        Guid iid = typeof(IAudioEndpointVolume).GUID;
                        Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23, IntPtr.Zero, out endpoint));
                        bool masterMute; float masterVolume;
                        Marshal.ThrowExceptionForHR(((IAudioEndpointVolume)endpoint).GetMute(out masterMute));
                        Marshal.ThrowExceptionForHR(((IAudioEndpointVolume)endpoint).GetMasterVolumeLevelScalar(out masterVolume));
                        check(!String.IsNullOrEmpty(deviceId) && masterVolume >= 0 && masterVolume <= 1, "Read-only endpoint COM getters");
                        iid = typeof(IAudioSessionManager2).GUID;
                        Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23, IntPtr.Zero, out manager));
                        Marshal.ThrowExceptionForHR(((IAudioSessionManager2)manager).GetSessionEnumerator(out list));
                        int sessionCount; Marshal.ThrowExceptionForHR(list.GetCount(out sessionCount));
                        for (int item = 0; item < sessionCount; item++)
                        {
                            IAudioSessionControl control = null;
                            try
                            {
                                Marshal.ThrowExceptionForHR(list.GetSession(item, out control));
                                string id, identifier; uint processId; int state; bool muted; float volume;
                                Marshal.ThrowExceptionForHR(((IAudioSessionControl2)control).GetSessionInstanceIdentifier(out id));
                                Marshal.ThrowExceptionForHR(((IAudioSessionControl2)control).GetSessionIdentifier(out identifier));
                                Marshal.ThrowExceptionForHR(((IAudioSessionControl2)control).GetState(out state));
                                Marshal.ThrowExceptionForHR(((IAudioSessionControl2)control).GetProcessId(out processId));
                                Marshal.ThrowExceptionForHR(((ISimpleAudioVolume)control).GetMute(out muted));
                                Marshal.ThrowExceptionForHR(((ISimpleAudioVolume)control).GetMasterVolume(out volume));
                                check(!String.IsNullOrEmpty(id) && !String.IsNullOrEmpty(identifier) && state >= 0 && state <= 2 &&
                                    volume >= 0 && volume <= 1, "Read-only session COM instance/stable ID/state/PID/mute/volume getters");
                                sessionsRead++;
                            }
                            finally { CoreAudioDevices.Release(control); }
                        }
                    }
                    finally { CoreAudioDevices.Release(list); CoreAudioDevices.Release(manager); CoreAudioDevices.Release(endpoint); CoreAudioDevices.Release(device); }
                }
                check(count > 0 && sessionsRead > 0, "Native read-only probe found devices and existing sessions");
                WinMmWavePlayback.WaveFormat format = new WinMmWavePlayback.WaveFormat
                    { Tag = 1, Channels = 1, SamplesPerSecond = 22050, BytesPerSecond = 44100, BlockAlign = 2, BitsPerSample = 16 };
                IntPtr unused;
                uint? outputId = DefaultAudioOutput.Resolve();
                check(outputId.HasValue, "Default render endpoint resolves to a WinMM device");
                uint result = waveOutOpen(out unused, outputId.Value, ref format, IntPtr.Zero, IntPtr.Zero, 1); // WAVE_FORMAT_QUERY
                check(result == 0, "WinMM accepts mono PCM 16-bit 22050 Hz in format-query mode (no stream)");
            }
            finally { CoreAudioDevices.Release(devices); CoreAudioDevices.Release(enumerator); }
        }

        [DllImport("winmm.dll")] private static extern uint waveOutOpen(out IntPtr device, uint id, ref WinMmWavePlayback.WaveFormat format, IntPtr callback, IntPtr instance, uint flags);

        private sealed class FakePlayback : IWavePlayback
        {
            private readonly object gate = new object();
            private readonly List<byte> calls = new List<byte>();
            internal readonly AutoResetEvent Advance = new AutoResetEvent(false);
            internal int Active, MaximumActive;
            internal bool Throw;
            internal int Count { get { lock (gate) return calls.Count; } }
            internal byte At(int index) { lock (gate) return index < calls.Count ? calls[index] : (byte)255; }
            internal bool WaitCalls(int count) { return SpinWait.SpinUntil(delegate { return Count >= count; }, 2000); }
            public void Play(byte[] wav, WaitHandle cancelled)
            {
                int active = Interlocked.Increment(ref Active);
                if (active > MaximumActive) MaximumActive = active;
                try
                {
                    lock (gate) calls.Add(wav[0]);
                    if (Throw) throw new InvalidOperationException("Intentional fake playback failure.");
                    WaitHandle.WaitAny(new WaitHandle[] { cancelled, Advance });
                }
                finally { Interlocked.Decrement(ref Active); }
            }
        }
        private sealed class FakeDevices : IAttackAudioDevices
        {
            internal readonly List<IAttackAudioDevice> Items = new List<IAttackAudioDevice>();
            public IList<IAttackAudioDevice> OpenActiveDevices() { return new List<IAttackAudioDevice>(Items); }
        }
        private sealed class FakeDevice : IAttackAudioDevice
        {
            public string Id { get; set; }
            public bool IsDefault { get; set; }
            public bool Mute { get; set; }
            public float Volume { get; set; }
            internal readonly List<IAttackAudioSession> Sessions = new List<IAttackAudioSession>();
            public IList<IAttackAudioSession> OpenSessions() { return new List<IAttackAudioSession>(Sessions); }
            public void Dispose() { }
        }
        private sealed class FakeSession : IAttackAudioSession
        {
            public string Id { get; set; }
            public string SessionIdentifier { get; set; }
            public bool IsExpired { get; set; }
            public bool IsOwn { get; set; }
            public bool IsFxSound { get; set; }
            private bool mute;
            internal bool ThrowAfterMuteOnce;
            public bool Mute
            {
                get { return mute; }
                set { mute = value; if (ThrowAfterMuteOnce) { ThrowAfterMuteOnce = false; throw new InvalidOperationException("Intentional fake mutation failure."); } }
            }
            public float Volume { get; set; }
            public void Dispose() { }
        }

#if AUDIO_CHECKS_STANDALONE
        [STAThread]
        private static int Main(string[] args)
        {
            int count = 0;
            Action<bool, string> check = delegate(bool ok, string message) { count++; if (!ok) throw new Exception(message); };
            Run(check);
            if (args.Length > 0 && args[0] == "--native") RunNativeReadOnly(check);
            Console.WriteLine("Audio checks passed: " + count);
            return 0;
        }
#endif
    }
}
