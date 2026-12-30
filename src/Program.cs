using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyVersion("1.8.0.0")]
[assembly: AssemblyFileVersion("1.8.0.0")]
[assembly: AssemblyTitle("Глюкобой")]
[assembly: AssemblyProduct("Глюкобой")]

namespace Bubliklyuk
{
    internal static class Program
    {
        private static GameContext context;
        [STAThread]
        private static void Main()
        {
            bool owner = false;
            Mutex mutex = null;
            LaunchRequest launchRequest = null;
            ControlKeyTrace keyTrace = null;
            try
            {
                launchRequest = new LaunchRequest(LaunchRequest.EventName);
                mutex = new Mutex(false, "Local\\Glukoboy.1");
                try { owner = mutex.WaitOne(0); }
                catch (AbandonedMutexException ex) { Diag.Log("Program.Main.WaitOne", ex); owner = true; }
                try { Native.SetProcessDPIAware(); }
                catch (Exception ex) { Diag.Log("Program.Main.SetProcessDPIAware", ex); }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (!owner)
                {
                    launchRequest.Request();
                    Diag.Info("startup: requested schedule check from the running instance");
                    using (StartupNotice notice = new StartupNotice("Глюкобой уже работает. Проверяю текущий режим.", 3000))
                        Application.Run(notice);
                    return;
                }
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += OnThreadException;
                AppDomain.CurrentDomain.UnhandledException += OnFatalException;
                StartupHelperFiles.Ensure(AppDomain.CurrentDomain.BaseDirectory);
                Settings settings = Settings.Load();
                LogStartup(settings);
                keyTrace = ControlKeyTrace.InstallIfEnabled();
                context = new GameContext(settings, launchRequest);
                Application.Run(context);
            }
            catch (Exception error)
            {
                Diag.Log("Program.Main", error);
                if (context != null) context.Shutdown();
                MessageBox.Show("Не удалось запустить Глюкобой.\r\n" + error.Message,
                    "Глюкобой", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            finally
            {
                Diag.Info("process: leaving Main; owns-instance=" + owner.ToString());
                if (keyTrace != null) Application.RemoveMessageFilter(keyTrace);
                try { if (context != null) context.Dispose(); }
                finally
                {
                    if (mutex != null)
                    {
                        if (owner) { try { mutex.ReleaseMutex(); } catch { } }
                        mutex.Dispose();
                    }
                    if (launchRequest != null) launchRequest.Dispose();
                }
            }
        }
        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            Diag.Log("Program.OnThreadException", e.Exception);
            if (context != null) context.RecoverUi(e.Exception);
        }
        private static void OnFatalException(object sender, UnhandledExceptionEventArgs e)
        {
            Exception ex = e.ExceptionObject as Exception;
            if (ex != null) Diag.Log("Program.OnFatalException", ex);
            else Diag.Info("Program.OnFatalException: " + Convert.ToString(e.ExceptionObject, CultureInfo.InvariantCulture));
            if (context != null) context.RestoreAudio();
        }
        private static void LogStartup(Settings settings)
        {
            try
            {
                Diag.Info("startup: version=" + Assembly.GetExecutingAssembly().GetName().Version.ToString() +
                    "; exe=" + Assembly.GetExecutingAssembly().Location +
                    "; Grade=" + settings.Grade.ToString(CultureInfo.InvariantCulture) +
                    "; Level=" + settings.Level.ToString(CultureInfo.InvariantCulture) +
                    "; TestMode=" + (settings.TestMode ? "1" : "0"));
                Diag.Info("screen: " + Screen.PrimaryScreen.Bounds.ToString());
                Diag.Info("schedule: local=" + DateTimeOffset.Now.ToString("o", CultureInfo.InvariantCulture) +
                    "; timezone=" + TimeZoneInfo.Local.Id + "; night=" + settings.NightFrom.ToString(@"hh\:mm") +
                    "-" + settings.NightTo.ToString(@"hh\:mm"));
                using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
                    Diag.Info("DPI: " + graphics.DpiX.ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception ex) { Diag.Log("Program.LogStartup", ex); }
        }
    }

    internal sealed class Settings
    {
        internal int IntervalMin = 55;
        internal int IntervalMax = 65;
        internal int TaskMin = 8;
        internal int TaskMax = 12;
        internal int Grade = 1;
        internal int Level = 2;
        internal int MathMax = 10;
        internal TimeSpan NightFrom = new TimeSpan(21, 0, 0);
        internal TimeSpan NightTo = new TimeSpan(7, 0, 0);
        internal TimeSpan FreeFrom = new TimeSpan(7, 0, 0);
        internal TimeSpan FreeTo = new TimeSpan(9, 0, 0);
        internal TimeSpan SchoolFrom = new TimeSpan(8, 20, 0);
        internal TimeSpan SchoolTo = new TimeSpan(9, 0, 0);
        internal string SchoolDays = "12345";
        internal int IdleLeave = 60;
        internal string NightModes = NightStories.DefaultModes;
        internal int AnimationLevel = 1;
        internal bool TestMode;

        internal const string DefaultText =
            "; Глюкобой. UTF-8. После изменений перезапустите программу.\r\n" +
            "; Случайный интервал после атаки: от 1 до 1440 минут.\r\n" +
            "IntervalMin=55\r\nIntervalMax=65\r\n" +
            "; Число заданий за атаку: 8–12, всегда два диктанта.\r\n" +
            "TaskMin=8\r\nTaskMax=12\r\n" +
            "; Одна сложность: 1 класс, вторая четверть. Старые Grade и Level игнорируются.\r\n" +
            "; Старый параметр MathMax игнорируется. В дневных заданиях нет математики.\r\n" +
            "; Ночь по местному времени, формат ЧЧ:ММ.\r\n" +
            "NightFrom=21:00\r\nNightTo=07:00\r\n" +
            "; Свободное утро: атак по таймеру нет, компьютер работает как обычно.\r\n" +
            "; Одинаковое время (например 07:00 и 07:00) — выключить.\r\n" +
            "FreeFrom=07:00\r\nFreeTo=09:00\r\n" +
            "; Пора в школу: экран-блокировка по будням. Одинаковое время — выключить.\r\n" +
            "; SchoolDays — дни недели цифрами: 1 — понедельник … 7 — воскресенье.\r\n" +
            "SchoolFrom=08:20\r\nSchoolTo=09:00\r\nSchoolDays=12345\r\n" +
            "; Атака уходит сама, если столько минут не трогать клавиатуру и мышь. 0 — выключить.\r\n" +
            "IdleLeave=60\r\n" +
            "; Ночные сюжеты: overheat,repair,cleanup,update. Можно оставить только overheat.\r\n" +
            "NightModes=overheat,repair,cleanup,update\r\n" +
            "; Анимация: 0 — минимум движения, 1 — обычная, 2 — активная.\r\n" +
            "AnimationLevel=1\r\n" +
            "; 1 — первая дневная атака через 10 секунд, следующие через минуту.\r\n" +
            "; Ночь и свободное утро действуют и в тестовом режиме.\r\n" +
            "TestMode=0\r\n";

        internal static string FilePath(string name)
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
        }
        internal static Settings Load()
        {
            Settings s = new Settings();
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string path = FilePath("settings.ini");
                if (!File.Exists(path)) File.WriteAllText(path, DefaultText, new UTF8Encoding(true));
                foreach (string original in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = original.Trim().TrimStart('\uFEFF');
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[') continue;
                    int at = line.IndexOf('=');
                    if (at < 1) continue;
                    string value = line.Substring(at + 1);
                    int comment = value.IndexOfAny(new char[] { '#', ';' });
                    if (comment >= 0) value = value.Substring(0, comment);
                    values[line.Substring(0, at).Trim()] = value.Trim();
                }
            }
            catch (Exception ex) { Diag.Log("Settings.Load", ex); }
            // Legacy keys are deliberately ignored.
            s.IntervalMin = ReadInt(values, "IntervalMin", 55, 1, 1440);
            s.IntervalMax = ReadInt(values, "IntervalMax", 65, 1, 1440);
            if (s.IntervalMin > s.IntervalMax) { int v = s.IntervalMin; s.IntervalMin = s.IntervalMax; s.IntervalMax = v; }
            // Updates replace only the executable. Interpret the shipped legacy pair in memory.
            if (s.IntervalMin == 15 && s.IntervalMax == 20)
            {
                s.IntervalMin = 55;
                s.IntervalMax = 65;
            }
            s.Grade = 1;
            s.Level = 2;
            s.TaskMin = ReadInt(values, "TaskMin", 8, 3, 12);
            s.TaskMax = ReadInt(values, "TaskMax", 12, 3, 12);
            NormalizeTaskRange(ref s.TaskMin, ref s.TaskMax);
            s.MathMax = ReadInt(values, "MathMax", 10, 3, 10);
            s.IdleLeave = ReadInt(values, "IdleLeave", 60, 0, 1440);
            s.AnimationLevel = ReadInt(values, "AnimationLevel", 1, 0, 2);
            string nightModes;
            if (values.TryGetValue("NightModes", out nightModes)) s.NightModes = NightStories.Normalize(nightModes);
            s.TestMode = ReadInt(values, "TestMode", 0, 0, 1) == 1;
            s.NightFrom = ReadTime(values, "NightFrom", new TimeSpan(21, 0, 0));
            s.NightTo = ReadTime(values, "NightTo", new TimeSpan(7, 0, 0));
            if (s.NightFrom == s.NightTo)
            {
                s.NightFrom = new TimeSpan(21, 0, 0);
                s.NightTo = new TimeSpan(7, 0, 0);
            }
            s.FreeFrom = ReadTime(values, "FreeFrom", new TimeSpan(7, 0, 0));
            s.FreeTo = ReadTime(values, "FreeTo", new TimeSpan(9, 0, 0));
            s.SchoolFrom = ReadTime(values, "SchoolFrom", new TimeSpan(8, 20, 0));
            s.SchoolTo = ReadTime(values, "SchoolTo", new TimeSpan(9, 0, 0));
            string schoolDays;
            if (values.TryGetValue("SchoolDays", out schoolDays))
            {
                StringBuilder days = new StringBuilder();
                foreach (char day in schoolDays)
                    if (day >= '1' && day <= '7' && days.ToString().IndexOf(day) < 0) days.Append(day);
                if (days.Length > 0) s.SchoolDays = days.ToString();
            }
            return s;
        }
        private static void NormalizeTaskRange(ref int min, ref int max)
        {
            if (min < 3 || min == 7 || min > 12) min = 8;
            if (max < 3 || max == 7 || max > 12) max = 12;
            if (min > max) { int value = min; min = max; max = value; }
            // Old 3–4 and 4–5 defaults already meant 4–6 before doubling.
            if (min < max && min <= 4 && max <= 5) max = 6;
            if (min <= 6) min = Math.Max(4, min) * 2;
            if (max <= 6) max = Math.Max(4, max) * 2;
            if (min > max) { int value = min; min = max; max = value; }
        }
        internal int NextTaskCount(Random random)
        {
            int min = TaskMin, max = TaskMax;
            NormalizeTaskRange(ref min, ref max);
            return random.Next(min, max + 1);
        }
        private static int ReadInt(Dictionary<string, string> values, string key, int fallback, int min, int max)
        {
            string text;
            int value;
            if (!values.TryGetValue(key, out text) ||
                !Int32.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ||
                value < min || value > max) return fallback;
            return value;
        }
        private static TimeSpan ReadTime(Dictionary<string, string> values, string key, TimeSpan fallback)
        {
            string text;
            if (!values.TryGetValue(key, out text) || text.Length != 5 || text[2] != ':') return fallback;
            int hours, minutes;
            if (!Int32.TryParse(text.Substring(0, 2), NumberStyles.None, CultureInfo.InvariantCulture, out hours) ||
                !Int32.TryParse(text.Substring(3, 2), NumberStyles.None, CultureInfo.InvariantCulture, out minutes) ||
                hours > 23 || minutes > 59) return fallback;
            return new TimeSpan(hours, minutes, 0);
        }
    }

