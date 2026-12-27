using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace Common
{
    /// <summary>Tek kopya çalışma, veri klasörü ve beklenmeyen hata kaydı.</summary>
    public sealed class AppHost : IDisposable
    {
        private readonly Mutex _mutex;
        private readonly EventWaitHandle _showSignal;
        private RegisteredWaitHandle? _wait;
        private bool _crashed;

        public string Name { get; }
        public string DataFolder { get; }
        public bool IsFirst { get; }
        /// <summary>Test veya deneme verisiyle çalışıyor; sistem ayarlarına asıl adıyla dokunmamalı.</summary>
        public bool IsCustomData { get; }
        public bool StartHidden { get; }
        public bool? ForceDark { get; }

        /// <remarks>
        /// "--veri KLASÖR" başka bir veri klasörü kullanır (testler gerçek ayarlara dokunmasın diye),
        /// "--gizli" pencereyi açmadan başlatır, "--tema koyu|acik" temayı sabitler.
        /// </remarks>
        public AppHost(string name, string[] args)
        {
            Name = name;
            var custom = Value(args, "--veri");
            IsCustomData = custom != null;
            DataFolder = custom != null
                ? Path.GetFullPath(custom)
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), name);
            StartHidden = args.Contains("--gizli");
            var theme = Value(args, "--tema");
            ForceDark = theme == "koyu" ? true : theme == "acik" ? false : (bool?)null;

            var id = name + (custom == null ? "" : "." + StableHash(DataFolder.ToLowerInvariant()));
            _mutex = new Mutex(false, @"Local\" + id + ".tek");
            _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + id + ".goster");
            try { IsFirst = _mutex.WaitOne(0); }
            catch (AbandonedMutexException) { IsFirst = true; }
        }

        /// <summary>Program zaten açıksa onun penceresini öne getirtir.</summary>
        public void SignalFirst()
        {
            AllowSetForegroundWindow(-1); // öne gelme izni yeni açılan bu süreçte; ilk kopyaya devret
            _showSignal.Set();
        }

        /// <summary>Program kapanıyor: pencereler gizlenmek yerine gerçekten kapanmalı.</summary>
        public static bool Quitting { get; private set; }

        public static void Quit()
        {
            Quitting = true;
            Application.Current?.Shutdown();
        }

        public void OnShowRequested(Action show)
        {
            _wait = ThreadPool.RegisterWaitForSingleObject(_showSignal,
                (_, __) => Application.Current?.Dispatcher.BeginInvoke(show), null, Timeout.Infinite, false);
        }

        public void CatchCrashes(Application app)
        {
            app.SessionEnding += (_, __) => Quitting = true;
            app.DispatcherUnhandledException += (_, e) =>
            {
                Log(e.Exception);
                e.Handled = true;
                if (_crashed) return; // her saniye çalışan zamanlayıcı üst üste kutu açmasın
                _crashed = Quitting = true;
                MessageBox.Show("Beklenmeyen bir hata oldu ve program kapanacak.\n\nAyrıntı: " + LogPath,
                    app.MainWindow?.Title ?? Name, MessageBoxButton.OK, MessageBoxImage.Error);
                app.Shutdown(1);
            };
            AppDomain.CurrentDomain.UnhandledException += (_, e) => Log(e.ExceptionObject as Exception);
        }

        public string LogPath => Path.Combine(DataFolder, "hata.log");

        private void Log(Exception? e)
        {
            try
            {
                Directory.CreateDirectory(DataFolder);
                File.AppendAllText(LogPath, DateTime.Now.ToString("s") + " " + e + Environment.NewLine);
            }
            catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { }
        }

        private static string? Value(string[] args, string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private static string StableHash(string text)
        {
            uint hash = 2166136261;
            foreach (var c in text) hash = unchecked((hash ^ c) * 16777619);
            return hash.ToString("x8");
        }

        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int pid);

        public void Dispose()
        {
            _wait?.Unregister(null);
            if (IsFirst) { try { _mutex.ReleaseMutex(); } catch (ApplicationException) { } }
            _mutex.Dispose();
            _showSignal.Dispose();
        }
    }
}
