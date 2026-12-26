using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using UnityEngine;

namespace TerroritySmellatory.Tests
{
    // 0.7.0, the capture rule on the player's own game (Rules/CaptureClientMath.cs): which outposts' circles a point is in, what the founding
    // pre-check refuses, what the capture bar says for a status, how a notice is worded, the refund and its ledger, the god and ghost key. The
    // game-facing halves (Rules/CaptureClient.cs, CaptureHud.cs, CaptureRules.cs) only gather inputs and act on these answers.
    internal static partial class Program
    {
        static partial void CaptureClientGroups()
        {
            Run("capture client: the circles - outposts only, the capture point, flat, the edge, a ward's reach, the nearest of two", CapClientCircles);
            Run("capture client: founding asked first - disabled, inside an outpost, too close; never more than the server would refuse", CapClientFounding);
            Run("capture client: every refusal has its sentence, and a number from a later server has the general one", CapClientRefusalKeys);
            Run("capture client: what the bar says - stale, idle, filling, draining, contested, and the shield only inside the circle", CapClientBar);
            Run("capture client: percent rounds down, the lock reads as a clock, and the bar is always kept on the screen", CapClientPercentClockPlace);
            Run("capture client: each notice finds its sentence and its words; names are cleaned; a blank name falls back", CapClientNotices);
            Run("capture client: the refund split, and the ledger - once per standard this game paid for, inside the window", CapClientRefund);
            Run("hidden outposts: the layout is the reference camp, turns as one, and a site's line reads back", CampLayoutAndLines);
            Run("capture client: the god and ghost key is an admin's alone", CapClientNoCount);
            Run("capture client: a posted standard goes onto the real ground - buried, floating, level, a miss, under water; the others follow the owner; x and z never change", CapClientSettle);
            Run("capture client: every sentence the code asks for is in the English table, with the words it is given and no stray $ or [word]", () => CapClientTextTable());
        }

        // ─────────────────────────────────────────────────────────────
        // HELPERS
        // ─────────────────────────────────────────────────────────────

        private static Territory CapClientPost(int id, float x, float z, float half = 20f, string name = null)
        {
            var t = new Territory
            {
                Id = id,
                Name = name ?? ("Post " + id),
                Kind = TerritoryShapeKind.Circle,
                X = x,
                Z = z,
                HalfX = half,
                HalfZ = half,
                Flags = TerritoryFlags.Capturable,
                PvP = PvPRule.ForcedOn
            };
            return t;
        }

        private static Territory CapClientLand(int id, float x, float z, float half)
        {
            return new Territory { Id = id, Name = "Land " + id, Kind = TerritoryShapeKind.Circle, X = x, Z = z, HalfX = half, HalfZ = half };
        }

        private static CaptureStatus CapClientStatus(CapturePhase phase, float progress = 0.5f, string side = "Wolves", ShieldReason shield = ShieldReason.None, int lockSeconds = 0)
        {
            return new CaptureStatus { TerritoryId = 7, Phase = phase, Progress = progress, SideName = side, Shield = shield, LockSecondsLeft = lockSeconds };
        }

        // ─────────────────────────────────────────────────────────────
        // THE CIRCLES
        // ─────────────────────────────────────────────────────────────

        private static void CapClientCircles()
        {
            var placed = CapClientPost(2, 1000f, 1000f, 30f);
            placed.HasStandard = true;
            placed.StandardX = 1010f;
            placed.StandardZ = 1005f;
            var list = new List<Territory> { CapClientLand(1, 0f, 0f, 50f), CapClientPost(3, -500f, 200f, 25f, "North Camp"), placed };

            List<CaptureClientMath.Post> posts = CaptureClientMath.Posts(list);
            Check(posts.Count == 2, "only the Capturable territories give a post: the plain land gives none");
            Check(posts[0].Id == 3 && posts[0].X == -500f && posts[0].Z == 200f && posts[0].Name == "North Camp", "an unplaced capture point is the middle of the first part, and carries the name");
            Check(posts[1].Id == 2 && posts[1].X == 1010f && posts[1].Z == 1005f, "an admin's placed capture point is the one used, not the territory's middle");
            Check(CaptureClientMath.Posts(null).Count == 0 && CaptureClientMath.Posts(new List<Territory>()).Count == 0, "a world with no list or no outposts has no posts");

            var one = new List<CaptureClientMath.Post> { new CaptureClientMath.Post { Id = 1, Name = "A", X = 100f, Z = 100f } };
            Check(CaptureClientMath.InCircle(one, 100f, 100f, 0f, 12f) == 0, "the capture point itself is in the circle");
            Check(CaptureClientMath.InCircle(one, 111f, 100f, 0f, 12f) == 0, "11 m out is inside a 12 m circle");
            Check(CaptureClientMath.InCircle(one, 112f, 100f, 0f, 12f) == 0, "the edge counts as inside");
            Check(CaptureClientMath.InCircle(one, 112.5f, 100f, 0f, 12f) == -1, "just past the edge is outside");
            Check(CaptureClientMath.InCircle(one, 108f, 108f, 0f, 12f) == 0 && CaptureClientMath.InCircle(one, 110f, 110f, 0f, 12f) == -1,
                "measured in the flat, on both axes (8,8 is 11.3 m out, 10,10 is 14.1 m out)");
            Check(CaptureClientMath.InCircle(one, 120f, 100f, 0f, 12f) == -1, "a wall 20 m away is not touched");
            Check(CaptureClientMath.InCircle(one, 120f, 100f, 8f, 12f) == 0, "a ward of radius 8 at 20 m overlaps the circle: the overlap test, not a point test");
            Check(CaptureClientMath.InCircle(one, 125f, 100f, 8f, 12f) == -1, "...and at 25 m it does not");
            Check(CaptureClientMath.InCircle(one, 100f, 100f, -5f, 12f) == 0 && CaptureClientMath.InCircle(one, 100f, 100f, float.NaN, 12f) == 0, "a nonsense reach counts as none");
            Check(CaptureClientMath.InCircle(one, float.NaN, 100f, 0f, 12f) == -1 && CaptureClientMath.InCircle(one, 100f, float.NaN, 0f, 12f) == -1, "a point that is not a number is nowhere");
            Check(CaptureClientMath.InCircle(one, 100f, 100f, 0f, 0f) == -1 && CaptureClientMath.InCircle(one, 100f, 100f, 0f, -3f) == -1, "a circle with no radius holds nothing");
            Check(CaptureClientMath.InCircle(null, 0f, 0f, 0f, 12f) == -1 && CaptureClientMath.InCircle(new List<CaptureClientMath.Post>(), 0f, 0f, 0f, 12f) == -1, "no posts, no circle");

            var two = new List<CaptureClientMath.Post>
            {
                new CaptureClientMath.Post { Id = 1, Name = "A", X = 0f, Z = 0f },
                new CaptureClientMath.Post { Id = 2, Name = "B", X = 20f, Z = 0f }
            };
            Check(CaptureClientMath.InCircle(two, 9f, 0f, 0f, 12f) == 0, "two circles that overlap: a point in both names the nearer capture point (A)");
            Check(CaptureClientMath.InCircle(two, 11f, 0f, 0f, 12f) == 1, "...and the other side of the middle names B");
            Check(CaptureClientMath.InCircle(two, 10f, 0f, 0f, 12f) == 0, "exactly between them: the first in the list");
        }

