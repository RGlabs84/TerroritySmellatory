using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Bootstrap;
using HarmonyLib;
using SharedUI;
using UnityEngine;

namespace TerroritySmellatory
{
    /// <summary>
    /// The territory panel: where you are and what it means for everyone; for admins, the rules of the next
    /// territory the hammer will mark, and editing of the ones already marked.
    /// </summary>
    /// <remarks>
    /// Drawn in the VikingOS window chrome (libs-Tools/SharedUI/GiltFrameTheme.cs, compiled in), the same
    /// frame as Njord's Harbourmaster and every other Wubarrk panel.
    ///
    /// MENUS SCHEMA V2 (0.7.0; libs-Tools/IMPLEMENTATIONS/MENUS-SCHEMA-V2.md, 13 rules). The panel is a real window (UI/TSWindow.cs: Njord's NjordWindow,
    /// which carries rules 1 to 7 and 10b: the gilt frame inside a GUI.Window, dragged by any empty part, its spot in the two Panel X / Y entries
    /// written once, kept on the screen, never taller than the screen with the body in ONE scroll view, a Close button and a footer, floating
    /// tooltips). Rule 8, option (a): while it is open the cursor is free and the player cannot move, look, swing or zoom (InputGate at the
    /// bottom; the panel is no shop, so it no longer answers StoreGui.IsVisible, which 0.6.x did). Rule 8b: Esc closes the panel and only the panel
    /// (Menu.Show is refused while it is open and on the frame Esc closed it). Rule 9: it closes under a vanilla menu, read live (TSWindow.VanillaMenuOpen).
    /// Rule 10: it is the mod's only window (the capture bar is a readout). Rule 11: _pending runs in OnGUI after GUI.Window, on any event. Rule 12: it
    /// closes when the player is gone, dead or in a cutscene (Tick). Rule 13: every string is a row of UI/PanelText.cs and every button and label
    /// column is as wide as its words need. While a text field has focus the shared UIFocus token is raised too, so typing a name does not also open the
    /// inventory or the map.
    ///
    /// LAYOUT DISCIPLINE: IMGUI lays out and then handles input in separate passes, and a control that
    /// appears or disappears between them throws. So anything that changes WHICH controls are drawn - tab,
    /// edit target, member list - runs from _pending after the window's layout (run in OnGUI after GUI.Window, on any event: rule 11), and a flag that only changes
    /// a label or a colour is applied at once; every section is always drawn, greyed out when it does not
    /// apply, never hidden. A list that is measured rather than stored (the Combine list's distances) is
    /// measured again only at a Layout event, so the event that follows it draws exactly the rows it counted;
    /// and nothing may appear or vanish on a TIMER, because the clock moves between the two passes - a
    /// click-twice button changes its face when armed, never whether it is there.
    ///
    /// GROUND (0.2.0): a territory can be several parts (Core/TerritoryGround.cs). The Place tab lists the
    /// edited territory's parts - read from the server's current record, not the private copy - and arms the
    /// hammer to move one of them or to add ground: ReshapeId + ReshapePart, or AddPartTo, never both. A move
    /// is used up by the placement that sends it. Adding ground stays armed until Cancel, another arming or
    /// leaving the world, because a shape is built from placement after placement and Infinity Hammer keeps
    /// the tool in hand. Neither lapses on its own into marking a new territory with the draft's rules: an
    /// arming whose territory or part has gone is refused, placement after placement, until it is cancelled
    /// or picked again. A part is named by its number, which removing or splitting off an earlier part
    /// changes, so every part request carries the revision it was counted in and the server refuses it when
    /// that is out of date (Protocol.Request.BaseRevision). Combining is asked of the server outright ("Join
    /// into this"), or picked with the hammer's Territory combine tool (Integration/Commands.cs).
    ///
    /// EDITING works on a private copy, so nothing reaches players until Save. The server can change the same
    /// territory meanwhile - a part added, another territory joined in (bringing its owner and members), a
    /// second admin's save - so when its revision moves on, the copy is carried onto the new record
    /// (PanelMath.Rebase): what was changed here is kept, the rest is the server's. Without that, the first
    /// Save after "Join into this" would quietly drop every member the join brought in.
    ///
    /// SUB-TERRITORIES (0.4.0): a territory may sit inside another and follow it (Core/Inheritance.cs). The records the
    /// panel holds are EFFECTIVE - what is followed is already filled in, the marks kept - so a followed row shows the
    /// parent's value, and the copy being edited is brought up to date with the parent whenever the list changes (Resync).
    /// Every setting row ends in the marks column, "follows" or "own", drawn by one helper (MarkCell) so it lands on the
    /// same x in every row; it exists only when the territory has a parent, and a top-level territory's panel has none. A
    /// draft's parent is Territory.AutoParent until the admin picks one - the server settles it from where the ground is
    /// marked - so no parent's value is known, and a followed row says "follows" where it would say ON or off: no row lies.
    /// A click that changes a followed row makes it the territory's own first (Touch); "own" is clicked to follow again.
    /// The Inside row and its picker follow LAYOUT DISCIPLINE: the picker opens and closes from _pending, and refused
    /// parents are listed, greyed, with the reason.
    ///
    /// OUTPOSTS (0.7.0): a Capturable territory is taken and held by whoever stands in its circle (Core/CaptureMath.cs; the server runs it). The Rules
    /// tab has a section for it, drawn for every territory and greyed with its reason when it does not apply - never hidden - and the lines that
    /// change with it (the PvP row, Buildings cannot be damaged, Keep non-members out too) keep their controls and swap their text. The standard
    /// and the holder are the SERVER's (their buttons ask it, and need a saved outpost); the Capturable switch is part of the copy, like any
    /// rule, and takes effect at Save. A sentence the panel gains in 0.7.0 comes through TSLocalization.L (9L); the older ones are English
    /// still. The Here card words a status the server sends only to a player standing in the outpost, and shows it for five seconds after the
    /// last one (PanelMath.FreshStatus); the lines it adds are ONE label whose text may be a blank, so the controls never depend on a status
    /// arriving between the two passes.
    /// </remarks>
    internal static class TerritoryPanel
    {
        private enum Tab
        {
            Here,
            All,
            Rules,
            Members,
            Place
        }

        private const string FocusId = "TerroritySmellatory.Panel";

        private static readonly Color32[] Palette =
        {
            new Color32(214, 170, 72, 255),   // gilt
            new Color32(200, 70, 60, 255),    // blood
            new Color32(225, 130, 50, 255),   // ember
            new Color32(95, 170, 80, 255),    // meadow
            new Color32(60, 165, 160, 255),   // fjord
            new Color32(75, 120, 210, 255),   // sea
            new Color32(150, 95, 200, 255),   // heather
            new Color32(215, 215, 205, 255)   // bone
        };

        internal static bool IsOpen { get; private set; }

        /// <summary>The rules the next hammer placement (or terr_here) creates a territory with.</summary>
        internal static Territory NewDraft { get; private set; } = FreshDraft();

        /// <summary>A private copy of the placed territory being edited, or null when editing the draft.</summary>
        private static Territory _editing;

        /// <summary>The server's record as <see cref="_editing"/> was last taken from it: what "changed here" is measured against.</summary>
        private static Territory _editingBase;

        /// <summary>
        /// When set, the next placement moves part <see cref="ReshapePart"/> of this territory instead of creating one -
        /// or, while that part or the territory has gone, is refused, and it stays set.
        /// </summary>
        internal static int ReshapeId { get; private set; }

        /// <summary>Which part a reshape moves, as it was numbered when armed (0 = the first).</summary>
        internal static int ReshapePart { get; private set; }

        /// <summary>When set, every placement becomes a new part of this territory instead of creating one - until Cancel, another arming, or leaving the world.</summary>
        internal static int AddPartTo { get; private set; }

        /// <summary>The armed part as it was when picked - how it is found again if parts before it went meanwhile.</summary>
        private static TerritoryShape _reshapeShape;

        /// <summary>
        /// Which territory <see cref="_reshapeShape"/> was taken from. An arming made without picking a part (the
        /// e2e rig sets ReshapeId itself, as 0.1.x's panel did) has none, and means part ReshapePart as numbered.
        /// </summary>
        private static int _reshapeShapeFor;

        internal static float HereRadius { get; private set; } = 20f;

        private static Tab _tab = Tab.Here;
        private static TSWindow _window;

        /// <summary>The panel's one window (menus schema v2): its width and height follow the text scale, its spot is the two Panel X / Y entries.</summary>
        private static TSWindow Win => _window ?? (_window = new TSWindow("Panel", () => Mathf.Min(GiltFrameTheme.S(660f), Screen.width - 40f),
            () => GiltFrameTheme.S(740f), () => TSConfig.PanelX, () => TSConfig.PanelY));

        /// <summary>The body's scroll position: the window keeps it (there is ONE scroll view, rule 5), the tabs put it back to the top.</summary>
        private static Vector2 _scroll
        {
            get => Win.BodyScroll;
            set => Win.BodyScroll = value;
        }
        private static Action _pending;
        private static bool _typing;
        private static string _manualId = "";
        private static string _manualName = "";
        private static string _localNote = "";
        private static float _localNoteAt = -1000f;

        /// <summary>The name typed in the outpost section's holder field (a guild's or a player's; the server finds which).</summary>
        private static string _holderName = "";

        /// <summary>Smoothbrain's Guilds is installed on THIS machine. Read once: plugins are loaded before any panel is drawn and never change.</summary>
        private static bool? _guilds;
        private static bool GuildsInstalled => _guilds ?? (_guilds = Chainloader.PluginInfos.ContainsKey("org.bepinex.plugins.guilds")).Value;

        /// <summary>A 0.7.0 sentence in the player's language (9L). The older ones are English still; converting them is the next pass.</summary>
        private static string L(string key, params string[] words) => TSLocalization.L(key, words);

        /// <summary>The list revision the copies being edited were last brought up to date with their parents at (Resync).</summary>
        private static int _syncedRevision = -1;

        /// <summary>What a row may use of the scroll view's width, measured once per OnGUI: the body less the vertical scroll bar.</summary>
        private static float _contentW;

        /// <summary>The part the edit tool (or the Here tab) found the admin in: lit in the Ground list.</summary>
        private static bool _hasHighlight;
        private static int _highlightFor;
        private static TerritoryShape _highlight;

        private static Territory Target => _editing ?? NewDraft;

        // DraftFlags, not DefaultFlags: a new territory that keeps monsters from spawning starts with the runic barrier
        // on as well (0.3.0). Existing territories are never touched - they are edited from the server's own record.
        // 0.4.0: and it starts as a copy of whatever it is marked inside - AutoParent is the server's word for "the territory
        // that governs the new ground's middle, or none" - following every setting until the admin changes one. Marked in
        // open country, the server drops the marks and the draft's own values stand: these.
        private static Territory FreshDraft() => new Territory
        {
            Name = "",
            Flags = Territory.DraftFlags,
            ParentId = Territory.AutoParent,
            FollowFlags = Territory.KnownFlags,
            Follow = TerritoryFollow.All
        };

        // ─────────────────────────────────────────────────────────────
        // OPEN / CLOSE
        // ─────────────────────────────────────────────────────────────

        internal static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        internal static void Open()
        {
            if (Player.m_localPlayer == null) return;
            IsOpen = true;
            Win.Open();
            _pickerOpen = false;
            if (!IsAdminView && _tab > Tab.All) _tab = Tab.Here;
        }

        internal static void Close()
        {
            if (IsOpen) Win.Closing();
            IsOpen = false;
            _typing = false;
            _pending = null;
            _pickerOpen = false;
            GUIUtility.keyboardControl = 0;
            UIFocus.SetHasTextFocus(FocusId, false);
        }

        private static bool IsAdminView => TerritoryClient.IsAdmin;

        /// <summary>Driven from Plugin.Update - input tokens must be raised from Update, never OnGUI (UIFocus gotcha 3).</summary>
        internal static void Tick()
        {
            KeepInStep();

            Player player = Player.m_localPlayer;

            // Rule 12: closes when its target goes - the player is gone, dead, or in a cutscene. Rule 9: never under a vanilla window (the inventory,
            // the pause menu, the map), read live: see TSWindow.VanillaMenuOpen. Both go through Close, which also lets go of the input gate.
            if (IsOpen && (player == null || ZNet.instance == null || player.IsDead() || player.InCutscene() || TSWindow.VanillaMenuOpen()))
            {
                Close();
                return;
            }

            if (!_typing && player != null && TSConfig.PanelKey.Value.IsDown() && CanToggle()) Toggle();
            else if (IsOpen && ZInput.GetKeyDown(KeyCode.Escape))   // the same read Menu.Update makes
            {
                // Rule 8b: Esc closes ours, not ours AND the pause menu. Menu.Update reads this same Esc, and which Update runs first is not fixed.
                InputGate.ClosedByEscFrame = Time.frameCount;
                Close();
            }

            // Admin tabs follow the SERVER's word, which can change while the panel is open (adminlist.txt
            // edited, permissions reloaded). Moved here, in Update, never mid-OnGUI.
            if (IsOpen && !IsAdminView && _tab > Tab.All) _tab = Tab.Here;

            UIFocus.SetHasTextFocus(FocusId, IsOpen && _typing);
        }

        /// <summary>
        /// Keeps the edit copy and the arming true to the territory list. Every change here can change which
        /// controls exist, which is why it runs from Update and never mid-OnGUI.
        /// </summary>
        private static void KeepInStep()
        {
            // Out of the world: ids belong to the world they were given in, and the next world has its own #3.
            // An edit or an arming carried across would save onto, or move, a stranger's territory.
            if (ZNet.instance == null)
            {
                if (_editing != null || IsArmed || _hasHighlight)
                {
                    EndEdit();
                    Disarm();
                }
                // The draft's parent is an id too: the next world's #3 is a stranger, and a territory marked inside it would follow it.
                if (NewDraft.ParentId > 0) PutInside(NewDraft, Territory.AutoParent);
                _pickerOpen = false;
                _syncedRevision = -1;
                return;
            }

            if (_editing != null && _editingBase != null)
            {
                Territory live = TerritoryIndex.Find(_editing.Id);
                if (live != null && live.Revision != _editingBase.Revision)
                {
                    _editing = PanelMath.Rebase(_editing, _editingBase, live);
                    _editingBase = live.Clone();
                    // A click-twice button armed on the old record could name a different part or neighbour now.
                    _confirmKey = "";
                }
            }

            // Whenever the list changes - this territory's, its parent's, or any above - what a copy follows is the parent's
            // CURRENT values, so a followed row always shows what is in force (Inheritance.Refresh).
            if (_syncedRevision != TerritoryIndex.LocalRevision)
            {
                _syncedRevision = TerritoryIndex.LocalRevision;
                SyncWithParents();
            }

            // An arming whose territory has since gone - deleted, or joined into another - is NOT dropped here.
            // Dropped, it would hand the tool back to marking new territories, and the admin's next placement,
            // still aimed at the territory they armed, would create one with the draft's rules and send it to
            // every player. Kept, each placement is sent and the server refuses it ("There is no territory #N"),
            // as 0.1.1 refused a stale move, until the admin cancels; the Armed line says so meanwhile. Ids are
            // never reused (the store's NextId only grows), so it cannot land on another territory. Leaving the
            // world still disarms, above.
        }

        private static bool CanToggle()
        {
            if (Console.IsVisible() || TextInput.IsVisible() || Menu.IsVisible()) return false;
            if (!IsOpen && (InventoryGui.IsVisible() || Minimap.IsOpen() || StoreGui.IsVisible())) return false;
            if (Chat.instance != null && Chat.instance.HasFocus()) return false;
            return true;
        }

        // ─────────────────────────────────────────────────────────────
        // PLACEMENT - what terr_place / terr_here hand over, and what the next one is armed to do
        // ─────────────────────────────────────────────────────────────

        internal static bool IsArmed => ReshapeId != 0 || AddPartTo != 0;

        internal static void Disarm()
        {
            ReshapeId = 0;
            ReshapePart = 0;
            AddPartTo = 0;
            _reshapeShapeFor = 0;
        }

        private static void ArmReshape(Territory t, int part)
        {
            Disarm();
            ReshapeId = t.Id;
            ReshapePart = part;
            _reshapeShape = t.GetPart(part);
            _reshapeShapeFor = t.Id;
        }

        private static void ArmAddPart(Territory t)
        {
            Disarm();
            AddPartTo = t.Id;
        }

