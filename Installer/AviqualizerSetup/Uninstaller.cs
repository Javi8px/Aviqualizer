using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    internal static class Uninstaller
    {
        public static void Run(Options options)
        {
            string self = Environment.ProcessPath;
            string temp = Path.Combine(Path.GetTempPath(), "AviqualizerUninstaller.exe");

            // the first instance makes the decision and delegates to a copy in %TEMP%,
            // otherwise the uninstaller cannot delete the folder it lives in
            if (!options.Cleanup)
            {
                if (!options.Silent)
                {
                    DialogResult answer = MessageBox.Show(
                        "Remove Aviqualizer and the VB-CABLE virtual audio device from this PC?\n\nYour presets are kept.",
                        SetupEngine.Product, MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                    if (answer != DialogResult.Yes) return;
                }

                try
                {
                    File.Copy(self, temp, true);

                    string arguments = "/uninstall /cleanup"
                        + (options.Silent ? " /silent" : string.Empty)
                        + (string.IsNullOrEmpty(options.LogPath)
                            ? string.Empty
                            : " /log \"" + options.LogPath + "\"");

                    // do not wait: this process holds Uninstall.exe open in the folder
                    // that the temp copy has to delete
                    Process.Start(new ProcessStartInfo(temp, arguments) { UseShellExecute = false });
                }
                catch (Exception ex)
                {
                    if (!options.Silent)
                        MessageBox.Show("Uninstall failed: " + ex.Message, SetupEngine.Product,
                            MessageBoxButtons.OK, MessageBoxIcon.Error);

                    Environment.ExitCode = 1;
                }

                return;
            }

            // give the launching process a moment to exit and release Uninstall.exe
            Thread.Sleep(1500);

            string logPath = options.LogPath ?? Path.Combine(Path.GetTempPath(), "aviqualizer-uninstall.log");

            using (StreamWriter writer = new StreamWriter(logPath, false))
            {
                writer.AutoFlush = true;
                SetupEngine.Uninstall(options, writer.WriteLine);
            }

            if (!options.Silent)
                MessageBox.Show(
                    "Aviqualizer and the VB-CABLE virtual audio device have been removed.\n\n"
                    + "Restart Windows to finish removing the cable driver.",
                    SetupEngine.Product, MessageBoxButtons.OK, MessageBoxIcon.Information);

            // delete this temp copy once it has exited
            Process.Start(new ProcessStartInfo("cmd.exe",
                "/c ping 127.0.0.1 -n 3 > nul & del /f /q \"" + self + "\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false
            });
        }
    }
}
