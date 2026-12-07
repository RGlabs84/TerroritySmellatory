using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using UnityEngine;

namespace TerroritySmellatory.Tests
{
    // The admin panel's arithmetic (UI/PanelMath.cs): how an edit in progress is carried onto the server's newer record, and, for
    // 0.4.0, what the panel says about where a territory sits and what it follows. All pure, so the harness runs the code the panel
    // runs. What it cannot check is how the panel LOOKS; the widths below are the arithmetic behind "nothing is wider than the panel".
    internal static partial class Program
    {
        static partial void PanelGroups()
        {
            Run("panel: Rebase - what the admin changed is theirs, everything else is the server's", PanelRebaseValues);
            Run("panel: Rebase - flags merge bit by bit, and a rule whose prerequisite went is cleaned", PanelRebaseFlags);
            Run("panel: Rebase - members merge one by one, and the owner is never also a member", PanelRebaseMembers);
            Run("panel: Rebase - the parent and the follow marks follow the same rule (0.4.0)", PanelRebaseMarks);
            Run("panel: Rebase - a town edited while another admin saves and the continent moves on", PanelRebaseFlow);
            Run("panel: Rebase - the parent was removed, or the admin took the territory out of it", PanelRebaseParentGone);
            Run("panel: marks - a draft with the automatic parent reads its marks, and nothing it follows has a value yet", PanelMarks);
            Run("panel: Inside - what choosing a parent does to the draft", PanelPutInsideDraft);
            Run("panel: Inside - what choosing a parent does to a territory already placed", PanelPutInsidePlaced);
            Run("panel: a click on a rule makes it the territory's own, and the rules that need it follow the change", PanelToggleRule);
            Run("panel: resync - a copy follows its parent's current values and keeps what it sets", PanelResync);
            Run("panel: the Inside row, the chain, the sentences", PanelWords);
            Run("panel: the Inside picker lists every territory in tree order and says why one is refused", PanelPicker);
            Run("panel: widths - a row of buttons takes the room it has, and no more", PanelWidths);
            Run("panel: distances and texts that were already there", PanelOldMath);

            // Stage 3: every sentence the panel shows is a row of UI/PanelText.cs (9L), and the window is a menus-v2 window.
            Run("panel 9L: the hammer's reasons (English from Integration/InfinityHammerBridge.cs) are each worded, and nothing else is changed", () => PanelHammerWhy());
            Run("panel 9L: the picker's tags are identifiers worded by TagWord, and a hint with a count has a key for one and a key for several", PanelTags);
            Run("panel 9L: no English literal is left in the panel's source: every sentence it shows is a row", () => PanelNoEnglishLeft());

            // 0.7.0: outposts. The sentences are said through OpSay, which records every (key, number of words) it is asked for: the last test checks them against the table.
            Run("panel: outposts - the Capturable switch is greyed with its reason when it cannot go on, never when it can go off", OpSwitchLock);
            Run("panel: outposts - switching Capturable on makes the copy what the server will make of it", OpMakeOutpost);
            Run("panel: outposts - Rebase keeps the server's capture point and holder, and an outpost stays a war zone", OpRebase);
            Run("panel: outposts - 'follow all' has nothing left once everything an outpost CAN follow does", OpAllFollow);
            Run("panel: outposts - which buttons are open and why, the capture point's line, the two requests", OpButtons);
            Run("panel: outposts - the holder, the lock's time left and the phase in words", OpWords);
            Run("panel: outposts - the All tab's line, the card's feature lines, the tooltip, who holds it", OpLines);
            Run("panel: outposts - the map's names and the minimap's label", OpMap);
            Run("panel: outposts - every sentence the panel math says has a row in the table, and the row takes the words it is given", () => OpSentencesHaveRows());
        }

        /// <summary>A top-level territory with every setting given a value, as the server holds it.</summary>
        private static Territory PanelBase()
        {
            Territory t = Sample();
            t.Revision = 5;
            t.Priority = 2;
            t.Flags = TerritoryFlags.BuildProtect | TerritoryFlags.NoMonsterSpawns | TerritoryFlags.ShowOnMap;
            return t;
        }

        private static void PanelRebaseValues()
        {
            Territory baseline = PanelBase();
            Territory mine = baseline.Clone();
            Territory server = baseline.Clone();

            // Nothing changed here: the result is the server's record, whatever it has moved on to.
            server.Revision = 6;
            server.Priority = 9;
            server.Name = "Renamed by another admin";
            server.CreatedBy = "Someone";
            server.ExtraParts.Add(new TerritoryShape(TerritoryShapeKind.Circle, 5f, 5f, 10f, 10f, 0f));
            Territory same = PanelMath.Rebase(mine, baseline, server);
            SameTerritory(server, same, "nothing changed here");
            Check(!ReferenceEquals(same, server) && !ReferenceEquals(same.Members, server.Members), "the result is a copy: the server's record is not handed out");

            // What was changed here is kept; what the server changed is the server's.
            mine.Name = "Mine";
            mine.Color = new Color32(1, 2, 3, 255);
            mine.PvP = PvPRule.ForcedOn;
            mine.HealthRegen = 3f;
            mine.ArmorBonus = 40f;
            mine.EnterMessage = "Welcome";
            server.StaminaRegen = 4f;
            server.LeaveMessage = "Bye from the server";
            Territory t = PanelMath.Rebase(mine, baseline, server);
            Check(t.Name == "Mine", "the name changed here");
            Check(t.Color.r == 1 && t.Color.g == 2 && t.Color.b == 3, "the colour changed here");
            Check(t.PvP == PvPRule.ForcedOn, "the PvP rule changed here");
            Check(t.HealthRegen == 3f && t.ArmorBonus == 40f, "the Sanctuary numbers changed here");
            Check(t.EnterMessage == "Welcome", "the banner text changed here");
            Check(t.Priority == 9, "the priority the server changed");
            Check(t.StaminaRegen == 4f && t.LeaveMessage == "Bye from the server", "other settings the server changed");
            Check(t.Revision == 6 && t.CreatedBy == "Someone" && t.PartCount == 2, "the history and the ground are the server's");

            // A setting changed on both sides is the admin's.
            mine.Priority = -7;
            Check(PanelMath.Rebase(mine, baseline, server).Priority == -7, "changed on both sides: the admin's");

            // The three records are not touched.
            Check(baseline.Name == "Hrafnborg" && baseline.Priority == 2 && server.Priority == 9 && server.Name == "Renamed by another admin" && mine.Name == "Mine",
                "the inputs are left as they were");
        }

        private static void PanelRebaseFlags()
        {
            const TerritoryFlags Monsters = TerritoryFlags.NoMonsterSpawns, Barrier = TerritoryFlags.RunicBarrier;
            Territory baseline = PanelBase();                       // BuildProtect, NoMonsterSpawns, ShowOnMap
            Territory mine = baseline.Clone();
            Territory server = baseline.Clone();

            mine.Flags |= TerritoryFlags.NoRaids;                   // switched on here
            server.Flags |= TerritoryFlags.NoSkillLoss;             // switched on by the server
            server.Flags &= ~TerritoryFlags.BuildProtect;           // switched off by the server
            Territory t = PanelMath.Rebase(mine, baseline, server);
            Check(t.Flags == (Monsters | TerritoryFlags.ShowOnMap | TerritoryFlags.NoRaids | TerritoryFlags.NoSkillLoss),
                $"bit by bit: the admin's NoRaids, the server's NoSkillLoss and no BuildProtect ({t.Flags})");

            // The same rule switched on here that the server switched off: the admin's.
            mine = baseline.Clone();
            mine.Flags &= ~TerritoryFlags.BuildProtect;
            server = baseline.Clone();
            server.Flags &= ~TerritoryFlags.BuildProtect;
            server.Flags |= TerritoryFlags.AccessProtect;
            Check(PanelMath.Rebase(mine, baseline, server).Flags == (Monsters | TerritoryFlags.ShowOnMap | TerritoryFlags.AccessProtect), "a rule both sides switched off stays off; the server's other change is kept");

            // The admin's barrier needs the server's no-monsters rule, which another admin has switched off meanwhile: cleaned.
            mine = baseline.Clone();
            mine.Flags |= Barrier;
            server = baseline.Clone();
            server.Flags &= ~Monsters;
            Territory cleaned = PanelMath.Rebase(mine, baseline, server);
            Check((cleaned.Flags & Barrier) == 0 && (cleaned.Flags & Monsters) == 0, "a barrier without the rule it stands on is cleaned, not left for the server");

            // The admin switched off the map rule that another admin's name-only setting needs.
            baseline = PanelBase();
            baseline.Flags |= TerritoryFlags.MapNameOnly;
            mine = baseline.Clone();
            mine.Flags &= ~TerritoryFlags.ShowOnMap;
            server = baseline.Clone();
            Check((PanelMath.Rebase(mine, baseline, server).Flags & TerritoryFlags.MapNameOnly) == 0, "and the setting that needs the map rule goes with it");
        }

        private static void PanelRebaseMembers()
        {
            Territory baseline = PanelBase();                        // owner Wubarrk (7654321987654321), members Astrid, Bjorn
            long astrid = baseline.Members[0].Id, bjorn = baseline.Members[1].Id;

            // The admin takes Astrid off and puts Cleo on; a combine meanwhile brings Dag in on the server.
            Territory mine = baseline.Clone();
            mine.Members.RemoveAll(m => m.Id == astrid);
            mine.Members.Add(new TerritoryMember(333L, "Cleo"));
            Territory server = baseline.Clone();
            server.Members.Add(new TerritoryMember(444L, "Dag"));
            Territory t = PanelMath.Rebase(mine, baseline, server);
            Check(t.Members.Select(m => m.Id).SequenceEqual(new[] { bjorn, 444L, 333L }),
                $"the server's list, less who the admin took off, plus who the admin put on ({string.Join(",", t.Members.Select(m => m.Name))})");

            // Nobody added or removed here: the server's list as it is.
            Territory idle = PanelMath.Rebase(baseline.Clone(), baseline, server);
            Check(idle.Members.Count == 3 && idle.Members.Exists(m => m.Id == 444L), "an admin who left the list alone gets the server's, Dag included");

            // A member put on here whom the server has put on as well is listed once.
            mine = baseline.Clone();
            mine.Members.Add(new TerritoryMember(444L, "Dag"));
            Check(PanelMath.Rebase(mine, baseline, server).Members.Count(m => m.Id == 444L) == 1, "listed once when both sides add them");

            // The owner: the admin's choice is kept, else the server's.
            mine = baseline.Clone();
            mine.OwnerId = 555L;
            mine.OwnerName = "Eir";
            server = baseline.Clone();
            server.OwnerId = 666L;
            server.OwnerName = "Fenrir";
            Territory owned = PanelMath.Rebase(mine, baseline, server);
            Check(owned.OwnerId == 555L && owned.OwnerName == "Eir", "the owner picked here");
            Territory theirs = PanelMath.Rebase(baseline.Clone(), baseline, server);
            Check(theirs.OwnerId == 666L && theirs.OwnerName == "Fenrir", "the owner the server picked, when none was picked here");

            // Make owner takes the member off the list; the merge reads that as taking them off, and the owner is not also listed.
            mine = baseline.Clone();
            mine.OwnerId = bjorn;
            mine.OwnerName = "Bjorn";
            mine.Members.RemoveAll(m => m.Id == bjorn);
            Territory made = PanelMath.Rebase(mine, baseline, baseline.Clone());
            Check(made.OwnerId == bjorn && !made.Members.Exists(m => m.Id == bjorn) && made.Members.Count == 1, "Make owner survives the merge");
            Territory listedToo = baseline.Clone();
            listedToo.OwnerId = astrid;                             // the server's owner is also on the server's list: the merge drops the double
            listedToo.OwnerName = "Astrid";
            Check(!PanelMath.Rebase(baseline.Clone(), baseline, listedToo).Members.Exists(m => m.Id == astrid), "the owner is never also a member");
        }

