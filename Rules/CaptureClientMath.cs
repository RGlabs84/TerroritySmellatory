using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerroritySmellatory
{
    /// <summary>
    /// The decisions the capture rule makes on the PLAYER'S OWN game, as plain functions with no game state: which outposts' circles a point is
    /// in, whether a standard may be founded here, what the capture bar says for a status, how a notice is worded and what the refund is. The game
    /// side (Rules/CaptureClient.cs, CaptureHud.cs, CaptureRules.cs) only gathers the inputs and acts on the answers. Compiled into the off-game
    /// harness (tests/CaptureClientTests.cs).
    /// </summary>
    /// <remarks>
    /// EVERYTHING HERE IS ADVICE OR WORDS, never authority. The server decides who holds what, what is shielded and whether a standard founds an
    /// outpost (Rules/Capture.cs, Rules/CaptureStandards.cs); this game only refuses what it can already know is wrong (so a player's materials are
    /// never spent) and says what it was told.
    /// </remarks>
    internal static class CaptureClientMath
    {
        /// <summary>The war-camp kit's standard (GuildyMcWarface): the one prefab the founding pre-check and the refund ledger look at.</summary>
        internal const string StandardPrefab = "OP_Standard";

        /// <summary>A status the server last sent more than this long ago is not shown: it sends one a second while the player is in an outpost.</summary>
        internal const float StatusFreshSeconds = 5f;

        /// <summary>A refund is owed only for a standard this game placed within this long: the server's refusal comes within a second or two.</summary>
        internal const float RefundWindowSeconds = 180f;

        // ─────────────────────────────────────────────────────────────
        // THE CIRCLES (contract rule 8: nobody builds or removes pieces inside a capture circle)
        // ─────────────────────────────────────────────────────────────

        /// <summary>One outpost's capture point, as the circle rule needs it.</summary>
        internal struct Post
        {
            public int Id;
            public string Name;
            public float X;
            public float Z;
        }

        /// <summary>
        /// The capture points of every Capturable territory in a list, in the list's order. Empty when the world has no outposts. A post's name is
        /// shown to the player (the circle's refusal names it): with a <paramref name="say"/> an unnamed territory is "Territory 7" in the player's
        /// language, without one it is the English <see cref="Territory.DisplayName"/>.
        /// </summary>
        internal static List<Post> Posts(IReadOnlyList<Territory> all, TextSay say = null)
        {
            var posts = new List<Post>();
            if (all == null) return posts;
            for (int i = 0; i < all.Count; i++)
            {
                Territory t = all[i];
                if (t == null || !t.IsCapturable) continue;
                t.GetStandardPoint(out float x, out float z);
                posts.Add(new Post { Id = t.Id, Name = say != null ? t.NameFor(say) : t.DisplayName, X = x, Z = z });
            }
            return posts;
        }

        /// <summary>
        /// The NEAREST outpost whose capture circle a point touches, as an index into <paramref name="posts"/>, or -1. <paramref name="reach"/> is
        /// the radius of what is being placed (a ward has one; a wall and a hoe stroke have none): the circle is touched when the two circles
        /// overlap, which is the question vanilla's own ward check asks. Flat: height is not an argument. The edge counts as inside.
        /// </summary>
        internal static int InCircle(IReadOnlyList<Post> posts, float x, float z, float reach, float circleRadius)
        {
            if (posts == null || posts.Count == 0) return -1;
            if (!(circleRadius > 0f) || float.IsNaN(x) || float.IsNaN(z)) return -1;
            if (!(reach >= 0f) || float.IsInfinity(reach)) reach = 0f;

            int best = -1;
            float bestSq = float.MaxValue;
            for (int i = 0; i < posts.Count; i++)
            {
                Post p = posts[i];
                if (!CaptureMath.InCircle(x, z, p.X, p.Z, circleRadius + reach)) continue;
                float dx = x - p.X, dz = z - p.Z, sq = dx * dx + dz * dz;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = i;
                }
            }
            return best;
        }

        // ─────────────────────────────────────────────────────────────
        // FOUNDING, ASKED FIRST
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Would the server certainly refuse a standard placed at (<paramref name="x"/>, <paramref name="z"/>)? The answer is the refusal it would give,
        /// or null for "the server decides". It is deliberately the SMALL half of the server's own list - only what this game's snapshot proves - so that
        /// it can never refuse a standard the server would have founded:
        ///   * Disabled: PlayersMayFound is off (a synced value, the server's own).
        ///   * InsideTerritory: the point is on the ground of an OUTPOST (nothing may sit inside one: contract rule 9). A point inside some other territory
        ///     is left to the server.
        ///   * TooClose: nearer than MinOutpostDistance to another outpost's capture point (flat). At exactly the distance the server decides.
        /// An admin who walks through protections (<paramref name="bypass"/>) is left to the server too: it alone knows whether an admin's standard
        /// is one it founds. The count a side may hold (TooMany) is never judged here: which side a player is on is the server's word.
        /// </summary>
        /// <param name="marking">0.7.2: an admin building at no cost, whose standard marks an unclaimed outpost: no founding switch and no distance
        /// apply, and only an outpost's own ground is refused.</param>
        internal static FoundRefusal? Founding(bool playersMayFound, bool bypass, float x, float z, IReadOnlyList<Territory> all, float minDistance, bool marking = false)
        {
            if (bypass) return null;
            if (marking) minDistance = 0f;
            else if (!playersMayFound) return FoundRefusal.Disabled;
            if (all == null || float.IsNaN(x) || float.IsNaN(z)) return null;

            var at = new Vector3(x, 0f, z);
            float tooClose = float.IsNaN(minDistance) || minDistance < 0f ? 0f : minDistance;
            bool close = false;
            for (int i = 0; i < all.Count; i++)
            {
                Territory t = all[i];
                if (t == null || !t.IsCapturable) continue;
                if (t.Ground.Contains(at)) return FoundRefusal.InsideTerritory;
                if (tooClose <= 0f) continue;
                t.GetStandardPoint(out float px, out float pz);
                float dx = x - px, dz = z - pz;
                if (dx * dx + dz * dz < tooClose * tooClose) close = true;
            }
            return close ? FoundRefusal.TooClose : (FoundRefusal?)null;
        }

        /// <summary>The key of the sentence for a refusal. A number this build does not know (a later server's) gets the general one.</summary>
        internal static string RefusalKey(int refusal)
        {
            switch ((FoundRefusal)refusal)
            {
                case FoundRefusal.Disabled: return "ts_capture_found_disabled";
                case FoundRefusal.TooMany: return "ts_capture_found_toomany";
                case FoundRefusal.TooClose: return "ts_capture_found_tooclose";
                case FoundRefusal.InsideTerritory: return "ts_capture_found_inside";
                case FoundRefusal.UnknownBuilder: return "ts_capture_found_unknown";
                case FoundRefusal.TooManyTerritories: return "ts_capture_found_territories";
                case FoundRefusal.ReadOnly: return "ts_capture_found_readonly";
                default: return "ts_capture_found_other";
            }
        }

        // ─────────────────────────────────────────────────────────────
        // THE BAR
        // ─────────────────────────────────────────────────────────────

        internal enum BarKind
        {
            None = 0,
            Rising,
            Falling,
            Contested,
            ShieldAway,
            ShieldLocked,
            ShieldClosed
        }

        /// <summary>What the capture bar shows right now. <see cref="Kind"/> None means nothing is drawn.</summary>
        internal struct BarModel
        {
            public BarKind Kind;

            /// <summary>0 to 1: how full the bar is (Rising, Falling and Contested; the bar stands still while contested).</summary>
            public float Fraction;

            /// <summary>The whole percent shown beside the bar. 100 only when it is full.</summary>
            public int Percent;

            /// <summary>The progress owner's name, cleaned for showing. "" when the server named nobody.</summary>
            public string Side;

            /// <summary>For ShieldLocked: seconds of lock left.</summary>
            public int LockSeconds;

            public bool Same(BarModel o) => Kind == o.Kind && Percent == o.Percent && Side == o.Side && LockSeconds == o.LockSeconds;
        }

        /// <summary>
        /// What the bar says for the last status the server sent. Nothing for a missing, stale or Idle status, or when the player does not stand in
        /// that outpost. A bar that is filling, draining or frozen shows for anyone in the outpost; the SHIELD line only inside the capture circle
        /// (the server sends the status to everyone in the outpost, and "it cannot be taken now" means nothing to a player a long way from the standard).
        /// </summary>
        /// <param name="age">Seconds since the status arrived.</param>
        internal static BarModel Bar(CaptureStatus status, float age, bool inTerritory, bool inCircle)
        {
            var none = new BarModel { Kind = BarKind.None, Side = "" };
            if (status == null || !inTerritory) return none;
            if (float.IsNaN(age) || age < 0f || age >= StatusFreshSeconds) return none;

            float fraction = float.IsNaN(status.Progress) ? 0f : status.Progress < 0f ? 0f : status.Progress > 1f ? 1f : status.Progress;
            var model = new BarModel
            {
                Fraction = fraction,
                Percent = Percent(fraction),
                Side = Territory.CleanName(status.SideName, Territory.MaxNameLength),
                LockSeconds = status.LockSecondsLeft < 0 ? 0 : status.LockSecondsLeft
            };

            switch (status.Phase)
            {
                case CapturePhase.Rising:
                    model.Kind = BarKind.Rising;
                    return model;
                case CapturePhase.Falling:
                    model.Kind = BarKind.Falling;
                    return model;
                case CapturePhase.Contested:
                    model.Kind = BarKind.Contested;
                    return model;
                case CapturePhase.Shielded:
                    if (!inCircle) return none;
                    if (status.Shield == ShieldReason.HoldersAway) model.Kind = BarKind.ShieldAway;
                    else if (status.Shield == ShieldReason.Locked) model.Kind = BarKind.ShieldLocked;
                    else if (status.Shield == ShieldReason.Closed) model.Kind = BarKind.ShieldClosed;
                    else return none;
                    return model;
                default:
                    return none;
            }
        }

        /// <summary>A fraction as a whole percent, rounded DOWN: a bar a hair short of full never reads 100.</summary>
        internal static int Percent(float fraction)
        {
            if (float.IsNaN(fraction) || fraction <= 0f) return 0;
            if (fraction >= 1f) return 100;
            int p = (int)Math.Floor(fraction * 100f + 0.001f);      // the nudge keeps 0.42f * 100f from reading 41.999996 and showing 41
            return p > 99 ? 99 : p;
        }

        /// <summary>A lock's time left as "m:ss", or "h:mm:ss" from an hour up. Digits only, so it needs no translation.</summary>
        internal static string Clock(int seconds)
        {
            if (seconds < 0) seconds = 0;
            int h = seconds / 3600, m = seconds / 60 % 60, s = seconds % 60;
            return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
        }

        /// <summary>
        /// Where the bar's top-left corner goes. A negative or missing setting is the default (centred, <paramref name="topOffset"/> from the top);
        /// either way the whole bar stays on the screen (menus schema v2 rule 4), which also rescues a spot written at a bigger resolution.
        /// </summary>
        internal static void Place(float screenW, float screenH, float width, float height, float settingX, float settingY, float topOffset,
            out float x, out float y)
        {
            float maxX = Math.Max(0f, screenW - width), maxY = Math.Max(0f, screenH - height);
            x = float.IsNaN(settingX) || settingX < 0f ? (screenW - width) * 0.5f : settingX;
            y = float.IsNaN(settingY) || settingY < 0f ? topOffset : settingY;
            x = x < 0f ? 0f : x > maxX ? maxX : x;
            y = y < 0f ? 0f : y > maxY ? maxY : y;
        }

        // ─────────────────────────────────────────────────────────────
        // THE NOTICES
        // ─────────────────────────────────────────────────────────────

        /// <summary>A notice as the player's own game words it: which sentence, with which words, and where on the screen.</summary>
        internal struct NoticeWords
        {
            /// <summary>The TSLocalization key; null for a notice this build has no sentence for.</summary>
            public string Key;
            public string[] Words;

            /// <summary>True: the centre of the screen (something that changed the map). False: the top-left feed.</summary>
            public bool Centre;
        }

        /// <summary>
        /// Routes one notice to its sentence. Names arrive from other players' guilds and characters, so they are cleaned the way a territory name is
        /// (no markup, no token); an empty one is replaced by <paramref name="someone"/> (a side) or <paramref name="anOutpost"/> (a place), which the
        /// caller has in the player's language already. <paramref name="metres"/> is MinOutpostDistance, for the too-close refusal.
        /// </summary>
        internal static NoticeWords Wording(CaptureNotice n, string someone, string anOutpost, string metres)
        {
            var none = new NoticeWords { Key = null, Words = new string[0], Centre = false };
            if (n == null) return none;

            string side0 = Name(n.Text0, someone), post0 = Name(n.Text0, anOutpost), post1 = Name(n.Text1, anOutpost);
            string oldHolder = Territory.CleanName(n.Text1, Territory.MaxNameLength);

            switch (n.Kind)
            {
                case CaptureNoticeKind.UnderAttack:
                    return new NoticeWords { Key = "ts_capture_underattack", Words = new[] { post0 }, Centre = false };
                case CaptureNoticeKind.Taken:
                    return new NoticeWords { Key = "ts_capture_taken", Words = new[] { side0, post1 }, Centre = true };
                case CaptureNoticeKind.Fallen:
                    return oldHolder.Length > 0
                        ? new NoticeWords { Key = "ts_capture_fallen_held", Words = new[] { post0, oldHolder }, Centre = true }
                        : new NoticeWords { Key = "ts_capture_fallen", Words = new[] { post0 }, Centre = true };
                case CaptureNoticeKind.Founded:
                    return new NoticeWords { Key = "ts_capture_founded", Words = new[] { side0, post1 }, Centre = false };
                case CaptureNoticeKind.FoundRefused:
                    return new NoticeWords { Key = RefusalKey(n.Number), Words = new[] { metres ?? "" }, Centre = true };
                case CaptureNoticeKind.Expired:
                    return new NoticeWords { Key = "ts_capture_expired", Words = new[] { post0 }, Centre = false };
                case CaptureNoticeKind.Restored:
                    return new NoticeWords { Key = "ts_capture_restored", Words = new[] { post0 }, Centre = false };
                case CaptureNoticeKind.Marked:
                    return new NoticeWords { Key = "ts_capture_marked", Words = new[] { post0 }, Centre = true };
                case CaptureNoticeKind.Reset:
                    return new NoticeWords { Key = "ts_capture_reset", Words = new[] { post0 }, Centre = false };
                default:
                    return none;
            }
        }

        private static string Name(string raw, string fallback)
        {
            string clean = Territory.CleanName(raw, Territory.MaxNameLength);
            return clean.Length > 0 ? clean : fallback ?? "";
        }

        // ─────────────────────────────────────────────────────────────
        // THE REFUND
        // ─────────────────────────────────────────────────────────────

        /// <summary>How much of <paramref name="amount"/> a pack with room for <paramref name="space"/> more takes, and how much lies at the player's feet.</summary>
        internal static void RefundSplit(int amount, int space, out int toPack, out int toGround)
        {
            if (amount < 0) amount = 0;
            if (space < 0) space = 0;
            toPack = Math.Min(amount, space);
            toGround = amount - toPack;
        }

        /// <summary>
        /// The standards THIS game placed and paid for, so that a refusal is refunded only for one of them (and for none the player did not pay for:
        /// Infinity Hammer places free, and so does a free-build world). One entry per placement, each good for one refund and for
        /// <see cref="RefundWindowSeconds"/>. A server that sent two notices for one standard refunds the first and not the second.
        /// </summary>
        internal sealed class FoundLedger
        {
            private readonly List<float> _at = new List<float>();

            internal int Count => _at.Count;

            internal void Note(float now) => _at.Add(now);

            /// <summary>Takes the oldest placement still inside the window. False when there is none: no refund is owed.</summary>
            internal bool TryTake(float now, float window)
            {
                _at.RemoveAll(t => now - t > window || t > now + 1f);
                if (_at.Count == 0) return false;
                _at.RemoveAt(0);
                return true;
            }

            internal void Clear() => _at.Clear();
        }

        // ─────────────────────────────────────────────────────────────
        // A POSTED STANDARD ON THE REAL GROUND
        // ─────────────────────────────────────────────────────────────

        /// <summary>How far a standard may stand from the ground (or from where its ZDO says it stands) before it is moved: 5 cm.</summary>
        internal const float SettleTolerance = 0.05f;

        /// <summary>
        /// Should a standard this game owns be moved to the ground? The server posts one at the height of the world's ORIGINAL terrain (a dedicated
        /// server has no terrain colliders to ask), which is buried where players have raised the ground and floating where they have dug it, and a
        /// floating standard has no support and breaks by itself (WearNTear.cs:568-574 and 685-691). <paramref name="hit"/> is whether the ground query
        /// found terrain at all (ZoneSystem.GetGroundHeight's two-argument form: its one-argument form hands back its own input on a miss, which would
        /// read as "already on the ground"). Ground under water is left where the server put it. Never when the answer is not a number.
        /// </summary>
        internal static bool NeedsSettle(float y, float ground, bool hit, float waterLevel = float.NegativeInfinity)
        {
            if (!hit || float.IsNaN(y) || float.IsNaN(ground) || float.IsInfinity(ground)) return false;
            if (ground < waterLevel) return false;
            return Math.Abs(y - ground) > SettleTolerance;
        }

        /// <summary>
        /// Should a standard this game does NOT own follow its ZDO? The owner settled it after this game had already made the object, and a static
        /// piece's position is read from the ZDO only when the object is made, so the object has to be moved by hand.
        /// </summary>
        internal static bool NeedsSnap(float objectY, float zdoY)
        {
            if (float.IsNaN(objectY) || float.IsNaN(zdoY) || float.IsInfinity(zdoY)) return false;
            return Math.Abs(objectY - zdoY) > SettleTolerance;
        }

        /// <summary>Where the standard goes: the SAME x and z it has (the server compares the flat position with the capture point and re-posts one more than 1.5 m off), the ground's height.</summary>
        internal static Vector3 SettleTarget(Vector3 from, float ground) => new Vector3(from.x, ground, from.z);

        // ─────────────────────────────────────────────────────────────
        // GOD AND GHOST
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Does the player's character carry "TS_noCount" (an admin in god or ghost mode neither takes, defends nor blocks)? Only an admin: the server
        /// honours the key only for a peer it knows is one, and a player who is not cannot be in either mode without a cheat the server does not count.
        /// </summary>
        internal static bool NoCountWanted(bool isAdmin, bool god, bool ghost) => isAdmin && (god || ghost);

        /// <summary>0.7.2: the no-cost key is true for an admin (the server's word) building at no cost by the game's own switch or by Infinity Hammer's.</summary>
        internal static bool NoCostWanted(bool isAdmin, bool gameNoCost, bool hammerNoCost) => isAdmin && (gameNoCost || hammerNoCost);
    }
}
