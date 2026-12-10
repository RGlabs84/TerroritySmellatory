using System;
using System.Collections.Generic;
using UnityEngine;

namespace TerroritySmellatory
{
    // THE STANDARD, FOUNDING AND THE SUPPLY CACHE (0.7.0) - the half of the capture rule that touches the war-camp kit's pieces. Rules/Capture.cs is
    // the once-a-second step; this is everything that reads or writes an OP_Standard or an OP_SupplyCache.
    //
    // THE CONTRACT WITH THE KIT is a few ZDO keys and two prefab names (no assembly reference either way): GuildyMcWarface\src\Kit.cs. Everything
    // here runs only while ZNetScene has the OP_Standard prefab (KitPresent); without it an outpost is taken by holding the ground and none of this
    // exists. The server is the only writer of the capture keys, and it never reads a holder FROM a standard: the territory record is the truth, and
    // the standard is a picture of it that the server redraws whenever a pass finds it different.
    //
    //   A HELD outpost has a standard at its capture point. While it stands there is no capture progress. Breaking it makes the outpost NEUTRAL at
    //   once - unless its shield was up, when the break was not legal (a modified client, an admin's hammer) and the standard is put back.
    //   A standard with no OP_outpost is a PLAYER'S, freshly built: it founds an outpost, or is refused and removed (FoundRefusal), at the moment
    //   the server first sees it. A standard of an outpost that is not held, or that no longer exists or is no longer capturable, is removed.
    //   A held outpost with a supply cache inside its ground has the cache topped up on a timer.
    //
    // HOW THE SERVER FINDS THEM: ZDOMan's own iterative prefab scan, a slice of sectors a frame (the way Rules/Guards.cs finds its guards), then one
    // pass of Reconcile over everything found. A standard the server has just posted is remembered by its ZDOID for the session, so the scan being
    // a few frames behind never makes a second one; a ZDOID is a session handle (it is renumbered whenever the world is read) and is never saved.
    //
    // NOTHING IS REMOVED OR POSTED WHILE THE STORE CANNOT BE SAVED (TerritoryStore.Writable): a file that failed to read must not empty a world of its
    // standards, and a capture that could not be written down is not one. Founding is the exception, and refuses with ReadOnly so its builder is
    // told and refunded.
    internal static class CaptureStandards
    {
        internal const string StandardPrefab = "OP_Standard";
        internal const string CachePrefab = "OP_SupplyCache";

        internal static readonly int StandardHash = StandardPrefab.GetStableHashCode();
        internal static readonly int CacheHash = CachePrefab.GetStableHashCode();

        // The kit's keys (GuildyMcWarface Kit.cs). One table per TYPE on a ZDO: a long key written as an int lands in the int table and reads 0.
        private static readonly int OutpostKey = "OP_outpost".GetStableHashCode();             // int
        private static readonly int HolderPlayerKey = "OP_holderPlayer".GetStableHashCode();   // LONG
        private static readonly int HolderNameKey = "OP_holderName".GetStableHashCode();       // string
        private static readonly int ShieldKey = "OP_shield".GetStableHashCode();               // int
        private static readonly int ShieldWhyKey = "OP_shieldWhy".GetStableHashCode();         // int
        private static readonly int GuildKey = "OP_guild".GetStableHashCode();                 // int
        private static readonly int GuildNameKey = "OP_guildName".GetStableHashCode();         // string
        private static readonly int TintKey = "OP_tint".GetStableHashCode();                   // string RRGGBB

        /// <summary>Is the war-camp kit's standard a prefab of this game? Asked fresh each time: it is one dictionary lookup, and the answer cannot change inside a session.</summary>
        internal static bool KitPresent
        {
            get
            {
                ZNetScene scene = ZNetScene.instance;
                return scene != null && scene.HasPrefab(StandardHash);
            }
        }

        /// <summary>Seconds between the start of one pass and the next (the scan itself takes a few more).</summary>
        private const float PassSeconds = 2f;

        /// <summary>A builder the server cannot find among the connected players this long after the standard appeared is an unknown builder.</summary>
        private const float UnknownBuilderSeconds = 10f;

        /// <summary>
        /// The builder must be within this many metres (flat) of its standard when the server first judges it. A piece is placed within
        /// Player.m_maxPlaceDistance of the player (5 m, Player.cs:171), and the first look is at most a few seconds later; this is far more than a sprint covers in that time.
        /// </summary>
        private const float BuilderReachMetres = 100f;

        /// <summary>
        /// A standard further than this from its capture point (flat) is not at it: the admin moved the point. Far more than any rounding of a
        /// position that went through a float, far less than a standard next door.
        /// </summary>
        private const float MoveToleranceMetres = 1.5f;

        /// <summary>The door closer's hold, tuned live in Get Off My Lawn (Rules/DoorCloser.cs): below ~0.3 s the hand-back can be lost on a laggy link.</summary>
        private const float HandBackSeconds = 0.75f;

        /// <summary>"Your standard was put back" at most this often per outpost: a modified client that breaks it every pass must not flood its holders.</summary>
        private const float RestoredNoticeSeconds = 60f;

        /// <summary>After a fall that could not be saved: how long before trying again (so a full disk is one line a half minute, not one a pass).</summary>
        private const float RetrySeconds = 30f;

        private static readonly List<ZDO> _scan = new List<ZDO>();
        private static int _scanIndex;
        private static bool _scanning;
        private static bool _firstPassDone;
        private static float _nextPass;
        private static int _indexRevision = -1;
        private static ZNetScene _scene;

        // The standards, by outpost, as this session saw them. ZDOIDs are session handles: never written anywhere.
        private static readonly Dictionary<int, ZDOID> _stand = new Dictionary<int, ZDOID>();
        private static readonly Dictionary<ZDOID, int> _ownerOf = new Dictionary<ZDOID, int>();
        private static readonly HashSet<int> _seenStanding = new HashSet<int>();
        private static readonly Dictionary<int, float> _standY = new Dictionary<int, float>();
        private static readonly Dictionary<ZDOID, float> _health = new Dictionary<ZDOID, float>();
        private static readonly HashSet<ZDOID> _judged = new HashSet<ZDOID>();
        private static readonly Dictionary<ZDOID, float> _pending = new Dictionary<ZDOID, float>();
        private static readonly Dictionary<int, float> _retryAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _restoredAt = new Dictionary<int, float>();

        private static readonly Dictionary<int, List<ZDO>> _byOutpost = new Dictionary<int, List<ZDO>>();
        private static readonly List<ZDO> _fresh = new List<ZDO>();
        private static readonly List<Territory> _work = new List<Territory>();
        private static readonly HashSet<int> _capturable = new HashSet<int>();

