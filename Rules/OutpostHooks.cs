using System;
using System.Collections.Generic;

namespace TerroritySmellatory
{
    /// <summary>
    /// FOR ANOTHER MOD ON THE SERVER (0.7.4): how it has a say in which outposts can be taken, and puts its own in the world. Public, and only with types every
    /// mod knows, so it can be reached by name without a reference (GuildyMcWarface's season points are the first to use it).
    /// </summary>
    /// <remarks>
    /// THE SERVER ONLY, on the game's own thread. On a player's game nothing here is ever asked, and a call answers "no". WITHOUT such a mod both questions are
    /// empty and every outpost behaves as it did in 0.7.3. A question that throws counts as not asked, and is said in the log once a minute.
    /// The members here stay as they are for as long as <see cref="Version"/> is 1; a new one may be added.
    /// </remarks>
    public static class OutpostHooks
    {
        public const int Version = 1;

        /// <summary>
        /// Asked once a second for every outpost, with its territory's number: may it be taken just now? "No" shields a held outpost's standard and lets no
        /// capture start on neutral ground; a capture already running runs to its end.
        /// </summary>
        public static Func<int, bool> MayCapture;

        /// <summary>
        /// Asked once a second for an outpost with one side alone in its circle: how many times as fast as usual that side's bar rises. The territory's number,
        /// the side's guild number (0 for a player without a guild). Held between 0.1 and 10.
        /// </summary>
        public static Func<int, int, float> CaptureSpeed;

        /// <summary>The world and its territory list are loaded and can be saved: the calls below work.</summary>
        public static bool Ready => PlacedCamps.Ready;

        /// <summary>Puts an unclaimed outpost with a ready-made camp here, once: it is still there after a restart (<see cref="Placed"/>). Its territory's number, or 0 and why not.</summary>
        public static int Place(string name, float x, float z, float yaw, out string error) => PlacedCamps.Place(name, x, z, yaw, out error);

        /// <summary>The territory numbers of every outpost put in this world by <see cref="Place"/>.</summary>
        public static int[] Placed()
        {
            var ids = new List<int>();
            foreach (PlacedCamp c in PlacedCamps.All) if (TerritoryStore.Get(c.TerritoryId) != null) ids.Add(c.TerritoryId);
            return ids.ToArray();
        }

        /// <summary>An outpost as it is now. The holder is a guild's number, or a player's id, or neither. False when there is no such outpost.</summary>
        public static bool Read(int territoryId, out string name, out float x, out float z, out int holderGuild, out long holderPlayer)
        {
            Territory t = TerritoryStore.IsLoaded ? TerritoryStore.Get(territoryId) : null;
            name = ""; x = z = 0f; holderGuild = 0; holderPlayer = 0L;
            if (t == null || !t.IsCapturable) return false;
            name = t.Name;
            t.GetStandardPoint(out x, out z);
            holderGuild = t.HolderGuildId;
            holderPlayer = t.HolderPlayerId;
            return true;
        }

        /// <summary>Gives an outpost back to nobody and tells the players. No capture: nobody took it. True when it is nobody's now.</summary>
        public static bool Reset(int territoryId, string why) => PlacedCamps.Ready && PlacedCamps.Reset(territoryId, why);

        /// <summary>What is missing of a placed outpost's camp goes up again when a player next comes near.</summary>
        public static bool Renew(int territoryId) => PlacedCamps.Ready && PlacedCamps.Renew(territoryId);

        /// <summary>Takes away an outpost put here by <see cref="Place"/>, with its camp; what players built stays.</summary>
        public static bool Remove(int territoryId, string why) => PlacedCamps.Ready && PlacedCamps.Remove(territoryId, why);

        // ---- what the capture rule asks --------------------------------------------------------------------------------------------------------------

        internal static bool Open(int territoryId)
        {
            Func<int, bool> ask = MayCapture;
            if (ask == null) return true;
            try { return ask(territoryId); }
            catch (Exception ex) { Capture.LogEvery("hook-open", $"Capture: another mod's answer whether outpost #{territoryId} may be taken failed (it may): {ex.Message}"); return true; }
        }

        internal static float Rate(int territoryId, CaptureSide side)
        {
            Func<int, int, float> ask = CaptureSpeed;
            if (ask == null) return 1f;
            try
            {
                float r = ask(territoryId, side.GuildId);
                return !(r > 0f) || float.IsInfinity(r) ? 1f : Math.Min(10f, Math.Max(0.1f, r));
            }
            catch (Exception ex) { Capture.LogEvery("hook-rate", $"Capture: another mod's answer how fast outpost #{territoryId} is taken failed (as usual): {ex.Message}"); return 1f; }
        }
    }
}