    internal static class TimeWindow
    {
        internal static bool Current(TimeSpan from, TimeSpan to, DateTime now, out DateTime start, out DateTime end)
        {
            start = now.Date.Add(from);
            end = now.Date.Add(to);
            if (from == to) return false;
            if (from > to)
            {
                if (now.TimeOfDay >= from) end = end.AddDays(1);
                else if (now.TimeOfDay < to) start = start.AddDays(-1);
                else return false;
            }
            else if (now.TimeOfDay < from || now.TimeOfDay >= to) return false;
            return now >= start && now < end;
        }
    }

    internal static class NightSchedule
    {
        internal static bool Current(Settings s, DateTime now, out DateTime start, out DateTime end)
        {
            return TimeWindow.Current(s.NightFrom, s.NightTo, now, out start, out end);
        }
        internal static DateTime NextStart(Settings s, DateTime now)
        {
            DateTime next = now.Date.Add(s.NightFrom);
            return next <= now ? next.AddDays(1) : next;
        }
        internal static bool PauseAttacks(Settings s, DateTime now)
        {
            // Suppress tasks throughout the scheduled night, even without a window.
            DateTime start, end;
            if (Current(s, now, out start, out end)) return true;
            // Keep the 15-minute grace period when NightFrom crosses midnight.
            TimeSpan remaining = NextStart(s, now) - now;
            return remaining > TimeSpan.Zero && remaining <= TimeSpan.FromMinutes(15);
        }
    }

