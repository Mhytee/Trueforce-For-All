// Which speed unit a fresh install's wheel screen starts on, read from the
// Windows region instead of assuming miles per hour for everyone.
//
// Two Windows settings are read, both chosen at Windows setup and both under
// Settings > Time & language > Language & region:
//
//   Regional format    : GetUserDefaultLocaleName, "de-DE". Dates and numbers.
//   Country or region  : GetUserDefaultGeoName, "DE". Where the PC says it is.
//
// The answer is miles per hour only when every setting that could be read
// names a region that posts its road speeds in miles. A German who keeps the
// English (United States) format but has Germany as the country gets km/h, and
// so does anyone on a region the list below does not name. When neither can be
// read the answer is null and the caller leaves its default alone.
//
// Why Win32 and not RegionInfo.CurrentRegion or CultureInfo.CurrentCulture:
// SimHub pins the managed culture to en-US before any plugin loads, so the
// managed properties answer "United States" for every user on Earth. The same
// reason is written out at length in the plugin's UsageLanguage.cs.
//
// Why not LOCALE_IMEASURE (the metric / U.S. switch): the United Kingdom is
// metric by that switch and drives in miles per hour.
//
// Nothing here is stored or sent. It runs once, on a fresh install, and the
// result is the ordinary mph checkbox the user can change afterwards.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace TrueforceForAll.Core
{
    public static class RegionSpeedUnit
    {
        // LOCALE_NAME_MAX_LENGTH from winnls.h, including the terminating null.
        private const int LOCALE_NAME_MAX_LENGTH = 85;

        // Regions whose road signs are in miles per hour: the United States and
        // its territories, the United Kingdom with its Crown Dependencies and
        // the Falklands, Liberia, and the Caribbean states and territories that
        // kept the mile. ISO 3166-1 alpha-2, upper case.
        private static readonly HashSet<string> MphRegions = new HashSet<string>(StringComparer.Ordinal)
        {
            "US", "PR", "GU", "VI", "AS", "MP",
            "GB", "IM", "JE", "GG", "FK",
            "LR",
            "BS", "BZ", "KY", "VG", "TC", "AI", "MS",
            "AG", "DM", "GD", "KN", "LC", "VC",
        };

        // Returns the length written including the terminating null, 0 on failure.
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetUserDefaultLocaleName(StringBuilder lpLocaleName, int cchLocaleName);

        // Windows 10 1709 and later. On an older Windows the entry point is
        // missing, the call throws, and the caller below treats it as unread.
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int GetUserDefaultGeoName(StringBuilder geoName, int geoNameCount);

        /// <summary>True for miles per hour, false for km/h, null when the
        /// Windows region could not be read at all.</summary>
        public static bool? FromWindows()
        {
            return UsesMph(ReadLocaleName(), ReadGeoName());
        }

        /// <summary>The rule itself, with no Windows call in it.
        /// <paramref name="localeName"/> is a regional-format tag such as
        /// "en-GB" or "sr-Latn-RS"; <paramref name="geoName"/> is a two-letter
        /// country code. Either may be null, empty or unusable.</summary>
        public static bool? UsesMph(string localeName, string geoName)
        {
            string format  = RegionOfLocale(localeName);
            string country = TwoLetterRegion(geoName);
            if (format == null && country == null) return null;
            if (format  != null && !MphRegions.Contains(format))  return false;
            if (country != null && !MphRegions.Contains(country)) return false;
            return true;
        }

        // "en-GB" gives "GB", "sr-Latn-RS" gives "RS", "ca-ES-valencia" gives
        // "ES". A tag with no country ("en", "es-419") gives null. In a
        // language tag the script is four letters and a variant five or more,
        // so the first two-letter part after the language is the country.
        internal static string RegionOfLocale(string localeName)
        {
            if (string.IsNullOrEmpty(localeName)) return null;
            string[] parts = localeName.Split('-', '_');
            for (int i = 1; i < parts.Length; i++)
            {
                string region = TwoLetterRegion(parts[i]);
                if (region != null) return region;
            }
            return null;
        }

        // Exactly two ASCII letters, upper-cased. Windows answers "XX" for a
        // country it does not know and three digits ("001", "419") for a
        // region that is not a country; both mean unread here.
        private static string TwoLetterRegion(string code)
        {
            if (code == null || code.Length != 2) return null;
            char a = char.ToUpperInvariant(code[0]);
            char b = char.ToUpperInvariant(code[1]);
            if (a < 'A' || a > 'Z' || b < 'A' || b > 'Z') return null;
            if (a == 'X' && b == 'X') return null;
            return new string(new[] { a, b });
        }

        private static string ReadLocaleName()
        {
            try
            {
                var sb = new StringBuilder(LOCALE_NAME_MAX_LENGTH);
                return GetUserDefaultLocaleName(sb, LOCALE_NAME_MAX_LENGTH) > 0 ? sb.ToString() : null;
            }
            catch { return null; }
        }

        private static string ReadGeoName()
        {
            try
            {
                var sb = new StringBuilder(LOCALE_NAME_MAX_LENGTH);
                return GetUserDefaultGeoName(sb, LOCALE_NAME_MAX_LENGTH) > 0 ? sb.ToString() : null;
            }
            catch { return null; }
        }
    }
}