        internal static void Reset()
        {
            _scene = null;
            _scan.Clear();
            _scanning = false;
            _firstPassDone = false;
            _nextPass = 0f;
            _indexRevision = -1;
            _stand.Clear();
            _ownerOf.Clear();
            _seenStanding.Clear();
            _standY.Clear();
            _health.Clear();
            _judged.Clear();
            _pending.Clear();
            _retryAt.Clear();
            _restoredAt.Clear();
            _byOutpost.Clear();
            _fresh.Clear();
            _work.Clear();
            _capturable.Clear();
            _supplyDue.Clear();
            _cacheScan.Clear();
            _cacheScanning = false;
            _supplyCheckAt = 0f;
            _warned.Clear();
        }

        /// <summary>Per frame, from Plugin.Update. A client does nothing here; the server keeps the standards.</summary>
        internal static void Tick()
        {
            ZNet net = ZNet.instance;
            ZNetScene scene = ZNetScene.instance;
            if (net == null || scene == null || ZDOMan.instance == null || !net.IsServer() || !TerritoryStore.IsLoaded)
            {
                if (_scene != null) Reset();
                return;
            }
            if (!ReferenceEquals(scene, _scene))
            {
                Reset();
                _scene = scene;
            }
            if (!scene.HasPrefab(StandardHash)) return;   // no kit: nothing is posted, founded or supplied

            StandardTick();
            SupplyTick(scene);
        }

        private static void StandardTick()
        {
            int revision = TerritoryIndex.LocalRevision;
            if (!_scanning && (Time.time >= _nextPass || revision != _indexRevision))
            {
                _indexRevision = revision;
                _scanning = true;
                _scanIndex = 0;
                _scan.Clear();
            }
            if (!_scanning) return;
            // a slice of the world's sectors a frame (ZDOMan's own scan: 400 sectors a call), so a big world never stalls the server
            if (!ZDOMan.instance.GetAllZDOsWithPrefabIterative(StandardPrefab, _scan, ref _scanIndex)) return;
            _scanning = false;
            _nextPass = Time.time + PassSeconds;
            try
            {
                Reconcile(_scan);
            }
            catch (Exception ex)
            {
                Capture.LogEvery("standards", $"Capture: reading the standards failed (non-fatal, tried again in a moment): {ex}");
            }
            finally
            {
                _scan.Clear();
            }
            _firstPassDone = true;
        }

        // ─────────────────────────────────────────────────────────────
        // ONE PASS
        // ─────────────────────────────────────────────────────────────

        private static void Reconcile(List<ZDO> found)
        {
            long now = DateTime.UtcNow.Ticks;
            bool writable = TerritoryStore.Writable;
            Capture.EnsureFresh();

            _byOutpost.Clear();
            _fresh.Clear();
            foreach (ZDO z in found)
            {
                if (z == null || !z.IsValid() || z.GetPrefab() != StandardHash) continue;
                // The server's own record of which outpost a standard belongs to wins over the key on it: a client that owns the ZDO could have rewritten the key.
                int id = _ownerOf.TryGetValue(z.m_uid, out int mine) ? mine : z.GetInt(OutpostKey, 0);
                if (id > 0)
                {
                    if (!_byOutpost.TryGetValue(id, out List<ZDO> list))
                    {
                        list = new List<ZDO>();
                        _byOutpost[id] = list;
                    }
                    if (!list.Exists(x => x.m_uid == z.m_uid)) list.Add(z);
                }
                else
                {
                    _fresh.Add(z);
                }
            }

            // 1. FOUNDING. A standard no outpost owns is a player's, freshly built. The standards that were already standing when the server started
            //    are not "freshly built": the first pass of a session only notes them (a world that had the kit before outposts existed keeps its
            //    standards), and every one after it is judged once.
            foreach (ZDO z in _fresh) JudgeFresh(z);

            // 2. THE OUTPOSTS. Over a snapshot: founding and a fall save, which replaces records in the store's own list.
            _work.Clear();
            _work.AddRange(TerritoryStore.Territories);
            _capturable.Clear();
            foreach (Territory t in _work)
                if (t.IsCapturable) _capturable.Add(t.Id);

            foreach (Territory t in _work)
            {
                if (!t.IsCapturable) continue;
                try
                {
                    ReconcileOutpost(t, writable, now);
                }
                catch (Exception ex)
                {
                    Capture.LogEvery("outpost" + t.Id, $"Capture: the standard of outpost #{t.Id} '{t.Name}' failed this pass (non-fatal): {ex}");
                }
            }

            // 3. ORPHANS: a standard that names an outpost that is gone, or is no longer capturable (deleted, or switched off). Not while the store
            //    cannot be trusted - a file that failed to read must not make every outpost's standard an orphan.
            if (writable)
            {
                foreach (KeyValuePair<int, List<ZDO>> kv in _byOutpost)
                {
                    if (_capturable.Contains(kv.Key)) continue;
                    foreach (ZDO z in kv.Value) Remove(z);
                    Capture.Forget(kv.Key);
                    _seenStanding.Remove(kv.Key);
                    _standY.Remove(kv.Key);
                }
                PruneTracked();
            }
        }

        private static void ReconcileOutpost(Territory t, bool writable, long now)
        {
            if (!_byOutpost.TryGetValue(t.Id, out List<ZDO> have))
            {
                have = new List<ZDO>();
                _byOutpost[t.Id] = have;
            }
            AddTracked(t.Id, have);
            if (!writable) return;   // frozen: see the class comment

            t.GetStandardPoint(out float cx, out float cz);

            // NOT HELD: any standard that carries its id goes. (The server takes it over and destroys it, as Guards.Remove does a guard.)
            if (!t.IsHeld)
            {
                foreach (ZDO z in have) Remove(z);
                have.Clear();
                ClearTracked(t.Id);
                _seenStanding.Remove(t.Id);
                return;
            }

            // HELD: the one nearest the capture point stays, the rest go.
            ZDO keep = null;
            float nearest = float.MaxValue;
            foreach (ZDO z in have)
            {
                float d = Flat(z.GetPosition(), cx, cz);
                if (d < nearest)
                {
                    nearest = d;
                    keep = z;
                }
            }
            foreach (ZDO z in have)
                if (keep == null || z.m_uid != keep.m_uid) Remove(z);

            // The admin moved the capture point (terr_standard): the standard is not at it. This is the server's own move, not a fall.
            bool moved = false;
            if (keep != null && nearest > MoveToleranceMetres)
            {
                Remove(keep);
                keep = null;
                moved = true;
            }

            if (keep != null)
            {
                SetTracked(t.Id, keep.m_uid);
                _seenStanding.Add(t.Id);
                _standY[t.Id] = keep.GetPosition().y;
                NoteHealth(keep, t);
                SyncKeys(keep, t, Capture.ShieldOf(t.Id));
                return;
            }

            if (moved || !_seenStanding.Contains(t.Id))
            {
                // Never seen standing this session (the server just started, an admin just set the holder): not a fall - put one up.
                Post(t);
                return;
            }

            Fell(t, now);
        }

