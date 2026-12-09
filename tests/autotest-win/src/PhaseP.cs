// Phase P: the world's PvP rule (0.6.0, Core/WorldSettings.cs) on a real client, in a single-player world.
//
// What a player's game does, which nothing off-game can show: Rules/Presence.cs holds the player's own PvP flag to the rule in
// force (the territory's own, else the world's), the inventory toggle locks and unlocks, the player's own choice comes back, the
// admin's command and a file reload reach the game, the panel draws its new rows, and the banner's notch shows the rule in force.
//
// NOT covered here: a second player (nobody is ever hit), remote clients of a dedicated server, a mouse click on the panel's row
// (the row's button sends the same request the console command does).
using System;
using System.Collections;
using System.IO;
using System.Linq;
using TerroritySmellatory;
using UnityEngine;
using UnityEngine.UI;

namespace TerrAutoTest
{
    public partial class AutoTest
    {
        static string State()
        {
            Player p = Player.m_localPlayer;
            Territory here = Presence.Current;
            return $"world {WorldSettings.PvP}, standing in {(here != null ? "'" + here.DisplayName + "' (pvp " + here.PvP + ")" : "open country")}, " +
                   $"player PvP {(p != null && p.IsPVPEnabled() ? "ON" : "off")}, held at {(Presence.ForcedPvP.HasValue ? (Presence.ForcedPvP.Value ? "on" : "off") : "nothing")}";
        }

        /// <summary>Waits until the player's game shows this, then records it either way with what the game says.</summary>
        static IEnumerator Expect(string name, Func<bool> cond, float timeout = 4f)
        {
            yield return WaitFor(cond, timeout);
            Check(waitOk, name, State());
        }

        static void Run(string command)
        {
            Log("console> " + command);
            global::Console.instance.TryRunCommand(command);
        }

        static IEnumerator MoveTo(Vector3 xz)
        {
            Player p = Player.m_localPlayer;
            Vector3 t = OnGround(xz) + Vector3.up * 0.6f;
            p.transform.position = t;
            Rigidbody body = p.GetComponent<Rigidbody>();
            if (body != null) { body.position = t; body.velocity = Vector3.zero; }
            Physics.SyncTransforms();
            yield return Sec(1.2f);
        }

        static Territory Record(string name, Vector3 at, float radius, PvPRule pvp, TerritoryFlags flags) => new Territory
        {
            Name = name,
            Kind = TerritoryShapeKind.Circle,
            X = at.x,
            Y = at.y,
            Z = at.z,
            HalfX = radius,
            HalfZ = radius,
            PvP = pvp,
            Flags = flags,
            ParentId = 0
        };

        static Territory Named(string name) => TerritoryIndex.All.FirstOrDefault(t => t.Name == name);

        static bool Forced(bool on) => Presence.ForcedPvP == on && Player.m_localPlayer.IsPVPEnabled() == on;

