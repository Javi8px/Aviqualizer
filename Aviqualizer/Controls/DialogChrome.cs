using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Aviqualizer.Controls
{
    /// <summary>
    /// The plate the app's own dialogs sit on. The save-preset dialog and the update question
    /// both wear it, so a dialog reads as part of the window behind it instead of as a Windows
    /// box: the window's own 3 px bezel metal round the same 14 px corner, the panel fill, and
    /// the same inner margins. With the frame switched off there is no band, just the plate.
    /// </summary>
    internal static class DialogChrome
    {
        public static Brush Theme(string key)
            => Application.Current?.TryFindResource(key) as Brush ?? Brushes.White;

        /// <summary>Turns the window into a bare, transparent host and returns the plate to fill.</summary>
        public static Border Wrap(Window window, double width, UIElement body)
        {
            Settings settings = Settings.Load();
            bool framed = settings.MetalFrame;
            string metal = (settings.Bezel ?? string.Empty).ToLowerInvariant() switch
            {
                "gold" => "Gold",
                "black" => "Black",
                _ => "Silver"
            };

            window.Width = width;
            window.SizeToContent = SizeToContent.Height;
            window.WindowStyle = WindowStyle.None;
            window.ResizeMode = ResizeMode.NoResize;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            window.ShowInTaskbar = false;
            window.FontFamily = UiFont.Family;
            window.Foreground = Theme("ThemeTextBright");
            // transparent window, so the rounded frame cuts the corners cleanly instead of leaving
            // square black nubs outside its arcs
            window.AllowsTransparency = true;
            window.Background = Brushes.Transparent;

            var root = new Border
            {
                BorderBrush = framed ? Theme("Bezel" + metal + "Rim") : Brushes.Transparent,
                BorderThickness = new Thickness(framed ? 3 : 0),
                CornerRadius = new CornerRadius(framed ? 14 : 6),
                Background = Theme("ThemePanel"),
                // the band takes 3 px of each edge, so the text keeps the 22/18 inner margin
                Padding = new Thickness(framed ? 19 : 22, framed ? 15 : 18, framed ? 19 : 22, framed ? 15 : 18)
            };

            root.MouseLeftButtonDown += (_, __) =>
            {
                if (Mouse.LeftButton == MouseButtonState.Pressed) window.DragMove();
            };

            root.Child = body;
            return root;
        }

        /// <summary>The dialog's heading, in the window's own bright ink.</summary>
        public static TextBlock Heading(string text) => new()
        {
            Text = text,
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            Foreground = Theme("ThemeTextBright")
        };

        /// <summary>The line under the heading, in the window's soft ink.</summary>
        public static TextBlock Body(string text) => new()
        {
            Text = text,
            FontSize = 11.5,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Theme("ThemeTextSoft")
        };
    }
}
