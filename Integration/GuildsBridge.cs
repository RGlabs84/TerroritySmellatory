using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using UnityEngine;

namespace TerroritySmellatory
{
    /// <summary>A guild as Guilds describes it: its number, its name, and its colour as RRGGBB (null when it has none that reads).</summary>
    internal struct GuildInfo
    {
        public int Id;
        public string Name;
        public string Colour;
    }

    /// <summary>What Guilds said when asked for a guild by number. <see cref="Failed"/> is NOT "no such guild": the call could not be made or threw.</summary>
    internal enum GuildAnswer
    {
        Found,
        Missing,
        Failed
    }

    /// <summary>
    /// Smoothbrain's Guilds (org.bepinex.plugins.guilds, tested against 1.1.14), reached by reflection on the SERVER. No assembly reference: Guilds is a soft
    /// dependency, and without it every player is a side of one - which is correct behaviour for the capture rule, not an error.
    /// </summary>
    /// <remarks>
    /// WHAT A "SIDE" NEEDS FROM GUILDS. Guilds keys its members by a PlayerReference { id, name }: the id is the platform user id as a string
    /// ("Steam_7656..."), the name is the name the player joined with, and BOTH must match (PlayerReference.operator ==), so a player who renames
    /// leaves their guild's member list. On a server a connection becomes one through PlayerReference.fromRPC(rpc), which finds the entry of
    /// ZNet.m_players whose user id ends with the socket's host name - exactly the lookup Guilds' own server code runs for a request that arrived on
    /// that connection (Guilds.decompiled.cs, "PlayerReference.fromRPC"). We call THAT, never rebuild it, so a guild member is whoever Guilds says
    /// is one. The guild is then API.GetPlayerGuild(PlayerReference); its number is Guild.General.id and its colour GuildGeneral.color.
    /// The host of a listen server (rpc null) is PlayerReference.forOwnPlayer(), reached through API.GetOwnGuild().
    ///
    /// NEVER BREAKS THE TICK. Every call is wrapped; a throw logs once a minute and answers "no guild" (a lone player), keeping a side already known
    /// for that connection for a minute so one bad second does not split a guild's people into separate sides. A peer's side is cached for 5 s: it
    /// changes only when somebody joins or leaves a guild, and the rule asks once a second per player.
    /// </remarks>
    internal static class GuildsBridge
    {
        internal const string Guid = "org.bepinex.plugins.guilds";

        private const float CacheSeconds = 5f;
        private const float StaleKeepSeconds = 60f;
        private const float LogEverySeconds = 60f;

        private static bool _resolved;
        private static bool _available;
        private static MethodInfo _fromRpc, _getPlayerGuild, _getOwnGuild, _getGuildByName, _getGuildById, _getGuilds, _getGuildOfPlayer;
        private static FieldInfo _guildName, _guildGeneral, _generalId, _generalColor, _guildListField;

        private struct Cached
        {
            public long PlayerId;
            public CaptureSide Side;
            public float At;
        }

        private static readonly Dictionary<long, Cached> _cache = new Dictionary<long, Cached>();
        private static Cached _local;
        private static bool _haveLocal;
        private static float _lastLog = -1000f;

        /// <summary>Is Guilds loaded and does it have every member this bridge uses? Decided once, on first use, and logged once either way.</summary>
        internal static bool Available
        {
            get
            {
                if (!_resolved) Resolve();
                return _available;
            }
        }

        /// <summary>A new world session: no player of the last one is remembered. Guilds itself stays loaded, so its members stay found.</summary>
        internal static void Reset()
        {
            _cache.Clear();
            _haveLocal = false;
        }

