using BepInEx.Configuration;
using ServerSync;
using UnityEngine;

namespace TerroritySmellatory
{
    internal enum BorderMode
    {
        /// <summary>Never draw territory borders on the ground.</summary>
        Off,

        /// <summary>Only while the territory panel is open.</summary>
        PanelOnly,

        /// <summary>While the panel is open or a build tool is out - when a border is what you need to see.</summary>
        PanelOrBuilding,

        /// <summary>Whenever a territory is within range.</summary>
        Always
    }

    internal enum BannerStyle
    {
        /// <summary>The big title the game shows for a newly discovered biome, with the territory's own entry text beneath it.</summary>
        Epic,

        /// <summary>One line in the centre of the screen, as 0.1.x showed it.</summary>
        Simple
    }

    internal enum StingerMode
    {
        /// <summary>The discovery sound plays the first time you enter each territory in a session.</summary>
        FirstEntry,

        /// <summary>Every entry banner plays it.</summary>
        EveryEntry,

        /// <summary>Never.</summary>
        Off
    }

    internal static class TSConfig
    {
        // ServerSync's version handshake doubles as the "every client must run this" gate: ModRequired
        // kicks a client that does not have the mod, which is the only honest setting for a mod whose
        // protections are enforced ON the client. The server may turn it off (RequireClientMod) for a
        // mixed server, and is told plainly what that costs.
        internal static readonly ConfigSync Sync = new ConfigSync(Plugin.Guid)
        {
            DisplayName = Plugin.Name,
            CurrentVersion = TSBuild.Version,
            MinimumRequiredVersion = TSBuild.SyncFloor,
            ModRequired = true
        };

        // 0 - Server Sync
        internal static ConfigEntry<bool> LockConfiguration;

        // 1 - Server (locked to the server's value)
        internal static ConfigEntry<bool> RequireClientMod;
        internal static ConfigEntry<bool> AdminsBypassProtection;
        internal static ConfigEntry<bool> MineWorldPieces;
        internal static ConfigEntry<float> MaxHalfExtent;
        internal static ConfigEntry<int> MaxTerritories;
        internal static ConfigEntry<int> MaxParts;
        internal static ConfigEntry<float> AutoCloseDelay;
        internal static ConfigEntry<float> AutoClosePlayerClearance;
        internal static ConfigEntry<string> AutoCloseExcludedPrefabs;
        internal static ConfigEntry<int> GuardsPerPart;
        internal static ConfigEntry<int> MaxGuardsPerTerritory;
        internal static ConfigEntry<float> GuardCallRadius;
        internal static ConfigEntry<float> GuardCallCooldown;
        internal static ConfigEntry<float> GuardLingerSeconds;

        // 1 - Server, friendly fire (0.7.1): Rules/FriendlyFire.cs. Synced and locked to the server.
        internal static ConfigEntry<bool> FriendlyFireBetweenMates;

        // 1 - Server, outposts (0.7.0): the capture rule (Core/CaptureMath.cs), founding, and the supply cache. All synced and locked to the server.
        internal static ConfigEntry<float> CaptureSeconds;
        internal static ConfigEntry<float> CaptureRadius;
        internal static ConfigEntry<float> CaptureLockMinutes;
        internal static ConfigEntry<int> MinAttackers;
        internal static ConfigEntry<int> MinDefendersOnline;
        internal static ConfigEntry<float> DefenderGraceMinutes;
        internal static ConfigEntry<float> AbandonDays;
        internal static ConfigEntry<bool> PlayersMayFound;
        internal static ConfigEntry<int> MaxFoundedPerGuild;
        internal static ConfigEntry<int> MaxFoundedPerPlayer;
        internal static ConfigEntry<float> MinOutpostDistance;
        internal static ConfigEntry<float> FoundedOutpostRadius;
        internal static ConfigEntry<float> FoundedNeutralExpiryMinutes;
        internal static ConfigEntry<float> FoundedHealthRegen;
        internal static ConfigEntry<float> FoundedStaminaRegen;
        internal static ConfigEntry<bool> SupplyEnabled;
        internal static ConfigEntry<float> SupplyIntervalMinutes;
        internal static ConfigEntry<string> SupplyItems;
        internal static ConfigEntry<string> SupplyBiomeItems;

