// TerrAutoTest, two parties: a dedicated server and one real client (tests/autotest-win/run-mp.ps1). 0.7.1: no friendly fire between
// group and guild mates, and duel ground.
// Copied from Shadows of Midgard's tools/som-autotest/src/Multiplayer.cs (Autotester Standard v2, section 5: the server role, the one
// command RPC, the join by address, the stop-with-a-save, and point 9, the server's STAND-IN second player).
//
// Two clients on one Steam account would show the server the same Steam id, so the SERVER plays the second party: it puts a stand-in
// Player in the world (a ZDO it owns; this client builds it as an ordinary remote player), and every hit in phase F is a hit FROM that
// stand-in ON this client's own player. A hit on a player is settled by the victim's own game (Character.RPC_Damage returns unless this
// game owns the character), so this client is exactly where TerroritySmellatory's friendly-fire rule, Groups' and Guilds' own patches,
// and the world's forced PvP all decide. The hit is sent the game's own way (Character.Damage -> the RPC_Damage RPC to the owner).
//
// What it stages, and how (said again in the report):
//   - a GROUP mate: Groups' own API makes this player a group (API.CreateNewGroup) and the stand-in is added to it as a member whose
//     player id is the stand-in's, the field Groups' own FindGroupMemberByPlayerId reads. Groups never had the stand-in join for real.
//   - a GUILD mate: Guilds' own API makes a guild led by this player and adds the stand-in (API.CreateGuild, AddPlayerToGuild); Guilds
//     finds a player through ZNet.m_players, which a stand-in is not in, so this client's copy of that list gets an entry for it just
//     before each hit (the server's next player list replaces it).
//   - an AREA BLAST: a hit marked as Groups and Guilds mark one (HitData.m_weakSpot = -23749, their IsFriendlyAoe), which both let
//     through. That is the hole 0.7.1 closes.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using Splatform;
using TerroritySmellatory;
using UnityEngine;

namespace TerrAutoTest
{
    public partial class AutoTest
    {
        internal static string MpRole => Environment.GetEnvironmentVariable("TS_MP_ROLE") ?? "";
        internal static string MpTarget => Environment.GetEnvironmentVariable("TS_MP_TARGET");

        const long StandInId = 770077001L;                 // the stand-in's player id: nobody's character
        const string StandInName = "SecondPlayer";
        const string StandInUser = "Steam_76561190770077001";   // a made-up platform id for the guild's member list
        const short FriendlyAoeMark = -23749;              // Groups' and Guilds' IsFriendlyAoe

        // ------------------------------------------------------------------------------------------ server role

        static ZDO standIn;
        static int duelId;

        IEnumerator MpServerMain()
        {
            phase = "server";
            Log("server role: waiting for the world");
            yield return WaitFor(() => ZNet.instance != null && ZRoutedRpc.instance != null && ZNet.instance.IsServer() && ZDOMan.instance != null, 900f);
            if (!waitOk) { Result("FAIL", "server up", "no ZNet within 900 s"); yield break; }
            yield return WaitFor(() => TerritoryStore.IsLoaded, 120f);
            Check(waitOk, "the server's territory store is loaded", $"loaded {TerritoryStore.IsLoaded}");
            Check(TSConfig.Sync.IsSourceOfTruth && !TSConfig.FriendlyFireBetweenMates.Value, "the server is the source of truth, FriendlyFireBetweenMates off (the default)",
                $"IsSourceOfTruth {TSConfig.Sync.IsSourceOfTruth}, FriendlyFireBetweenMates {TSConfig.FriendlyFireBetweenMates.Value}");

            ZRoutedRpc.instance.Register<string>("TerrMP_Cmd", (sender, cmd) => StartCoroutine(Flat(ServerDo(sender, cmd), "server command")));
            Result("PASS", "server up", $"listening for TerrMP_Cmd; session {ZDOMan.GetSessionID()}");

            // A hidden Windows server cannot be sent Ctrl+C: the runner drops stop-request.txt, the server saves and quits (Njord's way).
            string stopReq = Path.Combine(Out, "stop-request.txt"), stopSaved = Path.Combine(Out, "stop-saved.txt");
            while (!finished)
            {
                yield return Sec(1f);
                if (!File.Exists(stopReq)) continue;
                try { File.Delete(stopReq); } catch { }
                string how;
                try { ZNet.instance.Save(true); how = "saved (ZNet.Save sync)"; }
                catch (Exception e) { how = "save threw: " + e.Message; }
                Log("server: stop requested; " + how);
                finished = true;
                try { File.WriteAllText(stopSaved, how + "\n"); } catch { }
                try { File.WriteAllText(Path.Combine(Out, "done.txt"), Summary() + "\n"); } catch { }
                yield return Sec(2f);
                Application.Quit();
                yield break;
            }
        }

