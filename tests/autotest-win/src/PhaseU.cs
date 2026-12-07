// Phase U (menus schema v2, 0.7.0): the territory panel behaves as ONE window, the way Njord's Harbourmaster window and Let It Grow's Scarecrow panel
// do (libs-Tools/IMPLEMENTATIONS/MENUS-SCHEMA-V2.md). Modelled on Njord's tools/njord-autotest/src/PhasesU.cs.
//
// WHAT IT PROVES, in the live game (the panel is UI/TSWindow.cs + UI/TerritoryPanel.cs with the InputGate patches):
//   U01-U04  it opens centred when Panel X / Y are -1; it is on the screen and never taller than it (at the run's scale, and at the biggest text
//            scale, where the design height is cut to the screen);
//   U05-U08  the input gate: while open the player takes no input, the cursor is free, the mouse wheel reads 0 to the game; after the close
//            the gate lets go;
//   U09-U11  Esc closes the panel and the pause menu does NOT open on that press; the next Esc opens it as usual;
//   U12-U14  the inventory opening closes the panel; the large map opening closes it; the Close button's flag closes it;
//   U15-U18  a spot saved far off the screen comes back on; a dragged window stays dirty and writes nothing while the mouse is held, the two config
//            entries are written ONCE when it is let go (not per frame); it reopens where it was left;
//   U20-U24  every tab (Here, All, Rules, Members, Place) draws for 2 s with no error line and no "Getting control" exception, each photographed;
//   U25      the Rules tab over a capturable outpost (its outpost section) draws without an error;
//   U26      the screenshots (footer and Close button) were written, and both are words in this language;
//   U99      NOT ASSESSED: the three real gestures (a mouse drag by an empty part, a real Esc key, a real click on Close).
//
// HOW THE GESTURES ARE DRIVEN (a plugin cannot inject real input into IMGUI, so each is stood in for by the state it sets, and said so):
//   - Esc: a Harmony postfix on ZInput.GetKeyDown(KeyCode, bool) reads true for Escape on ONE chosen frame. Both readers of that key (Menu.Update and
//     TerritoryPanel.Tick) see it, as they would a real press. A CONTROL runs first: with the panel closed the same injected Esc must open the pause
//     menu; if it does not, the injection does not reach the game and the two Esc checks are NOT ASSESSED, never failed.
//   - the held mouse button: a postfix on UnityEngine.Input.GetMouseButton(0) reads true while a flag is set (TSWindow.Draw's "button is up" test).
//     The window's rect is moved and its dirty flag set by hand each frame, as GUI.DragWindow would. What this does not prove is GUI.DragWindow's own
//     hit test (a press on an empty part starts a drag, a press on a control does not).
//   - the mouse wheel: a postfix with Priority.First on ZInput.Internal_GetMouseScrollWheel makes the read answer 1; the mod's gate runs after it and
//     must turn it into 0. Read and put back inside one synchronous call, so the camera never sees a fake wheel. A control (panel closed: reads 1).
//   - the Close button: TSWindow._closeClicked is set, which is what the button's click sets (Njord's rig does the same).
//
// WHAT THIS FILE CALLS in the mod (what a rename there would break): TerritoryPanel.Open/Close/IsOpen/_tab/Tab/Win/BeginEdit/EndEdit;
// TSWindow.Rect/_rect/_positionDirty/_closeClicked; InputGate.ClosedByEscFrame; TSConfig.PanelX/PanelY/PanelScale; TSLocalization.L;
// ts_panel_footer, ts_panel_close.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using TerroritySmellatory;
using UnityEngine;

namespace TerrAutoTest
{
    public partial class AutoTest
    {
        // ------------------------------------------------------------------------------------------ the input stand-ins
        static int fakeEscFrame = -1;
        static bool fakeMouseHeld;
        static float fakeWheel;
        static bool uHooked, uEscOk, uMouseOk, uWheelOk;
        static string uEscWhy = "not tried", uMouseWhy = "not tried", uWheelWhy = "not tried";

        static void FakeKeyDown(KeyCode key, ref bool __result)
        {
            if (key == KeyCode.Escape && Time.frameCount == fakeEscFrame) __result = true;
        }

        static void FakeMouseButton(int button, ref bool __result)
        {
            if (button == 0 && fakeMouseHeld) __result = true;
        }

