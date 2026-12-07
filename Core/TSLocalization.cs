using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using HarmonyLib;

namespace TerroritySmellatory
{
    // 0.7.0 "9L" (libs-Tools/IMPLEMENTATIONS/9L-LOCALIZATION.md, the no-Jotunn form Njord 2.1.2 and GuildyMcWarface use): every string a player reads
    // that this mod ADDS goes through TSLocalization.L, in the language the player's game is set to. The panel's, the map's, the Here card's and the
    // tooltip's older sentences are English still; converting them is the next pass.
    //
    // Where a word comes from (later wins, key by key):
    //   1. English, compiled in: the sum of the three tables below and in the two Rules/CaptureText files. Always there, so a key never shows as itself.
    //   2. Translations/<Language>/terroritysmellatory.json, embedded in the DLL (the English file is the source for translators and is written from
    //      the tables by tools/check_translations.py --english). A language that lacks a key shows that key in English.
    //   3. BepInEx/config/TerroritySmellatory/Translations/<Language>/*.json on the machine: fix a word or add a language with no rebuild. A broken
    //      file is a warning and is skipped; an unknown key is ignored.
    // Config names and descriptions, console commands, replies to admin requests and the log stay English (9L trap 6): they are file keys, or text
    // a server sends to a machine that may be in another language.
    //
    // TWO WAYS IN. IMGUI (the panel, the Here card, the minimap label) calls L: the current language's merged dictionary, no Localize churn every
    // frame, and a player's name with a $ in it is never read as a token. Valheim's own windows (a status effect's tooltip, a message) can use a
    // "$ts_..." token: a postfix on Localization.SetupLanguage writes the same words into the game's dictionary, English first and the language on
    // top, at start and on every language switch.
    //
    // WHEN IT SETS ITSELF UP. Plugin.cs is not this file's, so the setup rides on the patch class at the bottom: Harmony runs its Prepare while the
    // plugin patches itself in Awake, which is early enough on a dedicated server too (it logs "Localization: N languages ..." there, and writes
    // the template). Calling Setup() from Awake as well is harmless; it runs once.

    /// <summary>
    /// The mod's words. A <c>partial</c> class of tables, one per area and one file each, so nobody edits another's: <c>PanelRows</c> (UI/PanelText.cs:
    /// the panel), <c>RulesRows</c> (Rules/RulesText.cs: what the rules say to a player), <c>WireRows</c> (Net/WireText.cs: the server's answers, which
    /// travel as English), <c>ServerRows</c> and <c>ClientRows</c> (Rules/CaptureText.*.cs: the capture rule). A key is <c>ts_&lt;area&gt;_&lt;name&gt;</c>:
    /// lower case, letters, digits and underscores only, and no character Valheim's Localize ends a word on.
    /// </summary>
    /// <remarks>
    /// EVERY TABLE IS FOUND, NOT LISTED. English is the sum of every <c>private static readonly (string key, string english)[]</c> field of this class whose
    /// name ends in "Rows", in whichever file it is declared: a new table needs no line here, and a build with one file missing still builds.
    /// tools/check_translations.py finds them the same way, in the source.
    /// </remarks>
    internal static partial class TSLocalization
    {
        internal const string ResourcePrefix = "TerroritySmellatory.Translations.";
        internal const string TemplateFile = "TEMPLATE-English.json";

        internal static string OverrideDir => Path.Combine(Paths.ConfigPath, "TerroritySmellatory", "Translations");

        // ─────────────────────────────────────────────────────────────
        // LOOKUP
        // ─────────────────────────────────────────────────────────────

        private static Dictionary<string, string> _english;
        private static List<string> _duplicates;

        /// <summary>The words in use: English with the game's language, and the player's overrides, on top. Null until the first <see cref="Apply"/>, when English is the whole story.</summary>
        private static Dictionary<string, string> _current;

        private static string _language = "English";
        private static bool _setUp;

        /// <summary>The language the words are in now (the last Localization.SetupLanguage).</summary>
        internal static string Language => _language;

        /// <summary>Changes whenever the words in use change (a language switch, the first setup): what keeps a built label (the map's names) in step.</summary>
        internal static int Generation { get; private set; }

        /// <summary>Every language this mod knows and its words, English included: the embedded files and the overrides, merged.</summary>
        internal static readonly Dictionary<string, Dictionary<string, string>> Languages = new Dictionary<string, Dictionary<string, string>>();

        /// <summary>Languages and token counts loaded, for the log and the test driver.</summary>
        internal static readonly Dictionary<string, int> Loaded = new Dictionary<string, int>();

