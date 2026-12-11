// Upper-casing text for display, in the language it is written in.
//
// The invariant rules pair i with I. That is right everywhere except Turkish
// and Azerbaijani, where the dotted i pairs with a dotted capital (U+0130) and
// the dotless one (U+0131) pairs with I. Upper-cased the invariant way, a
// Turkish label keeps a lowercase dotless letter in a line of capitals and
// loses the dot on the other one, and both read as plain mistakes.
//
// Only those two languages take another path here. Every other tag gets
// ToUpperInvariant, which is what the callers did before, so nothing moves
// for a language that already shipped.
//
// For text a person reads, never for keys, ids, tags or file names: those
// stay with the invariant and ordinal calls they already use.
//
// The two letters are mapped by hand, not through a CultureInfo: the culture
// table differs between net48 and the test host, and this has to give the
// same answer on both. Pure, so Core.Tests compiles this file directly.
using System.Text;

namespace TrueforceForAll.Plugin.Localization
{
    internal static class LocCasing
    {
        private const char DottedCapital = '\u0130';
        private const char DotlessSmall = '\u0131';

        /// <summary>True for a language with the dotted and dotless pair:
        /// Turkish and Azerbaijani, with or without a script or region.</summary>
        internal static bool HasDottedPair(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return false;
            int dash = tag.IndexOf('-');
            string lang = dash > 0 ? tag.Substring(0, dash) : tag;
            return string.Equals(lang, "tr", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(lang, "az", System.StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The text in capitals, by the rules of the language the tag
        /// names. Null comes back as an empty string.</summary>
        public static string Upper(string text, string tag)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (!HasDottedPair(tag)) return text.ToUpperInvariant();
            if (text.IndexOf('i') < 0 && text.IndexOf(DotlessSmall) < 0) return text.ToUpperInvariant();
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
                sb.Append(c == 'i' ? DottedCapital : c == DotlessSmall ? 'I' : c);
            return sb.ToString().ToUpperInvariant();
        }
    }
}
