using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Media;
using Microsoft.Win32;

namespace CordShelf
{
    /// Tiny three-language helper. The app has a handful of strings, so a
    /// resource file setup would be more ceremony than content.
    static class Loc
    {
        static readonly string lang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

        public static string L(string english, string spanish, string chinese)
        {
            if (lang == "zh") return chinese;
            if (lang == "es") return spanish;
            return english;
        }
    }

    /// Set CORDSHELF_TRACE=1, or create %APPDATA%\CordShelf\trace.on, to log gestures to %APPDATA%\CordShelf\trace.log.
    static class Trace
    {
        static readonly bool on = Environment.GetEnvironmentVariable("CORDSHELF_TRACE") == "1"
                                  || File.Exists(Path.Combine(Settings.Dir, "trace.on"));

        public static void Write(string message)
        {
            if (!on) return;
            try
            {
                Directory.CreateDirectory(Settings.Dir);
                File.AppendAllText(Path.Combine(Settings.Dir, "trace.log"),
                                   DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine);
            }
            catch (Exception) { }
        }
    }

    /// Settings live in a plain key=value file under %APPDATA%\CordShelf.
    static class Settings
    {
#if TEST_CORDSHELF
        public static readonly string Dir = Path.Combine(Path.GetTempPath(), "CordShelf-test-" + Guid.NewGuid().ToString("N"));
        public static readonly string LocalDir = Dir;
        internal static readonly string PreviousLocalDir = Path.Combine(Dir, "previous");
#else
        public static readonly string Dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CordShelf");
        public static readonly string LocalDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CordShelf");
        internal static readonly string PreviousLocalDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClipCord");
#endif
        static readonly string file = Path.Combine(Dir, "settings.ini");
        static readonly string peggedFile = Path.Combine(Dir, "pegged.txt");
        static Dictionary<string, string> values;

        static Settings()
        {
#if !TEST_CORDSHELF
            ImportProfile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipCord"), Dir);
#endif
        }

        // Leave the old profile and absolute paths intact. Only import missing
        // settings and card records. Never copy screenshots or linked folders.
        internal static void ImportProfile(string previous, string destination)
        {
            foreach (var name in new[] { "settings.ini", "pegged.txt" })
            {
                string from = Path.Combine(previous, name), to = Path.Combine(destination, name);
                if (File.Exists(to) || !File.Exists(from)) continue;
                try
                {
                    Directory.CreateDirectory(destination);
                    File.Copy(from, to, false);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        static bool configBlocked, cardsBlocked;
        static readonly HashSet<string> removedWhileBlocked = new HashSet<string>();

        internal static string[] ReadRows(string path, ref bool blocked)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                string[] rows = File.ReadAllLines(path);
                blocked = false;
                return rows;
            }
            catch (FileNotFoundException) { blocked = false; return new string[0]; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            blocked = true;
            Trace.Write("Cannot read " + Path.GetFileName(path) + ". Writes suspended until a successful read.");
            return new string[0];
        }

        internal static void Commit(string path, Action<FileStream> write, bool backup, bool createOnly = false)
        {
            var tmp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), Guid.NewGuid().ToString("N") + ".tmp");
            using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                try { write(stream); stream.Flush(true); }
                catch { stream.Dispose(); File.Delete(tmp); throw; }
            }
            try
            {
                if (!createOnly && File.Exists(path)) File.Replace(tmp, path, backup ? path + ".bak" : null);
                else File.Move(tmp, path);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        static bool Store(string path, IEnumerable<string> rows, bool blocked)
        {
            if (blocked) return false;
            try
            {
                Directory.CreateDirectory(Dir);
                Commit(path, stream => {
                    // Small settings updates (including knot releases) share the buffered stream.
                    using (var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false), path == file ? 256 : 4096, true))
                        foreach (var row in rows) writer.WriteLine(row);
                }, true);
                return true;
            }
            catch (IOException ex) { Trace.Write(ex.Message); }
            catch (UnauthorizedAccessException ex) { Trace.Write(ex.Message); }
            return false;
        }

        static Dictionary<string, string> Values
        {
            get
            {
                if (values != null) return values;
                values = new Dictionary<string, string>();
                foreach (var row in ReadRows(file, ref configBlocked))
                {
                    int i = row.IndexOf('=');
                    if (i > 0) values[row.Substring(0, i)] = row.Substring(i + 1);
                }
                return values;
            }
        }

