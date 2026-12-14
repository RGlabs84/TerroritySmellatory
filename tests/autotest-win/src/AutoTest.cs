// TerrAutoTest: drives the real Valheim CLIENT unattended through TerroritySmellatory's world PvP rule (0.6.0), in a single-player
// world - so this game is the server and a player at once (the listen-host path: TerritoryServer.PublishLocal, TerritoryClient.Send ->
// OnLocalRequest). Inert unless TS_AUTOTEST_OUT is set. Adapted from AwayFromHome's tools/afh-autotest (AutoTest.cs), itself
// DvergrAllies' / Runic's / BCAutoTest's. Facts: libs-Tools/VALHEIM-CLIENT-TEST-DRIVER-FACTS.md.
//
// Phases: A boot (plugin and version), W into a world, G the game's language is set to English for the run (and put back at the end),
// P the world PvP rule (tests/autotest-win/src/PhaseP.cs), C capturable outposts (0.7.0, tests/autotest-win/src/PhaseC.cs: with the war-camp kit
// installed, or without it - TS_AUTOTEST_KIT says which the runner set up), U the territory panel as a menus-schema-v2 window
// (src/PhaseU.cs), L the ten languages and the player's override files (src/PhaseL.cs, 9L), E the error lines.
// TS_AUTOTEST_ONLY (letters, like GMWAutoTest) picks the in-world phases: empty = P, C, U and L.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using TerroritySmellatory;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;

namespace TerrAutoTest
{
    [BepInPlugin("wubarrk.terrautotest", "Terr AutoTest", "0.1.0")]
    [BepInDependency("wubarrk.terroritysmellatory")]
    public partial class AutoTest : BaseUnityPlugin
    {
        internal static string Out, Img;
        internal static ManualLogSource L;
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        static readonly List<string> results = new List<string>();
        static int pass, fail, warn, skip, na;
        static string phase = "-";
        static bool finished;
        static float timeoutSeconds = 1200f;
        static DateTime startedUtc;
        static Coroutine mainRoutine;

        const string WorldName = "TerrAutoTest";
        const string WorldSeed = "TerrTest01";
        const string CharacterFile = "terrautotest";
        static string saveDir, saveRefusal;

        void Awake()
        {
            Out = Environment.GetEnvironmentVariable("TS_AUTOTEST_OUT");
            L = Logger;
            if (string.IsNullOrEmpty(Out)) { Logger.LogInfo("TerrAutoTest is inert: TS_AUTOTEST_OUT is not set."); return; }
            startedUtc = DateTime.UtcNow;
            Img = Path.Combine(Out, "img");
            Directory.CreateDirectory(Out);
            Directory.CreateDirectory(Img);
            if (float.TryParse(Environment.GetEnvironmentVariable("TS_AUTOTEST_TIMEOUT") ?? "", NumberStyles.Float, IC, out float t) && t > 60f) timeoutSeconds = t;

            // Every character and world this run makes goes to the run's own save folder, never the owner's real saves.
            saveDir = Environment.GetEnvironmentVariable("TS_AUTOTEST_SAVEDIR");
            if (!string.IsNullOrEmpty(saveDir)) { Directory.CreateDirectory(saveDir); Utils.SetSaveDataPath(saveDir); }
            else if (Application.platform == RuntimePlatform.WindowsPlayer) saveRefusal = "TS_AUTOTEST_SAVEDIR is not set: on Windows the run would write the owner's real Valheim saves";

            ErrorWatch.Install();
            var backstop = new System.Threading.Thread(() =>
            {
                System.Threading.Thread.Sleep(TimeSpan.FromSeconds(timeoutSeconds + 120f));
                try { File.AppendAllText(Path.Combine(Out, "driver.log"), "backstop: the game did not quit in time; killing it\n"); } catch { }
                System.Diagnostics.Process.GetCurrentProcess().Kill();
            }) { IsBackground = true, Name = "TerrAutoTest backstop" };
            backstop.Start();

            // 0.7.1: the dedicated server's half of the two-party test (src/Multiplayer.cs): no menus, no player, saves where -savedir says.
            if (MpRole == "server")
            {
                mainRoutine = StartCoroutine(MpServerMain());
                return;
            }
            mainRoutine = StartCoroutine(Main());
            StartCoroutine(Watchdog());
        }

        // ------------------------------------------------------------------------------------------ logging and results
        static string T => Time.realtimeSinceStartup.ToString("0.0", IC).PadLeft(7);
        internal static void Log(string s) { L.LogInfo(s); try { File.AppendAllText(Path.Combine(Out, "driver.log"), $"[{T}] {s}\n"); } catch { } }

