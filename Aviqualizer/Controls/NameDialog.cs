using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Aviqualizer.Controls
{
    /// <summary>
    /// Small dark modal used to name a saved preset. Every colour comes from the active
    /// palette: this used to carry the old ember values as literals, so it stayed brown while
    /// the rest of the window followed the theme swatches. The plate it sits on comes from
    /// DialogChrome, which the update question wears too.
    /// </summary>
    public sealed class NameDialog : Window
    {
        private readonly TextBox _input = new();

        public string Value => _input.Text.Trim();

        public NameDialog(string title, string initialText)
        {
            Title = title;

            var stack = new StackPanel();

            stack.Children.Add(DialogChrome.Heading(title));

            TextBlock hint = DialogChrome.Body("Give this preset a name.");
            hint.FontSize = 11;
            hint.Margin = new Thickness(0, 4, 0, 12);
            stack.Children.Add(hint);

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

            Content = DialogChrome.Wrap(this, 400, stack);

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
