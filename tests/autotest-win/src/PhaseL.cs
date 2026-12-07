// Phase L (9L, 0.7.0): the mod's words in every shipped language, in the live game, and the player's override files.
// After BlightedHeart's tools/bh-autotest/src/PhaseL.cs and Njord's PhasesL.cs (libs-Tools/IMPLEMENTATIONS/9L-LOCALIZATION.md).
//
// WHAT THE WORDS ARE COMPARED WITH: the repo's own files, Translations/<Language>/terroritysmellatory.json, read by the runner's path
// (TS_AUTOTEST_TRANSLATIONS) with a parser of this file's own (never the mod's), so a wrong word in a file is the file's fault and a wrong word
// on screen is the code's. The expected text of a key in a language is what the mod promises, key by key:
//     the player's override file  >  the language's repo file (a non-empty value)  >  the English file  >  the compiled English.
// A file may be empty or hold only some keys (the nine are written alongside the code): such a key is expected in English, and L03 says, as a WARN,
// how many keys each file still lacks. Nothing here assumes the files are complete.
//
// WHAT RUNS, for each of the ten languages (English, German, French, Spanish, Portuguese_Brazilian, Russian, Polish, Chinese, Korean, Japanese),
// after Localization.SetLanguage - the game settings' own path, 9L trap 5 - and once for every other check:
//   L01  the ten files were read                                L02  the English file is the compiled English, key for key
//   L03  how much of each file is translated (WARN when not all) L04  every language loaded exactly the keys its file and overrides have
//   L05  the player's override folder adds a language (Swedish)  L06  a broken override file is a warning in the log, never an error
//   L07  the log names the languages, and an unknown key in an override file is a warning
//   L10  the territories the words are shown on exist            L11  the guard's name is the token $ts_guard_name
//   per language (the language is in the row's name):
//   L12  every key through TSLocalization.L equals the expected word          L13  every key through Localization.Localize("$key") does too
//   L14  a sentence with $1 $2 is filled in the language's order, nothing left over
//   L15  the server's three real English sentences (WireText.Say) read in the language through TSLocalization.FromWire
//   L16  a territory's feature lines, an outpost's card lines, an unnamed territory's name
//   L17  the Sanctuary tooltip (the function's answer and the status effect's own m_tooltip), keep and outpost
//   L18  the guard's name resolves in the language, no [token] left
//   L19  the panel's widest tab row fits the window in the language (the panel's own button style, measured inside OnGUI)
//   L20  the panel photographed (Here and Rules tabs) in German, Russian, Chinese, Japanese and Korean; the font's glyph report (INFO)
//   after the loop:
//   L30  a $1 $2 sentence is ordered differently by two languages (self-activating: NA when the files as they are give no such pair)
//   L31  the Sanctuary tooltip rebuilds on a language switch with the same record (the cache is keyed on the language's generation)
//   L32  a sentence the server never sent is shown as sent
//   L40  an override file wins key by key; an unknown key in it is ignored; a key it lacks is English
//   L90  the game's language is put back
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using SharedUI;
using TerroritySmellatory;
using UnityEngine;

namespace TerrAutoTest
{
    public partial class AutoTest
    {
        static readonly string[] Langs10 = { "English", "German", "French", "Spanish", "Portuguese_Brazilian", "Russian", "Polish", "Chinese", "Korean", "Japanese" };
        static readonly HashSet<string> LShotLangs = new HashSet<string> { "German", "Russian", "Chinese", "Japanese", "Korean" };
        // Valheim shows a token it cannot translate as "[token_name]"; a bracket alone is fine (a language may use them).
        static readonly Regex LMissing = new Regex(@"\[[A-Za-z0-9_]+\]");
        const string LFile = "terroritysmellatory.json";

        static readonly Dictionary<string, Dictionary<string, string>> lRepo = new Dictionary<string, Dictionary<string, string>>();
        static readonly Dictionary<string, Dictionary<string, string>> lOvr = new Dictionary<string, Dictionary<string, string>>();
        static readonly List<string> lOvrBroken = new List<string>();
        static readonly List<string> lOvrFiles = new List<string>();
        static int lOvrUnknown;
        static List<string> lKeys = new List<string>();
        static int lKeepId, lPostId, lPlainId;

        // ------------------------------------------------------------------------------------------ the expected words
        /// <summary>What the mod promises to show for a key in a language: override, then the language's file, then English (an English override, the English file, the compiled English).</summary>
        static string LExp(string lang, string key)
        {
            string v;
            if (lOvr.TryGetValue(lang, out var o) && o.TryGetValue(key, out v) && v.Length > 0) return v;
            if (lang != "English" && lRepo.TryGetValue(lang, out var f) && f.TryGetValue(key, out v) && v.Length > 0) return v;
            if (lOvr.TryGetValue("English", out var oe) && oe.TryGetValue(key, out v) && v.Length > 0) return v;
            if (lRepo.TryGetValue("English", out var fe) && fe.TryGetValue(key, out v) && v.Length > 0) return v;
            return TSLocalization.English.TryGetValue(key, out v) ? v : key;
        }

