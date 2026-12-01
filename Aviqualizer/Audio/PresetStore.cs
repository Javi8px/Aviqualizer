using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Aviqualizer.Audio
{
    /// <summary>Loads and saves the user's own presets to %AppData%\Aviqualizer.</summary>
    public static class PresetStore
    {
        private static string Folder => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Aviqualizer");

        private static string FilePath => Path.Combine(Folder, "presets.json");

        public static List<Preset> Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new List<Preset>();

                var list = JsonSerializer.Deserialize<List<Preset>>(File.ReadAllText(FilePath))
                           ?? new List<Preset>();

                foreach (Preset preset in list)
                {
                    preset.IsUser = true;
                    preset.Gains = Normalise(preset.Gains);
                    if (string.IsNullOrWhiteSpace(preset.Description))
                        preset.Description = "Custom preset";
                }

                return list.Where(p => !string.IsNullOrWhiteSpace(p.Name)).ToList();
            }
            catch
            {
                return new List<Preset>();
            }
        }

        public static void Save(IEnumerable<Preset> presets)
        {
            Directory.CreateDirectory(Folder);

            var list = presets.Select(p => new Preset
            {
                Name = p.Name,
                Description = p.Description,
                Gains = Normalise(p.Gains),
                Clarity = p.Clarity,
                Ambience = p.Ambience,
                Surround = p.Surround,
                DynamicBoost = p.DynamicBoost,
                BassBoost = p.BassBoost,
                VolumeLeveling = p.VolumeLeveling,
                IsUser = true
            }).ToList();

            File.WriteAllText(FilePath, JsonSerializer.Serialize(list,
                new JsonSerializerOptions { WriteIndented = true }));
        }

        private static double[] Normalise(double[] gains)
        {
            var result = new double[AudioProcessor.BandCount];
            if (gains == null) return result;

            int count = Math.Min(gains.Length, result.Length);
            for (int i = 0; i < count; i++)
                result[i] = Math.Clamp(gains[i], -12, 12);
            return result;
        }
    }
}
