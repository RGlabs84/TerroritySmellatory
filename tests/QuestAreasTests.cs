using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace QuestMod
{
    // A stand-in for QuestyMcTreasureface's public API, in THIS test assembly, so Integration/QuestAreas.cs's reflection is run for real:
    // the same type name, and the two members it looks for with the released signatures (the quest mod's QuestingQuestAPI.cs, lines 47
    // and 187, contract line 46: "method Boolean RegisterAreas(System.String, System.String)").
    public static class QuestingQuestAPI
    {
        public static bool HasAreas = true;
        public static bool Answer = true;
        public static readonly List<(string Owner, string Json)> Received = new List<(string, string)>();

        public static bool Has(string feature) => feature == "areas" ? HasAreas : feature == "journal";

        public static bool RegisterAreas(string owner, string areasJson)
        {
            Received.Add((owner, areasJson));
            return Answer;
        }
    }
}

namespace TerroritySmellatory.Tests
{
    // 0.7.3: the territories handed to QuestyMcTreasureface as quest areas (Integration/QuestAreas.cs). The game glue that finds the quest
    // mod through BepInEx and ticks this on the server (Integration/QuestBridge.cs) needs the game and is NOT run here.
    internal static partial class Program
    {
        static partial void QuestAreasGroups()
        {
            Run("quest areas: a territory's name becomes its quest set's name (the slug)", QuestSlug);
            Run("quest areas: the document from territories - one circle per part, holding the whole part", QuestDocument);
            Run("quest areas: every document passes the quest mod's own rules for RegisterAreas", QuestDocumentValid);
            Run("quest areas: the 2,000-circle cap drops outposts first, and parts with no size are left out", QuestDocumentCap);
            Run("quest areas: the server calls once a world is up, and again only when the document changes (a replace, the whole list)", QuestSyncReplace);
            Run("quest areas: a false or a throw is asked again after 5 s, and logged once", QuestSyncRetry);
            Run("quest areas: a world left or changed is sent again from scratch; a client never calls", QuestSyncWorlds);
            Run("quest areas: the quest mod absent - nothing found, nothing called, nothing thrown", QuestAbsent);
            Run("quest areas: the reflection finds the released member and calls it", QuestReflection);
        }

        private static Territory QT(int id, string name, float x, float z, float half, TerritoryShapeKind kind = TerritoryShapeKind.Circle, float halfZ = 0f, float yaw = 0f)
        {
            return new Territory { Id = id, Name = name, Kind = kind, X = x, Z = z, HalfX = half, HalfZ = kind == TerritoryShapeKind.Rectangle ? halfZ : half, Yaw = yaw };
        }

        private static JArray Areas(string json) => (JArray)JObject.Parse(json)["areas"];

        private static void QuestSlug()
        {
            Check(QuestAreas.Slug("The Nook", 1) == "the-nook", "\"The Nook\" -> the-nook");
            Check(QuestAreas.Slug("Moonforge", 2) == "moonforge", "\"Moonforge\" -> moonforge");
            Check(QuestAreas.Slug("  Odin's   Rest!! ", 3) == "odins-rest", "apostrophe dropped, runs of anything else one hyphen, none at the ends");
            Check(QuestAreas.Slug("Odin’s Rest", 3) == "odins-rest", "a typographic apostrophe is dropped too");
            Check(QuestAreas.Slug("Fort @ Hill_2", 4) == "fort-hill-2", "no @ survives, a digit is kept");
            Check(QuestAreas.Slug("Ásgarðr", 5) == "ásgarðr", "letters of any alphabet are kept, lower case");
            Check(QuestAreas.Slug("???", 7) == "territory-7", "nothing left -> territory-<id>");
            Check(QuestAreas.Slug("", 8) == "territory-8" && QuestAreas.Slug(null, 9) == "territory-9", "no name -> territory-<id>");
            string longName = string.Join(" ", Enumerable.Repeat("Longname", 20));
            string s = QuestAreas.Slug(longName, 10);
            Check(s.Length <= QuestAreas.MaxTextChars && !s.EndsWith("-") && s.StartsWith("longname-longname"), $"a long name is cut to 60 with no hyphen at the end (got {s.Length} \"{s}\")");
            Check(QuestAreas.DisplayName("  The\tNook\n ") == "TheNook", "the display name loses control characters and is trimmed");
            Check(QuestAreas.DisplayName(new string('x', 80)).Length == 60, "the display name is at most 60");
        }

