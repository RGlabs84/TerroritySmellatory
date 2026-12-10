using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace TerroritySmellatory.Tests
{
    // 0.7.0, 9L: the server's answers are English TEMPLATES (Net/WireText.cs). What these tests hold:
    //   * the English every template makes is byte for byte what the server sent before it was a template (the golden sentences below are the
    //     0.6.0 and 0.7.0 interpolations written out by hand - they are never generated from the table);
    //   * a sentence built by Say finds its own template again, with its words, however awkward (a full stop, a number, another template's
    //     words, regex punctuation, nothing at all), and the most specific template wins;
    //   * what the player's game cannot match is shown as sent;
    //   * every Say call in the mod names a template that exists and gives it as many words as it has slots, every template is used, and no reply
    //     of the server carries an English literal of its own (a conversion that was forgotten, or a sentence that drifted, fails here).
    internal static partial class Program
    {
        static partial void WireGroups()
        {
            Run("wire text: the table is whole - keys, slots, no stray $, no dash, none unused", WireTableIsWhole);
            Run("wire text: the English of every template is byte for byte what the server sent before", WireGoldenEnglish);
            Run("wire text: Say fills slots in one pass - a $ inside a word is never a slot, numbers are invariant, a missing word stays", WireSayRules);
            Run("wire text: every template round-trips with awkward words, and a sentence finds its own template", WireSentencesRoundTrip);
            Run("wire text: two templates that could both match resolve to the more specific, whatever the order", WireSpecificity);
            Run("wire text: a sentence no template made is not matched (shown as sent)", WireUnknownIsUnmatched);
            Run("wire text: the real refusals of Core/TerritoryEdits.cs and Core/Inheritance.cs say what they said, and match their templates", WireRealRefusals);
            Run("wire text: the world PvP replies agree with WorldSettings.DescribePvP", WirePvPAgrees);
            Run("wire text: every Say call names a template with that many words; every template is used; no reply keeps an English literal", WireCallSites);
        }

        // ─────────────────────────────────────────────────────────────

        private static IReadOnlyList<(string key, string english)> WireRows => TSLocalization.WireRows;

        private static string WireRoot([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here) ?? ".", ".."));

        private static void WireTableIsWhole()
        {
            var seen = new HashSet<string>();
            foreach ((string key, string english) in WireRows)
            {
                Check(seen.Add(key), $"{key} is in the table twice");
                Check(Regex.IsMatch(key, "^ts_wire_[a-z0-9_]+$"), $"{key} is not a ts_wire_ key of lower case letters, digits and underscores");
                Check(!string.IsNullOrWhiteSpace(english), $"{key} has no English");
                Check(Regex.Replace(english, "\\$\\d+", "").IndexOf('$') < 0, $"{key} has a $ that is not a slot");
                Check(!Regex.IsMatch(english, "\\[[A-Za-z0-9_]+\\]"), $"{key} holds a [word], which a missing-token check reads as a token");
                Check(english.IndexOf('—') < 0 && english.IndexOf('–') < 0, $"{key} holds an em or en dash");
                Check(english == english.Trim(), $"{key} starts or ends with a space");

                var slots = new HashSet<int>(Regex.Matches(english, "\\$(\\d+)").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)));
                Check(slots.Count == 0 || slots.SetEquals(Enumerable.Range(1, slots.Max())), $"{key}: the slots are not 1..n with none missing ({string.Join(",", slots.OrderBy(n => n))})");
            }
            Check(WireRows.Count >= 80, $"the table was read ({WireRows.Count} templates)");
            Check(!WireRows.Any(r => r.english == "$1"), "no template is a bare slot (it would match every sentence)");
        }

        // ─────────────────────────────────────────────────────────────
        // GOLDEN ENGLISH: what the server said, written out as it was
        // ─────────────────────────────────────────────────────────────

        private static void WireGoldenEnglish()
        {
            var golden = new (string key, object[] words, string english)[]
            {
                ("ts_wire_not_admin", new object[0], "Only server admins can change territories."),
                ("ts_wire_unknown_request", new object[] { 99 }, "Unknown request 99 - is the server running an older TerroritySmellatory?"),
                ("ts_wire_server_error", new object[] { "boom" }, "The server hit an error: boom"),
                ("ts_wire_no_record", new object[0], "The request carried no territory."),
                ("ts_wire_no_territory", new object[] { 12 }, "There is no territory #12."),
                ("ts_wire_max_territories", new object[] { 500 }, "This world already has the maximum of 500 territories."),
                ("ts_wire_max_parts_this", new object[] { 4, 6 }, "A territory may have at most 4 parts (server setting MaxParts); this one has 6."),
                ("ts_wire_refreshed", new object[0], "Territory list refreshed."),
                ("ts_wire_reloaded", new object[] { 1 }, "Reloaded 1 territories from disk."),
                ("ts_wire_changed_meanwhile", new object[] { "Fort", 3 }, "'Fort' (#3) changed while this was on its way - look at its parts again and pick again."),

                ("ts_wire_created", new object[] { 3, "Fort", "40 m circle" }, "Created #3 'Fort' (40 m circle)."),
                ("ts_wire_created_inside", new object[] { 3, "Fort", "40 m circle", 7, "Home" }, "Created #3 'Fort' (40 m circle), inside #7 'Home'."),
                ("ts_wire_saved", new object[] { 3, "Fort" }, "Saved #3 'Fort'."),
                ("ts_wire_bad_size", new object[0], "The new position or size was not a number."),
                ("ts_wire_bad_position_size", new object[0], "The territory's position or size was not a number."),
                ("ts_wire_moved", new object[] { 3, "Fort", "20 x 60 m" }, "Moved #3 'Fort' (20 x 60 m)."),
                ("ts_wire_moved_part", new object[] { 2, 3, "Fort", "30 m square" }, "Moved part 2 of #3 'Fort' (30 m square)."),
                ("ts_wire_not_validate", new object[0], "The territory did not validate."),
                ("ts_wire_not_validate_inside", new object[] { "Camp" }, "'Camp' (inside it) did not validate."),
                ("ts_wire_deleted", new object[] { 3, "Fort" }, "Deleted #3 'Fort'."),
                ("ts_wire_deleted_sub_in", new object[] { 3, "Fort", 7 }, "Deleted #3 'Fort'. Its sub-territory keeps the rules it had and now sits inside #7."),
                ("ts_wire_deleted_sub_top", new object[] { 3, "Fort" }, "Deleted #3 'Fort'. Its sub-territory keeps the rules it had and now sits at the top level."),
                ("ts_wire_deleted_subs_in", new object[] { 3, "Fort", 4, 7 }, "Deleted #3 'Fort'. Its 4 sub-territories keep the rules they had and now sit inside #7."),
                ("ts_wire_deleted_subs_top", new object[] { 3, "Fort", 4 }, "Deleted #3 'Fort'. Its 4 sub-territories keep the rules they had and now sit at the top level."),
                ("ts_wire_deleted_tree_one", new object[] { 3, "Fort" }, "Deleted #3 'Fort' and the 1 territory inside it."),
                ("ts_wire_deleted_tree_many", new object[] { 3, "Fort", 5 }, "Deleted #3 'Fort' and the 5 territories inside it."),

                ("ts_wire_pvp_unknown", new object[] { 9 }, "9 is not a PvP rule this server knows - is it running an older TerroritySmellatory?"),
                ("ts_wire_pvp_nochange_on", new object[0], "No change: PvP is forced on everywhere, except in territories that force it off."),
                ("ts_wire_pvp_nochange_off", new object[0], "No change: PvP is forced off everywhere, except in territories that force it on."),
                ("ts_wire_pvp_nochange_choose", new object[0], "No change: players choose their own PvP, except in territories that force it."),
                ("ts_wire_pvp_saved_on", new object[0], "World rule saved: PvP is forced on everywhere, except in territories that force it off."),
                ("ts_wire_pvp_saved_off", new object[0], "World rule saved: PvP is forced off everywhere, except in territories that force it on."),
                ("ts_wire_pvp_saved_choose", new object[0], "World rule saved: players choose their own PvP, except in territories that force it."),

                ("ts_wire_parts_off", new object[0], "Territories of several parts are turned off on this server (MaxParts is 1)."),
                ("ts_wire_combine_two", new object[0], "Combining needs two territories."),
                ("ts_wire_combine_self", new object[] { "Fort" }, "'Fort' cannot be combined with itself."),
                ("ts_wire_combine_inside", new object[] { "Camp", "Fort" }, "'Camp' is inside 'Fort', so they cannot be combined - take it out of 'Fort' first (Inside, on the Rules tab)."),
                ("ts_wire_combine_parts", new object[] { 5, 4 }, "Together they would be 5 parts; a territory may have at most 4 (server setting MaxParts)."),
                ("ts_wire_combine_members", new object[] { 130, 128 }, "Together they would have 130 members; a territory holds at most 128."),
                ("ts_wire_combine_nesting", new object[] { "'A' (#1) is inside itself" }, "That would break the nesting: 'A' (#1) is inside itself."),
                ("ts_wire_combined_invalid", new object[0], "The combined territory did not validate."),
                ("ts_wire_not_validate_inside_of", new object[] { "Camp", "Fort" }, "'Camp' (inside 'Fort') did not validate."),
                ("ts_wire_combined_none", new object[] { "Camp", 4, "Fort", 3, 2 }, "Combined 'Camp' (#4) into 'Fort' (#3): 2 parts, no new members."),
                ("ts_wire_combined_one", new object[] { "Camp", 4, "Fort", 3, 2 }, "Combined 'Camp' (#4) into 'Fort' (#3): 2 parts, 1 new member."),
                ("ts_wire_combined_many", new object[] { "Camp", 4, "Fort", 3, 2, 6 }, "Combined 'Camp' (#4) into 'Fort' (#3): 2 parts, 6 new members."),
                ("ts_wire_part_no_record", new object[0], "The request carried no part."),
                ("ts_wire_part_bad_size", new object[0], "The new part's position or size was not a number."),
                ("ts_wire_part_max", new object[] { "Fort", 4, 4 }, "'Fort' already has 4 parts; a territory may have at most 4 (server setting MaxParts)."),
                ("ts_wire_part_added", new object[] { 3, 7, "Fort", "20 m circle" }, "Added part 3 to #7 'Fort' (20 m circle)."),
                ("ts_wire_part_removed_one", new object[] { 2, 7, "Fort" }, "Removed part 2 of #7 'Fort'; 1 part left."),
                ("ts_wire_part_removed_many", new object[] { 2, 7, "Fort", 3 }, "Removed part 2 of #7 'Fort'; 3 parts left."),
                ("ts_wire_part_only_one_delete", new object[] { "Fort" }, "'Fort' has only the one part - delete the territory instead."),
                ("ts_wire_part_only_one_split", new object[] { "Fort" }, "'Fort' has only the one part - there is nothing to split off."),
                ("ts_wire_part_none", new object[] { "Fort", 6, 1 }, "'Fort' has no part 6 (it has 1)."),
                ("ts_wire_part_split", new object[] { 2, 7, "Fort", 8, "Fort (split)" }, "Split part 2 off #7 'Fort' as #8 'Fort (split)'."),

                ("ts_wire_parent_missing", new object[] { 9 }, "There is no territory #9 to put it inside."),
                ("ts_wire_parent_self", new object[] { "Fort", 3 }, "'Fort' (#3) cannot be inside itself."),
                ("ts_wire_parent_outpost", new object[] { "Fort", 3 }, "'Fort' (#3) is a capturable outpost, and nothing can be inside an outpost. Put it in the territory around the outpost, or at the top level."),
                ("ts_wire_parent_own_sub", new object[] { "Camp", 4, "Fort", 3 }, "'Camp' (#4) is inside 'Fort' (#3); a territory cannot be put inside one of its own sub-territories."),
                ("ts_wire_parent_deep", new object[] { "Fort", 3, 9, 8 }, "That would put 'Fort' (#3) 9 levels down; at most 8 are allowed."),
                ("ts_wire_parent_deep_it", new object[] { 9, 8 }, "That would put it 9 levels down; at most 8 are allowed."),

                ("ts_wire_outpost_ground", new object[0], "An outpost cannot be combined or split."),
                ("ts_wire_outpost_has_child", new object[] { "Fort", "Camp" }, "'Fort' has 'Camp' inside it, so it cannot be an outpost. Take them out of it first (Inside, on the Rules tab), or delete them."),
                ("ts_wire_outpost_has_children", new object[] { "Fort", 3 }, "'Fort' has 3 territories inside it, so it cannot be an outpost. Take them out of it first (Inside, on the Rules tab), or delete them."),
                ("ts_wire_point_outside", new object[] { "Fort" }, "The capture point is outside 'Fort'. Stand inside the outpost to place it, or put it back in the middle."),
                ("ts_wire_not_outpost_point", new object[] { "Plot", 2 }, "'Plot' (#2) is not an outpost: only a territory with the Capturable rule has a capture point."),
                ("ts_wire_not_outpost_holder", new object[] { "Plot", 2 }, "'Plot' (#2) is not an outpost: only a territory with the Capturable rule has a holder."),
                ("ts_wire_no_position", new object[0], "The request carried no position."),
                ("ts_wire_bad_position", new object[0], "The position was not a number."),
                ("ts_wire_spot_outside", new object[] { "Fort" }, "That spot is outside 'Fort'. Stand inside the outpost's ground to place its capture point."),
                ("ts_wire_point_already_middle", new object[] { 3, "Fort" }, "No change: the capture point of #3 'Fort' is already in the middle."),
                ("ts_wire_point_set", new object[] { 3, "Fort", "812.5", "-40" }, "The capture point of #3 'Fort' is now at (812.5, -40). Its standard follows within a few seconds."),
                ("ts_wire_point_middle", new object[] { 3, "Fort" }, "The capture point of #3 'Fort' is now at the middle of its first part. Its standard follows within a few seconds."),
                ("ts_wire_holder_already_none", new object[] { 3, "Fort" }, "No change: nobody holds #3 'Fort'."),
                ("ts_wire_holder_both", new object[0], "Name a guild or a player to hold it, not both."),
                ("ts_wire_holder_no_guilds", new object[0], "Guilds is not installed on this server (or it is not a version this mod can read), so no guild can hold an outpost here. Name a player instead."),
                ("ts_wire_holder_no_guild", new object[] { "Ravens" }, "There is no guild called 'Ravens'."),
                ("ts_wire_holder_ambiguous", new object[] { "Bj", "Bjorn, Bjarni" }, "More than one player online starts with 'Bj': Bjorn, Bjarni. Type the whole name."),
                ("ts_wire_holder_offline", new object[] { "Bjorn" }, "'Bjorn' is not online. A player must be in the world for the server to know who they are."),
                ("ts_wire_holder_cleared", new object[] { 3, "Fort" }, "Cleared the holder of territory #3 'Fort' (now neutral)."),
                ("ts_wire_holder_made", new object[] { "Ravens", 3, "Fort" }, "Made Ravens the holder of territory #3 'Fort'."),
                ("ts_wire_scatter_done", new object[] { 24, 25, 23549 }, "24 of 25 outposts are hidden within 23549 m. Each is raised when a player first comes near it."),
                ("ts_wire_scatter_status", new object[] { 22, 3 }, "Hidden outposts: 22 still hidden, 3 raised."),
                ("ts_wire_scatter_cleared", new object[] { 22, 1, 2 }, "Hidden outposts cleared: 22 still hidden and 1 raised. 2 were left standing, because somebody holds them or their supply cache is not empty."),
                ("ts_wire_scatter_busy", new object[] {  }, "Outposts are still being hidden. Wait for that to finish."),
                ("ts_wire_scatter_not_ready", new object[] {  }, "The world is not ready, or its list of hidden outposts could not be read (the server's log says why)."),
                ("ts_wire_scatter_no_kit", new object[] {  }, "The war-camp kit (GuildyMcWarface) is not installed on this server, so there is nothing to build an outpost from."),
                ("ts_wire_scatter_not_saved", new object[] { "disk full" }, "The list of hidden outposts could not be saved: disk full"),

                ("ts_wire_guard_none", new object[0], "No guard answers."),
                ("ts_wire_guard_breath", new object[0], "The guards are still catching their breath."),
                ("ts_wire_guard_no_watch", new object[0], "No guards watch this place."),
                ("ts_wire_guard_no_threat", new object[0], "The guards see no threat."),
                ("ts_wire_guard_answers", new object[0], "A guard answers your call."),
                ("ts_wire_guard_come", new object[0], "The guards come."),
            };

            var covered = new HashSet<string>();
            foreach ((string key, object[] words, string english) in golden)
            {
                Check(covered.Add(key), $"{key} has two golden sentences");
                Check(WireText.Say(key, words) == english, $"{key} says \"{WireText.Say(key, words)}\", the server said \"{english}\"");
            }
            foreach ((string key, string _) in WireRows)
                Check(covered.Contains(key), $"{key} has no golden sentence: write the English the server sends, by hand");
            foreach (string key in covered)
                Check(WireRows.Any(r => r.key == key), $"golden sentence for {key}, which is not in the table");
        }

        // ─────────────────────────────────────────────────────────────

        private static void WireSayRules()
        {
            Check(WireText.Say("ts_wire_saved", 3, "$1") == "Saved #3 '$1'.", "a $1 inside a word stays a word");
            Check(WireText.Say("ts_wire_saved", "$2", "x") == "Saved #$2 'x'.", "a word that looks like a slot is not filled again");
            Check(WireText.Say("ts_wire_saved", 3) == "Saved #3 '$2'.", "a slot with no word is left as it is");
            Check(WireText.Say("ts_wire_saved", 3, null) == "Saved #3 ''.", "a null word is empty");
            Check(WireText.Say("ts_wire_saved") == "Saved #$1 '$2'.", "no words at all leaves every slot");
            Check(WireText.Say("ts_wire_not_a_key") == "ts_wire_not_a_key", "an unknown key says itself, so a typo is seen");
            Check(WireText.Say(null) == "", "a null key says nothing");
            Check(WireText.Say("ts_wire_combine_inside", "A", "B") == "'A' is inside 'B', so they cannot be combined - take it out of 'B' first (Inside, on the Rules tab).", "a word used twice is put in twice");

            CultureInfo was = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Check(WireText.Say("ts_wire_saved", 1234567, 1.5) == "Saved #1234567 '1.5'.", "numbers are in the invariant culture, as the sentences always were");
            }
            finally
            {
                CultureInfo.CurrentCulture = was;
            }

            string ten = string.Join(" ", Enumerable.Range(1, 10).Select(n => "$" + n));
            var t10 = new WireText.Matcher(new[] { ("ts_wire_ten", ten) });
            string said = WireText.Fill(ten, Enumerable.Range(1, 10).Select(n => (object)("w" + n)).ToArray());
            Check(said == "w1 w2 w3 w4 w5 w6 w7 w8 w9 w10", $"$10 is the tenth word, never the first followed by a 0 ({said})");
            Check(t10.TryMatch(said, out string k10, out string[] w10) && k10 == "ts_wire_ten" && w10.Length == 10 && w10[9] == "w10", "ten slots round-trip");
        }

        // ─────────────────────────────────────────────────────────────

        // Words that a territory's name, a player's name, a count, or a server message could be. None holds a template's own separator (a space and an
        // apostrophe, "' (#", "', ", "': ", ", ") - a name that holds those cannot be told from the sentence's own punctuation, and no text-matching can.
        // That is the one limit of English on the wire: such a name is shown in the right language but may lose a word to the wrong slot.
        private static readonly string[] AwkwardWords =
        {
            "Fort", "A. B", "42", "", "Bjorn's Keep", "Only server admins can change territories.", "There is no territory #7.",
            "a.b*c+d?e(f)[g]{h}^i$j|k\\l", "$1", "$2 and $10", "Ørn Camp \u2603", "two  spaces", "tab\there", "line one\nline two",
            new string('x', 300), "Reloaded 3 territories from disk.", "-3", "0.5", "(x z)"
        };

        private static void WireSentencesRoundTrip()
        {
            foreach ((string key, string english) in WireRows)
            {
                int slots = Regex.Matches(english, "\\$(\\d+)").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).DefaultIfEmpty(0).Max();

                if (slots == 0)
                {
                    Check(WireText.Match(english, out string k0, out string[] w0) && k0 == key && w0.Length == 0, $"{key}: the sentence finds its template");
                    continue;
                }

                var variants = new List<object[]>();
                foreach (string w in AwkwardWords) variants.Add(Enumerable.Repeat((object)w, slots).ToArray());                       // one awkward word everywhere
                for (int shift = 0; shift < AwkwardWords.Length; shift++)                                                              // a different one in each slot
                    variants.Add(Enumerable.Range(0, slots).Select(i => (object)AwkwardWords[(i + shift) % AwkwardWords.Length]).ToArray());
                variants.Add(Enumerable.Range(1, slots).Select(n => (object)(n * 7 + 3)).ToArray());                                    // plain numbers

                foreach (object[] words in variants)
                {
                    string said = WireText.Say(key, words);
                    bool found = WireText.Match(said, out string got, out string[] back);
                    string shown = string.Join(" | ", words.Select(w => w?.ToString() ?? "").Select(w => w.Length > 20 ? w.Substring(0, 20) + "..." : w));
                    if (!Check2(found && got == key, $"{key}: \"{Cut(said)}\" finds {(found ? got : "nothing")} (words: {shown})")) continue;
                    Check(back.Length == slots && Enumerable.Range(0, slots).All(i => back[i] == (words[i]?.ToString() ?? "")), $"{key}: the words come back as they went in ({shown})");
                }
            }
        }

        private static string Cut(string s) => s.Length > 90 ? s.Substring(0, 90) + "..." : s;

        private static bool Check2(bool ok, string what)
        {
            Check(ok, what);
            return ok;
        }

        // ─────────────────────────────────────────────────────────────

        private static void WireSpecificity()
        {
            var rows = new[] { ("short", "Saved $1."), ("long", "Saved #$1 '$2'."), ("mid", "Saved #$1.") };
            foreach (bool reversed in new[] { false, true })
            {
                IEnumerable<(string key, string english)> ordered = reversed ? Enumerable.Reverse(rows) : (IEnumerable<(string key, string english)>)rows;
                var m = new WireText.Matcher(ordered);
                Check(m.TryMatch("Saved #1 'x'.", out string k1, out string[] w1) && k1 == "long" && w1[0] == "1" && w1[1] == "x", $"the template with more fixed text wins (reversed {reversed}): {k1}");
                Check(m.TryMatch("Saved #1.", out string k2, out string[] w2) && k2 == "mid" && w2[0] == "1", $"...and the middle one for its own sentence: {k2}");
                Check(m.TryMatch("Saved it.", out string k3, out string[] w3) && k3 == "short" && w3[0] == "it", $"...and the short one when nothing longer fits: {k3}");
            }

            // The real table's own near-twins.
            Check(WireText.Match("Deleted #4 'Camp'.", out string d1, out _) && d1 == "ts_wire_deleted", "deleted: the plain sentence");
            Check(WireText.Match("Deleted #4 'Camp' and the 3 territories inside it.", out string d2, out string[] dw) && d2 == "ts_wire_deleted_tree_many" && dw[2] == "3", "deleted: the tree's sentence is the long template's");
            Check(WireText.Match("Combined 'A' (#1) into 'B' (#2): 2 parts, no new members.", out string c1, out _) && c1 == "ts_wire_combined_none", "combined: no new members is its own template, not the many one with the word 'no'");
            Check(WireText.Match("Combined 'A' (#1) into 'B' (#2): 2 parts, 1 new member.", out string c2, out _) && c2 == "ts_wire_combined_one", "combined: one new member");
            Check(WireText.Match("Combined 'A' (#1) into 'B' (#2): 2 parts, 5 new members.", out string c3, out string[] cw) && c3 == "ts_wire_combined_many" && cw[5] == "5", "combined: five new members");
            Check(WireText.Match("'A' (inside 'B') did not validate.", out string v1, out _) && v1 == "ts_wire_not_validate_inside_of", "'inside B' is the long template's");
            Check(WireText.Match("'A' (inside it) did not validate.", out string v2, out _) && v2 == "ts_wire_not_validate_inside", "'inside it' is the short one's");
            Check(WireText.Match("There is no territory #5 to put it inside.", out string p1, out _) && p1 == "ts_wire_parent_missing", "no territory to put it inside is not 'no territory'");
        }

        private static void WireUnknownIsUnmatched()
        {
            string[] strangers =
            {
                null, "", "Something else entirely.", "Saving C:\\worlds\\Dedi.json failed: Access to the path is denied.",
                "Deleted #4 'Camp'", "deleted #4 'Camp'.", " Deleted #4 'Camp'.", "Deleted #4 'Camp'. ", "Territory list refreshed", "Territory list refreshed.!",
                "The territory file could not be read (line 4, position 9).", "'A' is inside itself", "There is no territory",
            };
            foreach (string s in strangers)
                Check(!WireText.Match(s, out string key, out string[] words) && key == null && words == null, $"\"{s}\" is shown as sent{(key != null ? " (it matched " + key + ")" : "")}");
        }

        // ─────────────────────────────────────────────────────────────
        // THE REAL REFUSALS
        // ─────────────────────────────────────────────────────────────

        private static Territory WireT(int id, string name, int parent = 0, bool outpost = false) => new Territory
        {
            Id = id, Name = name, Kind = TerritoryShapeKind.Circle, X = id * 100f, Z = 0f, HalfX = 20f, HalfZ = 20f, ParentId = parent,
            Flags = outpost ? TerritoryFlags.Capturable | TerritoryFlags.BuildProtect : Territory.DefaultFlags
        };

        private static void WireSays(string said, string expectedKey, string expectedEnglish, string what)
        {
            Check(said == expectedEnglish, $"{what}: said \"{said}\", expected \"{expectedEnglish}\"");
            Check(WireText.Match(said, out string key, out _) && key == expectedKey, $"{what}: \"{Cut(said)}\" finds {key ?? "nothing"}, expected {expectedKey}");
        }

        private static void WireRealRefusals()
        {
            const string awkward = "Bjorn's Keep.";
            Territory a = WireT(1, awkward), b = WireT(2, "Camp: two");
            var stored = new List<Territory> { a, b };

            Territory kid = WireT(2, "Camp: two", parent: 1);
            const string insideSaid = "'Camp: two' is inside 'Bjorn's Keep.', so they cannot be combined - take it out of 'Bjorn's Keep.' first (Inside, on the Rules tab).";
            WireSays(TerritoryEdits.CombineRefusal(new List<Territory> { a, kid }, kid, a), "ts_wire_combine_inside", insideSaid, "combine: into is inside from");
            WireSays(TerritoryEdits.CombineRefusal(new List<Territory> { a, kid }, a, kid), "ts_wire_combine_inside", insideSaid, "combine: from is inside into");
            WireSays(TerritoryEdits.CombineRefusal(stored, WireT(1, "Fort", outpost: true), b), "ts_wire_outpost_ground", "An outpost cannot be combined or split.", "combine: an outpost");

            WireSays(TerritoryEdits.Combine(null, b, 4, out _), "ts_wire_combine_two", "Combining needs two territories.", "combine: nothing");
            WireSays(TerritoryEdits.Combine(a, a, 4, out _), "ts_wire_combine_self", "'Bjorn's Keep.' cannot be combined with itself.", "combine: itself");
            WireSays(TerritoryEdits.Combine(WireT(1, "A"), WireT(2, "B"), 1, out _), "ts_wire_combine_parts", "Together they would be 2 parts; a territory may have at most 1 (server setting MaxParts).", "combine: too many parts");

            Territory full = WireT(1, "Full"), joiner = WireT(2, "Joiner");
            for (int i = 0; i < Territory.MaxMembers; i++) full.Members.Add(new TerritoryMember(1000 + i, "m" + i));
            joiner.OwnerId = 5000L;
            joiner.OwnerName = "Newcomer";
            WireSays(TerritoryEdits.Combine(full, joiner, 4, out _), "ts_wire_combine_members",
                $"Together they would have {Territory.MaxMembers + 1} members; a territory holds at most {Territory.MaxMembers}.", "combine: too many members");

            WireSays(TerritoryEdits.AddPart(WireT(1, awkward), new TerritoryShape(TerritoryShapeKind.Circle, 0f, 0f, 5f, 5f, 0f), 1),
                "ts_wire_part_max", "'Bjorn's Keep.' already has 1 parts; a territory may have at most 1 (server setting MaxParts).", "add part: over the limit");
            WireSays(TerritoryEdits.RemovePart(WireT(1, awkward), 0), "ts_wire_part_only_one_delete", "'Bjorn's Keep.' has only the one part - delete the territory instead.", "remove part: the only one");
            WireSays(TerritoryEdits.RemovePart(WireT(1, awkward), 5), "ts_wire_part_none", "'Bjorn's Keep.' has no part 6 (it has 1).", "remove part: none such");
            WireSays(TerritoryEdits.ReshapePart(WireT(1, awkward), -1, new TerritoryShape(TerritoryShapeKind.Circle, 0f, 0f, 5f, 5f, 0f)), "ts_wire_part_none", "'Bjorn's Keep.' has no part 0 (it has 1).", "reshape: none such");
            TerritoryEdits.Split(WireT(1, awkward), 0, out string splitErr);
            WireSays(splitErr, "ts_wire_part_only_one_split", "'Bjorn's Keep.' has only the one part - there is nothing to split off.", "split: the only part");
            TerritoryEdits.Split(WireT(1, "Fort", outpost: true), 0, out string splitOutpost);
            WireSays(splitOutpost, "ts_wire_outpost_ground", "An outpost cannot be combined or split.", "split: an outpost");

            // a Create with a position that is not a number, an Update that makes an outpost of a territory with others inside it
            Territory bad = WireT(0, "Bad");
            bad.X = float.NaN;
            WireSays(TerritoryEdits.PrepareNew(stored, stored, bad, 100f), "ts_wire_bad_position_size", "The territory's position or size was not a number.", "create: not a number");

            Territory host = WireT(1, "Host"), one = WireT(2, "Inner one", parent: 1), two = WireT(3, "Inner two", parent: 1);
            Territory asOutpost = host.Clone();
            asOutpost.Flags |= TerritoryFlags.Capturable;
            WireSays(TerritoryEdits.Update(new List<Territory> { host, one }, host, asOutpost, 100f, out _), "ts_wire_outpost_has_child",
                "'Host' has 'Inner one' inside it, so it cannot be an outpost. Take them out of it first (Inside, on the Rules tab), or delete them.", "update: an outpost with one inside");
            WireSays(TerritoryEdits.Update(new List<Territory> { host, one, two }, host, asOutpost, 100f, out _), "ts_wire_outpost_has_children",
                "'Host' has 2 territories inside it, so it cannot be an outpost. Take them out of it first (Inside, on the Rules tab), or delete them.", "update: an outpost with two inside");

            // where a territory may sit
            Territory fort = WireT(6, "Fort", outpost: true), five = WireT(5, awkward), seven = WireT(7, "Seven", parent: 5);
            var tree = new List<Territory> { five, fort, seven };
            WireSays(Inheritance.CheckParent(tree, 5, 99), "ts_wire_parent_missing", "There is no territory #99 to put it inside.", "parent: missing");
            WireSays(Inheritance.CheckParent(tree, 5, 5), "ts_wire_parent_self", "'Bjorn's Keep.' (#5) cannot be inside itself.", "parent: itself");
            WireSays(Inheritance.CheckParent(tree, 5, 6), "ts_wire_parent_outpost",
                "'Fort' (#6) is a capturable outpost, and nothing can be inside an outpost. Put it in the territory around the outpost, or at the top level.", "parent: an outpost");
            WireSays(Inheritance.CheckParent(tree, 5, 7), "ts_wire_parent_own_sub",
                "'Seven' (#7) is inside 'Bjorn's Keep.' (#5); a territory cannot be put inside one of its own sub-territories.", "parent: one of its own sub-territories");

            var chain = new List<Territory>();
            for (int i = 1; i <= Inheritance.MaxDepth + 1; i++) chain.Add(WireT(i, "L" + i, parent: i - 1));
            int bottom = Inheritance.MaxDepth + 1;
            WireSays(Inheritance.CheckParent(chain, 0, bottom), "ts_wire_parent_deep_it", $"That would put it {Inheritance.MaxDepth + 1} levels down; at most {Inheritance.MaxDepth} are allowed.", "parent: too deep, a new one");
            Territory top = WireT(50, "Top"), under = WireT(51, "Under", parent: 50);
            chain.Add(top);
            chain.Add(under);
            WireSays(Inheritance.CheckParent(chain, 50, bottom), "ts_wire_parent_deep", $"That would put 'Top' (#50) {Inheritance.MaxDepth + 2} levels down; at most {Inheritance.MaxDepth} are allowed.", "parent: too deep, an existing one");
        }

        private static void WirePvPAgrees()
        {
            foreach (PvPRule rule in new[] { PvPRule.Unchanged, PvPRule.ForcedOn, PvPRule.ForcedOff })
            {
                Check(WireText.PvPNoChange(rule) == "No change: " + WorldSettings.DescribePvP(rule) + ".", $"no change, {rule}: {WireText.PvPNoChange(rule)}");
                Check(WireText.PvPSaved(rule) == "World rule saved: " + WorldSettings.DescribePvP(rule) + ".", $"saved, {rule}: {WireText.PvPSaved(rule)}");
                Check(WireText.Match(WireText.PvPNoChange(rule), out string k1, out _) && k1.StartsWith("ts_wire_pvp_nochange_"), $"no change, {rule} finds its template");
                Check(WireText.Match(WireText.PvPSaved(rule), out string k2, out _) && k2.StartsWith("ts_wire_pvp_saved_"), $"saved, {rule} finds its template");
            }
        }

        // ─────────────────────────────────────────────────────────────
        // THE CALL SITES
        // ─────────────────────────────────────────────────────────────

        /// <summary>The arguments of the call whose "(" is at <paramref name="open"/>: split at the top-level commas, strings and nested brackets respected. <paramref name="close"/> is the index of its ")".</summary>
        private static List<string> WireSplitArgs(string text, int open, out int close)
        {
            var args = new List<string>();
            var cur = new StringBuilder();
            int depth = 0;
            for (int i = open; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '"')
                {
                    cur.Append(c);
                    for (i++; i < text.Length; i++)
                    {
                        cur.Append(text[i]);
                        if (text[i] == '\\' && i + 1 < text.Length) { cur.Append(text[++i]); continue; }
                        if (text[i] == '"') break;
                    }
                    continue;
                }
                if (c == '\'' && i + 2 < text.Length && (text[i + 2] == '\'' || text[i + 1] == '\\'))
                {
                    int end = text.IndexOf('\'', i + 2);
                    cur.Append(text, i, end - i + 1);
                    i = end;
                    continue;
                }
                if (c == '(' || c == '[' || c == '{') { if (depth++ == 0) continue; }
                else if (c == ')' || c == ']' || c == '}')
                {
                    if (--depth == 0)
                    {
                        args.Add(cur.ToString().Trim());
                        close = i;
                        return args;
                    }
                }
                else if (c == ',' && depth == 1)
                {
                    args.Add(cur.ToString().Trim());
                    cur.Clear();
                    continue;
                }
                cur.Append(c);
            }
            close = text.Length;
            return args;
        }

        private static void WireCallSites()
        {
            string root = WireRoot();
            string[] files = { "Net/TerritoryServer.cs", "Core/TerritoryEdits.cs", "Core/Inheritance.cs", "Rules/Guards.cs", "Rules/ScatteredCamps.cs" };
            var template = WireRows.ToDictionary(r => r.key, r => r.english);
            var used = new HashSet<string>();
            int calls = 0;

            foreach (string rel in files)
            {
                string text = File.ReadAllText(Path.Combine(root, rel));
                foreach (Match m in Regex.Matches(text, "WireText\\.Say\\(\\s*\"(ts_wire_[a-z0-9_]+)\""))
                {
                    string key = m.Groups[1].Value;
                    calls++;
                    used.Add(key);
                    Check(template.ContainsKey(key), $"{rel}: Say(\"{key}\") names no template");
                    if (!template.TryGetValue(key, out string english)) continue;

                    List<string> args = WireSplitArgs(text, m.Index + "WireText.Say".Length, out _);
                    int given = args.Count - 1;
                    int slots = Regex.Matches(english, "\\$(\\d+)").Cast<Match>().Select(x => int.Parse(x.Groups[1].Value)).DefaultIfEmpty(0).Max();
                    int line = text.Substring(0, m.Index).Count(ch => ch == '\n') + 1;
                    Check(given == slots, $"{rel}:{line}: Say(\"{key}\") gives {given} word(s) and the template has {slots} slot(s)");
                }
            }
            Check(calls >= 90, $"the call sites were found ({calls} Say calls)");

            // the two PvP helpers pick their keys inside WireText itself
            string wire = File.ReadAllText(Path.Combine(root, "Net", "WireText.cs"));
            int tableStart = wire.IndexOf("WireRows =", StringComparison.Ordinal), tableEnd = wire.IndexOf("\n        };", tableStart, StringComparison.Ordinal);
            Check(tableStart > 0 && tableEnd > tableStart, "the table was found in Net/WireText.cs");
            foreach (Match m in Regex.Matches(wire.Substring(tableEnd), "\"(ts_wire_[a-z0-9_]+)\"")) used.Add(m.Groups[1].Value);

            foreach (string key in template.Keys)
                Check(used.Contains(key), $"{key} is in the table and nothing says it");

            // No reply of the server carries an English literal of its own: take out every Say call, and what is left of the message must hold no string.
            string server = File.ReadAllText(Path.Combine(root, "Net", "TerritoryServer.cs"));
            int replies = 0;
            foreach (Match m in Regex.Matches(server, "(?<![A-Za-z])Reply\\("))
            {
                int before = m.Index - 20 < 0 ? 0 : m.Index - 20;
                if (server.Substring(before, m.Index - before).Contains("void ")) continue;   // the method itself
                List<string> args = WireSplitArgs(server, m.Index + "Reply".Length, out _);
                if (args.Count < 4) continue;
                replies++;
                string message = args[3];
                for (int at; (at = message.IndexOf("WireText.", StringComparison.Ordinal)) >= 0;)
                {
                    int paren = message.IndexOf('(', at);
                    if (paren < 0) break;
                    WireSplitArgs(message, paren, out int end);
                    message = message.Remove(at, Math.Min(end + 1, message.Length) - at);
                }
                int line = server.Substring(0, m.Index).Count(ch => ch == '\n') + 1;
                Check(message.IndexOf('"') < 0, $"Net/TerritoryServer.cs:{line}: a reply keeps an English literal outside WireText ({args[3]})");
            }
            Check(replies >= 75, $"the replies were found ({replies})");

            // and what Guards' OnCall hands back to a caller
            string guards = File.ReadAllText(Path.Combine(root, "Rules", "Guards.cs"));
            int banner = guards.IndexOf("THE CALL - the server", StringComparison.Ordinal);
            Check(banner > 0, "the server's half of Guards.cs was found");
            string serverHalf = banner > 0 ? guards.Substring(banner) : "";
            foreach (Match m in Regex.Matches(serverHalf, "return\\s+\\$?\"[^\"]*\"\\s*;"))
                Check(false, $"Rules/Guards.cs: the server's half returns an English literal: {m.Value}");
        }
    }
}
