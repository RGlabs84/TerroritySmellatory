using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace TerroritySmellatory
{
    // OUTPOSTS ANOTHER MOD PUTS IN THE WORLD (0.7.4), through Rules/OutpostHooks.cs. The server alone does all of it; with no such mod nothing here exists.
    //
    // Each is an unclaimed outpost like one an admin marks: held by nobody, never expiring, counted for nobody. Unlike a hidden one (Rules/ScatteredCamps.cs)
    // it is no secret: its territory is there from the start, so it is on the map and has its name. Its camp is the same ready-made camp, and it goes up the
    // same way: when a player first comes near, because a zone nobody has been near is not generated and its trees would be planted through the tents.
    //
    // The list is kept in worlds/<world>.placed.txt, so a restart finds them again. A line whose territory an admin has deleted is dropped.
    internal static class PlacedCamps
    {
        private const float PassSeconds = 2f;
        private static readonly List<PlacedCamp> _camps = new List<PlacedCamp>();
        private static string _path;
        private static bool _readFailed;
        private static float _nextPass;

        internal static IReadOnlyList<PlacedCamp> All => _camps;
        internal static bool Ready => _path != null && !_readFailed && TerritoryStore.IsLoaded && TerritoryStore.Writable && GroundProbe.Ready;
        internal static PlacedCamp Of(int territoryId) => _camps.Find(c => c.TerritoryId == territoryId);

        internal static void Tick()
        {
            ZNet net = ZNet.instance;
            if (net == null || !net.IsServer() || !TerritoryStore.IsLoaded || ZDOMan.instance == null || ZoneSystem.instance == null || ZNetScene.instance == null)
            {
                _path = null;
                _camps.Clear();
                return;
            }
            string path = Path.ChangeExtension(TerritoryStore.FilePath, null) + ".placed.txt";
            if (path != _path) Load(path);
            if (_camps.Count == 0 || Time.time < _nextPass) return;
            _nextPass = Time.time + PassSeconds;
            RaisePass();
        }

        private static void Load(string path)
        {
            _camps.Clear();
            _path = path;
            _readFailed = false;
            if (!File.Exists(path)) return;
            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    PlacedCamp c = PlacedCamp.Parse(line);
                    if (c != null) _camps.Add(c);
                }
                Plugin.Log.LogInfo($"Placed outposts: {_camps.Count} read.");
            }
            catch (Exception ex)
            {
                _camps.Clear();
                _readFailed = true;
                Plugin.Log.LogError($"Placed outposts: {path} could not be read, so none is placed or raised and the file is left as it is: {ex.Message}");
            }
        }

        private static bool Save()
        {
            try
            {
                var sb = new StringBuilder("# TerroritySmellatory: outposts another mod placed in this world. number x z facing territory camp-stands ground-levelled\n");
                foreach (PlacedCamp c in _camps) sb.Append(c.Line()).Append('\n');
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                string tmp = _path + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(_path)) File.Replace(tmp, _path, null);
                else File.Move(tmp, _path);
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"Placed outposts: {_path} could not be saved: {ex.Message}");
                return false;
            }
        }

        /// <summary>A new unclaimed outpost here. Returns its territory's number, or 0 with the reason.</summary>
        internal static int Place(string name, float x, float z, float yaw, out string error)
        {
            error = null;
            if (!Ready) { error = "the territory list is not ready"; return 0; }
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z) || float.IsNaN(yaw) || float.IsInfinity(yaw)) { error = "not a place"; return 0; }
            var probe = new GroundProbe();
            Territory record = CaptureStandards.CampRecord(name, new Vector3(x, probe.HeightAt(x, z), z));
            record.HalfX = record.HalfZ = Mathf.Max(record.HalfX, CampLayout.Radius + 2f);
            Territory made = TerritoryServer.ServerCreate(record, "placed outpost", null, out error, out _);
            if (made == null) return 0;
            int next = 1;
            foreach (PlacedCamp c in _camps) next = Math.Max(next, c.Id + 1);
            _camps.Add(new PlacedCamp { Id = next, X = x, Z = z, Yaw = yaw, TerritoryId = made.Id });
            if (!Save())
            {
                _camps.RemoveAt(_camps.Count - 1);
                TerritoryServer.ServerDelete(made, $"placed outpost #{made.Id} '{made.Name}' goes again: it could not be written down");
                error = "it could not be written down";
                return 0;
            }
            Plugin.Log.LogInfo($"Placed outposts: '{made.Name}' is outpost #{made.Id} at ({ScatteredCamps.F(x)}, {ScatteredCamps.F(z)}); its camp goes up when a player first comes near.");
            if (!ScatteredCamps.Level(probe, x, z, ScatteredCamps.Relief[ScatteredCamps.Relief.Length - 1]))
                Plugin.Log.LogWarning($"Placed outposts: the ground of '{made.Name}' is steeper or wetter than a camp likes: look at it before anybody plays there.");
            return made.Id;
        }

        /// <summary>Back to nobody, its gates open (nobody is a member of an outpost nobody holds, so a shut gate would be shut to everyone).</summary>
        internal static bool Reset(int territoryId, string why)
        {
            Territory t = TerritoryStore.Get(territoryId);
            if (t == null || !Capture.ToNobody(t, why ?? "")) return false;
            PlacedCamp c = Of(territoryId);
            if (c == null) return true;
            int gate = CampLayout.Gate.GetStableHashCode();
            foreach (ZDO z in PiecesOf(c))
                if (z.GetPrefab() == gate && z.GetInt(ZDOVars.s_state, 0) == 0) CaptureStandards.WriteOwned(z, () => z.Set(ZDOVars.s_state, 1));
            return true;
        }

        /// <summary>What is missing of its camp goes up again when somebody next comes near. What stands, and everything a player built, stays.</summary>
        internal static bool Renew(int territoryId)
        {
            PlacedCamp c = Of(territoryId);
            if (c == null) return false;
            if (!c.Built) return true;
            c.Built = false;
            return Save();
        }

        /// <summary>The outpost and the pieces of its camp go; what a player built stays, and so does a piece with something in it.</summary>
        internal static bool Remove(int territoryId, string why)
        {
            PlacedCamp c = Of(territoryId);
            if (c == null) return false;
            Territory t = TerritoryStore.Get(territoryId);
            if (t != null)
            {
                if (!TerritoryServer.ServerDelete(t, $"placed outpost #{t.Id} '{t.Name}' goes ({why})")) return false;
                Capture.Forget(t.Id);
            }
            foreach (ZDO z in PiecesOf(c))
                if (CaptureStandards.ReadStacks(z.GetByteArray(ZDOVars.s_items), out int items, out _) && items == 0) ScatteredCamps.Destroy(z);
            _camps.Remove(c);
            return Save();
        }

        internal static List<ZDO> PiecesOf(PlacedCamp c) =>
            ScatteredCamps.Near(new Vector3(c.X, 0f, c.Z), CampLayout.Radius + 2f).FindAll(z => z.GetInt(ScatteredCamps.CampKey, 0) == c.PieceKey);

        private static void RaisePass()
        {
            if (_readFailed || !TerritoryStore.Writable) return;
            if (_camps.RemoveAll(c => TerritoryStore.Get(c.TerritoryId) == null) > 0) Save();   // an admin deleted its territory
            if (!CaptureStandards.KitPresent) return;
            Capture.EnsureFresh();
            foreach (PlacedCamp c in _camps)
            {
                if (c.Built) continue;
                bool near = false, onTop = false;
                foreach (Capture.Person p in Capture.People)
                {
                    if (!p.HasCharacter) continue;
                    if (ScatteredCamps.Within(p.Pos.x, p.Pos.z, c.X, c.Z, ScatteredCamps.RaiseMetres)) near = true;
                    if (ScatteredCamps.Within(p.Pos.x, p.Pos.z, c.X, c.Z, ScatteredCamps.NotOnTopOfMetres)) onTop = true;
                }
                if (!near || onTop || !ScatteredCamps.Generated(c.X, c.Z)) continue;
                Raise(c);
                return;   // one a pass
            }
        }

        internal static void Raise(PlacedCamp c)
        {
            Territory t = TerritoryStore.Get(c.TerritoryId);
            GroundProbe before = ScatteredCamps.Before(c.X, c.Z);
            float pad = ScatteredCamps.PadHeight(before, c.X, c.Z);
            // Ground a player has built on is not moved under what stands there.
            bool level = !c.Levelled && !ScatteredCamps.PlayerBuilt(c.X, c.Z);
            ScatteredCamps.Build(c.X, c.Z, c.Yaw, c.PieceKey, $"Placed outposts: '{t?.Name}'", before, pad, level, true, out int built, out int cleared, out int moved);
            c.Built = true;
            c.Levelled |= level;
            Save();
            Plugin.Log.LogInfo($"Placed outposts: the camp of #{c.TerritoryId} '{t?.Name}' is up at ({ScatteredCamps.F(c.X)}, {pad:0.#}, {ScatteredCamps.F(c.Z)}): {built} of {CampLayout.Pieces.Length} pieces, " +
                               $"{cleared} trees, rocks and plants cleared, {moved} points of ground levelled.");
        }
    }
}
