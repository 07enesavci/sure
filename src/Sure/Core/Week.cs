using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sure.Core
{
    /// <summary>Pazartesiden pazara bir haftanın özeti.</summary>
    public sealed class Week
    {
        public static readonly CultureInfo Turkish = new CultureInfo("tr-TR");

        public Week(IReadOnlyList<Game> games, DateTime anyDay)
        {
            First = StartOf(anyDay);
            Days = Enumerable.Range(0, 7).Select(i => games.Sum(g => g.On(First.AddDays(i)))).ToArray();
            Total = Days.Sum();
            Previous = games.Sum(g => g.Between(First.AddDays(-7), 7));
        }

        public DateTime First { get; }
        /// <summary>Saniye, pazartesiden başlar.</summary>
        public double[] Days { get; }
        public double Total { get; }
        public double Previous { get; }

        public static DateTime StartOf(DateTime day) => day.Date.AddDays(-(((int)day.DayOfWeek + 6) % 7));

        public string Label
        {
            get
            {
                var last = First.AddDays(6);
                return First.Month == last.Month
                    ? First.Day + " – " + last.ToString("d MMMM", Turkish)
                    : First.ToString("d MMM", Turkish) + " – " + last.ToString("d MMM", Turkish);
            }
        }

        /// <summary>Eksen için en çok 4 aralık veren yuvarlak adım (saniye).</summary>
        public static double AxisStep(double max)
        {
            foreach (var minutes in new[] { 5, 15, 30, 60, 120, 180, 240, 360 })
                if (max <= minutes * 60 * 4) return minutes * 60;
            return 6 * 3600;
        }

        /// <summary>Eksen dar: "1 sa 30 dk" yerine "1,5 sa".</summary>
        public static string AxisLabel(double seconds) =>
            seconds < 3600 ? seconds / 60 + " dk" : (seconds / 3600).ToString("0.##", Turkish) + " sa";

        public static string Duration(double seconds)
        {
            if (seconds < 1) return "0 dk";
            if (seconds < 60) return "1 dk'dan az";
            var minutes = (long)(seconds / 60);
            if (minutes < 60) return minutes + " dk";
            return minutes % 60 == 0 ? minutes / 60 + " sa" : minutes / 60 + " sa " + minutes % 60 + " dk";
        }

        public static string LastPlayed(DateTime? day, DateTime today)
        {
            if (day == null) return "Henüz oynanmadı";
            var ago = (today.Date - day.Value.Date).Days;
            if (ago <= 0) return "Bugün oynandı";
            if (ago == 1) return "Dün oynandı";
            return ago < 7 ? ago + " gün önce" : day.Value.ToString(day.Value.Year == today.Year ? "d MMMM" : "d MMMM yyyy", Turkish);
        }
    }
}
