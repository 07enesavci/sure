using System;
using System.Collections.Generic;
using System.Linq;

namespace Sure.Core
{
    public readonly struct GameId
    {
        public GameId(string key, string name, bool known) { Key = key; Name = name; Known = known; }
        /// <summary>Oyun güncellenince veya yan exe'si açılınca değişmeyen anahtar.</summary>
        public string Key { get; }
        /// <summary>Klasörden anlaşılan ad; bilinmiyorsa boş.</summary>
        public string Name { get; }
        /// <summary>Oyun kütüphanesinde duruyor: sormadan sayılır.</summary>
        public bool Known { get; }

        /// <summary>Bu klasörlerin hemen altındaki her klasör bir oyundur.</summary>
        private static readonly string[] Libraries =
        {
            @"\steamapps\common\", @"\epic games\", @"\riot games\", @"\xboxgames\", @"\gog galaxy\games\", @"\gog games\",
            @"\ubisoft game launcher\games\", @"\ea games\", @"\origin games\", @"\rockstar games\", @"\amazon games\library\",
        };

        private static readonly HashSet<string> NotGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Launcher", "Epic Online Services", "DirectXRedist", "Riot Client", "Social Club", "wallpaper_engine", "SteamVR",
            "Steamworks Shared", "Steam Controller Configs", "Blender", "OBS Studio", "Aseprite", "Soundpad", "Lossless Scaling", "Borderless Gaming",
        };

        public static GameId From(string exe)
        {
            var path = exe.Replace('/', '\\');
            var lower = path.ToLowerInvariant();
            foreach (var library in Libraries)
            {
                var at = lower.IndexOf(library, StringComparison.Ordinal);
                if (at < 0) continue;
                var start = at + library.Length;
                var end = path.IndexOf('\\', start);
                if (end < 0) break; // doğrudan kütüphane klasöründe duran exe
                var folder = path.Substring(start, end - start);
                var notGame = NotGames.Contains(folder) || folder.StartsWith("UE_", StringComparison.OrdinalIgnoreCase);
                return new GameId(lower.Substring(0, end), Tidy(folder), !notGame);
            }

            var file = lower.Substring(lower.LastIndexOf('\\') + 1);
            // Her güncellemede klasörü değişenler
            if (file.StartsWith("robloxplayer", StringComparison.Ordinal)) return new GameId("roblox", "Roblox", true);
            if (file == "javaw.exe" && (lower.Contains(@"\.minecraft\") || lower.Contains("4297127d64ec6") || lower.Contains(@"\minecraft launcher\")))
                return new GameId("minecraft-java", "Minecraft", true);
            var store = lower.IndexOf(@"\windowsapps\", StringComparison.Ordinal);
            if (store >= 0)
            {
                // Paket klasörü "Ad_1.2.3.0_x64__yayıncı" biçimindedir
                var package = lower.Substring(store + 13).Split('\\')[0];
                var parts = package.Split('_');
                if (parts.Length >= 5) return new GameId("magaza:" + parts[0] + "_" + parts[parts.Length - 1], "", false);
            }
            return new GameId(lower, "", false);
        }

        private static string Tidy(string folder) => folder.IndexOf(' ') < 0 && folder.Contains("_") ? folder.Replace('_', ' ') : folder;
    }
}