        /// <summary>
        /// Where the part armed to move is NOW. Removing or splitting off a part before it renumbers it, and the
        /// panel can do both while the hammer is out. -1 when it is no longer there as it was picked.
        /// </summary>
        private static int ArmedPartIndex()
        {
            Territory live = TerritoryIndex.Find(ReshapeId);
            if (live == null || _reshapeShapeFor != ReshapeId) return ReshapePart;   // gone (the server says so), or no part was picked
            for (int i = 0; i < live.PartCount; i++)
                if (live.GetPart(i).SameAs(_reshapeShape)) return i;
            return -1;
        }

        /// <summary>What the next placement does, to finish "the next placement ..."; null when nothing is armed.</summary>
        /// <remarks>The one line an admin checks before placing, so it says what the placement will really meet - a refusal included.</remarks>
        internal static string ArmedAction => ArmedActionText(TSLocalization.En);   // English: the console (terr_here) and the log stay English

        /// <summary>The same, in the player's language, for the panel's Place tab.</summary>
        internal static string ArmedActionIn(TextSay say) => ArmedActionText(say);

        private static string ArmedActionText(TextSay say)
        {
            int armedFor = AddPartTo != 0 ? AddPartTo : ReshapeId;
            if (armedFor == 0) return null;
            // Still armed for a territory that has gone: KeepInStep keeps it on purpose, and the server refuses it.
            Territory live = TerritoryIndex.Find(armedFor);
            if (live == null && TerritoryClient.HasSnapshot) return say("ts_panel_armed_gone", armedFor.ToString(CultureInfo.InvariantCulture));
            if (AddPartTo != 0)
            {
                // Adding ground outlasts placements, so it can outlast the room for them; MaxParts is the server's
                // (a synced setting), and the server refuses a part over it.
                int maxParts = Mathf.Max(1, TSConfig.MaxParts.Value);
                return live != null && live.PartCount >= maxParts
                    ? say("ts_panel_armed_full", Named(AddPartTo, say), maxParts.ToString(CultureInfo.InvariantCulture))
                    : say("ts_panel_armed_add", Named(AddPartTo, say));
            }
            return ArmedPartChanged
                ? say("ts_panel_armed_changed", Named(ReshapeId, say))
                : say("ts_panel_armed_move", ArmedPartName(say));
        }

        /// <summary>A move is armed, but its part is no longer there as it was picked: a placement would move nothing.</summary>
        /// <remarks>ArmedPartIndex answers ReshapePart, not -1, for a territory that has gone or a move with no part picked, so only this trips it.</remarks>
        private static bool ArmedPartChanged => ReshapeId != 0 && ArmedPartIndex() < 0;

        /// <summary>"part 2 of 'Harbour' (#5)", or "'Harbour' (#5)" for a territory of one part.</summary>
        private static string ArmedPartName(TextSay say = null)
        {
            say = say ?? TSLocalization.L;
            Territory live = TerritoryIndex.Find(ReshapeId);
            int index = ArmedPartIndex();
            // A part that has changed keeps the number it was picked by, even with one part left: without it, the
            // name would read as moving the whole territory.
            if (index >= 0 && (live == null || live.PartCount < 2)) return Named(ReshapeId, say);
            return say("ts_panel_part_of", ((index >= 0 ? index : ReshapePart) + 1).ToString(CultureInfo.InvariantCulture), Named(ReshapeId, say));
        }

        private static string Named(int id, TextSay say = null)
        {
            say = say ?? TSLocalization.L;
            Territory t = TerritoryIndex.Find(id);
            return t != null ? say("ts_panel_named", t.NameFor(say), id.ToString(CultureInfo.InvariantCulture)) : "#" + id.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>A marked area arrived: add it to, or move a part of, the armed territory - or create one from the draft.</summary>
        internal static void SubmitPlacement(Territory geometry)
        {
            if (AddPartTo != 0)
            {
                // Stays armed. Infinity Hammer keeps a tool in hand after a placement (it drops only a single-use
                // selection, and a tool never is one), and a shape is built from several placements in a row:
                // disarmed here, the second part would quietly become a new territory with the draft's rules.
                // Cancel, another arming or leaving the world ends it.
                int id = AddPartTo;
                var part = new Territory { Id = id };
                part.CopyGeometryFrom(geometry);
                TerritoryClient.Send(RequestOp.AddPart, part, id);
                return;
            }

            if (ReshapeId != 0)
            {
                int id = ReshapeId;
                int index = ArmedPartIndex();
                if (index < 0)
                {
                    // Moved or removed since it was picked: moving whatever now has its number would be a guess. It
                    // stays armed, so the placement after this one is refused too rather than marking a new
                    // territory - until the part is picked again, or Cancel.
                    MessageHud.instance?.ShowMessage(MessageHud.MessageType.Center, L("ts_panel_msg_part_changed"));
                    // The console and the log stay English (9L: only what a player reads on screen is worded).
                    TerritoryClient.Print($"Nothing moved: {ArmedPartName(TSLocalization.En)} has changed since it was picked. Pick it again on the panel's Place tab, or Cancel there.");
                    return;
                }
                // Used up by this placement - unless the territory has gone, when it is sent all the same, the server
                // refuses it, and it stays armed like any other arming that has gone (KeepInStep).
                Territory live = TerritoryIndex.Find(id);
                if (live != null) Disarm();

                // With the revision of the list the part was just counted in. A removal still on its way, or a second
                // admin, can renumber the parts before this arrives, and the server then refuses it rather than move
                // whichever part has taken the number. 0 (the territory has gone) is not checked: the server's
                // "There is no territory" says it better.
                int seen = live?.Revision ?? 0;
                var record = new Territory { Id = id };
                record.CopyGeometryFrom(geometry);
                TerritoryClient.Send(RequestOp.Reshape, record, id, part: index, baseRevision: seen);
                return;
            }

            Territory t = NewDraft.Clone();
            t.Id = 0;
            t.CopyGeometryFrom(geometry);
            TerritoryClient.Send(RequestOp.Create, t);
        }

        /// <summary>A circle of the panel's radius centred where the player stands; null out of the world.</summary>
        private static Territory CircleHere()
        {
            Player player = Player.m_localPlayer;
            if (player == null) return null;
            Vector3 p = player.transform.position;
            return new Territory
            {
                Kind = TerritoryShapeKind.Circle,
                X = p.x,
                Y = p.y,
                Z = p.z,
                HalfX = HereRadius,
                HalfZ = HereRadius
            };
        }

        /// <summary>"Mark a circle here": whatever the next placement is armed to do, done with that circle.</summary>
        private static void PlaceCircleHere()
        {
            Territory circle = CircleHere();
            if (circle != null) SubmitPlacement(circle);
        }

        /// <summary>"Add a circle here": a new part for this territory, whatever else is armed.</summary>
        private static void AddCircleHere(int id)
        {
            Territory circle = CircleHere();
            if (circle == null) return;
            circle.Id = id;
            TerritoryClient.Send(RequestOp.AddPart, circle, id);
        }

        private static void Note(string text)
        {
            _localNote = text;
            _localNoteAt = Time.realtimeSinceStartup;
        }

        /// <summary>
        /// What the server last said about outpost <paramref name="territoryId"/> to this player standing in it, if it said so within the last few seconds.
        /// On Time.time, the clock Rules/CaptureClient.cs stamps CaptureView.StatusAt with and Rules/CaptureHud.cs ages it by.
        /// </summary>
        private static CaptureStatus StatusFor(int territoryId) =>
            PanelMath.FreshStatus(CaptureView.Status, CaptureView.StatusAt, Time.time, territoryId);

        // ─────────────────────────────────────────────────────────────
        // DRAW
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Draws the window. The window's callback runs AFTER this returns (rule 10b), so a Close click is read from the pass before, and what the
        /// controls queue in <see cref="_pending"/> is run here, after GUI.Window and on ANY event - never Repaint-only, which would change the control
        /// list between a Layout and the Repaint that follows it (rule 11).
        /// </summary>
        internal static void OnGUI()
        {
            if (!IsOpen) return;

            GiltFrameTheme.EnsureBuilt(GiltFrameTheme.Gold, TSConfig.PanelScale.Value);
            EnsureStyles();
            InputGate.EnforceFreeCursor();

            bool closeClicked = Win.Draw(L("ts_panel_title"), DrawHeader, DrawBody, DrawStatus, L("ts_panel_footer", TSConfig.PanelKey.Value.ToString()));

            // A focused text field owns the keyboard; read here, acted on from Update next frame.
            _typing = GUIUtility.keyboardControl != 0;

            if (closeClicked)
            {
                Close();
                return;
            }

            // Everything that changes which controls exist runs only now, after the window has been asked for, before its callback lays out.
            if (_pending != null)
            {
                Action action = _pending;
                _pending = null;
                try { action(); }
                catch (Exception ex) { Plugin.Log.LogWarning($"Territory panel action failed: {ex}"); }
            }
        }

        /// <summary>The window's fixed header: the tabs. It also measures what a row may use of the body's width, once per pass.</summary>
        private static void DrawHeader()
        {
            Rect body = GiltFrameTheme.Body(new Rect(0f, 0f, Win.Rect.width, Win.Rect.height));
            GUIStyle bar = GUI.skin.verticalScrollbar;
            _contentW = Mathf.Floor(body.width) - (bar.fixedWidth + bar.margin.left) - 4f;   // 4 px of doubt: a row one pixel too wide is a sideways scroll bar

            DrawTabs();
            GUILayout.Space(GiltFrameTheme.S(6f));
        }

        /// <summary>The body: the open tab, inside the window's one scroll view.</summary>
        private static void DrawBody()
        {
            switch (_tab)
            {
                case Tab.Here: DrawHere(); break;
                case Tab.All: DrawAll(); break;
                case Tab.Rules: DrawRules(); break;
                case Tab.Members: DrawMembers(); break;
                case Tab.Place: DrawPlace(); break;
            }
        }

        private static void DrawTabs()
        {
            GUILayout.BeginHorizontal();
            TabButton(Tab.Here, "ts_panel_tab_here", "ts_panel_tab_here_tip", first: true);
            TabButton(Tab.All, "ts_panel_tab_all", "ts_panel_tab_all_tip");
            if (IsAdminView)
            {
                TabButton(Tab.Rules, "ts_panel_tab_rules", "ts_panel_tab_rules_tip");
                TabButton(Tab.Members, "ts_panel_tab_members", "ts_panel_tab_members_tip");
                TabButton(Tab.Place, "ts_panel_tab_place", "ts_panel_tab_place_tip");
            }
            GUILayout.EndHorizontal();
        }

        /// <param name="key">The tab's name.</param>
        /// <param name="tipKey">Its tooltip (rule 7: a control with no hint under it carries one).</param>
        private static void TabButton(Tab tab, string key, string tipKey, bool first = false)
        {
            if (!first) GUILayout.Space(Gap);
            if (GUILayout.Button(new GUIContent(L(key), L(tipKey)), _tab == tab ? _btnOn : _btn))
            {
                Tab to = tab;
                _pending = () =>
                {
                    _tab = to;
                    _scroll = Vector2.zero;
                };
            }
        }

        // ─────────────────────────────────────────────────────────────
        // HERE - everyone
        // ─────────────────────────────────────────────────────────────

        private static void DrawHere()
        {
            Player player = Player.m_localPlayer;
            if (player == null) return;

            if (!TerritoryClient.HasSnapshot)
            {
                GUILayout.Label(L("ts_panel_wait_list"), _hint);
                GUILayout.Label(L("ts_panel_wait_list2"), _hint);
                return;
            }

            Territory t = Presence.Current;
            if (t == null)
            {
                GUILayout.Label(L("ts_panel_open_country"), _head);
                GUILayout.Label(L("ts_panel_open_country_hint"), _hint);
                // 0.6.0: open country has a rule of its own when the world forces PvP (Core/WorldSettings.cs).
                string worldRule = WorldSettings.InheritedLine(PvPRule.Unchanged, WorldSettings.PvP, TSLocalization.L);
                if (worldRule != null) GUILayout.Label(worldRule, _wrap);
                Territory near = TerritoryIndex.Nearest(player.transform.position, out float dist);
                if (near != null)
                {
                    GUILayout.Space(GiltFrameTheme.S(6f));
                    GUILayout.Label(L("ts_panel_nearest", near.NameFor(TSLocalization.L), dist.ToString("0", CultureInfo.InvariantCulture)), _wrap);
                }
                return;
            }

            DrawTerritoryCard(t, player);

            if (IsAdminView)
            {
                GUILayout.Space(GiltFrameTheme.S(10f));
                if (GUILayout.Button(new GUIContent(L("ts_panel_edit_named", t.NameFor(TSLocalization.L)), L("ts_panel_edit_tip")), _act))
                {
                    Territory pick = t;
                    int part = t.Ground.PartAt(player.transform.position);
                    _pending = () => BeginEdit(pick, part);
                }
            }
        }

        private static void DrawTerritoryCard(Territory t, Player player)
        {
            GUILayout.BeginHorizontal();
            Swatch(t.Color);
            GUILayout.Space(Gap);
            GUILayout.Label(t.NameFor(TSLocalization.L), _head);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Label(L("ts_panel_card_ground", t.Ground.Describe(TSLocalization.L), t.Id.ToString(CultureInfo.InvariantCulture)), _hintCard);
            string inside = PanelMath.InsideChain(TerritoryIndex.All, t, TSLocalization.L);
            if (inside.Length > 0) GUILayout.Label(L("ts_panel_card_inside", inside), _hintCard);
            // 0.7.0: an outpost is taken, not owned: its holder stands where the owner does.
            GUILayout.Label(t.IsCapturable ? PanelMath.CardHolderLine(t, TSLocalization.L) : L("ts_panel_card_owner", string.IsNullOrEmpty(t.OwnerName) ? L("ts_panel_none") : t.OwnerName), _wrap);
            GUILayout.Label(L("ts_panel_card_members", t.Members.Count == 0 ? L("ts_panel_none") : string.Join(", ", t.Members.Select(m => m.Name))), _wrap);

            long me = player.GetPlayerID();
            string standing = me == t.OwnerId ? L("ts_panel_standing_owner")
                : PanelMath.HoldsOutpost(t, me) ? L("ts_panel_standing_holder")
                : t.IsMember(me) ? L("ts_panel_standing_member")
                : TerritoryClient.Bypass ? L("ts_panel_standing_admin")
                : L("ts_panel_standing_visitor");
            GUILayout.Label(standing, _status);

            // What the server says is happening at the outpost, the lock's time left, who founded it: ONE label, drawn for every outpost whether
            // or not a status has arrived (a blank when there is nothing), so a status landing between the two passes changes its words, not the controls.
            if (t.IsCapturable)
            {
                string outpost = PanelMath.CardOutpostText(t, StatusFor(t.Id), DateTime.UtcNow.Ticks, TSConfig.CaptureLockMinutes.Value, TSLocalization.L);
                GUILayout.Label(outpost.Length > 0 ? outpost : " ", _wrap);
            }

            GUILayout.Space(GiltFrameTheme.S(6f));
            List<string> lines = PanelMath.CardFeatureLines(t, TSConfig.AutoCloseDelay.Value, TSLocalization.L);
            // 0.6.0: a territory that leaves PvP alone is under the world's rule, and its card says so.
            string worldRule = WorldSettings.InheritedLine(t.PvP, WorldSettings.PvP, TSLocalization.L);
            if (worldRule != null) lines.Add(worldRule);
            if (lines.Count == 0) GUILayout.Label(L("ts_panel_no_rules"), _hint);
            foreach (string line in lines) GUILayout.Label(line, _item);
        }

        // ─────────────────────────────────────────────────────────────
        // ALL - everyone
        // ─────────────────────────────────────────────────────────────

        private static void DrawAll()
        {
            Player player = Player.m_localPlayer;
            if (player == null) return;

            // 0.6.0: the world's own rule comes first - it is what every territory below sits in.
            DrawWorld();

            IReadOnlyList<Territory> all = TerritoryIndex.All;
            if (all.Count == 0)
            {
                GUILayout.Label(TerritoryClient.HasSnapshot ? L("ts_panel_no_territories") : L("ts_panel_wait_list"), _hint);
                return;
            }

            // A tree (0.4.0): each territory is followed by the ones inside it, a step in per level, siblings by name. The
            // order does not depend on where the player stands, so it is kept until the list changes (TreeRows).
            Vector3 me = player.transform.position;
            List<Inheritance.TreeRow> tree = TreeRows(all);
            for (int i = 0; i < tree.Count; i++)
            {
                Territory t = tree[i].Territory;
                float indent = tree[i].Depth * IndentW;

                GUILayout.BeginHorizontal();
                if (indent > 0f) GUILayout.Space(indent);
                Swatch(t.Color);
                GUILayout.Space(Gap);
                GUILayout.Label(t.NameFor(TSLocalization.L), _head, GUILayout.MinWidth(0f));
                GUILayout.FlexibleSpace();
                float d = t.Ground.DistanceOutside(me);
                GUILayout.Label(d <= 0f ? L("ts_panel_you_are_here") : L("ts_panel_dist_m", d.ToString("0", CultureInfo.InvariantCulture)), _key);
                if (IsAdminView)
                {
                    GUILayout.Space(Gap);
                    string edit = L("ts_panel_edit");
                    if (GUILayout.Button(new GUIContent(edit, L("ts_panel_edit_tip")), _btn, GUILayout.Width(BtnW(_btn, edit, 70f))))
                    {
                        Territory pick = t;
                        _pending = () => BeginEdit(pick, -1);
                    }
                }
                GUILayout.EndHorizontal();

                // 0.7.0: an outpost's line says who holds it and, while its lock lasts, for how long; the lock is counted from when it was taken
                // and the synced length, on this game's clock (the server's own may differ by a little, so the answer is in minutes).
                string line = PanelMath.AllLine(t, _treeParents[i], DateTime.UtcNow.Ticks, TSConfig.CaptureLockMinutes.Value, TSLocalization.L);
                if (indent > 0f)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Space(indent);
                    GUILayout.Label(line, _hintCard);
                    GUILayout.EndHorizontal();
                }
                else
                {
                    GUILayout.Label(line, _hintCard);
                }
                GUILayout.Space(GiltFrameTheme.S(4f));
            }
        }