        public static bool Get(string key)
        {
            string v;
            return Values.TryGetValue(key, out v) && v == "1";
        }

        public static void Set(string key, bool on)
        {
            SetString(key, on ? "1" : "0");
        }

        /// A text setting, or null when it was never set.
        public static string GetString(string key)
        {
            string v;
            return Values.TryGetValue(key, out v) ? v : null;
        }

        static System.Windows.Threading.DispatcherTimer configRetry;
        static int configAttempts;
        static bool dirty;

        static void RecoverSettings()
        {
            if (!configBlocked) return;
            var pending = values;
            values = null;
            var recovered = Values;
            foreach (var pair in pending) recovered[pair.Key] = pair.Value;
            foreach (var removed in removedWhileBlocked) recovered.Remove(removed);
            if (!configBlocked) removedWhileBlocked.Clear();
        }

        public static void SetString(string key, string value)
        {
            var current = Values;
            bool retrying = configBlocked;
            if (retrying) { RecoverSettings(); current = Values; }
            if (value == null)
            {
                if (configBlocked) removedWhileBlocked.Add(key);
                if (!current.Remove(key) && !retrying) return;
            }
            else
            {
                removedWhileBlocked.Remove(key);
                current[key] = value;
            }
            dirty = true;
            configAttempts = 0;
            RetrySettings();
        }

        internal static bool FlushSettings()
        {
            if (!dirty) return true;
            RecoverSettings();
            if (configBlocked) return false;
            var lines = new List<string>();
            foreach (var kv in Values) lines.Add(kv.Key + "=" + kv.Value);
            dirty = !Store(file, lines, false);
            if (!dirty && configRetry != null) configRetry.Stop();
            return !dirty;
        }

        static void RetrySettings()
        {
            if (configRetry != null) configRetry.Stop();
            if (FlushSettings() || configAttempts >= 3) return;
            if (configRetry == null)
            {
                configRetry = new System.Windows.Threading.DispatcherTimer();
                configRetry.Tick += delegate { RetrySettings(); };
            }
            configRetry.Interval = TimeSpan.FromSeconds(1 << configAttempts++);
            configRetry.Start();
        }

        internal static bool CardsBlocked { get { return cardsBlocked; } }
        internal static bool StoreCards(IEnumerable<string> rows) { return Store(peggedFile, rows, cardsBlocked); }

        public static string[] Pegged
        {
            get { return ReadRows(peggedFile, ref cardsBlocked); }
            set { Store(peggedFile, value, cardsBlocked); }
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        internal static bool LegacyRun(string command)
        {
            string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "ClipCord", "ClipCord.exe");
            return !String.IsNullOrEmpty(command) && String.Equals(command.Trim().Trim('"'),expected,StringComparison.OrdinalIgnoreCase);
        }

        internal static bool StartupAllowed(byte[] status)
        {
            return status == null || (status.Length != 0 && (status[0] == 2 || status[0] == 6));
        }

