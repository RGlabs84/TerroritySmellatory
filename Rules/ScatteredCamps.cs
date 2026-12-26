using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace TerroritySmellatory
{
    // HIDDEN OUTPOSTS (0.7.2) - terr_scatterhidden, after TortalPortal's tortal_scatterconcealed: ready-made camps (Core/CampLayout.cs) across the world,
    // unclaimed, for anyone to find and take. The server alone does all of it.
    //
    // WHAT KEEPS THEM HIDDEN. A territory list goes whole to every player, so a camp that had a territory from the start would be in every game's memory at
    // login. A camp therefore has NOTHING until somebody comes near: the server keeps only a spot in a file of its own, and tells it to an ADMIN who asks
    // (terr_scattered) and to nobody else. When a player first comes within RaiseMetres the camp is built and its territory made, and from then on it is an
    // outpost like any other: marked by an admin, held by nobody, never expiring. Each player's own map shows it once they have uncovered that ground
    // (Visuals/ExploredMask.cs), as it does every territory.
    //
    // WHY NOT BUILD THEM AT ONCE. A zone nobody has been near is not generated: its trees and rocks would be planted later, through the tents. By the time a
    // camp is raised its zones are generated (the server does that for every player, ZoneSystem.CreateGhostZones), so what grew there can be cleared first.
    //
    // BIGGER WORLDS. WorldGenerator.worldSize is a constant, 10000, whatever Better Continents or Expand World made of the world, so it is not asked. The
    // world's own places (ZoneSystem.m_locationInstances) are laid out to its real size: the farthest of them says how far the land goes.
    internal static class ScatteredCamps
    {
        internal const int DefaultCount = 25, MaxCount = 200;
        internal const int MinRadius = 1000, MaxRadius = 65500;   // the largest world Better Continents makes

        /// <summary>On every piece of a raised camp (int): the camp's number, so terr_scatterclear takes down those and nothing a player built.</summary>
        internal static readonly int CampKey = "TS_camp".GetStableHashCode();

        private const float VanillaRadius = 10000f;
        internal const float RaiseMetres = 250f;         // a camp goes up when a player is this near...
        internal const float NotOnTopOfMetres = 65f;     // ...and nobody this near, so neither a wall nor the ground moves under somebody
        private const float ApartMetres = 250f;         // from each other, and at least MinOutpostDistance from every outpost
        // The server levels a pad for the camp (Rules/CampTerrain.cs). How much the natural ground may rise and fall across it (56 m): rolling land is taken
        // from the start, and more only when a third of the tries found nothing. What the slope round it would come to is worked out for each spot (Level).
        // A longer slope looks gentler but reaches further into the hills: at 74 m every camp ended up in the Plains.
        internal static readonly float[] Relief = { 7f, 9f, 12f };
        private const float MostDug = 7f;               // any point of the ground moved, up or down
        private const float MostSteeper = 1f;           // metres per metre the slope may add to the land's own (the owner approved such an edge, 2026-12-10)
        private const float DryMetres = 1f;             // above the water
        private const int TurnAttempts = 20000;         // spots looked at for one camp in the land whose turn it is, before that land counts as full
        private const int AnyAttempts = 12000;          // ...and then in any land, before the world does
        private const int MostSpun = 500000;            // random spots altogether for one look-round: most are sea or another land, refused at once and not counted above
        private const float FromMiddleMetres = 500f;    // not on top of where everybody starts
        private const long FrameMilliseconds = 8;       // of one server frame
        private const float PassSeconds = 2f;

        private static readonly List<CampSite> _sites = new List<CampSite>();
        private static string _path;                    // the loaded world's file; null = nothing loaded
        private static bool _readFailed;
        private static float _nextPass;
        private static Job _job;

        private sealed class Job
        {
            internal int Wanted, Radius, Tried, Spun, Made, Missed;
            internal string Who;
            internal Action<bool, string> Done;
            /// <summary>It remembers every point it was asked about, so a fresh one is taken every few hundred spots (TryPick): a search of a big world would fill memory.</summary>
            internal GroundProbe Probe = new GroundProbe();
            internal int Looks;
            internal readonly List<CampSite> New = new List<CampSite>();

            /// <summary>The kinds of land this world has, taken in turn: picked blindly, nearly every camp lands in the Plains, the one biome that is mostly level.</summary>
            internal readonly List<Heightmap.Biome> Lands = new List<Heightmap.Biome>();
            internal int Turn;

            internal bool AnyLand => Lands.Count == 0;
            internal float ReliefNow => Relief[Math.Min(Relief.Length - 1, Tried * Relief.Length / (AnyLand ? AnyAttempts : TurnAttempts))];
        }

        /// <summary>The kinds of land found at a few thousand random spots, a world-making mod's own included; those a camp never stands in are left out.</summary>
        private static void FindLands(Job job)
        {
            for (int i = 0; i < 4000; i++)
            {
                RandomSpot(job.Radius, out float x, out float z);
                Heightmap.Biome b = WorldGenerator.instance.GetBiome(x, z);
                if (Buildable(b) && !job.Lands.Contains(b)) job.Lands.Add(b);
            }
        }

        /// <summary>Not where wood burns or snow buries it, and not in the sea.</summary>
        private static bool Buildable(Heightmap.Biome b) =>
            b != Heightmap.Biome.None && b != Heightmap.Biome.Ocean && b != Heightmap.Biome.AshLands && b != Heightmap.Biome.DeepNorth;

        private static void RandomSpot(float radius, out float x, out float z)
        {
            float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float r = Mathf.Sqrt(UnityEngine.Random.value) * radius;   // the root spreads them evenly over the disc instead of crowding the middle
            x = Mathf.Cos(ang) * r;
            z = Mathf.Sin(ang) * r;
        }

        internal static int HiddenCount => _sites.FindAll(s => !s.Raised).Count;
        internal static int RaisedCount => _sites.FindAll(s => s.Raised).Count;
        internal static IReadOnlyList<CampSite> Sites => _sites;

        // ─────────────────────────────────────────────────────────────
        // EVERY FRAME (the server)
        // ─────────────────────────────────────────────────────────────

        internal static void Tick()
        {
            ZNet net = ZNet.instance;
            if (net == null || !net.IsServer() || !TerritoryStore.IsLoaded || ZDOMan.instance == null || ZoneSystem.instance == null || ZNetScene.instance == null)
            {
                if (_path != null) Reset();
                return;
            }
            string path = Path.ChangeExtension(TerritoryStore.FilePath, null) + ".camps.txt";
            if (path != _path) Load(path);

            if (_job != null) Step(_job);
            if (Time.time < _nextPass) return;
            _nextPass = Time.time + PassSeconds;
            RaisePass();
        }

        private static void Reset()
        {
            _sites.Clear();
            _path = null;
            _readFailed = false;
            _job = null;
            _nextPass = 0f;
        }

        private static void Load(string path)
        {
            Reset();
            _path = path;
            if (!File.Exists(path)) return;
            try
            {
                int bad = 0;
                foreach (string line in File.ReadAllLines(path))
                {
                    CampSite s = CampSite.Parse(line);
                    if (s != null) _sites.Add(s);
                    else if (line.Trim().Length > 0 && !line.TrimStart().StartsWith("#", StringComparison.Ordinal)) bad++;
                }
                Plugin.Log.LogInfo($"Hidden outposts: {HiddenCount} still hidden, {RaisedCount} raised{(bad > 0 ? $", {bad} line(s) could not be read and are left out" : "")}.");
            }
            catch (Exception ex)
            {
                _sites.Clear();
                _readFailed = true;
                Plugin.Log.LogError($"Hidden outposts: {path} could not be read, so none is raised and the file is left as it is: {ex.Message}");
            }
        }

        private static bool Save(out string error)
        {
            error = null;
            try
            {
                var sb = new StringBuilder("# TerroritySmellatory: this world's hidden outposts (terr_scatterhidden). number x z facing territory (0 = still hidden)\n");
                foreach (CampSite s in _sites) sb.Append(s.Line()).Append('\n');
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                string tmp = _path + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(_path)) File.Replace(tmp, _path, _path + ".bak");
                else File.Move(tmp, _path);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Plugin.Log.LogError($"Hidden outposts: {_path} could not be saved: {ex}");
                return false;
            }
        }

        // ─────────────────────────────────────────────────────────────
        // WHAT AN ADMIN ASKS (Net/TerritoryServer.cs has checked who is asking)
        // ─────────────────────────────────────────────────────────────

        /// <summary>How far the world's land goes from its middle: its farthest place, and never less than the game's own size.</summary>
        internal static float WorldReach()
        {
            float far = 0f;
            foreach (ZoneSystem.LocationInstance at in ZoneSystem.instance.m_locationInstances.Values)
                far = Mathf.Max(far, at.m_position.x * at.m_position.x + at.m_position.z * at.m_position.z);
            return Mathf.Clamp(Mathf.Sqrt(far), VanillaRadius, MaxRadius);
        }

        /// <summary>
        /// Starts picking spots; <paramref name="done"/> gets the answer, at once when it cannot be done, else when the last spot is picked.
        /// <paramref name="radius"/> 0 is the whole world, whatever its size.
        /// </summary>
        internal static void Scatter(int count, int radius, string who, Action<bool, string> done)
        {
            string no = !CaptureStandards.KitPresent ? WireText.Say("ts_wire_scatter_no_kit")
                : _job != null ? WireText.Say("ts_wire_scatter_busy")
                : _path == null || _readFailed || !GroundProbe.Ready ? WireText.Say("ts_wire_scatter_not_ready")
                : null;
            if (no != null)
            {
                done(false, no);
                return;
            }
            _job = new Job
            {
                Wanted = Mathf.Clamp(count, 1, MaxCount),
                Radius = radius <= 0 ? (int)WorldReach() : Mathf.Clamp(radius, MinRadius, MaxRadius),
                Who = who,
                Done = done
            };
            FindLands(_job);
        }

        /// <summary>The count, then a line for each camp with where it is. For an admin's console: the first line alone goes on the screen (TerritoryClient.Deliver).</summary>
        internal static string Status() => WireText.Say("ts_wire_scatter_status", HiddenCount, RaisedCount) + Where(_sites);

        private static string Where(IEnumerable<CampSite> sites)
        {
            var sb = new StringBuilder();
            foreach (CampSite s in sites)
            {
                sb.Append("\n  #").Append(s.Id).Append(" at ").Append(F(s.X)).Append(' ').Append(F(s.Z));
                sb.Append(" (x z), ").Append(WorldGenerator.instance.GetBiome(s.X, s.Z)).Append(", ").Append(F(Mathf.Sqrt(s.X * s.X + s.Z * s.Z))).Append(" m from the middle: ");
                if (!s.Raised)
                {
                    sb.Append("still hidden");
                    continue;
                }
                Territory t = TerritoryStore.Get(s.TerritoryId);
                sb.Append(t == null ? "raised, its territory since deleted" : $"raised as outpost #{t.Id} '{t.DisplayName}', {(t.IsHeld ? "held by " + t.HolderName : "unclaimed")}");
            }
            return sb.ToString();
        }

        internal static string F(float v) => v.ToString("0", CultureInfo.InvariantCulture);

        private static void Step(Job job)
        {
            try
            {
                Stopwatch clock = Stopwatch.StartNew();
                while (job.Made + job.Missed < job.Wanted && clock.ElapsedMilliseconds < FrameMilliseconds)
                {
                    if (TryPick(job, out CampSite site))
                    {
                        job.New.Add(site);
                        job.Made++;
                        job.Tried = job.Spun = 0;
                        job.Turn++;
                    }
                    else if (job.Tried >= (job.AnyLand ? AnyAttempts : TurnAttempts) || ++job.Spun >= MostSpun)
                    {
                        if (!job.AnyLand)
                        {
                            // This land has no room for another: it has no more turns. With none left, any land will do.
                            job.Lands.RemoveAt(job.Turn % job.Lands.Count);
                            job.Tried = job.Spun = 0;
                            continue;
                        }
                        job.Missed = job.Wanted - job.Made;   // no spot at the loosest: there is none for the rest either
                    }
                }
                if (job.Made + job.Missed < job.Wanted) return;
            }
            catch (Exception ex)
            {
                _job = null;
                Plugin.Log.LogError($"Hidden outposts: picking spots failed, and none was kept: {ex}");
                job.Done(false, WireText.Say("ts_wire_server_error", ex.Message));
                return;
            }

            _job = null;
            int next = 1;
            foreach (CampSite s in _sites) next = Math.Max(next, s.Id + 1);
            foreach (CampSite s in job.New) s.Id = next++;
            _sites.AddRange(job.New);
            if (!Save(out string error))
            {
                _sites.RemoveAll(job.New.Contains);
                job.Done(false, WireText.Say("ts_wire_scatter_not_saved", error));
                return;
            }
            string where = Where(job.New);
            Plugin.Log.LogInfo($"Hidden outposts: {job.Who} hid {job.Made} of {job.Wanted} within {job.Radius} m.{where}");
            job.Done(job.Made > 0, WireText.Say("ts_wire_scatter_done", job.Made, job.Wanted, job.Radius) + where);
        }

        // ─────────────────────────────────────────────────────────────
        // PICKING A SPOT: the cheapest question first
        // ─────────────────────────────────────────────────────────────

        private static bool TryPick(Job job, out CampSite site)
        {
            site = null;
            RandomSpot(job.Radius, out float x, out float z);
            if (Within(x, z, 0f, 0f, FromMiddleMetres)) return false;

            Heightmap.Biome biome = WorldGenerator.instance.GetBiome(x, z);
            if (job.AnyLand ? !Buildable(biome) : biome != job.Lands[job.Turn % job.Lands.Count]) return false;
            if (++job.Looks % 300 == 0) job.Probe = new GroundProbe();
            job.Tried++;   // a spot in the right land: only these count, so a scarce land gets as fair a look as a common one

            float apart = Mathf.Max(ApartMetres, TSConfig.MinOutpostDistance.Value);
            foreach (CampSite s in _sites)
                if (!s.Raised && Within(s.X, s.Z, x, z, apart)) return false;
            foreach (CampSite s in job.New)
                if (Within(s.X, s.Z, x, z, apart)) return false;

            if (!GroundAllows(x, z, apart)) return false;
            if (NearLocation(x, z)) return false;   // before the ground: a few lookups against hundreds of heights
            if (!Level(job.Probe, x, z, job.ReliefNow)) return false;
            if (PlayerBuilt(x, z)) return false;

            site = new CampSite { X = x, Z = z, Yaw = UnityEngine.Random.Range(0, 16) * 22.5f };
            return true;
        }

        internal static bool Within(float ax, float az, float bx, float bz, float metres)
        {
            float dx = ax - bx, dz = az - bz;
            return dx * dx + dz * dz < metres * metres;
        }

        /// <summary>No territory under any of it (a safe zone must never gain a war camp), and far enough from every outpost.</summary>
        private static bool GroundAllows(float x, float z, float apart)
        {
            foreach (Territory t in TerritoryIndex.All)
            {
                if (t.IsCapturable)
                {
                    t.GetStandardPoint(out float cx, out float cz);
                    if (Within(cx, cz, x, z, apart)) return false;
                }
                if (t.Ground.Contains(new Vector3(x, 0f, z))) return false;
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    if (t.Ground.Contains(new Vector3(x + Mathf.Cos(a) * 30f, 0f, z + Mathf.Sin(a) * 30f))) return false;
                }
            }
            return true;
        }

        /// <summary>Dry, no lava, and level enough under the whole camp: the middle, then three rings, the widest first.</summary>
        internal static bool Level(GroundProbe probe, float x, float z, float relief)
        {
            float floor = GroundProbe.WaterLevel + DryMetres;
            float low = probe.HeightAt(x, z), high = low;
            if (low < floor) return false;
            for (int ring = 3; ring >= 1; ring--)
            {
                float r = CampLayout.Radius * ring / 3f;
                int n = ring * 6;
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n;
                    float px = x + Mathf.Cos(a) * r, pz = z + Mathf.Sin(a) * r;
                    float h = probe.HeightAt(px, pz);
                    if (h < floor) return false;
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                    if (high - low > relief) return false;
                    if (GroundProbe.IsLava(new Vector3(px, h, pz))) return false;
                }
            }

            // The slope back to the land, as it would really be dug: along 24 lines out from the wall, no point moved further than the game allows, and nowhere a bank.
            float pad = PadHeight(probe, x, z);   // as Raise will have it
            int seed = CampTerrain.Seed(x, z);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 12f, cos = Mathf.Cos(a), sin = Mathf.Sin(a), last = float.NaN;
                for (float r = CampLayout.Radius; r < CampTerrain.Reach; r += 4f)
                {
                    float px = x + cos * r, pz = z + sin * r;
                    float h = probe.HeightAt(px, pz);
                    float change = CampTerrain.Shaped(h, pad, px, pz, r, seed) - h;
                    if (Mathf.Abs(change) > MostDug || h + change < floor - DryMetres) return false;
                    if (Mathf.Abs(change - last) > MostSteeper * 4f) return false;   // NaN the first time: false
                    last = change;
                }
            }

            // Lines have gaps a narrow bank fits between, so a spot that passed them is looked at whole, every 2 m, before it is taken.
            const int n2 = (int)(CampTerrain.Reach / 2f) + 1, side = 2 * n2 + 1;
            var old = new float[side, side];
            var now = new float[side, side];
            for (int i = 0; i < side; i++)
                for (int j = 0; j < side; j++)
                {
                    float dx = (i - n2) * 2f, dz = (j - n2) * 2f;
                    float h = old[i, j] = probe.HeightAt(x + dx, z + dz);
                    now[i, j] = CampTerrain.Shaped(h, pad, x + dx, z + dz, Mathf.Sqrt(dx * dx + dz * dz), seed);
                    if (Mathf.Abs(now[i, j] - h) > MostDug) return false;
                    if (i > 0 && Steeper(old[i - 1, j], h, now[i - 1, j], now[i, j])) return false;
                    if (j > 0 && Steeper(old[i, j - 1], h, now[i, j - 1], now[i, j])) return false;
                }
            return true;
        }

        private static bool Steeper(float oldA, float oldB, float nowA, float nowB) => Mathf.Abs(nowB - nowA) - Mathf.Abs(oldB - oldA) > MostSteeper * 2f;

        /// <summary>A place of the game's own (a village, a crypt, a boss stone), built already or still to come, whose ground the camp would touch.</summary>
        private static bool NearLocation(float x, float z)
        {
            Vector2s zone = ZoneSystem.GetZone(new Vector3(x, 0f, z));
            for (int dx = -2; dx <= 2; dx++)
                for (int dz = -2; dz <= 2; dz++)
                    if (ZoneSystem.instance.m_locationInstances.TryGetValue(new Vector2s(zone.x + dx, zone.y + dz), out ZoneSystem.LocationInstance at))
                    {
                        float reach = at.m_location != null ? at.m_location.m_exteriorRadius : 32f;
                        if (Within(at.m_position.x, at.m_position.z, x, z, reach + CampTerrain.Reach)) return true;
                    }
            return false;
        }

        internal static bool PlayerBuilt(float x, float z)
        {
            foreach (ZDO o in Near(new Vector3(x, 0f, z), NotOnTopOfMetres))
                if (o.GetLong(ZDOVars.s_creator, 0L) != 0L) return true;
            return false;
        }

        /// <summary>
        /// Every object within this many metres, measured flat, from the server's own sector lists (nothing need be loaded there). Asked through the game's
        /// own FindObjects, which is the one a world-size mod keeps right for a world wider than the game's 512 sectors.
        /// </summary>
        internal static List<ZDO> Near(Vector3 at, float metres)
        {
            var raw = new List<ZDO>();
            var seen = new HashSet<ZoneSystem.SectorIndex>();
            Vector2s zone = ZoneSystem.GetZone(at);
            int ring = Mathf.Max(1, Mathf.CeilToInt(metres / 64f));
            for (int dx = -ring; dx <= ring; dx++)
                for (int dz = -ring; dz <= ring; dz++)
                    ZDOMan.instance.FindObjects(new Vector2s(zone.x + dx, zone.y + dz), raw, seen);
            return raw.FindAll(z =>
            {
                if (z == null || !z.IsValid()) return false;
                Vector3 p = z.GetPosition();
                return Within(p.x, p.z, at.x, at.z, metres);
            });
        }

        // ─────────────────────────────────────────────────────────────
        // RAISING ONE
        // ─────────────────────────────────────────────────────────────

        private static void RaisePass()
        {
            if (_sites.Count == 0 || _readFailed || !TerritoryStore.Writable || !CaptureStandards.KitPresent) return;
            if (TerritoryStore.Territories.Count >= TSConfig.MaxTerritories.Value) return;
            Capture.EnsureFresh();
            foreach (CampSite s in _sites)
            {
                if (s.Raised) continue;
                bool near = false, onTop = false;
                foreach (Capture.Person p in Capture.People)
                {
                    if (!p.HasCharacter) continue;
                    if (Within(p.Pos.x, p.Pos.z, s.X, s.Z, RaiseMetres)) near = true;
                    if (Within(p.Pos.x, p.Pos.z, s.X, s.Z, NotOnTopOfMetres)) onTop = true;
                }
                if (!near || onTop || !Generated(s)) continue;
                Raise(s);
                return;   // one a pass
            }
        }

        private static bool Generated(CampSite s) => Generated(s.X, s.Z);

        internal static bool Generated(float x, float z)
        {
            foreach (Vector2s zone in CampTerrain.Zones(x, z))
                if (!ZoneSystem.instance.IsZoneGenerated(zone)) return false;
            return true;
        }

        /// <summary>Builds the camp and makes its territory. A spot somebody has since built on or claimed is given up instead. True when it stands.</summary>
        internal static bool Raise(CampSite s)
        {
            if (PlayerBuilt(s.X, s.Z) || !GroundAllows(s.X, s.Z, TSConfig.MinOutpostDistance.Value))
            {
                _sites.Remove(s);
                Save(out _);
                Plugin.Log.LogInfo($"Hidden outposts: #{s.Id} at ({F(s.X)}, {F(s.Z)}) was given up: somebody has built or claimed there since.");
                return false;
            }

            // Read now, not on the day it was picked: a hoe may have been there.
            GroundProbe before = Before(s.X, s.Z);
            float pad = PadHeight(before, s.X, s.Z);
            var middle = new Vector3(s.X, pad, s.Z);

            Territory record = CaptureStandards.CampRecord(OutpostNames.Next(TerritoryStore.Territories), middle);
            record.HalfX = record.HalfZ = Mathf.Max(record.HalfX, CampLayout.Radius + 2f);
            Territory made = TerritoryServer.ServerCreate(record, "hidden outpost", null, out string error, out _);
            if (made == null)
            {
                Plugin.Log.LogWarning($"Hidden outposts: #{s.Id} at ({F(s.X)}, {F(s.Z)}) could not be raised (tried again later): {error}");
                return false;
            }
            s.TerritoryId = made.Id;
            Save(out _);

            Build(s.X, s.Z, s.Yaw, s.Id, "Hidden outposts: #" + s.Id, before, pad, true, false, out int built, out int cleared, out int moved);
            Plugin.Log.LogInfo($"Hidden outposts: #{s.Id} raised as outpost #{made.Id} '{made.Name}' at ({F(s.X)}, {middle.y:0.#}, {F(s.Z)}): {built} of {CampLayout.Pieces.Length} pieces, {cleared} trees, rocks and plants cleared, {moved} points of ground levelled.");
            return true;
        }

        /// <summary>The ground as it is now, for every zone a camp here touches: a probe reads a zone's work when first asked, so all of it is asked before it changes.</summary>
        internal static GroundProbe Before(float x, float z)
        {
            var before = new GroundProbe();
            foreach (Vector2s zone in CampTerrain.Zones(x, z)) before.HeightAt(zone.x * 64f, zone.y * 64f);
            return before;
        }

        /// <summary>
        /// The camp itself (0.7.4: a method of its own, for Rules/PlacedCamps.cs too): the ground levelled, what grew there cleared, the pieces put up.
        /// <paramref name="key"/> goes on every piece. With <paramref name="missingOnly"/> a piece of this camp that still stands is left as it is.
        /// </summary>
        internal static void Build(float x0, float z0, float yaw, int key, string label, GroundProbe before, float pad, bool level, bool missingOnly,
            out int built, out int cleared, out int moved)
        {
            var middle = new Vector3(x0, pad, z0);
            // The ground first: everything after it stands on what it became. If it cannot be levelled the camp still goes up, each piece on the ground it finds.
            moved = 0;
            try
            {
                if (level) moved = CampTerrain.Level(x0, z0, pad, CampTerrain.Seed(x0, z0));
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"{label}: the ground could not be levelled, so the camp follows it as it is: {ex.Message}");
            }
            var probe = new GroundProbe();

            // What grew inside the walls goes; what grows on the slope round them moves up or down with the ground.
            cleared = 0;
            HashSet<int> growth = Growth();
            foreach (ZDO z in Near(middle, CampTerrain.Reach))
            {
                if (!growth.Contains(z.GetPrefab()) || z.GetLong(ZDOVars.s_creator, 0L) != 0L) continue;
                Vector3 at = z.GetPosition();
                if (Within(at.x, at.z, x0, z0, CampLayout.Radius))
                {
                    Destroy(z);
                    cleared++;
                    continue;
                }
                float shift = probe.HeightAt(at.x, at.z) - before.HeightAt(at.x, at.z);
                if (Mathf.Abs(shift) > 0.02f) CaptureStandards.WriteOwned(z, () => z.SetPosition(new Vector3(at.x, at.y + shift, at.z)));
            }

            built = 0;
            List<ZDO> standing = missingOnly ? Near(middle, CampLayout.Radius + 2f).FindAll(z => z.GetInt(CampKey, 0) == key) : null;
            foreach (CampPiece local in CampLayout.Pieces)
            {
                CampPiece p = CampLayout.Turned(local, yaw);
                int hash = p.Prefab.GetStableHashCode();
                if (!ZNetScene.instance.HasPrefab(hash)) continue;
                float x = x0 + p.X, z = z0 + p.Z;
                if (standing != null && standing.Exists(o => o.GetPrefab() == hash && Within(o.GetPosition().x, o.GetPosition().z, x, z, 0.5f))) continue;
                CaptureStandards.Author(hash, new Vector3(x, probe.HeightAt(x, z) + p.Up, z), p.Yaw, o =>
                {
                    o.Set(CampKey, key);
                    // Nobody is a member of an outpost nobody holds, so a shut gate would be shut to everyone: they stand open until somebody takes it.
                    if (p.Prefab == CampLayout.Gate) o.Set(ZDOVars.s_state, 1);
                    if (p.Prefab == CampLayout.Cache) o.Set(ZDOVars.s_addedDefaultItems, true);   // empty: the supply rule fills it for whoever holds it
                });
                built++;
            }
        }

        /// <summary>The middle of the highest and the lowest ground under the camp, so it digs as much as it fills; never down at the water.</summary>
        internal static float PadHeight(GroundProbe probe, float x, float z)
        {
            float low = float.MaxValue, high = float.MinValue;
            for (float dx = -CampLayout.Radius; dx <= CampLayout.Radius; dx += 4f)
                for (float dz = -CampLayout.Radius; dz <= CampLayout.Radius; dz += 4f)
                {
                    if (!Within(dx, dz, 0f, 0f, CampLayout.Radius)) continue;
                    float h = probe.HeightAt(x + dx, z + dz);
                    low = Mathf.Min(low, h);
                    high = Mathf.Max(high, h);
                }
            return Mathf.Max((low + high) * 0.5f, GroundProbe.WaterLevel + DryMetres + 0.5f);
        }

        /// <summary>What the world plants by itself (ZoneSystem's own vegetation list), by prefab.</summary>
        private static HashSet<int> Growth()
        {
            var set = new HashSet<int>();
            foreach (ZoneSystem.ZoneVegetation v in ZoneSystem.instance.m_vegetation)
                if (v != null && v.m_prefab != null) set.Add(v.m_prefab.name.GetStableHashCode());
            return set;
        }

        internal static void Destroy(ZDO z)
        {
            if (!z.IsOwner()) z.SetOwner(ZDOMan.GetSessionID());
            ZDOMan.instance.DestroyZDO(z);
        }

        // ─────────────────────────────────────────────────────────────
        // CLEARING
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Forgets every spot still hidden and takes down the raised camps nobody holds, with their territories. Left alone: a camp somebody holds, one whose
        /// cache has something in it, and everything a player built there (only pieces carrying the camp's own key go).
        /// </summary>
        internal static bool Clear(string who, out string answer)
        {
            if (_job != null)
            {
                answer = WireText.Say("ts_wire_scatter_busy");
                return false;
            }
            if (_path == null || _readFailed)
            {
                answer = WireText.Say("ts_wire_scatter_not_ready");
                return false;
            }

            int hidden = _sites.RemoveAll(s => !s.Raised), down = 0, left = 0;
            foreach (CampSite s in _sites.ToArray())
            {
                Territory t = TerritoryStore.Get(s.TerritoryId);
                List<ZDO> pieces = Near(new Vector3(s.X, 0f, s.Z), CampLayout.Radius + 2f).FindAll(z => z.GetInt(CampKey, 0) == s.Id);
                bool keep = t != null && t.IsHeld;
                foreach (ZDO z in pieces)
                    if (!CaptureStandards.ReadStacks(z.GetByteArray(ZDOVars.s_items), out int items, out _) || items > 0) keep = true;
                if (!keep && t != null && !TerritoryServer.ServerDelete(t, $"{who} cleared the hidden outposts: #{t.Id} '{t.Name}' goes")) keep = true;
                if (keep)
                {
                    left++;
                    continue;
                }
                if (t != null) Capture.Forget(t.Id);
                foreach (ZDO z in pieces) Destroy(z);
                _sites.Remove(s);
                down++;
            }
            bool saved = Save(out string error);
            Plugin.Log.LogInfo($"Hidden outposts: {who} cleared {hidden} hidden and {down} raised; {left} left standing.");
            answer = saved ? WireText.Say("ts_wire_scatter_cleared", hidden, down, left) : WireText.Say("ts_wire_scatter_not_saved", error);
            return saved;
        }
    }
}