        /// <summary>A standard this session posted or saw standing is still a candidate even when the scan - a few frames behind - has not listed it yet.</summary>
        private static void AddTracked(int outpost, List<ZDO> have)
        {
            if (!_stand.TryGetValue(outpost, out ZDOID tracked)) return;
            ZDO z = ZDOMan.instance.GetZDO(tracked);
            if (z == null || !z.IsValid() || z.GetPrefab() != StandardHash) return;
            if (have.Exists(x => x.m_uid == tracked)) return;
            have.Add(z);
        }

        private static void SetTracked(int outpost, ZDOID id)
        {
            if (_stand.TryGetValue(outpost, out ZDOID old) && old != id) _ownerOf.Remove(old);
            _stand[outpost] = id;
            _ownerOf[id] = outpost;
        }

        private static void ClearTracked(int outpost)
        {
            if (_stand.TryGetValue(outpost, out ZDOID old)) _ownerOf.Remove(old);
            _stand.Remove(outpost);
        }

        /// <summary>What the server remembers about outposts and standards that no longer exist goes with them.</summary>
        private static void PruneTracked()
        {
            List<int> gone = null;
            foreach (int id in _stand.Keys)
                if (!_capturable.Contains(id)) (gone ?? (gone = new List<int>())).Add(id);
            if (gone != null)
                foreach (int id in gone) ClearTracked(id);

            List<ZDOID> dead = null;
            foreach (ZDOID id in _health.Keys)
            {
                ZDO z = ZDOMan.instance.GetZDO(id);
                if (z == null || !z.IsValid()) (dead ?? (dead = new List<ZDOID>())).Add(id);
            }
            if (dead != null)
                foreach (ZDOID id in dead) _health.Remove(id);
        }

        // ─────────────────────────────────────────────────────────────
        // A FALL
        // ─────────────────────────────────────────────────────────────

        private static void Fell(Territory t, long now)
        {
            if (_retryAt.TryGetValue(t.Id, out float retry) && Time.time < retry) return;

            ShieldReason shield = Capture.ShieldOf(t.Id);
            if (shield != ShieldReason.None)
            {
                // The shield was up at the last check, so the standard cannot have been broken by a hit the rules allow: a modified client, or an admin's
                // hammer. It is put back where it stood, and its holders told.
                Plugin.Log.LogWarning($"Capture: the standard of outpost #{t.Id} '{t.Name}' came down while its shield was up ({shield}): put back.");
                if (Post(t) != null && (!_restoredAt.TryGetValue(t.Id, out float last) || Time.time - last >= RestoredNoticeSeconds))
                {
                    _restoredAt[t.Id] = Time.time;
                    Capture.ToSide(t.Holder, new CaptureNotice { Kind = CaptureNoticeKind.Restored, Text0 = t.DisplayName });
                }
                return;
            }

            string oldHolder = t.HolderName;
            Territory updated = t.Clone();
            updated.SetHolder(CaptureSide.None);
            updated.CapturedUtcTicks = 0L;
            updated.HolderSeenUtcTicks = 0L;
            updated.NeutralUtcTicks = now;   // a founded outpost's expiry clock starts here
            if (!TerritoryServer.ServerEdit(updated, $"the standard of outpost #{t.Id} '{t.Name}' fell: {oldHolder} no longer holds it"))
            {
                _retryAt[t.Id] = Time.time + RetrySeconds;
                return;
            }

            ClearTracked(t.Id);
            _seenStanding.Remove(t.Id);
            _supplyDue.Remove(t.Id);
            Capture.Broadcast(new CaptureNotice { Kind = CaptureNoticeKind.Fallen, Text0 = t.DisplayName, Text1 = oldHolder });
        }

        /// <summary>
        /// A held outpost's standard lost health since the last pass: its holders are told (at most once in five minutes: Capture.NoticeUnderAttack).
        /// With the key absent a standard is at full health: WearNTear.Awake reads s_health with the prefab's own m_health as its default
        /// (WearNTear.cs:291), raised by the world level the way its Awake raises m_health (WearNTear.cs:297-300).
        /// </summary>
        private static void NoteHealth(ZDO z, Territory t)
        {
            float health = z.GetFloat(ZDOVars.s_health, FullHealth());
            if (_health.TryGetValue(z.m_uid, out float last) && health < last - 0.05f) Capture.NoticeUnderAttack(t);
            _health[z.m_uid] = health;
        }

        private static float FullHealth()
        {
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(StandardHash) : null;
            WearNTear wear = prefab != null ? prefab.GetComponent<WearNTear>() : null;
            float full = wear != null ? wear.m_health : 100f;
            if (Game.m_worldLevel > 0 && Game.instance != null) full += (float)Game.m_worldLevel * Game.instance.m_worldLevelPieceHPMultiplier * full;
            return full;
        }

        // ─────────────────────────────────────────────────────────────
        // THE STANDARD'S KEYS
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// The standard says what the territory record says, and nothing else: who holds it, whether it is shielded and why, and (when the holder is a
        /// guild with a colour) the guild's tint. Compared key by key and written only where it differs - a write is a revision on a ZDO a player's
        /// game may own. Returns whether it wrote.
        /// </summary>
        private static bool SyncKeys(ZDO z, Territory t, ShieldReason shield)
        {
            CaptureSide holder = t.Holder;
            string tint = TintOf(holder);
            int wantOutpost = t.Id;
            long wantPlayer = holder.IsGuild ? 0L : holder.PlayerId;
            string wantName = t.HolderName ?? "";
            int wantGuild = holder.IsGuild ? holder.GuildId : 0;
            string wantGuildName = holder.IsGuild ? t.HolderGuildName ?? "" : "";
            int wantShield = shield != ShieldReason.None ? 1 : 0;
            int wantWhy = (int)shield;

            bool differs = z.GetInt(OutpostKey, 0) != wantOutpost
                           || z.GetLong(HolderPlayerKey, 0L) != wantPlayer
                           || z.GetString(HolderNameKey, "") != wantName
                           || z.GetInt(GuildKey, 0) != wantGuild
                           || z.GetString(GuildNameKey, "") != wantGuildName
                           || z.GetInt(ShieldKey, 0) != wantShield
                           || z.GetInt(ShieldWhyKey, 0) != wantWhy
                           || (tint != null && z.GetString(TintKey, "") != tint);
            if (!differs) return false;

            WriteOwned(z, () => WriteAll(z, wantOutpost, wantPlayer, wantName, wantGuild, wantGuildName, wantShield, wantWhy, tint));
            return true;
        }

