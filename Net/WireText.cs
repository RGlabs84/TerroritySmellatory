using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace TerroritySmellatory
{
    // THE SERVER'S ANSWERS, AS ENGLISH TEMPLATES (0.7.0, 9L: libs-Tools/IMPLEMENTATIONS/9L-LOCALIZATION.md, "A mod without Jotunn" and trap 2).
    //
    // WHAT TRAVELS. Every answer the server gives an admin's request (Protocol.RpcResult) and every answer to a guard call (Protocol.RpcGuardNotice) is
    // ONE ENGLISH SENTENCE, exactly as it was in 0.6.0: nothing on the wire changes and there is no protocol bump, so a 0.6.0-shaped reply stays readable
    // to a client that does not know this table. Each of those sentences is BUILT here, from an English template with $1..$n slots (WireRows below,
    // keys ts_wire_*): the server, and the Core code that refuses an edit (Core/TerritoryEdits.cs, Core/Inheritance.cs), call WireText.Say(key, words),
    // so a sentence and its template can never drift apart (tests/WireTextTests.cs checks every call site against its template).
    //
    // WHAT IS SHOWN. The player's game (TSLocalization.FromWire, Net/WireLocalization.cs) finds the template an English sentence was built from, takes
    // its words back out and shows the same sentence in the language the player's game is set to. A sentence that matches nothing - an older or newer
    // server's, a diagnostic that carries a file path - is shown as sent.
    //
    // WHAT IS NOT A TEMPLATE (left as the server's English, on purpose): the territory store's own diagnostics (a file that could not be read or saved:
    // they carry a path and a parser's message, and Net/TerritoryStore.cs words them), the tree check Inheritance.Validate (it describes a hand-edited
    // file), an exception's message, and the short ground description "40 m circle" that rides inside a few sentences as a word. Each of these arrives as
    // a WORD of a template or as a plain sentence, and shows in English.
    //
    // WHY THIS FILE HOLDS THE TABLE. WireText is pure (no Unity, no Valheim), so the off-game harness compiles it, and so do the two Core files that
    // refuse edits. The rows live in a block of the partial class TSLocalization so that the one tool that reads every table (tools/check_translations.py)
    // and the one place that gathers them (Core/TSLocalization.cs) see them like any other; in the harness that partial class is just this table.
    internal static partial class TSLocalization
    {
        /// <summary>
        /// The server's English answers, one row each: <c>("ts_wire_key", "English with $1 and $2 where the words go")</c>. A word that appears twice in a
        /// sentence is written with the same $n twice. The English of a row is what the server sends, byte for byte, so it is never reworded; a translation
        /// may order the words as its language needs. (Write each row as one literal, or several joined with +: the checker reads them from the source.)
        /// </summary>
        internal static readonly (string key, string english)[] WireRows =
        {
            // every request
            ("ts_wire_not_admin", "Only server admins can change territories."),
            ("ts_wire_unknown_request", "Unknown request $1 - is the server running an older TerroritySmellatory?"),
            ("ts_wire_server_error", "The server hit an error: $1"),
            ("ts_wire_no_record", "The request carried no territory."),
            ("ts_wire_no_territory", "There is no territory #$1."),
            ("ts_wire_max_territories", "This world already has the maximum of $1 territories."),
            ("ts_wire_max_parts_this", "A territory may have at most $1 parts (server setting MaxParts); this one has $2."),
            ("ts_wire_refreshed", "Territory list refreshed."),
            ("ts_wire_reloaded", "Reloaded $1 territories from disk."),
            ("ts_wire_changed_meanwhile", "'$1' (#$2) changed while this was on its way - look at its parts again and pick again."),

            // create, save, move, delete
            ("ts_wire_created", "Created #$1 '$2' ($3)."),
            ("ts_wire_created_inside", "Created #$1 '$2' ($3), inside #$4 '$5'."),
            ("ts_wire_saved", "Saved #$1 '$2'."),
            ("ts_wire_bad_size", "The new position or size was not a number."),
            ("ts_wire_bad_position_size", "The territory's position or size was not a number."),
            ("ts_wire_moved", "Moved #$1 '$2' ($3)."),
            ("ts_wire_moved_part", "Moved part $1 of #$2 '$3' ($4)."),
            ("ts_wire_not_validate", "The territory did not validate."),
            ("ts_wire_not_validate_inside", "'$1' (inside it) did not validate."),
            ("ts_wire_deleted", "Deleted #$1 '$2'."),
            ("ts_wire_deleted_sub_in", "Deleted #$1 '$2'. Its sub-territory keeps the rules it had and now sits inside #$3."),
            ("ts_wire_deleted_sub_top", "Deleted #$1 '$2'. Its sub-territory keeps the rules it had and now sits at the top level."),
            ("ts_wire_deleted_subs_in", "Deleted #$1 '$2'. Its $3 sub-territories keep the rules they had and now sit inside #$4."),
            ("ts_wire_deleted_subs_top", "Deleted #$1 '$2'. Its $3 sub-territories keep the rules they had and now sit at the top level."),
            ("ts_wire_deleted_tree_one", "Deleted #$1 '$2' and the 1 territory inside it."),
            ("ts_wire_deleted_tree_many", "Deleted #$1 '$2' and the $3 territories inside it."),

            // the world's own PvP rule
            ("ts_wire_pvp_unknown", "$1 is not a PvP rule this server knows - is it running an older TerroritySmellatory?"),
            ("ts_wire_pvp_nochange_on", "No change: PvP is forced on everywhere, except in territories that force it off."),
            ("ts_wire_pvp_nochange_off", "No change: PvP is forced off everywhere, except in territories that force it on."),
            ("ts_wire_pvp_nochange_choose", "No change: players choose their own PvP, except in territories that force it."),
            ("ts_wire_pvp_saved_on", "World rule saved: PvP is forced on everywhere, except in territories that force it off."),
            ("ts_wire_pvp_saved_off", "World rule saved: PvP is forced off everywhere, except in territories that force it on."),
            ("ts_wire_pvp_saved_choose", "World rule saved: players choose their own PvP, except in territories that force it."),

            // parts: combine, add, remove, split
            ("ts_wire_parts_off", "Territories of several parts are turned off on this server (MaxParts is 1)."),
            ("ts_wire_combine_two", "Combining needs two territories."),
            ("ts_wire_combine_self", "'$1' cannot be combined with itself."),
            ("ts_wire_combine_inside", "'$1' is inside '$2', so they cannot be combined - take it out of '$2' first (Inside, on the Rules tab)."),
            ("ts_wire_combine_parts", "Together they would be $1 parts; a territory may have at most $2 (server setting MaxParts)."),
            ("ts_wire_combine_members", "Together they would have $1 members; a territory holds at most $2."),
            ("ts_wire_combine_nesting", "That would break the nesting: $1."),
            ("ts_wire_combined_invalid", "The combined territory did not validate."),
            ("ts_wire_not_validate_inside_of", "'$1' (inside '$2') did not validate."),
            ("ts_wire_combined_none", "Combined '$1' (#$2) into '$3' (#$4): $5 parts, no new members."),
            ("ts_wire_combined_one", "Combined '$1' (#$2) into '$3' (#$4): $5 parts, 1 new member."),
            ("ts_wire_combined_many", "Combined '$1' (#$2) into '$3' (#$4): $5 parts, $6 new members."),
            ("ts_wire_part_no_record", "The request carried no part."),
            ("ts_wire_part_bad_size", "The new part's position or size was not a number."),
            ("ts_wire_part_max", "'$1' already has $2 parts; a territory may have at most $3 (server setting MaxParts)."),
            ("ts_wire_part_added", "Added part $1 to #$2 '$3' ($4)."),
            ("ts_wire_part_removed_one", "Removed part $1 of #$2 '$3'; 1 part left."),
            ("ts_wire_part_removed_many", "Removed part $1 of #$2 '$3'; $4 parts left."),
            ("ts_wire_part_only_one_delete", "'$1' has only the one part - delete the territory instead."),
            ("ts_wire_part_only_one_split", "'$1' has only the one part - there is nothing to split off."),
            ("ts_wire_part_none", "'$1' has no part $2 (it has $3)."),
            ("ts_wire_part_split", "Split part $1 off #$2 '$3' as #$4 '$5'."),

            // where a territory may sit
            ("ts_wire_parent_missing", "There is no territory #$1 to put it inside."),
            ("ts_wire_parent_self", "'$1' (#$2) cannot be inside itself."),
            ("ts_wire_parent_outpost", "'$1' (#$2) is a capturable outpost, and nothing can be inside an outpost. Put it in the territory around the outpost, or at the top level."),
            ("ts_wire_parent_own_sub", "'$1' (#$2) is inside '$3' (#$4); a territory cannot be put inside one of its own sub-territories."),
            ("ts_wire_parent_deep", "That would put '$1' (#$2) $3 levels down; at most $4 are allowed."),
            ("ts_wire_parent_deep_it", "That would put it $1 levels down; at most $2 are allowed."),

            // outposts (0.7.0)
            ("ts_wire_outpost_ground", "An outpost cannot be combined or split."),
            ("ts_wire_outpost_has_child", "'$1' has '$2' inside it, so it cannot be an outpost. Take them out of it first (Inside, on the Rules tab), or delete them."),
            ("ts_wire_outpost_has_children", "'$1' has $2 territories inside it, so it cannot be an outpost. Take them out of it first (Inside, on the Rules tab), or delete them."),
            ("ts_wire_point_outside", "The capture point is outside '$1'. Stand inside the outpost to place it, or put it back in the middle."),
            ("ts_wire_not_outpost_point", "'$1' (#$2) is not an outpost: only a territory with the Capturable rule has a capture point."),
            ("ts_wire_not_outpost_holder", "'$1' (#$2) is not an outpost: only a territory with the Capturable rule has a holder."),
            ("ts_wire_no_position", "The request carried no position."),
            ("ts_wire_bad_position", "The position was not a number."),
            ("ts_wire_spot_outside", "That spot is outside '$1'. Stand inside the outpost's ground to place its capture point."),
            ("ts_wire_point_already_middle", "No change: the capture point of #$1 '$2' is already in the middle."),
            ("ts_wire_point_set", "The capture point of #$1 '$2' is now at ($3, $4). Its standard follows within a few seconds."),
            ("ts_wire_point_middle", "The capture point of #$1 '$2' is now at the middle of its first part. Its standard follows within a few seconds."),
            ("ts_wire_holder_already_none", "No change: nobody holds #$1 '$2'."),
            ("ts_wire_holder_both", "Name a guild or a player to hold it, not both."),
            ("ts_wire_holder_no_guilds", "Guilds is not installed on this server (or it is not a version this mod can read), so no guild can hold an outpost here. Name a player instead."),
            ("ts_wire_holder_no_guild", "There is no guild called '$1'."),
            ("ts_wire_holder_ambiguous", "More than one player online starts with '$1': $2. Type the whole name."),
            ("ts_wire_holder_offline", "'$1' is not online. A player must be in the world for the server to know who they are."),
            ("ts_wire_holder_cleared", "Cleared the holder of territory #$1 '$2' (now neutral)."),
            ("ts_wire_holder_made", "Made $1 the holder of territory #$2 '$3'."),

            // hidden outposts (0.7.2, Rules/ScatteredCamps.cs)
            ("ts_wire_scatter_done", "$1 of $2 outposts are hidden within $3 m. Each is raised when a player first comes near it."),
            ("ts_wire_scatter_status", "Hidden outposts: $1 still hidden, $2 raised."),
            ("ts_wire_scatter_cleared", "Hidden outposts cleared: $1 still hidden and $2 raised. $3 were left standing, because somebody holds them or their supply cache is not empty."),
            ("ts_wire_scatter_busy", "Outposts are still being hidden. Wait for that to finish."),
            ("ts_wire_scatter_not_ready", "The world is not ready, or its list of hidden outposts could not be read (the server's log says why)."),
            ("ts_wire_scatter_no_kit", "The war-camp kit (GuildyMcWarface) is not installed on this server, so there is nothing to build an outpost from."),
            ("ts_wire_scatter_not_saved", "The list of hidden outposts could not be saved: $1"),

            // the guards' answers to a call (Rules/Guards.cs, the server's half)
            ("ts_wire_guard_none", "No guard answers."),
            ("ts_wire_guard_breath", "The guards are still catching their breath."),
            ("ts_wire_guard_no_watch", "No guards watch this place."),
            ("ts_wire_guard_no_threat", "The guards see no threat."),
            ("ts_wire_guard_answers", "A guard answers your call."),
            ("ts_wire_guard_come", "The guards come."),
        };
    }

    /// <summary>
    /// Builds the server's English sentences from the templates above, and takes them apart again. Pure: the harness compiles it as it is.
    /// </summary>
    internal static class WireText
    {
        private static Dictionary<string, string> _byKey;
        private static Matcher _default;

        /// <summary>The template for a key ("" when there is none). Built on first use: the rows are in a partial class, and static initialisers of a partial class run in no defined order.</summary>
        internal static string Template(string key)
        {
            if (_byKey == null)
            {
                var map = new Dictionary<string, string>();
                foreach ((string k, string english) in TSLocalization.WireRows) map[k] = english;
                _byKey = map;
            }
            return key != null && _byKey.TryGetValue(key, out string text) ? text : "";
        }

        /// <summary>
        /// The English sentence for <paramref name="key"/> with its words in. A word is shown as text (numbers in the invariant culture, nothing else
        /// about it altered); a <c>$</c> inside a word is never read as a slot. A key nobody wrote comes back as the KEY, so a typo is seen at once and
        /// the harness's cross-check of every call site fails.
        /// </summary>
        internal static string Say(string key, params object[] words)
        {
            string template = Template(key);
            return template.Length == 0 ? (key ?? "") : Fill(template, words);
        }

        /// <summary>Single pass: a slot is a <c>$</c> and the whole number after it ("$10" is the tenth word); text put in is never read again. A slot with no word is left as it is.</summary>
        internal static string Fill(string template, object[] words)
        {
            if (template.IndexOf('$') < 0) return template;
            var sb = new StringBuilder(template.Length + 24);
            for (int i = 0; i < template.Length; i++)
            {
                char c = template[i];
                if (c == '$' && i + 1 < template.Length && template[i + 1] >= '0' && template[i + 1] <= '9')
                {
                    int end = i + 1, n = 0;
                    while (end < template.Length && template[end] >= '0' && template[end] <= '9' && n < 1000) n = n * 10 + (template[end++] - '0');
                    if (words != null && n >= 1 && n <= words.Length)
                    {
                        sb.Append(Word(words[n - 1]));
                        i = end - 1;
                        continue;
                    }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static string Word(object w)
        {
            if (w == null) return "";
            if (w is string s) return s;
            if (w is IFormattable f) return f.ToString(null, CultureInfo.InvariantCulture);
            return w.ToString() ?? "";
        }

        /// <summary>The world's PvP rule in "No change: ..." form. The same three phrases as <c>WorldSettings.DescribePvP</c> (the harness checks they agree).</summary>
        internal static string PvPNoChange(PvPRule rule) =>
            Say(rule == PvPRule.ForcedOn ? "ts_wire_pvp_nochange_on" : rule == PvPRule.ForcedOff ? "ts_wire_pvp_nochange_off" : "ts_wire_pvp_nochange_choose");

        /// <summary>...and in "World rule saved: ..." form.</summary>
        internal static string PvPSaved(PvPRule rule) =>
            Say(rule == PvPRule.ForcedOn ? "ts_wire_pvp_saved_on" : rule == PvPRule.ForcedOff ? "ts_wire_pvp_saved_off" : "ts_wire_pvp_saved_choose");

        /// <summary>
        /// Finds the template an English sentence was built from. False for a sentence no template made. <paramref name="words"/> then holds every
        /// slot's word in order, "" for a slot a template does not use.
        /// </summary>
        internal static bool Match(string english, out string key, out string[] words) => Default.TryMatch(english, out key, out words);

        /// <summary>The matcher over the real table. Built once: the English the server sends does not depend on anyone's language.</summary>
        internal static Matcher Default => _default ?? (_default = new Matcher(TSLocalization.WireRows));

        /// <summary>
        /// Every template turned into an anchored pattern with one group per slot (a slot written twice is a back-reference to its first), tried
        /// MOST SPECIFIC FIRST - the template with the most fixed text, so "Deleted #1 'A' and the 3 territories inside it." is the long template's and
        /// never the short "Deleted #$1 '$2'." one's - and a sentence that built from one template matches that one.
        /// </summary>
        internal sealed class Matcher
        {
            private sealed class Entry
            {
                internal string Key;
                internal string Template;
                internal Regex Pattern;       // null for a template with no slot: compared whole
                internal int Slots;
                internal int Fixed;           // characters that are not slots: how specific the template is
                internal string Prefix, Suffix;
            }

            private readonly List<Entry> _entries = new List<Entry>();

            internal Matcher(IEnumerable<(string key, string english)> rows)
            {
                foreach ((string key, string english) in rows)
                {
                    if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(english)) continue;
                    _entries.Add(Compile(key, english));
                }
                _entries.Sort((a, b) =>
                {
                    int c = b.Fixed.CompareTo(a.Fixed);
                    if (c != 0) return c;
                    c = a.Slots.CompareTo(b.Slots);
                    return c != 0 ? c : string.CompareOrdinal(a.Key, b.Key);
                });
            }

            private static Entry Compile(string key, string template)
            {
                var pattern = new StringBuilder("^");
                var literal = new StringBuilder();
                var seen = new HashSet<int>();
                string prefix = null, suffix = "";
                int fixedChars = 0, slots = 0;

                void Flush()
                {
                    if (literal.Length == 0) return;
                    pattern.Append(Regex.Escape(literal.ToString()));
                    fixedChars += literal.Length;
                    suffix = literal.ToString();
                    literal.Clear();
                }

                for (int i = 0; i < template.Length; i++)
                {
                    char c = template[i];
                    if (c == '$' && i + 1 < template.Length && template[i + 1] >= '0' && template[i + 1] <= '9')
                    {
                        int end = i + 1, n = 0;
                        while (end < template.Length && template[end] >= '0' && template[end] <= '9' && n < 1000) n = n * 10 + (template[end++] - '0');
                        if (n >= 1)
                        {
                            if (prefix == null) prefix = literal.ToString();
                            Flush();
                            suffix = "";
                            // The first time a slot appears it takes whatever fits (lazily: the shortest that lets the rest of the sentence match, which
                            // is what makes a word that holds the template's own punctuation still come back whole when it is the last thing); later
                            // times it must be the same text again.
                            pattern.Append(seen.Add(n) ? "(?<w" + n + ">.*?)" : "\\k<w" + n + ">");
                            slots = Math.Max(slots, n);
                            i = end - 1;
                            continue;
                        }
                    }
                    literal.Append(c);
                }
                Flush();
                pattern.Append('$');

                return new Entry
                {
                    Key = key,
                    Template = template,
                    Slots = slots,
                    Fixed = fixedChars,
                    Prefix = prefix ?? template,
                    Suffix = suffix,
                    // Singleline: a word may be an exception's message with line breaks. The time limit is a guard, not a feature: nothing here nests.
                    Pattern = slots == 0 ? null : new Regex(pattern.ToString(), RegexOptions.CultureInvariant | RegexOptions.Singleline, TimeSpan.FromMilliseconds(250))
                };
            }

            internal bool TryMatch(string english, out string key, out string[] words)
            {
                key = null;
                words = null;
                if (string.IsNullOrEmpty(english)) return false;

                foreach (Entry e in _entries)
                {
                    if (e.Pattern == null)
                    {
                        if (!string.Equals(english, e.Template, StringComparison.Ordinal)) continue;
                        key = e.Key;
                        words = new string[0];
                        return true;
                    }

                    // Cheap refusals first: the sentence must start and end with the template's own fixed text and be long enough to hold all of it.
                    if (english.Length < e.Fixed || !english.StartsWith(e.Prefix, StringComparison.Ordinal) || !english.EndsWith(e.Suffix, StringComparison.Ordinal)) continue;

                    Match m;
                    try
                    {
                        m = e.Pattern.Match(english);
                    }
                    catch (RegexMatchTimeoutException)
                    {
                        continue;
                    }
                    if (!m.Success) continue;

                    words = new string[e.Slots];
                    for (int i = 1; i <= e.Slots; i++)
                    {
                        Group g = m.Groups["w" + i];
                        words[i - 1] = g.Success ? g.Value : "";
                    }
                    key = e.Key;
                    return true;
                }
                return false;
            }
        }
    }
}