        // ─────────────────────────────────────────────────────────────
        // FOUNDING, ASKED FIRST
        // ─────────────────────────────────────────────────────────────

        private static void CapClientFounding()
        {
            var camp = CapClientPost(5, 1000f, 1000f, 20f);                  // ground: 20 m round (1000, 1000)
            var town = CapClientLand(6, -3000f, 0f, 200f);                   // not an outpost
            var list = new List<Territory> { town, camp };

            Check(CaptureClientMath.Founding(true, false, 5000f, 5000f, list, 150f) == null, "open ground far from every outpost: the server decides");
            Check(CaptureClientMath.Founding(false, false, 5000f, 5000f, list, 150f) == FoundRefusal.Disabled, "PlayersMayFound off: refused up front");
            Check(CaptureClientMath.Founding(false, false, 5000f, 5000f, null, 150f) == FoundRefusal.Disabled, "...even before any list has arrived");
            Check(CaptureClientMath.Founding(true, false, 5000f, 5000f, null, 150f) == null && CaptureClientMath.Founding(true, false, 5000f, 5000f, new List<Territory>(), 150f) == null,
                "with no outposts known there is nothing to be too close to");

            Check(CaptureClientMath.Founding(true, false, 1010f, 1000f, list, 150f) == FoundRefusal.InsideTerritory, "on an outpost's ground: refused (nothing sits inside an outpost)");
            Check(CaptureClientMath.Founding(true, false, -3000f, 10f, list, 150f) == null, "inside a plain territory it is NOT refused here: only the server knows whether that one allows it");

            Check(CaptureClientMath.Founding(true, false, 1100f, 1000f, list, 150f) == FoundRefusal.TooClose, "100 m from an outpost's standard with 150 m wanted: too close");
            Check(CaptureClientMath.Founding(true, false, 1150f, 1000f, list, 150f) == null, "exactly 150 m: left to the server, never refused on the edge");
            Check(CaptureClientMath.Founding(true, false, 1151f, 1000f, list, 150f) == null, "151 m is fine");
            Check(CaptureClientMath.Founding(true, false, 1100f, 1000f, list, 0f) == null, "MinOutpostDistance 0 allows them side by side");
            Check(CaptureClientMath.Founding(true, false, 1100f, 1000f, list, float.NaN) == null && CaptureClientMath.Founding(true, false, 1100f, 1000f, list, -5f) == null, "a distance that is not a number or is negative asks for none");
            Check(CaptureClientMath.Founding(true, false, 1000f, 1100f, list, 150f) == FoundRefusal.TooClose, "the distance is flat in both axes");
            Check(CaptureClientMath.Founding(true, false, 1000f, 1000f, new List<Territory> { town }, 150f) == null, "a plain territory has no capture point to be near");

            // The capture point is the admin's placed one when there is one.
            var placed = CapClientPost(8, 0f, 0f, 60f);
            placed.HasStandard = true;
            placed.StandardX = 50f;
            placed.StandardZ = 0f;
            var withPlaced = new List<Territory> { placed };
            Check(CaptureClientMath.Founding(true, false, 200f, 0f, withPlaced, 160f) == FoundRefusal.TooClose, "150 m from the PLACED point (not from the territory's middle, 200 m away)");

            // An admin who walks through protections is left to the server, even with founding off: it alone knows whether an admin's standard founds anything.
            Check(CaptureClientMath.Founding(false, true, 1010f, 1000f, list, 150f) == null, "a bypassing admin is never refused here");

            // 0.7.2: an admin building at no cost marks unclaimed outposts: no switch and no distance, only an outpost's own ground.
            Check(CaptureClientMath.Founding(false, false, 5000f, 5000f, list, 150f, marking: true) == null, "marking: PlayersMayFound off does not stop an admin at no cost");
            Check(CaptureClientMath.Founding(true, false, 1100f, 1000f, list, 150f, marking: true) == null, "marking: 100 m from another outpost is fine");
            Check(CaptureClientMath.Founding(true, false, 1010f, 1000f, list, 150f, marking: true) == FoundRefusal.InsideTerritory, "marking: still never inside another outpost");

            Check(CaptureClientMath.Founding(true, false, float.NaN, 0f, list, 150f) == null, "a position that is not a number is left to the server");
        }

