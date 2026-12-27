using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Automation;
using Common.Tests;
using Sure.Core;
using Sure.Native;
using Xunit;

namespace Sure.Tests
{
    [Trait("Category", "Desktop")]
    public sealed class DesktopTests : IDisposable
    {
        private readonly string _data = Path.Combine(Path.GetTempPath(), "sure-ui-" + Guid.NewGuid().ToString("N"));
        private RunningApp? _app;
        private AutomationElement? _main;

        private void Open(params string[] games)
        {
            Directory.CreateDirectory(_data);
            if (games.Length > 0) File.WriteAllText(Path.Combine(_data, "sureler.json"), "{\"Games\":[" + string.Join(",", games) + "]}");
            _app = new RunningApp(new Uri(typeof(App).Assembly.CodeBase).LocalPath, "", _data);
            _main = _app.Window("Süre");
        }

        private static string Saved(string name, int hours, int daysAgo) =>
            "{\"Key\":\"" + name + "\",\"Name\":\"" + name + "\",\"Days\":{\"" + PlayLog.DayKey(DateTime.Today.AddDays(-daysAgo)) + "\":" + hours * 3600 + "},\"LastPlayed\":\"" + PlayLog.DayKey(DateTime.Today.AddDays(-daysAgo)) + "\"}";

        private string Text(string id) => _main!.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id))?.Current.Name ?? "";
        private void Press(string id) => RunningApp.Press(RunningApp.ById(_main!, id));
        private AutomationElement? Row(string start) => _main!.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button))
            .Cast<AutomationElement>().FirstOrDefault(e => e.Current.Name.StartsWith(start, StringComparison.Ordinal));

        [Fact]
        public void Kayitlar_gorunur_suzulur_ve_hafta_degisir()
        {
            Open(Saved("Alfa", 3, 0), Saved("Beta", 1, 0));
            Wait.Until("toplam", () => Text("TotalText") == "4 sa");
            RunningApp.Press(Row("Alfa")!);
            Wait.Until("süzüldü", () => Text("TotalText") == "3 sa" && Text("ScopeText") == "Alfa");
            RunningApp.Press(Row("Alfa")!);
            Wait.Until("süzgeç kalktı", () => Text("TotalText") == "4 sa");
            Assert.False(RunningApp.ById(_main!, "NextButton").Current.IsEnabled);
            Press("BackButton");
            Wait.Until("önceki hafta", () => Text("TotalText") == "0 dk");
            Press("NextButton");
            Wait.Until("bu hafta", () => Text("TotalText") == "4 sa");
        }

        [Fact]
        public void Bos_baslar_kapatinca_calismaya_devam_eder()
        {
            Open();
            Wait.Until("boş", () => Text("TotalText") == "0 dk");
            ((WindowPattern)_main!.GetCurrentPattern(WindowPattern.Pattern)).Close();
            System.Threading.Thread.Sleep(1500);
            Assert.False(_app!.Process.HasExited);
        }

        [UnlockedFact]
        public void Ondeki_oyunu_sayar()
        {
            // Test penceresi testhost.exe'ye ait; onu oyun olarak ekle.
            var exe = ActiveProgram.PathOf((uint)System.Diagnostics.Process.GetCurrentProcess().Id)!;
            Open("{\"Key\":\"" + GameId.From(exe).Key.Replace("\\", "\\\\") + "\",\"Name\":\"Deneme\"}");
            using var windows = new TestWindows();
            windows.Front(windows.Open(new Rectangle(50, 50, 300, 200), Color.White, "Oyun"));
            Wait.Until("oynanıyor", () => Row("Deneme, bu hafta 1 dk'dan az") != null, 6000);
        }

        [UnlockedFact]
        public void Oturum_kapanirken_sayilan_sure_kaydedilir()
        {
            var exe = ActiveProgram.PathOf((uint)System.Diagnostics.Process.GetCurrentProcess().Id)!;
            Open("{\"Key\":\"" + GameId.From(exe).Key.Replace("\\", "\\\\") + "\",\"Name\":\"Deneme\"}");
            using var windows = new TestWindows();
            windows.Front(windows.Open(new Rectangle(50, 50, 300, 200), Color.White, "Oyun"));
            Wait.Until("oynanıyor", () => Row("Deneme, bu hafta 1 dk'dan az") != null, 6000);
            _app!.EndSession();
            var saved = _app.ReadData("sureler.json");
            Assert.Contains("\"" + PlayLog.DayKey(DateTime.Today) + "\":", saved);
            Assert.Contains("\"TrayHintShown\":false", saved);
        }

        [Fact]
        public void Acilista_baslama_kaydi_yazilir_ve_silinir()
        {
            var start = new Autostart("Sure-test-" + Guid.NewGuid().ToString("N"), @"C:\a b\Sure.exe");
            try
            {
                Assert.False(start.Enabled);
                Assert.True(start.Set(true)); Assert.True(start.Enabled);
            }
            finally { start.Set(false); }
            Assert.False(start.Enabled);
        }

        public void Dispose()
        {
            try { _app?.ThrowIfCrashed(); }
            finally { _app?.Dispose(); if (Directory.Exists(_data)) Directory.Delete(_data, true); }
        }
    }
}
