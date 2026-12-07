using System;
using System.Collections.Generic;
using System.Globalization;

namespace TerroritySmellatory
{
    /// <summary>One line of a supply list: an item prefab and how many the cache gets each time.</summary>
    public struct SupplyItem
    {
        public string Prefab;
        public int Count;
    }

    /// <summary>
    /// Reads the two supply settings (SupplyItems, SupplyBiomeItems) that tell the server what a held outpost's supply cache is topped up with.
    /// Plain text in, plain lists out, no game types: the server resolves the prefab names itself, and a name the game does not have is the
    /// server's to skip with a log line. An admin types these two strings by hand, so NOTHING here throws: an entry that cannot be read is skipped
    /// and the ones around it still count.
    /// </summary>
    /// <remarks>
    /// THE FORMATS.
    ///   SupplyItems       "Wood:10,Stone:5,Resin:4"                 a comma list of Prefab:count
    ///   SupplyBiomeItems  "Meadows=RawMeat:2,Honey:1;Swamp=IronScrap:2"   biomes separated by ';', each Biome=list in the format above
    /// An entry is read when its prefab is a word (letters, digits, '_', '-', '.', no spaces) and its count is a whole number of 1 or more; a
    /// count above <see cref="MaxCount"/> is cut to it, so a typo cannot ask for a million logs (one too big for a number at all is skipped). Spaces around any part are ignored. A prefab
    /// listed twice is two entries, in order, as written. Biome names match in any case ("blackforest" is "BlackForest").
    /// </remarks>
    public static class SupplyMath
    {
        /// <summary>The most one entry may give in one top-up. A cache holds 24 stacks; this is the largest stack any item has (arrows, coins).</summary>
        public const int MaxCount = 1000;

        /// <summary>SupplyItems' default: what every held outpost's cache gets. TSConfig binds it; the harness checks it reads whole.</summary>
        public const string DefaultItems = "Wood:10,Stone:5,Resin:4";

        /// <summary>SupplyBiomeItems' default: what the ground an outpost stands on adds, by biome. TSConfig binds it; the harness checks it reads whole.</summary>
        public const string DefaultBiomeItems =
            "Meadows=RawMeat:2,Honey:1;BlackForest=CopperOre:2,TinOre:2;Swamp=IronScrap:2;Mountain=SilverOre:1,Obsidian:2;" +
            "Plains=Barley:4,Flax:2;Mistlands=BlackMarble:3,Sap:1;AshLands=FlametalOreNew:1,Grausten:3";

        /// <summary>"Wood:10,Stone:5" as a list, in the order written. Null, empty or nothing readable gives an empty list.</summary>
        public static List<SupplyItem> ParseItems(string text)
        {
            var items = new List<SupplyItem>();
            if (string.IsNullOrWhiteSpace(text)) return items;

            foreach (string raw in text.Split(','))
            {
                string entry = raw.Trim();
                int colon = entry.IndexOf(':');
                if (colon <= 0 || colon != entry.LastIndexOf(':')) continue;

                string prefab = entry.Substring(0, colon).Trim();
                string number = entry.Substring(colon + 1).Trim();
                if (!IsWord(prefab)) continue;
                if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int count)) continue;   // None: digits only, so no sign and no 1e3
                if (count < 1) continue;

                items.Add(new SupplyItem { Prefab = prefab, Count = Math.Min(count, MaxCount) });
            }
            return items;
        }

        /// <summary>
        /// "Meadows=RawMeat:2;Swamp=IronScrap:2" as biome -> list. The keys compare without regard to case. A biome with nothing readable after
        /// it is left out; one written twice has both lists, in order.
        /// </summary>
        public static Dictionary<string, List<SupplyItem>> ParseBiomeItems(string text)
        {
            var map = new Dictionary<string, List<SupplyItem>>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(text)) return map;

            foreach (string raw in text.Split(';'))
            {
                string entry = raw.Trim();
                int equals = entry.IndexOf('=');
                if (equals <= 0 || equals != entry.LastIndexOf('=')) continue;

                string biome = entry.Substring(0, equals).Trim();
                if (!IsWord(biome)) continue;

                List<SupplyItem> items = ParseItems(entry.Substring(equals + 1));
                if (items.Count == 0) continue;

                if (map.TryGetValue(biome, out List<SupplyItem> have)) have.AddRange(items);
                else map[biome] = items;
            }
            return map;
        }

        /// <summary>What a biome adds, or an empty list when it adds nothing. <paramref name="biome"/> is the game's own name for it (Heightmap.Biome.ToString()).</summary>
        public static List<SupplyItem> ItemsFor(Dictionary<string, List<SupplyItem>> byBiome, string biome)
        {
            if (byBiome != null && !string.IsNullOrEmpty(biome) && byBiome.TryGetValue(biome, out List<SupplyItem> items)) return items;
            return new List<SupplyItem>();
        }

        private static bool IsWord(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s)
                if (!(c >= 'a' && c <= 'z') && !(c >= 'A' && c <= 'Z') && !(c >= '0' && c <= '9') && c != '_' && c != '-' && c != '.') return false;
            return true;
        }
    }
}