        private static void PanelRebaseMarks()
        {
            const TerritoryFlags Build = TerritoryFlags.BuildProtect, Raids = TerritoryFlags.NoRaids;
            Territory k = Continent();
            Territory town = Sub(2, 1, 100f, 0f, 50f, "Hrafnborg");
            Territory baseline = EffectiveOf(new[] { k, town }, 2);                    // follows everything, holds the continent's values
            Territory mine = baseline.Clone();
            Territory server = baseline.Clone();
            server.Revision = baseline.Revision + 1;

            // Nothing changed here: the parent and every mark are the server's.
            server.ParentId = 7;
            server.FollowFlags = Territory.KnownFlags & ~Raids;
            server.Follow = TerritoryFollow.All & ~TerritoryFollow.Color;
            Territory t = PanelMath.Rebase(mine, baseline, server);
            Check(t.ParentId == 7 && t.FollowFlags == server.FollowFlags && t.Follow == server.Follow, "no choice made here: where it sits and what it follows are the server's");

            // The parent moved here, whatever the server says.
            mine.ParentId = 9;
            t = PanelMath.Rebase(mine, baseline, server);
            Check(t.ParentId == 9, "a parent chosen here");
            Check(t.FollowFlags == server.FollowFlags && t.Follow == server.Follow, "(the marks are judged on their own)");

            // Per rule bit: the admin makes building its own, the server makes raids its own.
            mine = baseline.Clone();
            Inheritance.Own(mine, Build);
            mine.Flags &= ~Build;
            server = baseline.Clone();
            Inheritance.Own(server, Raids);
            server.Flags |= Raids;
            t = PanelMath.Rebase(mine, baseline, server);
            Check(t.FollowFlags == (Territory.KnownFlags & ~Build & ~Raids), $"each side's own rule stays own ({t.FollowFlags})");
            Check((t.Flags & Build) == 0 && (t.Flags & Raids) != 0, "with each side's value");

            // The admin follows again where the server had made the rule its own.
            baseline = EffectiveOf(new[] { k, town }, 2);
            baseline.FollowFlags &= ~Build;                                      // baseline: building is its own...
            baseline.Flags &= ~Build;
            mine = baseline.Clone();
            Inheritance.Pull(mine, k, Build);                                      // ...the admin pulls it back to the parent's
            server = baseline.Clone();
            server.Flags |= Raids;                                                  // and the server changes something else
            t = PanelMath.Rebase(mine, baseline, server);
            Check((t.FollowFlags & Build) != 0 && (t.Flags & Build) != 0, "pulled here: it follows, and shows the parent's value");
            Check((t.Flags & Raids) != 0, "(the server's other change is kept)");

            // Per group, the same: PvP is the admin's own, Priority the server's, People the admin follows again.
            baseline = EffectiveOf(new[] { k, town }, 2);
            baseline.Follow &= ~TerritoryFollow.People;
            baseline.OwnerId = 321L;
            baseline.OwnerName = "Own owner";
            mine = baseline.Clone();
            Inheritance.Own(mine, TerritoryFollow.PvP);
            mine.PvP = PvPRule.ForcedOff;
            Inheritance.Pull(mine, k, TerritoryFollow.People);
            server = baseline.Clone();
            Inheritance.Own(server, TerritoryFollow.Priority);
            server.Priority = 8;
            t = PanelMath.Rebase(mine, baseline, server);
            Check(t.Follow == (TerritoryFollow.All & ~TerritoryFollow.PvP & ~TerritoryFollow.Priority), $"group by group: PvP and Priority are own, People follows again ({t.Follow})");
            Check(t.PvP == PvPRule.ForcedOff && t.Priority == 8, "with each side's value");
            Check(t.OwnerId == 111L && t.Members.Count == 1 && t.Members[0].Id == 222L, "and the parent's people, as pulled here (an owner changed here is the admin's)");

            // A mark the admin did not touch is the server's even when the admin changed a value elsewhere.
            mine = baseline.Clone();
            mine.Name = "Renamed here";
            server = baseline.Clone();
            server.Follow |= TerritoryFollow.People;
            t = PanelMath.Rebase(mine, baseline, server);
            Check((t.Follow & TerritoryFollow.People) != 0 && t.Name == "Renamed here", "an untouched mark is the server's");
        }

        private static void PanelRebaseFlow()
        {
            // The real model end to end: the continent, a town that follows it, the admin's copy of the town, another admin's save, the
            // continent's own change, the panel's merge, then the refresh against the continent - and what the server would store.
            Territory k = Continent();
            Territory town = Sub(2, 1, 100f, 0f, 50f, "Hrafnborg");
            town.Revision = 4;
            var stored = new List<Territory> { k, town };

            Territory baseline = EffectiveOf(stored, 2);
            Territory mine = baseline.Clone();
            Inheritance.Own(mine, TerritoryFollow.PvP);                              // the panel: a click on a followed row is Own, then the change
            mine.PvP = PvPRule.ForcedOff;
            mine.Name = "Hrafnborg II";

            Territory other = baseline.Clone();                                       // another admin saves the same town
            Inheritance.Own(other, TerritoryFollow.Priority);
            other.Priority = 9;
            Check(TerritoryEdits.Update(stored, town, other, 600f, out Territory updated) == null, "(setup) the other admin's save is accepted");
            stored[1] = updated;
            k.Color = new Color32(1, 2, 3, 255);                                      // and the continent changes colour
            k.EnterMessage = "Hail";
            List<Territory> now = Inheritance.Resolve(stored);

            Territory merged = PanelMath.Rebase(mine, baseline, now[1]);
            Inheritance.Refresh(merged, now[0]);                                      // the panel does this after every change to the list
            Check(merged.Name == "Hrafnborg II" && merged.PvP == PvPRule.ForcedOff && !merged.Follows(TerritoryFollow.PvP), "the admin's name and own PvP survive");
            Check(!merged.Follows(TerritoryFollow.Priority) && merged.Priority == 9, "the other admin's own priority is kept");
            Check(merged.Follows(TerritoryFollow.Color) && merged.Color.r == 1 && merged.EnterMessage == "Hail", "what it follows is the continent's NEW values");
            Check(merged.Revision == updated.Revision, "and the revision is the server's");

            // What Save would send, and what the server then holds.
            string refused = TerritoryEdits.Update(stored, updated, merged, 600f, out Territory saved);
            Check(refused == null && saved.Name == "Hrafnborg II" && saved.PvP == PvPRule.ForcedOff && saved.Priority == 9, $"saved without losing either admin's change ({refused})");
            Check((saved.Follow & (TerritoryFollow.PvP | TerritoryFollow.Priority)) == TerritoryFollow.None && (saved.Follow & TerritoryFollow.Color) != 0, "the stored marks");
            Check(saved.Color.r == Territory.DefaultColor.r && saved.EnterMessage == "", "and nothing it follows is stored");
        }

        private static void PanelRebaseParentGone()
        {
            Territory k = Continent();
            Territory region = Sub(2, 1, 0f, 0f, 500f, "Region");
            Territory town = Sub(3, 2, 0f, 0f, 100f, "Town");
            var stored = new List<Territory> { k, region, town };
            List<Territory> before = Inheritance.Resolve(stored);
            Territory baseline = before[2];

            // The region is deleted while the admin has the town open: the town keeps what it did and moves up (ReleaseChildren).
            Territory mine = baseline.Clone();
            mine.Name = "Town (renamed here)";
            Territory freed = Inheritance.ReleaseChildren(stored, before, 2, 1)[0];
            Check(freed.ParentId == 1, "(setup) the town now sits in the continent");
            Territory server = Inheritance.Resolve(new[] { k, freed })[1];
            Territory t = PanelMath.Rebase(mine, baseline, server);
            Check(t.ParentId == 1 && t.Name == "Town (renamed here)", "the server's new parent, the admin's name");
            Check(t.FollowFlags == TerritoryFlags.None && t.Follow == TerritoryFollow.None, "and the server's marks: it follows nothing now, whatever the admin's copy said");

            // The admin takes the town out of any parent: it is top level, and follows nothing, though the server still has the marks.
            mine = baseline.Clone();
            mine.ParentId = 0;
            mine.FollowFlags = TerritoryFlags.None;
            mine.Follow = TerritoryFollow.None;
            server = baseline.Clone();
            server.Revision++;
            t = PanelMath.Rebase(mine, baseline, server);
            Check(t.ParentId == 0 && t.FollowFlags == TerritoryFlags.None && t.Follow == TerritoryFollow.None, "taken out: top level, no marks");

            // A top-level territory put inside another here: it follows nothing until asked.
            baseline = PanelBase();
            mine = baseline.Clone();
            mine.ParentId = 3;
            server = baseline.Clone();
            server.Revision++;
            t = PanelMath.Rebase(mine, baseline, server);
            Check(t.ParentId == 3 && t.FollowFlags == TerritoryFlags.None && t.Follow == TerritoryFollow.None, "put inside: the settings stay, nothing is followed");

            // A server whose record has no parent and marks it should not have: the result follows nothing.
            server = baseline.Clone();
            server.FollowFlags = TerritoryFlags.BuildProtect;
            Check(PanelMath.Rebase(baseline.Clone(), baseline, server).FollowFlags == TerritoryFlags.None, "marks without a parent are dropped, as the model drops them");
        }

        private static void PanelMarks()
        {
            // The draft: the automatic parent and every mark.
            var draft = new Territory { ParentId = Territory.AutoParent, FollowFlags = Territory.KnownFlags, Follow = TerritoryFollow.All };
            Check(!draft.Follows(TerritoryFlags.BuildProtect) && !draft.Follows(TerritoryFollow.PvP), "(why the panel has its own reading) Territory.Follows knows no automatic parent");
            Check(PanelMath.HasMarks(draft) && PanelMath.FollowsRule(draft, TerritoryFlags.BuildProtect) && PanelMath.FollowsGroup(draft, TerritoryFollow.People), "the draft's marks are read");
            Check(PanelMath.UnknownRule(draft, TerritoryFlags.NoRaids) && PanelMath.UnknownGroup(draft, TerritoryFollow.Color), "and nothing it follows has a value yet");
            Check(PanelMath.AllFollow(draft), "it follows everything");

            draft.FollowFlags &= ~TerritoryFlags.NoRaids;
            draft.Follow &= ~TerritoryFollow.Color;
            Check(!PanelMath.FollowsRule(draft, TerritoryFlags.NoRaids) && !PanelMath.UnknownRule(draft, TerritoryFlags.NoRaids), "a rule it sets itself has a value");
            Check(!PanelMath.UnknownGroup(draft, TerritoryFollow.Color) && PanelMath.UnknownGroup(draft, TerritoryFollow.PvP), "so does a group; the others do not");
            Check(!PanelMath.AllFollow(draft), "no longer everything follows");

            // An explicit parent: marks, and the value is known (Refresh has put it in).
            var sub = new Territory { ParentId = 4, FollowFlags = TerritoryFlags.NoRaids, Follow = TerritoryFollow.PvP };
            Check(PanelMath.FollowsRule(sub, TerritoryFlags.NoRaids) && PanelMath.FollowsGroup(sub, TerritoryFollow.PvP) && !PanelMath.UnknownRule(sub, TerritoryFlags.NoRaids) && !PanelMath.UnknownGroup(sub, TerritoryFollow.PvP),
                "inside a named territory a followed setting shows its value");

            // No parent: no marks, whatever a stray record holds.
            var top = new Territory { ParentId = 0, FollowFlags = TerritoryFlags.NoRaids, Follow = TerritoryFollow.PvP };
            Check(!PanelMath.HasMarks(top) && !PanelMath.FollowsRule(top, TerritoryFlags.NoRaids) && !PanelMath.FollowsGroup(top, TerritoryFollow.PvP) && !PanelMath.AllFollow(top), "a top-level territory has no marks column");
            Check(!PanelMath.HasMarks(null) && !PanelMath.AllFollow(null), "and nothing is nothing");
            Check(PanelMath.AllFollow(new Territory { ParentId = 1, FollowFlags = Territory.KnownFlags, Follow = TerritoryFollow.All }), "all marks set, with a parent: follow all has nothing left to do");

            // The panel's own moves on a draft with the automatic parent: the values come from a fresh draft, so what follows is clean.
            Territory fresh = new Territory { Flags = Territory.DraftFlags };
            var changed = new Territory { Flags = Territory.DraftFlags & ~TerritoryFlags.BuildProtect, ParentId = Territory.AutoParent, FollowFlags = Territory.KnownFlags & ~TerritoryFlags.BuildProtect, Follow = TerritoryFollow.All };
            changed.PvP = PvPRule.ForcedOn;
            changed.Follow &= ~TerritoryFollow.PvP;
            Inheritance.PullAll(changed, fresh);
            Check(changed.FollowFlags == Territory.KnownFlags && changed.Follow == TerritoryFollow.All && changed.Flags == fresh.Flags && changed.PvP == fresh.PvP && changed.ParentId == Territory.AutoParent,
                "follow all on an automatic draft: every mark, the fresh values, the parent still automatic");
        }

        /// <summary>What the panel's FreshDraft() is: a new territory marked inside whatever it lands in, following everything.</summary>
        private static Territory PanelFresh() => new Territory
        {
            Name = "",
            Flags = Territory.DraftFlags,
            ParentId = Territory.AutoParent,
            FollowFlags = Territory.KnownFlags,
            Follow = TerritoryFollow.All
        };

        /// <summary>The territory list as TerritoryIndex.Find sees it: the effective records.</summary>
        private static Func<int, Territory> PanelFind(IEnumerable<Territory> stored)
        {
            List<Territory> effective = Inheritance.Resolve(stored.ToList());
            return id => effective.FirstOrDefault(t => t.Id == id);
        }