        private static void WriteAll(ZDO z, int outpost, long player, string name, int guild, string guildName, int shield, int why, string tint)
        {
            z.Set(OutpostKey, outpost);                // int
            z.Set(HolderPlayerKey, player);            // long: the overload is picked by the type of the VALUE, so it must be a long here
            z.Set(HolderNameKey, name);
            z.Set(GuildKey, guild);
            z.Set(GuildNameKey, guildName);
            z.Set(ShieldKey, shield);
            z.Set(ShieldWhyKey, why);
            if (tint != null) z.Set(TintKey, tint);    // left as it is when the holder has no colour
        }

        /// <summary>The guild's colour as RRGGBB, or null: a lone player, a guild with no colour (or one that does not read), or no Guilds.</summary>
        private static string TintOf(CaptureSide holder)
        {
            if (!holder.IsGuild) return null;
            GuildInfo? guild = GuildsBridge.GuildById(holder.GuildId);
            return guild?.Colour;
        }

        /// <summary>The shield changed (Capture.StepOutpost, once a second): the standard it belongs to is told now, not at the next pass.</summary>
        internal static void PushShield(int outpost, ShieldReason shield, ref int pushed)
        {
            if ((int)shield == pushed) return;
            pushed = (int)shield;
            if (!_stand.TryGetValue(outpost, out ZDOID id) || ZDOMan.instance == null) return;
            ZDO z = ZDOMan.instance.GetZDO(id);
            Territory t = TerritoryStore.Get(outpost);
            if (z == null || !z.IsValid() || t == null || !t.IsHeld) return;
            SyncKeys(z, t, shield);
        }

        /// <summary>
        /// The ONLY safe way to write a ZDO a player's game may own (Rules/OwnershipHold.cs): a plain server write arrives under the owner's revision and is
        /// dropped. A ZDO this server owns, or that nobody live owns (unowned, or owned by a session that has gone - which is what every persistent object
        /// is after a restart), is written directly: nothing can race it.
        /// </summary>
        internal static void WriteOwned(ZDO z, Action write)
        {
            if (!z.IsOwner())
            {
                long owner = z.GetOwner();
                ZNetPeer live = owner != 0L && ZNet.instance != null ? ZNet.instance.GetPeer(owner) : null;
                if (live != null && live.IsReady()) OwnershipHold.Claim(z, Time.time, HandBackSeconds);
                else z.SetOwner(ZDOMan.GetSessionID());
            }
            write();
        }

        // The server takes the standard over and destroys it, and every game that has it removes it (Guards.Remove).
        private static void Remove(ZDO z)
        {
            if (z == null || !z.IsValid()) return;
            ZDOID id = z.m_uid;
            if (!z.IsOwner()) z.SetOwner(ZDOMan.GetSessionID());
            ZDOMan.instance.DestroyZDO(z);
            _health.Remove(id);
            if (_ownerOf.TryGetValue(id, out int outpost))
            {
                _ownerOf.Remove(id);
                if (_stand.TryGetValue(outpost, out ZDOID current) && current == id) _stand.Remove(outpost);
            }
        }

        // ─────────────────────────────────────────────────────────────
        // POSTING A STANDARD
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// A capture happened (Rules/Capture.cs saved it): the new holder's standard goes up, and the new holder's supply clock starts. The standard that
        /// fell may still be on the list for a frame or two; it is not put up twice.
        /// </summary>
        internal static void OnCaptured(Territory t)
        {
            if (t == null) return;
            _supplyDue[t.Id] = Time.time + SupplyInterval();
            _restoredAt.Remove(t.Id);
            if (!KitPresent) return;

            if (_stand.TryGetValue(t.Id, out ZDOID tracked))
            {
                ZDO z = ZDOMan.instance.GetZDO(tracked);
                if (z != null && z.IsValid())
                {
                    SyncKeys(z, t, Capture.RefreshShield(t));
                    return;
                }
            }
            Post(t);
        }

        /// <summary>
        /// An outpost lost its holder without its standard falling (its guild was deleted): its supply clock goes. The standard itself is taken down by
        /// the next reconcile, as for any outpost that is not held - the territory change starts that pass at once.
        /// </summary>
        internal static void OnHolderCleared(int outpost) => _supplyDue.Remove(outpost);

        /// <summary>Puts the holder's standard up at the capture point. Null when it could not be (no kit, store read-only, an error: logged).</summary>
        private static ZDO Post(Territory t)
        {
            if (ZNetScene.instance == null || ZDOMan.instance == null || !KitPresent || !TerritoryStore.Writable) return null;

            try
            {
                t.GetStandardPoint(out float x, out float z);
                float y = GroundY(t.Id, x, z, t.Y);
                var at = new Vector3(x, y, z);
                ShieldReason shield = Capture.RefreshShield(t);
                CaptureSide holder = t.Holder;
                string tint = TintOf(holder);

                ZDO zdo = Author(StandardHash, at, 0f, k => WriteAll(k, t.Id, holder.IsGuild ? 0L : holder.PlayerId, t.HolderName ?? "",
                    holder.IsGuild ? holder.GuildId : 0, holder.IsGuild ? t.HolderGuildName ?? "" : "", shield != ShieldReason.None ? 1 : 0, (int)shield, tint));

                SetTracked(t.Id, zdo.m_uid);
                _seenStanding.Add(t.Id);
                _standY[t.Id] = y;
                _health.Remove(zdo.m_uid);
                Plugin.Log.LogInfo($"Capture: posted the standard of outpost #{t.Id} '{t.Name}' for {t.HolderName} at ({x:0.#}, {y:0.#}, {z:0.#}).");
                return zdo;
            }
            catch (Exception ex)
            {
                Capture.LogEvery("post" + t.Id, $"Capture: could not post the standard of outpost #{t.Id} '{t.Name}' (tried again at the next pass): {ex}");
                return null;
            }
        }

