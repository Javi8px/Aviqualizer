using System.Collections.Generic;

namespace Aviqualizer.Audio
{
    public sealed class Preset
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public bool IsUser { get; set; }
        public double[] Gains { get; set; }
        public double Clarity { get; set; }
        public double Ambience { get; set; }
        public double Surround { get; set; }
        public double DynamicBoost { get; set; }
        public double BassBoost { get; set; }
        public double VolumeLeveling { get; set; }

        public override string ToString() => Name;

        public static IReadOnlyList<Preset> All { get; } = new List<Preset>
        {
            new Preset
            {
                Name = "General",
                Description = "Balanced everyday curve with a little of everything.",
                Clarity = 4, Ambience = 1, Surround = 3, DynamicBoost = 5, BassBoost = 4, VolumeLeveling = 0,
                Gains = new[] { 1.5, 1, 0.5, 0, 0.5, 1, 1, 0.5, 0.5, 0 }
            },
            new Preset
            {
                Name = "Music",
                Description = "Gentle smile curve with a warm low end.",
                Clarity = 3, Ambience = 3, Surround = 3, DynamicBoost = 2, BassBoost = 4, VolumeLeveling = 0,
                Gains = new[] { 2.5, 2, 1, 0, -0.5, 0, 0.5, 1.5, 1.5, 1 }
            },
            new Preset
            {
                Name = "Movies",
                Description = "Deep bass, wide image, dialogue kept clear.",
                Clarity = 2, Ambience = 4, Surround = 5, DynamicBoost = 3, BassBoost = 6, VolumeLeveling = 0,
                Gains = new[] { 4.5, 4, 2.5, 1, 0.5, 0.5, 1, 1, 1, 0.5 }
            },
            new Preset
            {
                Name = "Gaming",
                Description = "Footsteps and cues pushed forward for spatial awareness.",
                Clarity = 4, Ambience = 1, Surround = 5, DynamicBoost = 4, BassBoost = 3, VolumeLeveling = 0,
                Gains = new[] { 2, 2, 1, 0, 0.5, 1.5, 2.5, 2.5, 2, 1 }
            },
            new Preset
            {
                Name = "Speech",
                Description = "Cuts rumble, lifts consonants for podcasts and calls.",
                Clarity = 5, Ambience = 1, Surround = 2, DynamicBoost = 4, BassBoost = 1, VolumeLeveling = 1,
                Gains = new[] { -6, -5.5, -3, 0, 2, 2.5, 2.5, 2, 1, -1 }
            },
            new Preset
            {
                Name = "Bass Boost",
                Description = "Low shelf plus a strong sub-bass curve.",
                Clarity = 2, Ambience = 2, Surround = 2, DynamicBoost = 3, BassBoost = 8, VolumeLeveling = 0,
                Gains = new[] { 9, 8.5, 7, 4, 1, 0, 0, 0, 0, 0 }
            },
            new Preset
            {
                Name = "Flat",
                Description = "No colouring at all \u2013 the reference curve.",
                Clarity = 0, Ambience = 0, Surround = 0, DynamicBoost = 0, BassBoost = 0, VolumeLeveling = 0,
                Gains = new double[AudioProcessor.BandCount]
            }
        };
    }
}