        private static void PanelPutInsideDraft()
        {
            Territory k = Continent();
            Territory other = Circle(9, 5000f, 0f, 500f, TerritoryFlags.NoRaids | TerritoryFlags.ShowOnMap, priority: 1);
            other.PvP = PvPRule.ForcedOff;
            Func<int, Territory> find = PanelFind(new[] { k, other });
            Territory effK = find(1), effOther = find(9);

            // A fresh draft (automatic) is given a parent: it already follows everything, and now shows the parent's values.
            Territory draft = PanelFresh();
            PanelMath.PutInside(draft, 1, true, PanelFresh(), find);
            Check(draft.ParentId == 1 && draft.FollowFlags == Territory.KnownFlags && draft.Follow == TerritoryFollow.All, "an untouched draft inside a territory follows all of it");
            Check(draft.Flags == effK.Flags && draft.PvP == effK.PvP && draft.Priority == effK.Priority && draft.OwnerId == 111L && draft.Members.Count == 1 &&
                  draft.EnterMessage == effK.EnterMessage && draft.Color.r == effK.Color.r && draft.HealthRegen == effK.HealthRegen, "and shows the parent's values, not the draft's");

            // Another parent: the marks stay, the values change over.
            PanelMath.PutInside(draft, 9, true, PanelFresh(), find);
            Check(draft.ParentId == 9 && draft.FollowFlags == Territory.KnownFlags && draft.Flags == effOther.Flags && draft.PvP == PvPRule.ForcedOff && draft.Priority == 1, "moved to another parent: still following, now its values");

            // Back to automatic: the parent is unknown again, so what follows reads as a fresh draft's.
            PanelMath.PutInside(draft, Territory.AutoParent, true, PanelFresh(), find);
            Check(draft.ParentId == Territory.AutoParent && draft.FollowFlags == Territory.KnownFlags && draft.Flags == Territory.DraftFlags && draft.PvP == PvPRule.Unchanged && draft.Priority == 0 &&
                  draft.OwnerId == 0L && draft.Members.Count == 0, "automatic again: marks kept, values a fresh draft's");

            // What the admin set on it is its own through all of that.
            draft = PanelFresh();
            PanelMath.ToggleRule(draft, TerritoryFlags.BuildProtect, PanelFresh(), find);
            Inheritance.Own(draft, TerritoryFollow.PvP);
            draft.PvP = PvPRule.ForcedOn;
            PanelMath.PutInside(draft, 1, true, PanelFresh(), find);
            Check((draft.Flags & TerritoryFlags.BuildProtect) == 0 && !draft.Follows(TerritoryFlags.BuildProtect) && draft.PvP == PvPRule.ForcedOn && !draft.Follows(TerritoryFollow.PvP),
                "building off and PvP forced on, set before a parent was picked, stay its own");
            Check((draft.Flags & TerritoryFlags.AccessProtect) != 0 && draft.Follows(TerritoryFlags.AccessProtect) && draft.Follows(TerritoryFollow.Priority) && draft.Priority == 5, "the rest follows");

            // Same parent again: nothing happens (not even a resync that could undo anything).
            Territory before = draft.Clone();
            PanelMath.PutInside(draft, 1, true, PanelFresh(), find);
            SameTerritory(before, draft, "choosing where it already is");

            // Nothing: marks gone, the values stay as they were shown.
            draft = PanelFresh();
            PanelMath.PutInside(draft, 1, true, PanelFresh(), find);
            Territory shown = draft.Clone();
            PanelMath.PutInside(draft, 0, true, PanelFresh(), find);
            Check(draft.ParentId == 0 && draft.FollowFlags == TerritoryFlags.None && draft.Follow == TerritoryFollow.None, "Nothing (top level): no marks");
            Check(draft.Flags == shown.Flags && draft.PvP == shown.PvP && draft.OwnerId == shown.OwnerId && draft.Priority == shown.Priority, "and the values it showed are its own now");

            // A TOP-LEVEL draft (the admin chose Nothing, changed things) put inside: what is still as a fresh draft has it follows; what was changed is theirs.
            draft = new Territory { Flags = Territory.DraftFlags & ~TerritoryFlags.BuildProtect, PvP = PvPRule.ForcedOff, OwnerId = 5L, OwnerName = "Me", Priority = 0 };
            PanelMath.PutInside(draft, 1, true, PanelFresh(), find);
            Check(draft.FollowFlags == (Territory.KnownFlags & ~TerritoryFlags.BuildProtect), $"a changed rule is its own, the others follow ({draft.FollowFlags})");
            Check(draft.Follow == (TerritoryFollow.All & ~(TerritoryFollow.PvP | TerritoryFollow.People)), $"changed groups are its own, the others follow ({draft.Follow})");
            Check(draft.PvP == PvPRule.ForcedOff && draft.OwnerId == 5L && (draft.Flags & TerritoryFlags.BuildProtect) == 0 && draft.Priority == 5, "its own values stay; the followed ones are the parent's");

            // The parent record is missing from the list (deleted a moment ago): the pick is made, nothing is refreshed, nothing throws.
            draft = PanelFresh();
            PanelMath.PutInside(draft, 77, true, PanelFresh(), find);
            Check(draft.ParentId == 77 && draft.Flags == Territory.DraftFlags, "a parent that is not in the list: the draft is as it was");
        }

        private static void PanelPutInsidePlaced()
        {
            Territory k = Continent();
            Territory other = Circle(9, 5000f, 0f, 500f, TerritoryFlags.NoRaids | TerritoryFlags.ShowOnMap, priority: 1);
            Func<int, Territory> find = PanelFind(new[] { k, other });

            // A top-level territory put inside one: it means exactly what it did, and follows nothing until asked.
            Territory t = PanelBase();
            t.Id = 20;
            Territory was = t.Clone();
            PanelMath.PutInside(t, 1, false, PanelFresh(), find);
            Check(t.ParentId == 1 && t.FollowFlags == TerritoryFlags.None && t.Follow == TerritoryFollow.None, "put inside: no marks");
            SameSettings(was, t, "put inside");
            Check(PanelMath.HasMarks(t) && !PanelMath.AllFollow(t), "the marks column appears, every row 'own'");

            // "Follow all of Svartland": every setting is the parent's, name and ground are not.
            Inheritance.PullAll(t, find(1));
            Territory effK = find(1);
            Check(PanelMath.AllFollow(t) && t.Flags == effK.Flags && t.PvP == effK.PvP && t.OwnerId == effK.OwnerId && t.Name == was.Name && t.X == was.X, "follow all: the parent's settings, its own name and ground");

            // A sub-territory moved to another parent means exactly what it meant, and follows nothing until asked - as one put inside from the top level.
            Territory town = Sub(2, 1, 100f, 0f, 50f, "Hrafnborg");
            Territory view = Inheritance.Resolve(new[] { k, town })[1];
            Inheritance.Own(view, TerritoryFollow.Priority);
            view.Priority = 99;
            Territory shownBefore = view.Clone();
            PanelMath.PutInside(view, 9, false, PanelFresh(), find);
            Territory effOther = find(9);
            Check(view.ParentId == 9 && view.FollowFlags == TerritoryFlags.None && view.Follow == TerritoryFollow.None, "moved: no marks");
            SameSettings(shownBefore, view, "moved");
            Check(view.Priority == 99 && view.Flags != effOther.Flags, "(it is not the new parent's rules)");
            Territory followed = view.Clone();
            Inheritance.PullAll(followed, effOther);
            Check(PanelMath.AllFollow(followed) && followed.Flags == effOther.Flags && followed.PvP == effOther.PvP, "'Follow all of ...' then takes the new parent's");

            // Taken out of every parent: the marks go, and the values it showed are its own, so it does not change behaviour.
            Territory shown = view.Clone();
            PanelMath.PutInside(view, 0, false, PanelFresh(), find);
            Check(view.ParentId == 0 && view.FollowFlags == TerritoryFlags.None && view.Follow == TerritoryFollow.None, "taken out: no marks");
            Check(view.Flags == shown.Flags && view.PvP == shown.PvP && view.Priority == 99 && view.OwnerId == shown.OwnerId, "and it means what it meant");
        }

        private static T Also<T>(this T value, Action<T> change)
        {
            change(value);
            return value;
        }

        /// <summary>Everything a panel edits, apart from where it sits and the marks.</summary>
        private static void SameSettings(Territory a, Territory b, string what)
        {
            Check(a.Name == b.Name && a.Flags == b.Flags && a.PvP == b.PvP && a.Priority == b.Priority && a.OwnerId == b.OwnerId && a.Members.Count == b.Members.Count &&
                  a.HealthRegen == b.HealthRegen && a.ArmorBonus == b.ArmorBonus && a.EnterMessage == b.EnterMessage && a.LeaveMessage == b.LeaveMessage && a.Color.r == b.Color.r, what + ": the settings are as they were");
        }

        private static void PanelToggleRule()
        {
            const TerritoryFlags Build = TerritoryFlags.BuildProtect, Monsters = TerritoryFlags.NoMonsterSpawns, Barrier = TerritoryFlags.RunicBarrier, Keeps = TerritoryFlags.BarrierKeepsOutVisitors;
            Territory k = Circle(1, 0f, 0f, 1000f, Build | Monsters | Barrier | Keeps | TerritoryFlags.ShowOnMap);
            k.Name = "Svartland";
            Territory town = Sub(2, 1, 100f, 0f, 50f, "Hrafnborg");
            Func<int, Territory> find = PanelFind(new[] { k, town });
            Territory view = find(2).Clone();

            // Building is the parent's; switching it makes it the town's own, off, and leaves every other rule following.
            PanelMath.ToggleRule(view, Build, null, find);
            Check(!view.Follows(Build) && (view.Flags & Build) == 0, "own, and the opposite of what the parent has");
            Check(view.FollowFlags == (Territory.KnownFlags & ~Build) && (view.Flags & ~Build) == (k.Flags & ~Build), "the other rules still follow, with the parent's values");
            PanelMath.ToggleRule(view, Build, null, find);
            Check(!view.Follows(Build) && (view.Flags & Build) != 0, "switched again: still its own, on");

            // The rule the barrier needs: off takes the barrier and its option along though both follow; on brings them back.
            PanelMath.ToggleRule(view, Monsters, null, find);
            Check(!view.Follows(Monsters) && (view.Flags & (Monsters | Barrier | Keeps)) == 0, "no-monsters off: the barrier and the visitors option read off");
            Check(view.Follows(Barrier) && view.Follows(Keeps), "(they still follow)");
            PanelMath.ToggleRule(view, Monsters, null, find);
            Check((view.Flags & (Monsters | Barrier | Keeps)) == (Monsters | Barrier | Keeps), "no-monsters on again: the barrier is back, as the parent has it - the click re-reads the followed rules");

            // The same rules in a draft whose parent nobody knows: the fresh draft stands in for the parent.
            Territory draft = PanelFresh();
            PanelMath.ToggleRule(draft, Monsters, PanelFresh(), find);
            Check(!PanelMath.FollowsRule(draft, Monsters) && (draft.Flags & (Monsters | Barrier)) == 0 && PanelMath.FollowsRule(draft, Barrier), "draft: no-monsters off takes the barrier it follows");
            PanelMath.ToggleRule(draft, Monsters, PanelFresh(), find);
            Check((draft.Flags & (Monsters | Barrier)) == (Monsters | Barrier), "and on brings it back (the fresh draft has it)");
            Check(draft.ParentId == Territory.AutoParent, "(still automatic)");

            // A territory with no parent: the plain switch, with the rules that need it cleaned, exactly as before.
            Territory top = Circle(5, 0f, 0f, 10f, Monsters | Barrier | Keeps);
            PanelMath.ToggleRule(top, Monsters, null, find);
            Check(top.Flags == TerritoryFlags.None && top.FollowFlags == TerritoryFlags.None, "no parent: no-monsters off clears the barrier and the option; nothing to follow");
            PanelMath.ToggleRule(top, Build, null, find);
            Check(top.Flags == Build, "and a switch is a switch");
        }