        /// <summary>The English source: the three tables as one dictionary. Built on first use, not in a static initializer: the tables live in three files, and the order a partial class's initializers run in across files is not defined.</summary>
        internal static Dictionary<string, string> English
        {
            get
            {
                if (_english == null) _english = Build();
                return _english;
            }
        }

        /// <summary>
        /// The text for <paramref name="key"/> in the player's language, with <c>$1</c>, <c>$2</c>... replaced by <paramref name="words"/> in order (each
        /// language orders them as it needs: "Need $1 $2" / "$2が$1個必要"). A key a language lacks is English; a key nobody wrote returns the KEY, so a
        /// typo shows up on screen as itself instead of as an empty label. A <c>$</c> that is not followed by the number of a word given is left as it is.
        /// </summary>
        internal static string L(string key, params string[] words)
        {
            if (string.IsNullOrEmpty(key)) return "";
            Dictionary<string, string> english = English;
            string text = null;
            bool found = _current != null && _current.TryGetValue(key, out text);
            if (!found && !english.TryGetValue(key, out text)) return key;
            return words == null || words.Length == 0 ? text : Fill(text, words);
        }

        private static Dictionary<string, string> Build()
        {
            var map = new Dictionary<string, string>();
            _duplicates = new List<string>();

            // In name order, so which table wins a repeated key does not depend on how the runtime lists fields.
            var tables = new List<FieldInfo>();
            foreach (FieldInfo field in typeof(TSLocalization).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (field.FieldType == typeof((string key, string english)[]) && field.Name.EndsWith("Rows", StringComparison.Ordinal)) tables.Add(field);
            tables.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            foreach (FieldInfo table in tables) Add(map, (((string key, string english)[])table.GetValue(null)));
            return map;
        }

        /// <summary>The English line, for the console (which stays English), the log and any text that travels to another machine.</summary>
        internal static string En(string key, params string[] words)
        {
            if (string.IsNullOrEmpty(key)) return "";
            if (!English.TryGetValue(key, out string text)) return key;
            return words == null || words.Length == 0 ? text : Fill(text, words);
        }

        private static void Add(Dictionary<string, string> map, (string key, string english)[] rows)
        {
            if (rows == null) return;
            foreach ((string key, string english) row in rows)
            {
                if (map.ContainsKey(row.key)) _duplicates.Add(row.key);
                map[row.key] = row.english;
            }
        }

        private static string Fill(string text, string[] words)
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

        // ─────────────────────────────────────────────────────────────
        // SETUP: the embedded languages and the player's overrides, read once
        // ─────────────────────────────────────────────────────────────

        /// <summary>Reads the built-in and the override files once, logs what it found, writes the template. Harmless on a headless server. Safe to call again.</summary>
        internal static void Setup()
        {
            if (_setUp) return;
            _setUp = true;

            Dictionary<string, string> english = English;
            Languages.Clear();
            Languages["English"] = new Dictionary<string, string>(english);

            try { LoadEmbedded(); }
            catch (Exception ex) { Plugin.Log?.LogWarning($"Localization: built-in translations not loaded (English stays): {ex.Message}"); }

            try { LoadOverrides(); }
            catch (Exception ex) { Plugin.Log?.LogWarning($"Localization: translation overrides not loaded: {ex.Message}"); }

            Loaded.Clear();
            var parts = new List<string>();
            foreach (KeyValuePair<string, Dictionary<string, string>> kv in Languages)
            {
                Loaded[kv.Key] = kv.Value.Count;
                parts.Add($"{kv.Key} {kv.Value.Count}");
            }
            Plugin.Log?.LogInfo($"Localization: {Loaded.Count} languages ({string.Join(", ", parts)}) of {english.Count} tokens.");
            if (_duplicates != null && _duplicates.Count > 0)
                Plugin.Log?.LogWarning($"Localization: {_duplicates.Count} key(s) are in more than one table, the later table wins: {string.Join(", ", _duplicates)}");

            WriteTemplate();

            // A Localization that was built before this mod loaded gets the words now; every later language switch comes through the postfix.
            try
            {
                object built = AccessTools.Field(typeof(Localization), "m_instance")?.GetValue(null);
                if (built is Localization loc) Apply(loc, loc.GetSelectedLanguage());
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogDebug($"Localization: late pass skipped: {ex.Message}");
            }
        }

        private static AccessTools.FieldRef<Localization, Dictionary<string, string>> _translationsOf;

        /// <summary>
        /// From the Localization.SetupLanguage postfix: the words for <paramref name="language"/> become the ones <see cref="L"/> answers with, and
        /// are put into Valheim's own dictionary (English under the language, so a key a language lacks stays English) with its cache emptied.
        /// </summary>
        internal static void Apply(Localization loc, string language)
        {
            if (!_setUp) Setup();
            if (string.IsNullOrEmpty(language)) language = _language;

            Dictionary<string, string> words = WordsFor(language);
            _language = language;
            _current = words;
            Generation++;
            if (loc == null) return;

            try
            {
                // Resolved here, not in a static initializer: a game update that renames the field must cost the "$ts_" tokens, never every L call.
                if (_translationsOf == null) _translationsOf = AccessTools.FieldRefAccess<Localization, Dictionary<string, string>>("m_translations");
                Dictionary<string, string> map = _translationsOf(loc);
                foreach (KeyValuePair<string, string> kv in words) map[kv.Key] = kv.Value;

                // Localize keeps a cache of what it has already translated; without a flush a changed word would keep showing the old one.
                object cache = AccessTools.Field(typeof(Localization), "m_cache")?.GetValue(loc);
                cache?.GetType().GetMethod("EvictAll")?.Invoke(cache, null);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"Localization: could not add the words to the game's dictionary (the panel's own lookup still works): {ex.Message}");
            }
        }

