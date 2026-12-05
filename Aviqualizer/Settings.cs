using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Aviqualizer
{
    /// <summary>Where the slim bar sits on one screen: its left, its top and its length.</summary>
    public sealed class CompactSpot
    {
        /// <summary>The name Windows gives the monitor, e.g. <c>\\.\DISPLAY1</c>.</summary>
        public string Monitor { get; set; } = string.Empty;

        public double Left { get; set; }

        public double Top { get; set; }

        public double Width { get; set; }
    }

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

        /// <summary>
        /// How large the main window is drawn: 85 to 150 per cent of its designed 1180 x 706, for a
        /// laptop screen that cannot take the window at full size or a dense screen that wants it
        /// larger. 100, the app's own size, is the middle of the slider, marked and held like a
        /// detent; a fresh install opens there, and the spot the slider is left on is kept. A file
        /// from the first slider may hold 50 or 75; both are read as 85. The slim bar is never
        /// scaled.
        /// </summary>
        public int UiScale { get; set; } = 100;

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

        /// <summary>
        /// The slim bar's length and spot on each screen it has been parked on, so a two-monitor
        /// desk gets the bar back where it belongs on both of them instead of one shared spot.
        /// CompactLeft/Top above stay as the most recent spot, which is what the bar reopens on
        /// and the fallback when a screen's name has changed.
        /// </summary>
        public List<CompactSpot> CompactSpots { get; set; } = new();

        /// <summary>
        /// The slim bar shows the line being sung instead of the track, the way it was left after a
        /// click on the track text.
        /// </summary>
        public bool CompactLyric { get; set; }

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
