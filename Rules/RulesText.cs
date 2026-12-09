using System;
using System.Collections.Generic;
using System.Text;

namespace TerroritySmellatory
{
    /// <summary>
    /// A sentence by key: the words the caller has, and the text for them in whatever language the caller speaks. In the game it is
    /// <c>TSLocalization.L</c>; in the off-game harness and for anything that must stay English (the console, the log) it is
    /// <see cref="TSLocalization.RuleEnglish"/>. Pure code that words something for a player (Core/Territory.cs, Core/WorldSettings.cs, Rules/GuardMath.cs)
    /// takes one of these, so the harness, which has no localization, still reads the same English as before.
    /// </summary>
    internal delegate string TextSay(string key, params string[] words);

    // WHAT THE RULES SAY TO A PLAYER (0.7.0, 9L: libs-Tools/IMPLEMENTATIONS/9L-LOCALIZATION.md). Everything a player's own game words about the
    // territory rules, apart from the panel (PanelRows) and what the server sends (WireRows, ClientRows): the entry and exit banners, the refusals of
    // a build or a door, the Sanctuary tooltip's rule lines, the guards' names, hover and speech, the world's PvP rule in a sentence, and the
    // short descriptions of a shape. Keys: ts_banner_*, ts_rule_*, ts_guard_*, ts_feature_*.
    //
    // WHAT STAYS ENGLISH, on purpose: config keys and descriptions, the log, the console (terr_* replies print through TSLocalization.RuleEnglish,
    // or are plain English), the replies an admin's request earns (they travel as English and the PLAYER'S game words them: Net/WireText.cs), a
    // territory's name, its banner texts and its holder's name (an admin or a player typed them), the world file, and the guards' first names
    // (Norse names, not words).
    //
    // WHY THIS FILE IS PURE. The table sits in a block of the partial class TSLocalization that has no Unity or Valheim in it, so the harness compiles
    // it as it is (in the harness the partial class is just this table and RuleEnglish), and the one tool that reads every table
    // (tools/check_translations.py) and the one place that gathers them (Core/TSLocalization.cs, by reflection over every *Rows field) see it like any
    // other. English never changes meaning here: a sentence was moved into this table and is read back, with $1.. where a name or a number goes.
    //
    // A $ IN A WORD. Valheim's own Localize reads "$word" as a token, and MessageHud.ShowMessage and the guards' speech run the whole text through
    // it. A territory's name never holds one (Territory.CleanName drops '$', '<' and '>' from every name the mod accepts), the guards' first names
    // are fixed, and the one word a player can type that reaches a sentence (the guards' call word, from a config) has its '$' dropped where it is
    // used (TerritoryGuard.Interact). So a sentence built here can be handed to Localize as it is.
    internal static partial class TSLocalization
    {
        /// <summary>
        /// The rules' English, one row each: <c>("ts_area_name", "English with $1 and $2 where the words go")</c>. Write each row as one literal, or
        /// several joined with +: the checker reads them from the source. Translations/English/terroritysmellatory.json is written from them.
        /// </summary>
        internal static readonly (string key, string english)[] RulesRows =
        {
            // ── the entry and exit banner's default words (an admin's own text replaces them; $1 is the territory's name)
            ("ts_banner_entering", "Entering $1"),
            // 0.7.1: the Epic banner's PvP line (BannerNotch.BannerLine), coloured by the code.
            ("ts_banner_pvp_on", "PvP: On"),
            ("ts_banner_pvp_off", "PvP: Off"),
            ("ts_banner_leaving", "Leaving $1"),

            // ── a refusal, said once (Rules/AccessRules.cs Feedback); $1 is the territory's name
            ("ts_rule_denied_build", "$1: only members may build here"),
            ("ts_rule_denied_harvest", "$1: only members may harvest here"),
            ("ts_rule_denied_use", "$1: only members may use this"),

            // ── other messages the rules show
            ("ts_rule_skills_spared", "$1 spared your skills"),
            ("ts_rule_barrier_turned", "The runes of $1 turn you back"),
            ("ts_rule_territory_reply", "Territory: $1"),
            ("ts_rule_sanctuary_name", "Territory"),

            // ── the guards (Rules/Guards.cs, Rules/TerritoryGuard.cs, Rules/GuardMath.cs). The three lines a player who calls the guards reads from
            // their own game ("No guards watch this place." and two more) are the sentences the server sends a caller, so they are WireRows
            // (ts_wire_guard_*), read here with TSLocalization.L: one row, one translation.
            ("ts_guard_name", "Territory guard"),
            ("ts_guard_talk", "Talk"),
            ("ts_guard_title", "guard"),
            ("ts_guard_title_of", "guard of $1"),
            ("ts_guard_these_lands", "these lands"),
            ("ts_guard_answer_coming", "I'm coming!"),
            ("ts_guard_answer_hold_on", "Hold on, I'll deal with it!"),
            ("ts_guard_answer_stand_back", "Stand back!"),
            ("ts_guard_answer_to_arms", "To arms!"),
            ("ts_guard_talk_quiet", "All quiet in $1."),
            ("ts_guard_talk_blade", "Keep your blade clean while you're in $1."),
            ("ts_guard_talk_call", "Trouble on your heels? Shout \"$1\" and we'll come."),
            ("ts_guard_talk_watching", "Trouble on your heels? We'll be watching."),
            ("ts_guard_talk_post", "Nothing gets past this post."),
            ("ts_guard_talk_woods", "Mind the woods at night."),

            // ── a territory's rules in lines: the Here card, the Sanctuary tooltip, terr_list (Core/Territory.cs); $1 is a name or a number
            ("ts_feature_territory_n", "Territory $1"),
            ("ts_feature_nobody", "nobody"),
            ("ts_feature_unnamed_side", "an unnamed side"),
            ("ts_feature_outpost_held", "Capturable outpost: held by $1"),
            ("ts_feature_outpost_unheld", "Capturable outpost: nobody holds it"),
            ("ts_feature_build", "Building: members only"),
            ("ts_feature_access", "Doors, chests & stations: members only"),
            ("ts_feature_harvest", "Harvesting: members only"),
            ("ts_feature_structure", "Buildings cannot be damaged"),
            ("ts_feature_monsters", "No monster spawns"),
            ("ts_feature_barrier", "Runic barrier: monsters cannot walk in"),
            ("ts_feature_barrier_visitors", "Runic barrier: monsters and non-members cannot walk in"),
            ("ts_feature_raids", "No raids"),
            ("ts_feature_doors", "Doors close by themselves after $1 s"),
            ("ts_feature_skills", "No skill loss on death"),
            ("ts_feature_duel", "Duel ground: group and guild mates can hurt each other here"),
            ("ts_feature_pvp_off", "PvP: forced off (safe zone)"),
            ("ts_feature_pvp_on", "PvP: forced on (war zone)"),
            ("ts_feature_regen_health", "Health regen x$1"),
            ("ts_feature_regen_stamina", "Stamina regen x$1"),
            ("ts_feature_regen_eitr", "Eitr regen x$1"),
            ("ts_feature_carry", "Carry weight +$1"),
            ("ts_feature_armor", "Armor +$1"),

            // ── the world's PvP rule (Core/WorldSettings.cs): a sentence, and the line a territory with no rule of its own shows
            ("ts_feature_world_on", "PvP is forced on everywhere, except in territories that force it off"),
            ("ts_feature_world_off", "PvP is forced off everywhere, except in territories that force it on"),
            ("ts_feature_world_free", "players choose their own PvP, except in territories that force it"),
            ("ts_feature_inherit_on", "PvP: forced on (the world's rule)"),
            ("ts_feature_inherit_off", "PvP: forced off (the world's rule)"),

            // ── a shape and a ground in a few words (Core/TerritoryShape.cs, Core/TerritoryGround.cs)
            ("ts_feature_shape_square", "$1 m square"),
            ("ts_feature_shape_rectangle", "$1 x $2 m"),
            ("ts_feature_shape_circle", "$1 m circle"),
            ("ts_feature_ground_parts", "$1 parts: $2"),
            ("ts_feature_ground_more", "$1 more"),
        };

