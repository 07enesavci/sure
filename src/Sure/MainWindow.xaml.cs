using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Common;
using Sure.Core;
using Sure.Native;

namespace Sure
{
    public partial class MainWindow : Window
    {
        private readonly PlayLog _log;
        private readonly Autostart _autostart;
        private readonly Action _save;
        private readonly WeekChart _chart = new WeekChart();
        private DateTime _week = Week.StartOf(DateTime.Now);
        private DateTime _today = DateTime.Today;
        private Game? _only;
        private Action? _onYes;
        private string _drawn = "";

        public MainWindow(PlayLog log, Autostart autostart, Action save)
        {
            _log = log;
            _autostart = autostart;
            _save = save;
            InitializeComponent();
            ChartHost.Content = _chart;
            StartSwitch.IsChecked = autostart.Enabled;
            IsVisibleChanged += (_, __) => Refresh();
            Refresh();
        }

        public event Action? HiddenToTray;

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Theme.Frame(this);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (AppHost.Quitting || Application.Current == null || Dispatcher.HasShutdownStarted) return;
            e.Cancel = true;
            Hide();
            HiddenToTray?.Invoke();
        }

        /// <summary>Her saniye çağrılır; görünen bir şey değişmediyse ekrana dokunmaz.</summary>
        public void Refresh()
        {
            if (!IsVisible && IsLoaded) return;
            var today = DateTime.Today;
            if (today != _today)
            {
                // Gece yarısı pazartesiye geçildiyse ve bu hafta açıksa yeni haftaya geç.
                if (_week == Week.StartOf(_today)) _week = Week.StartOf(today);
                _today = today;
            }
            var games = _log.Data.Games;
            if (_only != null && !games.Contains(_only)) _only = null;
            var shown = _only != null ? new List<Game> { _only } : games;
            var week = new Week(shown, _week);
            var current = _week == Week.StartOf(today);

            var rows = games.Select(g => new { Game = g, Seconds = g.Between(_week, 7) })
                .OrderByDescending(x => x.Game == _log.Playing).ThenByDescending(x => x.Seconds)
                .ThenByDescending(x => x.Game.Total).ThenBy(x => x.Game.Name, StringComparer.Create(Week.Turkish, true))
                .Select(x => new GameRow(x.Game, x.Seconds, today, x.Game == _log.Playing, x.Game == _only)).ToList();

            // Dakikada bir değişen yazılar için listeyi her saniye baştan kurma: kaydırma ve ipucu kopar.
            var state = string.Join("|", rows.Select(r => r.Game.Key + r.Spoken + r.Last + r.Filtered)) + _week.Ticks + today.Ticks + string.Join(",", week.Days.Select(Week.Duration));
            if (state == _drawn) return;
            _drawn = state;

            ScopeText.Text = _only != null ? _only.Name : current ? "Bu hafta" : "Seçili hafta";
            TotalText.Text = Week.Duration(week.Total);
            DeltaText.Text = Compare(week, current);
            WeekText.Text = week.Label;
            WeekHead.Text = current ? "Bu hafta" : "O hafta";
            NextButton.IsEnabled = !current;
            _chart.Show(week, shown, today);
            List.ItemsSource = rows;
            var any = rows.Count > 0;
            Empty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
            ChartHost.Visibility = List.Visibility = ListHead.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        }

        private static string Compare(Week week, bool current)
        {
            if (week.Previous < 60) return week.Total < 60 ? "Bu haftada kayıt yok" : "Önceki haftada kayıt yok";
            var difference = week.Total - week.Previous;
            if (Math.Abs(difference) < 60) return "Önceki haftayla aynı";
            return "Önceki haftadan " + Week.Duration(Math.Abs(difference)) + (difference > 0 ? " fazla" : current ? " az (hafta bitmedi)" : " az");
        }

        private void OnBack(object sender, RoutedEventArgs e) { _week = _week.AddDays(-7); Refresh(); }

        private void OnNext(object sender, RoutedEventArgs e)
        {
            if (_week < Week.StartOf(DateTime.Today)) _week = _week.AddDays(7);
            Refresh();
        }

