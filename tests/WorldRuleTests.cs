using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TerroritySmellatory.Tests
{
    // 0.6.0: the world's own PvP rule (Core/WorldSettings.cs) - what is in force where, how it travels (the end of a snapshot,
    // a request's Value) and how the world's file holds it ("worldPvp").
    internal static partial class Program
    {
        static partial void WorldGroups()
        {
            Run("world: the rule in force - a territory's own rule wins, the world's fills in where it sets none", WorldEffective);
            Run("world: a war world with a safe-haven town, and a safe world with an arena - on the real index", WorldTowns);
            Run("world: a sub-territory follows its parent's PvP first, and the world only when the parent sets none", WorldSubTerritories);
            Run("world: the banner names the rule in force - the notch and the entry line of a territory that leaves PvP alone", WorldBanner);
            Run("world: the words an admin types, the sentences shown, and values this build does not know", WorldWords);
            Run("wire: a snapshot carries the world's rule LAST, and one from an older server reads as Unchanged", WorldWireSnapshot);
            Run("wire: a request carries its value LAST, and one from an older sender reads as 0", WorldWireRequest);
            Run("file: worldPvp round-trips, is written only when the world forces something, and is absent from every older file", WorldFile);
            Run("file: worldPvp by name in any case or by number; a number that is no rule is refused", WorldFileHandWritten);
            Run("file: version 8 (0.7.0), and the self-check notices a writer that loses the world's rule", WorldFileVersion);
            Run("check: the file checker names the world's rule, what is in force at a spot, and keeps it through --link", WorldFileChecker);
        }

        private static Territory WorldPlace(int id, string name, float x, float half, PvPRule pvp)
        {
            return new Territory
            {
                Id = id,
                Name = name,
                Kind = TerritoryShapeKind.Circle,
                X = x,
                Z = 0f,
                HalfX = half,
                HalfZ = half,
                PvP = pvp
            };
        }

        private static void WorldEffective()
        {
            var worlds = new[] { PvPRule.Unchanged, PvPRule.ForcedOff, PvPRule.ForcedOn };

            // Open country is the world's rule, whatever it is.
            foreach (PvPRule world in worlds)
                Check(WorldSettings.EffectivePvP(null, world) == world, $"open country in a {world} world is {world}");

            // A territory that sets a rule keeps it in every world; one that sets none is under the world's.
            foreach (PvPRule world in worlds)
            {
                Check(WorldSettings.EffectivePvP(WorldPlace(1, "Haven", 0f, 10f, PvPRule.ForcedOff), world) == PvPRule.ForcedOff, $"a Forced-off territory in a {world} world stays off");
                Check(WorldSettings.EffectivePvP(WorldPlace(2, "Arena", 0f, 10f, PvPRule.ForcedOn), world) == PvPRule.ForcedOn, $"a Forced-on territory in a {world} world stays on");
                Check(WorldSettings.EffectivePvP(WorldPlace(3, "Plot", 0f, 10f, PvPRule.Unchanged), world) == world, $"a territory that leaves PvP alone in a {world} world is {world}");
            }

            // The game's own copy: set by the server's list, cleared with the session, and what the one-argument form reads.
            WorldSettings.Reset();
            Check(WorldSettings.PvP == PvPRule.Unchanged && WorldSettings.EffectivePvP(null) == PvPRule.Unchanged, "before the server has spoken, nothing is forced");
            WorldSettings.Set(PvPRule.ForcedOn);
            Check(WorldSettings.PvP == PvPRule.ForcedOn && WorldSettings.EffectivePvP(null) == PvPRule.ForcedOn, "Set is what open country then reads");
            Check(WorldSettings.EffectivePvP(WorldPlace(1, "Haven", 0f, 10f, PvPRule.ForcedOff)) == PvPRule.ForcedOff, "...and a safe haven still reads its own");
            WorldSettings.Set((PvPRule)77);
            Check(WorldSettings.PvP == PvPRule.Unchanged, "a rule this build does not know forces nothing");
            WorldSettings.Set(PvPRule.ForcedOff);
            WorldSettings.Reset();
            Check(WorldSettings.PvP == PvPRule.Unchanged, "Reset: nothing of the last world's rule stays");
        }

        private static void WorldTowns()
        {
            // A war world: a town that forces PvP off (the safe haven), a base that only protects building, open sea between.
            Territory town = WorldPlace(1, "Hrafnborg", 0f, 50f, PvPRule.ForcedOff);
            Territory baseOnly = WorldPlace(2, "Plot", 500f, 20f, PvPRule.Unchanged);
            TerritoryIndex.Set(new[] { town, baseOnly });
            try
            {
                PvPRule At(float x, PvPRule world) => WorldSettings.EffectivePvP(TerritoryIndex.GoverningAt(new Vector3(x, 0f, 0f)), world);

                Check(At(0f, PvPRule.ForcedOn) == PvPRule.ForcedOff, "war world: inside the town PvP is off");
                Check(At(49f, PvPRule.ForcedOn) == PvPRule.ForcedOff, "war world: off up to the town's edge");
                Check(At(51f, PvPRule.ForcedOn) == PvPRule.ForcedOn, "war world: on one step outside it");
                Check(At(250f, PvPRule.ForcedOn) == PvPRule.ForcedOn, "war world: on in open country");
                Check(At(500f, PvPRule.ForcedOn) == PvPRule.ForcedOn, "war world: on in a territory that only protects building - no safe haven by accident");

                Check(At(0f, PvPRule.Unchanged) == PvPRule.ForcedOff && At(250f, PvPRule.Unchanged) == PvPRule.Unchanged && At(500f, PvPRule.Unchanged) == PvPRule.Unchanged,
                    "no world rule: exactly as 0.5.x - the town off, everywhere else the player's own toggle");

                // A safe world with an arena: the mirror image.
                Territory arena = WorldPlace(3, "Arena", 0f, 30f, PvPRule.ForcedOn);
                TerritoryIndex.Set(new[] { arena, baseOnly });
                Check(At(0f, PvPRule.ForcedOff) == PvPRule.ForcedOn, "safe world: on inside the arena");
                Check(At(100f, PvPRule.ForcedOff) == PvPRule.ForcedOff && At(500f, PvPRule.ForcedOff) == PvPRule.ForcedOff, "safe world: off in open country and in the plot");
            }
            finally
            {
                TerritoryIndex.Clear();
            }
        }

        private static void WorldSubTerritories()
        {
            // A continent that forces PvP on, a town inside that follows it for PvP, and one that sets its own.
            Territory continent = WorldPlace(1, "Felucca", 0f, 1000f, PvPRule.ForcedOn);
            Territory follower = WorldPlace(2, "Camp", 0f, 20f, PvPRule.Unchanged);
            follower.ParentId = 1;
            follower.Follow = TerritoryFollow.PvP;
            Territory haven = WorldPlace(3, "Haven", 200f, 20f, PvPRule.ForcedOff);
            haven.ParentId = 1;

            List<Territory> resolved = Inheritance.Resolve(new List<Territory> { continent, follower, haven });
            Territory camp = resolved.First(t => t.Id == 2);
            Territory safe = resolved.First(t => t.Id == 3);
            Check(camp.PvP == PvPRule.ForcedOn, "a follower's effective rule is its parent's");
            Check(WorldSettings.EffectivePvP(camp, PvPRule.ForcedOff) == PvPRule.ForcedOn, "...which stands against the world's rule: the parent set it");
            Check(WorldSettings.EffectivePvP(safe, PvPRule.ForcedOn) == PvPRule.ForcedOff, "a sub-territory with its own Forced off is a safe haven in a war world");

            // The parent sets none: the follower gets none from it, so the world's rule is what is left.
            continent.PvP = PvPRule.Unchanged;
            resolved = Inheritance.Resolve(new List<Territory> { continent, follower, haven });
            camp = resolved.First(t => t.Id == 2);
            Check(camp.PvP == PvPRule.Unchanged, "a follower of a parent that sets no rule has none");
            Check(WorldSettings.EffectivePvP(camp, PvPRule.ForcedOn) == PvPRule.ForcedOn, "...so the world's rule is in force there");
            Check(WorldSettings.EffectivePvP(camp, PvPRule.Unchanged) == PvPRule.Unchanged, "...and with no world rule, the player's own toggle");
        }

        private static void WorldBanner()
        {
            Territory plot = WorldPlace(1, "Plot", 0f, 10f, PvPRule.Unchanged);
            Territory haven = WorldPlace(2, "Haven", 0f, 10f, PvPRule.ForcedOff);

            // Presence hands the banner the rule in force (WorldSettings.EffectivePvP), not the territory's own.
            Check(BannerNotch.For(WorldSettings.EffectivePvP(plot, PvPRule.ForcedOn)) == NotchMark.On, "war world: a territory that leaves PvP alone wears the red notch");
            Check(BannerNotch.For(WorldSettings.EffectivePvP(plot, PvPRule.ForcedOff)) == NotchMark.Off, "safe world: it wears the green one");
            Check(BannerNotch.For(WorldSettings.EffectivePvP(plot, PvPRule.Unchanged)) == NotchMark.None, "no world rule: none, as before");
            Check(BannerNotch.For(WorldSettings.EffectivePvP(haven, PvPRule.ForcedOn)) == NotchMark.Off, "war world: the safe haven wears green");

            Check(BannerNotch.EntryLine(WorldSettings.EffectivePvP(plot, PvPRule.ForcedOn), null) == true, "war world: its entry line names PvP on although nothing changed on the way in");
            Check(BannerNotch.EntryLine(WorldSettings.EffectivePvP(haven, PvPRule.ForcedOn), false) == false, "war world: the haven's entry names PvP off");
            Check(BannerNotch.EntryLine(WorldSettings.EffectivePvP(plot, PvPRule.Unchanged), null) == null, "no world rule: no PvP line, as before");
        }

        private static void WorldWords()
        {
            foreach (string word in new[] { "on", "ON", " ForcedOn ", "forced-on", "war" })
                Check(WorldSettings.TryParsePvP(word, out PvPRule r) && r == PvPRule.ForcedOn, $"'{word}' is Forced on");
            foreach (string word in new[] { "off", "Off", "forcedoff", "forced-off", "safe" })
                Check(WorldSettings.TryParsePvP(word, out PvPRule r) && r == PvPRule.ForcedOff, $"'{word}' is Forced off");
            foreach (string word in new[] { "choose", "choice", "free", "players", "Unchanged", "none" })
                Check(WorldSettings.TryParsePvP(word, out PvPRule r) && r == PvPRule.Unchanged, $"'{word}' is Players choose");
            foreach (string word in new[] { "", null, "maybe", "1", "onn", "true" })
                Check(!WorldSettings.TryParsePvP(word, out PvPRule r) && r == PvPRule.Unchanged, $"'{word ?? "(null)"}' is no rule, and nothing is set");

            Check(WorldSettings.Clean(PvPRule.ForcedOn) == PvPRule.ForcedOn && WorldSettings.Clean(PvPRule.ForcedOff) == PvPRule.ForcedOff &&
                  WorldSettings.Clean((PvPRule)3) == PvPRule.Unchanged && WorldSettings.Clean((PvPRule)(-1)) == PvPRule.Unchanged,
                "Clean keeps the rules this build knows and turns anything else into Unchanged");
            Check(WorldSettings.EffectivePvP(null, (PvPRule)9) == PvPRule.Unchanged, "an unknown world rule forces nothing in open country");

            string on = WorldSettings.DescribePvP(PvPRule.ForcedOn), off = WorldSettings.DescribePvP(PvPRule.ForcedOff), free = WorldSettings.DescribePvP(PvPRule.Unchanged);
            Check(on.Contains("forced on") && off.Contains("forced off") && free.Contains("choose") && on != off && off != free, "three different sentences, each naming its rule");

            Check(WorldSettings.InheritedLine(PvPRule.Unchanged, PvPRule.ForcedOn) == "PvP: forced on (the world's rule)", "a territory with no rule in a war world: one line");
            Check(WorldSettings.InheritedLine(PvPRule.Unchanged, PvPRule.ForcedOff) == "PvP: forced off (the world's rule)", "...and in a safe world");
            Check(WorldSettings.InheritedLine(PvPRule.Unchanged, PvPRule.Unchanged) == null, "no world rule: no line");
            Check(WorldSettings.InheritedLine(PvPRule.ForcedOff, PvPRule.ForcedOn) == null && WorldSettings.InheritedLine(PvPRule.ForcedOn, PvPRule.ForcedOff) == null,
                "a territory with its own rule says so itself (FeatureLines): no second line");
        }

        private static void WorldWireSnapshot()
        {
            Check(Protocol.Version == 4, "protocol 4 (0.7.0's outposts; the world's rule came in protocol 3 and is still where it was)");

            foreach (PvPRule rule in new[] { PvPRule.Unchanged, PvPRule.ForcedOff, PvPRule.ForcedOn })
            {
                var roster = new List<TerritoryMember> { new TerritoryMember(5, "Eir") };
                Protocol.Snapshot s = Protocol.ReadSnapshot(Protocol.WriteSnapshot(777L, 3, true, false, new[] { Sample() }, roster, rule).Transmit());
                Check(s.WorldPvP == rule && s.Territories.Count == 1 && s.OnlinePlayers.Count == 1 && s.YouAreAdmin, $"a snapshot with the world at {rule}, and everything before it intact");
            }
            Check(Protocol.ReadSnapshot(Protocol.WriteSnapshot(1L, 1, false, false, Array.Empty<Territory>(), null).Transmit()).WorldPvP == PvPRule.Unchanged,
                "a snapshot written without a rule says Unchanged");

            // LAST: everything a 0.5.x reader reads comes first and is byte for byte what it was (but for the protocol number), so
            // that reader - which stops after the roster - is on familiar ground to its last byte.
            byte[] now = Protocol.WriteSnapshot(555L, 9, true, true, Array.Empty<Territory>(), null, PvPRule.ForcedOn).GetArray();
            var old = new ZPackage();
            old.Write(Protocol.Version);   // the protocol number the new writer puts first
            old.Write(555L);    // world uid
            old.Write(9);       // revision
            old.Write(3);       // flags: admin | bypass
            old.Write(0);       // no territories
            old.Write(0);       // no roster
            byte[] head = old.GetArray();
            Check(now.Length == head.Length + 4 && now.Take(head.Length).SequenceEqual(head), "the rule is the last four bytes; everything before is the protocol 2 layout");
            Check(BitConverter.ToInt32(now, now.Length - 4) == (int)PvPRule.ForcedOn, "...and they hold the rule");

            // An OLDER server (protocol 2) sends nothing after the roster: Unchanged, and no read past the end.
            var from05 = new ZPackage();
            from05.Write(2);
            from05.Write(555L);
            from05.Write(9);
            from05.Write(1);
            from05.Write(0);
            from05.Write(0);
            Protocol.Snapshot before = Protocol.ReadSnapshot(from05.Transmit());
            Check(before != null && before.Protocol == 2 && before.WorldPvP == PvPRule.Unchanged && before.YouAreAdmin, "a 0.5.x server's snapshot reads whole, with no world rule");

            // A LATER build's rule this one does not know: the list still reads, and nothing is forced.
            var future = new ZPackage();
            future.Write(3);
            future.Write(1L);
            future.Write(1);
            future.Write(0);
            future.Write(0);
            future.Write(0);
            future.Write(41);
            Check(Protocol.ReadSnapshot(future.Transmit()).WorldPvP == PvPRule.Unchanged, "an unknown rule number reads as Unchanged, not as a refused list");
        }

        private static void WorldWireRequest()
        {
            Check((int)RequestOp.SetWorldPvP == 12, "SetWorldPvP is op 12 (appended: the numbers are on the wire)");

            Protocol.Request r = Protocol.ReadRequest(Protocol.WriteRequest(31, RequestOp.SetWorldPvP, null, 0, value: (int)PvPRule.ForcedOn).Transmit());
            Check(r.Protocol == Protocol.Version && r.RequestId == 31 && r.Op == RequestOp.SetWorldPvP && r.Record == null && r.TargetId == 0 && r.Value == (int)PvPRule.ForcedOn,
                "a world-rule request: no territory, the rule in Value");

            Protocol.Request off = Protocol.ReadRequest(Protocol.WriteRequest(32, RequestOp.SetWorldPvP, null, 0, value: (int)PvPRule.ForcedOff).Transmit());
            Check(off.Value == (int)PvPRule.ForcedOff, "...and Forced off");

            // The older fields are where they were: a full request still reads, with its value after them.
            Protocol.Request full = Protocol.ReadRequest(Protocol.WriteRequest(33, RequestOp.SplitPart, Sample(), 5, otherId: 6, part: 2, baseRevision: 17, value: 99).Transmit());
            Check(full.TargetId == 5 && full.OtherId == 6 && full.Part == 2 && full.BaseRevision == 17 && full.Value == 99 && full.Record != null, "every field of a full request, the value last");
            Check(Protocol.ReadRequest(Protocol.WriteRequest(34, RequestOp.Delete, null, 42).Transmit()).Value == 0, "a request written without a value carries 0");

            // A protocol 2 sender (0.5.x) writes no value: 0, and no read past the end.
            var old = new ZPackage();
            old.Write(2);
            old.Write(35);
            old.Write((int)RequestOp.Delete);
            old.Write(42);
            old.Write(false);
            old.Write(0);
            old.Write(0);
            old.Write(0);
            Protocol.Request p2 = Protocol.ReadRequest(old.Transmit());
            Check(p2 != null && p2.Protocol == 2 && p2.Op == RequestOp.Delete && p2.TargetId == 42 && p2.Value == 0, "a 0.5.x request reads whole, value 0");
        }

        private static void WorldFile()
        {
            foreach (PvPRule rule in new[] { PvPRule.Unchanged, PvPRule.ForcedOff, PvPRule.ForcedOn })
            {
                var file = new TerritoryJson.FileData { WorldName = "w", WorldUid = 5L, NextId = 43, WorldPvP = rule };
                file.Territories.Add(Sample());
                string json = TerritoryJson.Write(file);
                if (rule == PvPRule.Unchanged) Check(!json.Contains("worldPvp"), "Unchanged is left out: a world without a rule is written as 0.5.x wrote it");
                else Check(json.Contains($"\"worldPvp\": \"{rule}\""), $"written by name: \"worldPvp\": \"{rule}\"");
                TerritoryJson.FileData back = TerritoryJson.Read(json);
                Check(back.WorldPvP == rule && back.Territories.Count == 1 && back.NextId == 43, $"{rule} comes back, with the territories");
                SameTerritory(Sample(), back.Territories[0], $"the territory beside a {rule} world rule");
            }

            // Where it sits: with the file's own header, before the territories, so a hand editor finds it at the top.
            string text = TerritoryJson.Write(new TerritoryJson.FileData { WorldName = "w", NextId = 1, WorldPvP = PvPRule.ForcedOn });
            Check(text.IndexOf("\"nextId\"", StringComparison.Ordinal) < text.IndexOf("\"worldPvp\"", StringComparison.Ordinal) &&
                  text.IndexOf("\"worldPvp\"", StringComparison.Ordinal) < text.IndexOf("\"territories\"", StringComparison.Ordinal), "after nextId, before territories");

            // Every file from before 0.6.0 has no such key: Unchanged, so it loads to exactly what it did.
            TerritoryJson.FileData older = TerritoryJson.Read("{ \"version\": 6, \"worldName\": \"old\", \"nextId\": 3, \"territories\": [ { \"id\": 2, \"pvp\": \"ForcedOff\" } ] }");
            Check(older.WorldPvP == PvPRule.Unchanged && older.Version == 6 && !older.FromNewerBuild && older.Territories[0].PvP == PvPRule.ForcedOff, "a version 6 file: no world rule, writable, its territory's rule as written");
            Check(TerritoryJson.Read("{ }").WorldPvP == PvPRule.Unchanged, "an empty object: Unchanged");
        }

        private static void WorldFileHandWritten()
        {
            Check(TerritoryJson.Read("{ \"worldPvp\": \"forcedon\" }").WorldPvP == PvPRule.ForcedOn, "a name in lower case");
            Check(TerritoryJson.Read("{ \"worldPvp\": \"FORCEDOFF\" }").WorldPvP == PvPRule.ForcedOff, "a name in capitals");
            Check(TerritoryJson.Read("{ \"worldPvp\": 2 }").WorldPvP == PvPRule.ForcedOn, "the number 2");
            Check(TerritoryJson.Read("{ \"worldPvp\": 1 }").WorldPvP == PvPRule.ForcedOff, "the number 1");
            Check(TerritoryJson.Read("{ \"worldPvp\": 0 }").WorldPvP == PvPRule.Unchanged, "the number 0");
            Check(TerritoryJson.Read("{ \"worldPvp\": null }").WorldPvP == PvPRule.Unchanged, "null is Unchanged");

            // The world's rule and a territory's are independent keys: each is read where it is written.
            TerritoryJson.FileData f = TerritoryJson.Read("{ \"worldPvp\": \"ForcedOn\", \"territories\": [ { \"id\": 1, \"pvp\": \"ForcedOff\" }, { \"id\": 2 } ] }");
            Check(f.WorldPvP == PvPRule.ForcedOn && f.Territories[0].PvP == PvPRule.ForcedOff && f.Territories[1].PvP == PvPRule.Unchanged, "a war world, a safe haven, and a territory that says nothing");
            Check(WorldSettings.EffectivePvP(f.Territories[0], f.WorldPvP) == PvPRule.ForcedOff && WorldSettings.EffectivePvP(f.Territories[1], f.WorldPvP) == PvPRule.ForcedOn,
                "...in force: off in the haven, on in the other");

            // Refused, so a reload keeps the rule in force instead of quietly switching a war world off (TerritoryStore.Load).
            ExpectError("{ \"worldPvp\": 7 }", "worldPvp", "a number that is no rule");
            ExpectError("{ \"worldPvp\": -1 }", "worldPvp", "a negative number");
            ExpectError("{ \"worldPvp\": \"sometimes\" }", "worldPvp", "a word that is no rule");
            ExpectError("{ \"worldPvp\": [\"ForcedOn\"] }", "worldPvp", "a list where a rule belongs");
        }

        private static void WorldFileVersion()
        {
            Check(TerritoryJson.FileVersion == 9, "this build writes file version 9");
            Check(TerritoryJson.Write(new TerritoryJson.FileData()).Contains("\"version\": 9"), "...and says so in the file");
            Check(!TerritoryJson.Read("{ \"version\": 9 }").FromNewerBuild && TerritoryJson.Read("{ \"version\": 10 }").FromNewerBuild, "version 9 is this build's, version 10 a newer one's");

            Check(TerritoryJson.RoundTripProblem() == "", $"the shipping self-check passes [{TerritoryJson.RoundTripProblem()}]");

            // A writer that loses the world's rule, and a reader that does: the self-check the server runs before its first save names it.
            string lostOnWrite = TerritoryJson.RoundTripProblem(f =>
            {
                var copy = new TerritoryJson.FileData { WorldName = f.WorldName, WorldUid = f.WorldUid, NextId = f.NextId, Territories = f.Territories };
                return TerritoryJson.Write(copy);
            }, TerritoryJson.Read);
            Check(lostOnWrite == "the world's PvP rule", $"a writer that drops it is caught [{lostOnWrite}]");

            string lostOnRead = TerritoryJson.RoundTripProblem(TerritoryJson.Write, json =>
            {
                TerritoryJson.FileData f = TerritoryJson.Read(json);
                f.WorldPvP = PvPRule.Unchanged;
                return f;
            });
            Check(lostOnRead == "the world's PvP rule", $"a reader that drops it is caught [{lostOnRead}]");
        }

        private static void WorldFileChecker()
        {
            const string war = @"{
  ""version"": 7, ""worldName"": ""war"", ""nextId"": 4, ""worldPvp"": ""ForcedOn"",
  ""territories"": [
    { ""id"": 1, ""name"": ""Haven"", ""shape"": ""Circle"", ""x"": 0, ""y"": 30, ""z"": 0, ""halfX"": 50, ""halfZ"": 50, ""pvp"": ""ForcedOff"", ""flags"": [""ShowOnMap""] },
    { ""id"": 2, ""name"": ""Plot"", ""shape"": ""Circle"", ""x"": 500, ""y"": 30, ""z"": 0, ""halfX"": 20, ""halfZ"": 20, ""flags"": [""BuildProtect""] }
  ]
}";
            try
            {
                var probes = new[] { new Vector3(0f, 0f, 0f), new Vector3(500f, 0f, 0f), new Vector3(250f, 0f, 0f) };
                WorldFileCheck.Report r = WorldFileCheck.Run(war, probes);
                Check(r.Ok, $"a war world with a haven checks clean [{string.Join(" | ", r.Findings.Select(f => f.Text))}]");
                Check(r.Header.Any(h => h.Contains("world PvP rule: ForcedOn")), "the header names the world's rule");
                Check(!r.Has("unknown-key"), "\"worldPvp\" is a key the checker knows");
                Check(r.Probes.Count == 3 && r.Probes[0].Contains("'Haven'") && r.Probes[0].EndsWith("PvP in force: ForcedOff", StringComparison.Ordinal), $"in the haven: off [{r.Probes.FirstOrDefault()}]");
                Check(r.Probes[1].Contains("'Plot'") && r.Probes[1].EndsWith("PvP in force: ForcedOn", StringComparison.Ordinal), "in the plot, which says nothing: the world's rule");
                Check(r.Probes[2].Contains("open country") && r.Probes[2].EndsWith("PvP in force: ForcedOn", StringComparison.Ordinal), "in open country: the world's rule");

                // The same file marked as an older version: the note that a rollback would lose the rule.
                WorldFileCheck.Report low = WorldFileCheck.Run(war.Replace("\"version\": 7", "\"version\": 6"), null);
                Check(low.Findings.Any(f => f.Kind == "version" && f.Text.Contains("worldPvp")), "a version 6 file that sets worldPvp: told to write 7");

                // No rule: the header says so, and a probe in open country names the player's toggle (Unchanged).
                WorldFileCheck.Report none = WorldFileCheck.Run(war.Replace("\"worldPvp\": \"ForcedOn\",", ""), new[] { new Vector3(250f, 0f, 0f) });
                Check(none.Header.Any(h => h.Contains("world PvP rule: Unchanged")) && none.Probes[0].EndsWith("PvP in force: Unchanged", StringComparison.Ordinal), "without the key: Unchanged, in the header and in force");

                // A number that is no rule: the checker reports what the server would do - refuse the file.
                WorldFileCheck.Report bad = WorldFileCheck.Run(war.Replace("\"worldPvp\": \"ForcedOn\"", "\"worldPvp\": 5"), null);
                Check(!bad.Ok && bad.Findings.Any(f => f.Kind == "refused" && f.Text.Contains("worldPvp")), "a worldPvp that is no rule: refused, as the server would");
            }
            finally
            {
                TerritoryIndex.Clear();
            }
        }
    }
}
