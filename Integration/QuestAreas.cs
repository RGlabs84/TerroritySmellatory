using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Newtonsoft.Json.Linq;

namespace TerroritySmellatory
{
    /// <summary>
    /// 0.7.3: the territories handed to QuestyMcTreasureface (assembly QuestMod, guid wubarrk.questymctreasureface) through
    /// <c>QuestMod.QuestingQuestAPI.RegisterAreas(string owner, string areasJson)</c>, its 46th contract line (the quest mod's
    /// docs/QUESTINGQUEST-API.md, section 14). Quests work without this: a quest set no area maps is offered by every giver of its job.
    /// A territory whose name slugs to a quest set's name (the territory "The Nook" and the set "the-nook") NARROWS that set to the
    /// territory's ground. The server's quest-sets.json wins a clash, and a circle for a set no quest uses is left out by the quest mod.
    /// </summary>
    /// <remarks>
    /// EVERYTHING HERE IS PURE (no Unity, no BepInEx), so the off-game harness runs it whole (tests/QuestAreasTests.cs). The game glue,
    /// finding the quest mod and ticking this on the server, is Integration/QuestBridge.cs.
    ///
    /// SOFT DEPENDENCY BY REFLECTION. No assembly reference and no BepInDependency: without the quest mod <see cref="Link.Find"/> answers
    /// null, the sync never calls anything and nothing is logged as a fault.
    ///
    /// ONE CIRCLE PER PART. The quest mod knows circles only. A territory part is a circle, a square or a rotated box; each is sent as
    /// the smallest circle that holds it (<see cref="TerritoryShape.OuterRadius"/>), so nobody standing in a territory is ever outside
    /// its circle. A multi-part territory sends one circle per part, all under its one set (the quest mod: "a set may have several
    /// circles"). Sub-territories and outposts are territories of their own, with their own names, and are sent the same way.
    /// </remarks>
    internal static class QuestAreas
    {
        /// <summary>The owner name the quest mod files these areas under. A second call under it REPLACES the first.</summary>
        internal const string Owner = "TerroritySmellatory";

        /// <summary>The quest mod's limits (its AreaRegistry and SetFile): a set or name of at most 60 characters, a radius above 0 and at most
        /// 40,000 m, at most 2,000 areas from one owner. One mistake refuses the whole document, so nothing over a limit is ever sent.</summary>
        internal const int MaxTextChars = 60;
        internal const float MaxRadius = 40000f;
        internal const int MaxAreas = 2000;

        /// <summary>The document's version, as the quest mod reads it.</summary>
        internal const int Format = 1;

        /// <summary>What <see cref="Build"/> made: the document, how many circles it holds and how many it had to leave out.</summary>
        internal struct Document
        {
            public string Json;
            public int Areas;
            public int Territories;
            public int SkippedParts;
            public int CutForCap;
        }

        // ─────────────────────────────────────────────────────────────
        // THE SET'S NAME
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// The quest set a territory stands for: its name in lower case, letters and digits kept, an apostrophe dropped ("Odin's Rest" is
        /// "odins-rest"), every other run of characters one hyphen, no hyphen at either end, at most 60 characters. A name with nothing
        /// left ("???") is "territory-&lt;id&gt;". The result never holds an @, a space or a control character, as the quest mod requires.
        /// </summary>
        internal static string Slug(string name, int id)
        {
            var sb = new StringBuilder();
            bool gap = false;
            foreach (char raw in name ?? "")
            {
                if (raw == '\'' || raw == '’' || raw == 'ʼ') continue;
                if (char.IsLetterOrDigit(raw))
                {
                    if (gap && sb.Length > 0) sb.Append('-');
                    gap = false;
                    sb.Append(char.ToLowerInvariant(raw));
                    if (sb.Length >= MaxTextChars) break;
                }
                else gap = true;
            }
            string slug = sb.ToString();
            if (slug.Length > MaxTextChars) slug = slug.Substring(0, MaxTextChars);
            slug = slug.Trim('-');
            return slug.Length == 0 ? "territory-" + id.ToString(CultureInfo.InvariantCulture) : slug;
        }