        private static void CapClientRefusalKeys()
        {
            string[] keys =
            {
                CaptureClientMath.RefusalKey((int)FoundRefusal.Disabled), CaptureClientMath.RefusalKey((int)FoundRefusal.TooMany),
                CaptureClientMath.RefusalKey((int)FoundRefusal.TooClose), CaptureClientMath.RefusalKey((int)FoundRefusal.InsideTerritory),
                CaptureClientMath.RefusalKey((int)FoundRefusal.UnknownBuilder), CaptureClientMath.RefusalKey((int)FoundRefusal.TooManyTerritories),
                CaptureClientMath.RefusalKey((int)FoundRefusal.ReadOnly)
            };
            Check(keys.Distinct().Count() == 7, "seven refusals, seven different sentences");
            Check(keys.All(k => k.StartsWith("ts_capture_found_", StringComparison.Ordinal)), "all in the ts_capture_found_ family");
            Check(CaptureClientMath.RefusalKey(0) == "ts_capture_found_other" && CaptureClientMath.RefusalKey(99) == "ts_capture_found_other" && CaptureClientMath.RefusalKey(-1) == "ts_capture_found_other",
                "a number this build does not know has the general sentence");
        }

        // ─────────────────────────────────────────────────────────────
        // THE BAR
        // ─────────────────────────────────────────────────────────────

        private static void CapClientBar()
        {
            CaptureClientMath.BarModel m = CaptureClientMath.Bar(CapClientStatus(CapturePhase.Rising, 0.42f), 1f, true, true);
            Check(m.Kind == CaptureClientMath.BarKind.Rising && m.Percent == 42 && Math.Abs(m.Fraction - 0.42f) < 1e-5f && m.Side == "Wolves", "a rising bar: kind, 42%, the side's name");

            m = CaptureClientMath.Bar(CapClientStatus(CapturePhase.Falling, 0.3f), 1f, true, false);
            Check(m.Kind == CaptureClientMath.BarKind.Falling && m.Percent == 30, "a draining bar shows for a player in the outpost but outside the circle");

            m = CaptureClientMath.Bar(CapClientStatus(CapturePhase.Contested, 0.6f), 1f, true, true);
            Check(m.Kind == CaptureClientMath.BarKind.Contested && m.Percent == 60, "a contested bar is frozen where it was");

            Check(CaptureClientMath.Bar(null, 0f, true, true).Kind == CaptureClientMath.BarKind.None, "no status: no bar");
            Check(CaptureClientMath.Bar(CapClientStatus(CapturePhase.Rising), 1f, false, true).Kind == CaptureClientMath.BarKind.None, "a player who does not stand in that outpost sees nothing of it");
            Check(CaptureClientMath.Bar(CapClientStatus(CapturePhase.Idle), 1f, true, true).Kind == CaptureClientMath.BarKind.None, "an Idle status is nothing to show");
            Check(CaptureClientMath.Bar(CapClientStatus(CapturePhase.Rising), 4.99f, true, true).Kind == CaptureClientMath.BarKind.Rising, "a status 4.99 s old is fresh");
            Check(CaptureClientMath.Bar(CapClientStatus(CapturePhase.Rising), 5f, true, true).Kind == CaptureClientMath.BarKind.None, "a status 5 s old is stale: the server sends one a second");
            Check(CaptureClientMath.Bar(CapClientStatus(CapturePhase.Rising), -1f, true, true).Kind == CaptureClientMath.BarKind.None
                  && CaptureClientMath.Bar(CapClientStatus(CapturePhase.Rising), float.NaN, true, true).Kind == CaptureClientMath.BarKind.None, "an age that makes no sense is stale");

            m = CaptureClientMath.Bar(CapClientStatus(CapturePhase.Shielded, 0f, "", ShieldReason.HoldersAway), 1f, true, true);
            Check(m.Kind == CaptureClientMath.BarKind.ShieldAway, "shielded because its holders are away: said inside the circle");
            m = CaptureClientMath.Bar(CapClientStatus(CapturePhase.Shielded, 0f, "", ShieldReason.Locked, 754), 1f, true, true);
            Check(m.Kind == CaptureClientMath.BarKind.ShieldLocked && m.LockSeconds == 754, "shielded because it was just taken: with the lock's seconds left");
            Check(CaptureClientMath.Bar(CapClientStatus(CapturePhase.Shielded, 0f, "", ShieldReason.Locked, 754), 1f, true, false).Kind == CaptureClientMath.BarKind.None
                  && CaptureClientMath.Bar(CapClientStatus(CapturePhase.Shielded, 0f, "", ShieldReason.HoldersAway), 1f, true, false).Kind == CaptureClientMath.BarKind.None,
                "the shield line is only for the capture circle: outside it, in the outpost, nothing");
            Check(CaptureClientMath.Bar(CapClientStatus(CapturePhase.Shielded, 0f, "", ShieldReason.None), 1f, true, true).Kind == CaptureClientMath.BarKind.None, "shielded with no reason to give: nothing to say");
            Check(CaptureClientMath.Bar(CapClientStatus(CapturePhase.Shielded, 0f, "", ShieldReason.Locked, -9), 1f, true, true).LockSeconds == 0, "a negative lock time reads 0");

            Check(CaptureClientMath.Bar(CapClientStatus(CapturePhase.Shielded, 0f, "", ShieldReason.Closed), 1f, true, true).Kind == CaptureClientMath.BarKind.ShieldClosed
                  && CaptureClientMath.Bar(CapClientStatus(CapturePhase.Shielded, 0f, "", ShieldReason.Closed), 1f, true, false).Kind == CaptureClientMath.BarKind.None, "closed by another mod (0.7.4): said, in the circle only");

            m = CaptureClientMath.Bar(CapClientStatus(CapturePhase.Rising, 1.7f), 0f, true, true);
            Check(m.Percent == 100 && m.Fraction == 1f, "a progress above 1 is a full bar");
            m = CaptureClientMath.Bar(CapClientStatus(CapturePhase.Rising, -0.5f), 0f, true, true);
            Check(m.Percent == 0 && m.Fraction == 0f, "a progress below 0 is an empty bar");
            m = CaptureClientMath.Bar(CapClientStatus(CapturePhase.Rising, float.NaN), 0f, true, true);
            Check(m.Percent == 0 && m.Fraction == 0f, "a progress that is not a number is an empty bar");

            m = CaptureClientMath.Bar(CapClientStatus(CapturePhase.Rising, 0.5f, "<b>Wolves</b> $KEY_Use"), 0f, true, true);
            Check(m.Side == "bWolves/b KEY_Use", "a side's name is cleaned of markup and tokens before it reaches the screen");
            m = CaptureClientMath.Bar(CapClientStatus(CapturePhase.Rising, 0.5f, null), 0f, true, true);
            Check(m.Side == "", "no name is an empty one, never null");
            Check(CaptureClientMath.Bar(null, 0f, true, true).Side == "", "...also for the empty bar");

            var a = new CaptureClientMath.BarModel { Kind = CaptureClientMath.BarKind.Rising, Percent = 5, Side = "A", LockSeconds = 0 };
            var b = new CaptureClientMath.BarModel { Kind = CaptureClientMath.BarKind.Rising, Percent = 5, Side = "A", LockSeconds = 0, Fraction = 0.051f };
            Check(a.Same(b) && !a.Same(new CaptureClientMath.BarModel { Kind = CaptureClientMath.BarKind.Falling, Percent = 5, Side = "A" }), "two models are the same bar when their words would be the same");
        }

