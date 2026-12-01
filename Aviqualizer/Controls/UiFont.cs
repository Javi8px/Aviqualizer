using System;
using System.Windows.Media;

namespace Aviqualizer.Controls
{
    /// <summary>The embedded Oxanium family shared by the code-drawn controls.</summary>
    internal static class UiFont
    {
        public static readonly FontFamily Family =
            new FontFamily(new Uri("pack://application:,,,/"), "./Assets/Fonts/#Oxanium");
    }
}