        /// <summary>
        /// The world's PvP rule (0.6.0, Core/WorldSettings.cs): for an admin the territory PvP row's three choices, lit on the rule
        /// in force; for everyone else one line, and only when the world forces something. The rule shown is always the SERVER's -
        /// a click changes nothing here, it asks the server, and the row follows when the next list arrives.
        /// </summary>
        /// <remarks>
        /// CLICK TWICE, like Delete: one click here changes PvP for every player in the world at once. The lit choice is a
        /// button too, so the row holds the same three controls whichever rule is in force (LAYOUT DISCIPLINE).
        /// </remarks>
        private static void DrawWorld()
        {
            if (!TerritoryClient.HasSnapshot) return;
            PvPRule world = WorldSettings.PvP;

            if (!IsAdminView)
            {
                if (world == PvPRule.Unchanged) return;
                GUILayout.Label(L("ts_panel_world_line", WorldSettings.DescribePvP(world, TSLocalization.L)), _wrap);
                GUILayout.Space(GiltFrameTheme.S(8f));
                return;
            }

            float room = _contentW - (LabelW + 3f * Gap);
            float[] w = PanelMath.FitWidths(room, GiltFrameTheme.S(130f), _pvpMins);

            GUILayout.BeginHorizontal();
            GUILayout.Label(L("ts_panel_world_pvp"), _text, GUILayout.Width(LabelW));
            GUILayout.Space(Gap);
            WorldPvPButton(world, PvPRule.Unchanged, PvPChoose, w[0]);
            GUILayout.Space(Gap);
            WorldPvPButton(world, PvPRule.ForcedOff, PvPOff, w[1]);
            GUILayout.Space(Gap);
            WorldPvPButton(world, PvPRule.ForcedOn, PvPOn, w[2]);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Label(L("ts_panel_world_pvp_hint", PvPChoose, PvPOff), _hint);
            GUILayout.Space(GiltFrameTheme.S(8f));
        }

        private static void WorldPvPButton(PvPRule world, PvPRule rule, string label, float width)
        {
            if (world == rule)
            {
                GUILayout.Button(label, _btnOnTight, GUILayout.Width(width));
                return;
            }
            if (ConfirmButton("world pvp " + (int)rule, label, L("ts_panel_sure"), _btnTight, _btnOnTight, GUILayout.Width(width)))
                _pending = () => TerritoryClient.Send(RequestOp.SetWorldPvP, value: (int)rule);
        }

        private static List<Inheritance.TreeRow> _treeRows;
        private static List<string> _treeParents;
        private static int _treeRevision = -1, _treeWords = -1;

        /// <summary>
        /// The All tab's rows in tree order, and beside each the name of the territory it sits in (null for a top-level one).
        /// Rebuilt only when the list changes, and only at a Layout event, so the event that follows draws exactly the rows
        /// the layout counted (LAYOUT DISCIPLINE).
        /// </summary>
        private static List<Inheritance.TreeRow> TreeRows(IReadOnlyList<Territory> all)
        {
            bool layout = Event.current != null && Event.current.type == EventType.Layout;
            // Rebuilt too when the language changes: an unnamed territory's name ("Territory 7") is a sentence of the player's language.
            if (_treeRows == null || ((_treeRevision != TerritoryIndex.LocalRevision || _treeWords != TSLocalization.Generation) && layout))
            {
                _treeRows = Inheritance.TreeOrder(all, PanelMath.ByNameThenId);
                var names = new Dictionary<int, string>(all.Count);
                foreach (Territory t in all) names[t.Id] = t.NameFor(TSLocalization.L);
                _treeParents = new List<string>(_treeRows.Count);
                foreach (Inheritance.TreeRow row in _treeRows)
                    _treeParents.Add(row.Territory.ParentId > 0 && names.TryGetValue(row.Territory.ParentId, out string parentName) ? parentName : null);
                _treeRevision = TerritoryIndex.LocalRevision;
                _treeWords = TSLocalization.Generation;
            }
            return _treeRows;
        }

        // ─────────────────────────────────────────────────────────────
        // RULES - admins
        // ─────────────────────────────────────────────────────────────

        /// <param name="part">The part to light in the Ground list (where the edit tool landed), or -1.</param>
        private static void BeginEdit(Territory t, int part)
        {
            Territory live = TerritoryIndex.Find(t.Id) ?? t;
            _editing = live.Clone();
            _editingBase = live.Clone();
            _confirmKey = "";
            _pickerOpen = false;
            _pickNote = "";
            _holderName = "";
            _hasHighlight = part >= 0 && part < live.PartCount;
            if (_hasHighlight)
            {
                _highlightFor = live.Id;
                _highlight = live.GetPart(part);
            }
            _tab = Tab.Rules;
            _scroll = Vector2.zero;
        }

        private static void EndEdit()
        {
            _editing = null;
            _editingBase = null;
            _confirmKey = "";
            _pickerOpen = false;
            _pickNote = "";
            _holderName = "";
            _hasHighlight = false;
            _scroll = Vector2.zero;
        }

        /// <summary>The server's current record of the territory being edited, or null (the draft, or gone from the server).</summary>
        private static Territory EditingLive => _editing != null ? TerritoryIndex.Find(_editing.Id) : null;

        private static void DrawRules()
        {
            Territory t = Target;
            DrawEditingBanner();

            GUILayout.Label(L("ts_panel_lbl_name"), _key);
            t.Name = Territory.CleanName(GUILayout.TextField(t.Name ?? "", Territory.MaxNameLength, _field), Territory.MaxNameLength, trim: false);
            if (string.IsNullOrEmpty(t.Name)) GUILayout.Label(_editing == null ? L("ts_panel_name_empty") : " ", _hint);

            DrawInside(t);

            GUILayout.Space(GiltFrameTheme.S(6f));
            DrawColour(t);

            t.Priority = Mathf.RoundToInt(Stepper(L("ts_panel_lbl_priority"), t.Priority, 1f, -1000f, 1000f, "0", L("ts_panel_priority_hint"),
                mark: Mark.Of(t, TerritoryFollow.Priority)));

            Section(L("ts_panel_sec_protection"));
            Flag(t, TerritoryFlags.BuildProtect, L("ts_panel_rule_build"), L("ts_panel_rule_build_hint"));
            Flag(t, TerritoryFlags.AccessProtect, L("ts_panel_rule_access"), L("ts_panel_rule_access_hint"));
            Flag(t, TerritoryFlags.HarvestProtect, L("ts_panel_rule_harvest"), L("ts_panel_rule_harvest_hint"));

            // Not under Protection: that section's heading says "who is not a member", and a door closes whoever opened it.
            // It is the first row of World so it sits just below the doors rule it goes with.
            Section(L("ts_panel_sec_world"));
            Flag(t, TerritoryFlags.AutoCloseDoors, L("ts_panel_rule_doors"), DoorHint());
            Flag(t, TerritoryFlags.StructureProtect, L("ts_panel_rule_structure"), L("ts_panel_rule_structure_hint"),
                OutpostWhy(t, "ts_panel_locked_structure"));
            Flag(t, TerritoryFlags.NoMonsterSpawns, L("ts_panel_rule_nospawn"), L("ts_panel_rule_nospawn_hint"));
            // Two steps in, each under the label above it and each greyed - never hidden - while what it needs is off.
            SubFlag(t, TerritoryFlags.RunicBarrier, Applies(t, TerritoryFlags.NoMonsterSpawns), 1, L("ts_panel_rule_barrier"),
                L("ts_panel_rule_barrier_hint"));
            SubFlag(t, TerritoryFlags.BarrierKeepsOutVisitors, Applies(t, TerritoryFlags.NoMonsterSpawns) && Applies(t, TerritoryFlags.RunicBarrier), 2, L("ts_panel_rule_visitors"),
                L("ts_panel_rule_visitors_hint"), OutpostWhy(t, "ts_panel_locked_visitors"));
            Flag(t, TerritoryFlags.NoRaids, L("ts_panel_rule_raids"), L("ts_panel_rule_raids_hint"));
            Flag(t, TerritoryFlags.Guards, L("ts_panel_rule_guards"), GuardHint());

            Section(L("ts_panel_sec_players"));
            Flag(t, TerritoryFlags.NoSkillLoss, L("ts_panel_rule_skill"), null);
            // 0.7.1: duel ground - group and guild mates may hurt each other only here (Rules/FriendlyFire.cs).
            Flag(t, TerritoryFlags.Duel, L("ts_panel_rule_duel"), L("ts_panel_rule_duel_hint"), OutpostWhy(t, "ts_panel_locked_duel"));

            DrawPvP(t);
            // On an outpost or duel ground the same label says why the row is locked: the line stays, its words change.
            GUILayout.Label(t.IsCapturable ? L("ts_panel_pvp_outpost") : t.IsDuel ? L("ts_panel_pvp_duel") : L("ts_panel_pvp_hint"), _hint);
            // 0.6.0: under a world rule, 'Players choose' is not the player's toggle - it is the world's rule left in force.
            if (WorldSettings.PvP != PvPRule.Unchanged)
                GUILayout.Label(L("ts_panel_pvp_world_hint", WorldSettings.PvP == PvPRule.ForcedOn ? PvPOn : PvPOff, PvPChoose), _hint);

            Flag(t, TerritoryFlags.Sanctuary, L("ts_panel_rule_sanct"), L("ts_panel_rule_sanct_hint"));
            bool was = GUI.enabled;
            GUI.enabled = was && Applies(t, TerritoryFlags.Sanctuary);
            // The five numbers are ONE group: touching any of them makes all five the territory's own.
            Mark values = Mark.Of(t, TerritoryFollow.SanctuaryValues);
            t.HealthRegen = Stepper(L("ts_panel_lbl_health"), t.HealthRegen, 0.25f, 0.25f, 5f, "x0.##", null, indent: true, mark: values);
            t.StaminaRegen = Stepper(L("ts_panel_lbl_stamina"), t.StaminaRegen, 0.25f, 0.25f, 5f, "x0.##", null, indent: true, mark: values);
            t.EitrRegen = Stepper(L("ts_panel_lbl_eitr"), t.EitrRegen, 0.25f, 0.25f, 5f, "x0.##", null, indent: true, mark: values);
            t.CarryBonus = Stepper(L("ts_panel_lbl_carry"), t.CarryBonus, 25f, 0f, 1000f, "+0", null, indent: true, mark: values);
            t.ArmorBonus = Stepper(L("ts_panel_lbl_armour"), t.ArmorBonus, 5f, 0f, 200f, "+0", null, indent: true, mark: values);
            GUI.enabled = was;

            Section(L("ts_panel_sec_messages"));
            Flag(t, TerritoryFlags.Announce, L("ts_panel_rule_announce"), L("ts_panel_rule_announce_hint"));
            GUI.enabled = was && Applies(t, TerritoryFlags.Announce);
            GUILayout.Label(L("ts_panel_on_entry"), _hintFlag);
            t.EnterMessage = IndentedField(t.EnterMessage, Mark.Of(t, TerritoryFollow.EnterText));
            GUILayout.Label(L("ts_panel_on_exit"), _hintFlag);
            t.LeaveMessage = IndentedField(t.LeaveMessage, Mark.Of(t, TerritoryFollow.LeaveText));
            GUI.enabled = was;
            Flag(t, TerritoryFlags.ShowOnMap, L("ts_panel_rule_map"), L("ts_panel_rule_map_hint"));
            SubFlag(t, TerritoryFlags.MapNameOnly, Applies(t, TerritoryFlags.ShowOnMap), 1, L("ts_panel_rule_nameonly"),
                L("ts_panel_rule_nameonly_hint"));
            Flag(t, TerritoryFlags.ShowBorder, L("ts_panel_rule_border"), L("ts_panel_rule_border_hint"));

            DrawOutpost(t);

            GUILayout.Space(GiltFrameTheme.S(12f));
            DrawRuleActions();
        }

        // The hint quotes the server's own settings (synced to every client), so it is rebuilt only when they change, or the language does.
        private static string _doorHint;
        private static float _doorHintDelay = -1f, _doorHintClearance = -1f;
        private static int _doorHintWords = -1;

        private static string DoorHint()
        {
            float delay = TSConfig.AutoCloseDelay.Value, clearance = TSConfig.AutoClosePlayerClearance.Value;
            if (_doorHint == null || delay != _doorHintDelay || clearance != _doorHintClearance || _doorHintWords != TSLocalization.Generation)
            {
                _doorHintDelay = delay;
                _doorHintClearance = clearance;
                _doorHintWords = TSLocalization.Generation;
                string seconds = delay.ToString("0.#", CultureInfo.InvariantCulture);
                _doorHint = clearance > 0f
                    ? L("ts_panel_hint_doors_near", seconds, clearance.ToString("0.#", CultureInfo.InvariantCulture))
                    : L("ts_panel_hint_doors", seconds);
            }
            return _doorHint;
        }

        // Like the door hint: it quotes the server's synced numbers, so it is rebuilt only when they change, or the language does.
        private static string _guardHint;
        private static int _guardHintPer = -1, _guardHintMax = -1, _guardHintWords2 = -1;
        private static string _guardHintWords;

        private static string GuardHint()
        {
            int per = TSConfig.GuardsPerPart.Value, max = TSConfig.MaxGuardsPerTerritory.Value;
            string words = TSConfig.GuardCallWords.Value ?? "";
            if (_guardHint == null || per != _guardHintPer || max != _guardHintMax || words != _guardHintWords || _guardHintWords2 != TSLocalization.Generation)
            {
                _guardHintPer = per;
                _guardHintMax = max;
                _guardHintWords = words;
                _guardHintWords2 = TSLocalization.Generation;
                string call = GuardMath.FirstWord(words);
                _guardHint = L("ts_panel_hint_guards", per.ToString(CultureInfo.InvariantCulture), max.ToString(CultureInfo.InvariantCulture)) +
                             (call.Length > 0 ? " " + L("ts_panel_hint_guards_call", call) : "");
            }
            return _guardHint;
        }

        // ─────────────────────────────────────────────────────────────
        // CAPTURABLE OUTPOST (0.7.0) - the Rules tab's section for it
        // ─────────────────────────────────────────────────────────────

        /// <summary>The reason a rule is off on an outpost, or null on any other territory (what Flag and SubFlag take as <c>lockedWhy</c>).</summary>
        private static string OutpostWhy(Territory t, string key) => t.IsCapturable ? L(key) : null;