        private static void CapClientPercentClockPlace()
        {
            Check(CaptureClientMath.Percent(0f) == 0 && CaptureClientMath.Percent(-1f) == 0 && CaptureClientMath.Percent(float.NaN) == 0, "0, below 0 and not-a-number read 0");
            Check(CaptureClientMath.Percent(0.999f) == 99 && CaptureClientMath.Percent(0.9999999f) == 99, "a bar a hair short of full never reads 100");
            Check(CaptureClientMath.Percent(1f) == 100 && CaptureClientMath.Percent(5f) == 100, "full is 100");
            Check(CaptureClientMath.Percent(0.5f) == 50 && CaptureClientMath.Percent(0.429f) == 42 && CaptureClientMath.Percent(0.01f) == 1, "everything between rounds down");

            Check(CaptureClientMath.Clock(0) == "0:00" && CaptureClientMath.Clock(5) == "0:05" && CaptureClientMath.Clock(65) == "1:05", "a lock under a minute or two reads m:ss");
            Check(CaptureClientMath.Clock(2699) == "44:59" && CaptureClientMath.Clock(3599) == "59:59", "...up to an hour");
            Check(CaptureClientMath.Clock(3600) == "1:00:00" && CaptureClientMath.Clock(86399) == "23:59:59", "from an hour h:mm:ss");
            Check(CaptureClientMath.Clock(-4) == "0:00", "a negative time is nothing");

            CaptureClientMath.Place(1920f, 1080f, 380f, 100f, -1f, -1f, 97f, out float x, out float y);
            Near(x, 770f, "the default is centred");
            Near(y, 97f, "the default is the offset from the top");
            CaptureClientMath.Place(1920f, 1080f, 380f, 100f, 100f, 200f, 97f, out x, out y);
            Check(x == 100f && y == 200f, "a spot that is set is where it goes");
            CaptureClientMath.Place(1920f, 1080f, 380f, 100f, 9000f, 9000f, 97f, out x, out y);
            Check(x == 1540f && y == 980f, "a spot written at a bigger screen is pulled back so the whole bar is on this one");
            CaptureClientMath.Place(1920f, 1080f, 380f, 100f, 500f, -1f, 97f, out x, out y);
            Check(x == 500f && y == 97f, "one axis set and the other default: each is judged alone");
            CaptureClientMath.Place(300f, 200f, 380f, 100f, -1f, -1f, 97f, out x, out y);
            Check(x == 0f && y == 97f, "a bar wider than the screen sits at its left edge");
            CaptureClientMath.Place(1920f, 100f, 380f, 150f, -1f, -1f, 97f, out x, out y);
            Check(y == 0f, "a bar taller than the screen sits at the top");
            CaptureClientMath.Place(1920f, 1080f, 380f, 100f, float.NaN, float.NaN, 97f, out x, out y);
            Check(x == 770f && y == 97f, "a setting that is not a number is the default");
            CaptureClientMath.Place(1920f, 1080f, 380f, 100f, -1f, -1f, 5000f, out x, out y);
            Check(y == 980f, "a default offset below the screen is clamped too");
        }

        // ─────────────────────────────────────────────────────────────
        // THE NOTICES
        // ─────────────────────────────────────────────────────────────

