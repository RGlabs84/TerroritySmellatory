using System;

namespace TerroritySmellatory
{
    // The player's end of the server's English answers (Net/WireText.cs has the table and the pure matching). Not in the harness: it needs the game's
    // language, which TSLocalization.L reads.
    internal static partial class TSLocalization
    {
        private static bool _wireWarned;

        /// <summary>
        /// An English sentence the server sent (a reply to an admin's request, a guard's answer to a call), shown in this player's language: the template
        /// it was built from is found (WireText.Match, the most specific first), its words are taken out of the sentence, and <see cref="L"/> puts them into
        /// the language's own wording. A sentence no template made - an older or newer server's, a store diagnostic with a file path in it - is returned as
        /// it came, and so is anything when the language is English (L of a template is the sentence it was made from). Never throws.
        /// </summary>
        /// <remarks>
        /// NOT REBUILT WHEN <see cref="Generation"/> MOVES, on purpose: what is matched is the English the SERVER sends, compiled into this DLL, which no
        /// language changes. Only the output depends on the language, and <see cref="L"/> reads that live.
        /// </remarks>
        internal static string FromWire(string english)
        {
            if (string.IsNullOrEmpty(english)) return english;
            try
            {
                if (!WireText.Match(english, out string key, out string[] words)) return english;
                return L(key, words);
            }
            catch (Exception ex)
            {
                // A player must still read the answer: shown as sent, and said once in the log.
                if (!_wireWarned)
                {
                    _wireWarned = true;
                    Plugin.Log.LogWarning($"[Localization] A message from the server was shown as sent: {ex.Message}");
                }
                return english;
            }
        }
    }
}
