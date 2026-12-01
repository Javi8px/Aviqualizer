using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;

namespace Aviqualizer
{
    public partial class App : Application
    {
        /// <summary>
        /// Without an explicit id the shell identifies the process by its exe path and
        /// keeps whatever taskbar icon it cached there, so our themed window icon was
        /// never used. A stable id of our own makes the taskbar follow the window icon.
        /// </summary>
        private const string AppUserModelId = "Aviqualizer.Equalizer";

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);

        protected override void OnStartup(StartupEventArgs e)
        {
            // must happen before any window exists, so it goes ahead of base.OnStartup
            try
            {
                SetCurrentProcessExplicitAppUserModelID(AppUserModelId);
            }
            catch
            {
                // older shells: the taskbar icon simply stays as the exe icon
            }

            base.OnStartup(e);

            // the "start with Windows" entry passes --tray so the app comes up in
            // the notification area instead of opening its window
            bool inTray = e.Args.Any(arg =>
                arg.Equals("--tray", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("/tray", StringComparison.OrdinalIgnoreCase));

            // the stored colour scheme has to be in place before the window binds to it
            Theme.Apply(Settings.Load().Theme);

            var window = new MainWindow();
            MainWindow = window;

            if (inTray) window.StartInTray();
            else window.Show();
        }
    }
}
