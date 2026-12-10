using System;
using System.Globalization;
using UnityEngine;

namespace TerroritySmellatory
{
    /// <summary>
    /// THE PLAYER'S END OF THE CAPTURE RULE: takes what the server says about outposts down this game's own connection (Protocol.RpcCapture), keeps
    /// it where the rules read it (Core/CaptureView.cs), and words the notices in this player's language. The server decides everything; this game
    /// is told who it is, what outpost it stands in and what happened, and never works out any of that itself.
    /// </summary>
    /// <remarks>
    /// TWO KINDS OF WORK, KEPT APART. What a player SEES (the words of a notice) is cosmetic and has its own try/catch, logged once per 30 s, so a
    /// sentence that fails to build never costs the player the rules (Presence's pattern). What a player is OWED (the materials back for a refused
    /// standard) and what the rules read (CaptureView) are not cosmetic: they run first, and a failure there is an error in the log every time.
    /// </remarks>
    internal static class CaptureClient
    {
        // Registered by Net/ConnectionPatches.cs on a client's server connection, so this runs only for what the server sent THIS player.

        /// <summary>The server's capture message, from this game's connection to it (Protocol.RpcCapture).</summary>
        internal static void OnCapture(ZRpc rpc, ZPackage pkg)
        {
            // A server never takes a capture message from anybody; registered only on a client's connection, the check costs nothing and closes the
            // listen-host case (the host's own player is told through DeliverLocal).
            if (ZNet.instance == null || ZNet.instance.IsServer()) return;
            Handle(pkg);
        }

        /// <summary>
        /// The same message for the player who IS the server (a listen host, or single player): there is no connection to send it down. Read over a
        /// fresh package: a ZPackage reads and writes through one stream position, so the one the server has just written sits at its end, and reading
        /// it in place would find nothing (the trap TerritoryServer.OnLocalRequest documents, the other way round).
        /// </summary>
        internal static void DeliverLocal(ZPackage pkg)
        {
            if (pkg == null) return;
            Handle(new ZPackage(pkg.GetArray()));
        }

        /// <summary>A session ended: nothing of the last world stays (called wherever Presence.ResetSession is).</summary>
        internal static void ResetSession()
        {
            CaptureView.Reset();
            CaptureRules.Ledger.Clear();
        }

        private static float _timer;

        /// <summary>
        /// This game's per-frame capture work: the god and ghost key, and a defence in depth for the session reset (a stale view that kept enforcing in
        /// the main menu's next world would be far worse than a redundant clear). Called from CaptureHud.Tick, which Plugin.Update runs.
        /// </summary>
        internal static void Tick(float dt)
        {
            if (ZNet.instance == null)
            {
                _timer += dt;
                if (_timer >= 1f && (CaptureView.LocalPlayerId != 0L || CaptureView.Status != null || CaptureRules.Ledger.Count > 0))
                {
                    _timer = 0f;
                    ResetSession();
                }
                return;
            }
            _timer = 0f;
            CaptureRules.TickNoCount(dt);
        }

        private static void Handle(ZPackage pkg)
        {
            // Never throws, whatever arrived: 0 is "unreadable or from a later build", which is simply ignored.
            int kind = Protocol.ReadCapture(pkg, out CaptureSide side, out long playerId, out CaptureStatus status, out CaptureNotice notice);
            if (kind == Protocol.CaptureKindState) ApplyState(playerId, side, status);
            else if (kind == Protocol.CaptureKindNotice) ApplyNotice(notice);
        }

        private static void ApplyState(long playerId, CaptureSide side, CaptureStatus status)
        {
            // Who the SERVER says this player is, always (a guild is resolved on its side of the wire, never guessed here)...
            CaptureView.LocalPlayerId = playerId;
            CaptureView.LocalSide = side;

            // ...and the outpost they stand in: an Idle one is nothing to show, and clears what was there.
            if (status == null || status.Phase == CapturePhase.Idle)
            {
                CaptureView.Status = null;
                return;
            }
            CaptureView.Status = status;
            CaptureView.StatusAt = Time.time;
        }

        private static void ApplyNotice(CaptureNotice notice)
        {
            if (notice == null) return;

            bool refunded = false, onGround = false;
            if (TakesStandardDown(notice.Kind))
            {
                try
                {
                    refunded = Refund(out onGround);
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogError($"[capture] the server took a standard down and the refund failed: {ex}");
                }
            }

            try
            {
                Show(notice, refunded, onGround);
            }
            catch (Exception ex)
            {
                Presence.CosmeticFailed(ex);
            }
        }

        /// <summary>The two notices after which the builder's own standard is gone: refused, or (0.7.2) it marked an unclaimed outpost, which has none.</summary>
        private static bool TakesStandardDown(CaptureNoticeKind kind) => kind == CaptureNoticeKind.FoundRefused || kind == CaptureNoticeKind.Marked;

        // ─────────────────────────────────────────────────────────────
        // THE WORDS
        // ─────────────────────────────────────────────────────────────

