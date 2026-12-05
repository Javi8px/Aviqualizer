using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Aviqualizer
{
    /// <summary>
    /// Notification-area icon, built straight on Shell_NotifyIcon so the WPF
    /// project does not have to pull in Windows Forms for one icon.
    /// Left click reopens the window, right click offers Open / Quit.
    /// </summary>
    internal sealed class TrayIcon : IDisposable
    {
        private const int WM_TRAYICON = 0x8001; // WM_APP + 1
        private const int NIM_ADD = 0x00;
        private const int NIM_MODIFY = 0x01;
        private const int NIM_DELETE = 0x02;

        private const int NIF_MESSAGE = 0x01;
        private const int NIF_ICON = 0x02;
        private const int NIF_TIP = 0x04;
        private const int NIF_INFO = 0x10;
        private const int NIIF_INFO = 0x01;

        private const int WM_CONTEXTMENU = 0x007B;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_LBUTTONDBLCLK = 0x0203;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_NULL = 0x0000;

        private const uint TPM_RETURNCMD = 0x0100;
        private const uint TPM_RIGHTBUTTON = 0x0002;
        private const uint MF_STRING = 0x0000;
        private const uint MF_SEPARATOR = 0x0800;
        private const uint MF_DEFAULT = 0x1000;

        private const uint CMD_OPEN = 1;
        private const uint CMD_QUIT = 2;

        public event Action OpenRequested;
        public event Action ExitRequested;

        private IntPtr _hwnd;
        private HwndSource _source;
        private IntPtr _icon;
        private bool _attached;

        // Explorer says this after it restarts: every notification-area icon went with the old
        // taskbar and has to be put back
        private static readonly int TaskbarCreated = RegisterWindowMessage("TaskbarCreated");

        // a logon can start the app before the notification area exists, so the shell refuses
        // the icon until it is up; it is tried again until it takes
        private DispatcherTimer _retry;
        private int _retries;

        public bool IsAttached => _attached;

        public void Attach(Window window)
        {
            _hwnd = new WindowInteropHelper(window).Handle;
            _source = HwndSource.FromHwnd(_hwnd);
            _source?.AddHook(WndProc);

            _icon = ExtractIcon(IntPtr.Zero, Environment.ProcessPath, 0);

            AddIcon();
            if (!_attached) RetryAttach();
        }

        /// <summary>Puts the icon in the notification area; false while the shell is not up.</summary>
        private bool AddIcon()
        {
            NOTIFYICONDATA data = CreateData();
            data.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
            data.uCallbackMessage = WM_TRAYICON;
            data.hIcon = _icon;
            data.szTip = "Aviqualizer";

            _attached = Shell_NotifyIcon(NIM_ADD, ref data);
            return _attached;
        }

        /// <summary>
        /// Tries the icon again, two seconds apart, for about a minute: the start-with-Windows
        /// entry runs before Explorer's notification area exists, and a refused icon was never put
        /// back on its own, so the app ran with nothing on screen at all.
        /// </summary>
        private void RetryAttach()
        {
            if (_retry != null) return;

            _retries = 0;

            _retry = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _retry.Tick += (_, __) =>
            {
                if (AddIcon() || ++_retries >= 30) StopRetry();
            };

            _retry.Start();
        }

        private void StopRetry()
        {
            _retry?.Stop();
            _retry = null;
        }

        /// <summary>
        /// Swaps the notification-area icon and takes ownership of the handle, so the
        /// caller can hand over a freshly drawn (themed) icon on every theme change.
        /// </summary>
        public void ApplyIcon(IntPtr icon)
        {
            if (icon == IntPtr.Zero) return;

            if (_icon != IntPtr.Zero) DestroyIcon(_icon);
            _icon = icon;

            if (!_attached) return;

            NOTIFYICONDATA data = CreateData();
            data.uFlags = NIF_ICON;
            data.hIcon = icon;
            Shell_NotifyIcon(NIM_MODIFY, ref data);
        }

        /// <summary>Says the app is still alive after the window was hidden.</summary>
        public void Notify(string title, string text)
        {
            if (!_attached) return;

            NOTIFYICONDATA data = CreateData();
            data.uFlags = NIF_INFO;
            data.szInfoTitle = title;
            data.szInfo = text;
            data.dwInfoFlags = NIIF_INFO;
            Shell_NotifyIcon(NIM_MODIFY, ref data);
        }

        public void Dispose()
        {
            StopRetry();

            if (_attached)
            {
                NOTIFYICONDATA data = CreateData();
                Shell_NotifyIcon(NIM_DELETE, ref data);
                _attached = false;
            }

            if (_icon != IntPtr.Zero)
            {
                DestroyIcon(_icon);
                _icon = IntPtr.Zero;
            }

            _source?.RemoveHook(WndProc);
            _source = null;
        }

        private NOTIFYICONDATA CreateData()
        {
            return new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hwnd,
                uID = 1,
                szTip = string.Empty,
                szInfo = string.Empty,
                szInfoTitle = string.Empty
            };
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (TaskbarCreated != 0 && msg == TaskbarCreated)
            {
                // Explorer restarted: the icon went with the old notification area, so it is
                // added again, and retried if the new taskbar is not ready yet
                AddIcon();
                if (!_attached) RetryAttach();
                return IntPtr.Zero;
            }

            if (msg != WM_TRAYICON) return IntPtr.Zero;

            int mouse = (int)(lParam.ToInt64() & 0xFFFF);

            if (mouse == WM_LBUTTONUP || mouse == WM_LBUTTONDBLCLK)
            {
                OpenRequested?.Invoke();
                handled = true;
            }
            else if (mouse == WM_RBUTTONUP || mouse == WM_CONTEXTMENU)
            {
                ShowMenu();
                handled = true;
            }

            return IntPtr.Zero;
        }

        private void ShowMenu()
        {
            if (GetCursorPos(out POINT point) == false) return;

            IntPtr menu = CreatePopupMenu();
            if (menu == IntPtr.Zero) return;

            try
            {
                AppendMenu(menu, MF_STRING | MF_DEFAULT, new UIntPtr(CMD_OPEN), "Open Aviqualizer");
                AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
                AppendMenu(menu, MF_STRING, new UIntPtr(CMD_QUIT), "Quit Aviqualizer");

                // the window may be hidden: without this the menu stays on screen
                SetForegroundWindow(_hwnd);

                uint command = (uint)TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON,
                    point.X, point.Y, 0, _hwnd, IntPtr.Zero);

                PostMessage(_hwnd, WM_NULL, IntPtr.Zero, IntPtr.Zero);

                if (command == CMD_OPEN) OpenRequested?.Invoke();
                else if (command == CMD_QUIT) ExitRequested?.Invoke();
            }
            finally
            {
                DestroyMenu(menu);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NOTIFYICONDATA
        {
            public int cbSize;
            public IntPtr hWnd;
            public int uID;
            public int uFlags;
            public int uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
            public int dwState;
            public int dwStateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
            public int uVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
            public int dwInfoFlags;
            public Guid guidItem;
            public IntPtr hBalloonIcon;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern bool Shell_NotifyIcon(int message, ref NOTIFYICONDATA data);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegisterWindowMessage(string text);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr ExtractIcon(IntPtr instance, string exeFileName, int iconIndex);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);

        [DllImport("user32.dll")]
        private static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool AppendMenu(IntPtr menu, uint flags, UIntPtr itemId, string item);

        [DllImport("user32.dll")]
        private static extern bool DestroyMenu(IntPtr menu);

        [DllImport("user32.dll")]
        private static extern int TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved,
            IntPtr owner, IntPtr rect);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT point);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
    }
}
