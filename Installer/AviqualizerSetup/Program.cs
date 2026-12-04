using System;
using System.Diagnostics;
using System.IO;
using System.Text;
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
                if (!SetupEngine.IsAdmin())
                {
                    if (!options.Elevated && TryElevate(args, null)) return;

                    if (!options.Silent)
                        MessageBox.Show("Aviqualizer needs administrator rights to uninstall.",
                            SetupEngine.Product, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                Uninstaller.Run(options);
                return;
            }

            if (options.Install && options.Silent)
            {
                string logPath = SafeLogPath(options.LogPath, "aviqualizer-setup.log");

                // the manifest is asInvoker so the setup window can run as the user and elevate
                // from its Install click; a silent run has no window to ask from, and the app's
                // "Install new update" button starts one after closing itself, so it elevates
                // here and hands the elevated copy's exit code back
                if (!SetupEngine.IsAdmin())
                {
                    if (!options.Elevated)
                    {
                        TryElevate(args, logPath);
                    }
                    else
                    {
                        Environment.ExitCode = 2;
                        Note(logPath, "Administrator rights are required, and Windows started this copy "
                            + "unelevated as well.");
                    }

                    return;
                }

                using (StreamWriter writer = new StreamWriter(logPath, false))
                {
                    writer.AutoFlush = true;
                    Action<string> log = writer.WriteLine;

                    Environment.ExitCode = SetupEngine.Install(options, log) ? 0 : 1;
                }

                return;
            }

            Application.Run(new InstallForm(options));
        }

        /// <summary>
        /// Starts this executable again through UAC with the same arguments and waits for it,
        /// so a run that started unelevated still installs. Returns false when Windows refused
        /// the elevation, with the exit code left at 2 so a caller can tell it apart from a
        /// cancelled dialog.
        /// </summary>
        private static bool TryElevate(string[] args, string logPath)
        {
            string self = Environment.ProcessPath;
            if (string.IsNullOrEmpty(self)) return false;

            // /elevated marks the copy we start here, so a run that still comes up
            // unelevated reports the refusal instead of starting another copy
            string[] forwarded = new string[args.Length + 1];
            args.CopyTo(forwarded, 0);
            forwarded[args.Length] = "/elevated";

            var start = new ProcessStartInfo(self, JoinArguments(forwarded))
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppContext.BaseDirectory
            };

            try
            {
                using Process child = Process.Start(start);
                if (child == null) return false;

                child.WaitForExit();

                Environment.ExitCode = child.ExitCode;
                Note(logPath, "Elevated setup finished with exit code " + child.ExitCode + ".");
                return true;
            }
            catch (Exception ex)
            {
                Environment.ExitCode = 2;
                Note(logPath, "Administrator rights are required. Windows did not grant elevation: "
                    + ex.Message);
                return false;
            }
        }

        /// <summary>Appends one line to the log without holding the file open for the elevated copy.</summary>
        private static void Note(string logPath, string line)
        {
            if (string.IsNullOrWhiteSpace(logPath)) return;

            try
            {
                File.AppendAllText(logPath, line + Environment.NewLine);
            }
            catch
            {
                // the log is a convenience; never fail a run over it
            }
        }

        private static string JoinArguments(string[] args)
        {
            var line = new StringBuilder();

            foreach (string arg in args)
            {
                if (line.Length > 0) line.Append(' ');
                line.Append(Quote(arg));
            }

            return line.ToString();
        }

        /// <summary>Quotes one argument the way the Windows command line parser reads it back.</summary>
        private static string Quote(string arg)
        {
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;

            var quoted = new StringBuilder("\"");
            int slashes = 0;

            foreach (char c in arg)
            {
                if (c == '\\')
                {
                    slashes++;
                    continue;
                }

                // a quote is escaped by doubling the backslashes in front of it and adding one
                quoted.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
                quoted.Append(c);
                slashes = 0;
            }

            // a trailing backslash would otherwise escape the closing quote
            quoted.Append('\\', slashes * 2);
            quoted.Append('"');

            return quoted.ToString();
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
