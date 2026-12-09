using System.Linq;

namespace TerroritySmellatory.Tests
{
    // 0.7.1: no friendly fire between group and guild mates (Rules/FriendlyFireMath.cs), and duel ground (TerritoryFlags.Duel), where they may
    // fight. The game glue (Rules/FriendlyFire.cs, the Groups and Guilds bridges) needs the game and is NOT run here.
    internal static partial class Program
    {
        static partial void FriendlyFireGroups()
        {
            Run("friendly fire: a mate's harmful hit is refused, anyone else's is the game's", FriendlyFireDecide);
            Run("friendly fire: what counts as harm - damage, push, stagger, a harmful status; a heal does none", FriendlyFireHarm);
            Run("friendly fire: duel ground lets mates fight only while both stand on the same one", FriendlyFireDuelGround);
            Run("duel: the flag is known, forces PvP on, is no outpost's, and has its label and line", DuelFlag);
            Run("duel: the file writes and reads the Duel flag, as version 9", DuelFile);
            Run("banner: the PvP line under the name (0.7.1) - red On, green Off, none where PvP is the player's", BannerPvPLineUnderName);
        }

        private static void FriendlyFireDecide()
        {
            int cases = 0;
            foreach (bool mate in new[] { false, true })
            foreach (bool duel in new[] { false, true })
            foreach (bool allowed in new[] { false, true })
            foreach (bool harmful in new[] { false, true })
            {
                cases++;
                FriendlyFireVerdict v = FriendlyFireMath.Decide(mate, duel, allowed, harmful);
                FriendlyFireVerdict want = !mate ? FriendlyFireVerdict.Pass
                    : duel ? FriendlyFireVerdict.Duel
                    : allowed ? FriendlyFireVerdict.Pass
                    : harmful ? FriendlyFireVerdict.Block : FriendlyFireVerdict.Pass;
                Check(v == want, $"mate={mate} duel={duel} allowed={allowed} harmful={harmful} -> {want} (got {v})");
            }
            Check(cases == 16, "all 16 combinations tried");

            // The owner's line, in words.
            Check(FriendlyFireMath.Decide(true, false, false, true) == FriendlyFireVerdict.Block, "default setting: a mate's bomb in open country is refused");
            Check(FriendlyFireMath.Decide(false, false, false, true) == FriendlyFireVerdict.Pass, "an outsider's hit is never this rule's to refuse");
            Check(FriendlyFireMath.Decide(true, false, false, false) == FriendlyFireVerdict.Pass, "a mate's heal still lands");
            Check(FriendlyFireMath.Decide(true, false, true, true) == FriendlyFireVerdict.Pass, "with FriendlyFireBetweenMates on, the rule steps aside");
        }

        private static void FriendlyFireHarm()
        {
            Check(!FriendlyFireMath.IsHarmful(0f, 0f, 1f, false), "nothing at all: no harm (a heal, a shield, eitr)");
            Check(FriendlyFireMath.IsHarmful(0.01f, 0f, 1f, false), "any damage is harm");
            Check(FriendlyFireMath.IsHarmful(0f, 5f, 1f, false), "a push is harm");
            Check(FriendlyFireMath.IsHarmful(0f, 0f, 100f, false), "a stagger on its own (multiplier 100) is harm");
            Check(!FriendlyFireMath.IsHarmful(0f, 0f, 99.9f, false), "a multiplier under 100 staggers nobody by itself");
            Check(FriendlyFireMath.IsHarmful(0f, 0f, 1f, true), "a harmful status (burning, poison, a harpoon) is harm");
            Check(FriendlyFireMath.FriendlyMark == -23749, "the mark is Groups' and Guilds' own IsFriendlyAoe (-23749)");
        }

        private static void FriendlyFireDuelGround()
        {
            Check(FriendlyFireMath.SameDuelGround(4, 4), "both on duel ground 4");
            Check(!FriendlyFireMath.SameDuelGround(4, 0), "the attacker outside cannot hit in");
            Check(!FriendlyFireMath.SameDuelGround(0, 4), "the victim outside cannot be hit from inside");
            Check(!FriendlyFireMath.SameDuelGround(4, 5), "two different duel grounds are not one");
            Check(!FriendlyFireMath.SameDuelGround(0, 0), "open country is no duel ground");
        }