        private static void QuestDocument()
        {
            var nook = QT(1, "The Nook", 1200.5f, -340.25f, 250f);
            var forge = QT(2, "Moonforge", -500f, 800f, 30f, TerritoryShapeKind.Rectangle, 40f, 30f);
            var two = QT(3, "Twin Fields", 0f, 0f, 20f, TerritoryShapeKind.Square);
            two.ExtraParts.Add(new TerritoryShape(TerritoryShapeKind.Circle, 100f, 100f, 15f, 15f, 0f));

            QuestAreas.Document doc = QuestAreas.Build(new[] { nook, forge, two });
            JObject top = JObject.Parse(doc.Json);
            Check((int)top["format"] == 1, "format 1");
            JArray areas = (JArray)top["areas"];
            Check(areas.Count == 4 && doc.Areas == 4 && doc.Territories == 3, $"one circle per part: 1 + 1 + 2 (got {areas.Count})");

            var a0 = (JObject)areas[0];
            Check((string)a0["set"] == "the-nook" && (string)a0["name"] == "The Nook", "set and name of the first");
            Near((float)(double)a0["x"], 1200.5f, "x on the ground");
            Near((float)(double)a0["z"], -340.25f, "z on the ground");
            Near((float)(double)a0["radius"], 250f, "a circle's radius is its own");

            var a1 = (JObject)areas[1];
            float outer = new TerritoryShape(TerritoryShapeKind.Rectangle, -500f, 800f, 30f, 40f, 30f).OuterRadius;   // 50
            Check((double)a1["radius"] >= outer && (double)a1["radius"] < outer + 0.011, $"a rotated box is sent as the circle holding it (radius {(double)a1["radius"]} vs {outer})");
            Check((string)a1["set"] == "moonforge", "moonforge");

            Check((string)areas[2]["set"] == "twin-fields" && (string)areas[3]["set"] == "twin-fields", "both parts of a territory share its one set");
            Near((float)(double)areas[2]["radius"], (float)Math.Ceiling(Math.Sqrt(800.0) * 100.0) / 100f, "a square's circle reaches its corners", 1e-3f);
            Near((float)(double)areas[3]["x"], 100f, "the second part's own centre");

            // The same territories give the same text, so an unchanged list is never sent twice; a moved one gives other text.
            Check(QuestAreas.Build(new[] { nook, forge, two }).Json == doc.Json, "the same list, the same text");
            nook.X += 1f;
            Check(QuestAreas.Build(new[] { nook, forge, two }).Json != doc.Json, "a moved territory, a different text");

            // Nothing at all is a document too: the clear.
            QuestAreas.Document none = QuestAreas.Build(Array.Empty<Territory>());
            Check(none.Json == "{\"format\":1,\"areas\":[]}", $"no territories -> the empty list, which clears (got {none.Json})");
            Check(QuestAreas.Build(null).Json == none.Json, "a null list is the empty list");

            // A name with characters JSON must escape survives the round trip.
            var odd = QT(4, "Quote \"Hall\" \\ back", 1f, 2f, 3f);
            JArray oa = Areas(QuestAreas.Build(new[] { odd }).Json);
            Check((string)oa[0]["name"] == "Quote \"Hall\" \\ back" && (string)oa[0]["set"] == "quote-hall-back", "escaped name, clean set");

            // Huge territories are held to the quest mod's 40,000 m.
            var continent = QT(5, "The World", 0f, 0f, 30000f, TerritoryShapeKind.Square);
            Check((double)Areas(QuestAreas.Build(new[] { continent }).Json)[0]["radius"] == 40000.0, "a radius over 40,000 is sent as 40,000");
        }