        // 2 - Client (personal; never synced)
        internal static ConfigEntry<KeyboardShortcut> PanelKey;
        internal static ConfigEntry<BorderMode> Borders;
        internal static ConfigEntry<float> BorderRange;
        internal static ConfigEntry<bool> MapAreas;
        internal static ConfigEntry<bool> MapHideUnexplored;
        internal static ConfigEntry<bool> Banners;
        internal static ConfigEntry<BannerStyle> EntryBanner;
        internal static ConfigEntry<StingerMode> EntryStinger;
        internal static ConfigEntry<bool> BannerPvPLine;
        internal static ConfigEntry<float> BannerCooldown;
        internal static ConfigEntry<bool> MinimapName;
        internal static ConfigEntry<bool> BarrierEffects;
        internal static ConfigEntry<float> PanelScale;
        internal static ConfigEntry<float> PanelX;
        internal static ConfigEntry<float> PanelY;
        internal static ConfigEntry<float> CaptureBarX;
        internal static ConfigEntry<float> CaptureBarY;
        internal static ConfigEntry<string> GuardCallWords;

        // 3 - Infinity Hammer (admin machines only; inert without IH)
        internal static ConfigEntry<bool> WriteHammerTool;
        internal static ConfigEntry<float> HammerInitialSize;

        // 9 - Debug
        internal static ConfigEntry<bool> Verbose;