        private static CaptureNotice CapClientNotice(CaptureNoticeKind kind, string t0 = "", string t1 = "", int number = 0) =>
            new CaptureNotice { Kind = kind, Text0 = t0, Text1 = t1, Number = number };

        private static void CapClientNotices()
        {
            const string someone = "Someone", anOutpost = "an outpost", metres = "150";
            CaptureClientMath.NoticeWords w;

            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.UnderAttack, "North Camp"), someone, anOutpost, metres);
            Check(w.Key == "ts_capture_underattack" && w.Words.SequenceEqual(new[] { "North Camp" }) && !w.Centre, "under attack: the outpost's name, in the top-left feed");

            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.Taken, "Wolves", "North Camp"), someone, anOutpost, metres);
            Check(w.Key == "ts_capture_taken" && w.Words.SequenceEqual(new[] { "Wolves", "North Camp" }) && w.Centre, "taken: the side, then the outpost, in the centre");

            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.Fallen, "North Camp", "Wolves"), someone, anOutpost, metres);
            Check(w.Key == "ts_capture_fallen_held" && w.Words.SequenceEqual(new[] { "North Camp", "Wolves" }) && w.Centre, "fallen with an old holder: the outpost, then who lost it");
            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.Fallen, "North Camp", ""), someone, anOutpost, metres);
            Check(w.Key == "ts_capture_fallen" && w.Words.SequenceEqual(new[] { "North Camp" }) && w.Centre, "fallen with nobody holding it: the plain sentence");

            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.Founded, "Cora", "Cora's Camp"), someone, anOutpost, metres);
            Check(w.Key == "ts_capture_founded" && w.Words.SequenceEqual(new[] { "Cora", "Cora's Camp" }) && !w.Centre, "founded: the side, then the outpost, in the feed");

            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.Expired, "North Camp"), someone, anOutpost, metres);
            Check(w.Key == "ts_capture_expired" && w.Words.SequenceEqual(new[] { "North Camp" }) && !w.Centre, "expired: the outpost");

            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.Restored, "North Camp"), someone, anOutpost, metres);
            Check(w.Key == "ts_capture_restored" && w.Words.SequenceEqual(new[] { "North Camp" }) && !w.Centre, "restored: the outpost");

            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.Marked, "Outpost 3"), someone, anOutpost, metres);
            Check(w.Key == "ts_capture_marked" && w.Words.SequenceEqual(new[] { "Outpost 3" }) && w.Centre, "marked (0.7.2): the outpost, in the centre, to the admin who built the standard");

            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.Reset, "North Pass"), someone, anOutpost, metres);
            Check(w.Key == "ts_capture_reset" && w.Words.SequenceEqual(new[] { "North Pass" }) && !w.Centre, "nobody's again (0.7.4): the outpost, in the feed");

            foreach (FoundRefusal r in Enum.GetValues(typeof(FoundRefusal)))
            {
                w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.FoundRefused, "", "", (int)r), someone, anOutpost, metres);
                Check(w.Key == CaptureClientMath.RefusalKey((int)r) && w.Centre && w.Words.SequenceEqual(new[] { metres }), $"a refused standard ({r}): its own sentence in the centre, with the distance as the first word");
            }
            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.FoundRefused, "", "", 42), someone, anOutpost, null);
            Check(w.Key == "ts_capture_found_other" && w.Words.SequenceEqual(new[] { "" }), "a refusal from a later server: the general sentence, and a missing distance is empty text");

            // Names come from other players' guilds and characters: no markup, no token, never longer than a territory's name.
            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.Taken, "<color=red>Evil</color> $KEY_Use", "Camp"), someone, anOutpost, metres);
            Check(w.Words[0] == "color=redEvil/color KEY_Use", "a side's name is cleaned: " + w.Words[0]);
            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.Taken, new string('x', 200), "Camp"), someone, anOutpost, metres);
            Check(w.Words[0].Length == Territory.MaxNameLength, "...and held to the length of a territory's name");

            // A name that is blank after cleaning is replaced by the caller's own words (which are in the player's language).
            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.Taken, "", ""), someone, anOutpost, metres);
            Check(w.Words.SequenceEqual(new[] { someone, anOutpost }), "an unnamed side is 'someone' and an unnamed outpost is 'an outpost'");
            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.Taken, "<>$", "  "), someone, anOutpost, metres);
            Check(w.Words.SequenceEqual(new[] { someone, anOutpost }), "a name of nothing but markup is blank too");
            w = CaptureClientMath.Wording(CapClientNotice(CaptureNoticeKind.UnderAttack, null), someone, anOutpost, metres);
            Check(w.Words.SequenceEqual(new[] { anOutpost }), "a missing name does not throw");

            Check(CaptureClientMath.Wording(null, someone, anOutpost, metres).Key == null, "no notice, no sentence");
            Check(CaptureClientMath.Wording(CapClientNotice((CaptureNoticeKind)99), someone, anOutpost, metres).Key == null, "a kind this build does not know has no sentence (and ReadCapture would not have passed it)");
        }

        // ─────────────────────────────────────────────────────────────
        // THE REFUND
        // ─────────────────────────────────────────────────────────────

        private static void CapClientRefund()
        {
            int toPack, toGround;
            CaptureClientMath.RefundSplit(20, 100, out toPack, out toGround);
            Check(toPack == 20 && toGround == 0, "room for all of it: all of it to the pack");
            CaptureClientMath.RefundSplit(20, 12, out toPack, out toGround);
            Check(toPack == 12 && toGround == 8, "room for 12 of 20: 12 to the pack, 8 at the feet");
            CaptureClientMath.RefundSplit(20, 0, out toPack, out toGround);
            Check(toPack == 0 && toGround == 20, "a full pack: all of it at the feet");
            CaptureClientMath.RefundSplit(0, 10, out toPack, out toGround);
            Check(toPack == 0 && toGround == 0, "nothing owed, nothing given");
            CaptureClientMath.RefundSplit(-5, 10, out toPack, out toGround);
            Check(toPack == 0 && toGround == 0, "a negative amount is nothing");
            CaptureClientMath.RefundSplit(5, -9, out toPack, out toGround);
            Check(toPack == 0 && toGround == 5, "a negative room is none");

            var ledger = new CaptureClientMath.FoundLedger();
            const float window = CaptureClientMath.RefundWindowSeconds;
            Check(!ledger.TryTake(100f, window), "nothing placed, nothing refunded: a notice for a standard this game did not pay for gives nothing");

            ledger.Note(100f);
            Check(ledger.Count == 1 && ledger.TryTake(103f, window), "a placement is good for one refund");
            Check(!ledger.TryTake(104f, window) && ledger.Count == 0, "...and only one: a second notice for the same standard gives nothing");

            ledger.Note(200f);
            ledger.Note(210f);
            Check(ledger.TryTake(215f, window) && ledger.TryTake(216f, window) && !ledger.TryTake(217f, window), "two standards placed, two refunds, then none");

            ledger.Note(300f);
            Check(ledger.TryTake(300f + window, window), "a refusal exactly at the end of the window still counts");
            ledger.Note(300f);
            Check(!ledger.TryTake(300f + window + 0.5f, window) && ledger.Count == 0, "one past the window does not, and the stale entry is dropped");

            ledger.Note(400f);
            ledger.Note(450f);
            Check(ledger.TryTake(400f + window + 10f, window) && !ledger.TryTake(400f + window + 11f, window), "an old placement expires and the newer one is still owed");

            ledger.Note(9999f);
            Check(!ledger.TryTake(100f, window) && ledger.Count == 0, "a placement dated in the future (the clock restarted) is dropped, never banked");

            ledger.Note(500f);
            ledger.Clear();
            Check(ledger.Count == 0 && !ledger.TryTake(501f, window), "a new session forgets what the last one placed");
        }

        // ─────────────────────────────────────────────────────────────
        // GOD AND GHOST
        // ─────────────────────────────────────────────────────────────

        private static void CampLayoutAndLines()
        {
            // A player's own outpost, piece for piece: a change here is a change the owner must see first.
            CampPiece[] all = CampLayout.Pieces;
            Check(all.Length == 69, $"69 pieces ({all.Length})");
            Check(all.Count(p => p.Prefab == "OP_PalisadeWall") == 44 && all.Count(p => p.Prefab == CampLayout.Gate) == 4 && all.Count(p => p.Prefab == "OP_SpikeBarricade") == 12 &&
                  all.Count(p => p.Prefab == "OP_SignalBrazier") == 4 && all.Count(p => p.Prefab == CampLayout.Cache) == 1, "44 walls, 4 gates, 12 spike barricades, 4 braziers, 1 supply cache");
            Check(all.All(p => p.Prefab != "OP_Standard"), "no standard: one goes up only for whoever takes the outpost");
            Check(all.All(p => Math.Sqrt(p.X * p.X + p.Z * p.Z) < CampLayout.Radius), "all of it stands within the layout's radius");

            CampPiece east = CampLayout.Turned(new CampPiece("x", 0f, 0.1f, 10f, 350f), 90f);
            Check(Math.Abs(east.X - 10f) < 0.001f && Math.Abs(east.Z) < 0.001f && Math.Abs(east.Yaw - 80f) < 0.001f && east.Up == 0.1f, "a quarter turn takes north to east, and the piece turns with it");
            CampPiece a = CampLayout.Turned(all[0], 67.5f), b = CampLayout.Turned(all[1], 67.5f);
            double before = Math.Sqrt(Math.Pow(all[0].X - all[1].X, 2) + Math.Pow(all[0].Z - all[1].Z, 2)), after = Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Z - b.Z, 2));
            Check(Math.Abs(before - after) < 0.001, "turning keeps every distance");

            var site = new CampSite { Id = 7, X = -21234.5f, Z = 6789.25f, Yaw = 337.5f, TerritoryId = 12 };
            CampSite read = CampSite.Parse(site.Line());
            Check(read != null && read.Id == 7 && read.X == site.X && read.Z == site.Z && read.Yaw == site.Yaw && read.TerritoryId == 12 && read.Raised, "a site's line reads back, far out in a big world too: " + site.Line());
            Check(!CampSite.Parse("3 1 2 0 0").Raised, "territory 0 is still hidden");
            foreach (string bad in new[] { null, "", "# a note about it all", "1 2 3", "x 1 2 0 0", "0 1 2 0 0", "1 NaN 2 0 0", "1 1 2 zz 0" })
                Check(CampSite.Parse(bad) == null, $"'{bad}' is no site");

            // 0.7.4: an outpost another mod placed
            var placed = new PlacedCamp { Id = 3, X = 60.25f, Z = -1390f, Yaw = 90f, TerritoryId = 8, Built = true };
            PlacedCamp back = PlacedCamp.Parse(placed.Line());
            Check(back != null && back.Id == 3 && back.X == 60.25f && back.Z == -1390f && back.Yaw == 90f && back.TerritoryId == 8 && back.Built && !back.Levelled && back.PieceKey == -3, "a placed outpost's line reads back; its pieces' number is below zero, so never a hidden one's");
            foreach (string bad in new[] { null, "", "# x", "1 2 3 4 5 1", "0 1 2 0 5 1 1", "1 1 2 0 0 1 1", "1 NaN 2 0 5 1 1", "a 1 2 0 5 1 1" })
                Check(PlacedCamp.Parse(bad) == null, $"'{bad}' is no placed outpost");
        }

        private static void CapClientNoCount()
        {
            Check(CaptureClientMath.NoCountWanted(true, true, false), "an admin in god mode is not counted");
            Check(CaptureClientMath.NoCountWanted(true, false, true), "an admin in ghost mode is not counted");
            Check(CaptureClientMath.NoCountWanted(true, true, true), "...nor in both");
            Check(!CaptureClientMath.NoCountWanted(true, false, false), "an admin in neither is counted like anyone");
            Check(!CaptureClientMath.NoCountWanted(false, true, true), "a player the server does not call an admin is always counted");
            Check(!CaptureClientMath.NoCountWanted(false, false, false), "...and so is everyone else");

            // 0.7.2: the no-cost key, which makes an admin's standard mark an unclaimed outpost.
            Check(CaptureClientMath.NoCostWanted(true, true, false), "an admin in the game's own no-cost mode marks");
            Check(CaptureClientMath.NoCostWanted(true, false, true), "an admin with Infinity Hammer's No cost on marks");
            Check(!CaptureClientMath.NoCostWanted(true, false, false), "an admin who pays founds a camp like anyone");
            Check(!CaptureClientMath.NoCostWanted(false, true, true), "a player the server does not call an admin never marks, whatever its game says");

            // 0.7.2: a guild's limit and a lone player's.
            Check(FoundLimits.Of(CaptureSide.Guild(3, "Ravens"), 10, 6) == 10 && FoundLimits.Of(CaptureSide.Player(42, "Cora"), 10, 6) == 6, "each side is held to its own kind's limit");
            Check(FoundLimits.Carried(new[] { "# Default value: 1", "MaxFoundedPerSide = 4" }) == 4, "a server's own old limit is carried over");
            Check(FoundLimits.Carried(new[] { "MaxFoundedPerSide = 1" }) == null, "the old default is not: the new defaults hold");
            Check(FoundLimits.Carried(new[] { "MaxFoundedPerSide = 0" }) == 0, "0, nobody founds, is a server's own choice and is kept");
            Check(FoundLimits.Carried(new[] { "MaxFoundedPerSide = 4", "MaxFoundedPerGuild = 10" }) == null && FoundLimits.Carried(new[] { "MaxFoundedPerPlayer = 6", "MaxFoundedPerSide = 4" }) == null, "once a new one is in the file the old line counts for nothing");
            Check(FoundLimits.Carried(null) == null && FoundLimits.Carried(new[] { "#MaxFoundedPerSide = 4", "MaxFoundedPerSide = lots", "" }) == null, "no file, a comment or a word: nothing");

            Check(OutpostNames.Next(null) == "Outpost 1" && OutpostNames.Next(new List<Territory>()) == "Outpost 1", "the first marked outpost is Outpost 1");
            Check(OutpostNames.Next(new List<Territory> { new Territory { Name = "outpost 1" }, new Territory { Name = "Haven" }, new Territory { Name = "Outpost 3" } }) == "Outpost 2", "...and the next takes the lowest number free");
        }

        // ─────────────────────────────────────────────────────────────
        // A POSTED STANDARD ON THE REAL GROUND
        // ─────────────────────────────────────────────────────────────

        private static void CapClientSettle()
        {
            // The server posts at the world's ORIGINAL height; the real ground is where players left it.
            Check(CaptureClientMath.NeedsSettle(40f, 43.5f, true), "buried 3.5 m under raised ground: move it up");
            Check(CaptureClientMath.NeedsSettle(40f, 36.2f, true), "floating 3.8 m over dug ground: move it down (it would have no support)");
            Check(!CaptureClientMath.NeedsSettle(40f, 40f, true), "already on the ground: leave it");
            Check(!CaptureClientMath.NeedsSettle(40f, 40.05f, true) && !CaptureClientMath.NeedsSettle(40f, 39.95f, true), "5 cm off is on the ground: leave it (the limit itself is not over)");
            Check(CaptureClientMath.NeedsSettle(40f, 40.06f, true) && CaptureClientMath.NeedsSettle(40f, 39.94f, true), "just over 5 cm either way: move it");
            Check(!CaptureClientMath.NeedsSettle(40f, 55f, false), "the terrain query missed (the zone has no collider here): the answer is not the ground, leave it");
            Check(!CaptureClientMath.NeedsSettle(40f, 40f, false) && !CaptureClientMath.NeedsSettle(40f, 0f, false), "a miss never settles, whatever number came back with it");
            Check(!CaptureClientMath.NeedsSettle(float.NaN, 40f, true) && !CaptureClientMath.NeedsSettle(40f, float.NaN, true) && !CaptureClientMath.NeedsSettle(40f, float.PositiveInfinity, true) && !CaptureClientMath.NeedsSettle(40f, float.NegativeInfinity, true),
                "heights that are not numbers are never acted on");

            // Water: ground under it is left where the server put it.
            Check(!CaptureClientMath.NeedsSettle(29f, 25f, true, 30f), "the ground is under the water (25 under 30): left alone");
            Check(CaptureClientMath.NeedsSettle(29f, 30f, true, 30f), "ground exactly at the water level is dry enough: settled");
            Check(CaptureClientMath.NeedsSettle(33f, 31f, true, 30f), "dry ground above the water: settled");
            Check(CaptureClientMath.NeedsSettle(1f, -50f, true), "with no water level given nothing is under water");
            Check(CaptureClientMath.NeedsSettle(33f, 31f, true, float.NaN), "a water level that is not a number does not stop it");

            // The non-owner's game follows the ZDO.
            Check(CaptureClientMath.NeedsSnap(40f, 43.5f) && CaptureClientMath.NeedsSnap(43.5f, 40f), "an object 3.5 m from its ZDO's height is snapped to it, up or down");
            Check(!CaptureClientMath.NeedsSnap(40f, 40f) && !CaptureClientMath.NeedsSnap(40f, 40.05f) && !CaptureClientMath.NeedsSnap(40.05f, 40f), "within 5 cm it stays");
            Check(CaptureClientMath.NeedsSnap(40f, 40.06f), "just over 5 cm it moves");
            Check(!CaptureClientMath.NeedsSnap(float.NaN, 40f) && !CaptureClientMath.NeedsSnap(40f, float.NaN) && !CaptureClientMath.NeedsSnap(40f, float.PositiveInfinity), "a height that is not a number is never followed");

            // Only the height ever changes: the server compares the flat position with the capture point and re-posts one more than 1.5 m off.
            var from = new Vector3(1234.5f, 40f, -678.25f);
            Vector3 to = CaptureClientMath.SettleTarget(from, 43.5f);
            Check(to.x == from.x && to.z == from.z && to.y == 43.5f, "the target keeps x and z exactly and takes the ground's height");
            Check(from.y == 40f, "and the position it was made from is untouched");
        }

        // ─────────────────────────────────────────────────────────────
        // THE TEXT TABLE (9L)
        // ─────────────────────────────────────────────────────────────

        private static string CapClientRoot(string here) => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here) ?? ".", ".."));

        // Every sentence the capture code asks the table for must be in it, and say what the code gives it: a missing row shows on screen as its own
        // key, and a translation that drops a $n or adds a $ reads wrong (9L: keep $1, no other $, no [word]). Read from the source files, as the
        // barrier's no-raw-upload guard reads its own.
        private static void CapClientTextTable([CallerFilePath] string here = "")
        {
            string root = CapClientRoot(here);
            string table = File.ReadAllText(Path.Combine(root, "Rules", "CaptureText.Client.cs"));
            var rows = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(table, "\\(\\s*\"(ts_capture_[a-z0-9_]+)\"\\s*,\\s*\"((?:[^\"\\\\]|\\\\.)*)\"\\s*\\)"))
            {
                Check(!rows.ContainsKey(m.Groups[1].Value), $"{m.Groups[1].Value} is in the table once");
                rows[m.Groups[1].Value] = m.Groups[2].Value;
            }
            Check(rows.Count >= 25, $"the client's table was found and read ({rows.Count} rows)");

            // How many words the code gives each sentence (the highest $n each may use).
            var words = new Dictionary<string, int>
            {
                ["ts_capture_underattack"] = 1, ["ts_capture_taken"] = 2, ["ts_capture_fallen"] = 1, ["ts_capture_fallen_held"] = 2, ["ts_capture_founded"] = 2,
                ["ts_capture_expired"] = 1, ["ts_capture_restored"] = 1, ["ts_capture_marked"] = 1, ["ts_capture_reset"] = 1, ["ts_capture_someone"] = 0, ["ts_capture_an_outpost"] = 0,
                ["ts_capture_found_disabled"] = 1, ["ts_capture_found_toomany"] = 1, ["ts_capture_found_tooclose"] = 1, ["ts_capture_found_inside"] = 1,
                ["ts_capture_found_unknown"] = 1, ["ts_capture_found_territories"] = 1, ["ts_capture_found_readonly"] = 1, ["ts_capture_found_other"] = 1,
                ["ts_capture_refund"] = 0, ["ts_capture_refund_ground"] = 0, ["ts_capture_no_build"] = 1,
                ["ts_capture_hud_rising"] = 1, ["ts_capture_hud_falling"] = 1, ["ts_capture_hud_contested"] = 0,
                ["ts_capture_hud_shield_away"] = 1, ["ts_capture_hud_shield_locked"] = 2, ["ts_capture_hud_shield_closed"] = 1
            };
            foreach (var kv in words)
            {
                Check(rows.TryGetValue(kv.Key, out string english), $"{kv.Key} has a row");
                if (english == null) continue;
                foreach (Match d in Regex.Matches(english, "\\$(\\d+)"))
                    Check(int.Parse(d.Groups[1].Value) <= kv.Value, $"{kv.Key} uses ${d.Groups[1].Value} but is given {kv.Value} word(s)");
                Check(Regex.Replace(english, "\\$\\d+", "").IndexOf('$') < 0, $"{kv.Key} has a $ that is not a word");
                Check(!Regex.IsMatch(english, "\\[[A-Za-z0-9_]+\\]"), $"{kv.Key} holds a [word], which reads as a missing token");
                Check(english.IndexOf('—') < 0 && english.IndexOf('–') < 0, $"{kv.Key} holds a dash a player would read as an em dash");
            }
            foreach (string key in rows.Keys)
                Check(words.ContainsKey(key), $"{key} is in the table but this test does not know what words it is given: add it above");

            // Every sentence key the capture code names is in the table.
            string[] code = { "CaptureClient.cs", "CaptureHud.cs", "CaptureRules.cs", "CaptureClientMath.cs" };
            foreach (string file in code)
                foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(root, "Rules", file)), "\"(ts_capture_[a-z0-9_]+)\""))
                    Check(rows.ContainsKey(m.Groups[1].Value), $"{file} asks for {m.Groups[1].Value}, which has no row");
        }
    }
}