        private static void Show(CaptureNotice notice, bool refunded, bool onGround)
        {
            MessageHud hud = MessageHud.instance;
            if (hud == null) return;

            string metres = TSConfig.MinOutpostDistance.Value.ToString("0.#", CultureInfo.InvariantCulture);
            CaptureClientMath.NoticeWords words = CaptureClientMath.Wording(notice, TSLocalization.L("ts_capture_someone"), TSLocalization.L("ts_capture_an_outpost"), metres);
            if (words.Key == null) return;

            string text = TSLocalization.L(words.Key, words.Words);
            if (TakesStandardDown(notice.Kind) && refunded)
                text += "\n" + TSLocalization.L(onGround ? "ts_capture_refund_ground" : "ts_capture_refund");

            hud.ShowMessage(words.Centre ? MessageHud.MessageType.Center : MessageHud.MessageType.TopLeft, text);
        }

        // ─────────────────────────────────────────────────────────────
        // THE REFUND
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// The server refused a standard this player built: put what it cost back, ONCE for this notice. Read from the standard's own prefab in the
        /// game (Piece.m_resources, which the kit keeps at the server's cost), amount for amount as Player.ConsumeResources took it
        /// (Player.cs:2894-2907, Requirement.GetAmount(0)). What the pack has no room for lies at the player's feet, made the way vanilla makes the
        /// materials of a removed piece (Piece.DropResources, Piece.cs:389-399: instantiate the item prefab, SetStack, ItemDrop.OnCreateNew).
        /// </summary>
        /// <returns>True when materials were returned; false when nothing was owed (this game did not pay for a standard, or there is no player).</returns>
        private static bool Refund(out bool onGround)
        {
            onGround = false;
            Player player = Player.m_localPlayer;
            if (player == null || ZNetScene.instance == null || ObjectDB.instance == null)
            {
                Plugin.Log.LogWarning("[capture] the server took a standard down but there is no player in the world to give the materials back to.");
                return false;
            }

            GameObject prefab = ZNetScene.instance.GetPrefab(CaptureClientMath.StandardPrefab);
            Piece piece = prefab != null ? prefab.GetComponent<Piece>() : null;
            if (piece == null || piece.m_resources == null)
            {
                Plugin.Log.LogWarning("[capture] the server took a standard down but this game has no such piece to read the cost from.");
                return false;
            }

            // One refund per standard THIS game paid for, within a couple of minutes of placing it: a second notice for the same standard, one for a
            // standard placed free (Infinity Hammer, a free-build world) or one nobody here placed gives nothing.
            if (!CaptureRules.Ledger.TryTake(Time.realtimeSinceStartup, CaptureClientMath.RefundWindowSeconds))
            {
                Plugin.Debug("[capture] a standard was taken down but this game paid for none lately: nothing to give back");
                return false;
            }

            Inventory pack = player.GetInventory();
            Vector3 feet = player.transform.position + player.transform.forward * 0.5f + Vector3.up * 0.5f;
            int given = 0;

            foreach (Piece.Requirement need in piece.m_resources)
            {
                if (need == null || need.m_resItem == null) continue;
                int amount = need.GetAmount(0);
                if (amount <= 0) continue;

                GameObject itemPrefab = ObjectDB.instance.GetItemPrefab(need.m_resItem.gameObject.name);
                ItemDrop item = itemPrefab != null ? itemPrefab.GetComponent<ItemDrop>() : null;
                if (item == null)
                {
                    Plugin.Log.LogWarning($"[capture] the standard's cost names '{need.m_resItem.gameObject.name}', which this game has no item for: it could not be refunded.");
                    continue;
                }

                int stack = Math.Max(1, item.m_itemData.m_shared.m_maxStackSize);
                int space = pack.FindFreeStackSpace(item.m_itemData.m_shared.m_name, Game.m_worldLevel) + pack.GetEmptySlots() * stack;
                CaptureClientMath.RefundSplit(amount, space, out int toPack, out int toGround);

                // The pack first, a stack at a time as Inventory.AddItem takes it; a stack it turns out to have no room for goes down with the rest.
                for (int left = toPack; left > 0;)
                {
                    int n = Math.Min(left, stack);
                    if (!pack.CanAddItem(itemPrefab, n) || !pack.AddItem(itemPrefab, n))
                    {
                        toGround += left;
                        break;
                    }
                    left -= n;
                    given += n;
                }

                for (int left = toGround; left > 0;)
                {
                    int n = Math.Min(left, stack);
                    ItemDrop dropped = UnityEngine.Object.Instantiate(itemPrefab, feet, Quaternion.identity).GetComponent<ItemDrop>();
                    dropped.SetStack(n);
                    ItemDrop.OnCreateNew(dropped);
                    left -= n;
                    given += n;
                    onGround = true;
                }
            }

            Plugin.Log.LogInfo($"[capture] a standard was taken down: {given} item(s) of its cost given back{(onGround ? " (some at the player's feet: the pack was full)" : "")}.");
            return given > 0;
        }
    }
}
