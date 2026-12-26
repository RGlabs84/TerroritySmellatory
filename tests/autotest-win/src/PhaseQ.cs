// Phase Q: 0.7.3's quest areas on a real client (a single-player world: this game is the server and the player, the listen-host path), with
// QuestyMcTreasureface 0.1.0 installed from its released zip by the runner (-Only Q; never in the default run).
//
// The server halves (every call, the replace, the clear, the quest mod absent) are tools/quest-smoke.ps1's. This is what only a game with both mods
// shows: what a territory DOES to the quest mod's people. Two Tanners with no town are registered the way Peons & Peasants registers its townsfolk
// (QuestingQuestAPI.RegisterGivers, owner "TerrAutoTest", each at a post on the ground), one inside where a territory will stand and one 22 m outside it.
// (Not signs bound with quest_bind: the quest mod 0.1.0 gives a bound object only the town it was bound with and never places it by areas - its
// NpcDirectory.Bound / BoundGiver.ToNpc - so a mapped set is offered by no bound sign without a town. Found by this phase's first run, 2026-12-14.) The starter set "meadowstead" (first-steps.json: Tanner@meadowstead) is mapped by no
// quest-sets.json, so it is OPEN: both offer. A territory named "Meadowstead" (set "meadowstead") narrows it to its ground: only the Tanner inside offers.
// Renamed ("Elsewhere Hall", a set no quest uses) the set is open again; renamed back it narrows again; removed it is open again.
// The marks are the quest mod's own answer to this player (QuestingQuestAPI.MarkFor), read by reflection: this driver has no reference to the quest mod.
//   Q01 the quest mod is loaded, says Has("areas"), and the bridge found it      Q02 the two Tanners are registered and both offer (the set is open)
//   Q03 "Meadowstead" made round the inside Tanner: the quest mod holds its circle, the inside Tanner offers, the outside one offers nothing
//   Q04 renamed "Elsewhere Hall": the old set is gone from the quest mod and both offer again      Q05 renamed back: narrowed again
//   Q06 removed: the quest mod holds none of ours and both offer      Q07 the two Tanners unregistered; no call refused
//   Q08/Q09 ONLY when the runner was given a quest mod DLL (-QuestDll, TS_AUTOTEST_QUEST_BOUND=1; QuestyMcTreasureface 0.1.1 fixed what
//   0.1.0 lacked): three signs bound with quest_bindzdo. Q08, with 'Meadowstead' mapped: a sign with no town inside offers, one with no
//   town outside offers nothing, one bound to the town 'meadowstead' offers wherever it stands. Q09, renamed away: the no-town sign
//   outside offers again. Without -QuestDll they write no row at all.
// NOT shown here: Peons & Peasants people (the quest mod's own joint test J), a dedicated server with a remote player, a quest-sets.json clash.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using TerroritySmellatory;
using UnityEngine;

namespace TerrAutoTest
{
    public partial class AutoTest
    {
        const string QInside = "terrq.tanner.in", QOutside = "terrq.tanner.out", QOwner = "TerrAutoTest";

        static Type QApi() => AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "QuestMod")?.GetType("QuestMod.QuestingQuestAPI");

        static int QMark(string giver)
        {
            try { return (int)QApi().GetMethod("MarkFor", new[] { typeof(string) }).Invoke(null, new object[] { giver }); }
            catch (Exception) { return -1; }
        }

        static bool QReady()
        {
            try { return (bool)QApi().GetProperty("Ready").GetValue(null, null); }
            catch (Exception) { return false; }
        }

        /// <summary>The quest mod's own table of registered circles (QuestMod.Quests.Server.AreaRegistry.Instance), ours only, as "set (x, z) r".</summary>
        static List<string> QOurs()
        {
            var list = new List<string>();
            Type reg = QApi()?.Assembly.GetType("QuestMod.Quests.Server.AreaRegistry");
            if (reg == null) return null;
            const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic;
            object inst = reg.GetField("Instance", any | BindingFlags.Static)?.GetValue(null);
            if (!(reg.GetMethod("All", any | BindingFlags.Instance)?.Invoke(inst, null) is IEnumerable all)) return null;
            foreach (object o in all)
            {
                Type t = o.GetType();
                object F(string n) => t.GetField(n, any | BindingFlags.Instance)?.GetValue(o);
                if ((string)F("Owner") != "TerroritySmellatory") continue;
                list.Add(string.Format(CultureInfo.InvariantCulture, "{0} ({1:0.##}, {2:0.##}) r {3:0.##}", F("Set"), F("X"), F("Z"), F("Radius")));
            }
            return list;
        }

        static string QMarks() => $"inside {QMark(QInside)}, outside {QMark(QOutside)} (1 offer, 0 none)";

        const string QSignIn = "terrq.sign.in", QSignOut = "terrq.sign.out", QSignTown = "terrq.sign.town";
        static string QSignMarks() => $"no-town sign inside {QMark(QSignIn)}, no-town sign outside {QMark(QSignOut)}, sign bound to 'meadowstead' (outside) {QMark(QSignTown)} (1 offer, 0 none)";