    internal sealed class GameContext : ApplicationContext
    {
        private readonly Settings settings;
        private readonly LaunchRequest launchRequest;
        private readonly NightVisibilityGuard nightGuard = new NightVisibilityGuard();
        private readonly NightVisibilityGuard attackGuard = new NightVisibilityGuard();
        private readonly TaskGenerator generator;
        private readonly Random random = new Random();
        private readonly System.Windows.Forms.Timer cycleTimer;
        private readonly System.Windows.Forms.Timer heartbeat;
        private readonly GameShortcuts shortcuts;
        private readonly MissionProgress missions = new MissionProgress(Settings.FilePath("mission-state.txt"));
        private readonly AudioMute audio = new AudioMute();
        private readonly List<StartupNotice> notices = new List<StartupNotice>();
        private readonly string bankWarning;
        private AttackForm attack;
        private NightForm night;
        private SchoolForm school;
        private DateTime schoolSkipUntil = DateTime.MinValue;
        private bool waitingForSchool;
        private DateTime warnedStart = DateTime.MinValue;
        private bool waitingForMorning;
        private bool waitingForInput;
        private bool initialized;
        private bool exiting;
        private bool recovering;
        private bool openingAttack;
        private bool showingFailureNotice;
        private long lastFailureNotice;

        internal GameContext(Settings settings, LaunchRequest launchRequest)
        {
            this.settings = settings;
            this.launchRequest = launchRequest;
            bankWarning = "";
            generator = new TaskGenerator(settings);
            cycleTimer = new System.Windows.Forms.Timer();
            cycleTimer.Tick += OnCycle;
            heartbeat = new System.Windows.Forms.Timer();
            heartbeat.Interval = 1000;
            heartbeat.Tick += OnHeartbeat;
            try { shortcuts = new GameShortcuts(Shutdown, AttackNow, ToggleMixer); }
            catch (Exception ex) { Diag.Log("GameContext.ctor.GameShortcuts", ex); cycleTimer.Dispose(); heartbeat.Dispose(); throw; }
            try
            {
                DateTime saved;
                if (DateTime.TryParseExact(File.ReadAllText(Settings.FilePath("school-state.txt"), Encoding.UTF8).Trim(),
                    "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out saved)) schoolSkipUntil = saved;
            }
            catch (Exception ex) { Diag.Log("GameContext.ctor.LoadSchoolState", ex); }
            // First callback runs only after Application.Run starts its message loop.
            cycleTimer.Interval = 1;
            cycleTimer.Start();
        }
        private bool IsBlocked(DateTime now, out DateTime start, out DateTime end)
        {
            return NightSchedule.Current(settings, now, out start, out end);
        }
        private bool IsSchoolWindow(DateTime now, out DateTime start, out DateTime end)
        {
            if (!TimeWindow.Current(settings.SchoolFrom, settings.SchoolTo, now, out start, out end)) return false;
            int day = start.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)start.DayOfWeek;
            return settings.SchoolDays.IndexOf((char)('0' + day)) >= 0;
        }
        private bool IsSchoolBlocked(DateTime now, out DateTime start, out DateTime end)
        {
            return IsSchoolWindow(now, out start, out end) && schoolSkipUntil != end;
        }
        private bool IsWarningWindow(DateTime now)
        {
            double remaining = (NightSchedule.NextStart(settings, now) - now).TotalSeconds;
            return remaining > 0 && remaining <= 300;
        }
        private void ScheduleDay(bool first)
        {
            cycleTimer.Stop();
            if (exiting || waitingForInput || night != null || school != null || attack != null) return;
            DateTime start, end;
            DateTime now = DateTime.Now;
            if (IsBlocked(now, out start, out end)) { EnterNight(start, end); return; }
            if (IsSchoolBlocked(now, out start, out end)) { EnterSchool(start, end); return; }
            waitingForSchool = IsSchoolWindow(now, out start, out end);
            if (waitingForSchool) { waitingForMorning = false; return; }
            if (NightSchedule.PauseAttacks(settings, now)) { waitingForMorning = true; return; }
            waitingForMorning = false;
            int interval = settings.TestMode ? (first ? 10000 : 60000) :
                random.Next(settings.IntervalMin, settings.IntervalMax + 1) * 60000;
            DateTime moment = now.AddMilliseconds(interval);
            if (TimeWindow.Current(settings.FreeFrom, settings.FreeTo, now, out start, out end) ||
                TimeWindow.Current(settings.FreeFrom, settings.FreeTo, moment, out start, out end))
                moment = end.AddSeconds(settings.TestMode ? 60 :
                    random.Next(settings.IntervalMin, settings.IntervalMax + 1) * 60);
            cycleTimer.Interval = Math.Max(1000, (int)(moment - now).TotalMilliseconds);
            cycleTimer.Start();
            Diag.Info("attack: next scheduled at " + moment.ToString("s", CultureInfo.InvariantCulture));
        }
        private void OnCycle(object sender, EventArgs e)
        {
            cycleTimer.Stop();
            if (exiting) return;
            if (!initialized)
            {
                initialized = true;
                heartbeat.Start();
                try
                {
                    launchRequest.TakePending();
                    CheckOnLaunch();
                    if (night == null && school == null && !waitingForMorning) ScheduleDay(true);
                    DateTime freeStart, freeEnd;
                    string message = night != null ? "Глюкобой запущен. Ночной режим до " + settings.NightTo.ToString(@"hh\:mm") :
                        waitingForMorning ? "Глюкобой запущен. Скоро ночное обслуживание." :
                        TimeWindow.Current(settings.FreeFrom, settings.FreeTo, DateTime.Now, out freeStart, out freeEnd) ?
                        "Глюкобой запущен. Свободное утро до " + settings.FreeTo.ToString(@"hh\:mm") + "." :
                        "Глюкобой запущен. Атака через " + (settings.TestMode ? "10 секунд." :
                        (cycleTimer.Interval / 60000).ToString(CultureInfo.InvariantCulture) + " мин.");
                    if (night == null && school == null && !waitingForMorning && !waitingForSchool)
                        ShowNotice(message, 3000);
                    string warning = bankWarning;
                    if (warning.Length > 0)
                        ShowInformation(warning + "\r\n\r\nПрограмма продолжит работу.");
                }
                catch (Exception ex) { Diag.Log("GameContext.OnCycle", ex); RecoverUi(ex); }
                return;
            }
            if (waitingForInput) return;
            DateTime now = DateTime.Now;
            DateTime start, end;
            if (!IsBlocked(now, out start, out end) && !IsSchoolWindow(now, out start, out end) &&
                !NightSchedule.PauseAttacks(settings, now) &&
                TimeWindow.Current(settings.FreeFrom, settings.FreeTo, now, out start, out end))
            {
                Diag.Info("attack: free morning");
                ScheduleDay(false);
                return;
            }
            AttackNow();
        }
        private void OnHeartbeat(object sender, EventArgs e)
        {
            try
            {
                if (launchRequest.TakePending()) CheckOnLaunch();
                else CheckSchedule();
                CheckIdle();
                CheckDayCycle();
                AuditAttackWindow();
            }
            catch (Exception ex) { Diag.Log("GameContext.OnHeartbeat", ex); RecoverUi(ex); }
        }
        private void CheckIdle()
        {
            if (attack != null && attack.MixerMode) return;
            if (exiting || (!waitingForInput && (attack == null || settings.IdleLeave <= 0))) return;
            TimeSpan idle = Native.IdleTime();
            DateTime now = DateTime.Now;
            DateTime start, end;
            if (attack != null && settings.IdleLeave > 0)
            {
                if (!IsBlocked(now, out start, out end) && !IsSchoolWindow(now, out start, out end) &&
                    idle >= TimeSpan.FromMinutes(settings.IdleLeave))
                {
                    Diag.Info("attack: idle leave");
                    cycleTimer.Stop();
                    waitingForInput = true;
                    AttackForm old = attack;
                    attack = null;
                    old.FormClosed -= OnAttackClosed;
                    try { old.Abort(); }
                    finally { audio.Restore(); }
                    return;
                }
                attack.UpdateIdleCountdown(idle);
            }
            if (waitingForInput && night == null && school == null && idle < TimeSpan.FromSeconds(5))
            {
                waitingForInput = false;
                ScheduleDay(false);
                string message = "БублиГлюк заскучал и ушёл.";
                if (cycleTimer.Enabled)
                    message += "\r\nСледующая атака через " +
                        Math.Max(1, cycleTimer.Interval / 60000).ToString(CultureInfo.InvariantCulture) + " мин.";
                ShowNotice(message, 5000);
            }
        }
        private void CheckOnLaunch()
        {
            nightGuard.Reset();
            if (attack != null) attackGuard.Reset();
            Diag.Info("startup: checking current schedule at " + DateTime.Now.ToString("s", CultureInfo.InvariantCulture));
            CheckSchedule();
            if (exiting) return;
            try
            {
                uint? output = DefaultAudioOutput.Resolve();
                Diag.Info("startup: default audio output " + (output.HasValue ? "waveOut " + output.Value : "unavailable"));
                if (attack != null)
                {
                    audio.Refresh();
                    attack.RefreshDictationOutput();
                }
            }
            catch (Exception ex) { Diag.Log("GameContext.CheckAudioOutput", ex); }
        }
        private void CheckSchedule()
        {
            if (exiting) return;
            DateTime now = DateTime.Now;
            DateTime start, end;
            if (IsBlocked(now, out start, out end))
            {
                if (night == null || night.IsDisposed || night.EndTime != end) EnterNight(start, end);
                else AuditNightWindow(start, end);
                return;
            }
            if (night != null)
            {
                // Decide while the night's deadline is still available. Also
                // covers the first heartbeat after waking later than NightTo.
                RestoreAudioAt(now);
                CloseNight();
                ScheduleDay(false);
            }
            if (IsSchoolBlocked(now, out start, out end))
            {
                if (school == null || school.EndTime != end) EnterSchool(start, end);
                return;
            }
            if (school != null)
            {
                CloseSchool();
                audio.Restore();
                ScheduleDay(false);
            }
            if (IsSchoolWindow(now, out start, out end))
            {
                waitingForSchool = true;
                cycleTimer.Stop();
                return;
            }
            if (waitingForSchool)
            {
                waitingForSchool = false;
                if (attack == null) ScheduleDay(false);
            }
            if (NightSchedule.PauseAttacks(settings, now))
            {
                waitingForMorning = true;
                cycleTimer.Stop();
                DateTime next = NightSchedule.NextStart(settings, now);
                if (IsWarningWindow(now) && warnedStart != next)
                {
                    warnedStart = next;
                    int minutes = Math.Max(1, (int)Math.Ceiling((next - now).TotalMinutes));
                    ShowNotice("Через " + minutes.ToString(CultureInfo.InvariantCulture) +
                        " мин.: " + NightStories.Select(settings.NightModes, next).Title +
                        ".\r\nСохрани работу и заканчивай игру.", 5000);
                }
            }
            else if (waitingForMorning)
            {
                waitingForMorning = false;
                if (attack == null) ScheduleDay(false);
            }
        }
        private void ToggleMixer()
        {
            if (exiting || recovering || openingAttack || attack == null) return;
            try
            {
                CheckSchedule();
                AttackForm current = attack;
                if (current == null || !current.CanRecoverVisibility || night != null || school != null) return;
                attackGuard.Reset();
                if (current.MixerMode)
                {
                    audio.BeginAttack();
                    current.SetMixerMode(false);
                    current.EnsureVisible();
                    current.RefreshDictationOutput();
                    return;
                }
                current.SetMixerMode(true);
                audio.Restore();
                try
                {
                    using (System.Diagnostics.Process mixer = System.Diagnostics.Process.Start(
                        Path.Combine(Environment.SystemDirectory, "SndVol.exe"))) { }
                }
                catch (Exception ex) { Diag.Log("Mixer.Open", ex); }
            }
            catch (Exception ex) { Diag.Log("Mixer.Toggle", ex); RecoverUi(ex); }
        }
        private void AttackNow()
        {
            if (exiting) { Diag.Info("attack: exiting"); return; }
            if (!initialized) { Diag.Info("attack: not initialized"); return; }
            waitingForInput = false;
            if (night != null) { Diag.Info("attack: night window open"); return; }
            DateTime now = DateTime.Now;
            DateTime start, end;
            if (IsBlocked(now, out start, out end))
            {
                Diag.Info("attack: night schedule");
                EnterNight(start, end);
                return;
            }
            if (school != null || IsSchoolWindow(now, out start, out end))
            {
                Diag.Info("attack: school window");
                CheckSchedule();
                return;
            }
            if (attack != null) { Diag.Info("attack: already open"); return; }
            if (NightSchedule.PauseAttacks(settings, now)) { Diag.Info("attack: pre-night pause"); CheckSchedule(); return; }
            cycleTimer.Stop();
            openingAttack = true;
            try
            {
                audio.BeginAttack();
                int count = settings.NextTaskCount(random);
                generator.BeginAttack(count, missions.SafeIndex);
                attack = new AttackForm(settings, generator, count, RecoverUi, missions.Boss, missions.Win);
                attack.FormClosed += OnAttackClosed;
                attackGuard.Reset();
                // Audio activation and image loading can straddle 20:45 (or
                // the start of night/school). Recheck before showing the form.
                DateTime ready = DateTime.Now;
                if (NightSchedule.PauseAttacks(settings, ready) ||
                    IsBlocked(ready, out start, out end) || IsSchoolWindow(ready, out start, out end))
                {
                    AttackForm pending = attack;
                    attack = null;
                    pending.FormClosed -= OnAttackClosed;
                    try { pending.Abort(); }
                    finally { audio.Restore(); }
                    CheckSchedule();
                    return;
                }
                attack.Show();
            }
            catch (Exception ex) { Diag.Log("GameContext.AttackNow", ex); RecoverUi(ex); }
            finally { openingAttack = false; }
        }
        private void OnAttackClosed(object sender, FormClosedEventArgs e)
        {
            if (!Object.ReferenceEquals(sender, attack)) return;
            Diag.Info("attack: closed; won=" + attack.HasWon + "; reason=" + e.CloseReason);
            attack.FormClosed -= OnAttackClosed;
            attack = null;
            if (e.CloseReason == CloseReason.WindowsShutDown) { Shutdown(); return; }
            // Check the clock before restoration, so 21:00 transfers the audio owner.
            DateTime start, end;
            if (!exiting && IsBlocked(DateTime.Now, out start, out end)) EnterNight(start, end);
            else if (!exiting && IsSchoolBlocked(DateTime.Now, out start, out end)) EnterSchool(start, end);
            else { audio.Restore(); ScheduleDay(false); }
        }
        private void CheckDayCycle()
        {
            if (exiting || !initialized || recovering || openingAttack) return;
            if (attack != null && attack.IsDisposed)
            {
                Diag.Info("attack: releasing an unexpectedly disposed window");
                OnAttackClosed(attack, new FormClosedEventArgs(CloseReason.None));
            }
            // The heartbeat must repair a stopped cycle, not postpone a healthy
            // timer each second or override intentional idle/schedule pauses.
            if (attack != null || night != null || school != null || waitingForInput ||
                waitingForMorning || waitingForSchool || cycleTimer.Enabled) return;
            Diag.Info("attack: restarting an unexpectedly stopped cycle");
            ScheduleDay(false);
        }
        private void AuditAttackWindow()
        {
            AttackForm current = attack;
            if (exiting || openingAttack || recovering || current == null || current.MixerMode || !current.CanRecoverVisibility) return;
            NightGuardResult result = attackGuard.Check(
                delegate {
                    DateTime start, end;
                    return !exiting && !recovering && Object.ReferenceEquals(current, attack) &&
                        current.CanRecoverVisibility && night == null && school == null &&
                        !IsBlocked(DateTime.Now, out start, out end) && !IsSchoolBlocked(DateTime.Now, out start, out end);
                },
                current.InspectVisibility, current.EnsureVisible, current.RecreateWindow);
            if (result == null || result.Cancelled) return;
            if (result.Error != null) Diag.Log("GameContext.AttackVisibility", result.Error);
            if (result.Repair != NightRepair.None)
                Diag.Info("attack visibility: " + result.Repair + "; before " + result.Before.Describe() +
                    "; after " + (result.After == null ? "unknown" : result.After.Describe()));
        }
        private void EnterNight(DateTime start, DateTime end)
        {
            Diag.Info("night: showing until " + end.ToString("s", CultureInfo.InvariantCulture));
            cycleTimer.Stop();
            waitingForMorning = false;
            audio.Begin(); // Idempotent: attack -> night retains the original mute.
            waitingForSchool = false;
            CloseSchool();
            AttackForm old = attack;
            attack = null;
            if (old != null)
            {
                old.FormClosed -= OnAttackClosed;
                old.Abort();
            }
            nightGuard.Reset();
            ReplaceNightWindow(start, end);
            AuditNightWindow(start, end);
        }
        private void ReplaceNightWindow(DateTime start, DateTime end)
        {
            // Replacement keeps the active night and its audio ownership. A new
            // top-level window belongs to the currently active virtual desktop.
            CloseNight();
            night = new NightForm(start, end, settings, RecoverUi);
            night.FormClosed += OnNightClosed;
            night.Show();
        }
        private void AuditNightWindow(DateTime start, DateTime end)
        {
            NightGuardResult result = nightGuard.Check(
                delegate {
                    DateTime currentStart, currentEnd;
                    return !exiting && IsBlocked(DateTime.Now, out currentStart, out currentEnd) && currentStart == start && currentEnd == end;
                },
                delegate { return night == null ? new NightWindowState() : night.InspectVisibility(); },
                delegate { if (night != null) night.EnsureVisible(); },
                delegate { ReplaceNightWindow(start, end); });
            if (result == null || result.Cancelled) return;
            if (result.Error != null) Diag.Log("GameContext.NightVisibility", result.Error);
            if (result.Repair != NightRepair.None)
                Diag.Info("night visibility: " + result.Repair + "; before " + result.Before.Describe() +
                    "; after " + (result.After == null ? "unknown" : result.After.Describe()));
        }
        private void OnNightClosed(object sender, FormClosedEventArgs e)
        {
            if (!Object.ReferenceEquals(sender, night)) return;
            night.FormClosed -= OnNightClosed;
            RestoreAudio();
            night = null;
            if (e.CloseReason == CloseReason.WindowsShutDown) Shutdown();
            // Unexpected disposal is repaired by the heartbeat.
        }
        private void CloseNight()
        {
            NightForm old = night;
            night = null;
            if (old == null) return;
            old.FormClosed -= OnNightClosed;
            old.Abort();
        }
        private void EnterSchool(DateTime start, DateTime end)
        {
            cycleTimer.Stop();
            waitingForMorning = false;
            waitingForSchool = true;
            audio.Begin();
            AttackForm old = attack;
            attack = null;
            if (old != null)
            {
                old.FormClosed -= OnAttackClosed;
                old.Abort();
            }
            CloseNight();
            CloseSchool();
            school = new SchoolForm(start, end, SkipSchool, RecoverUi);
            school.FormClosed += OnSchoolClosed;
            school.Show();
        }
        private void OnSchoolClosed(object sender, FormClosedEventArgs e)
        {
            if (!Object.ReferenceEquals(sender, school)) return;
            school.FormClosed -= OnSchoolClosed;
            school = null;
            audio.Restore();
            if (e.CloseReason == CloseReason.WindowsShutDown) Shutdown();
            // Unexpected disposal is repaired by the heartbeat.
        }
        private void CloseSchool()
        {
            SchoolForm old = school;
            school = null;
            if (old == null) return;
            old.FormClosed -= OnSchoolClosed;
            old.Abort();
        }
        private void SkipSchool()
        {
            if (exiting || !initialized || school == null) return;
            DateTime start, end;
            DateTime now = DateTime.Now;
            if (IsBlocked(now, out start, out end)) { CheckSchedule(); return; }
            if (!IsSchoolWindow(now, out start, out end) || school.EndTime != end)
            {
                CheckSchedule();
                return;
            }
            schoolSkipUntil = end;
            try
            {
                File.WriteAllText(Settings.FilePath("school-state.txt"), end.ToString("s", CultureInfo.InvariantCulture),
                    new UTF8Encoding(true));
            }
            catch (Exception ex) { Diag.Log("GameContext.SkipSchool.SaveState", ex); }
            CloseSchool();
            audio.Restore();
            ScheduleDay(false);
        }
        internal void RecoverUi() { RecoverUi(null); }
        internal void RecoverUi(Exception error)
        {
            if (exiting || recovering || showingFailureNotice) return;
            bool attackFailed = error != null && (attack != null || openingAttack);
            recovering = true;
            try
            {
                RestoreAudio();
                AttackForm old = attack;
                attack = null;
                if (old != null)
                {
                    old.FormClosed -= OnAttackClosed;
                    try { old.Abort(); }
                    catch (Exception ex) { Diag.Log("GameContext.RecoverUi.AbortAttack", ex); }
                }
                try { CloseNight(); }
                catch (Exception ex) { Diag.Log("GameContext.RecoverUi.CloseNight", ex); }
                try { CloseSchool(); }
                catch (Exception ex) { Diag.Log("GameContext.RecoverUi.CloseSchool", ex); }
            }
            finally
            {
                recovering = false;
                // Night and school recovery is retried by heartbeat; never recursively rebuild a broken form.
                try
                {
                    DateTime start, end;
                    DateTime now = DateTime.Now;
                    if (!IsBlocked(now, out start, out end) && !IsSchoolBlocked(now, out start, out end)) ScheduleDay(false);
                }
                finally { if (attackFailed) ShowAttackFailure(error); }
            }
        }
        private void ShowAttackFailure(Exception error)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (showingFailureNotice || (lastFailureNotice != 0 &&
                (now - lastFailureNotice) / (double)System.Diagnostics.Stopwatch.Frequency < 60)) return;
            lastFailureNotice = now;
            showingFailureNotice = true;
            try
            {
                ShowNotice("Атака сорвалась: " + error.Message + ". Подробности в errors.log", 8000);
            }
            catch (Exception ex) { Diag.Log("GameContext.ShowAttackFailure", ex); }
            finally { showingFailureNotice = false; }
        }
        internal void RestoreAudio() { RestoreAudioAt(DateTime.Now); }
        private void RestoreAudioAt(DateTime now)
        {
            if (night != null && now >= night.EndTime)
            {
                Diag.Info("night: ended; releasing application audio with master muted");
                audio.RestoreKeepingMuted();
            }
            else audio.Restore();
        }
        private void ShowInformation(string text)
        {
            MessageBox.Show(night != null ? (Form)night : school, text, "Глюкобой", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        private void ShowNotice(string text, int duration)
        {
            for (int i = notices.Count - 1; i >= 0; i--)
            {
                if (!notices[i].IsDisposed) { notices[i].Close(); notices[i].Dispose(); }
                notices.RemoveAt(i);
            }
            StartupNotice notice = new StartupNotice(text, duration);
            notice.Owner = night != null ? (Form)night : school != null ? (Form)school : attack;
            notices.Add(notice);
            notice.Show();
        }
        internal void Shutdown()
        {
            if (exiting) return;
            Diag.Info("process: orderly shutdown requested");
            exiting = true;
            try
            {
                cycleTimer.Stop();
                heartbeat.Stop();
                RestoreAudio();
                if (attack != null)
                {
                    AttackForm old = attack;
                    attack = null;
                    old.FormClosed -= OnAttackClosed;
                    try { old.Abort(); }
                    catch (Exception ex) { Diag.Log("GameContext.Shutdown.AbortAttack", ex); }
                }
                try { CloseNight(); }
                catch (Exception ex) { Diag.Log("GameContext.Shutdown.CloseNight", ex); }
                try { CloseSchool(); }
                catch (Exception ex) { Diag.Log("GameContext.Shutdown.CloseSchool", ex); }
                foreach (StartupNotice notice in notices)
                {
                    try { if (!notice.IsDisposed) { notice.Close(); notice.Dispose(); } }
                    catch (Exception ex) { Diag.Log("GameContext.Shutdown.CloseNotice", ex); }
                }
                notices.Clear();
            }
            finally
            {
                try { audio.Restore(); }
                catch (Exception ex) { Diag.Log("GameContext.Shutdown.RestoreAudio", ex); }
                try { shortcuts.Dispose(); }
                catch (Exception ex) { Diag.Log("GameContext.Shutdown.DisposeGameShortcuts", ex); }
                ExitThread();
            }
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Shutdown();
                cycleTimer.Dispose();
                heartbeat.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class GameShortcuts : IDisposable
    {
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private static readonly Func<Keys, short> ReadState = GetAsyncKeyState;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(Keys key);

        internal enum Command { None, Exit, Attack, Mixer }
        private bool held;

        // All combinations use the same physical keys in US and Russian layouts.
        // Look only at current key-down flags. Ignore Shift and earlier taps.
        internal static Command Poll(Func<Keys, short> state, ref bool held)
        {
            if (state(Keys.Q) >= 0 || state(Keys.Z) >= 0)
            {
                held = false;
                return Command.None;
            }
            bool exit = state(Keys.P) < 0 && state(Keys.M) < 0;
            bool attack = state(Keys.OemCloseBrackets) < 0 && state(Keys.OemQuestion) < 0;
            bool mixer = state(Keys.P) < 0 && state(Keys.L) < 0;
            bool wasHeld = held;
            held = exit || attack || mixer;
            if (wasHeld || !held || (exit && attack) || (mixer && (exit || attack))) return Command.None;
            if (mixer) return Command.Mixer;
            return exit ? Command.Exit : Command.Attack;
        }

        internal GameShortcuts(Action exit, Action attack, Action mixer)
        {
            timer.Interval = 40;
            timer.Tick += delegate
            {
                switch (Poll(ReadState, ref held))
                {
                    case Command.Exit: timer.Stop(); exit(); break;
                    case Command.Attack: attack(); break;
                    case Command.Mixer: mixer(); break;
                }
            };
            timer.Start();
        }

        public void Dispose() { timer.Dispose(); }
    }

    internal sealed class StartupNotice : Form
    {
        private readonly System.Windows.Forms.Timer lifetime;
        private readonly Font noticeFont;
        internal StartupNotice(string text, int milliseconds)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Color.FromArgb(0x17, 0x1B, 0x35);
            Padding = new Padding(20);
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            int width = Math.Min(620, Math.Max(1, area.Width - 32));
            noticeFont = new Font("Segoe UI", 18, FontStyle.Regular, GraphicsUnit.Pixel);
            Size measured = TextRenderer.MeasureText(text, noticeFont, new Size(Math.Max(1, width - 40), 2000),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int height = Math.Min(Math.Max(110, measured.Height + 40), Math.Max(1, area.Height - 32));
            Bounds = new Rectangle(area.Right - width - 16, area.Bottom - height - 16, width, height);
            Label message = new Label();
            message.Dock = DockStyle.Fill;
            message.Font = noticeFont;
            message.ForeColor = Color.FromArgb(0xA0, 0xF0, 0x00);
            message.TextAlign = ContentAlignment.MiddleLeft;
            message.UseMnemonic = false;
            message.Text = text;
            Controls.Add(message);
            lifetime = new System.Windows.Forms.Timer();
            lifetime.Interval = milliseconds;
            lifetime.Tick += Expire;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x00000080; return cp; }
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); lifetime.Start(); }
        private void Expire(object sender, EventArgs e) { lifetime.Stop(); Close(); }
        protected override void OnFormClosed(FormClosedEventArgs e) { lifetime.Stop(); base.OnFormClosed(e); }
        protected override void Dispose(bool disposing)
        {
            if (disposing && lifetime != null) lifetime.Dispose();
            base.Dispose(disposing);
            if (disposing && noticeFont != null) noticeFont.Dispose();
        }
    }

    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            internal uint cbSize;
            internal uint dwTime;
        }
        private static bool idleFailureLogged;
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
        internal static TimeSpan IdleTime()
        {
            try
            {
                LASTINPUTINFO info = new LASTINPUTINFO();
                info.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
                if (!GetLastInputInfo(ref info))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.dwTime));
            }
            catch (Exception ex)
            {
                if (!idleFailureLogged)
                {
                    idleFailureLogged = true;
                    Diag.Log("Native.IdleTime", ex);
                }
                return TimeSpan.Zero;
            }
        }
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetForegroundWindow(IntPtr window);
    }
}