        internal static void Result(string verdict, string name, string detail)
        {
            switch (verdict) { case "PASS": pass++; break; case "FAIL": fail++; break; case "WARN": warn++; break; case "SKIP": skip++; break; case "NA": na++; break; }
            detail = (detail ?? "").Replace("\r", " ").Replace("\n", " | ").Replace("\t", " ");
            string line = $"{verdict}\t{phase}\t{name}\t{detail}";
            results.Add(line);
            Log("RESULT " + line);
            try
            {
                File.WriteAllText(Path.Combine(Out, "results.tsv"), "verdict\tphase\tcheck\tdetail\n" + string.Join("\n", results) + "\n");
                File.WriteAllText(Path.Combine(Out, "results.txt"), Summary() + "\n\n" + string.Join("\n", results.Select(Pretty)) + "\n");
            }
            catch { }
        }
        static string Pretty(string tsv) { var c = tsv.Split('\t'); return c.Length < 4 ? tsv : $"{c[0],-4}  {c[1]}  {c[2]}: {c[3]}"; }
        static string Summary() => $"TerrAutoTest: {pass} pass, {fail} fail, {warn} warn, {skip} skip, {na} not assessed (phase {phase}, {(DateTime.UtcNow - startedUtc).TotalSeconds:0} s)";
        internal static void Check(bool ok, string name, string detail) => Result(ok ? "PASS" : "FAIL", name, detail);

        // ------------------------------------------------------------------------------------------ coroutine helpers
        static bool waitOk;
        static IEnumerator WaitFor(Func<bool> cond, float timeout)
        {
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                bool ok = false;
                try { ok = cond(); } catch { }
                if (ok) { waitOk = true; yield break; }
                if (Time.realtimeSinceStartup - start > timeout) { waitOk = false; yield break; }
                yield return null;
            }
        }
        static IEnumerator Sec(float s) { yield return new WaitForSecondsRealtime(s); }

