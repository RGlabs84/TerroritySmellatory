using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace TerroritySmellatory
{
    /// <summary>
    /// THE CAPTURE RULE ON THE PLAYER'S OWN GAME (0.7.0): what each game refuses so that the fight for an outpost is fought in the open, and the one
    /// key it writes for the server. Every rule here is gated to cost nothing in a world with no outposts, and none of them decides anything the
    /// server does not also decide: the server judges who holds, what is shielded and what is founded (Rules/Capture.cs, Rules/CaptureStandards.cs);
    /// this keeps an honest game from doing what the server would only have to undo.
    /// </summary>
    internal static class CaptureRules
    {
        // The standard's keys (GuildyMcWarface 0.2.0 reads and the server writes them; nothing is linked between the two mods but these names).
        private static readonly int StandardHash = CaptureClientMath.StandardPrefab.GetStableHashCode();
        private static readonly int ShieldHash = "OP_shield".GetStableHashCode();

        /// <summary>The key on the player's own character that tells the server an admin in god or ghost mode is not to be counted (contract section 5).</summary>
        internal const string NoCountKey = "TS_noCount";
        private static readonly int NoCountHash = NoCountKey.GetStableHashCode();

        /// <summary>0.7.2: the key that tells the server an admin is building at no cost, so a standard they build marks an unclaimed outpost.</summary>
        internal const string NoCostKey = "TS_noCost";
        private static readonly int NoCostHash = NoCostKey.GetStableHashCode();

        private static int _postsRevision = -1;
        private static int _postsWords = -1;
        private static List<CaptureClientMath.Post> _posts = new List<CaptureClientMath.Post>();

        private static float _noCountTimer;

        /// <summary>
        /// The capture points of the outposts this game knows, rebuilt only when the territory list changes (an int compare per call otherwise).
        /// Empty in a world with no outposts, which is what every gate below tests first.
        /// </summary>
        internal static IReadOnlyList<CaptureClientMath.Post> Posts
        {
            get
            {
                // Rebuilt when the list changes, and when the language does: an unnamed outpost's name is "Territory 7" in the player's words.
                if (_postsRevision != TerritoryIndex.LocalRevision || _postsWords != TSLocalization.Generation)
                {
                    _postsRevision = TerritoryIndex.LocalRevision;
                    _postsWords = TSLocalization.Generation;
                    _posts = CaptureClientMath.Posts(TerritoryIndex.All, TSLocalization.L);
                }
                return _posts;
            }
        }

        // ─────────────────────────────────────────────────────────────
        // THE SHIELD
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Is this piece an outpost's standard that the server says takes no damage right now? Read from the piece's own ZDO ("OP_shield" is 1 while it
        /// is shielded, rule 4), never from CaptureView: the game that owns the piece may be a player's far from the fight, and the territory list may
        /// not have reached it yet. The prefab comparison is an int against the ZDO's own, so every other piece in the world costs two reads.
        /// </summary>
        internal static bool Shielded(WearNTear piece)
        {
            ZNetView view = piece != null ? piece.m_nview : null;
            if (view == null || !view.IsValid()) return false;
            ZDO zdo = view.GetZDO();
            return zdo != null && zdo.GetPrefab() == StandardHash && zdo.GetInt(ShieldHash, 0) == 1;
        }

        // ─────────────────────────────────────────────────────────────
        // A POSTED STANDARD ON THE REAL GROUND
        // ─────────────────────────────────────────────────────────────

        private static readonly int OutpostHash = "OP_outpost".GetStableHashCode();

        private static readonly List<WearNTear> _standards = new List<WearNTear>();
        private static bool _settling;
        private static bool _notStaticSaid;
        private static float _lastSettleError = -100f;

        /// <summary>
        /// Called from WearNTear.Awake (StandardNotePatch): remembers every standard this game makes, so the once-a-second pass below walks the
        /// handful of standards and not every piece in the world. The pass is a coroutine on the plugin that STARTS here, with the first standard, and
        /// ends when none is left: a world with no standards never starts one. Dead ones are dropped as new ones arrive and on every pass.
        /// </summary>
        internal static void NoteStandard(WearNTear piece)
        {
            ZNetView view = piece != null ? piece.m_nview : null;
            if (view == null || !view.IsValid()) return;
            ZDO zdo = view.GetZDO();
            if (zdo == null || zdo.GetPrefab() != StandardHash) return;

            _standards.RemoveAll(w => w == null);
            if (!_standards.Contains(piece)) _standards.Add(piece);

            if (_settling || Plugin.Instance == null) return;
            _settling = true;
            Plugin.Instance.StartCoroutine(SettleLoop());
        }

        private static IEnumerator SettleLoop()
        {
            var second = new WaitForSeconds(1f);
            while (true)
            {
                yield return second;
                bool left;
                try
                {
                    left = SettlePass();
                }
                catch (Exception ex)
                {
                    // A rule, not a picture, but one that can wait a second: logged once per 30 s, and the pass tries again.
                    if (Time.realtimeSinceStartup - _lastSettleError > 30f)
                    {
                        _lastSettleError = Time.realtimeSinceStartup;
                        Plugin.Log.LogError($"[capture] settling a posted standard failed (non-fatal, repeats suppressed for 30 s): {ex}");
                    }
                    left = true;
                }
                if (!left)
                {
                    _settling = false;
                    yield break;
                }
            }
        }

        /// <summary>One pass over the standards this game has. True while any is left (the loop then goes on).</summary>
        private static bool SettlePass()
        {
            for (int i = _standards.Count - 1; i >= 0; i--)
            {
                WearNTear piece = _standards[i];
                if (piece == null || piece.m_nview == null || !piece.m_nview.IsValid())
                {
                    _standards.RemoveAt(i);                     // destroyed, or its ZDO reset: the zone unloaded or the world was left
                    continue;
                }
                Settle(piece);
            }
            return _standards.Count > 0;
        }

        /// <summary>
        /// Puts ONE outpost's standard on the real ground, or follows the owner's settling. Only the HEIGHT ever changes: the server compares the
        /// standard's flat position with the outpost's capture point and posts a new one when it is more than 1.5 m off.
        /// </summary>
        /// <remarks>
        /// WHY. The server posts a standard at the height of the world's ORIGINAL terrain: a dedicated server has no terrain colliders to ask. Where
        /// players have raised the ground that puts it underneath (nobody can see or hit it); where they have dug, it floats, and a floating
        /// standard has no support: its first wear tick takes 100% of its health through ApplyDamage (WearNTear.cs:568-574, 685-691) and the outpost
        /// goes neutral with nobody having touched it - as soon as the lock's shield stops refusing that (ShieldApplyPatch).
        ///
        /// THE OWNER moves it: this game owns the ZDO, so it may write it, and its zone is loaded, so the terrain colliders are there (the
        /// two-argument GetGroundHeight says whether they hit). Both the object AND its ZDO move: the ZDO alone does not move a live object, the object
        /// alone is forgotten on the next load (libs-Tools MASTER_IMPLEMENTATIONS, READ FIRST). A static piece is safe to move this way: the
        /// kit's standard is the stake wall's root (Piece, ZNetView of type Solid, WearNTear: tools/probe/gmw-probe.txt) with no Rigidbody and no
        /// ZSyncTransform, which would have put it back; this checks again, so a later kit that gave it one is left alone and said so.
        ///
        /// EVERYONE ELSE'S game made the object at the old height and only ever reads a static piece's position when it makes it, so a game that does
        /// not own the ZDO follows the ZDO's height by hand.
        ///
        /// THE GROUND ONLY: the terrain layer's ray (ZoneSystem.cs:676 and 2749-2759), so never a floor or any piece on top of it, and nothing in
        /// the circle can be built to put one there anyway (rule 8). Ground under the water is left where the server put it.
        /// </remarks>
        private static void Settle(WearNTear piece)
        {
            ZNetView view = piece.m_nview;
            ZDO zdo = view.GetZDO();
            if (zdo == null || zdo.GetInt(OutpostHash, 0) == 0) return;      // only an outpost's own standard

            Transform t = piece.transform;
            if (!IsStatic(piece))
            {
                if (!_notStaticSaid)
                {
                    _notStaticSaid = true;
                    Plugin.Log.LogWarning("[capture] the standard carries a physics body or a ZSyncTransform, so it is not a static piece and this game will not move it onto the ground.");
                }
                return;
            }

            Vector3 at = t.position;
            Vector3 zp = zdo.GetPosition();

            if (view.IsOwner())
            {
                ZoneSystem zones = ZoneSystem.instance;
                if (zones == null) return;
                bool hit = zones.GetGroundHeight(at, out float ground);        // false: this zone has no terrain collider here (yet)
                if (!CaptureClientMath.NeedsSettle(at.y, ground, hit, zones.m_waterLevel)) return;

                t.position = CaptureClientMath.SettleTarget(at, ground);
                zdo.SetPosition(CaptureClientMath.SettleTarget(zp, ground));
                MovedStatic(piece);
                Plugin.Debug($"[capture] a standard posted at height {at.y:0.##} stands on the ground at {ground:0.##}: settled");
                return;
            }

            if (!CaptureClientMath.NeedsSnap(at.y, zp.y)) return;
            t.position = CaptureClientMath.SettleTarget(at, zp.y);
            MovedStatic(piece);
            Plugin.Debug($"[capture] a standard stood at height {at.y:0.##} here and {zp.y:0.##} at its owner's: followed the owner");
        }

        /// <summary>Nothing on the piece moves it by itself: no ZSyncTransform, no Rigidbody that is not kinematic. Only such a piece keeps a position written by hand.</summary>
        private static bool IsStatic(WearNTear piece)
        {
            if (piece.GetComponentInChildren<ZSyncTransform>(true) != null) return false;
            foreach (Rigidbody body in piece.GetComponentsInChildren<Rigidbody>(true))
                if (!body.isKinematic) return false;
            return true;
        }

        /// <summary>
        /// A static WearNTear that has been moved must forget what it worked out at the old place (decompile 1.0.32, WearNTear.cs):
        ///   * m_colliders and m_bounds are built ONCE, in WORLD space, by SetupColliders when UpdateSupport first needs them (lines 485-513, 859-862):
        ///     left alone the support test would go on overlapping the box at the old height and the standard would be judged unsupported (or supported)
        ///     where it no longer is. Nulling m_colliders makes the next UpdateSupport build them again.
        ///   * the support it cached (m_supportColliders, positions, values: ClearCachedSupport, lines 810-816) is cleared with them.
        ///   * m_biome (line 703-731) guards the one measure of the piece's height above the ground (m_groundDist, used only by Ashlands lava): None
        ///     makes UpdateBiome measure again.
        /// Nothing else is needed: m_connectedHeightMap (line 340) follows the piece's x and z, which do not change; m_support is recomputed by the next
        /// UpdateWear (the owner's, once a second a piece, not in its first 30 s: ShouldUpdate, lines 516-523); its old COM is read from the transform.
        /// The moved collider is told to the physics world now rather than at its next step, so a hit on the standard lands where it stands.
        /// </summary>
        private static void MovedStatic(WearNTear piece)
        {
            piece.ClearCachedSupport();
            piece.m_colliders = null;
            piece.m_biome = Heightmap.Biome.None;
            Physics.SyncTransforms();
        }

        // ─────────────────────────────────────────────────────────────
        // THE KEY FOR GOD AND GHOST
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Keeps "TS_noCount" on the player's own character true exactly while this player is an admin (the SERVER's word, TerritoryClient) in god or
        /// ghost mode, and false otherwise: the server does not count such a player as present in a circle, so an admin can look round an outpost
        /// without taking, defending or blocking it. Written only when it changes (a ZDO write is a message to every peer), from the one game that owns
        /// the character. A fresh character (a respawn) has no key, which reads as false, so there is nothing to clear.
        /// </summary>
        internal static void TickNoCount(float dt)
        {
            _noCountTimer += dt;
            if (_noCountTimer < 0.25f) return;
            _noCountTimer = 0f;

            Player player = Player.m_localPlayer;
            if (player == null) return;
            ZNetView view = player.m_nview;
            if (view == null || !view.IsValid() || !view.IsOwner()) return;

            ZDO zdo = view.GetZDO();
            Keep(zdo, NoCountHash, NoCountKey, CaptureClientMath.NoCountWanted(TerritoryClient.IsAdmin, player.InGodMode(), player.InGhostMode()));
            Keep(zdo, NoCostHash, NoCostKey, MarksOutposts(player));
        }

        private static void Keep(ZDO zdo, int hash, string name, bool want)
        {
            if (zdo.GetBool(hash, false) == want) return;
            zdo.Set(hash, want);
            Plugin.Debug($"[capture] {name} is now {want}");
        }

        /// <summary>
        /// 0.7.2: is this player an admin building at no cost, so that a standard marks an unclaimed outpost? No cost is the game's own (devcommands,
        /// nocost: Player.NoCostCheat) or Infinity Hammer's "No cost" setting, which is separate and does not switch the game's on. The server's own free-build
        /// world (a world modifier) is not it: that is every player's, and says nothing about what an admin wants.
        /// </summary>
        internal static bool MarksOutposts(Player player) =>
            player != null && CaptureClientMath.NoCostWanted(TerritoryClient.IsAdmin, player.NoCostCheat(), InfinityHammerBridge.NoCost);

        // ─────────────────────────────────────────────────────────────
        // THE CIRCLE'S REFUSAL, SAID ONCE
        // ─────────────────────────────────────────────────────────────

        private static int _refusedFrame = -1;
        private static string _refusedText = "";
        private static string _lastShown = "";
        private static float _lastShownAt = -100f;

        /// <summary>A build question just answered "no" because of an outpost's circle: say why (once every 2 s for the same words).</summary>
        internal static void Refused(string outpostName)
        {
            string text;
            try
            {
                text = TSLocalization.L("ts_capture_no_build", string.IsNullOrEmpty(outpostName) ? TSLocalization.L("ts_capture_an_outpost") : outpostName);
            }
            catch (Exception ex)
            {
                Presence.CosmeticFailed(ex);
                return;
            }

            _refusedFrame = Time.frameCount;
            _refusedText = text;
            if (text == _lastShown && Time.time - _lastShownAt < 2f) return;
            _lastShown = text;
            _lastShownAt = Time.time;
            MessageHud.instance?.ShowMessage(MessageHud.MessageType.Center, text);
        }

        /// <summary>Vanilla follows a refused placement or removal with its own "private zone" line in the same slot; in the frame the circle refused it, ours replaces that line.</summary>
        internal static string Replace(MessageHud.MessageType type, string text)
        {
            if (_refusedFrame != Time.frameCount || type != MessageHud.MessageType.Center || text != "$msg_privatezone") return text;
            return _refusedText;
        }

        // ─────────────────────────────────────────────────────────────
        // THE FOUNDING LEDGER
        // ─────────────────────────────────────────────────────────────

        internal static readonly CaptureClientMath.FoundLedger Ledger = new CaptureClientMath.FoundLedger();

        private static bool IsStandard(Piece piece) => piece != null && piece.gameObject != null && piece.gameObject.name == CaptureClientMath.StandardPrefab;

        /// <summary>
        /// Called when this game has just SPENT materials (Player.ConsumeResources): noted when what it spent is the standard's own cost, so the ledger
        /// holds exactly the standards this player paid for. That is the point the hammer's place button spends them (Player.cs:1396-1399, after
        /// TryPlacePiece has said yes), so a free-build world (which never calls it), Infinity Hammer's free placement and a refused pre-check all
        /// leave nothing behind. The no-cost cheat is the one case it is called without a real price (it takes what the player holds, if anything),
        /// so that is not noted: a refund there would hand over materials that were never spent.
        /// </summary>
        internal static void NotePaid(Player player, Piece.Requirement[] spent)
        {
            if (spent == null || player == null || player != Player.m_localPlayer || player.PlacementCostDisabled) return;
            if (!ReferenceEquals(spent, StandardCost())) return;
            Ledger.Note(Time.realtimeSinceStartup);
        }

        /// <summary>The standard's build cost as this game holds it: the very array the hammer hands to ConsumeResources (the kit keeps it at the server's cost).</summary>
        internal static Piece.Requirement[] StandardCost()
        {
            GameObject prefab = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(CaptureClientMath.StandardPrefab) : null;
            Piece piece = prefab != null ? prefab.GetComponent<Piece>() : null;
            return piece != null ? piece.m_resources : null;
        }

        /// <summary>
        /// The founding pre-check: would the server certainly refuse a standard on the spot the player is about to place it? Said BEFORE the
        /// materials are spent. False when the placement should not go ahead (the reason has been shown). See <see cref="CaptureClientMath.Founding"/>
        /// for how small a part of the server's own judgement this is, and why.
        /// </summary>
        internal static bool MayPlaceStandard(Player player, Piece piece)
        {
            if (!IsStandard(piece) || player == null || player != Player.m_localPlayer) return true;
            if (!TerritoryClient.HasSnapshot || player.m_placementGhost == null) return true;

            Vector3 at = player.m_placementGhost.transform.position;
            FoundRefusal? why = CaptureClientMath.Founding(TSConfig.PlayersMayFound.Value, TerritoryClient.Bypass, at.x, at.z, TerritoryIndex.All, TSConfig.MinOutpostDistance.Value, MarksOutposts(player));
            if (why == null) return true;

            try
            {
                string metres = TSConfig.MinOutpostDistance.Value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                MessageHud.instance?.ShowMessage(MessageHud.MessageType.Center, TSLocalization.L(CaptureClientMath.RefusalKey((int)why.Value), metres));
            }
            catch (Exception ex)
            {
                Presence.CosmeticFailed(ex);
            }
            return false;
        }
    }

    // ─────────────────────────────────────────────────────────────
    // 1. NO BUILDING OR REMOVING INSIDE THE CAPTURE CIRCLE (contract rule 8)
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// A SECOND postfix on vanilla's ward question, in its own class: the first (Rules/AccessRules.cs) is about territories' members, this one about
    /// outposts' circles, and nobody inside a circle is a member of it, holders included. Like the first it only ever turns a yes into a no.
    /// </summary>
    /// <remarks>
    /// WHERE IT RUNS. PrivateArea.CheckAccess is asked from Player.UpdatePlacementGhost (placing, with the ghost's radius for a ward: Player.cs:4085-4091),
    /// Player.RemovePiece (the hammer's remove, Player.cs:2981: the standard cannot be hammered down by anyone but a bypassing admin), Player.Repair
    /// (Player.cs:3732: a hammer repair heals a piece to full at once, which would make a standard that is being broken unbreakable) and
    /// Attack.SpawnOnHitTerrain (digging). BuildScope (Rules/AccessRules.cs) marks those four; a question asked outside it is about USING something
    /// (a door, a chest, a fire), which the circle leaves alone. An admin who walks through protections (TerritoryClient.Bypass) is let through.
    /// </remarks>
    [HarmonyPatch(typeof(PrivateArea), nameof(PrivateArea.CheckAccess))]
    internal static class CaptureCircleAccessPatch
    {
        private static void Postfix(Vector3 point, float radius, bool flash, bool wardCheck, ref bool __result)
        {
            if (!__result) return;                                   // vanilla or another rule already said no
            IReadOnlyList<CaptureClientMath.Post> posts = CaptureRules.Posts;
            if (posts.Count == 0) return;                            // a world with no outposts: nothing more to ask
            if (!BuildScope.Active && !wardCheck) return;            // using, not building
            if (TerritoryClient.Bypass) return;

            int hit = CaptureClientMath.InCircle(posts, point.x, point.z, radius, TSConfig.CaptureRadius.Value);
            if (hit < 0) return;

            __result = false;
            if (flash) CaptureRules.Refused(posts[hit].Name);
        }
    }

    /// <summary>
    /// Vanilla's own refusal text ("private zone") follows a refused placement or removal one call later, in the same centre slot, and would
    /// replace ours. In the frame an outpost's circle said no, it says ours instead.
    /// </summary>
    [HarmonyPatch(typeof(MessageHud), nameof(MessageHud.ShowMessage))]
    internal static class CaptureCircleMessagePatch
    {
        private static void Prefix(MessageHud.MessageType type, ref string text)
        {
            text = CaptureRules.Replace(type, text);
        }
    }

    // ─────────────────────────────────────────────────────────────
    // 2. THE SHIELD: BOTH WAYS A STANDARD LOSES HEALTH
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// A hit on a shielded standard is refused on the machine that owns the piece, before its number or its effect show (as StructureDamagePatch
    /// does for a protected building). Hits are the first of the two ways a WearNTear loses health.
    /// </summary>
    [HarmonyPatch(typeof(WearNTear), "RPC_Damage")]
    internal static class ShieldHitPatch
    {
        private static bool Prefix(WearNTear __instance) => !CaptureRules.Shielded(__instance);
    }

    /// <summary>
    /// The backstop, the second way. WearNTear.UpdateWear calls ApplyDamage DIRECTLY for lost support, lava and snow (WearNTear.cs:685-691) and never
    /// passes RPC_Damage, and RPC_Damage itself ends in ApplyDamage (WearNTear.cs:1222): refusing here covers everything that wears a standard down.
    /// A refused call reports "no damage taken", which no caller reads.
    /// </summary>
    [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.ApplyDamage))]
    internal static class ShieldApplyPatch
    {
        private static bool Prefix(WearNTear __instance, ref bool __result)
        {
            if (!CaptureRules.Shielded(__instance)) return true;
            __result = false;
            return false;
        }
    }

    // ─────────────────────────────────────────────────────────────
    // 2b. A POSTED STANDARD ON THE REAL GROUND
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Notes every standard this game makes (WearNTear.Awake: the piece's ZNetView has its ZDO by then, as WearNTear's own Awake relies on) so the
    /// settling pass has them to look at. Costs an int compare per piece made, and nothing in a world with no standards.
    /// </summary>
    [HarmonyPatch(typeof(WearNTear), "Awake")]
    internal static class StandardNotePatch
    {
        private static void Postfix(WearNTear __instance)
        {
            try
            {
                CaptureRules.NoteStandard(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[capture] could not note a standard (it will not be settled onto the ground): {ex}");
            }
        }
    }

    // ─────────────────────────────────────────────────────────────
    // 3. FOUNDING, ASKED FIRST
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// The seam is Player.TryPlacePiece: the hammer's place button calls it and spends the materials only if it returns true (Player.cs:1390-1398),
    /// so a refusal here costs the player nothing and needs no refund. Only the kit's standard is ever looked at; everything else is vanilla's.
    /// </summary>
    [HarmonyPatch(typeof(Player), nameof(Player.TryPlacePiece))]
    internal static class FoundingAskFirstPatch
    {
        private static bool Prefix(Player __instance, Piece piece, ref bool __result)
        {
            if (CaptureRules.MayPlaceStandard(__instance, piece)) return true;
            __result = false;
            return false;
        }
    }

    /// <summary>
    /// The ledger of standards this player PAID for. Player.ConsumeResources is where the hammer spends the materials of a piece it has just placed
    /// (Player.cs:1396-1399); when what is spent is the standard's own cost, one standard is noted. The server's refusal of one is then refunded once
    /// and only for it (Rules/CaptureClient.cs). Crafting and upgrading pass other arrays and are never noted.
    /// </summary>
    [HarmonyPatch(typeof(Player), nameof(Player.ConsumeResources))]
    internal static class FoundingLedgerPatch
    {
        // __runOriginal: Infinity Hammer's "No cost" skips the original with a prefix, and a postfix still runs. Nothing was paid then, and a note
        // would turn a refusal into free materials (0.7.2).
        private static void Postfix(Player __instance, Piece.Requirement[] requirements, bool __runOriginal)
        {
            if (!__runOriginal) return;
            try
            {
                CaptureRules.NotePaid(__instance, requirements);
            }
            catch (Exception ex)
            {
                Plugin.Log.LogError($"[capture] could not note a standard that was paid for (a refusal of it would not be refunded): {ex}");
            }
        }
    }
}