        static void FakeWheelRead(ref float __result)
        {
            if (fakeWheel != 0f) __result = fakeWheel;
        }

        static void HookInput()
        {
            if (uHooked) return;
            uHooked = true;
            var harmony = new Harmony("wubarrk.terrautotest.input");
            try
            {
                harmony.Patch(AccessTools.Method(typeof(ZInput), nameof(ZInput.GetKeyDown), new[] { typeof(KeyCode), typeof(bool) }),
                    postfix: new HarmonyMethod(typeof(AutoTest), nameof(FakeKeyDown)));
                uEscOk = true; uEscWhy = "patched";
            }
            catch (Exception e) { uEscWhy = e.Message; }
            try
            {
                harmony.Patch(AccessTools.Method(typeof(Input), nameof(Input.GetMouseButton), new[] { typeof(int) }),
                    postfix: new HarmonyMethod(typeof(AutoTest), nameof(FakeMouseButton)));
                uMouseOk = true; uMouseWhy = "patched";
            }
            catch (Exception e) { uMouseWhy = e.Message; }
            try
            {
                // First: runs before the mod's own postfix on the same method, which has to turn this answer into 0 while the panel is open.
                harmony.Patch(AccessTools.Method(typeof(ZInput), "Internal_GetMouseScrollWheel"),
                    postfix: new HarmonyMethod(typeof(AutoTest), nameof(FakeWheelRead)) { priority = Priority.First });
                uWheelOk = true; uWheelWhy = "patched";
            }
            catch (Exception e) { uWheelWhy = e.Message; }
            Log($"U: input stand-ins - Esc {uEscWhy}; mouse button {uMouseWhy}; wheel {uWheelWhy}");
        }

        /// <summary>The wheel as the game reads it with a notch of 1 put in underneath. Put back in the same call: nothing else ever sees it.</summary>
        static float ReadFakeWheel()
        {
            fakeWheel = 1f;
            try { return ZInput.GetMouseScrollWheel(); }
            finally { fakeWheel = 0f; }
        }

        /// <summary>One Escape press, on the next frame: both readers of the key see it.</summary>
        static IEnumerator InjectEsc()
        {
            fakeEscFrame = Time.frameCount + 1;
            yield return null;
            yield return null;
            yield return Sec(0.3f);
            fakeEscFrame = -1;
        }

        static bool PauseOpen() => Menu.instance != null && Menu.instance.m_root != null && Menu.instance.m_root.gameObject.activeSelf;

        /// <summary>Everything a check may have left open or held, shut and let go.</summary>
        static void UReset()
        {
            fakeMouseHeld = false;
            fakeEscFrame = -1;
            fakeWheel = 0f;
            try { if (TerritoryPanel.IsOpen) TerritoryPanel.Close(); } catch { }
            try { TerritoryPanel.EndEdit(); } catch { }
            try { if (InventoryGui.instance != null && InventoryGui.IsVisible()) InventoryGui.instance.Hide(); } catch { }
            try { if (Minimap.instance != null && Minimap.instance.m_mode == Minimap.MapMode.Large) Minimap.instance.SetMapMode(Minimap.MapMode.Small); } catch { }
            try { if (PauseOpen()) Menu.instance.Hide(); } catch { }
        }

        static bool OnScreen(Rect r) =>
            r.x >= 0f && r.y >= 0f && r.xMax <= Screen.width + 0.5f && r.yMax <= Screen.height + 0.5f && r.height <= Screen.height + 0.5f;

        static string R(Rect r) => $"({r.x:0},{r.y:0} {r.width:0}x{r.height:0})";

        // ------------------------------------------------------------------------------------------ shared by phases U and L: ground, territories, segments
        static bool siteOk;
        static Vector3 siteAt;
        static readonly List<int> ulMade = new List<int>();

