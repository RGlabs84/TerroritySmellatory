// Phase C: capturable outposts (0.7.0) on a real client, in a single-player world - this game is the server AND the player (the listen-host
// path), so Capture.Tick, CaptureStandards and CaptureClient.DeliverLocal all run for real, against a real ZNetScene, real ZDOs and the
// real MessageHud. Written 2026-12-07 on top of 0.7.0's spine, server (B) and player side (D) and the war-camp kit 0.2.0.
//
// TWO MODES, picked by the runner (TS_AUTOTEST_KIT, and checked against the game itself in C00):
//   WITH THE KIT    GuildyMcWarface is installed in the private client copy, so ZNetScene has OP_Standard: a held outpost has a standard whose
//                   breaking makes it neutral; players found outposts by building one; a supply cache is filled.
//   WITHOUT THE KIT no OP_ prefab exists: an outpost is taken by holding the ground (CaptureMath.Step's second rule).
//
// WHAT IT DRIVES (and what it does not): every outpost is made through the mod's own request path (TerritoryClient.Send, the call the
// panel and terr_place end in) and the console commands terr_holder / terr_standard / terr_reload are TYPED, so the server's own handlers
// run. The player is a real player: standing in a circle is the server reading its character ZDO. What the driver cannot do in one process
// is be TWO players, so every check that needs one is listed at the end as NOT ASSESSED (result kind "NA"), never left out. Two things are
// stood in for, each said where it happens: a hammer's placement ghost (the founding checks put a plain object where the ghost would be and
// call the same Player.TryPlacePiece the hammer calls; a placement that is allowed goes through Player.PlacePiece, the way the kit's own rig
// builds pieces) and the game's placement-ghost build question (PrivateArea.CheckAccess inside the BuildScope the mod raises round it).
//
// SERVER SETTINGS are set through the mod's own config entries at run time (CSet) and put back in the end. The captured outposts take 30 s
// (CaptureSeconds' minimum); the whole phase is meant to take about six minutes of game time. Every wait has a timeout that FAILS its check
// with what it last saw.
//
// WHAT THIS FILE CALLS in the mod (what a rename there would break): Capture.PhaseOf/ShieldOf; CaptureStandards.KitPresent;
// CaptureView.Status/StatusAt; CaptureClientMath.Bar/BarModel/BarKind/Clock; CaptureHud._model/_sentence; CaptureRules.MayPlaceStandard/
// Ledger/StandardCost; BuildScope.Enter/Exit; EntryBanner._mine; Sanctuary.Hash; Presence.Current; TerritoryClient.Send/Bypass/AdminsBypass/
// LastResult(Ok); TerritoryStore.Get/FilePath/Territories; TerritoryIndex.All/Find; TerritoryJson.Read/Write; TSConfig.<settings>;
// TSLocalization.L and the ts_capture_* keys; SupplyMath.ParseItems/ParseBiomeItems/ItemsFor; Territory's capture members.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using TerroritySmellatory;
using TMPro;
using UnityEngine;

namespace TerrAutoTest
{
    public partial class AutoTest
    {
        // ------------------------------------------------------------------------------------------ what the game said
        struct Said { public float At; public MessageHud.MessageType Type; public string Text; }

        static readonly List<Said> said = new List<Said>();
        static bool saidHooked;

        static void SawMessage(MessageHud.MessageType type, string text)
        {
            lock (said) said.Add(new Said { At = Time.realtimeSinceStartup, Type = type, Text = text ?? "" });
        }

        static void HookMessages()
        {
            if (saidHooked) return;
            saidHooked = true;
            try
            {
                new Harmony("wubarrk.terrautotest.messages").Patch(AccessTools.Method(typeof(MessageHud), nameof(MessageHud.ShowMessage)),
                    postfix: new HarmonyMethod(typeof(AutoTest), nameof(SawMessage)));
                Log("C: watching MessageHud.ShowMessage");
            }
            catch (Exception e) { Log("C: could not watch MessageHud: " + e.Message); }
        }

        static int SaidMark() { lock (said) return said.Count; }

        static string SaidSince(int mark, Func<string, bool> match)
        {
            lock (said)
                for (int i = mark; i < said.Count; i++)
                    if (match(said[i].Text)) return said[i].Text;
            return null;
        }

        static string SaidLast(int mark, int n = 3)
        {
            lock (said) return string.Join(" | ", said.Skip(mark).Reverse().Take(n).Reverse().Select(s => $"{s.Type}: {s.Text.Replace("\n", " / ")}"));
        }

        // ------------------------------------------------------------------------------------------ state of the phase
        static bool cKit;                       // the game has OP_Standard
        static int cId;                         // the main outpost's territory id
        static string cOutpost = "Hrafnvirki";  // its name
        static Vector3 cMid;                    // its capture point (the middle of its ground)
        static bool cHave;                      // the main outpost exists (later segments need it)
        static long cPid;
        static string cMe;
        static Vector3 cF1, cF2;
        static bool cSites;                     // the main outpost's site was found: C02 to C106 need only this
        static bool cF1Ok, cF2Ok;               // the two founding sites (kit only): the founding segment needs them, nothing else does
        static float cHeldAt;                   // realtimeSinceStartup when the main outpost was last made held by the admin command
        static long cFirstCaptured;             // the capture time the admin command gave it: a capture later on must move it
        static readonly List<Action> cRestore = new List<Action>();

        static readonly int HOutpost = "OP_outpost".GetStableHashCode();
        static readonly int HHolderPlayer = "OP_holderPlayer".GetStableHashCode();
        static readonly int HHolderName = "OP_holderName".GetStableHashCode();
        static readonly int HShield = "OP_shield".GetStableHashCode();
        static readonly int HShieldWhy = "OP_shieldWhy".GetStableHashCode();
        static readonly int HNoCount = "TS_noCount".GetStableHashCode();

        /// <summary>A setting changed for the run, and put back by <see cref="CPutBack"/>.</summary>
        static void CSet<T>(ConfigEntry<T> entry, T value)
        {
            T old = entry.Value;
            cRestore.Add(() => entry.Value = old);
            entry.Value = value;
        }

        static void CPutBack()
        {
            for (int i = cRestore.Count - 1; i >= 0; i--)
                try { cRestore[i](); } catch (Exception e) { Log("C: could not put a setting back: " + e.Message); }
            cRestore.Clear();
            try { TerritoryClient.Send(RequestOp.Refresh); } catch { }
        }

        static void NotAssessed(string name, string why) => Result("NA", name, why);

        // ------------------------------------------------------------------------------------------ small helpers
        static float Flat(Vector3 p, Vector3 q) { float dx = p.x - q.x, dz = p.z - q.z; return Mathf.Sqrt(dx * dx + dz * dz); }

        static Territory Stored(int id) => TerritoryStore.Get(id);

        static string Ago(long ticks) => ticks <= 0L ? "never" : $"{(DateTime.UtcNow.Ticks - ticks) / (double)TimeSpan.TicksPerSecond:0} s ago";

        static IEnumerator CExpect(string name, Func<bool> cond, float timeout, Func<string> describe)
        {
            yield return WaitFor(cond, timeout);
            string d;
            try { d = describe(); } catch (Exception e) { d = "(could not describe: " + e.Message + ")"; }
            Check(waitOk, name, waitOk ? d : $"not within {timeout:0} s - last seen: {d}");
        }

        /// <summary>What the mod says about one outpost, for the detail of a check.</summary>
        static string CState(int id = 0)
        {
            if (id == 0) id = cId;
            Territory t = Stored(id);
            CaptureStatus st = CaptureView.Status;
            Player p = Player.m_localPlayer;
            string rec = t == null ? "no record" : t.IsHeld ? $"held by {t.HolderName}{(t.HolderPlayerId == cPid ? " (me)" : "")}, taken {Ago(t.CapturedUtcTicks)}" : "neutral";
            string where = "";
            if (t != null && p != null)
            {
                t.GetStandardPoint(out float cx, out float cz);
                where = $", {Flat(p.transform.position, new Vector3(cx, 0f, cz)):0.#} m from its capture point";
            }
            string stNow = st == null ? "none" : $"{st.Phase} {st.Progress * 100f:0}% shield {st.Shield}{(st.LockSecondsLeft > 0 ? $" lock {st.LockSecondsLeft} s" : "")} (outpost #{st.TerritoryId})";
            string stand = cKit ? $", {CStandards().Count(z => z.GetInt(HOutpost, 0) == id)} standard(s)" : "";
            return $"#{id}: {rec}{where}; server phase {Capture.PhaseOf(id)}, shield {Capture.ShieldOf(id)}; the player is told: {stNow}{stand}";
        }

        // ------------------------------------------------------------------------------------------ the standards (kit)
        /// <summary>Every OP_Standard ZDO in the world: the server's own iterative scan, run to the end in one go (a small world).</summary>
        static List<ZDO> CStandards()
        {
            var all = new List<ZDO>();
            if (ZDOMan.instance == null) return all;
            int index = 0, guard = 0;
            while (!ZDOMan.instance.GetAllZDOsWithPrefabIterative("OP_Standard", all, ref index) && guard++ < 20000) { }
            return all.Where(z => z != null && z.IsValid()).ToList();
        }

        static ZDO CStandardOf(int id) => CStandards().FirstOrDefault(z => z.GetInt(HOutpost, 0) == id);

        static WearNTear CWear(ZDO z)
        {
            GameObject go = z != null && ZNetScene.instance != null ? ZNetScene.instance.FindInstance(z.m_uid) : null;
            return go != null ? go.GetComponent<WearNTear>() : null;
        }

        static float CHealth(ZDO z, WearNTear w) => z.GetFloat(ZDOVars.s_health, w != null ? w.m_health : 0f);

        static string CKeys(ZDO z) => z == null ? "no standard" :
            $"OP_outpost {z.GetInt(HOutpost, 0)}, OP_holderPlayer {z.GetLong(HHolderPlayer, 0L)}, OP_holderName '{z.GetString(HHolderName, "")}', OP_shield {z.GetInt(HShield, 0)}, OP_shieldWhy {z.GetInt(HShieldWhy, 0)}, at ({z.GetPosition().x:0.#}, {z.GetPosition().z:0.#}), health {(z.GetFloat(ZDOVars.s_health, -1f) < 0f ? "full" : z.GetFloat(ZDOVars.s_health, -1f).ToString("0"))}";

        static void CHit(WearNTear w, float perType)
        {
            var hit = new HitData { m_point = w.transform.position + Vector3.up, m_dir = Vector3.forward, m_toolTier = 20 };
            hit.m_damage.m_blunt = perType;
            hit.m_damage.m_slash = perType;
            hit.m_damage.m_pierce = perType;
            hit.m_damage.m_chop = perType;
            hit.m_damage.m_pickaxe = perType;
            hit.m_damage.m_fire = perType;
            hit.SetAttacker(Player.m_localPlayer);
            w.Damage(hit);
        }