        private static Game GameOf(object sender) => ((GameRow)((FrameworkElement)sender).DataContext).Game;

        private void OnFilter(object sender, RoutedEventArgs e)
        {
            var game = GameOf(sender);
            _only = _only == game ? null : game;
            Refresh();
        }

        private void OnMore(object sender, RoutedEventArgs e)
        {
            var game = GameOf(sender);
            var menu = new ContextMenu { PlacementTarget = (UIElement)sender };
            menu.Items.Add(Item("Adını değiştir", () => AskName(game)));
            menu.Items.Add(Item("Listeden kaldır", () => AskForget(game)));
            menu.IsOpen = true;
        }

        private static MenuItem Item(string text, Action click)
        {
            var item = new MenuItem { Header = text };
            item.Click += (_, __) => click();
            return item;
        }

        private void AskName(Game game)
        {
            NameBox.Text = game.Name;
            Ask("Oyunun adı", "", "Kaydet", true, () => { if (_log.Rename(game, NameBox.Text)) _save(); });
            NameBox.Focus();
            NameBox.SelectAll();
        }

        private void AskForget(Game game)
        {
            Ask(game.Name + " kaldırılsın mı?",
                "Sayılan " + Week.Duration(game.Total) + " silinir ve geri alınamaz. Bu program bir daha kendiliğinden eklenmez; istersen Oyun ekle ile geri alırsın.",
                "Kaldır", false, () => { _log.Forget(game); _save(); });
            DialogNo.Focus();
        }

        private void Ask(string title, string text, string yes, bool withName, Action onYes)
        {
            DialogTitle.Text = title;
            DialogText.Text = text;
            DialogText.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            NameBox.Visibility = withName ? Visibility.Visible : Visibility.Collapsed;
            DialogYes.Content = yes;
            _onYes = onYes;
            Dialog.Visibility = Visibility.Visible;
            Body.IsEnabled = false;
        }

        private void CloseDialog() { Dialog.Visibility = Visibility.Collapsed; Body.IsEnabled = true; _onYes = null; }
        private void OnDialogNo(object sender, RoutedEventArgs e) => CloseDialog();
        private void OnDialogYes(object sender, RoutedEventArgs e) { var yes = _onYes; CloseDialog(); yes?.Invoke(); Refresh(); }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (Dialog.Visibility != Visibility.Visible) return;
            if (e.Key == Key.Escape) { e.Handled = true; CloseDialog(); }
            else if (e.Key == Key.Enter && NameBox.IsKeyboardFocused) { e.Handled = true; OnDialogYes(this, e); }
        }

        private void OnAdd(object sender, RoutedEventArgs e)
        {
            var menu = new ContextMenu { PlacementTarget = AddButton, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
            var known = new HashSet<string>(_log.Data.Games.Select(g => g.Key));
            var open = ActiveProgram.OpenPrograms().Where(x => !known.Contains(GameId.From(x).Key))
                .Select(x => new { Exe = x, Name = ActiveProgram.NameOf(x) }).OrderBy(x => x.Name, StringComparer.Create(Week.Turkish, true)).Take(12).ToList();
            if (open.Count > 0)
            {
                menu.Items.Add(new MenuItem { Header = "Şu an açık olanlar", IsEnabled = false });
                foreach (var program in open) menu.Items.Add(Item(program.Name, () => AddGame(program.Exe)));
            }
            menu.Items.Add(Item("Dosya seç…", PickFile));
            menu.IsOpen = true;
        }

        private void PickFile()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Oyunun exe dosyasını seç", Filter = "Programlar (*.exe)|*.exe", CheckFileExists = true };
            if (dialog.ShowDialog(this) == true) AddGame(Path.GetFullPath(dialog.FileName));
        }

        private void AddGame(string exe) { _log.AddGame(exe); _save(); Refresh(); }

        private void OnStart(object sender, RoutedEventArgs e)
        {
            var on = StartSwitch.IsChecked == true;
            if (_autostart.Enabled == on) return;
            if (_autostart.Set(on)) return;
            StartSwitch.IsChecked = !on;
            MessageBox.Show(this, "Windows bu ayarın değişmesine izin vermedi.", "Süre", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