        /// <summary>
        /// A persistent ZDO of one of our prefabs: Guards.Author's recipe (Rules/Guards.cs), copied rather than shared so that file does not change.
        /// The persistent flag is set by hand because ZNetView.Awake does not re-apply the prefab's flag to a ZDO it adopts.
        /// </summary>
        internal static ZDO Author(int prefabHash, Vector3 pos, float yaw, Action<ZDO> keys)
        {
            ZDO z = ZDOMan.instance.CreateNewZDO(pos, prefabHash);
            z.SetPrefab(prefabHash);           // CreateNewZDO does not store it
            z.SetPosition(pos);
            z.SetRotation(Quaternion.Euler(0f, yaw, 0f));
            z.Persistent = true;
            z.Distant = false;
            z.Type = ZDO.ObjectType.Default;
            keys(z);
            ZDOMan.instance.SetDirtySector(z);
            return z;
        }

        /// <summary>
        /// The ground at the capture point. The standard is a stake_wall clone and loses its support - and breaks at its next wear tick - if it is
        /// posted above the ground, so it stands at the ground exactly (no hand's height as a guard gets). Where the game has the zone loaded (a listen
        /// host) that is the real terrain; a dedicated server has no terrain colliders (ZoneSystem.GetGroundHeight returns its own input on a miss), so
        /// it is what this session last saw a standard of this outpost stand on, else the world generator's height.
        /// </summary>
        private static float GroundY(int outpost, float x, float z, float fallback)
        {
            var p = new Vector3(x, 0f, z);
            if (ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(p) && ZoneSystem.instance.GetGroundHeight(p, out float loaded)) return loaded;
            if (_standY.TryGetValue(outpost, out float known)) return known;
            return WorldGenerator.instance != null ? WorldGenerator.instance.GetHeight(x, z) : fallback;
        }

