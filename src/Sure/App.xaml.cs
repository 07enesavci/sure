using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using Common;
using Microsoft.Win32;
using Sure.Core;
using Sure.Native;

namespace Sure
{
    public partial class App : Application
    {
        private static readonly TimeSpan SaveEvery = TimeSpan.FromSeconds(30);

        private AppHost? _host;
        private SettingsStore<PlayData>? _store;
        private PlayLog? _log;
        private Tray? _tray;
        private MainWindow? _window;
        private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
        private readonly Stopwatch _sinceTick = new Stopwatch(), _sinceSave = Stopwatch.StartNew();

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            _host = new AppHost("Sure", e.Args);
            if (!_host.IsFirst) { _host.SignalFirst(); Shutdown(); return; }
            _host.CatchCrashes(this);

            _store = new SettingsStore<PlayData>(_host.DataFolder, "sureler.json");
            var data = _store.Load();
            data.Normalize();
            _log = new PlayLog(data, ActiveProgram.NameOf);

            Theme.Start("#5FA8FF", "#1F6BD0", "#06182F", "#FFFFFF", _host.ForceDark);
            var autostart = new Autostart(_host.IsCustomData ? "Sure-deneme" : "Sure", Assembly.GetExecutingAssembly().Location);
            autostart.Repair();
            _window = new MainWindow(_log, autostart, Save);
            MainWindow = _window;
            _window.HiddenToTray += OnHiddenToTray;

            using (var stream = GetResourceStream(new Uri("Assets/app.ico", UriKind.Relative)).Stream)
                _tray = new Tray("Süre", new Icon(stream, System.Windows.Forms.SystemInformation.SmallIconSize), ShowWindow);
            _tray.Add("Pencereyi aç", ShowWindow);
            _tray.AddLine();
            _tray.Add("Çık", AppHost.Quit);

            SystemEvents.PowerModeChanged += OnPower;
            _timer.Tick += (_, __) => Tick();
            _sinceTick.Start();
            _timer.Start();

            _host.OnShowRequested(ShowWindow);
            if (!_host.StartHidden) ShowWindow();
        }

        private void Tick()
        {
            if (_log == null) return;
            var elapsed = _sinceTick.Elapsed;
            _sinceTick.Restart();
            _log.Tick(ActiveProgram.Exe(), DateTime.Now, elapsed);
            if (_log.Dirty && _sinceSave.Elapsed >= SaveEvery) Save();
            _window?.Refresh();
            if (_tray != null) _tray.Text = _log.Playing != null
                ? _log.Playing.Name + ": bugün " + Week.Duration(_log.Playing.On(DateTime.Today)) : "Süre";
        }

        private void Save()
        {
            if (_log == null || _store == null) return;
            _sinceSave.Restart();
            if (_store.Save(_log.Data)) _log.Dirty = false;
        }

        // Uykuda pil bitebilir; uyumadan önce kaydet.
        private void OnPower(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend) Dispatcher.Invoke(Save);
        }

        private void ShowWindow()
        {
            if (_window == null) return;
            _window.Show();
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Activate();
        }

        private void OnHiddenToTray()
        {
            if (_log == null || _log.Data.TrayHintShown) return;
            _log.Data.TrayHintShown = true;
            Save();
            _tray?.Tell("Süre saymaya devam ediyor", "Kapatmak için simgeye sağ tıkla, Çık'ı seç.");
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _timer.Stop();
            Theme.Stop();
            SystemEvents.PowerModeChanged -= OnPower;
            if (_log != null && _log.Dirty) Save();
            _tray?.Dispose();
            _host?.Dispose();
            base.OnExit(e);
        }
    }
}
