using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TerroritySmellatory.Tests
{
    // 0.7.0: capturable outposts - the capture rule itself (Core/CaptureMath.cs), the territory record that carries it (Core/Territory.cs,
    // Core/Inheritance.cs, Core/TerritoryEdits.cs), how it travels (Net/Protocol.cs: record 4, protocol 4, RpcCapture) and how the world's file holds
    // it (Net/TerritoryJson.cs: file version 8), and the supply lists (Core/SupplyMath.cs).
    internal static partial class Program
    {
        static partial void CaptureGroups()
        {
            Run("capture: a side is a guild or a lone player, equal by number and never by name, and a guild never equals a player", CapSides);
            Run("capture: the lock, the watch and the shield - rule 4 case by case", CapLockWatchShield);
            Run("capture: the step on neutral ground - rise, capture, contest, fall, a second side starts from zero", CapStepNeutral);
            Run("capture: the step with MinAttackers, old holders as one more side, and bad input", CapStepEdges);
            Run("capture: the step with a standard standing - nothing to take, only Shielded or Idle", CapStepStandard);
            Run("capture: the step without the kit - starts refused while shielded, a running attack is not, defenders freeze it", CapStepNoKit);
            Run("capture: what a game was last told - reset, and who is shielded", CapView);
            Run("capture: 0.7.4 - closed by another mod, and one side faster; without one, step for step as before", CapClosedAndRate);
            Run("record: Capturable is bit 16, known, in no default set; the helpers read and write the holder", CapRecordHelpers);
            Run("record: version 4 round-trips every capture field; a version 3 reader stops early; a version 3 record reads at the defaults", CapRecordWire);
            Run("rule 9: Capturable takes StructureProtect and the visitors option away, forces PvP on, and is never followed", CapRule9Flags);
            Run("rule 9: through a parent - a followed rule never puts back what an outpost cannot have", CapRule9Resolve);
            Run("sanitize: holder names, times and the capture point are cleaned; what is not an outpost keeps only the point", CapSanitize);
            Run("members and words: holders are members, the card says who holds it, {owner} is the holder", CapMembersAndWords);
            Run("edits: an admin's save keeps the server's capture state; an outpost has no children and no combining", CapEdits);
            Run("edits: reshaping an outpost is allowed and takes a capture point left outside back to the middle", CapReshape);
            Run("tree: nothing can sit inside an outpost - the file, the parent check, the auto parent", CapTree);
            Run("wire: protocol 4 - the capture state and the notices round-trip, a truncated or foreign package is kind 0", CapWire);
            Run("wire: the two new requests, and a protocol 3 snapshot and request still read", CapRequests);
            Run("file: version 8 - the keys are written only when set, round-trip, and a version 7 file reads unchanged", CapFile);
            Run("file: outposts by hand, a sub-territory's capture keys are never followed, and the self-check notices a loss", CapFileHand);
            Run("supply: the two lists parse, the defaults whole, a bad entry skipped and never thrown", CapSupply);
        }

        // ─────────────────────────────────────────────────────────────
        // HELPERS
        // ─────────────────────────────────────────────────────────────

        private static readonly CaptureSide CapA = CaptureSide.Guild(1, "Alpha");
        private static readonly CaptureSide CapB = CaptureSide.Guild(2, "Beta");
        private static readonly CaptureSide CapC = CaptureSide.Guild(3, "Gamma");
        private static readonly CaptureSide CapH = CaptureSide.Guild(9, "Holders");
        private static readonly CaptureSide CapSolo = CaptureSide.Player(30L, "Cora");

        private const long CapT0 = 638700000000000000L;

        private static long CapMinutes(double minutes) => (long)(minutes * TimeSpan.TicksPerMinute);

        private static CaptureSettings CapSettings(float seconds = 100f, int minAttackers = 1) => new CaptureSettings
        {
            CaptureSeconds = seconds,
            CaptureRadius = 12f,
            MinAttackers = minAttackers,
            MinDefendersOnline = 1,
            LockMinutes = 45f,
            GraceMinutes = 15f,
            AbandonDays = 7f
        };

        private static List<SidePresence> CapHere(params (CaptureSide side, int count)[] who) =>
            who.Select(w => new SidePresence { Side = w.side, Count = w.count }).ToList();

        private static CaptureProgress CapBar(float seconds, CaptureSide owner) => new CaptureProgress { Seconds = seconds, Owner = owner };

        private static CaptureStepResult CapStep(CaptureProgress bar, CaptureSide holder, bool standard, ShieldReason shield, float dt, CaptureSettings s,
            params (CaptureSide side, int count)[] who)
        {
            List<SidePresence> here = CapHere(who);
            return CaptureMath.Step(bar, holder, standard, shield, here, dt, in s);
        }

        /// <summary>A record with every capture field set, as the server would keep it: held by a guild, a placed point, founded.</summary>
        private static Territory CapFull()
        {
            Territory t = Sample();
            t.Flags = TerritoryFlags.Capturable | TerritoryFlags.BuildProtect | TerritoryFlags.ShowBorder;
            t.PvP = PvPRule.ForcedOn;
            t.HasStandard = true;
            t.StandardX = 1230.5f;
            t.StandardZ = -990.25f;
            t.HolderGuildId = 4242;
            t.HolderGuildName = "Wolves of Ymir";
            t.CapturedUtcTicks = CapT0 + 123L;
            t.HolderSeenUtcTicks = CapT0 + 456L;
            t.Founded = true;
            t.NeutralUtcTicks = CapT0 + 789L;
            return t;
        }

        private static Territory CapPost(int id, float x, float z, float half = 20f, TerritoryFlags extra = TerritoryFlags.None) =>
            new Territory
            {
                Id = id,
                Name = "Post " + id,
                Kind = TerritoryShapeKind.Circle,
                X = x,
                Z = z,
                HalfX = half,
                HalfZ = half,
                Flags = TerritoryFlags.Capturable | extra,
                PvP = PvPRule.ForcedOn
            };

        private static Territory CapLand(int id, string name, float x, float z, float half, TerritoryFlags flags = TerritoryFlags.None) =>
            new Territory { Id = id, Name = name, Kind = TerritoryShapeKind.Circle, X = x, Z = z, HalfX = half, HalfZ = half, Flags = flags };

        private static void CapClosedAndRate()
        {
            CaptureSettings s = CapSettings();
            CaptureSide none = CaptureSide.None;

            // closed, neutral ground: no bar starts; one that runs goes on to its end; it still falls when they leave
            CaptureProgress bar = CapBar(0f, none);
            CaptureStepResult r = CapStep(bar, none, true, ShieldReason.Closed, 5f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Shielded && bar.Seconds == 0f && bar.Owner.IsNone && !r.Captured, "closed: nobody starts on neutral ground, and is told so");
            r = CapStep(bar, none, false, ShieldReason.Closed, 5f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Shielded && bar.Seconds == 0f, "...nor without the kit");
            bar = CapBar(97f, CapA);
            r = CapStep(bar, none, true, ShieldReason.Closed, 5f, s, (CapA, 1));
            Check(r.Captured && r.Taker == CapA, "a capture already running runs to its end: somebody logging off does not stop it");
            bar = CapBar(20f, CapA);
            r = CapStep(bar, none, true, ShieldReason.Closed, 5f, s);
            Check(r.Phase == CapturePhase.Falling && bar.Seconds == 10f, "...and falls as always when they leave");
            bar = CapBar(20f, CapA);
            Check(CapStep(bar, none, true, ShieldReason.Closed, 5f, s, (CapA, 1), (CapB, 1)).Phase == CapturePhase.Contested && bar.Seconds == 20f, "...and is contested as always");
            bar = CapBar(0f, none);
            Check(CapStep(bar, CapH, true, ShieldReason.Closed, 5f, s, (CapA, 1)).Phase == CapturePhase.Shielded, "closed, held, its standard standing: shielded");
            Check(CapStep(bar, CapH, false, ShieldReason.Closed, 5f, s, (CapA, 1)).Phase == CapturePhase.Shielded && bar.Seconds == 0f, "closed, held, without the kit: no start");
            Check(CapStep(bar, none, true, ShieldReason.Locked, 5f, s, (CapA, 1)).Phase == CapturePhase.Rising, "the two older reasons mean nothing on neutral ground, as before");

            // the rate
            bar = CapBar(0f, none);
            CaptureMath.Step(bar, none, true, ShieldReason.None, CapHere((CapA, 1)), 10f, in s, 1.5f);
            Check(bar.Seconds == 15f, "half as fast again: 15 seconds of bar in 10");
            CaptureMath.Step(bar, none, true, ShieldReason.None, CapHere(), 5f, in s, 1.5f);
            Check(bar.Seconds == 5f, "it falls at the usual rate, whatever the rate it rises at");
            foreach (float bad in new[] { 0f, -2f, float.NaN, float.PositiveInfinity })
            {
                bar = CapBar(0f, none);
                CaptureMath.Step(bar, none, true, ShieldReason.None, CapHere((CapA, 1)), 10f, in s, bad);
                Check(bar.Seconds == 10f, $"a rate of {bad} is 1");
            }

            // 20,000 random steps: with no rate given and never closed, the rule and its 0.7.3 form (rate 1) agree in every number
            var rnd = new Random(74);
            CaptureSide[] sides = { CapA, CapB, CapH };
            int differ = 0;
            for (int i = 0; i < 20000; i++)
            {
                float at = rnd.Next(3) == 0 ? 0f : (float)rnd.NextDouble() * 100f;
                CaptureSide owner = sides[rnd.Next(3)], holder = rnd.Next(2) == 0 ? none : CapH;
                CaptureProgress one = CapBar(at, owner), two = CapBar(at, owner);
                var shield = holder.IsNone ? ShieldReason.None : (ShieldReason)rnd.Next(3);
                List<SidePresence> here = sides.Where(_ => rnd.Next(2) == 0).Select(x => new SidePresence { Side = x, Count = rnd.Next(1, 4) }).ToList();
                float dt = (float)rnd.NextDouble() * 3f;
                bool kit = rnd.Next(2) == 0;
                CaptureStepResult a = CaptureMath.Step(one, holder, kit, shield, here, dt, in s), b = CaptureMath.Step(two, holder, kit, shield, here, dt, in s, 1f);
                if (one.Seconds != two.Seconds || !(one.Owner == two.Owner) || a.Phase != b.Phase || a.Captured != b.Captured) differ++;
            }
            Check(differ == 0, $"20,000 random steps without a rate and with 1: the same ({differ} differ)");
        }

        private static bool CapSameSide(CaptureSide a, CaptureSide b) => a == b && a.Equals(b) && a.GetHashCode() == b.GetHashCode();

        // ─────────────────────────────────────────────────────────────
        // SIDES
        // ─────────────────────────────────────────────────────────────

        private static void CapSides()
        {
            Check(CaptureSide.None.IsNone && !CaptureSide.None.IsGuild, "None is none, and no guild");
            Check(default(CaptureSide).IsNone && CaptureSide.None == default(CaptureSide), "the default side is None");

            CaptureSide g = CaptureSide.Guild(7, "Wolves");
            CaptureSide p = CaptureSide.Player(7L, "Wolves");
            Check(g.IsGuild && !g.IsNone && g.GuildId == 7 && g.PlayerId == 0L && g.Name == "Wolves", "a guild side carries its id and name");
            Check(!p.IsGuild && !p.IsNone && p.PlayerId == 7L && p.GuildId == 0 && p.Name == "Wolves", "a player side carries its id and name");

            Check(g != p && !g.Equals(p) && !p.Equals(g), "guild 7 and player 7 are different sides - the same number, different kinds");
            Check(!g.Equals((object)p) && g.Equals((object)CaptureSide.Guild(7, "x")) && !g.Equals(null) && !g.Equals("guild"), "...also through object.Equals");

            Check(CapSameSide(CaptureSide.Guild(7, "Wolves"), CaptureSide.Guild(7, "Renamed")), "a guild renamed is the same side: the name is ignored");
            Check(CapSameSide(CaptureSide.Player(30L, "Cora"), CaptureSide.Player(30L, "Cora Q")), "a player under another name is the same side");
            Check(CaptureSide.Guild(7, "a") != CaptureSide.Guild(8, "a"), "two guilds with the same name are different sides");
            Check(CaptureSide.Player(1L, "a") != CaptureSide.Player(2L, "a"), "two players with the same name are different sides");
            Check(CaptureSide.None != CaptureSide.Guild(1, "") && CaptureSide.None != CaptureSide.Player(1L, ""), "nobody is no guild and no player");
            Check(CaptureSide.Guild(0, "x").IsNone && CaptureSide.Player(0L, "x").IsNone && CaptureSide.Guild(0, "x") == CaptureSide.None, "id 0 is nobody, whatever the name says");
            Check(CaptureSide.Guild(5, null).Name == "" && CaptureSide.Player(5L, null).Name == "", "a null name is stored as empty");

            // A struct that carries both ids (never made by the factories) is a guild, as Territory.Holder reads one.
            var both = new CaptureSide { GuildId = 7, PlayerId = 99L, Name = "both" };
            Check(both.IsGuild && both == g && both != CaptureSide.Player(99L, "x"), "a record with a guild id and a player id is the guild");

            // As a dictionary key and in a set: what a caller that groups players by side relies on.
            var counts = new Dictionary<CaptureSide, int>();
            foreach (CaptureSide s in new[] { g, p, CaptureSide.Guild(7, "again"), CaptureSide.Player(7L, "again") })
                counts[s] = counts.TryGetValue(s, out int n) ? n + 1 : 1;
            Check(counts.Count == 2 && counts[g] == 2 && counts[p] == 2, "grouped by side: two keys, two each");
        }

        // ─────────────────────────────────────────────────────────────
        // THE LOCK, THE WATCH, THE SHIELD
        // ─────────────────────────────────────────────────────────────

        private static void CapLockWatchShield()
        {
            long lockEnd = CapMinutes(45);

            // Locked / LockSecondsLeft
            Check(!CaptureMath.Locked(0L, CapT0, 45f) && CaptureMath.LockSecondsLeft(0L, CapT0, 45f) == 0, "never captured (ticks 0): not locked");
            Check(!CaptureMath.Locked(CapT0, CapT0, 0f) && CaptureMath.LockSecondsLeft(CapT0, CapT0, 0f) == 0, "a lock of 0 minutes is no lock");
            Check(CaptureMath.Locked(CapT0, CapT0, 45f) && CaptureMath.LockSecondsLeft(CapT0, CapT0, 45f) == 2700, "just captured: locked, 45 minutes = 2700 s left");
            Check(CaptureMath.LockSecondsLeft(CapT0, CapT0 + CapMinutes(30), 45f) == 900, "30 minutes in: 900 s left");
            Check(CaptureMath.Locked(CapT0, CapT0 + lockEnd - 1L, 45f), "one tick before the end: still locked");
            Check(CaptureMath.LockSecondsLeft(CapT0, CapT0 + lockEnd - 1L, 45f) == 1, "...and a lock with any time left never reads 0 (rounded up)");
            Check(!CaptureMath.Locked(CapT0, CapT0 + lockEnd, 45f) && CaptureMath.LockSecondsLeft(CapT0, CapT0 + lockEnd, 45f) == 0, "exactly at the end: no longer locked");
            Check(!CaptureMath.Locked(CapT0, CapT0 + CapMinutes(500), 45f), "long after: not locked");
            Check(CaptureMath.LockSecondsLeft(CapT0, CapT0 + TimeSpan.TicksPerSecond / 2 + CapMinutes(44) + 59 * TimeSpan.TicksPerSecond, 45f) == 1, "half a second under a whole second left reads 1");
            Check(CaptureMath.LockSecondsLeft(CapT0 + CapMinutes(10), CapT0, 45f) == 2700, "a capture time in the future (a clock set back) is 'just now': the full lock, never more");
            Check(!CaptureMath.Locked(CapT0, CapT0, float.NaN) && !CaptureMath.Locked(CapT0, CapT0, -5f), "a lock that is not a number or is negative is no lock");
            Check(CaptureMath.LockSecondsLeft(CapT0, CapT0, 1440f) == 86400, "the longest lock a server may set: a day");
            Check(CaptureMath.LockSecondsLeft(CapT0, CapT0, float.PositiveInfinity) == 0, "an infinite lock is refused as no lock, not read as for ever");

            // HoldersAwake
            long seen = CapT0;
            Check(CaptureMath.HoldersAwake(0, 0L, CapT0, 0, 15f), "MinDefendersOnline 0: always awake, even with nobody ever seen");
            Check(CaptureMath.HoldersAwake(0, seen, CapT0 + CapMinutes(9999), 0, 0f), "...however long ago, with no grace");
            Check(CaptureMath.HoldersAwake(1, seen, CapT0, 1, 15f), "one online, one needed: awake");
            Check(CaptureMath.HoldersAwake(5, 0L, CapT0, 3, 0f), "more online than needed: awake, with no seen time and no grace");
            Check(!CaptureMath.HoldersAwake(0, 0L, CapT0, 1, 15f), "nobody online and nobody ever seen: away");
            Check(CaptureMath.HoldersAwake(0, seen, CapT0 + CapMinutes(10), 1, 15f), "nobody online, the last one seen 10 minutes ago, grace 15: still awake");
            Check(CaptureMath.HoldersAwake(0, seen, CapT0 + CapMinutes(15), 1, 15f), "the grace edge: seen exactly the grace ago still counts");
            Check(!CaptureMath.HoldersAwake(0, seen, CapT0 + CapMinutes(15) + 1L, 1, 15f), "one tick past the grace: away");
            Check(!CaptureMath.HoldersAwake(0, seen, CapT0, 1, 0f), "no grace: the moment the last holder is gone they are away");
            Check(!CaptureMath.HoldersAwake(0, seen, CapT0, 1, float.NaN), "a grace that is not a number is no grace");
            Check(!CaptureMath.HoldersAwake(1, seen, CapT0, 3, 15f), "one holder online where three are needed: away, although the seen time is fresh (the grace is for when nobody is left)");
            Check(!CaptureMath.HoldersAwake(2, seen, CapT0, 3, 15f) && CaptureMath.HoldersAwake(3, seen, CapT0, 3, 15f), "two of three: away; three of three: awake");

            // Abandoned
            long week = CapMinutes(7 * 24 * 60);
            Check(!CaptureMath.Abandoned(0L, CapT0 + week * 10, 7f), "no holder ever seen (0): never abandoned - unknown is not 'long ago'");
            Check(!CaptureMath.Abandoned(seen, CapT0 + week * 10, 0f), "AbandonDays 0: never abandoned, however long");
            Check(!CaptureMath.Abandoned(seen, CapT0 + week - 1L, 7f), "one tick under the limit: not yet");
            Check(CaptureMath.Abandoned(seen, CapT0 + week, 7f), "exactly the limit: abandoned");
            Check(CaptureMath.Abandoned(seen, CapT0 + week * 3, 7f), "well past it: abandoned");
            Check(!CaptureMath.Abandoned(seen, CapT0, 7f) && !CaptureMath.Abandoned(seen, CapT0 - 5L, 7f), "seen just now, or in the future: not abandoned");
            Check(!CaptureMath.Abandoned(seen, CapT0 + week * 99, float.NaN) && !CaptureMath.Abandoned(seen, CapT0 + week * 99, float.PositiveInfinity), "a limit that is not a number, or infinite, never abandons");

            // ShieldOf: the whole truth table of rule 4 against the rule written out the other way.
            int wrong = 0;
            string first = "";
            foreach (bool held in new[] { false, true })
                foreach (bool locked in new[] { false, true })
                    foreach (bool awake in new[] { false, true })
                        foreach (bool abandoned in new[] { false, true })
                        {
                            ShieldReason want = !held ? ShieldReason.None : locked ? ShieldReason.Locked : (!awake && !abandoned) ? ShieldReason.HoldersAway : ShieldReason.None;
                            ShieldReason got = CaptureMath.ShieldOf(held, locked, awake, abandoned);
                            if (got == want) continue;
                            wrong++;
                            if (first.Length == 0) first = $"held {held} locked {locked} awake {awake} abandoned {abandoned}: wanted {want}, got {got}";
                        }
            Check(wrong == 0, $"{wrong} of the 16 cases of ShieldOf break rule 4; the first: {first}");
            Check(CaptureMath.ShieldOf(true, false, false, false) == ShieldReason.HoldersAway, "held, the holders away, not abandoned: shielded");
            Check(CaptureMath.ShieldOf(true, false, false, true) == ShieldReason.None, "...abandoned: open to attack with nobody home");
            Check(CaptureMath.ShieldOf(true, true, true, false) == ShieldReason.Locked, "locked while the holders are awake: still shielded");
            Check(CaptureMath.ShieldOf(true, true, false, true) == ShieldReason.Locked, "locked beats abandoned: the lock has to run out first");
            Check(CaptureMath.ShieldOf(false, true, false, false) == ShieldReason.None, "a neutral outpost has no shield, locked or not");

            // The circle: flat, the edge is inside.
            Check(CaptureMath.InCircle(10f, 0f, 0f, 0f, 12f) && CaptureMath.InCircle(12f, 0f, 0f, 0f, 12f) && !CaptureMath.InCircle(12.01f, 0f, 0f, 0f, 12f), "inside, on the edge, just outside");
            Check(CaptureMath.InCircle(8.5f, 8.5f, 0f, 0f, 12.1f) && !CaptureMath.InCircle(8.6f, 8.6f, 0f, 0f, 12.1f), "measured along the diagonal, not by the box");
            Check(CaptureMath.InCircle(105f, -205f, 100f, -200f, 7.08f) && !CaptureMath.InCircle(105f, -205f, 100f, -200f, 7.0f), "round a point that is not the origin");
            Check(!CaptureMath.InCircle(float.NaN, 0f, 0f, 0f, 12f) && !CaptureMath.InCircle(0f, 0f, 0f, 0f, -1f) && CaptureMath.InCircle(0f, 0f, 0f, 0f, 0f), "NaN and a negative radius are never inside; a radius of 0 is the point itself");
        }

        // ─────────────────────────────────────────────────────────────
        // THE STEP
        // ─────────────────────────────────────────────────────────────

        private static void CapStepNeutral()
        {
            CaptureSettings s = CapSettings(100f);

            // RISE: one side alone, its own bar, filling in CaptureSeconds.
            CaptureProgress bar = CapBar(0f, CaptureSide.None);
            CaptureStepResult r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Rising && !r.Captured && r.Taker.IsNone && bar.Seconds == 10f && bar.Owner == CapA, "the first side in starts the bar and it rises: 10 of 100 s");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 20f, "and goes on rising");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 5f, s, (CapA, 3));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 25f, "more of its players do not speed it up: the rate is CaptureSeconds, however many stand there");
            Near(CaptureMath.Fraction(bar, s), 0.25f, "the bar reads as a fraction");
            Check(CaptureMath.Fraction(null, s) == 0f && CaptureMath.Fraction(CapBar(500f, CapA), s) == 1f && CaptureMath.Fraction(CapBar(-3f, CapA), s) == 0f, "a missing, over-full or negative bar still reads 0 to 1");

            // FULL CAPTURE: the side becomes the holder, the bar is emptied. At exactly full and past it.
            bar = CapBar(95f, CapA);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapA, 1));
            Check(r.Captured && r.Taker == CapA && r.Taker.Name == "Alpha" && r.Phase == CapturePhase.Rising, "past full: captured, by Alpha, named");
            Check(bar.Seconds == 0f && bar.Owner.IsNone, "...and the bar is empty again (it is never saved)");
            bar = CapBar(90f, CapA);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapA, 1));
            Check(r.Captured && r.Taker == CapA && bar.Seconds == 0f, "exactly full counts");
            bar = CapBar(99.9f, CapSolo);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 0.05f, s, (CapSolo, 1));
            Check(!r.Captured && r.Phase == CapturePhase.Rising && bar.Seconds > 99.9f, "just short of full: not yet");
            bar = CapBar(99f, CapSolo);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 2f, s, (CapSolo, 1));
            Check(r.Captured && r.Taker == CapSolo && !r.Taker.IsGuild && r.Taker.PlayerId == 30L, "a guildless player takes it alone, as a player side");

            // CONTESTED with two sides: nothing moves, whoever owns the bar.
            bar = CapBar(30f, CapA);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapA, 2), (CapB, 1));
            Check(r.Phase == CapturePhase.Contested && !r.Captured && bar.Seconds == 30f && bar.Owner == CapA, "two sides: contested, the bar stays where it was and with whom");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapB, 5), (CapC, 1));
            Check(r.Phase == CapturePhase.Contested && bar.Seconds == 30f && bar.Owner == CapA, "two sides neither of which owns the bar: still nothing moves (a bar is not drained by a fight)");
            // CONTESTED with three.
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapA, 1), (CapB, 1), (CapC, 1));
            Check(r.Phase == CapturePhase.Contested && bar.Seconds == 30f, "three sides: contested");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapA, 1), (CapB, 1), (CapSolo, 1));
            Check(r.Phase == CapturePhase.Contested && bar.Seconds == 30f, "three sides with a lone player among them: contested");
            // A fight that empties out: the survivor's bar goes on from where it was.
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 40f, "when the others are gone it rises again from where it was frozen");
            // A contested start: nobody gets a bar going while two stand there.
            bar = CapBar(0f, CaptureSide.None);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapA, 1), (CapB, 1));
            Check(r.Phase == CapturePhase.Contested && bar.Seconds == 0f && bar.Owner.IsNone, "two sides arriving together: no bar starts");

            // FALL at twice the rate while the owner is not there: nobody, or only somebody else.
            bar = CapBar(30f, CapA);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 5f, s);
            Check(r.Phase == CapturePhase.Falling && !r.Captured && bar.Seconds == 20f && bar.Owner == CapA, "nobody there: 5 s drains 10 s of bar, twice the rate");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 4f, s, (CapB, 1));
            Check(r.Phase == CapturePhase.Falling && bar.Seconds == 12f && bar.Owner == CapA, "only another side there: the bar drains all the same, and stays the first side's");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 100f, s);
            Check(r.Phase == CapturePhase.Falling && bar.Seconds == 0f && bar.Owner.IsNone, "drained past zero: empty, ownerless, never negative");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 5f, s);
            Check(r.Phase == CapturePhase.Idle && bar.Seconds == 0f, "an empty bar with nobody there: idle");

            // A SECOND SIDE STARTS ONLY FROM ZERO: it cannot finish the first side's bar.
            bar = CapBar(10f, CapA);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 2f, s, (CapB, 1));
            Check(r.Phase == CapturePhase.Falling && bar.Seconds == 6f && bar.Owner == CapA, "Beta alone while Alpha has 10 s: Alpha's bar falls, Beta does not take it over");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 5f, s, (CapB, 1));
            Check(bar.Seconds == 0f && bar.Owner.IsNone && r.Phase == CapturePhase.Falling && !r.Captured, "...until it is empty");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 5f, s, (CapB, 1));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 5f && bar.Owner == CapB, "and then Beta starts its own bar, from zero");

            // The owner back before it empties: it carries on.
            bar = CapBar(40f, CapA);
            CapStep(bar, CaptureSide.None, true, ShieldReason.None, 5f, s);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 5f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 35f && bar.Owner == CapA, "drained 10 s (to 30), then back for 5 s: rising again from 30 to 35");
        }

        private static void CapStepEdges()
        {
            // MinAttackers 2.
            CaptureSettings two = CapSettings(100f, minAttackers: 2);
            CaptureProgress bar = CapBar(0f, CaptureSide.None);
            CaptureStepResult r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, two, (CapA, 1));
            Check(r.Phase == CapturePhase.Idle && !r.Captured && bar.Seconds == 0f, "MinAttackers 2 with one present: nothing rises");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, two, (CapA, 2));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 10f && bar.Owner == CapA, "with two of the same side present it rises");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, two, (CapA, 1));
            Check(r.Phase == CapturePhase.Idle && bar.Seconds == 10f && bar.Owner == CapA, "one of them leaves: the bar holds where it is - it neither rises nor falls while its side is there");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, two, (CapA, 1), (CapB, 1));
            Check(r.Phase == CapturePhase.Contested && bar.Seconds == 10f, "two sides of one each: contested, not 'two attackers'");
            // Players of two guilds do not add up to a party.
            bar = CapBar(0f, CaptureSide.None);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, two, (CapA, 1), (CapB, 1));
            Check(r.Phase == CapturePhase.Contested && bar.Seconds == 0f, "one of Alpha and one of Beta are not two attackers");
            // MinAttackers 0 (a server cannot set it, a hand edit could) reads as 1.
            CaptureSettings zero = CapSettings(100f, minAttackers: 0);
            bar = CapBar(0f, CaptureSide.None);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, zero, (CapA, 1));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 10f, "a MinAttackers of 0 still needs somebody there");

            CaptureSettings s = CapSettings(100f);

            // OLD HOLDERS AS ONE MORE SIDE on neutral ground (rule 5): the standard fell, the holder is None, and the old holders are in the circle like anyone.
            CaptureSide oldHolders = CapH;
            bar = CapBar(0f, CaptureSide.None);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (oldHolders, 2), (CapA, 1));
            Check(r.Phase == CapturePhase.Contested && bar.Seconds == 0f, "old holders and an attacker both in the circle: contested, nobody progresses");
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (oldHolders, 2));
            Check(r.Phase == CapturePhase.Rising && bar.Owner == oldHolders && bar.Seconds == 10f, "the old holders alone start a bar like any side: they take it back only by holding the circle uncontested");
            bar = CapBar(95f, oldHolders);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (oldHolders, 1));
            Check(r.Captured && r.Taker == oldHolders, "...and a full bar makes them the holder again");
            bar = CapBar(50f, CapA);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (oldHolders, 1));
            Check(r.Phase == CapturePhase.Falling && bar.Seconds == 30f && bar.Owner == CapA, "the old holders alone while Alpha has a bar: Alpha's bar falls; they start only from zero too");

            // Bad input.
            bar = CapBar(10f, CapA);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapA, 0), (CapB, 0));
            Check(r.Phase == CapturePhase.Falling && bar.Seconds == 0f && bar.Owner.IsNone, "sides with a count of 0 are not here: the bar drains");
            bar = CapBar(10f, CapA);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapA, 1), (CaptureSide.None, 4));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 20f, "a 'none' side is nobody: it does not contest");
            bar = CapBar(10f, CapA);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, two, (CapA, 1), (CaptureSide.Guild(1, "Alpha renamed"), 1));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 20f, "the same side listed twice is one side, with both counts (two of them meet MinAttackers 2)");
            foreach (float dt in new[] { 0f, -5f, float.NaN, float.PositiveInfinity })
            {
                bar = CapBar(10f, CapA);
                r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, dt, s, (CapA, 1));
                Check(bar.Seconds == 10f && !r.Captured && r.Phase == CapturePhase.Rising, $"a step of {dt} s changes nothing but still says what is happening");
            }
            bar = CapBar(0f, CapB);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 5f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Rising && bar.Owner == CapA && bar.Seconds == 5f, "an owner with no seconds is nobody: the side standing there starts the bar");
            bar = CapBar(7f, CaptureSide.None);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 5f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Rising && bar.Owner == CapA && bar.Seconds == 5f, "seconds with no owner are nobody's: dropped, and the side there starts from zero");
            r = CapStep(null, CaptureSide.None, true, ShieldReason.None, 5f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Idle && !r.Captured, "no bar at all is a step that does nothing");
            bar = CapBar(0f, CaptureSide.None);
            r = CaptureMath.Step(bar, CaptureSide.None, true, ShieldReason.None, null, 5f, in s);
            Check(r.Phase == CapturePhase.Idle && bar.Seconds == 0f, "nobody listed at all (null): idle");
            CaptureSettings instant = CapSettings(0f);
            bar = CapBar(0f, CaptureSide.None);
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 1f, instant, (CapA, 1));
            Check(r.Captured, "a CaptureSeconds of 0 (out of range, never written by the server) captures on the first second rather than dividing by it");
        }

        private static void CapStepStandard()
        {
            CaptureSettings s = CapSettings(100f);

            // A standard stands: no progress exists, whatever is in the circle.
            CaptureProgress bar = CapBar(50f, CapA);
            CaptureStepResult r = CapStep(bar, CapH, true, ShieldReason.None, 10f, s, (CapA, 3));
            Check(r.Phase == CapturePhase.Idle && !r.Captured && bar.Seconds == 0f && bar.Owner.IsNone, "held, standard standing, an open attack in the circle: no progress, the bar emptied");
            bar = CapBar(50f, CapA);
            r = CapStep(bar, CapH, true, ShieldReason.Locked, 10f, s, (CapA, 3));
            Check(r.Phase == CapturePhase.Shielded && bar.Seconds == 0f && bar.Owner.IsNone, "locked: Shielded, bar emptied");
            r = CapStep(bar, CapH, true, ShieldReason.HoldersAway, 10f, s, (CapA, 3));
            Check(r.Phase == CapturePhase.Shielded && bar.Seconds == 0f, "holders away: Shielded");
            r = CapStep(bar, CapH, true, ShieldReason.None, 10f, s);
            Check(r.Phase == CapturePhase.Idle && !r.Captured, "nobody there and no shield: Idle");
            for (int i = 0; i < 30; i++) r = CapStep(bar, CapH, true, ShieldReason.None, 10f, s, (CapA, 5));
            Check(!r.Captured && bar.Seconds == 0f, "five minutes of an enemy in the circle never moves a bar while the standard stands");
            r = CapStep(bar, CapH, true, ShieldReason.None, 10f, s, (CapH, 1), (CapA, 1));
            Check(r.Phase == CapturePhase.Idle && bar.Seconds == 0f, "holders and attackers fighting round a standing standard: no bar");
            r = CapStep(bar, CapSolo, true, ShieldReason.None, 10f, s, (CapSolo, 1));
            Check(r.Phase == CapturePhase.Idle && bar.Seconds == 0f, "a lone player holder alone in its own circle: nothing to take");

            // Standard broken: holder None, the same call is the neutral rule.
            r = CapStep(bar, CaptureSide.None, true, ShieldReason.None, 10f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 10f, "the standard breaks (holder cleared): the very same circle now rises");
        }

        private static void CapStepNoKit()
        {
            CaptureSettings s = CapSettings(100f);

            // A held outpost, no standard to break (rule 6).
            CaptureProgress bar = CapBar(0f, CaptureSide.None);
            CaptureStepResult r = CapStep(bar, CapH, false, ShieldReason.None, 10f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 10f && bar.Owner == CapA, "no kit, not shielded: an attacker alone starts a bar on the held outpost");

            // START REFUSED while shielded - both reasons.
            foreach (ShieldReason why in new[] { ShieldReason.Locked, ShieldReason.HoldersAway })
            {
                bar = CapBar(0f, CaptureSide.None);
                r = CapStep(bar, CapH, false, why, 10f, s, (CapA, 2));
                Check(r.Phase == CapturePhase.Shielded && bar.Seconds == 0f && bar.Owner.IsNone && !r.Captured, $"no kit, shielded ({why}): a start is refused and the phase says why");
            }

            // A RUNNING ATTACK is not stopped when the shield comes on: logging off does not save an outpost under attack.
            bar = CapBar(40f, CapA);
            r = CapStep(bar, CapH, false, ShieldReason.HoldersAway, 10f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 50f && bar.Owner == CapA, "the holders log off mid-attack: the bar goes on rising");
            r = CapStep(bar, CapH, false, ShieldReason.Locked, 10f, s, (CapA, 1));
            Check(r.Phase == CapturePhase.Rising && bar.Seconds == 60f, "...and a lock does not stop it either (it cannot begin under a lock, but a bar already running runs to its end)");
            bar = CapBar(95f, CapA);
            r = CapStep(bar, CapH, false, ShieldReason.HoldersAway, 10f, s, (CapA, 1));
            Check(r.Captured && r.Taker == CapA && bar.Seconds == 0f, "...to the end: captured while the holders are away");
            bar = CapBar(40f, CapA);
            r = CapStep(bar, CapH, false, ShieldReason.HoldersAway, 10f, s);
            Check(r.Phase == CapturePhase.Falling && bar.Seconds == 20f, "the attackers leave while shielded: the bar drains as ever");

            // A DEFENDER PRESENT FREEZES it, with or without a bar.
            bar = CapBar(40f, CapA);
            r = CapStep(bar, CapH, false, ShieldReason.None, 10f, s, (CapA, 2), (CapH, 1));
            Check(r.Phase == CapturePhase.Contested && bar.Seconds == 40f && bar.Owner == CapA, "a defender in the circle with the attackers: frozen");
            bar = CapBar(0f, CaptureSide.None);
            r = CapStep(bar, CapH, false, ShieldReason.None, 10f, s, (CapA, 2), (CapH, 1));
            Check(r.Phase == CapturePhase.Contested && bar.Seconds == 0f && bar.Owner.IsNone, "...and no bar can start while a defender stands there");
            // The defenders alone: an attacker's bar drains, and the holders never own a bar.
            bar = CapBar(40f, CapA);
            r = CapStep(bar, CapH, false, ShieldReason.None, 10f, s, (CapH, 2));
            Check(r.Phase == CapturePhase.Falling && bar.Seconds == 20f && bar.Owner == CapA, "defenders alone: the attackers' bar falls");
            bar = CapBar(0f, CaptureSide.None);
            r = CapStep(bar, CapH, false, ShieldReason.None, 10f, s, (CapH, 2));
            Check(r.Phase == CapturePhase.Idle && bar.Seconds == 0f && bar.Owner.IsNone && !r.Captured, "the holders alone in their own circle: nothing, and they never start a bar against themselves");
            // Defenders are the holder side by id: a renamed guild is still the defender.
            bar = CapBar(0f, CaptureSide.None);
            r = CapStep(bar, CaptureSide.Guild(9, "Holders (renamed)"), false, ShieldReason.None, 10f, s, (CapH, 1), (CapA, 1));
            Check(r.Phase == CapturePhase.Contested, "the holder is found by its id, not its name");
            // A second attacker contests the first.
            bar = CapBar(40f, CapA);
            r = CapStep(bar, CapH, false, ShieldReason.None, 10f, s, (CapA, 1), (CapB, 1));
            Check(r.Phase == CapturePhase.Contested && bar.Seconds == 40f, "two attacking sides: frozen, as on neutral ground");
            // A lone player holder, and a guild with the same number, are different sides.
            bar = CapBar(0f, CaptureSide.None);
            r = CapStep(bar, CaptureSide.Player(9L, "Nine"), false, ShieldReason.None, 10f, s, (CapH, 1));
            Check(r.Phase == CapturePhase.Rising && bar.Owner == CapH, "guild 9 is not player 9: against a player holder it is an attacker");
        }

        private static void CapView()
        {
            CaptureView.Reset();
            Check(CaptureView.LocalPlayerId == 0L && CaptureView.LocalSide.IsNone && CaptureView.Status == null && CaptureView.StatusAt == 0f, "reset: nothing is known");
            Check(!CaptureView.Shielded(5), "nothing known: not shielded");

            CaptureView.LocalPlayerId = 77L;
            CaptureView.LocalSide = CapA;
            CaptureView.Status = new CaptureStatus { TerritoryId = 5, Phase = CapturePhase.Shielded, Shield = ShieldReason.Locked, LockSecondsLeft = 90 };
            CaptureView.StatusAt = 12.5f;
            Check(CaptureView.Shielded(5), "the outpost the player stands in, shielded");
            Check(!CaptureView.Shielded(6), "another outpost is not the one in the status");
            CaptureView.Status.Phase = CapturePhase.Rising;
            Check(!CaptureView.Shielded(5), "an outpost that is being taken is not shielded");
            CaptureView.Status.Phase = CapturePhase.Idle;
            Check(!CaptureView.Shielded(5), "nor one that is idle");

            CaptureView.Reset();
            Check(CaptureView.LocalPlayerId == 0L && CaptureView.LocalSide.IsNone && CaptureView.Status == null && CaptureView.StatusAt == 0f && !CaptureView.Shielded(5), "reset clears all of it");
        }

        // ─────────────────────────────────────────────────────────────
        // THE RECORD
        // ─────────────────────────────────────────────────────────────

        private static void CapRecordHelpers()
        {
            Check((int)TerritoryFlags.Capturable == 1 << 16, "Capturable is bit 16 (bits 0 to 15 were taken)");
            Check((Territory.KnownFlags & TerritoryFlags.Capturable) != 0, "it is a known flag, so sanitising does not strip it as an unknown bit");
            Check((Territory.DefaultFlags & TerritoryFlags.Capturable) == 0 && (Territory.DraftFlags & TerritoryFlags.Capturable) == 0, "it is in no default set: no territory gains it by upgrading, none starts with it");
            Check(!new Territory().IsCapturable && !new Territory().IsHeld && new Territory().Holder.IsNone && new Territory().HolderName == "", "a bare territory is no outpost, held by nobody");
            Check(Inheritance.RuleLabel(TerritoryFlags.Capturable) == "Capturable outpost", "its label");
            Check(Territory.RecordVersion == 4 && Protocol.Version == 4, "record 4, protocol 4");

            var t = new Territory { Id = 1, X = 100f, Z = -50f, HalfX = 20f, HalfZ = 20f };
            Check(!t.HasStandard, "no placed point by default");
            t.GetStandardPoint(out float px, out float pz);
            Check(px == 100f && pz == -50f, "the capture point is the middle of the first part until one is placed");
            t.HasStandard = true;
            t.StandardX = 110f;
            t.StandardZ = -45f;
            t.GetStandardPoint(out px, out pz);
            Check(px == 110f && pz == -45f, "a placed point is the point");

            // The holder, a guild or a player, set and read.
            t.SetHolder(CaptureSide.Guild(12, "Ravens"));
            Check(t.IsHeld && t.HolderGuildId == 12 && t.HolderGuildName == "Ravens" && t.HolderPlayerId == 0L && t.HolderPlayerName == "" && t.HolderName == "Ravens" && t.Holder == CaptureSide.Guild(12, "x"), "a guild holder");
            t.SetHolder(CaptureSide.Player(555L, "Hild"));
            Check(t.IsHeld && t.HolderGuildId == 0 && t.HolderGuildName == "" && t.HolderPlayerId == 555L && t.HolderPlayerName == "Hild" && t.HolderName == "Hild" && t.Holder == CaptureSide.Player(555L, "y"), "a player holder replaces it: only one is ever set");
            Check(!t.Holder.IsGuild && t.Holder.Name == "Hild", "...and reads back as a player side with its name");
            t.SetHolder(CaptureSide.None);
            Check(!t.IsHeld && t.HolderGuildId == 0 && t.HolderGuildName == "" && t.HolderPlayerId == 0L && t.HolderPlayerName == "" && t.HolderName == "" && t.Holder.IsNone, "None clears all four fields");
            t.HolderGuildId = 3;
            t.HolderPlayerId = 4L;
            t.HolderGuildName = "G";
            t.HolderPlayerName = "P";
            Check(t.Holder.IsGuild && t.Holder.GuildId == 3 && t.HolderName == "G", "a record that carries both reads as the guild");
            t.HolderGuildName = "";
            Check(t.HolderName == "P", "the holder's name is the guild's, else the player's");

            // ClearCaptureState forgets what the server owns and keeps the point.
            Territory full = CapFull();
            full.ClearCaptureState();
            Check(!full.IsHeld && full.CapturedUtcTicks == 0L && full.HolderSeenUtcTicks == 0L && !full.Founded && full.NeutralUtcTicks == 0L, "ClearCaptureState: holder, times, founded, neutral-since gone");
            Check(full.HasStandard && full.StandardX == 1230.5f && full.StandardZ == -990.25f && full.IsCapturable, "...the admin's point and the rule stay");

            // StandardInside: the middle always, a placed point only on the ground.
            Territory g = CapPost(2, 0f, 0f, 20f);
            Check(g.StandardInside(), "the middle is on the ground");
            g.HasStandard = true;
            g.StandardX = 10f;
            g.StandardZ = 10f;
            Check(g.StandardInside(), "a placed point inside the circle");
            g.StandardX = 15f;
            g.StandardZ = 15f;
            Check(!g.StandardInside(), "a placed point outside the circle (the corner of its box)");
            g.ExtraParts.Add(new TerritoryShape(TerritoryShapeKind.Circle, 15f, 15f, 5f, 5f, 0f));
            Check(g.StandardInside(), "...inside an added part: on the ground, which is all the parts");

            // Clone keeps every capture field, and none of it shared.
            Territory c = CapFull();
            Territory copy = c.Clone();
            SameTerritory(c, copy, "clone");
            copy.SetHolder(CapB);
            copy.HasStandard = false;
            Check(c.HolderGuildId == 4242 && c.HasStandard, "a clone is its own record");

            // CopySettingsFrom: the point yes, the server's state never.
            Territory target = CapFull();
            target.HolderGuildId = 4242;
            Territory panel = CapFull();
            panel.HasStandard = true;
            panel.StandardX = 1235f;
            panel.StandardZ = -985f;
            panel.SetHolder(CaptureSide.Player(99L, "Mallory"));
            panel.CapturedUtcTicks = 1L;
            panel.HolderSeenUtcTicks = 2L;
            panel.Founded = false;
            panel.NeutralUtcTicks = 3L;
            target.CopySettingsFrom(panel);
            Check(target.HasStandard && target.StandardX == 1235f && target.StandardZ == -985f, "CopySettingsFrom takes the capture point");
            Check(target.HolderGuildId == 4242 && target.HolderGuildName == "Wolves of Ymir" && target.HolderPlayerId == 0L, "...never the holder");
            Check(target.CapturedUtcTicks == CapT0 + 123L && target.HolderSeenUtcTicks == CapT0 + 456L && target.Founded && target.NeutralUtcTicks == CapT0 + 789L, "...never when it was taken, when its holders were seen, founded or neutral-since");
            panel.HasStandard = false;
            target.CopySettingsFrom(panel);
            Check(!target.HasStandard, "a panel that puts the point back to the middle does");
        }

        private static void CapRecordWire()
        {
            // Every capture field survives the wire, in a record, in a snapshot and in a request.
            Territory t = CapFull();
            var pkg = new ZPackage();
            t.Write(pkg);
            Territory back = Territory.Read(pkg.Transmit());
            SameTerritory(t, back, "record");
            Check(back.HasStandard && back.StandardX == 1230.5f && back.StandardZ == -990.25f, "the capture point");
            Check(back.HolderGuildId == 4242 && back.HolderGuildName == "Wolves of Ymir" && back.HolderPlayerId == 0L && back.HolderPlayerName == "", "the holding guild");
            Check(back.CapturedUtcTicks == CapT0 + 123L && back.HolderSeenUtcTicks == CapT0 + 456L && back.NeutralUtcTicks == CapT0 + 789L && back.Founded, "the times and founded");

            // A player holder and a record that carries both: the wire keeps what it is given.
            Territory solo = CapFull();
            solo.SetHolder(CaptureSide.Player(-8888888888888L, "Einzelgänger"));
            var pkg2 = new ZPackage();
            solo.Write(pkg2);
            Territory soloBack = Territory.Read(pkg2.Transmit());
            Check(soloBack.HolderPlayerId == -8888888888888L && soloBack.HolderPlayerName == "Einzelgänger" && soloBack.HolderGuildId == 0, "a guildless player holder, 64-bit id and all");
            Territory both = CapFull();
            both.HolderPlayerId = 5L;
            both.HolderPlayerName = "P";
            var pkg3 = new ZPackage();
            both.Write(pkg3);
            Territory bothBack = Territory.Read(pkg3.Transmit());
            Check(bothBack.HolderPlayerId == 5L && bothBack.HolderPlayerName == "P" && bothBack.HolderGuildId == 4242, "every field travels as set: it is Sanitize's job to refuse a guild AND a player");

            Protocol.Snapshot snap = Protocol.ReadSnapshot(Protocol.WriteSnapshot(5L, 2, false, false, new[] { Sample(), t }, null, PvPRule.ForcedOn).Transmit());
            Check(snap.Territories.Count == 2 && snap.WorldPvP == PvPRule.ForcedOn, "a snapshot with an outpost in it, and the world's rule after it");
            SameTerritory(t, snap.Territories[1], "snapshot record");
            Check(!snap.Territories[0].HasStandard && snap.Territories[0].HolderGuildId == 0 && !snap.Territories[0].Founded, "...and the territory beside it has no capture fields");
            Protocol.Request req = Protocol.ReadRequest(Protocol.WriteRequest(3, RequestOp.Update, t, t.Id).Transmit());
            SameTerritory(t, req.Record, "request record");

            // A VERSION 3 READER stops early: it reads the fields it knows, leaves the new ones, and is exactly past the record. Written out the way
            // 0.6.0's Territory.Read read them, so what is under test is this build's writer, not a copy of it.
            var outer = new ZPackage();
            t.Write(outer);
            outer.Write(777);
            ZPackage wire = outer.Transmit();
            ZPackage inner = wire.ReadPackage();
            int version = inner.ReadInt();
            Check(version == 4, "the record says version 4");
            Check(inner.ReadInt() == t.Id && inner.ReadString() == t.Name && (TerritoryShapeKind)inner.ReadInt() == t.Kind, "a version 3 reader: id, name, shape");
            Check(inner.ReadSingle() == t.X && inner.ReadSingle() == t.Y && inner.ReadSingle() == t.Z && inner.ReadSingle() == t.HalfX && inner.ReadSingle() == t.HalfZ && inner.ReadSingle() == t.Yaw, "...geometry");
            Check(inner.ReadInt() == Territory.PackColor(t.Color) && inner.ReadLong() == t.OwnerId && inner.ReadString() == t.OwnerName, "...colour and owner");
            int members = inner.ReadInt();
            for (int i = 0; i < members; i++) { inner.ReadLong(); inner.ReadString(); }
            Check(members == 2 && (TerritoryFlags)inner.ReadInt() == t.Flags && (PvPRule)inner.ReadInt() == t.PvP && inner.ReadInt() == t.Priority, "...members, flags (the Capturable bit rides in them), PvP, priority");
            Check(inner.ReadSingle() == t.HealthRegen && inner.ReadSingle() == t.StaminaRegen && inner.ReadSingle() == t.EitrRegen && inner.ReadSingle() == t.CarryBonus && inner.ReadSingle() == t.ArmorBonus, "...sanctuary values");
            Check(inner.ReadString() == t.EnterMessage && inner.ReadString() == t.LeaveMessage && inner.ReadString() == t.CreatedBy && inner.ReadLong() == t.CreatedTicks && inner.ReadInt() == t.Revision, "...messages and history");
            int extra = inner.ReadInt();
            for (int i = 0; i < extra; i++) { inner.ReadInt(); for (int k = 0; k < 5; k++) inner.ReadSingle(); }
            Check(extra == 0 && inner.ReadInt() == t.ParentId && (TerritoryFlags)inner.ReadInt() == t.FollowFlags && (TerritoryFollow)inner.ReadInt() == t.Follow, "...parts and the parent: every field it knows, in the order it knows them");
            Check(wire.ReadInt() == 777, "and the outer package is already past the record: what follows it reads as what it is");

            // A VERSION 3 RECORD read by this build: the new fields at their defaults, everything else as written.
            Territory old = Sample();
            old.ParentId = 7;
            old.FollowFlags = TerritoryFlags.Announce;
            old.Follow = TerritoryFollow.Color;
            ZPackage v3 = CapV3Record(old);
            var stream = new ZPackage();
            stream.Write(v3);
            stream.Write(31337);
            ZPackage received = stream.Transmit();
            Territory read = Territory.Read(received);
            SameTerritory(old, read, "version 3 record");
            Check(!read.HasStandard && read.StandardX == 0f && read.StandardZ == 0f && !read.IsHeld && read.HolderGuildName == "" && read.HolderPlayerName == "" &&
                  read.CapturedUtcTicks == 0L && read.HolderSeenUtcTicks == 0L && !read.Founded && read.NeutralUtcTicks == 0L, "a version 3 record reads with every capture field at its default");
            Check(received.ReadInt() == 31337, "...and lands exactly on what follows it");
            Check(!read.IsCapturable, "...and is no outpost");

            // A record from the FUTURE keeps working: version 5 with a field this build has not heard of (the existing forward test does the same for 3).
            var fut = new ZPackage();
            t.Write(fut);
            byte[] body = fut.Transmit().ReadPackage().GetArray();
            BitConverter.GetBytes(5).CopyTo(body, 0);
            var ms = new System.IO.MemoryStream();
            ms.Write(body, 0, body.Length);
            new System.IO.BinaryWriter(ms).Write(424242);
            var futureOuter = new ZPackage();
            futureOuter.Write(new ZPackage(ms.ToArray()));
            futureOuter.Write(9);
            ZPackage futureWire = futureOuter.Transmit();
            Territory fr = Territory.Read(futureWire);
            SameTerritory(t, fr, "version 5 record");
            Check(futureWire.ReadInt() == 9, "a version 5 record: every capture field read, the unknown tail skipped by its length");
        }

        /// <summary>A territory as 0.6.0 wrote it on the wire: record version 3, no capture fields.</summary>
        private static ZPackage CapV3Record(Territory t)
        {
            var r = new ZPackage();
            r.Write(3);
            r.Write(t.Id);
            r.Write(t.Name ?? "");
            r.Write((int)t.Kind);
            r.Write(t.X);
            r.Write(t.Y);
            r.Write(t.Z);
            r.Write(t.HalfX);
            r.Write(t.HalfZ);
            r.Write(t.Yaw);
            r.Write(Territory.PackColor(t.Color));
            r.Write(t.OwnerId);
            r.Write(t.OwnerName ?? "");
            r.Write(t.Members.Count);
            foreach (TerritoryMember m in t.Members) { r.Write(m.Id); r.Write(m.Name ?? ""); }
            r.Write((int)t.Flags);
            r.Write((int)t.PvP);
            r.Write(t.Priority);
            r.Write(t.HealthRegen);
            r.Write(t.StaminaRegen);
            r.Write(t.EitrRegen);
            r.Write(t.CarryBonus);
            r.Write(t.ArmorBonus);
            r.Write(t.EnterMessage ?? "");
            r.Write(t.LeaveMessage ?? "");
            r.Write(t.CreatedBy ?? "");
            r.Write(t.CreatedTicks);
            r.Write(t.Revision);
            r.Write(t.ExtraParts.Count);
            foreach (TerritoryShape p in t.ExtraParts) { r.Write((int)p.Kind); r.Write(p.CenterX); r.Write(p.CenterZ); r.Write(p.HalfX); r.Write(p.HalfZ); r.Write(p.Yaw); }
            r.Write(t.ParentId);
            r.Write((int)t.FollowFlags);
            r.Write((int)t.Follow);
            return r;
        }

        // ─────────────────────────────────────────────────────────────
        // RULE 9
        // ─────────────────────────────────────────────────────────────

        private static void CapRule9Flags()
        {
            TerritoryFlags cap = TerritoryFlags.Capturable, sp = TerritoryFlags.StructureProtect, vis = TerritoryFlags.BarrierKeepsOutVisitors;
            TerritoryFlags nms = TerritoryFlags.NoMonsterSpawns, rune = TerritoryFlags.RunicBarrier, bp = TerritoryFlags.BuildProtect;

            Check(TerritoryFlags.Capturable != 0 && (Territory.OutpostForbidden == (sp | vis | TerritoryFlags.Duel)), "the three rules an outpost can never have (0.7.1: duel ground is the third)");
            Check(Territory.CleanFlags(cap | sp | vis | nms | rune | bp) == (cap | nms | rune | bp), "CleanFlags: Capturable clears StructureProtect and the visitors option, and nothing else - the barrier itself stays");
            Check(Territory.CleanFlags(cap) == cap && Territory.CleanFlags(cap | bp) == (cap | bp), "an outpost with neither rule is left as it is");
            Check(Territory.CleanFlags(sp | vis | nms | rune) == (sp | nms | rune | vis), "without Capturable the two rules stand as they always did");
            Check(Territory.CleanFlags(cap | vis) == cap && Territory.CleanFlags(cap | sp) == cap, "each on its own is cleared too");

            // The rule as 0.6.0 had it, written out again here: what a territory that is no outpost must still come to.
            TerritoryFlags OldRule(TerritoryFlags x)
            {
                x &= Territory.KnownFlags;
                if ((x & nms) == 0) x &= ~rune;
                if ((x & rune) == 0) x &= ~vis;
                if ((x & TerritoryFlags.ShowOnMap) == 0) x &= ~TerritoryFlags.MapNameOnly;
                return x;
            }

            // Every combination of the 17 bits this build knows, through the rule itself: one check, the first failure named.
            int bad = 0;
            string first = "";
            for (int bits = 0; bits < 1 << 17; bits++)
            {
                var f = (TerritoryFlags)bits;
                TerritoryFlags c = Territory.CleanFlags(f);
                string why = null;
                if (Territory.CleanFlags(c) != c) why = "was not stable";
                else if ((c & cap) != (f & cap)) why = "changed Capturable itself";
                else if ((c & cap) != 0 && (c & (sp | vis)) != 0) why = "left a forbidden rule on an outpost";
                else if ((c & cap) != 0 && (c & ~(sp | vis)) != (Territory.CleanFlags(f & ~cap) & ~(sp | vis) | cap)) why = "touched a rule that is not forbidden on an outpost";
                else if ((c & cap) == 0 && c != OldRule(f)) why = "changed a territory that is no outpost from what 0.6.0 made of it";
                if (why == null) continue;
                bad++;
                if (first.Length == 0) first = $"{f} {why}";
            }
            Check(bad == 0, $"{bad} of the {1 << 17} flag combinations break rule 9 or an older rule; the first: {first}");

            // Sanitize, the door every record goes through.
            Territory t = CapLand(1, "Post", 0f, 0f, 20f, cap | sp | vis | nms | rune | bp);
            t.PvP = PvPRule.Unchanged;
            Check(t.Sanitize(600f), "an outpost with the forbidden rules sanitises");
            Check(t.Flags == (cap | nms | rune | bp), "the two rules are gone, the others stay");
            Check(t.PvP == PvPRule.ForcedOn, "PvP: Unchanged becomes Forced on");
            foreach (PvPRule asked in new[] { PvPRule.ForcedOff, PvPRule.ForcedOn, (PvPRule)42 })
            {
                Territory p = CapLand(2, "Post", 0f, 0f, 20f, cap);
                p.PvP = asked;
                Check(p.Sanitize(600f) && p.PvP == PvPRule.ForcedOn, $"an outpost asked for PvP {asked} is a war zone");
            }
            Territory plain = CapLand(3, "Plain", 0f, 0f, 20f, sp | vis | nms | rune);
            plain.PvP = PvPRule.ForcedOff;
            Check(plain.Sanitize(600f) && plain.Flags == (sp | vis | nms | rune) && plain.PvP == PvPRule.ForcedOff, "a territory that is no outpost keeps both rules and its PvP");

            // A sub-territory outpost: PvP is never followed, and neither Capturable nor the two rules are marked as followed.
            Territory sub = CapLand(4, "Camp", 0f, 0f, 5f, cap);
            sub.ParentId = 1;
            sub.FollowFlags = Territory.KnownFlags;
            sub.Follow = TerritoryFollow.All;
            sub.PvP = PvPRule.ForcedOff;
            Check(sub.Sanitize(600f), "a sub-territory outpost that follows everything sanitises");
            Check((sub.FollowFlags & (cap | sp | vis)) == 0 && sub.FollowFlags == (Territory.KnownFlags & ~(cap | sp | vis | TerritoryFlags.Duel)), "its follow marks lose Capturable, StructureProtect, the visitors option and Duel, and keep the rest");
            Check((sub.Follow & TerritoryFollow.PvP) == 0 && sub.Follow == (TerritoryFollow.All & ~TerritoryFollow.PvP), "...PvP leaves its follow groups, the rest stay");
            Check(sub.PvP == PvPRule.ForcedOn, "...and its own PvP is Forced on");
            Check((sub.Flags & (sp | vis)) == 0, "...with neither rule in its own flags");

            // The same record with the rule off: nothing is taken from the marks.
            Territory notOutpost = CapLand(5, "Camp", 0f, 0f, 5f);
            notOutpost.ParentId = 1;
            notOutpost.FollowFlags = Territory.KnownFlags;
            notOutpost.Follow = TerritoryFollow.All;
            Check(notOutpost.Sanitize(600f) && notOutpost.FollowFlags == Territory.KnownFlags && notOutpost.Follow == TerritoryFollow.All, "a sub-territory that is no outpost keeps every mark: following everything is still allowed");

            // Capturable on a sub whose stored record also followed the rule: it is the outpost's own and stays on.
            Territory both = CapLand(6, "Camp", 0f, 0f, 5f, cap);
            both.ParentId = 1;
            both.FollowFlags = cap;
            Check(both.Sanitize(600f) && both.IsCapturable && (both.FollowFlags & cap) == 0, "a record that says Capturable and follows it is an outpost, and does not follow it");
        }

        private static void CapRule9Resolve()
        {
            TerritoryFlags cap = TerritoryFlags.Capturable, sp = TerritoryFlags.StructureProtect, vis = TerritoryFlags.BarrierKeepsOutVisitors;

            // A parent with every rule an outpost cannot have, a town inside it that is an outpost of its own and follows everything it may.
            Territory parent = CapLand(1, "Realm", 0f, 0f, 500f, TerritoryFlags.BuildProtect | sp | TerritoryFlags.NoMonsterSpawns | TerritoryFlags.RunicBarrier | vis | TerritoryFlags.ShowOnMap);
            parent.PvP = PvPRule.ForcedOff;
            Territory post = CapLand(2, "Post", 10f, 10f, 20f, cap);
            post.ParentId = 1;
            post.FollowFlags = Territory.KnownFlags & ~cap;   // the panel's "follow all", less the outpost's own rule
            post.Follow = TerritoryFollow.All;
            post.PvP = PvPRule.Unchanged;

            List<Territory> resolved = Inheritance.Resolve(new List<Territory> { parent, post });
            Territory e = resolved[1];
            Check(e.IsCapturable, "the outpost is still an outpost after resolving");
            Check((e.Flags & sp) == 0 && (e.Flags & vis) == 0, "the parent's StructureProtect and visitors option are NOT handed to it through the follow marks");
            Check((e.Flags & TerritoryFlags.BuildProtect) != 0 && (e.Flags & TerritoryFlags.NoMonsterSpawns) != 0 && (e.Flags & TerritoryFlags.RunicBarrier) != 0, "...but the rules it may have are followed as ever");
            Check(e.PvP == PvPRule.ForcedOn, "its PvP is Forced on although it follows the group and the parent says Forced off");
            Check((resolved[0].Flags & sp) != 0 && resolved[0].PvP == PvPRule.ForcedOff, "the parent is untouched");

            // The same through a hand-written record that follows the two rules and the PvP group: resolving is the last word.
            Territory raw = CapLand(3, "Raw", 10f, 10f, 20f, cap | sp | vis);
            raw.ParentId = 1;
            raw.FollowFlags = sp | vis | TerritoryFlags.BuildProtect;
            raw.Follow = TerritoryFollow.PvP;
            raw.PvP = PvPRule.ForcedOff;
            Territory er = Inheritance.Resolve(new List<Territory> { parent, raw })[1];
            Check(er.IsCapturable && (er.Flags & (sp | vis)) == 0 && er.PvP == PvPRule.ForcedOn, "an unsanitised outpost that follows both rules and the PvP group still resolves to the rules of an outpost");

            // A top-level raw record too.
            Territory top = CapLand(4, "Top", 0f, 0f, 5f, cap | sp);
            top.PvP = PvPRule.ForcedOff;
            Territory et = Inheritance.Resolve(new List<Territory> { top })[0];
            Check(et.IsCapturable && (et.Flags & sp) == 0 && et.PvP == PvPRule.ForcedOn, "...and an unsanitised top-level one");

            // Capturable is never followed: a hand-written parent that IS an outpost does not make its followers outposts.
            Territory outpostParent = CapLand(5, "Outpost parent", 0f, 0f, 500f, cap | TerritoryFlags.BuildProtect);
            Territory child = CapLand(6, "Child", 0f, 0f, 5f);
            child.ParentId = 5;
            child.FollowFlags = Territory.KnownFlags;
            child.Follow = TerritoryFollow.All;
            Territory ec = Inheritance.Resolve(new List<Territory> { outpostParent, child })[1];
            Check(!ec.IsCapturable && (ec.Flags & TerritoryFlags.BuildProtect) != 0, "a follower of an outpost follows its other rules and never becomes one");
            Check(ec.Holder.IsNone && !ec.HasStandard, "...and has none of its holder or its capture point");

            // An outpost's capture fields are its own: a parent's are not copied into a follower.
            Territory heldParent = CapFull();
            heldParent.Id = 7;
            heldParent.Flags = TerritoryFlags.BuildProtect;   // not an outpost, but with capture fields a hand edit left behind
            Territory kid = CapLand(8, "Kid", 1234f, -987f, 5f);
            kid.ParentId = 7;
            kid.FollowFlags = Territory.KnownFlags;
            kid.Follow = TerritoryFollow.All;
            Territory ek = Inheritance.Resolve(new List<Territory> { heldParent, kid })[1];
            Check(!ek.HasStandard && !ek.IsHeld && ek.CapturedUtcTicks == 0L && !ek.Founded && ek.NeutralUtcTicks == 0L && ek.HolderSeenUtcTicks == 0L, "no capture field is ever taken from a parent");

            // Canonicalize and the release of children carry capture fields through untouched.
            Territory stored = CapFull();
            stored.ParentId = 1;
            stored.FollowFlags = Territory.KnownFlags & ~(cap | sp | vis);
            stored.Follow = TerritoryFollow.All & ~TerritoryFollow.PvP;
            stored.PvP = PvPRule.ForcedOn;
            Territory before = stored.Clone();
            Inheritance.Canonicalize(stored);
            Check(stored.IsCapturable && stored.HasStandard && stored.HolderGuildId == 4242 && stored.HolderGuildName == "Wolves of Ymir" && stored.CapturedUtcTicks == before.CapturedUtcTicks &&
                  stored.HolderSeenUtcTicks == before.HolderSeenUtcTicks && stored.Founded && stored.NeutralUtcTicks == before.NeutralUtcTicks && stored.StandardX == before.StandardX && stored.PvP == PvPRule.ForcedOn,
                "Canonicalize leaves the capture fields, the rule and its PvP alone");

            Territory gone = CapLand(10, "Region", 0f, 0f, 900f, TerritoryFlags.BuildProtect);
            Territory held = CapFull();
            held.Id = 11;
            held.ParentId = 10;
            held.FollowFlags = Territory.KnownFlags & ~(cap | sp | vis);
            held.Follow = TerritoryFollow.All & ~TerritoryFollow.PvP;
            held.X = 1234.5f;
            held.Z = -987.25f;
            var all = new List<Territory> { gone, held };
            List<Territory> freed = Inheritance.ReleaseChildren(all, Inheritance.Resolve(all), 10, 0);
            Check(freed.Count == 1 && freed[0].Id == 11 && freed[0].ParentId == 0 && freed[0].IsCapturable, "deleting its parent releases an outpost, still an outpost");
            Territory f = freed[0];
            Check(f.HasStandard && f.StandardX == 1230.5f && f.StandardZ == -990.25f && f.HolderGuildId == 4242 && f.CapturedUtcTicks == held.CapturedUtcTicks && f.HolderSeenUtcTicks == held.HolderSeenUtcTicks &&
                  f.Founded && f.NeutralUtcTicks == held.NeutralUtcTicks, "...with its point, holder, times and founded exactly as they were");
            Check((f.Flags & (sp | vis)) == 0 && f.PvP == PvPRule.ForcedOn, "...and none of the parent's rules baked in that an outpost cannot have");
        }

        // ─────────────────────────────────────────────────────────────
        // SANITIZE
        // ─────────────────────────────────────────────────────────────

        private static void CapSanitize()
        {
            // A sound outpost is kept as it stands.
            Territory ok = CapFull();
            Territory before = ok.Clone();
            Check(ok.Sanitize(600f), "a sound outpost sanitises");
            SameTerritory(before, ok, "a sound outpost, sanitised");
            Check(ok.HasStandard && ok.HolderGuildName == "Wolves of Ymir" && ok.Founded, "...and keeps every capture field");

            // Names: markup, '$' and control characters out, 48 characters, trimmed.
            Territory n = CapFull();
            n.HolderGuildName = "  <b>Wolves</b> $of \u0007Ymir  " + new string('x', 80);
            Check(n.Sanitize(600f), "an outpost with a messy holder name sanitises");
            Check(!n.HolderGuildName.Contains("<") && !n.HolderGuildName.Contains(">") && !n.HolderGuildName.Contains("$") && !n.HolderGuildName.Contains("\u0007") &&
                  n.HolderGuildName.Length <= 48 && n.HolderGuildName == n.HolderGuildName.Trim() && n.HolderGuildName.StartsWith("bWolves/b of Ymir"), $"the guild's name is cleaned like a territory's name: '{n.HolderGuildName}'");
            Territory pn = CapFull();
            pn.SetHolder(CaptureSide.Player(5L, "<i>Hild</i>$" + new string('y', 60)));
            Check(pn.Sanitize(600f) && pn.HolderPlayerName.Length <= 48 && !pn.HolderPlayerName.Contains("<") && !pn.HolderPlayerName.Contains("$"), "...and the player's");

            // A name whose id is 0 is cleared. A guild and a player at once is the guild.
            Territory orphan = CapFull();
            orphan.HolderGuildId = 0;
            orphan.HolderGuildName = "Ghosts";
            orphan.HolderPlayerId = 0L;
            orphan.HolderPlayerName = "Nobody";
            Check(orphan.Sanitize(600f) && orphan.HolderGuildName == "" && orphan.HolderPlayerName == "" && !orphan.IsHeld, "a holder name with no id is cleared: nobody holds it");
            Territory two = CapFull();
            two.HolderPlayerId = 9L;
            two.HolderPlayerName = "Hild";
            Check(two.Sanitize(600f) && two.HolderGuildId == 4242 && two.HolderGuildName == "Wolves of Ymir" && two.HolderPlayerId == 0L && two.HolderPlayerName == "", "a guild and a player at once is the guild alone");

            // Times: a negative one, or one past the last date, is "unknown" - a DateTime built from either would throw.
            Territory times = CapFull();
            times.CapturedUtcTicks = -5L;
            times.HolderSeenUtcTicks = long.MaxValue;
            times.NeutralUtcTicks = DateTime.MaxValue.Ticks + 1L;
            Check(times.Sanitize(600f) && times.CapturedUtcTicks == 0L && times.HolderSeenUtcTicks == 0L && times.NeutralUtcTicks == 0L, "times that are not dates are 0 (unknown)");
            Territory last = CapFull();
            last.CapturedUtcTicks = DateTime.MaxValue.Ticks;
            Check(last.Sanitize(600f) && last.CapturedUtcTicks == DateTime.MaxValue.Ticks, "the last date there is is a date");

            // The capture point: not a number, or off the ground, is the middle.
            foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                Territory a = CapFull();
                a.StandardX = bad;
                Territory b = CapFull();
                b.StandardZ = bad;
                Check(a.Sanitize(600f) && !a.HasStandard && a.StandardX == 0f && a.StandardZ == 0f, $"a capture point with x = {bad} is refused: back to the middle");
                Check(b.Sanitize(600f) && !b.HasStandard && b.StandardX == 0f && b.StandardZ == 0f, $"...and with z = {bad}");
            }
            Territory far = CapFull();
            far.StandardX = 5000f;
            Check(far.Sanitize(600f) && !far.HasStandard && far.StandardX == 0f && far.StandardZ == 0f, "a capture point outside the ground is cleared (the server's request handler says why; this is the backstop)");
            Territory edge = CapFull();   // Rectangle 40 x 12.5 half-extents, turned 33.3 degrees
            edge.StandardX = edge.X;
            edge.StandardZ = edge.Z;
            Check(edge.Sanitize(600f) && edge.HasStandard, "a point on the middle of the ground is kept");
            Territory unplaced = CapFull();
            unplaced.HasStandard = false;
            unplaced.StandardX = 77f;
            unplaced.StandardZ = 88f;
            Check(unplaced.Sanitize(600f) && !unplaced.HasStandard && unplaced.StandardX == 0f && unplaced.StandardZ == 0f, "no placed point: the leftover numbers are zeroed so two records that mean the same are the same");
            // The point is judged against the ground AFTER the ground is cleaned: a part past the limit is clamped first.
            Territory clamped = CapPost(3, 0f, 0f, 20f);
            clamped.HalfX = 9999f;
            clamped.HalfZ = 9999f;
            clamped.HasStandard = true;
            clamped.StandardX = 300f;
            clamped.StandardZ = 0f;
            Check(clamped.Sanitize(100f) && clamped.HalfX == 100f && !clamped.HasStandard, "the point is judged on the ground as sanitised (a circle cut to 100 m no longer holds a point 300 m out)");

            // NOT AN OUTPOST: the server's state is cleared, the admin's point is kept (the panel switches Capturable off and on in one edit).
            Territory off = CapFull();
            off.Flags &= ~TerritoryFlags.Capturable;
            Check(off.Sanitize(600f), "a record whose Capturable was switched off sanitises");
            Check(!off.IsHeld && off.HolderGuildName == "" && off.CapturedUtcTicks == 0L && off.HolderSeenUtcTicks == 0L && !off.Founded && off.NeutralUtcTicks == 0L, "the holder, the times, founded and neutral-since are cleared: it is no outpost, so nobody holds it");
            Check(off.HasStandard && off.StandardX == 1230.5f && off.StandardZ == -990.25f, "the placed capture point is KEPT, so switching Capturable on again in the same edit finds it where it was");
            Check(off.PvP == PvPRule.ForcedOn && (off.Flags & TerritoryFlags.BuildProtect) != 0, "the rest of the record is as it was");
            off.Flags |= TerritoryFlags.Capturable;
            Check(off.Sanitize(600f) && off.IsCapturable && off.HasStandard && !off.IsHeld, "...and on again: an outpost with its point, unheld");
            Territory offFar = CapFull();
            offFar.Flags &= ~TerritoryFlags.Capturable;
            offFar.StandardX = 5000f;
            Check(offFar.Sanitize(600f) && !offFar.HasStandard, "a point off the ground is cleared whether or not the territory is an outpost");

            // A territory with no capture fields reads as it always did.
            Territory plain = Sample();
            Territory plainBefore = plain.Clone();
            Check(plain.Sanitize(600f), "an ordinary territory sanitises");
            SameTerritory(plainBefore, plain, "an ordinary territory, sanitised");
            Check(!plain.HasStandard && !plain.IsHeld && !plain.Founded, "...and gains nothing");

            // Unknown flag bits still go, with the outpost's two rules.
            Territory unknown = CapLand(9, "U", 0f, 0f, 5f, TerritoryFlags.Capturable | TerritoryFlags.StructureProtect);
            unknown.Flags |= (TerritoryFlags)(1 << 30);
            Check(unknown.Sanitize(600f) && unknown.Flags == TerritoryFlags.Capturable, "an unknown bit and a forbidden rule go together, the outpost stays");
        }

        // ─────────────────────────────────────────────────────────────
        // MEMBERS AND WORDS
        // ─────────────────────────────────────────────────────────────

        private static void CapMembersAndWords()
        {
            CaptureView.Reset();
            try
            {
                // A player holder is a member, by id, on any machine.
                Territory solo = CapPost(1, 0f, 0f);
                solo.SetHolder(CaptureSide.Player(555L, "Hild"));
                Check(solo.IsMember(555L), "the player who holds an outpost is a member of it");
                Check(!solo.IsMember(556L) && !solo.IsMember(0L), "...and nobody else, and not id 0");
                solo.OwnerId = 321L;
                Check(solo.IsMember(321L) && solo.IsMember(555L), "the owner and the holder both");
                solo.Members.Add(new TerritoryMember(777L, "Listed"));
                Check(solo.IsMember(777L), "an admin-listed member still is, whoever holds it");
                Territory notOutpost = Circle(2, 0f, 0f, 20f, TerritoryFlags.BuildProtect);
                notOutpost.HolderPlayerId = 555L;
                Check(!notOutpost.IsMember(555L), "a stale holder on a territory that is no outpost counts for nothing");
                solo.SetHolder(CaptureSide.None);
                Check(!solo.IsMember(555L), "when it is neutral nobody holds it");

                // A guild holder: only this game's own player, through what the SERVER told it.
                Territory guild = CapPost(3, 0f, 0f);
                guild.SetHolder(CaptureSide.Guild(12, "Ravens"));
                Check(!guild.IsMember(555L), "before the server has said who this player is, a guild holder is nobody's member");
                CaptureView.LocalPlayerId = 555L;
                CaptureView.LocalSide = CaptureSide.Guild(12, "Ravens (as the server names it today)");
                Check(guild.IsMember(555L), "this game's own player, whom the server put in guild 12, is a member of an outpost guild 12 holds");
                Check(!guild.IsMember(556L), "...but another player id is not decided here: this game never guesses another player's guild");
                CaptureView.LocalSide = CaptureSide.Guild(13, "Eagles");
                Check(!guild.IsMember(555L), "in another guild: not a member");
                CaptureView.LocalSide = CaptureSide.Player(555L, "Hild");
                Check(!guild.IsMember(555L), "a guildless player is not in a guild holder");
                CaptureView.LocalPlayerId = 0L;
                CaptureView.LocalSide = CaptureSide.Guild(12, "Ravens");
                Check(!guild.IsMember(555L), "the dedicated server (no local player: id 0) never matches a player id");
                CaptureView.LocalPlayerId = 555L;
                CaptureView.LocalSide = CaptureSide.Guild(12, "Ravens");
                Territory otherGuild = CapPost(4, 0f, 0f);
                otherGuild.SetHolder(CaptureSide.Guild(99, "Elsewhere"));
                Check(!otherGuild.IsMember(555L), "an outpost another guild holds is not mine");
                Territory unheld = CapPost(5, 0f, 0f);
                Check(!unheld.IsMember(555L), "an unheld outpost has no holders: nobody is a member by holding it");
                Territory ordinary = Circle(6, 0f, 0f, 20f, TerritoryFlags.BuildProtect);
                ordinary.HolderGuildId = 12;
                Check(!ordinary.IsMember(555L), "...and a guild id left on a territory that is no outpost counts for nothing");

                // Through the real rule: an ordinary territory index refuses a visitor and lets the holder build.
                TerritoryIndex.Set(new[] { CapPostBuilt(7, guildHeld: true), CapPostBuilt(8, guildHeld: false) });
                try
                {
                    Territory heldByMe = TerritoryIndex.All.First(t => t.Id == 7);
                    Check(TerritoryIndex.Denying(heldByMe.Center, 0f, TerritoryFlags.BuildProtect, 555L, false) == null, "the index lets a holder through a build rule on the outpost they hold");
                    Territory notMine = TerritoryIndex.All.First(t => t.Id == 8);
                    Check(TerritoryIndex.Denying(notMine.Center, 0f, TerritoryFlags.BuildProtect, 555L, false)?.Id == 8, "...and refuses them at one somebody else holds");
                }
                finally
                {
                    TerritoryIndex.Clear();
                }
            }
            finally
            {
                CaptureView.Reset();
            }

            // The words.
            Territory held = CapPost(10, 0f, 0f);
            held.Name = "Hrafnvirki";
            held.OwnerName = "Admin";
            Check(!held.FillPlaceholders("{name}: {owner}").Contains("Admin") && held.FillPlaceholders("{name}: {owner}") == "Hrafnvirki: nobody", "{owner} on an unheld outpost is 'nobody', not the admin who marked it");
            held.SetHolder(CaptureSide.Guild(12, "Ravens"));
            Check(held.FillPlaceholders("Welcome to {name}, held by {owner}") == "Welcome to Hrafnvirki, held by Ravens", "{owner} on an outpost is the holder's name");
            held.SetHolder(CaptureSide.Player(5L, "Hild"));
            Check(held.FillPlaceholders("{owner}") == "Hild", "...a lone player's too");
            Territory ordinary2 = Sample();
            Check(ordinary2.FillPlaceholders("{name} of {owner}") == "Hrafnborg of Wubarrk", "an ordinary territory's {owner} is still its owner");
            ordinary2.OwnerName = "";
            ordinary2.OwnerId = 0L;
            Check(ordinary2.FillPlaceholders("{owner}") == "nobody", "...or nobody");
            Check(held.FillPlaceholders(null) == "", "no text is no text");

            // The card's line: one line, first, saying who holds it.
            Territory lines = CapPost(11, 0f, 0f, 20f, TerritoryFlags.BuildProtect);
            string[] unheldLines = lines.FeatureLines(10f).ToArray();
            Check(unheldLines.Length >= 2 && unheldLines[0] == "Capturable outpost: nobody holds it" && unheldLines.Count(l => l.StartsWith("Capturable outpost")) == 1, "an unheld outpost: one line, first");
            lines.SetHolder(CaptureSide.Guild(12, "Ravens"));
            Check(lines.FeatureLines(10f).First() == "Capturable outpost: held by Ravens", "a held one names the holder");
            lines.SetHolder(CaptureSide.Player(5L, "Hild"));
            Check(lines.FeatureLines(10f).First() == "Capturable outpost: held by Hild", "...a lone player too");
            lines.HolderGuildId = 3;
            lines.HolderGuildName = "";
            lines.HolderPlayerId = 0L;
            lines.HolderPlayerName = "";
            Check(lines.FeatureLines(10f).First() == "Capturable outpost: held by an unnamed side", "a holder whose name was lost still shows as held");
            lines.Flags &= ~TerritoryFlags.Capturable;
            Check(!lines.FeatureLines(10f).Any(l => l.Contains("outpost")), "a territory that is no outpost says nothing about one");
            Check(lines.FeatureLines(10f).Contains("PvP: forced on (war zone)"), "the PvP line is the ordinary one");
        }

        private static Territory CapPostBuilt(int id, bool guildHeld)
        {
            Territory t = CapPost(id, id * 1000f, 0f, 20f, TerritoryFlags.BuildProtect);
            t.SetHolder(guildHeld ? CaptureSide.Guild(12, "Ravens") : CaptureSide.Guild(99, "Elsewhere"));
            return t;
        }

        // ─────────────────────────────────────────────────────────────
        // EDITS
        // ─────────────────────────────────────────────────────────────

        private static void CapEdits()
        {
            // UPDATE: the server's capture state is kept whatever the panel says; the point and the rule come from the request.
            Territory stored = CapFull();
            stored.Id = 5;
            stored.Revision = 3;
            var all = new List<Territory> { stored };
            Territory incoming = stored.Clone();
            incoming.SetHolder(CaptureSide.Player(1L, "Mallory"));
            incoming.CapturedUtcTicks = 1L;
            incoming.HolderSeenUtcTicks = 2L;
            incoming.Founded = false;
            incoming.NeutralUtcTicks = 3L;
            incoming.HasStandard = true;
            incoming.StandardX = 1236f;
            incoming.StandardZ = -985f;
            incoming.Name = "Renamed";
            string refused = TerritoryEdits.Update(all, stored, incoming, 600f, out Territory updated);
            Check(refused == null, $"an admin's save of an outpost works [{refused}]");
            Check(updated.HolderGuildId == 4242 && updated.HolderGuildName == "Wolves of Ymir" && updated.HolderPlayerId == 0L && updated.HolderPlayerName == "", "the STORED holder stays, whatever the request says");
            Check(updated.CapturedUtcTicks == stored.CapturedUtcTicks && updated.HolderSeenUtcTicks == stored.HolderSeenUtcTicks && updated.Founded && updated.NeutralUtcTicks == stored.NeutralUtcTicks,
                "the stored capture time, last-seen time, founded and neutral-since stay too");
            Check(updated.HasStandard && updated.StandardX == 1236f && updated.StandardZ == -985f && updated.Name == "Renamed" && updated.IsCapturable && updated.Revision == 4, "the point, the name and the rule come from the request; the revision moves");
            Check(stored.StandardX == 1230.5f && stored.HolderGuildId == 4242 && stored.Name == "Hrafnborg", "...and the stored record is untouched (the server swaps it in only when the save worked)");

            // The panel puts the point back to the middle.
            Territory middle = stored.Clone();
            middle.HasStandard = false;
            Check(TerritoryEdits.Update(all, stored, middle, 600f, out Territory reset) == null && !reset.HasStandard && reset.HolderGuildId == 4242, "a request with no placed point puts it back to the middle and still keeps the holder");

            // A point outside the ground is refused in words, not cleared in silence.
            Territory off = stored.Clone();
            off.StandardX = 9000f;
            string outside = TerritoryEdits.Update(all, stored, off, 600f, out _);
            Check(outside != null && outside.Contains("capture point") && outside.Contains("outside"), $"a capture point off the ground is refused with a sentence [{outside}]");
            Territory notOutpost = stored.Clone();
            notOutpost.Flags &= ~TerritoryFlags.Capturable;
            notOutpost.StandardX = 9000f;
            Check(TerritoryEdits.Update(all, stored, notOutpost, 600f, out Territory quiet) == null && !quiet.HasStandard, "on a record that is no outpost a stray point is cleared quietly: nothing reads it");

            // Switching Capturable OFF ends the outpost: the holder goes.
            Territory unmark = stored.Clone();
            unmark.Flags &= ~TerritoryFlags.Capturable;
            Check(TerritoryEdits.Update(all, stored, unmark, 600f, out Territory ended) == null && !ended.IsCapturable && !ended.IsHeld && !ended.Founded && ended.CapturedUtcTicks == 0L && ended.HasStandard,
                "switching Capturable off saves, the holder and the times go, the placed point stays");

            // Switching it ON: PvP forced, the two rules cleared.
            Territory plain = CapLand(6, "Plain", 0f, 0f, 30f, TerritoryFlags.StructureProtect | TerritoryFlags.BuildProtect);
            Territory mark = plain.Clone();
            mark.Flags |= TerritoryFlags.Capturable;
            Check(TerritoryEdits.Update(new List<Territory> { plain }, plain, mark, 600f, out Territory marked) == null, "an admin marks a territory as an outpost");
            Check(marked.IsCapturable && (marked.Flags & TerritoryFlags.StructureProtect) == 0 && (marked.Flags & TerritoryFlags.BuildProtect) != 0 && marked.PvP == PvPRule.ForcedOn && !marked.IsHeld, "...it is a war zone without StructureProtect, unheld");

            // CHILDREN: switching Capturable on for a territory that has some is refused, in a sentence an admin can act on.
            Territory region = CapLand(10, "Region", 0f, 0f, 500f, TerritoryFlags.BuildProtect);
            Territory town = CapLand(11, "Town", 0f, 0f, 50f);
            town.ParentId = 10;
            Territory town2 = CapLand(12, "Harbour", 100f, 0f, 50f);
            town2.ParentId = 10;
            var tree = new List<Territory> { region, town, town2 };
            Territory markRegion = region.Clone();
            markRegion.Flags |= TerritoryFlags.Capturable;
            string withKids = TerritoryEdits.Update(tree, region, markRegion, 600f, out Territory notMade);
            Check(withKids != null && withKids.Contains("Region") && withKids.Contains("2 territories") && withKids.Contains("outpost") && withKids.Contains("Inside"), $"Capturable on a territory with two sub-territories is refused, naming how many and what to do [{withKids}]");
            Check(region.Flags == TerritoryFlags.BuildProtect && !region.IsCapturable && notMade != null, "...and the stored record is as it was");
            tree.Remove(town2);
            string oneKid = TerritoryEdits.Update(tree, region, markRegion, 600f, out _);
            Check(oneKid != null && oneKid.Contains("'Town'"), $"with one it names it [{oneKid}]");
            Check(TerritoryEdits.Update(tree, region, region.Clone(), 600f, out _) == null, "an update that leaves Capturable off is not affected by having sub-territories");

            // PARENT: a territory cannot be moved inside an outpost, and Capturable can sit inside a continent.
            Territory land = CapLand(20, "Land", 0f, 0f, 900f, TerritoryFlags.BuildProtect);
            Territory outpost = CapPost(21, 100f, 100f, 30f);
            outpost.ParentId = 20;
            Territory wanderer = CapLand(22, "Wanderer", 500f, 500f, 40f);
            var world = new List<Territory> { land, outpost, wanderer };
            Territory intoOutpost = wanderer.Clone();
            intoOutpost.ParentId = 21;
            string inside = TerritoryEdits.Update(world, wanderer, intoOutpost, 600f, out _);
            Check(inside != null && inside.Contains("outpost") && inside.Contains("Post 21"), $"a territory cannot be put inside an outpost [{inside}]");
            Territory intoLand = wanderer.Clone();
            intoLand.ParentId = 20;
            Check(TerritoryEdits.Update(world, wanderer, intoLand, 600f, out _) == null, "...but inside the continent round it, fine");
            Territory outpostMoves = outpost.Clone();
            outpostMoves.ParentId = 0;
            Check(TerritoryEdits.Update(world, outpost, outpostMoves, 600f, out _) == null, "an outpost may be taken out of its parent");
            Check(TerritoryEdits.Update(world, outpost, outpost.Clone(), 600f, out Territory kept) == null && kept.ParentId == 20, "...and an outpost with a parent is a legal record");

            // PREPARE NEW.
            Territory fresh = CapPost(0, 300f, 300f, 20f);
            fresh.Name = "Brand new";
            fresh.SetHolder(CaptureSide.Player(1L, "Mallory"));
            fresh.CapturedUtcTicks = CapT0;
            fresh.HolderSeenUtcTicks = CapT0;
            fresh.Founded = true;
            fresh.NeutralUtcTicks = CapT0;
            fresh.ParentId = 20;
            fresh.HasStandard = true;
            fresh.StandardX = 305f;
            fresh.StandardZ = 305f;
            Check(TerritoryEdits.PrepareNew(world, world, fresh, 600f) == null, "a new outpost inside a continent is accepted");
            Check(!fresh.IsHeld && fresh.CapturedUtcTicks == 0L && fresh.HolderSeenUtcTicks == 0L && !fresh.Founded && fresh.NeutralUtcTicks == 0L, "a new record never brings a holder, times or 'founded' with it: the server owns them");
            Check(fresh.HasStandard && fresh.StandardX == 305f && fresh.PvP == PvPRule.ForcedOn, "...the point it asked for stays, PvP forced on");

            Territory farPoint = CapPost(0, 300f, 300f, 20f);
            farPoint.HasStandard = true;
            farPoint.StandardX = 900f;
            farPoint.StandardZ = 900f;
            string farRefused = TerritoryEdits.PrepareNew(world, world, farPoint, 600f);
            Check(farRefused != null && farRefused.Contains("capture point"), $"a new outpost with its point off its ground is refused [{farRefused}]");

            Territory underOutpost = CapLand(0, "Inside the post", 100f, 100f, 5f);
            underOutpost.ParentId = 21;
            string refusedParent = TerritoryEdits.PrepareNew(world, world, underOutpost, 600f);
            Check(refusedParent != null && refusedParent.Contains("outpost") && refusedParent.Contains("nothing can be inside"), $"a new territory with an outpost as its parent is refused [{refusedParent}]");

            // The AUTO parent skips an outpost: the territory that holds both is the one it sits in.
            Territory auto = CapLand(0, "Auto", 100f, 100f, 5f);
            auto.ParentId = Territory.AutoParent;
            var inForce = Inheritance.Resolve(world);   // order: the outpost, being a sub, ahead of its continent
            inForce = Inheritance.ChildrenFirst(inForce.OrderBy(t => t.Id == 20 ? 1 : 0).ToList());
            Check(TerritoryEdits.PrepareNew(world, inForce, auto, 600f) == null && auto.ParentId == 20, "placed over an outpost with 'inside whatever holds it': it goes in the continent, not the outpost");

            // COMBINE and SPLIT are refused for an outpost, in one sentence, and change nothing.
            const string sentence = "An outpost cannot be combined or split.";
            Territory a = CapPost(30, 0f, 0f, 20f);
            Territory b = CapLand(31, "Plain", 100f, 0f, 20f);
            Territory aBefore = a.Clone();
            Territory bBefore = b.Clone();
            Check(TerritoryEdits.CombineRefusal(new List<Territory> { a, b }, a, b) == sentence, "combining an outpost into another territory: refused");
            Check(TerritoryEdits.CombineRefusal(new List<Territory> { a, b }, b, a) == sentence, "combining another territory into an outpost: refused");
            Check(TerritoryEdits.Combine(a, b, 16, out int joined) == sentence && joined == 0 && a.PartCount == 1, "Combine itself refuses too (the server's second line of defence)");
            Check(TerritoryEdits.Combine(b, a, 16, out joined) == sentence && joined == 0 && b.PartCount == 1, "...either way round");
            Check(TerritoryEdits.CombineStored(b, b, a, 16, out joined) == sentence && b.PartCount == 1, "...and CombineStored");
            Check(TerritoryEdits.CombineRefusal(new List<Territory> { a, CapPost(32, 200f, 0f) }, a, CapPost(32, 200f, 0f)) == sentence, "two outposts cannot be combined either");
            a.ExtraParts.Add(new TerritoryShape(TerritoryShapeKind.Circle, 50f, 50f, 10f, 10f, 0f));
            Territory splitFrom = TerritoryEdits.Split(a, 1, out string splitError);
            Check(splitFrom == null && splitError == sentence && a.PartCount == 2, "splitting a part off an outpost: refused, and the outpost keeps both parts");
            a.ExtraParts.Clear();
            SameTerritory(aBefore, a, "the outpost after the refusals");
            SameTerritory(bBefore, b, "the other territory after the refusals");
            Check(TerritoryEdits.CombineRefusal(new List<Territory> { b, CapLand(33, "Other", 300f, 0f, 20f) }, b, CapLand(33, "Other", 300f, 0f, 20f)) == null, "two territories that are no outposts combine as ever");
            Check(TerritoryEdits.Combine(CapLand(34, "A", 0f, 0f, 20f), CapLand(35, "B", 100f, 0f, 20f), 16, out _) == null, "...Combine too");
        }


        private static void CapReshape()
        {
            // An outpost's ground may change. A capture point the new ground does not hold goes back to the middle; one it holds stays.
            var circle = TerritoryShapeKind.Circle;
            Territory t = CapPost(1, 0f, 0f, 20f);
            t.HasStandard = true;
            t.StandardX = 10f;
            t.StandardZ = 10f;   // 14 m from the middle of a 20 m circle

            Check(TerritoryEdits.ReshapePart(t, 0, new TerritoryShape(circle, 0f, 0f, 30f, 30f, 0f)) == null && t.HasStandard && t.StandardX == 10f && t.StandardZ == 10f,
                "grown: the placed point stays where it was");
            Check(TerritoryEdits.ReshapePart(t, 0, new TerritoryShape(circle, 0f, 0f, 5f, 5f, 0f)) == null, "an outpost can be reshaped");
            Check(!t.HasStandard && t.StandardX == 0f && t.StandardZ == 0f, "shrunk so that the point is outside: the point goes back to the middle (placed = false, numbers zeroed)");
            t.GetStandardPoint(out float px, out float pz);
            Check(px == 0f && pz == 0f && t.StandardInside(), "...which is the middle of the first part, on the ground");

            t.HasStandard = true;
            t.StandardX = 3f;
            t.StandardZ = 3f;
            Check(TerritoryEdits.ReshapePart(t, 0, new TerritoryShape(circle, 100f, 100f, 20f, 20f, 0f)) == null && !t.HasStandard, "moved away: the point left behind goes back to the middle");
            t.GetStandardPoint(out px, out pz);
            Check(px == 100f && pz == 100f, "...the middle of the ground where it is now");
            Check(TerritoryEdits.ReshapePart(t, 5, new TerritoryShape(circle, 0f, 0f, 5f, 5f, 0f)) != null && t.X == 100f, "a part that is not there is still refused, nothing changed");

            // AddPart: the point is never taken away by new ground.
            t.HasStandard = true;
            t.StandardX = 105f;
            t.StandardZ = 100f;
            Check(TerritoryEdits.AddPart(t, new TerritoryShape(circle, -200f, 0f, 20f, 20f, 0f), 16) == null && t.PartCount == 2 && t.HasStandard && t.StandardX == 105f, "a part added to an outpost: allowed, the point stays");

            // RemovePart: the point goes if the part it stood in does.
            t.StandardX = -200f;
            t.StandardZ = 0f;   // in the added part
            Check(t.StandardInside(), "(the point is now in the added part)");
            Check(TerritoryEdits.RemovePart(t, 1) == null && !t.HasStandard && t.PartCount == 1, "the part the point stood in is removed: back to the middle");
            t.GetStandardPoint(out px, out pz);
            Check(px == 100f && pz == 100f, "...of what is left");

            // Removing the FIRST part: the second moves into its place, and the point goes if it was in the first.
            Territory two = CapPost(2, 0f, 0f, 20f);
            two.ExtraParts.Add(new TerritoryShape(circle, 500f, 0f, 20f, 20f, 0f));
            two.HasStandard = true;
            two.StandardX = 2f;
            two.StandardZ = 0f;
            Check(TerritoryEdits.RemovePart(two, 0) == null && two.X == 500f && !two.HasStandard, "the first part removed: the second takes its place and a point in the old first part goes");
            Territory three = CapPost(3, 0f, 0f, 20f);
            three.ExtraParts.Add(new TerritoryShape(circle, 500f, 0f, 20f, 20f, 0f));
            three.HasStandard = true;
            three.StandardX = 505f;
            three.StandardZ = 0f;
            Check(TerritoryEdits.RemovePart(three, 0) == null && three.HasStandard && three.StandardX == 505f, "...and a point in the second part stays when the first is removed");
            Check(TerritoryEdits.RemovePart(three, 0) != null && three.HasStandard, "the last part cannot be removed: refused, point untouched");

            // An outpost with no placed point is untouched by any of it.
            Territory plain = CapPost(4, 0f, 0f, 20f);
            Check(TerritoryEdits.ReshapePart(plain, 0, new TerritoryShape(circle, 50f, 50f, 5f, 5f, 0f)) == null && !plain.HasStandard && plain.StandardX == 0f, "no placed point: nothing to move");

            // And Sanitize, which the server runs after every one of these, agrees with it.
            Territory s = CapPost(5, 0f, 0f, 20f);
            s.HasStandard = true;
            s.StandardX = 10f;
            s.StandardZ = 10f;
            TerritoryEdits.ReshapePart(s, 0, new TerritoryShape(circle, 0f, 0f, 6f, 6f, 0f));
            Territory after = s.Clone();
            Check(after.Sanitize(600f) && after.HasStandard == s.HasStandard && after.StandardX == s.StandardX, "the server's Sanitize after the edit changes nothing the edit already did");
        }

        // ─────────────────────────────────────────────────────────────
        // THE TREE
        // ─────────────────────────────────────────────────────────────

        private static void CapTree()
        {
            Territory land = CapLand(1, "Midgard", 0f, 0f, 1000f, TerritoryFlags.BuildProtect);
            Territory post = CapPost(2, 100f, 100f, 30f);
            post.ParentId = 1;
            Territory kid = CapLand(3, "Kid", 100f, 100f, 5f);
            kid.ParentId = 2;

            // The file: a sub-territory inside an outpost is refused as a tree that cannot be, naming both.
            string tree = Inheritance.Validate(new List<Territory> { land, post, kid });
            Check(tree != null && tree.Contains("Kid") && tree.Contains("Post 2") && tree.Contains("capturable outpost") && tree.Contains("nothing can be inside"), $"a sub-territory inside an outpost fails the tree check, in words [{tree}]");
            Check(Inheritance.Validate(new List<Territory> { land, post }) == null, "an outpost inside a continent is a sound tree");
            Territory post2 = post.Clone();
            post2.Flags &= ~TerritoryFlags.Capturable;
            Check(Inheritance.Validate(new List<Territory> { land, post2, kid }) == null, "the same tree with the rule switched off is sound: a territory with sub-territories is fine until it is an outpost");

            // The same through the store's own load path: read, sanitise, check the tree.
            string json = @"{ ""territories"": [
  { ""id"": 1, ""name"": ""Midgard"", ""shape"": ""Circle"", ""x"": 0, ""z"": 0, ""halfX"": 1000, ""flags"": [""BuildProtect""] },
  { ""id"": 2, ""name"": ""Post"", ""parent"": 1, ""shape"": ""Circle"", ""x"": 100, ""z"": 100, ""halfX"": 30, ""flags"": { ""Capturable"": true } },
  { ""id"": 3, ""name"": ""Kid"", ""parent"": 2, ""shape"": ""Circle"", ""x"": 100, ""z"": 100, ""halfX"": 5 } ] }";
            TerritoryJson.FileData file = TerritoryJson.Read(json);
            foreach (Territory t in file.Territories) Check(t.Sanitize(100000f), $"territory {t.Id} loads");
            string refusedAtLoad = Inheritance.Validate(file.Territories);
            Check(refusedAtLoad != null && refusedAtLoad.Contains("Kid") && refusedAtLoad.Contains("Post"), $"a hand-edited file with a town inside an outpost is refused at load, naming them [{refusedAtLoad}]");

            // CheckParent on its own.
            var world = new List<Territory> { land, post };
            string into = Inheritance.CheckParent(world, 0, 2);
            Check(into != null && into.Contains("Post 2") && into.Contains("nothing can be inside an outpost"), $"a new territory with the outpost as parent [{into}]");
            Check(Inheritance.CheckParent(world, 0, 1) == null, "...the continent is fine");
            Check(Inheritance.CheckParent(world, 2, 1) == null, "an outpost inside the continent is fine");
            Check(Inheritance.CheckParent(world, 2, 0) == null, "...and at the top level");
            Territory other = CapLand(4, "Other", 500f, 500f, 10f);
            Check(Inheritance.CheckParent(new List<Territory> { land, post, other }, 4, 2) != null, "an existing territory moved into the outpost: refused");

            // Naming what an outpost sets itself: the rule shows in the "sets itself" list of a sub-territory.
            Territory sub = CapPost(5, 100f, 100f, 10f);
            sub.ParentId = 1;
            sub.FollowFlags = Territory.KnownFlags & ~(TerritoryFlags.Capturable | Territory.OutpostForbidden);
            sub.Follow = TerritoryFollow.All & ~TerritoryFollow.PvP;
            List<string> own = Inheritance.SetsItself(sub);
            Check(own.Contains("Capturable outpost") && own.Contains("Buildings cannot be damaged") && own.Contains("Keep non-members out") && own.Contains("Duel ground") && own.Contains("PvP") && own.Count == 5,
                $"an outpost sub-territory sets Capturable, the three rules it cannot have, and PvP itself [{string.Join(", ", own)}]");
            Territory plainSub = CapLand(6, "Plain", 0f, 0f, 10f);
            plainSub.ParentId = 1;
            plainSub.FollowFlags = Territory.KnownFlags;
            plainSub.Follow = TerritoryFollow.All;
            Check(Inheritance.SetsItself(plainSub).Count == 0, "a sub-territory that follows everything still sets nothing itself: Capturable is in 'everything'");

            // The outpost governs its own ground over the continent, like any sub-territory.
            Territory heldPost = post.Clone();
            heldPost.SetHolder(CaptureSide.Guild(12, "Ravens"));
            TerritoryIndex.Set(Inheritance.Resolve(new List<Territory> { land, heldPost }));
            try
            {
                Check(TerritoryIndex.GoverningAt(new Vector3(100f, 0f, 100f))?.Id == 2, "in the outpost the outpost governs");
                Check(TerritoryIndex.GoverningAt(new Vector3(500f, 0f, 500f))?.Id == 1, "outside it the continent does");
                Check(TerritoryIndex.GoverningAt(new Vector3(100f, 0f, 100f)).Holder == CaptureSide.Guild(12, "x"), "and what the index holds is the effective record, holder and all");
            }
            finally
            {
                TerritoryIndex.Clear();
            }
        }

        // ─────────────────────────────────────────────────────────────
        // THE WIRE
        // ─────────────────────────────────────────────────────────────

        private static void CapWire()
        {
            Check(Protocol.RpcCapture == "TerroritySmellatory_Capture", "the RPC's name");

            // STATE with a status.
            var status = new CaptureStatus { TerritoryId = 5, Phase = CapturePhase.Falling, Progress = 0.375f, SideName = "Alpha", Shield = ShieldReason.Locked, LockSecondsLeft = 1234 };
            ZPackage state = Protocol.WriteCaptureState(77L, CaptureSide.Guild(12, "Ravens"), status);
            byte[] bytes = state.GetArray();
            var head = new ZPackage(bytes);
            Check(head.ReadInt() == Protocol.Version && head.ReadByte() == 1, "the package starts with the protocol and the kind byte 1");
            int kind = Protocol.ReadCapture(state.Transmit(), out CaptureSide side, out long pid, out CaptureStatus got, out CaptureNotice notice);
            Check(kind == 1 && notice == null, "a state reads as kind 1 with no notice");
            Check(pid == 77L && side.IsGuild && side.GuildId == 12 && side.Name == "Ravens" && side == CaptureSide.Guild(12, "x"), "who the server says this player is: id 77, guild 12 'Ravens'");
            Check(got != null && got.TerritoryId == 5 && got.Phase == CapturePhase.Falling && got.Progress == 0.375f && got.SideName == "Alpha" && got.Shield == ShieldReason.Locked && got.LockSecondsLeft == 1234,
                "the outpost they stand in, every field");

            // No status.
            kind = Protocol.ReadCapture(Protocol.WriteCaptureState(77L, CaptureSide.Guild(12, "Ravens"), null).Transmit(), out side, out pid, out got, out notice);
            Check(kind == 1 && got == null && pid == 77L && side.GuildId == 12, "a state with no outpost under the player carries none");

            // A guildless player, nobody, and a null name.
            kind = Protocol.ReadCapture(Protocol.WriteCaptureState(555L, CaptureSide.Player(555L, "Hild"), null).Transmit(), out side, out pid, out got, out notice);
            Check(kind == 1 && pid == 555L && !side.IsGuild && side.PlayerId == 555L && side.Name == "Hild" && side == CaptureSide.Player(555L, "z"), "a guildless player's side is the player");
            kind = Protocol.ReadCapture(Protocol.WriteCaptureState(0L, CaptureSide.None, null).Transmit(), out side, out pid, out got, out notice);
            Check(kind == 1 && pid == 0L && side.IsNone, "nobody");
            kind = Protocol.ReadCapture(Protocol.WriteCaptureState(-9007199254740993L, CaptureSide.Guild(1, null), new CaptureStatus { SideName = null }).Transmit(), out side, out pid, out got, out notice);
            Check(kind == 1 && pid == -9007199254740993L && side.Name == "" && got != null && got.SideName == "", "a 64-bit id exactly, a null name as empty");

            // Every phase and shield.
            foreach (CapturePhase phase in Enum.GetValues(typeof(CapturePhase)))
                foreach (ShieldReason why in Enum.GetValues(typeof(ShieldReason)))
                {
                    Protocol.ReadCapture(Protocol.WriteCaptureState(1L, CaptureSide.Guild(1, "a"), new CaptureStatus { TerritoryId = 3, Phase = phase, Shield = why }).Transmit(), out _, out _, out got, out _);
                    Check(got != null && got.Phase == phase && got.Shield == why, $"phase {phase} with shield {why} survives");
                }

            // Values the reader will not trust: a later build's phase, a progress that is not a fraction.
            Check(CapReadStatus(new CaptureStatus { TerritoryId = 1, Phase = (CapturePhase)77, Shield = (ShieldReason)9, Progress = 0.5f }) is CaptureStatus later && later.Phase == CapturePhase.Idle && later.Shield == ShieldReason.None && later.Progress == 0.5f,
                "a phase and a shield a later build added read as the quiet ones, not as an error");
            Check(CapReadStatus(new CaptureStatus { Progress = float.NaN }).Progress == 0f && CapReadStatus(new CaptureStatus { Progress = 7f }).Progress == 1f && CapReadStatus(new CaptureStatus { Progress = -2f }).Progress == 0f, "progress is always a fraction: NaN 0, over 1, under 0");
            Check(CapReadStatus(new CaptureStatus { LockSecondsLeft = -5 }).LockSecondsLeft == 0, "a negative lock is none");

            // NOTICES.
            int shown = 0;
            foreach (CaptureNoticeKind k in Enum.GetValues(typeof(CaptureNoticeKind)))
            {
                var n = new CaptureNotice { Kind = k, Text0 = "Wolves of Ymir æø", Text1 = "Hrafnvirki \"north\"", Number = (int)k * 11 };
                ZPackage np = Protocol.WriteCaptureNotice(n);
                var nh = new ZPackage(np.GetArray());
                Check(nh.ReadInt() == Protocol.Version && nh.ReadByte() == 2, "a notice starts with the protocol and the kind byte 2");
                int nk = Protocol.ReadCapture(np.Transmit(), out CaptureSide ns, out long npid, out CaptureStatus nst, out CaptureNotice back);
                Check(nk == 2 && back != null && back.Kind == k && back.Text0 == n.Text0 && back.Text1 == n.Text1 && back.Number == n.Number && nst == null && npid == 0L && ns.IsNone, $"notice {k} round-trips: kind, both texts, the number");
                shown++;
            }
            Check(shown == 9, "nine notices, as the contract lists them");
            Check((int)CaptureNoticeKind.UnderAttack == 1 && (int)CaptureNoticeKind.Taken == 2 && (int)CaptureNoticeKind.Fallen == 3 && (int)CaptureNoticeKind.Founded == 4 &&
                  (int)CaptureNoticeKind.FoundRefused == 5 && (int)CaptureNoticeKind.Expired == 6 && (int)CaptureNoticeKind.Restored == 7 && (int)CaptureNoticeKind.Marked == 8 && (int)CaptureNoticeKind.Reset == 9 && (int)ShieldReason.Closed == 3, "the notice numbers are the wire's: append only");
            Check((int)FoundRefusal.Disabled == 1 && (int)FoundRefusal.TooMany == 2 && (int)FoundRefusal.TooClose == 3 && (int)FoundRefusal.InsideTerritory == 4 &&
                  (int)FoundRefusal.UnknownBuilder == 5 && (int)FoundRefusal.TooManyTerritories == 6 && (int)FoundRefusal.ReadOnly == 7, "...and the refusals'");
            Check((int)CapturePhase.Idle == 0 && (int)CapturePhase.Rising == 1 && (int)CapturePhase.Contested == 2 && (int)CapturePhase.Falling == 3 && (int)CapturePhase.Shielded == 4 &&
                  (int)ShieldReason.None == 0 && (int)ShieldReason.Locked == 1 && (int)ShieldReason.HoldersAway == 2, "...and the phases' and the shield reasons'");
            Protocol.ReadCapture(Protocol.WriteCaptureNotice(new CaptureNotice { Kind = CaptureNoticeKind.FoundRefused, Number = (int)FoundRefusal.TooClose, Text0 = null, Text1 = null }).Transmit(), out _, out _, out _, out CaptureNotice refusal);
            Check(refusal != null && refusal.Number == 3 && refusal.Text0 == "" && refusal.Text1 == "", "a refusal carries its number; texts left null arrive empty");

            // TRUNCATED: every prefix of every kind of package is kind 0, never an exception, with nothing handed out.
            var samples = new List<byte[]>
            {
                Protocol.WriteCaptureState(77L, CaptureSide.Guild(12, "Ravens"), status).GetArray(),
                Protocol.WriteCaptureState(77L, CaptureSide.Guild(12, "Ravens"), null).GetArray(),
                Protocol.WriteCaptureNotice(new CaptureNotice { Kind = CaptureNoticeKind.Taken, Text0 = "A", Text1 = "B", Number = 4 }).GetArray()
            };
            int cuts = 0, uncut = 0;
            foreach (byte[] whole in samples)
            {
                for (int n = 0; n < whole.Length; n++)
                {
                    cuts++;
                    int cutKind;
                    CaptureSide cs; long cp; CaptureStatus cst; CaptureNotice cn;
                    try
                    {
                        cutKind = Protocol.ReadCapture(new ZPackage(whole.Take(n).ToArray()), out cs, out cp, out cst, out cn);
                    }
                    catch (Exception ex)
                    {
                        Check(false, $"a package cut to {n} of {whole.Length} bytes threw {ex.GetType().Name}");
                        continue;
                    }
                    if (cutKind != 0 || cst != null || cn != null || !cs.IsNone || cp != 0L) uncut++;
                }
                Check(Protocol.ReadCapture(new ZPackage(whole), out _, out _, out _, out _) != 0, "the whole package reads");
            }
            Check(cuts > 40 && uncut == 0, $"{cuts} truncated packages: each is kind 0 with nothing out, none threw ({uncut} read as something)");
            Check(Protocol.ReadCapture(new ZPackage(), out _, out _, out _, out _) == 0, "an empty package is kind 0");

            // FOREIGN: before protocol 4, a kind this build has no use for, a notice it cannot word.
            var old = new ZPackage();
            old.Write(3);
            old.Write((byte)1);
            old.Write(1L);
            old.Write(0);
            old.Write("");
            old.Write(false);
            Check(Protocol.ReadCapture(old.Transmit(), out _, out _, out _, out _) == 0, "a protocol 3 package is not a capture message");
            var unknownKind = new ZPackage();
            unknownKind.Write(Protocol.Version);
            unknownKind.Write((byte)9);
            unknownKind.Write(1);
            Check(Protocol.ReadCapture(unknownKind.Transmit(), out _, out _, out _, out _) == 0, "a kind byte this build does not know is kind 0");
            var unknownNotice = new ZPackage();
            unknownNotice.Write(Protocol.Version);
            unknownNotice.Write((byte)2);
            unknownNotice.Write(99);
            unknownNotice.Write("a");
            unknownNotice.Write("b");
            unknownNotice.Write(0);
            Check(Protocol.ReadCapture(unknownNotice.Transmit(), out _, out _, out _, out CaptureNotice none) == 0 && none == null, "a notice kind a later build added is kind 0: there is nothing this one could say");
            var future = new ZPackage();
            future.Write(Protocol.Version + 1);
            future.Write((byte)2);
            future.Write((int)CaptureNoticeKind.Expired);
            future.Write("x");
            future.Write("y");
            future.Write(0);
            future.Write("something a later build appended");
            Check(Protocol.ReadCapture(future.Transmit(), out _, out _, out _, out CaptureNotice fn) == 2 && fn.Kind == CaptureNoticeKind.Expired, "a later protocol's package reads what this build knows and ignores the rest");
        }

        private static CaptureStatus CapReadStatus(CaptureStatus s)
        {
            Protocol.ReadCapture(Protocol.WriteCaptureState(1L, CaptureSide.Guild(1, "a"), s).Transmit(), out _, out _, out CaptureStatus got, out _);
            return got;
        }

        private static void CapRequests()
        {
            Check((int)RequestOp.SetStandard == 13 && (int)RequestOp.SetHolder == 14, "SetStandard is op 13 and SetHolder op 14 (appended: the numbers are on the wire)");
            Check((int)RequestOp.SetWorldPvP == 12 && (int)RequestOp.DeleteTree == 11, "the ops before them are where they were");

            // SetStandard: the target, and the record's point (the admin's own position as their game reports it).
            Territory rec = CapPost(0, 0f, 0f, 20f);
            rec.HasStandard = true;
            rec.StandardX = 12.5f;
            rec.StandardZ = -3.25f;
            Protocol.Request set = Protocol.ReadRequest(Protocol.WriteRequest(41, RequestOp.SetStandard, rec, 9).Transmit());
            Check(set.Protocol == Protocol.Version && set.RequestId == 41 && set.Op == RequestOp.SetStandard && set.TargetId == 9 && set.Record != null && set.Record.HasStandard && set.Record.StandardX == 12.5f && set.Record.StandardZ == -3.25f,
                "SetStandard: target 9, the point in the record");
            Territory back = CapPost(0, 0f, 0f, 20f);
            Protocol.Request reset = Protocol.ReadRequest(Protocol.WriteRequest(42, RequestOp.SetStandard, back, 9).Transmit());
            Check(reset.Op == RequestOp.SetStandard && reset.Record != null && !reset.Record.HasStandard, "...a record with HasStandard false puts it back to the middle");

            // SetHolder: a NAME to resolve on the server, in the record - the ids are the server's to look up.
            Territory guild = CapPost(0, 0f, 0f, 20f);
            guild.HolderGuildName = "Ravens";
            Protocol.Request g = Protocol.ReadRequest(Protocol.WriteRequest(43, RequestOp.SetHolder, guild, 9).Transmit());
            Check(g.Op == RequestOp.SetHolder && g.TargetId == 9 && g.Record.HolderGuildName == "Ravens" && g.Record.HolderGuildId == 0 && g.Record.HolderPlayerName == "", "SetHolder by guild name: the name arrives, no id");
            Territory player = CapPost(0, 0f, 0f, 20f);
            player.HolderPlayerName = "Hild";
            Protocol.Request p = Protocol.ReadRequest(Protocol.WriteRequest(44, RequestOp.SetHolder, player, 9).Transmit());
            Check(p.Record.HolderPlayerName == "Hild" && p.Record.HolderGuildName == "" && p.Record.HolderPlayerId == 0L, "...by player name");
            Protocol.Request clear = Protocol.ReadRequest(Protocol.WriteRequest(45, RequestOp.SetHolder, CapPost(0, 0f, 0f, 20f), 9).Transmit());
            Check(clear.Record.HolderGuildName == "" && clear.Record.HolderPlayerName == "", "...both empty clears it");

            // A snapshot from a 0.6.x server (protocol 3, record 3): reads whole, with the world's rule after it.
            Territory old = Sample();
            var snap = new ZPackage();
            snap.Write(3);
            snap.Write(555L);
            snap.Write(9);
            snap.Write(1);
            snap.Write(1);
            snap.Write(CapV3Record(old));
            snap.Write(0);
            snap.Write((int)PvPRule.ForcedOn);
            Protocol.Snapshot s = Protocol.ReadSnapshot(snap.Transmit());
            Check(s != null && s.Protocol == 3 && s.Territories.Count == 1 && s.WorldPvP == PvPRule.ForcedOn && s.YouAreAdmin, "a protocol 3 snapshot reads whole");
            SameTerritory(old, s.Territories[0], "the territory in a protocol 3 snapshot");
            Check(!s.Territories[0].HasStandard && !s.Territories[0].IsHeld, "...with no capture state");

            // A request from a 0.6.x admin (protocol 3): the record is a version 3 one.
            var req = new ZPackage();
            req.Write(3);
            req.Write(7);
            req.Write((int)RequestOp.Update);
            req.Write(42);
            req.Write(true);
            req.Write(CapV3Record(old));
            req.Write(0);
            req.Write(0);
            req.Write(0);
            req.Write(0);
            Protocol.Request r = Protocol.ReadRequest(req.Transmit());
            Check(r != null && r.Protocol == 3 && r.Op == RequestOp.Update && r.TargetId == 42 && r.Record != null && !r.Record.HasStandard, "a protocol 3 request reads whole");
            SameTerritory(old, r.Record, "the record in a protocol 3 request");
        }

        // ─────────────────────────────────────────────────────────────
        // THE FILE
        // ─────────────────────────────────────────────────────────────

        private static readonly string[] CapKeys =
            { "standardX", "standardZ", "holderGuild", "holderGuildName", "holderPlayer", "holderPlayerName", "capturedUtc", "holderSeenUtc", "founded", "neutralUtc" };

        private static TerritoryJson.FileData CapOrdinaryFile()
        {
            Territory parent = Sample();
            parent.ExtraParts.Add(new TerritoryShape(TerritoryShapeKind.Square, 70f, 20f, 15f, 15f, 0f));
            Territory kid = Circle(43, 1234f, -987f, 5f, TerritoryFlags.BuildProtect);
            kid.ParentId = 42;
            kid.FollowFlags = Territory.KnownFlags & ~TerritoryFlags.BuildProtect;
            kid.Follow = TerritoryFollow.All & ~TerritoryFollow.PvP;
            kid.PvP = PvPRule.ForcedOn;
            var file = new TerritoryJson.FileData { WorldName = "Midgard", WorldUid = 42L, NextId = 50, WorldPvP = PvPRule.ForcedOn };
            file.Territories.Add(parent);
            file.Territories.Add(kid);
            file.Territories.Add(Circle(44, 5f, 6f, 7f, TerritoryFlags.NoMonsterSpawns));
            return file;
        }

        private static void CapFile()
        {
            Check(TerritoryJson.FileVersion == 9, "this build writes file version 9");

            // A file with no outposts carries none of the new keys and no flag name for them, so it is version 7's text but for the number.
            string plain = TerritoryJson.Write(CapOrdinaryFile());
            foreach (string key in CapKeys) Check(NetCount(plain, "\"" + key + "\"") == 0, $"a file with no outposts has no \"{key}\"");
            Check(NetCount(plain, "Capturable") == 0 && plain.Contains("\"version\": 9"), "...no Capturable, and says version 9");
            string asV7 = plain.Replace("\"version\": 9", "\"version\": 7");
            TerritoryJson.FileData v7 = TerritoryJson.Read(asV7);
            Check(v7.Version == 7 && !v7.FromNewerBuild && v7.Territories.Count == 3 && v7.WorldPvP == PvPRule.ForcedOn, "a version 7 file (0.6.x's) reads: not from a newer build, writable");
            Check(v7.Territories.All(t => !t.HasStandard && !t.IsHeld && !t.Founded && t.CapturedUtcTicks == 0L && t.HolderSeenUtcTicks == 0L && t.NeutralUtcTicks == 0L && !t.IsCapturable), "...every capture field at its default");
            SameTerritory(CapOrdinaryFile().Territories[0], v7.Territories[0], "a version 7 file's territory");
            Check(TerritoryJson.Write(v7) == plain, "saved again it is identical to what this build writes: the version number is the only difference from 0.6.x's text");
            Check(!TerritoryJson.Read("{ \"version\": 9 }").FromNewerBuild && TerritoryJson.Read("{ \"version\": 10 }").FromNewerBuild, "version 9 is this build's, 10 a newer one's");

            // An outpost: every key once, the rule by name.
            var file = new TerritoryJson.FileData { WorldName = "Midgard", WorldUid = 42L, NextId = 50 };
            Territory full = CapFull();
            file.Territories.Add(full);
            string json = TerritoryJson.Write(file);
            foreach (string key in CapKeys.Where(k => k != "holderPlayer" && k != "holderPlayerName"))
                Check(NetCount(json, "\"" + key + "\"") == 1, $"an outpost has \"{key}\" once");
            Check(NetCount(json, "\"holderPlayer\"") == 0 && NetCount(json, "\"holderPlayerName\"") == 0, "...and no player holder when a guild holds it");
            Check(NetCount(json, "\"Capturable\"") == 1 && json.Contains("\"founded\": true") && json.Contains("\"holderGuild\": 4242") && json.Contains("\"holderGuildName\": \"Wolves of Ymir\""), "the rule by name, founded: true, the guild by id and name");
            Check(json.Contains("\"capturedUtc\": " + (CapT0 + 123L).ToString(System.Globalization.CultureInfo.InvariantCulture)), "a time is written as the exact number of ticks");
            TerritoryJson.FileData back = TerritoryJson.Read(json);
            SameTerritory(full, back.Territories[0], "the outpost from the file");
            Territory o = back.Territories[0];
            Check(o.HasStandard && o.StandardX == 1230.5f && o.StandardZ == -990.25f && o.HolderGuildId == 4242 && o.HolderGuildName == "Wolves of Ymir" && o.HolderPlayerId == 0L &&
                  o.CapturedUtcTicks == CapT0 + 123L && o.HolderSeenUtcTicks == CapT0 + 456L && o.Founded && o.NeutralUtcTicks == CapT0 + 789L && o.IsCapturable, "every capture field comes back, ticks exact");
            Check(TerritoryJson.Write(back) == json, "write -> read -> write is stable");
            Territory kept = back.Territories[0].Clone();
            Check(kept.Sanitize(100000f), "the store's load of it");
            SameTerritory(full, kept, "the outpost, loaded as the store does");
            Check(kept.HasStandard && kept.HolderGuildName == "Wolves of Ymir" && kept.Founded, "...keeps everything");

            // A guildless player holder, and keys written only when set.
            Territory solo = CapPost(2, 0f, 0f, 20f);
            solo.SetHolder(CaptureSide.Player(-8888888888888L, "Hild"));
            var f2 = new TerritoryJson.FileData();
            f2.Territories.Add(solo);
            string j2 = TerritoryJson.Write(f2);
            Check(NetCount(j2, "\"holderPlayer\"") == 1 && NetCount(j2, "\"holderPlayerName\"") == 1 && NetCount(j2, "\"holderGuild\"") == 0 && NetCount(j2, "\"holderGuildName\"") == 0, "a player holder: its two keys, and not the guild's");
            Check(NetCount(j2, "\"standardX\"") == 0 && NetCount(j2, "\"standardZ\"") == 0 && NetCount(j2, "\"capturedUtc\"") == 0 && NetCount(j2, "\"holderSeenUtc\"") == 0 && NetCount(j2, "\"founded\"") == 0 && NetCount(j2, "\"neutralUtc\"") == 0,
                "...and nothing that is not set: no point, no times, not founded");
            Territory j2back = TerritoryJson.Read(j2).Territories[0];
            Check(j2back.HolderPlayerId == -8888888888888L && j2back.HolderPlayerName == "Hild" && !j2back.HasStandard && !j2back.Founded && j2back.IsCapturable, "a player holder with a negative 64-bit id reads back exactly");

            Territory bare = CapPost(3, 0f, 0f, 20f);
            var f3 = new TerritoryJson.FileData();
            f3.Territories.Add(bare);
            string j3 = TerritoryJson.Write(f3);
            foreach (string key in CapKeys) Check(NetCount(j3, "\"" + key + "\"") == 0, $"a neutral outpost with no placed point writes no \"{key}\"");
            Check(NetCount(j3, "\"Capturable\"") == 1, "...only the rule");

            // A zero point is a point when it is placed.
            Territory origin = CapPost(4, 0f, 0f, 20f);
            origin.HasStandard = true;
            var f4 = new TerritoryJson.FileData();
            f4.Territories.Add(origin);
            string j4 = TerritoryJson.Write(f4);
            Territory origBack = TerritoryJson.Read(j4).Territories[0];
            Check(NetCount(j4, "\"standardX\": 0") == 1 && origBack.HasStandard && origBack.StandardX == 0f && origBack.StandardZ == 0f,
                "a point placed exactly at the world's origin is written and read as placed, not as 'none'");

            // The version 7 text with an outpost's keys in it (a hand edit, or a rollback): this build reads them and says version 7 is not newer.
            TerritoryJson.FileData asOld = TerritoryJson.Read(json.Replace("\"version\": 9", "\"version\": 7"));
            Check(asOld.Version == 7 && !asOld.FromNewerBuild && asOld.Territories[0].HolderGuildId == 4242, "keys under an older version number are still read");
        }

        private static void CapFileHand()
        {
            // By hand: the rule in any case, a point, a guild and a time.
            TerritoryJson.FileData f = TerritoryJson.Read(@"{ ""version"": 8, ""territories"": [
  { ""id"": 1, ""name"": ""Post"", ""shape"": ""Circle"", ""x"": 100, ""z"": 50, ""halfX"": 30, ""flags"": [""capturable"", ""BuildProtect""],
    ""standardX"": 105.5, ""standardZ"": 52, ""holderGuild"": 3, ""holderGuildName"": ""Ravens"", ""capturedUtc"": 638700000000000000, ""founded"": true, ""holderGuilds"": 99 } ] }");
            Territory t = f.Territories[0];
            Check(t.IsCapturable && t.Has(TerritoryFlags.BuildProtect) && t.HasStandard && t.StandardX == 105.5f && t.StandardZ == 52f && t.HolderGuildId == 3 && t.HolderGuildName == "Ravens" &&
                  t.CapturedUtcTicks == CapT0 && t.Founded && t.HolderSeenUtcTicks == 0L && t.NeutralUtcTicks == 0L, "a hand-written outpost reads, the rule by any-case name; an unknown key beside the real ones is ignored");
            Check(t.Sanitize(100000f) && t.PvP == PvPRule.ForcedOn && t.IsHeld, "and loads as the war zone it is");

            // Refused, naming what is wrong.
            ExpectError(@"{ ""territories"": [ { ""id"": 1, ""standardX"": 5 } ] }", "standardZ", "a capture point with only an x");
            ExpectError(@"{ ""territories"": [ { ""id"": 1, ""standardZ"": 5 } ] }", "standardX", "a capture point with only a z");
            ExpectError(@"{ ""territories"": [ { ""id"": 1, ""standardX"": ""far"", ""standardZ"": 5 } ] }", "standardX", "a capture point that is text");
            ExpectError(@"{ ""territories"": [ { ""id"": 1, ""holderGuild"": ""Ravens"" } ] }", "holderGuild", "a guild id that is a name");
            ExpectError(@"{ ""territories"": [ { ""id"": 1, ""capturedUtc"": ""yesterday"" } ] }", "capturedUtc", "a time that is text");
            ExpectError(@"{ ""territories"": [ { ""id"": 1, ""standardX"": 1e999, ""standardZ"": 5 } ] }", "standardX", "a capture point too large for a number");
            Check(TerritoryJson.Read(@"{ ""territories"": [ { ""id"": 1, ""standardX"": null, ""standardZ"": null, ""holderGuild"": null, ""founded"": null } ] }").Territories[0].HasStandard == false, "nulls are 'not set'");

            // The store's clean-up of what a hand wrote: a bad point, a name with no id.
            TerritoryJson.FileData sloppy = TerritoryJson.Read(@"{ ""territories"": [
  { ""id"": 1, ""shape"": ""Circle"", ""x"": 0, ""z"": 0, ""halfX"": 10, ""flags"": [""Capturable"", ""StructureProtect"", ""BarrierKeepsOutVisitors""], ""standardX"": 500, ""standardZ"": 0, ""holderGuildName"": ""Ghosts"" } ] }");
            Territory s = sloppy.Territories[0];
            Check(s.Sanitize(100000f) && !s.HasStandard && s.HolderGuildName == "" && !s.IsHeld && (s.Flags & Territory.OutpostForbidden) == 0 && s.IsCapturable,
                "loaded: the point outside the circle is the middle, a holder name with no id is nobody, the two rules an outpost cannot have are cleared");
            WorldFileCheck.Report flagged = WorldFileCheck.Run(@"{ ""version"": 8, ""territories"": [
  { ""id"": 1, ""name"": ""P"", ""shape"": ""Circle"", ""x"": 0, ""z"": 0, ""halfX"": 10, ""flags"": [""Capturable"", ""StructureProtect""] } ] }", null);
            Check(flagged.Has("flags-dropped") && flagged.Findings.Any(x => x.Kind == "flags-dropped" && x.Text.Contains("Capturable")), "the file checker says the server clears StructureProtect on an outpost, and why");
            Check(!flagged.Has("unknown-key") && !flagged.Has("unknown-flag"), "...and knows Capturable and the capture keys");
            WorldFileCheck.Report keys = WorldFileCheck.Run(@"{ ""version"": 8, ""territories"": [
  { ""id"": 1, ""name"": ""P"", ""shape"": ""Circle"", ""x"": 0, ""z"": 0, ""halfX"": 10, ""flags"": [""Capturable""], ""standardX"": 1, ""standardZ"": 1, ""holderGuild"": 2, ""holderGuildName"": ""G"", ""holderPlayer"": 3, ""holderPlayerName"": ""H"",
    ""capturedUtc"": 5, ""holderSeenUtc"": 6, ""founded"": true, ""neutralUtc"": 7 } ] }", null);
            Check(!keys.Has("unknown-key"), "every capture key is one the checker knows");
            TerritoryIndex.Clear();
            WorldFileCheck.Report oldVersion = WorldFileCheck.Run(@"{ ""version"": 7, ""territories"": [ { ""id"": 1, ""name"": ""P"", ""shape"": ""Circle"", ""halfX"": 10, ""flags"": [""Capturable""] } ] }", null);
            Check(oldVersion.Findings.Any(x => x.Kind == "version" && x.Text.Contains("Capturable")), "a version 7 file with an outpost in it: told to write 8");
            TerritoryIndex.Clear();

            // A SUB-TERRITORY: the capture keys are never followed. Absent means not set - not "as the parent has it".
            TerritoryJson.FileData tree = TerritoryJson.Read(@"{ ""territories"": [
  { ""id"": 1, ""name"": ""Realm"", ""shape"": ""Circle"", ""x"": 0, ""z"": 0, ""halfX"": 500, ""flags"": [""BuildProtect""],
    ""standardX"": 10, ""standardZ"": 10, ""holderPlayer"": 777, ""holderPlayerName"": ""Stale"", ""capturedUtc"": 5, ""founded"": true },
  { ""id"": 2, ""name"": ""Town"", ""parent"": 1, ""shape"": ""Circle"", ""x"": 100, ""z"": 100, ""halfX"": 30 },
  { ""id"": 3, ""name"": ""Post"", ""parent"": 1, ""shape"": ""Circle"", ""x"": -100, ""z"": -100, ""halfX"": 30, ""flags"": { ""Capturable"": true },
    ""standardX"": -95, ""standardZ"": -95, ""holderGuild"": 8, ""holderGuildName"": ""Eagles"", ""holderSeenUtc"": 9 } ] }");
            Territory realm = tree.Territories[0], town = tree.Territories[1], post = tree.Territories[2];
            Check(town.ParentId == 1 && town.FollowFlags == Territory.KnownFlags && town.Follow == TerritoryFollow.All, "a sub-territory with no keys follows everything it may");
            Check(!town.HasStandard && town.StandardX == 0f && !town.IsHeld && town.HolderPlayerName == "" && town.CapturedUtcTicks == 0L && !town.Founded, "...and its capture keys are NOT the parent's: absent means not set");
            Territory effTown = Inheritance.Resolve(tree.Territories)[1];
            Check(!effTown.HasStandard && !effTown.IsHeld && !effTown.Founded && effTown.CapturedUtcTicks == 0L && !effTown.IsCapturable, "...and after resolving, still none of them");
            Check(post.IsCapturable && (post.FollowFlags & TerritoryFlags.Capturable) == 0 && post.HasStandard && post.StandardX == -95f && post.HolderGuildId == 8 && post.HolderGuildName == "Eagles" && post.HolderSeenUtcTicks == 9L,
                "a sub-territory that sets Capturable and its own keys has them, and does not follow the rule");
            Check(post.Sanitize(100000f) && post.PvP == PvPRule.ForcedOn && post.Follows(TerritoryFlags.BuildProtect), "it loads as a war zone and still follows the realm for building");
            Territory effPost = Inheritance.Resolve(new List<Territory> { realm, post })[1];
            Check(effPost.IsCapturable && effPost.HasStandard && effPost.HolderGuildId == 8 && (effPost.Flags & TerritoryFlags.BuildProtect) != 0 && effPost.PvP == PvPRule.ForcedOn,
                "resolved, it is an outpost with its own point and holder that still follows the realm for what it may");
            string again = TerritoryJson.Write(tree);
            TerritoryJson.FileData reread = TerritoryJson.Read(again);
            Check(!reread.Territories[1].HasStandard && !reread.Territories[1].IsHeld && reread.Territories[2].HolderGuildId == 8 && reread.Territories[2].IsCapturable, "written and read again, each keeps exactly its own");
            // The town's text carries none of the keys: its own object is only what it sets.
            Newtonsoft.Json.Linq.JArray list = (Newtonsoft.Json.Linq.JArray)Newtonsoft.Json.Linq.JObject.Parse(again)["territories"];
            Check(list[1]["standardX"] == null && list[1]["holderGuild"] == null && list[1]["founded"] == null, "a sub-territory with no outpost is written with none of the keys");
            Check(list[2]["flags"] is Newtonsoft.Json.Linq.JObject own && (bool)own["Capturable"] && list[2]["holderGuild"] != null && (int)list[2]["holderGuild"] == 8, "an outpost sub-territory is written with its own flags object and its own keys");

            // THE SELF-CHECK, which the server runs before its first save: it passes, and it notices every way an outpost can be lost.
            Check(TerritoryJson.RoundTripProblem() == "", $"the shipping self-check passes with an outpost in it [{TerritoryJson.RoundTripProblem()}]");
            TerritoryJson.FileData ReadOutpost(string text, Action<Territory> spoil)
            {
                TerritoryJson.FileData d = TerritoryJson.Read(text);
                spoil(d.Territories[2]);
                return d;
            }
            string P(Action<Territory> spoil) => TerritoryJson.RoundTripProblem(TerritoryJson.Write, text => ReadOutpost(text, spoil));
            Check(P(x => x.HasStandard = false) == "outpost: the capture point", "a reader that loses the capture point is caught");
            Check(P(x => x.StandardZ += 0.001f) == "outpost: the capture point", "...and one that nudges it");
            Check(P(x => x.HolderGuildId = 0) == "outpost: the holding guild", "...the holding guild's id");
            Check(P(x => x.HolderGuildName = "") == "outpost: the holding guild", "...its name");
            Check(P(x => x.HolderPlayerId = 0L) == "outpost: the holding player", "...the holding player's id");
            Check(P(x => x.HolderPlayerName = "") == "outpost: the holding player", "...its name");
            Check(P(x => x.CapturedUtcTicks = 0L) == "outpost: when it was taken and when its holders were seen", "...when it was taken");
            Check(P(x => x.HolderSeenUtcTicks += 1L) == "outpost: when it was taken and when its holders were seen", "...when its holders were seen, by one tick");
            Check(P(x => x.Founded = false) == "outpost: founded, and neutral since", "...whether it was founded");
            Check(P(x => x.NeutralUtcTicks = 0L) == "outpost: founded, and neutral since", "...since when it is neutral");
            Check(P(x => x.Flags &= ~TerritoryFlags.Capturable) == "outpost: its rules", "...the rule itself");
            Check(P(x => x.ParentId = 0) == "outpost: id/name/parent", "...its parent");
            Check(P(x => x.FollowFlags |= TerritoryFlags.Capturable) == "outpost: what it follows", "...and one that makes the rule followed");
            string leaked = TerritoryJson.RoundTripProblem(TerritoryJson.Write, text =>
            {
                TerritoryJson.FileData d = TerritoryJson.Read(text);
                d.Territories[1].HolderGuildId = 5;   // a reader that hands a sub-territory somebody's holder
                return d;
            });
            Check(leaked == "outpost: a territory that is not one gained capture fields", $"a reader that gives a territory that is no outpost a holder is caught [{leaked}]");
            string leakedPoint = TerritoryJson.RoundTripProblem(TerritoryJson.Write, text =>
            {
                TerritoryJson.FileData d = TerritoryJson.Read(text);
                d.Territories[0].HasStandard = true;
                return d;
            });
            Check(leakedPoint == "outpost: a territory that is not one gained capture fields", "...or a point");
            string unwritten = TerritoryJson.RoundTripProblem(fd =>
            {
                var copy = new TerritoryJson.FileData { WorldName = fd.WorldName, WorldUid = fd.WorldUid, NextId = fd.NextId, WorldPvP = fd.WorldPvP };
                foreach (Territory x in fd.Territories)
                {
                    Territory c = x.Clone();
                    c.HasStandard = false;
                    c.StandardX = 0f;
                    c.StandardZ = 0f;
                    c.SetHolder(CaptureSide.None);
                    c.CapturedUtcTicks = 0L;
                    c.HolderSeenUtcTicks = 0L;
                    c.Founded = false;
                    c.NeutralUtcTicks = 0L;
                    copy.Territories.Add(c);
                }
                return TerritoryJson.Write(copy);
            }, TerritoryJson.Read);
            Check(unwritten == "outpost: the capture point", $"a writer that never writes the capture keys - a 0.6.x server's save - is caught [{unwritten}]");
        }

        // ─────────────────────────────────────────────────────────────
        // SUPPLY
        // ─────────────────────────────────────────────────────────────

        private static string CapItems(List<SupplyItem> items) => string.Join(",", items.Select(i => i.Prefab + ":" + i.Count));

        private static void CapSupply()
        {
            // The defaults the config ships with read whole.
            List<SupplyItem> items = SupplyMath.ParseItems(SupplyMath.DefaultItems);
            Check(SupplyMath.DefaultItems == "Wood:10,Stone:5,Resin:4" && CapItems(items) == "Wood:10,Stone:5,Resin:4", "SupplyItems' default: wood, stone, resin, in order");
            Dictionary<string, List<SupplyItem>> biomes = SupplyMath.ParseBiomeItems(SupplyMath.DefaultBiomeItems);
            Check(biomes.Count == 7, $"SupplyBiomeItems' default has seven biomes (got {biomes.Count})");
            Check(CapItems(SupplyMath.ItemsFor(biomes, "Meadows")) == "RawMeat:2,Honey:1", "Meadows");
            Check(CapItems(SupplyMath.ItemsFor(biomes, "BlackForest")) == "CopperOre:2,TinOre:2", "BlackForest");
            Check(CapItems(SupplyMath.ItemsFor(biomes, "Swamp")) == "IronScrap:2", "Swamp");
            Check(CapItems(SupplyMath.ItemsFor(biomes, "Mountain")) == "SilverOre:1,Obsidian:2", "Mountain");
            Check(CapItems(SupplyMath.ItemsFor(biomes, "Plains")) == "Barley:4,Flax:2", "Plains");
            Check(CapItems(SupplyMath.ItemsFor(biomes, "Mistlands")) == "BlackMarble:3,Sap:1", "Mistlands");
            Check(CapItems(SupplyMath.ItemsFor(biomes, "AshLands")) == "FlametalOreNew:1,Grausten:3", "AshLands");
            Check(SupplyMath.DefaultBiomeItems.Split(';').Length == 7 && SupplyMath.DefaultBiomeItems.Split(';').All(e => e.Contains('=')), "...nothing in the default text was dropped on the way in");

            // Case and place in the lookup.
            Check(CapItems(SupplyMath.ItemsFor(biomes, "blackforest")) == "CopperOre:2,TinOre:2" && CapItems(SupplyMath.ItemsFor(biomes, "ASHLANDS")) == "FlametalOreNew:1,Grausten:3", "biome names match in any case");
            Check(SupplyMath.ItemsFor(biomes, "DeepNorth").Count == 0 && SupplyMath.ItemsFor(biomes, "").Count == 0 && SupplyMath.ItemsFor(biomes, null).Count == 0 && SupplyMath.ItemsFor(null, "Meadows").Count == 0, "a biome with no entry, no name or no map adds nothing");

            // Spaces, case of the prefab (kept as written), repeats.
            Check(CapItems(SupplyMath.ParseItems("  Wood : 10 ,\tStone:5 ,Wood:3")) == "Wood:10,Stone:5,Wood:3", "spaces are ignored; a prefab listed twice is two entries, in order, as written");
            Check(CapItems(SupplyMath.ParseItems("wood:1,STONE:2")) == "wood:1,STONE:2", "the prefab's case is kept: the server looks it up");
            Check(CapItems(SupplyMath.ParseItems("Fir_Wood:2,Item-1.5:3")) == "Fir_Wood:2,Item-1.5:3", "letters, digits, underscore, hyphen and dot are a prefab name");

            // Bad entries: skipped, the rest still read. One check per way to be wrong.
            string[] bad =
            {
                "", " ", "Wood", "Wood:", ":5", "Wood:abc", "Wood:1.5", "Wood:-3", "Wood:+3", "Wood:0", "Wood:1e3", "Wo od:5", "Wood:5:6", "Wood=5", "Wood;5",
                "Wo<od>:5", "Wood:99999999999999999999", "$Wood:5", "Wood :", ",", ",,,", ":", "::", "Wood:٣"
            };
            foreach (string entry in bad)
                Check(CapItems(SupplyMath.ParseItems("Stone:5," + entry + ",Resin:4")) == "Stone:5,Resin:4", $"the bad entry '{entry}' is skipped and its neighbours still count");
            Check(CapItems(SupplyMath.ParseItems("Wood:10,,Stone,Resin:abc,:5,Iron:-3,Tin:0, Barley : 4 ,Cop per:3,A:1:2")) == "Wood:10,Barley:4", "a list full of slips keeps only what can be read");
            Check(SupplyMath.ParseItems(null).Count == 0 && SupplyMath.ParseItems("").Count == 0 && SupplyMath.ParseItems("   ").Count == 0 && SupplyMath.ParseItems("nothing here").Count == 0, "null, empty and nothing readable are an empty list");
            Check(CapItems(SupplyMath.ParseItems("Wood:1000,Stone:1001,Resin:5000")) == "Wood:1000,Stone:1000,Resin:1000", "a count above the most one entry may give is cut to it");
            Check(SupplyMath.MaxCount == 1000, "(that most is 1000)");
            Check(CapItems(SupplyMath.ParseItems("Wood:2147483647")) == "Wood:1000", "the largest whole number is cut too");

            // The biome list.
            Dictionary<string, List<SupplyItem>> messy = SupplyMath.ParseBiomeItems("Meadows=Wood:1;;=Stone:2;Swamp;Plains=;Mountain=Bad,Iron:2; meadows = Honey:1 ;Mist lands=Sap:1;Ash=Wood:1=Stone:2;BlackForest=Wood:x");
            Check(messy.Count == 2 && messy.ContainsKey("Meadows") && messy.ContainsKey("Mountain"), $"only the two biomes with something readable are kept (got {string.Join(",", messy.Keys)})");
            Check(CapItems(messy["Meadows"]) == "Wood:1,Honey:1", "a biome written twice (in another case) has both lists, in order");
            Check(CapItems(messy["Mountain"]) == "Iron:2", "a bad item inside a biome is skipped, the good one stays");
            Check(SupplyMath.ParseBiomeItems(null).Count == 0 && SupplyMath.ParseBiomeItems("").Count == 0 && SupplyMath.ParseBiomeItems("junk").Count == 0 && SupplyMath.ParseBiomeItems(";;;").Count == 0, "null, empty and junk are an empty map");
            Check(SupplyMath.ParseBiomeItems("Meadows=Wood:1").ContainsKey("MEADOWS"), "the map itself compares keys without regard to case");

            // Whatever is typed, nothing throws.
            string[] nasty =
            {
                null, "", "=", ";", ",", ":", "=:;,", "\0", "\n\n", new string('x', 100000), new string(',', 5000), "A:" + new string('9', 5000), "\u0001\u0002:5", "Wood:5;Stone:5", "=;=;=;", "a=b=c=d", ":::;;;===,,,"
            };
            int thrown = 0;
            foreach (string text in nasty)
            {
                try
                {
                    SupplyMath.ParseItems(text);
                    SupplyMath.ParseBiomeItems(text);
                    SupplyMath.ItemsFor(SupplyMath.ParseBiomeItems(text), text);
                }
                catch (Exception)
                {
                    thrown++;
                }
            }
            Check(thrown == 0, $"{nasty.Length} strings that are not lists: none threw ({thrown} did)");
        }
    }
}
