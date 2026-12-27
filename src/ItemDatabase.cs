using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;

namespace DL2ItemSpawner
{
    public sealed class ItemEntry
    {
        public string Name { get; set; }
        public string Category { get; set; }
        public bool IsFavorite { get; set; }
        public string LowerName { get; set; }
    }

    public sealed class ItemDatabase
    {
        public const string CatAll = "All";
        public const string CatFavorites = "Favorites";

        public static readonly string[] OrderedCategories = new[]
        {
            CatAll,
            CatFavorites,
            "Weapons",
            "Firearms",
            "Craftplans",
            "Throwables",
            "Ammo & Bullets",
            "Potions & Boosters",
            "Mods & Charms",
            "Outfits & Gear",
            "Collectables",
            "Valuables",
            "Quest & Events",
            "Tower Raid",
            "Other"
        };

        public List<ItemEntry> AllItems { get; private set; }
        public Dictionary<string, int> CategoryCounts { get; private set; }
        private readonly HashSet<string> _favorites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly string _favoritesPath;

        public ItemDatabase()
        {
            AllItems = new List<ItemEntry>(15000);
            CategoryCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            _favoritesPath = ResolveFavoritesPath();
            LoadFavorites();
            LoadEmbeddedItems();
            RecountCategories();
        }

        private static string ResolveFavoritesPath()
        {
            // Portable first: next to the executable if writable
            try
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                string candidate = Path.Combine(exeDir, "dl2_favorites.txt");
                string probe = Path.Combine(exeDir, ".dl2_write_test");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return candidate;
            }
            catch
            {
                string appData = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "DL2ItemSpawner");
                Directory.CreateDirectory(appData);
                return Path.Combine(appData, "dl2_favorites.txt");
            }
        }

        private void LoadFavorites()
        {
            try
            {
                if (!File.Exists(_favoritesPath))
                    return;
                foreach (string line in File.ReadAllLines(_favoritesPath))
                {
                    string t = line.Trim();
                    if (t.Length > 0)
                        _favorites.Add(t);
                }
            }
            catch
            {
                // Ignore corrupted favorites file
            }
        }

        private void SaveFavorites()
        {
            try
            {
                File.WriteAllLines(_favoritesPath, _favorites.OrderBy(x => x, StringComparer.OrdinalIgnoreCase));
            }
            catch
            {
                // Ignore write errors
            }
        }

        public bool ToggleFavorite(ItemEntry entry)
        {
            if (entry == null)
                return false;

            if (_favorites.Contains(entry.Name))
            {
                _favorites.Remove(entry.Name);
                entry.IsFavorite = false;
            }
            else
            {
                _favorites.Add(entry.Name);
                entry.IsFavorite = true;
            }

            RecountFavorites();
            SaveFavorites();
            return entry.IsFavorite;
        }

        public int FavoritesCount
        {
            get { return _favorites.Count; }
        }

        private void LoadEmbeddedItems()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream raw = asm.GetManifestResourceStream("DL2ItemSpawner.items.txt.gz"))
            {
                if (raw == null)
                    throw new InvalidOperationException("Embedded item database resource not found.");

                using (var gz = new GZipStream(raw, CompressionMode.Decompress))
                using (var sr = new StreamReader(gz))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        string name = line.Trim();
                        if (name.Length == 0)
                            continue;

                        AllItems.Add(new ItemEntry
                        {
                            Name = name,
                            LowerName = name.ToLowerInvariant(),
                            Category = Categorize(name),
                            IsFavorite = _favorites.Contains(name)
                        });
                    }
                }
            }
        }

        private void RecountCategories()
        {
            CategoryCounts.Clear();
            CategoryCounts[CatAll] = AllItems.Count;
            CategoryCounts[CatFavorites] = _favorites.Count;
            foreach (string c in OrderedCategories)
            {
                if (!CategoryCounts.ContainsKey(c))
                    CategoryCounts[c] = 0;
            }

            foreach (ItemEntry item in AllItems)
            {
                int cur;
                CategoryCounts.TryGetValue(item.Category, out cur);
                CategoryCounts[item.Category] = cur + 1;
            }
        }

        private void RecountFavorites()
        {
            int count = 0;
            foreach (ItemEntry item in AllItems)
            {
                if (item.IsFavorite)
                    count++;
            }
            CategoryCounts[CatFavorites] = count;
        }

        public static string Categorize(string name)
        {
            string l = name.ToLowerInvariant();

            if (l.StartsWith("craftplan_")) return "Craftplans";
            if (l.StartsWith("firearm_")) return "Firearms";
            if (l.StartsWith("wpn_") || l.StartsWith("weapon_") || l.StartsWith("artifact_weapon_")) return "Weapons";
            if (l.StartsWith("throwable_") || l.StartsWith("ai_throwable_")) return "Throwables";
            if (l.StartsWith("ammo_") || l.StartsWith("bullet_")) return "Ammo & Bullets";
            if (l.StartsWith("potion_") || l.StartsWith("consumable_") || l.StartsWith("booster_") || l.StartsWith("medkit_")) return "Potions & Boosters";
            if (l.StartsWith("charm_") || l.StartsWith("bleedingmod_") || l.StartsWith("toxicmod_") ||
                l.StartsWith("heatmod_") || l.StartsWith("shockmod_") || l.StartsWith("impactmod_") ||
                l.StartsWith("freezemod_") || l.Contains("weaponmod")) return "Mods & Charms";
            if (l.StartsWith("outfitset_") || l.StartsWith("outfit_") || l.StartsWith("parachute_") ||
                l.StartsWith("toolskin_") || l.StartsWith("ropehook_") || l.StartsWith("playershield_") ||
                l.StartsWith("artifact_")) return "Outfits & Gear";
            if (l.StartsWith("collectable_")) return "Collectables";
            if (l.StartsWith("valuable_")) return "Valuables";
            if (l.StartsWith("towerraid")) return "Tower Raid";
            if (l.StartsWith("quest_") || l.StartsWith("event_") || l.StartsWith("easteregg_") || l.StartsWith("bundle_")) return "Quest & Events";

            return "Other";
        }

        public List<ItemEntry> Filter(string category, string query)
        {
            bool allCat = string.IsNullOrEmpty(category) || category == CatAll;
            bool favCat = category == CatFavorites;

            string[] terms = null;
            if (!string.IsNullOrWhiteSpace(query))
            {
                terms = query.Trim().ToLowerInvariant()
                    .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            }

            var result = new List<ItemEntry>(terms == null && allCat ? AllItems.Count : 512);
            for (int i = 0; i < AllItems.Count; i++)
            {
                ItemEntry item = AllItems[i];
                if (favCat && !item.IsFavorite)
                    continue;
                if (!allCat && !favCat && item.Category != category)
                    continue;

                if (terms != null)
                {
                    bool match = true;
                    for (int t = 0; t < terms.Length; t++)
                    {
                        if (item.LowerName.IndexOf(terms[t], StringComparison.Ordinal) < 0)
                        {
                            match = false;
                            break;
                        }
                    }
                    if (!match)
                        continue;
                }

                result.Add(item);
            }

            return result;
        }
    }
}