        /// <summary>
        /// The Capturable switch, where the capture point is and the two buttons that move it, who holds the outpost and the two that change that.
        /// </summary>
        /// <remarks>
        /// ALWAYS DRAWN, every control and every line, whatever the territory is (LAYOUT DISCIPLINE): what does not apply is greyed and says why in the
        /// line under it. The one line that is not drawn for everybody is the Guilds note, and it depends on a thing that cannot change while the panel
        /// is open (which plugins are loaded).
        ///
        /// THE SWITCH is part of the copy, like any rule, and takes effect at Save. THE STANDARD AND THE HOLDER are not: they are requests to the
        /// server (RequestOp.SetStandard, SetHolder), which only act on an outpost it already holds as one, so they wait for a saved Capturable
        /// (PanelMath.OpsOf) and the server's own record, not the copy, is what they show. The holder's name is sent as a guild's or as a player's,
        /// never both (the server refuses both): PanelMath.HolderTarget reads what was typed as the console's terr_holder does.
        /// </remarks>
        private static void DrawOutpost(Territory t)
        {
            bool draft = _editing == null;
            Territory live = EditingLive;
            Territory shown = live ?? t;
            PanelMath.OutpostOps ops = PanelMath.OpsOf(t, live, draft);
            bool ready = ops == PanelMath.OutpostOps.Ready;
            string opsWhy = PanelMath.OpsWhy(ops, TSLocalization.L);

            Player player = Player.m_localPlayer;
            Vector3 here = player != null ? player.transform.position : Vector3.zero;
            bool was = GUI.enabled;

            Section(L("ts_panel_sec_outpost"));

            // THE SWITCH. No marks cell: Capturable is never followed from a parent.
            string lockWhy = PanelMath.SwitchLockWhy(TerritoryIndex.All, t, TSLocalization.L);
            GUILayout.BeginHorizontal();
            GUI.enabled = was && lockWhy == null;
            if (RuleButton(t.IsCapturable, default)) PanelMath.ToggleCapturable(t, FreshDraft(), TerritoryIndex.Find);
            GUILayout.Space(Gap);
            GUILayout.Label(L("ts_panel_cap_label"), _text);
            GUILayout.EndHorizontal();
            GUI.enabled = was;
            GUILayout.Label(lockWhy ?? L("ts_panel_cap_hint"), _hintFlag);
            if (!GuildsInstalled) GUILayout.Label(L("ts_panel_cap_noguilds"), _hintFlag);

            // THE CAPTURE POINT. The line says where it is and how far from the admin; the buttons ask the server.
            GUI.enabled = was && t.IsCapturable;
            GUILayout.Label(PanelMath.StandardLine(shown, draft, here.x, here.z, TSLocalization.L), _wrap);

            string placeWhy = ready ? PanelMath.StandardPlaceWhy(live, here.x, here.y, here.z, TSLocalization.L) : null;
            GUILayout.BeginHorizontal();
            GUI.enabled = was && ready && placeWhy == null && player != null;
            if (GUILayout.Button(L("ts_panel_std_here"), _act, GUILayout.MinWidth(0f)))
            {
                int id = t.Id;
                float x = here.x, z = here.z;
                _pending = () => TerritoryClient.Send(RequestOp.SetStandard, PanelMath.StandardRequest(id, true, x, z), id);
            }
            GUILayout.Space(Gap);
            GUI.enabled = was && ready && live.HasStandard;
            if (GUILayout.Button(L("ts_panel_std_middle"), _act, GUILayout.MinWidth(0f)))
            {
                int id = t.Id;
                _pending = () => TerritoryClient.Send(RequestOp.SetStandard, PanelMath.StandardRequest(id, false, 0f, 0f), id);
            }
            GUILayout.EndHorizontal();
            GUI.enabled = was && t.IsCapturable;
            GUILayout.Label(opsWhy ?? placeWhy ?? L("ts_panel_std_hint"), _hint);

            // THE HOLDER. Who holds it now (the server's record), a name to give it to, and a way to make it neutral.
            GUILayout.Space(GiltFrameTheme.S(4f));
            string holderText = PanelMath.RulesOutpostText(shown, StatusFor(shown.Id), DateTime.UtcNow.Ticks, TSConfig.CaptureLockMinutes.Value, TSLocalization.L);
            GUILayout.Label(holderText, _wrap);

            GUILayout.BeginHorizontal();
            GUILayout.Label(L("ts_panel_holder_label"), _text, GUILayout.Width(LabelW));
            GUILayout.Space(Gap);
            GUI.enabled = was && ready;
            _holderName = Territory.CleanName(GUILayout.TextField(_holderName ?? "", Territory.MaxNameLength, _field, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true)), Territory.MaxNameLength, trim: false);
            // A caption over the empty field, drawn as a plain label (no control of its own), as IndentedField does for a followed text.
            if (_holderName.Length == 0) GUI.Label(GUILayoutUtility.GetLastRect(), L("ts_panel_holder_ph"), _fieldHint);
            GUILayout.Space(Gap);
            string setFace = L("ts_panel_holder_set");
            GUI.enabled = was && ready && PanelMath.HolderTarget(_holderName, TerritoryClient.OnlinePlayers, out _, out _);
            if (GUILayout.Button(setFace, _btn, GUILayout.Width(Mathf.Max(GiltFrameTheme.S(130f), FaceW(_btn, setFace)))))
            {
                int id = t.Id;
                string typed = _holderName;
                _pending = () =>
                {
                    Territory request = PanelMath.HolderRequest(id, typed, TerritoryClient.OnlinePlayers);
                    if (request == null) return;
                    TerritoryClient.Send(RequestOp.SetHolder, request, id);
                    _holderName = "";
                };
            }
            GUILayout.EndHorizontal();

            // One click would make an outpost neutral for every player: click twice, like Delete.
            GUI.enabled = was && ready && live.IsHeld;
            if (ConfirmButton($"clear holder {t.Id}", L("ts_panel_holder_clear"), L("ts_panel_holder_clear_armed"), _act, _actMain, GUILayout.MinWidth(0f)))
            {
                int id = t.Id;
                _pending = () => TerritoryClient.Send(RequestOp.SetHolder, PanelMath.ClearHolderRequest(id), id);
            }
            GUI.enabled = was && t.IsCapturable;
            GUILayout.Label(opsWhy ?? L("ts_panel_holder_hint"), _hint);
            GUI.enabled = was;
        }

