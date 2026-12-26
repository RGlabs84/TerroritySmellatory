using System;
using System.Globalization;

namespace TerroritySmellatory
{
    /// <summary>
    /// One outpost another mod on the server put in the world (0.7.4, Rules/PlacedCamps.cs): where it is, which territory it is, and whether its camp stands.
    /// One line of text each in worlds/&lt;world&gt;.placed.txt, beside the territory file.
    /// </summary>
    public sealed class PlacedCamp
    {
        /// <summary>1 and up. Its pieces carry it as a NEGATIVE camp number, so no hidden outpost's number is ever the same.</summary>
        public int Id;
        public float X, Z, Yaw;
        public int TerritoryId;

        /// <summary>The camp stands as far as this rule knows (a wall broken since is the players' business). False: it goes up when somebody next comes near.</summary>
        public bool Built;

        /// <summary>The ground was levelled for it once: it is not done again.</summary>
        public bool Levelled;

        public int PieceKey => -Id;

        public string Line() => string.Format(CultureInfo.InvariantCulture, "{0} {1:0.##} {2:0.##} {3:0.#} {4} {5} {6}", Id, X, Z, Yaw, TerritoryId, Built ? 1 : 0, Levelled ? 1 : 0);

        /// <summary>Null for a comment, a blank line or one that does not read.</summary>
        public static PlacedCamp Parse(string line)
        {
            string[] w = (line ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (w.Length < 7 || w[0].StartsWith("#", StringComparison.Ordinal)) return null;
            var p = new PlacedCamp();
            CultureInfo inv = CultureInfo.InvariantCulture;
            if (!int.TryParse(w[0], NumberStyles.Integer, inv, out p.Id) || p.Id <= 0) return null;
            if (!float.TryParse(w[1], NumberStyles.Float, inv, out p.X) || !float.TryParse(w[2], NumberStyles.Float, inv, out p.Z) || !float.TryParse(w[3], NumberStyles.Float, inv, out p.Yaw)) return null;
            if (float.IsNaN(p.X) || float.IsInfinity(p.X) || float.IsNaN(p.Z) || float.IsInfinity(p.Z) || float.IsNaN(p.Yaw) || float.IsInfinity(p.Yaw)) return null;
            if (!int.TryParse(w[4], NumberStyles.Integer, inv, out p.TerritoryId) || p.TerritoryId <= 0) return null;
            p.Built = w[5] == "1";
            p.Levelled = w[6] == "1";
            return p;
        }
    }
}