        // ------------------------------------------------------------------------------------------ the player
        static IEnumerator CStand(Vector3 at, float settle = 1.4f)
        {
            Player me = Player.m_localPlayer;
            Vector3 t = OnGround(at) + Vector3.up * 0.35f;
            me.transform.position = t;
            Rigidbody body = me.GetComponent<Rigidbody>();
            if (body != null) { body.position = t; body.velocity = Vector3.zero; }
            Physics.SyncTransforms();
            yield return Sec(settle);   // the server reads the character's ZDO: let it catch up
        }

        static bool cTravelOk;
        static IEnumerator CTravel(Vector3 to)
        {
            Player me = Player.m_localPlayer;
            cTravelOk = false;
            Vector3 target = new Vector3(to.x, WorldGenerator.instance.GetHeight(to.x, to.z) + 1.5f, to.z);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 30f)
            {
                if (me.TeleportTo(target, me.transform.rotation, true)) { cTravelOk = true; break; }
                yield return Sec(0.5f);
            }
            if (!cTravelOk) { Log("C: TeleportTo was refused for 30 s"); yield break; }
            yield return Sec(2f);
            yield return WaitFor(() => !me.IsTeleporting() && ZoneSystem.instance.IsActiveAreaLoaded(), 180f);
            yield return Sec(2.5f);
        }

        static void CHealthy() { Player me = Player.m_localPlayer; if (me != null && !me.IsDead()) me.SetHealth(me.GetMaxHealth()); }

        /// <summary>An admin in god or ghost mode is not counted (rule 5): the presence checks need the player to be an ordinary one.</summary>
        static IEnumerator CCounted(bool counted)
        {
            Player me = Player.m_localPlayer;
            me.SetGodMode(!counted);
            me.SetGhostMode(!counted);
            yield return WaitFor(() => me.m_nview.GetZDO().GetBool(HNoCount, false) == !counted, 4f);
            Log($"C: the player is {(counted ? "counted" : "not counted")} (god {me.InGodMode()}, ghost {me.InGhostMode()}, TS_noCount {me.m_nview.GetZDO().GetBool(HNoCount, false)})");
        }

        // ------------------------------------------------------------------------------------------ the capture bar, as the player's game shows it
        /// <summary>CaptureHud.Refresh's own question, asked here: what would the bar show for this outpost right now.</summary>
        static CaptureClientMath.BarModel CBar(int id)
        {
            Player me = Player.m_localPlayer;
            CaptureStatus st = CaptureView.Status;
            Territory post = TerritoryIndex.Find(id);
            if (me == null || st == null || post == null || st.TerritoryId != id) return default(CaptureClientMath.BarModel);
            Territory here = Presence.Current;
            bool inTerritory = here != null && here.Id == post.Id;
            post.GetStandardPoint(out float cx, out float cz);
            bool inCircle = CaptureMath.InCircle(me.transform.position.x, me.transform.position.z, cx, cz, TSConfig.CaptureRadius.Value);
            return CaptureClientMath.Bar(st, Time.time - CaptureView.StatusAt, inTerritory, inCircle);
        }

        static string CBarText(CaptureClientMath.BarModel m) => $"{m.Kind}{(m.Kind == CaptureClientMath.BarKind.None ? "" : $" {m.Percent}% side '{m.Side}' lock {m.LockSeconds} s")}";

        /// <summary>The sentence CaptureHud words for a model (CaptureHud.BuildWords' own switch), in English: what the check expects to find on screen.</summary>
        static string CSentence(CaptureClientMath.BarModel m, string outpost)
        {
            string side = m.Side != null && m.Side.Length > 0 ? m.Side : TSLocalization.L("ts_capture_someone");
            switch (m.Kind)
            {
                case CaptureClientMath.BarKind.Rising: return TSLocalization.L("ts_capture_hud_rising", side);
                case CaptureClientMath.BarKind.Falling: return TSLocalization.L("ts_capture_hud_falling", side);
                case CaptureClientMath.BarKind.Contested: return TSLocalization.L("ts_capture_hud_contested");
                case CaptureClientMath.BarKind.ShieldAway: return TSLocalization.L("ts_capture_hud_shield_away", outpost);
                case CaptureClientMath.BarKind.ShieldLocked: return TSLocalization.L("ts_capture_hud_shield_locked", outpost, CaptureClientMath.Clock(m.LockSeconds));
                default: return "";
            }
        }

        /// <summary>
        /// Is <paramref name="sentence"/> the 'locked' line (ts_capture_hud_shield_locked) for this outpost, with whatever clock it shows? The template is
        /// worded with a marker where the clock goes and the sentence must start and end as it does, so the check holds in every language.
        /// </summary>
        static bool CLockedLike(string sentence, string outpost)
        {
            if (string.IsNullOrEmpty(sentence)) return false;
            string template = TSLocalization.L("ts_capture_hud_shield_locked", outpost, "");
            int at = template.IndexOf('');
            if (at < 0) return sentence == template;
            string head = template.Substring(0, at), tail = template.Substring(at + 1);
            return sentence.Length > head.Length + tail.Length && sentence.StartsWith(head, StringComparison.Ordinal) && sentence.EndsWith(tail, StringComparison.Ordinal);
        }

        // ------------------------------------------------------------------------------------------ building, asked the way the game asks
        /// <summary>
        /// Would the game let this player build (place or remove) at a point? The question the placement ghost asks - PrivateArea.CheckAccess - inside the
        /// BuildScope the mod raises round Player.UpdatePlacementGhost, which is how the mod tells building from using. Not a hammer: a stand-in, said so.
        /// </summary>
        static bool CMayBuild(Vector3 at)
        {
            BuildScope.Enter();
            try { return PrivateArea.CheckAccess(at, 0f, true, false); }
            finally { BuildScope.Exit(); }
        }

        static IEnumerator CBypass(bool on)
        {
            TSConfig.AdminsBypassProtection.Value = on;
            TerritoryClient.Send(RequestOp.Refresh);
            yield return WaitFor(() => TerritoryClient.AdminsBypass == on, 5f);
            if (!waitOk) Log($"C: the player's game did not take AdminsBypassProtection = {on} (Bypass {TerritoryClient.Bypass})");
        }

