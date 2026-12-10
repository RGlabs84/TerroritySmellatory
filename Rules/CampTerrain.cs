using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerroritySmellatory
{
    // THE GROUND UNDER A HIDDEN OUTPOST (0.7.2; the owner, 2026-12-10: "apply a noise area leveling"). The camp's layout was built on level ground, and most
    // of a world is not level, so the server levels a pad for it: flat under every piece but for a few centimetres of unevenness, and round it a slope back
    // to the land whose edge wanders in and out with the same noise, so it reads as a shelf in the hill and not as a disc stamped into it.
    //
    // HOW. The server has no Heightmap anywhere (libs-Tools TERRAIN-COMPILER-AND-OPS-FACTS section 7), so there is nothing to run a hoe on. It writes what a
    // hoe leaves behind: each 64 m zone's _TerrainCompiler object carries one height change per point of a 65 x 65 grid (TerrainComp.Save and Load, 1.0.32,
    // data version 2), and every game that loads the zone applies it. Work somebody has already done there is read first and kept outside the pad. Nothing is
    // painted: grass stays grass.
    //
    // The change is stored as a LEVEL delta (a smooth one is held to 1 m) and the game never moves a point more than 8 m from its natural height.
    // ScatteredCamps picks ground that needs far less.
    internal static class CampTerrain
    {
        /// <summary>No point further than this from the capture point is moved.</summary>
        internal const float Reach = 60f;

        private const float PadMetres = CampLayout.Radius + 1f;   // level at least this far out: everything the camp has stands inside it
        private const float MaxDelta = 7.5f;
        private const int Pitch = 65, Points = Pitch * Pitch;
        private const int DataVersion = 2;                        // TerrainComp.terrainCompVersion
        private const string CompilerPrefab = "_TerrainCompiler";

        /// <summary>
        /// The height a point <paramref name="d"/> metres out ends at, from what it is now. <paramref name="seed"/> is the camp's own, so each has its own edge,
        /// and asking twice gives the same ground.
        /// </summary>
        internal static float Shaped(float now, float pad, float x, float z, float d, int seed)
        {
            if (d >= Reach) return now;
            float ox = seed * 37.7f + 1000f, oz = seed * 91.3f + 1000f;
            // Two sizes of noise: bays and spurs some 20 m across, and a finer ripple on them.
            float wide = Mathf.Clamp01(Mathf.PerlinNoise((x + ox) * 0.045f + 5000f, (z + oz) * 0.045f + 5000f));
            float fine = Mathf.Clamp01(Mathf.PerlinNoise((x - oz) * 0.17f + 5000f, (z + ox) * 0.17f + 5000f));
            float start = PadMetres + 5f * wide;
            float end = Mathf.Min(Reach, start + 17f + 8f * fine);   // 29 + 5 + 17 + 8 = 59 at the most

            float t = Mathf.Clamp01((d - start) / (end - start));
            float keep = 1f - t * t * (3f - 2f * t);   // 1 on the pad, 0 at the edge, level at both ends: no crease
            float target = pad + (fine - 0.5f) * 0.3f + (wide - 0.5f) * 0.2f;
            return Mathf.Lerp(now, target, keep);
        }

        /// <summary>A camp's own noise, from where it stands: the picker asks before the camp has a number.</summary>
        internal static int Seed(float x, float z) => (Mathf.RoundToInt(x) * 73 + Mathf.RoundToInt(z) * 179) & 1023;

        /// <summary>Every zone with a point that may move.</summary>
        internal static List<Vector2s> Zones(float x, float z)
        {
            Vector2s from = ZoneSystem.GetZone(new Vector3(x - Reach - 1f, 0f, z - Reach - 1f)), to = ZoneSystem.GetZone(new Vector3(x + Reach + 1f, 0f, z + Reach + 1f));
            var zones = new List<Vector2s>();
            for (int zx = from.x; zx <= to.x; zx++)
                for (int zz = from.y; zz <= to.y; zz++) zones.Add(new Vector2s(zx, zz));
            return zones;
        }

        /// <summary>Levels the ground for a camp and returns how many points moved. Everything is worked out before anything is written: an error leaves the land alone.</summary>
        internal static int Level(float x, float z, float pad, int seed)
        {
            var probe = new GroundProbe();   // as the ground is now, for every zone alike (two zones share the points along their border)
            var writes = new List<KeyValuePair<Vector2s, byte[]>>();
            var found = new Dictionary<Vector2s, ZDO>();
            int moved = 0;

            foreach (Vector2s zone in Zones(x, z))
            {
                ZDO compiler = Compiler(zone);
                Data data = Data.Read(compiler?.GetByteArray(ZDOVars.s_TCData));
                int here = 0;
                int gx0 = zone.x * 64 - 32, gz0 = zone.y * 64 - 32;
                for (int vz = 0; vz < Pitch; vz++)
                    for (int vx = 0; vx < Pitch; vx++)
                    {
                        int gx = gx0 + vx, gz = gz0 + vz;
                        float dx = gx - x, dz = gz - z;
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d >= Reach) continue;
                        float now = probe.HeightAt(gx, gz);
                        float want = Shaped(now, pad, gx, gz, d, seed);
                        if (Mathf.Abs(want - now) < 0.01f) continue;

                        int i = vz * Pitch + vx;
                        float natural = now - (data.Modified[i] ? data.Level[i] + data.Smooth[i] : 0f);
                        data.Modified[i] = true;
                        data.Level[i] = Mathf.Clamp(want - natural, -MaxDelta, MaxDelta);
                        data.Smooth[i] = 0f;
                        here++;
                    }
                if (here == 0) continue;
                moved += here;
                data.Operations++;
                data.LastPoint = new Vector3(x, pad, z);
                data.LastRadius = Reach;
                if (compiler != null) found[zone] = compiler;
                writes.Add(new KeyValuePair<Vector2s, byte[]>(zone, data.Bytes()));
            }

            foreach (KeyValuePair<Vector2s, byte[]> w in writes)
            {
                byte[] bytes = w.Value;
                if (found.TryGetValue(w.Key, out ZDO compiler)) CaptureStandards.WriteOwned(compiler, () => compiler.Set(ZDOVars.s_TCData, bytes));
                else Create(w.Key, bytes);
            }
            return moved;
        }

        /// <summary>The zone's own compiler object, or null when nobody has ever touched its ground. It stands exactly in the zone's middle.</summary>
        private static ZDO Compiler(Vector2s zone)
        {
            int hash = CompilerPrefab.GetStableHashCode();
            ZDO best = null;
            foreach (ZDO z in ScatteredCamps.Near(new Vector3(zone.x * 64f, 0f, zone.y * 64f), 2f))
                if (z.GetPrefab() == hash && (best == null || z.GetByteArray(ZDOVars.s_TCData) != null)) best = z;
            return best;
        }

        private static void Create(Vector2s zone, byte[] bytes)
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(CompilerPrefab);
            ZNetView view = prefab != null ? prefab.GetComponent<ZNetView>() : null;
            if (view == null) throw new InvalidOperationException("the game has no " + CompilerPrefab);
            ZDO made = CaptureStandards.Author(CompilerPrefab.GetStableHashCode(), new Vector3(zone.x * 64f, 0f, zone.y * 64f), 0f, z => z.Set(ZDOVars.s_TCData, bytes));
            made.Type = view.m_type;
            made.Distant = view.m_distant;
        }

        /// <summary>What TerrainComp keeps for one zone, in its own order (TerrainComp.Save).</summary>
        private sealed class Data
        {
            internal int Operations;
            internal Vector3 LastPoint;
            internal float LastRadius;
            internal readonly bool[] Modified = new bool[Points];
            internal readonly float[] Level = new float[Points], Smooth = new float[Points];
            private bool[] _painted = new bool[Points];
            private Color[] _paint = new Color[Points];
            private double _snowTimer;

            /// <summary>Throws on data that is not a 64 m zone's: somebody's work that cannot be read must not be written over.</summary>
            internal static Data Read(byte[] raw)
            {
                var d = new Data();
                if (raw == null) return d;
                var pkg = new ZPackage(Utils.Decompress(raw));
                int version = pkg.ReadInt();
                d.Operations = pkg.ReadInt();
                d.LastPoint = pkg.ReadVector3();
                d.LastRadius = pkg.ReadSingle();
                if (pkg.ReadInt() != Points) throw new InvalidOperationException("a zone's terrain data is not 65 x 65 points");
                for (int i = 0; i < Points; i++)
                {
                    if (!(d.Modified[i] = pkg.ReadBool())) continue;
                    d.Level[i] = pkg.ReadSingle();
                    d.Smooth[i] = pkg.ReadSingle();
                }
                int n = pkg.ReadInt();   // 64 x 64 in an old world's data: kept as it is, the game widens it when it loads
                d._painted = new bool[n];
                d._paint = new Color[n];
                for (int i = 0; i < n; i++)
                    if (d._painted[i] = pkg.ReadBool()) d._paint[i] = new Color(pkg.ReadSingle(), pkg.ReadSingle(), pkg.ReadSingle(), pkg.ReadSingle());
                if (version >= 2) d._snowTimer = pkg.ReadDouble();
                return d;
            }

            internal byte[] Bytes()
            {
                var pkg = new ZPackage();
                pkg.Write(DataVersion);
                pkg.Write(Operations);
                pkg.Write(LastPoint);
                pkg.Write(LastRadius);
                pkg.Write(Points);
                for (int i = 0; i < Points; i++)
                {
                    pkg.Write(Modified[i]);
                    if (!Modified[i]) continue;
                    pkg.Write(Level[i]);
                    pkg.Write(Smooth[i]);
                }
                pkg.Write(_painted.Length);
                for (int i = 0; i < _painted.Length; i++)
                {
                    pkg.Write(_painted[i]);
                    if (!_painted[i]) continue;
                    pkg.Write(_paint[i].r);
                    pkg.Write(_paint[i].g);
                    pkg.Write(_paint[i].b);
                    pkg.Write(_paint[i].a);
                }
                pkg.Write(_snowTimer);
                return Utils.Compress(pkg.GetArray());
            }
        }
    }
}
