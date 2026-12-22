using System;
using System.Globalization;

namespace DuplicateFinder.Core
{
    public static class SizeFormat
    {
        private static readonly string[] Units = { "bytes", "KB", "MB", "GB", "TB", "PB" };

        /// <summary>"512 bytes", "1.5 MB". Uses 1024 steps, like File Explorer.</summary>
        public static string Format(long bytes, CultureInfo culture = null)
        {
            culture = culture ?? CultureInfo.CurrentCulture;
            if (bytes < 0) bytes = 0;
            if (bytes == 1) return "1 byte";
            if (bytes < 1024) return bytes.ToString(culture) + " bytes";
            double value = bytes;
            var unit = 0;
            while (value >= 1024 && unit < Units.Length - 1) { value /= 1024; unit++; }
            if (Math.Round(value, 1) >= 1024 && unit < Units.Length - 1) { value /= 1024; unit++; }
            return (value >= 100 ? value.ToString("0", culture) : value.ToString("0.0", culture)) + " " + Units[unit];
        }

        public static string Count(long n, string singular, string plural) =>
            n.ToString("N0", CultureInfo.CurrentCulture) + " " + (n == 1 ? singular : plural);
    }
}
