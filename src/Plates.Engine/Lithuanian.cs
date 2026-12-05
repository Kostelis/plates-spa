using System.Globalization;

namespace Plates.Engine;

/// <summary>The culture every user-facing text is formatted with, so validation errors and decision reasons write numbers alike („60,3 kg“).</summary>
internal static class Lithuanian
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("lt-LT");

    /// <summary>„60,3 kg“; a negative number keeps a plain hyphen („-5 kg“), not the culture's minus sign.</summary>
    internal static string FormatKg(decimal kg) =>
        (kg < 0 ? "-" : "") + Weight.FromKg(Math.Abs(kg)).ToString("G", Culture);
}
