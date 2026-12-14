using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using TerroritySmellatory;
using UnityEngine;

// TerrQuestTest: a driver for a dedicated server nobody joins (tools/quest-smoke.ps1). 0.7.3's quest areas (Integration/QuestAreas.cs,
// Integration/QuestBridge.cs) on a real server, run twice: with QuestyMcTreasureface 0.1.0 installed (TERRQ_MODE=on) and without it
// (TERRQ_MODE=off). It reads what the quest mod took straight from its own table (QuestMod.Quests.Server.AreaRegistry.Instance), by
// reflection, so this driver has no reference to the quest mod either. Never ships.
// What it cannot show: what the quest mod does with the areas (which giver offers which set): that is the quest mod's own tests.
[BepInPlugin("wubarrk.terrquesttest", "TerrQuestTest", "1.0.0")]
[BepInDependency("wubarrk.terroritysmellatory")]
public class QuestTest : BaseUnityPlugin
{
    private const string EmptyDoc = "{\"format\":1,\"areas\":[]}";
    private int _pass, _fail;

    private void Check(bool ok, string what)
    {
        if (ok) _pass++; else _fail++;
        Logger.LogInfo($"QUESTAREAS {(ok ? "PASS" : "FAIL")}  {what}");
    }

    private void Start() => StartCoroutine(Guard());

    private IEnumerator Guard()
    {
        IEnumerator run = Run();
        while (true)
        {
            bool more;
            try { more = run.MoveNext(); }
            catch (Exception ex) { Check(false, "the driver itself threw: " + ex); break; }
            if (!more) break;
            yield return run.Current;
        }
        Logger.LogInfo($"QUESTAREAS DONE  {_fail} failed of {_pass + _fail} checks");
    }

    // ---- the quest mod's own table, by reflection

    private sealed class Area { public string Owner, Set, Name; public float X, Z, Radius; }

