using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using TerroritySmellatory;
using UnityEngine;

// TerrScatterTest: a driver for a dedicated server nobody joins (tools/scatter-smoke.ps1). 0.7.2's two server halves, run on a real world with the
// war-camp kit installed: an admin's no-cost standard, and the hidden outposts (Rules/ScatteredCamps.cs). Never ships.
// What it cannot show: what a player's game does with them (how a camp looks and stands, the notice, the no-cost key itself).
[BepInPlugin("wubarrk.terrscattertest", "TerrScatterTest", "1.0.0")]
[BepInDependency("wubarrk.terroritysmellatory")]
public class ScatterTest : BaseUnityPlugin
{
    private int _pass, _fail;

    private void Check(bool ok, string what)
    {
        if (ok) _pass++; else _fail++;
        Logger.LogInfo($"SCATTER {(ok ? "PASS" : "FAIL")}  {what}");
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
        Logger.LogInfo($"SCATTER DONE  {_fail} failed of {_pass + _fail} checks");
    }

    private static float Flat(Vector3 a, float x, float z) => Mathf.Sqrt((a.x - x) * (a.x - x) + (a.z - z) * (a.z - z));

    private static List<ZDO> PiecesOf(CampSite s) =>
        ScatteredCamps.Near(new Vector3(s.X, 0f, s.Z), 40f).Where(z => z.GetInt(ScatteredCamps.CampKey, 0) == s.Id).ToList();

    private static float Relief(GroundProbe p, CampSite s, float r)
    {
        float low = float.MaxValue, high = float.MinValue;
        for (float dx = -r; dx <= r; dx += 2f)
            for (float dz = -r; dz <= r; dz += 2f)
                if (dx * dx + dz * dz <= r * r)
                {
                    float h = p.HeightAt(s.X + dx, s.Z + dz);
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                }
        return high - low;
    }

