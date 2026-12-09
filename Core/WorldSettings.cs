using System;

namespace TerroritySmellatory
{
    /// <summary>
    /// What holds for the WHOLE world, wherever no territory says otherwise (0.6.0). One setting so far: the world's PvP rule.
    /// </summary>
    /// <remarks>
    /// THE WORLD'S PvP RULE is the rule of open country, and of every territory that leaves PvP alone. A territory that sets its
    /// own rule - forced off for a safe haven, forced on for an arena - keeps it on its own ground, whatever the world says:
    ///
    ///     world Forced on  + a town Forced off     = PvP everywhere but in the town
    ///     world Forced off + an arena Forced on    = PvP nowhere but in the arena
    ///     world Forced on  + a plot Players choose = PvP on in the plot too (the plot changes nothing, so the world's rule stands)
    ///
    /// The last line is the one to know: PvPRule.Unchanged on a territory has always meant "this territory does not change PvP",
    /// and it still does - what it leaves unchanged is now the world's rule, where it used to be the player's own toggle only
    /// because nothing else could be in force. So a build-protected base in a war world is not a safe haven by accident; a safe
    /// haven is a territory that says Forced off.
    ///
    /// WHERE IT LIVES. The server keeps it in the world's territory file ("worldPvp", TerritoryJson) and sends it at the end of
    /// every territory list (Protocol.WriteSnapshot); <see cref="PvP"/> is this game's copy of it, set by TerritoryClient on a
    /// player's game and by TerritoryServer.PublishLocal on the server and a listen host, and cleared with the session. It is
    /// enforced exactly as a territory's rule is, by each player's own game holding that player's own PvP flag (Rules/Presence.cs),
    /// which is why every player needs a build that knows it (the ServerSync floor is 0.6.0).
    /// </remarks>
    internal static class WorldSettings
    {
        /// <summary>The world's PvP rule as this game knows it. Unchanged until the server has said otherwise.</summary>
        internal static PvPRule PvP { get; private set; } = PvPRule.Unchanged;

        internal static void Set(PvPRule pvp) => PvP = Clean(pvp);

        /// <summary>A new session, or a world left: nothing of the last world's rule stays.</summary>
        internal static void Reset() => PvP = PvPRule.Unchanged;

        /// <summary>A value off the wire that this build does not know leaves the players' own toggles alone.</summary>
        internal static PvPRule Clean(PvPRule pvp) => Enum.IsDefined(typeof(PvPRule), pvp) ? pvp : PvPRule.Unchanged;

        /// <summary>The PvP rule in force on <paramref name="governing"/>'s ground, or in open country for null, in this world.</summary>
        internal static PvPRule EffectivePvP(Territory governing) => EffectivePvP(governing, PvP);

        /// <summary>
        /// The PvP rule in force where <paramref name="governing"/> governs (null: open country) in a world whose rule is
        /// <paramref name="world"/>: the territory's own when it sets one, the world's otherwise.
        /// </summary>
        internal static PvPRule EffectivePvP(Territory governing, PvPRule world) =>
            governing != null && governing.IsDuel ? PvPRule.ForcedOn   // 0.7.1: duel ground is always a war zone, its own rule or its parent's
            : governing != null && governing.PvP != PvPRule.Unchanged ? governing.PvP : Clean(world);

        /// <summary>
        /// The word an admin types for a rule (terr_world pvp ...): on, off or choose, with the panel's and the file's own names
        /// accepted too. False for anything else.
        /// </summary>
        internal static bool TryParsePvP(string word, out PvPRule rule)
        {
            rule = PvPRule.Unchanged;
            switch ((word ?? "").Trim().ToLowerInvariant())
            {
                case "on":
                case "forcedon":
                case "forced-on":
                case "war":
                    rule = PvPRule.ForcedOn;
                    return true;
                case "off":
                case "forcedoff":
                case "forced-off":
                case "safe":
                    rule = PvPRule.ForcedOff;
                    return true;
                case "choose":
                case "choice":
                case "free":
                case "players":
                case "unchanged":
                case "none":
                    rule = PvPRule.Unchanged;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The world's rule in a sentence, in English: for the console, the log and the server's replies (which travel as English).</summary>
        internal static string DescribePvP(PvPRule rule) => DescribePvP(rule, TSLocalization.RuleEnglish);

        /// <summary>The same sentence in the player's language (the panel's "This world: ...").</summary>
        internal static string DescribePvP(PvPRule rule, TextSay say) =>
            rule == PvPRule.ForcedOn ? say("ts_feature_world_on")
            : rule == PvPRule.ForcedOff ? say("ts_feature_world_off")
            : say("ts_feature_world_free");

        /// <summary>
        /// The line a territory that leaves PvP alone shows about the world's rule (the Here card), or null when the world
        /// leaves it alone too. A territory with its own rule says so itself (Territory.FeatureLines).
        /// </summary>
        internal static string InheritedLine(PvPRule territory, PvPRule world) => InheritedLine(territory, world, TSLocalization.RuleEnglish);

        /// <summary>The same line in the player's language.</summary>
        internal static string InheritedLine(PvPRule territory, PvPRule world, TextSay say) =>
            territory != PvPRule.Unchanged ? null
            : world == PvPRule.ForcedOn ? say("ts_feature_inherit_on")
            : world == PvPRule.ForcedOff ? say("ts_feature_inherit_off")
            : null;
    }
}