        private static float Flat(Vector3 p, float x, float z)
        {
            float dx = p.x - x, dz = p.z - z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // ─────────────────────────────────────────────────────────────
        // FOUNDING
        // ─────────────────────────────────────────────────────────────

        private static void JudgeFresh(ZDO z)
        {
            ZDOID id = z.m_uid;
            if (!_firstPassDone)
            {
                _judged.Add(id);
                return;
            }
            if (_judged.Contains(id)) return;

            // The builder is the piece's creator (Piece.SetCreator: s_creator = the builder's s_playerID, PLAYER-IDENTITY-FACTS §3): find the connected
            // player with that id. The creator is written in the frame the piece is built, so it is there at the first look; a player who is not (yet)
            // among the connected is waited for a few seconds, then it is an unknown builder.
            long creator = z.GetLong(ZDOVars.s_creator, 0L);
            Capture.Person builder = creator != 0L ? Capture.Find(creator) : null;

            // The creator key is written by the BUILDER'S game, so it is a claim: a modified client could name another connected player. A player
            // can only place a piece within a few metres of itself, so the one it names must be standing near it - else the claim is not believed.
            Vector3 at = z.GetPosition();
            if (builder != null && (!builder.HasCharacter || Flat(builder.Pos, at.x, at.z) > BuilderReachMetres)) builder = null;

            if (builder == null)
            {
                if (!_pending.TryGetValue(id, out float first))
                {
                    _pending[id] = Time.time;
                    return;
                }
                if (Time.time - first < UnknownBuilderSeconds) return;
                _pending.Remove(id);
                _judged.Add(id);
                Refuse(z, null, FoundRefusal.UnknownBuilder);
                return;
            }

            _pending.Remove(id);
            _judged.Add(id);
            if (builder.NoCost) MarkOne(z, builder);
            else FoundOne(z, builder);
        }

        /// <summary>
        /// 0.7.2: an ADMIN building at no cost is not founding a camp of their own but marking a place to fight over (the owner, 2026-12-10). The outpost
        /// is the one the panel's Capturable switch makes: held by nobody, not Founded, so it never expires and counts toward nobody's limit.
        /// PlayersMayFound and MinOutpostDistance are rules for players and do not apply. The standard comes down, as on every outpost nobody holds.
        /// </summary>
        private static void MarkOne(ZDO z, Capture.Person builder)
        {
            Vector3 at = z.GetPosition();
            FoundRefusal? why = null;
            foreach (Territory t in TerritoryIndex.All)
                if (t.IsCapturable && t.Ground.Contains(at)) why = FoundRefusal.InsideTerritory;
            if (why == null && TerritoryStore.Territories.Count >= TSConfig.MaxTerritories.Value) why = FoundRefusal.TooManyTerritories;
            if (why == null && !TerritoryStore.Writable) why = FoundRefusal.ReadOnly;
            if (why != null)
            {
                Refuse(z, builder, why.Value);
                return;
            }

            Territory made = TerritoryServer.ServerCreate(CampRecord(OutpostNames.Next(TerritoryStore.Territories), at), builder.Name, null, out string error, out bool saveFailed);
            if (made == null)
            {
                Plugin.Log.LogWarning($"Capture: could not mark an outpost for {builder.Name} at ({at.x:0.#}, {at.z:0.#}): {error}");
                Refuse(z, builder, saveFailed ? FoundRefusal.ReadOnly : FoundRefusal.InsideTerritory);
                return;
            }

            Plugin.Log.LogInfo($"Capture: {builder.Name} (admin, no cost) marked unclaimed outpost #{made.Id} '{made.Name}' at ({at.x:0.#}, {at.z:0.#}), radius {made.HalfX:0.#} m.");
            Capture.ToPerson(builder, new CaptureNotice { Kind = CaptureNoticeKind.Marked, Text0 = made.DisplayName });
            Remove(z);
        }

        /// <summary>The ground and rules of an outpost made round a standard: a circle of FoundedOutpostRadius with the capture point in the middle.</summary>
        internal static Territory CampRecord(string name, Vector3 at)
        {
            float radius = TSConfig.FoundedOutpostRadius.Value;
            return new Territory
            {
                Name = name,
                Kind = TerritoryShapeKind.Circle,
                X = at.x,
                Y = at.y,
                Z = at.z,
                HalfX = radius,
                HalfZ = radius,
                Flags = TerritoryFlags.BuildProtect | TerritoryFlags.AccessProtect | TerritoryFlags.Announce | TerritoryFlags.ShowOnMap |
                        TerritoryFlags.ShowBorder | TerritoryFlags.Sanctuary | TerritoryFlags.Capturable,
                HealthRegen = TSConfig.FoundedHealthRegen.Value,
                StaminaRegen = TSConfig.FoundedStaminaRegen.Value,
                HasStandard = true,
                StandardX = at.x,
                StandardZ = at.z,
                ParentId = Territory.AutoParent,
                FollowFlags = TerritoryFlags.None,
                Follow = TerritoryFollow.None
            };
        }

        private static void FoundOne(ZDO z, Capture.Person builder)
        {
            Vector3 at = z.GetPosition();
            CaptureSide side = builder.Side;

            FoundRefusal? why = RefusalFor(at, builder, side);
            if (why != null)
            {
                Refuse(z, builder, why.Value);
                return;
            }

            long now = DateTime.UtcNow.Ticks;
            Territory fresh = CampRecord((side.Name ?? "") + " Outpost", at);

            // PrepareNew clears whatever capture state a record carries (a Create comes from a client), so the holder and the times go on AFTER it.
            Territory made = TerritoryServer.ServerCreate(fresh, builder.Name, t =>
            {
                t.SetHolder(side);
                t.Founded = true;
                t.CapturedUtcTicks = now;       // a new outpost is locked like a captured one
                t.HolderSeenUtcTicks = now;
                t.NeutralUtcTicks = 0L;
            }, out string error, out bool saveFailed);

            if (made == null)
            {
                Plugin.Log.LogWarning($"Capture: could not found an outpost for {builder.Name} at ({at.x:0.#}, {at.z:0.#}): {error}");
                Refuse(z, builder, saveFailed ? FoundRefusal.ReadOnly : FoundRefusal.InsideTerritory);
                return;
            }

            // The standard is now THE standard of the outpost: its keys, and the session's note that it stands.
            SetTracked(made.Id, z.m_uid);
            _seenStanding.Add(made.Id);
            _standY[made.Id] = at.y;
            SyncKeys(z, made, Capture.RefreshShield(made));
            _supplyDue[made.Id] = Time.time + SupplyInterval();

            Plugin.Log.LogInfo($"Capture: {builder.Name} founded outpost #{made.Id} '{made.Name}' at ({at.x:0.#}, {at.z:0.#}), radius {made.HalfX:0.#} m, for {side.Name}.");
            Capture.Broadcast(new CaptureNotice { Kind = CaptureNoticeKind.Founded, Text0 = side.Name ?? "", Text1 = made.DisplayName });
        }

        /// <summary>
        /// Why this standard may not found an outpost, or null when it may. In the order the player is told: the setting, the side's allowance, the
        /// neighbours, the ground, the world's room, and last the store. Everything is the server's own: the standard's position is its ZDO's, the
        /// builder's side is Guilds' answer for its connection, and a founding by an admin follows the same rules (one building at no cost founds nothing: MarkOne).
        /// </summary>
        internal static FoundRefusal? RefusalFor(Vector3 at, Capture.Person builder, CaptureSide side)
        {
            if (!TSConfig.PlayersMayFound.Value) return FoundRefusal.Disabled;

            IReadOnlyList<Territory> stored = TerritoryStore.Territories;
            int mine = 0;
            foreach (Territory t in stored)
                if (t.IsCapturable && t.Founded && t.IsHeld && t.Holder == side) mine++;
            if (mine >= FoundLimits.Of(side, TSConfig.MaxFoundedPerGuild.Value, TSConfig.MaxFoundedPerPlayer.Value)) return FoundRefusal.TooMany;

            float apart = TSConfig.MinOutpostDistance.Value;
            foreach (Territory t in stored)
            {
                if (!t.IsCapturable) continue;
                t.GetStandardPoint(out float cx, out float cz);
                if (Flat(at, cx, cz) < apart) return FoundRefusal.TooClose;
            }

            // Inside any outpost, or inside ground that forbids building and would stop this builder (the effective records: what each territory means once it has taken what it follows).
            foreach (Territory t in TerritoryIndex.All)
                if (t.IsCapturable && t.Ground.Contains(at)) return FoundRefusal.InsideTerritory;
            bool bypass = builder.Admin && TSConfig.AdminsBypassProtection.Value;
            if (TerritoryIndex.Denying(at, 0f, TerritoryFlags.BuildProtect, builder.Id, bypass) != null) return FoundRefusal.InsideTerritory;

            if (stored.Count >= TSConfig.MaxTerritories.Value) return FoundRefusal.TooManyTerritories;
            if (!TerritoryStore.Writable) return FoundRefusal.ReadOnly;
            return null;
        }

        /// <summary>The standard comes down and the builder is told why (their own game refunds what it cost). No builder to tell when it is unknown.</summary>
        private static void Refuse(ZDO z, Capture.Person builder, FoundRefusal why)
        {
            Vector3 at = z.GetPosition();
            Plugin.Log.LogInfo($"Capture: a standard at ({at.x:0.#}, {at.z:0.#}) did not found an outpost ({why}); built by {(builder != null ? builder.Name : "a player who is not connected")}.");
            if (builder != null) Capture.ToPerson(builder, new CaptureNotice { Kind = CaptureNoticeKind.FoundRefused, Number = (int)why });
            Remove(z);
        }

        // ─────────────────────────────────────────────────────────────
        // EXPIRY (contract rule 10)
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// A FOUNDED outpost left neutral for FoundedNeutralExpiryMinutes is deleted, by the same path as an admin's Delete (admin-marked ones never
        /// are). Run by Capture.Tick once a second, with or without the kit: a founded outpost that outlives the kit's removal must still go. A founded
        /// outpost that is neutral with no start time (a hand-written file) starts its clock now. Never while the store cannot be saved.
        /// </summary>
        internal static void ExpireFounded(long nowTicks)
        {
            float minutes = TSConfig.FoundedNeutralExpiryMinutes.Value;
            if (!(minutes > 0f) || !TerritoryStore.Writable) return;

            List<Territory> due = null;
            foreach (Territory t in TerritoryStore.Territories)
                if (t.IsCapturable && t.Founded && !t.IsHeld) (due ?? (due = new List<Territory>())).Add(t);
            if (due == null) return;

            long limit = (long)(minutes * (double)TimeSpan.TicksPerMinute);
            foreach (Territory t in due)
            {
                if (t.NeutralUtcTicks <= 0L)
                {
                    Territory started = t.Clone();
                    started.NeutralUtcTicks = nowTicks;
                    TerritoryServer.ServerEdit(started, $"founded outpost #{t.Id} '{t.Name}' is neutral with no start time: its {minutes:0.#}-minute expiry clock starts now");
                    continue;
                }
                if (nowTicks - t.NeutralUtcTicks < limit) continue;

                int id = t.Id;
                string name = t.DisplayName;
                if (!TerritoryServer.ServerDelete(t, $"founded outpost #{id} '{name}' stayed neutral for {minutes:0.#} minutes and has expired")) continue;

                Capture.Forget(id);
                _supplyDue.Remove(id);
                Capture.Broadcast(new CaptureNotice { Kind = CaptureNoticeKind.Expired, Text0 = name });
            }
        }

        // ─────────────────────────────────────────────────────────────
        // THE SUPPLY TRICKLE (design A45)
        //
        // While an outpost is held, every SupplyIntervalMinutes (a timer per outpost, in memory, started at the capture or when the server first sees it
        // held) SupplyItems plus the list for the capture point's biome go into ONE supply cache inside its ground: the nearest the capture point that
        // has room. Done the way vanilla persists a chest - an Inventory of the prefab's own size, loaded from the ZDO's s_items, AddItem by prefab,
        // saved back - because the clients' Container reads the same bytes.
        //
        // WHY THIS CANNOT LOSE OR DUPLICATE WHAT A PLAYER PUT IN (Container.cs, 1.0.32):
        //   * a client's Container re-reads its ZDO whenever the ZDO's DataRevision moves (CheckForChanges, once a second: line 154; Load, line 479), and
        //     only while it is not in use itself (Load returns at once when m_inUse);
        //   * it writes the ZDO only when its inventory changes AND it is the owner (OnContainerChanged: line 462; Save: line 470) - so nothing writes
        //     a stale in-memory inventory back over ours unless a player is using the chest;
        //   * a player using it sets s_inUse (UpdateUseVisual, line 166), and opening it is within Player.m_maxInteractDistance (5 m, Player.cs:173).
        //   So a cache is skipped while s_inUse is set AND while any player is within SupplyClearanceMetres of it (the s_inUse write reaches the
        //   server a moment after the player opens it: the distance closes that gap). Everything else is checked in numbers before a byte is written:
        //   what the cache held, in items and in stack total, must come back out of the inventory unchanged, and what goes back must be exactly that
        //   plus what was added. Any doubt skips the round.
        // ─────────────────────────────────────────────────────────────

        private enum SupplyOutcome { Added, Skipped, Full }

        private struct Planned
        {
            internal string Name;
            internal GameObject Prefab;
            internal int Count;
            internal int MaxStack;
        }

        /// <summary>Nobody within this many metres of a cache (a chest opens from 5 m) while the server writes it.</summary>
        private const float SupplyClearanceMetres = 12f;

        /// <summary>A round that found a cache busy or someone beside it is tried again this soon, not after a whole interval.</summary>
        private const float SupplyBusyRetrySeconds = 30f;

        private static readonly Dictionary<int, float> _supplyDue = new Dictionary<int, float>();
        private static readonly List<ZDO> _cacheScan = new List<ZDO>();
        private static int _cacheIndex;
        private static bool _cacheScanning;
        private static float _supplyCheckAt;
        private static readonly HashSet<string> _warned = new HashSet<string>();

        private static float SupplyInterval() => Mathf.Max(1f, TSConfig.SupplyIntervalMinutes.Value) * 60f;

        private static void SupplyTick(ZNetScene scene)
        {
            if (!TSConfig.SupplyEnabled.Value || !TerritoryStore.Writable || !scene.HasPrefab(CacheHash))
            {
                _cacheScanning = false;
                return;
            }

            if (_cacheScanning)
            {
                if (!ZDOMan.instance.GetAllZDOsWithPrefabIterative(CachePrefab, _cacheScan, ref _cacheIndex)) return;
                _cacheScanning = false;
                try
                {
                    SupplyRound(_cacheScan);
                }
                catch (Exception ex)
                {
                    Capture.LogEvery("supply", $"Capture: the supply round failed (non-fatal, nothing was written): {ex}");
                }
                finally
                {
                    _cacheScan.Clear();
                }
                return;
            }

            float now = Time.time;
            if (now < _supplyCheckAt) return;
            _supplyCheckAt = now + 1f;

            // Is any held outpost due? (A held outpost the server meets for the first time starts its timer now.)
            bool due = false;
            foreach (Territory t in TerritoryStore.Territories)
            {
                if (!t.IsCapturable || !t.IsHeld) continue;
                if (!_supplyDue.TryGetValue(t.Id, out float at)) _supplyDue[t.Id] = now + SupplyInterval();
                else if (now >= at) due = true;
            }
            if (!due) return;

            _cacheScanning = true;
            _cacheIndex = 0;
            _cacheScan.Clear();
        }

        private static void SupplyRound(List<ZDO> caches)
        {
            float now = Time.time;
            float interval = SupplyInterval();
            Capture.EnsureFresh();

            var held = new List<Territory>();
            foreach (Territory t in TerritoryStore.Territories)
                if (t.IsCapturable && t.IsHeld) held.Add(t);

            foreach (Territory t in held)
            {
                if (!_supplyDue.TryGetValue(t.Id, out float due) || now < due) continue;

                List<Planned> plan = PlanFor(t);
                if (plan.Count == 0)
                {
                    _supplyDue[t.Id] = now + interval;   // nothing configured, or nothing this game knows
                    continue;
                }

                t.GetStandardPoint(out float cx, out float cz);
                var inside = new List<ZDO>();
                foreach (ZDO z in caches)
                    if (z != null && z.IsValid() && t.Ground.Contains(z.GetPosition())) inside.Add(z);
                if (inside.Count == 0)
                {
                    _supplyDue[t.Id] = now + interval;   // no cache here: the next round looks again
                    continue;
                }
                inside.Sort((a, b) => Flat(a.GetPosition(), cx, cz).CompareTo(Flat(b.GetPosition(), cx, cz)));

                bool added = false, busy = false;
                foreach (ZDO cache in inside)
                {
                    SupplyOutcome outcome = TrySupply(cache, t, plan);
                    if (outcome == SupplyOutcome.Added) { added = true; break; }
                    if (outcome == SupplyOutcome.Skipped) busy = true;
                }
                _supplyDue[t.Id] = now + (added || !busy ? interval : SupplyBusyRetrySeconds);
            }
        }

        /// <summary>SupplyItems, then the capture point's biome's list, each resolved to an item prefab. A name the game does not have is skipped with one warning.</summary>
        private static List<Planned> PlanFor(Territory t)
        {
            var plan = new List<Planned>();
            if (ObjectDB.instance == null) return plan;

            List<SupplyItem> items = SupplyMath.ParseItems(TSConfig.SupplyItems.Value);
            t.GetStandardPoint(out float x, out float z);
            string biome = WorldGenerator.instance != null ? WorldGenerator.instance.GetBiome(x, z).ToString() : "";
            items.AddRange(SupplyMath.ItemsFor(SupplyMath.ParseBiomeItems(TSConfig.SupplyBiomeItems.Value), biome));

            foreach (SupplyItem item in items)
            {
                GameObject prefab = ObjectDB.instance.GetItemPrefab(item.Prefab);
                ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                if (drop == null)
                {
                    if (_warned.Add("item:" + item.Prefab)) Plugin.Log.LogWarning($"Capture: supply item '{item.Prefab}' is not an item this game has (SupplyItems / SupplyBiomeItems): skipped.");
                    continue;
                }
                plan.Add(new Planned { Name = item.Prefab, Prefab = prefab, Count = item.Count, MaxStack = Mathf.Max(1, drop.m_itemData.m_shared.m_maxStackSize) });
            }
            return plan;
        }

        /// <summary>Adds the plan to one cache, or leaves it exactly as it was.</summary>
        private static SupplyOutcome TrySupply(ZDO cache, Territory outpost, List<Planned> plan)
        {
            if (cache == null || !cache.IsValid() || cache.GetPrefab() != CacheHash) return SupplyOutcome.Skipped;

            // Somebody has it open, or is beside it (an open chest's s_inUse reaches the server a moment late): not this round.
            if (cache.GetInt(ZDOVars.s_inUse, 0) != 0) return SupplyOutcome.Skipped;
            if (Capture.AnyoneNear(cache.GetPosition(), SupplyClearanceMetres)) return SupplyOutcome.Skipped;

            GameObject prefab = ZNetScene.instance.GetPrefab(CacheHash);
            Container container = prefab != null ? prefab.GetComponent<Container>() : null;
            if (container == null)
            {
                if (_warned.Add("nocontainer")) Plugin.Log.LogWarning("Capture: the supply cache prefab has no Container: its caches are not filled.");
                return SupplyOutcome.Skipped;
            }

            try
            {
                byte[] raw = cache.GetByteArray(ZDOVars.s_items);
                if (!ReadStacks(raw, out int countBefore, out long stacksBefore))
                {
                    if (_warned.Add("unreadable" + cache.m_uid)) Plugin.Log.LogWarning($"Capture: a supply cache of outpost #{outpost.Id} holds items this server cannot read back safely: left alone.");
                    return SupplyOutcome.Skipped;
                }

                // What vanilla does to a chest: an Inventory of the prefab's own size, loaded from the ZDO.
                var inventory = new Inventory(container.m_name, null, container.m_width, container.m_height);
                if (raw != null && raw.Length > 0) inventory.Load(new ZPackage(raw));

                // Nothing may have been lost by loading (an item whose prefab this game does not know is dropped by Inventory.Load, and saved without).
                int count = 0;
                long stacks = 0;
                foreach (ItemDrop.ItemData item in inventory.GetAllItems())
                {
                    count++;
                    stacks += item.m_stack;
                }
                if (count != countBefore || stacks != stacksBefore)
                {
                    if (_warned.Add("lossy" + cache.m_uid)) Plugin.Log.LogWarning($"Capture: a supply cache of outpost #{outpost.Id} would lose items if rewritten here ({countBefore} items / {stacksBefore} in stacks went in, {count} / {stacks} came out): left alone.");
                    return SupplyOutcome.Skipped;
                }

                long added = 0;
                foreach (Planned p in plan)
                {
                    int remaining = p.Count;
                    while (remaining > 0)
                    {
                        int n = Math.Min(remaining, p.MaxStack);
                        if (!inventory.CanAddItem(p.Prefab, n) || !inventory.AddItem(p.Prefab, n)) return SupplyOutcome.Full;   // nothing is dropped on the ground; nothing was written
                        remaining -= n;
                        added += n;
                    }
                }

                var pkg = new ZPackage();
                inventory.Save(pkg);
                byte[] bytes = pkg.GetArray();

                // What goes back is exactly what was there plus what was added, read out of the very bytes about to be written.
                if (!ReadStacks(bytes, out int countAfter, out long stacksAfter) || stacksAfter != stacksBefore + added || countAfter < countBefore)
                {
                    Capture.LogEvery("supplycheck", $"Capture: a supply cache of outpost #{outpost.Id} did not add up ({stacksBefore} + {added} should be {stacksBefore + added}, the new contents hold {stacksAfter}): left alone.");
                    return SupplyOutcome.Skipped;
                }

                // Re-read at the last moment: nothing may have moved this cache's contents since the bytes were read (a message handled between frames cannot interleave here, but this costs nothing).
                if (!ByteEquals(raw, cache.GetByteArray(ZDOVars.s_items))) return SupplyOutcome.Skipped;

                WriteOwned(cache, () => cache.Set(ZDOVars.s_items, bytes));

                var said = new List<string>(plan.Count);
                foreach (Planned p in plan) said.Add($"{p.Count} {p.Name}");
                Vector3 at = cache.GetPosition();
                Plugin.Log.LogInfo($"Capture: supplied the cache at ({at.x:0.#}, {at.z:0.#}) of outpost #{outpost.Id} '{outpost.Name}': {string.Join(", ", said)}.");
                return SupplyOutcome.Added;
            }
            catch (Exception ex)
            {
                Capture.LogEvery("supplyfail" + outpost.Id, $"Capture: a supply cache of outpost #{outpost.Id} could not be read or written (non-fatal, nothing was written): {ex}");
                return SupplyOutcome.Skipped;
            }
        }

        /// <summary>
        /// How many items, and how many in their stacks, a saved inventory holds - read with the game's own ItemData.Load, no prefab needed. False when the
        /// bytes are not a layout this reads in full (an old item version, trailing bytes): the cache is then left to a player's game to upgrade.
        /// </summary>
        internal static bool ReadStacks(byte[] raw, out int count, out long stacks)
        {
            count = 0;
            stacks = 0;
            if (raw == null || raw.Length == 0) return true;   // never filled: empty
            try
            {
                var pkg = new ZPackage(raw);
                int version = pkg.ReadInt();
                if (version < (int)global::Version.Item.Smaller) return false;
                int n = pkg.ReadUShort();
                for (int i = 0; i < n; i++)
                {
                    (int prefabHash, ItemDrop.ItemData data) = ItemDrop.ItemData.Load(pkg, (global::Version.Item)version);
                    if (prefabHash == 0) return false;   // an item with no prefab is dropped by Inventory.Load
                    stacks += data.m_stack;
                    count++;
                }
                return pkg.GetPos() == raw.Length;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool ByteEquals(byte[] a, byte[] b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }
    }
}
