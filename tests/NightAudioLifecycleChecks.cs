using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using System.Windows.Forms;

namespace Bubliklyuk
{
    // Hidden forms and fake endpoints: never touch the host's mixer or clock.
    internal static class NightAudioLifecycleChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        internal static void Run(Action<bool, string> check)
        {
            DateTime end = new DateTime(2026, 12, 14, 7, 0, 0);
            foreach (DateTime now in new DateTime[] { end.AddTicks(-1), end, end.AddHours(3) })
                using (Rig rig = new Rig(end))
                {
                    Call(rig.Context, "RestoreAudioAt", now);
                    check(rig.Endpoint.Mute == (now >= end), "Night release switches policy exactly at NightTo, including late wake");
                    check(rig.Endpoint.Volume == 0.9f && !rig.Audio.HasPendingRestore, "Night release preserves volume and relinquishes audio ownership");
                }

            foreach (string route in new string[] { "schedule", "closed", "recovery", "fatal", "shutdown" })
                using (Rig rig = new Rig(DateTime.Now.AddMinutes(-1)))
                {
                    if (route == "schedule") Call(rig.Context, "CheckSchedule");
                    else if (route == "closed") Call(rig.Context, "OnNightClosed", rig.Form, new FormClosedEventArgs(CloseReason.None));
                    else if (route == "recovery") rig.Context.RecoverUi();
                    else if (route == "fatal") rig.Context.RestoreAudio();
                    else rig.Context.Shutdown();
                    check(rig.Endpoint.Mute && rig.Endpoint.UnmuteWrites == 0,
                        "Expired night never unmutes through " + route);
                    if (route != "fatal") check(Get(rig.Context, "night") == null, "Night window released through " + route);
                    rig.Endpoint.Mute = false; // The parent intentionally enables sound.
                    rig.Audio.Refresh(); rig.Audio.Restore();
                    check(!rig.Endpoint.Mute, "Completed " + route + " cannot undo a later manual unmute");
                }

            using (Rig rig = new Rig(end))
            {
                Set(rig.Context, "night", null);
                rig.Context.RestoreAudio();
                check(!rig.Endpoint.Mute, "Explicit night removal (parent skip) retains ordinary restoration");
            }
        }

        private static object Get(object instance, string name) { return instance.GetType().GetField(name, Private).GetValue(instance); }
        private static void Set(object instance, string name, object value) { instance.GetType().GetField(name, Private).SetValue(instance, value); }
        private static void Call(object instance, string name, params object[] args) { instance.GetType().GetMethod(name, Private).Invoke(instance, args); }

        private sealed class Rig : IDisposable
        {
            internal readonly Device Endpoint = new Device();
            internal readonly AudioMute Audio;
            internal readonly GameContext Context;
            internal readonly NightForm Form;
            private readonly Timer cycle = new Timer(), heartbeat = new Timer();
            internal Rig(DateTime end)
            {
                Audio = new AudioMute(new Devices(Endpoint), false);
                Audio.Begin();
                Settings settings = new Settings { NightFrom = TimeSpan.Zero, NightTo = TimeSpan.Zero,
                    SchoolFrom = TimeSpan.Zero, SchoolTo = TimeSpan.Zero, TestMode = true };
                Context = (GameContext)FormatterServices.GetUninitializedObject(typeof(GameContext));
                GC.SuppressFinalize(Context);
                Set(Context, "settings", settings);
                Set(Context, "nightSession", new NightSession());
                Set(Context, "audio", Audio);
                Set(Context, "cycleTimer", cycle);
                Set(Context, "heartbeat", heartbeat);
                Set(Context, "random", new Random(1));
                Set(Context, "notices", new List<StartupNotice>());
                Form = new NightForm(end.AddHours(-10), end, settings, delegate(Exception error) { throw error; });
                Set(Context, "night", Form);
            }
            public void Dispose() { Form.Dispose(); Audio.Restore(); cycle.Dispose(); heartbeat.Dispose(); }
        }
        private sealed class Devices : IAttackAudioDevices
        {
            private readonly Device device;
            internal Devices(Device value) { device = value; }
            public IList<IAttackAudioDevice> OpenActiveDevices() { return new List<IAttackAudioDevice> { device }; }
        }
        private sealed class Device : IAttackAudioDevice
        {
            private bool mute;
            internal int UnmuteWrites;
            public string Id { get { return "night-test-speakers"; } }
            public bool IsDefault { get { return true; } }
            public bool Mute { get { return mute; } set { if (!value) UnmuteWrites++; mute = value; } }
            public float Volume { get; set; }
            internal Device() { Volume = 0.9f; }
            public IList<IAttackAudioSession> OpenSessions() { return new List<IAttackAudioSession>(); }
            public void Dispose() { }
        }
    }
}
