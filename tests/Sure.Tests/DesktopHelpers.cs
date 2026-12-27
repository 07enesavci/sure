using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;
using Xunit;

namespace Common.Tests
{
    /// <summary>Gerçek exe'yi geçici veri klasörüyle açar ve düğmelerine erişilebilirlik arayüzünden basar.</summary>
    public sealed class RunningApp : IDisposable
    {
        public Process Process { get; }
        public string Data { get; }
        private readonly string _exe;
        private readonly bool _ownsData;

        public RunningApp(string exe, string arguments = "", string? data = null)
        {
            _exe = exe;
            _ownsData = data == null;
            Data = data ?? Path.Combine(Path.GetTempPath(), "arac-test-" + Guid.NewGuid().ToString("N"));
            Process = Launch(arguments);
        }

        public Process Launch(string arguments) =>
            Process.Start(new ProcessStartInfo(_exe, "--tema koyu --veri \"" + Data + "\" " + arguments) { UseShellExecute = true })!; // çıktı borusunu devralmasın

        public AutomationElement Window(string title) => Wait.For("pencere: " + title, () =>
        {
            ThrowIfCrashed();
            return AutomationElement.RootElement.FindFirst(TreeScope.Children, new AndCondition(
                new PropertyCondition(AutomationElement.ProcessIdProperty, Process.Id),
                new PropertyCondition(AutomationElement.NameProperty, title)));
        }, 30000); // soğuk makinede ilk WPF açılışı 8 saniyeyi aşabiliyor

        /// <summary>Veri dosyasının içeriği; yoksa veya o an yazılıyorsa boş.</summary>
        public string ReadData(string name)
        {
            try { return File.ReadAllText(Path.Combine(Data, name)); }
            catch (IOException) { return ""; }
        }

        /// <summary>Windows oturumu kapatırken gönderdiği iletileri yollar ve programın kapanmasını bekler.</summary>
        public void EndSession()
        {
            var windows = new List<IntPtr>();
            foreach (ProcessThread thread in Process.Threads)
                EnumThreadWindows(thread.Id, (w, _) => { windows.Add(w); return true; }, IntPtr.Zero);
            foreach (var w in windows) SendMessageTimeoutW(w, 0x0011, IntPtr.Zero, IntPtr.Zero, 2, 3000, out _);
            foreach (var w in windows) SendMessageTimeoutW(w, 0x0016, new IntPtr(1), IntPtr.Zero, 2, 3000, out _);
            if (!Process.WaitForExit(8000)) throw new TimeoutException("oturum kapanınca program kapanmadı");
        }