        static IEnumerator ServerDo(long sender, string cmd)
        {
            Log($"server: command from {sender}: {cmd}");
            string[] a = cmd.Split(' ');
            string reply;
            try { reply = ServerDoNow(a); }
            catch (Exception e) { reply = "threw: " + e.Message; }
            Log("server: " + reply);
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, "TerrMP_Reply", reply);
            yield break;
        }

        static Vector3 V3(string[] a, int i) => new Vector3(float.Parse(a[i], IC), float.Parse(a[i + 1], IC), float.Parse(a[i + 2], IC));

        static string ServerDoNow(string[] a)
        {
            switch (a[0])
            {
                case "worldpvp":
                {
                    PvPRule rule = a[1] == "on" ? PvPRule.ForcedOn : a[1] == "off" ? PvPRule.ForcedOff : PvPRule.Unchanged;
                    TerritoryStore.SetWorldPvP(rule);
                    bool ok = TerritoryServer.Commit(null, null, out string err);
                    return $"worldpvp: {TerritoryStore.WorldPvP} committed {ok} {err}";
                }
                case "ff":
                    TSConfig.FriendlyFireBetweenMates.Value = a[1] == "on";
                    return $"ff: {TSConfig.FriendlyFireBetweenMates.Value}";
                case "standin":
                {
                    Vector3 at = V3(a, 1);
                    if (standIn != null && standIn.IsValid()) ZDOMan.instance.DestroyZDO(standIn);
                    // A Player ZDO the SERVER owns (SoM's way, Autotester Standard v2 section 5 point 9). Not persistent, like a real player's.
                    int playerPrefab = "Player".GetStableHashCode();
                    standIn = ZDOMan.instance.CreateNewZDO(at, playerPrefab);
                    standIn.Persistent = false;
                    standIn.Type = ZDO.ObjectType.Default;
                    standIn.Distant = false;
                    standIn.SetPrefab(playerPrefab);
                    standIn.SetRotation(Quaternion.Euler(0f, 270f, 0f));
                    standIn.Set(ZDOVars.s_playerID, StandInId);
                    standIn.Set(ZDOVars.s_playerName, StandInName);
                    return $"standin: {standIn.m_uid.UserID}:{standIn.m_uid.ID} owner {standIn.GetOwner()}";
                }
                case "standin-move":
                    if (standIn == null || !standIn.IsValid()) return "standin-move: none";
                    standIn.SetPosition(V3(a, 1));
                    return $"standin-move: {standIn.GetPosition()}";
                case "standin-remove":
                {
                    bool had = standIn != null && standIn.IsValid();
                    if (had) ZDOMan.instance.DestroyZDO(standIn);
                    standIn = null;
                    return "standin-remove: " + (had ? "removed" : "none");
                }
                case "duel":
                {
                    var t = new Territory
                    {
                        Name = "TerrMP Duel Ring",
                        Kind = TerritoryShapeKind.Circle,
                        X = float.Parse(a[1], IC),
                        Z = float.Parse(a[2], IC),
                        HalfX = float.Parse(a[3], IC),
                        HalfZ = float.Parse(a[3], IC),
                        Flags = TerritoryFlags.Duel | TerritoryFlags.ShowBorder,
                    };
                    Territory made = TerritoryServer.ServerCreate(t, "TerrMP", null, out string err, out bool saveFailed);
                    duelId = made?.Id ?? 0;
                    return made == null ? $"duel: refused {err} (save failed {saveFailed})" : $"duel: id {made.Id}, duel {made.IsDuel}, pvp {made.PvP}";
                }
                case "duel-remove":
                {
                    Territory t = TerritoryStore.Get(duelId);
                    bool ok = t != null && TerritoryServer.ServerDelete(t, "TerrMP: duel ring removed");
                    duelId = 0;
                    return "duel-remove: " + ok;
                }
                default:
                    return "unknown command " + a[0];
            }
        }