        private static void Resolve()
        {
            _resolved = true;
            _available = false;
            try
            {
                if (!Chainloader.PluginInfos.TryGetValue(Guid, out BepInEx.PluginInfo info) || info.Instance == null)
                {
                    Plugin.Log.LogInfo("Capture: Guilds is not installed, so every player is a side of one (a guild cannot hold an outpost).");
                    return;
                }

                Assembly asm = info.Instance.GetType().Assembly;
                Type api = asm.GetType("Guilds.API"), guild = asm.GetType("Guilds.Guild"), general = asm.GetType("Guilds.GuildGeneral"), reference = asm.GetType("Guilds.PlayerReference");
                if (api == null || guild == null || general == null || reference == null)
                {
                    Plugin.Log.LogWarning("Capture: Guilds is installed but is not the API this mod knows (no Guilds.API, Guild, GuildGeneral or PlayerReference): every player is a side of one.");
                    return;
                }

                const BindingFlags pub = BindingFlags.Public | BindingFlags.Static;
                _fromRpc = reference.GetMethod("fromRPC", pub, null, new[] { typeof(ZRpc) }, null);
                _getPlayerGuild = api.GetMethod("GetPlayerGuild", pub, null, new[] { reference }, null);
                _getOwnGuild = api.GetMethod("GetOwnGuild", pub, null, Type.EmptyTypes, null);
                _getGuildByName = api.GetMethod("GetGuild", pub, null, new[] { typeof(string) }, null);
                _getGuildById = api.GetMethod("GetGuild", pub, null, new[] { typeof(int) }, null);
                _getGuilds = api.GetMethod("GetGuilds", pub, null, Type.EmptyTypes, null);
                // 0.7.1, friendly fire: API.GetPlayerGuild(Player), the overload Guilds' own friendly-fire patch calls on the victim's game.
                _getGuildOfPlayer = api.GetMethod("GetPlayerGuild", pub, null, new[] { typeof(Player) }, null);
                _guildName = guild.GetField("Name");
                _guildGeneral = guild.GetField("General");
                _generalId = general.GetField("id");
                _generalColor = general.GetField("color");
                // Guilds.GuildList.guildList (name -> guild): an internal class's public static field, read only to learn a guild's CURRENT name (see NameOf).
                _guildListField = asm.GetType("Guilds.GuildList")?.GetField("guildList", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

                if (_fromRpc == null || _getPlayerGuild == null || _getOwnGuild == null || _getGuildByName == null || _getGuildById == null ||
                    _guildName == null || _guildGeneral == null || _generalId == null)
                {
                    Plugin.Log.LogWarning("Capture: Guilds " + info.Metadata.Version + " is installed but lacks a member this mod uses (PlayerReference.fromRPC, API.GetPlayerGuild, " +
                                          "GetOwnGuild, GetGuild, Guild.Name, Guild.General.id): every player is a side of one.");
                    return;
                }

                _available = true;
                Plugin.Log.LogInfo("Capture: Guilds " + info.Metadata.Version + " found: a guild is one side, whoever of its members stands in a circle" +
                                   (_generalColor == null ? " (this Guilds has no guild colour: standards keep their own)." : "."));
            }
            catch (Exception ex)
            {
                _available = false;
                Plugin.Log.LogWarning("Capture: reading Guilds' API failed, so every player is a side of one: " + ex.Message);
            }
        }

        /// <summary>One line in the log per minute at most: a Guilds that throws every second must not bury the log.</summary>
        private static void Fail(string what, Exception ex)
        {
            Exception inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
            float now = Time.realtimeSinceStartup;
            if (now - _lastLog < LogEverySeconds) return;
            _lastLog = now;
            Plugin.Log.LogWarning($"Capture: Guilds threw while {what} (non-fatal, the player counts as a side of one; repeats are suppressed for {LogEverySeconds:0} s): {inner.GetType().Name}: {inner.Message}");
        }

        // ─────────────────────────────────────────────────────────────
        // WHO A PLAYER IS
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// A connected player's id - the number a territory's members, a piece's creator and a holder are kept by (PLAYER-IDENTITY-FACTS §1): what the
        /// client reported at the handshake (peer.m_playerID), else the one on its character's ZDO. 0 when neither is there yet.
        /// </summary>
        internal static long PlayerIdOf(ZNetPeer peer, ZDO character = null)
        {
            if (peer == null) return 0L;
            if (peer.m_playerID != 0L) return peer.m_playerID;
            if (character == null && !peer.m_characterID.IsNone() && ZDOMan.instance != null) character = ZDOMan.instance.GetZDO(peer.m_characterID);
            return character != null && character.IsValid() ? character.GetLong(ZDOVars.s_playerID, 0L) : 0L;
        }

        /// <summary>The peer's side: its guild when Guilds says it is in one, else the player alone. A player whose id is not known yet is <see cref="CaptureSide.None"/>.</summary>
        internal static CaptureSide SideOf(ZNetPeer peer, ZDO character = null)
        {
            if (peer == null) return CaptureSide.None;
            long pid = PlayerIdOf(peer, character);
            if (pid == 0L) return CaptureSide.None;
            string name = peer.m_playerName ?? "";
            if (name.Length == 0 && character != null && character.IsValid()) name = character.GetString(ZDOVars.s_playerName, "");
            CaptureSide alone = CaptureSide.Player(pid, name);
            if (!Available) return alone;

            float now = Time.realtimeSinceStartup;
            bool had = _cache.TryGetValue(peer.m_uid, out Cached c);
            if (had && c.PlayerId == pid && now - c.At < CacheSeconds) return Refresh(c.Side, alone);

            try
            {
                object reference = _fromRpc.Invoke(null, new object[] { peer.m_rpc });
                object guild = _getPlayerGuild.Invoke(null, new object[] { reference });
                CaptureSide side = alone;
                if (guild != null && TryRead(guild, out GuildInfo info) && info.Id != 0) side = CaptureSide.Guild(info.Id, info.Name);
                _cache[peer.m_uid] = new Cached { PlayerId = pid, Side = side, At = now };
                return side;
            }
            catch (Exception ex)
            {
                Fail("finding the guild of " + (peer.m_playerName ?? "a player"), ex);
                // One bad answer must not split a guild: a side known less than a minute ago stands; otherwise the player is alone.
                return had && c.PlayerId == pid && now - c.At < StaleKeepSeconds ? Refresh(c.Side, alone) : alone;
            }
        }

        /// <summary>This process's own player (a listen host, or single player): its guild, else itself alone. <see cref="CaptureSide.None"/> with no player.</summary>
        internal static CaptureSide LocalSide()
        {
            Player me = Player.m_localPlayer;
            if (me == null) return CaptureSide.None;
            long pid = me.GetPlayerID();
            if (pid == 0L) return CaptureSide.None;
            CaptureSide alone = CaptureSide.Player(pid, me.GetPlayerName() ?? "");
            if (!Available) return alone;

            float now = Time.realtimeSinceStartup;
            if (_haveLocal && _local.PlayerId == pid && now - _local.At < CacheSeconds) return Refresh(_local.Side, alone);
            try
            {
                object guild = _getOwnGuild.Invoke(null, null);
                CaptureSide side = alone;
                if (guild != null && TryRead(guild, out GuildInfo info) && info.Id != 0) side = CaptureSide.Guild(info.Id, info.Name);
                _local = new Cached { PlayerId = pid, Side = side, At = now };
                _haveLocal = true;
                return side;
            }
            catch (Exception ex)
            {
                Fail("finding the host's own guild", ex);
                return _haveLocal && _local.PlayerId == pid && now - _local.At < StaleKeepSeconds ? Refresh(_local.Side, alone) : alone;
            }
        }

        /// <summary>
        /// 0.7.1, friendly fire, on THIS game: is <paramref name="other"/> in the local player's guild? Asked the way Guilds' own friendly-fire
        /// patch asks (API.GetOwnGuild against API.GetPlayerGuild(Player), Guilds' Patches.FriendlyFirePatch), but by the guild's number, which a
        /// rename never changes. False without Guilds, without a guild, or when Guilds throws (logged once a minute): no guild, no mate.
        /// </summary>
        internal static bool IsGuildMate(Player other)
        {
            if (other == null || !Available || _getGuildOfPlayer == null) return false;
            try
            {
                object mine = _getOwnGuild.Invoke(null, null);
                if (mine == null || !TryRead(mine, out GuildInfo own) || own.Id == 0) return false;
                object theirs = _getGuildOfPlayer.Invoke(null, new object[] { other });
                return theirs != null && TryRead(theirs, out GuildInfo info) && info.Id == own.Id;
            }
            catch (Exception ex)
            {
                Fail("asking whether a player is a guild mate", ex);
                return false;
            }
        }

        /// <summary>A guild side keeps its guild; a lone player's side takes the name the player has NOW (the cache may be a few seconds old).</summary>
        private static CaptureSide Refresh(CaptureSide cached, CaptureSide alone) => cached.IsGuild ? cached : alone;

        // ─────────────────────────────────────────────────────────────
        // GUILDS BY NAME AND NUMBER (an admin's terr_holder, and a standard's colour)
        // ─────────────────────────────────────────────────────────────

        /// <summary>The guild with this name - exactly, else ignoring case - or null (also null when Guilds is not there or throws).</summary>
        internal static GuildInfo? GuildByName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || !Available) return null;
            name = name.Trim();
            try
            {
                object guild = _getGuildByName.Invoke(null, new object[] { name });
                if (guild != null && TryRead(guild, out GuildInfo exact)) return exact;

                if (_getGuilds != null && _getGuilds.Invoke(null, null) is IEnumerable all)
                {
                    foreach (object g in all)
                        if (g != null && TryRead(g, out GuildInfo info) && string.Equals(info.Name, name, StringComparison.OrdinalIgnoreCase)) return info;
                }
            }
            catch (Exception ex)
            {
                Fail("looking a guild up by name", ex);
            }
            return null;
        }