    private static Assembly QuestAssembly() => AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "QuestMod");

    private static List<Area> Registered()
    {
        Assembly asm = QuestAssembly();
        Type reg = asm?.GetType("QuestMod.Quests.Server.AreaRegistry");
        if (reg == null) return null;
        const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic;
        object inst = reg.GetField("Instance", any | BindingFlags.Static)?.GetValue(null);
        var all = reg.GetMethod("All", any | BindingFlags.Instance)?.Invoke(inst, null) as IEnumerable;
        if (all == null) return null;
        var list = new List<Area>();
        foreach (object o in all)
        {
            Type t = o.GetType();
            object F(string n) => t.GetField(n, any | BindingFlags.Instance)?.GetValue(o);
            list.Add(new Area { Owner = (string)F("Owner"), Set = (string)F("Set"), Name = (string)F("Name"), X = (float)F("X"), Z = (float)F("Z"), Radius = (float)F("Radius") });
        }
        return list;
    }

    private static List<Area> Ours() => Registered()?.Where(a => a.Owner == "TerroritySmellatory").ToList();

    private static string Show(List<Area> l) => l == null ? "(no table)" : l.Count == 0 ? "(none)" : string.Join("; ", l.Select(a => $"{a.Set} '{a.Name}' ({a.X:0.##}, {a.Z:0.##}) r {a.Radius:0.##}"));

    /// <summary>Waits (up to 10 s of frames) until the sync has nothing left to send: what it last had taken is the current list's document.</summary>
    private static IEnumerator Settle()
    {
        float until = Time.realtimeSinceStartup + 10f;
        while (Time.realtimeSinceStartup < until)
        {
            yield return null;
            QuestAreas.Sync s = QuestBridge.State;
            if (s != null && s.Accepted == QuestAreas.Build(TerritoryStore.Effective).Json) break;
        }
        yield return null;
        yield return null;
    }

    // ---- the territories

    private Territory Make(string name, TerritoryShapeKind kind, float x, float z, float halfX, float halfZ, float yaw, params TerritoryShape[] extra)
    {
        var t = new Territory { Name = name, Kind = kind, X = x, Y = 40f, Z = z, HalfX = halfX, HalfZ = halfZ, Yaw = yaw };
        t.ExtraParts.AddRange(extra);
        Territory made = TerritoryServer.ServerCreate(t, "TerrQuestTest", null, out string error, out bool saveFailed);
        Check(made != null, $"the server made '{name}'" + (made == null ? $": {error} (save failed: {saveFailed})" : ""));
        return made;
    }

    /// <summary>Every part of every territory has its circle in the quest mod's table, under the set named here, holding the part.</summary>
    private void Matches(List<Area> ours, IDictionary<int, string> setOf, string when)
    {
        int parts = 0;
        foreach (Territory t in TerritoryStore.Effective)
        {
            string set = setOf[t.Id];
            for (int i = 0; i < t.PartCount; i++)
            {
                parts++;
                TerritoryShape p = t.GetPart(i);
                Area a = ours.FirstOrDefault(r => r.Set == set && Mathf.Abs(r.X - p.CenterX) <= 0.01f && Mathf.Abs(r.Z - p.CenterZ) <= 0.01f);
                Check(a != null && a.Radius >= p.OuterRadius - 0.001f && a.Radius <= p.OuterRadius + 0.011f && a.Name == t.Name,
                      $"{when}: '{t.Name}' part {i + 1} ({p.Kind} at {p.CenterX:0.##}, {p.CenterZ:0.##}, holding circle {p.OuterRadius:0.###}) is set '{set}' in the quest mod's table"
                      + (a == null ? " - MISSING" : $" (r {a.Radius:0.###}, name '{a.Name}')"));
            }
        }
        Check(ours.Count == parts, $"{when}: the quest mod holds exactly {parts} circle(s) from TerroritySmellatory (it holds {ours.Count}: {Show(ours)})");
    }

    private IEnumerator Run()
    {
        string mode = (Environment.GetEnvironmentVariable("TERRQ_MODE") ?? "").Trim().ToLowerInvariant();
        while (ZNet.instance == null || !TerritoryStore.IsLoaded || !TerritoryServer.Active)
            yield return new WaitForSeconds(1f);
        yield return new WaitForSeconds(3f);
        Logger.LogInfo($"QUESTAREAS mode '{mode}', world uid {TerritoryStore.WorldUid}, {TerritoryStore.Territories.Count} territory(ies) at the start");
        Check(mode == "on" || mode == "off", "the run says whether the quest mod is meant to be here (TERRQ_MODE on / off)");
        Check(TerritoryStore.Territories.Count == 0, "a fresh world with no territories");
        Check(QuestBridge.State != null, "the bridge looked for the quest mod once the world was up");

        if (mode == "off")
        {
            Check(QuestAssembly() == null, "no QuestMod assembly in this server");
            Territory lone = Make("The Nook", TerritoryShapeKind.Circle, 1200f, -340f, 25f, 25f, 0f);
            for (int f = 0; f < 120; f++) yield return null;
            Check(QuestBridge.State != null && QuestBridge.State.Calls == 0 && QuestBridge.State.Accepted == null, $"without the quest mod nothing is ever called (calls {QuestBridge.State?.Calls})");
            Check(lone != null && TerritoryServer.ServerDelete(lone, "the test removes it"), "the territory is removed again");
            for (int f = 0; f < 30; f++) yield return null;
            Check(QuestBridge.State.Calls == 0, "and still nothing called");
            yield break;
        }

        // ---- ON: the quest mod 0.1.0 is installed
        Assembly asm = QuestAssembly();
        Check(asm != null, "the QuestMod assembly is loaded: " + asm?.GetName().Version);
        Type api = asm?.GetType("QuestMod.QuestingQuestAPI");
        Check(api != null && (bool)api.GetMethod("Has").Invoke(null, new object[] { "areas" }), "its API says Has(\"areas\")");

        yield return StartCoroutine(Settle());
        Check(QuestBridge.State.Calls >= 1 && QuestBridge.State.Refusals == 0 && QuestBridge.State.Accepted == EmptyDoc,
              $"the world came up with no territories: the empty list was sent and taken (calls {QuestBridge.State.Calls}, refusals {QuestBridge.State.Refusals}, taken {QuestBridge.State.Accepted ?? "nothing"})");
        Check(Ours() != null && Ours().Count == 0, "the quest mod holds no circle from TerroritySmellatory: " + Show(Ours()));

        // Three territories: a circle, a rotated box and one of two parts.
        Territory nook = Make("The Nook", TerritoryShapeKind.Circle, 1200f, -340f, 25f, 25f, 0f);
        Territory forge = Make("Moonforge", TerritoryShapeKind.Rectangle, -500f, 800f, 30f, 40f, 30f);
        Territory twin = Make("Twin Fields", TerritoryShapeKind.Square, 2000f, 2000f, 20f, 20f, 0f,
                              new TerritoryShape(TerritoryShapeKind.Circle, 2060f, 2000f, 15f, 15f, 0f));
        if (nook == null || forge == null || twin == null) yield break;
        Check(twin.PartCount == 2, $"'Twin Fields' kept both its parts ({twin.PartCount})");
        var setOf = new Dictionary<int, string> { [nook.Id] = "the-nook", [forge.Id] = "moonforge", [twin.Id] = "twin-fields" };
        int calls = QuestBridge.State.Calls;
        yield return StartCoroutine(Settle());
        Matches(Ours(), setOf, "three territories made");
        Check(QuestBridge.State.Refusals == 0, "the quest mod answered true to every call");
        Logger.LogInfo("QUESTAREAS table: " + Show(Ours()));

        // A change the quest mod cannot see (the colour) sends nothing.
        calls = QuestBridge.State.Calls;
        Territory recolour = forge.Clone();
        recolour.Color = new Color32(10, 200, 30, 255);
        Check(TerritoryServer.ServerEdit(recolour, "the test recolours Moonforge"), "Moonforge recoloured");
        for (int f = 0; f < 120; f++) yield return null;
        Check(QuestBridge.State.Calls == calls, $"a new colour is no new document: no call ({QuestBridge.State.Calls - calls} made)");

        // Renamed: the replace leaves the old set nowhere.
        Territory renamed = TerritoryStore.Get(nook.Id).Clone();
        renamed.Name = "The Snug";
        Check(TerritoryServer.ServerEdit(renamed, "the test renames The Nook"), "The Nook renamed The Snug");
        setOf[nook.Id] = "the-snug";
        yield return StartCoroutine(Settle());
        Check(QuestBridge.State.Calls == calls + 1, $"one call for the rename ({QuestBridge.State.Calls - calls})");
        Check(Ours().All(a => a.Set != "the-nook"), "the old set 'the-nook' is gone from the quest mod's table");
        Matches(Ours(), setOf, "after the rename");

        // Moved: the circle follows.
        Territory moved = TerritoryStore.Get(forge.Id).Clone();
        moved.X += 100f;
        Check(TerritoryServer.ServerEdit(moved, "the test moves Moonforge"), "Moonforge moved 100 m east");
        yield return StartCoroutine(Settle());
        Matches(Ours(), setOf, "after the move");

        // Every territory removed: the quest mod's table holds nothing of ours.
        foreach (int id in setOf.Keys.ToList())
            Check(TerritoryServer.ServerDelete(TerritoryStore.Get(id), "the test removes it"), $"territory {id} removed");
        yield return StartCoroutine(Settle());
        Check(QuestBridge.State.Accepted == EmptyDoc && Ours().Count == 0, "all removed: the empty list was sent and the quest mod holds none of ours: " + Show(Ours()));
        Check(QuestBridge.State.Refusals == 0, $"no call was refused ({QuestBridge.State.Calls} calls)");
    }
}
