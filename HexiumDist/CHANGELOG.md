# Changelog

## 0.6.0

**A PvP rule for the whole world.**

- **New: World PvP** (panel → All, admins; or `terr_world pvp <on | off | choose>`). It is the rule of open country and of every territory set to *Players choose*: *Forced on* makes the whole world a war zone, *Forced off* a safe one, *Players choose* is as before. The inventory's PvP toggle locks while a rule holds, and each player's own choice returns when none does.
- **A territory that forces PvP keeps its own rule.** In a world set to *Forced on*, a town set to *Forced off* is a safe haven; in a world set to *Forced off*, a territory set to *Forced on* is an arena. Sub-territories follow their parent first, and the world only when the parent sets no rule.
- **A territory set to *Players choose* no longer means "the player's own toggle" in a world with a rule.** It leaves the world's rule in force, so a base that only protects building is not a safe haven by accident. With no world rule, nothing changes.
- The banner's PvP notch and line show the rule in force on a territory, the world's included. The Here tab, `terr_whoami` and `terr_world` say what holds where you stand.
- Saved in the world's territory file as `"worldPvp"` beside `"nextId"` (file version 7; left out when unset, so a world without a rule is written as before). A hand edit takes `"ForcedOn"`, `"ForcedOff"` or `"Unchanged"`; `terr_reload` applies it.
- **Everyone updates together: the ServerSync floor is now 0.6.0.** Each player's own game holds that player's PvP, and a 0.5.x game would not know the world's rule. A server rolled back to 0.5.x enforces the territories but not the world's rule, and does not save over the file.

## 0.5.2

**Guards no longer go missing when a post lands in the water.**

- A territory drawn over a harbour or a lake can have its ring of guard posts in the water. Until now the server posted nobody there (the log said "would stand under water ... no guard there"). Now that guard stands on the **nearest dry ground inside the same part**, still facing out from the middle, at least 2 m from the territory's other guards. Only when the whole part has no dry ground free does the post stay empty, as before.
- The server logs it once: "post N would stand under water at (x, z): it stands on dry ground at (x, z) instead, D m off".
- Posts already on dry ground do not move: no guard you have now is taken away or re-posted.
- The package now ships `plugins/TerroritySmellatory.pdb`, so an error in a player's log shows file and line numbers. The build no longer records the builder's folders in either file.
- Plays with 0.5.0 and 0.5.1 (ServerSync floor unchanged at 0.5.0). Only the server decides where guards stand, so updating the server is enough; players can update when they like.

## 0.5.1

**Mining inside protected territories, and no border in dungeons.**