        private static void PanelResync()
        {
            Territory k = Continent();
            Territory town = Sub(2, 1, 100f, 0f, 50f, "Hrafnborg");
            var stored = new List<Territory> { k, town };
            Territory view = Inheritance.Resolve(stored)[1];
            Inheritance.Own(view, TerritoryFollow.PvP);
            view.PvP = PvPRule.ForcedOff;

            // The continent moves on; the copy being edited follows it, and keeps its own PvP.
            k.Priority = 11;
            k.EnterMessage = "Hail";
            k.Flags |= TerritoryFlags.NoRaids;
            k.PvP = PvPRule.Unchanged;
            PanelMath.Resync(view, PanelFind(stored), null);
            Check(view.Priority == 11 && view.EnterMessage == "Hail" && (view.Flags & TerritoryFlags.NoRaids) != 0, "what it follows is the parent's new values");
            Check(view.PvP == PvPRule.ForcedOff && !view.Follows(TerritoryFollow.PvP), "what it sets is left alone");
            Territory again = view.Clone();
            PanelMath.Resync(view, PanelFind(stored), null);
            SameTerritory(again, view, "repeating it");

            // The parent has gone from the list: nothing changes, nothing throws.
            Territory orphan = view.Clone();
            orphan.ParentId = 99;
            PanelMath.Resync(orphan, PanelFind(stored), null);
            SameTerritory(view.Clone().Also(x => x.ParentId = 99), orphan, "a parent that is not there");

            // The automatic parent: a fresh draft stands in for it, and only what follows is read from it.
            Territory draft = PanelFresh();
            draft.Flags = Territory.DraftFlags | TerritoryFlags.NoRaids;
            draft.Priority = 4;
            draft.EnterMessage = "stale";
            Inheritance.Own(draft, TerritoryFlags.NoRaids);
            Inheritance.Own(draft, TerritoryFollow.Priority);
            PanelMath.Resync(draft, PanelFind(stored), PanelFresh());
            Check((draft.Flags & TerritoryFlags.NoRaids) != 0 && draft.Priority == 4, "automatic: what it sets stays");
            Check(draft.EnterMessage == "" && (draft.Flags & ~TerritoryFlags.NoRaids) == Territory.DraftFlags, "and what follows is a fresh draft's");

            // A territory with no parent has nothing to follow, and a missing copy is no copy.
            Territory top = PanelBase();
            Territory kept = top.Clone();
            PanelMath.Resync(top, PanelFind(stored), PanelFresh());
            SameTerritory(kept, top, "no parent");
            PanelMath.Resync(null, PanelFind(stored), PanelFresh());
            Check(true, "null is ignored");
        }

        private static void PanelWords()
        {
            Territory k = Continent();
            Territory town = Sub(2, 1, 100f, 0f, 50f, "Hrafnborg");
            var draft = new Territory { ParentId = Territory.AutoParent };

            Check(PanelMath.ParentLine(draft, null, PEn) == "Automatic: inside whatever it is marked in", "an automatic draft says so");
            Check(PanelMath.ParentLine(new Territory(), null, PEn) == "Nothing (top level)", "a top-level territory says so");
            Check(PanelMath.ParentLine(town, k, PEn) == "Svartland (#1)", "inside a territory: its name and number");
            Check(PanelMath.ParentLine(town, null, PEn) == "#1 (no longer exists)", "a parent that has gone says so");
            Territory unnamed = Circle(7, 0f, 0f, 5f, TerritoryFlags.None);
            unnamed.Name = "";
            Check(PanelMath.ParentLine(new Territory { ParentId = 7 }, unnamed, PEn) == "Territory 7 (#7)", "an unnamed parent is shown as the server names it");

            Check(PanelMath.PlacedWhere(draft, null, PEn) == "inside whatever it is marked in", "placed: automatic");
            Check(PanelMath.PlacedWhere(new Territory(), null, PEn) == "at the top level", "placed: top level");
            Check(PanelMath.PlacedWhere(town, k, PEn) == "inside Svartland" && PanelMath.PlacedWhere(town, null, PEn) == "inside #1", "placed: named, or gone");

            Check(PanelMath.PeopleCaption(town, k, true, PEn) == "Following Svartland's people", "people: followed");
            Check(PanelMath.PeopleCaption(draft, null, true, PEn) == "Following the people of the territory it is marked in", "people: followed, automatic");
            Check(PanelMath.PeopleCaption(town, k, false, PEn) == "Its own owner and members", "people: its own");
            Check(PanelMath.ParentName(town, k, PEn) == "Svartland" && PanelMath.ParentName(draft, null, PEn) == "the territory it is marked in" && PanelMath.ParentName(town, null, PEn) == "#1", "the parent's name in a sentence");
            Check(PanelMath.PeopleHint(town, k, true, PEn).StartsWith("The owner and members below are Svartland's") && PanelMath.PeopleHint(town, k, false, PEn).Contains("Following Svartland drops them and takes Svartland's people"), "the Members tab's hint, named");
            Check(PanelMath.PeopleHint(draft, null, true, PEn).Contains("the territory it is marked in") && PanelMath.PeopleHint(draft, null, false, PEn).Contains("the territory it is marked in supplies"), "and for the automatic parent, without a name that cannot take an apostrophe");
            Check(PanelMath.MarksHint(town, k, PEn).StartsWith("A setting marked 'follows' is Svartland's, now and when it changes.") && PanelMath.MarksHint(draft, null, PEn).StartsWith("A setting marked 'follows' takes the value of the territory it is marked in."), "the marks column's line");
            Check(new[] { PanelMath.MarkFollows(PEn), PanelMath.MarkOwn(PEn) }.SequenceEqual(new[] { "follows", "own" }), "the two words of the marks column");

            // The chain: nearest first, as Inheritance.Ancestors gives it.
            Territory c = Circle(1, 0f, 0f, 1000f, TerritoryFlags.None);
            c.Name = "Svartland";
            Territory r = Sub(2, 1, 0f, 0f, 500f, "Midgard");
            Territory t = Sub(3, 2, 0f, 0f, 100f, "Hrafnborg");
            var all = new List<Territory> { c, r, t };
            Check(PanelMath.InsideChain(all, t, PEn) == "Midgard > Svartland", $"a town: its region, then the continent ({PanelMath.InsideChain(all, t, PEn)})");
            Check(PanelMath.InsideChain(all, r, PEn) == "Svartland" && PanelMath.InsideChain(all, c, PEn) == "", "a region: the continent; a continent: nothing");
            Check(PanelMath.InsideChain(all, Sub(9, 77, 0f, 0f, 1f), PEn) == "" && PanelMath.InsideChain(all, null, PEn) == "", "a parent that is not in the list, or no territory: nothing");

            // The order siblings are listed in.
            Territory b = Circle(5, 0f, 0f, 1f, TerritoryFlags.None), a = Circle(6, 0f, 0f, 1f, TerritoryFlags.None), a2 = Circle(4, 0f, 0f, 1f, TerritoryFlags.None);
            b.Name = "bravo";
            a.Name = "Alpha";
            a2.Name = "alpha";
            var sorted = new List<Territory> { b, a, a2 };
            sorted.Sort(PanelMath.ByNameThenId);
            Check(string.Join(",", sorted.Select(x => x.Id)) == "4,6,5", $"by name (any case), then by id ({string.Join(",", sorted.Select(x => x.Id))})");

            Check(PanelMath.DeleteKeepsLabel(1, PEn) == "Delete (its 1 sub-territory keeps its rules)", "delete: one inside");
            Check(PanelMath.DeleteKeepsLabel(12, PEn) == "Delete (its 12 sub-territories keep their rules)", "delete: many inside");
            Check(PanelMath.DeleteKeepsLabel(1, OpSay) == "ts_panel_delete_keeps_one" && PanelMath.DeleteKeepsLabel(12, OpSay) == "ts_panel_delete_keeps_many(12)", "delete: one key for one, another for several");
        }

        private static void PanelPicker()
        {
            Territory k1 = Circle(1, 0f, 0f, 1000f, TerritoryFlags.None);
            k1.Name = "Svartland";
            Territory r = Sub(2, 1, 0f, 0f, 500f, "Midgard");
            Territory t = Sub(3, 2, 0f, 0f, 100f, "Bank");
            Territory t2 = Sub(4, 2, 300f, 0f, 100f, "Armoury");
            Territory k2 = Circle(5, 5000f, 0f, 1000f, TerritoryFlags.None);
            k2.Name = "Alfheim";
            Territory x = Sub(6, 5, 5000f, 0f, 100f, "Elm");
            var all = new List<Territory> { k1, r, t, t2, k2, x };

            // A draft (target 0): every territory can be the parent; the order is the tree, siblings by name.
            List<PanelMath.PickRow> rows = PanelMath.PickerRows(all, 0);
            Check(rows.Count == all.Count, "every territory is listed");
            Check(string.Join(" ", rows.Select(row => new string('>', row.Depth) + row.Territory.Id)) == "5 >6 1 >2 >>4 >>3", $"tree order, siblings by name ({string.Join(" ", rows.Select(row => new string('>', row.Depth) + row.Territory.Id))})");
            Check(rows.All(row => row.Refusal == null && row.Tag == null), "none is refused for a draft");

            // The region (2): itself and its own towns are refused, with the reasons the server gives; the rest are fine - its present parent too.
            rows = PanelMath.PickerRows(all, 2);
            PanelMath.PickRow self = rows.First(row => row.Territory.Id == 2), town = rows.First(row => row.Territory.Id == 3), parent = rows.First(row => row.Territory.Id == 1);
            Check(self.Tag == "itself" && self.Refusal != null && self.Refusal.Contains("inside itself"), $"itself ({self.Refusal})");
            Check(town.Tag == "inside it" && town.Refusal != null && town.Refusal.Contains("own sub-territories"), $"a territory inside it ({town.Refusal})");
            Check(rows.First(row => row.Territory.Id == 4).Tag == "inside it", "(and its other town)");
            Check(parent.Refusal == null && rows.First(row => row.Territory.Id == 5).Refusal == null && rows.First(row => row.Territory.Id == 6).Refusal == null, "where it is now, and the other tree, are fine");
            Check(rows.Count == all.Count, "refused ones are listed too, never left out");

            // A town (3): only itself is refused.
            rows = PanelMath.PickerRows(all, 3);
            Check(rows.Count(row => row.Refusal != null) == 1 && rows.First(row => row.Territory.Id == 3).Tag == "itself", "a leaf is refused only as its own parent");

            // Too deep: eight levels below the top is the most, so nothing may be put inside the ninth territory of a ladder.
            List<Territory> ladder = Ladder(9);
            rows = PanelMath.PickerRows(ladder, 0);
            PanelMath.PickRow bottom = rows.First(row => row.Territory.Id == 9);
            Check(bottom.Tag == "too deep" && bottom.Refusal != null && bottom.Refusal.Contains("at most 8"), $"a new territory below the ninth: too deep ({bottom.Refusal})");
            Check(rows.Where(row => row.Territory.Id != 9).All(row => row.Refusal == null), "and only that one");
            Check(rows.Select(row => row.Depth).SequenceEqual(Enumerable.Range(0, 9)), "a ladder is one step deeper each row");

            // A subtree that would not fit: the top of a three-level tree under the seventh of a ladder.
            var world = new List<Territory>(Ladder(7));
            Territory q = Circle(50, 9000f, 0f, 10f, TerritoryFlags.None);
            world.Add(q);
            world.Add(Sub(51, 50, 9000f, 0f, 9f));
            world.Add(Sub(52, 51, 9000f, 0f, 8f));
            rows = PanelMath.PickerRows(world, 50);
            Check(rows.First(row => row.Territory.Id == 6).Refusal == null && rows.First(row => row.Territory.Id == 7).Tag == "too deep", "what it brings with it counts: fine under the sixth, too deep under the seventh");

            Check(PanelMath.PickerRows(new List<Territory>(), 0).Count == 0, "an empty list is an empty picker");
        }

        private static void PanelWidths()
        {
            // The PvP row: three faces, and what is left of a panel's width after the label column, the gaps and the marks column.
            float[] mins = { 70.6f, 51.2f, 49.8f };

            float[] plenty = PanelMath.FitWidths(600f, 130f, mins);
            Check(plenty.All(w => w == 130f), "with room, every button is the width it is meant to be");

            float[] tight = PanelMath.FitWidths(376f, 130f, mins);
            Check(tight.All(w => w == 125f), $"short of room, alike, as wide as the room allows ({string.Join(",", tight)})");

            float[] cramped = PanelMath.FitWidths(193f, 130f, mins);
            Check(cramped.Zip(mins, (w, m) => w >= m).All(ok => ok) && cramped.Sum() <= 193f && cramped.Sum() > 193f - 3f, $"too little for equal buttons: each its face plus a share of the rest ({string.Join(",", cramped)})");
            Check(cramped[0] > cramped[1] && cramped[1] > cramped[2], "(the longer face is the wider button)");

            float[] hopeless = PanelMath.FitWidths(100f, 130f, mins);
            Check(hopeless.SequenceEqual(mins), "when even the faces do not fit, they get their faces: nothing is made smaller than its text");

            Check(PanelMath.FitWidths(100f, 30f, new float[0]).Length == 0, "no buttons, no widths");

            // The invariant, over a sweep: never wider than the room when the faces fit, never narrower than a face.
            var rng = new System.Random(7);
            for (int round = 0; round < 400; round++)
            {
                int n = 1 + rng.Next(8);
                var m = new float[n];
                for (int i = 0; i < n; i++) m[i] = 10f + rng.Next(90);
                float avail = rng.Next(0, 900), preferred = 20f + rng.Next(120);
                float[] w = PanelMath.FitWidths(avail, preferred, m);
                bool fitsFaces = avail >= m.Sum();
                bool ok = w.Length == n && Enumerable.Range(0, n).All(i => w[i] >= m[i]) && (!fitsFaces || w.Sum() <= avail + 0.001f) && w.All(x => x <= Math.Max(preferred, m.Max()) + avail);
                if (!ok)
                {
                    Check(false, $"widths for n={n} avail={avail} preferred={preferred} mins=[{string.Join(",", m)}] -> [{string.Join(",", w)}]");
                    return;
                }
            }
            Check(true, "400 random rows: never narrower than a face, never wider than the room unless the faces alone are");

            // The Colour row: eight chips, the same rule.
            float[] chips = PanelMath.FitWidths(181f, 24f, Enumerable.Repeat(10f, 8).ToArray());
            Check(chips.All(w => w == 22f), $"chips shrink alike to fit ({string.Join(",", chips)})");
            Check(PanelMath.FitWidths(400f, 34f, Enumerable.Repeat(10f, 8).ToArray()).All(w => w == 34f), "and are full size when there is room");
        }

