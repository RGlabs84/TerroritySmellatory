using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerroritySmellatory
{
    /// <summary>One place a posted guard stands: which part of the territory it serves, where, and the way it faces (out).</summary>
    internal readonly struct GuardPost
    {
        /// <summary>The post's number in its territory, 0 up: the key a guard's ZDO carries (Guards.PostKey).</summary>
        public readonly int Index;

        /// <summary>The part of the territory it stands in (0 = the first).</summary>
        public readonly int Part;

        public readonly float X;
        public readonly float Z;

        /// <summary>Degrees about Y; 0 faces +Z. Out from the part's middle.</summary>
        public readonly float Yaw;

        public GuardPost(int index, int part, float x, float z, float yaw)
        {
            Index = index;
            Part = part;
            X = x;
            Z = z;
            Yaw = yaw;
        }
    }

    // THE GUARDS RULE, THE DECISIONS (0.5.0). Rules/Guards.cs is the part that touches the game; what it decides is here,
    // pure, and checked off-game (tests/GuardTests.cs): where a territory's guards stand, whether a chat line calls them,
    // and what each one is called. Ported from ValtimaOnline's town guards (Npcs/ValtimaGuard.cs, Npcs/GuardCalls.cs),
    // where a guard's post came from UO's town gates; a territory has no gates, so its posts are a ring round the
    // middle of each part.
    internal static class GuardMath
    {
        /// <summary>A post is this share of the way from a part's middle to its edge (along that axis).</summary>
        internal const float RingShare = 0.4f;

        /// <summary>Never further than this from the middle: a big territory's guards stay where its heart is.</summary>
        internal const float RingMax = 12f;

        /// <summary>Never nearer than this to the middle, so two guards do not stand in each other...</summary>
        internal const float RingMin = 1.5f;

        /// <summary>...unless the part is so small that this share of its half-extent is less: a post always stands inside.</summary>
        internal const float RingInside = 0.8f;

        /// <summary>
        /// Where a territory's posted guards stand: <paramref name="perPart"/> in each part, in order of the parts, until
        /// <paramref name="max"/> are placed. In each part they are spread evenly round an ellipse inside it (a circle for a circle
        /// or a square), turned with the part, starting 45 degrees off its own +Z so two guards stand on a diagonal rather than
        /// on an axis, each facing out from the middle. The same territory always gives the same posts, so the server can tell a
        /// guard that stands where it should from one whose territory moved (Guards.Reconcile).
        /// </summary>
        internal static List<GuardPost> Posts(Territory t, int perPart, int max)
        {
            var posts = new List<GuardPost>();
            if (t == null || perPart <= 0 || max <= 0) return posts;
            for (int p = 0; p < t.PartCount && posts.Count < max; p++)
            {
                TerritoryShape s = t.GetPart(p);
                if (s.IsEmpty) continue;
                float rx = Ring(s.HalfX), rz = Ring(s.HalfZ);
                for (int i = 0; i < perPart && posts.Count < max; i++)
                {
                    float a = (45f + 360f * i / perPart) * Mathf.Deg2Rad;
                    var local = new Vector3(rx * Mathf.Sin(a), 0f, rz * Mathf.Cos(a));
                    // A circle's yaw is held at 0 (TerritoryShape), so this is the same turn Contains and the outline use.
                    Vector3 world = Quaternion.Euler(0f, s.Yaw, 0f) * local;
                    float yaw = Mathf.Atan2(world.x, world.z) * Mathf.Rad2Deg;
                    posts.Add(new GuardPost(posts.Count, p, s.CenterX + world.x, s.CenterZ + world.z, yaw));
                }
            }
            return posts;
        }

        private static float Ring(float half) => Mathf.Min(Mathf.Clamp(half * RingShare, RingMin, RingMax), half * RingInside);

        // ---- a post in the water (0.5.2) ---------------------------------------------------------------------------------------------
        // A ring post can land in a harbour or a lake: a part drawn over a quay has its middle, and so its ring, in the water (New Dawn's
        // The Nook, 2026-11-20). Rather than post nobody there, the guard stands on the nearest dry ground inside the same part.

        /// <summary>A post moved off the water may go this share of the way to its part's edge (along each axis): still inside.</summary>
        internal const float DryReach = 0.9f;

        /// <summary>The search steps: this many rings (DryReach / DryRings apart) of DrySpokes spots each.</summary>
        internal const int DryRings = 18, DrySpokes = 24;

        /// <summary>A moved post keeps at least this far from every other post of its territory.</summary>
        internal const float DrySpacing = 2f;

        /// <summary>
        /// Where a post's guard stands: the post itself when <paramref name="isDry"/> says its spot is dry ground, otherwise the
        /// dry spot inside the same part that is nearest to it, at least <see cref="DrySpacing"/> from every post in
        /// <paramref name="taken"/>, facing out from the part's middle. False when the part has no such spot. The search is a
        /// fixed grid in the part's own frame, tried nearest first with a fixed tie order, so the same territory over the same
        /// ground always gives the same spot: the server compares it every few seconds (Guards.Reconcile, SamePost).
        /// </summary>
        internal static bool TryDry(TerritoryShape s, GuardPost p, Func<float, float, bool> isDry, IList<GuardPost> taken, out GuardPost dry)
        {
            dry = p;
            if (isDry == null || isDry(p.X, p.Z)) return true;
            if (s.IsEmpty) return false;

            var spots = new List<(float d2, int order, float x, float z, float yaw)>(DryRings * DrySpokes);
            Quaternion turn = Quaternion.Euler(0f, s.Yaw, 0f);
            int order = 0;
            for (int ring = 1; ring <= DryRings; ring++)
            {
                float share = DryReach * ring / DryRings;
                for (int spoke = 0; spoke < DrySpokes; spoke++, order++)
                {
                    float a = 360f * spoke / DrySpokes * Mathf.Deg2Rad;
                    Vector3 world = turn * new Vector3(s.HalfX * share * Mathf.Sin(a), 0f, s.HalfZ * share * Mathf.Cos(a));
                    float x = s.CenterX + world.x, z = s.CenterZ + world.z;
                    float dx = x - p.X, dz = z - p.Z;
                    spots.Add((dx * dx + dz * dz, order, x, z, Mathf.Atan2(world.x, world.z) * Mathf.Rad2Deg));
                }
            }
            spots.Sort((a, b) => a.d2 != b.d2 ? a.d2.CompareTo(b.d2) : a.order.CompareTo(b.order));

            foreach (var spot in spots)
            {
                if (!isDry(spot.x, spot.z) || Crowded(spot.x, spot.z, taken)) continue;
                dry = new GuardPost(p.Index, p.Part, spot.x, spot.z, spot.yaw);
                return true;
            }
            return false;
        }

        private static bool Crowded(float x, float z, IList<GuardPost> taken)
        {
            if (taken == null) return false;
            foreach (GuardPost o in taken)
            {
                float dx = o.X - x, dz = o.Z - z;
                if (dx * dx + dz * dz < DrySpacing * DrySpacing) return true;
            }
            return false;
        }

        /// <summary>
        /// Does this chat line call the guards? A call word as a whole word, in any case: "Guards!", "help, guards" - not
        /// "safeguards". <paramref name="words"/> is the client's GuardCallWords: comma, semicolon or space separated.
        /// </summary>
        internal static bool ContainsCall(string text, string words)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(words)) return false;
            string[] calls = words.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);
            if (calls.Length == 0) return false;
            foreach (string token in text.Split(TextSeparators, StringSplitOptions.RemoveEmptyEntries))
                foreach (string w in calls)
                    if (string.Equals(token, w, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The first call word, for the panel's hint; "" when there is none.</summary>
        internal static string FirstWord(string words)
        {
            if (string.IsNullOrEmpty(words)) return "";
            string[] calls = words.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);
            return calls.Length > 0 ? calls[0] : "";
        }

        private static readonly char[] WordSeparators = { ',', ';', ' ' };
        private static readonly char[] TextSeparators = { ' ', ',', '.', '!', '?', ';', ':', '\n', '\t', '"', '\'', '(', ')' };

        private static readonly string[] MaleNames =
        {
            "Arnbjorn", "Bersi", "Eyvind", "Geirmund", "Ingolf", "Ketil", "Leif", "Njal", "Sigtrygg", "Ulfar", "Yngvar", "Hrafn",
        };

        private static readonly string[] FemaleNames =
        {
            "Dagny", "Freydis", "Hallbera", "Jorunn", "Oddny", "Ragna", "Thorgerd", "Vigdis", "Astrid", "Gudrun", "Sigrid", "Ylva",
        };

        /// <summary>
        /// A posted guard's look and first name: the same for the same post of the same territory, on every machine and after every
        /// restart. About one in three is a woman (ValtimaOnline's town guards: guard_warrior_f beside the pilot guard, guard_v2).
        /// </summary>
        internal static void LookFor(int territoryId, int post, out bool female, out string name)
        {
            uint h = Mix((uint)territoryId, (uint)(post + 1));
            female = h % 3u == 0u;
            string[] names = female ? FemaleNames : MaleNames;
            name = names[(int)((h >> 8) % (uint)names.Length)];
        }

        /// <summary>A called guard's look and name, from any seed (the server's clock when it was called).</summary>
        internal static void LookFor(uint seed, out bool female, out string name) => LookFor(unchecked((int)seed), -7, out female, out name);

        private static uint Mix(uint a, uint b)
        {
            unchecked
            {
                uint h = a * 2654435761u ^ b * 40503u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return h;
            }
        }

        /// <summary>A guard is never seen called anything longer than this, however long its territory's name.</summary>
        internal const int MaxTitleTerritory = 32;

        /// <summary>"guard of Hrafnborg"; just "guard" when the territory has no name to give. English.</summary>
        internal static string Title(string territoryName) => Title(territoryName, TSLocalization.RuleEnglish);

        /// <summary>The same title in the player's language. The territory's name is cut to <see cref="MaxTitleTerritory"/> characters first, whatever the language.</summary>
        internal static string Title(string territoryName, TextSay say)
        {
            string n = (territoryName ?? "").Trim();
            if (n.Length == 0) return say("ts_guard_title");
            if (n.Length > MaxTitleTerritory) n = n.Substring(0, MaxTitleTerritory - 3).TrimEnd() + "...";
            return say("ts_guard_title_of", n);
        }

        // ── what a guard says (0.7.0, 9L). A guard SPEAKS in each player's own language; what it writes into its ZDO for other games to show is still
        // the English sentence (see AnswerKeyOf), so a 0.6.0 game reads it and a 0.7.0 game words it again for its own player.

        /// <summary>The four answers a guard shouts when it is sent against a threat, as keys of TSLocalization.RulesRows.</summary>
        internal static readonly string[] AnswerKeys =
        {
            "ts_guard_answer_coming", "ts_guard_answer_hold_on", "ts_guard_answer_stand_back", "ts_guard_answer_to_arms",
        };

        /// <summary>Which answer a seed picks. Any seed, negative included.</summary>
        internal static string AnswerKey(int seed)
        {
            int n = AnswerKeys.Length;
            return AnswerKeys[((seed % n) + n) % n];
        }

        /// <summary>
        /// The answer an English sentence from a guard's ZDO is, or null when it is no answer this build knows (an older server's sentence, a
        /// word of somebody's own): the one place the English on the wire is matched back to a key.
        /// </summary>
        internal static string AnswerKeyOf(string english)
        {
            if (string.IsNullOrEmpty(english)) return null;
            foreach (string key in AnswerKeys)
                if (string.Equals(TSLocalization.RuleEnglish(key), english, StringComparison.Ordinal)) return key;
            return null;
        }

        /// <summary>
        /// The five things a guard says when a player talks to it, in the player's language. <paramref name="seed"/> is any non-negative number
        /// (it picks the line); the sixth line has two forms, with the call word and without. <paramref name="territory"/> and
        /// <paramref name="callWord"/> are words of somebody's typing: the territory's name is clean already (Territory.CleanName), and the
        /// call word has any '$' dropped here, because a guard's speech goes through the game's Localize.
        /// </summary>
        internal static string TalkLine(int seed, string territory, string callWord, TextSay say)
        {
            string place = string.IsNullOrEmpty(territory) ? say("ts_guard_these_lands") : territory;
            string word = (callWord ?? "").Replace("$", "");
            switch (Math.Abs(seed % 5))
            {
                case 0: return say("ts_guard_talk_quiet", place);
                case 1: return say("ts_guard_talk_blade", place);
                case 2: return word.Length > 0 ? say("ts_guard_talk_call", word) : say("ts_guard_talk_watching");
                case 3: return say("ts_guard_talk_post");
                default: return say("ts_guard_talk_woods");
            }
        }

        /// <summary>
        /// Is a posted guard still where its territory wants it? Off its post's spot by more than this (metres, across the
        /// ground) and the server takes it away and posts a new one: the territory was moved or reshaped. Generous, because
        /// the post's spot is what is compared (the ZDO key), not where the guard happens to stand.
        /// </summary>
        internal const float MovedSlack = 0.5f;

        internal static bool SamePost(GuardPost want, float x, float z) =>
            Mathf.Abs(want.X - x) <= MovedSlack && Mathf.Abs(want.Z - z) <= MovedSlack;
    }
}
