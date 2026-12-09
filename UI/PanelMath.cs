using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TerroritySmellatory
{
    /// <summary>
    /// The panel's arithmetic, apart from anything it draws: how far apart two territories are, how an edit
    /// in progress is carried onto a newer record from the server, and (0.4.0) what the panel says about where a
    /// territory sits and what it follows. Pure - no game state, no GUI - so it can be checked off-game like Core/.
    /// </summary>
    internal static class PanelMath
    {
        /// <summary>Hand-placed edges only roughly meet: within this of each other, two grounds "touch".</summary>
        internal const float TouchSlack = 1f;

        /// <summary>"overlaps", "touches" or "N m away" for a <see cref="Gap"/>.</summary>
        internal static string Where(float gap, TextSay say) =>
            gap < -TouchSlack ? say("ts_panel_gap_overlaps")
            : gap <= TouchSlack ? say("ts_panel_gap_touches")
            : say("ts_panel_gap_away", gap.ToString("0", CultureInfo.InvariantCulture));

        /// <summary>"20 x 60 m at (120, -340)": one part, as the Ground list shows it. The shape's words are the Core's own (TerritoryShape.Describe), shared with the console and the tooltip.</summary>
        internal static string PartSummary(TerritoryShape p, TextSay say) =>
            say("ts_panel_part_summary", p.Describe(say), p.CenterX.ToString("0", CultureInfo.InvariantCulture), p.CenterZ.ToString("0", CultureInfo.InvariantCulture));

        /// <summary>The same in English, for the console's terr_list, which stays English.</summary>
        internal static string PartSummary(TerritoryShape p) =>
            $"{p.Describe()} at ({p.CenterX.ToString("0", CultureInfo.InvariantCulture)}, {p.CenterZ.ToString("0", CultureInfo.InvariantCulture)})";   // English: the console

        // ─────────────────────────────────────────────────────────────
        // GAP - how far apart two grounds are
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// The clear distance between two grounds at their nearest parts, in metres; 0 or less where they meet or
        /// overlap (then, roughly, how deep). Exact for every pair of shapes the hammer marks.
        /// </summary>
        internal static float Gap(TerritoryGround a, TerritoryGround b)
        {
            float best = float.MaxValue;
            for (int i = 0; i < a.Count; i++)
                for (int j = 0; j < b.Count; j++)
                    best = Mathf.Min(best, PartGap(a[i], b[j]));
            return best;
        }

        internal static float PartGap(TerritoryShape a, TerritoryShape b)
        {
            if (a.IsEmpty || b.IsEmpty) return float.MaxValue;
            // A circle is a point grown by its radius, so its gap to anything is the centre's, less the radius.
            if (a.Kind == TerritoryShapeKind.Circle) return Signed(b, a.CenterX, a.CenterZ) - a.HalfX;
            if (b.Kind == TerritoryShapeKind.Circle) return Signed(a, b.CenterX, b.CenterZ) - b.HalfX;
            return BoxGap(a, b);
        }

        /// <summary>From a point to a part's edge: positive outside, negative inside (how deep).</summary>
        private static float Signed(TerritoryShape s, float x, float z)
        {
            float dx = x - s.CenterX, dz = z - s.CenterZ;
            if (s.Kind == TerritoryShapeKind.Circle) return Mathf.Sqrt(dx * dx + dz * dz) - s.HalfX;

            // Into the box's own frame through the same rotation TerritoryShape.Contains uses.
            Vector3 l = Quaternion.Euler(0f, -s.Yaw, 0f) * new Vector3(dx, 0f, dz);
            float ox = Mathf.Abs(l.x) - s.HalfX, oz = Mathf.Abs(l.z) - s.HalfZ;
            if (ox <= 0f && oz <= 0f) return Mathf.Max(ox, oz);
            float cx = Mathf.Max(ox, 0f), cz = Mathf.Max(oz, 0f);
            return Mathf.Sqrt(cx * cx + cz * cz);
        }

        /// <summary>
        /// Two boxes, turned any way. They are apart exactly when one of their four edge directions separates
        /// them (separating axes); and when apart, the nearest two points of two convex outlines include a
        /// corner of one of them, so the distance is the nearest corner's.
        /// </summary>
        private static float BoxGap(TerritoryShape a, TerritoryShape b)
        {
            float apart = Mathf.Max(Mathf.Max(AxisGap(a, b, a.Yaw), AxisGap(a, b, a.Yaw + 90f)),
                Mathf.Max(AxisGap(a, b, b.Yaw), AxisGap(a, b, b.Yaw + 90f)));
            if (apart <= 0f) return apart;

            float best = float.MaxValue;
            for (int k = 0; k < 4; k++)
                best = Mathf.Min(best, Mathf.Min(b.DistanceOutside(a.Corner(k)), a.DistanceOutside(b.Corner(k))));
            return best;
        }

        /// <summary>The gap between the two boxes' shadows on the line at <paramref name="yaw"/>; negative where the shadows overlap.</summary>
        private static float AxisGap(TerritoryShape a, TerritoryShape b, float yaw)
        {
            Vector3 n = Quaternion.Euler(0f, yaw, 0f) * new Vector3(1f, 0f, 0f);
            float centres = Mathf.Abs((b.CenterX - a.CenterX) * n.x + (b.CenterZ - a.CenterZ) * n.z);
            return centres - Reach(a, n) - Reach(b, n);
        }

        /// <summary>Half the length of a box's shadow on the direction <paramref name="n"/>.</summary>
        private static float Reach(TerritoryShape s, Vector3 n)
        {
            Quaternion q = Quaternion.Euler(0f, s.Yaw, 0f);
            Vector3 ux = q * new Vector3(1f, 0f, 0f);
            Vector3 uz = q * new Vector3(0f, 0f, 1f);
            return s.HalfX * Mathf.Abs(ux.x * n.x + ux.z * n.z) + s.HalfZ * Mathf.Abs(uz.x * n.x + uz.z * n.z);
        }

        // ─────────────────────────────────────────────────────────────
        // SUB-TERRITORIES (0.4.0) - where a territory sits, and what it follows
        // ─────────────────────────────────────────────────────────────

        /// <summary>The words in the follow marks column: "follows" is the parent's setting, "own" is this territory's.</summary>
        internal static string MarkFollows(TextSay say) => say("ts_panel_mark_follows");

        internal static string MarkOwn(TextSay say) => say("ts_panel_mark_own");

        /// <summary>The marks column is drawn: the territory has a parent, or (a draft) will be given one by the server.</summary>
        internal static bool HasMarks(Territory t) => t != null && t.ParentId != 0;

        // Territory.Follows() answers no for the automatic parent (it knows only ids above 0), and the panel has to read a
        // draft's marks while its parent is still to be picked.
        internal static bool FollowsRule(Territory t, TerritoryFlags rule) => HasMarks(t) && (t.FollowFlags & rule) != 0;

        internal static bool FollowsGroup(Territory t, TerritoryFollow group) => HasMarks(t) && (t.Follow & group) != 0;

        /// <summary>This rule follows a parent that is not known yet (the automatic one), so a row cannot say what its value is.</summary>
        internal static bool UnknownRule(Territory t, TerritoryFlags rule) => t != null && t.ParentId < 0 && FollowsRule(t, rule);

        /// <summary>This group follows a parent that is not known yet.</summary>
        internal static bool UnknownGroup(Territory t, TerritoryFollow group) => t != null && t.ParentId < 0 && FollowsGroup(t, group);

        /// <summary>
        /// Every rule and every group follows the parent: "follow all" has nothing left to do.
        /// </summary>
        /// <remarks>
        /// 0.7.0: Capturable is never followed, and an OUTPOST follows neither of the two rules it can never have nor its PvP (Territory.Sanitize
        /// strips those marks), so "everything" excludes them. Compared against <see cref="Territory.KnownFlags"/> whole, a Capturable outpost
        /// could never read as following everything and "Follow all" would stay lit for ever.
        /// </remarks>
        internal static bool AllFollow(Territory t)
        {
            if (!HasMarks(t)) return false;
            TerritoryFlags rules = Territory.KnownFlags & ~TerritoryFlags.Capturable;
            TerritoryFollow groups = TerritoryFollow.All;
            if (t.IsCapturable)
            {
                rules &= ~Territory.OutpostForbidden;
                groups &= ~TerritoryFollow.PvP;
            }
            return (t.FollowFlags & rules) == rules && (t.Follow & groups) == groups;
        }

        /// <summary>The Inside row's text: where the territory sits. <paramref name="parent"/> is the parent's record, or null when it is not in the list.</summary>
        internal static string ParentLine(Territory t, Territory parent, TextSay say)
        {
            if (t.ParentId < 0) return say("ts_panel_parent_auto");
            if (t.ParentId == 0) return say("ts_panel_parent_none");
            return parent != null ? say("ts_panel_parent_named", parent.NameFor(say), N(parent.Id)) : say("ts_panel_parent_gone", N(t.ParentId));
        }

        /// <summary>"inside Svartland" / "at the top level": where the next placement will put the draft, to finish a sentence.</summary>
        internal static string PlacedWhere(Territory t, Territory parent, TextSay say)
        {
            if (t.ParentId < 0) return say("ts_panel_placed_auto");
            if (t.ParentId == 0) return say("ts_panel_placed_top");
            return say("ts_panel_placed_in", parent != null ? parent.NameFor(say) : "#" + N(t.ParentId));
        }

        /// <summary>The parent's name for a sentence, or a stand-in while it is automatic or gone.</summary>
        internal static string ParentName(Territory t, Territory parent, TextSay say) =>
            t.ParentId < 0 ? say("ts_panel_parent_it_is_marked_in") : parent != null ? parent.NameFor(say) : "#" + N(t.ParentId);

        /// <summary>The caption over the Members tab: whose people these are.</summary>
        internal static string PeopleCaption(Territory t, Territory parent, bool follows, TextSay say) =>
            !follows ? say("ts_panel_people_own")
            : t.ParentId < 0 ? say("ts_panel_people_follow_auto")
            : say("ts_panel_people_follow", ParentName(t, parent, say));

        /// <summary>The line under the Members tab's caption: what is on the page, and what the button does about it.</summary>
        internal static string PeopleHint(Territory t, Territory parent, bool follows, TextSay say)
        {
            if (follows)
                return t.ParentId < 0
                    ? say("ts_panel_people_hint_follow_auto")
                    : say("ts_panel_people_hint_follow", ParentName(t, parent, say));
            return t.ParentId < 0
                ? say("ts_panel_people_hint_own_auto")
                : say("ts_panel_people_hint_own", ParentName(t, parent, say));
        }

        /// <summary>The line under "Follow all": what the marks column says, for the parent the territory has (or will be given).</summary>
        internal static string MarksHint(Territory t, Territory parent, TextSay say) =>
            t.ParentId < 0
                ? say("ts_panel_marks_hint_auto")
                : say("ts_panel_marks_hint", ParentName(t, parent, say));

        /// <summary>"Inside: Hrafnborg > Svartland": what a territory sits in, nearest first (Inheritance.Ancestors); empty for a top-level one.</summary>
        internal static string InsideChain(IReadOnlyList<Territory> all, Territory t, TextSay say)
        {
            if (t == null || t.ParentId <= 0) return "";
            var names = new List<string>();
            foreach (Territory above in Inheritance.Ancestors(all, t.Id)) names.Add(above.NameFor(say));
            return string.Join(" > ", names);
        }

        /// <summary>The order siblings are listed in, in the All tab and the Inside picker: by name, then by id.</summary>
        internal static int ByNameThenId(Territory a, Territory b)
        {
            int c = string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            return c != 0 ? c : a.Id.CompareTo(b.Id);
        }

        /// <summary>One line of the Inside picker: a territory, how deep it sits, and whether it can be the parent.</summary>
        internal struct PickRow
        {
            public Territory Territory;
            public int Depth;

            /// <summary>Why it cannot be the parent, in the server's own words (Inheritance.CheckParent); null when it can.</summary>
            public string Refusal;

            /// <summary>The refusal in a word or two for the row itself, as one of <see cref="TagSelf"/>, <see cref="TagInside"/> or <see cref="TagDeep"/>; null when it can. An identifier: <see cref="TagWord"/> words it.</summary>
            public string Tag;
        }

        internal const string TagSelf = "itself", TagInside = "inside it", TagDeep = "too deep";

        /// <summary>The row's refusal tag in the player's words, for the end of the row.</summary>
        internal static string TagWord(string tag, TextSay say) =>
            tag == TagSelf ? say("ts_panel_tag_itself") : tag == TagInside ? say("ts_panel_tag_inside") : tag == TagDeep ? say("ts_panel_tag_deep") : tag;

        /// <summary>
        /// The picker's rows in tree order, every territory listed: the ones the server would refuse as the parent of territory
        /// <paramref name="targetId"/> (0 for a draft) carry the reason and are greyed by the panel, never left out.
        /// </summary>
        internal static List<PickRow> PickerRows(IReadOnlyList<Territory> all, int targetId)
        {
            var rows = new List<PickRow>(all.Count);
            foreach (Inheritance.TreeRow row in Inheritance.TreeOrder(all, ByNameThenId))
            {
                int id = row.Territory.Id;
                string why = Inheritance.CheckParent(all, targetId, id);
                string tag = null;
                if (why != null)
                    tag = targetId != 0 && id == targetId ? TagSelf
                        : targetId != 0 && Inheritance.IsInside(all, id, targetId) ? TagInside
                        : TagDeep;
                rows.Add(new PickRow { Territory = row.Territory, Depth = row.Depth, Refusal = why, Tag = tag });
            }
            return rows;
        }

        /// <summary>The Delete button's face for a territory with territories inside it: what happens to them. One key for one, one for several: each language words both as it can.</summary>
        internal static string DeleteKeepsLabel(int inside, TextSay say) =>
            inside == 1 ? say("ts_panel_delete_keeps_one") : say("ts_panel_delete_keeps_many", N(inside));

        // ─────────────────────────────────────────────────────────────
        // THE COPY BEING EDITED - what a pick or a click does to it (the panel's draft, or the placed territory it edits)
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Brings the followed settings of a copy up to date with where they come from: its parent's effective record as
        /// <paramref name="find"/> has it NOW, or <paramref name="fresh"/> (a fresh draft) for the automatic parent, which has no
        /// record to look at. What the territory sets itself is never touched; a parent that has gone leaves the copy as it was.
        /// Safe to repeat.
        /// </summary>
        internal static void Resync(Territory t, Func<int, Territory> find, Territory fresh)
        {
            if (t == null) return;
            if (t.ParentId > 0)
            {
                Inheritance.Refresh(t, find(t.ParentId));
            }
            else if (t.ParentId < 0 && fresh != null)
            {
                // Marked in open country the server keeps these values, so what follows reads as a fresh draft's.
                Inheritance.Pull(t, fresh, t.FollowFlags);
                Inheritance.Pull(t, fresh, t.Follow);
            }
        }

        /// <summary>
        /// The Inside picker's choice: <paramref name="parentId"/> is a territory, 0 for the top level, or Territory.AutoParent
        /// (a draft only). Out of any parent, the copy keeps what it shows as its own and follows nothing. A plain top-level
        /// DRAFT put inside something starts following everything the admin has not changed (Inheritance.FollowWhatIsUnchanged
        /// against <paramref name="fresh"/>, the draft before it was touched); a PLACED territory put inside something - from the
        /// top level or from another parent - follows nothing until asked, its settings stay exactly as they are (moving it never
        /// changes how it behaves, as taking its parent away never does). Choosing where it already is changes nothing.
        /// </summary>
        internal static void PutInside(Territory t, int parentId, bool draft, Territory fresh, Func<int, Territory> find)
        {
            int was = t.ParentId;
            if (parentId == was) return;

            if (parentId == 0)
            {
                t.ParentId = 0;
                t.FollowFlags = TerritoryFlags.None;
                t.Follow = TerritoryFollow.None;
                return;
            }

            t.ParentId = parentId;
            if (draft)
            {
                if (was == 0) Inheritance.FollowWhatIsUnchanged(t, fresh);
            }
            else if (was > 0)
            {
                // Out of one parent into another: what it showed (what it followed from the old one included) is its own now.
                t.FollowFlags = TerritoryFlags.None;
                t.Follow = TerritoryFollow.None;
            }
            Resync(t, find, fresh);
        }

        /// <summary>
        /// A click on a rule: what it followed is the territory's own from now on, and the rule is switched. Switching one off
        /// takes the ones that need it along (the barrier under No monster spawns), so the copy is never one the server would
        /// have to correct - Territory.CleanFlags, the server's own rule - and the followed rules are then read from the parent
        /// again, so a barrier that follows reads what the parent has the moment the rule under it is switched back on.
        /// </summary>
        internal static void ToggleRule(Territory t, TerritoryFlags rule, Territory fresh, Func<int, Territory> find)
        {
            bool on = t.Has(rule);
            Inheritance.Own(t, rule);
            t.Set(rule, !on);
            t.Flags = Territory.CleanFlags(t.Flags);
            Resync(t, find, fresh);

            // 0.7.1: duel ground is a war zone. Switched on, the copy says so at once, as the server's Sanitize will (Territory.Sanitize).
            if (rule == TerritoryFlags.Duel && t.IsDuel)
            {
                t.PvP = PvPRule.ForcedOn;
                t.Follow &= ~TerritoryFollow.PvP;
            }
        }

        // ─────────────────────────────────────────────────────────────
        // OUTPOSTS (0.7.0) - what the panel, the map and the tooltip say about a Capturable territory, and what they allow
        //
        // Every sentence here is built through a Say, which is TSLocalization.L in the game (the player's language, "$1" and "$2" filled in)
        // and a stand-in in the harness, which has no localization: a test reads the KEY and the WORDS the panel would use. A function that
        // needs the clock is given it (UTC ticks), so a test can set it. Nothing here touches the game.
        // ─────────────────────────────────────────────────────────────

        /// <summary>How old a status from the server may be and still be shown (the server sends one a second while it matters).</summary>
        internal const float StatusMaxAge = 5f;

        private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);

        private static string Metres(float m) => Mathf.Round(m).ToString("0", CultureInfo.InvariantCulture);

        /// <summary>
        /// The status the server last sent, if it is about <paramref name="territoryId"/> and not older than <see cref="StatusMaxAge"/> on the
        /// clock it was stamped with (CaptureView.StatusAt, which the player's game stamps with Time.time: Rules/CaptureClient.cs); else null.
        /// </summary>
        internal static CaptureStatus FreshStatus(CaptureStatus status, float statusAt, float now, int territoryId)
        {
            if (status == null || status.TerritoryId != territoryId) return null;
            return now - statusAt <= StatusMaxAge ? status : null;
        }

        // -- the switch --

        /// <summary>
        /// Why Capturable cannot be switched ON for this copy, in the player's words - or null when it can. The server refuses both (TerritoryEdits.Update
        /// refuses an outpost with territories inside it; Inheritance.CheckParent refuses one whose parent is an outpost), so the panel greys the
        /// switch instead of sending a request that comes back refused. An outpost can always be switched OFF, whatever state a hand-edited file left it in.
        /// </summary>
        internal static string SwitchLockWhy(IReadOnlyList<Territory> all, Territory t, TextSay say)
        {
            if (t == null || t.IsCapturable) return null;

            if (t.Id > 0)
                for (int i = 0; i < all.Count; i++)
                    if (all[i].ParentId == t.Id && all[i].Id != t.Id) return say("ts_panel_cap_why_children");

            if (t.ParentId > 0)
                for (int i = 0; i < all.Count; i++)
                    if (all[i].Id == t.ParentId)
                    {
                        if (all[i].IsCapturable) return say("ts_panel_cap_why_parent", all[i].NameFor(say));
                        break;
                    }
            return null;
        }

        /// <summary>
        /// Capturable was switched on in the copy: it is what the server will make of it. PvP is forced on, the two rules an outpost can never carry are
        /// off, and no mark lets a parent put any of it back (the same things Territory.Sanitize does to the record, so what the admin sees is what is saved).
        /// </summary>
        internal static void MakeOutpost(Territory t)
        {
            t.Flags = Territory.CleanFlags(t.Flags | TerritoryFlags.Capturable);
            t.PvP = PvPRule.ForcedOn;
            t.FollowFlags &= ~(TerritoryFlags.Capturable | Territory.OutpostForbidden);
            t.Follow &= ~TerritoryFollow.PvP;
        }

        /// <summary>A click on the Capturable switch. Everything ToggleRule does, and, when it was switched ON, <see cref="MakeOutpost"/> after it.</summary>
        internal static void ToggleCapturable(Territory t, Territory fresh, Func<int, Territory> find)
        {
            bool was = t.IsCapturable;
            ToggleRule(t, TerritoryFlags.Capturable, fresh, find);
            if (!was) MakeOutpost(t);
        }

        // -- what the server-side buttons may do --

        /// <summary>Where the Rules tab's outpost buttons stand: the standard and the holder are the SERVER's, so they need a saved outpost.</summary>
        internal enum OutpostOps
        {
            /// <summary>The server has this territory as an outpost and the copy agrees.</summary>
            Ready,

            /// <summary>The next territory to be marked: nothing to ask the server about yet.</summary>
            Draft,

            /// <summary>The territory has gone from the server.</summary>
            Gone,

            /// <summary>The copy has Capturable off.</summary>
            SwitchedOff,

            /// <summary>The copy has Capturable on and the server does not know yet: Save changes first.</summary>
            Unsaved
        }

        internal static OutpostOps OpsOf(Territory edit, Territory live, bool draft)
        {
            if (draft) return OutpostOps.Draft;
            if (live == null) return OutpostOps.Gone;
            if (edit == null || !edit.IsCapturable) return OutpostOps.SwitchedOff;
            if (!live.IsCapturable) return OutpostOps.Unsaved;
            return OutpostOps.Ready;
        }

        /// <summary>Why the standard and holder buttons are greyed, or null when they are not.</summary>
        internal static string OpsWhy(OutpostOps ops, TextSay say)
        {
            switch (ops)
            {
                case OutpostOps.Draft: return say("ts_panel_ops_draft");
                case OutpostOps.Gone: return say("ts_panel_ops_gone");
                case OutpostOps.SwitchedOff: return say("ts_panel_ops_off");
                case OutpostOps.Unsaved: return say("ts_panel_ops_unsaved");
                default: return null;
            }
        }

        /// <summary>
        /// The capture point has to be on the outpost's ground, and the admin's own position is what "here" means: the server refuses a point outside
        /// it (TerritoryEdits.OutsideStandard), so the button is greyed with the reason. Null when the position is on the ground.
        /// </summary>
        internal static string StandardPlaceWhy(Territory live, float x, float y, float z, TextSay say) =>
            live != null && live.Ground.Contains(new Vector3(x, y, z)) ? null : say("ts_panel_std_outside");

        /// <summary>"Capture point: placed at (x, z), 45 m from you", or "...the middle of the first part...", or the draft's.</summary>
        internal static string StandardLine(Territory shown, bool draft, float playerX, float playerZ, TextSay say)
        {
            if (draft || shown == null) return say("ts_panel_point_draft");
            shown.GetStandardPoint(out float x, out float z);
            float dx = x - playerX, dz = z - playerZ;
            string away = Metres(Mathf.Sqrt(dx * dx + dz * dz));
            return shown.HasStandard ? say("ts_panel_point_placed", Metres(x), Metres(z), away) : say("ts_panel_point_middle", away);
        }

        /// <summary>The request that puts the capture point at (x, z) - or, with <paramref name="place"/> false, back in the middle. The server reads only these fields.</summary>
        internal static Territory StandardRequest(int id, bool place, float x, float z) =>
            new Territory { Id = id, HasStandard = place, StandardX = place ? x : 0f, StandardZ = place ? z : 0f };

        /// <summary>
        /// What an admin typed in the holder field, as the one name the server is to look up, and which kind: <c>guild:Name</c> and <c>player:Name</c> say so
        /// themselves; a bare name is the player when one ONLINE has exactly that name (the roster an admin's panel is sent), and a guild otherwise. The same
        /// reading as the console's terr_holder, so a name means the same in both. False when nothing is left to look up (empty, only a prefix, or only
        /// characters a name may not hold): that is never "clear the holder", which has a button of its own.
        /// </summary>
        internal static bool HolderTarget(string typed, IReadOnlyList<TerritoryMember> online, out string guildName, out string playerName)
        {
            guildName = "";
            playerName = "";
            string name = (typed ?? "").Trim();
            if (name.Length == 0) return false;

            if (name.StartsWith("guild:", StringComparison.OrdinalIgnoreCase)) guildName = Territory.CleanName(name.Substring(6), Territory.MaxNameLength);
            else if (name.StartsWith("player:", StringComparison.OrdinalIgnoreCase)) playerName = Territory.CleanName(name.Substring(7), Territory.MaxNameLength);
            else
            {
                string clean = Territory.CleanName(name, Territory.MaxNameLength);
                string exact = null;
                if (online != null)
                    for (int i = 0; i < online.Count && exact == null; i++)
                        if (string.Equals(online[i].Name, clean, StringComparison.OrdinalIgnoreCase)) exact = online[i].Name;
                if (exact != null) playerName = Territory.CleanName(exact, Territory.MaxNameLength);
                else guildName = clean;
            }
            return guildName.Length > 0 || playerName.Length > 0;
        }

        /// <summary>The request that makes what was typed the holder, or null when there is nothing to look up (<see cref="HolderTarget"/>). Exactly one of the two names is set: the server refuses a request that names both.</summary>
        internal static Territory HolderRequest(int id, string typed, IReadOnlyList<TerritoryMember> online) =>
            HolderTarget(typed, online, out string guild, out string player) ? new Territory { Id = id, HolderGuildName = guild, HolderPlayerName = player } : null;

        /// <summary>The request that makes the outpost neutral: both names empty, which is what the server reads as "clear the holder".</summary>
        internal static Territory ClearHolderRequest(int id) => new Territory { Id = id };

        // -- who holds it, and for how long --

        /// <summary>The holder's name for a sentence: its own name, or a stand-in for a side that has none.</summary>
        internal static string HolderLabel(Territory t, TextSay say) =>
            t.HolderName.Length > 0 ? t.HolderName : say("ts_panel_unnamed");

        /// <summary>The Rules tab's holder line.</summary>
        internal static string RulesHolderLine(Territory t, TextSay say) =>
            !t.IsCapturable ? say("ts_panel_holder_off")
            : t.IsHeld ? say("ts_panel_holder_now", HolderLabel(t, say))
            : say("ts_panel_holder_none");

        /// <summary>The Here card's holder line (it stands where "Owner:" does on any other territory).</summary>
        internal static string CardHolderLine(Territory t, TextSay say) =>
            t.IsHeld ? say("ts_panel_card_held", HolderLabel(t, say)) : say("ts_panel_card_unheld");

        /// <summary>
        /// Seconds of lock left on a held outpost. With a fresh status from the server the SERVER's word is taken whole (its clock decides when a lock
        /// ends: this game's may differ by a little); without one the record's capture time and the synced lock length are used.
        /// </summary>
        internal static int LockSeconds(Territory t, CaptureStatus fresh, long nowUtcTicks, float lockMinutes)
        {
            if (t == null || !t.IsCapturable || !t.IsHeld) return 0;
            if (fresh != null) return fresh.Shield == ShieldReason.Locked ? Math.Max(0, fresh.LockSecondsLeft) : 0;
            return CaptureMath.LockSecondsLeft(t.CapturedUtcTicks, nowUtcTicks, lockMinutes);
        }

        /// <summary>A time left in MINUTES (the clocks of two games differ by a little, so seconds would lie): "12 min", and "2 h 5 min" from an hour up. Never under a minute while any time is left.</summary>
        internal static string Duration(int seconds, TextSay say)
        {
            int minutes = Math.Max(1, (Math.Max(0, seconds) + 59) / 60);
            return minutes >= 60
                ? say("ts_panel_dur_hm", N(minutes / 60), N(minutes % 60))
                : say("ts_panel_dur_min", N(minutes));
        }

        /// <summary>The phase of the fight over the outpost the player stands in, in words; null when nothing is happening (Idle) or nothing was sent.</summary>
        internal static string PhaseLine(CaptureStatus fresh, TextSay say)
        {
            if (fresh == null) return null;
            string side = string.IsNullOrEmpty(fresh.SideName) ? say("ts_panel_someone") : fresh.SideName;
            string percent = N(Mathf.RoundToInt(Mathf.Clamp01(fresh.Progress) * 100f));
            switch (fresh.Phase)
            {
                case CapturePhase.Rising: return say("ts_panel_phase_rising", side, percent);
                case CapturePhase.Falling: return say("ts_panel_phase_falling", side, percent);
                case CapturePhase.Contested: return say("ts_panel_phase_contested");
                case CapturePhase.Shielded:
                    return fresh.Shield == ShieldReason.Locked ? say("ts_panel_phase_locked")
                        : fresh.Shield == ShieldReason.HoldersAway ? say("ts_panel_phase_away")
                        : null;
                default: return null;
            }
        }

        /// <summary>"Locked: 12 min left.", or null when there is no lock.</summary>
        internal static string LockLine(Territory t, CaptureStatus fresh, long nowUtcTicks, float lockMinutes, TextSay say)
        {
            int left = LockSeconds(t, fresh, nowUtcTicks, lockMinutes);
            return left > 0 ? say("ts_panel_lock_left", Duration(left, say)) : null;
        }

        /// <summary>"Founded by players.", or null.</summary>
        internal static string FoundedLine(Territory t, TextSay say) => t != null && t.IsCapturable && t.Founded ? say("ts_panel_founded") : null;

        /// <summary>The lines that are not null, one per line; "" when there are none.</summary>
        internal static string JoinLines(params string[] lines)
        {
            var kept = new List<string>(lines.Length);
            foreach (string line in lines)
                if (!string.IsNullOrEmpty(line)) kept.Add(line);
            return string.Join("\n", kept);
        }

        /// <summary>The Here card's text under the standing line: the phase, the lock, who founded it. "" when there is nothing to say.</summary>
        internal static string CardOutpostText(Territory t, CaptureStatus fresh, long nowUtcTicks, float lockMinutes, TextSay say) =>
            JoinLines(PhaseLine(fresh, say), LockLine(t, fresh, nowUtcTicks, lockMinutes, say), FoundedLine(t, say));

        /// <summary>The Rules tab's holder block: the holder line, the lock, who founded it.</summary>
        internal static string RulesOutpostText(Territory t, CaptureStatus fresh, long nowUtcTicks, float lockMinutes, TextSay say) =>
            JoinLines(RulesHolderLine(t, say), LockLine(t, fresh, nowUtcTicks, lockMinutes, say), FoundedLine(t, say));

        /// <summary>This player's side holds the outpost (not as a listed owner or member, which the Here card words as it always did).</summary>
        internal static bool HoldsOutpost(Territory t, long playerId) =>
            t != null && t.IsCapturable && t.IsHeld && playerId != t.OwnerId && !t.Members.Exists(m => m.Id == playerId) && t.IsMember(playerId);

        /// <summary>
        /// The Here card's feature lines. Territory.FeatureLines is plain English (it is compiled into the harness, which has no localization),
        /// and for an outpost its FIRST line is the outpost line with the holder in it; here that one line is the localized "Capturable outpost" (the
        /// holder has a line of its own) and every other line is exactly as it was.
        /// </summary>
        internal static List<string> CardFeatureLines(Territory t, float autoCloseSeconds, TextSay say)
        {
            var lines = new List<string>();
            bool outpostLine = t.IsCapturable;
            foreach (string line in t.FeatureLines(autoCloseSeconds, say))
            {
                if (outpostLine)
                {
                    outpostLine = false;
                    lines.Add(say("ts_panel_feature_outpost"));
                    continue;
                }
                lines.Add(line);
            }
            return lines;
        }

        /// <summary>The Sanctuary tooltip's "who" line: "Owner: ..." as ever, and on a held outpost "Holder: ..." in its place. Null when there is none. A $ is dropped: the tooltip is localized by the game, which would read "$word" as a token.</summary>
        internal static string TooltipWho(Territory t, TextSay say)
        {
            if (t.IsCapturable) return t.IsHeld ? say("ts_panel_tip_holder", HolderLabel(t, say).Replace("$", "")) : null;
            return string.IsNullOrEmpty(t.OwnerName) ? null : say("ts_panel_tip_owner", t.OwnerName);
        }

        /// <summary>
        /// The All tab's second line for any territory: its number, its ground, where it sits ("inside X", or null at the top level), and then
        /// who holds it (an outpost: the holder, or that nobody does, and while the lock lasts, how long) or who owns it and how many members it has.
        /// Parts are joined with " - ", which needs no translation.
        /// </summary>
        internal static string AllLine(Territory t, string insideName, long nowUtcTicks, float lockMinutes, TextSay say)
        {
            var parts = new List<string> { "#" + N(t.Id), t.Ground.Describe(say) };
            if (insideName != null) parts.Add(say("ts_panel_inside_name", insideName));
            if (t.IsCapturable)
            {
                parts.Add(t.IsHeld ? say("ts_panel_all_held", HolderLabel(t, say)) : say("ts_panel_all_unheld"));
                int left = LockSeconds(t, null, nowUtcTicks, lockMinutes);
                if (left > 0) parts.Add(say("ts_panel_all_locked", Duration(left, say)));
            }
            else
            {
                parts.Add(string.IsNullOrEmpty(t.OwnerName) ? say("ts_panel_no_owner") : say("ts_panel_owner_is", t.OwnerName));
                parts.Add(say("ts_panel_n_members", N(t.Members.Count)));
            }
            return string.Join(" - ", parts);
        }

        // -- the maps --

        /// <summary>
        /// A territory's name on the LARGE map: for an outpost, the name and under it, smaller, who holds it or "Unheld". Anything else, and the minimap's
        /// names, are the name alone. The holder's name is already clean (Territory.Sanitize drops angle brackets), so it cannot open a rich-text tag.
        /// </summary>
        internal static string MapName(Territory t, bool largeMap, TextSay say)
        {
            if (!largeMap || !t.IsCapturable) return t.NameFor(say);
            return t.NameFor(say) + "\n<size=80%>" + (t.IsHeld ? HolderLabel(t, say) : say("ts_panel_map_unheld")) + "</size>";
        }

        /// <summary>The minimap's biome label for an outpost: "Name (Holder)", or "Name (Unheld)", to be fitted on ONE line (NameFit).</summary>
        internal static string LabelWithHolder(Territory t, TextSay say) =>
            t.NameFor(say) + " (" + (t.IsHeld ? HolderLabel(t, say) : say("ts_panel_map_unheld")) + ")";

        /// <summary>NameFit gave up and cut the text short (it ends in its dots, inside the size tag or not): the holder did not fit.</summary>
        internal static bool CutShort(string fitted) =>
            fitted != null && (fitted.EndsWith(NameFit.Dots, StringComparison.Ordinal) || fitted.EndsWith(NameFit.Dots + "</size>", StringComparison.Ordinal));

        /// <summary>The size NameFit chose, in percent of the label's own: its <c>&lt;size=NN%&gt;</c> tag, or 100 when the text needed none.</summary>
        internal static int SizePercent(string fitted)
        {
            const string open = "<size=";
            if (fitted == null || !fitted.StartsWith(open, StringComparison.Ordinal)) return 100;
            int end = fitted.IndexOf('%', open.Length);
            return end > open.Length && int.TryParse(fitted.Substring(open.Length, end - open.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent) ? percent : 100;
        }

        /// <summary>
        /// Does the holder go on the minimap's label? When "Name (Holder)" fits where the name alone did: not cut short, and no smaller than the name
        /// alone had to be shrunk to. A long name that already had to shrink keeps its size and shows without a holder rather than shrinks further.
        /// </summary>
        internal static bool HolderFits(string nameFitted, string bothFitted) => !CutShort(bothFitted) && SizePercent(bothFitted) >= SizePercent(nameFitted);

        // -- the hammer --

        // English on purpose: these are what the bridge RETURNS, compared with here (a test reads the bridge's source and keeps the two together).
        private const string HammerMissing = "Infinity Hammer is not installed on this machine.";   // English
        private const string HammerConsole = "The console is not ready yet.";   // English
        private const string HammerDevcommands = "Infinity Hammer's tools need devcommands on - enable them first (Server Devcommands).";   // English
        private const string HammerCommandHead = "Infinity Hammer's '";   // English
        private const string HammerCommandTail = "' command is missing - is Infinity Hammer 1.84 or newer loaded?";   // English

        /// <summary>
        /// The reason Integration/InfinityHammerBridge.cs gives when a tool cannot be put in the hammer, in the player's words. The bridge returns its
        /// reasons as English sentences, which the panel shows in its status line; this maps each of its four back to a key (the harness reads the
        /// bridge's source and fails if a reason it gives is not one of these). Anything else is shown as it came.
        /// </summary>
        internal static string HammerWhy(string english, TextSay say)
        {
            if (string.IsNullOrEmpty(english)) return english;
            if (english == HammerMissing) return say("ts_panel_ih_missing");
            if (english == HammerConsole) return say("ts_panel_ih_console");
            if (english == HammerDevcommands) return say("ts_panel_ih_devcommands");
            if (english.Length > HammerCommandHead.Length + HammerCommandTail.Length &&
                english.StartsWith(HammerCommandHead, StringComparison.Ordinal) && english.EndsWith(HammerCommandTail, StringComparison.Ordinal))
                return say("ts_panel_ih_command", english.Substring(HammerCommandHead.Length, english.Length - HammerCommandHead.Length - HammerCommandTail.Length));
            return english;
        }

        // ─────────────────────────────────────────────────────────────
        // WIDTHS - a row of buttons that must not be wider than the panel
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Widths for a row of buttons that has <paramref name="avail"/> to share. All the <paramref name="preferred"/> width when
        /// there is room; else all alike, as wide as the room allows, while that is enough for the longest face; else each its
        /// <paramref name="mins"/> (the face and its padding) plus an equal share of what is left; else just the mins, which no
        /// arithmetic can fit. A row that is too wide gets a sideways scroll bar, and every column after it falls off the edge.
        /// </summary>
        internal static float[] FitWidths(float avail, float preferred, float[] mins)
        {
            int n = mins.Length;
            var widths = new float[n];
            if (n == 0) return widths;

            float longest = 0f, sum = 0f;
            foreach (float m in mins)
            {
                longest = Mathf.Max(longest, m);
                sum += m;
            }

            // A preferred width under the longest face would clip it: the faces always come first.
            preferred = Mathf.Max(preferred, longest);
            float equal = (float)Math.Floor(avail / n);
            for (int i = 0; i < n; i++)
            {
                if (equal >= preferred) widths[i] = preferred;
                else if (equal >= longest) widths[i] = equal;
                else if (avail >= sum) widths[i] = mins[i] + (float)Math.Floor((avail - sum) / n);
                else widths[i] = mins[i];
            }
            return widths;
        }

        // ─────────────────────────────────────────────────────────────
        // REBASE - an edit in progress, carried onto the server's newer record
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// The server's record with the admin's unsaved changes laid over it: every setting the admin changed
        /// since <paramref name="baseline"/> (the record the edit started from) keeps the admin's value, and
        /// everything else - the ground, the history, whatever the server or another admin changed - is the
        /// server's. Members merge one by one: the server's list, less whoever the admin took off, plus whoever
        /// the admin put on - so the members a combine brought in survive the admin's next Save.
        /// </summary>
        /// <remarks>
        /// 0.4.0: the same rule for where it sits and what it follows. The parent is the admin's if the admin moved it,
        /// else the server's; so is each rule's mark, bit by bit, and each group's, group by group (a mark is a choice
        /// like any other: whether the setting follows the parent). The values are merged as before and are the merge's
        /// last word only for what the territory sets itself: what it follows is the parent's, which this does not look
        /// up (it is pure), so the caller brings the followed values up to date from the parent afterwards
        /// (Inheritance.Refresh), as it does after every change to the list.
        /// </remarks>
        internal static Territory Rebase(Territory mine, Territory baseline, Territory server)
        {
            Territory t = server.Clone();

            if (mine.ParentId != baseline.ParentId) t.ParentId = mine.ParentId;
            TerritoryFlags ruleMarks = mine.FollowFlags ^ baseline.FollowFlags;
            TerritoryFollow groupMarks = mine.Follow ^ baseline.Follow;
            t.FollowFlags = (server.FollowFlags & ~ruleMarks) | (mine.FollowFlags & ruleMarks);
            t.Follow = (server.Follow & ~groupMarks) | (mine.Follow & groupMarks);
            // A territory with no parent follows nothing, whichever side that came from (the model's own rule).
            if (t.ParentId == 0)
            {
                t.FollowFlags = TerritoryFlags.None;
                t.Follow = TerritoryFollow.None;
            }

            if (mine.Name != baseline.Name) t.Name = mine.Name;
            if (!SameColour(mine.Color, baseline.Color)) t.Color = mine.Color;
            TerritoryFlags changed = mine.Flags ^ baseline.Flags;
            // Cleaned: the admin's switch of a rule and another admin's switch of a rule that needs it can meet here,
            // and the merge must not leave a barrier standing on a rule that is off (Territory.CleanFlags).
            t.Flags = Territory.CleanFlags((server.Flags & ~changed) | (mine.Flags & changed));
            if (mine.PvP != baseline.PvP) t.PvP = mine.PvP;
            if (mine.Priority != baseline.Priority) t.Priority = mine.Priority;
            if (mine.HealthRegen != baseline.HealthRegen) t.HealthRegen = mine.HealthRegen;
            if (mine.StaminaRegen != baseline.StaminaRegen) t.StaminaRegen = mine.StaminaRegen;
            if (mine.EitrRegen != baseline.EitrRegen) t.EitrRegen = mine.EitrRegen;
            if (mine.CarryBonus != baseline.CarryBonus) t.CarryBonus = mine.CarryBonus;
            if (mine.ArmorBonus != baseline.ArmorBonus) t.ArmorBonus = mine.ArmorBonus;
            if (mine.EnterMessage != baseline.EnterMessage) t.EnterMessage = mine.EnterMessage;
            if (mine.LeaveMessage != baseline.LeaveMessage) t.LeaveMessage = mine.LeaveMessage;

            if (mine.OwnerId != baseline.OwnerId || mine.OwnerName != baseline.OwnerName)
            {
                t.OwnerId = mine.OwnerId;
                t.OwnerName = mine.OwnerName;
            }

            t.Members.RemoveAll(m => Listed(baseline, m.Id) && !Listed(mine, m.Id));
            foreach (TerritoryMember m in mine.Members)
                if (!Listed(baseline, m.Id) && !Listed(t, m.Id)) t.Members.Add(new TerritoryMember(m.Id, m.Name));

            // The owner is never also listed as a member: the server drops it, and the panel's Make owner takes
            // them off the list, which the merge above reads as the admin taking them off.
            if (t.OwnerId != 0L) t.Members.RemoveAll(m => m.Id == t.OwnerId);

            // 0.7.0: an outpost is what the server will make of it. The admin's switch of Capturable and another admin's change of PvP (or of a
            // rule an outpost cannot have) can meet here, and the copy must never show a war zone that is not one. The capture point and the
            // server's own fields (holder, times, founded) are the server's and arrive in the clone above: the panel never changes them in the copy.
            if (t.IsCapturable) MakeOutpost(t);
            return t;
        }

        private static bool Listed(Territory t, long id) => t.Members.Exists(m => m.Id == id);

        private static bool SameColour(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
    }
}