    private IEnumerator Run()
    {
        while (ZNet.instance == null || !TerritoryStore.IsLoaded || ZoneSystem.instance == null || !ZoneSystem.instance.LocationsGenerated || WorldGenerator.instance == null)
            yield return new WaitForSeconds(1f);
        yield return new WaitForSeconds(5f);
        Check(CaptureStandards.KitPresent, "the war-camp kit is in this server");
        foreach (string p in CampLayout.Pieces.Select(p => p.Prefab).Distinct())
            Check(ZNetScene.instance.GetPrefab(p) != null, $"the game has {p}");

        // ---- an admin's standard at no cost (JudgeFresh decides by Person.NoCost; the person is made here, as nobody can join)
        Check(TSConfig.MaxFoundedPerGuild.Value == 4 && TSConfig.MaxFoundedPerPlayer.Value == 4, $"the old single limit (4 in this server's file) was carried to both new ones: guild {TSConfig.MaxFoundedPerGuild.Value}, player {TSConfig.MaxFoundedPerPlayer.Value}");
        TSConfig.MaxFoundedPerPlayer.Value = 1;
        int before = TerritoryStore.Territories.Count;
        var admin = new Capture.Person { Id = 991, Name = "Admin", Side = CaptureSide.Player(991, "Admin"), Admin = true, NoCost = true, HasCharacter = true, Alive = true };
        var made = new List<Territory>();
        for (int i = 0; i < 3; i++)
        {
            var at = new Vector3(3000f + i * 65f, 40f, 3000f);   // 65 m apart: nearer than MinOutpostDistance, and more than a limit of 1
            ZDO standard = CaptureStandards.Author("OP_Standard".GetStableHashCode(), at, 0f, z => z.Set(ZDOVars.s_creator, 991L));
            CaptureStandards.MarkOne(standard, admin);
            Territory t = TerritoryStore.Territories.LastOrDefault();
            if (t != null && t.IsCapturable && Mathf.Abs(t.X - at.x) < 0.1f) made.Add(t);
            yield return null;
            yield return null;
            Check(ScatteredCamps.Near(at, 5f).All(z => z.GetPrefab() != "OP_Standard".GetStableHashCode()), $"standard {i + 1} came down: an unclaimed outpost has none");
        }
        Check(made.Count == 3 && TerritoryStore.Territories.Count == before + 3, $"three no-cost standards 65 m apart mark three outposts ({made.Count}; MaxFoundedPerPlayer {TSConfig.MaxFoundedPerPlayer.Value}, MinOutpostDistance {TSConfig.MinOutpostDistance.Value})");
        Check(made.All(t => !t.IsHeld && !t.Founded && t.Holder.IsNone), "each is unclaimed and not Founded, so it counts for no side and never expires");
        Check(made.Select(t => t.Name).SequenceEqual(new[] { "Outpost 1", "Outpost 2", "Outpost 3" }), "their names: " + string.Join(", ", made.Select(t => t.Name)));
        ZDO inside = CaptureStandards.Author("OP_Standard".GetStableHashCode(), new Vector3(3005f, 40f, 3000f), 0f, z => z.Set(ZDOVars.s_creator, 991L));
        CaptureStandards.MarkOne(inside, admin);
        Check(TerritoryStore.Territories.Count == before + 3, "one inside another outpost marks nothing");
        var payer = new Capture.Person { Id = 992, Name = "Payer", Side = CaptureSide.Player(992, "Payer"), Admin = true, HasCharacter = true, Alive = true };
        ZDO paid = CaptureStandards.Author("OP_Standard".GetStableHashCode(), new Vector3(4000f, 40f, 4000f), 0f, z => z.Set(ZDOVars.s_creator, 992L));
        CaptureStandards.FoundOne(paid, payer);
        Territory founded = TerritoryStore.Territories.LastOrDefault();
        Check(founded != null && founded.Founded && founded.IsHeld && founded.HolderPlayerId == 992, "an admin who pays still founds a camp of their own");

        // ---- the two founding limits, asked of the server's own judge: the payer's camp above is one founded and held
        TSConfig.MaxFoundedPerPlayer.Value = 2;
        TSConfig.MaxFoundedPerGuild.Value = 3;
        var far1 = new Vector3(-9000f, 40f, 6000f);
        Check(CaptureStandards.RefusalFor(far1, payer, payer.Side) == null, "a player without a guild holding 1 of 2 may found another");
        TSConfig.MaxFoundedPerPlayer.Value = 1;
        Check(CaptureStandards.RefusalFor(far1, payer, payer.Side) == FoundRefusal.TooMany, "and at 1 of 1 may not, whatever guilds may (3)");
        var guild = CaptureSide.Guild(7, "Ravens");
        Territory g = founded.Clone();
        g.SetHolder(guild);
        TerritoryServer.ServerEdit(g, "the test gives the camp to a guild");
        Check(CaptureStandards.RefusalFor(far1, payer, guild) == null, "a guild holding 1 of 3 may found another, though a lone player may only have 1");
        TSConfig.MaxFoundedPerGuild.Value = 1;
        Check(CaptureStandards.RefusalFor(far1, payer, guild) == FoundRefusal.TooMany, "and at 1 of 1 may not");
        Check(CaptureStandards.RefusalFor(far1, payer, payer.Side) == null, "the player who founded it has none of their own any more");
        Check((int)TSConfig.MaxFoundedPerGuild.DefaultValue == 10 && (int)TSConfig.MaxFoundedPerPlayer.DefaultValue == 6, "the defaults: 10 for a guild, 6 for a player without one");

        // ---- the world's size
        float reach = ScatteredCamps.WorldReach();
        float far = ZoneSystem.instance.m_locationInstances.Values.Max(l => Flat(l.m_position, 0f, 0f));
        Check(reach >= 10000f && Math.Abs(reach - Math.Max(far, 10000f)) < 1f, $"the world reaches {reach:0} m (its farthest place is at {far:0} m)");
        var keep = ZoneSystem.instance.m_locationInstances.ToArray();
        ZoneSystem.LocationInstance outer = keep[0].Value;
        outer.m_position = new Vector3(-23549f, 0f, 0f);
        ZoneSystem.instance.m_locationInstances[new Vector2s(-368, 0)] = outer;
        Check(Mathf.Abs(ScatteredCamps.WorldReach() - 23549f) < 1f, "a world with a place at 23,549 m (a live 24 km world's farthest) is measured as that size");
        ZoneSystem.instance.m_locationInstances.Remove(new Vector2s(-368, 0));
        var outThere = new Vector3(-21000f, 40f, 9000f);
        ZDO lone = CaptureStandards.Author("OP_WarTent".GetStableHashCode(), outThere, 0f, z => z.Set(ScatteredCamps.CampKey, 9999));
        Check(ScatteredCamps.Near(outThere, 10f).Contains(lone), "an object 22.8 km out, beyond the game's own sectors, is found where it stands");
        ScatteredCamps.Destroy(lone);

        // ---- hiding
        string said = null;
        bool saidOk = false;
        float t0 = Time.realtimeSinceStartup;
        ScatteredCamps.Scatter(25, 0, "the test", (ok, s) => { saidOk = ok; said = s; });
        string second = null;
        ScatteredCamps.Scatter(1, 0, "the test", (ok, s) => second = s);
        Check(second != null && second.StartsWith("Outposts are still being hidden"), "a second request while the first runs is told to wait");
        while (said == null && Time.realtimeSinceStartup - t0 < 300f) yield return null;
        Logger.LogInfo($"SCATTER took {Time.realtimeSinceStartup - t0:0.0} s");
        Check(saidOk && ScatteredCamps.HiddenCount == 25, $"25 of 25 spots were found: {(said ?? "no answer").Split('\n')[0]}");
        Check(said != null && said.Split('\n').Length == 26, "the answer lists where every one of them is");
        List<CampSite> sites = ScatteredCamps.Sites.ToList();
        Check(TerritoryStore.Territories.Count == before + 4, "nothing that travels to players knows of them: no territory was made");
        Check(sites.All(s => PiecesOf(s).Count == 0), "and nothing is built yet");
        Check(sites.All(a => sites.All(b => a == b || Mathf.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z)) >= 250f)), "no two are nearer than 250 m");
        var lands = sites.GroupBy(s => WorldGenerator.instance.GetBiome(s.X, s.Z)).OrderByDescending(g => g.Count()).ToList();
        Check(lands.Count >= 4 && lands[0].Count() <= 12, "they are spread over the lands: " + string.Join(", ", lands.Select(g => $"{g.Key} {g.Count()}")));
        Check(sites.All(s => Mathf.Sqrt(s.X * s.X + s.Z * s.Z) >= 500f), "none is within 500 m of the middle");
        var fresh = new GroundProbe();
        Check(sites.All(s => fresh.HeightAt(s.X, s.Z) > GroundProbe.WaterLevel + 1f), "all stand on dry land");
        Logger.LogInfo("SCATTER distances from the middle: " + string.Join(" ", sites.Select(s => Mathf.Sqrt(s.X * s.X + s.Z * s.Z).ToString("0")).ToArray()));

        // ---- raising three, as when a player first comes near (the zones generated first, as the server does for a player)
        int raised = 0;
        foreach (CampSite s in sites.Take(3).Concat(sites.Skip(3).Take(3)))
        {
            Vector2s zone = ZoneSystem.GetZone(new Vector3(s.X, 0f, s.Z));
            for (int dx = -2; dx <= 2; dx++)
                for (int dz = -2; dz <= 2; dz++)
                {
                    var id = new Vector2s(zone.x + dx, zone.y + dz);
                    float w0 = Time.realtimeSinceStartup;
                    while (!ZoneSystem.instance.IsZoneGenerated(id) && Time.realtimeSinceStartup - w0 < 60f)
                    {
                        ZoneSystem.instance.SpawnZone(id, ZoneSystem.SpawnMode.Ghost, out GameObject _);
                        yield return null;
                    }
                }
            Check(ScatteredCamps.Generated(s), $"#{s.Id}: its zones are generated");
            int grown = ScatteredCamps.Near(new Vector3(s.X, 0f, s.Z), CampLayout.Radius).Count(z => ScatteredCamps.Growth().Contains(z.GetPrefab()));
            var land = new GroundProbe();
            float natural = Relief(land, s, CampLayout.Radius);
            if (raised == 1)
            {
                // Somebody's old work, half under the camp and half well outside it: the outside half must survive.
                CampTerrain.Level(s.X + 100f, s.Z, land.HeightAt(s.X + 100f, s.Z) + 1f, 77);
                land = new GroundProbe();
            }
            for (int gx = -86; gx <= 86; gx++)
                for (int gz = -86; gz <= 86; gz++) land.HeightAt(Mathf.FloorToInt(s.X) + gx, Mathf.FloorToInt(s.Z) + gz);   // all of it read BEFORE the camp goes up
            var trees = ScatteredCamps.Near(new Vector3(s.X, 0f, s.Z), CampTerrain.Reach).Where(z => ScatteredCamps.Growth().Contains(z.GetPrefab()))
                .Select(z => new { Z = z, Off = z.GetPosition().y - land.HeightAt(z.GetPosition().x, z.GetPosition().z), At = z.GetPosition() })
                .Where(t => Flat(t.At, s.X, s.Z) > CampLayout.Radius).ToList();
            Check(ScatteredCamps.Raise(s), $"#{s.Id} at {s.X:0} {s.Z:0} is raised ({grown} things grew there)");
            raised++;
            yield return new WaitForSeconds(4f);   // two passes of the standards' reconcile and the capture rule over it

            List<ZDO> pieces = PiecesOf(s);
            Check(pieces.Count == CampLayout.Pieces.Length, $"#{s.Id}: {pieces.Count} of {CampLayout.Pieces.Length} pieces stand");
            Check(ScatteredCamps.Near(new Vector3(s.X, 0f, s.Z), CampLayout.Radius).Count(z => ScatteredCamps.Growth().Contains(z.GetPrefab())) == 0, $"#{s.Id}: nothing grows inside it");
            Check(pieces.All(z => z.GetLong(ZDOVars.s_creator, 0L) == 0L), $"#{s.Id}: no player is its builder");
            Check(pieces.Where(z => z.GetPrefab() == CampLayout.Gate.GetStableHashCode()).All(z => z.GetInt(ZDOVars.s_state, 0) == 1), $"#{s.Id}: its four gates stand open");
            var probe = new GroundProbe();
            float worst = pieces.Max(z => Mathf.Abs(z.GetPosition().y - probe.HeightAt(z.GetPosition().x, z.GetPosition().z)));
            float low = pieces.Min(z => z.GetPosition().y), high = pieces.Max(z => z.GetPosition().y);
            Check(worst < 0.15f, $"#{s.Id}: every piece is on the ground (worst {worst:0.00} m off)");
            Check(high - low < 0.75f, $"#{s.Id}: the pad is level under the camp: its pieces differ by {high - low:0.00} m, where the land rose {natural:0.0} m");
            float steep = 0f, outside = 0f, dug = 0f;
            int rim = 0;
            for (int gx = Mathf.FloorToInt(s.X) - 82; gx <= s.X + 82; gx++)
                for (int gz = Mathf.FloorToInt(s.Z) - 82; gz <= s.Z + 82; gz++)
                {
                    float d = Flat(new Vector3(gx, 0f, gz), s.X, s.Z), change = Mathf.Abs(probe.HeightAt(gx, gz) - land.HeightAt(gx, gz));
                    dug = Mathf.Max(dug, change);
                    if (d >= CampTerrain.Reach) outside = Mathf.Max(outside, change);
                    else if (d > 36f && change > 0.02f) rim++;
                    if (d < CampTerrain.Reach) steep = Mathf.Max(steep, Mathf.Abs(probe.HeightAt(gx + 1, gz) - probe.HeightAt(gx, gz)) - Mathf.Abs(land.HeightAt(gx + 1, gz) - land.HeightAt(gx, gz)));
                }
            Check(outside < 0.001f, $"#{s.Id}: no ground further than {CampTerrain.Reach:0} m moved, work already there included (most {outside:0.000} m)");
            float adrift = trees.Count == 0 ? 0f : trees.Max(t => Mathf.Abs(t.Z.GetPosition().y - probe.HeightAt(t.At.x, t.At.z) - t.Off));
            Check(adrift < 0.05f, $"#{s.Id}: the {trees.Count} things growing on the slope moved with it (worst {adrift:0.00} m out)");
            Check(dug > 0.3f && rim > 50 && dug < 7.5f && steep < 1.2f, $"#{s.Id}: at most {dug:0.0} m dug or filled, and no wall of earth: at the worst {steep:0.00} m steeper per metre than the land was ({rim} points blended on the slope)");
            Check(CampTerrain.Zones(s.X, s.Z).All(id => ScatteredCamps.Near(new Vector3(id.x * 64f, 0f, id.y * 64f), 2f).Count(z => z.GetPrefab() == "_TerrainCompiler".GetStableHashCode()) <= 1), $"#{s.Id}: no zone has two terrain objects");
            Territory t = TerritoryStore.Get(s.TerritoryId);
            Check(t != null && t.IsCapturable && !t.IsHeld && !t.Founded && pieces.All(z => t.Ground.Contains(z.GetPosition())), $"#{s.Id}: an unclaimed outpost's ground covers all of it ('{t?.Name}')");
        }
        Check(ScatteredCamps.HiddenCount == 25 - raised && ScatteredCamps.RaisedCount == raised, "the list says which are raised");
        Logger.LogInfo("SCATTER list:\n" + ScatteredCamps.Status());

        // ---- clearing: one held, one with something in its cache, one nobody's
        CampSite held = sites[0], stocked = sites[1], empty = sites[2];
        Territory h = TerritoryStore.Get(held.TerritoryId).Clone();
        h.SetHolder(CaptureSide.Player(4242, "Held Hero"));
        TerritoryServer.ServerEdit(h, "the test gives one a holder");
        ZDO cache = PiecesOf(stocked).First(z => z.GetPrefab() == CampLayout.Cache.GetStableHashCode());
        var chest = new Inventory("test", null, 4, 2);
        chest.AddItem(ObjectDB.instance.GetItemPrefab("Wood"), 5);
        var pkg = new ZPackage();
        chest.Save(pkg);
        cache.Set(ZDOVars.s_items, pkg.GetArray());
        ScatteredCamps.Clear("the test", out string answer);
        yield return new WaitForSeconds(1f);
        Check(answer.StartsWith("Hidden outposts cleared: 19 still hidden and 4 raised. 2 were left"), "clearing: " + answer);
        Check(PiecesOf(empty).Count == 0 && TerritoryStore.Get(empty.TerritoryId) == null, "the one nobody held is gone, ground and all");
        Check(PiecesOf(held).Count == 69 && TerritoryStore.Get(held.TerritoryId) != null, "the held one stands");
        Check(PiecesOf(stocked).Count == 69, "the one with a stocked cache stands");
    }
}