        private static void DuelFlag()
        {
            Check((Territory.KnownFlags & TerritoryFlags.Duel) != 0, "Duel is a flag this build knows");
            Check((int)TerritoryFlags.Duel == 1 << 17, "bit 17, after Capturable's 16");
            Check((Territory.DefaultFlags & TerritoryFlags.Duel) == 0 && (Territory.DraftFlags & TerritoryFlags.Duel) == 0, "off unless an admin switches it on");
            Check(Territory.CleanFlags(TerritoryFlags.Duel) == TerritoryFlags.Duel, "it stands alone: no rule it needs");
            Check((Territory.CleanFlags(TerritoryFlags.Duel | TerritoryFlags.Capturable) & TerritoryFlags.Duel) == 0, "an outpost can never be duel ground");
            Check(Inheritance.RuleLabel(TerritoryFlags.Duel) == "Duel ground", "its label");

            var arena = new Territory { Id = 3, Name = "Ring", Kind = TerritoryShapeKind.Circle, HalfX = 10f, HalfZ = 10f, PvP = PvPRule.ForcedOff, Flags = TerritoryFlags.Duel };
            arena.Sanitize(600f);
            Check(arena.IsDuel && arena.PvP == PvPRule.ForcedOn, "the server holds duel ground to PvP forced on, whatever the record said");
            Check(WorldSettings.EffectivePvP(arena, PvPRule.ForcedOff) == PvPRule.ForcedOn, "...and in a safe world it is still a war zone");

            var follower = new Territory { Id = 4, Name = "Pit", Kind = TerritoryShapeKind.Circle, HalfX = 5f, HalfZ = 5f, PvP = PvPRule.Unchanged, Flags = TerritoryFlags.Duel };
            Check(WorldSettings.EffectivePvP(follower, PvPRule.Unchanged) == PvPRule.ForcedOn, "duel ground that has not been sanitized is a war zone too");

            string[] lines = arena.FeatureLines(10f).ToArray();
            Check(lines.Contains("Duel ground: group and guild mates can hurt each other here"), "the Here card names it");
        }

        private static void BannerPvPLineUnderName()
        {
            TextSay say = (key, words) => key;
            Check(BannerNotch.BannerLine(PvPRule.ForcedOn, say) == "<color=#E23B3B>ts_banner_pvp_on</color>", $"forced on: red, the On word [{BannerNotch.BannerLine(PvPRule.ForcedOn, say)}]");
            Check(BannerNotch.BannerLine(PvPRule.ForcedOff, say) == "<color=#3FCF5A>ts_banner_pvp_off</color>", $"forced off: green, the Off word [{BannerNotch.BannerLine(PvPRule.ForcedOff, say)}]");
            Check(BannerNotch.BannerLine(PvPRule.Unchanged, say) == null, "players choose: no line (the owner: only where PvP is forced)");
            Check(BannerNotch.BannerLine((PvPRule)99, say) == null, "a rule this build does not know: no line");
            Check(BannerNotch.BannerLine(PvPRule.ForcedOn, TSLocalization.RuleEnglish) == "<color=#E23B3B>PvP: On</color>" &&
                  BannerNotch.BannerLine(PvPRule.ForcedOff, TSLocalization.RuleEnglish) == "<color=#3FCF5A>PvP: Off</color>", "in English: PvP: On / PvP: Off");
            var duel = new Territory { Id = 9, Name = "Ring", Kind = TerritoryShapeKind.Circle, HalfX = 10f, HalfZ = 10f, Flags = TerritoryFlags.Duel };
            Check(BannerNotch.BannerLine(WorldSettings.EffectivePvP(duel, PvPRule.ForcedOff), say) == "<color=#E23B3B>ts_banner_pvp_on</color>", "duel ground in a safe world: PvP: On");
        }

        private static void DuelFile()
        {
            var file = new TerritoryJson.FileData { WorldName = "W", WorldUid = 1, NextId = 2 };
            var t = new Territory { Id = 1, Name = "Ring", Kind = TerritoryShapeKind.Circle, HalfX = 10f, HalfZ = 10f, Flags = TerritoryFlags.Duel | TerritoryFlags.ShowOnMap };
            t.Sanitize(600f);
            file.Territories.Add(t);
            string json = TerritoryJson.Write(file);
            Check(json.Contains("\"Duel\""), "the file names the rule");
            Check(json.Contains("\"version\": 9"), "as version 9");
            TerritoryJson.FileData back = TerritoryJson.Read(json);
            Check(back.Territories.Count == 1 && back.Territories[0].IsDuel && back.Territories[0].PvP == PvPRule.ForcedOn, "read back, it is duel ground and a war zone");
        }
    }
}
