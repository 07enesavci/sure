using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Common;
using Sure.Core;
using Xunit;

namespace Sure.Tests
{
    public class GameIdTests
    {
        [Theory]
        [InlineData(@"C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight\hollow_knight.exe", "Hollow Knight")]
        [InlineData(@"D:\SteamLibrary\steamapps\common\Counter-Strike Global Offensive\game\bin\win64\cs2.exe", "Counter-Strike Global Offensive")]
        [InlineData(@"C:\Program Files\Epic Games\Fortnite\FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe", "Fortnite")]
        [InlineData(@"C:\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe", "VALORANT")]
        [InlineData(@"C:\XboxGames\Forza Horizon 5\Content\ForzaHorizon5.exe", "Forza Horizon 5")]
        [InlineData(@"C:\Users\a\AppData\Local\Roblox\Versions\version-abc\RobloxPlayerBeta.exe", "Roblox")]
        [InlineData(@"C:\Users\a\AppData\Roaming\.minecraft\runtime\java-runtime-gamma\bin\javaw.exe", "Minecraft")]
        public void Oyun_kutuphanelerini_tanir(string exe, string name)
        {
            var id = GameId.From(exe);
            Assert.True(id.Known);
            Assert.Equal(name, id.Name);
        }

        [Theory]
        [InlineData(@"C:\Program Files\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe")]
        [InlineData(@"C:\Program Files\Epic Games\UE_5.4\Engine\Binaries\Win64\UnrealEditor.exe")]
        [InlineData(@"C:\Riot Games\Riot Client\RiotClientServices.exe")]
        [InlineData(@"C:\Program Files (x86)\Steam\steam.exe")]
        [InlineData(@"C:\Program Files (x86)\Steam\steamapps\common\wallpaper_engine\wallpaper64.exe")]
        [InlineData(@"C:\Program Files\Java\bin\javaw.exe")]
        [InlineData(@"C:\Windows\explorer.exe")]
        [InlineData(@"C:\Program Files\Epic Games\tek.exe")]
        public void Oyun_olmayani_kendiliginden_eklemez(string exe) => Assert.False(GameId.From(exe).Known);

        [Fact]
        public void Ayni_oyunun_iki_exesi_ve_yeni_surumu_tek_oyundur()
        {
            Assert.Equal(GameId.From(@"C:\Riot Games\VALORANT\live\VALORANT.exe").Key, GameId.From(@"c:\riot games\valorant\live\x\VALORANT-Win64-Shipping.exe").Key);
            Assert.Equal(GameId.From(@"C:\x\Roblox\Versions\v1\RobloxPlayerBeta.exe").Key, GameId.From(@"C:\x\Roblox\Versions\v2\RobloxPlayerBeta.exe").Key);
            Assert.Equal(GameId.From(@"C:\Program Files\WindowsApps\King.Candy_1.2.0.0_x64__kgq\c.exe").Key, GameId.From(@"C:\Program Files\WindowsApps\King.Candy_1.3.0.0_x64__kgq\c.exe").Key);
        }
    }

    public class PlayLogTests
    {
        private const string Steam = @"C:\Steam\steamapps\common\Celeste\Celeste.exe", Other = @"C:\Steam\steamapps\common\Hades\Hades.exe", Editor = @"C:\araçlar\editör.exe";
        private static readonly DateTime Noon = new DateTime(2026, 12, 23, 12, 0, 0);
        private readonly PlayLog _log = new PlayLog(new PlayData(), exe => "ad:" + Path.GetFileNameWithoutExtension(exe));

        private void Run(string? exe, DateTime from, int seconds)
        {
            for (var i = 1; i <= seconds; i++) _log.Tick(exe, from.AddSeconds(i), TimeSpan.FromSeconds(1));
        }

        private Game Only => _log.Data.Games.Single();

        [Fact]
        public void Ondeyken_sayar_arkadayken_saymaz()
        {
            Run(Steam, Noon, 101); Run(Editor, Noon.AddSeconds(101), 500); Run(null, Noon.AddSeconds(601), 50); Run(Steam, Noon.AddSeconds(651), 21);
            Assert.Equal(120, Only.Total);
            Assert.Equal("Celeste", Only.Name);
            Assert.Equal(new DateTime(2026, 12, 23), Only.LastDay);
        }

        [Fact]
        public void Iki_oyun_birbirine_karismaz()
        {
            Run(Steam, Noon, 11); Run(Other, Noon.AddSeconds(11), 31);
            Assert.Equal(new[] { 10.0, 30.0 }, _log.Data.Games.Select(g => g.Total));
        }

        [Fact]
        public void Uyku_oynanmis_sayilmaz()
        {
            Run(Steam, Noon, 11);
            _log.Tick(Steam, Noon.AddHours(8), TimeSpan.FromHours(8));
            Assert.Equal(10, Only.Total);
        }

        [Fact]
        public void Kisa_takilma_kaybolmaz() { Run(Steam, Noon, 1); _log.Tick(Steam, Noon.AddSeconds(8), TimeSpan.FromSeconds(7)); Assert.Equal(7, Only.Total); }

