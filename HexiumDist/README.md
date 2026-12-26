<!-- README schema v3 -->
<!-- README schema v3.1 -->
<!-- README schema v4 -->
<!-- README schema v4.1 -->
# 🏰 TerroritySmellatory

![ᛏ TERRORITYSMELLATORY · MARK THE GROUND, SET THE RULES](https://img.shields.io/badge/TERRORITYSMELLATORY-MARK_THE_GROUND%2C_SET_THE_RULES-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxM1YxTTEgNUw1IDFMOSA1IiBmaWxsPSJub25lIiBzdHJva2U9IiNlMWNiODgiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)
![VERSION · 0.7.4](https://img.shields.io/badge/VERSION-0.7.4-8b1e1e?style=for-the-badge&labelColor=1b1b1b)
![SERVER + CLIENT · INSTALL ON BOTH](https://img.shields.io/badge/SERVER_%2B_CLIENT-INSTALL_ON_BOTH-1f4e79?style=for-the-badge&labelColor=1b1b1b)

| 🛡️ **18** | 🗺️ **8** | 🪓 **2** | 🔒 **Server** |
|:-:|:-:|:-:|:-:|
| rules, each a switch per territory | levels: a continent down to a district | guards posted in each part, by default | saves the territories, sends them to all |

> *The jarl drove his spear into the turf and said, "From the river to the ridge, mine." His neighbour laughed and built a hut on it. The trolls laughed and walked through it. Then the runes went up along the line, the guards took their posts, and nobody laughed again.*

### Draw a line on the ground. Every player's game keeps it.

An admin sets a territory's rules in a small panel and marks its ground with Infinity Hammer. The server saves it and sends it to every player, and from then on each game enforces it: build and chest protection for non-members, safe zones and war zones, no monster spawns, a runic barrier that holds monsters out, posted guards, no raids, no skill loss, and sanctuary bonuses.

Players need only this mod: they see territories on the map and on the ground, and walking in announces the territory the way the game announces a new biome. Territories combine into any shape, a continent can hold its towns, each following the continent's rules until it sets its own, and any territory can be made an outpost that guilds and players fight over.

![A territory's entry banner rising over the ground, with PvP: On in red under its name](https://raw.githubusercontent.com/RGlabs84/TerroritySmellatory/v0.7.4/screenshots/01-hero-entry-banner.jpg)

*Walking in announces the territory the way the game announces a new biome, and says in red when PvP is forced on*

---

![ᛟ NEW IN 0.7.4 · OUTPOSTS FOR A SEASON](https://img.shields.io/badge/NEW_IN_0.7.4-OUTPOSTS_FOR_A_SEASON-8b1e1e?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxM0w4IDZMNSAyTDIgNkw4IDEzIiBmaWxsPSJub25lIiBzdHJva2U9IiNiZjgzODMiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

**Another mod on the server can now put outposts in the world, and have a say in when they can be taken.** On its own nothing changes: every outpost, setting and command works as in 0.7.3.

| With such a mod on the server | |
|---|---|
| 🏰 **outposts from a list** | they are on the map from the start, held by nobody. The ready-made camp goes up when the first player comes near |
| ⚔️ **a capture can wait for an enemy** | an outpost can be closed while too few players of one side are on. Your game tells you why |
| 🔄 **ground goes back to nobody** | an outpost can be freed again after some hours, and everybody is told |
| ⚖️ **the weaker side is quicker** | the mod says how fast each side's bar fills |

![A palisade camp with four gates and two tents on a clearing in a dark pine forest](https://raw.githubusercontent.com/RGlabs84/TerroritySmellatory/v0.7.4/screenshots/02-placed-camp.jpg)

*A placed outpost in the Black Forest, up and waiting for somebody to take it.*

**GuildyMcWarface 0.4.0** is the first to use it, for the passes and outposts of a two-sided PvP season. 🔹 **Update the server and every player together:** the ServerSync floor is 0.7.4.

🧪 **Tested (2026-12-26, Valheim 1.0.32).** Off the game: 18,839 checks, 0 failed. Against the game's own files, client and dedicated server: every reference binds. On a dedicated server beside GuildyMcWarface 0.4.0 and more than fifty other mods: nineteen outposts placed from a list, each with its whole camp, through a restart, a new season and a new world. On its own, 0.7.3 and 0.7.4 write the same log lines and the same territory file. ⚠️ **What those tests could not show:** the two new messages on a real screen, and a fight between two real sides.

---

![ᚾ BEFORE YOU INSTALL · READ THIS](https://img.shields.io/badge/BEFORE_YOU_INSTALL-READ_THIS-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxVjEzTTIgNUw4IDkiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2Q3YmM3OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

| | If… | Then… |
|---|---|---|
| 🤝 | you play on a **server** | install it on the **server and every player**, and update them together. The server refuses older versions: an older admin panel would switch the newest rules off in any territory it saved. |
| 🛑 | you turn off `RequireClientMod` | a player without the mod is not bound by any territory. Protections run in each player's own game. Leave it on unless that is acceptable. |
| 🔨 | you are the **admin** marking territories | install [Infinity Hammer](https://valheim.thunderstore.io/package/JereKuusela/Infinity_Hammer/) with Server Devcommands, and turn devcommands on. Players do not need it, and the panel can mark a circle without it. |
| 🏴 | you want players to **found outposts**, with a real standard to raise and break | install **GuildyMcWarface** (the war-camp kit, 0.2.0 or newer) on the server and every player. Optional: outposts you mark in the panel work without it, and are taken without a standard (chapter VII). **Guilds** is optional too: without it a side is one player. |
| ↩️ | you ever **roll the server back** | an older build enforces only the rules it knows and never saves over the newer territory file, so updating again finds it intact. A world with sub-territories should not go back to a build from before them, and a world with outposts not to one from before 0.7.0: it enforces the territories but does not know the Capturable rule, so every outpost is a plain territory there, and it never saves over the file. |

---

![ᛉ I · YOUR LAND, YOUR RULES](https://img.shields.io/badge/I-YOUR_LAND%2C_YOUR_RULES-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxM1YxTTUgNkwxIDJNNSA2TDkgMiIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

**Every rule is a switch in the panel, and every rule can be different in every territory.**

| Rule | What it does |
|---|---|
| 🔨 **Building** | only members may place, remove, repair or dig. It works exactly like a ward: red ghost, "private zone". |
| 🚪 **Doors, chests & stations** | only members may use doors, chests, portals, signs, item and armour stands, fermenters, beehives and the rest of what a ward locks |
| 🌾 **Harvesting** | only members may pick crops, berries and other pickables. Vanilla wards cannot do this. |
| ⏱️ **Doors close by themselves** | a door or gate left open inside shuts after a few seconds, never in the face of a player standing next to it |
| 🧱 **Buildings cannot be damaged** | no hit harms what players built: creatures, fire and every player, members and admins included. Take a piece down with the hammer instead. World pieces - black marble, grausten, ruins - can still be mined with a pickaxe or axe, by everyone or (with *Harvesting* on) members only. |
| 👹 **No monster spawns** | no hostile world spawns, raid spawns, spawn points or nests. Deer, boars, birds and fish still spawn. |
| 🔷 **Runic barrier** | monsters cannot walk in (chapter II) |
| 🪓 **Guards** | armoured guards posted inside, who come when called (chapter III) |
| ⚔️ **No raids** | a raid never picks a player standing inside |
| 💀 **No skill loss on death** | dying inside does not lower your skills |
| 🗡️ **PvP** | *Players choose*, *Forced off* (a safe zone) or *Forced on* (a war zone). The inventory toggle locks while you are inside, and your own choice returns when you leave. *Players choose* leaves the **world's rule** in force (panel → **All** → *World PvP*): in a world set to *Forced on*, only a territory set to *Forced off* is a safe haven. |
| ✨ **Sanctuary effect** | a status effect named after the territory: health, stamina and eitr regen multipliers, bonus carry weight and bonus armour |
| 🏴 **Capturable** | the territory is an outpost that any guild or player can take and hold (chapter VII). It is always a war zone, and never carries *Buildings cannot be damaged* or *Keep non-members out too*. |
| 🤺 **Duel ground** | group and guild mates can hurt each other here, while both stand on it; everywhere else they never can. Always a war zone, and never an outpost. |

Every rule is a switch in the panel, and the panel is a window: drag it by any empty part and it opens there next time.

![The territory panel's All tab listing six territories and the world PvP rule](https://raw.githubusercontent.com/RGlabs84/TerroritySmellatory/v0.7.4/screenshots/03-panel-all-territories.jpg)

*Every territory in the world on one tab: outposts, the duel ring, each one's size and distance, and the world's own PvP rule*

<details>
<summary>📖 <b>Read the saga</b> — who is bound, where territories overlap, and the doors</summary>

**Building, door and harvest protection bind everyone who is not a member.** The owner and members are never stopped by them, and neither are server admins while `AdminsBypassProtection` is on. *Buildings cannot be damaged* binds everyone; weather and support still apply.

**Where territories overlap, the smaller one rules its own ground**, so a public market drawn inside a protected kingdom works without further setup. **Priority** lets the bigger one win when you want that instead. A territory marked inside another is its sub-territory, and that one always rules its own ground (chapter VI).

**World pieces can be mined.** Pieces no player built (dvergr black marble, Ashlands grausten, ruins, anything baked into the world) take a pickaxe or axe hit inside *Buildings cannot be damaged*. Who may mine follows the territory's *Harvesting* rule. Everything a player built stays protected, and creatures, fire and other weapons still do nothing. `MineWorldPieces` turns this off, for a server whose towns are baked into the world: their pieces have no builder and count as world pieces. Ore veins and rocks were never stopped by the rule.

**Doors close by themselves** is off by default. A door or gate left open inside shuts after `AutoCloseDelay`, unless a player is within `AutoClosePlayerClearance` of it; then it waits, and closes as soon as they step away. The server does the closing, so every player sees the door close, and it applies whoever opened the door, members included. Drawbridges and window shutters are left alone (`AutoCloseExcludedPrefabs`), and so are doors that need a key. Where territories overlap, the one that governs the door's spot decides. If you press Use on a door in the moment the server is closing it, the press is dropped: press again.

**Owners and members** are picked on the panel's **Members** tab from the players online, or added while offline by their player id (`terr_whoami` prints yours).

</details>

---

![ᛇ II · THE RUNIC BARRIER](https://img.shields.io/badge/II-THE_RUNIC_BARRIER-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxVjEzTTUgMUw4IDRNNSAxM0wyIDEwIiBmaWxsPSJub25lIiBzdHJva2U9IiNlMWNiODgiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

**Monsters stop at the edge, and the runes flare where they push.**

| | |
|---|---|
| 🔷 **Runic barrier** | part of *No monster spawns*, on by default in a new territory. A hostile creature that reaches the edge is held outside it, and a blue rune shield flares where it pushes. |
| 🐺 **Who passes** | tamed creatures and peaceful animals pass, and so do the territory's guards. Bosses are held like any monster. |
| 🚪 **Already inside?** | a monster inside when the barrier goes up is set down just outside |
| 🏹 **A wall for bodies** | arrows and spit still cross it |
| 🧍 **Keep non-members out too** | players who are not members are held at the edge as well, with the same flare, and one already inside is set down outside. Off by default. |

<details>
<summary>📖 <b>Read the saga</b> — the order of the switches, and one barrier for many parts</summary>

**The switches stack.** The barrier only exists while *No monster spawns* is on, and *Keep non-members out too* only while the barrier is. In the panel each is greyed while the one above it is off, and the server clears a barrier setting whose rule is off, so a hand-edited file cannot leave one switched on by itself.

**Members and the owner always pass**, and so do admins while `AdminsBypassProtection` is on. Riding, sailing and sitting are left alone.

**A combined territory has one barrier**, round all its ground. A town inside a barrier territory is not covered by the outer barrier: a visitor who logs in inside a public town, or arrives by portal, stays there, and an arena town inside a monster-free kingdom keeps its monsters. A thing in the town that walks out onto the barrier's ground is held at the town's edge, and one found on that ground is taken out by the nearest way out of the *outer* edge, never into the town.

**The flare is worked out in each player's game**, with no network traffic. `BarrierEffects` turns the flare and its sound off for you; the barrier holds monsters out either way.

</details>

---

![ᛊ III · THE GUARDS](https://img.shields.io/badge/III-THE_GUARDS-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNyAxTDIgNkw4IDhMMyAxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

**Armoured guards hold your territory, and come when you shout for them.** Switch on **Guards** (panel → **Rules** → **World**) and the server posts guards in a ring round the middle of each part of the territory, facing out. They hold their post, fight any monster that comes into their sight, and walk back to their post when it is over.

<!-- SCREENSHOT SLOT: two guards with atgeirs posted at a territory's middle (needs a public https:// address) -->

| You | It |
|---|---|
| **Switch on Guards** | guards are posted in each part of the territory: two a part, eight at most, both settings on the server |
| **Type "guards" in chat** inside | if a monster that is after somebody is within 40 m of you, the nearest posted guard of the territory runs to fight it |
| **No guard close enough** | a guard appears beside you, fights, and leaves a little after the fight is over |
| **Read the top-left** | *A guard answers your call.* · *The guards see no threat.* · *No guards watch this place.* |
| **Press E on a guard** | talk to it |
| **Move or reshape the territory** | its guards move to the new ground |
| **Switch the rule off, or delete the territory** | its guards are gone |

⚔️ **Real guards**: armoured town guards, men and women, carrying the iron atgeir, built into the mod (nothing else to install) · 🛡️ **Guards cannot be hurt**, never attack players or player buildings, and drop nothing · 🔷 **They pass the runic barrier** · 🔇 **Off by default**: no territory you already have gains guards by updating · 🔁 **One call every few seconds** per player, kept by the server.

<details>
<summary>📖 <b>Read the saga</b> — how the call works, and how many guards you get</summary>

**The call is a word, not a key.** Type *guards* in chat while you stand in a territory with guards: it is matched as a whole word in any letter case, so *Guards!* works and *safeguards* does not. The words are yours to choose (`GuardCallWords`, comma separated); leave it empty and you never call them.

**The nearest answers first.** A posted guard of the territory you are in, within `GuardCallRadius` of you, leaves its post for the monster and walks back once the fight is done. Only when none is that close does a new guard step out beside you, and that one stays for `GuardLingerSeconds` after the fight before it goes. If no monster near you is after anybody, the guards see no threat and nobody moves.

**How many.** `GuardsPerPart` guards stand in each part of the territory and `MaxGuardsPerTerritory` caps the whole territory, so a territory combined from many parts does not fill with guards; the first parts are served first.

**The server keeps them.** It posts the guards, answers every call and holds each player's cooldown (`GuardCallCooldown`), so the guards are the same for everybody and nobody can call them faster by changing their own settings.

The guards are the town guards of ValtimaOnline - the same bodies, the same atgeir held two-handed for the strike - brought over to work in any territory.

</details>

---

![ᚨ IV · BANNERS · MAP · BORDERS](https://img.shields.io/badge/IV-BANNERS_%C2%B7_MAP_%C2%B7_BORDERS-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTTMgMUw4IDVNMyA1TDggOSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

**Walking in feels like finding a new land.**

| | |
|---|---|
| 📯 **Entry banner** | the territory's name as the big title, the way the game announces a new biome, with your own text beneath it (`{name}` and `{owner}` filled in) and the discovery sound the first time |
| 👋 **Exit banner** | "Leaving Hrafnborg", or your own text |
| 🛡️ **PvP line** | under the territory's name, *PvP: Off* in green where PvP is forced off and *PvP: On* in red where it is forced on; none where PvP is yours. `EntryBannerPvPLine` hides it |
| 🗺️ **Show on the map** | its real outline and name on the large map and the minimap, a combined territory as one shape, **only over ground you have uncovered**: fog stays fog |
| 🏷️ **Name only** | just its name on the maps, with no outline and no tint: for a continent or a region that would wash the whole map in one colour |
| 🧭 **The minimap's name** | while you are inside, its name replaces the biome name above the minimap, on one line |
| 〰️ **Show its border** | players near the edge see where the border runs on the ground |


<details>
<summary>📖 <b>Read the saga</b> — no banner spam, and a map that keeps its fog</summary>

**A banner never spams at an edge.** You count as inside until you are 3 m past the edge, re-entering within `BannerCooldownSeconds` is silent, and dying inside is not leaving. Prefer something quieter? `EntryBannerStyle` = `Simple` puts one line in the centre of the screen, and `EntrySound` plays the sound on every entry or never.

**The map gives nothing away.** A territory is drawn only where you have uncovered the ground, by walking it or from another player's shared map. A territory half explored shows the explored half and fills in as you walk. `HideUnexploredTerritories` turns that off.

**The minimap's name stays on one line**: shrunk to fit the label, and cut short with dots when even the smallest size is too wide.

**Ground borders** show the stretch of border within `BorderRange` of you, along the outside edge only. A territory whose edges add up to more than 100 km draws no border on the ground; it keeps its name on the map. No border is drawn inside dungeons.

</details>

---

![ᛜ V · ANY SHAPE YOU CAN BUILD](https://img.shields.io/badge/V-ANY_SHAPE_YOU_CAN_BUILD-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxTDkgN0w1IDEzTDEgN1oiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2UxY2I4OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

**Circles, squares and rectangles, combined into one territory.**

An L-shaped keep, a road with a market at its end, a ring of towers: one territory with one set of rules. Its protections, PvP, Sanctuary and banner cover all of it, walking from one part into another is not leaving, and the map draws one outline round the whole shape.

| You | It |
|---|---|
| **Territory combine** (a hammer tool) | place it inside the territory to keep, then within 15 seconds inside the one to join into it. Placing in the first one again cancels. |
| **Place → Ground → Combine** in the panel | while editing the territory to keep, **Join into this** beside the other one (click twice) |
| **`terr_combine <into> <from>`** | the same from the console |
| **Move** a part | marks new ground for that one part with the hammer |
| **Split off** | makes a part a territory of its own, with the same rules (click twice) |
| **Remove** | drops a part (click twice) |
| **Add ground with the hammer** · **Add a circle here** | adds a part at each placement until you press **Cancel** · adds one round you |

The territory you combine *into* keeps its name, rules and owner. The other's owner and members become its members, and the other's own name and rules are dropped. The **Ground** list is under **Place** while you edit a territory. `MaxParts` sets how many parts one territory may have; 1 turns combining off.

---

![ᛒ VI · A CONTINENT WITH ITS TOWNS](https://img.shields.io/badge/VI-A_CONTINENT_WITH_ITS_TOWNS-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxVjEzTTMgMUw4IDRMMyA3TDggMTBMMyAxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

**Mark the big land first, then the towns inside it. Each town says only what makes it different.**

| | |
|---|---|
| 🏙️ **Sub-territories** | a territory marked inside another starts as a copy of its settings and **keeps following them**, until you change a setting on the town itself |
| 🔀 **Follows / own** | beside every setting of a sub-territory. Changing a setting makes it the town's own; clicking *own* makes it follow again; **Follow all of …** takes everything back (click twice). |
| 👥 **People follow too** | the continent's members are members of its towns until a town presses **Set its own list** on the Members tab |
| 📍 **Inside** | the row under the name: *Automatic* for a new territory, or **Change** to put one inside another or take it out |
| 👑 **The town rules its own ground** | over everything it sits inside, whatever their sizes and priorities say. Up to eight levels: a continent, a region, a town, a district. |
| 🗑️ **Deleting a continent** | never changes how the towns behave: each keeps its rules and moves up a level. **Delete with everything inside** takes them with it. |

<details>
<summary>📖 <b>Read the saga</b> — what follows, banners on a continent, and how big a territory can be</summary>

**What follows:** every rule, PvP, priority, colour, the owner and members, the Sanctuary numbers, and the entry and exit texts. A sub-territory's name, ground and history are always its own. When the continent changes, so does every town still following that setting.

**Without a link, nothing changes:** a territory with no parent works exactly as territories always have, and two territories that merely overlap still follow "the smaller one governs its ground", replacing their surroundings' rules instead of following them.

**Banners follow the link, not the ground.** Walking into a town gives the town's banner and no goodbye to the continent. Walking out says goodbye to the town and does not announce the continent again, because you never left it. A continent you have not been told about this session, because you logged in inside a town, is announced the first time you step out.

**The minimap** shows the town's name inside the town and the continent's name everywhere else on the continent. Give a continent *Name only* so it does not tint the whole map.

**The panel shows the tree:** the **All** tab lists territories each under the one it sits in, and the **Here** card names the chain you are standing in.

**Size.** `MaxRadius` goes up to 100 km, so a continent can be marked in the game from a few big parts. A territory read from the world's file may have parts up to 100 km each whatever `MaxRadius` says, and a file may hold more parts than `MaxParts` and more territories than `MaxTerritories`; those two only limit what is marked in the game.

</details>

---

![ᚺ VII · CAPTURABLE OUTPOSTS](https://img.shields.io/badge/VII-CAPTURABLE_OUTPOSTS-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxVjEzTTggMVYxM00yIDVMOCA5IiBmaWxsPSJub25lIiBzdHJva2U9IiNlMWNiODgiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

**Mark the ground, and let the realm fight over it. Whoever stands in the circle longest holds it.**

| | |
|---|---|
| 🏴 **An outpost** | a territory with the *Capturable* rule: marked by an admin, or **founded by a player** (below). It may sit inside another territory; nothing can sit inside it. |
| ⚔️ **A side** | a guild (when Guilds is installed) or a player on their own. Anyone can take an outpost and hold it. |
| 🎯 **The circle** | the ground within `CaptureRadius` of the outpost's capture point, measured flat. Someone counts as in it while alive, unless they are an admin in god or ghost mode. |
| 🗡️ **Always a war zone** | PvP is forced on. *Buildings cannot be damaged* and *Keep non-members out too* are always off on an outpost, so the standard can be broken and the circle entered. |
| 🧱 **Nobody builds in the circle** | no piece is placed or removed inside it, the holders included (admins pass while `AdminsBypassProtection` is on). |
| 🤝 **Holders are members** | every rule that lets a member through lets a holder through: building, doors and chests, harvesting. An outpost's Sanctuary effect is for its holders alone. |

| Who is in the circle | What the bar does |
|---|---|
| **one side alone**, with at least `MinAttackers` of its players | it rises, and is full in `CaptureSeconds` seconds |
| **two or more sides** | it is frozen |
| **the side whose bar it is has left** | it drains at twice the speed it filled; another side starts from zero |
| **the bar is full** | that side holds the outpost and its lock begins. The bar is never saved: a restart empties every bar. |

On neutral ground every side in the circle counts the same, the old holders too.

| Holding it | |
|---|---|
| 🪧 **The standard** | with the war-camp kit a held outpost has its standard at the capture point, and while it stands nothing can be taken. **Break it and the outpost is neutral at once:** the holder is cleared, the outpost saved, everyone told. |
| 🛡️ **The shield** | the standard takes no damage while the outpost is held and it is **locked** (`CaptureLockMinutes` minutes after a capture, saved, so a restart does not clear it) or its holders are **away** (fewer than `MinDefendersOnline` of them connected; 0 means always awake). A side none of whose players has connected for `AbandonDays` days has **abandoned** the outpost and loses the shield (0 means never). |
| 🌙 **A grace** | when the last holder logs off, the side still counts as awake for `DefenderGraceMinutes` minutes. It does not help while some holders are online but fewer than `MinDefendersOnline`. |
| 🔓 **Without the kit** | no standard exists, so a held outpost is taken the old way: a bar may only *start* while it is not shielded, defenders in the circle freeze it, and once it is above zero it runs to the end. |

The capture bar shows every player inside the outpost who is taking it, how far the bar has filled, and *Contested* when it is frozen.

![The capture bar rising over an outpost while one side stands in its circle](https://raw.githubusercontent.com/RGlabs84/TerroritySmellatory/v0.7.4/screenshots/04-capture-bar.jpg)

*The capture bar: one side alone in the circle, filling toward taking the outpost*

When the bar is full, that side holds the outpost: everyone is told, its lock begins, and with the war-camp kit its standard goes up at once.

![A player's red standard standing in the middle of a palisade camp just after it was taken](https://raw.githubusercontent.com/RGlabs84/TerroritySmellatory/v0.7.4/screenshots/05-camp-taken.jpg)

*The bar is full: the camp is theirs, their standard goes up in its middle, and the lock begins*

**Hidden outposts.** `terr_scatterhidden` hides ready-made war camps across the whole world, unclaimed, for whoever finds them first; each is raised only when a player first comes near. An admin who builds an Outpost Standard at no cost marks an outpost nobody holds.

![A palisade war camp with two tents standing on levelled ground in the Plains](https://raw.githubusercontent.com/RGlabs84/TerroritySmellatory/v0.7.4/screenshots/06-hidden-camp.jpg)

*A hidden camp in the Plains, raised as a player came near, on ground the server levelled for it*

![The game telling an admin that the outpost just placed is marked and unclaimed](https://raw.githubusercontent.com/RGlabs84/TerroritySmellatory/v0.7.4/screenshots/07-marked-unclaimed.jpg)

*An admin's standard built at no cost marks an outpost nobody holds, and the game says so*

| For admins | |
|---|---|
| **Rules → Capturable outpost → Capturable**, then **Save changes** | makes the territory an outpost. The switch is greyed, with its reason, while the territory has territories inside it or sits inside an outpost. |
| **Set the standard here** · **Standard in the middle** | puts the capture point where you stand (it must be on the outpost's ground), or back in the middle of its first part. Console: `terr_standard <id> [here \| middle]`. |
| **Set holder** · **Clear holder** (click twice) | makes a guild or an online player the holder at once, with a fresh lock, or makes the outpost neutral. Console: `terr_holder <id> <name \| none>`; write `guild:Name` or `player:Name` when a name could be either. |
| `terr_scatterhidden [count] [radius]` | hides unclaimed war camps across the world for players to find (25 by default; needs GuildyMcWarface) |
| `terr_scattered` | where every hidden outpost is, and whether it is still hidden, unclaimed or held |
| `terr_scatterclear` | forgets the hidden ones and takes down those nobody holds |
| `terr_outposts` | every outpost: who holds it, its lock, what is happening there, where its capture point is |

| For players | |
|---|---|
| **Here** | the holder, or *Unheld*; what is happening at the standard; the lock's time left; *Founded by players* |
| **All** | each outpost's holder and, while it is locked, the minutes left |
| **The large map** | an outpost's name carries its holder (or *Unheld*) on a second line; its outline keeps the colour its territory has |
| **The minimap** | the biome label names the outpost with its holder, when both fit on the line |
| **In the circle** | a bar shows who is taking it, how far along, and why it cannot be taken now. A notice says when an outpost is taken, its standard falls, one is raised, or yours is under attack. |

<details>
<summary>📖 <b>Read the saga</b>: founding an outpost, supplies, and what the server decides</summary>

**Founding.** Build the kit's **Outpost Standard** on open ground and the server makes an outpost of `FoundedOutpostRadius` round it, held by your guild or by you alone. It is refused, with the reason and your materials back, when `PlayersMayFound` is off, your side already holds its limit of founded outposts (`MaxFoundedPerGuild` for a guild, `MaxFoundedPerPlayer` for a player without one), the standard is within `MinOutpostDistance` of another outpost's capture point, it stands inside another territory, or the world's territory list is full or read-only. A founded outpost whose standard fell and that nobody has taken for `FoundedNeutralExpiryMinutes` minutes is deleted (0 keeps it); outposts an admin marked are never deleted.

**An admin building at no cost marks, and does not found.** With the game's no-cost mode or Infinity Hammer's *No cost* on, an admin's standard marks an outpost nobody holds, with no limit, no least distance and no expiry, and then comes down: a standard goes up for whoever takes it.

**Hidden outposts.** `terr_scatterhidden` hides ready-made war camps across the whole world, whatever its size. A camp is built, on ground the server levels for it, only when a player first comes within 250 m; until then no player's game knows of it.

**Supplies.** A held outpost with the kit's supply cache is topped up every `SupplyIntervalMinutes` minutes with `SupplyItems` and what the ground adds (`SupplyBiomeItems`); `SupplyEnabled` turns it off. A founded outpost's holders also get its Sanctuary effect inside it: faster regeneration, by `FoundedHealthRegen` (health) and `FoundedStaminaRegen` (stamina).

**The server decides every part of it.** Who holds what, what is shielded, who founded and what is refunded are the server's: a game only asks, or is told. The standard's keys are written by the server alone and put back if a game rewrites them; the territory's record, not the standard, says who holds.

**A guild is one side whatever its members' names.** It is told apart by its number, so a renamed guild keeps its outposts, and a guild and a player are never the same side.

**An admin's save never undoes a capture.** The panel edits the capture point and the rules; the holder, the times and *Founded* are kept as the server has them.

</details>

---

![ᛃ THE LEDGER · WHAT THE DLL SHIPS WITH](https://img.shields.io/badge/THE_LEDGER-WHAT_THE_DLL_SHIPS_WITH-3d3d3d?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNCAyTDEgNUw0IDhNNiA2TDkgOUw2IDEyIiBmaWxsPSJub25lIiBzdHJva2U9IiM5NDk0OTQiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

**Every default and range, read from the code at each build.** The page cannot drift from the DLL.

| Where | Setting | Default | Range |
|---|---|---|---|
| Server | `RequireClientMod` | **on** |  |
| Server | `AdminsBypassProtection` | **on** |  |
| Server | `MineWorldPieces` | **on** |  |
| Server | `MaxRadius` | **600 m** | 5 to 100000 m |
| Server | `MaxTerritories` | **500** | 1 to 5000 |
| Server | `MaxParts` | **16** | 1 to 64 |
| Server | `GuardsPerPart` | **2** | 1 to 8 |
| Server | `MaxGuardsPerTerritory` | **8** | 1 to 32 |
| Server | `GuardCallRadius` | **80 m** | 10 to 400 m |
| Server | `GuardCallCooldown` | **10 s** | 1 to 300 s |
| Server | `GuardLingerSeconds` | **40 s** | 5 to 300 s |
| Server | `AutoCloseDelay` | **10 s** | 1 to 600 s |
| Server | `AutoClosePlayerClearance` | **3 m** | 0 to 30 m |
| Server | `CaptureSeconds` | **300 s** | 30 to 3600 s |
| Server | `CaptureRadius` | **12 m** | 4 to 40 m |
| Server | `CaptureLockMinutes` | **45 min** | 0 to 1440 min |
| Server | `MinDefendersOnline` | **1** | 0 to 10 |
| Server | `AbandonDays` | **7 days** | 0 to 90 days |
| Server | `FriendlyFireBetweenMates` | **off** |  |

<details>
<summary>📜 <b>The whole ledger</b> — all 56 settings: 35 the server's, 21 yours</summary>

🔒 **The server's**

| Where | Setting | Default | Range |
|---|---|---|---|
| Server Sync | `LockConfiguration` | **on** |  |
| Server | `RequireClientMod` | **on** |  |
| Server | `AdminsBypassProtection` | **on** |  |
| Server | `MineWorldPieces` | **on** |  |
| Server | `MaxRadius` | **600 m** | 5 to 100000 m |
| Server | `MaxTerritories` | **500** | 1 to 5000 |
| Server | `MaxParts` | **16** | 1 to 64 |
| Server | `AutoCloseDelay` | **10 s** | 1 to 600 s |
| Server | `AutoClosePlayerClearance` | **3 m** | 0 to 30 m |
| Server | `AutoCloseExcludedPrefabs` | **piece_drawbridge, piece_drawbridge_log, Morkhalla_Drawbridge, wood_window** |  |
| Server | `GuardsPerPart` | **2** | 1 to 8 |
| Server | `MaxGuardsPerTerritory` | **8** | 1 to 32 |
| Server | `GuardCallRadius` | **80 m** | 10 to 400 m |
| Server | `GuardCallCooldown` | **10 s** | 1 to 300 s |
| Server | `GuardLingerSeconds` | **40 s** | 5 to 300 s |
| Server | `FriendlyFireBetweenMates` | **off** |  |
| Server | `CaptureSeconds` | **300 s** | 30 to 3600 s |
| Server | `CaptureRadius` | **12 m** | 4 to 40 m |
| Server | `CaptureLockMinutes` | **45 min** | 0 to 1440 min |
| Server | `MinAttackers` | **1** | 1 to 10 |
| Server | `MinDefendersOnline` | **1** | 0 to 10 |
| Server | `DefenderGraceMinutes` | **15 min** | 0 to 120 min |
| Server | `AbandonDays` | **7 days** | 0 to 90 days |
| Server | `PlayersMayFound` | **on** |  |
| Server | `MaxFoundedPerGuild` | **10** | 0 to 100 |
| Server | `MaxFoundedPerPlayer` | **6** | 0 to 100 |
| Server | `MinOutpostDistance` | **150 m** | 0 to 5000 m |
| Server | `FoundedOutpostRadius` | **30 m** | 10 to 100 m |
| Server | `FoundedNeutralExpiryMinutes` | **30 min** | 0 to 1440 min |
| Server | `FoundedHealthRegen` | **1.25** | 1 to 3 |
| Server | `FoundedStaminaRegen` | **1.25** | 1 to 3 |
| Server | `SupplyEnabled` | **on** |  |
| Server | `SupplyIntervalMinutes` | **30 min** | 1 to 1440 min |
| Server | `SupplyItems` | **Wood:10, Stone:5, Resin:4** |  |
| Server | `SupplyBiomeItems` | **Meadows=RawMeat:2, Honey:1;BlackForest=CopperOre:2, TinOre:2;Swamp=IronScrap:2;Mountain=SilverOre:1, Obsidian:2;Plains=Barley:4, Flax:2;Mistlands=BlackMarble:3, Sap:1;AshLands=FlametalOreNew:1, Grausten:3** |  |

🖥️ **Yours alone**

| Where | Setting | Default | Range |
|---|---|---|---|
| Client | `PanelKey` | **Home** |  |
| Client | `ShowBorders` | **Always** |  |
| Client | `BorderRange` | **60 m** | 10 to 500 m |
| Client | `ShowOnMap` | **on** |  |
| Client | `HideUnexploredTerritories` | **on** |  |
| Client | `EnterLeaveBanners` | **on** |  |
| Client | `EntryBannerStyle` | **Epic** |  |
| Client | `EntrySound` | **FirstEntry** |  |
| Client | `EntryBannerPvPLine` | **on** |  |
| Client | `BannerCooldownSeconds` | **90 s** | 0 to 3600 s |
| Client | `MinimapTerritoryName` | **on** |  |
| Client | `BarrierEffects` | **on** |  |
| Client | `PanelScale` | **1** | 0.7 to 2 |
| Client | `Panel X` | **-1** | -1 to 10000 |
| Client | `Panel Y` | **-1** | -1 to 10000 |
| Client | `CaptureBar X` | **-1** | -1 to 10000 |
| Client | `CaptureBar Y` | **-1** | -1 to 10000 |
| Client | `GuardCallWords` | **guards** |  |
| Infinity Hammer | `WriteHammerTool` | **on** |  |
| Infinity Hammer | `InitialRadius` | **20 m** | 2 to 500 m |
| Debug | `VerboseLogging` | **off** |  |

</details>

---

![ᚠ THE TOOLBOX · QUICK START · KEYS · HOW-TO](https://img.shields.io/badge/THE_TOOLBOX-QUICK_START_%C2%B7_KEYS_%C2%B7_HOW--TO-1b1b1b?style=for-the-badge&labelColor=8b1e1e&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTTMgNUw4IDFNMyA5TDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZThjMzVhIiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

**First ten minutes (admin):** press **Home** → **Rules**: a name, a colour, the rules, and **Guards** → **Place → Pick up the hammer to mark a new territory** → scroll to size it, place it → walk out and back in for the banner → type *guards* in chat.

| Key | | Command | |
|---|---|---|---|
| **Home** | the territory panel | `terr` | open or close the panel |
| **E** on a guard | talk to it | `terr_list` | every territory as a tree, with ids, owners and rules |
| *guards* in chat | call the guards | `terr_here [radius]` | mark a circle round you with the panel's rules |
| **Scroll** (hammer) | resize the territory | `terr_delete <id> [tree]` | delete one; its towns move up a level, or with `tree` go too |
| **Infinity Hammer's shape key** | circle, square or rectangle | `terr_parent <id> <parent id> [follow]` · `terr_parent <id> none` | put a territory inside another or move it, or back to the top level; it follows the new parent only with `follow` |
| | | `terr_combine <into> <from>` | join the second territory into the first |
| | | `terr_world` · `terr_world pvp <on \| off \| choose>` | show the world's PvP rule, or set it: what holds in open country and in every territory that leaves PvP alone |
| | | `terr_outposts` | every outpost: its holder, its lock, what is happening there, its capture point |
| | | `terr_standard <id> [here \| middle]` | put an outpost's capture point where you stand (inside its ground), or back in the middle |
| | | `terr_holder <id> <name \| none>` | make a guild or an online player the holder, or `none` to make it neutral; `guild:Name` or `player:Name` when a name could be either |
| | | `terr_reload` | re-read the territory file after a hand edit |
| | | `terr_whoami` | your player id, and what the server says about you |
| | | `terr_place` · `terr_remove_at` · `terr_edit_at` · `terr_combine_at` | what the hammer tools run |

**Players** have the panel too: **Here** shows where you are, whose land it is (or who holds it, on an outpost) and what applies to you, and **All** lists every territory with its distance.

<details>
<summary>🛠️ <b>Mark a territory (admins)</b></summary>

1. Open the panel (**Home**). On **Rules**, set the name, colour and rules. On **Members**, pick an owner and members from the players online, or add someone offline by player id.
2. Press **Place → Pick up the hammer to mark a new territory**, or choose **Territory** from the hammer's tool menu.
3. The ruler shows the area. Scroll to resize, use Infinity Hammer's shape key for circle, square or rectangle, rotate as you would a piece, and place.

The server checks that you are an admin (its own `adminlist.txt`, never your game's opinion), saves the territory and sends it to everyone. The answer appears in your console, top-left and on the panel.

**No hammer?** Use **Place → Mark a circle here**, or `terr_here <radius>`, for a circle centred on you. Infinity Hammer's tools need devcommands on (Server Devcommands); the panel tells you if they are off.

</details>

<details>
<summary>🩹 <b>Fix a bad placement</b></summary>

Two more hammer tools come with the Territory tool:

- **Territory remove**: place it inside a territory, then place it again on the same one within 6 seconds. The confirmation stops a stray click deleting one.
- **Territory edit**: place it inside a territory to open the panel on it. Change its rules and members and press **Save changes**, or **Move / reshape** to mark new ground with the hammer while keeping its rules (and its guards, who move with it).

</details>

<details>
<summary>🌐 <b>Fix a word, or add your language</b></summary>

What you read in the game (the panel, the maps, the banners, the guards' lines, the capture notices and the server's answers to an admin) is looked up by key in the language the game is set to. English is the original; German, French, Spanish, Portuguese (Brazil), Russian, Polish, Chinese, Korean and Japanese are machine translations built into the mod, and a key a language lacks shows in English. To fix a word or add a language, put a plain JSON file in `BepInEx/config/TerroritySmellatory/Translations/<Language>/` on **your** machine (the folder is the game's own language name: `German`, `French`, `Portuguese_Brazilian`, `Chinese`...), with the keys you want to change, for example `{ "ts_panel_holder_set": "Besitzer festlegen" }`.

`BepInEx/config/TerroritySmellatory/Translations/TEMPLATE-English.json` lists every key and its English text, and is rewritten whenever the English changes. A broken file is skipped with a warning in the log, and a key the mod does not know is ignored. Keep `$1`, `$2` where they are in a sentence: they are filled with names and numbers, and each language may put them in any order. Setting names, the F5 console's commands and what they print, and the log stay in English, and so do the names of the hammer's tools (*Territory*, *Territory edit*).

Words never travel between games: each game words what the server told it in its own language, so two players on different languages read the same facts in their own words.

</details>

<details>
<summary>🌍 <b>Set a whole world's territories from a file</b></summary>

The territory file is plain JSON, so a world-building tool can write it: a continent as one territory of a few big rectangles (its `"parts"`), and every town inside it as a territory of its own with all of its rectangles as parts and `"parent"` set to the continent. A town then needs only what makes it different: every key it leaves out follows the continent.

Write the file to `BepInEx/config/TerroritySmellatory/worlds/<world name>.json` on the server before the world first loads, or replace it and run `terr_reload` on a running one. Members and owners added in the game live in that file too, so replacing it replaces them. Every territory needs a unique positive `"id"`; an unknown key is ignored. For example:

```json
{
  "version": 5, "worldName": "Svartland", "worldUid": 0, "nextId": 4,
  "territories": [
    { "id": 1, "name": "Svartland", "shape": "Rectangle", "x": -28414, "z": 3591, "halfX": 21000, "halfZ": 9000, "yaw": 0,
      "parts": [ { "shape": "Rectangle", "x": -8076, "z": -42619, "halfX": 4000, "halfZ": 3000, "yaw": 0 } ],
      "color": "#3fa9ff", "pvp": "ForcedOff", "enterMessage": "You are in {name}.",
      "flags": [ "BuildProtect", "StructureProtect", "NoMonsterSpawns", "NoRaids", "Announce", "ShowOnMap", "MapNameOnly" ] },
    { "id": 2, "name": "Hrafnborg", "parent": 1, "shape": "Rectangle", "x": -27100, "z": 4200, "halfX": 220, "halfZ": 180, "yaw": 0,
      "parts": [ { "shape": "Rectangle", "x": -26900, "z": 4300, "halfX": 60, "halfZ": 90, "yaw": 0 } ],
      "color": "#c9b458", "enterMessage": "Welcome to {name}.", "flags": { "MapNameOnly": false, "ShowBorder": true } },
    { "id": 3, "name": "Ulfheim", "parent": "Svartland", "shape": "Circle", "x": -25000, "z": 1000, "halfX": 150,
      "pvp": "ForcedOn", "flags": { "BuildProtect": false, "MapNameOnly": false } }
  ]
}
```

Hrafnborg and Ulfheim are sub-territories of Svartland (`"parent"` is the id, or the name when that is unique in the file). Hrafnborg follows Svartland for everything it does not write: the same protections, PvP and owner, but its own colour, its own welcome, an outline on the map (*Name only* off) and a border on the ground. Ulfheim follows it too, apart from the three things it writes: it is a war zone with open building, drawn on the map. A key a sub-territory writes is its own **even if it matches the parent's value today**, so write only what should differ.

**The world's own rule.** Beside `"nextId"`, at the top of the file, `"worldPvp": "ForcedOn"` (or `"ForcedOff"`) sets the PvP rule of open country and of every territory whose own `"pvp"` is absent or `"Unchanged"`; a territory that writes `"pvp": "ForcedOff"` is a safe haven in a war world. Absent means players choose. A file that sets it should say `"version": 7`.

**Outposts in the file.** A territory with the `Capturable` rule is an outpost, and the file keeps its state in ten keys, each written only when set: `"standardX"` and `"standardZ"` (the capture point an admin placed), `"holderGuild"` and `"holderGuildName"`, `"holderPlayer"` and `"holderPlayerName"` (who holds it), `"capturedUtc"` and `"holderSeenUtc"` (UTC ticks: when it was taken, and when a holder was last connected), `"founded"` and `"neutralUtc"`. The server writes all of them except the capture point, so leave the rest to it. An outpost's PvP is read as forced on, the two rules it can never carry (*Buildings cannot be damaged*, *Keep non-members out too*) are cleared, and a file that has outposts should say `"version": 8`.

**How a sub-territory's keys read.** *Absent* means follow the parent. `"flags"` as a **list** of names sets *all* its rules (as a top-level territory's does); as an **object** (`{ "BuildProtect": false, "NoRaids": true }`) it sets just those and follows the rest. `owner` / `ownerName` / `members` are one group: write any of them and the territory has its own people (`"members": []` is its own, empty, list), and so are `healthRegen` … `armorBonus` for the Sanctuary numbers. `pvp`, `priority`, `color`, `enterMessage` and `leaveMessage` are one setting each. A territory with no `"parent"` is read as always: a missing key takes its default. A `"parent"` that is not in the file, a territory inside its own sub-territory, or a chain more than eight levels deep makes the server refuse the file (it says which, and keeps the territories it had). Older files read exactly as before.

**The rule names** (any letter case): `BuildProtect`, `AccessProtect`, `HarvestProtect`, `StructureProtect`, `NoMonsterSpawns`, `RunicBarrier`, `BarrierKeepsOutVisitors`, `NoRaids`, `NoSkillLoss`, `Sanctuary`, `AutoCloseDoors`, `Guards`, `Capturable`, `Announce`, `ShowOnMap`, `MapNameOnly`, `ShowBorder`; `"pvp"` is `Unchanged`, `ForcedOff` or `ForcedOn`. A rule whose prerequisite is off is cleared when the file loads (the barrier needs *No monster spawns*, *Keep non-members out too* needs the barrier, *Name only* needs *Show on the map*), after a sub-territory has taken what it follows, so a barrier it sets itself stands as soon as the territory has, or follows, a no-monster rule.

**Check a file before the server does.** The mod's source comes with a checker that reads a file with the real reader and the server's real rules, and names what the server would take silently (a misspelt key or rule, a missing size, ground cut at 100 km, a rule cleared because its prerequisite is off, a territory inside another with no `"parent"`, a sub-territory that writes what its parent already has): `dotnet tests/bin/Release/net8.0/TerritoryTests.dll --check <file> [--at x,z]... [--tree]`. `--at` names the territory that governs a point; `--tree` prints the nesting.

</details>

<details>
<summary>💾 <b>Where the server keeps territories</b></summary>

Territories are saved per world in `BepInEx/config/TerroritySmellatory/worlds/<world>.json`, with a `.bak` of the previous version beside it. The file is plain, readable JSON: rules are listed by name (`"flags": ["BuildProtect", "NoRaids"]`), a combined territory lists its extra ground under `"parts"`, and a barrier is the names `"RunicBarrier"` and `"BarrierKeepsOutVisitors"` in the same list. Edit it by hand and run `terr_reload`.

If the file cannot be read, the server says exactly where it is broken (line and column) and **refuses to save** until it is fixed, while the territories it already had stay in force. A typo never turns into lost territories. A file written by a newer version of the mod is enforced but never saved over.

</details>

---

![ᚷ MULTIPLAYER · THE SERVER DECIDES, EVERY GAME ENFORCES](https://img.shields.io/badge/MULTIPLAYER-THE_SERVER_DECIDES%2C_EVERY_GAME_ENFORCES-1f4e79?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxTDkgMTNNOSAxTDEgMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iIzgzOWRiNSIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D)

| Run by the server, for everyone | Enforced in each player's own game | Needs it on the server and every player |
|---|---|---|
| saving territories · admin checks · raids · doors closing · posting the guards and answering their calls · every capture: who is in a circle, the bar, the shield, the lock, the standards, the supply caches · handing the territories to QuestyMcTreasureface | building, door and harvest protection · spawns · the runic barrier · PvP · no friendly fire between mates · Sanctuary · banners · the map · ground borders · no building in a capture circle · the capture bar and its notices | everything: the server sends every player the territories, and kicks a player without the mod (`RequireClientMod`) |

> ⚠️ **Versions must match.** The server refuses players on older versions of the mod; update the server and its players together. The floor is 0.7.2: the founding limit became two settings, and an admin on an older game would still end up holding every outpost they place at no cost.

---

![ᛗ COMPATIBILITY · PLAYS WELL WITH OTHERS](https://img.shields.io/badge/COMPATIBILITY-PLAYS_WELL_WITH_OTHERS-2e5e3a?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxM1YxTDkgN005IDEzVjFMMSA3IiBmaWxsPSJub25lIiBzdHJva2U9IiM4Y2E2OTIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

| Mod | |
|---|---|
| **Infinity Hammer** (1.84 or newer) | Admins only, and only to *mark* territories, with Server Devcommands and World Edit Commands as it requires. Without it everything else still works. Its own default tools are kept beside the territory tools. |
| **GuildyMcWarface** (the war-camp kit, 0.2.0 or newer) | Optional. It gives outposts their Outpost Standard, the piece that is raised when an outpost is taken and broken to make it neutral, and a supply cache; a player builds the standard to found an outpost. The two mods talk through the standard's own data and need no reference to each other. Without it outposts are taken without a standard (chapter VII). |
| **Guilds** (Smoothbrain) | Optional. With it a guild is one side and can take and hold outposts, and guild mates never hurt each other; without it every side is one player. Reached by reflection, so it is never a hard dependency. |
| **Groups** (Smoothbrain) | Optional. With it group mates never hurt each other, area blasts included, except on duel ground. Reached by reflection, never a hard dependency. |
| **QuestyMcTreasureface** (0.1.0 or newer) | Optional, on the server. Each territory becomes a quest area named after it, so a territory named after a quest set keeps that set to the givers inside it (below). Reached by reflection, never a hard dependency; its own `quest-sets.json` wins a clash. |
| **Better Continents** | Compatible. Nothing here assumes a world size, heights come from the game's own (Better Continents-patched) terrain, and a joining player gets the territories well after Better Continents' own download. |
| **Servers with RPC whitelists** (such as Wonderland) | A regular player's game receives the territories and sends only a call for the guards; the territory requests come from admins. The connection messages for the guards are `TerroritySmellatory_GuardCall` (up) and `TerroritySmellatory_GuardNotice` (down), and for outposts `TerroritySmellatory_Capture` (down): a whitelist must allow them. |

<details>
<summary>📜 <b>Quest areas</b> — how territories and QuestyMcTreasureface work together</summary>

**Your territories tell QuestyMcTreasureface where its quests belong.** With the quest mod on the server, every territory becomes a quest area named after it: a territory called *Meadowstead* keeps the quest set `meadowstead` to the quest givers standing inside it. Name a territory after a quest set, and that set's people are the ones in your town.

| You | It |
|---|---|
| **run QuestyMcTreasureface 0.1.0 or newer on the server** | the server hands it every territory, named after the territory (*The Nook* is the set `the-nook`), each part as a circle big enough to hold it. Nothing to set up. |
| **name a territory after a quest set** | that set is offered only by the givers inside it. Rename or remove the territory and the set is open again: every giver of its job offers it, wherever they stand. |
| **keep a `quest-sets.json`** | it wins: a set the file maps keeps the file's towns and areas. |
| **do not run the quest mod** | nothing changes, and one line in the log says so. |

🔹 **The server alone makes the call.** Players need nothing new, and a 0.7.2 player can join a 0.7.3 server: the ServerSync floor stays 0.7.2. 🔹 **Neither mod needs the other.** The quest mod is found by name when the world loads. 🔹 **Territories that are not quest towns change nothing:** the quest mod ignores a set no quest uses. 🔹 **A quest giver placed with the quest mod's own `quest_bind`** keeps the town it was bound with in QuestyMcTreasureface 0.1.0; a territory places the quest mod's other people (Peons & Peasants townsfolk, for one).

</details>

Valheim 1.0, pure BepInEx, no Jotunn.

---

![ᛚ SETTINGS · BEPINEX CONFIG](https://img.shields.io/badge/SETTINGS-BEPINEX_CONFIG-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZDdiYzc4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B)

All safe to leave alone. `BepInEx/config/wubarrk.terroritysmellatory.cfg`, or Configuration Manager in game if you run it. Every default and range is in the Ledger above.

<details>
<summary>🔒 <b>Server-synced</b> — set on the server, locked for everyone else</summary>

| Section | Setting | What it does |
|---|---|---|
| 0 - Server Sync | `LockConfiguration` | only admins change synced settings |
| 1 - Server | `RequireClientMod` | kick players without the mod. Protections run in each player's game, so a player without it is not bound by them. |
| 1 - Server | `AdminsBypassProtection` | admins are never stopped by territory protections |
| 1 - Server | `MineWorldPieces` | world pieces no player built can be mined inside *Buildings cannot be damaged*, as *Harvesting* allows. Turn it off where towns are baked into the world. |
| 1 - Server | `MaxRadius` | the largest radius or half-width a placement may have (up to 100 km) |
| 1 - Server | `MaxTerritories` | territories per world |
| 1 - Server | `MaxParts` | the most parts one territory may have (1 turns combining off) |
| 1 - Server | `AutoCloseDelay` | seconds a door may stay open before *Doors close by themselves* shuts it |
| 1 - Server | `AutoClosePlayerClearance` | no door closes while a player is this close to it (0 turns the check off) |
| 1 - Server | `AutoCloseExcludedPrefabs` | doors never closed by themselves: the drawbridges and window shutters; add a modded door here to leave it open |
| 1 - Server | `GuardsPerPart` | guards posted in each part of a territory with *Guards* |
| 1 - Server | `MaxGuardsPerTerritory` | the most guards in one territory, however many parts it has |
| 1 - Server | `GuardCallRadius` | how near a posted guard must be to answer a call before one appears beside the caller instead |
| 1 - Server | `GuardCallCooldown` | seconds before the same player can call the guards again |
| 1 - Server | `GuardLingerSeconds` | how long a guard who appeared for a call stays after the fight |
| 1 - Server | `FriendlyFireBetweenMates` | off (default): group and guild mates never hurt each other, area blasts included, except on duel ground. On: mates are left to Groups' and Guilds' own settings |
| 1 - Server | `CaptureSeconds` | seconds one side alone in an outpost's circle needs to take it; it drains at twice this speed once they leave. Never saved: a restart empties every bar. |
| 1 - Server | `CaptureRadius` | metres from an outpost's capture point within which a living player counts as in the circle. Nobody builds or removes pieces inside it. |
| 1 - Server | `CaptureLockMinutes` | minutes after a capture during which the standard takes no damage and nobody can start taking it back; saved with the outpost (0 turns the lock off) |
| 1 - Server | `MinAttackers` | players of one side that must stand in the circle together for its bar to rise |
| 1 - Server | `MinDefendersOnline` | holders that must be connected for the outpost to be open to attack; with fewer the standard takes no damage (0 = always open) |
| 1 - Server | `DefenderGraceMinutes` | minutes after the last holder logs off that the side still counts as awake (0 = no grace) |
| 1 - Server | `AbandonDays` | days without any holder connecting after which the outpost is open to attack even with nobody online (0 = never) |
| 1 - Server | `PlayersMayFound` | players may found outposts by building the kit's standard; off, such a standard is refused and its materials returned |
| 1 - Server | `MaxFoundedPerGuild` · `MaxFoundedPerPlayer` | founded outposts one guild, and one player without a guild, may hold at once (0 stops them founding) |
| 1 - Server | `MinOutpostDistance` | the least distance between a new founded outpost's standard and any other outpost's capture point |
| 1 - Server | `FoundedOutpostRadius` | the radius of the ground a founded outpost covers round its standard |
| 1 - Server | `FoundedNeutralExpiryMinutes` | minutes a founded outpost may stay neutral before the server deletes it (0 keeps it; outposts an admin marked are never deleted) |
| 1 - Server | `FoundedHealthRegen` · `FoundedStaminaRegen` | the regeneration multipliers a founded outpost's holders get inside it (1 = vanilla) |
| 1 - Server | `SupplyEnabled` | the server tops up a held outpost's supply cache on a timer |
| 1 - Server | `SupplyIntervalMinutes` | minutes between top-ups |
| 1 - Server | `SupplyItems` | what every cache gets at each top-up, as `Prefab:count` separated by commas; an entry the server cannot read is skipped |
| 1 - Server | `SupplyBiomeItems` | what the ground an outpost stands on adds, as `Biome=list` pairs separated by semicolons; a biome left out adds nothing |

</details>

<details>
<summary>🖥️ <b>Local to your game</b> — yours alone</summary>

| Section | Settings |
|---|---|
| **2 - Client** | `PanelKey` · `ShowBorders` (Off, PanelOnly, PanelOrBuilding, Always) · `BorderRange` · `ShowOnMap` · `HideUnexploredTerritories` · `EnterLeaveBanners` · `EntryBannerStyle` (Epic, Simple) · `EntrySound` (FirstEntry, EveryEntry, Off) · `EntryBannerPvPLine` · `BannerCooldownSeconds` · `MinimapTerritoryName` · `BarrierEffects` · `PanelScale` · `Panel X` · `Panel Y` (where the panel opens, in pixels; -1 centres it; written when you let go of the panel after dragging it) · `CaptureBar X` · `CaptureBar Y` (where the capture bar sits; -1 is the default) · `GuardCallWords` (empty never calls) |
| **3 - Infinity Hammer** | `WriteHammerTool` (keeps the hammer's tool file; delete its first line to take it over yourself) · `InitialRadius` (the Territory tool's starting size) |
| **9 - Debug** | `VerboseLogging` |

</details>

---

![ᛟ CREDITS · THANK YOU](https://img.shields.io/badge/CREDITS-THANK_YOU-1b1b1b?style=for-the-badge&labelColor=c9a227&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxM0w4IDZMNSAyTDIgNkw4IDEzIiBmaWxsPSJub25lIiBzdHJva2U9IiMxYjFiMWIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D)

**Needs:** [BepInExPack Valheim](https://valheim.thunderstore.io/package/denikson/BepInExPack_Valheim/) `5.4.2360` · [JsonDotNET](https://valheim.thunderstore.io/package/ValheimModding/JsonDotNET/) `13.0.4` · ServerSync is compiled in. **Admins:** [Infinity Hammer](https://valheim.thunderstore.io/package/JereKuusela/Infinity_Hammer/). **Optional:** GuildyMcWarface 0.2.0 (the war-camp kit: outpost standards), Smoothbrain's Guilds (guild sides) and QuestyMcTreasureface 0.1.0 (territories as quest areas, on the server).

- Inspired by HanonHeim's *BaseTerritory*.
- The guards are ported from ValtimaOnline's town guards; the panel wears Wubarrk's shared VikingOS frame.

*Made by Wubarrk. Bug reports welcome on [Discord](https://discord.com/invite/GTTCnGS6Ym).* **License:** MIT: keep the copyright notice. Full text in `LICENSE.md`.

<details>
<summary>ᛟ <b>The runes on this page</b> — every banner is sealed with one</summary>

| Rune | Means | Seals |
|---|---|---|
| ![ᛏ Tiwaz](https://img.shields.io/badge/-TIWAZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxM1YxTTEgNUw1IDFMOSA1IiBmaWxsPSJub25lIiBzdHJva2U9IiNlMWNiODgiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | Tyr, law and justice | the name: Tyr, law and the held line |
| ![ᛟ Othala](https://img.shields.io/badge/-OTHALA-8b1e1e?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxM0w4IDZMNSAyTDIgNkw4IDEzIiBmaWxsPSJub25lIiBzdHJva2U9IiNiZjgzODMiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | the homestead, heritage | the credits |
| ![ᚾ Nauthiz](https://img.shields.io/badge/-NAUTHIZ-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxVjEzTTIgNUw4IDkiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2Q3YmM3OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | need, what must be | what you need to know first |
| ![ᛉ Algiz](https://img.shields.io/badge/-ALGIZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxM1YxTTUgNkwxIDJNNSA2TDkgMiIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | the elk, protection | the runic barrier |
| ![ᛇ Eihwaz](https://img.shields.io/badge/-EIHWAZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxVjEzTTUgMUw4IDRNNSAxM0wyIDEwIiBmaWxsPSJub25lIiBzdHJva2U9IiNlMWNiODgiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | the yew, endurance |  |
| ![ᛊ Sowilo](https://img.shields.io/badge/-SOWILO-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNyAxTDIgNkw4IDhMMyAxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | the sun, victory | the guards |
| ![ᚨ Ansuz](https://img.shields.io/badge/-ANSUZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTTMgMUw4IDVNMyA1TDggOSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | Odin's word, a message | banners, map and borders |
| ![ᛜ Ingwaz](https://img.shields.io/badge/-INGWAZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNSAxTDkgN0w1IDEzTDEgN1oiIGZpbGw9Im5vbmUiIHN0cm9rZT0iI2UxY2I4OCIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | the seed, a thing complete | a continent and its towns |
| ![ᛒ Berkano](https://img.shields.io/badge/-BERKANO-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxVjEzTTMgMUw4IDRMMyA3TDggMTBMMyAxMyIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZTFjYjg4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | the birch, growth |  |
| ![ᚺ Hagalaz](https://img.shields.io/badge/-HAGALAZ-c9a227?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMiAxVjEzTTggMVYxM00yIDVMOCA5IiBmaWxsPSJub25lIiBzdHJva2U9IiNlMWNiODgiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | hail, the storm | capturable outposts |
| ![ᛃ Jera](https://img.shields.io/badge/-JERA-3d3d3d?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNNCAyTDEgNUw0IDhNNiA2TDkgOUw2IDEyIiBmaWxsPSJub25lIiBzdHJva2U9IiM5NDk0OTQiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | the harvest, the year's reckoning | the ledger of defaults |
| ![ᚠ Fehu](https://img.shields.io/badge/-FEHU-1b1b1b?style=for-the-badge&labelColor=8b1e1e&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTTMgNUw4IDFNMyA5TDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZThjMzVhIiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | cattle, wealth earned | the toolbox |
| ![ᚷ Gebo](https://img.shields.io/badge/-GEBO-1f4e79?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxTDkgMTNNOSAxTDEgMTMiIGZpbGw9Im5vbmUiIHN0cm9rZT0iIzgzOWRiNSIgc3Ryb2tlLXdpZHRoPSIyLjQiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCIvPjwvc3ZnPg%3D%3D) | the gift, give and take | multiplayer |
| ![ᛗ Mannaz](https://img.shields.io/badge/-MANNAZ-2e5e3a?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMSAxM1YxTDkgN005IDEzVjFMMSA3IiBmaWxsPSJub25lIiBzdHJva2U9IiM4Y2E2OTIiIHN0cm9rZS13aWR0aD0iMi40IiBzdHJva2UtbGluZWNhcD0icm91bmQiIHN0cm9rZS1saW5lam9pbj0icm91bmQiLz48L3N2Zz4%3D) | humankind, the folk | other mods |
| ![ᛚ Laguz](https://img.shields.io/badge/-LAGUZ-b8860b?style=for-the-badge&labelColor=1b1b1b&logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9Ii0xIC0xIDEyIDE2Ij48cGF0aCBkPSJNMyAxM1YxTDggNSIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjZDdiYzc4IiBzdHJva2Utd2lkdGg9IjIuNCIgc3Ryb2tlLWxpbmVjYXA9InJvdW5kIiBzdHJva2UtbGluZWpvaW49InJvdW5kIi8%2BPC9zdmc%2B) | water, the flow | the settings |

</details>