        /// <summary>The guild with this number, or null (also null when Guilds is not there or throws: use <see cref="LookUpGuild"/> to tell those apart).</summary>
        internal static GuildInfo? GuildById(int id) => LookUpGuild(id, out GuildInfo info) == GuildAnswer.Found ? info : (GuildInfo?)null;

        /// <summary>
        /// Asks Guilds for a guild by number and says HOW it answered. The holder of an outpost is kept by this number - Guilds re-keys a renamed
        /// guild by name but the number is inside the guild's own record and never changes (Guilds.decompiled.cs:242-250, 4978-4987) - so a missing
        /// answer is the only sign of a deleted guild, and it is worth nothing unless the call did not fail (<see cref="GuildAnswer.Failed"/>).
        /// </summary>
        internal static GuildAnswer LookUpGuild(int id, out GuildInfo info)
        {
            info = default(GuildInfo);
            if (id == 0 || !Available) return GuildAnswer.Failed;
            try
            {
                object guild = _getGuildById.Invoke(null, new object[] { id });
                if (guild == null) return GuildAnswer.Missing;
                return TryRead(guild, out info) ? GuildAnswer.Found : GuildAnswer.Failed;
            }
            catch (Exception ex)
            {
                Fail("looking a guild up by number", ex);
                return GuildAnswer.Failed;
            }
        }