- **World pieces can be mined again** inside a territory where *Buildings cannot be damaged*. Pieces no player built - dvergr black marble, Ashlands grausten, ruins, anything baked into the world - take a pickaxe or axe hit. Who may mine follows the territory's *Harvesting* rule: everyone with it off, the owner and members with it on. Everything a player built stays protected as before, and creatures, fire and other weapons still do nothing.
- New server setting `MineWorldPieces` (on). Turn it off on a server whose towns are baked into the world: their pieces have no builder and count as world pieces.
- Ore veins and rocks (copper, tin, silver, blacks7ar's OreMines nodes) were never stopped by the rule.
- **The ground border is no longer drawn inside dungeons.** Its line landed on the dungeon's floor and walls and cut through modded mines.
- Plays with 0.5.0 (ServerSync floor unchanged). A hit on a world piece is judged by the game that owns that piece, so it lands only once that player has 0.5.1 too.

## 0.5.0

**Territory guards.** Ported from ValtimaOnline's town guards.

- **New rule: Guards** (panel → Rules → World, off by default; no existing territory gains it). The server posts guards in a ring round the middle of each part of the territory, facing out: `GuardsPerPart` (2) a part, at most `MaxGuardsPerTerritory` (8). They hold their post, fight any monster that comes into their sight and walk back afterwards. A floor built over a post is found by the first game that wakes the guard, so nobody is shut under a hall.
- **Call them.** Type *guards* in chat inside a territory with guards (a whole word, any case; the client setting `GuardCallWords` chooses the words). If a monster that is after somebody is within 40 m, the nearest guard of that territory within `GuardCallRadius` (80 m) runs to fight it; with none that close, a guard appears beside you and leaves `GuardLingerSeconds` (40 s) after the fight. The server decides every call and holds each player to `GuardCallCooldown` (10 s). The answer shows top-left.
- **The guards** are ValtimaOnline's Meshy town guards - a man's and a woman's look - carrying the game's iron atgeir, swung two-handed. The bodies are **embedded in the DLL** (a 12 MB guards-only bundle): nothing else to install. They cannot be hurt, never attack players or buildings, drop nothing, pass the runic barrier and are not counted as monsters by the spawn rules. Press E on one to talk.
- Moving or reshaping a territory moves its guards; switching the rule off or deleting the territory takes them away. While the territory file cannot be read, the server takes no guard away.
- **Every player and the server need 0.5.0** (ServerSync floor 0.5.0): a 0.4.x admin's panel would strip the new rule, and a 0.4.x game has no guards to show.
- The territory file is now **version 6** (one new rule name, `Guards`); a 0.4.x server rolled back to will not save over it. Older files load as before.
- New settings: `GuardsPerPart`, `MaxGuardsPerTerritory`, `GuardCallRadius`, `GuardCallCooldown`, `GuardLingerSeconds` (server-synced), `GuardCallWords` (client).
- Two new connection messages, `TerroritySmellatory_GuardCall` (a player's call, up) and `TerroritySmellatory_GuardNotice` (the answer, down). A server with an RPC whitelist must allow them.
- Verified: 0 warnings; `refcheck` OK on the client and the dedicated server against Valheim 1.0.21 (58 Harmony targets); 8,392 off-game checks including 6 new guard groups. Not yet seen in a world.

## 0.4.4

**One store page for every store.**

- The store page was rewritten in the new layout and is now the same on every store; the website link now goes to https://ravenirongames.com/.
- No change to the mod: `TerroritySmellatory.dll` is the same file as in 0.4.3.

## 0.4.3

**Rebuilt and checked against Valheim 1.0.21 (network 41).**

- No change in behaviour. Nothing 1.0.21 changed touches the territory rules, the map fog, the banners or the Infinity Hammer tools.
- Website link moved to https://www.rossgilsonlabs.dev.
- Now requires BepInExPack Valheim 5.4.2360.
- ServerSync floor remains 0.4.0 (servers and clients on 0.4.0 to 0.4.3 play together).

## 0.4.2

**Infinity Hammer default tools coexistence fix.**

- **Default Infinity Hammer tools are preserved alongside TerroritySmellatory's tools.** On clean installs or fresh profiles with Infinity Hammer, TerroritySmellatory's custom tool file (`infinity_tools_terroritysmellatory.yaml`) was matched by Infinity Hammer's `infinity_tools*.yaml` wildcard search. Because Infinity Hammer only auto-generates its default `infinity_tools.yaml` (pipettes, hoe tools) when 0 tools are found across all matching files, TerroritySmellatory's 4 territory tools caused Infinity Hammer to skip creating its default tools, leaving the Hoe without terrain tools or the Remove tool, and the Hammer without pipettes.
- **Automatic bootstrapping:** When writing its tools file, TerroritySmellatory now ensures `infinity_tools.yaml` exists (checking `BepInEx/config/infinity_tools.yaml` and `BepInEx/config/tools/infinity_tools.yaml`). If missing or empty, it bootstraps the file using Infinity Hammer's `ToolManager.CreateFile()` via reflection, with a built-in fallback to the full standard 17-tool Infinity Hammer template (Hammer pipettes and all 14 Hoe tools: Level, Raise, Pave, Grass, Dirt, Cultivate, DarkGrass, PatchyGrass, MossyPaving, DarkPaving, Reset, Slope, Remove, Tame).
- **Zero network/protocol change:** Pure client-side tool integration fix; ServerSync floor remains 0.4.0 (servers on 0.4.0/0.4.1 and clients on 0.4.2 play together seamlessly).

## 0.4.1

**The map keeps its fog, and the minimap name keeps to one line.**

- **Territories are drawn on the map only over ground you have uncovered.** The fill, the border and the name of a territory used to show over the whole map, so a territory in a part of the world you had never seen drew a coloured shape over fog, and gave away where it was. Now the large map and the minimap draw a territory only where the fog has been cleared: by walking the ground, or from another player's shared map (the game's own rule for what counts as explored). A territory half explored shows the explored half; as you walk, it fills in with the map. A territory's **name** shows only while the point it sits on has been uncovered. It is clipped cell by cell against the same cells the fog covers, so the edge of a territory and the edge of the fog line up. The new client setting `[2 - Client] HideUnexploredTerritories` (on by default) turns it off, to draw territories over the whole map as before.
- **The minimap's territory name stays on one line.** The name that replaces the biome name above the minimap used to be set to 80% when it was too wide and left to wrap, and a long name wrapped into lines that drew on top of each other. It is now never wrapped: it is shrunk in steps until it fits the label, down to 55% of the label's own size, and below that it is cut short with dots (*A Carrot Field in Britain 2* fits at 75%; a name too long for any size ends in `...`). The label's own width decides, whatever skin or frame another mod draws around the minimap.
- Nothing changes on the wire, in the territory file, or in what any rule does: this is how your own game draws its map and label. **The server needs no update to match** - 0.4.0 and 0.4.1 play together - though a mod list that pins the exact version (a whitelist of file hashes, such as AzuAntiCheat's) must carry the new file.
- Under the hood: the game keeps what you have uncovered as two bit sets, and the mod keeps one alpha texture of it (one byte a cell, the same size as the game's own map texture, 4 MB at the usual 2048 x 2048), brought up to date from small hooks on the methods that uncover a cell, and put under a UI mask over the territory graphics, lined up with the map picture by the same window the picture uses. A map that is closed costs nothing; an open one costs one small copy and upload about every two seconds while you walk new ground, and a few milliseconds once when a map is loaded.
- Verified: builds against Valheim 1.0.17 with 0 warnings; every game reference and all 48 Harmony targets resolve on both the client and the dedicated server; 7,329 off-game checks, including the copy of the explored cells (random sets, every texture size, the changed-cell box, box by box against a full copy) and the name fitting (shrinking, cutting, never wider than the room, over thousands of random names). In a game client with a graphics device: a real canvas rendered through the same clip draws white exactly on the covered cells (with the clip off as a control, with a zoomed window onto the mask, and inside the map's own rectangular clip); in a world the mask matches the game's own explored cells cell for cell, as first built and after the player was put down on new ground three times; and the minimap's real label shows names from 7 to 94 characters on one line within its width, where the 0.4.0 way wrapped the longest to 4 lines. The whole automated run (a headless dedicated server and a player, 183 checks) passes. Not yet seen by a person in a world: the clip on the real map while walking, and the name beside a skinned minimap frame.

## 0.4.0

**Sub-territories.** A territory marked inside another is now its **sub-territory**: it starts as a copy of the big one's settings, goes on following them, and can differ in as many settings as you like. A continent with its towns inside it needs each town to say only what makes it different, and a change to the continent reaches every town that follows it.

- **Inside**, a new row under the name on the panel's **Rules** tab. A new territory's says *Automatic*: it becomes a sub-territory of whatever governs the middle of the ground you mark, or stays top level in open country. An existing territory can be put inside another, or taken out, on the same row.
- **Follows / own** beside every setting of a sub-territory: the rules, PvP, priority, colour, the entry and exit texts, the Sanctuary numbers, and the owner and members. A setting that follows shows the parent's value and changes when the parent's does. Changing a setting on the sub-territory makes that one its own and leaves the rest following; click *own* to make it follow again, or **Follow all** to take everything back. A territory's name, ground and history are never followed.
- **The panel shows the nesting.** The **All** tab lists the territories as a tree, each under the one it sits in; the **Here** card names the chain (*Inside: Hrafnborg > Svartland*); *Join into this* is greyed, with the reason, for a territory and one inside it. The PvP buttons and the colour chips share the room their row has, so the new column fits beside them (drawn in a test window over the main menu and checked by eye at text scales 0.7, 1.0 and 1.5; at scale 2.0 on a screen only 1024 pixels wide the PvP row is wider than the panel).
- **The continent's members are members of its towns** until a town sets its own people, so adding someone to a continent adds them to every town that follows its members.
- **A sub-territory governs its own ground over everything it sits inside**, whatever their sizes and priorities say, and sub-territories can have sub-territories (up to eight levels: a continent, a region, a town, a district...).
- **Taking a territory away never changes how the ones inside it behave.** Delete a continent and each town keeps the rules it had and moves up a level (the answer says so); `terr_delete <id> tree`, and the panel's **Delete with everything inside** button, delete them with it (the plain Delete button then says what happens to the ones inside). Combining a territory with one inside it is refused; combining one that has sub-territories moves them under the one that stays.
- **Banners follow the link, not the ground.** Walking out of a town onto the continent it belongs to says goodbye to the town and never announces the continent again, even where the town's middle lies outside the continent's ground (a harbour town reaching out to sea).
- **A PvP notch on the entry banner**: a small gem on the banner's lower braid, **green where PvP is forced off, red where it is forced on**, and none where players keep their own choice. The Simple banner style, the goodbye and the fallback line show the same state as one coloured line (the game's own "Friendly fire enabled" in red, "Friendly fire disabled" in green), and a forced zone names its state on every entry, not only when your own setting changed.
- Console: `terr_list` prints the territories as a tree, each sub-territory under the one it sits in with what it sets itself; `terr_parent <id> <parent id | none> [follow]` puts a territory inside another, moves it to a different parent or back to the top level (it keeps what it shows, and follows the new parent only with `follow`; the panel's Inside row does the same); `terr_delete <id> [tree]`; `terr_whoami` names what you are standing in and what it is inside.
- **The territory file is version 5**, with one new optional key: `"parent"`, the id (or the name) of the territory a territory is inside. A sub-territory's entry holds only what it sets: every key it leaves out follows the parent, `"flags"` as a list sets all its rules and as an object (`{ "BuildProtect": false }`) sets just those, and it is written back that way. A territory without a parent, and every file from 0.1.x to 0.3.x, is read and written exactly as before. A parent that is not in the file, a territory inside its own sub-territory, or a chain over eight levels makes the server refuse the file and keep the territories it had, saying which. The README has a worked example, and the mod's tests include a checker that reads a world file with the real reader and names what the server would take silently (including towns that lie inside a continent but are not linked to it).
- **A big territory list can no longer stall a player's connection.** Steam refuses a message over 512 KiB and then keeps retrying it, which drops the player; the list goes to each player as one message only while it is small (under 64 KiB: the largest real world so far, 84 territories with all their parts, is 29 KB), and above that in pieces of up to 64 KiB on the same channel, one piece a frame, while the player's connection has room (the way Better Continents sends a world's maps). The player's game puts the pieces back together in order, checks them, and ignores a list that stops coming.
- Under the hood: the server keeps, saves and sends only what each territory sets itself, and every game fills in what a sub-territory follows with the same code the server runs (so a continent's member list is not copied into every town on the wire); the rules themselves are unchanged. A record on the wire now carries the parent and the follow marks (record version 3; the protocol is still 2), and the server knows one new request, delete-with-everything-inside.
- The server and every player need 0.4.0: every game decides for itself which territory governs a spot, and a 0.3.x admin who saved a sub-territory's rules would silently cut it loose from its parent. **A world with sub-territories cannot be rolled back to 0.3.x**: a 0.3.x server does not understand the links, so it reads each sub-territory as a top-level territory with the defaults for everything it follows, and a town that follows only some of its rules (written as a `"flags"` object) makes 0.3.2 refuse the whole file, so nothing is enforced. It will not save over the file (a newer version's), so going back to 0.4.0 finds it intact.
- Verified: builds against Valheim 1.0.17 with 0 warnings; every game reference and all 43 Harmony targets resolve on both the client and the dedicated server; 5,656 off-game checks, including sub-territory resolution through three levels, the file's every shape of a sub-territory, removal and combining, and the banner by link; the dedicated server boots on a world file with sub-territories and passes its own file self-check; the automated run with a headless dedicated server and a headless player passes 181 checks, including marking a land and a town inside it through the panel's draft, editing the land and watching the town follow, the file's keys, deleting the land, deleting and combining with sub-territories, and the notch on both banners. Not yet seen by a person in a world: the panel (it has been drawn and photographed in a test window, not used), the notch (checked by its pixels and its place on the banner, not by eye), and the nested barrier in a running game.

## 0.3.2

**Territories inside territories.** A continent with its towns inside it, or a kingdom with a market, now behaves as one picture: the town runs by its own rules, announces itself once, and no longer drags the big territory's banner or barrier along with it. Nothing about how you mark a nested territory changes: draw the big one, then draw the small ones inside it, and the smaller governs its own ground, as it always did.

- **Leaving a town no longer announces the continent again.** Walking out of a territory that is drawn inside a bigger one says goodbye to the small one ("Leaving Britain") and nothing more: you never left the big one. Before, every exit from a town could throw the big territory's full banner on screen again. Walking in was already right (the town's banner, no goodbye to the continent). A territory you have not yet been told about this session, because you logged in inside a town, is still announced the first time you step out of it.
- **The runic barrier holds the ground its territory governs.** A town drawn inside a barrier territory is no longer sealed in with it. A visitor who logs in inside a public town, or arrives by portal, is no longer set down at the continent's far edge, and an arena town inside a monster-free kingdom keeps its monsters. A thing in the town that walks out into the barrier's ground is held at the town's edge, as it would be at the outer edge. A thing found in the ground the barrier governs is still taken out by the nearest way out of the outer edge, never into the town.
- **Name only**, a new setting under *Show on the map*: the large map and the minimap show just the territory's name (and the minimap's biome label shows it while you are inside), with no outline and no tint. For a continent or a region, which would otherwise wash the whole map in one colour. Off by default, and in no territory you already have.
- **Continent-sized territories.** `[1 - Server] MaxRadius` can now be set up to 100 km (it stopped at 5 km), so a continent can be marked in the game from a few parts. A territory read from the world's file may have parts up to 100 km each whatever `MaxRadius` says, and a file is never cut down to `MaxParts` or `MaxTerritories`, which only limit what is placed in the game. Borders are not drawn on the ground for a territory whose edges add up to more than 100 km; it keeps its name on the map.
- **Setting a world's territories from a file.** The README now says how: a world-building tool writes the territory file (a continent as one territory of a few big parts, each town inside it a territory of its own, with all its rectangles as parts), and `terr_reload` picks it up.
- The territory file is now version 4: one more rule name, `"MapNameOnly"`, in the usual `"flags"` list. A version 3, 2 or 1 file loads unchanged. A server rolled back to 0.3.1 or earlier will not save over a version 4 file, because it would drop the name and the continent would be tinted again, so its territories are enforced as loaded and the file is left alone until 0.3.2 runs again.
- Fixed: the comment on *Buildings cannot be damaged* in the mod's source still said only creatures and non-members were stopped. It has said "no hit harms them, whoever lands it" since 0.1.1, which is what the panel says and the mod does.
- The server and every player need 0.3.2. The barrier is enforced in each player's own game, so a 0.3.1 game would still seal a town in with its kingdom, and a 0.3.1 admin's panel does not know *Name only* and would switch it off in any territory it saved a change to.
- Verified: builds against Valheim 1.0.17 with 0 warnings; every game reference and all 43 Harmony targets resolve on both the client and the dedicated server; 4,964 off-game checks, including a world file of two continents and 150 towns (one of 23 parts) read, held, governed and sent the way the server does, and the example file in this README read by a test. The three new behaviours each go red when their change is taken out. A headless dedicated server loads the 152-territory file ("Loaded 152 territories") and boots clean with Better Continents. The automated run with a headless dedicated server and a headless player passes 147 checks, with none failed, as 0.3.1 did: the runic barrier still holds, flares and lets members through. Not yet seen in a running game: the nested barrier (a player's own game enforces it, which the off-game checks and a dedicated server cannot run), the name-only map label, and the banner sequence on a real walk out of a town.

## 0.3.1

**Doors that close themselves.** A territory can now shut the doors and gates that get left open in it.

- **Doors close by themselves**, a new rule on the panel's **Rules** tab, in the **World** group. Off by default, and off in every territory you already have. A door or gate left open inside a territory with the rule shuts after 10 seconds, unless a player is within 3 metres of it; then it waits, and closes as soon as they step away. Nobody has a door shut in their face.
- It is about the door, not who opened it: members' doors close too. Drawbridges and window shutters are left alone, and so are doors that need a key and one-way dungeon doors. Where territories overlap, the one that governs the door's spot decides, as for every other rule: a market inside a kingdom keeps its own doors as the market says.
- The server does the closing, so every player sees the door close and nothing has to be installed differently. A door far from every player is looked at once someone comes near, and its ten seconds start then. Press Use on a door in the moment it is being closed and the press is dropped for under a second; press again.
- `[1 - Server] AutoCloseDelay` (10, from 1 to 600 seconds), `AutoClosePlayerClearance` (3 metres, 0 turns it off) and `AutoCloseExcludedPrefabs` (the drawbridges and window shutters, plus any modded door you want left open). The panel and `terr_list` quote the delay.
- The territory file stays version 3: the rule is one more name, `"AutoCloseDoors"`, in the usual `"flags"` list. A 0.3.0 file loads unchanged, and gains no door closer.

**The runic barrier now flares.** In 0.3.0 the barrier held monsters out, but its shield never showed: the effect failed to build its texture and switched itself off. It is rebuilt on the same rendering as the Njord mod's runes:
- the blue hex-cell shield wall with carved runes;
- a white-hot flash where something strikes, and a ripple spreading out;
- a burst of glowing runes rising from the impact and dissolving.
Every player sees it, worked out on their own game with no network traffic. If the effect ever fails to build, it says so in the log and tries again, rather than going quiet for the whole session.
- The server and every player need 0.3.1. A 0.3.0 admin's panel does not know the door rule, and would switch it off in any territory it saved a change to.
- Verified: builds against Valheim 1.0.16 with 0 warnings; every game reference and all 43 Harmony targets resolve on both the client and the dedicated server; 4,694 off-game checks. An automated run with a headless dedicated server and a headless player passes 147 checks on a plain and on a Better Continents world, and 152 with graphics on. In that run an open door shuts on time and waits for a nearby player, while doors outside the rule, drawbridges, window shutters and a market without the rule all stay open. With graphics on, the barrier's flare is caught on screen and fades away. Boots clean on a 1.0.16 dedicated server, with and without Better Continents.

## 0.3.0

**A runic barrier for territories that keep monsters out.** A territory with *No monster spawns* can now hold monsters out as well as stop them spawning. A hostile creature that reaches the edge is held outside it, and a blue shield of glowing runes flares across the edge where it pushes, then fades.

- **Runic barrier**, a new rule under *No monster spawns* on the panel's **Rules** tab. Tamed creatures and peaceful animals pass; bosses are held like any monster. A monster already inside (one that spawned before the barrier was switched on, or was carried in) is set down just outside the edge. It is a wall for bodies, not for arrows: a ranged monster can still shoot across it. A combined territory has one barrier, around all its ground. It is on by default for a territory you mark from now on; territories you already have are left exactly as they are, so turn it on in each one you want it in.
- **Keep non-members out too**, under the barrier and off by default. Players who are not members are held at the edge as well, with the same flare. One who is already inside, or arrives by portal, is set down outside with "The runes of … turn you back". Riding, sailing and sitting are left alone. Members and the owner always pass, and so do admins while `AdminsBypassProtection` is on.
- Each of the two is greyed, not hidden, while the rule above it is off, and the server clears a barrier setting whose rule is off, so a hand-edited file cannot leave one switched on by itself.
- `[2 - Client] BarrierEffects` (true): the flare and its sound. Off, the barrier still holds monsters out; only the show goes.
- The **Here** card and `terr_list` name the barrier beside *No monster spawns*.
- The territory file is now version 3: two new rule names, `"RunicBarrier"` and `"BarrierKeepsOutVisitors"`, in the usual `"flags"` list. A 0.2.x or 0.1.x file loads unchanged and gains no barrier. A server rolled back to 0.2.x will not save over a version 3 file, because it would drop the barrier names, so the territories are enforced as loaded and the file is left alone until 0.3.0 runs again.
- The server and every player need 0.3.0. The barrier is enforced in each player's own game, so a 0.2.x game would let monsters walk straight through it, and would not know the new rule names.
- Verified: builds against Valheim 1.0.16 with 0 warnings; every game reference and Harmony target resolves on both the client and the dedicated server; 2,893 off-game checks. An automated run with a headless dedicated server and a headless player passes 134 checks on a plain and on a Better Continents world: a Greyling hunting a player by its own AI is held at the edge and never gets in, one set inside is out in a moment, the barrier flares, tamed and peaceful animals pass, a non-member is held and turned back until made a member, and the barrier survives saving and a restart. Boots clean on a 1.0.16 dedicated server, with and without Better Continents.

## 0.2.0

**Combined territories: any shape you can build from circles, squares and rectangles.**

- **Combine two territories into one.** Its ground becomes both grounds together, so a territory can be an L-shaped keep, a road with a market at its end, or a ring of towers. The territory you combine *into* keeps its name, rules and owner. The other's owner and members become its members, and the other's own name and rules are dropped.
- **Territory combine**, a new hammer tool: place it inside the territory to keep, then within 15 seconds inside the one to join into it. Placing in the first one again cancels. Without the hammer, use **Place → Ground → Combine → Join into this** in the panel (click twice), or `terr_combine <into id> <from id>`.
- **Ground** section in the panel (**Place**, while editing a territory). It lists the territory's parts. Move a part with the hammer, split one off into a territory of its own, remove one, or add ground with the hammer or as a circle around you.
- **One territory everywhere.** Protections, PvP, Sanctuary and the banner treat all parts as one area: walking from one part into another is not leaving. The map draws one outline around the whole shape, with no seams where parts overlap. The ground border runs only along the outside edge. Where territories overlap, size is the area really covered, overlaps counted once.
- `[1 - Server] MaxParts` (16): the most parts one territory may have. Set it to 1 to turn combining off.

**An epic entry banner.** Entering a territory now announces its name the way the game announces a new biome: the big title between the braids, the admin's entry text beneath it, and the discovery sound the first time you enter each territory in a session. Leaving still shows "Leaving …" in the centre.

- No more banner spam at an edge. You count as inside until you are 3 m past the edge, and re-entering within 90 seconds is silent (`BannerCooldownSeconds`). Dying inside is not leaving.
- `[2 - Client] EntryBannerStyle`: Epic, or Simple for 0.1.1's centre message. `[2 - Client] EntrySound`: FirstEntry, EveryEntry or Off.

**The territory's name on the minimap.** While you stand in a territory that shows on the map, its name, in its colour, replaces the biome name above the minimap. The biome name comes back when you leave. `[2 - Client] MinimapTerritoryName` turns this off. The large map is unchanged.

- **Ground borders** now draw exactly the stretch of border within `BorderRange`. A small territory shows its whole ring and a narrow one both sides; from further out, a big territory shows a shorter stretch that grows as you walk up.
- **`terr_reload` of a file with a typo** no longer drops every territory until it is fixed: the ones already loaded stay in force. A territory file written by a newer version of the mod is enforced but never saved over.
- Infinity Hammer: a hand-kept `infinity_tools_terroritysmellatory.yaml` that lacks one of the tools no longer makes the hammer run the tool's name as a command.
- The server and every player need 0.2.0. A 0.1.x game would protect only a combined territory's first part. Territory files from 0.1.x load unchanged.
- Verified: builds against Valheim 1.0.16 with 0 warnings; every game reference and all 42 Harmony targets resolve on both the client and the dedicated server; 1,304 off-game checks (shapes and combined ground, the wire and file formats, the banner's decisions, the map outline mesh). An automated run with a headless dedicated server and a headless player passes 114 checks on a plain and on a Better Continents world: combining, protection across parts, the epic banner, the minimap name, saving and reloading. Boots clean on a 1.0.16 dedicated server, with and without Better Continents, loading a 0.1.x territory file.

## 0.1.1

Fixes from the first playtest.

- **Banners and forced PvP show together.** When a territory switches your PvP on or off, the entry or exit banner carries the game's PvP notice on its second line. Before, the notice replaced the banner.
- **"Buildings cannot be damaged" now means no damage at all**, from anyone: creatures, fire and every player, members and admins included. Before, members' and admins' hits still landed, so an owner testing their own walls saw them take damage. Take pieces down with the hammer instead. Weather and support still apply.
- **Territories show on the minimap** as well as the large map, clipped to its square. Outlines now have a rim of constant width, so a large territory no longer gets a thick band at its edge. A name shows while the territory's centre is in view.
- **Panel layout:** every hint sits left-aligned under the option it explains. Every row of buttons, labels and fields is one height, and switched-on buttons no longer grow. Labels and steppers share one column. "Buildings cannot be damaged" moved to the World section.
- The log says at start-up whether Better Continents is loaded, and which version.
- The server and every player need 0.1.1: the building rule runs on whichever player's game owns the building.

## 0.1.0

First release.

- **Territories** as circles, squares or rotated rectangles. Admins mark them with Infinity Hammer (the **Territory** tool) or around themselves (`terr_here`). The server saves them per world and sends them to every player.
- **Rules per territory:** members-only building, doors/chests/stations and harvesting; buildings that cannot be damaged; no monster spawns; no raids; no skill loss on death; forced PvP off (safe zone) or on (war zone); a Sanctuary status effect with regen, carry and armour bonuses; entry and exit banners; map outline and name; ground border.
- **Owner and members**, chosen from the players online or by player id. Admins bypass protections (configurable).
- **Overlaps**: the smaller territory rules its own ground; priority overrides that.
- **Panel** (Home): where you are and what applies to you, a list of every territory, and for admins the rules, members and placement.
- **Fixing mistakes with the hammer:** **Territory remove** (place twice to confirm) and **Territory edit** (opens the panel on that territory, including move/reshape).
- The territory file is readable JSON with rule names, via Newtonsoft (depends on `ValheimModding-JsonDotNET`). A file that fails to read is never overwritten, and the error names where it broke.
- Verified: builds against Valheim 1.0.16; every game reference and all 40 Harmony targets resolve on both the client and the dedicated server; boots clean on a 1.0.16 dedicated server; 557 off-game checks on shapes, overlaps, the wire format, the file format and Infinity Hammer's command substitution.