        // ------------------------------------------------------------------------------------------ client role

        static string mpReply;

        static IEnumerator Ask(string cmd, float timeout = 30f)
        {
            mpReply = null;
            ZRoutedRpc.instance.InvokeRoutedRPC("TerrMP_Cmd", cmd);
            yield return WaitFor(() => mpReply != null, timeout);
            if (mpReply == null) mpReply = "(no reply in " + timeout + " s)";
            Log($"asked '{cmd}': {mpReply}");
        }

        IEnumerator MpJoin()
        {
            var profile = EnsureCharacter();
            Game.SetProfile(profile.GetFilename(), profile.m_fileSource);
            string target = MpTarget;
            int c = target.LastIndexOf(':');
            string pw = Environment.GetEnvironmentVariable("TS_MP_PASSWORD") ?? "";
            typeof(FejdStartup).GetProperty("ServerPassword", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                .GetSetMethod(true).Invoke(null, new object[] { pw });
            ZNet.m_onlineBackend = OnlineBackendType.Steamworks;
            ZNet.SetServer(false, false, false, "", pw, null);
            ZNet.SetServerHost(target.Substring(0, c), int.Parse(target.Substring(c + 1), IC), OnlineBackendType.Steamworks);
            FejdStartup.instance.LoadMainScene();
            float t0 = Time.realtimeSinceStartup;
            yield return WaitFor(() => Player.m_localPlayer != null && ZoneSystem.instance != null && ZoneSystem.instance.IsActiveAreaLoaded() && !Player.m_localPlayer.IsTeleporting(), 600f);
            if (!waitOk) { Result("FAIL", "join", $"not in the server's world within 600 s (status {ZNet.GetConnectionStatus()})"); yield break; }
            Result("PASS", "join (the version handshake let this client in)", $"in the server's world after {Time.realtimeSinceStartup - t0:0} s");
            ZRoutedRpc.instance.Register<string>("TerrMP_Reply", (sender, r) => mpReply = r);
            yield return Sec(6f);
            Player.m_localPlayer.SetGodMode(true);
            Player.m_localPlayer.SetGhostMode(true);
            startPos = Player.m_localPlayer.transform.position;
            inWorld = true;
        }

        IEnumerator MpClientMain()
        {
            yield return RunPhase("J", "join the dedicated server", MpJoin);
            if (!inWorld) { phase = "F"; Result("SKIP", "phase F", "not in the server's world (NOT ASSESSED)"); yield break; }
            yield return RunPhase("F", "0.7.1: no friendly fire between group and guild mates, area blasts included; duel ground; the server's switch", PhaseF);
        }

        // -- one hit from the stand-in on this player, the game's own way --

        static float lost;
        static bool seGot;

        // Whether the game's own RPC_Damage body ran for the last hit on this player: the direct signal of "refused" (a prefix returned false) or
        // "landed". Read by a LAST-priority postfix, after every prefix (this mod's, Groups', Guilds') has had its say. Health alone is a noisy
        // witness: a fire hit leaves Burning ticking into the next measurement (run 20261208-231406).
        static bool rpcSeen, rpcRan;
        static HarmonyLib.Harmony H;

        internal static void InstallHitWatch()
        {
            if (H != null) return;
            H = new HarmonyLib.Harmony("wubarrk.terrautotest.mp");
            MethodInfo target = AccessTools.Method(typeof(Character), "RPC_Damage");
            var post = new HarmonyMethod(typeof(AutoTest).GetMethod(nameof(RpcDamagePost), BindingFlags.Static | BindingFlags.NonPublic)) { priority = Priority.Last };
            H.Patch(target, postfix: post);
        }

        static void RpcDamagePost(Character __instance, bool __runOriginal)
        {
            if (__instance != Player.m_localPlayer) return;
            rpcSeen = true;
            rpcRan = __runOriginal;
        }

        static string Ran => rpcSeen ? (rpcRan ? "the game's RPC_Damage ran (landed)" : "the game's RPC_Damage was skipped (refused)") : "RPC_Damage never reached";

        static IEnumerator HitMe(Player from, string kind, float damage, bool friendlyAoeMark, int seHash = 0, bool asGuildMember = false)
        {
            Player me = Player.m_localPlayer;
            me.SetGodMode(false);
            me.GetSEMan().RemoveAllStatusEffects(true);   // no Burning or Poison from an earlier hit ticks into this one
            yield return Sec(0.6f);
            me.SetHealth(me.GetMaxHealth());
            yield return Sec(0.3f);
            float before = me.GetHealth();
            rpcSeen = false; rpcRan = false;

            var hit = new HitData();
            if (kind == "fire") hit.m_damage.m_fire = damage; else hit.m_damage.m_blunt = damage;
            hit.m_point = me.transform.position + Vector3.up;
            hit.m_dir = Vector3.left;
            hit.m_statusEffectHash = seHash;
            hit.SetAttacker(from);
            if (friendlyAoeMark) hit.m_weakSpot = FriendlyAoeMark;
            // Groups and Guilds both find a player through ZNet.m_players; the stand-in is not connected, so this client's copy gets it.
            PutStandInInPlayerList(from);
            // Groups drops a member it cannot see online whenever the server's player list arrives (Groups 1.2.12 RPC.cs: Keys.Except(online) ->
            // RemoveMember). A real mate is online; the stand-in never is, so while a group is staged it is put back in, in the frame of the hit.
            if (groupStaged) AddStandInToGroup(from);
            bool mateG = GroupsBridge.IsGroupMate(from), mateU = GuildsBridge.IsGuildMate(from);
            me.Damage(hit);

            yield return Sec(1.2f);
            lost = before - me.GetHealth();
            seGot = seHash != 0 && me.GetSEMan().HaveStatusEffect(seHash);
            me.GetSEMan().RemoveAllStatusEffects(true);
            me.SetHealth(me.GetMaxHealth());
            me.SetGodMode(true);
            Log($"hit: {kind} {damage} aoeMark {friendlyAoeMark} se {seHash} groupMate {mateG} guildMate {mateU} ff {TSConfig.FriendlyFireBetweenMates.Value} -> {Ran}, lost {lost:0.##}, effect {seGot}");
        }

        /// <summary>The hit was refused before the game's own RPC_Damage body ran.</summary>
        static bool Refused => rpcSeen && !rpcRan;
        /// <summary>The hit reached the game's own RPC_Damage body.</summary>
        static bool Landed => rpcSeen && rpcRan;

        static string Lost => $"{Ran}; health lost {lost:0.##}";

        // -- staging: Groups --

        static Assembly GroupsAsm => Chainloader.PluginInfos.TryGetValue(GroupsBridge.Guid, out var i) && i.Instance != null ? i.Instance.GetType().Assembly : null;
        static Assembly GuildsAsm => Chainloader.PluginInfos.TryGetValue(GuildsBridge.Guid, out var i) && i.Instance != null ? i.Instance.GetType().Assembly : null;

        static bool groupStaged;

        /// <summary>Groups' own API makes this player a group; the stand-in goes in as a member whose player id is its own.</summary>
        static string MakeGroupWithStandIn(Player standInPlayer)
        {
            GroupsAsm.GetType("Groups.API").GetMethod("CreateNewGroup").Invoke(null, null);
            groupStaged = true;
            return AddStandInToGroup(standInPlayer);
        }

        static string AddStandInToGroup(Player standInPlayer)
        {
            Assembly g = GroupsAsm;
            Type groupsT = g.GetType("Groups.Groups"), groupT = g.GetType("Groups.Group");
            Type refT = g.GetType("Groups.PlayerReference"), stateT = g.GetType("Groups.Group+PlayerState");
            object own = groupsT.GetField("ownGroup", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            var states = (System.Collections.IDictionary)groupT.GetField("playerStates").GetValue(own);
            object key = Activator.CreateInstance(refT);
            refT.GetField("peerId").SetValue(key, standInPlayer.GetZDOID().UserID);
            refT.GetField("name").SetValue(key, StandInName);
            object state = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(stateT);
            stateT.GetField("playerId").SetValue(state, StandInId);
            foreach (FieldInfo f in stateT.GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (f.FieldType == typeof(string) && f.GetValue(state) == null) f.SetValue(state, "");
            states[key] = state;
            return $"group of {states.Count}";
        }

        static void LeaveGroup()
        {
            groupStaged = false;
            Assembly g = GroupsAsm;
            g?.GetType("Groups.API").GetMethod("LeaveGroup").Invoke(null, null);
        }

        // -- staging: Guilds --

        static object stagedGuild;

        /// <summary>Guilds' own API: a guild led by this player, with the stand-in as a member.</summary>
        static string MakeGuildWithStandIn()
        {
            Assembly g = GuildsAsm;
            Type api = g.GetType("Guilds.API"), refT = g.GetType("Guilds.PlayerReference");
            object me = refT.GetMethod("forOwnPlayer").Invoke(null, null);
            stagedGuild = api.GetMethod("CreateGuild").Invoke(null, new[] { "TerrMP Guild " + DateTime.UtcNow.Ticks % 100000, me });
            if (stagedGuild == null) return "CreateGuild answered null";
            object stand = Activator.CreateInstance(refT);
            refT.GetField("id").SetValue(stand, StandInUser);
            refT.GetField("name").SetValue(stand, StandInName);
            bool added = (bool)api.GetMethod("AddPlayerToGuild").Invoke(null, new[] { stand, stagedGuild });
            var members = (System.Collections.IDictionary)stagedGuild.GetType().GetField("Members").GetValue(stagedGuild);
            return $"guild with {members.Count} members, stand-in added {added}";
        }

        static void DeleteStagedGuild()
        {
            if (stagedGuild == null) return;
            try { GuildsAsm.GetType("Guilds.API").GetMethod("DeleteGuild").Invoke(null, new[] { stagedGuild }); } catch (Exception e) { Log("DeleteGuild threw: " + e.Message); }
            stagedGuild = null;
        }

        /// <summary>Guilds finds a player through ZNet.m_players; the stand-in is not connected, so this client's copy of the list gets it.</summary>
        static void PutStandInInPlayerList(Player standInPlayer)
        {
            List<ZNet.PlayerInfo> list = ZNet.instance.m_players;
            list.RemoveAll(i => i.m_name == StandInName);
            object info = new ZNet.PlayerInfo { m_name = StandInName, m_characterID = standInPlayer.GetZDOID(), m_position = standInPlayer.transform.position };
            FieldInfo uf = typeof(ZNet.PlayerInfo).GetField("m_userInfo");
            object user = uf.GetValue(info);
            FieldInfo idf = user.GetType().GetField("m_id");
            idf.SetValue(user, new PlatformUserID(StandInUser));
            uf.SetValue(info, user);
            list.Add((ZNet.PlayerInfo)info);
        }

        // ------------------------------------------------------------------------------------------ phase F

        IEnumerator PhaseF()
        {
            Player p = Player.m_localPlayer;
            InstallHitWatch();
            Check(Chainloader.PluginInfos.TryGetValue(Plugin.Guid, out var ts) && ts.Metadata.Version.ToString() == TSBuild.Version, "F0 TerroritySmellatory under test is loaded", $"{ts?.Metadata.Version} (built {TSBuild.Version})");
            Check(GroupsBridge.Available && GuildsBridge.Available, "F0 Groups and Guilds are loaded and their APIs found", $"Groups {GroupsBridge.Available}, Guilds {GuildsBridge.Available}");
            Check(!TSConfig.Sync.IsSourceOfTruth && !TSConfig.FriendlyFireBetweenMates.Value, "F0 this client runs the server's FriendlyFireBetweenMates (off)", $"source of truth {TSConfig.Sync.IsSourceOfTruth}, value {TSConfig.FriendlyFireBetweenMates.Value}");

            // A war world: the server forces PvP everywhere, so nothing below is stopped by a PvP toggle.
            yield return Ask("worldpvp on");
            yield return WaitFor(() => Presence.ForcedPvP == true && p.IsPVPEnabled(), 20f);
            Check(waitOk, "F1 the server's world PvP rule holds this player's PvP on", $"server '{mpReply}'; ForcedPvP {Presence.ForcedPvP}, IsPVPEnabled {p.IsPVPEnabled()}");

            Vector3 home = p.transform.position;
            Vector3 standAt = OnGround(home + Vector3.right * 3f);
            yield return Ask(string.Format(IC, "standin {0} {1} {2}", standAt.x, standAt.y + 0.2f, standAt.z));
            Player second = null;
            yield return WaitFor(() => (second = Player.GetAllPlayers().FirstOrDefault(q => q != null && q != p && q.GetPlayerID() == StandInId)) != null, 30f);
            Check(second != null && !second.m_nview.IsOwner(), "F2 the server's stand-in is a second player to this client",
                $"server '{mpReply}'; {(second == null ? "no Player instance" : $"a Player 3 m away, owned here {second.m_nview.IsOwner()}")}");
            if (second == null) { Result("SKIP", "F every hit", "no second player (NOT ASSESSED)"); yield return Ask("worldpvp choose"); yield break; }

            // Baseline: a stranger's hit lands (otherwise nothing below would mean anything).
            Check(!GroupsBridge.IsGroupMate(second) && !GuildsBridge.IsGuildMate(second), "F3 before staging, the stand-in is nobody's mate", "");
            yield return HitMe(second, "blunt", 20f, false);
            Check(Landed && lost > 1f, "F3 a stranger's blow lands", Lost);
            bool baseline = Landed && lost > 1f;
            yield return HitMe(second, "fire", 20f, true);
            Check(Landed && lost > 1f, "F3 a stranger's area blast lands", Lost);

            // --- a GROUP mate ---
            string g = MakeGroupWithStandIn(second);
            Check(GroupsBridge.IsGroupMate(second), "F4 the stand-in is a group mate (Groups.API.FindGroupMemberByPlayerId)", g);
            yield return HitMe(second, "blunt", 20f, false);
            Check(Refused, "F5 a group mate's blow does no harm", Lost);
            yield return HitMe(second, "fire", 20f, true);
            Check(Refused, "F6 a group mate's AREA BLAST does no harm (the hole 0.7.1 closes: Groups lets it through)", Lost);
            yield return HitMe(second, "blunt", 0f, true, SEMan.s_statusEffectRested);
            Check(Landed && seGot, "F7 a group mate's help still lands (a harmless blast carrying Rested)", $"{Ran}; Rested applied {seGot}");
            yield return HitMe(second, "blunt", 0f, true, SEMan.s_statusEffectPoison);
            Check(Refused && !seGot, "F8 a group mate's harmful effect alone does not land (Poison, no damage)", $"Poison applied {seGot}; {Lost}");

            // --- duel ground ---
            yield return Ask(string.Format(IC, "duel {0} {1} 15", home.x, home.z));
            yield return WaitFor(() => TerritoryIndex.GoverningAt(p.transform.position)?.IsDuel == true, 20f);
            Territory ring = TerritoryIndex.GoverningAt(p.transform.position);
            Check(waitOk && ring != null && ring.PvP == PvPRule.ForcedOn, "F9 the server's duel ground reached this client, a war zone", $"server '{mpReply}'; here {(ring == null ? "none" : $"{ring.Name}, duel {ring.IsDuel}, pvp {ring.PvP}")}");
            yield return HitMe(second, "blunt", 20f, false);
            Check(Landed && lost > 1f, "F9 on the same duel ground a group mate's blow lands (Groups' own refusal is stepped past too)", Lost);
            yield return HitMe(second, "fire", 20f, true);
            Check(Landed, "F9 ...and a group mate's area blast", Lost);

            Vector3 outside = OnGround(home + Vector3.right * 40f);
            yield return Ask(string.Format(IC, "standin-move {0} {1} {2}", outside.x, outside.y + 0.2f, outside.z));
            yield return WaitFor(() => second != null && Vector3.Distance(second.transform.position, outside) < 4f, 20f);
            Check(waitOk, "F10 the stand-in has stepped off the duel ground", $"{(second == null ? "gone" : $"{Vector3.Distance(second.transform.position, home):0.0} m from this player")}");
            yield return HitMe(second, "fire", 20f, true);
            Check(Refused, "F10 a group mate OFF the duel ground cannot hit in", Lost);
            yield return Ask("duel-remove");
            yield return WaitFor(() => TerritoryIndex.GoverningAt(p.transform.position) == null, 20f);
            yield return Ask(string.Format(IC, "standin-move {0} {1} {2}", standAt.x, standAt.y + 0.2f, standAt.z));
            yield return WaitFor(() => second != null && Vector3.Distance(second.transform.position, standAt) < 4f, 20f);

            // --- the server's switch ---
            yield return Ask("ff on");
            yield return WaitFor(() => TSConfig.FriendlyFireBetweenMates.Value, 20f);
            Check(waitOk, "F11 the server's FriendlyFireBetweenMates on reaches this client", $"server '{mpReply}'");
            yield return HitMe(second, "fire", 20f, true);
            Check(Landed, "F11 switched on, this rule steps aside: Groups' own setting lets a mate's area blast through again", Lost);
            yield return HitMe(second, "blunt", 20f, false);
            Check(Refused, "F11 ...while Groups still stops a mate's plain blow itself", Lost);
            yield return Ask("ff off");
            yield return WaitFor(() => !TSConfig.FriendlyFireBetweenMates.Value, 20f);
            Check(waitOk, "F11 and off again", $"server '{mpReply}'");

            // --- a GUILD mate (and no group) ---
            LeaveGroup();
            Check(!GroupsBridge.IsGroupMate(second), "F12 the group is left: the stand-in is no group mate", "");
            string gd = MakeGuildWithStandIn();
            PutStandInInPlayerList(second);
            bool guildMate = GuildsBridge.IsGuildMate(second);
            Check(guildMate, "F12 the stand-in is a guild mate (Guilds.API.GetOwnGuild and GetPlayerGuild(Player))", gd);
            if (guildMate)
            {
                yield return HitMe(second, "blunt", 20f, false, 0, true);
                Check(Refused, "F13 a guild mate's blow does no harm", Lost);
                yield return HitMe(second, "fire", 20f, true, 0, true);
                Check(Refused, "F14 a guild mate's AREA BLAST does no harm (Guilds lets it through)", Lost);
            }
            else Result("SKIP", "F13-F14 a guild mate's hits", "the guild could not be staged (NOT ASSESSED)");
            DeleteStagedGuild();

            // Not a mate any more: hits land again.
            yield return HitMe(second, "fire", 20f, true);
            Check(Landed, "F15 out of the guild and the group, the stand-in's blast lands again", Lost);
            if (!baseline) Result("FAIL", "F baseline", "a stranger's blow did not land: the refusals above prove nothing");

            yield return Ask("standin-remove");
            yield return Ask("worldpvp choose");
            p.SetGodMode(true);
        }
    }
}