        static bool AllowedByWindows(string name)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"))
                return StartupAllowed(key == null ? null : key.GetValue(name) as byte[]);
        }

        public static bool OpensAtLogin
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && !String.IsNullOrWhiteSpace(key.GetValue("CordShelf") as string) && AllowedByWindows("CordShelf");
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value && !AllowedByWindows("CordShelf"))
                        throw new InvalidOperationException(Loc.L("Enable CordShelf in Task Manager's Startup apps.",
                            "Activa CordShelf en las aplicaciones de inicio del Administrador de tareas.",
                            "请先在任务管理器的「启动应用」中启用 CordShelf。"));
                    var legacy = key.GetValue("ClipCord") as string;
                    if (value && LegacyRun(legacy) && File.Exists(legacy.Trim().Trim('"')) && AllowedByWindows("ClipCord"))
                        throw new InvalidOperationException(Loc.L("Turn off ClipCord startup first.", "Desactiva primero el inicio de ClipCord.", "请先关闭旧版 ClipCord 的开机启动，避免两个程序同时启动。"));
                    if (value) key.SetValue("CordShelf", "\"" + System.Reflection.Assembly.GetEntryAssembly().Location + "\"");
                    else key.DeleteValue("CordShelf", false);
                }
            }
        }
    }

    /// The three small sounds, synthesized once in memory: a light tink when
    /// a photo hangs, a soft pop when it leaves, and a paper rustle for the
    /// Recycle Bin. No files to ship, no volume surprises.
    static class Sounds
    {
        static SoundPlayer tink, pop, rustle;

        internal static void Shutdown()
        {
            foreach (var p in new[] { tink, pop, rustle })
            {
                if (p == null) continue;
                var stream = p.Stream;
                p.Dispose();
                if (stream != null) stream.Dispose();
            }
            tink = pop = rustle = null;
        }

        public static void Tink() { Play(ref tink, 0); }
        public static void Pop() { Play(ref pop, 1); }
        public static void Rustle() { Play(ref rustle, 2); }

        static void Play(ref SoundPlayer cache, int kind)
        {
            try
            {
                if (cache == null) cache = new SoundPlayer(new MemoryStream(Make(kind), false));
                cache.Play();
            }
            catch (Exception) { }
        }

        static byte[] Make(int kind)
        {
            const int rate = 44100;
            double seconds = kind == 0 ? 0.18 : kind == 1 ? 0.09 : 0.28;
            int n = (int)(rate * seconds);
            var samples = new short[n];
            var rnd = new Random(7);
            double phase = 0, low = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / rate, v;
                if (kind == 0)
                {
                    double env = Math.Exp(-t * 32);
                    v = 0.35 * env * (Math.Sin(2 * Math.PI * 1760 * t) * 0.7 + Math.Sin(2 * Math.PI * 3520 * t) * 0.3);
                }
                else if (kind == 1)
                {
                    double f = 420 - 2400 * t;
                    phase += 2 * Math.PI * f / rate;
                    double env = Math.Sin(Math.PI * Math.Min(1, t / seconds)) * Math.Exp(-t * 18);
                    v = 0.28 * env * Math.Sin(phase);
                }
                else
                {
                    low += (rnd.NextDouble() * 2 - 1 - low) * 0.35;
                    double env = Math.Sin(Math.PI * t / seconds) * (0.6 + 0.4 * Math.Sin(t * 90));
                    v = 0.22 * env * low;
                }
                samples[i] = (short)(Math.Max(-1, Math.Min(1, v)) * short.MaxValue);
            }
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + n * 2);
            w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2);
            w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(n * 2);
            foreach (var s in samples) w.Write(s);
            return ms.ToArray();
        }
    }

    /// A damped spring, integrated by hand every frame. The Mac version gets
    /// these from SwiftUI; here each value that moves owns one.
    class Spring
    {
        public double Value, Velocity, Target;
        double k, c;

        /// SwiftUI's spring(response:dampingFraction:).
        public Spring(double response, double damping, double value)
        {
            SetResponse(response, damping);
            Value = Target = value;
        }

        public void SetResponse(double response, double damping)
        {
            k = Math.Pow(2 * Math.PI / response, 2);
            c = 4 * Math.PI * damping / response;
        }

        /// SwiftUI's interpolatingSpring(stiffness:damping:), unit mass.
        public void SetStiffness(double stiffness, double damping)
        {
            k = stiffness;
            c = damping;
        }

        public void Step(double dt)
        {
            // Small sub-steps keep stiff springs stable at any frame rate.
            int steps = Math.Max(1, (int)Math.Ceiling(dt / (1.0 / 240)));
            double h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                double a = -k * (Value - Target) - c * Velocity;
                Velocity += a * h;
                Value += Velocity * h;
            }
        }

        public bool Settled
        {
            get { return Math.Abs(Value - Target) < 0.001 && Math.Abs(Velocity) < 0.001; }
        }
    }

    static class Ease
    {
        public static double InOutCubic(double x)
        {
            return x < 0.5 ? 4 * x * x * x : 1 - Math.Pow(-2 * x + 2, 3) / 2;
        }

        public static double Smooth(double x, double a, double b)
        {
            double t = Math.Max(0, Math.Min(1, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        public static double OutQuad(double x) { return 1 - (1 - x) * (1 - x); }
    }
}