        /// <summary>The name an admin sees in the quest mod's quest_sets: the territory's name without control characters, trimmed, at most 60.</summary>
        internal static string DisplayName(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in name ?? "")
                if (!char.IsControl(c)) sb.Append(c);
            string s = sb.ToString().Trim();
            if (s.Length > MaxTextChars)
            {
                s = s.Substring(0, MaxTextChars);
                // Never end on half of a surrogate pair.
                if (char.IsHighSurrogate(s[s.Length - 1])) s = s.Substring(0, s.Length - 1);
                s = s.TrimEnd();
            }
            return s;
        }

        // ─────────────────────────────────────────────────────────────
        // THE DOCUMENT
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// The quest mod's document for these territories: <c>{"format":1,"areas":[{"set","name","x","z","radius"}]}</c>, one entry per
        /// usable part. A part with no size or a number that is not finite is left out (counted in SkippedParts); a radius over 40,000 m is
        /// sent as 40,000. Over 2,000 circles, outposts (capturable) go first, then the rest from the end of the list (counted in CutForCap).
        /// The same territories always give the same text, so an unchanged list is never sent twice.
        /// </summary>
        internal static Document Build(IEnumerable<Territory> territories)
        {
            var ordinary = new List<Territory>();
            var outposts = new List<Territory>();
            foreach (Territory t in territories ?? Array.Empty<Territory>())
            {
                if (t == null) continue;
                (t.IsCapturable ? outposts : ordinary).Add(t);
            }

            var doc = new Document();
            var areas = new JArray();
            var counted = new HashSet<Territory>();
            foreach (Territory t in Concat(ordinary, outposts))
            {
                string set = Slug(t.DisplayName, t.Id);
                string name = DisplayName(t.DisplayName);
                for (int i = 0; i < t.PartCount; i++)
                {
                    TerritoryShape part = t.GetPart(i);
                    double x = part.CenterX, z = part.CenterZ, r = part.OuterRadius;
                    if (part.IsEmpty || !Finite(x) || !Finite(z) || !Finite(r) || r <= 0.0)
                    {
                        doc.SkippedParts++;
                        continue;
                    }
                    if (areas.Count >= MaxAreas)
                    {
                        doc.CutForCap++;
                        continue;
                    }
                    var o = new JObject { ["set"] = set };
                    if (name.Length > 0) o["name"] = name;
                    o["x"] = Math.Round(x, 2);
                    o["z"] = Math.Round(z, 2);
                    // Rounded UP, so the circle still holds the whole part.
                    o["radius"] = Math.Min((double)MaxRadius, Math.Ceiling(r * 100.0) / 100.0);
                    areas.Add(o);
                    counted.Add(t);
                }
            }

            doc.Areas = areas.Count;
            doc.Territories = counted.Count;
            doc.Json = new JObject { ["format"] = Format, ["areas"] = areas }.ToString(Newtonsoft.Json.Formatting.None);
            return doc;
        }

        private static IEnumerable<Territory> Concat(List<Territory> a, List<Territory> b)
        {
            foreach (Territory t in a) yield return t;
            foreach (Territory t in b) yield return t;
        }

        private static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        // ─────────────────────────────────────────────────────────────
        // FINDING THE MEMBER
        // ─────────────────────────────────────────────────────────────

        /// <summary>The quest mod's member, by reflection only.</summary>
        internal static class Link
        {
            internal const string TypeName = "QuestMod.QuestingQuestAPI";
            internal const string Feature = "areas";

            /// <summary>
            /// <c>QuestingQuestAPI.RegisterAreas(string, string)</c> in this assembly as a delegate, or null with the reason when the assembly
            /// has no such type, no such member, or a <c>Has("areas")</c> that says no. Never throws.
            /// </summary>
            internal static Func<string, string, bool> Find(Assembly assembly, out string why)
            {
                why = "";
                try
                {
                    Type api = assembly?.GetType(TypeName, false);
                    if (api == null) { why = "it has no " + TypeName; return null; }

                    MethodInfo register = api.GetMethod("RegisterAreas", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(string) }, null);
                    if (register == null || register.ReturnType != typeof(bool)) { why = "its API has no RegisterAreas(string, string)"; return null; }

                    MethodInfo has = api.GetMethod("Has", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                    if (has != null && has.ReturnType == typeof(bool) && !(bool)has.Invoke(null, new object[] { Feature }))
                    {
                        why = "its API says Has(\"" + Feature + "\") is false";
                        return null;
                    }

                    return (Func<string, string, bool>)Delegate.CreateDelegate(typeof(Func<string, string, bool>), register);
                }
                catch (Exception ex)
                {
                    Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                    why = "reading its API failed: " + inner.GetType().Name + ": " + inner.Message;
                    return null;
                }
            }
        }

