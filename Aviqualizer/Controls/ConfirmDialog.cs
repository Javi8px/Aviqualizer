using System.Windows;
using System.Windows.Controls;

namespace Aviqualizer.Controls
{
    /// <summary>
    /// The app's own yes/no question: the same plate, heading and buttons as the save-preset
    /// dialog, so an update offer is answered in the window rather than in a Windows message box.
    /// </summary>
    public sealed class ConfirmDialog : Window
    {
        public ConfirmDialog(string title, string message, string detail, string confirmText)
        {
            Title = title;

            var stack = new StackPanel();

            stack.Children.Add(DialogChrome.Heading(title));

            // the question carries the window's bright ink, the note under it the soft one, so
            // the two read as question and explanation rather than one paragraph
            TextBlock body = DialogChrome.Body(message);
            body.FontSize = 12.5;
            body.Foreground = DialogChrome.Theme("ThemeTextBright");
            body.Margin = new Thickness(0, 7, 0, 0);
            stack.Children.Add(body);

            if (!string.IsNullOrEmpty(detail))
            {
                TextBlock note = DialogChrome.Body(detail);
                note.Margin = new Thickness(0, 9, 0, 0);
                stack.Children.Add(note);
            }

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

            var confirm = new Button
            {
                Content = confirmText,
                Style = (Style)Application.Current.FindResource("AccentButton"),
                Padding = new Thickness(24, 0, 24, 0),
                IsDefault = true
            };
            confirm.Click += (_, __) => DialogResult = true;

            buttons.Children.Add(cancel);
            buttons.Children.Add(confirm);
            stack.Children.Add(buttons);

            Content = DialogChrome.Wrap(this, 420, stack);

            Loaded += (_, __) => confirm.Focus();
        }
    }
}
