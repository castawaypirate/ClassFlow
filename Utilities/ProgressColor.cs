namespace ClassFlow.Utilities;

/// <summary>
/// Colour for a lesson's progress towards the minutes maximum: red at 0%, yellow at 50%, green from 100%.
/// Shared by the dashboard and EntryModal.
/// </summary>
public static class ProgressColor
{
    public static string ForPercent(int percent)
    {
        if (percent <= 50)
        {
            return Interpolate("#ff2d2d", "#ffe600", percent / 50.0);
        }
        return Interpolate("#ffe600", "#4cd137", (percent - 50) / 50.0);
    }

    private static string Interpolate(string hex1, string hex2, double t)
    {
        t = Math.Max(0, Math.Min(1, t));
        var c1 = System.Drawing.ColorTranslator.FromHtml(hex1);
        var c2 = System.Drawing.ColorTranslator.FromHtml(hex2);
        int r = (int)(c1.R + (c2.R - c1.R) * t);
        int g = (int)(c1.G + (c2.G - c1.G) * t);
        int b = (int)(c1.B + (c2.B - c1.B) * t);
        return $"rgb({r},{g},{b})";
    }
}
