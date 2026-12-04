using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aviqualizer
{
    /// <summary>Small user preferences file next to the saved presets.</summary>
    public sealed class Settings
    {
        public string Theme { get; set; } = "orange";

        /// <summary>The header power switch: off bypasses the processing chain.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>The window wears the bezel frame; off leaves it bare, with no outline at all.</summary>
        public bool MetalFrame { get; set; } = true;

        /// <summary>Which metal the bezel is made of: "silver", "gold" or "black".</summary>
        public string Bezel { get; set; } = "silver";

        /// <summary>The full-screen visualiser carries the track bar along its top.</summary>
        public bool FullScreenNowPlaying { get; set; } = true;

        /// <summary>The full-screen visualiser carries the three lyric lines under the wall.</summary>
        public bool FullScreenLyrics { get; set; } = true;

        /// <summary>
        /// The single switch both above grew out of. Only read, so an install from before the
        /// split keeps whatever it was set to without writing the old key back.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? FullScreenInfo { get; set; }

        /// <summary>
        /// Where the full window last sat. Written as the window moves rather than on shutdown, so
        /// the spot survives a forced close, and the app reopens on the same monitor.
        /// </summary>
        public double? WindowLeft { get; set; }

        public double? WindowTop { get; set; }

        /// <summary>The slim bar was on screen when the app last closed.</summary>
        public bool Compact { get; set; }

        /// <summary>Where the slim bar was parked, so it reopens in the same spot.</summary>
        public double? CompactLeft { get; set; }

        public double? CompactTop { get; set; }

        private static string Folder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Aviqualizer");

        private static string FilePath => Path.Combine(Folder, "settings.json");

        public static Settings Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new Settings();

                Settings loaded = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath))
                    ?? new Settings();

                // one switch used to drive both halves of the wall
                if (loaded.FullScreenInfo is bool legacy)
                {
                    loaded.FullScreenNowPlaying = legacy;
                    loaded.FullScreenLyrics = legacy;
                    loaded.FullScreenInfo = null;
                }

                return loaded;
            }
            catch
            {
                return new Settings();
            }
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this,
                    new JsonSerializerOptions { WriteIndented = true }));
            }
            catch
            {
                // preferences are not worth failing a click over
            }
        }
    }
}