        static IEnumerator Flat(IEnumerator inner, string what)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(inner);
            while (stack.Count > 0)
            {
                if (finished) yield break;
                object current = null;
                bool more;
                try { more = stack.Peek().MoveNext(); if (more) current = stack.Peek().Current; }
                catch (Exception e) { Result("FAIL", what + " threw", e.ToString()); yield break; }
                if (!more) { stack.Pop(); continue; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
        }

        IEnumerator RunPhase(string name, string title, Func<IEnumerator> body)
        {
            phase = name;
            Log($"==== phase {name}: {title}");
            int mark = ErrorWatch.Mark();
            float t0 = Time.realtimeSinceStartup;
            IEnumerator e = null;
            try { e = body(); } catch (Exception ex) { Result("FAIL", "phase setup", ex.ToString()); }
            if (e != null) yield return StartCoroutine(Flat(e, "phase " + name));
            ReportErrors(mark, "log during phase " + name);
            Log($"==== phase {name} done in {Time.realtimeSinceStartup - t0:0.0} s");
        }

        static void ReportErrors(int mark, string label)
        {
            List<string> lines = ErrorWatch.Since(mark);
            List<string> mine = lines.Where(ErrorWatch.MentionsMod).ToList();
            if (mine.Count > 0) Result("FAIL", label, $"{mine.Count} TerroritySmellatory error/exception line(s): " + string.Join(" || ", mine.Take(4).Select(Short)));
            else if (lines.Count > 0) Result("INFO", label, $"no TerroritySmellatory errors; {lines.Count} other error line(s): " + string.Join(" || ", lines.Take(3).Select(Short)));
            else Result("PASS", label, "no error or exception lines");
        }
        static string Short(string s) => s.Length > 400 ? s.Substring(0, 400) + "..." : s;

        // ------------------------------------------------------------------------------------------ main
        static bool inWorld;
        static Vector3 startPos;

        IEnumerator Main()
        {
            Log($"TerrAutoTest: results in {Out}; overall timeout {timeoutSeconds:0} s");
            yield return WaitFor(() => FejdStartup.instance != null, 300f);
            if (!waitOk) { Result("FAIL", "main menu", "FejdStartup never appeared within 300 s"); yield return Quit(); yield break; }
            StartCoroutine(Mute());
            yield return new WaitForSecondsRealtime(4f);

            string savePath = Utils.GetSaveDataPath(FileHelpers.FileSource.Local);
            if (saveRefusal == null && !string.IsNullOrEmpty(saveDir) && !Path.GetFullPath(savePath).StartsWith(Path.GetFullPath(saveDir), StringComparison.OrdinalIgnoreCase))
                saveRefusal = $"the save path is {savePath}, not the run's {saveDir}";
            if (saveRefusal != null) { phase = "safety"; Result("FAIL", "saves redirected to the run folder", saveRefusal + ": nothing run"); yield return Quit("safety refusal"); yield break; }
            Log($"saves go to {savePath}");

            yield return RunPhase("A", "boot", PhaseA);

            // 0.7.1: the client's half of the two-party test - join the throwaway dedicated server, run phase F (src/Multiplayer.cs), nothing else.
            if (!string.IsNullOrEmpty(MpTarget))
            {
                yield return MpClientMain();
                phase = "end";
                ReportErrors(0, "log over the whole run");
                yield return Quit();
                yield break;
            }

            yield return RunPhase("W", "into a single-player world", EnterWorld);
            if (inWorld && Player.m_localPlayer != null)
            {
                string only = Environment.GetEnvironmentVariable("TS_AUTOTEST_ONLY") ?? "";
                var phases = new (string id, string title, Func<IEnumerator> body)[]
                {
                    ("P", "0.6.0: the world's PvP rule - open country, a safe haven, a plain plot, the inventory toggle, the panel, a reload", PhaseP),
                    ("C", "0.7.0: capturable outposts - held, shielded, taken, founded, supplied, with or without the war-camp kit", PhaseC),
                    ("U", "menus schema v2: the territory panel is one window - centred, kept on the screen, input gate, Esc, vanilla menus, drag, every tab", PhaseU),
                    ("L", "9L: ten languages word every key as the repo's files say, the player's override files, the panel in every script", PhaseL),
                    ("H", "0.7.2: an admin's no-cost standard, and hidden outposts raised as a player comes near, with pictures", PhaseH),
                    ("Q", "0.7.3: quest areas - a territory named after a quest set narrows QuestyMcTreasureface's Tanners to its ground (only with -Only Q)", PhaseQ),
                };
                // Q needs the quest mod installed beside this one, so it runs only when named (the runner installs the quest mod for it alone).
                bool Picked(string id) => id == "Q" ? only.IndexOf("Q", StringComparison.OrdinalIgnoreCase) >= 0 : only.Length == 0 || only.IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0;
                bool anySelected = phases.Any(ph => Picked(ph.id));
                // 9L trap 5: P and C read English sentences, and the game may be in the owner's language. The game's own switch (Localization.SetLanguage)
                // sets it to English for the run; the registry key it writes is one the runner exports before and puts back after.
                if (anySelected) yield return RunPhase("G", "the game's language for the run", ForceEnglish);
                foreach (var ph in phases)
                {
                    if (!Picked(ph.id)) { phase = ph.id; Result("SKIP", ph.title, "not selected"); continue; }
                    yield return RunPhase(ph.id, ph.title, ph.body);
                }
                if (anySelected) yield return RunPhase("G", "the game's language put back", RestoreLanguage);
            }
            else { phase = "P"; Result("SKIP", "every in-world phase", "not in a world (phase W failed)"); }
            phase = "end";
            ReportErrors(0, "log over the whole run");
            yield return Quit();
        }

        // ------------------------------------------------------------------------------------------ the game's language
        static string startLanguage;

        /// <summary>English for the in-world phases, through the game's own settings path (Localization.SetLanguage). The owner's language is put back at the end.</summary>
        IEnumerator ForceEnglish()
        {
            Localization loc = Localization.instance;
            startLanguage = loc.GetSelectedLanguage();
            if (startLanguage != "English")
            {
                loc.SetLanguage("English");
                yield return Sec(0.6f);
            }
            Check(loc.GetSelectedLanguage() == "English" && TSLocalization.Language == "English",
                "G1 the game is in English for the run (the checks compare the mod's English sentences)",
                $"the game was in {startLanguage}; now {loc.GetSelectedLanguage()}, the mod's words are in {TSLocalization.Language}");
        }

        IEnumerator RestoreLanguage()
        {
            Localization loc = Localization.instance;
            if (string.IsNullOrEmpty(startLanguage)) yield break;
            if (loc.GetSelectedLanguage() != startLanguage)
            {
                loc.SetLanguage(startLanguage);
                yield return Sec(0.6f);
            }
            Check(loc.GetSelectedLanguage() == startLanguage && TSLocalization.Language == startLanguage, "G2 the game's language is put back to what it was",
                $"{loc.GetSelectedLanguage()} (it was {startLanguage}), the mod's words are in {TSLocalization.Language}");
        }

        // ------------------------------------------------------------------------------------------ work that needs an OnGUI pass
        // A GUIStyle is measured and a window's state is read most safely inside OnGUI, so a phase hands the work to this plugin's own OnGUI and waits.
        static Action guiJob;
        static bool guiDone;
        static Exception guiError;

        void OnGUI()
        {
            Action job = guiJob;
            if (job == null || Event.current == null || Event.current.type != EventType.Repaint) return;
            guiJob = null;
            try { job(); } catch (Exception e) { guiError = e; }
            guiDone = true;
        }

        /// <summary>Runs <paramref name="job"/> in the next Repaint pass of OnGUI. Sets <see cref="guiRan"/> (false when no pass came within the time, or the job threw: <see cref="guiError"/>).</summary>
        static bool guiRan;
        static IEnumerator InGui(Action job, float timeout = 4f)
        {
            guiDone = false;
            guiError = null;
            guiJob = job;
            float t0 = Time.realtimeSinceStartup;
            while (!guiDone && Time.realtimeSinceStartup - t0 < timeout) yield return null;
            guiJob = null;
            guiRan = guiDone && guiError == null;
        }

        IEnumerator PhaseA()
        {
            Check(BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue(Plugin.Guid, out var info), "TerroritySmellatory loaded",
                info != null ? $"{info.Metadata.Name} {info.Metadata.Version}" : "not in the chainloader");
            string want = Environment.GetEnvironmentVariable("TS_EXPECT_VERSION");
            if (!string.IsNullOrEmpty(want)) Check(info != null && info.Metadata.Version.ToString() == want, "plugin version is the one under test (read from the loaded DLL)", $"{info?.Metadata.Version} (want {want})");
            yield break;
        }

        static void WriteDone(string why)
        {
            try { File.WriteAllText(Path.Combine(Out, "done.txt"), Summary() + (why != null ? " - " + why : "") + "\n"); } catch { }
            Log("DONE " + Summary() + (why != null ? " - " + why : ""));
        }

        IEnumerator Quit(string why = null)
        {
            if (finished) yield break;
            finished = true;
            WriteDone(why);
            if (Game.instance != null && Player.m_localPlayer != null)
            {
                Log("logging out");
                try { Game.instance.Logout(true, true); } catch (Exception e) { Log("logout threw: " + e.Message); }
                float t0 = Time.realtimeSinceStartup;
                while (ZNet.instance != null && Time.realtimeSinceStartup - t0 < 60f) yield return new WaitForSecondsRealtime(0.5f);
                yield return new WaitForSecondsRealtime(2f);
            }
            Log("Application.Quit");
            Application.Quit();
            yield return new WaitForSecondsRealtime(30f);
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }

        IEnumerator Watchdog()
        {
            while (!finished)
            {
                if ((DateTime.UtcNow - startedUtc).TotalSeconds > timeoutSeconds)
                {
                    Result("FAIL", "overall timeout", $"still running after {timeoutSeconds:0} s (in phase {phase}); quitting");
                    if (mainRoutine != null) StopCoroutine(mainRoutine);
                    yield return Quit("overall timeout");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(1f);
            }
        }

        IEnumerator Mute() { while (true) { AudioListener.volume = 0f; yield return new WaitForSecondsRealtime(0.5f); } }

        // ------------------------------------------------------------------------------------------ world entry
        static PlayerProfile EnsureCharacter()
        {
            var profile = new PlayerProfile(CharacterFile, FileHelpers.FileSource.Local);
            if (!profile.Load()) { profile = new PlayerProfile(CharacterFile, FileHelpers.FileSource.Local); profile.SetName("Terrtester"); }
            profile.m_firstSpawn = false;
            profile.Save();
            return profile;
        }

        IEnumerator EnterWorld()
        {
            inWorld = false;
            var profile = EnsureCharacter();
            Game.SetProfile(profile.GetFilename(), profile.m_fileSource);
            SaveSystem.ClearWorldListCache(true);
            global::World world;
            if (SaveSystem.TryGetSaveByName(WorldName, SaveDataType.World, out var save) && !save.IsDeleted)
                world = global::World.LoadWorld(save);
            else
            {
                world = new global::World(WorldName, WorldSeed) { m_fileSource = FileHelpers.FileSource.Local };
                SaveSystem.SetSaveNumber(0u);
                world.SaveWorldFWLData(DateTime.Now);
                Log($"world {WorldName} created (seed {WorldSeed})");
            }
            FejdStartup.instance.m_world = world;
            ZNet.m_onlineBackend = OnlineBackendType.Steamworks;
            ZNet.SetServer(true, false, false, world.m_name, "", world);
            ZNet.ResetServerHost();
            FejdStartup.instance.LoadMainScene();
            float t0 = Time.realtimeSinceStartup;
            yield return WaitFor(() => Player.m_localPlayer != null && ZoneSystem.instance != null && ZoneSystem.instance.IsActiveAreaLoaded() && !Player.m_localPlayer.IsTeleporting(), 900f);
            if (!waitOk) { Result("FAIL", "spawn", "no player in a loaded world within 900 s"); yield break; }
            Result("PASS", "spawn", $"player in the world after {Time.realtimeSinceStartup - t0:0} s");
            yield return Sec(8f);
            Player p = Player.m_localPlayer;
            p.SetGodMode(true);
            p.SetGhostMode(true);
            startPos = p.transform.position;   // the world's start: where the phases look for open ground from, whatever an earlier phase did with the player
            inWorld = true;
        }

        static float Ground(Vector3 p) => ZoneSystem.instance.GetGroundHeight(p);
        static Vector3 OnGround(Vector3 p) => new Vector3(p.x, Ground(p), p.z);

        static void Face(Vector3 dir)
        {
            Player p = Player.m_localPlayer;
            if (p == null || dir.sqrMagnitude < 1e-6f) return;
            var flat = new Vector3(dir.x, 0f, dir.z).normalized;
            p.m_lookYaw = Quaternion.LookRotation(flat);
            p.m_lookPitch = 0f;
            p.SetLookDir(flat);
            p.transform.rotation = Quaternion.LookRotation(flat);
        }

        // ------------------------------------------------------------------------------------------ screenshots
        static MethodInfo captureMethod;
        static IEnumerator Shot(string name, bool keepHud = true)
        {
            bool hid = false;
            if (!keepHud && Hud.instance != null && !Hud.instance.m_userHidden) { Hud.instance.m_userHidden = true; hid = true; }
            yield return new WaitForSecondsRealtime(0.4f);
            string path = Path.Combine(Img, name + ".png");
            try
            {
                if (captureMethod == null)
                {
                    Type sc = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule");
                    captureMethod = sc?.GetMethod("CaptureScreenshot", new[] { typeof(string) });
                }
                if (captureMethod == null) Log("screenshot: ScreenCapture not found");
                else captureMethod.Invoke(null, new object[] { path });
            }
            catch (Exception e) { Log("screenshot failed: " + e.Message); }
            yield return new WaitForSecondsRealtime(0.8f);
            if (hid && Hud.instance != null) Hud.instance.m_userHidden = false;
            Log("screenshot " + path + (File.Exists(path) ? "" : " (not written yet)"));
        }
    }

    /// <summary>Every error, fatal and exception line any BepInEx log source writes while the driver runs.</summary>
    internal sealed class ErrorWatch : ILogListener
    {
        static readonly List<string> lines = new List<string>();
        static bool installed;
        internal static void Install() { if (installed) return; installed = true; BepInEx.Logging.Logger.Listeners.Add(new ErrorWatch()); }
        internal static int Mark() { lock (lines) return lines.Count; }
        internal static List<string> Since(int mark) { lock (lines) return lines.Skip(mark).ToList(); }
        // The kit's own errors count as ours too: phase C runs the two mods side by side, and a failure of either is a failure of the run.
        internal static bool MentionsMod(string line) => (line.IndexOf("TerroritySmellatory", StringComparison.OrdinalIgnoreCase) >= 0 || line.IndexOf("territor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                          line.IndexOf("GuildyMcWarface", StringComparison.OrdinalIgnoreCase) >= 0) && line.IndexOf("Terr AutoTest", StringComparison.Ordinal) < 0;

        public void LogEvent(object sender, LogEventArgs e)
        {
            try
            {
                string text = e.Data?.ToString() ?? "";
                bool bad = (e.Level & (LogLevel.Error | LogLevel.Fatal)) != 0 || text.IndexOf("Exception", StringComparison.Ordinal) >= 0;
                if (!bad) return;
                string src = e.Source?.SourceName ?? "?";
                if (src == "Terr AutoTest" && (e.Level & (LogLevel.Error | LogLevel.Fatal)) == 0) return;
                string line = $"[{e.Level}:{src}] {text}";
                lock (lines) lines.Add(line);
                if (AutoTest.Out != null) File.AppendAllText(Path.Combine(AutoTest.Out, "errors.log"), line + "\n");
            }
            catch { }
        }
        public void Dispose() { }
    }
}