        [Fact]
        public void Gece_yarisi_iki_gune_bolunur()
        {
            var midnight = new DateTime(2026, 12, 24);
            Run(Steam, midnight.AddSeconds(-4), 1);
            _log.Tick(Steam, midnight.AddSeconds(2), TimeSpan.FromSeconds(5));
            Assert.Equal(3, Only.On(midnight.AddDays(-1)), 2);
            Assert.Equal(2, Only.On(midnight), 2);
        }

        [Fact]
        public void Kaldirilan_oyun_geri_gelmez_elle_eklenirse_gelir()
        {
            Run(Steam, Noon, 5);
            _log.Forget(Only);
            Run(Steam, Noon.AddSeconds(5), 5);
            Assert.Empty(_log.Data.Games);
            _log.AddGame(Steam);
            Run(Steam, Noon.AddSeconds(10), 5);
            Assert.InRange(Only.Total, 4, 5);
        }

        [Fact]
        public void Elle_eklenen_program_sayilir_iki_kez_eklenmez()
        {
            Run(Editor, Noon, 5);
            Assert.Empty(_log.Data.Games);
            Assert.Same(_log.AddGame(Editor), _log.AddGame(@"c:\Araçlar\editör.EXE"));
            Run(Editor, Noon, 11);
            Assert.Equal(10, Only.Total); Assert.Equal("ad:editör", Only.Name);
        }

        [Fact]
        public void Bos_ad_kabul_edilmez()
        {
            Run(Steam, Noon, 2);
            Assert.False(_log.Rename(Only, "  ")); Assert.True(_log.Rename(Only, " Celeste 2 ")); Assert.Equal("Celeste 2", Only.Name);
        }

        [Fact]
        public void Diske_yazilip_ayni_okunur()
        {
            var folder = Path.Combine(Path.GetTempPath(), "sure-" + Guid.NewGuid().ToString("N"));
            try
            {
                Run(Steam, Noon, 3601);
                _log.Forget(_log.AddGame(Other));
                var store = new SettingsStore<PlayData>(folder, "s.json");
                Assert.True(store.Save(_log.Data));
                var back = store.Load();
                back.Normalize();
                Assert.Equal(3600, back.Games.Single().Total); Assert.Equal(Only.Key, back.Games.Single().Key); Assert.Single(back.Ignored);
            }
            finally { Directory.Delete(folder, true); }
        }

        [Fact]
        public void Bozuk_kayitlar_ayiklanir()
        {
            var data = new PlayData
            {
                Games = new List<Game>
                {
                    new Game { Key = "a", Name = "", Days = new Dictionary<string, double> { ["2026-12-01"] = 60, ["dün"] = 5, ["2026-12-02"] = -4, ["2026-12-03"] = 1e9 } },
                    new Game { Key = "a", Name = "ikinci" }, new Game { Key = "" }, null!,
                },
                Ignored = null!,
            };
            data.Normalize();
            Assert.Equal(60, data.Games.Single().Total); Assert.Equal("a", data.Games.Single().Name); Assert.Empty(data.Ignored);
        }
    }

    public class WeekTests
    {
        [Theory]
        [InlineData("2026-12-21", "2026-12-21")] [InlineData("2026-12-25", "2026-12-21")] [InlineData("2026-12-27", "2026-12-21")] [InlineData("2027-01-01", "2026-12-28")]
        public void Hafta_pazartesi_baslar(string day, string first) => Assert.Equal(DateTime.Parse(first), Week.StartOf(DateTime.Parse(day)));

        [Fact]
        public void Toplam_ve_onceki_hafta()
        {
            var game = new Game { Days = new Dictionary<string, double> { ["2026-12-21"] = 100, ["2026-12-27"] = 50, ["2026-12-20"] = 7, ["2026-12-28"] = 9 } };
            var week = new Week(new[] { game }, new DateTime(2026, 12, 25));
            Assert.Equal(150, week.Total); Assert.Equal(7, week.Previous); Assert.Equal(100, week.Days[0]); Assert.Equal(50, week.Days[6]);
            Assert.Equal("21 – 27 Aralık", week.Label);
            Assert.Equal("28 Ara – 3 Oca", new Week(new[] { game }, new DateTime(2027, 1, 1)).Label);
        }

        [Theory]
        [InlineData(0, "0 dk")] [InlineData(30, "1 dk'dan az")] [InlineData(59.9, "1 dk'dan az")] [InlineData(60, "1 dk")] [InlineData(3599, "59 dk")] [InlineData(3600, "1 sa")] [InlineData(12300, "3 sa 25 dk")]
        public void Sure_yazisi(double seconds, string text) => Assert.Equal(text, Week.Duration(seconds));

        [Theory]
        [InlineData(900, "15 dk")] [InlineData(3600, "1 sa")] [InlineData(5400, "1,5 sa")] [InlineData(4500, "1,25 sa")]
        public void Eksen_yazisi_kisadir(double seconds, string text) => Assert.Equal(text, Week.AxisLabel(seconds));

        [Fact]
        public void Eksen_en_cok_dort_araliktir()
        {
            for (var s = 0.0; s <= 24 * 3600; s += 137) Assert.InRange(Math.Ceiling(s / Week.AxisStep(s)), 0, 4);
        }
    }
}