        // The quest mod's own rules for one document (its Quests/Server/AreaRegistry.cs Parse, and SetFile.GoodName in QuestSets.cs:279):
        // format 1, an "areas" list of at most 2,000, each with a set of at most 60 with no @, space or control character, a name of plain
        // text of at most 60, numbers for x and z, a radius above 0 and at most 40,000.
        private static bool QuestModWouldTake(string json, out string why)
        {
            why = "";
            JObject top;
            try { top = JObject.Parse(json); } catch (Exception ex) { why = "not JSON: " + ex.Message; return false; }
            if (top["format"] == null || top["format"].Type != JTokenType.Integer || (long)top["format"] != 1) { why = "format"; return false; }
            if (!(top["areas"] is JArray list)) { why = "no areas"; return false; }
            if (list.Count > 2000) { why = "over 2000"; return false; }
            int i = 0;
            foreach (JToken t in list)
            {
                i++;
                if (!(t is JObject o)) { why = $"area {i} not an object"; return false; }
                string set = o["set"]?.Type == JTokenType.String ? ((string)o["set"]).Trim() : null;
                if (string.IsNullOrWhiteSpace(set) || set.Length > 60 || set.IndexOf('@') >= 0 || set.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))) { why = $"area {i} set '{set}'"; return false; }
                JToken n = o["name"];
                if (n != null && n.Type != JTokenType.Null && (n.Type != JTokenType.String || ((string)n).Trim().Length > 60 || ((string)n).Any(char.IsControl))) { why = $"area {i} name"; return false; }
                foreach (string k in new[] { "x", "z", "radius" })
                    if (o[k] == null || (o[k].Type != JTokenType.Float && o[k].Type != JTokenType.Integer)) { why = $"area {i} {k} not a number"; return false; }
                double r = (double)o["radius"];
                if (!(r > 0.0) || r > 40000.0) { why = $"area {i} radius {r}"; return false; }
            }
            return true;
        }

        private static void QuestDocumentValid()
        {
            var rnd = new Random(20261214);
            string[] names = { "The Nook", "", "???", "Odin's Rest", "Ásgarðr", "a@b c\td", new string('W', 90), "Fort \"Q\"", "\u0001ctrl\u0002", "🐉 Dragon Keep 🐉", "  ", "Ünder-Höll" };
            int docs = 0, bad = 0;
            for (int round = 0; round < 200; round++)
            {
                var list = new List<Territory>();
                int count = rnd.Next(0, 12);
                for (int k = 0; k < count; k++)
                {
                    var kind = (TerritoryShapeKind)rnd.Next(0, 3);
                    var t = QT(k + 1, names[rnd.Next(names.Length)], (float)(rnd.NextDouble() * 40000 - 20000), (float)(rnd.NextDouble() * 40000 - 20000),
                               (float)(rnd.NextDouble() * 400 + 0.5), kind, (float)(rnd.NextDouble() * 400 + 0.5), (float)(rnd.NextDouble() * 360));
                    if (rnd.Next(4) == 0) t.ExtraParts.Add(new TerritoryShape(TerritoryShapeKind.Circle, 5f, 5f, (float)(rnd.NextDouble() * 50 + 1), 0f, 0f));
                    if (rnd.Next(5) == 0) t.Flags |= TerritoryFlags.Capturable;
                    list.Add(t);
                }
                docs++;
                if (!QuestModWouldTake(QuestAreas.Build(list).Json, out string why)) { bad++; Check(false, $"round {round}: the quest mod would refuse: {why}"); }
            }
            Check(docs == 200 && bad == 0, $"200 random documents, all within the quest mod's rules ({bad} refused)");
        }

        private static void QuestDocumentCap()
        {
            var list = new List<Territory>();
            for (int i = 1; i <= 1990; i++) list.Add(QT(i, "Town " + i, i, i, 10f));
            for (int i = 1; i <= 30; i++)
            {
                Territory o = QT(5000 + i, "Outpost", i * 3f, 0f, 12f);
                o.Flags |= TerritoryFlags.Capturable;
                list.Insert(i * 10, o);   // scattered among the towns, as the store keeps them
            }
            QuestAreas.Document doc = QuestAreas.Build(list);
            JArray areas = Areas(doc.Json);
            Check(doc.Areas == 2000 && areas.Count == 2000 && doc.CutForCap == 20, $"2,020 circles -> 2,000 sent, 20 cut (got {doc.Areas}, cut {doc.CutForCap})");
            Check(areas.Count(a => (string)a["set"] == "outpost") == 10, "every town kept, the cut taken from the outposts");
            Check(QuestModWouldTake(doc.Json, out string why), "the capped document is still one the quest mod takes: " + why);

            var empty = QT(1, "Nothing", 0f, 0f, 0f);
            var nan = QT(2, "Broken", float.NaN, 0f, 10f);
            var ok = QT(3, "Fine", 0f, 0f, 10f);
            QuestAreas.Document d2 = QuestAreas.Build(new[] { empty, nan, ok });
            Check(d2.Areas == 1 && d2.SkippedParts == 2 && (string)Areas(d2.Json)[0]["set"] == "fine", "a part with no size, or not a number, is left out (never refuses the whole document)");
        }

        private sealed class FakeQuestMod
        {
            public readonly List<(string Owner, string Json)> Calls = new List<(string, string)>();
            public bool Answer = true;
            public bool Throw;
            public bool Register(string owner, string json)
            {
                Calls.Add((owner, json));
                if (Throw) throw new InvalidOperationException("boom");
                return Answer;
            }
        }

        private static void QuestSyncReplace()
        {
            var fake = new FakeQuestMod();
            var infos = new List<string>();
            var sync = new QuestAreas.Sync(fake.Register, infos.Add, null);
            var list = new List<Territory> { QT(1, "The Nook", 10f, 20f, 30f) };
            int reads = 0;
            Func<IEnumerable<Territory>> source = () => { reads++; return list; };

            Check(sync.Tick(true, 77L, 1, source, 0f) && fake.Calls.Count == 1, "the first tick with a world up calls");
            Check(fake.Calls[0].Owner == "TerroritySmellatory", "under the owner TerroritySmellatory");
            Check(Areas(fake.Calls[0].Json).Count == 1 && (string)Areas(fake.Calls[0].Json)[0]["set"] == "the-nook", "with the world's territories");
            Check(infos.Count == 1 && infos[0].Contains("took 1 circle(s) from 1 territory"), "one line says what was taken: " + string.Join(" | ", infos));

            for (int f = 1; f <= 100; f++) sync.Tick(true, 77L, 1, source, f * 0.016f);
            Check(fake.Calls.Count == 1 && reads == 1, $"100 more frames, the same revision: no call, the list not even read (calls {fake.Calls.Count}, reads {reads})");

            // A revision that changes nothing the quest mod sees (a capture, a member) builds the text again but sends nothing.
            Check(!sync.Tick(true, 77L, 2, source, 2f) && fake.Calls.Count == 1 && reads == 2, "a change the quest mod cannot see: no call");

            // A territory added: the WHOLE list goes again, under the same owner, so the quest mod's replace keeps exactly these.
            list.Add(QT(2, "Moonforge", -50f, 60f, 40f));
            Check(sync.Tick(true, 77L, 3, source, 3f) && fake.Calls.Count == 2, "an added territory: called again");
            JArray second = Areas(fake.Calls[1].Json);
            Check(second.Count == 2 && second.Select(a => (string)a["set"]).SequenceEqual(new[] { "the-nook", "moonforge" }), "the second call carries the whole list, not only the new one");

            // Renamed: the old set goes because the replace leaves only what is sent.
            list[0].Name = "The Snug";
            sync.Tick(true, 77L, 4, source, 4f);
            JArray third = Areas(fake.Calls[2].Json);
            Check(fake.Calls.Count == 3 && third.All(a => (string)a["set"] != "the-nook") && third.Any(a => (string)a["set"] == "the-snug"), "a renamed territory: the old set is in no call after it");

            // Every territory removed: the empty list, which clears the owner's areas.
            list.Clear();
            sync.Tick(true, 77L, 5, source, 5f);
            Check(fake.Calls.Count == 4 && fake.Calls[3].Json == "{\"format\":1,\"areas\":[]}", "the last territory gone: the empty list is sent (the clear)");
            Check(fake.Calls.All(c => c.Owner == QuestAreas.Owner), "every call under the one owner");
            Check(sync.Calls == 4 && sync.Refusals == 0 && sync.Accepted == fake.Calls[3].Json, "the counters");
        }

        private static void QuestSyncRetry()
        {
            var fake = new FakeQuestMod { Answer = false };
            var warns = new List<string>();
            var sync = new QuestAreas.Sync(fake.Register, null, warns.Add);
            var list = new List<Territory> { QT(1, "The Nook", 10f, 20f, 30f) };

            sync.Tick(true, 1L, 1, () => list, 10f);
            Check(fake.Calls.Count == 1 && sync.Refusals == 1 && warns.Count == 1 && warns[0].Contains("answered false"), "a false is counted and logged");
            sync.Tick(true, 1L, 1, () => list, 14.9f);
            Check(fake.Calls.Count == 1, "not asked again before 5 s");
            sync.Tick(true, 1L, 1, () => list, 15f);
            Check(fake.Calls.Count == 2 && warns.Count == 1, "asked again at 5 s, and the same refusal is not logged twice");

            fake.Throw = true;
            sync.Tick(true, 1L, 1, () => list, 20f);
            Check(fake.Calls.Count == 3 && sync.Refusals == 3, "a throw counts as a false and never escapes");

            fake.Throw = false;
            fake.Answer = true;
            sync.Tick(true, 1L, 1, () => list, 24f);
            Check(fake.Calls.Count == 3, "still waiting out the 5 s after the throw");
            sync.Tick(true, 1L, 1, () => list, 25f);
            Check(fake.Calls.Count == 4 && sync.Accepted == fake.Calls[3].Json, "taken at the next try");
            sync.Tick(true, 1L, 1, () => list, 31f);
            Check(fake.Calls.Count == 4, "and not sent again once taken");

            // A refusal of a NEW document is logged again (a new problem).
            fake.Answer = false;
            list.Add(QT(2, "Moonforge", 0f, 0f, 5f));
            sync.Tick(true, 1L, 2, () => list, 40f);
            Check(warns.Count == 2, "a different document's refusal gets its own line");
        }

        private static void QuestSyncWorlds()
        {
            var fake = new FakeQuestMod();
            var sync = new QuestAreas.Sync(fake.Register, null, null);
            var list = new List<Territory> { QT(1, "The Nook", 10f, 20f, 30f) };

            for (int f = 0; f < 50; f++) sync.Tick(false, 0L, 0, () => list, f);
            Check(fake.Calls.Count == 0, "no world up (a client, or a host before its world): never called");

            sync.Tick(true, 1L, 1, () => list, 100f);
            Check(fake.Calls.Count == 1, "the world comes up: called");
            sync.Tick(false, 0L, 1, () => list, 101f);
            sync.Tick(true, 1L, 1, () => list, 102f);
            Check(fake.Calls.Count == 2, "the world left and loaded again: sent again from scratch, though the text is the same");

            // Another world in the same process, whose revision happens to match: still sent, since its world id differs.
            var other = new List<Territory>();
            sync.Tick(true, 2L, 1, () => other, 103f);
            Check(fake.Calls.Count == 3 && fake.Calls[2].Json == "{\"format\":1,\"areas\":[]}", "another world with no territories: the clear is sent, so the old world's areas go");
        }

        private static void QuestAbsent()
        {
            // The quest mod is not installed: no assembly holds its API.
            Func<string, string, bool> call = QuestAreas.Link.Find(typeof(object).Assembly, out string why);
            Check(call == null && why.Contains("QuestMod.QuestingQuestAPI"), "an assembly without the quest mod's API: nothing found, the reason given (" + why + ")");
            call = QuestAreas.Link.Find(null, out why);
            Check(call == null && why.Length > 0, "no assembly at all: nothing found, no throw");

            var sync = new QuestAreas.Sync(null, s => Check(false, "logged without the quest mod: " + s), s => Check(false, "warned without the quest mod: " + s));
            int reads = 0;
            bool any = false;
            for (int f = 0; f < 100; f++)
                any |= sync.Tick(f % 7 != 0, 1L + f / 50, f, () => { reads++; return new[] { QT(1, "The Nook", 0f, 0f, 10f) }; }, f);
            Check(!any && sync.Calls == 0 && reads == 0, "without the quest mod the sync calls nothing and does not even read the territories");
        }

        private static void QuestReflection()
        {
            var api = typeof(QuestMod.QuestingQuestAPI);
            api.GetField("HasAreas").SetValue(null, true);
            api.GetField("Answer").SetValue(null, true);
            QuestMod.QuestingQuestAPI.Received.Clear();

            Func<string, string, bool> call = QuestAreas.Link.Find(api.Assembly, out string why);
            Check(call != null, "the released member is found (" + why + ")");
            var sync = new QuestAreas.Sync(call, null, null);
            sync.Tick(true, 9L, 1, () => new[] { QT(1, "Moonforge", 1f, 2f, 3f) }, 0f);
            Check(QuestMod.QuestingQuestAPI.Received.Count == 1 && QuestMod.QuestingQuestAPI.Received[0].Owner == "TerroritySmellatory"
                  && (string)Areas(QuestMod.QuestingQuestAPI.Received[0].Json)[0]["set"] == "moonforge", "the sync calls it through reflection with the owner and the document");

            QuestMod.QuestingQuestAPI.HasAreas = false;
            Check(QuestAreas.Link.Find(api.Assembly, out why) == null && why.Contains("Has(\"areas\")"), "a build that says Has(\"areas\") is false is not called (" + why + ")");
            QuestMod.QuestingQuestAPI.HasAreas = true;
        }
    }
}