        private delegate bool EnumProc(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumThreadWindows(int thread, EnumProc proc, IntPtr data);
        [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeoutW(IntPtr window, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);

        public void ThrowIfCrashed()
        {
            var log = Path.Combine(Data, "hata.log");
            if (File.Exists(log)) throw new Xunit.Sdk.XunitException(File.ReadAllText(log));
        }

        public static AutomationElement Find(AutomationElement root, string name) => Wait.For("öğe: " + name, () =>
            root.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.NameProperty, name),
                new NotCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text)))));

        public static AutomationElement ById(AutomationElement root, string id) => Wait.For("öğe: " + id, () =>
            root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id)));

        public static void Press(AutomationElement element)
        {
            if (element.TryGetCurrentPattern(InvokePattern.Pattern, out var invoke)) ((InvokePattern)invoke).Invoke();
            else ((TogglePattern)element.GetCurrentPattern(TogglePattern.Pattern)).Toggle();
        }

        public void Dispose()
        {
            if (!Process.HasExited) { Process.Kill(); Process.WaitForExit(5000); }
            Process.Dispose();
            if (!_ownsData || !Directory.Exists(Data)) return;
            try { ThrowIfCrashed(); }
            finally { Directory.Delete(Data, true); }
        }
    }

    public static class Wait
    {
        public static T For<T>(string what, Func<T?> get, int ms = 8000) where T : class
        {
            var clock = Stopwatch.StartNew();
            while (true)
            {
                var value = get();
                if (value != null) return value;
                if (clock.ElapsedMilliseconds > ms) throw new TimeoutException(what);
                Thread.Sleep(40);
            }
        }

        public static void Until(string what, Func<bool> ok, int ms = 5000)
        {
            var clock = Stopwatch.StartNew();
            while (!ok())
            {
                if (clock.ElapsedMilliseconds > ms) throw new TimeoutException(what);
                Thread.Sleep(20);
            }
        }
    }

    /// <summary>Kendi iş parçacığında duran deneme pencereleri.</summary>
    public sealed class TestWindows : IDisposable
    {
        private readonly Thread _thread;
        private readonly Control _pump = new Control();
        private readonly List<Form> _forms = new List<Form>();

        public TestWindows()
        {
            var ready = new ManualResetEventSlim();
            _thread = new Thread(() => { _ = _pump.Handle; ready.Set(); Application.Run(); });
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.IsBackground = true;
            _thread.Start();
            ready.Wait();
        }

        public T Do<T>(Func<T> work) => (T)_pump.Invoke(work);
        public void Do(Action work) => _pump.Invoke(work);

        public Form Open(Rectangle bounds, Color color, string title, Form? owner = null) => Do(() =>
        {
            var form = new Form
            {
                FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual,
                Bounds = bounds, BackColor = color, Text = title, ShowInTaskbar = false,
            };
            if (owner != null) form.Show(owner); else form.Show();
            _forms.Add(form);
            return form;
        });

        /// <summary>Windows öne gelmeyi kısıtlar; öndeki iş parçacığına bağlanınca izin verir.</summary>
        /// <remarks>Kilitliyken kimse öne gelemez; o zaman aynı olay NotifyWinEvent ile duyurulur.</remarks>
        public void Front(Form form)
        {
            var handle = Do(() => form.Handle);
            if (Session.Locked)
            {
                Do(() => { form.BringToFront(); NotifyWinEvent(0x0003, handle, 0, 0); });
                return;
            }
            Front(handle, form.Text);
        }

        /// <summary>Başka programın penceresi de olabilir.</summary>
        public void Front(IntPtr handle, string name)
        {
            Wait.Until("öne gelme: " + name, () =>
            {
                if (GetForegroundWindow() == handle) return true;
                Do(() =>
                {
                    var other = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);
                    var me = GetCurrentThreadId();
                    var joined = other != 0 && other != me && AttachThreadInput(me, other, true);
                    BringWindowToTop(handle);
                    SetForegroundWindow(handle);
                    if (joined) AttachThreadInput(me, other, false);
                });
                return GetForegroundWindow() == handle;
            });
        }

        public void Dispose()
        {
            Do(() => { foreach (var f in Enumerable.Reverse(_forms)) if (!f.IsDisposed) f.Close(); Application.ExitThread(); });
            _thread.Join(3000);
        }

        [DllImport("user32.dll")] private static extern void NotifyWinEvent(uint evt, IntPtr w, int obj, int child);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr w);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr w, IntPtr pid);
        [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint a, uint b, bool join);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    }

    public static class Session
    {
        /// <summary>Oturum kilitliyken ekran okunamaz ve hiçbir pencere öne gelemez.</summary>
        public static bool Locked { get; } = ReadLocked();

        private static bool ReadLocked()
        {
            if (!WTSQuerySessionInformationW(IntPtr.Zero, -1, 25, out var data, out _)) return false;
            try { return Marshal.ReadInt32(data, 16) == 0; } // WTSINFOEX_LEVEL1.SessionFlags
            finally { WTSFreeMemory(data); }
        }

        [DllImport("wtsapi32.dll")] private static extern bool WTSQuerySessionInformationW(IntPtr server, int session, int info, out IntPtr data, out int size);
        [DllImport("wtsapi32.dll")] private static extern void WTSFreeMemory(IntPtr data);
    }

    public static class ScreenPixels
    {
        public static Color At(int x, int y)
        {
            using var bmp = new Bitmap(1, 1);
            using var g = Graphics.FromImage(bmp);
            g.CopyFromScreen(x, y, 0, 0, new Size(1, 1));
            return bmp.GetPixel(0, 0);
        }

        public static void Save(Rectangle area, string file)
        {
            using var bmp = new Bitmap(area.Width, area.Height);
            using var g = Graphics.FromImage(bmp);
            g.CopyFromScreen(area.Left, area.Top, 0, 0, area.Size);
            bmp.Save(file);
        }
    }
}
