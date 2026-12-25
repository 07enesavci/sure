using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Sure.Native
{
    /// <summary>Öndeki pencerenin hangi programa ait olduğunu bulur. Ekran içeriğine ve tuşlara bakmaz.</summary>
    internal static class ActiveProgram
    {
        private static IntPtr _lastWindow;
        private static uint _lastPid;
        private static string? _lastExe;

        public static string? Exe()
        {
            var window = GetForegroundWindow();
            if (window == IntPtr.Zero || IsIconic(window)) return null;
            GetWindowThreadProcessId(window, out var pid);
            if (window == _lastWindow && pid == _lastPid && _lastExe != null && !IsStoreFrame(_lastExe)) return _lastExe;
            _lastWindow = window;
            _lastPid = pid;
            _lastExe = PathOf(pid);
            return _lastExe != null && IsStoreFrame(_lastExe) ? StoreApp(window, pid) : _lastExe;
        }

        /// <summary>Mağaza uygulamalarının penceresini ApplicationFrameHost taşır; asıl program içindeki alt penceredir.</summary>
        private static bool IsStoreFrame(string exe) => exe.EndsWith(@"\ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);

        private static string? StoreApp(IntPtr frame, uint framePid)
        {
            string? found = null;
            EnumChildWindows(frame, (child, _) =>
            {
                GetWindowThreadProcessId(child, out var pid);
                if (pid == framePid) return true;
                found = PathOf(pid);
                return found == null;
            }, IntPtr.Zero);
            return found;
        }

        public static string? PathOf(uint pid)
        {
            var process = OpenProcess(0x1000, false, pid);
            if (process == IntPtr.Zero) return null;
            try
            {
                var text = new StringBuilder(1024);
                var size = text.Capacity;
                return QueryFullProcessImageNameW(process, 0, text, ref size) ? text.ToString() : null;
            }
            finally { CloseHandle(process); }
        }

        /// <summary>Penceresi açık programlar; "Oyun ekle" menüsü için.</summary>
        public static List<string> OpenPrograms()
        {
            var own = (uint)Process.GetCurrentProcess().Id;
            var found = new List<string>();
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
            EnumWindows((window, _) =>
            {
                if (!IsWindowVisible(window) || GetWindowTextLengthW(window) == 0 || (GetWindowLongW(window, -20) & 0x80) != 0) return true;
                if (DwmGetWindowAttribute(window, 14, out var cloaked, 4) == 0 && cloaked != 0) return true;
                GetWindowThreadProcessId(window, out var pid);
                if (pid == own) return true;
                var exe = PathOf(pid);
                if (exe != null && IsStoreFrame(exe)) exe = StoreApp(window, pid);
                if (exe != null && !exe.StartsWith(windows, StringComparison.OrdinalIgnoreCase)) found.Add(exe);
                return true;
            }, IntPtr.Zero);
            return found.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static string NameOf(string exe)
        {
            try
            {
                var info = FileVersionInfo.GetVersionInfo(exe);
                foreach (var name in new[] { info.FileDescription, info.ProductName })
                    if (!string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 60) return name.Trim();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { }
            return Path.GetFileNameWithoutExtension(exe);
        }

        private delegate bool EnumProc(IntPtr window, IntPtr data);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern int GetWindowTextLengthW(IntPtr window);
        [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr window, int index);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumProc proc, IntPtr data);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, StringBuilder text, ref int size);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);
    }
}