        private static Dictionary<string, string> _ruleEnglish;

        /// <summary>
        /// The English of a row with <c>$1</c>, <c>$2</c>... replaced by <paramref name="words"/>: the console's wording, the log's, and what the pure
        /// code says when nothing translates it (the harness). A key nobody wrote returns the KEY, as TSLocalization.L does.
        /// </summary>
        internal static string RuleEnglish(string key, params string[] words)
        {
            if (_ruleEnglish == null)
            {
                var map = new Dictionary<string, string>();
                foreach ((string k, string english) in RulesRows) map[k] = english;
                _ruleEnglish = map;
            }
            if (key == null || !_ruleEnglish.TryGetValue(key, out string text)) return key ?? "";
            return words == null || words.Length == 0 ? text : FillRule(text, words);
        }

        private static string FillRule(string text, string[] words)
        {
            if (text.IndexOf('$') < 0) return text;
            var sb = new StringBuilder(text.Length + 16);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '$' && i + 1 < text.Length && text[i + 1] >= '0' && text[i + 1] <= '9')
                {
                    // The whole number after the $ ("$10" is the tenth word, never the first followed by a 0).
                    int end = i + 1;
                    int n = 0;
                    while (end < text.Length && text[end] >= '0' && text[end] <= '9' && n < 1000) n = n * 10 + (text[end++] - '0');
                    if (n >= 1 && n <= words.Length)
                    {
                        sb.Append(words[n - 1] ?? "");
                        i = end - 1;
                        continue;
                    }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