        // ------------------------------------------------------------------------------------------ sites
        /// <summary>
        /// Why a point is NOT ground a camp can stand on (null: it is), tested from the world generator (no zone needs to be loaded). Tier 0 is the strict test
        /// (dry with a metre to spare 30 and 60 m round it, no more than 9 m between its highest and lowest point, meadow, black forest or plains); tier 1 is
        /// the one a test needs when the strict one finds nothing (rings of 30 and 50 m, 14 m). A camp's ground is 25-40 m, so neither asks more than that.
        /// </summary>
        static string CLandWhy(float x, float z, int tier)
        {
            WorldGenerator wg = WorldGenerator.instance;
            float water = ZoneSystem.instance.m_waterLevel;
            float h0 = wg.GetHeight(x, z);
            if (h0 < water + 2f) return "water";
            float lo = h0, hi = h0;
            foreach (float r in tier == 0 ? new[] { 30f, 60f } : new[] { 30f, 50f })
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    float h = wg.GetHeight(x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r);
                    if (h < water + 1f) return "water";
                    lo = Mathf.Min(lo, h);
                    hi = Mathf.Max(hi, h);
                }
            if (hi - lo > (tier == 0 ? 9f : 14f)) return "slope";
            Heightmap.Biome b = wg.GetBiome(x, z);
            return b == Heightmap.Biome.Meadows || b == Heightmap.Biome.BlackForest || b == Heightmap.Biome.Plains ? null : "biome";
        }

        static bool CLand(float x, float z) => CLandWhy(x, z, 0) == null;

        /// <summary>A place a site may not be near: a point and how far from it (a territory's own ground and the room a camp needs, or another site).</summary>
        struct CAvoid
        {
            public Vector3 At; public float Apart;
            public CAvoid(Vector3 at, float apart) { At = at; Apart = apart; }
        }

        /// <summary>The territories there already are (an earlier phase's), each with the room an outpost of up to 40 m ground and 40 m of margin needs.</summary>
        static List<CAvoid> CAvoidTerritories()
        {
            var avoid = new List<CAvoid>();
            foreach (Territory t in TerritoryIndex.All) avoid.Add(new CAvoid(new Vector3(t.X, 0f, t.Z), Mathf.Max(t.HalfX, t.HalfZ) + 80f));
            return avoid;
        }

        /// <summary>What the last <see cref="CPickAvoid"/> measured, for the detail of the check that wanted a site.</summary>
        static string cPickWhy = "";

        /// <summary>
        /// The first place, nearest the origin, that is ground a camp can stand on and far enough from everything in <paramref name="avoid"/>. A DENSE scan: rings
        /// 20 m apart with a point every 20 m round each (about 9 000 points to 1 100 m), because the ground that passes is a few plateaus of 100-200 m and a
        /// sparser lattice steps over them: the old 12 points a ring had 160 m between neighbours at 300 m out, and a lattice from a different origin found
        /// three sites in one run and one in the next. Strict test first over the whole range, then the relaxed one.
        /// </summary>
        static bool CPickAvoid(Vector3 origin, float minR, float maxR, List<CAvoid> avoid, out Vector3 site, string what)
        {
            var why = new List<string>();
            for (int tier = 0; tier <= 1; tier++)
            {
                int scanned = 0, near = 0, water = 0, slope = 0, biome = 0;
                for (float r = minR; r <= maxR; r += 20f)
                {
                    int n = Mathf.Max(12, Mathf.CeilToInt(2f * Mathf.PI * r / 20f));
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * 2f * Mathf.PI / n + r * 0.013f;
                        float x = origin.x + Mathf.Cos(a) * r, z = origin.z + Mathf.Sin(a) * r;
                        scanned++;
                        bool tooNear = false;
                        foreach (CAvoid q in avoid) if (Flat(new Vector3(x, 0f, z), q.At) < q.Apart) { tooNear = true; break; }
                        if (tooNear) { near++; continue; }
                        string no = CLandWhy(x, z, tier);
                        if (no == "water") { water++; continue; }
                        if (no == "slope") { slope++; continue; }
                        if (no == "biome") { biome++; continue; }
                        site = new Vector3(x, WorldGenerator.instance.GetHeight(x, z), z);
                        cPickWhy = $"{what}: found at ({x:0}, {z:0}), {r:0} m from ({origin.x:0}, {origin.z:0}), by the {(tier == 0 ? "strict" : "relaxed")} test after {scanned} point(s)";
                        Log("C: picker - " + cPickWhy);
                        return true;
                    }
                }
                why.Add($"{(tier == 0 ? "strict" : "relaxed")} test: {scanned} points {minR:0}-{maxR:0} m from ({origin.x:0}, {origin.z:0}), {near} too near another site or territory, {water} water or too low, {slope} too uneven, {biome} in another biome");
            }
            cPickWhy = $"{what}: none - " + string.Join("; ", why);
            Log("C: picker - " + cPickWhy);
            site = Vector3.zero;
            return false;
        }

        // ------------------------------------------------------------------------------------------ segments
        /// <summary>One segment of the phase: an exception in it fails it and the phase goes on with the next.</summary>
        static IEnumerator CSeg(string name, IEnumerator body)
        {
            Log($"---- C segment: {name}");
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            while (stack.Count > 0)
            {
                if (finished) yield break;
                object current = null;
                bool more;
                try { more = stack.Peek().MoveNext(); if (more) current = stack.Peek().Current; }
                catch (Exception e) { Result("FAIL", "C segment '" + name + "' threw", e.ToString()); yield break; }
                if (!more) { stack.Pop(); continue; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
        }

        IEnumerator PhaseC()
        {
            HookMessages();
            try
            {
                yield return CSeg("setup", CSetup());
                yield return CSeg("the outpost is made", CCreate());
                yield return CSeg("an admin makes this player its holder", CHolder());
                yield return CSeg("a supply cache is built and filled", CCache());
                yield return CSeg("locked: the shield, the bar, what may be built", CLocked());
                yield return CSeg("the banner and the Sanctuary", CBannerSanctuary());
                yield return CSeg("the supply trickle", CSupply());
                yield return CSeg("the lock ends and the outpost is lost", CBreak());
                yield return CSeg("an admin in god or ghost mode is not counted", CNotCounted());
                yield return CSeg("standing in the circle takes it", CRetake());
                yield return CSeg("the capture point moves", CMovePoint());
                yield return CSeg("the record survives a save and a reload", CPersist());
                yield return CSeg("neutral again: the bar falls, nothing is granted", CNeutral());
                yield return CSeg("founding by a player (kit)", CFound());
                yield return CSeg("taking it with no standard to break (no kit)", CNoKit());
                yield return CSeg("not assessed", CNotAssessed());
            }
            finally
            {
                try
                {
                    Player me = Player.m_localPlayer;
                    if (me != null) { me.SetGodMode(true); me.SetGhostMode(true); }
                }
                catch { }
                CPutBack();
            }
        }

        // ---- setup
        static IEnumerator CSetup()
        {
            Player me = Player.m_localPlayer;
            cPid = me.GetPlayerID();
            cMe = me.GetPlayerName();
            cKit = CaptureStandards.KitPresent;
            bool wantKit = Environment.GetEnvironmentVariable("TS_AUTOTEST_KIT") == "1";
            bool kitLoaded = BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("wubarrk.guildymcwarface", out var kitInfo);
            Check(cKit == wantKit && kitLoaded == wantKit, $"C00 the war-camp kit is {(wantKit ? "installed" : "not installed")}, as this run was set up, and the mod sees it that way",
                $"the runner asked for kit={wantKit}; plugin loaded {(kitLoaded ? kitInfo.Metadata.Version.ToString() : "no")}; ZNetScene has OP_Standard: {cKit}; the mod's own KitPresent: {CaptureStandards.KitPresent}");

            // Noon and clear: no night monsters while the player is an ordinary one, and daylight for the screenshots.
            if (EnvMan.instance != null) { EnvMan.instance.m_debugEnv = "Clear"; EnvMan.instance.m_debugTimeOfDay = true; EnvMan.instance.m_debugTime = 0.5f; }

            // The server's settings, through the mod's own entries (put back at the end): the shortest captures the game's own range allows.
            CSet(TSConfig.CaptureSeconds, 30f);
            CSet(TSConfig.CaptureLockMinutes, 2f);
            CSet(TSConfig.MinAttackers, 1);
            CSet(TSConfig.MinDefendersOnline, 1);
            CSet(TSConfig.DefenderGraceMinutes, 15f);
            CSet(TSConfig.AbandonDays, 7f);
            CSet(TSConfig.PlayersMayFound, true);
            CSet(TSConfig.MaxFoundedPerPlayer, 1);
            CSet(TSConfig.MinOutpostDistance, 60f);
            CSet(TSConfig.FoundedOutpostRadius, 25f);
            CSet(TSConfig.FoundedNeutralExpiryMinutes, 0.25f);
            CSet(TSConfig.SupplyEnabled, true);
            CSet(TSConfig.SupplyIntervalMinutes, 1f);
            CSet(TSConfig.BannerCooldown, 0f);
            Log($"C: settings for the run - CaptureSeconds {TSConfig.CaptureSeconds.Value}, lock {TSConfig.CaptureLockMinutes.Value} min, circle {TSConfig.CaptureRadius.Value} m, MinOutpostDistance {TSConfig.MinOutpostDistance.Value} m, founded radius {TSConfig.FoundedOutpostRadius.Value} m, supply every {TSConfig.SupplyIntervalMinutes.Value} min");

            // Three level sites on dry ground: the main outpost, and (kit) two places to found one. From the WORLD'S START, not from where the player stands (an
            // earlier phase leaves them somewhere else, and a scan from another origin must find the same ground), away from every territory there already is.
            // The sites need only be clear of each other's ground: the main outpost's is 40 m, a founded one's 25 m and the least between two standards 60 m,
            // so 120 m between sites is twice what the rule asks.
            Vector3 origin = startPos != Vector3.zero ? startPos : me.transform.position;
            List<CAvoid> avoid = CAvoidTerritories();
            avoid.Add(new CAvoid(origin, 100f));
            bool o = CPickAvoid(origin, 150f, 900f, avoid, out Vector3 siteO, "main outpost");
            string whyO = cPickWhy;
            if (o) avoid.Add(new CAvoid(siteO, 120f));
            string whyF1 = "", whyF2 = "";
            cF1Ok = cKit && o && CPickAvoid(origin, 150f, 1200f, avoid, out cF1, "founding site 1");
            if (cKit && o) whyF1 = cPickWhy;
            if (cF1Ok) avoid.Add(new CAvoid(cF1, 120f));
            cF2Ok = cKit && cF1Ok && CPickAvoid(origin, 150f, 1200f, avoid, out cF2, "founding site 2");
            if (cKit && cF1Ok) whyF2 = cPickWhy;
            cSites = o;
            cMid = siteO;
            string missing = !o ? "the main outpost's site" : cKit && !cF1Ok ? "both founding sites" : cKit && !cF2Ok ? "the second founding site" : "";
            Check(o && (!cKit || (cF1Ok && cF2Ok)), "C01 level dry ground for the outposts was found from the world's start",
                o ? $"main outpost at ({siteO.x:0}, {siteO.z:0}); founding sites {(cKit ? $"{(cF1Ok ? $"({cF1.x:0}, {cF1.z:0})" : "NONE")} and {(cF2Ok ? $"({cF2.x:0}, {cF2.z:0})" : "NONE")}" : "not needed without the kit")}" +
                    (missing.Length > 0 ? $". Missing: {missing}; only the founding segment (C110-C130) is skipped, everything else runs. {(cKit && !cF1Ok ? whyF1 : whyF2)}" : "")
                  : $"no site for the main outpost: {whyO}");
            yield break;
        }

        // ---- the outpost, made as the panel makes one
        static IEnumerator CCreate()
        {
            if (!cSites) { Result("SKIP", "C02-C05 the outpost is made", "no site (C01)"); yield break; }
            Player me = Player.m_localPlayer;
            yield return CTravel(cMid);
            if (!cTravelOk) { Check(false, "C02 the player reached the outpost's site", "TeleportTo was refused for 30 s"); yield break; }
            yield return CStand(cMid, 1.0f);

            // The mod's own request path (what terr_place and the panel end in). PvP is asked as "players choose" and StructureProtect is asked ON:
            // an outpost may carry neither, and the server is what says so.
            Territory rec = Record(cOutpost, cMid, 40f, PvPRule.Unchanged,
                TerritoryFlags.Capturable | TerritoryFlags.StructureProtect | TerritoryFlags.BuildProtect | TerritoryFlags.AccessProtect | TerritoryFlags.Sanctuary |
                TerritoryFlags.Announce | TerritoryFlags.ShowOnMap | TerritoryFlags.ShowBorder);
            rec.EnterMessage = "Welcome to {name}. Held by {owner}.";
            TerritoryClient.Send(RequestOp.Create, rec);
            yield return WaitFor(() => Named(cOutpost) != null, 8f);
            Territory live = Named(cOutpost);
            Territory stored = live != null ? Stored(live.Id) : null;
            cHave = stored != null;
            Check(cHave, "C02 an outpost is made through the mod's own request path (the one the panel and terr_place use)", cHave ? $"#{stored.Id} '{stored.Name}' at ({stored.X:0}, {stored.Z:0}), radius {stored.HalfX:0}" : TerritoryClient.LastResult);
            if (!cHave) yield break;
            cId = stored.Id;
            Check(stored.IsCapturable && stored.PvP == PvPRule.ForcedOn && live.PvP == PvPRule.ForcedOn,
                "C03 asked for 'players choose', the outpost reads PvP Forced on - in the store and in the list the player's game holds", $"store {stored.PvP}, list {live.PvP}, Capturable {stored.IsCapturable}");
            Check((stored.Flags & TerritoryFlags.StructureProtect) == 0 && (stored.Flags & TerritoryFlags.BuildProtect) != 0 && (live.Flags & TerritoryFlags.StructureProtect) == 0,
                "C04 asked for StructureProtect, the outpost has lost it and kept the rules it may have", $"flags {stored.Flags}");
            Check(!stored.IsHeld && !stored.HasStandard && stored.CapturedUtcTicks == 0L && !stored.Founded, "C05 a new outpost is neutral, marked by an admin, with its capture point in the middle", $"held {stored.IsHeld}, own point {stored.HasStandard}, founded {stored.Founded}");

            // The entry banner of a neutral outpost: {owner} is "nobody".
            yield return WaitFor(() => Presence.Current != null && Presence.Current.Id == cId, 8f);
            yield return WaitFor(() => EntryBanner._mine != null, 15f);
            string text = CBannerText();
            // The banner words {owner} in the player's language (Presence.cs): 'nobody' is TSLocalization.L("ts_feature_nobody"), read here the same way.
            string want = live.FillPlaceholders(live.EnterMessage, TSLocalization.L);
            string nobody = TSLocalization.L("ts_feature_nobody");
            Check(waitOk && text != null && text.Contains("Held by " + nobody), "C06 on a neutral outpost the entry banner's {owner} reads 'nobody'", EntryBanner._mine == null ? "no banner of ours came up within 15 s" : $"banner '{text}', expected '{want}' ('nobody' is '{nobody}' in {TSLocalization.Language})");
            yield return Shot("C0-banner-neutral-outpost");
        }

        static string CBannerText()
        {
            if (EntryBanner._mine == null) return null;
            Transform line = global::Utils.FindChild(EntryBanner._mine.transform, "TS_EntryText");
            TMP_Text tmp = line != null ? line.GetComponent<TMP_Text>() : null;
            return tmp != null ? tmp.text : null;
        }

        // ---- the admin makes this player the holder
        static IEnumerator CHolder()
        {
            if (!cHave) { Result("SKIP", "C10-C19 an admin makes this player the holder", "no outpost (C02)"); yield break; }
            Player me = Player.m_localPlayer;
            yield return CStand(cMid, 0.8f);
            int mark = SaidMark();
            Run($"terr_holder {cId} player:{cMe}");
            cHeldAt = Time.realtimeSinceStartup;
            yield return CExpect("C10 'terr_holder <id> player:<own name>' makes this player the holder: the record says so", () => Stored(cId).HolderPlayerId == cPid && !Stored(cId).Holder.IsGuild, 8f,
                () => CState());
            Territory t = Stored(cId);
            cFirstCaptured = t.CapturedUtcTicks;
            Check(TerritoryClient.LastResultOk && TerritoryClient.LastResult.Contains(cMe), "C11 the server answered that it made this player the holder", TerritoryClient.LastResult);
            long left = CaptureMath.LockSecondsLeft(t.CapturedUtcTicks, DateTime.UtcNow.Ticks, TSConfig.CaptureLockMinutes.Value);
            Check(t.HolderName == cMe && !t.Holder.IsGuild && t.CapturedUtcTicks > 0L && left > 60 && left <= 120 && t.HolderSeenUtcTicks > 0L,
                "C12 the record names the player (as a player, not a guild), starts the lock and stamps when its holder was seen", $"holder '{t.HolderName}', lock {left} s left of 120, seen {Ago(t.HolderSeenUtcTicks)}");

            if (cKit)
            {
                yield return WaitFor(() => CStandardOf(cId) != null, 12f);
                ZDO z = CStandardOf(cId);
                Check(waitOk, "C13 the server posts a standard at the capture point within a few seconds", waitOk ? CKeys(z) : "no OP_Standard with this outpost's id after 12 s: " + CState());
                int n = CStandards().Count(s => s.GetInt(HOutpost, 0) == cId);
                bool at = z != null && Flat(z.GetPosition(), cMid) < 1.5f;
                Check(z != null && n == 1 && at, "C14 there is ONE standard for the outpost, standing on its capture point", z == null ? "none" : $"{n} standard(s), {Flat(z.GetPosition(), cMid):0.##} m from the capture point");
                Check(z != null && z.GetInt(HOutpost, 0) == cId, "C15 OP_outpost (an int) is the outpost's id", z == null ? "none" : CKeys(z));
                Check(z != null && z.GetLong(HHolderPlayer, 0L) == cPid && z.GetInt(HHolderPlayer, -1) == -1, "C16 OP_holderPlayer is the holder's id, written as a LONG (the int table has no such key)", z == null ? "none" : $"{CKeys(z)}; as an int: {z.GetInt(HHolderPlayer, -1)}");
                Check(z != null && z.GetString(HHolderName, "") == cMe, "C17 OP_holderName is the holder's name", z == null ? "none" : CKeys(z));
                // The shield's keys follow the lock; the server pushes a change the moment it sees it.
                yield return WaitFor(() => { ZDO s = CStandardOf(cId); return s != null && s.GetInt(HShield, 0) == 1 && s.GetInt(HShieldWhy, 0) == (int)ShieldReason.Locked; }, 6f);
                z = CStandardOf(cId);
                Check(waitOk, "C18 while the lock runs OP_shield is 1 and OP_shieldWhy is 1 (Locked)", CKeys(z));
                yield return Sec(5f);
                z = CStandardOf(cId);
                WearNTear w = CWear(z);
                float y = z != null ? z.GetPosition().y : 0f;
                float ground = ZoneSystem.instance.GetGroundHeight(new Vector3(cMid.x, 0f, cMid.z));
                Check(z != null && w != null && CHealth(z, w) > 0f && Mathf.Abs(y - ground) < 1.5f, "C19 the standard still stands 5 s later, on the ground it was posted on (not broken by lost support)",
                    z == null ? "it is gone: " + CState() : $"{CKeys(z)}; ground there {ground:0.##}; instance {(w != null ? "loaded" : "not loaded")}");
            }
            else
            {
                yield return Sec(6f);
                Check(!cKit && ZNetScene.instance.GetPrefab("OP_Standard") == null && CStandards().Count == 0, "C19n without the kit a held outpost has no standard: there is no such piece in the game, and none anywhere", $"OP_Standard prefab {(ZNetScene.instance.GetPrefab("OP_Standard") != null ? "present" : "absent")}, {CStandards().Count} in the world");
            }
        }

        // ---- a supply cache, built inside the outpost and filled with the player's own items
        static GameObject cCache;
        static ZDOID cCacheId;
        static Dictionary<string, int> cCacheBefore = new Dictionary<string, int>();

        static GameObject CBuild(string prefab, Vector3 at, Quaternion rot)
        {
            GameObject pf = ZNetScene.instance.GetPrefab(prefab);
            Piece piece = pf != null ? pf.GetComponent<Piece>() : null;
            if (piece == null) return null;
            var before = new HashSet<Piece>(Piece.s_allPieces);
            Player.m_localPlayer.PlacePiece(piece, at, rot, false);
            return Piece.s_allPieces.Where(p => p != null && !before.Contains(p) && Utils.GetPrefabName(p.gameObject) == prefab).Select(p => p.gameObject).FirstOrDefault();
        }

        static Dictionary<string, int> CContents(byte[] raw, Container like)
        {
            var sums = new Dictionary<string, int>();
            if (raw == null || raw.Length == 0) return sums;
            var inv = new Inventory(like.m_name, null, like.m_width, like.m_height);
            inv.Load(new ZPackage(raw));
            foreach (ItemDrop.ItemData item in inv.GetAllItems())
            {
                string key = item.m_shared.m_name;   // keyed by the item's own name token: it does not depend on how Inventory.Load found the prefab
                sums[key] = (sums.TryGetValue(key, out int have) ? have : 0) + item.m_stack;
            }
            return sums;
        }

        /// <summary>The name token the game gives an item prefab ("$item_wood" for Wood).</summary>
        static string CShared(string prefab)
        {
            GameObject go = ObjectDB.instance.GetItemPrefab(prefab);
            ItemDrop drop = go != null ? go.GetComponent<ItemDrop>() : null;
            return drop != null ? drop.m_itemData.m_shared.m_name : prefab;
        }

        static int Cv(Dictionary<string, int> d, string key) => d.TryGetValue(key, out int v) ? v : 0;

        static string CSum(Dictionary<string, int> d) => d.Count == 0 ? "empty" : string.Join(", ", d.OrderBy(k => k.Key).Select(k => $"{Localization.instance.Localize(k.Key)} {k.Value}"));

        static IEnumerator CCache()
        {
            if (!cKit) yield break;
            if (!cHave) { Result("SKIP", "C20 a supply cache inside the outpost", "no outpost (C02)"); yield break; }
            // 30 m east of the capture point: inside the outpost (40 m), outside the circle (12 m), and well over the 12 m the supply round keeps clear of a player.
            Vector3 at = OnGround(cMid + new Vector3(30f, 0f, 0f));
            cCache = CBuild("OP_SupplyCache", at, Quaternion.identity);
            yield return Sec(1.0f);
            Container c = cCache != null ? cCache.GetComponent<Container>() : null;
            if (c == null) { Check(false, "C20 a supply cache (OP_SupplyCache) is built inside the outpost and filled with the player's own items", cCache == null ? "Player.PlacePiece made no instance" : "no Container on it"); yield break; }
            cCacheId = cCache.GetComponent<ZNetView>().GetZDO().m_uid;

            Inventory inv = c.GetInventory();
            inv.AddItem(ObjectDB.instance.GetItemPrefab("Wood"), 3);       // an item the supply also gives: it must merge, not be replaced
            inv.AddItem(ObjectDB.instance.GetItemPrefab("Coal"), 7);       // two the supply never gives: they must come out as they went in
            inv.AddItem(ObjectDB.instance.GetItemPrefab("Flint"), 3);
            yield return Sec(1.5f);
            ZDO zc = cCache.GetComponent<ZNetView>().GetZDO();
            cCacheBefore = CContents(zc.GetByteArray(ZDOVars.s_items), c);
            bool inside = Stored(cId).Ground.Contains(cCache.transform.position) && Flat(cCache.transform.position, cMid) > TSConfig.CaptureRadius.Value + 12f;
            Check(Cv(cCacheBefore, CShared("Wood")) == 3 && Cv(cCacheBefore, CShared("Coal")) == 7 && Cv(cCacheBefore, CShared("Flint")) == 3 && inside,
                "C20 a supply cache is built inside the outpost, clear of the circle, and holds the player's own items (3 Wood, 7 Coal, 3 Flint)", $"in the chest's ZDO: {CSum(cCacheBefore)}; {Flat(cCache.transform.position, cMid):0.#} m from the capture point");
        }

        // ---- locked: the shield, the bar and what may be built
        static IEnumerator CLocked()
        {
            if (!cHave) { Result("SKIP", "C30-C39 locked: the shield, the bar, what may be built", "no outpost (C02)"); yield break; }
            Player me = Player.m_localPlayer;
            CHealthy();
            yield return CStand(cMid + new Vector3(2f, 0f, 1f), 1.5f);

            yield return WaitFor(() => CaptureView.Status != null && CaptureView.Status.TerritoryId == cId && CaptureView.Status.Phase == CapturePhase.Shielded && CaptureView.Status.Shield == ShieldReason.Locked, 8f);
            Check(waitOk, "C30 inside the outpost the server tells the player it is Shielded because it is Locked", CState());
            CaptureClientMath.BarModel bar = CBar(cId);
            Check(bar.Kind == CaptureClientMath.BarKind.ShieldLocked && bar.LockSeconds > 0 && bar.LockSeconds <= 120, "C31 inside the circle the capture bar (CaptureClientMath.Bar) is the 'locked' line, with the lock's time left", CBarText(bar));
            string expected = CSentence(bar, cOutpost);
            // The words are the language's, never the English text: the template is worded with a marker where the clock goes, and the HUD's sentence must fit it.
            yield return WaitFor(() => CLockedLike(CaptureHud._sentence, cOutpost), 4f);
            Check(waitOk && bar.Kind == CaptureClientMath.BarKind.ShieldLocked, "C32 the HUD's own sentence says the outpost cannot be attacked for the lock's time (read from CaptureHud, not from pixels)", $"HUD '{CaptureHud._sentence}', expected like '{expected}'");
            yield return Shot("C3-bar-locked");

            // Outside the circle, still in the outpost: the shield line is for the circle alone.
            yield return CStand(cMid + new Vector3(-25f, 0f, 0f), 1.5f);
            yield return WaitFor(() => CaptureView.Status != null, 4f);
            CaptureClientMath.BarModel far = CBar(cId);
            Check(far.Kind == CaptureClientMath.BarKind.None, "C33 outside the circle but inside the outpost the locked line is not shown (it means nothing 25 m from the standard)", $"{CBarText(far)}; {Flat(me.transform.position, cMid):0.#} m from the capture point");

            if (cKit)
            {
                ZDO z = CStandardOf(cId);
                WearNTear w = CWear(z);
                if (z == null || w == null) Check(false, "C34 a hit on the shielded standard does not lower its health", z == null ? "no standard: " + CState() : "its instance is not loaded in this game");
                else
                {
                    float before = CHealth(z, w);
                    CHit(w, 300f);
                    yield return Sec(2.5f);
                    float after = CHealth(z, w);
                    Check(Mathf.Abs(after - before) < 0.01f && CStandardOf(cId) != null, "C34 a hit on the shielded standard (every damage type, 300 each) does not lower its health: the shield refuses it before it lands", $"health {before:0} -> {after:0}; {CKeys(z)}");
                    bool applied = w.ApplyDamage(500f);
                    yield return Sec(0.5f);
                    float after2 = CHealth(z, w);
                    Check(!applied && Mathf.Abs(after2 - before) < 0.01f, "C35 wear that never passes RPC_Damage (lost support, lava, snow call ApplyDamage directly) is refused by the shield's second hook", $"ApplyDamage returned {applied}; health {before:0} -> {after2:0}");
                }
            }

            // Building, as the placement ghost asks it. An admin who bypasses protections is let through everywhere, so the bypass goes off for these two.
            yield return CBypass(false);
            int mark = SaidMark();
            Vector3 inCircle = cMid + new Vector3(4f, 0f, 0f), outside = cMid + new Vector3(-25f, 0f, 0f);
            bool refused = !CMayBuild(inCircle);
            yield return Sec(0.4f);
            string noBuild = TSLocalization.L("ts_capture_no_build", cOutpost);
            string said1 = SaidSince(mark, s => s.Contains(noBuild));
            Check(refused && said1 != null, "C36 inside the capture circle building is refused - to the holder too - and the player is told why", $"asked about a spot 4 m from the standard: {(refused ? "refused" : "ALLOWED")}; said: {(said1 ?? SaidLast(mark))}");
            bool allowed = CMayBuild(outside);
            Check(allowed, "C37 outside the circle (25 m out, still inside the outpost) the holder may build: a holder is a member of the outpost they hold", $"asked about a spot 25 m from the standard: {(allowed ? "allowed" : "REFUSED")}; Bypass is {TerritoryClient.Bypass}");
            yield return CBypass(true);
        }

        // ---- the entry banner of a held outpost, and the Sanctuary
        static IEnumerator CBannerSanctuary()
        {
            if (!cHave) { Result("SKIP", "C40-C41 the banner and the Sanctuary", "no outpost (C02)"); yield break; }
            Player me = Player.m_localPlayer;

            // Out of the outpost (40 m, held 3 m past its edge), and back in: the banner is made at the crossing.
            yield return CStand(cMid + new Vector3(0f, 0f, -52f), 1.5f);
            yield return WaitFor(() => Presence.Current == null, 8f);
            bool left = waitOk;
            yield return CStand(cMid + new Vector3(0f, 0f, -8f), 1.0f);
            yield return WaitFor(() => Presence.Current != null && Presence.Current.Id == cId, 8f);
            yield return WaitFor(() => EntryBanner._mine != null && (CBannerText() ?? "").Length > 0, 15f);
            Territory live = TerritoryIndex.Find(cId);
            string text = CBannerText();
            string want = live != null ? live.FillPlaceholders(live.EnterMessage) : "?";
            Check(left && waitOk && text != null && text.Contains($"Held by {cMe}.") && want.Contains(cMe), "C40 the entry banner's {owner} on a held outpost is the holder's name",
                EntryBanner._mine == null ? "no banner of ours came up within 15 s" : $"banner '{text}', the record says '{want}'; the player left the outpost first: {left}");
            yield return Shot("C4-banner-held-outpost");

            yield return WaitFor(() => me.GetSEMan().HaveStatusEffect(Sanctuary.Hash), 6f);
            Check(waitOk, "C41 the holder inside the outpost has its Sanctuary effect (it is given to a holder, not to everyone inside)", $"status effect {(me.GetSEMan().HaveStatusEffect(Sanctuary.Hash) ? "on" : "absent")}; {CState()}");
        }

        // ---- the supply trickle
        static IEnumerator CSupply()
        {
            if (!cKit || !cHave || cCache == null && cCacheId.IsNone()) { if (cKit) Result("SKIP", "C50-C51 the supply trickle", "no cache (C20)"); yield break; }
            Player me = Player.m_localPlayer;
            yield return CStand(cMid + new Vector3(-3f, 0f, 0f), 0.8f);   // 33 m from the cache: the round is skipped while anyone is within 12 m

            // What the server will add: SupplyItems, then the capture point's biome's list, minus any name the game has no item for.
            var plan = new Dictionary<string, int>();
            List<SupplyItem> items = SupplyMath.ParseItems(TSConfig.SupplyItems.Value);
            string biome = WorldGenerator.instance.GetBiome(cMid.x, cMid.z).ToString();
            items.AddRange(SupplyMath.ItemsFor(SupplyMath.ParseBiomeItems(TSConfig.SupplyBiomeItems.Value), biome));
            foreach (SupplyItem it in items)
                if (ObjectDB.instance.GetItemPrefab(it.Prefab) != null) plan[CShared(it.Prefab)] = Cv(plan, CShared(it.Prefab)) + it.Count;

            var expected = new Dictionary<string, int>(cCacheBefore);
            foreach (var kv in plan) expected[kv.Key] = Cv(expected, kv.Key) + kv.Value;

            ZDO zc = ZDOMan.instance.GetZDO(cCacheId);
            Container like = ZNetScene.instance.GetPrefab("OP_SupplyCache").GetComponent<Container>();
            Func<Dictionary<string, int>> now = () => CContents(zc.GetByteArray(ZDOVars.s_items), like);
            float budget = Mathf.Max(20f, 160f - (Time.realtimeSinceStartup - cHeldAt));
            yield return WaitFor(() => now().Sum(k => k.Value) > cCacheBefore.Sum(k => k.Value), budget);
            Dictionary<string, int> after = now();
            Check(waitOk && plan.All(k => Cv(after, k.Key) == Cv(expected, k.Key)), $"C50 within SupplyIntervalMinutes (1) the configured items go into the cache while the player stands 33 m from it (SupplyItems and the {biome} list)",
                $"wanted {CSum(expected)}; the chest holds {CSum(after)} (was {CSum(cCacheBefore)}); waited up to {budget:0} s");
            Check(waitOk && Cv(after, CShared("Coal")) == 7 && Cv(after, CShared("Flint")) == 3 && Cv(after, CShared("Wood")) == 3 + Cv(plan, CShared("Wood")) && after.Sum(k => k.Value) == expected.Sum(k => k.Value),
                "C51 the items the player had put in are still there, exactly, plus the supply (nothing lost, nothing doubled)", $"was {CSum(cCacheBefore)}; now {CSum(after)}; wanted {CSum(expected)}");
        }

        // ---- the lock ends, and the outpost is lost (kit) or released (no kit)
        static IEnumerator CBreak()
        {
            if (!cHave) { Result("SKIP", "C60-C68 the lock ends and the outpost is lost", "no outpost (C02)"); yield break; }
            Player me = Player.m_localPlayer;
            yield return CStand(cMid + new Vector3(2f, 0f, 1f), 1.0f);
            CSet(TSConfig.CaptureLockMinutes, 0f);
            yield return WaitFor(() => Capture.ShieldOf(cId) == ShieldReason.None, 10f);
            Check(waitOk, "C60 with the lock set to 0 the shield drops (the holder is online, so the holders are awake)", CState());
            yield return WaitFor(() => CaptureView.Status == null || CaptureView.Status.Phase == CapturePhase.Idle, 6f);
            CaptureClientMath.BarModel bar = CBar(cId);
            Check(waitOk && bar.Kind == CaptureClientMath.BarKind.None, "C62 the locked line is gone from the capture bar", $"{CBarText(bar)}; {CState()}");

            if (!cKit)
            {
                int none = SaidMark();
                Run($"terr_holder {cId} none");
                yield return CExpect("C68 'terr_holder <id> none' makes the outpost neutral", () => !Stored(cId).IsHeld && Stored(cId).CapturedUtcTicks == 0L, 8f, () => CState());
                yield break;
            }

            ZDO z = CStandardOf(cId);
            yield return WaitFor(() => { ZDO s = CStandardOf(cId); return s != null && s.GetInt(HShield, 1) == 0; }, 8f);
            z = CStandardOf(cId);
            Check(waitOk, "C61 the standard's OP_shield goes back to 0", CKeys(z));
            WearNTear w = CWear(z);
            if (z == null || w == null) { Check(false, "C63 with the shield down a hit lowers the standard's health", z == null ? "no standard" : "its instance is not loaded"); yield break; }

            float h0 = CHealth(z, w);
            CHit(w, 300f);
            yield return Sec(2.5f);
            float h1 = CHealth(z, w);
            Check(h1 < h0 - 1f, "C63 with the shield down the same hit (300 of every damage type) does lower its health: the control for C34", $"health {h0:0} -> {h1:0}");

            // Breaking it: a hit that is more than all its health (it has 20 000).
            int mark = SaidMark();
            string oldHolder = Stored(cId).HolderName;
            CHit(w, 1000000f);
            yield return WaitFor(() => CStandardOf(cId) == null, 10f);
            Check(waitOk, "C64 the standard is destroyed by that hit", CState());
            yield return WaitFor(() => !Stored(cId).IsHeld, 20f);
            Territory t = Stored(cId);
            Check(waitOk && t.CapturedUtcTicks == 0L && t.HolderSeenUtcTicks == 0L, "C65 breaking the standard makes the outpost neutral within a few seconds: holder cleared, times cleared", CState());
            string fell = TSLocalization.L("ts_capture_fallen_held", cOutpost, oldHolder);
            yield return WaitFor(() => SaidSince(mark, s => s == fell) != null, 6f);
            Check(waitOk, "C66 everyone is told: the Fallen notice is shown, naming the outpost and its old holder", $"expected '{fell}'; saw: {SaidLast(mark, 4)}");
            yield return Sec(4f);
            Check(CStandardOf(cId) == null && t.NeutralUtcTicks > 0L, "C67 no standard stands for a neutral outpost (the server does not put one back), and its neutral-since time is set", CState());
        }

        // ---- an admin in god or ghost mode is not counted
        static IEnumerator CNotCounted()
        {
            if (!cHave || Stored(cId) == null || Stored(cId).IsHeld) { Result("SKIP", "C70-C71 god and ghost", Stored(cId) == null ? "no outpost" : "the outpost is not neutral here"); yield break; }
            Player me = Player.m_localPlayer;
            yield return CStand(cMid + new Vector3(1f, 0f, 1f), 0.5f);
            yield return CCounted(false);
            Check(me.m_nview.GetZDO().GetBool(HNoCount, false), "C70 in god and ghost mode the player's character carries TS_noCount (written by its own game: the player is an admin)", $"god {me.InGodMode()}, ghost {me.InGhostMode()}, key {me.m_nview.GetZDO().GetBool(HNoCount, false)}, admin {TerritoryClient.IsAdmin}");
            yield return Sec(6f);
            Check(Capture.PhaseOf(cId) == CapturePhase.Idle && (CaptureView.Status == null || CaptureView.Status.Progress <= 0f), "C71 standing in a neutral circle for 6 s in god and ghost mode starts nothing: an admin looking round neither takes nor blocks", CState());
        }

        // ---- standing in the circle takes it
        static IEnumerator CRetake()
        {
            if (!cHave || Stored(cId) == null || Stored(cId).IsHeld) { Result("SKIP", "C72-C79 standing in the circle takes it", Stored(cId) == null ? "no outpost" : "the outpost is not neutral here"); yield break; }
            Player me = Player.m_localPlayer;
            CHealthy();
            yield return CStand(cMid + new Vector3(1f, 0f, 1f), 0.5f);
            int mark = SaidMark();
            long lastCaptured = cFirstCaptured;   // when the admin command made this player the holder: a capture later on must move it past that
            yield return CCounted(true);
            Check(!me.m_nview.GetZDO().GetBool(HNoCount, false), "C72 with god and ghost mode off the key is false and the player counts", $"god {me.InGodMode()}, ghost {me.InGhostMode()}, key {me.m_nview.GetZDO().GetBool(HNoCount, false)}");

            yield return WaitFor(() => Capture.PhaseOf(cId) == CapturePhase.Rising && CaptureView.Status != null && CaptureView.Status.Phase == CapturePhase.Rising, 10f);
            Check(waitOk, "C73 alone in the circle of a neutral outpost the bar rises, on the server and in the status the player is sent", CState());
            float t0 = Time.realtimeSinceStartup;
            float seen = 0f;
            yield return WaitFor(() => { if (CaptureView.Status != null && CaptureView.Status.Progress > 0f) seen = Time.realtimeSinceStartup - t0; return CaptureView.Status != null && CaptureView.Status.Progress >= 0.45f; }, 40f);
            CaptureClientMath.BarModel mid = CBar(cId);
            string sentence = CaptureHud._sentence;
            Check(waitOk && mid.Kind == CaptureClientMath.BarKind.Rising && mid.Percent >= 40 && mid.Percent <= 75 && mid.Side == cMe, "C74 half way the bar says Rising, at about 45 to 60 %, with the player's name", $"{CBarText(mid)}; HUD '{sentence}'");
            Check(sentence != null && sentence.Contains(cMe), "C75 the HUD's own sentence says who is taking the ground", $"HUD '{sentence}'");
            yield return Shot("C7-bar-rising");

            yield return WaitFor(() => Stored(cId).HolderPlayerId == cPid, 60f);
            float took = Time.realtimeSinceStartup - t0;
            Territory t = Stored(cId);
            Check(waitOk && took >= 20f && took <= 48f, "C76 the bar reaches 100 % in about CaptureSeconds (30 s: it was measured from the moment the bar was first seen rising) and the record's holder is this player again", $"{took:0.#} s from the first moment of the bar (first progress seen after {seen:0.#} s); {CState()}");
            string taken = TSLocalization.L("ts_capture_taken", cMe, cOutpost);
            yield return WaitFor(() => SaidSince(mark, s => s == taken) != null, 6f);
            Check(waitOk, "C77 everyone is told: the Taken notice is shown, naming the side and the outpost", $"expected '{taken}'; saw: {SaidLast(mark, 4)}");
            Check(t.CapturedUtcTicks > lastCaptured && t.HolderSeenUtcTicks > 0L && t.NeutralUtcTicks == 0L, "C78 the record's capture time moved on with the capture (CapturedUtcTicks is later than the admin command's) and the neutral-since time is cleared", $"captured {Ago(t.CapturedUtcTicks)}; the admin command's was {Ago(lastCaptured)}");
            if (cKit)
            {
                yield return WaitFor(() => CStandardOf(cId) != null, 12f);
                ZDO z = CStandardOf(cId);
                Check(waitOk && z.GetLong(HHolderPlayer, 0L) == cPid && z.GetString(HHolderName, "") == cMe && Flat(z.GetPosition(), cMid) < 1.5f, "C79 a new standard stands at the capture point, the new holder's", CKeys(z));
            }
            else
            {
                yield return Sec(4f);
                Check(CStandards().Count == 0, "C79n without the kit the new holder gets no standard either", $"{CStandards().Count} standards in the world");
            }
        }

        // ---- the capture point moves
        static IEnumerator CMovePoint()
        {
            if (!cHave || Stored(cId) == null || !Stored(cId).IsHeld) { Result("SKIP", "C80-C83 the capture point moves", "the outpost is not held here"); yield break; }
            Player me = Player.m_localPlayer;
            Vector3 there = cMid + new Vector3(-14f, 0f, 0f);
            yield return CStand(there, 1.2f);
            Run($"terr_standard {cId} here");
            yield return CExpect("C80 'terr_standard <id> here' moves the capture point to where the admin stands: the record says so",
                () => Stored(cId).HasStandard && Mathf.Abs(Stored(cId).StandardX - me.transform.position.x) < 1.5f && Mathf.Abs(Stored(cId).StandardZ - me.transform.position.z) < 1.5f, 8f,
                () => $"{TerritoryClient.LastResult}; point ({Stored(cId).StandardX:0.#}, {Stored(cId).StandardZ:0.#}), standing at ({me.transform.position.x:0.#}, {me.transform.position.z:0.#})");
            if (cKit)
            {
                Vector3 moved = new Vector3(Stored(cId).StandardX, 0f, Stored(cId).StandardZ);
                // The server takes the old standard down and posts the new one in the SAME pass, and a destroyed ZDO leaves the table on the next
                // send tick, not at once: in the very frame the new one appears the old one is still listed (the first run with the kit that reached
                // this check, 2026-12-07, counted 2 there). So the wait is for ONE standard, on the new point - what C83 already waits for.
                yield return WaitFor(() =>
                {
                    List<ZDO> mine = CStandards().Where(q => q.GetInt(HOutpost, 0) == cId).ToList();
                    return mine.Count == 1 && Flat(mine[0].GetPosition(), moved) < 1.5f;
                }, 18f);
                ZDO z = CStandardOf(cId);
                int n = CStandards().Count(s => s.GetInt(HOutpost, 0) == cId);
                Check(waitOk && n == 1, "C81 the standard follows the capture point within a few seconds, and there is still only one", z == null ? "no standard: " + CState() : $"{n} standard(s); {CKeys(z)}");
            }
            else
            {
                Territory live = TerritoryIndex.Find(cId);
                live.GetStandardPoint(out float cx, out float cz);
                Check(Mathf.Abs(cx - me.transform.position.x) < 1.5f && Mathf.Abs(cz - me.transform.position.z) < 1.5f, "C81n the list the player's game holds has the new capture point (the circle is centred there now)", $"({cx:0.#}, {cz:0.#})");
            }
            Run($"terr_standard {cId} middle");
            yield return CExpect("C82 'terr_standard <id> middle' puts it back in the middle of the first part", () => !Stored(cId).HasStandard, 8f, () => TerritoryClient.LastResult);
            if (cKit)
            {
                yield return WaitFor(() => { ZDO s = CStandardOf(cId); return s != null && Flat(s.GetPosition(), cMid) < 1.5f && CStandards().Count(q => q.GetInt(HOutpost, 0) == cId) == 1; }, 18f);
                Check(waitOk, "C83 and the standard goes back with it", CKeys(CStandardOf(cId)));
            }
        }

        // ---- the record survives a save and a reload
        static IEnumerator CPersist()
        {
            if (!cHave || Stored(cId) == null || !Stored(cId).IsHeld) { Result("SKIP", "C90-C92 the record survives a save and a reload", "the outpost is not held here"); yield break; }
            Territory before = Stored(cId).Clone();
            string path = TerritoryStore.FilePath;
            string text = File.Exists(path) ? File.ReadAllText(path) : "";
            TerritoryJson.FileData f = null;
            try { f = TerritoryJson.Read(text); } catch (Exception e) { Log("C: the territory file did not read: " + e.Message); }
            Territory onDisk = f != null ? f.Territories.Find(x => x.Id == cId) : null;
            Check(onDisk != null && onDisk.HolderPlayerId == cPid && onDisk.CapturedUtcTicks == before.CapturedUtcTicks && text.Contains("\"capturedUtc\"") && text.Contains("\"holderPlayer\""),
                "C90 the territory file on disk holds the holder (\"holderPlayer\") and \"capturedUtc\" exactly as the record has them", onDisk == null ? "the outpost is not in " + path : $"file: holder {onDisk.HolderPlayerId}, captured {onDisk.CapturedUtcTicks}; record: {before.HolderPlayerId}, {before.CapturedUtcTicks}");

            Run("terr_reload");
            yield return Sec(1.5f);
            Territory after = Stored(cId);
            Check(after != null && after.HolderPlayerId == before.HolderPlayerId && after.HolderName == before.HolderName && after.CapturedUtcTicks == before.CapturedUtcTicks,
                "C91 after 'terr_reload' the outpost is held by the same player and was captured at the same moment", after == null ? "the outpost is gone" : $"holder {after.HolderName} ({after.HolderPlayerId}), captured {after.CapturedUtcTicks} (was {before.CapturedUtcTicks})");
            if (cKit)
            {
                yield return Sec(5f);
                int n = CStandards().Count(s => s.GetInt(HOutpost, 0) == cId);
                Check(n == 1, "C92 and the reload did not make a second standard or lose the one that stood", $"{n} standard(s): {CKeys(CStandardOf(cId))}");
            }
        }

        // ---- neutral again: the bar falls; nothing is granted to a non-holder
        static IEnumerator CNeutral()
        {
            if (!cHave) { Result("SKIP", "C100-C106 neutral again", "no outpost (C02)"); yield break; }
            Player me = Player.m_localPlayer;
            CHealthy();
            Run($"terr_holder {cId} none");
            yield return CExpect("C100 'terr_holder <id> none' makes the outpost neutral", () => !Stored(cId).IsHeld, 8f, () => CState());
            if (cKit)
            {
                yield return WaitFor(() => CStandardOf(cId) == null, 12f);
                Check(waitOk, "C101 and its standard is taken down", CState());
            }

            // Not a holder any more: no Sanctuary, and the member's right to build outside the circle is gone with the holding.
            yield return CStand(cMid + new Vector3(-25f, 0f, 0f), 1.5f);
            yield return WaitFor(() => !me.GetSEMan().HaveStatusEffect(Sanctuary.Hash), 6f);
            Check(waitOk, "C102 a player who does not hold the outpost has no Sanctuary effect inside it", $"status effect {(me.GetSEMan().HaveStatusEffect(Sanctuary.Hash) ? "on" : "absent")}; {CState()}");
            yield return CBypass(false);
            bool refused = !CMayBuild(cMid + new Vector3(-25f, 0f, 0f));
            yield return CBypass(true);
            Check(refused, "C103 and may not build there (the same spot C37 allowed the holder): holding is what made the player a member", $"asked about the spot 25 m from the middle: {(refused ? "refused" : "ALLOWED")}");

            // The bar rises for ~10 s, then the progress owner steps out of the circle: it falls, at twice the speed.
            yield return CCounted(true);
            yield return CStand(cMid + new Vector3(1f, 0f, 0f), 0.5f);
            yield return WaitFor(() => CaptureView.Status != null && CaptureView.Status.Phase == CapturePhase.Rising && CaptureView.Status.Progress >= 0.25f, 30f);
            float high = CaptureView.Status != null ? CaptureView.Status.Progress : 0f;
            yield return CStand(cMid + new Vector3(22f, 0f, 0f), 0.4f);   // 22 m out: outside the 12 m circle, inside the outpost
            yield return WaitFor(() => CaptureView.Status != null && CaptureView.Status.Phase == CapturePhase.Falling, 8f);
            CaptureClientMath.BarModel falling = CBar(cId);
            float p1 = CaptureView.Status != null ? CaptureView.Status.Progress : -1f;
            Check(waitOk && falling.Kind == CaptureClientMath.BarKind.Falling && p1 <= high + 0.01f, "C104 walking out of the circle on neutral ground makes the bar fall: Falling, from where it had got to", $"was {high * 100f:0} %; {CBarText(falling)}; HUD '{CaptureHud._sentence}'");
            yield return Shot("C10-bar-falling");
            yield return Sec(3f);
            float p2 = CaptureView.Status != null ? CaptureView.Status.Progress : 0f;
            Check(p2 < p1 - 0.08f, "C105 and it keeps falling, at about twice the speed it rose (3 s lost more than 10 % of the bar)", $"{p1 * 100f:0} % -> {p2 * 100f:0} % in 3 s; rose at about {100f / 30f:0.#} % a second");
            yield return CStand(cMid + new Vector3(-30f, 0f, 0f), 0.5f);
        }

        // ---- founding by a player (kit)
        static string CCosts(Piece piece) => string.Join(", ", piece.m_resources.Where(r => r.m_resItem != null)
            .Select(r => $"{r.m_resItem.gameObject.name} {Player.m_localPlayer.GetInventory().CountItems(r.m_resItem.m_itemData.m_shared.m_name)}"));

        static void CGiveCost(Piece piece, int times)
        {
            Inventory inv = Player.m_localPlayer.GetInventory();
            foreach (Piece.Requirement r in piece.m_resources)
            {
                if (r.m_resItem == null || r.GetAmount(0) <= 0) continue;
                GameObject prefab = ObjectDB.instance.GetItemPrefab(r.m_resItem.gameObject.name);
                int stack = Mathf.Max(1, r.m_resItem.m_itemData.m_shared.m_maxStackSize);
                for (int left = r.GetAmount(0) * times; left > 0;) { int n = Mathf.Min(left, stack); inv.AddItem(prefab, n); left -= n; }
            }
        }

        /// <summary>The hammer's own seam, with a stand-in for its placement ghost (a plain object where the ghost would be). The caller clears it in the same frame.</summary>
        static GameObject cGhost;
        static void CGhostAt(Vector3 at) { cGhost = new GameObject("ts-autotest-ghost"); cGhost.transform.position = at; Player.m_localPlayer.m_placementGhost = cGhost; }
        static void CGhostOff() { Player.m_localPlayer.m_placementGhost = null; if (cGhost != null) UnityEngine.Object.Destroy(cGhost); cGhost = null; }

        static IEnumerator CFound()
        {
            if (!cKit) yield break;
            if (!cHave || !cF1Ok) { Result("SKIP", "C110-C130 founding", !cHave ? "no outpost (C02)" : "no founding site (C01)"); yield break; }
            Player me = Player.m_localPlayer;
            GameObject prefab = ZNetScene.instance.GetPrefab("OP_Standard");
            Piece piece = prefab != null ? prefab.GetComponent<Piece>() : null;
            if (piece == null) { Check(false, "C110 the standard is a piece this game has", "ZNetScene has no OP_Standard"); yield break; }

            CHealthy();
            CSet(TSConfig.CaptureLockMinutes, 1f);   // a founded outpost is locked like a captured one: keep a lock to see it
            yield return CBypass(false);             // the client's pre-check is left to the server for an admin who walks through protections
            yield return CTravel(cF1);
            CGiveCost(piece, 2);
            yield return Sec(0.5f);
            Check(!TerritoryClient.Bypass, "C110 for this check the player does not walk through protections (the pre-check leaves such an admin to the server)", $"Bypass {TerritoryClient.Bypass}, admin {TerritoryClient.IsAdmin}, AdminsBypass {TerritoryClient.AdminsBypass}");

            // ---- a legal spot: the pre-check lets it through; the player pays and builds
            CGhostAt(OnGround(cF1));
            bool may = CaptureRules.MayPlaceStandard(me, piece);
            CGhostOff();
            string costBefore = CCosts(piece);
            Check(may, "C111 the client's pre-check lets a legal spot (150 m or more from every outpost, outside every outpost's ground) through", $"MayPlaceStandard {may}");

            // What the hammer's place button does after TryPlacePiece said yes: ConsumeResources, which the mod's ledger notes.
            int ledger0 = CaptureRules.Ledger.Count;
            me.ConsumeResources(piece.m_resources, 0);
            string costAfter = CCosts(piece);
            Check(CaptureRules.Ledger.Count == ledger0 + 1 && costAfter != costBefore, "C112 paying the standard's cost takes the materials and the mod's ledger notes one standard paid for", $"before: {costBefore}; after: {costAfter}; ledger {ledger0} -> {CaptureRules.Ledger.Count}");

            int mark = SaidMark();
            int foundedBefore = TerritoryStore.Territories.Count(x => x.IsCapturable && x.Founded);
            GameObject standard = CBuild("OP_Standard", OnGround(cF1), Quaternion.identity);   // Player.PlacePiece: the creator is this player, as for a hammer
            Check(standard != null, "C113 the standard is built (Player.PlacePiece: its creator is this player)", standard == null ? "no instance" : $"creator {standard.GetComponent<Piece>().GetCreator()} (the player is {cPid})");
            yield return WaitFor(() => TerritoryStore.Territories.Count(x => x.IsCapturable && x.Founded) > foundedBefore, 20f);
            Territory made = TerritoryStore.Territories.FirstOrDefault(x => x.IsCapturable && x.Founded);
            Check(waitOk && made != null && made.Founded && made.HolderPlayerId == cPid && made.IsHeld, "C114 the server founds an outpost round it: Capturable, Founded, held by this player", made == null ? "no founded outpost after 20 s: " + Log2() : $"#{made.Id} '{made.Name}', held by {made.HolderName}, founded {made.Founded}");
            if (made != null)
            {
                Check(Mathf.Abs(made.HalfX - TSConfig.FoundedOutpostRadius.Value) < 0.01f && made.Ground.Contains(OnGround(cF1)) && made.PvP == PvPRule.ForcedOn,
                    "C115 its radius is FoundedOutpostRadius (25 here, not the default 30), its ground holds the standard, and it is a war zone", $"radius {made.HalfX:0.#}, setting {TSConfig.FoundedOutpostRadius.Value}, PvP {made.PvP}");
                string founded = TSLocalization.L("ts_capture_founded", cMe, made.DisplayName);
                yield return WaitFor(() => SaidSince(mark, s => s == founded) != null, 6f);
                Check(waitOk, "C116 everyone is told: the Founded notice is shown", $"expected '{founded}'; saw: {SaidLast(mark, 4)}");
                yield return WaitFor(() => { ZDO s = CStandardOf(made.Id); return s != null && s.GetInt(HShield, 0) == 1; }, 8f);
                ZDO fz = CStandardOf(made.Id);
                Check(waitOk && fz.GetLong(HHolderPlayer, 0L) == cPid && fz.GetInt(HShieldWhy, 0) == (int)ShieldReason.Locked, "C117 the player's own standard became the outpost's: its keys say the outpost, the holder, and the lock's shield", CKeys(fz));
            }
            CaptureRules.Ledger.Clear();   // a standard that was accepted leaves its note until it times out (3 min): clear it so the counts below are exact
            Territory f1 = made;

            // ---- too close to it: refused by the CLIENT, with nothing spent
            if (f1 != null)
            {
                Vector3 near = OnGround(cF1 + new Vector3(35f, 0f, 0f));   // outside its 25 m ground, 35 m from its standard: nearer than the 60 m
                string spent0 = CCosts(piece);
                int ledger1 = CaptureRules.Ledger.Count;
                int msg = SaidMark();
                CGhostAt(near);
                bool placed = me.TryPlacePiece(piece);   // the real call: the mod's prefix answers before the game looks at its (missing) ghost
                CGhostOff();
                if (placed) { me.ConsumeResources(piece.m_resources, 0); CaptureRules.Ledger.Clear(); }
                string spent1 = CCosts(piece);
                string tooClose = TSLocalization.L("ts_capture_found_tooclose", "60");
                Check(!placed, "C120 a second standard 35 m from the first (the least is 60) is refused by the player's own game before anything is spent: TryPlacePiece says no", $"TryPlacePiece returned {placed}");
                Check(SaidSince(msg, s => s == tooClose) != null, "C121 and says why", $"expected '{tooClose}'; saw: {SaidLast(msg)}");
                Check(spent0 == spent1 && CaptureRules.Ledger.Count == ledger1, "C122 nothing was spent: the same materials before and after, and no payment noted", $"before: {spent0}; after: {spent1}; ledger {ledger1} -> {CaptureRules.Ledger.Count}");
            }

            // ---- far enough, but the side already holds as many as it may: refused by the SERVER, and refunded once
            if (!cF2Ok) Result("SKIP", "C123-C127 a second standard, refused by the server and refunded", "no second founding site (C01)");
            else
            {
                yield return CTravel(cF2);
                CGhostAt(OnGround(cF2));
                bool allowed2 = CaptureRules.MayPlaceStandard(me, piece);
                CGhostOff();
                string packBefore = CCosts(piece);
                me.ConsumeResources(piece.m_resources, 0);
                string packPaid = CCosts(piece);
                int foundedNow = TerritoryStore.Territories.Count(x => x.IsCapturable && x.Founded);
                int mark2 = SaidMark();
                GameObject second = CBuild("OP_Standard", OnGround(cF2), Quaternion.identity);
                Check(allowed2 && second != null && packPaid != packBefore, "C123 a standard far from every outpost passes the client's pre-check, is paid for and built (the server alone knows the side already holds one)", $"pre-check {allowed2}; paid: {packBefore} -> {packPaid}");
                string tooMany = TSLocalization.L("ts_capture_found_toomany");
                yield return WaitFor(() => SaidSince(mark2, s => s.StartsWith(tooMany)) != null, 20f);
                Check(waitOk, "C124 the server refuses it (the side holds as many founded outposts as MaxFoundedPerPlayer allows) and the builder is told why", $"expected '{tooMany}...'; saw: {SaidLast(mark2, 4)}");
                yield return WaitFor(() => CStandards().All(s => Flat(s.GetPosition(), cF2) > 4f), 8f);
                Check(waitOk && TerritoryStore.Territories.Count(x => x.IsCapturable && x.Founded) == foundedNow, "C125 the refused standard is taken down and no outpost was made", $"{CStandards().Count(s => Flat(s.GetPosition(), cF2) <= 4f)} standard(s) at the site; founded outposts {TerritoryStore.Territories.Count(x => x.IsCapturable && x.Founded)} (was {foundedNow})");
                yield return Sec(1.5f);
                string packRefunded = CCosts(piece);
                Check(packRefunded == packBefore, "C126 the cost came back, amount for amount", $"before paying: {packBefore}; paid: {packPaid}; after the refund: {packRefunded}");
                string refundSaid = SaidSince(mark2, s => s.Contains(TSLocalization.L("ts_capture_refund")));
                yield return Sec(6f);
                Check(CCosts(piece) == packBefore && CaptureRules.Ledger.Count == 0, "C127 and only once: six seconds on it is still exactly that, and the ledger of paid standards is empty", $"after 6 s: {CCosts(piece)}; ledger {CaptureRules.Ledger.Count}; refund line shown: {(refundSaid != null)}");
            }

            // ---- the founded outpost, left neutral, expires
            if (f1 != null)
            {
                Run($"terr_holder {f1.Id} none");
                yield return WaitFor(() => Stored(f1.Id) != null && !Stored(f1.Id).IsHeld, 8f);
                int mark3 = SaidMark();
                yield return WaitFor(() => Stored(f1.Id) == null, 40f);
                Check(waitOk && TerritoryIndex.Find(f1.Id) == null, "C128 a founded outpost left neutral for FoundedNeutralExpiryMinutes (0.25 here) is deleted by the server: gone from the store and from the list the player holds", waitOk ? "gone" : $"still there after 40 s: {CState(f1.Id)}");
                string expired = TSLocalization.L("ts_capture_expired", f1.DisplayName);
                yield return WaitFor(() => SaidSince(mark3, s => s == expired) != null, 6f);
                Check(waitOk, "C129 everyone is told: the Expired notice is shown", $"expected '{expired}'; saw: {SaidLast(mark3, 6)}");
                yield return WaitFor(() => CStandardOf(f1.Id) == null, 10f);
                Check(waitOk, "C130 and the standard that was its capture point is taken down with it", CKeys(CStandardOf(f1.Id)));
            }
            yield return CBypass(true);
        }

        static string Log2() => $"{TerritoryStore.Territories.Count} territories; last answer '{TerritoryClient.LastResult}'; standards {CStandards().Count}";

        // ---- no kit: a held outpost is taken by holding the ground
        static void CEditRecord(int id, Action<Territory> edit)
        {
            // The server's own file, in the mod's own format, then the mod's own reload: the cleanest way to give a record another holder with one player.
            string path = TerritoryStore.FilePath;
            TerritoryJson.FileData f = TerritoryJson.Read(File.ReadAllText(path));
            Territory t = f.Territories.Find(x => x.Id == id);
            edit(t);
            File.WriteAllText(path, TerritoryJson.Write(f));
            Run("terr_reload");
        }

        static IEnumerator CNoKit()
        {
            if (cKit) yield break;
            if (!cHave) { Result("SKIP", "C200-C209 taking a held outpost without the kit", "no outpost (C02)"); yield break; }
            Player me = Player.m_localPlayer;
            CHealthy();
            yield return CCounted(true);
            yield return CStand(cMid + new Vector3(1f, 0f, 1f), 0.5f);
            var rival = CaptureSide.Player(777000111L, "Hermund");

            // The holder is somebody who is not here (the rig has one player): written into the world file by the mod's own writer, loaded by terr_reload.
            // Not locked, and away - its last holder was seen an hour ago - so it is shielded because its holders are away.
            CEditRecord(cId, t => { t.SetHolder(rival); t.CapturedUtcTicks = 0L; t.HolderSeenUtcTicks = DateTime.UtcNow.Ticks - TimeSpan.TicksPerHour; t.NeutralUtcTicks = 0L; });
            yield return WaitFor(() => Stored(cId).HolderPlayerId == rival.PlayerId, 8f);
            Check(waitOk && Stored(cId).HolderName == "Hermund", "C200 the world file (edited with the mod's own writer) and 'terr_reload' make another player the holder", CState());
            yield return WaitFor(() => Capture.ShieldOf(cId) == ShieldReason.HoldersAway && CaptureView.Status != null && CaptureView.Status.Phase == CapturePhase.Shielded, 10f);
            CaptureClientMath.BarModel away = CBar(cId);
            Check(waitOk && away.Kind == CaptureClientMath.BarKind.ShieldAway, "C201 its holders are away (none online, last seen an hour ago): the bar in the circle says shielded - 'cannot be taken now'", $"{CBarText(away)}; HUD '{CaptureHud._sentence}'; {CState()}");
            yield return Sec(6f);
            Check(Capture.PhaseOf(cId) == CapturePhase.Shielded && (CaptureView.Status == null || CaptureView.Status.Progress <= 0f), "C202 and standing there for 6 s starts nothing", CState());

            CSet(TSConfig.CaptureLockMinutes, 2f);
            CEditRecord(cId, t => { t.CapturedUtcTicks = DateTime.UtcNow.Ticks; t.HolderSeenUtcTicks = DateTime.UtcNow.Ticks; });
            yield return WaitFor(() => Capture.ShieldOf(cId) == ShieldReason.Locked && CaptureView.Status != null && CaptureView.Status.Shield == ShieldReason.Locked, 10f);
            CaptureClientMath.BarModel locked = CBar(cId);
            Check(waitOk && locked.Kind == CaptureClientMath.BarKind.ShieldLocked && locked.LockSeconds > 0, "C203 with the lock running the bar says it was taken a short while ago and cannot be attacked", $"{CBarText(locked)}; {CState()}");
            yield return Sec(6f);
            Check(Capture.PhaseOf(cId) == CapturePhase.Shielded && (CaptureView.Status == null || CaptureView.Status.Progress <= 0f), "C204 and standing there for 6 s starts nothing", CState());

            // The lock over, its holders awake (MinDefendersOnline 0: always): an attack may start.
            CSet(TSConfig.MinDefendersOnline, 0);
            CEditRecord(cId, t => { t.CapturedUtcTicks = 0L; t.HolderSeenUtcTicks = DateTime.UtcNow.Ticks - TimeSpan.TicksPerHour; });
            int mark = SaidMark();
            yield return WaitFor(() => Capture.PhaseOf(cId) == CapturePhase.Rising && CaptureView.Status != null && CaptureView.Status.Progress > 0f, 12f);
            Check(waitOk, "C205 with no lock and its holders awake the bar starts and rises, with no standard to break", CState());
            yield return WaitFor(() => CaptureView.Status != null && CaptureView.Status.Progress >= 0.3f, 25f);
            float before = CaptureView.Status != null ? CaptureView.Status.Progress : 0f;

            // The shield comes on in the middle of the attack (the holders are away again): a running attack is not stopped.
            CSet(TSConfig.MinDefendersOnline, 1);
            yield return WaitFor(() => Capture.ShieldOf(cId) == ShieldReason.HoldersAway, 6f);
            bool shieldOn = waitOk;
            yield return Sec(3f);
            float afterP = CaptureView.Status != null ? CaptureView.Status.Progress : 0f;
            Check(shieldOn && Capture.PhaseOf(cId) == CapturePhase.Rising && afterP > before + 0.05f, "C206 the shield comes on mid-attack (holders away) and the bar goes on rising: logging off does not save an outpost under attack", $"{before * 100f:0} % -> {afterP * 100f:0} % in 3 s; {CState()}");
            yield return WaitFor(() => Stored(cId).HolderPlayerId == cPid, 50f);
            Territory t = Stored(cId);
            Check(waitOk && t.CapturedUtcTicks > 0L, "C207 it runs to the end: the record's holder is this player", CState());
            string taken = TSLocalization.L("ts_capture_taken", cMe, cOutpost);
            yield return WaitFor(() => SaidSince(mark, s => s == taken) != null, 6f);
            Check(waitOk, "C208 everyone is told: the Taken notice is shown", $"expected '{taken}'; saw: {SaidLast(mark, 4)}");
            yield return Sec(3f);
            Check(CStandards().Count == 0, "C209 and the taker gets no standard", $"{CStandards().Count} standards in the world");
        }

        // ---- what a single player cannot show
        static IEnumerator CNotAssessed()
        {
            const string second = "needs a second player";
            NotAssessed("C190 two sides in the circle freeze the bar: Contested, for two guilds, for two lone players, for three", second);
            NotAssessed("C191 a defender in the circle freezes an attack, and the holders' absence shields them (the rule with no kit, and the standard's shield with it, against a real second player)", second);
            NotAssessed("C192 a guild holds an outpost, its members are its members and its colour tints the standard (also needs the Guilds mod)", second + " and Guilds");
            NotAssessed("C193 the UnderAttack notice reaches the holders when somebody else hits the standard, and the Restored notice when a shielded one fell", second);
            NotAssessed("C194 a non-admin's terr_holder, terr_standard and founding requests are refused by the server", "needs a second, non-admin client");
            NotAssessed("C195 the TS_noCount key is ignored when a non-admin's character carries it", "needs a second, non-admin client");
            NotAssessed("C196 MinDefendersOnline above 1 with holders joining and leaving, and the grace after the last one logs off", second);
            NotAssessed("C197 the founding limit counts per side: a second side may found its own while the first is at its limit", second);
            NotAssessed("C198 a supply round skips a cache with a player within 12 m of it or with the chest open, and comes back 30 s later", "not driven here (it would add about 90 s), and a second player for the chest being open");
            NotAssessed("C199 everything above on a dedicated server with remote clients (the standard's ZDO owned by a client, the capture message down a real connection)", "needs a dedicated-server rig (tools/server-smoke.ps1 covers the server's own side)");
            yield break;
        }
    }

}