        /// <summary>
        /// Open ground for a phase's own territories: where the player stands when no territory is near, else level dry ground at least 150 m from every
        /// territory the earlier phases left, reached by the game's own teleport. Sets <see cref="siteOk"/> and <see cref="siteAt"/>.
        /// </summary>
        static IEnumerator FreeGround()
        {
            siteOk = false;
            Player me = Player.m_localPlayer;
            Vector3 here = me.transform.position;
            List<CAvoid> avoid = CAvoidTerritories();
            bool free = avoid.All(q => Flat(here, q.At) >= q.Apart);
            if (free && CLand(here.x, here.z)) { siteAt = OnGround(here); siteOk = true; yield break; }
            avoid.Add(new CAvoid(startPos != Vector3.zero ? startPos : here, 100f));
            if (!CPickAvoid(startPos != Vector3.zero ? startPos : here, 150f, 1200f, avoid, out Vector3 spot, "ground for the phase's territories"))
            {
                Log("U/L: no level ground 150-1200 m from the world's start clear of the territories there are: " + cPickWhy);
                yield break;
            }
            yield return CTravel(spot);
            if (!cTravelOk) yield break;
            yield return CStand(spot, 1.0f);
            siteAt = OnGround(spot);
            siteOk = true;
        }

        static int madeId;
        static string madeWhy = "";

        /// <summary>Asks the server for a territory through the mod's own request path and waits for the new one to appear in the player's list. <see cref="madeId"/> is its id, or 0.</summary>
        static IEnumerator MakeTerritory(Territory rec)
        {
            madeId = 0;
            var known = new HashSet<int>(TerritoryIndex.All.Select(t => t.Id));
            TerritoryClient.Send(RequestOp.Create, rec);
            yield return WaitFor(() => TerritoryIndex.All.Any(t => !known.Contains(t.Id)), 6f);
            madeWhy = TerritoryClient.LastResult;
            Territory made = TerritoryIndex.All.FirstOrDefault(t => !known.Contains(t.Id));
            if (made == null) yield break;
            madeId = made.Id;
            ulMade.Add(madeId);
        }

        static void DeleteMade()
        {
            foreach (int id in ulMade.ToList())
                try { if (TerritoryIndex.Find(id) != null) TerritoryClient.Send(RequestOp.Delete, null, id); } catch (Exception e) { Log("could not delete #" + id + ": " + e.Message); }
            ulMade.Clear();
        }

