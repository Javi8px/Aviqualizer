using System.Windows;

namespace Aviqualizer
{
    /// <summary>
    /// The one extra state the bezel chips in Settings need: how strongly the chip is lit.
    /// It is a property of its own because the light is drawn on a layer outside the glass, so the
    /// metal's real colour inside the housing is never touched — the chip in use glows, the other two
    /// simply sit unlit.
    /// </summary>
    public static class ChipState
    {
        public static readonly DependencyProperty Glow = DependencyProperty.RegisterAttached(
            "Glow", typeof(double), typeof(ChipState), new PropertyMetadata(0.0));

        public static double GetGlow(DependencyObject element)
            => (double)element.GetValue(Glow);

        public static void SetGlow(DependencyObject element, double value)
            => element.SetValue(Glow, value);
    }
}
