using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerroritySmellatory
{
    // THE CAPTURE RULE, RUN BY THE SERVER (0.7.0) - once a second, for every territory with TerritoryFlags.Capturable.
    //
    // The rule itself is Core/CaptureMath.cs (pure, harness-tested): who is in a circle, what the shield is, what a second of standing there does.
    // This file is everything that touches the game: WHO is in the circle (read from each player's character object on the SERVER, never from what a
    // player's game says), which side each player is on (Integration/GuildsBridge.cs), what a capture does to the record, and what each player is
    // told (Protocol.RpcCapture). Rules/CaptureStandards.cs is the other half: the standard, founding, expiry and the supply cache.
    //
    // NOTHING HERE TRUSTS A CLIENT. Positions are the character ZDOs' (the server's own copy), a side is Guilds' answer for the connection a
    // request arrived on, admin status is the server's adminlist, and the clock is the server's. The one thing a player's game writes that is
    // read here is the bool "TS_noCount" on its own character ZDO - an admin standing in god or ghost mode asking not to be counted - and it is
    // honoured only for a peer the SERVER knows is an admin.
    //
    // A CLIENT DOES NOTHING HERE. Tick returns at once on anything that is not the server (a dedicated server, a listen host, single player).
    //
    // IF THE STORE CANNOT BE SAVED (read-only: a file that failed to read, or one a newer build wrote) THE RULE FREEZES - no capture, no neutral,
    // no expiry - and says so once. A capture that could not be written down would be a capture that happened on screen and not on disk.
    internal static class Capture
    {
        /// <summary>
        /// One connected player as the rule sees them this second. Built from the server's own copies: the peer, its character ZDO, Guilds' answer.
        /// </summary>
        internal sealed class Person
        {
            /// <summary>The connection; null for this process's own player (a listen host, or single player).</summary>
            internal ZNetPeer Peer;

            internal long Id;
            internal string Name = "";
            internal CaptureSide Side;
            internal bool Admin;

            /// <summary>Has a character in the world. False on the death screen and while loading: connected, so a holder online, but standing nowhere.</summary>
            internal bool HasCharacter;
            internal Vector3 Pos;
            internal bool Alive;

            /// <summary>An ADMIN who asked not to be counted (god or ghost mode). Only ever true for a peer the server knows is an admin.</summary>
            internal bool NoCount;

            /// <summary>0.7.2: an ADMIN who is building at no cost: a standard they build marks an unclaimed outpost instead of founding one of their own.
            /// Only ever true for a peer the server knows is an admin.</summary>
            internal bool NoCost;

            internal long Key => Peer != null ? Peer.m_uid : 0L;
        }

        /// <summary>What the server remembers of one outpost between seconds. Never saved: a restart starts every bar at zero.</summary>
        private sealed class OutpostState
        {
            internal readonly CaptureProgress Progress = new CaptureProgress();
            internal CapturePhase Phase;
            internal ShieldReason Shield;
            internal bool HoldersWereOnline;
            internal float LastAttackNotice = -100000f;
            internal float RetryAt;
            internal int PushedShield = -1;
            internal readonly CaptureStatus Status = new CaptureStatus();

            /// <summary>Who held the outpost at the last step, to notice a holder that changed by anything but this rule's own capture.</summary>
            internal CaptureSide LastHolder;
            internal bool HolderSeen;
        }

        /// <summary>What the server last told one player (so a state goes out when something changed, not blindly).</summary>
        private sealed class PeerView
        {
            internal bool SideSent;
            internal CaptureSide Side;
            internal int StatusOutpost;
        }

        /// <summary>The players of this second (rebuilt by <see cref="EnsureFresh"/>). CaptureStandards reads it too.</summary>
        internal static readonly List<Person> People = new List<Person>();

        private static readonly int NoCountKey = "TS_noCount".GetStableHashCode();
        private static readonly int NoCostKey = "TS_noCost".GetStableHashCode();

        /// <summary>The rule moves once a second, however many frames that is: a frame is not a unit of capture time.</summary>
        private const float StepSeconds = 1f;

        /// <summary>A hitch of the server (a long save, a stall) is a few seconds of standing in the circle, not a minute of it.</summary>
        private const float MaxStepSeconds = 3f;

        /// <summary>A holder's "last seen" time in memory is moved on at most this often while holders are online; it rides along with the next save.</summary>
        private const long SeenWriteTicks = TimeSpan.TicksPerMinute;

        /// <summary>...and is saved by itself at most this often: an unsaved value only matters for the abandon timer after a crash.</summary>
        private const float SeenSaveSeconds = 600f;

        /// <summary>"Your outpost is under attack" is said once in a while, not once a second of a fight.</summary>
        private const float AttackNoticeSeconds = 300f;

        /// <summary>How often the holders that are guilds are looked up (a rename, a deletion): nothing here needs a second's precision.</summary>
        private const float GuildCheckSeconds = 15f;

        /// <summary>A guild is gone only after Guilds has failed to find it on every check for this long.</summary>
        private const float GuildGoneSeconds = 120f;

        /// <summary>...and when Guilds' whole list is empty (every guild deleted, or a list not read yet) only after it has STAYED empty this long.</summary>
        private const float GuildListEmptySeconds = 600f;

        private static readonly Dictionary<int, OutpostState> _states = new Dictionary<int, OutpostState>();
        private static readonly Dictionary<long, PeerView> _views = new Dictionary<long, PeerView>();
        private static readonly HashSet<long> _seenViews = new HashSet<long>();
        private static readonly List<Territory> _outposts = new List<Territory>();
        private static readonly List<SidePresence> _present = new List<SidePresence>();
        private static readonly Dictionary<string, float> _logged = new Dictionary<string, float>();

        // Guild holders (design A12): when each (outpost, guild) pair was first missing, in an unbroken run of checks.
        private static readonly Dictionary<long, float> _guildMissingSince = new Dictionary<long, float>();
        private static readonly HashSet<long> _guildSeen = new HashSet<long>();
        private static readonly Dictionary<int, float> _guildRetryAt = new Dictionary<int, float>();
        private static readonly List<Territory> _guildWork = new List<Territory>();
        private static float _nextGuildCheck;
        private static float _guildListEmptySince = -1f;

        private static float _accum;
        private static float _peopleAt = -100f;
        private static float _nextSeenSave;
        private static bool _seenDirty;
        private static bool _live, _reported, _frozenSaid;

        // ─────────────────────────────────────────────────────────────
        // SESSION
        // ─────────────────────────────────────────────────────────────

        /// <summary>A new world session, or this machine is not a server any more: nothing of the last one stays. Progress is never saved, so this is also what a restart does.</summary>
        internal static void Reset()
        {
            _states.Clear();
            _views.Clear();
            _seenViews.Clear();
            _outposts.Clear();
            _present.Clear();
            _logged.Clear();
            People.Clear();
            _accum = 0f;
            _peopleAt = -100f;
            _nextSeenSave = 0f;
            _seenDirty = false;
            _live = false;
            _reported = false;
            _frozenSaid = false;
            _guildMissingSince.Clear();
            _guildSeen.Clear();
            _guildRetryAt.Clear();
            _guildWork.Clear();
            _nextGuildCheck = 0f;
            _guildListEmptySince = -1f;
        }

        /// <summary>The live phase of one outpost, for the console on a machine that is the server. Idle when the rule has not looked at it.</summary>
        internal static CapturePhase PhaseOf(int territoryId) =>
            _states.TryGetValue(territoryId, out OutpostState s) ? s.Phase : CapturePhase.Idle;

        /// <summary>The shield the rule worked out for this outpost at its last check (None when it has not looked at it). CaptureStandards uses it to tell a standard that fell legally from one that did not.</summary>
        internal static ShieldReason ShieldOf(int territoryId) =>
            _states.TryGetValue(territoryId, out OutpostState s) ? s.Shield : ShieldReason.None;

        /// <summary>
        /// The shield of an outpost worked out NOW (from the players connected this moment) and remembered as its last check. For a standard that is
        /// being put up this instant - after a capture, or a founding - so its keys are right from the first frame, not from the next second.
        /// </summary>
        internal static ShieldReason RefreshShield(Territory t)
        {
            EnsureFresh();
            CaptureSettings cfg = TSConfig.CaptureSettingsNow();
            ShieldReason shield = ComputeShield(t, CountOnline(t.Holder), DateTime.UtcNow.Ticks, in cfg);
            if (!_states.TryGetValue(t.Id, out OutpostState s))
            {
                s = new OutpostState();
                _states[t.Id] = s;
            }
            s.Shield = shield;
            s.PushedShield = (int)shield;   // the keys about to be written already say it
            return shield;
        }

        /// <summary>An outpost left (deleted, or no longer capturable): its bar and its notice clocks go with it.</summary>
        internal static void Forget(int territoryId) => _states.Remove(territoryId);

        // ─────────────────────────────────────────────────────────────
        // THE ONCE-A-SECOND STEP
        // ─────────────────────────────────────────────────────────────

        internal static void Tick(float dt)
        {
            ZNet net = ZNet.instance;
            if (net == null || ZDOMan.instance == null || !net.IsServer() || !TerritoryStore.IsLoaded)
            {
                if (_live) Reset();
                return;
            }
            _live = true;

            _accum += dt;
            if (_accum < StepSeconds) return;
            float step = Mathf.Min(_accum, MaxStepSeconds);
            _accum = 0f;

            bool kit = CaptureStandards.KitPresent;
            ReportOnce(kit);

            if (!TerritoryStore.Writable)
            {
                if (!_frozenSaid)
                {
                    _frozenSaid = true;
                    Plugin.Log.LogWarning("Capture: the territory store is read-only (" + TerritoryStore.ReadOnlyReason + ") - outposts are frozen: nothing is captured, lost or expired until it is fixed.");
                }
                return;
            }
            _frozenSaid = false;

            long nowTicks = DateTime.UtcNow.Ticks;
            CaptureStandards.ExpireFounded(nowTicks);
            CheckGuildHolders(nowTicks);   // before the snapshot below: a rename or a deletion replaces records in the store's list

            // A snapshot of the outposts: a capture saves (replacing records in the store's list) while this loop is still going.
            _outposts.Clear();
            foreach (Territory t in TerritoryStore.Territories)
                if (t.IsCapturable) _outposts.Add(t);

            if (_outposts.Count == 0)
            {
                _states.Clear();
                return;
            }

            EnsureFresh(true);
            CaptureSettings cfg = TSConfig.CaptureSettingsNow();

            foreach (Territory t in _outposts)
            {
                try
                {
                    if (!_states.TryGetValue(t.Id, out OutpostState s))
                    {
                        s = new OutpostState();
                        _states[t.Id] = s;
                    }
                    StepOutpost(t, s, nowTicks, step, in cfg, kit);
                }
                catch (Exception ex)
                {
                    LogEvery("step" + t.Id, $"Capture: outpost #{t.Id} '{t.Name}' failed this second (non-fatal, the others go on): {ex}");
                }
            }

            // An outpost that is gone, or no longer capturable, takes its bar with it.
            if (_states.Count > _outposts.Count)
            {
                var keep = new HashSet<int>();
                foreach (Territory t in _outposts) keep.Add(t.Id);
                var drop = new List<int>();
                foreach (int id in _states.Keys)
                    if (!keep.Contains(id)) drop.Add(id);
                foreach (int id in drop) _states.Remove(id);
            }

            SendStates();
            SaveSeen();
        }

        private static void ReportOnce(bool kit)
        {
            if (_reported) return;
            _reported = true;
            int n = 0, held = 0, founded = 0;
            foreach (Territory t in TerritoryStore.Territories)
            {
                if (!t.IsCapturable) continue;
                n++;
                if (t.IsHeld) held++;
                if (t.Founded) founded++;
            }
            Plugin.Log.LogInfo($"Capture: {n} outposts ({held} held, {founded} founded)");
            Plugin.Log.LogInfo(kit
                ? "Capture: the war-camp kit is installed: a held outpost keeps a standard, and breaking it makes the outpost neutral"
                : "Capture: the war-camp kit is not installed: outposts are taken by holding the ground");
        }

        private static void StepOutpost(Territory t, OutpostState s, long nowTicks, float dt, in CaptureSettings cfg, bool kit)
        {
            t.GetStandardPoint(out float cx, out float cz);
            CaptureSide holder = t.Holder;
            bool held = !holder.IsNone;

            // A bar belongs to the holder it was raised against. When the holder changes by anything but this rule's own capture (an admin's
            // terr_holder, a reloaded file, a guild that is gone), a bar already running is emptied: without the kit a bar above zero runs to its
            // end whatever the shield does (rule 6), so progress earned on neutral ground would otherwise carry straight through a new holder's
            // lock and absence. Found by the first client run without the kit (2026-12-07, C201 to C204: 'Rising 36%, shield HoldersAway').
            if (!s.HolderSeen || !(s.LastHolder == holder))
            {
                if (s.HolderSeen)
                {
                    s.Progress.Seconds = 0f;
                    s.Progress.Owner = CaptureSide.None;
                    s.RetryAt = 0f;
                }
                s.LastHolder = holder;
                s.HolderSeen = true;
            }

            // Who is in the circle (alive, flat distance, not an admin who asked not to be counted), and how many of the holders are connected at all.
            _present.Clear();
            int holdersOnline = 0;
            foreach (Person p in People)
            {
                if (held && p.Side == holder) holdersOnline++;
                if (!p.HasCharacter || !p.Alive || p.NoCount) continue;
                if (!CaptureMath.InCircle(p.Pos.x, p.Pos.z, cx, cz, cfg.CaptureRadius)) continue;

                int at = _present.FindIndex(x => x.Side == p.Side);
                if (at < 0) _present.Add(new SidePresence { Side = p.Side, Count = 1 });
                else _present[at] = new SidePresence { Side = _present[at].Side, Count = _present[at].Count + 1 };
            }

            // When a holder was last connected. While some are online it moves on once a minute; the moment the last one leaves it is stamped exactly,
            // so the grace after a log-off counts from the log-off. A held outpost whose last-seen time is not known (a hand-written file) starts its
            // abandon clock now - "unknown" is never guessed as long ago, and never left to keep an outpost safe for ever - but NOT as "a holder was
            // here a moment ago": nobody is, and a stamp of "now" would also open the grace (HoldersAwake) and read as holders awake for a quarter of
            // an hour with nobody home. So the first stamp is back-dated past the grace (a second beyond it: the grace test is inclusive): the abandon
            // clock starts from a real time, and the grace is already spent.
            if (held)
            {
                if (holdersOnline > 0)
                {
                    if (nowTicks - t.HolderSeenUtcTicks >= SeenWriteTicks) StampSeen(t, nowTicks);
                }
                else if (s.HoldersWereOnline)
                {
                    StampSeen(t, nowTicks);
                }
                else if (t.HolderSeenUtcTicks <= 0L)
                {
                    long graceTicks = (long)(Math.Max(0f, cfg.GraceMinutes) * (double)TimeSpan.TicksPerMinute);
                    StampSeen(t, Math.Max(1L, nowTicks - graceTicks - TimeSpan.TicksPerSecond));
                }
                s.HoldersWereOnline = holdersOnline > 0;
            }
            else
            {
                s.HoldersWereOnline = false;
            }

            ShieldReason shield = ComputeShield(t, holdersOnline, nowTicks, in cfg);
            s.Shield = shield;
            CaptureStandards.PushShield(t.Id, shield, ref s.PushedShield);

            // A capture that could not be saved waits before trying again, with its bar full, rather than logging a failure every second.
            if (s.RetryAt > Time.realtimeSinceStartup)
            {
                FillStatus(t, s, CapturePhase.Rising, nowTicks, in cfg);
                return;
            }

            float before = s.Progress.Seconds;
            // 0.7.4: another mod on the server may let one side take it faster (Rules/OutpostHooks.cs); without one the rate is 1.
            float rate = _present.Count == 1 ? OutpostHooks.Rate(t.Id, _present[0].Side) : 1f;
            CaptureStepResult r = CaptureMath.Step(s.Progress, holder, kit, shield, _present, dt, in cfg, rate);
            s.Phase = r.Phase;
            FillStatus(t, s, r.Phase, nowTicks, in cfg);

            if (r.Captured)
            {
                OnCaptured(t, s, r.Taker, nowTicks, in cfg);
                return;
            }

            // Without the kit there is no standard whose health to watch: the attack is "the bar left zero".
            if (!kit && held && before <= 0f && s.Progress.Seconds > 0f) NoticeUnderAttack(t);
        }

        private static void StampSeen(Territory t, long nowTicks)
        {
            t.HolderSeenUtcTicks = nowTicks;   // the STORED record, in place: no revision, no snapshot - nobody else reads this one, and a save carries it
            _seenDirty = true;
        }

        /// <summary>Rule 4: the standard takes no damage while held and (locked, or its holders away and not abandoned).</summary>
        private static ShieldReason ComputeShield(Territory t, int holdersOnline, long nowTicks, in CaptureSettings cfg)
        {
            bool held = t.IsHeld;
            bool locked = CaptureMath.Locked(t.CapturedUtcTicks, nowTicks, cfg.LockMinutes);
            bool awake = CaptureMath.HoldersAwake(holdersOnline, t.HolderSeenUtcTicks, nowTicks, cfg.MinDefendersOnline, cfg.GraceMinutes);
            bool abandoned = CaptureMath.Abandoned(t.HolderSeenUtcTicks, nowTicks, cfg.AbandonDays);
            ShieldReason why = CaptureMath.ShieldOf(held, locked, awake, abandoned);
            return why == ShieldReason.None && !OutpostHooks.Open(t.Id) ? ShieldReason.Closed : why;   // 0.7.4: nobody asks, nobody closes
        }

        private static void FillStatus(Territory t, OutpostState s, CapturePhase phase, long nowTicks, in CaptureSettings cfg)
        {
            CaptureStatus st = s.Status;
            st.TerritoryId = t.Id;
            st.Phase = phase;
            st.Progress = CaptureMath.Fraction(s.Progress, in cfg);
            st.SideName = s.Progress.Seconds > 0f && !s.Progress.Owner.IsNone ? s.Progress.Owner.Name ?? "" : "";
            st.Shield = s.Shield;
            st.LockSecondsLeft = CaptureMath.LockSecondsLeft(t.CapturedUtcTicks, nowTicks, cfg.LockMinutes);
        }

        private static void OnCaptured(Territory t, OutpostState s, CaptureSide taker, long nowTicks, in CaptureSettings cfg)
        {
            CaptureSide old = t.Holder;
            Territory updated = t.Clone();
            updated.SetHolder(taker);
            updated.CapturedUtcTicks = nowTicks;
            updated.HolderSeenUtcTicks = nowTicks;
            updated.NeutralUtcTicks = 0L;

            string line = $"{taker.Name} took outpost #{t.Id} '{t.Name}'" + (old.IsNone ? "" : $" from {old.Name}");
            if (!TerritoryServer.ServerEdit(updated, line))
            {
                // Nothing was written, so nothing changed hands: the bar stays full and the capture is tried again in half a minute.
                s.Progress.Owner = taker;
                s.Progress.Seconds = Mathf.Max(cfg.CaptureSeconds, 0.001f);
                s.RetryAt = Time.realtimeSinceStartup + 30f;
                s.Phase = CapturePhase.Rising;
                return;
            }

            s.RetryAt = 0f;
            s.HoldersWereOnline = true;
            s.LastAttackNotice = -100000f;
            s.Shield = ComputeShield(updated, CountOnline(taker), nowTicks, in cfg);
            s.Phase = s.Shield != ShieldReason.None ? CapturePhase.Shielded : CapturePhase.Idle;
            FillStatus(updated, s, s.Phase, nowTicks, in cfg);

            CaptureStandards.OnCaptured(updated);
            Broadcast(new CaptureNotice { Kind = CaptureNoticeKind.Taken, Text0 = taker.Name ?? "", Text1 = t.DisplayName });
        }

        // ─────────────────────────────────────────────────────────────
        // A GUILD THAT HOLDS AN OUTPOST IS RENAMED OR DELETED (design A12)
        //
        // The holder of a guild's outpost is kept by the guild's NUMBER and its name as last seen. About every 15 s, while Guilds is readable:
        //   * the number still answers, under another name: the stored name follows (one save). Guilds renames a guild by re-keying its list; the
        //     number lives inside the guild's own record, which a rename moves untouched, so it never changes (Guilds.decompiled.cs:242-250, 4978-4987).
        //   * the number answers nothing: the guild may be GONE - or Guilds is reading its files again (a file watcher re-reads them whenever one
        //     changes: 4497-4511, 4665-4675; the list is rebuilt from nothing, 5085-5175), or the call threw. So never on one answer: it is gone only
        //     when it has been missing on EVERY check for two minutes, no call failed in between, and Guilds' list was not empty at that moment (if
        //     every guild was deleted the list is empty for good: then only after it has stayed empty for ten minutes). The outpost then goes neutral
        //     exactly as if its standard had fallen.
        // Guilds absent or unreadable: nothing happens - an outpost held by a guild nobody can resolve stays held, and the abandon rule opens it.
        // ─────────────────────────────────────────────────────────────

        private static void CheckGuildHolders(long nowTicks)
        {
            float now = Time.realtimeSinceStartup;
            if (now < _nextGuildCheck) return;
            _nextGuildCheck = now + GuildCheckSeconds;

            _guildWork.Clear();
            foreach (Territory t in TerritoryStore.Territories)
                if (t.IsCapturable && t.HolderGuildId != 0) _guildWork.Add(t);
            if (_guildWork.Count == 0 || !GuildsBridge.Available)
            {
                _guildMissingSince.Clear();
                _guildListEmptySince = -1f;
                return;
            }

            bool countKnown = GuildsBridge.TryGuildCount(out int count);
            if (countKnown && count == 0)
            {
                if (_guildListEmptySince < 0f) _guildListEmptySince = now;
            }
            else
            {
                _guildListEmptySince = -1f;
            }

            _guildSeen.Clear();
            foreach (Territory t in _guildWork)
            {
                if (_guildRetryAt.TryGetValue(t.Id, out float retry) && now < retry) continue;
                long key = ((long)t.Id << 32) | (uint)t.HolderGuildId;   // a new guild taking the outpost starts its own run
                _guildSeen.Add(key);

                GuildAnswer answer = GuildsBridge.LookUpGuild(t.HolderGuildId, out GuildInfo guild);
                if (answer == GuildAnswer.Failed)
                {
                    _guildMissingSince.Remove(key);   // a failed call breaks the run: it proves nothing either way
                    continue;
                }
                if (answer == GuildAnswer.Found)
                {
                    _guildMissingSince.Remove(key);
                    FollowGuildName(t, guild, now);
                    continue;
                }

                if (!_guildMissingSince.TryGetValue(key, out float since))
                {
                    _guildMissingSince[key] = now;
                    continue;
                }
                if (now - since < GuildGoneSeconds) continue;
                if (!countKnown) continue;   // no list to compare with: no verdict
                if (count == 0 && (_guildListEmptySince < 0f || now - _guildListEmptySince < GuildListEmptySeconds)) continue;

                ClearGoneGuild(t, nowTicks, now);
                _guildMissingSince.Remove(key);
            }

            if (_guildMissingSince.Count > _guildSeen.Count)
            {
                var stale = new List<long>();
                foreach (long k in _guildMissingSince.Keys)
                    if (!_guildSeen.Contains(k)) stale.Add(k);
                foreach (long k in stale) _guildMissingSince.Remove(k);
            }
        }

        /// <summary>The guild is still there under another name: the outpost's stored name follows. Compared as the record would keep it (cleaned), so a name with a character the record drops is not "renamed" every 15 s.</summary>
        private static void FollowGuildName(Territory t, GuildInfo guild, float now)
        {
            string want = Territory.CleanName(guild.Name, Territory.MaxNameLength);
            string have = Territory.CleanName(t.HolderGuildName, Territory.MaxNameLength);
            if (want.Length == 0 || want == have) return;

            Territory updated = t.Clone();
            updated.HolderGuildName = want;   // the number stays: it is the guild
            if (!TerritoryServer.ServerEdit(updated, $"guild '{have}' is now called '{want}': outpost #{t.Id} '{t.Name}' follows"))
                _guildRetryAt[t.Id] = now + 120f;   // a save that failed is not retried (and logged) every 15 s
        }

        /// <summary>The guild is gone: the outpost is nobody's, exactly as when its standard falls (the standard is taken down by the next reconcile).</summary>
        private static void ClearGoneGuild(Territory t, long nowTicks, float now)
        {
            string oldName = t.HolderGuildName;
            Territory updated = t.Clone();
            updated.SetHolder(CaptureSide.None);
            updated.CapturedUtcTicks = 0L;
            updated.HolderSeenUtcTicks = 0L;
            updated.NeutralUtcTicks = nowTicks;   // a founded outpost's expiry clock starts here
            if (!TerritoryServer.ServerEdit(updated, $"guild '{oldName}' (number {t.HolderGuildId}) no longer exists: outpost #{t.Id} '{t.Name}' is nobody's now", warn: true))
            {
                _guildRetryAt[t.Id] = now + 120f;
                return;
            }

            CaptureStandards.OnHolderCleared(t.Id);
            Broadcast(new CaptureNotice { Kind = CaptureNoticeKind.Fallen, Text0 = t.DisplayName, Text1 = oldName });
        }

        /// <summary>
        /// 0.7.4, for another mod on the server (Rules/OutpostHooks.cs): the outpost goes back to nobody, by a rule and by no fight. Not a capture: nobody took
        /// it. Its standard is taken down by the next pass, as when a guild is gone. True when it is nobody's now (it may have been already: then nothing is said).
        /// </summary>
        internal static bool ToNobody(Territory t, string why)
        {
            if (t == null || !t.IsCapturable) return false;
            if (!t.IsHeld) return true;
            string old = t.HolderName;
            Territory updated = t.Clone();
            updated.SetHolder(CaptureSide.None);
            updated.CapturedUtcTicks = 0L;
            updated.HolderSeenUtcTicks = 0L;
            updated.NeutralUtcTicks = DateTime.UtcNow.Ticks;
            if (!TerritoryServer.ServerEdit(updated, $"outpost #{t.Id} '{t.Name}' is nobody's again, it was {old}'s ({why})")) return false;

            CaptureStandards.OnHolderCleared(t.Id);
            Broadcast(new CaptureNotice { Kind = CaptureNoticeKind.Reset, Text0 = t.DisplayName });
            return true;
        }

        // ─────────────────────────────────────────────────────────────
        // THE PLAYERS
        // ─────────────────────────────────────────────────────────────

        /// <summary>The players, as of this second or the last half second. Anything that needs them between steps (a notice, a founding) asks for this first.</summary>
        internal static void EnsureFresh(bool force = false)
        {
            if (!force && Time.realtimeSinceStartup - _peopleAt < 0.5f) return;
            _peopleAt = Time.realtimeSinceStartup;
            RefreshPeople();
        }

        private static void RefreshPeople()
        {
            People.Clear();
            ZNet net = ZNet.instance;
            ZDOMan zdos = ZDOMan.instance;
            if (net == null || zdos == null) return;

            // This process's own player: a listen host, or single player. A dedicated server has none (Player.m_localPlayer is null there).
            Player me = Player.m_localPlayer;
            if (me != null)
            {
                long id = me.GetPlayerID();
                CaptureSide side = GuildsBridge.LocalSide();
                if (id != 0L && !side.IsNone)
                {
                    ZDOID character = net.LocalPlayerCharacterID;
                    ZDO z = character.IsNone() ? null : zdos.GetZDO(character);
                    var p = new Person { Peer = null, Id = id, Name = side.IsGuild ? me.GetPlayerName() : side.Name, Side = side, Admin = true };
                    Fill(p, z);
                    People.Add(p);
                }
            }

            foreach (ZNetPeer peer in net.GetPeers())
            {
                if (peer == null || peer.m_rpc == null || !peer.IsReady()) continue;
                ZDO z = peer.m_characterID.IsNone() ? null : zdos.GetZDO(peer.m_characterID);
                long id = GuildsBridge.PlayerIdOf(peer, z);
                if (id == 0L) continue;
                CaptureSide side = GuildsBridge.SideOf(peer, z);
                if (side.IsNone) continue;

                var p = new Person { Peer = peer, Id = id, Name = peer.m_playerName ?? "", Side = side, Admin = TerritoryServer.IsAdmin(peer) };
                Fill(p, z);
                People.Add(p);
            }
        }

        /// <summary>
        /// Where a player is and whether it is alive, from the server's copy of its character ZDO. Death is the bool s_dead on that ZDO (Player.OnDeath
        /// sets it, OnRespawn clears it); the peer's m_characterID is still the dead character's until the player asks to respawn, so a dead player has
        /// a character ID and a ZDO - and must not count.
        /// </summary>
        private static void Fill(Person p, ZDO z)
        {
            p.HasCharacter = z != null && z.IsValid();
            if (!p.HasCharacter)
            {
                p.Alive = false;
                return;
            }
            p.Pos = z.GetPosition();
            p.Alive = !z.GetBool(ZDOVars.s_dead, false);
            // The god / ghost key is a request to be left out, and only an admin may make it: a peer the server does not know as an admin is counted whatever its ZDO says.
            p.NoCount = p.Admin && z.GetBool(NoCountKey, false);
            p.NoCost = p.Admin && z.GetBool(NoCostKey, false);
        }

        internal static Person Find(long playerId)
        {
            foreach (Person p in People)
                if (p.Id == playerId) return p;
            return null;
        }

        /// <summary>How many connected players are on this side (holders online, for the shield).</summary>
        internal static int CountOnline(CaptureSide side)
        {
            int n = 0;
            foreach (Person p in People)
                if (p.Side == side) n++;
            return n;
        }

        /// <summary>Is any player (alive or not, in the world) within this many metres - height included - of the point?</summary>
        internal static bool AnyoneNear(Vector3 at, float metres)
        {
            float r2 = metres * metres;
            foreach (Person p in People)
                if (p.HasCharacter && (p.Pos - at).sqrMagnitude <= r2) return true;
            return false;
        }

        // ─────────────────────────────────────────────────────────────
        // TELLING PLAYERS
        // ─────────────────────────────────────────────────────────────

        private static void SendStates()
        {
            _seenViews.Clear();
            foreach (Person p in People)
            {
                long key = p.Key;
                _seenViews.Add(key);
                if (!p.HasCharacter) continue;   // nowhere to be standing in; told at its first second in the world

                if (!_views.TryGetValue(key, out PeerView v))
                {
                    v = new PeerView();
                    _views[key] = v;
                }

                // The outpost whose GROUND the player stands in (not only its circle: the bar shows a lock to anyone about to walk into it).
                Territory inside = null;
                float best = float.MaxValue;
                foreach (Territory o in _outposts)
                {
                    if (!o.Ground.Contains(p.Pos)) continue;
                    o.GetStandardPoint(out float cx, out float cz);
                    float d = (p.Pos.x - cx) * (p.Pos.x - cx) + (p.Pos.z - cz) * (p.Pos.z - cz);
                    if (d < best)
                    {
                        best = d;
                        inside = o;
                    }
                }

                OutpostState os = null;
                if (inside != null) _states.TryGetValue(inside.Id, out os);

                bool send = !v.SideSent || !v.Side.Equals(p.Side) || !string.Equals(v.Side.Name, p.Side.Name, StringComparison.Ordinal);
                CaptureStatus payload = null;
                if (os != null && os.Status.Phase != CapturePhase.Idle)
                {
                    payload = os.Status;
                    send = true;
                    v.StatusOutpost = inside.Id;
                }
                else if (v.StatusOutpost != 0)
                {
                    // The bar was up: take it down once. Idle where the player still stands; no status at all once they have walked out of the ground.
                    if (os != null && inside.Id == v.StatusOutpost) payload = os.Status;
                    send = true;
                    v.StatusOutpost = 0;
                }
                if (!send) continue;

                Deliver(p, Protocol.WriteCaptureState(p.Id, p.Side, payload));
                v.SideSent = true;
                v.Side = p.Side;
            }

            if (_views.Count > _seenViews.Count)
            {
                var gone = new List<long>();
                foreach (long k in _views.Keys)
                    if (!_seenViews.Contains(k)) gone.Add(k);
                foreach (long k in gone) _views.Remove(k);
            }
        }

        /// <summary>One package to one player: down its connection, or straight into this game's own client when the player IS the server.</summary>
        private static void Deliver(Person p, ZPackage pkg)
        {
            try
            {
                if (p.Peer == null) CaptureClient.DeliverLocal(pkg);
                else if (p.Peer.m_rpc != null && p.Peer.m_rpc.IsConnected()) p.Peer.m_rpc.Invoke(Protocol.RpcCapture, pkg);
            }
            catch (Exception ex)
            {
                LogEvery("send" + p.Key, $"Capture: could not tell {p.Name} (non-fatal): {ex.Message}");
            }
        }

        /// <summary>To everyone connected, the host's own player included.</summary>
        internal static void Broadcast(CaptureNotice n)
        {
            EnsureFresh();
            ZPackage pkg = Protocol.WriteCaptureNotice(n);
            foreach (Person p in People) Deliver(p, pkg);
        }

        /// <summary>To the players of one side (an outpost's holders).</summary>
        internal static void ToSide(CaptureSide side, CaptureNotice n)
        {
            if (side.IsNone) return;
            EnsureFresh();
            ZPackage pkg = Protocol.WriteCaptureNotice(n);
            foreach (Person p in People)
                if (p.Side == side) Deliver(p, pkg);
        }

        /// <summary>To one player (a refused founding goes to its builder).</summary>
        internal static void ToPerson(Person p, CaptureNotice n)
        {
            if (p != null) Deliver(p, Protocol.WriteCaptureNotice(n));
        }

        /// <summary>The holders are told their outpost is being hit - at most once in five minutes per outpost, whichever way the rule found out.</summary>
        internal static void NoticeUnderAttack(Territory t)
        {
            if (t == null || !t.IsHeld) return;
            if (!_states.TryGetValue(t.Id, out OutpostState s))
            {
                s = new OutpostState();
                _states[t.Id] = s;
            }
            float now = Time.realtimeSinceStartup;
            if (now - s.LastAttackNotice < AttackNoticeSeconds) return;
            s.LastAttackNotice = now;
            ToSide(t.Holder, new CaptureNotice { Kind = CaptureNoticeKind.UnderAttack, Text0 = t.DisplayName });
        }

        // ─────────────────────────────────────────────────────────────
        // SAVING "LAST SEEN"
        // ─────────────────────────────────────────────────────────────

        private static void SaveSeen()
        {
            if (!_seenDirty) return;
            float now = Time.realtimeSinceStartup;
            if (now < _nextSeenSave) return;
            _nextSeenSave = now + SeenSaveSeconds;
            _seenDirty = false;
            if (!TerritoryStore.Save(out string error)) Plugin.Log.LogWarning($"Capture: could not save when the holders were last seen (it rides along with the next save): {error}");
        }

        // ─────────────────────────────────────────────────────────────

        /// <summary>One log line per key per minute: a rule that fails every second must not bury the first failure.</summary>
        internal static void LogEvery(string key, string message)
        {
            float now = Time.realtimeSinceStartup;
            if (_logged.TryGetValue(key, out float last) && now - last < 60f) return;
            _logged[key] = now;
            Plugin.Log.LogWarning(message);
        }
    }
}
