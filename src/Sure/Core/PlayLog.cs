using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sure.Core
{
    public sealed class Game
    {
        public string Key { get; set; } = "";
        public string Name { get; set; } = "";
        /// <summary>Simgenin alındığı exe.</summary>
        public string Exe { get; set; } = "";
        /// <summary>"2026-12-25" -> saniye.</summary>
        public Dictionary<string, double> Days { get; set; } = new Dictionary<string, double>();
        public string LastPlayed { get; set; } = "";

        public double Total => Days.Values.Sum();
        public double On(DateTime day) => Days.TryGetValue(PlayLog.DayKey(day), out var s) ? s : 0;
        public double Between(DateTime first, int days) => Enumerable.Range(0, days).Sum(i => On(first.AddDays(i)));
        public DateTime? LastDay => DateTime.TryParseExact(LastPlayed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateTime?)null;
    }

    public sealed class PlayData
    {
        public List<Game> Games { get; set; } = new List<Game>();
        /// <summary>"Oyun değil" denenler; bir daha kendiliğinden eklenmez.</summary>
        public List<string> Ignored { get; set; } = new List<string>();
        public bool TrayHintShown { get; set; }

        /// <summary>Elle bozulmuş veya eski dosyadaki geçersiz kayıtları ayıklar.</summary>
        public void Normalize()
        {
            Games = (Games ?? new List<Game>()).Where(g => g != null && !string.IsNullOrEmpty(g.Key)).GroupBy(g => g.Key).Select(g => g.First()).ToList();
            Ignored = (Ignored ?? new List<string>()).Where(k => !string.IsNullOrEmpty(k)).Distinct().ToList();
            foreach (var game in Games)
            {
                game.Exe ??= "";
                game.LastPlayed ??= "";
                if (string.IsNullOrWhiteSpace(game.Name)) game.Name = game.Key;
                game.Days = (game.Days ?? new Dictionary<string, double>())
                    .Where(d => DateTime.TryParseExact(d.Key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) && d.Value > 0 && d.Value <= 90000)
                    .ToDictionary(d => d.Key, d => d.Value);
            }
        }
    }

    /// <summary>Süreyi oyunlara ve günlere yazar.</summary>
    public sealed class PlayLog
    {
        /// <summary>İki yoklama arası bundan uzunsa bilgisayar uyumuştur; o aralık oynanmış sayılmaz.</summary>
        public static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(15);

        private readonly Func<string, string> _nameOf;

        /// <param name="nameOf">Klasörden adı çıkmayan exe için ad bulur.</param>
        public PlayLog(PlayData data, Func<string, string> nameOf) { Data = data; _nameOf = nameOf; }

        public PlayData Data { get; }
        public Game? Playing { get; private set; }
        public bool Dirty { get; set; }

        /// <param name="exe">Öndeki pencerenin programı; bilinmiyorsa null.</param>
        /// <param name="elapsed">Önceki yoklamadan bu yana geçen süre.</param>
        public void Tick(string? exe, DateTime now, TimeSpan elapsed)
        {
            var before = Playing;
            Playing = exe == null ? null : Find(exe);
            // Aralığın başında da aynı oyun öndeyse say; oyuna yeni geçildiyse o aralık başkasınındır.
            if (Playing == null || Playing != before || elapsed <= TimeSpan.Zero || elapsed > LongestGap) return;

            var start = now - elapsed;
            if (start.Date == now.Date) Add(Playing, now, elapsed.TotalSeconds);
            else
            {
                Add(Playing, start, (now.Date - start).TotalSeconds);
                Add(Playing, now, (now - now.Date).TotalSeconds);
            }
        }

        private void Add(Game game, DateTime day, double seconds)
        {
            if (seconds <= 0) return;
            var key = DayKey(day);
            game.Days.TryGetValue(key, out var old);
            game.Days[key] = Math.Round(old + seconds, 3);
            game.LastPlayed = key;
            Dirty = true;
        }

        private Game? Find(string exe)
        {
            var id = GameId.From(exe);
            var game = Data.Games.FirstOrDefault(g => g.Key == id.Key);
            if (game != null || !id.Known || Data.Ignored.Contains(id.Key)) return game;
            return Create(id, exe);
        }

        /// <summary>Kullanıcının elle seçtiği program.</summary>
        public Game AddGame(string exe)
        {
            var id = GameId.From(exe);
            Data.Ignored.Remove(id.Key);
            Dirty = true;
            return Data.Games.FirstOrDefault(g => g.Key == id.Key) ?? Create(id, exe);
        }

        private Game Create(GameId id, string exe)
        {
            var game = new Game { Key = id.Key, Exe = exe, Name = id.Name.Length > 0 ? id.Name : _nameOf(exe) };
            Data.Games.Add(game);
            Dirty = true;
            return game;
        }

        public bool Rename(Game game, string name)
        {
            name = name.Trim();
            if (name.Length == 0) return false;
            game.Name = name.Length > 80 ? name.Substring(0, 80) : name;
            return Dirty = true;
        }

        public void Forget(Game game)
        {
            Data.Games.Remove(game);
            if (!Data.Ignored.Contains(game.Key)) Data.Ignored.Add(game.Key);
            if (Playing == game) Playing = null;
            Dirty = true;
        }

        public static string DayKey(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
