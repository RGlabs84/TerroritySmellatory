using System;
using System.Reflection;
using BepInEx.Bootstrap;
using UnityEngine;

namespace TerroritySmellatory
{
    /// <summary>
    /// Smoothbrain's Groups (org.bepinex.plugins.groups, read against 1.2.12), reached by reflection on a PLAYER's game, for the friendly-fire rule
    /// (0.7.1, Rules/FriendlyFire.cs). No assembly reference: Groups is a soft dependency, and without it nobody is anybody's group mate.
    /// </summary>
    /// <remarks>
    /// THE ONE CALL. Groups.API.FindGroupMemberByPlayerId(long) answers the PlayerReference of the member of the local player's own group whose
    /// player id (Group.PlayerState.playerId, the PlayerProfile id the member's game reported on joining) is the one asked, or null. Asked for the
    /// local player's OWN id it answers them even with no group (Groups' API.cs), so the rule never asks it about the victim themself - an
    /// attacker who is the victim is no mate (Rules/FriendlyFire.cs checks first). Groups keeps the group on each member's own game, which is
    /// exactly the game that settles a hit on that member (Character.RPC_Damage runs on the victim's owner).
    ///
    /// NEVER BREAKS A HIT. A throw logs once a minute and answers "not a mate", so a broken Groups can only ever let the game decide as it would
    /// without this rule.
    /// </remarks>
    internal static class GroupsBridge
    {
        internal const string Guid = "org.bepinex.plugins.groups";

        private const float LogEverySeconds = 60f;

        private static bool _resolved;
        private static bool _available;
        private static MethodInfo _findMember;
        private static float _lastLog = -1000f;

        /// <summary>Is Groups loaded with the call this bridge uses? Decided once, on first use, and logged once either way.</summary>
        internal static bool Available
        {
            get
            {
                if (!_resolved) Resolve();
                return _available;
            }
        }

        private static void Resolve()
        {
            _resolved = true;
            _available = false;
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue(Guid, out BepInEx.PluginInfo info) || info.Instance == null)
                {
                    Plugin.Log.LogInfo("Friendly fire: Groups is not installed, so nobody is a group mate (guild mates still count, with Guilds).");
                    return;
                }

                Type api = info.Instance.GetType().Assembly.GetType("Groups.API");
                _findMember = api?.GetMethod("FindGroupMemberByPlayerId", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(long) }, null);
                if (_findMember == null)
                {
                    Plugin.Log.LogWarning("Friendly fire: Groups " + info.Metadata.Version + " is installed but has no Groups.API.FindGroupMemberByPlayerId(long): nobody is a group mate.");
                    return;
                }

                _available = true;
                Plugin.Log.LogInfo("Friendly fire: Groups " + info.Metadata.Version + " found: group mates count as mates.");
            }
            catch (Exception ex)
            {
                _available = false;
                Plugin.Log.LogWarning("Friendly fire: reading Groups' API failed, so nobody is a group mate: " + ex.Message);
            }
        }

        /// <summary>Is <paramref name="other"/> (never the local player) in the local player's group? False without Groups, without a group, or on a throw.</summary>
        internal static bool IsGroupMate(Player other)
        {
            if (other == null || other == Player.m_localPlayer || !Available) return false;
            long id = other.GetPlayerID();
            if (id == 0L) return false;
            try
            {
                // A Nullable<PlayerReference> boxes to null when it has no value.
                return _findMember.Invoke(null, new object[] { id }) != null;
            }
            catch (Exception ex)
            {
                Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                float now = Time.realtimeSinceStartup;
                if (now - _lastLog >= LogEverySeconds)
                {
                    _lastLog = now;
                    Plugin.Log.LogWarning($"Friendly fire: Groups threw while asked about a group mate (non-fatal, the player counts as no mate; repeats are suppressed for {LogEverySeconds:0} s): {inner.GetType().Name}: {inner.Message}");
                }
                return false;
            }
        }
    }
}
