using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AviqualizerSetup
{
    internal sealed class InstallForm : Form
    {
        // ---- app palette, through the same rotation the app uses ----
        // (properties, not constants: picking a swatch re-colours the window)
        private static Color Surface => InstTheme.Surface;
        private static Color Foreground => InstTheme.Text;
        private static Color Muted => InstTheme.Muted;
        private static Color Accent => InstTheme.Accent;
        private static Color Stroke => InstTheme.Line;
        private static Color Field => InstTheme.Field;
        private static Color Card => InstTheme.Card;
        private static Color Hover => InstTheme.Hover;
        private static Color CloseHover => InstTheme.CloseHover;

        private const int WmNclButtonDown = 0xA1;
        private const int HtCaption = 0x2;

        private const int DwmwaWindowCornerPreference = 33; // DWMWCP_ROUND

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        private readonly Options _options;

        // Windows 11 rounds (and shadows) the window itself; a clipped Region would
        // just stair-step the same corners, so it is only the fallback
        private bool _dwmRounded;
        private readonly TextBox _path = new TextBox();
        private readonly CheckBox _desktop = new AccentCheckBox();
        private readonly CheckBox _autostart = new AccentCheckBox();
        private readonly CheckBox _cable = new AccentCheckBox();
        private readonly CheckBox _launch = new AccentCheckBox();
        private readonly Button _install = new AccentButton();
        private readonly LogBox _log = new LogBox();
        private readonly ToolTip _tooltip = new ToolTip();

        public InstallForm(Options options)
        {
            _options = options;

            // the taskbar/window icon is not taken from the EXE automatically for a
            // borderless form, so hand it the same AVQ mark the app and tray use
            Icon appIcon = LoadAppIcon();
            if (appIcon != null) Icon = appIcon;

            BuildUi();

            InstTheme.Changed += RebuildForTheme;
            FormClosed += (_, __) => InstTheme.Changed -= RebuildForTheme;

            if (options.AutoStartInstall)
                Shown += async (_, __) => await InstallAsync();
        }

        // ---- borderless chrome, same as the app window ----

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return parameters;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            CarbonSurface.Build(ClientSize);

            base.OnHandleCreated(e);

            try
            {
                int preference = 2; // DWMWCP_ROUND
                _dwmRounded = DwmSetWindowAttribute(
                    Handle, DwmwaWindowCornerPreference, ref preference, sizeof(int)) == 0;
            }
            catch
            {
                _dwmRounded = false;
            }

            ApplyRegion();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            CarbonSurface.Build(ClientSize);
            ApplyRegion();
        }

        /// <summary>The carbon weave the app lays behind its own window.</summary>
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Surface);
            CarbonSurface.Build(ClientSize);
            CarbonSurface.PaintAt(e.Graphics, Point.Empty);
        }

        private void ApplyRegion()
        {
            if (_dwmRounded) return;

            using GraphicsPath shape = RoundedRect(new Rectangle(0, 0, Width, Height), 14);
            Region = new Region(shape);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            PaintFrame(e.Graphics);
        }

        /// <summary>
        /// The app's metal bezel: pale lips at the top and bottom, near-black sides, run round the same
        /// 13 px corner. Child controls paint over the form, so the header calls this too and the band
        /// stays whole.
        ///
        /// The band is filled rather than stroked - a pen carries one width all the way round - between
        /// the window's own rounded outline and a hollow inset 3 px at the sides and 5 px at the top
        /// and bottom, so the lips come out thicker than the sides exactly as they do in the app.
        /// </summary>
        private void PaintFrame(Graphics g)
        {
            Size size = ClientSize;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using GraphicsPath frame = RoundedRect(
                new RectangleF(0f, 0f, size.Width, size.Height), 14f);
            using GraphicsPath hollow = RoundedRect(
                new RectangleF(3f, 5f, size.Width - 6f, size.Height - 10f), 10f);

            frame.FillMode = FillMode.Alternate;
            frame.AddPath(hollow, false);

            var blend = new ColorBlend
            {
                Colors = new[]
                {
                    Color.FromArgb(0xB4, 0xB4, 0xB4),
                    Color.FromArgb(0x3A, 0x3A, 0x3A),
                    Color.FromArgb(0x23, 0x23, 0x23),
                    Color.FromArgb(0x1C, 0x1C, 0x1C),
                    Color.FromArgb(0x23, 0x23, 0x23),
                    Color.FromArgb(0x3A, 0x3A, 0x3A),
                    Color.FromArgb(0xB4, 0xB4, 0xB4)
                },
                Positions = new[] { 0f, 0.008f, 0.02f, 0.5f, 0.98f, 0.992f, 1f }
            };

            using var metal = new LinearGradientBrush(
                new Rectangle(0, 0, size.Width, size.Height), Color.White, Color.White, 90f)
            {
                InterpolationColors = blend
            };

            g.FillPath(metal, frame);
        }

        private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float diameter = radius * 2f;
            GraphicsPath path = new GraphicsPath();

            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();

            return path;
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();

            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();

            return path;
        }

        private void BuildUi()
        {
            Text = "Aviqualizer setup";
            ClientSize = new Size(660, 592);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Surface;
            ForeColor = Foreground;
            Font = new Font("Segoe UI", 9.5f);
            DoubleBuffered = true;

            Controls.Add(BuildHeader());

            Label subtitle = new Label
            {
                Text = "Installs the equaliser, its shortcuts and the VB-CABLE Virtual Audio Device.",
                ForeColor = Muted,
                BackColor = Color.Transparent,
                Location = new Point(26, 80),
                Size = new Size(600, 34)
            };

            Label pathLabel = new Label
            {
                Text = "Install folder",
                ForeColor = Muted,
                BackColor = Color.Transparent,
                Location = new Point(26, 122),
                AutoSize = true
            };

            // the app's rounded card plate, carbon showing through the corners
            CardPanel pathFrame = new CardPanel
            {
                Location = new Point(26, 142),
                Size = new Size(502, 32)
            };

            _path.BackColor = Color.Black;
            _path.ForeColor = Foreground;
            _path.BorderStyle = BorderStyle.None;
            _path.Width = 486;
            _path.Location = new Point(8, 7);
            _path.Text = _options.InstallDir;
            pathFrame.Controls.Add(_path);

            // same 8 px ghost button as the app's secondary buttons
            GhostButton browse = new GhostButton
            {
                Text = "Browse...",
                Location = new Point(534, 142),
                Size = new Size(100, 32)
            };
            browse.Click += Browse_Click;

            _desktop.Text = "Create a desktop shortcut";
            _desktop.Checked = true;

            _autostart.Text = "Start Aviqualizer with Windows";
            _autostart.Checked = _options.AutoStart;

            _cable.Text = "Install the VB-CABLE virtual audio device (needed for system-wide processing)";
            _cable.Checked = true;

            _launch.Text = "Launch Aviqualizer when setup finishes";
            _launch.Checked = true;

            int y = 186;
            foreach (CheckBox box in new[] { _desktop, _autostart, _cable, _launch })
            {
                box.Location = new Point(26, y);
                box.AutoSize = false;
                box.Size = new Size(28 + TextRenderer.MeasureText(box.Text, box.Font).Width, 22);
                box.ForeColor = Foreground;
                y += 26;
            }

            Panel themes = BuildThemeRow();

            _install.Text = "Install";
            _install.Location = new Point(440, 332);
            _install.Size = new Size(194, 46);
            _install.Font = new Font("Segoe UI Semibold", 10f);
            _install.Click += async (_, __) => await InstallAsync();

            // the log sits in the same card as the folder field instead of a bare rectangle
            CardPanel logCard = new CardPanel
            {
                Location = new Point(24, 390),
                Size = new Size(612, 172)
            };

            _log.Location = new Point(8, 8);
            _log.Size = new Size(596, 156);
            _log.BackColor = Color.Black;
            _log.ForeColor = Muted;
            _log.BorderStyle = BorderStyle.None;
            _log.ReadOnly = true;
            _log.Font = new Font("Consolas", 9f);
            logCard.Controls.Add(_log);

            Label version = new Label
            {
                Text = "Version " + AppVersion(),
                ForeColor = Muted,
                Font = new Font("Segoe UI", 8.5f),
                BackColor = Color.Transparent,
                Location = new Point(26, 566),
                AutoSize = true
            };

            Controls.AddRange(new Control[] { subtitle, pathLabel, pathFrame, browse, _desktop, _autostart, _cable, _launch, themes, _install, logCard, version });
        }

        /// <summary>Header copied from the app: wordmark on the left, window glyphs on the right.</summary>
        private Panel BuildHeader()
        {
            Panel header = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(ClientSize.Width, 68),
                BackColor = Color.Transparent
            };
            header.MouseDown += BeginDrag;
            header.Paint += (_, e) => PaintFrame(e.Graphics);

            // the app mark first, then the wordmark: same order as the app's own header
            const int markSize = 34;
            PictureBox mark = new PictureBox
            {
                Image = AppMark.Draw(markSize * 2),
                Location = new Point(16, (68 - markSize) / 2),
                Size = new Size(markSize, markSize),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Enabled = false,
                AccessibleName = "Aviqualizer mark"
            };
            header.Controls.Add(mark);

            Image wordmark = LoadWordmark();
            if (wordmark != null)
            {
                int height = 40;
                int width = (int)Math.Round(wordmark.Width * (double)height / wordmark.Height);

                PictureBox logo = new PictureBox
                {
                    Image = wordmark,
                    Location = new Point(16 + markSize + 10, (68 - height) / 2),
                    Size = new Size(width, height),
                    SizeMode = PictureBoxSizeMode.Zoom,
                    BackColor = Color.Transparent,
                    Enabled = false // let the header take the drag
                };

                header.Controls.Add(logo);
            }

            header.Controls.Add(WindowButton("\uE921", "Minimise", CloseHover, (_, __) => WindowState = FormWindowState.Minimized, 574));
            header.Controls.Add(WindowButton("\uE8BB", "Close", CloseHover, (_, __) => Close(), 612));

            return header;
        }

        /// <summary>
        /// The theme row from the app's Settings tab: seven swatch pills, one per palette.
        /// </summary>
        private Panel BuildThemeRow()
        {
            Panel row = new Panel
            {
                Location = new Point(26, 294),
                Size = new Size(560, 36),
                BackColor = Color.Transparent
            };

            Label label = new Label
            {
                Text = "Installer theme",
                ForeColor = Muted,
                BackColor = Color.Transparent,
                Location = new Point(0, 8),
                AutoSize = true
            };
            row.Controls.Add(label);

            int x = TextRenderer.MeasureText(label.Text, label.Font).Width + 14;
            foreach (Palette palette in InstTheme.Palettes)
            {
                ThemeSwatch swatch = new ThemeSwatch(palette)
                {
                    Location = new Point(x, 4),
                    Size = new Size(28, 28)
                };

                _tooltip.SetToolTip(swatch, palette.Name);
                row.Controls.Add(swatch);
                x += 36;
            }

            return row;
        }

        /// <summary>
        /// Re-paints the window in the newly picked palette. The controls are the same
        /// instances, so their text, folder and tick state are carried across.
        /// </summary>
        private void RebuildForTheme()
        {
            if (IsDisposed || !IsHandleCreated) return;

            string path = _path.Text;
            bool desktop = _desktop.Checked;
            bool autostart = _autostart.Checked;
            bool cable = _cable.Checked;
            bool launch = _launch.Checked;
            string log = _log.Text;
            string install = _install.Text;
            bool enabled = _install.Enabled;

            SuspendLayout();
            Controls.Clear();
            BuildUi();
            _path.Text = path;
            _desktop.Checked = desktop;
            _autostart.Checked = autostart;
            _cable.Checked = cable;
            _launch.Checked = launch;
            _log.Text = log;
            _install.Text = install;
            _install.Enabled = enabled;
            ResumeLayout(true);
            Invalidate(true);
        }

        private Button WindowButton(string glyph, string tip, Color hover, EventHandler onClick, int x)
        {
            // rounded 6 px hover plate, the app's IconButton look
            WindowGlyphButton button = new WindowGlyphButton(glyph, hover, Surface, Foreground)
            {
                Location = new Point(x, 19),
                Size = new Size(36, 30)
            };

            _tooltip.SetToolTip(button, tip);
            button.Click += onClick;

            return button;
        }

        /// <summary>
        /// The version of the app payload this setup carries: build-setup.ps1 passes it as
        /// `-p:Version=` when publishing the setup, so both exes report the same number.
        /// </summary>
        private static string AppVersion()
        {
            string text = Application.ProductVersion ?? string.Empty;

            int plus = text.IndexOf('+'); // informational builds carry "+<commit>"
            if (plus >= 0) text = text.Substring(0, plus);

            string[] parts = text.Split('.');
            return parts.Length > 3 ? parts[0] + "." + parts[1] + "." + parts[2] : text;
        }

        /// <summary>
        /// The app paints this PNG's alpha with the wordmark gradient, which is what makes the
        /// header read as polished metal; showing the raw PNG looks flatter and darker, so the
        /// same gradient is composed here at the size the app's header uses.
        /// </summary>
        private static Image LoadWordmark()
        {
            using Image mask = LoadEmbedded("assets.av-wordmark.png");
            if (mask == null) return null;

            const int width = 274;
            int height = Math.Max(1, (int)Math.Round(width * mask.Height / (double)mask.Width));

            using var scaled = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(scaled))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(mask, 0, 0, width, height);
            }

            using var fill = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(fill))
            using (LinearGradientBrush brush = InstTheme.WordmarkFill(
                new Rectangle(0, 0, width, height)))
            {
                g.FillRectangle(brush, 0, 0, width, height);
            }

            var logo = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int alpha = scaled.GetPixel(x, y).A;
                Color colour = fill.GetPixel(x, y);
                logo.SetPixel(x, y, Color.FromArgb(alpha, colour.R, colour.G, colour.B));
            }

            return logo;
        }

        /// <summary>
        /// Read-only log that never takes focus: a focused RichTextBox leaves a blinking
        /// caret parked in the box, which read as a stray cursor floating in the window.
        /// </summary>
        private sealed class LogBox : RichTextBox
        {
            private const int WmSetFocus = 0x0007;

            public LogBox()
            {
                SetStyle(ControlStyles.Selectable, false);
                TabStop = false;
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WmSetFocus) return;
                base.WndProc(ref m);
            }
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                using Stream resource = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream("assets.aviqualizer.ico");

                if (resource == null) return null;

                using MemoryStream buffer = new MemoryStream();
                resource.CopyTo(buffer);
                buffer.Position = 0;

                return new Icon(buffer);
            }
            catch
            {
                return null;
            }
        }

        private static Image LoadEmbedded(string name)
        {
            try
            {
                using Stream resource = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream(name);

                if (resource == null) return null;

                using MemoryStream buffer = new MemoryStream();
                resource.CopyTo(buffer);
                buffer.Position = 0;

                // copy so the bitmap does not depend on the stream
                return new Bitmap(Image.FromStream(buffer));
            }
            catch
            {
                return null;
            }
        }

        private void BeginDrag(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            ReleaseCapture();
            SendMessage(Handle, WmNclButtonDown, HtCaption, 0);
        }

        private void Browse_Click(object sender, EventArgs e)
        {
            using FolderBrowserDialog dialog = new FolderBrowserDialog
            {
                SelectedPath = _path.Text
            };

            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            _path.Text = Path.Combine(dialog.SelectedPath, SetupEngine.Product);
        }

        private async Task InstallAsync()
        {
            if (!SetupEngine.IsAdmin())
            {
                RelaunchElevated();
                return;
            }

            string path = _path.Text.Trim();
            if (path.Length < 4)
            {
                Log("Choose an install folder.");
                return;
            }

            _install.Enabled = false;
            _install.Text = "Installing...";

            Options run = new Options
            {
                InstallDir = path,
                Desktop = _desktop.Checked,
                AutoStart = _autostart.Checked,
                Launch = _launch.Checked,
                Cable = _cable.Checked
            };

            bool ok = await Task.Run(() => SetupEngine.Install(run, Log));

            _install.Text = ok ? "Installed" : "Try again";
            _install.Enabled = true;
        }

        private void RelaunchElevated()
        {
            string arguments = "/ui \"" + _path.Text.Trim() + "\""
                + (_desktop.Checked ? " /desktop" : string.Empty)
                + (_autostart.Checked ? " /autostart" : string.Empty)
                + (_launch.Checked ? " /launch" : string.Empty)
                + (_cable.Checked ? " /cable" : "/npm");

            try
            {
                Process.Start(new ProcessStartInfo(Environment.ProcessPath, arguments)
                {
                    UseShellExecute = true,
                    Verb = "runas"
                });

                Close();
            }
            catch (Exception ex)
            {
                Log("Elevation was cancelled: " + ex.Message);
            }
        }

        private void Log(string line)
        {
            if (_log.IsDisposed) return;

            if (_log.InvokeRequired)
            {
                _log.BeginInvoke(new Action<string>(Log), line);
                return;
            }

            _log.AppendText(line.Replace("\n", Environment.NewLine) + Environment.NewLine);
            _log.SelectionStart = _log.TextLength;
            _log.ScrollToCaret();
        }
    }
}