        private static void PanelOldMath()
        {
            // These were in TerritoryPanel.cs before 0.4.0 and untested; the move to their own file changed nothing.
            Check(PanelMath.Where(-5f, PEn) == "overlaps" && PanelMath.Where(0.5f, PEn) == "touches" && PanelMath.Where(-0.5f, PEn) == "touches" && PanelMath.Where(120.4f, PEn) == "120 m away", "Where: overlaps, touches, N m away");
            var c = new TerritoryShape(TerritoryShapeKind.Circle, 120.4f, -340.6f, 20f, 20f, 0f);
            Check(PanelMath.PartSummary(c, PEn) == c.Describe() + " at (120, -341)", $"PartSummary ({PanelMath.PartSummary(c, PEn)})");

            var a = new TerritoryGround(new TerritoryShape(TerritoryShapeKind.Circle, 0f, 0f, 10f, 10f, 0f), new List<TerritoryShape>());
            var b = new TerritoryGround(new TerritoryShape(TerritoryShapeKind.Circle, 50f, 0f, 10f, 10f, 0f), new List<TerritoryShape>());
            Near(PanelMath.Gap(a, b), 30f, "two circles 50 m apart, 10 m radius each: 30 m between them", 1e-3f);
            var touching = new TerritoryGround(new TerritoryShape(TerritoryShapeKind.Circle, 20f, 0f, 10f, 10f, 0f), new List<TerritoryShape>());
            Near(PanelMath.Gap(a, touching), 0f, "touching", 1e-3f);
            var over = new TerritoryGround(new TerritoryShape(TerritoryShapeKind.Circle, 15f, 0f, 10f, 10f, 0f), new List<TerritoryShape>());
            Check(PanelMath.Gap(a, over) < 0f, "overlapping is negative");
            var box = new TerritoryGround(new TerritoryShape(TerritoryShapeKind.Rectangle, 40f, 0f, 10f, 30f, 0f), new List<TerritoryShape>());
            Near(PanelMath.Gap(a, box), 20f, "a circle and a box", 1e-3f);
        }

        // ─────────────────────────────────────────────────────────────
        // OUTPOSTS (0.7.0)
        // ─────────────────────────────────────────────────────────────

        /// <summary>Every key the outpost tests asked the panel's maths to say, with the numbers of words it was given: the last test checks them against the table.</summary>
        private static readonly Dictionary<string, HashSet<int>> OpSaid = new Dictionary<string, HashSet<int>>();

        /// <summary>The harness's Say: the key and the words it was given, readable, and noted. In the game it is TSLocalization.L.</summary>
        private static string OpSay(string key, params string[] words)
        {
            NoteSaid(key, words.Length);
            return words.Length == 0 ? key : key + "(" + string.Join("|", words) + ")";
        }

        private static void NoteSaid(string key, int words)
        {
            // Only the panel's own rows are checked against the panel's table: what the Core words is the rules' table, which has its own tests.
            if (!key.StartsWith("ts_panel_", StringComparison.Ordinal)) return;
            if (!OpSaid.TryGetValue(key, out HashSet<int> counts)) OpSaid[key] = counts = new HashSet<int>();
            counts.Add(words);
        }

        private static Dictionary<string, string> _panelEnglish;

