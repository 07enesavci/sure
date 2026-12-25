using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Sure.Core;

namespace Sure
{
    /// <summary>Haftanın yedi günü, tek seri çubuk grafik.</summary>
    internal sealed class WeekChart : Grid
    {
        private const double PlotHeight = 168, AxisWidth = 46, BarWidth = 26;

        public WeekChart() { Focusable = false; }

        public void Show(Week week, IReadOnlyList<Game> games, DateTime today)
        {
            Children.Clear();
            ColumnDefinitions.Clear();
            RowDefinitions.Clear();
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(PlotHeight + 22) });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(AxisWidth) });
            for (var i = 0; i < 7; i++) ColumnDefinitions.Add(new ColumnDefinition());

            var peak = week.Days.Max();
            var step = Week.AxisStep(peak);
            var top = Math.Max(step, Math.Ceiling(peak / step) * step);
            for (var value = 0.0; value <= top + 1; value += step)
            {
                var up = value / top * PlotHeight;
                var line = new Rectangle { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, up), IsHitTestVisible = false };
                line.SetResourceReference(Shape.FillProperty, "Line");
                SetColumn(line, 1); SetColumnSpan(line, 7);
                Children.Add(line);
                if (value == 0) continue;
                var label = Text(Week.AxisLabel(value), 11.5, "Ink2");
                label.VerticalAlignment = VerticalAlignment.Bottom;
                label.HorizontalAlignment = HorizontalAlignment.Right;
                label.Margin = new Thickness(0, 0, 9, up - 8);
                Children.Add(label);
            }

            for (var i = 0; i < 7; i++) AddDay(week, games, today, i, top, peak);
        }

        private void AddDay(Week week, IReadOnlyList<Game> games, DateTime today, int index, double top, double peak)
        {
            var day = week.First.AddDays(index);
            var seconds = week.Days[index];
            var cell = new Border { Background = Brushes.Transparent, CornerRadius = new CornerRadius(6) };
            var stack = new Grid();
            if (seconds > 0)
            {
                var height = Math.Max(3, seconds / top * PlotHeight);
                var bar = new Border { Width = BarWidth, Height = height, VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(Math.Min(4, height), Math.Min(4, height), 0, 0) };
                bar.SetResourceReference(Border.BackgroundProperty, "Accent");
                stack.Children.Add(bar);
                if (seconds == peak && Array.IndexOf(week.Days, peak) == index)
                {
                    var value = Text(Week.Duration(seconds), 12.5, "Ink");
                    value.FontWeight = FontWeights.SemiBold;
                    value.HorizontalAlignment = HorizontalAlignment.Center;
                    value.VerticalAlignment = VerticalAlignment.Bottom;
                    value.Margin = new Thickness(-20, 0, -20, height + 3);
                    stack.Children.Add(value);
                }
            }
            cell.Child = stack;
            // Üstüne gelinecek alan çubuk değil bütün sütun: ince çubuğu tutturmak zor.
            cell.MouseEnter += (_, __) => cell.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            cell.MouseLeave += (_, __) => cell.Background = Brushes.Transparent;
            cell.ToolTip = Tip(day, seconds, games);
            ToolTipService.SetInitialShowDelay(cell, 80);
            SetColumn(cell, index + 1);
            Children.Add(cell);

            var isToday = day == today.Date;
            var name = Text(isToday ? "Bugün" : day.ToString("ddd", Week.Turkish), 12.5, isToday ? "Ink" : "Ink2");
            if (isToday) name.FontWeight = FontWeights.SemiBold;
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 6, 0, 0);
            AutomationProperties.SetName(name, day.ToString("d MMMM dddd", Week.Turkish) + ", " + Week.Duration(seconds));
            SetColumn(name, index + 1);
            SetRow(name, 1);
            Children.Add(name);
        }

        private static object Tip(DateTime day, double seconds, IReadOnlyList<Game> games)
        {
            var panel = new StackPanel();
            var title = Text(day.ToString("d MMMM dddd", Week.Turkish), 12.5, "Ink2");
            panel.Children.Add(title);
            var total = Text(seconds > 0 ? Week.Duration(seconds) : "Oynanmadı", 15, "Ink");
            total.FontWeight = FontWeights.SemiBold;
            panel.Children.Add(total);
            var played = games.Where(g => g.On(day) > 0).OrderByDescending(g => g.On(day)).ToList();
            if (played.Count > 1)
                foreach (var game in played.Take(5))
                {
                    var row = new Grid { Margin = new Thickness(0, 3, 0, 0) };
                    row.ColumnDefinitions.Add(new ColumnDefinition { MaxWidth = 200 });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    var name = Text(game.Name, 12.5, "Ink");
                    name.TextTrimming = TextTrimming.CharacterEllipsis;
                    name.Margin = new Thickness(0, 0, 18, 0);
                    var time = Text(Week.Duration(game.On(day)), 12.5, "Ink2");
                    time.HorizontalAlignment = HorizontalAlignment.Right;
                    SetColumn(time, 1);
                    row.Children.Add(name); row.Children.Add(time);
                    panel.Children.Add(row);
                }
            return panel;
        }

        private static TextBlock Text(string text, double size, string color)
        {
            var block = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.NoWrap };
            block.SetResourceReference(TextBlock.ForegroundProperty, color);
            return block;
        }
    }
}
