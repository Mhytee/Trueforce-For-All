// Name boxes that only take what a file name can hold.
//
// A game preset is a file named after the preset, and it is loaded under the
// file's name. A name typed with a colon ("GT3: race") was saved to a file with
// an underscore in its place, so the preset turned up under a name the player
// never typed, and until 0.6.0 the plugin went on using the typed one. The
// plugin now always uses the name the file carries, and the boxes do not take
// the characters in the first place (owner, 2026-12-24: do not let them).

using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using TrueforceForAll.Plugin.Localization;

namespace TrueforceForAll.Plugin
{
    internal static class NameInput
    {
        /// <summary>Keep the characters a file name cannot hold out of
        /// <paramref name="box"/>, typed or pasted, and say so once in
        /// <paramref name="hint"/> (optional) when one is turned away.</summary>
        internal static void KeepFileSafe(TextBox box, TextBlock hint)
        {
            if (box == null) return;
            char[] invalid = Path.GetInvalidFileNameChars();
            // A suggested name can carry them too (a game's own name, say):
            // cleaned without the hint, which is for what the player types.
            string initial = box.Text ?? "";
            if (initial.IndexOfAny(invalid) >= 0)
            {
                var clean = new StringBuilder(initial.Length);
                foreach (char c in initial) if (Array.IndexOf(invalid, c) < 0) clean.Append(c);
                box.Text = clean.ToString();
            }
            bool busy = false;
            box.TextChanged += (s, e) =>
            {
                if (busy) return;
                string text = box.Text ?? "";
                if (text.IndexOfAny(invalid) < 0) return;

                int caret = box.CaretIndex;
                int droppedBeforeCaret = 0;
                var kept = new StringBuilder(text.Length);
                for (int i = 0; i < text.Length; i++)
                {
                    if (Array.IndexOf(invalid, text[i]) >= 0)
                    {
                        if (i < caret) droppedBeforeCaret++;
                        continue;
                    }
                    kept.Append(text[i]);
                }
                busy = true;
                try
                {
                    box.Text = kept.ToString();
                    box.CaretIndex = Math.Max(0, Math.Min(kept.Length, caret - droppedBeforeCaret));
                }
                finally { busy = false; }

                if (hint != null)
                {
                    hint.Text = Loc.T("Common_NameCantContain");
                    hint.Visibility = Visibility.Visible;
                }
            };
        }
    }
}