        /// <summary>$1, $2... replaced in one pass (the whole number after the $); a slot with no word is left as it is.</summary>
        static string LFill(string text, params string[] words)
        {
            if (words == null || words.Length == 0 || text.IndexOf('$') < 0) return text;
            var sb = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '$' && i + 1 < text.Length && text[i + 1] >= '0' && text[i + 1] <= '9')
                {
                    int end = i + 1, n = 0;
                    while (end < text.Length && text[end] >= '0' && text[end] <= '9' && n < 1000) n = n * 10 + (text[end++] - '0');
                    if (n >= 1 && n <= words.Length) { sb.Append(words[n - 1] ?? ""); i = end - 1; continue; }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        static string LSay(string lang, string key, params string[] words) => LFill(LExp(lang, key), words);

        /// <summary>Territory.FeatureLines, worded from the expected words (the same order, the same conditions: a rename or a re-order there breaks this).</summary>
        static List<string> LLines(Territory t, string lang, bool withSanctuary)
        {
            string S(string key, params string[] w) => LSay(lang, key, w);
            var l = new List<string>();
            if (t.Has(TerritoryFlags.Capturable))
                l.Add(t.IsHeld ? S("ts_feature_outpost_held", t.HolderName.Length > 0 ? t.HolderName : S("ts_feature_unnamed_side")) : S("ts_feature_outpost_unheld"));
            if (t.Has(TerritoryFlags.BuildProtect)) l.Add(S("ts_feature_build"));
            if (t.Has(TerritoryFlags.AccessProtect)) l.Add(S("ts_feature_access"));
            if (t.Has(TerritoryFlags.HarvestProtect)) l.Add(S("ts_feature_harvest"));
            if (t.Has(TerritoryFlags.StructureProtect)) l.Add(S("ts_feature_structure"));
            if (t.Has(TerritoryFlags.NoMonsterSpawns)) l.Add(S("ts_feature_monsters"));
            if (t.Has(TerritoryFlags.RunicBarrier)) l.Add(t.Has(TerritoryFlags.BarrierKeepsOutVisitors) ? S("ts_feature_barrier_visitors") : S("ts_feature_barrier"));
            if (t.Has(TerritoryFlags.NoRaids)) l.Add(S("ts_feature_raids"));
            if (t.Has(TerritoryFlags.AutoCloseDoors)) l.Add(S("ts_feature_doors", TSConfig.AutoCloseDelay.Value.ToString("0.#")));
            if (t.Has(TerritoryFlags.NoSkillLoss)) l.Add(S("ts_feature_skills"));
            if (t.PvP == PvPRule.ForcedOff) l.Add(S("ts_feature_pvp_off"));
            if (t.PvP == PvPRule.ForcedOn) l.Add(S("ts_feature_pvp_on"));
            if (withSanctuary && t.Has(TerritoryFlags.Sanctuary))
            {
                if (!Mathf.Approximately(t.HealthRegen, 1f)) l.Add(S("ts_feature_regen_health", t.HealthRegen.ToString("0.##")));
                if (!Mathf.Approximately(t.StaminaRegen, 1f)) l.Add(S("ts_feature_regen_stamina", t.StaminaRegen.ToString("0.##")));
                if (!Mathf.Approximately(t.EitrRegen, 1f)) l.Add(S("ts_feature_regen_eitr", t.EitrRegen.ToString("0.##")));
                if (t.CarryBonus > 0f) l.Add(S("ts_feature_carry", t.CarryBonus.ToString("0")));
                if (t.ArmorBonus > 0f) l.Add(S("ts_feature_armor", t.ArmorBonus.ToString("0")));
            }
            return l;
        }

        /// <summary>The Sanctuary tooltip as the mod words it: the who-line (a neutral outpost has none), then the rule lines, an outpost's first one the short 'Capturable outpost'.</summary>
        static string LTip(Territory t, string lang)
        {
            var parts = new List<string>();
            if (!t.IsCapturable && !string.IsNullOrEmpty(t.OwnerName)) parts.Add(LSay(lang, "ts_panel_tip_owner", t.OwnerName));
            if (t.IsCapturable && t.IsHeld) parts.Add(LSay(lang, "ts_panel_tip_holder", (t.HolderName.Length > 0 ? t.HolderName : LSay(lang, "ts_panel_unnamed")).Replace("$", "")));
            List<string> lines = LLines(t, lang, false);
            if (t.IsCapturable && lines.Count > 0) lines[0] = LSay(lang, "ts_panel_feature_outpost");
            parts.AddRange(lines);
            return string.Join("\n", parts).TrimEnd('\n');
        }

        // ------------------------------------------------------------------------------------------ a flat JSON reader of this file's own
        static Dictionary<string, string> LJson(string json)
        {
            var d = new Dictionary<string, string>();
            int i = 0;
            if (json.Length > 0 && json[0] == '﻿') i++;
            void Ws() { while (i < json.Length && char.IsWhiteSpace(json[i])) i++; }
            void Want(char c) { if (i >= json.Length || json[i] != c) throw new FormatException($"'{c}' expected at character {i}"); i++; }
            string Str()
            {
                Want('"');
                var sb = new StringBuilder();
                while (true)
                {
                    if (i >= json.Length) throw new FormatException("a string never ends");
                    char c = json[i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (i >= json.Length) throw new FormatException("a string never ends");
                    char e = json[i++];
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
                            if (i + 4 > json.Length) throw new FormatException("a \\u escape is cut short");
                            sb.Append((char)Convert.ToInt32(json.Substring(i, 4), 16));
                            i += 4;
                            break;
                        default: throw new FormatException($"unknown escape \\{e}");
                    }
                }
            }
            Ws();
            Want('{');
            Ws();
            if (i < json.Length && json[i] == '}') { i++; Ws(); if (i < json.Length) throw new FormatException("text after the closing brace"); return d; }
            while (true)
            {
                Ws();
                string key = Str();
                Ws();
                Want(':');
                Ws();
                d[key] = Str();
                Ws();
                if (i < json.Length && json[i] == ',') { i++; continue; }
                Want('}');
                Ws();
                if (i < json.Length) throw new FormatException("text after the closing brace");
                return d;
            }
        }

        static string BepLog()
        {
            try
            {
                using (var fs = new FileStream(Path.Combine(BepInEx.Paths.BepInExRootPath, "LogOutput.log"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var r = new StreamReader(fs, Encoding.UTF8))
                    return r.ReadToEnd();
            }
            catch (Exception e) { return "(LogOutput.log unreadable: " + e.Message + ")"; }
        }

        static string LogLine(string text, string marker)
        {
            int i = text.IndexOf(marker, StringComparison.Ordinal);
            if (i < 0) return $"no '{marker}' line";
            int start = text.LastIndexOf('\n', i) + 1;
            int end = text.IndexOf('\n', i);
            return text.Substring(start, (end < 0 ? text.Length : end) - start).Trim();
        }

        // ------------------------------------------------------------------------------------------ the phase
        IEnumerator PhaseL()
        {
            Localization loc = Localization.instance;
            string was = loc.GetSelectedLanguage();
            ulMade.Clear();
            lKeepId = lPostId = lPlainId = 0;
            try
            {
                yield return Seg("L", "the files and what loaded at boot", LBoot());
                yield return Seg("L", "the territories the words are shown on", LSetup());
                yield return Seg("L", "the ten languages", LLoop());
                yield return Seg("L", "word order, the tooltip's cache, a sentence nobody sent", LAfter());
                yield return Seg("L", "the player's override files", LOverride());
            }
            finally
            {
                try { if (TerritoryPanel.IsOpen) TerritoryPanel.Close(); TerritoryPanel.EndEdit(); } catch { }
                try { Player p = Player.m_localPlayer; if (p != null) Sanctuary.Remove(p); } catch { }
                try { if (loc.GetSelectedLanguage() != was) loc.SetLanguage(was); } catch (Exception e) { Log("L: could not put the language back: " + e.Message); }
                DeleteMade();
            }
            yield return Sec(0.3f);
            Check(loc.GetSelectedLanguage() == was && TSLocalization.Language == was, "L90 the game's language is put back",
                $"the game is in {loc.GetSelectedLanguage()} (it was {was}), the mod's words are in {TSLocalization.Language}");
        }

        // ---- L01-L07
        static IEnumerator LBoot()
        {
            lKeys = TSLocalization.English.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            lRepo.Clear(); lOvr.Clear(); lOvrBroken.Clear(); lOvrFiles.Clear(); lOvrUnknown = 0;
            string dir = Environment.GetEnvironmentVariable("TS_AUTOTEST_TRANSLATIONS");
            var problems = new List<string>();
            foreach (string lang in Langs10)
            {
                string path = string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, lang, LFile);
                if (path == null || !File.Exists(path)) { problems.Add(lang + ": no file"); continue; }
                try { lRepo[lang] = LJson(File.ReadAllText(path, Encoding.UTF8)).GroupBy(kv => kv.Key.TrimStart('$')).ToDictionary(g => g.Key, g => g.Last().Value); }
                catch (Exception e) { problems.Add($"{lang}: {e.Message}"); }
            }
            Check(lRepo.Count == Langs10.Length, "L01 the ten language files of the repo were read (the words every check below compares with)",
                lRepo.Count == Langs10.Length ? $"10 files from {dir}" : $"{lRepo.Count} of 10 from '{dir ?? "(TS_AUTOTEST_TRANSLATIONS not set)"}': {string.Join("; ", problems)}");

            // The player's override files, read the way the mod promises to read them: a language folder, every *.json, a broken file skipped, an unknown
            // or empty value ignored.
            string root = TSLocalization.OverrideDir;
            if (Directory.Exists(root))
                foreach (string d in Directory.GetDirectories(root))
                {
                    string lang = Path.GetFileName(d);
                    foreach (string f in Directory.GetFiles(d, "*.json"))
                    {
                        string label = lang + "/" + Path.GetFileName(f);
                        try
                        {
                            Dictionary<string, string> parsed = LJson(File.ReadAllText(f, Encoding.UTF8));
                            if (!lOvr.TryGetValue(lang, out var words)) lOvr[lang] = words = new Dictionary<string, string>();
                            foreach (var kv in parsed)
                            {
                                string key = kv.Key.TrimStart('$');
                                if (kv.Value.Length == 0) continue;
                                if (!TSLocalization.English.ContainsKey(key)) { lOvrUnknown++; continue; }
                                words[key] = kv.Value;
                            }
                            lOvrFiles.Add(label);
                        }
                        catch (Exception) { lOvrBroken.Add(label); }
                    }
                }
            Log($"L: override files read - good {string.Join(", ", lOvrFiles)}; broken {string.Join(", ", lOvrBroken)}; {lOvrUnknown} unknown key(s)");

            if (lRepo.Count == 0) yield break;

            // L02: the English file is the source for translators, written from the tables.
            if (lRepo.TryGetValue("English", out var en))
            {
                var missing = lKeys.Where(k => !en.ContainsKey(k)).ToList();
                var extra = en.Keys.Where(k => !TSLocalization.English.ContainsKey(k)).ToList();
                var different = lKeys.Where(k => en.TryGetValue(k, out string v) && v != TSLocalization.English[k]).ToList();
                Check(missing.Count == 0 && extra.Count == 0 && different.Count == 0, "L02 the English file is the compiled English, key for key and word for word",
                    $"{lKeys.Count} compiled keys; {missing.Count} missing from the file {string.Join(",", missing.Take(3))}, {extra.Count} unknown in it {string.Join(",", extra.Take(3))}, {different.Count} worded differently {string.Join(",", different.Take(3))}");
            }

            // L03: how much of each file is translated. A gap is a WARN, not a failure of the code: the key shows in English, and it is said.
            var cover = new List<string>();
            var gaps = new List<string>();
            foreach (string lang in Langs10.Where(l => l != "English" && lRepo.ContainsKey(l)))
            {
                int have = lKeys.Count(k => lRepo[lang].TryGetValue(k, out string v) && v.Length > 0);
                int unknown = lRepo[lang].Keys.Count(k => !TSLocalization.English.ContainsKey(k));
                cover.Add($"{lang} {have}/{lKeys.Count}{(unknown > 0 ? $" +{unknown} unknown" : "")}");
                if (have < lKeys.Count || unknown > 0) gaps.Add(lang);
            }
            Result(gaps.Count == 0 ? "PASS" : "WARN", "L03 every language file translates every key and holds no stale key",
                gaps.Count == 0 ? string.Join(", ", cover) : $"{gaps.Count} of {cover.Count} files incomplete (a missing key shows in English): {string.Join(", ", cover)}");

            // L04: what the mod loaded at boot.
            var loaded = TSLocalization.Loaded;
            var wrong = new List<string>();
            var counts = new List<string>();
            foreach (string lang in Langs10.Where(l => lRepo.ContainsKey(l)))
            {
                int expect = lang == "English"
                    ? lKeys.Count
                    : lKeys.Count(k => (lRepo[lang].TryGetValue(k, out string v) && v.Length > 0) || (lOvr.TryGetValue(lang, out var o) && o.ContainsKey(k)));
                loaded.TryGetValue(lang, out int got);
                counts.Add($"{lang} {got}");
                if (!loaded.ContainsKey(lang) || got != expect) wrong.Add($"{lang} {(loaded.ContainsKey(lang) ? got.ToString() : "not loaded")} (want {expect})");
            }
            Check(wrong.Count == 0, "L04 every language loaded exactly the keys its file (and a player's override) has", wrong.Count == 0 ? string.Join(", ", counts) + $" (of {lKeys.Count} keys)" : "wrong: " + string.Join(", ", wrong));

            // L05: a language that exists only as an override file.
            var overrideOnly = lOvr.Keys.Where(l => !Langs10.Contains(l)).ToList();
            if (overrideOnly.Count == 0) NotAssessed("L05 a player's override folder adds a language", "no override-only language folder in the config (the runner writes a Swedish one): " + root);
            else
            {
                var bad = overrideOnly.Where(l => !loaded.TryGetValue(l, out int n) || n != lOvr[l].Count).Select(l => $"{l}: {(loaded.TryGetValue(l, out int n) ? n.ToString() : "not loaded")} (want {lOvr[l].Count})").ToList();
                Check(bad.Count == 0, "L05 a player's override folder adds a language (an unknown key in the same file is ignored, so only its real keys count)",
                    bad.Count == 0 ? string.Join(", ", overrideOnly.Select(l => $"{l} {lOvr[l].Count} key(s)")) : string.Join("; ", bad));
            }

            // L06 / L07: what the mod said about the files at boot.
            string bep = BepLog();
            if (lOvrBroken.Count == 0) NotAssessed("L06 a broken override file is a warning, never an error", "no broken file in the override folder (the runner writes French/broken.json)");
            else
            {
                var notWarned = new List<string>();
                foreach (string label in lOvrBroken)
                {
                    string line = LogLine(bep, label + " skipped");
                    if (!line.StartsWith("[Warning", StringComparison.Ordinal)) notWarned.Add($"{label}: {line}");
                }
                bool asError = lOvrBroken.Any(label => Regex.IsMatch(bep, @"\[(Error|Fatal)[^\n]*" + Regex.Escape(label)));
                Check(notWarned.Count == 0 && !asError, "L06 a broken override file is a warning in the log, never an error, and the game carries on",
                    notWarned.Count == 0 && !asError ? string.Join(" | ", lOvrBroken.Select(label => LogLine(bep, label + " skipped"))) : $"not a Warning line: {string.Join(" | ", notWarned)}; logged as an error: {asError}");
            }
            string namesLine = LogLine(bep, "Localization: " + loaded.Count + " languages");
            Check(namesLine.Contains("Localization: " + loaded.Count + " languages (") && namesLine.Contains("of " + lKeys.Count + " tokens"), "L07 the log names the languages and the number of keys",
                namesLine);
            if (lOvrUnknown > 0)
            {
                string unk = LogLine(bep, "unknown key(s) ignored");
                Check(unk.StartsWith("[Warning", StringComparison.Ordinal), "L07b an unknown key in an override file is a warning in the log", unk);
            }
        }

        // ---- L10
        static IEnumerator LSetup()
        {
            yield return WaitFor(() => TerritoryClient.HasSnapshot, 20f);
            yield return FreeGround();
            if (!siteOk) { Check(false, "L10 open ground for the territories the words are shown on", "none found"); yield break; }

            Territory keep = Record("L-Keep", siteAt, 30f, PvPRule.ForcedOff,
                TerritoryFlags.BuildProtect | TerritoryFlags.AccessProtect | TerritoryFlags.HarvestProtect | TerritoryFlags.StructureProtect | TerritoryFlags.NoMonsterSpawns |
                TerritoryFlags.RunicBarrier | TerritoryFlags.NoRaids | TerritoryFlags.AutoCloseDoors | TerritoryFlags.NoSkillLoss | TerritoryFlags.Sanctuary |
                TerritoryFlags.Announce | TerritoryFlags.ShowOnMap | TerritoryFlags.ShowBorder);
            keep.HealthRegen = 1.5f; keep.StaminaRegen = 2f; keep.EitrRegen = 1.25f; keep.CarryBonus = 100f; keep.ArmorBonus = 5f;
            yield return MakeTerritory(keep);
            lKeepId = madeId;

            Territory post = Record("L-Post", siteAt + new Vector3(100f, 0f, 0f), 25f, PvPRule.Unchanged,
                TerritoryFlags.Capturable | TerritoryFlags.BuildProtect | TerritoryFlags.AccessProtect | TerritoryFlags.Sanctuary | TerritoryFlags.Announce | TerritoryFlags.ShowOnMap | TerritoryFlags.ShowBorder);
            post.HealthRegen = 1.5f;
            yield return MakeTerritory(post);
            lPostId = madeId;

            yield return MakeTerritory(Record("", siteAt + new Vector3(0f, 0f, 100f), 20f, PvPRule.Unchanged, TerritoryFlags.Announce | TerritoryFlags.ShowOnMap));
            lPlainId = madeId;

            yield return MoveTo(siteAt);
            yield return WaitFor(() => Presence.Current != null && Presence.Current.Id == lKeepId, 8f);
            Territory k = TerritoryIndex.Find(lKeepId), o = TerritoryIndex.Find(lPostId), u = TerritoryIndex.Find(lPlainId);
            Check(k != null && o != null, "L10 the territories the words are shown on exist: a keep with every sort of rule, a neutral outpost",
                $"keep #{lKeepId} {(k != null ? k.Flags.ToString() : "-")}, PvP {(k != null ? k.PvP.ToString() : "-")}; post #{lPostId} {(o != null ? o.Flags.ToString() : "-")}; refusal: {madeWhy}");
            Result(u != null ? "PASS" : "WARN", "L10b an unnamed territory exists (its name is words: 'Territory N' in the player's language)", u != null ? $"#{lPlainId}" : $"the server did not make it: {madeWhy}");
        }

        // ---- L11-L20, once per language
        static IEnumerator LLoop()
        {
            Localization loc = Localization.instance;
            Player me = Player.m_localPlayer;
            Territory keep = TerritoryIndex.Find(lKeepId), post = TerritoryIndex.Find(lPostId), plain = TerritoryIndex.Find(lPlainId);
            float autoClose = TSConfig.AutoCloseDelay.Value;

            GameObject guardPrefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab("TS_TerritoryGuard") : null;
            Humanoid guard = guardPrefab != null ? guardPrefab.GetComponent<Humanoid>() : null;
            Check(guard != null && guard.m_name == "$ts_guard_name", "L11 the guard's name is the token $ts_guard_name, so the game words it in the player's language",
                guard != null ? $"m_name '{guard.m_name}'" : "the TS_TerritoryGuard prefab is not in this game");

            if (keep != null) { TerritoryPanel._tab = TerritoryPanel.Tab.Here; TerritoryPanel.Open(); }
            string[] tabKeys = { "ts_panel_tab_here", "ts_panel_tab_all", "ts_panel_tab_rules", "ts_panel_tab_members", "ts_panel_tab_place" };

            foreach (string lang in Langs10)
            {
                if (!lRepo.ContainsKey(lang)) { NotAssessed($"L12 {lang}: every word", $"the repo's file for {lang} was not read (L01)"); continue; }
                loc.SetLanguage(lang);
                yield return Sec(0.5f);

                // L12 / L13: every key, both ways it is shown.
                var bad12 = new List<string>();
                var bad13 = new List<string>();
                foreach (string key in lKeys)
                {
                    string exp = LExp(lang, key);
                    string own = TSLocalization.L(key);
                    string game = loc.Localize("$" + key);
                    if (own != exp) bad12.Add($"{key}: L '{own}' want '{exp}'");
                    if (game != exp) bad13.Add($"{key}: Localize '{game}' want '{exp}'");
                }
                Check(bad12.Count == 0 && TSLocalization.Language == lang, $"L12 {lang}: every key through TSLocalization.L is the repo's word",
                    bad12.Count == 0 ? $"{lKeys.Count} of {lKeys.Count} keys (the mod's words are in {TSLocalization.Language})" : $"{bad12.Count} of {lKeys.Count} wrong (mod language {TSLocalization.Language}): {string.Join(" || ", bad12.Take(4))}");
                Check(bad13.Count == 0, $"L13 {lang}: every key through the game's own dictionary (Localize) is the repo's word",
                    bad13.Count == 0 ? $"{lKeys.Count} of {lKeys.Count} keys" : $"{bad13.Count} of {lKeys.Count} wrong: {string.Join(" || ", bad13.Take(4))}");

                // L14: a sentence with $1 $2.
                string two = TSLocalization.L("ts_wire_deleted", "7", "Keep");
                string twoWant = LSay(lang, "ts_wire_deleted", "7", "Keep");
                Check(two == twoWant && two.Contains("7") && two.Contains("Keep") && !two.Contains("$"), $"L14 {lang}: a sentence with $1 $2 is filled in, in the language's order, nothing left over", $"'{two}' (want '{twoWant}')");

                // L15: the server's English, three real sentences, back in the language.
                string[] sent =
                {
                    WireText.Say("ts_wire_deleted", "7", "Keep"),
                    WireText.Say("ts_wire_pvp_saved_choose"),
                    WireText.Say("ts_wire_moved", "7", "Keep", "40 m circle")
                };
                string[] want = { LSay(lang, "ts_wire_deleted", "7", "Keep"), LSay(lang, "ts_wire_pvp_saved_choose"), LSay(lang, "ts_wire_moved", "7", "Keep", "40 m circle") };
                var shown = sent.Select(TSLocalization.FromWire).ToArray();
                Check(shown.SequenceEqual(want), $"L15 {lang}: the server's three English sentences are shown in the language", string.Join(" | ", shown.Select((s, i) => s == want[i] ? $"'{s}'" : $"'{s}' (want '{want[i]}')")));

                // L16: the feature lines, the outpost card, an unnamed territory.
                if (keep != null && post != null)
                {
                    List<string> got = keep.FeatureLines(autoClose, TSLocalization.L).ToList();
                    List<string> exp = LLines(keep, lang, true);
                    List<string> cardGot = PanelMath.CardFeatureLines(post, autoClose, TSLocalization.L);
                    List<string> cardExp = LLines(post, lang, true);
                    if (cardExp.Count > 0) cardExp[0] = LSay(lang, "ts_panel_feature_outpost");
                    string plainGot = plain != null ? plain.NameFor(TSLocalization.L) : "(no unnamed territory)", plainExp = plain != null ? LSay(lang, "ts_feature_territory_n", plain.Id.ToString()) : plainGot;
                    Check(got.SequenceEqual(exp) && cardGot.SequenceEqual(cardExp) && plainGot == plainExp, $"L16 {lang}: a territory's feature lines, an outpost's card lines and an unnamed territory's name follow the language",
                        $"keep {got.Count} line(s){(got.SequenceEqual(exp) ? "" : " WRONG: " + string.Join(" / ", got.Where((g, i) => i >= exp.Count || g != exp[i]).Take(2)) + " (want " + string.Join(" / ", exp.Where((g, i) => i >= got.Count || g != got[i]).Take(2)) + ")")}; " +
                        $"post card {cardGot.Count} line(s){(cardGot.SequenceEqual(cardExp) ? "" : " WRONG: " + string.Join(" / ", cardGot.Take(2)) + " (want " + string.Join(" / ", cardExp.Take(2)) + ")")}; unnamed '{plainGot}' (want '{plainExp}')");

                    // L17: the Sanctuary tooltip, the function's answer and the effect's own.
                    string tipKeep = Sanctuary.Tooltip(keep), tipKeepWant = LTip(keep, lang);
                    string tipPost = Sanctuary.Tooltip(post), tipPostWant = LTip(post, lang);
                    string effect = null;
                    if (me != null)
                    {
                        Sanctuary.Apply(me, keep);
                        effect = (me.GetSEMan().GetStatusEffect(Sanctuary.Hash) as SE_Stats)?.m_tooltip;
                    }
                    Check(tipKeep == tipKeepWant && tipPost == tipPostWant && effect == tipKeepWant, $"L17 {lang}: the Sanctuary tooltip (keep, outpost, and the status effect's own text) follows the language",
                        $"keep {(tipKeep == tipKeepWant ? "ok" : $"'{tipKeep.Replace("\n", " / ")}' want '{tipKeepWant.Replace("\n", " / ")}'")}; post {(tipPost == tipPostWant ? "ok" : $"'{tipPost.Replace("\n", " / ")}' want '{tipPostWant.Replace("\n", " / ")}'")}; effect {(effect == null ? "none" : effect == tipKeepWant ? "ok" : "'" + effect.Replace("\n", " / ") + "'")}");
                }
                else NotAssessed($"L16 {lang}: the feature lines, the card, the tooltip", "the territories of L10 are not in the list");

                // L18: the guard's name.
                if (guard != null)
                {
                    string name = loc.Localize(guard.m_name);
                    string nameWant = LExp(lang, "ts_guard_name");
                    Check(name == nameWant && !LMissing.IsMatch(name), $"L18 {lang}: the guard's name resolves in the language and no [token] is left", $"'{name}' (want '{nameWant}')");
                }

                // L19: the widest row of the panel (its tabs), in the panel's own button style, against the window's body.
                if (keep != null && TerritoryPanel.IsOpen)
                {
                    float need = 0f, avail = 0f;
                    string failed = null;
                    yield return InGui(() =>
                    {
                        GUIStyle btn = TerritoryPanel._btn;
                        if (btn == null) throw new InvalidOperationException("the panel's button style is not built");
                        float sum = 0f;
                        foreach (string key in tabKeys) sum += btn.CalcSize(new GUIContent(TSLocalization.L(key))).x;
                        need = sum + (tabKeys.Length - 1) * TerritoryPanel.Gap;
                        Rect w = TerritoryPanel.Win.Rect;
                        avail = GiltFrameTheme.Body(new Rect(0f, 0f, w.width, w.height)).width;
                    });
                    if (!guiRan) failed = guiError != null ? guiError.Message : "no OnGUI pass came within 4 s";
                    if (failed != null) NotAssessed($"L19 {lang}: the panel's tab row fits", "could not measure: " + failed);
                    else Check(need <= avail, $"L19 {lang}: the panel's five tabs fit on one row of the window", $"the buttons need {need:0} px with their gaps, the window's body is {avail:0} px wide; '{string.Join("' '", tabKeys.Select(k => TSLocalization.L(k)))}'");
                }

                // L20: the panel photographed in the scripts that are hardest to draw.
                if (LShotLangs.Contains(lang) && keep != null && TerritoryPanel.IsOpen)
                {
                    TerritoryPanel._tab = TerritoryPanel.Tab.Here;
                    yield return Sec(0.5f);
                    yield return Shot($"L-{lang}-panel-here");
                    TerritoryPanel.BeginEdit(TerritoryIndex.Find(lKeepId), -1);
                    TerritoryPanel._tab = TerritoryPanel.Tab.Rules;
                    yield return Sec(0.8f);
                    yield return Shot($"L-{lang}-panel-rules");
                    TerritoryPanel.EndEdit();
                    TerritoryPanel._tab = TerritoryPanel.Tab.Here;
                    Result("INFO", $"L20 {lang}: the panel's font", LFont(lang));
                }
            }
            if (TerritoryPanel.IsOpen) TerritoryPanel.Close();
        }

        /// <summary>Which font the panel draws with and whether it reports every glyph of the language's words. A dynamic font may still draw a glyph it reports missing (the OS fills it in): the screenshots decide.</summary>
        static string LFont(string lang)
        {
            try
            {
                Font font = TerritoryPanel._btn?.font ?? GiltFrameTheme.Value?.font ?? GUI.skin?.font;
                if (font == null) return "no font on the panel's style, the theme or the skin";
                string all = string.Concat(lKeys.Select(k => LExp(lang, k)));
                font.RequestCharactersInTexture(all, 13);
                char[] missing = all.Where(c => !char.IsWhiteSpace(c) && !font.HasCharacter(c)).Distinct().Take(12).ToArray();
                return $"{font.name} (dynamic {font.dynamic}): {(missing.Length == 0 ? "reports every glyph" : $"reports {missing.Length}+ missing: {new string(missing)}")}; look at the screenshots";
            }
            catch (Exception e) { return "font check threw: " + e.Message; }
        }

        // ---- L30-L32
        static IEnumerator LAfter()
        {
            Localization loc = Localization.instance;
            Territory keep = TerritoryIndex.Find(lKeepId);

            // L30: two languages that put $1 and $2 in a different order. Looked for in the files as they are, so it needs no luck of what is translated.
            string pairKey = null, langA = null, langB = null;
            foreach (string key in lKeys.Where(k => TSLocalization.English[k].Contains("$1") && TSLocalization.English[k].Contains("$2")))
            {
                string first = null, second = null;
                foreach (string lang in Langs10)
                {
                    if (!lRepo.ContainsKey(lang)) continue;
                    bool real = (lang != "English" && lRepo[lang].TryGetValue(key, out string v) && v.Length > 0) || (lOvr.TryGetValue(lang, out var o) && o.ContainsKey(key));
                    if (!real && lang != "English") continue;
                    string text = LExp(lang, key);
                    int a = text.IndexOf("$1", StringComparison.Ordinal), b = text.IndexOf("$2", StringComparison.Ordinal);
                    if (a < 0 || b < 0) continue;
                    if (a < b && first == null) first = lang;
                    if (a > b && second == null) second = lang;
                }
                if (first != null && second != null) { pairKey = key; langA = first; langB = second; break; }
            }
            if (pairKey == null)
                NotAssessed("L30 two languages order $1 and $2 differently", $"no key in the repo files as they are puts $1 and $2 in a different order in two languages ({lRepo.Count(kv => kv.Key != "English" && kv.Value.Count > 0)} non-English files hold words)");
            else
            {
                loc.SetLanguage(langA);
                yield return Sec(0.3f);
                string a = TSLocalization.L(pairKey, "AAA", "BBB");
                loc.SetLanguage(langB);
                yield return Sec(0.3f);
                string b = TSLocalization.L(pairKey, "AAA", "BBB");
                bool aOrder = a.IndexOf("AAA", StringComparison.Ordinal) < a.IndexOf("BBB", StringComparison.Ordinal);
                bool bOrder = b.IndexOf("AAA", StringComparison.Ordinal) > b.IndexOf("BBB", StringComparison.Ordinal);
                Check(a == LSay(langA, pairKey, "AAA", "BBB") && b == LSay(langB, pairKey, "AAA", "BBB") && aOrder && bOrder && !a.Contains("$") && !b.Contains("$"),
                    $"L30 {pairKey}: {langA} puts $1 before $2 and {langB} after it, and each reads in its own order", $"{langA} '{a}'; {langB} '{b}'");
            }

            // L31: the tooltip's cache is keyed on the language: the same record, asked again after a switch with nothing asked in between, must change.
            if (keep == null) NotAssessed("L31 the Sanctuary tooltip is rebuilt on a language switch", "no keep (L10)");
            else
            {
                string langFrom = null, langTo = null;
                foreach (string x in Langs10) foreach (string y in Langs10)
                    if (langFrom == null && x != y && lRepo.ContainsKey(x) && lRepo.ContainsKey(y) && LTip(keep, x) != LTip(keep, y)) { langFrom = x; langTo = y; }
                if (langFrom == null) NotAssessed("L31 the Sanctuary tooltip is rebuilt on a language switch", "no two languages word the keep's tooltip differently in the files as they are");
                else
                {
                    loc.SetLanguage(langFrom);
                    yield return Sec(0.3f);
                    string t1 = Sanctuary.Tooltip(keep);
                    loc.SetLanguage(langTo);
                    yield return Sec(0.3f);
                    string t2 = Sanctuary.Tooltip(keep);
                    Check(t1 == LTip(keep, langFrom) && t2 == LTip(keep, langTo) && t1 != t2, $"L31 the same record's Sanctuary tooltip is rebuilt on a switch from {langFrom} to {langTo}",
                        $"{langFrom}: '{t1.Replace("\n", " / ")}'; {langTo}: '{t2.Replace("\n", " / ")}'");
                }
            }

            // L32: a sentence the server never sent comes back as it was.
            loc.SetLanguage("German");
            yield return Sec(0.3f);
            const string unknown = "A sentence the server never sent.";
            string back = TSLocalization.FromWire(unknown);
            Check(back == unknown && TSLocalization.FromWire("") == "" && TSLocalization.FromWire(null) == null, "L32 a sentence no template made is shown as sent (and an empty one stays empty)", $"'{back}'");
        }

        // ---- L40
        static IEnumerator LOverride()
        {
            Localization loc = Localization.instance;
            if (lOvr.Count == 0 || lOvr.Values.All(d => d.Count == 0)) { NotAssessed("L40 an override file wins key by key", "no usable override file in the config folder (the runner writes German/override.json and Swedish/test.json)"); yield break; }

            var bad = new List<string>();
            int checkedKeys = 0;
            foreach (string lang in lOvr.Keys.Where(l => lOvr[l].Count > 0).ToList())
            {
                loc.SetLanguage(lang);
                yield return Sec(0.3f);
                foreach (var kv in lOvr[lang])
                {
                    checkedKeys++;
                    string own = TSLocalization.L(kv.Key);
                    string game = loc.Localize("$" + kv.Key);
                    // the word it wins over: the language's own file, else English
                    string under = lang != "English" && lRepo.TryGetValue(lang, out var f) && f.TryGetValue(kv.Key, out string fv) && fv.Length > 0 ? fv : (lRepo.TryGetValue("English", out var en) && en.TryGetValue(kv.Key, out string ev) ? ev : TSLocalization.English[kv.Key]);
                    if (own != kv.Value || game != kv.Value) bad.Add($"{lang}/{kv.Key}: L '{own}', Localize '{game}', want '{kv.Value}'");
                    else if (kv.Value == under) bad.Add($"{lang}/{kv.Key}: the override is the same word as the file's ('{under}'), so a win cannot be told from a loss");
                }
            }
            Check(bad.Count == 0 && checkedKeys > 0, "L40 a player's override file wins, key by key, over the language's file and over English", bad.Count == 0 ? $"{checkedKeys} override key(s) in {lOvr.Count(kv => kv.Value.Count > 0)} language(s) show the override, both ways" : string.Join(" || ", bad.Take(4)));

            // A language that is only an override: the keys it lacks are English, an unknown key is ignored.
            string only = lOvr.Keys.FirstOrDefault(l => !Langs10.Contains(l) && lOvr[l].Count > 0);
            if (only == null) NotAssessed("L41 a key an override-only language lacks is shown in English; an unknown key is ignored", "no override-only language folder");
            else
            {
                loc.SetLanguage(only);
                yield return Sec(0.3f);
                string lacks = lKeys.FirstOrDefault(k => !lOvr[only].ContainsKey(k));
                string ownLacks = TSLocalization.L(lacks), gameLacks = loc.Localize("$" + lacks);
                string english = TSLocalization.En(lacks);
                // a key that is in the file but is not one of ours
                string unknownKey = null;
                foreach (string f in Directory.GetFiles(Path.Combine(TSLocalization.OverrideDir, only), "*.json"))
                    try { unknownKey = unknownKey ?? LJson(File.ReadAllText(f, Encoding.UTF8)).Keys.FirstOrDefault(k => !TSLocalization.English.ContainsKey(k.TrimStart('$'))); } catch { }
                bool ignored = unknownKey == null || (!TSLocalization.Languages[only].ContainsKey(unknownKey) && TSLocalization.L(unknownKey) == unknownKey);
                Check(ownLacks == LExp("English", lacks) && gameLacks == ownLacks && ignored, $"L41 {only} (an override file only): a key it lacks is shown in English, and an unknown key in the file is ignored",
                    $"'{lacks}' reads '{ownLacks}' (English '{english}'); unknown key '{unknownKey ?? "(none in the file)"}' {(ignored ? "ignored" : "WAS TAKEN")}");
            }
        }
    }
}
