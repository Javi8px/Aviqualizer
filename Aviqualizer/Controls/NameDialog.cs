using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Aviqualizer.Controls
{
    /// <summary>
    /// Small dark modal used to name a saved preset. Every colour comes from the active
    /// palette: this used to carry the old ember values as literals, so it stayed brown while
    /// the rest of the window followed the theme swatches.
    /// </summary>
    public sealed class NameDialog : Window
    {
        private readonly TextBox _input = new();

        public string Value => _input.Text.Trim();

        private static Brush Theme(string key)
            => Application.Current?.TryFindResource(key) as Brush ?? Brushes.White;

        public NameDialog(string title, string initialText)
        {
            // the dialog wears the window's own metal: the same 3 px band round the same 14 px
            // corner as the frame it appears over, in whichever metal the Settings page picked.
            // With the frame switched off there is no band, just the black plate.
            Settings settings = Settings.Load();
            bool framed = settings.MetalFrame;
            string metal = (settings.Bezel ?? string.Empty).ToLowerInvariant() switch
            {
                "gold" => "Gold",
                "black" => "Black",
                _ => "Silver"
            };

            Title = title;
            Width = 400;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            FontFamily = UiFont.Family;
            Foreground = Theme("ThemeTextBright");
            // transparent window, so the rounded frame cuts the corners cleanly instead of leaving
            // square black nubs outside its arcs
            AllowsTransparency = true;
            Background = Brushes.Transparent;

            var root = new Border
            {
                BorderBrush = framed ? Theme("Bezel" + metal + "Rim") : Brushes.Transparent,
                BorderThickness = new Thickness(framed ? 3 : 0),
                CornerRadius = new CornerRadius(framed ? 14 : 6),
                Background = Theme("ThemePanel"),
                // the band takes 3 px of each edge, so the text keeps the 22/18 inner margin
                Padding = new Thickness(framed ? 19 : 22, framed ? 15 : 18, framed ? 19 : 22, framed ? 15 : 18)
            };
            root.MouseLeftButtonDown += (_, __) => { if (Mouse.LeftButton == MouseButtonState.Pressed) DragMove(); };

            var stack = new StackPanel();

            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme("ThemeTextBright")
            });

            stack.Children.Add(new TextBlock
            {
                Text = "Give this preset a name.",
                FontSize = 11,
                Foreground = Theme("ThemeTextSoft"),
                Margin = new Thickness(0, 4, 0, 12)
            });

            _input.Style = (Style)Application.Current.FindResource("DarkTextBox");
            _input.Text = initialText ?? string.Empty;
            _input.Height = 36;
            _input.SelectAll();
            stack.Children.Add(_input);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0)
            };

            var cancel = new Button
            {
                Content = "Cancel",
                Style = (Style)Application.Current.FindResource("GhostButton"),
                Padding = new Thickness(18, 0, 18, 0),
                Margin = new Thickness(0, 0, 8, 0),
                IsCancel = true
            };
            cancel.Click += (_, __) => DialogResult = false;

            var ok = new Button
            {
                Content = "Save",
                Style = (Style)Application.Current.FindResource("AccentButton"),
                Padding = new Thickness(24, 0, 24, 0),
                IsDefault = true
            };
            ok.Click += (_, __) => Accept();

            buttons.Children.Add(cancel);
            buttons.Children.Add(ok);
            stack.Children.Add(buttons);

            root.Child = stack;
            Content = root;

            _input.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) Accept();
            };

            Loaded += (_, __) =>
            {
                _input.Focus();
                _input.SelectAll();
            };
        }

        private void Accept()
        {
            if (string.IsNullOrWhiteSpace(Value))
            {
                // a plain red, not the palette's accent: an empty name has to read as a refusal
                _input.BorderBrush = new SolidColorBrush(Color.FromRgb(0xD2, 0x4B, 0x3A));
                _input.Focus();
                return;
            }

            DialogResult = true;
        }
    }
}
