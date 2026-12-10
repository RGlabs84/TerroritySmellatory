using System;
using System.Globalization;

namespace TerroritySmellatory
{
    /// <summary>One piece of a ready-made camp: where it stands from the capture point, how far above the ground, and which way it faces.</summary>
    public struct CampPiece
    {
        public readonly string Prefab;
        public readonly float X, Up, Z, Yaw;

        public CampPiece(string prefab, float x, float up, float z, float yaw)
        {
            Prefab = prefab;
            X = x;
            Up = up;
            Z = z;
            Yaw = yaw;
        }
    }

    /// <summary>
    /// The ready-made camp the hidden outposts are built from (0.7.2, Rules/ScatteredCamps.cs): an outpost a player built on one of the studio's own servers, piece for piece,
    /// read from that world's save (2026-12-10). The owner's word: it is the basic reference, and ANY change to it needs the
    /// owner's approval from pictures first. All of it is the war-camp kit's (GuildyMcWarface); the standard is not in the list, because a standard
    /// goes up only for whoever takes the outpost. The origin is the capture point, and the ground there was level.
    /// </summary>
    public static class CampLayout
    {
        public const string Gate = "OP_PalisadeGate";
        public const string Cache = "OP_SupplyCache";

        /// <summary>Everything stands within this many metres of the capture point.</summary>
        public const float Radius = 28f;

        public static readonly CampPiece[] Pieces =
        {
            new CampPiece("OP_CommandTent", 9.787f, 0.00f, -4.629f, 67.5f),
            new CampPiece("OP_WarTent", -4.166f, 0.00f, -9.329f, 270.0f),
            new CampPiece("OP_Bedroll", 9.414f, 0.10f, -2.554f, 67.5f),
            new CampPiece("OP_SupplyCache", 4.168f, 0.00f, -4.186f, 22.5f),
            new CampPiece("OP_WeaponRack", -3.989f, 0.00f, -6.499f, 202.5f),
            new CampPiece("OP_PalisadeGate", -14.912f, 0.00f, 2.457f, 112.5f),
            new CampPiece("OP_PalisadeGate", -5.413f, 0.00f, -20.480f, 22.5f),
            new CampPiece("OP_PalisadeGate", 8.025f, 0.00f, 11.956f, 202.5f),
            new CampPiece("OP_PalisadeGate", 17.524f, 0.00f, -10.982f, 292.5f),
            new CampPiece("OP_PalisadeWall", -15.295f, 0.00f, -0.315f, 67.5f),
            new CampPiece("OP_PalisadeWall", -14.530f, 0.00f, -2.162f, 67.5f),
            new CampPiece("OP_PalisadeWall", -13.765f, 0.00f, -4.010f, 67.5f),
            new CampPiece("OP_PalisadeWall", -13.223f, 0.00f, 4.687f, 157.5f),
            new CampPiece("OP_PalisadeWall", -13.000f, 0.00f, -5.858f, 67.5f),
            new CampPiece("OP_PalisadeWall", -12.234f, 0.00f, -7.705f, 67.5f),
            new CampPiece("OP_PalisadeWall", -11.469f, 0.00f, -9.553f, 67.5f),
            new CampPiece("OP_PalisadeWall", -11.375f, 0.00f, 5.452f, 157.5f),
            new CampPiece("OP_PalisadeWall", -10.704f, 0.00f, -11.401f, 67.5f),
            new CampPiece("OP_PalisadeWall", -9.939f, 0.00f, -13.248f, 67.5f),
            new CampPiece("OP_PalisadeWall", -9.528f, 0.00f, 6.217f, 157.5f),
            new CampPiece("OP_PalisadeWall", -9.174f, 0.00f, -15.096f, 67.5f),
            new CampPiece("OP_PalisadeWall", -8.409f, 0.00f, -16.943f, 67.5f),
            new CampPiece("OP_PalisadeWall", -7.680f, 0.00f, 6.983f, 157.5f),
            new CampPiece("OP_PalisadeWall", -7.644f, 0.00f, -18.791f, 67.5f),
            new CampPiece("OP_PalisadeWall", -5.832f, 0.00f, 7.748f, 157.5f),
            new CampPiece("OP_PalisadeWall", -3.985f, 0.00f, 8.513f, 157.5f),
            new CampPiece("OP_PalisadeWall", -2.642f, 0.00f, -20.863f, 337.5f),
            new CampPiece("OP_PalisadeWall", -2.137f, 0.00f, 9.278f, 157.5f),
            new CampPiece("OP_PalisadeWall", -0.794f, 0.00f, -20.098f, 337.5f),
            new CampPiece("OP_PalisadeWall", -0.289f, 0.00f, 10.043f, 157.5f),
            new CampPiece("OP_PalisadeWall", 1.053f, 0.00f, -19.333f, 337.5f),
            new CampPiece("OP_PalisadeWall", 1.558f, 0.00f, 10.808f, 157.5f),
            new CampPiece("OP_PalisadeWall", 2.901f, 0.00f, -18.568f, 337.5f),
            new CampPiece("OP_PalisadeWall", 3.406f, 0.00f, 11.573f, 157.5f),
            new CampPiece("OP_PalisadeWall", 4.749f, 0.00f, -17.803f, 337.5f),
            new CampPiece("OP_PalisadeWall", 5.254f, 0.00f, 12.339f, 157.5f),
            new CampPiece("OP_PalisadeWall", 6.596f, 0.00f, -17.037f, 337.5f),
            new CampPiece("OP_PalisadeWall", 8.444f, 0.00f, -16.272f, 337.5f),
            new CampPiece("OP_PalisadeWall", 10.255f, 0.00f, 10.266f, 247.5f),
            new CampPiece("OP_PalisadeWall", 10.292f, 0.00f, -15.507f, 337.5f),
            new CampPiece("OP_PalisadeWall", 11.021f, 0.00f, 8.419f, 247.5f),
            new CampPiece("OP_PalisadeWall", 11.786f, 0.00f, 6.571f, 247.5f),
            new CampPiece("OP_PalisadeWall", 12.139f, 0.00f, -14.742f, 337.5f),
            new CampPiece("OP_PalisadeWall", 12.551f, 0.00f, 4.724f, 247.5f),
            new CampPiece("OP_PalisadeWall", 13.316f, 0.00f, 2.876f, 247.5f),
            new CampPiece("OP_PalisadeWall", 13.987f, 0.00f, -13.977f, 337.5f),
            new CampPiece("OP_PalisadeWall", 14.081f, 0.00f, 1.028f, 247.5f),
            new CampPiece("OP_PalisadeWall", 14.846f, 0.00f, -0.819f, 247.5f),
            new CampPiece("OP_PalisadeWall", 15.611f, 0.00f, -2.667f, 247.5f),
            new CampPiece("OP_PalisadeWall", 15.835f, 0.00f, -13.212f, 337.5f),
            new CampPiece("OP_PalisadeWall", 16.376f, 0.00f, -4.515f, 247.5f),
            new CampPiece("OP_PalisadeWall", 17.142f, 0.00f, -6.362f, 247.5f),
            new CampPiece("OP_PalisadeWall", 17.907f, 0.00f, -8.210f, 247.5f),
            new CampPiece("OP_SignalBrazier", -16.908f, 0.00f, 0.057f, 202.5f),
            new CampPiece("OP_SignalBrazier", -2.878f, 0.00f, -23.047f, 202.5f),
            new CampPiece("OP_SignalBrazier", 11.000f, 0.00f, 11.466f, 202.5f),
            new CampPiece("OP_SignalBrazier", 19.568f, 0.00f, -8.884f, 202.5f),
            new CampPiece("OP_SpikeBarricade", -19.321f, 0.00f, -0.408f, 67.5f),
            new CampPiece("OP_SpikeBarricade", -16.439f, 0.00f, 6.485f, 135.0f),
            new CampPiece("OP_SpikeBarricade", -1.928f, 0.00f, -1.020f, 67.5f),
            new CampPiece("OP_SpikeBarricade", -0.218f, 0.00f, 1.891f, 157.5f),
            new CampPiece("OP_SpikeBarricade", 0.351f, 0.00f, -1.839f, 337.5f),
            new CampPiece("OP_SpikeBarricade", 2.364f, 0.00f, -0.037f, 270.0f),
            new CampPiece("OP_SpikeBarricade", 4.325f, 0.00f, 15.561f, 157.5f),
            new CampPiece("OP_SpikeBarricade", 10.908f, 0.00f, 17.998f, 202.5f),
            new CampPiece("OP_SpikeBarricade", 13.975f, 0.00f, 12.965f, 270.0f),
            new CampPiece("OP_SpikeBarricade", 19.479f, 0.00f, -14.876f, 337.5f),
            new CampPiece("OP_SpikeBarricade", 22.535f, 0.00f, -8.835f, 225.0f),
            new CampPiece("OP_SpikeBarricade", 23.881f, 0.00f, -13.834f, 292.5f),
        };