        /// <summary>English, then an English override file if there is one, then the language and its overrides on top.</summary>
        private static Dictionary<string, string> WordsFor(string language)
        {
            var words = new Dictionary<string, string>(English);
            if (Languages.TryGetValue("English", out Dictionary<string, string> en))
                foreach (KeyValuePair<string, string> kv in en) words[kv.Key] = kv.Value;
            if (!string.IsNullOrEmpty(language) && language != "English" && Languages.TryGetValue(language, out Dictionary<string, string> lang))
                foreach (KeyValuePair<string, string> kv in lang) words[kv.Key] = kv.Value;
            return words;
        }

        private static void LoadEmbedded()
        {
            Assembly asm = typeof(TSLocalization).Assembly;
            foreach (string name in asm.GetManifestResourceNames())
            {
                if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal) || !name.EndsWith(".json", StringComparison.Ordinal)) continue;
                string lang = name.Substring(ResourcePrefix.Length, name.Length - ResourcePrefix.Length - ".json".Length);
                try
                {
                    using (Stream s = asm.GetManifestResourceStream(name))
                    using (var r = new StreamReader(s, Encoding.UTF8))
                        Merge(lang, r.ReadToEnd(), "built-in " + lang);
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogWarning($"Localization: built-in {lang} translation skipped: {ex.Message}");
                }
            }
        }

        private static void LoadOverrides()
        {
            string root = OverrideDir;
            if (!Directory.Exists(root)) return;
            foreach (string dir in Directory.GetDirectories(root))
            {
                string lang = Path.GetFileName(dir);
                foreach (string file in Directory.GetFiles(dir, "*.json"))
                {
                    try
                    {
                        Merge(lang, File.ReadAllText(file, Encoding.UTF8), file);
                        Plugin.Log?.LogInfo($"Translation override loaded: {lang}/{Path.GetFileName(file)}");
                    }
                    catch (Exception ex)
                    {
                        Plugin.Log?.LogWarning($"Translation override {lang}/{Path.GetFileName(file)} skipped: {ex.Message}");
                    }
                }
            }
        }

        private static void Merge(string lang, string json, string source)
        {
            if (string.IsNullOrEmpty(lang) || !char.IsUpper(lang[0]))
            {
                Plugin.Log?.LogWarning($"Localization: {source}: '{lang}' is not a Valheim language name (e.g. German, Portuguese_Brazilian); skipped.");
                return;
            }

            Dictionary<string, string> parsed = FlatJson.Parse(json);   // throws on a broken file: the caller skips it
            if (!Languages.TryGetValue(lang, out Dictionary<string, string> words))
                Languages[lang] = words = new Dictionary<string, string>();

            int unknown = 0;
            foreach (KeyValuePair<string, string> kv in parsed)
            {
                string key = kv.Key.TrimStart('$');
                if (string.IsNullOrEmpty(kv.Value)) continue;                 // empty = "not translated yet": English shows
                if (!English.ContainsKey(key)) { unknown++; continue; }
                words[key] = kv.Value;
            }
            if (unknown > 0) Plugin.Log?.LogWarning($"Localization: {source}: {unknown} unknown key(s) ignored.");
        }

        // The current English source next to the overrides, for anyone writing a translation. It sits at the folder's top level, where nothing is
        // loaded from, and is rewritten only when the English changed.
        private static void WriteTemplate()
        {
            try
            {
                string text = FlatJson.Write(English);
                string path = Path.Combine(OverrideDir, TemplateFile);
                if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == text) return;
                Directory.CreateDirectory(OverrideDir);
                File.WriteAllText(path, text, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogDebug($"Localization: translation template not written (non-fatal): {ex.Message}");
            }
        }

        // ─────────────────────────────────────────────────────────────
        // A JSON object of string values, and nothing more: what a translation file is
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// This mod carries no JSON library in the client (Newtonsoft is for the server's file), and a translation file needs none: an object of strings.
        /// Anything else (a nested object, a number, a trailing comma) throws, and the file is skipped with a warning.
        /// </summary>
        private static class FlatJson
        {
            internal static Dictionary<string, string> Parse(string json)
            {
                var result = new Dictionary<string, string>();
                int i = 0;
                if (json == null) throw new FormatException("empty file");
                if (json.Length > 0 && json[0] == '﻿') i++;   // a BOM is tolerated here; tools/check_translations.py refuses it in the repo

                Skip(json, ref i);
                Expect(json, ref i, '{');
                Skip(json, ref i);
                if (Peek(json, i) == '}') { i++; return End(json, i, result); }

                while (true)
                {
                    Skip(json, ref i);
                    string key = ReadString(json, ref i);
                    Skip(json, ref i);
                    Expect(json, ref i, ':');
                    Skip(json, ref i);
                    string value = ReadString(json, ref i);
                    result[key] = value;
                    Skip(json, ref i);
                    char c = Peek(json, i);
                    if (c == ',') { i++; continue; }
                    if (c == '}') { i++; return End(json, i, result); }
                    throw new FormatException($"',' or '}}' expected at character {i}");
                }
            }

            private static Dictionary<string, string> End(string json, int i, Dictionary<string, string> result)
            {
                Skip(json, ref i);
                if (i < json.Length) throw new FormatException($"text after the closing '}}' at character {i}");
                return result;
            }

            private static char Peek(string s, int i) => i < s.Length ? s[i] : '\0';

            private static void Skip(string s, ref int i)
            {
                while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
            }

            private static void Expect(string s, ref int i, char c)
            {
                if (Peek(s, i) != c) throw new FormatException($"'{c}' expected at character {i}");
                i++;
            }

            private static string ReadString(string s, ref int i)
            {
                Expect(s, ref i, '"');
                var sb = new StringBuilder();
                while (true)
                {
                    if (i >= s.Length) throw new FormatException("a string never ends");
                    char c = s[i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (i >= s.Length) throw new FormatException("a string never ends");
                    char e = s[i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 > s.Length) throw new FormatException("a \\u escape is cut short");
                            sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        default: throw new FormatException($"unknown escape \\{e} at character {i - 1}");
                    }
                }
            }

            internal static string Write(Dictionary<string, string> words)
            {
                var sb = new StringBuilder("{\n");
                int n = 0;
                foreach (KeyValuePair<string, string> kv in words)
                {
                    sb.Append("  ").Append(Quote(kv.Key)).Append(": ").Append(Quote(kv.Value));
                    sb.Append(++n < words.Count ? ",\n" : "\n");
                }
                return sb.Append("}\n").ToString();
            }

            private static string Quote(string s)
            {
                var sb = new StringBuilder("\"");
                foreach (char c in s)
                {
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default: sb.Append(c); break;
                    }
                }
                return sb.Append('"').ToString();
            }
        }
    }

    /// <summary>
    /// Puts the mod's words into the game's own dictionary whenever it sets a language up (at start, and on every language switch), and sets the
    /// mod's localization up - once, in Prepare, while the plugin patches itself.
    /// </summary>
    /// <remarks>
    /// Last, so that another mod's words for the same language are in before this mod writes its own. A Prepare that returns true patches as usual; the
    /// setup it runs reads files and logs, and a failure in it is a warning, never a reason to lose the patch.
    /// </remarks>
    [HarmonyPatch(typeof(Localization), nameof(Localization.SetupLanguage))]
    internal static class TSLocalizationPatch
    {
        [HarmonyPrepare]
        private static bool Prepare()
        {
            try { TSLocalization.Setup(); }
            catch (Exception ex) { Plugin.Log?.LogWarning($"Localization: setup failed (English stays): {ex.Message}"); }
            return true;
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Localization __instance, string language)
        {
            try { TSLocalization.Apply(__instance, language); }
            catch (Exception ex) { Plugin.Log?.LogWarning($"Localization: words not added for '{language}' (English shows): {ex.Message}"); }
        }
    }
}
