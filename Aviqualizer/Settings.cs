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
