using System;
using System.IO;
using System.Text.Json;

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

                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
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
