using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using Xunit;

namespace Common.Tests
{
    /// <summary>Gerçek klavye, fare ve ekran gerektirir; oturum kilitliyken atlanır.</summary>
    public sealed class UnlockedFactAttribute : FactAttribute
    {
        public UnlockedFactAttribute() { if (Session.Locked) Skip = "Oturum kilitli: gerçek girdi gönderilemiyor"; }
    }

    /// <summary>Pencereye ileti gönderme ve içeriğini okuma. Kilitliyken de çalışır.</summary>
    public static class WindowTools
    {
        public static List<IntPtr> Of(int pid, string title)
        {
            var found = new List<IntPtr>();
            EnumWindows((w, _) =>
            {
                GetWindowThreadProcessId(w, out var owner);
                var text = new StringBuilder(200);
                GetWindowTextW(w, text, 200);
                if (owner == pid && text.ToString() == title && IsWindowVisible(w)) found.Add(w);
                return true;
            }, IntPtr.Zero);
            return found;
        }

        public static Bitmap Picture(IntPtr window)
        {
            GetWindowRect(window, out var r);
            var bmp = new Bitmap(Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top));
            using var g = Graphics.FromImage(bmp);
            var dc = g.GetHdc();
            PrintWindow(window, dc, 2);
            g.ReleaseHdc(dc);
            return bmp;
        }

        /// <summary>Gerçek fareyi sürükler; yalnızca oturum açıkken işe yarar.</summary>
        public static void RealDrag(int pid, params (int X, int Y)[] points)
        {
            RequireFront(pid);
            SetCursorPos(points[0].X, points[0].Y);
            System.Threading.Thread.Sleep(60);
            mouse_event(2, 0, 0, 0, IntPtr.Zero);
            foreach (var p in points) { SetCursorPos(p.X, p.Y); mouse_event(1, 0, 0, 0, IntPtr.Zero); System.Threading.Thread.Sleep(30); }
            mouse_event(4, 0, 0, 0, IntPtr.Zero);
            System.Threading.Thread.Sleep(60);
        }

        /// <summary>Beklenen program önde değilse gerçek girdi göndermez; tuşlar kullanıcının penceresine gitmesin.</summary>
        public static void RequireFront(int pid) => Wait.Until("beklenen program önde", () =>
        {
            GetWindowThreadProcessId(TestWindows.GetForegroundWindow(), out var front);
            return front == pid;
        }, 3000);

        public static int ExStyle(IntPtr window) => GetWindowLongW(window, -20);

        [StructLayout(LayoutKind.Sequential)] private struct R { public int Left, Top, Right, Bottom; }
        private delegate bool EnumProc(IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr l);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr w, out int pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr w, StringBuilder t, int n);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr w, out R r);
        [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr w, IntPtr dc, uint flags);
        [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int x, int y, int data, IntPtr extra);
        [DllImport("user32.dll")] private static extern int GetWindowLongW(IntPtr w, int index);
    }

    public static class SendKeys2
    {
        [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
        public static void Tap(int pid, params byte[] keys)
        {
            WindowTools.RequireFront(pid);
            foreach (var k in keys) keybd_event(k, 0, 0, IntPtr.Zero);
            System.Threading.Thread.Sleep(30);
            for (var i = keys.Length - 1; i >= 0; i--) keybd_event(keys[i], 0, 2, IntPtr.Zero);
            System.Threading.Thread.Sleep(60);
        }
    }
}
