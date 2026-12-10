// Phase H: 0.7.2 on a real client - an admin's no-cost standard, and the hidden outposts raised as a player comes near.
//
// The server halves are tools/scatter-smoke.ps1's. This is what only a game can show: the no-cost key written by the admin's own game, the notice, a camp
// going up through the mod's own pass while a player walks in range, the ground a player would stand on agreeing with the ground the server worked out,
// nothing falling over, and PICTURES (before, after, from above, at a gate, inside, on the slope) for the owner to judge: shot by a camera of its own.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TerroritySmellatory;
using UnityEngine;

namespace TerrAutoTest
{
    /// <summary>Holds the view where the phase wants it, after the game's own camera has had its say this frame.</summary>
    [DefaultExecutionOrder(32000)]
    internal sealed class HoldCamera : MonoBehaviour
    {
        internal static bool On;
        internal static Vector3 From, At;
        private void LateUpdate()
        {
            if (!On || Camera.main == null) return;
            Camera.main.transform.position = From;
            Camera.main.transform.rotation = Quaternion.LookRotation(At - From);
        }
    }

    public partial class AutoTest
    {
        static IEnumerator HShot(string name, Vector3 from, Vector3 at)
        {
            float ground = ZoneSystem.instance.GetGroundHeight(from);
            HoldCamera.From = new Vector3(from.x, Mathf.Max(from.y, ground + 1.2f), from.z);
            HoldCamera.At = at;
            HoldCamera.On = true;
            yield return Sec(2.5f);
            yield return Shot(name, keepHud: false);
            HoldCamera.On = false;
        }

        /// <summary>The first camp is taken, as a player who found it would: stand in its circle until it is theirs. The bar's picture for the README is taken on the way.</summary>
        static IEnumerator HTake(CampSite site, Vector3 outward)
        {
            Player me = Player.m_localPlayer;
            var mid = new Vector3(site.X, 0f, site.Z);
            float seconds = TSConfig.CaptureSeconds.Value;
            TSConfig.CaptureSeconds.Value = 30f;
            yield return CTravel(mid + outward * 4f);
            yield return CCounted(true);
            CHealthy();
            yield return CStand(mid + outward * 4f, 1f);
            Face(-outward);
            yield return WaitFor(() => { CHealthy(); return CaptureView.Status != null && CaptureView.Status.TerritoryId == site.TerritoryId && CaptureView.Status.Progress >= 0.4f; }, 40f);
            Check(waitOk, "H50 standing in a hidden camp's circle starts to take it", $"progress {(CaptureView.Status != null ? CaptureView.Status.Progress : 0f):0.00}");
            yield return Shot("H5-bar-in-camp");
            yield return WaitFor(() => { CHealthy(); Territory t = TerritoryStore.Get(site.TerritoryId); return t != null && t.IsHeld; }, 60f);
            Territory taken = TerritoryStore.Get(site.TerritoryId);
            Check(waitOk && taken.HolderPlayerId == me.GetPlayerID(), "H51 and it becomes the player's", taken == null ? "no territory" : $"held {taken.IsHeld} by {taken.HolderName}");
            yield return WaitFor(() => CStandardOf(site.TerritoryId) != null, 15f);
            Check(waitOk, "H52 their standard goes up in its middle", CKeys(CStandardOf(site.TerritoryId)));
            yield return Shot("H5-taken");
            TSConfig.CaptureSeconds.Value = seconds;
            yield return CCounted(false);
            yield return CTravel(mid + new Vector3(90f, 0f, 0f));
        }

