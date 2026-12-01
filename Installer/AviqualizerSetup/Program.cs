using System;
using System.IO;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Options options = Options.Parse(args);

            if (options.DryRun)
            {
                RunDryRun(options);
                return;
            }

            if (options.Uninstall)
            {
                Uninstaller.Run(options);
                return;
            }

            if (options.Install && options.Silent)
            {
                string logPath = SafeLogPath(options.LogPath, "aviqualizer-setup.log");

                using (StreamWriter writer = new StreamWriter(logPath, false))
                {
                    writer.AutoFlush = true;
                    Action<string> log = writer.WriteLine;

                    if (!SetupEngine.IsAdmin())
                    {
                        log("Administrator rights are required.");
                        Environment.ExitCode = 2;
                        return;
                    }

                    Environment.ExitCode = SetupEngine.Install(options, log) ? 0 : 1;
                }

                return;
            }

            Application.Run(new InstallForm(options));
        }

        private static void RunDryRun(Options options)
        {
            string logPath = SafeLogPath(options.LogPath, "aviqualizer-setup-dryrun.log");

            using StreamWriter writer = new StreamWriter(logPath, false);
            writer.AutoFlush = true;
            Action<string> log = writer.WriteLine;

            log("Aviqualizer setup - dry run");
            log("executable: " + Environment.ProcessPath);
            log("elevated: " + SetupEngine.IsAdmin());
            log("VB-CABLE installed: " + SetupEngine.CableInstalled());
            log("default install folder: " + options.InstallDir);

            SetupEngine.DescribePayload(log);
        }

        /// <summary>Falls back to %TEMP% when the requested log folder is unusable.</summary>
        private static string SafeLogPath(string requested, string fallbackName)
        {
            if (!string.IsNullOrWhiteSpace(requested))
            {
                try
                {
                    string full = Path.GetFullPath(requested);
                    string directory = Path.GetDirectoryName(full);
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    return full;
                }
                catch
                {
                    // fall through to the temp path
                }
            }

            return Path.Combine(Path.GetTempPath(), fallbackName);
        }
    }
}