        static string QRun(string line)
        {
            global::Console c = global::Console.instance;
            if (c == null) return "no console";
            c.TryRunCommand(line, false, true);
            var lines = c.m_chatBuffer.Skip(Math.Max(0, c.m_chatBuffer.Count - 2)).Select(x => System.Text.RegularExpressions.Regex.Replace(x ?? "", "<[^>]+>", "").Trim()).Where(x => x.Length > 0).ToList();
            return lines.Count == 0 ? "(the console printed nothing)" : string.Join(" / ", lines);
        }

        static GameObject QSign(Vector3 at)
        {
            GameObject prefab = ZNetScene.instance.GetPrefab("sign");
            if (prefab == null) return null;
            at.y = ZoneSystem.instance.GetGroundHeight(at);
            return UnityEngine.Object.Instantiate(prefab, at, Quaternion.identity);
        }

        static string QBind(GameObject g, string id, string town, string name)
        {
            ZDO z = g != null ? g.GetComponent<ZNetView>()?.GetZDO() : null;
            if (z == null) return "no ZDO";
            return QRun($"quest_bindzdo {z.m_uid.UserID.ToString(IC)} {z.m_uid.ID.ToString(IC)} {id} Tanner {town} {name}");
        }

        static IEnumerator PhaseQ()
        {
            Player me = Player.m_localPlayer;
            if (Environment.GetEnvironmentVariable("TS_AUTOTEST_QUEST") != "1" || QApi() == null)
            {
                Result("FAIL", "Q01 the quest mod is installed for this phase", $"TS_AUTOTEST_QUEST '{Environment.GetEnvironmentVariable("TS_AUTOTEST_QUEST")}', QuestMod loaded {QApi() != null}");
                yield break;
            }
            me.SetGodMode(true);

            // ---- Q01
            bool has = false;
            try { has = (bool)QApi().GetMethod("Has").Invoke(null, new object[] { "areas" }); } catch (Exception) { }
            yield return WaitFor(() => QReady() && QuestBridge.State != null && QuestBridge.State.Accepted != null, 30f);
            Check(has && waitOk && QuestBridge.State.Refusals == 0,
                "Q01 the quest mod is loaded and says Has(\"areas\"), and the bridge found it and its first list was taken",
                $"QuestMod {QApi().Assembly.GetName().Version}; Has(areas) {has}; journal ready {QReady()}; bridge calls {QuestBridge.State?.Calls}, refused {QuestBridge.State?.Refusals}, taken '{QuestBridge.State?.Accepted}'");

            // ---- Q02: two Tanners with no town, registered as Peons & Peasants registers its people: the open set is offered by both
            Vector3 home = me.transform.position;
            Vector3 fwd = me.transform.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            Vector3 inPos = home + fwd * 8f, outPos = home - fwd * 14f;
            inPos.y = ZoneSystem.instance.GetGroundHeight(inPos);
            outPos.y = ZoneSystem.instance.GetGroundHeight(outPos);
            var posts = new Dictionary<string, Vector3> { [QInside] = inPos, [QOutside] = outPos };
            string Person(string id, string name, Vector3 at) => string.Format(IC, "{{\"id\":\"{0}\",\"role\":\"Tanner\",\"name\":\"{1}\",\"x\":{2:0.###},\"y\":{3:0.###},\"z\":{4:0.###}}}", id, name, at.x, at.y, at.z);
            string people = "[" + Person(QInside, "Tilda Inside", inPos) + "," + Person(QOutside, "Tanja Outside", outPos) + "]";
            Func<string> peopleJson = () => people;
            Func<string, float[]> positionOf = id => posts.TryGetValue(id ?? "", out Vector3 v) ? new[] { v.x, v.y, v.z } : null;
            bool registered = false;
            try { registered = (bool)QApi().GetMethod("RegisterGivers").Invoke(null, new object[] { QOwner, peopleJson, positionOf }); } catch (Exception ex) { Log("RegisterGivers threw: " + ex); }
            yield return WaitFor(() => QMark(QInside) == 1 && QMark(QOutside) == 1, 30f);
            Check(registered && waitOk, "Q02 two Tanners with no town (22 m apart), registered through RegisterGivers as Peons & Peasants registers its people, both offer: the starter set is open, as nothing maps it",
                $"RegisterGivers answered {registered}; {QMarks()}; {people}");

            // ---- Q03: the territory "Meadowstead" round the inside Tanner narrows the set to its ground
            var t = new Territory { Name = "Meadowstead", Kind = TerritoryShapeKind.Circle, X = inPos.x, Y = inPos.y, Z = inPos.z, HalfX = 6f, HalfZ = 6f };
            Territory made = TerritoryServer.ServerCreate(t, "TerrAutoTest", null, out string error, out bool saveFailed);
            if (made == null) { Result("FAIL", "Q03 the server makes the territory 'Meadowstead'", $"{error} (save failed {saveFailed})"); yield break; }
            yield return WaitFor(() => QOurs()?.Any(s => s.StartsWith("meadowstead ")) == true && QMark(QInside) == 1 && QMark(QOutside) == 0, 30f);
            Check(waitOk, "Q03 a territory named 'Meadowstead' (r 6 m) round the inside Tanner: the quest mod holds its circle as set 'meadowstead', the Tanner inside offers and the one outside offers nothing",
                $"the quest mod holds: {string.Join("; ", QOurs() ?? new List<string>())}; {QMarks()}");

            // ---- Q04: renamed, the set is open again
            Territory renamed = TerritoryStore.Get(made.Id).Clone();
            renamed.Name = "Elsewhere Hall";
            bool okRename = TerritoryServer.ServerEdit(renamed, "the test renames Meadowstead");
            yield return WaitFor(() => QOurs()?.Any(s => s.StartsWith("meadowstead ")) == false && QOurs().Any(s => s.StartsWith("elsewhere-hall ")) && QMark(QInside) == 1 && QMark(QOutside) == 1, 30f);
            Check(okRename && waitOk, "Q04 renamed 'Elsewhere Hall' (a set no quest uses): 'meadowstead' is gone from the quest mod, the set is open again and both Tanners offer",
                $"the quest mod holds: {string.Join("; ", QOurs() ?? new List<string>())}; {QMarks()}");

            // ---- Q05: renamed back, narrowed again
            Territory back = TerritoryStore.Get(made.Id).Clone();
            back.Name = "Meadowstead";
            bool okBack = TerritoryServer.ServerEdit(back, "the test renames it back");
            yield return WaitFor(() => QMark(QInside) == 1 && QMark(QOutside) == 0, 30f);
            Check(okBack && waitOk, "Q05 renamed back to 'Meadowstead': narrowed again, only the Tanner inside offers", QMarks());

            // ---- Q08/Q09: bound signs, only against a quest mod DLL the runner was given (0.1.1's fix)
            var signs = new List<GameObject>();
            bool bound = Environment.GetEnvironmentVariable("TS_AUTOTEST_QUEST_BOUND") == "1";
            if (bound)
            {
                GameObject sIn = QSign(inPos + fwd * 2f), sOut = QSign(outPos - fwd * 2f), sTown = QSign(outPos - fwd * 5f);
                signs.AddRange(new[] { sIn, sOut, sTown });
                yield return null;
                yield return null;
                string b1 = QBind(sIn, QSignIn, "-", "Sign Inside"), b2 = QBind(sOut, QSignOut, "-", "Sign Outside"), b3 = QBind(sTown, QSignTown, "meadowstead", "Sign Of The Town");
                yield return WaitFor(() => QMark(QSignIn) == 1 && QMark(QSignOut) == 0 && QMark(QSignTown) == 1, 30f);
                Check(waitOk, "Q08 'meadowstead' mapped by the territory: a sign bound with no town inside it offers, one with no town outside offers nothing, one bound to the town 'meadowstead' offers though it stands outside",
                    $"QuestMod {QApi().Assembly.GetName().Version}; {QSignMarks()}; the console said '{b1}', '{b2}', '{b3}'");
                Territory away = TerritoryStore.Get(made.Id).Clone();
                away.Name = "Elsewhere Hall";
                bool okAway = TerritoryServer.ServerEdit(away, "the test renames Meadowstead again");
                yield return WaitFor(() => QMark(QSignIn) == 1 && QMark(QSignOut) == 1 && QMark(QSignTown) == 1, 30f);
                Check(okAway && waitOk, "Q09 renamed away: the set is open again, so the no-town sign outside offers too (and the other two still do)", QSignMarks());
            }

            // ---- Q06: removed, open again
            bool okDel = TerritoryServer.ServerDelete(TerritoryStore.Get(made.Id), "the test removes it");
            yield return WaitFor(() => QOurs()?.Count == 0 && QMark(QInside) == 1 && QMark(QOutside) == 1, 30f);
            Check(okDel && waitOk, "Q06 the territory removed: the quest mod holds none of ours and both Tanners offer again",
                $"the quest mod holds {QOurs()?.Count} of ours; {QMarks()}; bridge calls {QuestBridge.State.Calls}");

            // ---- Q07: clean up
            if (bound)
            {
                foreach (string id in new[] { QSignIn, QSignOut, QSignTown }) QRun("quest_unbind " + id);
                yield return WaitFor(() => QMark(QSignIn) == 0 && QMark(QSignOut) == 0 && QMark(QSignTown) == 0, 15f);
                foreach (GameObject g in signs)
                    if (g != null) ZNetScene.instance.Destroy(g);
            }
            bool unreg = false;
            try { unreg = (bool)QApi().GetMethod("UnregisterGivers").Invoke(null, new object[] { QOwner }); } catch (Exception ex) { Log("UnregisterGivers threw: " + ex); }
            yield return WaitFor(() => QMark(QInside) == 0 && QMark(QOutside) == 0, 15f);
            Check(unreg && waitOk && QuestBridge.State.Refusals == 0, "Q07 both Tanners unregistered (they offer nothing now); the quest mod refused no call of the bridge",
                $"UnregisterGivers answered {unreg}; {QMarks()}; bridge calls {QuestBridge.State.Calls}, refused {QuestBridge.State.Refusals}");
            me.SetGodMode(false);
        }
    }
}
