using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Common
{
    /// <summary>Windows'un açık/koyu tercihini izler ve renkleri uygulama kaynaklarına yazar.</summary>
    public static class Theme
    {
        private static Color _accentDark, _accentLight, _inkDark, _inkLight;
        private static bool? _forced;

        public static bool IsDark { get; private set; }
        public static event Action? Changed;

        /// <param name="inkDark">Koyu temada vurgu rengi üstündeki yazının rengi.</param>
        /// <param name="inkLight">Açık temada vurgu rengi üstündeki yazının rengi.</param>
        /// <param name="forceDark">Test ve ekran görüntüsü için temayı sabitler.</param>
        public static void Start(string accentDark, string accentLight, string inkDark, string inkLight, bool? forceDark = null)
        {
            _accentDark = Parse(accentDark);
            _accentLight = Parse(accentLight);
            _inkDark = Parse(inkDark);
            _inkLight = Parse(inkLight);
            _forced = forceDark;
            Apply();
            SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
        }

        public static void Stop() => SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;

        public static Color Accent => IsDark ? _accentDark : _accentLight;

        private static void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General) return;
            Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (ReadSystemDark() == IsDark) return;
                Apply();
            }));
        }

        private static bool ReadSystemDark()
        {
            if (_forced.HasValue) return _forced.Value;
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
            }
            catch (Exception e) when (e is System.Security.SecurityException || e is UnauthorizedAccessException || e is System.IO.IOException)
            {
                return false;
            }
        }

        private static void Apply()
        {
            IsDark = ReadSystemDark();
            Set("Bg", IsDark ? "#17181B" : "#F6F6F8");
            Set("Surface", IsDark ? "#202226" : "#FFFFFF");
            Set("Hover", IsDark ? "#2B2E33" : "#ECEDF0");
            Set("Line", IsDark ? "#33363C" : "#DCDEE3");
            Set("Control", IsDark ? "#7C818B" : "#83878F");
            Set("Ink", IsDark ? "#F1F2F4" : "#1A1C20");
            Set("Ink2", IsDark ? "#A9AEB8" : "#5A5F69");
            Set("Danger", IsDark ? "#FF8A80" : "#B3261E");
            Set("Accent", Accent);
            Set("AccentInk", IsDark ? _inkDark : _inkLight);
            Set("AccentSoft", Color.FromArgb(IsDark ? (byte)46 : (byte)38, Accent.R, Accent.G, Accent.B));

            if (Application.Current != null)
                foreach (Window w in Application.Current.Windows) Frame(w);
            Changed?.Invoke();
        }

        /// <summary>Pencerenin başlık çubuğunu temaya uydurur.</summary>
        public static void Frame(Window window)
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero || window.WindowStyle == WindowStyle.None) return;
            int dark = IsDark ? 1 : 0;
            DwmSetWindowAttribute(handle, 20, ref dark, 4);
            var bg = ((SolidColorBrush)Application.Current.Resources["Bg"]).Color;
            int caption = bg.R | (bg.G << 8) | (bg.B << 16);
            DwmSetWindowAttribute(handle, 35, ref caption, 4); // Windows 11; eskilerde etkisiz
        }

        private static void Set(string key, string hex) => Set(key, Parse(hex));

        private static void Set(string key, Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            Application.Current.Resources[key] = brush;
        }

        private static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }
}