        IEnumerator PhaseP()
        {
            Player p = Player.m_localPlayer;
            Toggle toggle = InventoryGui.instance.m_pvp;
            Vector3 home = p.transform.position;
            Vector3 plotAt = home + new Vector3(90f, 0f, 0f);
            Vector3 wild = home + new Vector3(0f, 0f, 90f);

            // ---- P0: a fresh world, as the mod leaves it
            yield return WaitFor(() => TerritoryClient.HasSnapshot, 20f);
            Check(waitOk && TerritoryClient.IsAdmin, "P00 this game has the territory list and is its own admin (single player is the host)", $"snapshot {TerritoryClient.HasSnapshot}, admin {TerritoryClient.IsAdmin}");
            Check(TerritoryIndex.All.Count == 0 && WorldSettings.PvP == PvPRule.Unchanged, "P01 a new world has no territories and no world rule", $"{TerritoryIndex.All.Count} territories; {State()}");
            Check(!p.IsPVPEnabled() && Presence.ForcedPvP == null, "P02 with no rule anywhere, PvP is the player's own toggle (off) and nothing is held", State());

            // ---- P1: the world's rule switched on, by the console command an admin types
            Run("terr_world pvp on");
            yield return Expect("P10 'terr_world pvp on': the world's rule is Forced on", () => WorldSettings.PvP == PvPRule.ForcedOn);
            Check(TerritoryClient.LastResultOk && TerritoryClient.LastResult.Contains("World rule saved"), "P11 the server answered that it saved the rule", TerritoryClient.LastResult);
            yield return Expect("P12 in open country the player's PvP goes ON and is held there", () => Presence.Current == null && Forced(true));

            string file = TerritoryStore.FilePath;
            string text = File.Exists(file) ? File.ReadAllText(file) : "";
            // The file's version is 8 since 0.7.0 (outposts): read from the build this driver was compiled against, and the driver is rebuilt with the mod.
            Check(text.Contains("\"worldPvp\": \"ForcedOn\"") && text.Contains($"\"version\": {TerritoryJson.FileVersion}"), $"P13 the world's territory file holds \"worldPvp\": \"ForcedOn\" at version {TerritoryJson.FileVersion}", File.Exists(file) ? file : "no file at " + file);

            // The inventory's toggle: shown on, locked, and a click on it changes nothing.
            InventoryGui.instance.Show(null);
            yield return Sec(1.0f);
            Check(toggle.isOn && !toggle.interactable, "P14 the inventory's PvP toggle shows ON and is locked", $"isOn {toggle.isOn}, interactable {toggle.interactable}");
            toggle.isOn = false;   // what a click would do if the toggle took one
            yield return Sec(0.6f);
            Check(toggle.isOn && p.IsPVPEnabled(), "P15 flipping the locked toggle is undone at once: PvP stays ON", $"isOn {toggle.isOn}; {State()}");
            yield return Shot("P1-inventory-pvp-locked-on");
            InventoryGui.instance.Hide();
            yield return Sec(0.5f);

            // ---- P2: a safe-haven town in the war world
            TerritoryClient.Send(RequestOp.Create, Record("Haven", home, 30f, PvPRule.ForcedOff, TerritoryFlags.Announce | TerritoryFlags.ShowOnMap));
            yield return WaitFor(() => Named("Haven") != null, 5f);
            Check(waitOk, "P20 a territory 'Haven' (PvP Forced off) is created round the player", TerritoryClient.LastResult);
            yield return Expect("P21 inside the haven the player's PvP goes OFF and is held there", () => Presence.Current != null && Presence.Current.Name == "Haven" && Forced(false));
            Check(WorldSettings.EffectivePvP(Presence.Current) == PvPRule.ForcedOff && WorldSettings.PvP == PvPRule.ForcedOn, "P22 the rule in force there is the haven's own, the world's unchanged", State());

            // ---- P3: a plot that sets no PvP rule - the world's rule holds in it
            TerritoryClient.Send(RequestOp.Create, Record("Plot", plotAt, 20f, PvPRule.Unchanged, TerritoryFlags.Announce | TerritoryFlags.ShowOnMap | TerritoryFlags.BuildProtect));
            yield return WaitFor(() => Named("Plot") != null, 5f);
            Check(waitOk && Named("Plot").PvP == PvPRule.Unchanged, "P30 a territory 'Plot' (PvP Players choose) is created 90 m away", TerritoryClient.LastResult);
            yield return MoveTo(plotAt);
            yield return Expect("P31 walking into the plot: PvP is ON and held (the world's rule, the plot sets none)", () => Presence.Current != null && Presence.Current.Name == "Plot" && Forced(true), 6f);
            Check(WorldSettings.InheritedLine(Presence.Current != null ? Presence.Current.PvP : PvPRule.ForcedOff, WorldSettings.PvP) == "PvP: forced on (the world's rule)", "P32 the plot's card line says the world's rule holds", State());

            // The entry banner for the plot carries the RED "PvP: On" line under its name (0.7.1; it replaced the notch's gem): the rule in
            // force, not the plot's own "Players choose".
            yield return WaitFor(() => EntryBanner._mine != null, 15f);
            Transform lineT = EntryBanner._mine != null ? global::Utils.FindChild(EntryBanner._mine.transform, "TS_PvPLine") : null;
            TMPro.TMP_Text lineText = lineT != null ? lineT.GetComponent<TMPro.TMP_Text>() : null;
            bool oldGem = EntryBanner._mine != null && global::Utils.FindChild(EntryBanner._mine.transform, "TS_PvPNotchGem") != null;
            Check(lineText != null && lineText.text == "<color=#E23B3B>PvP: On</color>" && !oldGem,
                "P33 the plot's entry banner says PvP: On in red under its name, and has no gem", EntryBanner._mine == null ? "no banner of ours came up within 15 s" : lineText == null ? "the banner has no PvP line" : $"line '{lineText.text}', old gem {oldGem}");
            yield return Shot("P3-plot-banner-red-notch");

            // ---- P4: back out into open country
            yield return MoveTo(wild);
            yield return Expect("P40 out in open country again: PvP stays ON and held", () => Presence.Current == null && Forced(true), 6f);

            // ---- P5: the panel draws its new rows (looked at afterwards in the screenshots), without an error
            int mark = ErrorWatch.Mark();
            TerritoryPanel.Open();
            yield return Sec(1.0f);
            Check(TerritoryPanel.IsOpen, "P50 the territory panel opens", $"IsOpen {TerritoryPanel.IsOpen}");
            TerritoryPanel._tab = TerritoryPanel.Tab.Here;
            yield return Sec(1.0f);
            yield return Shot("P5-panel-here-open-country");
            TerritoryPanel._tab = TerritoryPanel.Tab.All;
            yield return Sec(1.5f);
            yield return Shot("P5-panel-all-world-pvp-row");
            Territory haven = Named("Haven");
            if (haven != null) TerritoryPanel.BeginEdit(haven, -1);
            yield return Sec(1.5f);
            yield return Shot("P5-panel-rules-haven");
            TerritoryPanel.EndEdit();
            TerritoryPanel.Close();
            yield return Sec(0.5f);
            var panelErrors = ErrorWatch.Since(mark);
            Check(panelErrors.Count == 0, "P51 the Here, All and Rules tabs drew for 4 s with no error or exception line", panelErrors.Count == 0 ? "0 lines" : string.Join(" || ", panelErrors.Take(3).Select(Short)));

            // ---- P5b (0.7.1): duel ground - a war zone whatever the world says, named on the Here card (the README's NEW IN shot)
            Vector3 ringAt = home + new Vector3(-90f, 0f, 0f);
            TerritoryClient.Send(RequestOp.Create, Record("Ring of Ymir", ringAt, 20f, PvPRule.Unchanged,
                TerritoryFlags.Announce | TerritoryFlags.ShowOnMap | TerritoryFlags.ShowBorder | TerritoryFlags.Duel));
            yield return WaitFor(() => Named("Ring of Ymir") != null, 5f);
            Territory ring = Named("Ring of Ymir");
            Check(waitOk && ring != null && ring.IsDuel && ring.PvP == PvPRule.ForcedOn, "P52 a duel ground 'Ring of Ymir' is created, and the server holds it to PvP Forced on",
                ring == null ? TerritoryClient.LastResult : $"duel {ring.IsDuel}, pvp {ring.PvP}");
            yield return MoveTo(ringAt);
            yield return Expect("P53 on the duel ground the player's PvP is ON and held there", () => Presence.Current != null && Presence.Current.Name == "Ring of Ymir" && Forced(true), 6f);
            mark = ErrorWatch.Mark();
            TerritoryPanel.Open();
            TerritoryPanel._tab = TerritoryPanel.Tab.Here;
            yield return Sec(1.5f);
            yield return Shot("P5b-panel-here-duel-ground");
            // The duel ring's own options (the owner, on the README shots: "retake of terrority options"): its Rules tab, scrolled down to the
            // Players section where the Duel ground switch sits, at two depths so one of them frames the row whole.
            if (ring != null) TerritoryPanel.BeginEdit(ring, -1);
            yield return Sec(1.2f);
            TerritoryPanel._scroll = new Vector2(0f, 560f);
            yield return Sec(1.0f);
            yield return Shot("P5c-panel-rules-duel-a");
            TerritoryPanel._scroll = new Vector2(0f, 760f);
            yield return Sec(1.0f);
            yield return Shot("P5c-panel-rules-duel-b");
            TerritoryPanel.EndEdit();
            TerritoryPanel.Close();
            yield return Sec(0.5f);
            panelErrors = ErrorWatch.Since(mark);
            Check(panelErrors.Count == 0, "P54 the Here card drew on duel ground with no error or exception line", panelErrors.Count == 0 ? "0 lines" : string.Join(" || ", panelErrors.Take(3).Select(Short)));
            yield return MoveTo(wild);

            // ---- P6: a hand edit of the file, and terr_reload
            text = File.ReadAllText(file);
            Check(text.Contains("\"Haven\"") && text.Contains("\"Plot\"") && text.Contains("\"worldPvp\": \"ForcedOn\""), "P60 the file holds both territories and the world's rule", file);
            File.WriteAllText(file, text.Replace("\"worldPvp\": \"ForcedOn\"", "\"worldPvp\": \"ForcedOff\""));
            Run("terr_reload");
            yield return Expect("P61 after a hand edit to ForcedOff and 'terr_reload': the world's rule is Forced off", () => WorldSettings.PvP == PvPRule.ForcedOff, 6f);
            yield return Expect("P62 in open country the player's PvP goes OFF and is held there", () => Presence.Current == null && Forced(false));
            Check(TerritoryIndex.All.Count == 3, "P63 all three territories survived the reload (Haven, Plot, and 0.7.1's duel ground)", $"{TerritoryIndex.All.Count} territories");
            yield return MoveTo(plotAt);
            yield return Expect("P64 in the plot (no rule of its own): OFF, the world's rule", () => Presence.Current != null && Presence.Current.Name == "Plot" && Forced(false), 6f);

            // ---- P7: no world rule again - the player's own choice comes back, and the toggle is theirs
            yield return MoveTo(wild);
            Run("terr_world pvp choose");
            yield return Expect("P70 'terr_world pvp choose': no world rule", () => WorldSettings.PvP == PvPRule.Unchanged);
            yield return Expect("P71 in open country nothing is held, and PvP is the player's own choice from before (off)", () => Presence.Current == null && Presence.ForcedPvP == null && !p.IsPVPEnabled());
            InventoryGui.instance.Show(null);
            yield return Sec(1.0f);
            Check(toggle.interactable && !toggle.isOn, "P72 the inventory's PvP toggle is unlocked and shows off", $"isOn {toggle.isOn}, interactable {toggle.interactable}");
            toggle.isOn = true;   // the player chooses PvP on
            yield return Sec(0.8f);
            Check(p.IsPVPEnabled() && Presence.ForcedPvP == null, "P73 the player switches PvP on with the toggle: it takes", State());
            InventoryGui.instance.Hide();
            yield return Sec(0.5f);

            // ---- P8: a rule takes over and lets go - the choice made in P73 (on) is what comes back
            Run("terr_world pvp off");
            yield return Expect("P80 'terr_world pvp off': PvP goes OFF and is held, over the player's own choice", () => WorldSettings.PvP == PvPRule.ForcedOff && Forced(false));
            Run("terr_world pvp choose");
            yield return Expect("P81 the rule lifted: the player's own choice (ON) is handed back", () => WorldSettings.PvP == PvPRule.Unchanged && Presence.ForcedPvP == null && p.IsPVPEnabled());
            Check(toggle.isOn, "P82 and the inventory toggle shows it", $"isOn {toggle.isOn}");

            // ---- P9: with no world rule a territory's own rule is all there is (0.5.x behaviour)
            yield return MoveTo(home);
            yield return Expect("P90 no world rule, inside the haven: OFF and held (the haven's own rule)", () => Presence.Current != null && Presence.Current.Name == "Haven" && Forced(false), 6f);
            yield return MoveTo(plotAt);
            yield return Expect("P91 no world rule, inside the plot: nothing held, the player's own choice (ON)", () => Presence.Current != null && Presence.Current.Name == "Plot" && Presence.ForcedPvP == null && p.IsPVPEnabled(), 6f);

            // ---- P10: an answer for nonsense, and the war world left in place at the end
            Run("terr_world pvp sometimes");
            yield return Sec(0.5f);
            Check(WorldSettings.PvP == PvPRule.Unchanged, "P100 'terr_world pvp sometimes' changes nothing", State());
            Run("terr_world pvp on");
            yield return Expect("P101 'terr_world pvp on' again: ON and held in the plot", () => WorldSettings.PvP == PvPRule.ForcedOn && Forced(true));
            text = File.ReadAllText(file);
            Check(text.Contains("\"worldPvp\": \"ForcedOn\"") && text.Contains("\"Haven\"") && text.Contains("\"Plot\""), "P102 the file ends with the war world and both territories", file);
            try { File.Copy(file, Path.Combine(Out, "world-file-at-end.json"), true); } catch { }
        }
    }
}