        /// <summary>The panel's table as the source holds it (UI/PanelText.cs): the English every sentence is moved into, read the way the checker reads it.</summary>
        private static Dictionary<string, string> PanelEnglish([CallerFilePath] string here = "")
        {
            if (_panelEnglish != null) return _panelEnglish;
            string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here) ?? ".", ".."));
            string table = File.ReadAllText(Path.Combine(root, "UI", "PanelText.cs"));
            var rows = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(table, "\\(\\s*\"(ts_panel_[a-z0-9_]+)\"\\s*,\\s*\"((?:[^\"\\\\]|\\\\.)*)\"\\s*\\)"))
                rows[m.Groups[1].Value] = Regex.Unescape(m.Groups[2].Value);
            return _panelEnglish = rows;
        }

        /// <summary>
        /// The harness's ENGLISH Say: the table's own text with the words put in. A sentence that was an English literal before 9L is now a row, and every
        /// test that compared it still compares the same words, through here. It notes what it was asked for, like <see cref="OpSay"/>.
        /// </summary>
        private static string PEn(string key, params string[] words)
        {
            NoteSaid(key, words.Length);
            // What the Core words (a shape, a ground, a feature line) is the rules' table, which the harness has too.
            if (!key.StartsWith("ts_panel_", StringComparison.Ordinal)) return TSLocalization.RuleEnglish(key, words);
            if (!PanelEnglish().TryGetValue(key, out string text)) return "[no row " + key + "]";
            return Regex.Replace(text, "\\$(\\d+)", m =>
            {
                int n = int.Parse(m.Groups[1].Value);
                return n >= 1 && n <= words.Length ? words[n - 1] : m.Value;
            });
        }

        private static long OpNow => new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc).Ticks;

        private static long OpMinutes(double minutes) => (long)(minutes * TimeSpan.TicksPerMinute);

        /// <summary>A held outpost: a circle of 30 m at (100, 100) named "Raven Camp", held by the guild "Ravens", taken ten minutes before <see cref="OpNow"/>.</summary>
        private static Territory OpHeld(int id = 7)
        {
            Territory t = Circle(id, 100f, 100f, 30f, TerritoryFlags.Capturable | TerritoryFlags.ShowOnMap);
            t.Name = "Raven Camp";
            t.PvP = PvPRule.ForcedOn;
            t.SetHolder(CaptureSide.Guild(4, "Ravens"));
            t.CapturedUtcTicks = OpNow - OpMinutes(10);
            t.HolderSeenUtcTicks = OpNow;
            return t;
        }

        private static Territory OpNeutral(int id = 7)
        {
            Territory t = OpHeld(id);
            t.ClearCaptureState();
            return t;
        }

        private static void OpSwitchLock()
        {
            Territory kingdom = Circle(1, 0f, 0f, 500f, TerritoryFlags.BuildProtect);
            kingdom.Name = "Svartland";
            Territory camp = Sub(2, 1, 100f, 0f, 30f, "Camp");
            Territory alone = Circle(3, 5000f, 0f, 100f, TerritoryFlags.None);
            var all = new List<Territory> { kingdom, camp, alone };

            Check(PanelMath.SwitchLockWhy(all, camp, OpSay) == null, "a town inside a kingdom may be an outpost: a parent is allowed");
            Check(PanelMath.SwitchLockWhy(all, alone, OpSay) == null, "a territory with nothing inside it may be one");
            Check(PanelMath.SwitchLockWhy(all, kingdom, OpSay) == "ts_panel_cap_why_children", "the kingdom has a town inside it: it cannot be an outpost");
            Check(PanelMath.SwitchLockWhy(all, null, OpSay) == null && PanelMath.SwitchLockWhy(all, new Territory(), OpSay) == null, "no territory, or a draft with nothing inside it: nothing to refuse");

            // A parent that is an outpost (a hand-edited file can leave one): the reason names it.
            Territory post = Circle(5, -5000f, 0f, 100f, TerritoryFlags.Capturable);
            post.Name = "Old Post";
            Territory under = Sub(6, 5, -5000f, 0f, 20f, "Under");
            var odd = new List<Territory> { post, under };
            Check(PanelMath.SwitchLockWhy(odd, under, OpSay) == "ts_panel_cap_why_parent(Old Post)", "inside an outpost: the reason names it");
            var draftInside = new Territory { ParentId = 5 };
            Check(PanelMath.SwitchLockWhy(odd, draftInside, OpSay) == "ts_panel_cap_why_parent(Old Post)", "...and so does a draft that was put inside it");
            Check(PanelMath.SwitchLockWhy(odd, new Territory { ParentId = Territory.AutoParent }, OpSay) == null, "a draft with the automatic parent is fine: the server never picks an outpost for it");

            // An outpost can always be switched OFF, whatever state it was left in.
            under.Flags |= TerritoryFlags.Capturable;
            Check(PanelMath.SwitchLockWhy(odd, under, OpSay) == null, "already on: never locked, so it can be switched off");
            Check(PanelMath.SwitchLockWhy(all, new Territory { Id = 1, Flags = TerritoryFlags.Capturable }, OpSay) == null, "...even an outpost with territories inside it");
        }

        private static void OpMakeOutpost()
        {
            const TerritoryFlags Rules = TerritoryFlags.BuildProtect | TerritoryFlags.StructureProtect | TerritoryFlags.NoMonsterSpawns |
                                         TerritoryFlags.RunicBarrier | TerritoryFlags.BarrierKeepsOutVisitors | TerritoryFlags.ShowOnMap;
            Territory t = Circle(1, 0f, 0f, 50f, Rules);
            t.PvP = PvPRule.ForcedOff;
            Territory fresh = new Territory { Flags = Territory.DraftFlags, PvP = PvPRule.Unchanged };

            PanelMath.ToggleCapturable(t, fresh, id => null);
            Check(t.IsCapturable && t.PvP == PvPRule.ForcedOn, "on: Capturable, and a war zone");
            Check(!t.Has(TerritoryFlags.StructureProtect) && !t.Has(TerritoryFlags.BarrierKeepsOutVisitors), "on: the two rules an outpost can never have are off");
            Check(t.Has(TerritoryFlags.BuildProtect) && t.Has(TerritoryFlags.NoMonsterSpawns) && t.Has(TerritoryFlags.RunicBarrier) && t.Has(TerritoryFlags.ShowOnMap), "on: every other rule is as it was");

            Territory sanitised = t.Clone();
            Check(sanitised.Sanitize(1000f), "the copy sanitises");
            Check(sanitised.Flags == t.Flags && sanitised.PvP == t.PvP, "the copy already IS what the server's Sanitize makes of it: what the admin sees is what is saved");

            PanelMath.ToggleCapturable(t, fresh, id => null);
            Check(!t.IsCapturable, "a second click switches it off");
            Check(t.PvP == PvPRule.ForcedOn && !t.Has(TerritoryFlags.StructureProtect), "off again: the rules it was made to give up stay given up, and the admin sets them as wanted");

            // A town that follows everything from a kingdom with Buildings cannot be damaged and PvP forced off.
            Territory kingdom = Circle(1, 0f, 0f, 1000f, TerritoryFlags.BuildProtect | TerritoryFlags.StructureProtect | TerritoryFlags.ShowOnMap);
            kingdom.PvP = PvPRule.ForcedOff;
            Territory town = Sub(2, 1, 100f, 0f, 30f, "Town");
            List<Territory> view = Inheritance.Resolve(new List<Territory> { kingdom, town });
            Territory parentView = view.First(x => x.Id == 1), copy = view.First(x => x.Id == 2).Clone();
            Check(copy.Has(TerritoryFlags.StructureProtect) && copy.PvP == PvPRule.ForcedOff, "the town's effective copy shows what it follows");

            PanelMath.ToggleCapturable(copy, fresh, id => id == 1 ? parentView : null);
            Check(copy.IsCapturable && copy.PvP == PvPRule.ForcedOn && !copy.Has(TerritoryFlags.StructureProtect), "on, with a parent: a war zone, and no walls");
            Check((copy.FollowFlags & (TerritoryFlags.Capturable | Territory.OutpostForbidden)) == 0 && (copy.Follow & TerritoryFollow.PvP) == 0, "its marks for what an outpost cannot follow are gone (they are its own)");
            Check((copy.FollowFlags & TerritoryFlags.BuildProtect) != 0 && (copy.Follow & TerritoryFollow.Priority) != 0, "...every other mark stays: it still follows the kingdom for the rest");

            PanelMath.Resync(copy, id => id == 1 ? parentView : null, fresh);
            Check(copy.PvP == PvPRule.ForcedOn && !copy.Has(TerritoryFlags.StructureProtect) && copy.Has(TerritoryFlags.BuildProtect), "the next sync with the kingdom puts nothing back");
            // "Follow all of ..." on it (the panel runs PullAll and then MakeOutpost): everything it CAN follow follows, and it is still a war zone without walls.
            Territory all = copy.Clone();
            Inheritance.PullAll(all, parentView);
            PanelMath.MakeOutpost(all);
            Check(all.IsCapturable && all.PvP == PvPRule.ForcedOn && !all.Has(TerritoryFlags.StructureProtect) && PanelMath.AllFollow(all), "follow all on an outpost: it follows everything it can, and stays a war zone with no walls");
            Territory again = copy.Clone();
            Check(again.Sanitize(2000f) && again.Flags == copy.Flags && again.PvP == copy.PvP && again.FollowFlags == copy.FollowFlags && again.Follow == copy.Follow, "and the town's marks are exactly the ones Sanitize leaves");

            // A draft (the automatic parent): the same.
            Territory draft = new Territory { Flags = Territory.DraftFlags, ParentId = Territory.AutoParent, FollowFlags = Territory.KnownFlags, Follow = TerritoryFollow.All };
            PanelMath.ToggleCapturable(draft, new Territory { Flags = Territory.DraftFlags }, id => null);
            Check(draft.IsCapturable && draft.PvP == PvPRule.ForcedOn && (draft.FollowFlags & TerritoryFlags.Capturable) == 0 && (draft.Follow & TerritoryFollow.PvP) == 0, "the draft: Capturable, a war zone, and neither follows");
        }

        private static void OpRebase()
        {
            Territory baseline = OpHeld();
            baseline.HasStandard = true;
            baseline.StandardX = 110f;
            baseline.StandardZ = 100f;
            Territory mine = baseline.Clone();
            Territory server = baseline.Clone();

            // The server moves on: the standard moved, the outpost changed hands, the lock restarted. The admin only renamed it.
            server.StandardX = 90f;
            server.SetHolder(CaptureSide.Player(77, "Skald"));
            server.CapturedUtcTicks = OpNow;
            server.Founded = true;
            server.Revision = 9;
            mine.Name = "Renamed";
            Territory t = PanelMath.Rebase(mine, baseline, server);
            Check(t.Name == "Renamed", "what the admin changed is theirs");
            Check(t.HasStandard && t.StandardX == 90f && t.StandardZ == 100f, "the capture point is the server's: the panel never changes it in the copy");
            Check(t.HolderPlayerId == 77 && t.HolderGuildId == 0 && t.HolderName == "Skald" && t.CapturedUtcTicks == OpNow && t.Founded && t.Revision == 9, "who holds it, since when, who founded it: the server's, so a Save cannot undo a capture");

            // Another admin switched PvP off on a record that is an outpost (a hand-edited file), and walls on: the copy still shows the war zone the server makes of it.
            Territory odd = baseline.Clone();
            odd.PvP = PvPRule.ForcedOff;
            odd.Flags |= TerritoryFlags.StructureProtect | TerritoryFlags.BarrierKeepsOutVisitors | TerritoryFlags.NoMonsterSpawns | TerritoryFlags.RunicBarrier;
            Territory shown = PanelMath.Rebase(baseline.Clone(), baseline, odd);
            Check(shown.PvP == PvPRule.ForcedOn && !shown.Has(TerritoryFlags.StructureProtect) && !shown.Has(TerritoryFlags.BarrierKeepsOutVisitors), "an outpost stays a war zone with neither forbidden rule, whatever the other side says");
            Check(shown.Has(TerritoryFlags.RunicBarrier), "(and keeps the rules it may have)");

            // The admin switched Capturable on; the server's record is not one yet.
            Territory plain = Circle(3, 0f, 0f, 40f, TerritoryFlags.BuildProtect | TerritoryFlags.StructureProtect);
            plain.PvP = PvPRule.ForcedOff;
            Territory edit = plain.Clone();
            PanelMath.ToggleCapturable(edit, new Territory(), id => null);
            Territory other = plain.Clone();
            other.Priority = 5;
            Territory merged = PanelMath.Rebase(edit, plain, other);
            Check(merged.IsCapturable && merged.PvP == PvPRule.ForcedOn && !merged.Has(TerritoryFlags.StructureProtect) && merged.Priority == 5, "the admin's Capturable and another admin's priority both stand, as an outpost");
        }

        private static void OpAllFollow()
        {
            const TerritoryFlags known = Territory.KnownFlags;
            Check(PanelMath.AllFollow(new Territory { ParentId = 1, FollowFlags = known, Follow = TerritoryFollow.All }), "all marks set, with a parent: nothing left to follow (as before)");
            Check(PanelMath.AllFollow(new Territory { ParentId = 1, FollowFlags = known & ~TerritoryFlags.Capturable, Follow = TerritoryFollow.All }), "Capturable is never followed, so its mark missing is not 'something left to follow'");
            Check(!PanelMath.AllFollow(new Territory { ParentId = 1, FollowFlags = known & ~TerritoryFlags.NoRaids, Follow = TerritoryFollow.All }), "a rule that does not follow is something left to follow");

            // An outpost: Sanitize strips Capturable and the two forbidden rules from its marks and PvP from its groups.
            TerritoryFlags marks = known & ~(TerritoryFlags.Capturable | Territory.OutpostForbidden);
            TerritoryFollow groups = TerritoryFollow.All & ~TerritoryFollow.PvP;
            var outpost = new Territory { ParentId = 1, Flags = TerritoryFlags.Capturable, FollowFlags = marks, Follow = groups };
            Check(PanelMath.AllFollow(outpost), "an outpost that follows everything it can: 'Follow all' has nothing left to do");
            Check(!PanelMath.AllFollow(new Territory { ParentId = 1, Flags = TerritoryFlags.Capturable, FollowFlags = marks & ~TerritoryFlags.Announce, Follow = groups }), "...but not while a rule it CAN follow is its own");
            Check(!PanelMath.AllFollow(new Territory { ParentId = 1, Flags = TerritoryFlags.Capturable, FollowFlags = marks, Follow = groups & ~TerritoryFollow.Color }), "...nor while a group it can follow is its own");
            Check(!PanelMath.AllFollow(new Territory { ParentId = 1, FollowFlags = marks, Follow = groups }), "the same marks on a territory that is NOT an outpost are not everything: it can follow the forbidden rules and PvP");
            Check(!PanelMath.AllFollow(new Territory { Flags = TerritoryFlags.Capturable, FollowFlags = marks, Follow = groups }), "no parent, no marks column, nothing to follow");
        }

        private static void OpButtons()
        {
            Territory live = OpHeld();
            Territory copy = live.Clone();

            Check(PanelMath.OpsOf(copy, live, false) == PanelMath.OutpostOps.Ready && PanelMath.OpsWhy(PanelMath.OutpostOps.Ready, OpSay) == null, "saved as an outpost, and the copy agrees: the buttons are open");
            Check(PanelMath.OpsOf(copy, live, true) == PanelMath.OutpostOps.Draft && PanelMath.OpsWhy(PanelMath.OutpostOps.Draft, OpSay) == "ts_panel_ops_draft", "the next territory to be marked: nothing to ask the server about");
            Check(PanelMath.OpsOf(copy, null, false) == PanelMath.OutpostOps.Gone && PanelMath.OpsWhy(PanelMath.OutpostOps.Gone, OpSay) == "ts_panel_ops_gone", "gone from the server");
            Territory off = live.Clone();
            off.Flags &= ~TerritoryFlags.Capturable;
            Check(PanelMath.OpsOf(off, live, false) == PanelMath.OutpostOps.SwitchedOff && PanelMath.OpsWhy(PanelMath.OutpostOps.SwitchedOff, OpSay) == "ts_panel_ops_off", "switched off in the copy");
            Territory unsaved = Circle(8, 0f, 0f, 30f, TerritoryFlags.None);
            Territory unsavedCopy = unsaved.Clone();
            unsavedCopy.Flags |= TerritoryFlags.Capturable;
            Check(PanelMath.OpsOf(unsavedCopy, unsaved, false) == PanelMath.OutpostOps.Unsaved && PanelMath.OpsWhy(PanelMath.OutpostOps.Unsaved, OpSay) == "ts_panel_ops_unsaved", "switched on in the copy, not saved: Save changes first");
            Check(PanelMath.OpsOf(null, live, false) == PanelMath.OutpostOps.SwitchedOff, "no copy is no outpost");

            // "Set the standard here" needs the admin on the ground: the server refuses a point outside it.
            Check(PanelMath.StandardPlaceWhy(live, 100f, 5f, 100f, OpSay) == null && PanelMath.StandardPlaceWhy(live, 125f, 0f, 100f, OpSay) == null, "inside the circle (height is ignored)");
            Check(PanelMath.StandardPlaceWhy(live, 131f, 0f, 100f, OpSay) == "ts_panel_std_outside" && PanelMath.StandardPlaceWhy(null, 100f, 0f, 100f, OpSay) == "ts_panel_std_outside", "outside, or no record: the reason");

            // The capture point's line.
            Check(PanelMath.StandardLine(live, false, 100f, 140f, OpSay) == "ts_panel_point_middle(40)", $"in the middle, 40 m away ({PanelMath.StandardLine(live, false, 100f, 140f, OpSay)})");
            live.HasStandard = true;
            live.StandardX = 112.4f;
            live.StandardZ = 96.6f;
            Check(PanelMath.StandardLine(live, false, 112f, 107f, OpSay) == "ts_panel_point_placed(112|97|10)", $"placed: where, and how far ({PanelMath.StandardLine(live, false, 112f, 107f, OpSay)})");
            Check(PanelMath.StandardLine(live, true, 0f, 0f, OpSay) == "ts_panel_point_draft" && PanelMath.StandardLine(null, false, 0f, 0f, OpSay) == "ts_panel_point_draft", "a draft, or no record: the draft's line");

            // The two requests the buttons send.
            Territory put = PanelMath.StandardRequest(7, true, 12.5f, -3.25f);
            Check(put.Id == 7 && put.HasStandard && put.StandardX == 12.5f && put.StandardZ == -3.25f, "Set the standard here: the point, and the flag");
            Territory middle = PanelMath.StandardRequest(7, false, 99f, 99f);
            Check(middle.Id == 7 && !middle.HasStandard && middle.StandardX == 0f && middle.StandardZ == 0f, "Standard in the middle: no point");
            Protocol.Request wire = Protocol.ReadRequest(Protocol.WriteRequest(1, RequestOp.SetStandard, put, 7).Transmit());
            Check(wire.Op == RequestOp.SetStandard && wire.TargetId == 7 && wire.Record.HasStandard && wire.Record.StandardX == 12.5f && wire.Record.StandardZ == -3.25f, "...and it crosses the wire as the server reads it");

            // Set holder: what was typed becomes ONE name, a guild's or a player's, as the console's terr_holder reads it. The server refuses both.
            var roster = new List<TerritoryMember> { new TerritoryMember(11, "Skald"), new TerritoryMember(12, "Wolfgang") };
            Territory guild = PanelMath.HolderRequest(7, "  Ravens ", roster);
            Check(guild.Id == 7 && guild.HolderGuildName == "Ravens" && guild.HolderPlayerName == "" && guild.HolderGuildId == 0 && guild.HolderPlayerId == 0L, "a name nobody online has is a guild's: the name, no id (the server looks it up)");
            Territory player = PanelMath.HolderRequest(7, "skald", roster);
            Check(player.HolderPlayerName == "Skald" && player.HolderGuildName == "", "an online player's name, in any case: the player, spelt as the roster has it");
            Territory prefixedGuild = PanelMath.HolderRequest(7, "guild:Skald", roster);
            Check(prefixedGuild.HolderGuildName == "Skald" && prefixedGuild.HolderPlayerName == "", "guild: says it is a guild, even when a player has that name");
            Territory prefixedPlayer = PanelMath.HolderRequest(7, "PLAYER: Wolf", roster);
            Check(prefixedPlayer.HolderPlayerName == "Wolf" && prefixedPlayer.HolderGuildName == "", "player: says it is a player, and the server finds the one whose name starts so");
            Check(PanelMath.HolderRequest(7, "Skald", null).HolderGuildName == "Skald", "with no roster every name is a guild's");
            foreach (string typed in new[] { "Ravens", "skald", "guild:A", "player:B", "  guild: C ", "<b>Wolf$</b>" })
            {
                Territory r = PanelMath.HolderRequest(7, typed, roster);
                Check(r != null && (r.HolderGuildName.Length > 0) != (r.HolderPlayerName.Length > 0), $"'{typed}': exactly one of the two names is set");
            }
            foreach (string nothing in new[] { "", "   ", null, "guild:", "player:  ", "<>", "$" })
                Check(PanelMath.HolderRequest(7, nothing, roster) == null && !PanelMath.HolderTarget(nothing, roster, out _, out _), $"'{nothing}': nothing to look up, so no request - and never one that would clear the holder");
            Territory dirty = PanelMath.HolderRequest(7, "<b>Wolf$</b>" + new string('x', 80), roster);
            Check(dirty.HolderGuildName.Length == Territory.MaxNameLength && dirty.HolderGuildName.IndexOf('<') < 0 && dirty.HolderGuildName.IndexOf('$') < 0, "a name is cleaned as every name is: no angle brackets, no $, at most 48 letters");
            Territory clear = PanelMath.ClearHolderRequest(7);
            Check(clear.Id == 7 && clear.HolderGuildName == "" && clear.HolderPlayerName == "", "Clear holder: both names empty is what the server reads as 'make it neutral'");
            Protocol.Request holder = Protocol.ReadRequest(Protocol.WriteRequest(2, RequestOp.SetHolder, guild, 7).Transmit());
            Check(holder.Op == RequestOp.SetHolder && holder.TargetId == 7 && holder.Record.HolderGuildName == "Ravens" && holder.Record.HolderPlayerName == "", "...and it crosses the wire as the server reads it");
            Protocol.Request cleared = Protocol.ReadRequest(Protocol.WriteRequest(3, RequestOp.SetHolder, clear, 7).Transmit());
            Check(cleared.Op == RequestOp.SetHolder && cleared.Record.HolderGuildName == "" && cleared.Record.HolderPlayerName == "", "...and so does the clear");
        }

        private static void OpWords()
        {
            Territory held = OpHeld();
            Territory neutral = OpNeutral();
            Territory plain = Circle(9, 0f, 0f, 30f, TerritoryFlags.None);

            Check(PanelMath.HolderLabel(held, OpSay) == "Ravens", "the holder's own name");
            Territory nameless = OpHeld();
            nameless.SetHolder(CaptureSide.Guild(4, ""));
            Check(PanelMath.HolderLabel(nameless, OpSay) == "ts_panel_unnamed", "a side with no name has a stand-in");
            Check(PanelMath.RulesHolderLine(held, OpSay) == "ts_panel_holder_now(Ravens)" && PanelMath.RulesHolderLine(neutral, OpSay) == "ts_panel_holder_none" && PanelMath.RulesHolderLine(plain, OpSay) == "ts_panel_holder_off", "the Rules tab's holder line: held, neutral, not an outpost");
            Check(PanelMath.CardHolderLine(held, OpSay) == "ts_panel_card_held(Ravens)" && PanelMath.CardHolderLine(neutral, OpSay) == "ts_panel_card_unheld", "the Here card's: held, or unheld");

            // The lock, from the record and the synced length (45 minutes, taken 10 minutes ago: 35 left).
            Check(PanelMath.LockSeconds(held, null, OpNow, 45f) == 35 * 60, "the lock from the record: 35 minutes left");
            Check(PanelMath.LockSeconds(held, null, OpNow + OpMinutes(40), 45f) == 0, "...over");
            Check(PanelMath.LockSeconds(held, null, OpNow, 0f) == 0, "a lock of 0 minutes is no lock");
            Check(PanelMath.LockSeconds(neutral, null, OpNow, 45f) == 0 && PanelMath.LockSeconds(plain, null, OpNow, 45f) == 0 && PanelMath.LockSeconds(null, null, OpNow, 45f) == 0, "nothing held, nothing locked");
            var locked = new CaptureStatus { TerritoryId = 7, Phase = CapturePhase.Shielded, Shield = ShieldReason.Locked, LockSecondsLeft = 900 };
            Check(PanelMath.LockSeconds(held, locked, OpNow, 45f) == 900, "a fresh status from the server is taken whole: its clock decides");
            var away = new CaptureStatus { TerritoryId = 7, Phase = CapturePhase.Shielded, Shield = ShieldReason.HoldersAway };
            Check(PanelMath.LockSeconds(held, away, OpNow, 45f) == 0, "a status that says the lock is over (holders away) beats this game's clock");

            // Minutes, never seconds: two games' clocks differ by a little.
            Check(PanelMath.Duration(2100, OpSay) == "ts_panel_dur_min(35)", "35 minutes");
            Check(PanelMath.Duration(1, OpSay) == "ts_panel_dur_min(1)" && PanelMath.Duration(60, OpSay) == "ts_panel_dur_min(1)" && PanelMath.Duration(61, OpSay) == "ts_panel_dur_min(2)", "rounded up, never under a minute while any time is left");
            Check(PanelMath.Duration(0, OpSay) == "ts_panel_dur_min(1)", "(and a zero is a minute, not 'nothing')");
            Check(PanelMath.Duration(3540, OpSay) == "ts_panel_dur_min(59)" && PanelMath.Duration(3600, OpSay) == "ts_panel_dur_hm(1|0)" && PanelMath.Duration(7500, OpSay) == "ts_panel_dur_hm(2|5)", "an hour and more: hours and minutes");

            Check(PanelMath.LockLine(held, null, OpNow, 45f, OpSay) == "ts_panel_lock_left(ts_panel_dur_min(35))", "the lock line");
            Check(PanelMath.LockLine(held, null, OpNow + OpMinutes(60), 45f, OpSay) == null && PanelMath.LockLine(neutral, null, OpNow, 45f, OpSay) == null, "no lock, no line");
            Check(PanelMath.FoundedLine(held, OpSay) == null, "not founded: no line");
            held.Founded = true;
            Check(PanelMath.FoundedLine(held, OpSay) == "ts_panel_founded" && PanelMath.FoundedLine(plain, OpSay) == null && PanelMath.FoundedLine(null, OpSay) == null, "founded by players");

            // The phase.
            Check(PanelMath.PhaseLine(null, OpSay) == null, "no status, no phase");
            var rising = new CaptureStatus { TerritoryId = 7, Phase = CapturePhase.Rising, Progress = 0.424f, SideName = "Wolves" };
            Check(PanelMath.PhaseLine(rising, OpSay) == "ts_panel_phase_rising(Wolves|42)", $"rising ({PanelMath.PhaseLine(rising, OpSay)})");
            rising.SideName = "";
            Check(PanelMath.PhaseLine(rising, OpSay) == "ts_panel_phase_rising(ts_panel_someone|42)", "a side with no name is 'someone'");
            var falling = new CaptureStatus { TerritoryId = 7, Phase = CapturePhase.Falling, Progress = 0.5f, SideName = "Wolves" };
            Check(PanelMath.PhaseLine(falling, OpSay) == "ts_panel_phase_falling(Wolves|50)", "falling");
            Check(PanelMath.PhaseLine(new CaptureStatus { Phase = CapturePhase.Contested, Progress = 0.3f }, OpSay) == "ts_panel_phase_contested", "contested");
            Check(PanelMath.PhaseLine(locked, OpSay) == "ts_panel_phase_locked" && PanelMath.PhaseLine(away, OpSay) == "ts_panel_phase_away", "shielded by the lock, or because its holders are away");
            Check(PanelMath.PhaseLine(new CaptureStatus { Phase = CapturePhase.Shielded, Shield = ShieldReason.None }, OpSay) == null && PanelMath.PhaseLine(new CaptureStatus { Phase = CapturePhase.Idle }, OpSay) == null, "idle, or shielded for no reason: nothing to say");
            Check(PanelMath.PhaseLine(new CaptureStatus { Phase = CapturePhase.Rising, Progress = 7f, SideName = "A" }, OpSay) == "ts_panel_phase_rising(A|100)", "a bar is never over 100");

            // The Here card's block, and the Rules tab's.
            string card = PanelMath.CardOutpostText(held, locked, OpNow, 45f, OpSay);
            Check(card == "ts_panel_phase_locked\nts_panel_lock_left(ts_panel_dur_min(15))\nts_panel_founded", $"the card: the phase, the lock, who founded it ({card.Replace("\n", " / ")})");
            Check(PanelMath.CardOutpostText(OpNeutral(), null, OpNow, 45f, OpSay) == "", "a neutral outpost with no news: nothing, which the panel draws as a blank line");
            string rules = PanelMath.RulesOutpostText(held, null, OpNow, 45f, OpSay);
            Check(rules == "ts_panel_holder_now(Ravens)\nts_panel_lock_left(ts_panel_dur_min(35))\nts_panel_founded", "the Rules tab's block: the holder, the lock, who founded it");

            // A status older than five seconds, or about another outpost, is not shown.
            Check(PanelMath.FreshStatus(rising, 10f, 14f, 7) == rising && PanelMath.FreshStatus(rising, 10f, 15f, 7) == rising, "a status of the last five seconds is shown");
            Check(PanelMath.FreshStatus(rising, 10f, 15.5f, 7) == null, "...an older one is not");
            Check(PanelMath.FreshStatus(rising, 10f, 11f, 8) == null && PanelMath.FreshStatus(null, 10f, 11f, 7) == null, "...nor one about another outpost, nor none");
        }

        private static void OpLines()
        {
            Territory held = OpHeld();
            string ground = held.Ground.Describe();

            string line = PanelMath.AllLine(held, "Svartland", OpNow, 45f, OpSay);
            Check(line == "#7 - ts_feature_shape_circle(60) - ts_panel_inside_name(Svartland) - ts_panel_all_held(Ravens) - ts_panel_all_locked(ts_panel_dur_min(35))",
                $"a locked, held outpost ({line})");
            Check(PanelMath.AllLine(held, null, OpNow + OpMinutes(50), 45f, OpSay).EndsWith(" - ts_panel_all_held(Ravens)"), "held, the lock over: no time");
            Check(PanelMath.AllLine(OpNeutral(), null, OpNow, 45f, OpSay).EndsWith(" - ts_panel_all_unheld"), "neutral: says so, with no lock");
            Check(PanelMath.AllLine(held, "Svartland", OpNow, 45f, PEn) == $"#7 - {ground} - inside Svartland - outpost held by Ravens - locked, 35 min left", "in English, the outpost row reads as it did");

            // The old territories' row, word for word as before 9L: number, ground, inside, owner, members.
            Territory town = Circle(8, 0f, 0f, 20f, TerritoryFlags.None);
            town.OwnerName = "Wubarrk";
            town.Members.Add(new TerritoryMember(1, "A"));
            town.Members.Add(new TerritoryMember(2, "B"));
            Check(PanelMath.AllLine(town, "Svartland", OpNow, 45f, PEn) == $"#8 - {town.Ground.Describe()} - inside Svartland - owner Wubarrk - 2 member(s)", "a territory with an owner: as it always read");
            Territory ownerless = Circle(9, 0f, 0f, 20f, TerritoryFlags.None);
            Check(PanelMath.AllLine(ownerless, null, OpNow, 45f, PEn) == $"#9 - {ownerless.Ground.Describe()} - no owner - 0 member(s)", "a territory with no owner and no parent");

            // The card's feature lines: Territory.FeatureLines is English, and its first line for an outpost is the outpost line.
            Territory camp = OpHeld();
            camp.Flags |= TerritoryFlags.BuildProtect | TerritoryFlags.NoMonsterSpawns;
            List<string> plainLines = camp.FeatureLines(5f).ToList();
            Check(plainLines.Count >= 3 && plainLines[0].StartsWith("Capturable outpost"), "the outpost line is the FIRST line of Territory.FeatureLines: the panel replaces exactly that one");
            List<string> words = PanelMath.CardFeatureLines(camp, 5f, PEn);
            Check(words.Count == plainLines.Count && words[0] == "Capturable outpost" && words.Skip(1).SequenceEqual(plainLines.Skip(1)), "the outpost line is worded; every other line is exactly as it was");
            Check(PanelMath.CardFeatureLines(camp, 5f, OpSay)[0] == "ts_panel_feature_outpost", "...and it is the panel's own key");
            Territory ordinary = Circle(9, 0f, 0f, 30f, TerritoryFlags.BuildProtect | TerritoryFlags.NoRaids);
            Check(PanelMath.CardFeatureLines(ordinary, 5f, PEn).SequenceEqual(ordinary.FeatureLines(5f)), "a territory that is not an outpost: unchanged");

            // The Sanctuary tooltip's who.
            Territory owned = Circle(9, 0f, 0f, 30f, TerritoryFlags.Sanctuary);
            owned.OwnerName = "Wubarrk";
            Check(PanelMath.TooltipWho(owned, PEn) == "Owner: Wubarrk" && PanelMath.TooltipWho(owned, OpSay) == "ts_panel_tip_owner(Wubarrk)" && PanelMath.TooltipWho(Circle(10, 0f, 0f, 30f, TerritoryFlags.Sanctuary), OpSay) == null, "any other territory: 'Owner:' as ever, or nothing");
            Check(PanelMath.TooltipWho(held, OpSay) == "ts_panel_tip_holder(Ravens)", "a held outpost: 'Holder:' where the owner stood");
            held.OwnerName = "Wubarrk";
            Check(PanelMath.TooltipWho(held, OpSay) == "ts_panel_tip_holder(Ravens)", "an outpost's owner field means nothing there");
            Check(PanelMath.TooltipWho(OpNeutral(), OpSay) == null, "a neutral outpost: no holder, no line");
            Territory dollar = OpHeld();
            dollar.SetHolder(CaptureSide.Guild(5, "Cash$Money"));
            Check(PanelMath.TooltipWho(dollar, OpSay) == "ts_panel_tip_holder(CashMoney)", "the game localizes a status effect's tooltip, so a $ is dropped: it would read as a token");

            // Who counts as a holder in the Here card's standing line: not the owner, not a listed member - those keep their own words.
            Territory post = OpHeld();
            post.SetHolder(CaptureSide.Player(42, "Skald"));
            post.OwnerId = 5;
            post.Members.Add(new TerritoryMember(6, "Listed"));
            Check(PanelMath.HoldsOutpost(post, 42), "the lone player who holds it");
            Check(!PanelMath.HoldsOutpost(post, 5) && !PanelMath.HoldsOutpost(post, 6) && !PanelMath.HoldsOutpost(post, 99), "the owner and a listed member keep their own line, and a stranger is not a holder");
            Check(!PanelMath.HoldsOutpost(Circle(9, 0f, 0f, 30f, TerritoryFlags.None), 42) && !PanelMath.HoldsOutpost(null, 42) && !PanelMath.HoldsOutpost(OpNeutral(), 42), "no outpost, or nobody holds it");
            Territory guildPost = OpHeld();
            CaptureView.Reset();
            CaptureView.LocalPlayerId = 9;
            CaptureView.LocalSide = CaptureSide.Guild(4, "Ravens");
            Check(PanelMath.HoldsOutpost(guildPost, 9) && !PanelMath.HoldsOutpost(guildPost, 10), "a guild holds it: this game's player, as the SERVER said which guild it is in, and nobody else's");
            CaptureView.Reset();
            Check(!PanelMath.HoldsOutpost(guildPost, 9), "(before the server has said anything, nobody is)");
        }

        private static void OpMap()
        {
            Territory held = OpHeld();
            Check(PanelMath.MapName(held, true, OpSay) == "Raven Camp\n<size=80%>Ravens</size>", "the large map: the name, and the holder under it");
            Check(PanelMath.MapName(OpNeutral(), true, OpSay) == "Raven Camp\n<size=80%>ts_panel_map_unheld</size>", "...or 'Unheld'");
            Check(PanelMath.MapName(held, false, OpSay) == "Raven Camp", "the minimap's names are the name alone");
            Territory plain = Circle(9, 0f, 0f, 30f, TerritoryFlags.ShowOnMap);
            plain.Name = "Hrafnborg";
            Check(PanelMath.MapName(plain, true, OpSay) == "Hrafnborg", "any other territory: the name alone");
            Territory unnamed = Circle(10, 0f, 0f, 30f, TerritoryFlags.ShowOnMap | TerritoryFlags.Capturable);
            unnamed.Name = "";
            Check(PanelMath.MapName(unnamed, true, PEn) == "Territory 10\n<size=80%>Unheld</size>" && PanelMath.MapName(unnamed, true, OpSay).StartsWith("ts_feature_territory_n(10)\n"), "(an unnamed outpost keeps its 'Territory N', worded in the player's language)");

            Check(PanelMath.LabelWithHolder(held, OpSay) == "Raven Camp (Ravens)" && PanelMath.LabelWithHolder(OpNeutral(), OpSay) == "Raven Camp (ts_panel_map_unheld)", "the minimap's label: 'Name (Holder)' or 'Name (Unheld)'");

            Check(PanelMath.CutShort("Rav...") && PanelMath.CutShort("<size=55%>Rav...</size>") && !PanelMath.CutShort("Raven Camp") && !PanelMath.CutShort(null), "cut short: NameFit's dots, inside its size tag or not");
            Check(PanelMath.SizePercent("<size=75%>x</size>") == 75 && PanelMath.SizePercent("plain") == 100 && PanelMath.SizePercent("<size=bad%>x</size>") == 100 && PanelMath.SizePercent(null) == 100, "the size NameFit chose");
            Check(PanelMath.HolderFits("Raven Camp", "Raven Camp (Ravens)"), "the holder fits where the name did");
            Check(!PanelMath.HolderFits("Raven Camp", "Raven Camp (Rav..."), "...not when NameFit cut it short");
            Check(!PanelMath.HolderFits("Raven Camp", "<size=60%>Raven Camp (Ravens)</size>"), "...nor when the name had to shrink for it");
            Check(PanelMath.HolderFits("<size=80%>Raven Camp</size>", "<size=80%>Raven Camp (Ravens)</size>"), "a long name that already shrank: the holder rides along when it costs no more");

            // End to end with NameFit, on a label that measures one unit a letter at 100%.
            Func<string, float> width = piece => Regex.Replace(piece, "<[^>]+>", "").Length * PanelMath.SizePercent(piece) / 100f;
            string name = NameFit.Fit("Camp", 20f, width), both = NameFit.Fit("Camp (Ravens)", 20f, width);
            Check(PanelMath.HolderFits(name, both) && both == "Camp (Ravens)", "a roomy label shows the holder");
            name = NameFit.Fit("Camp", 12f, width);
            both = NameFit.Fit("Camp (Ravens)", 12f, width);
            Check(!PanelMath.HolderFits(name, both) && name == "Camp", $"a label where it would make the name shrink shows the name alone ({both})");
            name = NameFit.Fit("Camp", 7f, width);
            both = NameFit.Fit("Camp (Ravens)", 7f, width);
            Check(!PanelMath.HolderFits(name, both), $"a label where it would be cut short shows the name alone ({both})");
        }

        private static void PanelHammerWhy([CallerFilePath] string here = "")
        {
            string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here) ?? ".", ".."));
            string bridge = File.ReadAllText(Path.Combine(root, "Integration", "InfinityHammerBridge.cs"));
            int found = 0;
            foreach (Match m in Regex.Matches(bridge, "why = (\\$?)\"((?:[^\"\\\\]|\\\\.)*)\";"))
            {
                string english = Regex.Unescape(m.Groups[2].Value);
                if (english.Length == 0) continue;
                if (m.Groups[1].Value == "$") english = english.Replace("{verb}", "place");
                found++;
                string worded = PanelMath.HammerWhy(english, OpSay);
                Check(worded != english && worded.StartsWith("ts_panel_ih_"), $"the bridge's reason '{english}' is worded ({worded})");
                Check(PanelMath.HammerWhy(english, PEn) == english, $"...and in English it reads exactly as the bridge wrote it ({PanelMath.HammerWhy(english, PEn)})");
            }
            Check(found == 4, $"the bridge gives four reasons ({found} found): a fifth would need its own key");
            Check(PanelMath.HammerWhy("something else", OpSay) == "something else" && PanelMath.HammerWhy(null, OpSay) == null && PanelMath.HammerWhy("", OpSay) == "", "anything else is shown as it came");
        }

        private static void PanelTags()
        {
            Check(PanelMath.TagWord(PanelMath.TagSelf, PEn) == "itself" && PanelMath.TagWord(PanelMath.TagInside, PEn) == "inside it" && PanelMath.TagWord(PanelMath.TagDeep, PEn) == "too deep", "the three tags, in English");
            Check(PanelMath.TagWord(PanelMath.TagDeep, OpSay) == "ts_panel_tag_deep" && PanelMath.TagWord("other", OpSay) == "other", "keys, and an unknown tag is shown as it is");
            Check(PEn("ts_panel_actions_inside_one").Contains("the 1 territory inside it") && PEn("ts_panel_actions_inside_many", "5").Contains("the 5 territories inside it"), "the Delete hint: a key for one, a key for several, the English as before");
            Check(PEn("ts_panel_n_members", "3") == "3 member(s)", "the member count keeps its '(s)': a language words it as it needs");
        }

        /// <summary>
        /// 9L, as a gate: no string literal that reads as English may stay in the panel's source. A literal is allowed when it is a key, a format or
        /// a symbol (no two letters in a row), an identifier the panel uses as a key or a name, or sits on a line that is the console's, the log's or a
        /// config key (those stay English: 9L trap 6). Anything else is a sentence a player would read in English whatever their language.
        /// </summary>
        private static void PanelNoEnglishLeft([CallerFilePath] string here = "")
        {
            string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here) ?? ".", ".."));
            // Identifiers, not words a player reads: what the panel names its click-twice buttons by, the names it patches the game by, the
            // sample text it measures with, the syntax an admin types in the holder field (guild: / player:), the tags of the picker's rows
            // (TagWord words them) and the markup of a map label.
            string[] allowedWords =
            {
                "TerroritySmellatory.Panel", "org.bepinex.plugins.guilds", "world pvp", "people follow", "follow all", "clear holder", "delete", "delete tree",
                "split", "remove", "join", "Panel", "Ag", "TerroritySmellatory_", "itself", "inside it", "too deep", "none", "_tip", "TakeInput",
                "Internal_GetMouseScrollWheel", "guild:", "player:", "<size="
            };
            foreach (string file in new[] { Path.Combine("UI", "TerritoryPanel.cs"), Path.Combine("UI", "PanelMath.cs"), Path.Combine("UI", "TSWindow.cs") })
            {
                string[] lines = File.ReadAllLines(Path.Combine(root, file));
                int bad = 0;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    string trimmed = line.TrimStart();
                    if (trimmed.StartsWith("//") || trimmed.StartsWith("///") || trimmed.StartsWith("*")) continue;
                    // The console and the log stay English: they are lines that print to one or write one.
                    if (line.Contains("Plugin.Log") || line.Contains("TerritoryClient.Print") || line.Contains("Chainloader") || line.Contains("nameof(") || line.Contains("GetHashCode")) continue;
                    if (line.Contains("// English")) continue;   // a line that says it is English on purpose (the console's overload, the bridge's own words)
                    string code = line;
                    int comment = code.IndexOf(" // ", StringComparison.Ordinal);
                    if (comment >= 0) code = code.Substring(0, comment);
                    foreach (Match m in Regex.Matches(code, "\\$?@?\"((?:[^\"\\\\]|\\\\.)*)\""))
                    {
                        string literal = m.Groups[1].Value;
                        if (literal.StartsWith("ts_panel_") || literal.StartsWith("ts_wire_")) continue;
                        // The words of a literal, with its interpolation holes and its markup taken out: "clear holder {t.Id}" is "clear holder".
                        string words = Regex.Replace(Regex.Replace(literal, "\\{[^}]*\\}", ""), "<[^>]*>", "").Replace("\\n", "").Trim();
                        if (!Regex.IsMatch(words, "[A-Za-z]{2}")) continue;             // formats, symbols, numbers, markup: "0.#", "x0.##", "+0", " - ", "</size>"
                        if (Array.IndexOf(allowedWords, words) >= 0) continue;
                        bad++;
                        Check(false, $"{file}:{i + 1} holds an English literal that is not a row: \"{literal}\"");
                    }
                }
                Check(bad == 0, $"{file}: no English literal left ({bad} found)");
            }
        }

        /// <summary>
        /// The sentences the panel's maths said in the tests above are in the table, and the table's text takes exactly the words they were given: a
        /// missing row shows on screen as its own key, a $2 with one word given shows as "$2", and a word nobody uses is a sentence that lost it.
        /// </summary>
        private static void OpSentencesHaveRows([CallerFilePath] string here = "")
        {
            string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here) ?? ".", ".."));
            string table = File.ReadAllText(Path.Combine(root, "UI", "PanelText.cs"));
            var rows = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(table, "\\(\\s*\"(ts_panel_[a-z0-9_]+)\"\\s*,\\s*\"((?:[^\"\\\\]|\\\\.)*)\"\\s*\\)"))
            {
                Check(!rows.ContainsKey(m.Groups[1].Value), $"{m.Groups[1].Value} is in the panel's table once");
                rows[m.Groups[1].Value] = m.Groups[2].Value;
            }
            Check(rows.Count >= 250, $"the panel's table was found and read ({rows.Count} rows)");
            Check(OpSaid.Count >= 60, $"the panel tests said {OpSaid.Count} different sentences");

            foreach (KeyValuePair<string, HashSet<int>> said in OpSaid)
            {
                Check(rows.TryGetValue(said.Key, out string english), $"{said.Key} has a row");
                if (english == null) continue;
                var used = new HashSet<int>(Regex.Matches(english, "\\$(\\d+)").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)));
                foreach (int given in said.Value)
                    Check(used.SetEquals(Enumerable.Range(1, given)), $"{said.Key} is given {given} word(s) and its text uses ${string.Join(" $", used.OrderBy(n => n))}");
            }

            foreach (KeyValuePair<string, string> row in rows)
            {
                Check(Regex.Replace(row.Value, "\\$\\d+", "").IndexOf('$') < 0, $"{row.Key} has a $ that is not a word");
                Check(!Regex.IsMatch(row.Value, "\\[[A-Za-z0-9_]+\\]"), $"{row.Key} holds a [word], which reads as a missing token");
                Check(row.Value.IndexOf('—') < 0 && row.Value.IndexOf('–') < 0, $"{row.Key} holds a dash a player would read as an em dash");
            }

            // The sentences the panel names itself, without the maths (TerritoryPanel.cs, MapOverlay.cs): each is in the table.
            foreach (string file in new[] { Path.Combine("UI", "TerritoryPanel.cs"), Path.Combine("UI", "PanelMath.cs"), Path.Combine("UI", "TSWindow.cs"), Path.Combine("Visuals", "MapOverlay.cs"), Path.Combine("Visuals", "MapBiomeLabel.cs"), Path.Combine("Rules", "Sanctuary.cs") })
                foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(root, file)), "\"(ts_panel_[a-z0-9_]*)\""))
                    Check(rows.ContainsKey(m.Groups[1].Value), $"{file} asks for {m.Groups[1].Value}, which has no row");
        }
    }
}