        // ─────────────────────────────────────────────────────────────
        // WHEN TO CALL
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// When the server calls the quest mod, run from the server's update. It calls once a world's territories are loaded, again whenever
        /// the document they make changes (the server's revision moved and the text differs from the last one taken), and again
        /// <see cref="RetrySeconds"/> after a false or a throw. It never calls on a client or without the quest mod. Each call carries the
        /// WHOLE list, so the quest mod's replace-by-owner keeps exactly this world's territories; an empty list clears them.
        /// </summary>
        internal sealed class Sync
        {
            internal const float RetrySeconds = 5f;

            private readonly Func<string, string, bool> _call;
            private readonly Action<string> _info;
            private readonly Action<string> _warn;

            private bool _seen;
            private int _seenRevision;
            private long _seenWorld;
            private Document _pending;
            private string _accepted;
            private string _refusedLogged;
            private float _retryAt = float.NegativeInfinity;

            /// <param name="call">The quest mod's RegisterAreas, or null when it is not installed (the sync then does nothing at all).</param>
            internal Sync(Func<string, string, bool> call, Action<string> info, Action<string> warn)
            {
                _call = call;
                _info = info ?? (_ => { });
                _warn = warn ?? (_ => { });
            }

            /// <summary>Calls made, and how many of them the quest mod answered false or threw on.</summary>
            internal int Calls { get; private set; }
            internal int Refusals { get; private set; }

            /// <summary>The last document the quest mod took, or null (nothing taken yet in this world).</summary>
            internal string Accepted => _accepted;

            /// <summary>
            /// One step. <paramref name="serverUp"/>: this game is the server and the world's territories are loaded. <paramref name="world"/>
            /// and <paramref name="revision"/> say which list it is; <paramref name="territories"/> is read only when they moved. True when it called.
            /// </summary>
            internal bool Tick(bool serverUp, long world, int revision, Func<IEnumerable<Territory>> territories, float now)
            {
                if (_call == null) return false;
                if (!serverUp)
                {
                    // The world is gone (or never came): the next world is sent from scratch, even an empty one, so the quest mod
                    // never keeps a world's areas in another.
                    _seen = false;
                    _accepted = null;
                    _refusedLogged = null;
                    _retryAt = float.NegativeInfinity;
                    return false;
                }

                if (!_seen || revision != _seenRevision || world != _seenWorld)
                {
                    if (_seen && world != _seenWorld) _accepted = null;
                    _seen = true;
                    _seenRevision = revision;
                    _seenWorld = world;
                    _pending = Build(territories?.Invoke());
                }

                if (_pending.Json == _accepted) return false;
                if (now < _retryAt) return false;

                Calls++;
                bool ok;
                string threw = null;
                try
                {
                    ok = _call(Owner, _pending.Json);
                }
                catch (Exception ex)
                {
                    Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                    threw = inner.GetType().Name + ": " + inner.Message;
                    ok = false;
                }

                if (ok)
                {
                    _accepted = _pending.Json;
                    _refusedLogged = null;
                    _retryAt = float.NegativeInfinity;
                    string extra = (_pending.SkippedParts > 0 ? $"; {_pending.SkippedParts} part(s) with no size left out" : "")
                                 + (_pending.CutForCap > 0 ? $"; {_pending.CutForCap} circle(s) over the quest mod's cap of {MaxAreas} left out" : "");
                    _info($"Quest areas: QuestyMcTreasureface took {_pending.Areas} circle(s) from {_pending.Territories} territory(ies){extra}.");
                    return true;
                }

                Refusals++;
                _retryAt = now + RetrySeconds;
                if (_refusedLogged != _pending.Json)
                {
                    _refusedLogged = _pending.Json;
                    _warn(threw != null
                        ? $"Quest areas: QuestyMcTreasureface threw on RegisterAreas ({threw}); asking again every {RetrySeconds:0} s."
                        : $"Quest areas: QuestyMcTreasureface answered false to {_pending.Areas} circle(s) (its log says why); asking again every {RetrySeconds:0} s.");
                }
                return true;
            }
        }
    }
}