        private static void DrawEditingBanner()
        {
            GUILayout.BeginHorizontal();
            if (_editing == null)
            {
                GUILayout.Label(L("ts_panel_banner_next"), _head);
                GUILayout.FlexibleSpace();
            }
            else
            {
                Territory shown = EditingLive ?? _editing;
                string ground = shown.PartCount > 1 ? L("ts_panel_n_parts", shown.PartCount.ToString(CultureInfo.InvariantCulture)) : shown.Shape.Describe(TSLocalization.L);
                GUILayout.Label(L("ts_panel_banner_editing", _editing.Id.ToString(CultureInfo.InvariantCulture), ground), _head, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
                GUILayout.Space(Gap);
                string back = L("ts_panel_back_new");
                if (GUILayout.Button(new GUIContent(back, L("ts_panel_back_new_tip")), _btn, GUILayout.Width(BtnW(_btn, back, 130f))))
                    _pending = EndEdit;
            }
            GUILayout.EndHorizontal();
            if (_editing != null && EditingLive == null)
                GUILayout.Label(L("ts_panel_ops_gone"), _hint);
            GUILayout.Space(GiltFrameTheme.S(4f));
        }

        private static void ResetDraft()
        {
            NewDraft = FreshDraft();
            _pickerOpen = false;
            _pickNote = "";
        }

        private static void DrawRuleActions()
        {
            // How many territories sit inside this one decides how Delete is offered: with any, it says what happens to them,
            // and a second button takes them along (0.4.0). Counted from the list, which only changes between frames.
            int id = _editing != null ? _editing.Id : 0;
            int inside = _editing != null ? Inheritance.Descendants(TerritoryIndex.All, id).Count : 0;

            GUILayout.BeginHorizontal();
            if (_editing == null)
            {
                if (GUILayout.Button(L("ts_panel_mark_hammer"), _actMain, GUILayout.MinWidth(0f))) _pending = StartNewTerritory;
                GUILayout.Space(Gap);
                if (GUILayout.Button(L("ts_panel_reset_rules"), _act, GUILayout.MinWidth(0f))) _pending = ResetDraft;
            }
            else
            {
                if (GUILayout.Button(L("ts_panel_save"), _actMain, GUILayout.MinWidth(0f)))
                {
                    Territory send = _editing.Clone();
                    _pending = () => TerritoryClient.Send(RequestOp.Update, send, send.Id);
                }
                GUILayout.Space(Gap);
                // Greyed once the territory has gone from the server (deleted, or joined into another while this
                // stayed open): a move armed for it could only be refused. Greyed, not hidden (LAYOUT DISCIPLINE).
                bool was = GUI.enabled;
                GUI.enabled = was && EditingLive != null;
                if (GUILayout.Button(L("ts_panel_move_reshape"), _act, GUILayout.MinWidth(0f)))
                {
                    // One part moves as it always did. Several: moving "the territory" would move part 1 and leave
                    // the rest behind, so the Place tab's Ground list asks which.
                    Territory shown = EditingLive ?? _editing;
                    if (shown.PartCount > 1)
                    {
                        _pending = () =>
                        {
                            _tab = Tab.Place;
                            _scroll = Vector2.zero;
                        };
                    }
                    else
                    {
                        _pending = () => StartMovePart(shown, 0);
                    }
                }
                GUI.enabled = was;

                // A territory with nothing inside it keeps its Delete in this row, as ever.
                if (inside == 0)
                {
                    GUILayout.Space(Gap);
                    if (ConfirmButton($"delete {id}", L("ts_panel_delete"), L("ts_panel_click_delete"), _act, _actMain, GUILayout.MinWidth(0f)))
                    {
                        _pending = () =>
                        {
                            TerritoryClient.Send(RequestOp.Delete, null, id);
                            EndEdit();
                        };
                    }
                }
            }
            GUILayout.EndHorizontal();

            // With territories inside, both deletions get a row of their own, so each face can say what it does. The plain
            // one leaves them standing, each with the rules it had, one level up (the server's Delete); the other removes the
            // whole tree (DeleteTree).
            if (_editing != null && inside > 0)
            {
                if (ConfirmButton($"delete {id}", PanelMath.DeleteKeepsLabel(inside, TSLocalization.L), L("ts_panel_click_delete"), _act, _actMain, GUILayout.MinWidth(0f)))
                {
                    _pending = () =>
                    {
                        TerritoryClient.Send(RequestOp.Delete, null, id);
                        EndEdit();
                    };
                }
                if (ConfirmButton($"delete tree {id}", L("ts_panel_delete_tree", inside.ToString(CultureInfo.InvariantCulture)), L("ts_panel_delete_tree_armed", (inside + 1).ToString(CultureInfo.InvariantCulture)), _act, _actMain, GUILayout.MinWidth(0f)))
                {
                    _pending = () =>
                    {
                        TerritoryClient.Send(RequestOp.DeleteTree, null, id);
                        EndEdit();
                    };
                }
            }

            if (_editing == null)
                GUILayout.Label(L("ts_panel_actions_draft_hint"), _hint);
            else
                GUILayout.Label(L("ts_panel_actions_edit_hint")
                    + (inside > 0 ? " " + (inside == 1 ? L("ts_panel_actions_inside_one") : L("ts_panel_actions_inside_many", inside.ToString(CultureInfo.InvariantCulture))) : ""), _hint);
        }

        // ─────────────────────────────────────────────────────────────
        // MEMBERS - admins
        // ─────────────────────────────────────────────────────────────

        private static void DrawMembers()
        {
            Territory t = Target;
            DrawEditingBanner();

            // 0.4.0: whose people these are. Followed, the owner and members below are the parent's (the copy holds them, kept
            // current by Resync), shown and greyed - never hidden - until the admin sets the territory's own list. A draft
            // marked inside whatever it lands in has no parent's list to show yet, and says so instead of showing an empty one.
            Mark people = Mark.Of(t, TerritoryFollow.People);
            if (people.Shown) DrawPeople(t, people);
            bool followed = people.Follows;
            bool unknown = people.Unknown;

            GUILayout.BeginHorizontal();
            GUILayout.Label(L("ts_panel_card_owner", unknown ? L("ts_panel_mark_follows") : t.OwnerId == 0L ? L("ts_panel_none") : $"{t.OwnerName} ({t.OwnerId})"), _text);
            GUILayout.FlexibleSpace();
            GUI.enabled = !followed && t.OwnerId != 0L;
            string clearOwner = L("ts_panel_clear_owner");
            if (GUILayout.Button(new GUIContent(clearOwner, L("ts_panel_clear_owner_tip")), _btn, GUILayout.Width(BtnW(_btn, clearOwner, 130f))))
                _pending = () => { OwnPeople(Target); Target.OwnerId = 0L; Target.OwnerName = ""; };
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Label(L("ts_panel_owner_hint"), _hint);

            Section(unknown ? L("ts_panel_sec_members_follow") : L("ts_panel_sec_members", t.Members.Count.ToString(CultureInfo.InvariantCulture)));
            if (unknown) GUILayout.Label(L("ts_panel_members_follow_hint"), _hint);
            else if (t.Members.Count == 0) GUILayout.Label(L("ts_panel_no_members"), _hint);
            foreach (TerritoryMember m in t.Members)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{m.Name}  ({m.Id})", _text);
                GUILayout.FlexibleSpace();
                GUI.enabled = !followed;
                string remove = L("ts_panel_remove");
                if (GUILayout.Button(new GUIContent(remove, L("ts_panel_remove_member_tip")), _btn, GUILayout.Width(BtnW(_btn, remove, 100f))))
                {
                    long id = m.Id;
                    _pending = () => { OwnPeople(Target); Target.Members.RemoveAll(x => x.Id == id); };
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            Section(L("ts_panel_sec_online"));
            List<TerritoryMember> online = TerritoryClient.OnlinePlayers;
            if (online.Count == 0) GUILayout.Label(L("ts_panel_online_none"), _hint);
            foreach (TerritoryMember p in online)
            {
                bool isOwner = p.Id == t.OwnerId;
                bool isMember = t.Members.Exists(x => x.Id == p.Id);
                GUILayout.BeginHorizontal();
                GUILayout.Label(p.Name + (isOwner ? "  " + L("ts_panel_suffix_owner") : isMember ? "  " + L("ts_panel_suffix_member") : ""), _text);
                GUILayout.FlexibleSpace();
                GUI.enabled = !followed && !isOwner;
                string makeOwner = L("ts_panel_make_owner");
                if (GUILayout.Button(new GUIContent(makeOwner, L("ts_panel_make_owner_tip")), _btn, GUILayout.Width(BtnW(_btn, makeOwner, 120f))))
                {
                    TerritoryMember pick = p;
                    _pending = () =>
                    {
                        OwnPeople(Target);
                        Target.OwnerId = pick.Id;
                        Target.OwnerName = pick.Name;
                        Target.Members.RemoveAll(x => x.Id == pick.Id);
                    };
                }
                GUI.enabled = !followed && !isOwner && !isMember;
                GUILayout.Space(Gap);
                string add = L("ts_panel_add");
                if (GUILayout.Button(new GUIContent(add, L("ts_panel_add_member_tip")), _btn, GUILayout.Width(BtnW(_btn, add, 80f))))
                {
                    TerritoryMember pick = p;
                    _pending = () => AddMember(pick.Id, pick.Name);
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            Section(L("ts_panel_sec_offline"));
            GUI.enabled = !followed;
            GUILayout.BeginHorizontal();
            string idLabel = L("ts_panel_lbl_player_id"), nameLabel = L("ts_panel_lbl_name");
            GUILayout.Label(idLabel, _text, GUILayout.Width(LblW(idLabel, 90f)));
            GUILayout.Space(Gap);
            _manualId = GUILayout.TextField(_manualId, 20, _field, GUILayout.Width(GiltFrameTheme.S(190f)));
            GUILayout.Space(Gap * 2f);
            GUILayout.Label(nameLabel, _text, GUILayout.Width(LblW(nameLabel, 60f)));
            GUILayout.Space(Gap);
            _manualName = GUILayout.TextField(_manualName, 32, _field, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
            GUILayout.Space(GiltFrameTheme.S(4f));
            if (GUILayout.Button(L("ts_panel_add_by_id"), _act, GUILayout.MinWidth(0f)))
            {
                string idText = _manualId;
                string name = _manualName;
                _pending = () =>
                {
                    if (!long.TryParse(idText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) || id == 0L)
                    {
                        Note(L("ts_panel_note_id_number"));
                        return;
                    }
                    AddMember(id, string.IsNullOrEmpty(name.Trim()) ? id.ToString(CultureInfo.InvariantCulture) : name.Trim());
                    _manualId = "";
                    _manualName = "";
                };
            }
            GUI.enabled = true;
            GUILayout.Label(L("ts_panel_id_hint"), _hint);

            if (_editing != null)
            {
                GUILayout.Space(GiltFrameTheme.S(10f));
                if (GUILayout.Button(L("ts_panel_save"), _actMain, GUILayout.MinWidth(0f)))
                {
                    Territory send = _editing.Clone();
                    _pending = () => TerritoryClient.Send(RequestOp.Update, send, send.Id);
                }
            }
        }

        /// <summary>
        /// The top of the Members tab for a territory that has a parent: whose people these are, the marks column's cell for
        /// them, and the move from one to the other. Followed, "Set its own list" copies the parent's owner and members in
        /// and makes them the territory's own. Own, "Follow" takes the parent's again - which drops this list, so it is
        /// click-twice, as the mark is.
        /// </summary>
        private static void DrawPeople(Territory t, Mark people)
        {
            Territory parent = ParentRecord(t);
            bool follows = people.Follows;

            GUILayout.BeginHorizontal();
            GUILayout.Label(PanelMath.PeopleCaption(t, parent, follows, TSLocalization.L), _head, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
            MarkCell(people, "people follow");
            GUILayout.EndHorizontal();

            if (follows)
            {
                if (GUILayout.Button(L("ts_panel_people_set_own"), _act, GUILayout.MinWidth(0f))) _pending = SetOwnPeople;
            }
            else
            {
                bool was = GUI.enabled;
                GUI.enabled = was && CanPull(t);
                if (ConfirmButton("people follow", L("ts_panel_people_follow_btn", PanelMath.ParentName(t, parent, TSLocalization.L)), L("ts_panel_people_follow_armed"), _act, _actMain, GUILayout.MinWidth(0f)))
                {
                    Mark pull = people;
                    _pending = () => PullMark(pull);
                }
                GUI.enabled = was;
            }
            GUILayout.Label(PanelMath.PeopleHint(t, parent, follows, TSLocalization.L), _hint);
            GUILayout.Space(GiltFrameTheme.S(4f));
        }

        /// <summary>Copies the parent's owner and members into the territory and makes them its own.</summary>
        private static void SetOwnPeople()
        {
            Territory t = Target;
            Territory source = PullSource(t);
            if (source != null) Inheritance.Pull(t, source, TerritoryFollow.People);
            OwnPeople(t);
        }

        /// <summary>Whoever changes the owner or the members first makes them the territory's own (a followed list is not the territory's to edit).</summary>
        private static void OwnPeople(Territory t) => Inheritance.Own(t, TerritoryFollow.People);

        private static void AddMember(long id, string name)
        {
            Territory t = Target;
            if (id == 0L || id == t.OwnerId || t.Members.Exists(x => x.Id == id)) return;
            if (t.Members.Count >= Territory.MaxMembers)
            {
                Note(L("ts_panel_note_max_members", Territory.MaxMembers.ToString(CultureInfo.InvariantCulture)));
                return;
            }
            OwnPeople(t);
            t.Members.Add(new TerritoryMember(id, Territory.CleanName(name, 32)));
        }

        // ─────────────────────────────────────────────────────────────
        // PLACE - admins
        // ─────────────────────────────────────────────────────────────

        private static void DrawPlace()
        {
            DrawArmedLine();
            GUILayout.Space(GiltFrameTheme.S(8f));

            if (_editing != null) DrawPlaceEditing();
            else DrawPlaceNew();

            GUILayout.Space(GiltFrameTheme.S(12f));
            GUILayout.Label(L("ts_panel_place_console"), _hint);
        }

        /// <summary>What the next placement will do - always drawn, so the tab never jumps when it is armed or disarmed.</summary>
        private static void DrawArmedLine()
        {
            string action = ArmedActionIn(TSLocalization.L);
            bool armed = action != null;

            GUILayout.BeginHorizontal();
            GUILayout.Label(armed ? L("ts_panel_armed") : L("ts_panel_not_armed"), armed ? _head : _key);
            GUILayout.FlexibleSpace();
            bool was = GUI.enabled;
            GUI.enabled = was && armed;
            string cancel = L("ts_panel_cancel");
            if (GUILayout.Button(new GUIContent(cancel, L("ts_panel_cancel_tip")), _btn, GUILayout.Width(BtnW(_btn, cancel, 100f)))) _pending = Disarm;
            GUI.enabled = was;
            GUILayout.EndHorizontal();

            string text = armed ? L("ts_panel_next_action", action)
                : _editing == null ? L("ts_panel_next_new", PanelMath.PlacedWhere(NewDraft, ParentRecord(NewDraft), TSLocalization.L))
                : L("ts_panel_next_other", _editing.Id.ToString(CultureInfo.InvariantCulture));
            GUILayout.Label(text, armed ? _wrap : _hint);
        }

        private static void DrawPlaceNew()
        {
            GUILayout.Label(L("ts_panel_hammer_head"), _head);
            GUILayout.Label(L("ts_panel_hammer_hint"), _hint);
            bool was = GUI.enabled;
            GUI.enabled = was && InfinityHammerBridge.Installed;
            if (GUILayout.Button(L("ts_panel_hammer_pick"), _actMain, GUILayout.MinWidth(0f))) _pending = StartNewTerritory;
            GUI.enabled = was;
            if (!InfinityHammerBridge.Installed) GUILayout.Label(L("ts_panel_ih_missing"), _hint);

            GUILayout.Space(GiltFrameTheme.S(8f));
            GUILayout.Label(L("ts_panel_fix_hint"), _hint);
            DrawToolButtons(withCombine: true);
            GUILayout.Label(L("ts_panel_remove_hint"), _hint);
            GUILayout.Label(L("ts_panel_combine_hint", Commands.CombineSeconds.ToString("0", CultureInfo.InvariantCulture)), _hint);

            GUILayout.Space(GiltFrameTheme.S(12f));
            GUILayout.Label(L("ts_panel_nohammer_head"), _head);
            HereRadius = Stepper(L("ts_panel_lbl_radius"), HereRadius, 5f, 5f, Mathf.Max(5f, TSConfig.MaxHalfExtent.Value), "0 m", L("ts_panel_radius_hint"));
            string circle = AddPartTo != 0 ? L("ts_panel_circle_add_to", Named(AddPartTo))
                : ReshapeId != 0 ? L("ts_panel_circle_move", ArmedPartName())
                : L("ts_panel_circle_mark");
            // Greyed while the armed move's part has changed: it would move nothing. MinWidth 0, because the face
            // can carry a territory's name, and a long one is clipped rather than widening the tab (LAYOUT, below).
            GUI.enabled = was && !ArmedPartChanged;
            if (GUILayout.Button(circle, _act, GUILayout.MinWidth(0f))) _pending = PlaceCircleHere;
            GUI.enabled = was;

            // The Ground section belongs to a territory being edited; drawn here all the same, empty, so it is
            // found - and so this tab has the same sections whatever is being edited.
            Section(L("ts_panel_sec_ground"));
            GUILayout.Label(L("ts_panel_ground_hint_draft"), _hint);
        }

        private static void DrawPlaceEditing()
        {
            Territory live = EditingLive;
            Territory shown = live ?? _editing;
            int maxParts = Mathf.Max(1, TSConfig.MaxParts.Value);
            bool was = GUI.enabled;

            // GROUND
            Section(L("ts_panel_sec_ground"));
            int parts = shown.PartCount;
            if (live == null) GUILayout.Label(L("ts_panel_ops_gone"), _hint);
            else if (parts == 1) GUILayout.Label(L("ts_panel_ground_one_hint"), _hint);
            else GUILayout.Label(L("ts_panel_ground_many_hint", parts.ToString(CultureInfo.InvariantCulture)), _hint);

            GUI.enabled = was && live != null;
            for (int i = 0; i < parts; i++) DrawPartRow(shown, i);

            GUILayout.Space(GiltFrameTheme.S(4f));
            bool room = parts < maxParts;
            GUI.enabled = was && live != null && room && InfinityHammerBridge.Installed;
            if (GUILayout.Button(L("ts_panel_add_ground"), _act, GUILayout.MinWidth(0f))) _pending = () => StartAddGround(shown);

            GUI.enabled = was && live != null;
            HereRadius = Stepper(L("ts_panel_lbl_radius"), HereRadius, 5f, 5f, Mathf.Max(5f, TSConfig.MaxHalfExtent.Value), "0 m", null);
            // The one circle button here follows the arming, as "Mark a circle here" does: while Move is armed for
            // one of these parts (the hammer out, the panel opened again), it moves that part to where you stand -
            // greyed once that part has changed, as it would move nothing; otherwise it adds a part. MinWidth 0
            // as there: the face can carry the name.
            bool moving = ReshapeId == shown.Id;
            GUI.enabled = was && live != null && (moving ? !ArmedPartChanged : room);
            if (GUILayout.Button(moving ? L("ts_panel_circle_move", ArmedPartName()) : L("ts_panel_add_circle"), _act, GUILayout.MinWidth(0f)))
            {
                int id = shown.Id;
                _pending = moving ? (Action)PlaceCircleHere : () => AddCircleHere(id);
            }
            GUI.enabled = was;
            GUILayout.Label(room
                ? L("ts_panel_ground_add_hint")
                : L("ts_panel_ground_max_hint", maxParts.ToString(CultureInfo.InvariantCulture)), _hint);
            GUILayout.Label(L("ts_panel_part_buttons_hint"), _hint);

            // COMBINE
            Section(L("ts_panel_sec_combine"));
            GUILayout.Label(maxParts < 2
                ? L("ts_panel_combine_off")
                : L("ts_panel_combine_help"), _hint);
            if (live != null)
            {
                List<Neighbour> near = NeighboursOf(live);
                int count = Math.Min(near.Count, NeighboursShown);
                if (near.Count == 0) GUILayout.Label(L("ts_panel_no_neighbours"), _hint);
                for (int i = 0; i < count; i++) DrawNeighbour(live, near[i], maxParts);
                if (near.Count > count)
                    GUILayout.Label(L("ts_panel_more_neighbours", (near.Count - count).ToString(CultureInfo.InvariantCulture)), _hint);
            }
            GUILayout.Space(GiltFrameTheme.S(4f));
            GUI.enabled = was && InfinityHammerBridge.Installed && maxParts > 1;
            if (GUILayout.Button(L("ts_panel_hammer_combine"), _act, GUILayout.MinWidth(0f))) _pending = StartCombineTool;
            GUI.enabled = was;
            GUILayout.Label(L("ts_panel_combine_place_hint", Commands.CombineSeconds.ToString("0", CultureInfo.InvariantCulture)), _hint);

            // THE OTHER TOOLS
            Section(L("ts_panel_sec_more_tools"));
            DrawToolButtons(withCombine: false);
            GUILayout.Label(L("ts_panel_remove_hint"), _hint);
            if (!InfinityHammerBridge.Installed) GUILayout.Label(L("ts_panel_ih_missing"), _hint);
        }

        /// <summary>"Part 2 - 20 x 60 m at (x, z)"  [Move] [Split off] [Remove], lit when it is the part the admin was found in.</summary>
        private static void DrawPartRow(Territory t, int i)
        {
            TerritoryShape part = t.GetPart(i);
            bool lit = _hasHighlight && _highlightFor == t.Id && part.SameAs(_highlight);
            bool several = t.PartCount > 1;
            bool was = GUI.enabled;

            GUILayout.BeginHorizontal(lit ? _rowLit : _rowPlain);
            GUILayout.Label(L("ts_panel_part_row", (i + 1).ToString(CultureInfo.InvariantCulture), PanelMath.PartSummary(part, TSLocalization.L)), lit ? _partLit : _part, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
            GUILayout.Space(Gap);

            GUI.enabled = was && InfinityHammerBridge.Installed;
            string move = L("ts_panel_move");
            if (GUILayout.Button(move, _btn, GUILayout.Width(BtnW(_btn, move, 70f))))
            {
                Territory pick = t;
                int index = i;
                _pending = () => StartMovePart(pick, index);
            }

            // Split off and Remove name the part by this row's number, so they carry the revision of the record the
            // rows were counted from (t is the server's record: the rows are greyed without one). Resetting the
            // click-twice key when a new record arrives covers only a record that lands between the two clicks; a
            // removal still on its way, or a second admin's, can renumber the parts under a request already sent,
            // and the server then refuses it rather than take whichever part has this number now.
            GUILayout.Space(Gap);
            GUI.enabled = was && several;
            if (ConfirmButton($"split {t.Id} {i}", L("ts_panel_split_off"), L("ts_panel_click_again"), _btn, _btnOn, GUILayout.Width(ConfirmW(_btn, L("ts_panel_split_off"), L("ts_panel_click_again"), 100f))))
            {
                int id = t.Id, index = i, seen = t.Revision;
                _pending = () => TerritoryClient.Send(RequestOp.SplitPart, null, id, part: index, baseRevision: seen);
            }

            GUILayout.Space(Gap);
            if (ConfirmButton($"remove {t.Id} {i}", L("ts_panel_remove"), L("ts_panel_click_again"), _btn, _btnOn, GUILayout.Width(ConfirmW(_btn, L("ts_panel_remove"), L("ts_panel_click_again"), 100f))))
            {
                int id = t.Id, index = i, seen = t.Revision;
                _pending = () => TerritoryClient.Send(RequestOp.RemovePart, null, id, part: index, baseRevision: seen);
            }
            GUI.enabled = was;
            GUILayout.EndHorizontal();
        }

        private static void DrawNeighbour(Territory live, Neighbour n, int maxParts)
        {
            Territory other = n.Territory;
            int together = live.PartCount + other.PartCount;
            // A territory and one inside it cannot be combined (the server says so, naming Inside on the Rules tab): greyed here, with
            // the reason under the row, rather than a click-twice that comes back refused.
            string unrelated = TerritoryEdits.CombineRefusal(TerritoryIndex.All, live, other);
            bool was = GUI.enabled;

            GUILayout.BeginHorizontal();
            Swatch(other.Color);
            GUILayout.Space(Gap);
            GUILayout.Label(other.NameFor(TSLocalization.L), _head, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
            GUILayout.Space(Gap);
            string where = PanelMath.Where(n.Gap, TSLocalization.L);
            GUILayout.Label(where, _key, GUILayout.Width(LblW(where, 110f)));
            GUILayout.Space(Gap);
            GUI.enabled = was && together <= maxParts && unrelated == null;
            if (ConfirmButton($"join {live.Id} {other.Id}", L("ts_panel_join_into"), L("ts_panel_click_again"), _btn, _btnOn, GUILayout.Width(ConfirmW(_btn, L("ts_panel_join_into"), L("ts_panel_click_again"), 130f))))
            {
                int into = live.Id, from = other.Id;
                _pending = () => TerritoryClient.Send(RequestOp.Combine, null, into, from);
            }
            GUI.enabled = was;
            GUILayout.EndHorizontal();

            string line = PanelMath.AllLine(other, null, DateTime.UtcNow.Ticks, TSConfig.CaptureLockMinutes.Value, TSLocalization.L);
            if (together > maxParts && maxParts > 1) line += " - " + L("ts_panel_together", together.ToString(CultureInfo.InvariantCulture), maxParts.ToString(CultureInfo.InvariantCulture));
            if (unrelated != null) line += " - " + TSLocalization.FromWire(unrelated);   // the server's own sentence, worded in this player's language
            GUILayout.Label(line, _hintCard);
            GUILayout.Space(GiltFrameTheme.S(4f));
        }

        /// <summary>Remove / edit (and, for the draft, combine): the hammer tools that aim at a territory already marked.</summary>
        private static void DrawToolButtons(bool withCombine)
        {
            bool was = GUI.enabled;
            GUI.enabled = was && InfinityHammerBridge.Installed;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(L("ts_panel_hammer_remove"), _act, GUILayout.MinWidth(0f))) _pending = StartRemoveTool;
            GUILayout.Space(Gap);
            if (GUILayout.Button(L("ts_panel_hammer_edit"), _act, GUILayout.MinWidth(0f))) _pending = StartEditTool;
            GUILayout.EndHorizontal();

            if (withCombine)
            {
                GUI.enabled = was && InfinityHammerBridge.Installed && TSConfig.MaxParts.Value > 1;
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(L("ts_panel_hammer_combine"), _act, GUILayout.MinWidth(0f))) _pending = StartCombineTool;
                GUILayout.EndHorizontal();
            }
            GUI.enabled = was;
        }

        // ─────────────────────────────────────────────────────────────
        // THE COMBINE LIST - measured when the list or the territory changes, never per frame
        // ─────────────────────────────────────────────────────────────

        private struct Neighbour
        {
            public Territory Territory;

            /// <summary>Metres between the two grounds; 0 or less where they meet or overlap.</summary>
            public float Gap;
        }

        private const int NeighboursShown = 8;
        private static readonly List<Neighbour> _neighbours = new List<Neighbour>();
        private static int _neighboursOf;
        private static int _neighboursRevision = -1;

        /// <summary>
        /// Every other territory, nearest first, measured from this one's whole ground. Every part against every
        /// part is too much to redo 60 times a second on a big server, and redoing it only at a Layout event
        /// means the event after it draws exactly the rows the layout counted (LAYOUT DISCIPLINE).
        /// </summary>
        private static List<Neighbour> NeighboursOf(Territory live)
        {
            bool stale = _neighboursOf != live.Id || _neighboursRevision != TerritoryIndex.LocalRevision;
            if (stale && Event.current != null && Event.current.type == EventType.Layout)
            {
                _neighbours.Clear();
                TerritoryGround ground = live.Ground;
                foreach (Territory t in TerritoryIndex.All)
                    if (t.Id != live.Id) _neighbours.Add(new Neighbour { Territory = t, Gap = PanelMath.Gap(ground, t.Ground) });
                _neighbours.Sort((a, b) => a.Gap != b.Gap ? a.Gap.CompareTo(b.Gap) : a.Territory.Id.CompareTo(b.Territory.Id));
                _neighboursOf = live.Id;
                _neighboursRevision = TerritoryIndex.LocalRevision;
            }
            return _neighbours;
        }

        // ─────────────────────────────────────────────────────────────
        // THE HAMMER - arm, pick up the tool, get out of the way
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Puts the Territory tool on the hammer for whatever is armed and closes the panel. When the tool cannot be
        /// had, nothing stays armed: an arming the admin did not see through would take over a later terr_here.
        /// </summary>
        private static void StartHammer(string centreMessage)
        {
            if (!InfinityHammerBridge.SelectPlace(out string why))
            {
                Disarm();
                Note(PanelMath.HammerWhy(why, TSLocalization.L));
                return;
            }
            Close();
            MessageHud.instance?.ShowMessage(MessageHud.MessageType.Center, centreMessage);
        }

        private static void StartNewTerritory()
        {
            Disarm();
            StartHammer(L("ts_panel_msg_place_new"));
        }

        private static void StartMovePart(Territory t, int part)
        {
            Territory live = TerritoryIndex.Find(t.Id) ?? t;
            if (part < 0 || part >= live.PartCount) return;
            ArmReshape(live, part);
            StartHammer(live.PartCount > 1
                ? L("ts_panel_msg_move_part", (part + 1).ToString(CultureInfo.InvariantCulture), live.NameFor(TSLocalization.L))
                : L("ts_panel_msg_move", live.NameFor(TSLocalization.L)));
        }

        private static void StartAddGround(Territory t)
        {
            // Says "each", not "the": this arming outlasts a placement (SubmitPlacement), and the admin must know
            // to end it before the tool marks new territories again.
            ArmAddPart(t);
            StartHammer(L("ts_panel_msg_add_ground", t.NameFor(TSLocalization.L)));
        }

        private static void StartRemoveTool()
        {
            if (!InfinityHammerBridge.SelectRemove(out string why))
            {
                Note(PanelMath.HammerWhy(why, TSLocalization.L));
                return;
            }
            Close();
            MessageHud.instance?.ShowMessage(MessageHud.MessageType.Center, L("ts_panel_msg_remove"));
        }

        private static void StartEditTool()
        {
            if (!InfinityHammerBridge.SelectEdit(out string why))
            {
                Note(PanelMath.HammerWhy(why, TSLocalization.L));
                return;
            }
            Close();
            MessageHud.instance?.ShowMessage(MessageHud.MessageType.Center, L("ts_panel_msg_edit"));
        }

        private static void StartCombineTool()
        {
            if (!InfinityHammerBridge.SelectCombine(out string why))
            {
                Note(PanelMath.HammerWhy(why, TSLocalization.L));
                return;
            }
            Close();
            MessageHud.instance?.ShowMessage(MessageHud.MessageType.Center, L("ts_panel_msg_combine"));
        }

        /// <summary>The 'Territory edit' hammer tool's landing: the panel, open on that territory's rules.</summary>
        /// <param name="part">The part the tool was placed in, lit in the Place tab's Ground list; -1 for none.</param>
        internal static void OpenEditing(Territory t, int part = -1)
        {
            if (Player.m_localPlayer == null || t == null) return;
            if (!IsOpen) Open();
            BeginEdit(t, part);
        }

        // ─────────────────────────────────────────────────────────────
        // SHARED
        // ─────────────────────────────────────────────────────────────

        private static string _wireFrom, _wireShown;
        private static int _wireWords = -1;

        /// <summary>The server's English answer in this player's language, made once per answer and language (the status line asks every frame).</summary>
        private static string WireAnswer(string english)
        {
            if (english != _wireFrom || _wireWords != TSLocalization.Generation)
            {
                _wireFrom = english;
                _wireWords = TSLocalization.Generation;
                _wireShown = TSLocalization.FromWire(english);
            }
            return _wireShown;
        }

        private static void DrawStatus()
        {
            float now = Time.realtimeSinceStartup;
            string text = null;
            if (now - _localNoteAt < 12f) text = _localNote;
            else if (now - TerritoryClient.LastResultAt < 20f)
            {
                // The server answers in English; this game words the answer in its player's language (Net/WireText.cs, TSLocalization.FromWire).
                string answer = WireAnswer(TerritoryClient.LastResult);
                text = TerritoryClient.LastResultOk ? answer : L("ts_panel_refused", answer);
            }

            GUILayout.Label(text ?? " ", _status);
        }

        private static void Section(string title)
        {
            GUILayout.Space(GiltFrameTheme.S(10f));
            GUILayout.Label(title, GiltFrameTheme.SubTitle);
        }

        // CLICK TWICE: Delete, Split off, Remove and Join act on the second click within ConfirmWindow; the first
        // only arms the button, which says so on its face. One key names the button and what it acts on, so a
        // second click on a different part or territory arms that one instead of firing.
        private const float ConfirmWindow = 4f;
        private static string _confirmKey = "";
        private static float _confirmAt = -1000f;

        private static bool ConfirmButton(string key, string label, string armedLabel, GUIStyle style, GUIStyle armedStyle, params GUILayoutOption[] options)
        {
            bool armed = _confirmKey == key && Time.realtimeSinceStartup - _confirmAt < ConfirmWindow;
            if (!GUILayout.Button(armed ? armedLabel : label, armed ? armedStyle : style, options)) return false;
            if (armed)
            {
                _confirmKey = "";
                return true;
            }
            _confirmKey = key;
            _confirmAt = Time.realtimeSinceStartup;
            return false;
        }

        /// <summary>[ON/off] Label, with its hint beneath the label - and, on a territory with a parent, the marks column at the right.</summary>
        /// <param name="lockedWhy">
        /// 0.7.0: a rule an outpost can never carry. Not null, the row is greyed and reads "off", the marks cell is greyed, and the hint line says why
        /// instead of what the rule does: the same controls whatever the territory is (LAYOUT DISCIPLINE), only their state and words change.
        /// </param>
        private static void Flag(Territory t, TerritoryFlags flag, string label, string hint, string lockedWhy = null)
        {
            Mark mark = Mark.Of(t, flag);
            bool locked = lockedWhy != null;
            bool on = !locked && t.Has(flag);
            bool was = GUI.enabled;
            GUI.enabled = was && !locked;
            GUILayout.BeginHorizontal();
            if (RuleButton(on, locked ? default : mark)) ToggleRule(t, flag);   // PanelMath.ToggleRule: own, switch, and the rules that need it cleaned
            GUILayout.Space(Gap);
            RowLabel(label, mark);
            MarkCell(mark, locked: locked);
            GUILayout.EndHorizontal();
            string shown = locked ? lockedWhy : hint;
            if (shown != null) GUILayout.Label(shown, _hintFlag);
            GUI.enabled = was;
        }

        /// <summary>
        /// A flag that only means something while another is on - the runic barrier under No monster spawns, the
        /// visitors option under the barrier. <paramref name="depth"/> steps of FlagW + Gap in: its button starts
        /// under its parent's label and its own label and hint one step further, so the column lands on the same x
        /// in every row, as an indented Stepper's does. Greyed, never hidden, while <paramref name="applies"/> is
        /// false (LAYOUT DISCIPLINE): the set of controls is the same whatever the flags say. Cleared by the rule at
        /// the click, not left for the server, so a greyed row always reads "off".
        /// </summary>
        private static void SubFlag(Territory t, TerritoryFlags flag, bool applies, int depth, string label, string hint, string lockedWhy = null)
        {
            Mark mark = Mark.Of(t, flag);
            bool locked = lockedWhy != null;   // 0.7.0: see Flag
            bool was = GUI.enabled;
            GUI.enabled = was && applies && !locked;
            bool on = applies && !locked && t.Has(flag);
            GUILayout.BeginHorizontal();
            GUILayout.Space(depth * (FlagW + Gap));
            if (RuleButton(on, locked ? default : mark)) ToggleRule(t, flag);
            GUILayout.Space(Gap);
            RowLabel(label, mark);
            MarkCell(mark, locked: locked);
            GUILayout.EndHorizontal();
            GUILayout.Label(locked ? lockedWhy : hint, depth == 1 ? _hintSub : _hintSubSub);
            GUI.enabled = was;
        }

        private static void PvPButton(Territory t, PvPRule rule, string label, Mark mark, float width, bool locked)
        {
            // None is lit while the rule follows a parent that is not known yet: any lit one would be a value nobody has.
            // 0.7.0: on an outpost the row is locked on Forced on - lit, and all three greyed - whatever the copy says.
            bool lit = locked ? rule == PvPRule.ForcedOn : t.PvP == rule && !mark.Unknown;
            bool was = GUI.enabled;
            GUI.enabled = was && !locked;
            if (GUILayout.Button(label, lit ? _btnOnTight : _btnTight, GUILayout.Width(width)))
            {
                Touch(mark);
                t.PvP = rule;
            }
            GUI.enabled = was;
        }

        /// <summary>
        /// PvP: label, three choices, marks column. The three share what is left of the row (PanelMath.FitWidths), which at
        /// 130 each was a little more than the scroll view had once the marks column joined it - and, at the smallest text
        /// scale, more than it had without.
        /// </summary>
        private static void DrawPvP(Territory t)
        {
            Mark mark = Mark.Of(t, TerritoryFollow.PvP);
            bool locked = t.IsCapturable || t.IsDuel;   // 0.7.0: an outpost is always a war zone; 0.7.1: so is duel ground
            float room = _contentW - (LabelW + 3f * Gap + (mark.Shown ? Gap + MarkW : 0f));
            float[] w = PanelMath.FitWidths(room, GiltFrameTheme.S(130f), _pvpMins);

            GUILayout.BeginHorizontal();
            GUILayout.Label(L("ts_panel_lbl_pvp"), _text, GUILayout.Width(LabelW));
            GUILayout.Space(Gap);
            PvPButton(t, PvPRule.Unchanged, PvPChoose, mark, w[0], locked);
            GUILayout.Space(Gap);
            PvPButton(t, PvPRule.ForcedOff, PvPOff, mark, w[1], locked);
            GUILayout.Space(Gap);
            PvPButton(t, PvPRule.ForcedOn, PvPOn, mark, w[2], locked);
            GUILayout.FlexibleSpace();
            MarkCell(mark, locked: locked);
            GUILayout.EndHorizontal();
        }

        // The three faces of the PvP row (and of the world's): words, so they follow the language like every other.
        private static string PvPChoose => L("ts_panel_pvp_choose");
        private static string PvPOff => L("ts_panel_pvp_off");
        private static string PvPOn => L("ts_panel_pvp_on");

        /// <summary>
        /// Label [-] value [+]. The label fills the label column, so every stepper's buttons line up with the
        /// Colour and PvP rows; an indented one (a flag's sub-setting) starts its label under the flag's label.
        /// </summary>
        private static float Stepper(string label, float value, float step, float min, float max, string format, string hint, bool indent = false, Mark mark = default)
        {
            float lead = indent ? FlagW + Gap : 0f;
            GUILayout.BeginHorizontal();
            if (indent) GUILayout.Space(lead);
            GUILayout.Label(label, _text, GUILayout.Width(LabelW - lead));
            GUILayout.Space(Gap);
            if (GUILayout.Button(new GUIContent("-", L("ts_panel_stepper_less")), _btn, GUILayout.Width(NudgeW)))
            {
                Touch(mark);
                value -= step;
            }
            // A number that follows a parent nobody knows yet is not shown: it would be a guess.
            GUILayout.Label(mark.Unknown ? MarkFollowsWord : value.ToString(format, CultureInfo.InvariantCulture), _number, GUILayout.Width(ValueW));
            if (GUILayout.Button(new GUIContent("+", L("ts_panel_stepper_more")), _btn, GUILayout.Width(NudgeW)))
            {
                Touch(mark);
                value += step;
            }
            GUILayout.FlexibleSpace();
            MarkCell(mark);
            GUILayout.EndHorizontal();
            if (hint != null) GUILayout.Label(hint, indent ? _hintFlag : _hint);
            return Mathf.Clamp(Mathf.Round(value / step) * step, min, max);
        }

        /// <summary>A text field under a flag, starting where the flag's label does - and, with a parent, ending at the marks column.</summary>
        private static string IndentedField(string value, Mark mark = default)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Space(FlagW + Gap);
            // Followed from a parent nobody knows yet, the field is empty and says so over itself: no text is shown that is not
            // in force. Typing in it makes the text the territory's own, the first character included. It stays a text field
            // either way, so the controls (and keyboard focus) are the same whether the text follows or not.
            string shown = mark.Unknown ? "" : value ?? "";
            // MinWidth 0: a text field's least width is its text's, so 160 typed characters would push the row past the panel -
            // and the marks column off its edge. It takes whatever room there is and scrolls its text inside.
            string text = GUILayout.TextField(shown, Territory.MaxMessageLength, _field, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
            if (mark.Unknown && text.Length == 0) GUI.Label(GUILayoutUtility.GetLastRect(), L("ts_panel_follows_field"), _fieldHint);
            bool edited = text != shown;
            if (edited) Touch(mark);
            MarkCell(mark);
            GUILayout.EndHorizontal();
            return edited ? text : value ?? "";
        }

        /// <summary>A colour dot, centred on the row it sits in.</summary>
        private static void Swatch(Color32 c)
        {
            Rect r = GUILayoutUtility.GetRect(SwatchW, RowH, _text, GUILayout.Width(SwatchW));
            GiltFrameTheme.DrawDot(new Rect(r.x, r.y + (r.height - SwatchW) * 0.5f, SwatchW, SwatchW), c);
        }

        // ─────────────────────────────────────────────────────────────
        // INSIDE AND THE FOLLOW MARKS (0.4.0) - where the territory sits, and which settings are the parent's
        // ─────────────────────────────────────────────────────────────

        /// <summary>One setting row's place in the marks: the copy being edited, and the rule or group the row stands for.</summary>
        private struct Mark
        {
            public Territory T;
            public TerritoryFlags Rule;
            public TerritoryFollow Group;

            public static Mark Of(Territory t, TerritoryFlags rule) => new Mark { T = t, Rule = rule };

            public static Mark Of(Territory t, TerritoryFollow group) => new Mark { T = t, Group = group };

            /// <summary>The marks column is drawn on this row: the territory has a parent, or (a draft) will be given one.</summary>
            public bool Shown => PanelMath.HasMarks(T);

            public bool Follows => Rule != TerritoryFlags.None ? PanelMath.FollowsRule(T, Rule) : Group != TerritoryFollow.None && PanelMath.FollowsGroup(T, Group);

            /// <summary>It follows a parent nobody knows yet, so the row cannot show a value.</summary>
            public bool Unknown => Rule != TerritoryFlags.None ? PanelMath.UnknownRule(T, Rule) : Group != TerritoryFollow.None && PanelMath.UnknownGroup(T, Group);
        }

        /// <summary>Is this rule in force, as far as the panel can tell? One that follows an unknown parent may be, so what hangs on it is not greyed.</summary>
        private static bool Applies(Territory t, TerritoryFlags rule) => t.Has(rule) || PanelMath.UnknownRule(t, rule);

        private static Territory ParentRecord(Territory t) => t.ParentId > 0 ? TerritoryIndex.Find(t.ParentId) : null;

        /// <summary>
        /// Where "follow again" takes its values from: the parent's record, or - for a draft whose parent is still to be
        /// picked - a fresh draft, so what it follows reads as it would marked in open country. Null when the parent has gone.
        /// </summary>
        private static Territory PullSource(Territory t) =>
            t.ParentId > 0 ? TerritoryIndex.Find(t.ParentId) : t.ParentId < 0 ? FreshDraft() : null;

        /// <summary>PullSource, without making one: is there something to follow?</summary>
        private static bool CanPull(Territory t) => t.ParentId < 0 || (t.ParentId > 0 && TerritoryIndex.Find(t.ParentId) != null);

        /// <summary>A change to this row is about to be made: what it followed is the territory's own from now on.</summary>
        private static void Touch(Mark m)
        {
            if (!m.Shown) return;
            if (m.Rule != TerritoryFlags.None) Inheritance.Own(m.T, m.Rule);
            else if (m.Group != TerritoryFollow.None) Inheritance.Own(m.T, m.Group);
        }

        /// <summary>"Follow again": the row takes the parent's value, and goes on taking it. Run from _pending.</summary>
        private static void PullMark(Mark m)
        {
            Territory source = PullSource(m.T);
            if (source == null) return;
            if (m.Rule != TerritoryFlags.None) Inheritance.Pull(m.T, source, m.Rule);
            else if (m.Group != TerritoryFollow.None) Inheritance.Pull(m.T, source, m.Group);
        }

        /// <summary>
        /// The marks column's cell, at the right end of a row, drawn only when the territory has a parent. ONE width for every
        /// row (MarkW) and the same kind of control whether it follows or not - a button either way, "follows" a flat dim one
        /// that does nothing - so the column lands on the same x in every row and the controls after it keep their ids when
        /// a mark flips. "own" is the click that follows again; a row greyed because the rule it needs is off still offers it.
        /// </summary>
        /// <param name="confirmKey">When set, following again is click-twice under this key (a list of people is too much to drop by mistake).</param>
        /// <param name="locked">0.7.0: the setting is one an outpost cannot have a say in (its PvP, the rules it can never carry): the cell is greyed, and never clicked.</param>
        private static void MarkCell(Mark m, string confirmKey = null, bool locked = false)
        {
            if (!m.Shown) return;
            GUILayout.Space(Gap);
            bool was = GUI.enabled;
            GUI.enabled = !locked;
            if (m.Follows)
            {
                GUILayout.Button(new GUIContent(MarkFollowsWord, L("ts_panel_mark_follows_tip")), _markFollows, GUILayout.Width(MarkW));
            }
            else
            {
                GUI.enabled = !locked && CanPull(m.T);
                bool clicked = confirmKey == null
                    ? GUILayout.Button(new GUIContent(MarkOwnWord, L("ts_panel_mark_own_tip")), _markOwn, GUILayout.Width(MarkW))
                    : ConfirmButton(confirmKey, MarkOwnWord, L("ts_panel_sure"), _markOwn, _markOwn, GUILayout.Width(MarkW));
                if (clicked)
                {
                    Mark pull = m;
                    _pending = () => PullMark(pull);
                }
            }
            GUI.enabled = was;
        }

        /// <summary>
        /// A row's label. With the marks column after it the label takes all the room between (so the row reaches the right
        /// edge, where the column is) and a long one is clipped rather than pushing the column off the edge.
        /// </summary>
        private static void RowLabel(string label, Mark mark)
        {
            if (mark.Shown) GUILayout.Label(label, _text, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
            else GUILayout.Label(label, _text);
        }

        /// <summary>The ON / off button of a rule row; "follows" while the rule follows a parent nobody knows yet, so it never shows a value that may be wrong.</summary>
        private static bool RuleButton(bool on, Mark mark)
        {
            if (mark.Unknown) return GUILayout.Button(MarkFollowsWord, _btnTight, GUILayout.Width(FlagW));
            return GUILayout.Button(on ? L("ts_panel_on") : L("ts_panel_off"), on ? _btnOn : _btn, GUILayout.Width(FlagW));
        }

        /// <summary>The colour row: eight chips that share what is left after the label and the marks column.</summary>
        private static void DrawColour(Territory t)
        {
            Mark mark = Mark.Of(t, TerritoryFollow.Color);
            float room = _contentW - (LabelW + Gap + (Palette.Length - 1) * GiltFrameTheme.S(4f) + (mark.Shown ? Gap + MarkW : 0f));
            float chip = PanelMath.FitWidths(room, GiltFrameTheme.S(34f), _chipMins)[0];

            GUILayout.BeginHorizontal();
            GUILayout.Label(L("ts_panel_lbl_colour"), _text, GUILayout.Width(LabelW));
            for (int i = 0; i < Palette.Length; i++)
            {
                Color32 c = Palette[i];
                GUILayout.Space(i == 0 ? Gap : GiltFrameTheme.S(4f));
                Rect r = GUILayoutUtility.GetRect(chip, RowH, _btn, GUILayout.Width(chip));
                if (GUI.Button(r, GUIContent.none, _btn))
                {
                    Touch(mark);
                    t.Color = c;
                }
                GiltFrameTheme.DrawFill(new Rect(r.x + 5f, r.y + 5f, r.width - 10f, r.height - 10f), c);
                if (!mark.Unknown && Same(c, t.Color)) GiltFrameTheme.DrawOutline(r, GiltFrameTheme.GoldBright, 2f);
            }
            GUILayout.FlexibleSpace();
            MarkCell(mark);
            GUILayout.EndHorizontal();
        }

        // -- the copy follows its parent --

        /// <summary>PanelMath.Resync on the live list: a copy's followed settings take their parent's values as they are NOW.</summary>
        private static void Resync(Territory t) => PanelMath.Resync(t, TerritoryIndex.Find, FreshDraft());

        private static void ToggleRule(Territory t, TerritoryFlags rule) => PanelMath.ToggleRule(t, rule, FreshDraft(), TerritoryIndex.Find);

        /// <summary>The list changed: the draft and the territory being edited follow their parents' current values; the baseline moves with them.</summary>
        private static void SyncWithParents()
        {
            // The draft's parent was deleted, or this is not the world it was picked in.
            if (NewDraft.ParentId > 0 && TerritoryIndex.Find(NewDraft.ParentId) == null)
            {
                PutInside(NewDraft, Territory.AutoParent);
                Note(L("ts_panel_note_parent_gone"));
            }
            if (NewDraft.ParentId > 0) Resync(NewDraft);

            if (_editing == null) return;
            Resync(_editing);
            // Its own record is what the edit was taken from; unchanged, the server's effective record is that record with the
            // parents' CURRENT values, which is what the baseline has to say or Rebase would read the change as the admin's.
            Territory live = TerritoryIndex.Find(_editing.Id);
            if (live != null && _editingBase != null && live.Revision == _editingBase.Revision) _editingBase = live.Clone();
        }

        /// <summary>PanelMath.PutInside for the draft or the territory being edited.</summary>
        private static void PutInside(Territory t, int parentId) =>
            PanelMath.PutInside(t, parentId, ReferenceEquals(t, NewDraft), FreshDraft(), TerritoryIndex.Find);

        private static void ChooseParent(int parentId)
        {
            PutInside(Target, parentId);
            _pickerOpen = false;
            _pickNote = "";
            GUIUtility.keyboardControl = 0;
        }

        private static void TogglePicker()
        {
            _pickerOpen = !_pickerOpen;
            _pickNote = "";
            // Controls come and go below the Inside row, and a text field's focus is its control id.
            GUIUtility.keyboardControl = 0;
        }

        private static void FollowAll()
        {
            Territory t = Target;
            Territory source = PullSource(t);
            if (source != null) Inheritance.PullAll(t, source);
            // 0.7.0: PullAll marks everything followed, the PvP and the two rules an outpost can never have included; the server strips those marks
            // and forces PvP on, and the copy says the same before it is saved.
            if (t.IsCapturable) PanelMath.MakeOutpost(t);
        }

        // -- the Inside row and its picker --

        private static bool _pickerOpen;
        private static string _pickNote = "";
        private static List<PanelMath.PickRow> _pickRows;
        private static int _pickRowsFor = -1, _pickRowsRevision = -1;

        /// <summary>
        /// The picker's rows for territory <paramref name="targetId"/> (0 for the draft). Rebuilt only when the list or the
        /// target changes, and only at a Layout event, so the event that follows draws exactly the rows the layout counted.
        /// </summary>
        private static List<PanelMath.PickRow> PickerRows(int targetId)
        {
            bool layout = Event.current != null && Event.current.type == EventType.Layout;
            bool stale = _pickRows == null || _pickRowsFor != targetId || _pickRowsRevision != TerritoryIndex.LocalRevision;
            if (_pickRows == null || (stale && layout))
            {
                _pickRows = PanelMath.PickerRows(TerritoryIndex.All, targetId);
                _pickRowsFor = targetId;
                _pickRowsRevision = TerritoryIndex.LocalRevision;
            }
            return _pickRows;
        }

        /// <summary>
        /// "Inside  Svartland (#1)  [Change]", right under the Name, for the draft and for a territory being edited. Change opens
        /// the picker below it; on a territory with a parent (or an automatic one) the follow-all button and a line on the
        /// marks come after it.
        /// </summary>
        private static void DrawInside(Territory t)
        {
            GUILayout.Space(GiltFrameTheme.S(6f));
            GUILayout.BeginHorizontal();
            GUILayout.Label(L("ts_panel_lbl_inside"), _text, GUILayout.Width(LabelW));
            GUILayout.Space(Gap);
            GUILayout.Label(PanelMath.ParentLine(t, ParentRecord(t), TSLocalization.L), _head, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
            GUILayout.Space(Gap);
            if (GUILayout.Button(new GUIContent(_pickerOpen ? L("ts_panel_close") : L("ts_panel_change"), L("ts_panel_inside_tip")), _btn, GUILayout.Width(ChangeW)))
                _pending = TogglePicker;
            GUILayout.EndHorizontal();

            if (_pickerOpen) DrawPicker(t);
            if (PanelMath.HasMarks(t)) DrawFollowAll(t);
        }

        /// <summary>
        /// The list of every territory in tree order, a step in per level, the current choice lit. The ones the
        /// server would refuse as this territory's parent (itself, its own sub-territories, too deep) are greyed with the
        /// reason on the row and in full under the list when clicked - never left out. Opens and closes from _pending.
        /// It has no scroll view of its own (menus schema v2, rule 5 and checklist step 4): it is part of the body, which scrolls, so two
        /// scroll views never fight over the wheel.
        /// </summary>
        private static void DrawPicker(Territory t)
        {
            bool draft = _editing == null;
            List<PanelMath.PickRow> rows = PickerRows(draft ? 0 : t.Id);

            if (draft) PickerEntry(L("ts_panel_parent_auto"), 0, t.ParentId < 0, null, Territory.AutoParent);
            PickerEntry(L("ts_panel_parent_none"), 0, t.ParentId == 0, null, 0);
            for (int i = 0; i < rows.Count; i++)
            {
                PanelMath.PickRow row = rows[i];
                string face = L("ts_panel_parent_named", row.Territory.NameFor(TSLocalization.L), row.Territory.Id.ToString(CultureInfo.InvariantCulture))
                    + (row.Tag != null ? " - " + PanelMath.TagWord(row.Tag, TSLocalization.L) : "");
                PickerEntry(face, row.Depth, t.ParentId == row.Territory.Id, row.Refusal, row.Territory.Id);
            }
            GUILayout.Label(string.IsNullOrEmpty(_pickNote) ? " " : _pickNote, _hint);
        }

        private static void PickerEntry(string face, int depth, bool current, string refusal, int parentId)
        {
            GUILayout.BeginHorizontal();
            if (depth > 0) GUILayout.Space(depth * IndentW);
            if (GUILayout.Button(face, refusal != null ? _pickDim : current ? _pickOn : _pick, GUILayout.MinWidth(0f)))
            {
                if (refusal != null)
                {
                    // The server's own sentence (Core/Inheritance.cs), worded in this player's language.
                    string why = TSLocalization.FromWire(refusal);
                    _pending = () => _pickNote = why;
                }
                else
                {
                    _pending = () => ChooseParent(parentId);
                }
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// "Follow all of Svartland" (click-twice: it drops every setting this territory has of its own) and a line saying what
        /// the marks column means. Drawn whenever the territory has a parent; greyed when everything already follows, or
        /// when there is no parent record to follow.
        /// </summary>
        private static void DrawFollowAll(Territory t)
        {
            Territory parent = ParentRecord(t);
            string name = PanelMath.ParentName(t, parent, TSLocalization.L);
            bool was = GUI.enabled;
            GUI.enabled = was && CanPull(t) && !PanelMath.AllFollow(t);
            if (ConfirmButton("follow all", L("ts_panel_follow_all", name), L("ts_panel_follow_all_armed"), _act, _actMain, GUILayout.MinWidth(0f)))
                _pending = FollowAll;
            GUI.enabled = was;

            GUILayout.Label(PanelMath.MarksHint(t, parent, TSLocalization.L), _hint);
        }

        // ─────────────────────────────────────────────────────────────
        // LAYOUT - one row height, one label column, every hint under what it explains
        // ─────────────────────────────────────────────────────────────
        //
        // 0.1.0's panel was janky (playtest, 2026-09-29), for three reasons, all fixed here:
        //  - hints used the theme's Note, which is CENTRED (it is written for stand-alone notes), under
        //    left-aligned options, and were "indented" with typed spaces that no proportional font lines up;
        //  - the lit state of a tab, flag or choice used the theme's Primary, a bigger font with more padding
        //    than Button, so a row changed height with whatever was switched on;
        //  - labels, buttons and fields in one row each had their own height, and the theme's styles have
        //    no margins, so text sat at different heights along a row and neighbouring buttons touched.
        //
        // The styles below are copies of the theme's, remade whenever the theme remakes its own (a scale
        // change). Every control in a row gets the same fixed height and the same vertical margin; horizontal
        // margins are zero, and gaps are explicit GUILayout.Space(Gap) calls, so a column lands on the same x
        // in every row. The shared theme itself is untouched: other mods draw with it.
        //
        // 0.2.0's lists keep to it: a part row and a Combine row end in fixed-width buttons, so the buttons form
        // columns, and the text before them may be CLIPPED (MinWidth 0) rather than push a row wider than the
        // panel - a long name or a far-off coordinate must never bring in a sideways scroll bar. A full-width
        // button whose face carries a name (the Place tab's circle buttons) is MinWidth 0 for the same reason:
        // GUILayout otherwise takes a button's whole label as its least width.
        //
        // 0.4.0's marks column keeps to it, and is the reason for three rules of its own. (1) It is a fixed width
        // (MarkW), measured with the styles, at the END of the row; every row that has one reaches the panel's right
        // edge first - a stretching label (RowLabel) or a FlexibleSpace - so the column starts at the same x in all
        // of them, and a row without the column (a top-level territory's) is exactly what it was. (2) Whatever is
        // in front of it may be clipped but never pushes it: labels and text fields are MinWidth 0, and the two
        // rows of fixed-width buttons that were close to the edge (PvP's three, Colour's eight) take what is left
        // (PanelMath.FitWidths) - _contentW is the scroll view's width less its bar, and a row wider than that is what
        // brings in the sideways scroll bar. (3) The cell is a button whether the setting follows or not, and so is
        // the ON / off button it sits beside: the number of controls, and so their ids, never depends on the data.

        private static GUIStyle _themeButton;
        private static GUIStyle _btn, _btnOn, _act, _actMain, _text, _key, _number, _head, _field;
        private static GUIStyle _wrap, _item, _status, _hint, _hintFlag, _hintSub, _hintSubSub, _hintCard;
        private static GUIStyle _part, _partLit, _rowPlain, _rowLit;

        // 0.4.0: the marks column ("follows" is flat and dim, "own" a small bright button), faces that must fit a fixed width,
        // the Inside picker's rows, and the empty-field caption of a followed text.
        private static GUIStyle _btnTight, _btnOnTight, _markFollows, _markOwn, _pick, _pickOn, _pickDim, _fieldHint;
        private static float[] _pvpMins, _chipMins;
        private static int _stylesWords = -1;

        private static float Gap => GiltFrameTheme.S(8f);
        /// <summary>
        /// The label column: wide enough for the longest row label in the player's language (measured when the styles are made, and again when the
        /// language changes), never narrower than it always was. The five Sanctuary numbers start a step in, so their labels count a step more.
        /// </summary>
        private static float LabelW { get; set; }

        /// <summary>The ON / off button: wide enough for both faces in the player's language, never narrower than it always was.</summary>
        private static float FlagW { get; set; }
        private static float NudgeW => GiltFrameTheme.S(34f);
        private static float ValueW { get; set; }
        private static float SwatchW => GiltFrameTheme.S(14f);

        /// <summary>The Inside row's button: its two faces, "Change" and "Close", and no more, so the row's text has the room.</summary>
        private static float ChangeW { get; set; }

        /// <summary>One step of indentation per level in the All tab's tree and the Inside picker.</summary>
        private static float IndentW => GiltFrameTheme.S(16f);

        /// <summary>
        /// The marks column: ONE width in every row, wide enough for "follows" in the dim font and for the "own" button (with
        /// its click-twice "sure?"), measured with the styles when they are made, so a larger or smaller text scale keeps
        /// the word in its column. It is a fixed width, never a share, so it starts at the same x in every row.
        /// </summary>
        private static float MarkW { get; set; }

        private static string MarkFollowsWord => PanelMath.MarkFollows(TSLocalization.L);
        private static string MarkOwnWord => PanelMath.MarkOwn(TSLocalization.L);

        // WIDTHS THAT FOLLOW THE WORDS (menus schema v2, rule 13). A button, label or column whose face a player's language can make longer is as wide as its
        // face needs - measured with its own style, as FaceW does - and never narrower than the English design number: a number that only fits English
        // would clip German or Russian. Measured faces are remembered per style until the styles are made again, so a frame costs a lookup.
        private static readonly Dictionary<GUIStyle, Dictionary<string, float>> _faceWidths = new Dictionary<GUIStyle, Dictionary<string, float>>();

        private static float Measured(GUIStyle style, string face)
        {
            if (!_faceWidths.TryGetValue(style, out Dictionary<string, float> known)) _faceWidths[style] = known = new Dictionary<string, float>();
            if (!known.TryGetValue(face, out float width)) known[face] = width = FaceW(style, face);
            return width;
        }

        /// <summary>A button's width: its face and the style's padding, or <paramref name="design"/> (scaled) when that is more.</summary>
        private static float BtnW(GUIStyle style, string face, float design) => Mathf.Max(GiltFrameTheme.S(design), Measured(style, face));

        /// <summary>A click-twice button's width: the wider of its two faces, so it keeps its size when it is armed.</summary>
        private static float ConfirmW(GUIStyle style, string face, string armedFace, float design) =>
            Mathf.Max(GiltFrameTheme.S(design), Mathf.Max(Measured(style, face), Measured(style, armedFace)));

        /// <summary>A label's width in a fixed column: its text in the label style, or <paramref name="design"/> (scaled) when that is more.</summary>
        private static float LblW(string face, float design) => Mathf.Max(GiltFrameTheme.S(design), Measured(_text, face));

        /// <summary>One line of controls: the tallest of a button, a field and a label.</summary>
        private static float RowH { get; set; }

        /// <summary>A line of action buttons, tall enough for the theme's bigger Primary face.</summary>
        private static float ActionH { get; set; }

        private static void EnsureStyles()
        {
            if (_btn != null && ReferenceEquals(_themeButton, GiltFrameTheme.Button) && _stylesWords == TSLocalization.Generation) return;
            _themeButton = GiltFrameTheme.Button;
            _stylesWords = TSLocalization.Generation;
            _faceWidths.Clear();

            var sample = new GUIContent("Ag");
            RowH = Mathf.Ceil(Mathf.Max(GiltFrameTheme.Button.CalcHeight(sample, 200f),
                Mathf.Max(GiltFrameTheme.Field.CalcHeight(sample, 200f), GiltFrameTheme.Value.CalcHeight(sample, 200f))));
            ActionH = Mathf.Ceil(Mathf.Max(RowH, GiltFrameTheme.Primary.CalcHeight(sample, 200f)));

            _btn = InRow(GiltFrameTheme.Button, RowH);
            // Lit: the button's own pressed face and bright text - same font, same size as unlit.
            _btnOn = InRow(GiltFrameTheme.Button, RowH);
            _btnOn.normal.background = GiltFrameTheme.Button.active.background;
            _btnOn.hover.background = GiltFrameTheme.Button.active.background;
            _btnOn.normal.textColor = GiltFrameTheme.GoldBright;

            _act = InRow(GiltFrameTheme.Button, ActionH);
            _actMain = InRow(GiltFrameTheme.Primary, ActionH);

            _text = InRow(GiltFrameTheme.Value, RowH);
            _key = InRow(GiltFrameTheme.Key, RowH);
            _number = InRow(GiltFrameTheme.Key, RowH);
            _number.alignment = TextAnchor.MiddleCenter;
            _head = InRow(GiltFrameTheme.Header, RowH);
            _field = InRow(GiltFrameTheme.Field, RowH);

            // A part row's text starts a little in, so on a lit row it clears the row's gilt edge; lit, it is bright.
            _part = InRow(GiltFrameTheme.Value, RowH);
            RectOffset tp = _part.padding;
            _part.padding = new RectOffset(tp.left + Mathf.RoundToInt(GiltFrameTheme.S(6f)), tp.right, tp.top, tp.bottom);
            _partLit = new GUIStyle(_part);
            _partLit.normal.textColor = GiltFrameTheme.GoldBright;

            // The row itself: nothing, or the theme's pressed-row face. BOTH are real styles with the same zero
            // padding and margins, so a lit row is exactly as tall as the rest, and both draw the same controls -
            // BeginHorizontal with a style draws a box, and a box takes a control id.
            _rowPlain = new GUIStyle { margin = new RectOffset(0, 0, 0, 0), padding = new RectOffset(0, 0, 0, 0) };
            RectOffset rb = GiltFrameTheme.Row.border;
            _rowLit = new GUIStyle(_rowPlain) { border = new RectOffset(rb.left, rb.right, rb.top, rb.bottom) };
            _rowLit.normal.background = GiltFrameTheme.Row.active.background;
            _rowLit.hover.background = GiltFrameTheme.Row.active.background;

            _wrap = Wrapped(GiltFrameTheme.Value, 0f);
            _item = Wrapped(GiltFrameTheme.Value, SwatchW + Gap);
            _status = Wrapped(GiltFrameTheme.Key, 0f);
            _hint = Wrapped(GiltFrameTheme.Note, 0f);
            _hintCard = Wrapped(GiltFrameTheme.Note, SwatchW + Gap);

            // 0.4.0. A button face that must fit a width it is given keeps its padding small: the theme's 12 px a side leaves
            // "Players choose" 90 px at the default scale and the smallest scale far less. Lit and unlit have the same size.
            int tight = Mathf.Max(2, Mathf.RoundToInt(GiltFrameTheme.S(3f)));
            RectOffset bp = GiltFrameTheme.Button.padding;
            _btnTight = InRow(GiltFrameTheme.Button, RowH);
            _btnTight.padding = new RectOffset(tight, tight, bp.top, bp.bottom);
            _btnOnTight = new GUIStyle(_btnTight);
            _btnOnTight.normal.background = GiltFrameTheme.Button.active.background;
            _btnOnTight.hover.background = GiltFrameTheme.Button.active.background;
            _btnOnTight.normal.textColor = GiltFrameTheme.GoldBright;

            // "follows": flat, dim, no hover. It is a button (see MarkCell) built from a label's style, which has colours only
            // for its normal state - and a button draws in its hover state while the pointer is over it.
            _markFollows = InRow(GiltFrameTheme.Key, RowH);
            _markFollows.alignment = TextAnchor.MiddleCenter;
            _markFollows.hover.textColor = _markFollows.normal.textColor;
            _markFollows.active.textColor = _markFollows.normal.textColor;
            _markFollows.focused.textColor = _markFollows.normal.textColor;
            // "own": a small button with bright text - the one the eye should find, it is what differs from the parent.
            _markOwn = new GUIStyle(_btnTight);
            _markOwn.normal.textColor = GiltFrameTheme.GoldBright;

            _pick = InRow(GiltFrameTheme.Button, RowH);
            _pick.alignment = TextAnchor.MiddleLeft;
            _pick.padding = new RectOffset(Mathf.RoundToInt(GiltFrameTheme.S(10f)), bp.right, bp.top, bp.bottom);
            _pickOn = new GUIStyle(_pick);
            _pickOn.normal.background = GiltFrameTheme.Button.active.background;
            _pickOn.hover.background = GiltFrameTheme.Button.active.background;
            _pickOn.normal.textColor = GiltFrameTheme.GoldBright;
            // Greyed: muted text and no hover face. Still clickable, because a click is how the reason is asked for.
            _pickDim = new GUIStyle(_pick);
            _pickDim.normal.textColor = GiltFrameTheme.Muted;
            _pickDim.hover.textColor = GiltFrameTheme.Muted;
            _pickDim.active.textColor = GiltFrameTheme.Muted;
            _pickDim.hover.background = _pickDim.normal.background;
            _pickDim.active.background = _pickDim.normal.background;

            _fieldHint = InRow(GiltFrameTheme.Note, RowH);
            _fieldHint.alignment = TextAnchor.MiddleLeft;
            _fieldHint.wordWrap = false;
            _fieldHint.padding = new RectOffset(GiltFrameTheme.Field.padding.left, 0, 0, 0);

            MarkW = Mathf.Ceil(Mathf.Max(GiltFrameTheme.S(52f), 2f + Mathf.Max(FaceW(_markFollows, MarkFollowsWord),
                Mathf.Max(FaceW(_markOwn, MarkOwnWord), FaceW(_markOwn, L("ts_panel_sure"))))));
            ChangeW = Mathf.Ceil(Mathf.Max(GiltFrameTheme.S(64f), 2f + Mathf.Max(FaceW(_btn, L("ts_panel_change")), FaceW(_btn, L("ts_panel_close")))));
            FlagW = Mathf.Ceil(Mathf.Max(GiltFrameTheme.S(64f), 2f + Mathf.Max(FaceW(_btn, L("ts_panel_on")), Mathf.Max(FaceW(_btn, L("ts_panel_off")), FaceW(_btnTight, MarkFollowsWord)))));
            ValueW = Mathf.Ceil(Mathf.Max(GiltFrameTheme.S(80f), 2f + FaceW(_number, MarkFollowsWord)));
            _pvpMins = new[] { FaceW(_btnTight, PvPChoose), FaceW(_btnTight, PvPOff), FaceW(_btnTight, PvPOn) };
            _chipMins = new float[Palette.Length];
            for (int i = 0; i < _chipMins.Length; i++) _chipMins[i] = GiltFrameTheme.S(14f);

            // A hint under a flag starts under the flag's own label, so it needs the width of the ON / off button, which is only known now (the
            // faces are the player's language's). A flag under a flag (SubFlag): one step in per level.
            _hintFlag = Wrapped(GiltFrameTheme.Note, FlagW + Gap);
            _hintSub = Wrapped(GiltFrameTheme.Note, 2f * (FlagW + Gap));
            _hintSubSub = Wrapped(GiltFrameTheme.Note, 3f * (FlagW + Gap));

            // The label column: the widest row label in the player's language, never under the English design width. The five Sanctuary numbers
            // start a step in, so each of their labels counts a step more. Capped, so a very long word is clipped rather than eats the row.
            float widest = GiltFrameTheme.S(160f);
            foreach (string key in new[] { "ts_panel_lbl_priority", "ts_panel_lbl_pvp", "ts_panel_world_pvp", "ts_panel_lbl_colour", "ts_panel_lbl_inside", "ts_panel_holder_label", "ts_panel_lbl_radius" })
                widest = Mathf.Max(widest, FaceW(_text, L(key)));
            foreach (string key in new[] { "ts_panel_lbl_health", "ts_panel_lbl_stamina", "ts_panel_lbl_eitr", "ts_panel_lbl_carry", "ts_panel_lbl_armour" })
                widest = Mathf.Max(widest, FaceW(_text, L(key)) + FlagW + Gap);
            LabelW = Mathf.Ceil(Mathf.Min(widest, GiltFrameTheme.S(300f)));
        }

        /// <summary>How wide a face needs its button to be: the text and the style's padding.</summary>
        private static float FaceW(GUIStyle style, string face) => Mathf.Ceil(style.CalcSize(new GUIContent(face)).x);

        private static GUIStyle InRow(GUIStyle from, float height)
        {
            var s = new GUIStyle(from)
            {
                fixedHeight = height,
                margin = new RectOffset(0, 0, 2, 2)
            };
            if (s.alignment == TextAnchor.UpperLeft || s.alignment == TextAnchor.LowerLeft) s.alignment = TextAnchor.MiddleLeft;
            return s;
        }

        /// <summary>Left-aligned, wrapping text starting <paramref name="indent"/> in from the left edge.</summary>
        private static GUIStyle Wrapped(GUIStyle from, float indent)
        {
            var s = new GUIStyle(from)
            {
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                fixedHeight = 0f,
                margin = new RectOffset(0, 0, 1, 3)
            };
            RectOffset p = from.padding;
            s.padding = new RectOffset(p.left + Mathf.RoundToInt(indent), p.right, p.top, p.bottom);
            return s;
        }

        private static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;
    }

    /// <summary>
    /// Menus schema v2, rule 8 option (a) (Let It Grow 0.4.1's GuiInputPatches, as Sailwright and Fatty carry it): the panel is not a shop, so it no
    /// longer pretends to be StoreGui (0.7.0 and before answered StoreGui.IsVisible with true, and kept the answer one frame past the close). While
    /// it is open the cursor is free and shown, the player neither moves, looks, swings nor uses the hotbar, and the mouse wheel does not zoom the
    /// camera. Rule 8b: Esc closes the panel and only the panel.
    /// </summary>
    internal static class InputGate
    {
        /// <summary>The frame Esc closed the panel on: the pause menu must not open on that same key press.</summary>
        internal static int ClosedByEscFrame = -1;

        /// <summary>
        /// Also called from OnGUI, which runs after every Update and LateUpdate writer in the frame, so it wins against another mod's per-frame relock.
        /// Writes only on change: a no-op cursor write is still an engine call a streaming layer may react to.
        /// </summary>
        internal static void EnforceFreeCursor()
        {
            if (!TerritoryPanel.IsOpen) return;
            if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible) Cursor.visible = true;
        }

        // Vanilla relocks the cursor every frame unless one of ITS OWN windows is up. Skipping its body while the panel is open, instead of locking and
        // then unlocking after it, avoids a per-frame flip that remote-play hosts latch onto (Let It Grow 0.0.10).
        [HarmonyPatch(typeof(GameCamera), nameof(GameCamera.UpdateMouseCapture))]
        internal static class GameCamera_UpdateMouseCapture_Patch
        {
            [HarmonyPrefix]
            private static bool Prefix()
            {
                if (!TerritoryPanel.IsOpen) return true;
                EnforceFreeCursor();
                return false;
            }

            [HarmonyPostfix]
            private static void Postfix() => EnforceFreeCursor();
        }

        // Player.TakeInput gates attacks, the hotbar, interaction AND the camera look; PlayerController's gates movement.
        [HarmonyPatch(typeof(Player), "TakeInput")]
        internal static class Player_TakeInput_Patch
        {
            [HarmonyPostfix]
            private static void Postfix(ref bool __result) => __result &= !TerritoryPanel.IsOpen;
        }

        [HarmonyPatch(typeof(PlayerController), "TakeInput")]
        internal static class PlayerController_TakeInput_Patch
        {
            [HarmonyPostfix]
            private static void Postfix(ref bool __result) => __result &= !TerritoryPanel.IsOpen;
        }

        // GameCamera.UpdateCamera reads the wheel for zoom without asking TakeInput, so scrolling the panel would also zoom the camera. The wheel
        // reads 0 to the game while the panel is open; IMGUI scroll views read Event.ScrollWheel, not ZInput, so they still scroll. Patched on the
        // private Internal_ method, not the public one-line wrapper, which is small enough for the JIT to inline past a patch.
        [HarmonyPatch(typeof(ZInput), "Internal_GetMouseScrollWheel")]
        internal static class ZInput_MouseScrollWheel_Patch
        {
            [HarmonyPostfix]
            private static void Postfix(ref float __result)
            {
                if (TerritoryPanel.IsOpen) __result = 0f;
            }
        }

        // Rule 8b. Menu.Update reads the same Esc that closes the panel (decompile 1.0.32 Menu.cs:388-391) and, with the StoreGui answer gone, would open
        // the pause menu on that press, whichever Update runs first. Refused while the panel is open and on the frame Esc closed it.
        [HarmonyPatch(typeof(Menu), nameof(Menu.Show))]
        internal static class Menu_Show_Patch
        {
            [HarmonyPrefix]
            private static bool Prefix() => !TerritoryPanel.IsOpen && Time.frameCount != ClosedByEscFrame;
        }
    }
}
