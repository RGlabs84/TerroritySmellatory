using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using UnityEngine;

namespace TerroritySmellatory.Tests
{
    // 0.7.0, 9L for the rules' own words (Rules/RulesText.cs): the pure code that words something for a player now takes a TextSay (a key and its
    // words), and its English overload says exactly what it always said. These tests hold both halves: the English is unchanged, and every key is in
    // the table with the words the code gives it.
    internal static partial class Program
    {
        static partial void RulesGroups()
        {
            Run("rules text: the English table - unique keys, the four areas, no stray $ or [word] or em dash; RuleEnglish fills $n and tolerates bad input", RulesTable);
            Run("rules text: every key the code names is in the table with the words it is given, and every row is used", () => RulesKeysUsed());
            Run("rules text: a territory's lines say the same English as ever, and through a speaker each rule is its own key with its own words", RulesFeatureLines);
            Run("rules text: an unnamed territory is 'Territory N' in the player's language, a named one is as typed; {owner} says 'nobody' the same way", RulesNames);
            Run("rules text: the world's PvP rule and the line a territory shows about it - English unchanged, keys through a speaker", RulesWorld);
            Run("rules text: a shape and a ground in a few words - English unchanged, keys and words through a speaker", RulesShapes);
            Run("rules text: a guard's title, its answers (the English on the wire matches back to a key) and its talk", RulesGuards);
        }

        // ─────────────────────────────────────────────────────────────
        // HELPERS
        // ─────────────────────────────────────────────────────────────

        /// <summary>A speaker that answers "key(word,word)" and notes each call as "key|word|word".</summary>
        private static TextSay RulesRecorder(List<string> calls) => (key, words) =>
        {
            string w = words == null ? "" : string.Join(",", words);
            calls?.Add(key + (words != null && words.Length > 0 ? "|" + string.Join("|", words) : ""));
            return key + "(" + w + ")";
        };

        private static Territory RulesCircle(int id, string name, TerritoryFlags flags, float half = 20f)
        {
            return new Territory { Id = id, Name = name, Kind = TerritoryShapeKind.Circle, X = 0f, Z = 0f, HalfX = half, HalfZ = half, Flags = flags };
        }

        // ─────────────────────────────────────────────────────────────
        // THE TABLE
        // ─────────────────────────────────────────────────────────────

        private static void RulesTable()
        {
            var seen = new HashSet<string>();
            string[] areas = { "ts_banner_", "ts_rule_", "ts_guard_", "ts_feature_" };
            foreach ((string key, string english) in TSLocalization.RulesRows)
            {
                Check(seen.Add(key), $"{key} is in the table once");
                Check(areas.Any(a => key.StartsWith(a, StringComparison.Ordinal)) && Regex.IsMatch(key, "^ts_[a-z0-9_]+$"), $"{key} is a lower-case key in one of the rules' areas");
                Check(!string.IsNullOrEmpty(english), $"{key} has English");
                Check(Regex.Replace(english, "\\$\\d+", "").IndexOf('$') < 0, $"{key} has a $ that is not a word");
                Check(!Regex.IsMatch(english, "\\[[A-Za-z0-9_]+\\]"), $"{key} holds a [word], which reads as a missing token");
                Check(english.IndexOf('\u2014') < 0 && english.IndexOf('\u2013') < 0, $"{key} holds a dash a player would read as an em dash");
            }
            Check(seen.Count >= 55, $"the table was read ({seen.Count} rows)");

            Check(TSLocalization.RuleEnglish("ts_banner_entering", "Hrafnborg") == "Entering Hrafnborg", "RuleEnglish fills $1");
            Check(TSLocalization.RuleEnglish("ts_feature_shape_rectangle", "40", "60") == "40 x 60 m", "...and $2");
            Check(TSLocalization.RuleEnglish("ts_feature_nobody") == "nobody", "a row with no word needs none");
            Check(TSLocalization.RuleEnglish("ts_banner_entering") == "Entering $1", "a word not given is left as the $1 it is");
            Check(TSLocalization.RuleEnglish("ts_banner_entering", (string[])null) == "Entering $1", "no list of words at all is no words");
            Check(TSLocalization.RuleEnglish("ts_banner_entering", new string[] { null }) == "Entering ", "a null word is nothing");
            Check(TSLocalization.RuleEnglish("ts_not_a_key", "x") == "ts_not_a_key", "a key nobody wrote comes back as itself, so a typo shows");
            Check(TSLocalization.RuleEnglish(null) == "" && TSLocalization.RuleEnglish("") == "", "no key is no text");
            Check(TSLocalization.RuleEnglish("ts_banner_entering", "$1") == "Entering $1", "a word that holds a $1 is put in once and not read again");
            Check(TSLocalization.RuleEnglish("ts_guard_talk_call", "guards") == "Trouble on your heels? Shout \"guards\" and we'll come.", "the call line keeps its quotes");
        }

