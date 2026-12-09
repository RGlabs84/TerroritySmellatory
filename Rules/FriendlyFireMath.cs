namespace TerroritySmellatory
{
    /// <summary>What becomes of one hit from another player, on the victim's own game (Rules/FriendlyFire.cs).</summary>
    internal enum FriendlyFireVerdict
    {
        /// <summary>Not this rule's business: the game, and Groups' and Guilds' own patches, decide as they always did.</summary>
        Pass,

        /// <summary>A mate's hit that would do harm: refused whole, as if it never landed.</summary>
        Block,

        /// <summary>
        /// Both stand on the same duel ground: the hit goes through, and is marked so Groups' and Guilds' own friendly-fire patches let it
        /// through too (they stop a mate's hit unless it carries their "friendly area blast" mark, HitData.m_weakSpot = -23749).
        /// </summary>
        Duel
    }

    /// <summary>
    /// The friendly-fire rule (0.7.1) as a pure function, so the off-game harness can try every case. Nothing here touches the game.
    /// </summary>
    /// <remarks>
    /// WHY THIS EXISTS. Groups 1.2.12 and Guilds 1.1.14 each refuse a mate's hit on the victim's game (Character.RPC_Damage prefix), but both
    /// let through any area blast whose Aoe.m_hitFriendly is set - the game's default for every Aoe - so heals still reach mates. The same
    /// exception let damaging blasts through: bombs, fire and staff explosions, and Runic's spells, which set m_hitFriendly whenever the caster
    /// has PvP on (always, under a war world). The owner, 2026-12-08: "our world wide pvp needs to respect groups and guilds to the point where
    /// there is no friendly fire from group/guildmates". So this rule judges a mate's hit by what it DOES, not by what kind of hit it is.
    /// </remarks>
    internal static class FriendlyFireMath
    {
        /// <summary>The mark Groups and Guilds both put on a "friendly area blast" (their IsFriendlyAoe), and let through.</summary>
        internal const short FriendlyMark = -23749;

        /// <summary>The game's stagger rule: a hit whose stagger multiplier is 100 or more staggers on its own (Character.RPC_Damage).</summary>
        internal const float StaggerOnItsOwn = 100f;

        /// <summary>
        /// Does this hit do harm? Any damage at all, any push, a stagger on its own, or a harmful status effect (burning, poison, frost, wet,
        /// a harpoon...: the caller names it). A hit with none of them - a heal, a shield, eitr, a buff - does none.
        /// </summary>
        internal static bool IsHarmful(float totalDamage, float pushForce, float staggerMultiplier, bool harmfulStatus) =>
            totalDamage > 0f || pushForce > 0f || staggerMultiplier >= StaggerOnItsOwn || harmfulStatus;

        /// <param name="mate">The attacker is in the victim's Groups group or Guilds guild (and is another player).</param>
        /// <param name="bothOnSameDuelGround">Attacker and victim both stand on the same territory with the Duel rule.</param>
        /// <param name="friendlyFireAllowed">The server's FriendlyFireBetweenMates (On: this rule leaves mates to Groups and Guilds).</param>
        /// <param name="harmful"><see cref="IsHarmful"/> for the hit.</param>
        internal static FriendlyFireVerdict Decide(bool mate, bool bothOnSameDuelGround, bool friendlyFireAllowed, bool harmful)
        {
            if (!mate) return FriendlyFireVerdict.Pass;
            if (bothOnSameDuelGround) return FriendlyFireVerdict.Duel;
            if (friendlyFireAllowed) return FriendlyFireVerdict.Pass;
            return harmful ? FriendlyFireVerdict.Block : FriendlyFireVerdict.Pass;
        }

        /// <summary>Two territory ids (0 = not duel ground) are the same duel ground.</summary>
        internal static bool SameDuelGround(int victimDuelId, int attackerDuelId) => victimDuelId != 0 && victimDuelId == attackerDuelId;
    }
}