        /// <summary>One segment of a phase: an exception in it fails it and the phase goes on with the next.</summary>
        static IEnumerator Seg(string tag, string name, IEnumerator body)
        {
            Log($"---- {tag} segment: {name}");
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            while (stack.Count > 0)
            {
                if (finished) yield break;
                object current = null;
                bool more;
                try { more = stack.Peek().MoveNext(); if (more) current = stack.Peek().Current; }
                catch (Exception e) { Result("FAIL", $"{tag} segment '{name}' threw", e.ToString()); yield break; }
                if (!more) { stack.Pop(); continue; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
        }

        // ------------------------------------------------------------------------------------------ the phase
        static int uKeepId, uPostId;
        static int xChanges, yChanges;

        IEnumerator PhaseU()
        {
            HookInput();
            ulMade.Clear();
            uKeepId = uPostId = 0;
            try
            {
                yield return Seg("U", "the territories the panel is drawn over", USetup());
                yield return Seg("U", "where the window opens and how big it is", UPlace());
                yield return Seg("U", "the input gate", UGate());
                yield return Seg("U", "Esc", UEsc());
                yield return Seg("U", "vanilla windows and the Close button", UCloses());
                yield return Seg("U", "a spot off the screen, dragging, remembering", UDrag());
                yield return Seg("U", "every tab", UTabs());
                yield return Seg("U", "not assessed", UNotAssessed());
            }
            finally
            {
                UReset();
                try { TerritoryPanel.Close(); } catch { }
                CPutBack();   // Panel X / Y / scale go back to what they were
                DeleteMade();
            }
        }

        static IEnumerator USetup()
        {
            yield return WaitFor(() => TerritoryClient.HasSnapshot, 20f);
            Check(waitOk && TerritoryClient.IsAdmin, "U00 this game has the territory list and is its own admin (the panel shows all five tabs)", $"snapshot {TerritoryClient.HasSnapshot}, admin {TerritoryClient.IsAdmin}");
            Log($"U: the screen is {Screen.width}x{Screen.height}, the input stand-ins: Esc {uEscWhy}; mouse {uMouseWhy}; wheel {uWheelWhy}");

            yield return FreeGround();
            if (!siteOk) { Check(false, "U01 open ground for the panel's territories", "none found; the panel is drawn over open country instead"); yield break; }

            // The two the Here card, the Rules tab and the outpost section are drawn over: a keep with a rule of every sort, and a neutral outpost.
            Territory keep = Record("U-Keep", siteAt, 30f, PvPRule.ForcedOff,
                TerritoryFlags.BuildProtect | TerritoryFlags.AccessProtect | TerritoryFlags.NoMonsterSpawns | TerritoryFlags.Sanctuary | TerritoryFlags.Announce | TerritoryFlags.ShowOnMap | TerritoryFlags.ShowBorder);
            yield return MakeTerritory(keep);
            uKeepId = madeId;
            Territory post = Record("U-Post", siteAt + new Vector3(100f, 0f, 0f), 25f, PvPRule.Unchanged,
                TerritoryFlags.Capturable | TerritoryFlags.BuildProtect | TerritoryFlags.AccessProtect | TerritoryFlags.Sanctuary | TerritoryFlags.Announce | TerritoryFlags.ShowOnMap);
            yield return MakeTerritory(post);
            uPostId = madeId;
            Log($"U: territories - keep #{uKeepId}, post #{uPostId} at ({siteAt.x:0}, {siteAt.z:0})");
            yield return MoveTo(siteAt);
            yield return WaitFor(() => Presence.Current != null && Presence.Current.Id == uKeepId, 8f);
            Log($"U: the player stands in {(Presence.Current != null ? "'" + Presence.Current.Name + "'" : "open country")}");
        }

        // ---- U01-U04
        static IEnumerator UPlace()
        {
            CSet(TSConfig.PanelX, -1f);
            CSet(TSConfig.PanelY, -1f);
            CSet(TSConfig.PanelScale, 1f);
            UReset();
            yield return Sec(0.3f);
            TerritoryPanel._tab = TerritoryPanel.Tab.Here;
            TerritoryPanel.Open();
            yield return Sec(0.8f);
            Rect r = TerritoryPanel.Win.Rect;
            Check(TerritoryPanel.IsOpen && r.width > 100f && r.height > 100f, "U01 the panel opens and draws a window", $"IsOpen {TerritoryPanel.IsOpen}, window {R(r)}");
            float cx = r.x + r.width / 2f, cy = r.y + r.height / 2f;
            Check(Mathf.Abs(cx - Screen.width / 2f) <= 2f && Mathf.Abs(cy - Screen.height / 2f) <= 2f, "U02 with Panel X / Y at -1 it opens centred",
                $"window {R(r)} on a {Screen.width}x{Screen.height} screen: centre ({cx:0}, {cy:0}), screen centre ({Screen.width / 2f:0}, {Screen.height / 2f:0})");
            Check(OnScreen(r), "U03 the window is on the screen and no taller than it", $"{R(r)} on a {Screen.width}x{Screen.height} screen (the run's window is 1280x720; the design height is 740 at text scale 1)");
            yield return Shot("U-panel-open-centred");

            // The biggest text scale: the design height is far over the screen, so the window is cut to it (rule 5: the body scrolls, the header and the Close row stay).
            CSet(TSConfig.PanelScale, 2f);
            TerritoryPanel.Close();
            yield return Sec(0.3f);
            TerritoryPanel.Open();
            yield return Sec(0.9f);
            Rect big = TerritoryPanel.Win.Rect;
            Check(OnScreen(big) && big.height <= Screen.height + 0.5f && big.width <= Screen.width + 0.5f, "U04 at the biggest text scale (2) the window is still on the screen and no taller or wider than it",
                $"scale {TSConfig.PanelScale.Value}: {R(big)} on a {Screen.width}x{Screen.height} screen (at scale 1 it was {R(r)})");
            yield return Shot("U-panel-text-scale-2");
            CSet(TSConfig.PanelScale, 1f);
            TerritoryPanel.Close();
            yield return Sec(0.3f);
        }

        // ---- U05-U08
        static IEnumerator UGate()
        {
            Player p = Player.m_localPlayer;
            PlayerController pc = p.GetComponent<PlayerController>();
            UReset();
            yield return Sec(0.6f);
            bool takeP0 = p.TakeInput(), takeC0 = pc != null && pc.TakeInput(false);
            CursorLockMode lock0 = Cursor.lockState;
            bool visible0 = Cursor.visible;

            TerritoryPanel.Open();
            yield return Sec(0.7f);
            bool takeP1 = p.TakeInput(), takeC1 = pc != null && pc.TakeInput(false);
            CursorLockMode lock1 = Cursor.lockState;
            bool visible1 = Cursor.visible;
            string seen = $"Player.TakeInput {takeP0} -> {takeP1}, PlayerController.TakeInput {takeC0} -> {takeC1}, cursor {lock0}/{(visible0 ? "shown" : "hidden")} -> {lock1}/{(visible1 ? "shown" : "hidden")}";
            if (!takeP0 || !takeC0) NotAssessed("U05 while open the player takes no input", $"the player took no input even with the panel closed, so the gate cannot be told from that: {seen}");
            else Check(!takeP1 && !takeC1, "U05 while open the player takes no input (Player.TakeInput and PlayerController.TakeInput read false)", seen);
            if (lock0 == CursorLockMode.None && visible0) NotAssessed("U06 while open the cursor is free and shown", $"the game had not locked the cursor before the panel opened, so a free one says nothing: {seen}");
            else Check(lock1 == CursorLockMode.None && visible1, "U06 while open the cursor is free and shown", seen);

            // The wheel: a notch is put in under the mod's gate; with the panel closed it must come through (the control), with it open it must read 0.
            if (!uWheelOk) NotAssessed("U07 while open the mouse wheel reads 0 to the game", "the wheel read could not be patched: " + uWheelWhy);
            else
            {
                float open = ReadFakeWheel();
                TerritoryPanel.Close();
                yield return Sec(0.5f);
                float closed = ReadFakeWheel();
                if (Mathf.Abs(closed - 1f) > 0.001f) NotAssessed("U07 while open the mouse wheel reads 0 to the game", $"control failed: with the panel closed the injected notch read {closed}, not 1, so the injection does not reach the game's read");
                else Check(Mathf.Abs(open) < 0.001f, "U07 while open the mouse wheel reads 0 to the game (a notch put in underneath is cancelled; with the panel closed the same notch reads 1)", $"open {open}, closed {closed}");
            }

            // After the close the gate lets go.
            TerritoryPanel.Close();
            yield return Sec(0.7f);
            bool takeP2 = p.TakeInput(), takeC2 = pc != null && pc.TakeInput(false);
            float wheel2 = uWheelOk ? ReadFakeWheel() : 1f;
            Check(takeP2 == takeP0 && takeC2 == takeC0 && Mathf.Abs(wheel2 - 1f) < 0.001f && Cursor.lockState == lock0,
                "U08 after the close the player takes input again, the wheel reaches the game and the cursor is as it was",
                $"Player.TakeInput {takeP2} (before {takeP0}), PlayerController.TakeInput {takeC2} (before {takeC0}), wheel {(uWheelOk ? wheel2.ToString() : "not tried")}, cursor {Cursor.lockState} (before {lock0})");
        }

        // ---- U09-U11
        static IEnumerator UEsc()
        {
            UReset();
            yield return Sec(0.5f);
            if (!uEscOk)
            {
                NotAssessed("U09 control: an injected Esc opens the pause menu", "ZInput.GetKeyDown could not be patched: " + uEscWhy);
                NotAssessed("U10 Esc closes the panel and the pause menu does not open on that press", "no Esc could be injected");
                NotAssessed("U11 the next Esc opens the pause menu as usual", "no Esc could be injected");
                yield break;
            }

            // Control: with no panel open the injected Esc must do what a real one does.
            yield return InjectEsc();
            bool control = PauseOpen();
            if (control) { Menu.instance.Hide(); yield return Sec(0.7f); }
            if (!control)
            {
                NotAssessed("U09 control: an injected Esc opens the pause menu", "the injected Esc did not open the pause menu with the panel closed, so it does not reach the game's key read");
                NotAssessed("U10 Esc closes the panel and the pause menu does not open on that press", "control U09 failed");
                NotAssessed("U11 the next Esc opens the pause menu as usual", "control U09 failed");
                yield break;
            }
            Check(true, "U09 control: an injected Esc opens the pause menu when no panel is open (what proves the injection reaches the game)", "the pause menu opened and was closed again");

            TerritoryPanel._tab = TerritoryPanel.Tab.Here;
            TerritoryPanel.Open();
            yield return Sec(0.6f);
            bool openBefore = TerritoryPanel.IsOpen;
            int fakedAt = Time.frameCount + 1;
            yield return InjectEsc();
            bool closed = !TerritoryPanel.IsOpen;
            bool pausedNow = PauseOpen();
            int markFrame = InputGate.ClosedByEscFrame;
            yield return Sec(0.7f);
            bool pausedLater = PauseOpen();
            Check(openBefore && closed && !pausedNow && !pausedLater, "U10 Esc closes the panel and the pause menu does NOT open on that press (nor a moment later)",
                $"open before {openBefore}; after the Esc: panel {(closed ? "closed" : "STILL OPEN")}, pause menu {(pausedNow ? "OPEN" : "closed")}, {(pausedLater ? "OPEN" : "closed")} 0.7 s later; ClosedByEscFrame {markFrame} (the Esc was read on frame {fakedAt})");
            if (PauseOpen()) { Menu.instance.Hide(); yield return Sec(0.7f); }
            UReset();
            yield return Sec(0.5f);

            // The refusal lasts for that one press only.
            yield return InjectEsc();
            bool next = PauseOpen();
            Check(next, "U11 the next Esc, with the panel closed, opens the pause menu as usual (the gate does not stick)", next ? "the pause menu opened" : "the pause menu did not open: the panel's refusal outlived its press");
            if (PauseOpen()) { Menu.instance.Hide(); yield return Sec(0.7f); }
        }

        // ---- U12-U14
        static IEnumerator UCloses()
        {
            UReset();
            yield return Sec(0.4f);

            TerritoryPanel.Open();
            yield return Sec(0.6f);
            bool wasOpen = TerritoryPanel.IsOpen;
            InventoryGui.instance.Show(null);
            yield return Sec(0.7f);
            bool closedByInventory = !TerritoryPanel.IsOpen;
            InventoryGui.instance.Hide();
            yield return Sec(0.6f);
            Check(wasOpen && closedByInventory, "U12 opening the inventory closes the panel", $"open before {wasOpen}; with the inventory up the panel is {(closedByInventory ? "closed" : "STILL OPEN")}");

            Minimap map = Minimap.instance;
            if (map == null) NotAssessed("U13 opening the large map closes the panel", "no Minimap in this game");
            else
            {
                TerritoryPanel.Open();
                yield return Sec(0.6f);
                bool open2 = TerritoryPanel.IsOpen;
                map.SetMapMode(Minimap.MapMode.Large);
                yield return Sec(0.7f);
                bool closedByMap = !TerritoryPanel.IsOpen;
                map.SetMapMode(Minimap.MapMode.Small);
                yield return Sec(0.6f);
                Check(open2 && closedByMap, "U13 opening the large map closes the panel", $"open before {open2}; with the large map up the panel is {(closedByMap ? "closed" : "STILL OPEN")}");
            }

            // The Close button: its click is set in the window callback (which Unity runs after OnGUI returns) and is read in the next pass (rule 10b).
            UReset();
            yield return Sec(0.3f);
            TerritoryPanel.Open();
            yield return Sec(0.6f);
            bool open3 = TerritoryPanel.IsOpen;
            TerritoryPanel.Win._closeClicked = true;   // what a click on the button sets
            yield return Sec(0.5f);
            Check(open3 && !TerritoryPanel.IsOpen, "U14 a click on Close (its flag, read in the next pass) closes the panel", $"open before {open3}; after the click {(TerritoryPanel.IsOpen ? "STILL OPEN" : "closed")}");
            UReset();
        }

        // ---- U15-U17
        static IEnumerator UDrag()
        {
            UReset();
            // A spot saved on a bigger screen: the largest value the entry takes, far past this screen.
            CSet(TSConfig.PanelX, 10000f);
            CSet(TSConfig.PanelY, 10000f);
            TerritoryPanel.Open();
            yield return Sec(0.8f);
            Rect off = TerritoryPanel.Win.Rect;
            Check(OnScreen(off), "U15 a spot saved far off the screen comes back on it", $"saved {TSConfig.PanelX.Value}, {TSConfig.PanelY.Value} on a {Screen.width}x{Screen.height} screen -> {R(off)}");
            TerritoryPanel.Close();
            TSConfig.PanelX.Value = -1f;
            TSConfig.PanelY.Value = -1f;
            yield return Sec(0.3f);

            if (!uMouseOk)
            {
                NotAssessed("U16 a dragged window is written to the config ONCE, when the mouse is let go", "the mouse button read could not be patched: " + uMouseWhy);
                NotAssessed("U17 it opens where it was left", "needs the drag (U16)");
                yield break;
            }

            TerritoryPanel.Open();
            yield return Sec(0.8f);
            TSWindow win = TerritoryPanel.Win;
            Rect r0 = win.Rect;
            xChanges = yChanges = 0;
            EventHandler countX = (s, e) => xChanges++;
            EventHandler countY = (s, e) => yChanges++;
            TSConfig.PanelX.SettingChanged += countX;
            TSConfig.PanelY.SettingChanged += countY;
            bool dirtyWhileHeld = true;
            int writesWhileHeldX, writesWhileHeldY, frames = 24;
            float slackY = Mathf.Max(0f, Screen.height - r0.height);
            try
            {
                fakeMouseHeld = true;
                for (int k = 1; k <= frames; k++)
                {
                    win._rect.x = Mathf.Max(0f, r0.x - 9f * k);
                    win._rect.y = Mathf.Min(r0.y + 3f * k, r0.y + slackY);
                    win._positionDirty = true;
                    yield return null;
                    dirtyWhileHeld &= win._positionDirty;
                }
                writesWhileHeldX = xChanges;
                writesWhileHeldY = yChanges;
                Rect moved = win.Rect;
                fakeMouseHeld = false;
                yield return Sec(0.6f);
                int afterX = xChanges, afterY = yChanges;
                yield return Sec(0.8f);
                int laterX = xChanges, laterY = yChanges;

                Check(dirtyWhileHeld && writesWhileHeldX == 0 && writesWhileHeldY == 0,
                    $"U16 while the button is held the position stays dirty and nothing is written ({frames} dragged frames)",
                    $"window {R(r0)} -> {R(moved)}; config writes while held: X {writesWhileHeldX}, Y {writesWhileHeldY} (a write per frame would be {frames}); still dirty at every frame: {dirtyWhileHeld}");
                bool once = afterX == 1 && afterY <= 1 && laterX == afterX && laterY == afterY;
                bool value = Mathf.Approximately(TSConfig.PanelX.Value, Mathf.Round(moved.x)) && Mathf.Approximately(TSConfig.PanelY.Value, Mathf.Round(win.Rect.y));
                Check(once && value && !win._positionDirty, "U17 let go, the two config entries are written ONCE with the final spot, and not again",
                    $"config writes after the release: X {afterX}, Y {afterY} (1 and at most 1 expected); 0.8 s later X {laterX}, Y {laterY}; config now {TSConfig.PanelX.Value}, {TSConfig.PanelY.Value} for a window at {R(win.Rect)}; dirty {win._positionDirty}");
            }
            finally
            {
                fakeMouseHeld = false;
                TSConfig.PanelX.SettingChanged -= countX;
                TSConfig.PanelY.SettingChanged -= countY;
            }

            // Reopens where it was left.
            float savedX = TSConfig.PanelX.Value, savedY = TSConfig.PanelY.Value;
            TerritoryPanel.Close();
            yield return Sec(0.4f);
            TerritoryPanel.Open();
            yield return Sec(0.8f);
            Rect back = TerritoryPanel.Win.Rect;
            Check(Mathf.Approximately(back.x, savedX) && Mathf.Approximately(back.y, savedY), "U18 closed and opened again, it is where it was left", $"saved {savedX}, {savedY}; now {R(back)}");
            TerritoryPanel.Close();
        }

        // ---- U20-U26
        static IEnumerator UTabs()
        {
            UReset();
            CSet(TSConfig.PanelX, -1f);
            CSet(TSConfig.PanelY, -1f);
            CSet(TSConfig.PanelScale, 1f);
            if (siteOk && uKeepId != 0)
            {
                yield return MoveTo(siteAt);
                yield return WaitFor(() => Presence.Current != null && Presence.Current.Id == uKeepId, 8f);
            }
            TerritoryPanel.Open();
            yield return Sec(0.6f);

            var tabs = new (string id, TerritoryPanel.Tab tab, string label)[]
            {
                ("U20", TerritoryPanel.Tab.Here, "Here"),
                ("U21", TerritoryPanel.Tab.All, "All"),
                ("U22", TerritoryPanel.Tab.Rules, "Rules (editing the keep)"),
                ("U23", TerritoryPanel.Tab.Members, "Members (editing the keep)"),
                ("U24", TerritoryPanel.Tab.Place, "Place (editing the keep)"),
            };
            var shots = new List<string>();
            foreach (var t in tabs)
            {
                int mark = ErrorWatch.Mark();
                if (t.tab >= TerritoryPanel.Tab.Rules && uKeepId != 0 && TerritoryIndex.Find(uKeepId) != null) TerritoryPanel.BeginEdit(TerritoryIndex.Find(uKeepId), -1);
                TerritoryPanel._tab = t.tab;
                yield return Sec(2.0f);
                string shot = "U-tab-" + t.tab.ToString().ToLowerInvariant();
                yield return Shot(shot);
                shots.Add(shot);
                List<string> lines = ErrorWatch.Since(mark);
                List<string> ours = lines.Where(l => ErrorWatch.MentionsMod(l) || l.IndexOf("Getting control", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                bool drawn = TerritoryPanel.IsOpen && TerritoryPanel.Win.Rect.width > 100f;
                if (ours.Count == 0 && drawn)
                    Result("PASS", $"{t.id} the {t.label} tab draws for 2 s with no error line and no 'Getting control' exception",
                        lines.Count == 0 ? $"0 error lines; window {R(TerritoryPanel.Win.Rect)}" : $"none from the mod; {lines.Count} other error line(s): {string.Join(" || ", lines.Take(2).Select(Short))}");
                else
                    Check(false, $"{t.id} the {t.label} tab draws for 2 s with no error line and no 'Getting control' exception", drawn ? $"{ours.Count} line(s): {string.Join(" || ", ours.Take(3).Select(Short))}" : "the panel was not open");
            }
            // The outpost section of the Rules tab is drawn only over an outpost.
            if (uPostId != 0 && TerritoryIndex.Find(uPostId) != null)
            {
                int mark = ErrorWatch.Mark();
                TerritoryPanel.BeginEdit(TerritoryIndex.Find(uPostId), -1);
                TerritoryPanel._tab = TerritoryPanel.Tab.Rules;
                yield return Sec(2.0f);
                yield return Shot("U-tab-rules-outpost");
                shots.Add("U-tab-rules-outpost");
                List<string> lines = ErrorWatch.Since(mark);
                List<string> ours = lines.Where(l => ErrorWatch.MentionsMod(l) || l.IndexOf("Getting control", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                Check(ours.Count == 0 && TerritoryPanel.IsOpen, "U25 the Rules tab over a capturable outpost (its outpost section) draws for 2 s with no error line",
                    ours.Count == 0 ? $"0 lines from the mod; {lines.Count} line(s) in all" : string.Join(" || ", ours.Take(3).Select(Short)));
            }
            else NotAssessed("U25 the Rules tab over a capturable outpost draws without an error", "the outpost the phase made is not in the list (U-Post)");

            TerritoryPanel.EndEdit();
            TerritoryPanel.Close();
            yield return Sec(0.5f);

            int written = shots.Count(s => { try { var f = new FileInfo(Path.Combine(Img, s + ".png")); return f.Exists && f.Length > 1000; } catch { return false; } });
            string footer = TSLocalization.L("ts_panel_footer", TSConfig.PanelKey.Value.ToString());
            string close = TSLocalization.L("ts_panel_close");
            Check(written == shots.Count && footer != "ts_panel_footer" && footer.Length > 0 && close != "ts_panel_close" && close.Length > 0,
                "U26 the screenshots with the footer and the Close button were written (look at them), and both are words in this language",
                $"{written} of {shots.Count} screenshots in {Img}; footer '{footer}', Close '{close}'");
        }

        // ---- U99
        static IEnumerator UNotAssessed()
        {
            NotAssessed("U99 a real mouse drag by an empty part of the window, a real Esc key, a real click on the Close button",
                "a plugin cannot inject real input into IMGUI: each was driven by the state it sets (a held mouse button read, a one-frame Esc read, the Close flag), so GUI.DragWindow's own hit test " +
                "(a press on an empty part drags, a press on a control does not) and the button's own click are not exercised");
            yield break;
        }
    }
}