        /// <summary>The piece turned with the whole camp by <paramref name="yaw"/> degrees (Unity's way round: clockwise seen from above).</summary>
        public static CampPiece Turned(CampPiece p, float yaw)
        {
            double a = yaw * Math.PI / 180.0;
            double c = Math.Cos(a), s = Math.Sin(a);
            return new CampPiece(p.Prefab, (float)(p.X * c + p.Z * s), p.Up, (float)(p.Z * c - p.X * s), (p.Yaw + yaw) % 360f);
        }
    }

    /// <summary>
    /// One hidden outpost the server knows of: a spot it picked and has told no player about, or (once one has come near) one it has raised.
    /// One line of text each in worlds/&lt;world&gt;.camps.txt, beside the territory file.
    /// </summary>
    public sealed class CampSite
    {
        public int Id;
        public float X, Z, Yaw;

        /// <summary>The territory it became, or 0 while it is still hidden.</summary>
        public int TerritoryId;

        public bool Raised => TerritoryId != 0;

        public string Line() => string.Format(CultureInfo.InvariantCulture, "{0} {1:0.##} {2:0.##} {3:0.#} {4}", Id, X, Z, Yaw, TerritoryId);

        /// <summary>Null for a comment, a blank line or one that does not read.</summary>
        public static CampSite Parse(string line)
        {
            string[] w = (line ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length < 5 || w[0].StartsWith("#", StringComparison.Ordinal)) return null;
            var s = new CampSite();
            CultureInfo inv = CultureInfo.InvariantCulture;
            if (!int.TryParse(w[0], NumberStyles.Integer, inv, out s.Id) || s.Id <= 0) return null;
            if (!float.TryParse(w[1], NumberStyles.Float, inv, out s.X) || !float.TryParse(w[2], NumberStyles.Float, inv, out s.Z)) return null;
            if (!float.TryParse(w[3], NumberStyles.Float, inv, out s.Yaw) || !int.TryParse(w[4], NumberStyles.Integer, inv, out s.TerritoryId)) return null;
            if (float.IsNaN(s.X) || float.IsInfinity(s.X) || float.IsNaN(s.Z) || float.IsInfinity(s.Z) || float.IsNaN(s.Yaw) || float.IsInfinity(s.Yaw)) return null;
            return s;
        }
    }
}