        /// <summary>
        /// How many guilds Guilds lists right now. False when it cannot be said (no Guilds, no list call, or a throw): the caller then has no verdict.
        /// </summary>
        internal static bool TryGuildCount(out int count)
        {
            count = 0;
            if (!Available || _getGuilds == null) return false;
            try
            {
                object all = _getGuilds.Invoke(null, null);
                if (all is ICollection collection)
                {
                    count = collection.Count;
                    return true;
                }
                if (all is IEnumerable sequence)
                {
                    foreach (object g in sequence) count++;
                    return true;
                }
            }
            catch (Exception ex)
            {
                Fail("counting the guilds", ex);
            }
            count = 0;
            return false;
        }

        private static bool TryRead(object guild, out GuildInfo info)
        {
            info = default(GuildInfo);
            object general = _guildGeneral.GetValue(guild);
            if (general == null) return false;
            info.Id = (int)_generalId.GetValue(general);
            info.Name = NameOf(guild, _guildName.GetValue(guild) as string ?? "");
            info.Colour = _generalColor != null ? ParseColour(_generalColor.GetValue(general) as string) : null;
            return true;
        }

        /// <summary>
        /// A guild's CURRENT name: the key it is filed under in Guilds' own list, else its Name field. Guilds renames a guild by re-keying that list
        /// (API.RenameGuild, Guilds.decompiled.cs:242-250) and its decompile does not set the Name field there, so on a server the field may still
        /// hold the old name until the guild files are read again, while the key - which is also the file name and what API.GetGuild(name) takes - is new.
        /// </summary>
        private static string NameOf(object guild, string fallback)
        {
            if (_guildListField == null) return fallback;
            try
            {
                if (_guildListField.GetValue(null) is IDictionary all)
                {
                    foreach (DictionaryEntry entry in all)
                        if (ReferenceEquals(entry.Value, guild) && entry.Key is string key && key.Length > 0) return key;
                }
            }
            catch (Exception)
            {
                // the list changed under the walk, or is not what this mod knew: the Name field it is
            }
            return fallback;
        }

        /// <summary>
        /// GuildGeneral.color is an HTML colour Guilds wrote with ToHtmlStringRGBA ("#RRGGBBAA"), "" for a guild that never chose one - and it is a
        /// string an admin can edit in the guild's yaml. RRGGBB when it reads (alpha dropped), else null; never throws.
        /// </summary>
        private static string ParseColour(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            raw = raw.Trim();
            if (raw[0] != '#' && (raw.Length == 3 || raw.Length == 4 || raw.Length == 6 || raw.Length == 8) && IsHex(raw)) raw = "#" + raw;
            if (!ColorUtility.TryParseHtmlString(raw, out Color parsed)) return null;
            Color32 c = parsed;
            return $"{c.r:X2}{c.g:X2}{c.b:X2}";
        }

        private static bool IsHex(string s)
        {
            foreach (char c in s)
                if (!(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f') && !(c >= 'A' && c <= 'F')) return false;
            return true;
        }
    }
}
