namespace TerroritySmellatory
{
    /// <summary>
    /// What THIS game was last told by the server about outposts, and nothing else (Rules/CaptureClient.cs writes it from RpcCapture and
    /// clears it with the session). Pure static state with no game types, so Territory.IsMember can read it and the harness can set it.
    /// </summary>
    /// <remarks>
    /// WHY THE GAME DOES NOT WORK OUT ITS OWN SIDE. Which guild a player is in lives in the Guilds mod on the SERVER's side of things; a
    /// client that reported its own guild would be believing itself. So the server tells each player who it is (<see cref="LocalPlayerId"/>)
    /// and which side it resolved that player to (<see cref="LocalSide"/>), and every rule here reads that. A listen host or a single-player
    /// game is told the same way (CaptureClient.DeliverLocal), so there is one path.
    /// </remarks>
    internal static class CaptureView
    {
        /// <summary>This game's player id, as the server knows it. 0 on a dedicated server (no player here) and before the server has spoken.</summary>
        public static long LocalPlayerId;

        /// <summary>This player's side as the SERVER resolved it (never the client's own guess). <see cref="CaptureSide.None"/> before the server has spoken.</summary>
        public static CaptureSide LocalSide;

        /// <summary>The outpost the player stands in, or null.</summary>
        public static CaptureStatus Status;

        /// <summary>The caller's clock value when <see cref="Status"/> last arrived. A reader drops a status older than 5 s: the server sends one a second while it is in force.</summary>
        public static float StatusAt;

        /// <summary>A session ended, or a world was left: nothing of the last one stays.</summary>
        public static void Reset()
        {
            LocalPlayerId = 0L;
            LocalSide = CaptureSide.None;
            Status = null;
            StatusAt = 0f;
        }

        /// <summary>Is <see cref="Status"/> about this outpost, and is its standard shielded?</summary>
        public static bool Shielded(int territoryId) =>
            Status != null && Status.TerritoryId == territoryId && Status.Phase == CapturePhase.Shielded;
    }
}
