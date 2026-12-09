using System;
using HarmonyLib;
using UnityEngine;

namespace TerroritySmellatory
{
    /// <summary>
    /// No friendly fire between group and guild mates (0.7.1; the owner, 2026-12-08). Decided by <see cref="FriendlyFireMath.Decide"/>; this
    /// file only gathers what it needs from the game.
    /// </summary>
    /// <remarks>
    /// WHERE IT RUNS. A hit on a player is settled by the victim's OWN game: Character.RPC_Damage returns at once unless this game owns the
    /// character (the 1.0.32 decompile, Character.cs), and Groups and Guilds patch the same method for the same reason. So the rule runs there,
    /// for the local player only, before either of theirs (Priority.First). What it applies is the SERVER's rule: FriendlyFireBetweenMates is a
    /// synced, locked setting, and duel ground is a territory rule only an admin can set. A player who removed the mod could not join
    /// (RequireClientMod), and one who changed it could only make themselves hittable.
    ///
    /// A MATE. Another player in the local player's Groups group (GroupsBridge) or Guilds guild (GuildsBridge.IsGuildMate). Neither installed:
    /// nobody is a mate and this rule does nothing.
    ///
    /// WHAT IS REFUSED. A mate's hit that does harm (FriendlyFireMath.IsHarmful): damage of any kind, push, a stagger on its own, or a harmful
    /// status effect. The whole hit is refused, as Groups and Guilds refuse one. A hit that does no harm - a heal, a shield, a buff - lands.
    ///
    /// DUEL GROUND. When the victim and the attacker both stand on the same territory with the Duel rule, a mate's hit goes through: this rule
    /// steps aside, and marks the hit with Groups' and Guilds' own "friendly area blast" mark so their patches step aside too.
    /// </remarks>
    [HarmonyPatch(typeof(Character), "RPC_Damage")]
    internal static class FriendlyFirePatch
    {
        private static float _lastError = -1000f;

        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Character __instance, HitData hit)
        {
            try
            {
                return Judge(__instance, hit);
            }
            catch (Exception ex)
            {
                // A rule that throws must never cost a player a hit, either way: the game decides as it would without it.
                if (Time.realtimeSinceStartup - _lastError >= 30f)
                {
                    _lastError = Time.realtimeSinceStartup;
                    Plugin.Log.LogError($"Friendly fire check failed (the hit is left to the game; repeats suppressed for 30 s): {ex}");
                }
                return true;
            }
        }

        private static bool Judge(Character victim, HitData hit)
        {
            Player me = Player.m_localPlayer;
            if (hit == null || me == null || victim != me) return true;
            if (!(hit.GetAttacker() is Player attacker) || attacker == me) return true;

            bool mate = GroupsBridge.IsGroupMate(attacker) || GuildsBridge.IsGuildMate(attacker);
            if (!mate) return true;

            bool duel = FriendlyFireMath.SameDuelGround(DuelIdAt(me.transform.position), DuelIdAt(attacker.transform.position));
            bool harmful = FriendlyFireMath.IsHarmful(hit.GetTotalDamage(), hit.m_pushForce, hit.m_staggerMultiplier, HarmfulStatus(hit.m_statusEffectHash));
            bool allowed = TSConfig.FriendlyFireBetweenMates != null && TSConfig.FriendlyFireBetweenMates.Value;

            switch (FriendlyFireMath.Decide(mate, duel, allowed, harmful))
            {
                case FriendlyFireVerdict.Block:
                    if (TSConfig.Verbose != null && TSConfig.Verbose.Value)
                        Plugin.Log.LogInfo($"Friendly fire: refused a hit from mate {attacker.GetPlayerName()} ({hit.GetTotalDamage():0.#} damage).");
                    return false;
                case FriendlyFireVerdict.Duel:
                    hit.m_weakSpot = FriendlyFireMath.FriendlyMark;
                    return true;
                default:
                    return true;
            }
        }

        /// <summary>The id of the duel ground governing this spot, or 0 (open country, or ground without the Duel rule).</summary>
        private static int DuelIdAt(Vector3 p)
        {
            Territory t = TerritoryIndex.GoverningAt(p);
            return t != null && t.IsDuel ? t.Id : 0;
        }

        /// <summary>
        /// Does this status effect harm? The game's own harmful ones by hash (Character.RPC_Damage names burning, frost, lightning and poison;
        /// SEMan has the rest), and any effect of a harming kind (a harpoon, smoke, sickness) by its class. 0, and the game's "unarmed" marker
        /// 99999, carry no effect.
        /// </summary>
        private static bool HarmfulStatus(int hash)
        {
            if (hash == 0 || hash == 99999) return false;
            if (hash == SEMan.s_statusEffectBurning || hash == SEMan.s_statusEffectFrost || hash == SEMan.s_statusEffectLightning ||
                hash == SEMan.s_statusEffectPoison || hash == SEMan.s_statusEffectSpirit || hash == SEMan.s_statusEffectWet ||
                hash == SEMan.s_statusEffectSmoked || hash == SEMan.s_statusEffectTared || hash == SEMan.s_statusEffectCold ||
                hash == SEMan.s_statusEffectFreezing)
                return true;

            StatusEffect se = ObjectDB.instance != null ? ObjectDB.instance.GetStatusEffect(hash) : null;
            return se is SE_Burning || se is SE_Poison || se is SE_Frost || se is SE_Harpooned || se is SE_Smoke || se is SE_Wet || se is SE_Puke;
        }
    }
}
