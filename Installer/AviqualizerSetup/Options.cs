using System;
using System.IO;

namespace AviqualizerSetup
{
    /// <summary>Command line for the setup executable.</summary>
    internal sealed class Options
    {
        public string InstallDir { get; set; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Aviqualizer");

        public bool Desktop { get; set; }
        // starting with Windows is the default for a fresh install
        public bool AutoStart { get; set; } = true;
        public bool Launch { get; set; }
        public bool Cable { get; set; }
        public bool Silent { get; set; }
        public bool Install { get; set; }
        public bool Uninstall { get; set; }
        public bool DryRun { get; set; }
        public bool Cleanup { get; set; }
        // set on the copy we started through UAC ourselves, so it can never elevate again
        public bool Elevated { get; set; }
        public bool AutoStartInstall { get; set; }
        public string LogPath { get; set; }

        public static Options Parse(string[] args)
        {
            var options = new Options();

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];

                switch (arg.ToLowerInvariant())
                {
                    case "/install":
                    case "--install":
                        options.Install = true;
                        if (i + 1 < args.Length && !args[i + 1].StartsWith("/")) options.InstallDir = args[++i];
                        break;
                    case "/ui":
                        options.Install = true;
                        options.AutoStartInstall = true;
                        if (i + 1 < args.Length && !args[i + 1].StartsWith("/")) options.InstallDir = args[++i];
                        break;
                    case "/uninstall":
                        options.Uninstall = true;
                        break;
                    case "/cleanup":
                        options.Cleanup = true;
                        break;
                    case "/elevated":
                        options.Elevated = true;
                        break;
                    case "/dryrun":
                        options.DryRun = true;
                        break;
                    case "/desktop":
                        options.Desktop = true;
                        break;
                    case "/autostart":
                        options.AutoStart = true;
                        break;
                    case "/noautostart":
                        options.AutoStart = false;
                        break;
                    case "/launch":
                        options.Launch = true;
                        break;
                    case "/cable":
                        options.Cable = true;
                        break;
                    case "/npm":
                        options.Cable = false;
                        break;
                    case "/silent":
                        options.Silent = true;
                        break;
                    case "/log":
                        if (i + 1 < args.Length) options.LogPath = args[++i];
                        break;
                }
            }

            return options;
        }
    }
}