        private static string RulesRoot(string here) => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here) ?? ".", ".."));

        // Every ts_banner_ / ts_rule_ / ts_guard_ / ts_feature_ key the source names must be in the table, and every row must be named somewhere (a row
        // nobody reads is a sentence a translator is asked for in vain). Read from the source files, as the barrier's no-raw-upload guard reads its own.
        private static void RulesKeysUsed([CallerFilePath] string here = "")
        {
            string root = RulesRoot(here);
            var rows = new Dictionary<string, string>();
            foreach ((string key, string english) in TSLocalization.RulesRows) rows[key] = english;

            var named = new HashSet<string>();
            int files = 0;
            foreach (string dir in new[] { "Core", "Rules", "Net", "Visuals", "UI", "Integration" })
            {
                foreach (string file in Directory.GetFiles(Path.Combine(root, dir), "*.cs"))
                {
                    if (Path.GetFileName(file) == "RulesText.cs") continue;
                    files++;
                    string text = File.ReadAllText(file);
                    foreach (Match m in Regex.Matches(text, "\"\\$?(ts_(?:banner|rule|guard|feature)_[a-z0-9_]+)\""))
                    {
                        named.Add(m.Groups[1].Value);
                        Check(rows.ContainsKey(m.Groups[1].Value), $"{Path.GetFileName(file)} names {m.Groups[1].Value}, which has no row");
                    }
                }
            }
            Check(files > 20, $"the source files were found ({files})");
            foreach (string key in rows.Keys)
                Check(named.Contains(key), $"{key} is in the table but no source file names it");
        }

        // ─────────────────────────────────────────────────────────────
        // A TERRITORY'S LINES
        // ─────────────────────────────────────────────────────────────

        private static void RulesFeatureLines()
        {
            // English, unchanged: the overload every old caller (terr_list, the harness) uses.
            Territory all = RulesCircle(1, "Hrafnborg",
                TerritoryFlags.BuildProtect | TerritoryFlags.AccessProtect | TerritoryFlags.HarvestProtect | TerritoryFlags.StructureProtect |
                TerritoryFlags.NoMonsterSpawns | TerritoryFlags.RunicBarrier | TerritoryFlags.BarrierKeepsOutVisitors | TerritoryFlags.NoRaids |
                TerritoryFlags.AutoCloseDoors | TerritoryFlags.NoSkillLoss | TerritoryFlags.Sanctuary);
            all.PvP = PvPRule.ForcedOff;
            all.HealthRegen = 1.5f;
            all.StaminaRegen = 1.25f;
            all.EitrRegen = 2f;
            all.CarryBonus = 100f;
            all.ArmorBonus = 5f;
            string[] english =
            {
                "Building: members only", "Doors, chests & stations: members only", "Harvesting: members only", "Buildings cannot be damaged", "No monster spawns",
                "Runic barrier: monsters and non-members cannot walk in", "No raids", "Doors close by themselves after 2.5 s", "No skill loss on death",
                "PvP: forced off (safe zone)", "Health regen x1.5", "Stamina regen x1.25", "Eitr regen x2", "Carry weight +100", "Armor +5"
            };
            Check(all.FeatureLines(2.5f).SequenceEqual(english), "every rule on: the English lines, in their order, exactly as they were: " + string.Join(" / ", all.FeatureLines(2.5f)));
            Check(all.FeatureLines(2.5f).SequenceEqual(all.FeatureLines(2.5f, TSLocalization.RuleEnglish, true)), "the English overload is the speaker overload with the English speaker");

            // Through a speaker: one key per rule, with the number or name it quotes.
            var calls = new List<string>();
            string[] keyed = all.FeatureLines(2.5f, RulesRecorder(calls)).ToArray();
            string[] want =
            {
                "ts_feature_build", "ts_feature_access", "ts_feature_harvest", "ts_feature_structure", "ts_feature_monsters", "ts_feature_barrier_visitors",
                "ts_feature_raids", "ts_feature_doors|2.5", "ts_feature_skills", "ts_feature_pvp_off", "ts_feature_regen_health|1.5", "ts_feature_regen_stamina|1.25",
                "ts_feature_regen_eitr|2", "ts_feature_carry|100", "ts_feature_armor|5"
            };
            Check(calls.SequenceEqual(want), "each rule asks for its own key with its own words: " + string.Join(", ", calls));
            Check(keyed.Length == 15 && keyed[7] == "ts_feature_doors(2.5)", "and what the speaker answers is what is returned");

            // The Sanctuary tooltip leaves the closing lines to the game.
            calls.Clear();
            string[] noRegen = all.FeatureLines(2.5f, RulesRecorder(calls), false).ToArray();
            Check(noRegen.Length == 10 && calls.All(c => !c.StartsWith("ts_feature_regen") && !c.StartsWith("ts_feature_carry") && !c.StartsWith("ts_feature_armor")),
                "withSanctuary false stops before the regen, carry and armour lines, whatever language they would be in");
            Check(all.SanctuaryLines().SequenceEqual(new[] { "Health regen x1.5", "Stamina regen x1.25", "Eitr regen x2", "Carry weight +100", "Armor +5" }), "SanctuaryLines in English are as they were");
            Check(all.SanctuaryLines(RulesRecorder(null)).Count() == 5 && RulesCircle(2, "x", TerritoryFlags.Sanctuary).SanctuaryLines().Count() == 0, "the count of those lines does not depend on the language, and a default Sanctuary has none");

            // The other barrier line, PvP on, and the outpost's two.
            Territory war = RulesCircle(3, "Arena", TerritoryFlags.NoMonsterSpawns | TerritoryFlags.RunicBarrier);
            war.PvP = PvPRule.ForcedOn;
            Check(war.FeatureLines(5f).SequenceEqual(new[] { "No monster spawns", "Runic barrier: monsters cannot walk in", "PvP: forced on (war zone)" }), "the barrier without the visitors option, and PvP on");

            Territory post = RulesCircle(4, "Post", TerritoryFlags.Capturable);
            calls.Clear();
            string[] unheld = post.FeatureLines(5f, RulesRecorder(calls)).ToArray();
            Check(calls.SequenceEqual(new[] { "ts_feature_outpost_unheld" }) || calls[0] == "ts_feature_outpost_unheld", "an unheld outpost's first line");
            Check(post.FeatureLines(5f).First() == "Capturable outpost: nobody holds it", "...in English as ever");
            post.SetHolder(CaptureSide.Guild(5, "Ravens"));
            calls.Clear();
            post.FeatureLines(5f, RulesRecorder(calls)).First();
            Check(calls[0] == "ts_feature_outpost_held|Ravens", "a held one names the holder as a word: " + calls[0]);
            post.SetHolder(CaptureSide.Guild(5, ""));
            calls.Clear();
            post.FeatureLines(5f, RulesRecorder(calls)).First();
            Check(calls.Count == 2 && calls[0] == "ts_feature_unnamed_side" && calls[1] == "ts_feature_outpost_held|ts_feature_unnamed_side()",
                "a holder whose name was lost: the 'unnamed side' words come from the speaker too: " + string.Join(" / ", calls));
            Check(unheld.Length >= 1, "(keeps the lines enumerated)");
        }

        private static void RulesNames()
        {
            Territory named = RulesCircle(7, "Hrafnborg", TerritoryFlags.None);
            Territory plain = RulesCircle(8, "", TerritoryFlags.None);
            Check(named.NameFor(RulesRecorder(null)) == "Hrafnborg", "a name an admin typed is shown as typed, never run through a speaker");
            Check(plain.NameFor(RulesRecorder(null)) == "ts_feature_territory_n(8)", "a territory nobody named: the sentence 'Territory $1' with its number");
            Check(plain.NameFor(TSLocalization.RuleEnglish) == plain.DisplayName && plain.DisplayName == "Territory 8", "...which in English is DisplayName, as ever");
            Check(new Territory { Id = 9, Name = null }.NameFor(TSLocalization.RuleEnglish) == "Territory 9", "a null name is none");

            // {owner}: the word 'nobody' comes from the speaker; {name} is the name as shown; a person's name is left alone.
            Check(plain.FillPlaceholders("{name}: {owner}") == "Territory 8: nobody", "English, as ever");
            Check(plain.FillPlaceholders("{name}: {owner}", RulesRecorder(null)) == "ts_feature_territory_n(8): ts_feature_nobody()", "no owner: the word is the speaker's");
            named.OwnerName = "Wubarrk";
            Check(named.FillPlaceholders("{owner} owns {name}", RulesRecorder(null)) == "Wubarrk owns Hrafnborg", "an owner's own name is not a word");
            Territory post = RulesCircle(10, "Post", TerritoryFlags.Capturable);
            Check(post.FillPlaceholders("held by {owner}", RulesRecorder(null)) == "held by ts_feature_nobody()", "an unheld outpost's {owner} is 'nobody' in the speaker's words");
            post.SetHolder(CaptureSide.Player(3L, "Hild"));
            Check(post.FillPlaceholders("held by {owner}", RulesRecorder(null)) == "held by Hild", "a held one's is the holder's name");
            Check(post.FillPlaceholders(null, RulesRecorder(null)) == "", "no text is no text");
        }

        // ─────────────────────────────────────────────────────────────
        // THE WORLD
        // ─────────────────────────────────────────────────────────────

        private static void RulesWorld()
        {
            Check(WorldSettings.DescribePvP(PvPRule.ForcedOn) == "PvP is forced on everywhere, except in territories that force it off", "forced on: English as ever");
            Check(WorldSettings.DescribePvP(PvPRule.ForcedOff) == "PvP is forced off everywhere, except in territories that force it on", "forced off: English as ever");
            Check(WorldSettings.DescribePvP(PvPRule.Unchanged) == "players choose their own PvP, except in territories that force it", "unchanged: English as ever");
            Check(WorldSettings.DescribePvP(PvPRule.ForcedOn, RulesRecorder(null)) == "ts_feature_world_on()", "forced on: its key");
            Check(WorldSettings.DescribePvP(PvPRule.ForcedOff, RulesRecorder(null)) == "ts_feature_world_off()", "forced off: its key");
            Check(WorldSettings.DescribePvP(PvPRule.Unchanged, RulesRecorder(null)) == "ts_feature_world_free()", "unchanged: its key");

            Check(WorldSettings.InheritedLine(PvPRule.Unchanged, PvPRule.ForcedOn) == "PvP: forced on (the world's rule)", "a territory with no rule in a war world: English as ever");
            Check(WorldSettings.InheritedLine(PvPRule.Unchanged, PvPRule.ForcedOff) == "PvP: forced off (the world's rule)", "...and in a safe world");
            Check(WorldSettings.InheritedLine(PvPRule.Unchanged, PvPRule.ForcedOn, RulesRecorder(null)) == "ts_feature_inherit_on()", "its key in a war world");
            Check(WorldSettings.InheritedLine(PvPRule.Unchanged, PvPRule.ForcedOff, RulesRecorder(null)) == "ts_feature_inherit_off()", "...and in a safe one");
            Check(WorldSettings.InheritedLine(PvPRule.Unchanged, PvPRule.Unchanged, RulesRecorder(null)) == null, "no world rule: no line");
            Check(WorldSettings.InheritedLine(PvPRule.ForcedOn, PvPRule.ForcedOff, RulesRecorder(null)) == null, "a territory with its own rule says so itself: no second line");
        }

        // ─────────────────────────────────────────────────────────────
        // SHAPES
        // ─────────────────────────────────────────────────────────────

        private static void RulesShapes()
        {
            var circle = new TerritoryShape(TerritoryShapeKind.Circle, 0f, 0f, 20f, 20f, 0f);
            var square = new TerritoryShape(TerritoryShapeKind.Square, 0f, 0f, 15f, 15f, 0f);
            var rect = new TerritoryShape(TerritoryShapeKind.Rectangle, 0f, 0f, 10f, 30f, 0f);
            Check(circle.Describe() == "40 m circle" && square.Describe() == "30 m square" && rect.Describe() == "20 x 60 m", "the three shapes in English, as ever");
            var calls = new List<string>();
            circle.Describe(RulesRecorder(calls)); square.Describe(RulesRecorder(calls)); rect.Describe(RulesRecorder(calls));
            Check(calls.SequenceEqual(new[] { "ts_feature_shape_circle|40", "ts_feature_shape_square|30", "ts_feature_shape_rectangle|20|60" }), "each shape's key, with its full widths as words: " + string.Join(", ", calls));
            var odd = new TerritoryShape(TerritoryShapeKind.Circle, 0f, 0f, 12.25f, 12.25f, 0f);
            Check(odd.Describe() == "24.5 m circle", "a width with a decimal keeps it");

            // A ground of several parts.
            Territory t = RulesCircle(1, "Many", TerritoryFlags.None);
            Check(t.Ground.Describe() == "40 m circle", "one part is just its shape");
            for (int i = 0; i < 4; i++) t.ExtraParts.Add(new TerritoryShape(TerritoryShapeKind.Square, 100f * (i + 1), 0f, 10f, 10f, 0f));
            Check(t.Ground.Describe() == "5 parts: 40 m circle + 20 m square + 20 m square + 2 more", "five parts in English, as ever: " + t.Ground.Describe());
            calls.Clear();
            string spoken = t.Ground.Describe(RulesRecorder(calls));
            Check(spoken == "ts_feature_ground_parts(5,ts_feature_shape_circle(40) + ts_feature_shape_square(20) + ts_feature_shape_square(20) + ts_feature_ground_more(2))",
                "the sentence takes the count and the parts as its words, the ' + ' between them is not a word: " + spoken);
        }

        // ─────────────────────────────────────────────────────────────
        // THE GUARDS
        // ─────────────────────────────────────────────────────────────

        private static void RulesGuards()
        {
            Check(GuardMath.Title("Hrafnborg") == "guard of Hrafnborg" && GuardMath.Title("") == "guard" && GuardMath.Title(null) == "guard", "the title in English as ever");
            Check(GuardMath.Title("Hrafnborg", RulesRecorder(null)) == "ts_guard_title_of(Hrafnborg)" && GuardMath.Title("  ", RulesRecorder(null)) == "ts_guard_title()", "through a speaker: 'guard of $1', or just 'guard'");
            string longTitle = GuardMath.Title(new string('x', 60), RulesRecorder(null));
            Check(longTitle == "ts_guard_title_of(" + new string('x', GuardMath.MaxTitleTerritory - 3) + "...)", "a long name is cut to the same length in every language: " + longTitle);

            // The answers: a key by seed, the English that goes into the ZDO, and the key back from that English.
            Check(GuardMath.AnswerKeys.Length == 4 && GuardMath.AnswerKeys.Distinct().Count() == 4, "four different answers");
            foreach (int seed in new[] { 0, 1, 2, 3, 4, 7, -1, -4, -5, 1 << 20, int.MaxValue, int.MinValue })
                Check(GuardMath.AnswerKeys.Contains(GuardMath.AnswerKey(seed)), $"seed {seed} picks an answer");
            Check(GuardMath.AnswerKey(0) == "ts_guard_answer_coming" && GuardMath.AnswerKey(5) == GuardMath.AnswerKey(1) && GuardMath.AnswerKey(-1) == GuardMath.AnswerKey(3), "the seed picks by remainder, and a negative seed wraps instead of throwing");
            Check(TSLocalization.RuleEnglish("ts_guard_answer_coming") == "I'm coming!" && TSLocalization.RuleEnglish("ts_guard_answer_hold_on") == "Hold on, I'll deal with it!"
                  && TSLocalization.RuleEnglish("ts_guard_answer_stand_back") == "Stand back!" && TSLocalization.RuleEnglish("ts_guard_answer_to_arms") == "To arms!",
                "the four answers are the English sentences a 0.6.0 guard wrote");
            foreach (string key in GuardMath.AnswerKeys)
                Check(GuardMath.AnswerKeyOf(TSLocalization.RuleEnglish(key)) == key, $"the English of {key} matches back to it");
            Check(GuardMath.AnswerKeyOf("To arms") == null && GuardMath.AnswerKeyOf("to arms!") == null && GuardMath.AnswerKeyOf("") == null && GuardMath.AnswerKeyOf(null) == null && GuardMath.AnswerKeyOf("Stand back! ") == null,
                "anything that is not exactly an answer is said as it was sent");

            // Talk: five lines, in English as they were, and by key through a speaker.
            string[] english =
            {
                "All quiet in Hrafnborg.", "Keep your blade clean while you're in Hrafnborg.", "Trouble on your heels? Shout \"guards\" and we'll come.",
                "Nothing gets past this post.", "Mind the woods at night.",
            };
            for (int i = 0; i < 5; i++)
                Check(GuardMath.TalkLine(i, "Hrafnborg", "guards", TSLocalization.RuleEnglish) == english[i], $"talk line {i} in English: {GuardMath.TalkLine(i, "Hrafnborg", "guards", TSLocalization.RuleEnglish)}");
            Check(GuardMath.TalkLine(5, "Hrafnborg", "guards", TSLocalization.RuleEnglish) == english[0] && GuardMath.TalkLine(1 << 19, "Hrafnborg", "guards", TSLocalization.RuleEnglish) == english[(1 << 19) % 5], "the seed picks by remainder");
            Check(GuardMath.TalkLine(2, "Hrafnborg", "", TSLocalization.RuleEnglish) == "Trouble on your heels? We'll be watching.", "no call word: the other form of that line");
            Check(GuardMath.TalkLine(0, "", "guards", TSLocalization.RuleEnglish) == "All quiet in these lands.", "no territory name: 'these lands'");
            Check(GuardMath.TalkLine(0, null, null, TSLocalization.RuleEnglish) == "All quiet in these lands.", "nothing given does not throw");
            Check(GuardMath.TalkLine(-3, "A", "x", TSLocalization.RuleEnglish).Length > 0, "a negative seed does not throw");
            Check(GuardMath.TalkLine(2, "A", "$KEY_Use", TSLocalization.RuleEnglish) == "Trouble on your heels? Shout \"KEY_Use\" and we'll come.", "a call word's $ is dropped: the speech goes through the game's Localize");
            var calls = new List<string>();
            for (int i = 0; i < 5; i++) GuardMath.TalkLine(i, "Hrafnborg", "guards", RulesRecorder(calls));
            Check(calls.SequenceEqual(new[]
            {
                "ts_guard_talk_quiet|Hrafnborg", "ts_guard_talk_blade|Hrafnborg", "ts_guard_talk_call|guards", "ts_guard_talk_post", "ts_guard_talk_woods"
            }), "through a speaker: one key a line, the place and the call word as words: " + string.Join(", ", calls));
            calls.Clear();
            GuardMath.TalkLine(0, "", "", RulesRecorder(calls));
            Check(calls.SequenceEqual(new[] { "ts_guard_these_lands", "ts_guard_talk_quiet|ts_guard_these_lands()" }), "'these lands' comes from the speaker too: " + string.Join(", ", calls));
        }
    }
}