        static IEnumerator PhaseH()
        {
            Player me = Player.m_localPlayer;
            if (me == null || !CaptureStandards.KitPresent) { Result("SKIP", "H01-H20 hidden outposts", "no player, or the war-camp kit is not installed"); yield break; }
            if (me.GetComponent<HoldCamera>() == null) me.gameObject.AddComponent<HoldCamera>();
            EnvMan.instance.m_debugTimeOfDay = true;
            EnvMan.instance.m_debugTime = 0.42f;
            EnvMan.instance.m_debugEnv = "Clear";
            me.SetGodMode(true);
            me.SetGhostMode(true);
            HookMessages();

            // ---- an admin's standard
            int key = "TS_noCost".GetStableHashCode();
            me.SetNoPlacementCost(false);
            yield return WaitFor(() => !me.m_nview.GetZDO().GetBool(key, false), 3f);
            Check(waitOk, "H01 in god and ghost mode but paying, the no-cost key is off", $"key {me.m_nview.GetZDO().GetBool(key, false)}");
            me.SetNoPlacementCost(true);
            yield return WaitFor(() => me.m_nview.GetZDO().GetBool(key, false), 3f);
            Check(waitOk, "H02 with no cost on, the player's own game says so to the server", $"key {me.m_nview.GetZDO().GetBool(key, false)}");
            yield return Sec(2f);
            int mark = SaidMark();
            var ids = new List<int>();
            for (int i = 0; i < 2; i++)
            {
                Vector3 at = OnGround(me.transform.position + new Vector3(6f + i * 45f, 0f, 6f));
                int before = TerritoryStore.Territories.Count;
                CBuild("OP_Standard", at, Quaternion.identity);
                yield return WaitFor(() => TerritoryStore.Territories.Count > before, 20f);
                Territory t = TerritoryStore.Territories.LastOrDefault();
                Check(waitOk && t.IsCapturable && !t.IsHeld && !t.Founded, $"H0{3 + i} standard {i + 1}, 45 m from the last, marks an unclaimed outpost", waitOk ? $"#{t.Id} '{t.Name}', held {t.IsHeld}, founded {t.Founded}" : "no outpost after 20 s");
                if (waitOk) ids.Add(t.Id);
                if (i == 0)
                {
                    // the README's picture of it: the admin, the spot, and what the game says
                    yield return WaitFor(() => SaidSince(mark, s => s.IndexOf("unclaimed", StringComparison.Ordinal) >= 0) != null, 6f);
                    Face(at - me.transform.position);
                    yield return Shot("H0-marked-notice");
                }
            }
            yield return Sec(2f);
            string told = ids.Count > 0 ? TSLocalization.L("ts_capture_marked", TerritoryStore.Get(ids[0]).DisplayName) : "?";
            Check(SaidSince(mark, s => s == told) != null, "H05 and the admin is told so", $"expected '{told}'; saw: {SaidLast(mark, 4)}");
            foreach (int id in ids) Run($"terr_delete {id}");
            me.SetNoPlacementCost(false);

            // ---- the hidden outposts
            ScatteredCamps._nextPass = float.MaxValue;   // nothing is raised until the "before" picture is taken
            int hiddenBefore = ScatteredCamps.HiddenCount;
            Run("terr_scatterhidden 8");
            yield return WaitFor(() => ScatteredCamps.HiddenCount > hiddenBefore && ScatteredCamps._job == null, 120f);
            Check(waitOk, "H06 terr_scatterhidden hides eight", $"{ScatteredCamps.HiddenCount} hidden; last answer '{TerritoryClient.LastResult}'");
            Check(TerritoryIndex.All.All(t => ScatteredCamps.Sites.All(s => !t.Ground.Contains(new Vector3(s.X, 0f, s.Z)))), "H07 no territory the player's game knows of covers any of them", $"{TerritoryIndex.All.Count} territories");

            // One in each of three kinds of land.
            var picks = ScatteredCamps.Sites.Where(s => !s.Raised).GroupBy(s => WorldGenerator.instance.GetBiome(s.X, s.Z)).OrderBy(g => g.Key == Heightmap.Biome.Plains ? 0 : 1).Select(g => g.First()).Take(3).ToList();   // the Plains first: open ground for the capture's picture
            int n = 0;
            foreach (CampSite site in picks)
            {
                n++;
                string land = WorldGenerator.instance.GetBiome(site.X, site.Z).ToString();
                var mid = new Vector3(site.X, 0f, site.Z);
                yield return CTravel(mid + new Vector3(90f, 0f, 0f));   // near enough to raise it, and not on top of it
                yield return Sec(4f);
                mid = OnGround(mid);
                Vector3 high = mid + new Vector3(48f, 34f, 48f);
                yield return HShot($"H{n}-{land}-0-before", high, mid);

                ScatteredCamps._nextPass = 0f;
                yield return WaitFor(() => site.Raised, 30f);
                ScatteredCamps._nextPass = float.MaxValue;
                Check(waitOk, $"H1{n} {land}: the camp goes up by itself with a player 90 m away", $"#{site.Id} at {site.X:0} {site.Z:0}, raised {site.Raised}");
                if (!waitOk) continue;
                yield return Sec(8f);
                var standing = ScatteredCamps.Near(new Vector3(site.X, 0f, site.Z), 40f).Where(z => z.GetInt(ScatteredCamps.CampKey, 0) == site.Id).ToList();
                var probe = new GroundProbe();
                float worst = 0f;
                for (float a = 0f; a < 6.2f; a += 0.4f)
                    foreach (float r in new[] { 0f, 12f, 24f, 34f, 44f, 54f })
                    {
                        var p = new Vector3(site.X + Mathf.Cos(a) * r, 0f, site.Z + Mathf.Sin(a) * r);
                        worst = Mathf.Max(worst, Mathf.Abs(ZoneSystem.instance.GetGroundHeight(p) - probe.HeightAt(p.x, p.z)));
                    }
                Check(worst < 0.25f, $"H2{n} {land}: the ground a player stands on is the ground the server levelled", $"worst difference {worst:0.00} m over 96 spots");
                yield return Sec(35f);   // a piece without support breaks in its first minute (WearNTear leaves it 30 s)
                int after = ScatteredCamps.Near(new Vector3(site.X, 0f, site.Z), 40f).Count(z => z.GetInt(ScatteredCamps.CampKey, 0) == site.Id);
                Check(standing.Count == CampLayout.Pieces.Length && after == standing.Count, $"H3{n} {land}: all of it stands, and still does after 45 s", $"{standing.Count} then {after} of {CampLayout.Pieces.Length}");

                mid = OnGround(new Vector3(site.X, 0f, site.Z));
                yield return HShot($"H{n}-{land}-1-above", high, mid);
                yield return HShot($"H{n}-{land}-2-top", mid + new Vector3(0.1f, 78f, 0f), mid);
                CampPiece gate = CampLayout.Turned(CampLayout.Pieces.First(p => p.Prefab == CampLayout.Gate), site.Yaw);
                Vector3 g = OnGround(mid + new Vector3(gate.X, 0f, gate.Z)), outward = new Vector3(gate.X, 0f, gate.Z).normalized;
                yield return HShot($"H{n}-{land}-3-gate", OnGround(g + outward * 16f) + Vector3.up * 2f, g + Vector3.up * 1.5f);
                yield return HShot($"H{n}-{land}-4-inside", OnGround(mid + outward * 9f) + Vector3.up * 2.2f, mid - outward * 8f + Vector3.up);
                if (n == 1) yield return HTake(site, outward);
                yield return HShot($"H{n}-{land}-5-slope", OnGround(mid + Vector3.Cross(outward, Vector3.up) * 62f) + Vector3.up * 5f, mid + Vector3.up);
            }
            Run("terr_scattered");
            yield return Sec(1f);
            Check(TerritoryClient.LastResult.StartsWith("Hidden outposts: ") && TerritoryClient.LastResult.IndexOf('\n') < 0, "H40 terr_scattered answers; the screen gets only the first line", TerritoryClient.LastResult);
            ScatteredCamps._nextPass = 0f;
            EnvMan.instance.m_debugTimeOfDay = false;
            EnvMan.instance.m_debugEnv = "";
        }
    }
}
