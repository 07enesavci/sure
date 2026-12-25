using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sure.Core;

namespace Sure
{
    /// <summary>Oyun listesinin bir satırı.</summary>
    public sealed class GameRow
    {
        private static readonly Dictionary<string, ImageSource?> Icons = new Dictionary<string, ImageSource?>();

        public GameRow(Game game, double weekSeconds, DateTime today, bool playing, bool filtered)
        {
            Game = game;
            WeekText = weekSeconds > 0 ? Week.Duration(weekSeconds) : "–";
            TotalText = Week.Duration(game.Total);
            Last = playing ? "Şu an oynanıyor" : Week.LastPlayed(game.LastDay, today);
            Playing = playing;
            Filtered = filtered;
            Icon = IconOf(game.Exe);
        }

        public Game Game { get; }
        public string Name => Game.Name;
        public string Initial => Name.Length > 0 ? Name.Substring(0, 1).ToUpper(Week.Turkish) : "?";
        public string Last { get; }
        public string WeekText { get; }
        public string TotalText { get; }
        public bool Playing { get; }
        /// <summary>Grafik yalnızca bu oyunu gösteriyor.</summary>
        public bool Filtered { get; }
        public ImageSource? Icon { get; }
        public bool NoIcon => Icon == null;
        public string Spoken => Name + ", bu hafta " + WeekText + ", toplam " + TotalText;

        private static ImageSource? IconOf(string exe)
        {
            if (exe.Length == 0) return null;
            if (Icons.TryGetValue(exe, out var cached)) return cached;
            ImageSource? result = null;
            try
            {
                if (File.Exists(exe))
                {
                    using var icon = System.Drawing.Icon.ExtractAssociatedIcon(exe);
                    if (icon != null)
                    {
                        result = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        result.Freeze();
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception) { }
            return Icons[exe] = result;
        }
    }
}