        internal static void Init(ConfigFile cfg)
        {
            // Registered FIRST: ServerSync reads the lock while registering every later entry, and a mod
            // that forgot it shipped a whole line where any client could broadcast its own values
            // (MASTER_IMPLEMENTATIONS, ShadowsOfMidgard SOMConfig).
            LockConfiguration = cfg.Bind("0 - Server Sync", "LockConfiguration", true,
                "If true (default), every [1 - Server] setting is locked to the server's value for everyone who is not an admin. Territories themselves are always server-authoritative whatever this says - they are never taken from a client.");
            Sync.AddLockingConfigEntry(LockConfiguration);

            RequireClientMod = cfg.Bind("1 - Server", "RequireClientMod", true,
                "Kick players who join without TerroritySmellatory. Territory protections are applied by each player's own game, so a player without the mod is simply not bound by them. Only turn this off for a mixed server where that is acceptable. Read at startup.");
            Sync.AddConfigEntry(RequireClientMod);

            AdminsBypassProtection = cfg.Bind("1 - Server", "AdminsBypassProtection", true,
                "Server admins (adminlist.txt, as the SERVER decides it) are never stopped by a territory's protections. Admin status is told to each client by the server; a client never decides it for itself.");
            Sync.AddConfigEntry(AdminsBypassProtection);

            MineWorldPieces = cfg.Bind("1 - Server", "MineWorldPieces", true,
                "Inside a territory where 'Buildings cannot be damaged', pieces no player built - dvergr black marble, Ashlands grausten, ruins, anything baked into the world - can still be mined or chopped with a pickaxe or an axe, by the people the territory's Harvesting rule allows: everyone when it is off, the owner and members when it is on. Anything a player built stays protected whatever this says, and so does every hit from a creature, fire or another weapon. Turn it off where buildings are baked into the world (towns placed by world generation have no builder and count as world pieces). Ore veins and rocks (copper, tin, OreMines' nodes...) are never protected by the rule and need no setting.");
            Sync.AddConfigEntry(MineWorldPieces);

            MaxHalfExtent = cfg.Bind("1 - Server", "MaxRadius", 600f,
                new ConfigDescription("Largest radius (or half-width) a territory may have, in metres. The server clamps every placement to it. Raise it for a continent or a region marked in the game (up to 100 km); a territory read from the world's file is held to 100 km whatever this says, and is never shrunk by lowering it.",
                    new AcceptableValueRange<float>(5f, 100000f)));
            Sync.AddConfigEntry(MaxHalfExtent);

            MaxTerritories = cfg.Bind("1 - Server", "MaxTerritories", 500,
                new ConfigDescription("How many territories one world may hold.", new AcceptableValueRange<int>(1, 5000)));
            Sync.AddConfigEntry(MaxTerritories);

            MaxParts = cfg.Bind("1 - Server", "MaxParts", 16,
                new ConfigDescription("How many pieces of ground one territory may be made of, by combining territories or adding parts. Each part is a circle, square or rectangle; together they are one territory with one set of rules. 1 turns combining off.",
                    new AcceptableValueRange<int>(1, 64)));
            Sync.AddConfigEntry(MaxParts);

            // The three below serve the AutoCloseDoors rule (Rules/DoorCloser.cs), which only the server runs. They are
            // synced anyway: the panel and terr_list quote the delay, and a client should quote the server's.
            AutoCloseDelay = cfg.Bind("1 - Server", "AutoCloseDelay", 10f,
                new ConfigDescription("Seconds a door or gate may stay open before a territory with 'Doors close by themselves' closes it.",
                    new AcceptableValueRange<float>(1f, 600f)));
            Sync.AddConfigEntry(AutoCloseDelay);

            AutoClosePlayerClearance = cfg.Bind("1 - Server", "AutoClosePlayerClearance", 3f,
                new ConfigDescription("A door is not closed while any player is within this many metres of it, so nobody gets a door shut in their face. The delay keeps counting, and the door closes as soon as they step away. 0 turns the check off.",
                    new AcceptableValueRange<float>(0f, 30f)));
            Sync.AddConfigEntry(AutoClosePlayerClearance);

            AutoCloseExcludedPrefabs = cfg.Bind("1 - Server", "AutoCloseExcludedPrefabs", DoorMath.DefaultExcluded,
                "Comma-separated door prefab names that are never closed by themselves. Drawbridges are left out by default because raising one under a player halfway across is worse than leaving it down, and window shutters because nobody wants their light shut off. Case-insensitive. Key doors and one-way dungeon doors are always left alone.");
            Sync.AddConfigEntry(AutoCloseExcludedPrefabs);

            // The five below serve the Guards rule (Rules/Guards.cs). The server posts the guards and answers the calls; they
            // are synced so the panel quotes the server's numbers, and so a client's own cooldown matches the server's.
            GuardsPerPart = cfg.Bind("1 - Server", "GuardsPerPart", 2,
                new ConfigDescription("How many guards stand posted in each part of a territory with 'Guards', in a ring round the part's middle, facing out.",
                    new AcceptableValueRange<int>(1, 8)));
            Sync.AddConfigEntry(GuardsPerPart);

            MaxGuardsPerTerritory = cfg.Bind("1 - Server", "MaxGuardsPerTerritory", 8,
                new ConfigDescription("The most guards posted in one territory, however many parts it has. The first parts are served first.",
                    new AcceptableValueRange<int>(1, 32)));
            Sync.AddConfigEntry(MaxGuardsPerTerritory);

            GuardCallRadius = cfg.Bind("1 - Server", "GuardCallRadius", 80f,
                new ConfigDescription("When a player calls the guards, a posted guard of their territory this many metres from them answers. When none is that close, a guard appears beside the caller and goes when the fight is over.",
                    new AcceptableValueRange<float>(10f, 400f)));
            Sync.AddConfigEntry(GuardCallRadius);

            GuardCallCooldown = cfg.Bind("1 - Server", "GuardCallCooldown", 10f,
                new ConfigDescription("Seconds before the same player can call the guards again. The server keeps it too.",
                    new AcceptableValueRange<float>(1f, 300f)));
            Sync.AddConfigEntry(GuardCallCooldown);

            GuardLingerSeconds = cfg.Bind("1 - Server", "GuardLingerSeconds", 40f,
                new ConfigDescription("A guard who appeared for a call stays this many seconds after the fight is over, then goes.",
                    new AcceptableValueRange<float>(5f, 300f)));
            Sync.AddConfigEntry(GuardLingerSeconds);

            // Friendly fire (0.7.1, Rules/FriendlyFire.cs). A hit on a player is settled by the victim's own game, so every game applies the
            // server's value of this; a player cannot change it for themselves.
            FriendlyFireBetweenMates = cfg.Bind("1 - Server", "FriendlyFireBetweenMates", false,
                "Off (default): players in the same Groups group or the same Guilds guild can never hurt each other - no damage, no push, no stagger, no burning or poison - with any weapon, bombs and area spells included, wherever they are and whatever PvP says. Heals, shields and other help still reach them. On territories with the 'Duel ground' rule they can, while both stand on the same duel ground. On: this mod leaves mates alone, and only Groups' and Guilds' own settings apply (those let area blasts through). Needs Groups and/or Guilds; without either nobody is anybody's mate.");
            Sync.AddConfigEntry(FriendlyFireBetweenMates);

            // Outposts. A territory with the Capturable rule can be taken by any guild or lone player who holds its capture circle, and the server
            // runs all of it once a second (Rules/Capture.cs): nothing a player's own game says decides who holds what.
            CaptureSeconds = cfg.Bind("1 - Server", "CaptureSeconds", 300f,
                new ConfigDescription("How many seconds one side must stand alone in an outpost's capture circle to take it. The bar fills while only that side is in the circle, stops while another side is there too, and drains at twice this speed once its side has left. It is never saved: a server restart empties every bar.",
                    new AcceptableValueRange<float>(30f, 3600f)));
            Sync.AddConfigEntry(CaptureSeconds);

            CaptureRadius = cfg.Bind("1 - Server", "CaptureRadius", 12f,
                new ConfigDescription("Metres from an outpost's capture point (its standard) within which a living player counts as standing in the circle. Measured flat: height is ignored. Nobody, holders included, may build or remove pieces inside the circle, so the fight for the standard is in the open (admins are let through while AdminsBypassProtection is on).",
                    new AcceptableValueRange<float>(4f, 40f)));
            Sync.AddConfigEntry(CaptureRadius);

            CaptureLockMinutes = cfg.Bind("1 - Server", "CaptureLockMinutes", 45f,
                new ConfigDescription("After an outpost changes hands its new holders are safe for this many minutes: its standard takes no damage and nobody can start taking it. The lock is saved with the outpost, so a server restart does not clear it. 0 turns the lock off.",
                    new AcceptableValueRange<float>(0f, 1440f)));
            Sync.AddConfigEntry(CaptureLockMinutes);

            MinAttackers = cfg.Bind("1 - Server", "MinAttackers", 1,
                new ConfigDescription("How many players of the SAME side must stand in the capture circle together for its bar to rise. 1 lets a lone player take an outpost; raise it to make a take need a party.",
                    new AcceptableValueRange<int>(1, 10)));
            Sync.AddConfigEntry(MinAttackers);

            MinDefendersOnline = cfg.Bind("1 - Server", "MinDefendersOnline", 1,
                new ConfigDescription("How many players of the holding side must be connected to the server (anywhere in the world) for its outpost to be open to attack. With fewer, the standard takes no damage - an outpost cannot be taken from sleeping holders. 0 turns this off: an outpost can always be attacked. An attack already under way is never stopped by the holders logging off.",
                    new AcceptableValueRange<int>(0, 10)));
            Sync.AddConfigEntry(MinDefendersOnline);

            DefenderGraceMinutes = cfg.Bind("1 - Server", "DefenderGraceMinutes", 15f,
                new ConfigDescription("After the last player of a holding side logs off, the side still counts as awake (its outpost open to attack) for this many minutes, so logging off does not make an outpost safe at once. 0 means no grace. It applies only once nobody of the side is online; while some are, but fewer than MinDefendersOnline, the outpost is not open.",
                    new AcceptableValueRange<float>(0f, 120f)));
            Sync.AddConfigEntry(DefenderGraceMinutes);

            AbandonDays = cfg.Bind("1 - Server", "AbandonDays", 7f,
                new ConfigDescription("A holding side none of whose players has connected for this many days has abandoned its outpost: the standard is open to attack even with nobody online, so a side that stops playing does not keep its outposts for ever. 0 means never abandoned.",
                    new AcceptableValueRange<float>(0f, 90f)));
            Sync.AddConfigEntry(AbandonDays);

            PlayersMayFound = cfg.Bind("1 - Server", "PlayersMayFound", true,
                "Let players found outposts: a player who builds the war-camp kit's standard (GuildyMcWarface) on open ground makes a Capturable outpost round it, held by their own guild, or by them alone without one. Off: such a standard is refused and its materials are returned. Outposts marked by admins in the panel are not affected.");
            Sync.AddConfigEntry(PlayersMayFound);

            // 0.7.2: one limit became two. A server that had set the old one to something of its own keeps that number for both, once: when the new
            // ones are in the file they are what counts, and the old line is only a leftover.
            int? carried = FoundLimits.Carried(System.IO.File.Exists(cfg.ConfigFilePath) ? System.IO.File.ReadAllLines(cfg.ConfigFilePath) : null);

            MaxFoundedPerGuild = cfg.Bind("1 - Server", "MaxFoundedPerGuild", 10,
                new ConfigDescription("How many founded outposts one guild may hold at once, all its members together. A standard built over the limit is refused and its materials are returned. 0 stops guilds founding. Taken over from another side, a founded outpost counts for whoever holds it now.",
                    new AcceptableValueRange<int>(0, 100)));
            Sync.AddConfigEntry(MaxFoundedPerGuild);

            MaxFoundedPerPlayer = cfg.Bind("1 - Server", "MaxFoundedPerPlayer", 6,
                new ConfigDescription("How many founded outposts one player WITHOUT a guild may hold at once. A standard built over the limit is refused and its materials are returned. 0 stops players without a guild founding.",
                    new AcceptableValueRange<int>(0, 100)));
            Sync.AddConfigEntry(MaxFoundedPerPlayer);

            if (carried.HasValue)
            {
                MaxFoundedPerGuild.Value = carried.Value;
                MaxFoundedPerPlayer.Value = carried.Value;
                Plugin.Log.LogInfo($"MaxFoundedPerSide = {carried.Value} is now two settings, MaxFoundedPerGuild and MaxFoundedPerPlayer: both were set to it.");
            }

            MinOutpostDistance = cfg.Bind("1 - Server", "MinOutpostDistance", 150f,
                new ConfigDescription("The least distance, in metres, between a new founded outpost's standard and any other outpost's capture point. 0 allows them side by side. A standard built too close is refused and its materials are returned.",
                    new AcceptableValueRange<float>(0f, 5000f)));
            Sync.AddConfigEntry(MinOutpostDistance);

            FoundedOutpostRadius = cfg.Bind("1 - Server", "FoundedOutpostRadius", 30f,
                new ConfigDescription("The radius, in metres, of the circle of ground a founded outpost covers round its standard. A standard built inside another territory is refused and its materials are returned.",
                    new AcceptableValueRange<float>(10f, 100f)));
            Sync.AddConfigEntry(FoundedOutpostRadius);

            FoundedNeutralExpiryMinutes = cfg.Bind("1 - Server", "FoundedNeutralExpiryMinutes", 30f,
                new ConfigDescription("A founded outpost whose standard was destroyed and that nobody has taken since is deleted by the server after this many minutes, so abandoned camps do not fill the territory list. 0 keeps them for ever. Outposts marked by admins are never deleted.",
                    new AcceptableValueRange<float>(0f, 1440f)));
            Sync.AddConfigEntry(FoundedNeutralExpiryMinutes);

            FoundedHealthRegen = cfg.Bind("1 - Server", "FoundedHealthRegen", 1.25f,
                new ConfigDescription("Health regeneration multiplier the Sanctuary effect of a founded outpost gives its holders inside it (1 = vanilla). On an outpost the Sanctuary effect is given to its holders only.",
                    new AcceptableValueRange<float>(1f, 3f)));
            Sync.AddConfigEntry(FoundedHealthRegen);

            FoundedStaminaRegen = cfg.Bind("1 - Server", "FoundedStaminaRegen", 1.25f,
                new ConfigDescription("Stamina regeneration multiplier the Sanctuary effect of a founded outpost gives its holders inside it (1 = vanilla).",
                    new AcceptableValueRange<float>(1f, 3f)));
            Sync.AddConfigEntry(FoundedStaminaRegen);

            SupplyEnabled = cfg.Bind("1 - Server", "SupplyEnabled", true,
                "While an outpost is held and has a supply cache (the war-camp kit's chest), the server tops the cache up on a timer from SupplyItems and SupplyBiomeItems. Off: caches are never filled.");
            Sync.AddConfigEntry(SupplyEnabled);

            SupplyIntervalMinutes = cfg.Bind("1 - Server", "SupplyIntervalMinutes", 30f,
                new ConfigDescription("Minutes between top-ups of a held outpost's supply cache. A full cache gets nothing until something is taken out.",
                    new AcceptableValueRange<float>(1f, 1440f)));
            Sync.AddConfigEntry(SupplyIntervalMinutes);

            SupplyItems = cfg.Bind("1 - Server", "SupplyItems", SupplyMath.DefaultItems,
                "What every held outpost's supply cache gets at each top-up, as a comma-separated list of PrefabName:count, for example Wood:10,Stone:5,Resin:4. Prefab names are the game's own (Wood, Stone, Resin, CopperOre...). An entry the server cannot read, or whose item does not exist in this game, is skipped and the rest still count. Empty: nothing for every outpost.");
            Sync.AddConfigEntry(SupplyItems);

            SupplyBiomeItems = cfg.Bind("1 - Server", "SupplyBiomeItems", SupplyMath.DefaultBiomeItems,
                "What the ground an outpost stands on adds to its supply cache at each top-up, as Biome=list pairs separated by semicolons, each list written like SupplyItems: Meadows=RawMeat:2,Honey:1;Swamp=IronScrap:2. The biomes are the game's own: Meadows, BlackForest, Swamp, Mountain, Plains, Mistlands, AshLands, DeepNorth. A biome left out adds nothing; entries the server cannot read are skipped. Empty: no biome adds anything.");
            Sync.AddConfigEntry(SupplyBiomeItems);

            PanelKey = cfg.Bind("2 - Client", "PanelKey", new KeyboardShortcut(KeyCode.Home),
                "Opens and closes the territory panel. The console command 'terr' does the same.");

            Borders = cfg.Bind("2 - Client", "ShowBorders", BorderMode.Always,
                "When to draw territory borders on the ground: Off, PanelOnly, PanelOrBuilding (panel open or a build tool out), Always (whenever you are near a territory's edge). A territory's admin can also hide its border for everyone.");

            BorderRange = cfg.Bind("2 - Client", "BorderRange", 60f,
                new ConfigDescription("Borders show once you are this close to a territory's edge, and only the stretch of border within this range is drawn.",
                    new AcceptableValueRange<float>(10f, 500f)));

            MapAreas = cfg.Bind("2 - Client", "ShowOnMap", true,
                "Draw territories (those whose admin allowed it) on the large map and the minimap, with their names.");

            MapHideUnexplored = cfg.Bind("2 - Client", "HideUnexploredTerritories", true,
                "Draw a territory on the map, and its name, only over ground you have uncovered - by walking it, or from another player's shared map. Off draws territories over the whole map, fog included.");

            Banners = cfg.Bind("2 - Client", "EnterLeaveBanners", true,
                "Show a banner when you walk into or out of a territory that announces itself.");

            EntryBanner = cfg.Bind("2 - Client", "EntryBannerStyle", BannerStyle.Epic,
                "How entering a territory is announced: Epic (the big title the game shows for a newly discovered biome, with the territory's entry text beneath it) or Simple (one line in the centre of the screen). Leaving is always one centre line.");

            EntryStinger = cfg.Bind("2 - Client", "EntrySound", StingerMode.FirstEntry,
                "The biome-discovery sound with an Epic entry banner: FirstEntry (the first time you enter each territory in a session), EveryEntry, or Off.");

            // 0.7.1: the Epic banner's PvP line under the name (it replaced 0.4.0's gem). A personal UI choice: local, never synced.
            BannerPvPLine = cfg.Bind("2 - Client", "EntryBannerPvPLine", true,
                "Show 'PvP: On' (red) or 'PvP: Off' (green) under a territory's name on the Epic entry banner, where its ground (or the world) forces PvP. Off: the banner shows the name alone. Ground that leaves PvP to you never shows the line.");

            BannerCooldown = cfg.Bind("2 - Client", "BannerCooldownSeconds", 90f,
                new ConfigDescription("After a territory's entry banner, walking back into it within this many seconds shows no new banner, so a path along a border cannot spam them. 0 turns the cooldown off.",
                    new AcceptableValueRange<float>(0f, 3600f)));

            MinimapName = cfg.Bind("2 - Client", "MinimapTerritoryName", true,
                "While you are inside a territory that is shown on the map, the minimap shows its name where the biome name usually is.");

            BarrierEffects = cfg.Bind("2 - Client", "BarrierEffects", true,
                "Show a runic barrier's blue flare, with its sound, where something pushes against it. The barrier keeps monsters out either way.");

            PanelScale = cfg.Bind("2 - Client", "PanelScale", 1f,
                new ConfigDescription("Size of the territory panel's text and layout.", new AcceptableValueRange<float>(0.7f, 2f)));

            // The territory panel is a window the player drags (menus schema v2, rule 3): where it was left is remembered in these two, written ONCE when
            // the mouse button is let go (a ConfigEntry setter rewrites the whole .cfg), -1 is the default (centred), and a spot saved on a bigger screen is
            // pulled back onto this one at every draw. Local, never synced: where a player puts a window is personal.
            PanelX = cfg.Bind("2 - Client", "Panel X", -1f,
                new ConfigDescription("Where the territory panel opens, in pixels from the left of the screen. -1 is the default: centred. Drag the panel by any empty part of it to move it; it remembers where you left it, and is always kept on the screen whatever you write here.",
                    new AcceptableValueRange<float>(-1f, 10000f)));

            PanelY = cfg.Bind("2 - Client", "Panel Y", -1f,
                new ConfigDescription("Where the territory panel opens, in pixels from the top of the screen. -1 is the default: centred.",
                    new AcceptableValueRange<float>(-1f, 10000f)));

            // The capture bar (Rules/CaptureHud.cs) is a readout the player never drags (the cursor is locked in play and the bar hides under every
            // menu), so its place is a setting: -1 is the default, the bar is always kept on the screen, and it is read live, so a change in
            // Configuration Manager moves it at once. Local, never synced: where a player puts a HUD readout is personal.
            CaptureBarX = cfg.Bind("2 - Client", "CaptureBar X", -1f,
                new ConfigDescription("Where the capture bar sits, in pixels from the left of the screen. -1 is the default: centred. The bar shows while an outpost you stand in is being taken (and, inside its capture circle, why it cannot be), and is always kept on the screen whatever you write here.",
                    new AcceptableValueRange<float>(-1f, 10000f)));

            CaptureBarY = cfg.Bind("2 - Client", "CaptureBar Y", -1f,
                new ConfigDescription("Where the capture bar sits, in pixels from the top of the screen. -1 is the default: just under the top of the screen, where the boss bars end.",
                    new AcceptableValueRange<float>(-1f, 10000f)));

            GuardCallWords = cfg.Bind("2 - Client", "GuardCallWords", "guards",
                "Words that call the guards when you type them in chat inside a territory with guards, comma separated, matched as whole words in any case (\"Guards!\" works, \"safeguards\" does not). Empty: you never call them.");

            WriteHammerTool = cfg.Bind("3 - Infinity Hammer", "WriteHammerTool", true,
                "When Infinity Hammer is installed, keep 'infinity_tools_terroritysmellatory.yaml' in the config folder so the Territory tool appears in the hammer's tool menu. Delete the file's first line to take it over and stop the mod rewriting it.");

            HammerInitialSize = cfg.Bind("3 - Infinity Hammer", "InitialRadius", 20f,
                new ConfigDescription("The radius the Territory hammer tool starts at. Scroll to resize it as with any Infinity Hammer tool.",
                    new AcceptableValueRange<float>(2f, 500f)));

            Verbose = cfg.Bind("9 - Debug", "VerboseLogging", false,
                "Log every snapshot sent and received, and every territory decision that refused something.");

            Sync.ModRequired = RequireClientMod.Value;
        }

        /// <summary>The capture rule's numbers as they are NOW (the server's, on a client: ServerSync has already replaced the local values). What Rules/Capture.cs hands to CaptureMath.</summary>
        internal static CaptureSettings CaptureSettingsNow() => new CaptureSettings
        {
            CaptureSeconds = CaptureSeconds.Value,
            CaptureRadius = CaptureRadius.Value,
            MinAttackers = MinAttackers.Value,
            MinDefendersOnline = MinDefendersOnline.Value,
            LockMinutes = CaptureLockMinutes.Value,
            GraceMinutes = DefenderGraceMinutes.Value,
            AbandonDays = AbandonDays.Value
        };
    }
}
