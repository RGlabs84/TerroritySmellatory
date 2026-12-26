using System;

namespace TerroritySmellatory
{
    // Capturable outposts (0.7.0). The plain types the capture rule is built from: who a side is, what a player standing in an outpost is
    // shown, and what the server tells everyone. Pure data with no game state, compiled into the off-game harness; the rule itself is
    // Core/CaptureMath.cs, and what a client was last told is Core/CaptureView.cs. Rules/Capture.cs (the server's once-a-second step) and
    // Rules/CaptureClient.cs (the player's game) are written against exactly these names.

    /// <summary>
    /// One side of a fight for an outpost: a guild (Smoothbrain's Guilds mod: id and name) or a guildless player alone (player id and name).
    /// Anyone can be a side, so anyone can take and hold.
    /// </summary>
    /// <remarks>
    /// EQUALITY is by the number, never the name: a guild side by <see cref="GuildId"/>, a player side by <see cref="PlayerId"/>, and a guild
    /// side NEVER equals a player side even when the two numbers are the same (guild 7 and player 7 are different sides). A guild can be
    /// renamed and a player can change name; the name is for showing and is ignored here. A side with a guild id is a guild whatever its
    /// player id says, so a record that carries both reads as the guild (Territory.Holder does the same).
    /// </remarks>
    public struct CaptureSide : IEquatable<CaptureSide>
    {
        public int GuildId;
        public long PlayerId;

        /// <summary>For showing only. Null on <see cref="None"/>; the factories below never leave it null.</summary>
        public string Name;

        public static readonly CaptureSide None = default(CaptureSide);

        public bool IsNone => GuildId == 0 && PlayerId == 0L;

        public bool IsGuild => GuildId != 0;

        public static CaptureSide Guild(int id, string name) => new CaptureSide { GuildId = id, PlayerId = 0L, Name = name ?? "" };

        public static CaptureSide Player(long id, string name) => new CaptureSide { GuildId = 0, PlayerId = id, Name = name ?? "" };

        public bool Equals(CaptureSide other) =>
            (GuildId != 0 || other.GuildId != 0) ? GuildId == other.GuildId : PlayerId == other.PlayerId;

        public override bool Equals(object obj) => obj is CaptureSide other && Equals(other);

        public override int GetHashCode() => GuildId != 0 ? (GuildId * 397) ^ 0x5bd1e995 : PlayerId.GetHashCode();

        public static bool operator ==(CaptureSide a, CaptureSide b) => a.Equals(b);

        public static bool operator !=(CaptureSide a, CaptureSide b) => !a.Equals(b);

        public override string ToString() =>
            IsNone ? "(nobody)" : IsGuild ? $"guild {GuildId} '{Name}'" : $"player {PlayerId} '{Name}'";
    }

    /// <summary>What an outpost is doing right now, for the bar a player sees. PERSISTED on the wire - append only.</summary>
    public enum CapturePhase
    {
        /// <summary>Nothing is happening: no progress, or progress held for a reason that is not a fight.</summary>
        Idle = 0,

        /// <summary>One side is alone in the circle and its progress is filling.</summary>
        Rising = 1,

        /// <summary>Two or more sides are in the circle: nothing moves.</summary>
        Contested = 2,

        /// <summary>The progress owner is not in the circle and its progress is draining, at twice the rate it fills.</summary>
        Falling = 3,

        /// <summary>The standard takes no damage (locked, or its holders are away) so no progress can start. See <see cref="ShieldReason"/>.</summary>
        Shielded = 4
    }

    /// <summary>Why a held outpost cannot be taken right now. Append only.</summary>
    public enum ShieldReason
    {
        None = 0,

        /// <summary>It changed hands less than CaptureLockMinutes ago.</summary>
        Locked = 1,

        /// <summary>None of its holders are awake (connected now or within DefenderGraceMinutes), and they have not been away so long that it is abandoned.</summary>
        HoldersAway = 2,

        /// <summary>0.7.4: another mod on the server keeps it shut just now (Rules/OutpostHooks.cs, MayCapture). Unlike the two above it can also be the
        /// answer for an outpost nobody holds: no bar starts there.</summary>
        Closed = 3
    }

    /// <summary>One outpost's live state, as the server tells a player standing in it.</summary>
    public sealed class CaptureStatus
    {
        public int TerritoryId;
        public CapturePhase Phase;

        /// <summary>0 to 1.</summary>
        public float Progress;

        /// <summary>The progress owner's name; "" when there is none.</summary>
        public string SideName = "";

        public ShieldReason Shield;

        /// <summary>While <see cref="ShieldReason.Locked"/>: how long the lock has left. 0 otherwise.</summary>
        public int LockSecondsLeft;
    }

    /// <summary>
    /// One thing the server tells players happened. What the server SENDS is never a sentence: it is a kind with names in it, and each
    /// player's own game words it in that player's language. Append only.
    /// </summary>
    public enum CaptureNoticeKind
    {
        /// <summary>To the holders: Text0 = outpost name.</summary>
        UnderAttack = 1,

        /// <summary>To everyone: Text0 = side name, Text1 = outpost name.</summary>
        Taken = 2,

        /// <summary>To everyone: the standard fell. Text0 = outpost name, Text1 = old holder's name.</summary>
        Fallen = 3,

        /// <summary>To everyone: Text0 = side name, Text1 = outpost name.</summary>
        Founded = 4,

        /// <summary>To the builder: Number = <see cref="FoundRefusal"/>; the client refunds the standard's cost.</summary>
        FoundRefused = 5,

        /// <summary>To everyone: a founded outpost nobody took is gone. Text0 = outpost name.</summary>
        Expired = 6,

        /// <summary>To the holders: a standard that fell while shielded was put back. Text0 = outpost name.</summary>
        Restored = 7,

        /// <summary>0.7.2, to the ADMIN who built a standard with no building cost: it marked an unclaimed outpost. Text0 = outpost name. The
        /// standard itself comes down (an unclaimed outpost has none), so the client refunds one it paid for.</summary>
        Marked = 8,

        /// <summary>0.7.4, to everyone: the outpost is nobody's again, by the server's own rule and by no fight (Rules/OutpostHooks.cs, Reset). Text0 = outpost name.</summary>
        Reset = 9
    }

    /// <summary>Why a standard built by a player did not found an outpost. Carried as the Number of a FoundRefused notice. Append only.</summary>
    public enum FoundRefusal
    {
        Disabled = 1,
        TooMany = 2,
        TooClose = 3,
        InsideTerritory = 4,
        UnknownBuilder = 5,
        TooManyTerritories = 6,
        ReadOnly = 7
    }

    public sealed class CaptureNotice
    {
        public CaptureNoticeKind Kind;
        public string Text0 = "";
        public string Text1 = "";
        public int Number;
    }
}
