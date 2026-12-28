using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace DL2ItemSpawner
{
    public enum ItemRarity
    {
        None = 0,
        Common = 1,
        Uncommon = 2,
        Rare = 3,
        Unique = 4,
        Artifact = 5,
        Legendary = 6,
        Exotic = 7
    }

    public sealed class ItemEntry
    {
        public string Name { get; set; }
        public string DisplayName { get; set; }
        public string SubType { get; set; }
        public string Category { get; set; }
        public ItemRarity Rarity { get; set; }
        public int Tier { get; set; }
        public bool IsFavorite { get; set; }
        public string SearchBlob { get; set; }

        // Real stats loaded from local data0.pak
        public bool HasPakData { get; set; }
        public float Damage { get; set; }
        public int Condition { get; set; }
        public int Price { get; set; }
        public int MaxStackCount { get; set; }
        public int Rank { get; set; }
        public string HudIcon { get; set; }
        public ImageSource IconImage { get; set; }

        public System.Windows.Visibility RealIconVisibility
        {
            get { return IconImage != null ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed; }
        }
        public System.Windows.Visibility GlyphVisibility
        {
            get { return IconImage == null ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed; }
        }

        public string RarityLabel { get { return Rarity == ItemRarity.None ? "" : Localization.RarityName(Rarity.ToString()).ToUpperInvariant(); } }
        public string CategoryShortGlyph { get { return ItemMetadata.GetGlyphForCategory(Category); } }
        public Brush CategoryAccentBrush { get { return Theme.GetCategoryBrush(Category); } }
        public Brush RarityBrush { get { return Theme.GetRarityBrush(Rarity); } }
        public Brush RarityBgBrush { get { return Theme.GetRarityBgBrush(Rarity); } }
        public System.Windows.Visibility RarityVisibility
        {
            get { return Rarity == ItemRarity.None ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible; }
        }

        public string StatsLine
        {
            get
            {
                var p = new List<string>(4);
                if (Damage > 0) p.Add(string.Format("DMG {0:0}", Damage));
                if (Condition > 0) p.Add(string.Format("DUR {0}", Condition));
                if (Price > 0) p.Add(string.Format("${0:N0}", Price));
                if (MaxStackCount > 1) p.Add(string.Format("STK {0}", MaxStackCount));
                if (p.Count == 0 && Tier > 0) p.Add("T" + Tier);
                return string.Join("  ·  ", p);
            }
        }

        public string MetaLine
        {
            get
            {
                var parts = new List<string>(3);
                if (!string.IsNullOrEmpty(SubType)) parts.Add(SubType);
                else parts.Add(Category);
                if (Rank > 0) parts.Add("R" + Rank);
                else if (Tier > 0) parts.Add("T" + Tier);
                return string.Join(" · ", parts);
            }
        }
    }

    public sealed class ArmorSetPiece
    {
        public string Part { get; set; }
        public string ItemId { get; set; }
        public bool Selected { get; set; }
    }

    public sealed class ArmorSetGroup
    {
        public string Key { get; set; }
        public string DisplayName { get; set; }
        public string RarityColor { get; set; }
        public ItemRarity Rarity { get; set; }
        public int Tier { get; set; }
        public List<ArmorSetPiece> Pieces { get; set; }
        public string SearchBlob { get; set; }
        public ImageSource PreviewImage { get; set; }
        public System.Windows.Visibility PreviewImageVisibility
        {
            get { return PreviewImage != null ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed; }
        }

        public string CountLabel { get { return Pieces.Count + (Pieces.Count == 1 ? " pc" : " pcs"); } }
        public string MetaLine
        {
            get
            {
                var p = new List<string> { CountLabel };
                if (Tier > 0) p.Add("Tier " + Tier);
                if (!string.IsNullOrEmpty(RarityColor)) p.Add(RarityColor);
                return string.Join(" · ", p);
            }
        }
        public string RarityLabel { get { return Rarity == ItemRarity.None ? Localization.RarityName("Base").ToUpperInvariant() : Localization.RarityName(Rarity.ToString()).ToUpperInvariant(); } }
        public Brush RarityBrush { get { return Theme.GetRarityBrush(Rarity); } }
        public Brush RarityBgBrush { get { return Theme.GetRarityBgBrush(Rarity); } }
    }

    internal static class ItemMetadata
    {
        private static readonly Regex TierRegex = new Regex(@"(?:^|_)(?:t|tier|lvl|level|l|r)(\d{1,2})(?:_|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly HashSet<string> ArmorParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "Head", "Torso", "TorsoAddon", "Gloves", "Legs", "Shoes" };
        private static readonly HashSet<string> ArmorColors = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "White", "Green", "Blue", "Violet", "Orange" };

        public static string GetGlyphForCategory(string category)
        {
            switch (category)
            {
                case "Weapons": return "⚔";
                case "Firearms": return "⌖";
                case "Craftplans": return "✦";
                case "Throwables": return "◉";
                case "Ammo & Bullets": return "▮";
                case "Potions & Boosters": return "✚";
                case "Mods & Charms": return "◈";
                case "Outfits & Gear": return "⛨";
                case "Collectables": return "▤";
                case "Valuables": return "◆";
                case "Quest & Events": return "⚑";
                case "Tower Raid": return "▲";
                default: return "•";
            }
        }

        public static ItemRarity DetectRarity(string id)
        {
            string l = id.ToLowerInvariant();
            if (l.Contains("exotic")) return ItemRarity.Exotic;
            if (l.Contains("legendary") || l.Contains("_legend")) return ItemRarity.Legendary;
            if (l.Contains("artifact") || l.EndsWith("_orange") || l.Contains("_orange_")) return ItemRarity.Artifact;
            if (l.Contains("unique") || l.EndsWith("_violet") || l.Contains("_violet_")) return ItemRarity.Unique;
            if (l.Contains("uncommon") || l.EndsWith("_green") || l.Contains("_green_")) return ItemRarity.Uncommon;
            if (l.Contains("common") || l.EndsWith("_white") || l.Contains("_white_")) return ItemRarity.Common;
            if (l.Contains("rare") || l.EndsWith("_blue") || l.Contains("_blue_")) return ItemRarity.Rare;
            return ItemRarity.None;
        }

        public static int DetectTier(string id)
        {
            MatchCollection matches = TierRegex.Matches(id);
            int best = 0;
            foreach (Match m in matches)
            {
                int val;
                if (int.TryParse(m.Groups[1].Value, out val) && val >= 1 && val <= 15 && val > best)
                    best = val;
            }
            return best;
        }

        public static string DetectSubType(string id)
        {
            string l = id.ToLowerInvariant();
            if (l.StartsWith("wpn_1hs_")) return "1H Slash";
            if (l.StartsWith("wpn_1hb_")) return "1H Blunt";
            if (l.StartsWith("wpn_15hs_")) return "1.5H Slash";
            if (l.StartsWith("wpn_15hb_")) return "1.5H Blunt";
            if (l.StartsWith("wpn_2hs_")) return "2H Slash";
            if (l.StartsWith("wpn_2hb_")) return "2H Blunt";
            if (l.StartsWith("wpn_2hp_")) return "2H Polearm";
            if (l.StartsWith("wpn_2hr_") || l.StartsWith("wpn_ranged_")) return "Ranged";
            if (l.StartsWith("wpn_axdb_")) return "Crossbow";
            if (l.StartsWith("firearm_")) return "Firearm";
            if (l.StartsWith("outfitset_")) return "Armor Piece";
            if (l.StartsWith("parachute_")) return "Paraglider";
            if (l.StartsWith("ropehook_")) return "Grappling Hook";
            if (l.StartsWith("playershield_")) return "Shield";
            if (l.StartsWith("toolskin_")) return "Tool Skin";
            if (l.StartsWith("charm_")) return "Charm";
            if (l.StartsWith("bleedingmod_")) return "Bleeding Mod";
            if (l.StartsWith("toxicmod_")) return "Toxic Mod";
            if (l.StartsWith("heatmod_")) return "Fire Mod";
            if (l.StartsWith("shockmod_")) return "Shock Mod";
            if (l.StartsWith("impactmod_")) return "Impact Mod";
            if (l.StartsWith("freezemod_")) return "Freeze Mod";
            if (l.StartsWith("craftplan_")) return "Blueprint";
            if (l.StartsWith("ammo_")) return "Ammo";
            if (l.StartsWith("bullet_")) return "Bullet";
            if (l.StartsWith("potion_")) return "Potion";
            if (l.StartsWith("throwable_")) return "Throwable";
            if (l.StartsWith("collectable_")) return "Collectable";
            if (l.StartsWith("valuable_")) return "Valuable";
            return "";
        }

        public static string BuildDisplayName(string id)
        {
            string s = id;
            string[] prefixes = new[]
            {
                "wpn_15hs_", "wpn_15hb_", "wpn_1hs_", "wpn_1hb_",
                "wpn_2hs_", "wpn_2hb_", "wpn_2hp_", "wpn_2hr_",
                "wpn_ranged_", "wpn_axdb_", "wpn_",
                "Craftplan_", "Outfitset_", "Collectable_",
                "TowerRaidPerk_", "TowerRaid_",
                "Throwable_", "Potion_", "Valuable_", "Firearm_",
                "Parachute_", "ToolSkin_", "RopeHook_", "PlayerShield_",
                "BleedingMod_", "ToxicMod_", "HeatMod_", "ShockMod_", "ImpactMod_", "FreezeMod_",
                "Ammo_", "Bullet_", "charm_", "outfit_", "Event_", "Quest_"
            };
            foreach (string p in prefixes)
            {
                if (s.StartsWith(p, StringComparison.OrdinalIgnoreCase))
                {
                    s = s.Substring(p.Length);
                    break;
                }
            }
            s = s.Replace('_', ' ');
            s = Regex.Replace(s, @"([a-z])([A-Z])", "$1 $2");
            s = Regex.Replace(s, @"\bfpp\b", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+", " ").Trim();
            if (s.Length == 0) return id;
            if (char.IsLower(s[0])) s = char.ToUpperInvariant(s[0]) + s.Substring(1);
            return s;
        }

        public static List<ArmorSetGroup> BuildArmorSets(IEnumerable<ItemEntry> allItems)
        {
            var dict = new Dictionary<string, ArmorSetGroup>(StringComparer.OrdinalIgnoreCase);
            foreach (ItemEntry item in allItems)
            {
                if (!item.Name.StartsWith("Outfitset_", StringComparison.OrdinalIgnoreCase)) continue;
                string[] tokens = item.Name.Split('_');
                if (tokens.Length < 3) continue;

                var body = tokens.Skip(1).ToList();
                string color = "";
                if (body.Count > 1 && ArmorColors.Contains(body[body.Count - 1]))
                {
                    color = body[body.Count - 1];
                    body.RemoveAt(body.Count - 1);
                }

                int partIdx = -1;
                for (int i = 0; i < body.Count; i++)
                {
                    if (ArmorParts.Contains(body[i])) { partIdx = i; break; }
                }
                if (partIdx <= 0) continue;

                string part = body[partIdx];
                string baseName = string.Join("_", body.Take(partIdx));
                string suffix = string.Join("_", body.Skip(partIdx + 1));
                string key = baseName + (suffix.Length > 0 ? "_" + suffix : "") + (color.Length > 0 ? "_" + color : "");

                ArmorSetGroup group;
                if (!dict.TryGetValue(key, out group))
                {
                    string pretty = Regex.Replace((baseName + (suffix.Length > 0 ? " " + suffix : "")).Replace('_', ' '), @"([a-z])([A-Z])", "$1 $2");
                    pretty = Regex.Replace(pretty, @"\s+", " ").Trim();
                    ItemRarity rar = MapColorToRarity(color);
                    int tier = DetectTier(key);
                    group = new ArmorSetGroup
                    {
                        Key = key,
                        DisplayName = pretty,
                        RarityColor = color,
                        Rarity = rar,
                        Tier = tier,
                        Pieces = new List<ArmorSetPiece>(),
                        SearchBlob = (pretty + " " + key + " " + rar).ToLowerInvariant()
                    };
                    dict[key] = group;
                }
                group.Pieces.Add(new ArmorSetPiece { Part = part, ItemId = item.Name, Selected = true });
            }

            var partOrder = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { "Head", 0 }, { "Torso", 1 }, { "TorsoAddon", 2 },
                { "Gloves", 3 }, { "Legs", 4 }, { "Shoes", 5 }
            };
            foreach (var g in dict.Values)
                g.Pieces.Sort((a, b) => (partOrder.ContainsKey(a.Part) ? partOrder[a.Part] : 99).CompareTo(partOrder.ContainsKey(b.Part) ? partOrder[b.Part] : 99));

            return dict.Values
                .OrderByDescending(g => g.Pieces.Count >= 5)
                .ThenBy(g => g.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenByDescending(g => (int)g.Rarity)
                .ToList();
        }

        private static ItemRarity MapColorToRarity(string color)
        {
            switch (color.ToLowerInvariant())
            {
                case "orange": return ItemRarity.Artifact;
                case "violet": return ItemRarity.Unique;
                case "blue": return ItemRarity.Rare;
                case "green": return ItemRarity.Uncommon;
                case "white": return ItemRarity.Common;
                default: return ItemRarity.None;
            }
        }
    }

    public sealed class ItemDatabase
    {
        public const string CatAll = "All";
        public const string CatFavorites = "Favorites";

        public static readonly string[] OrderedCategories = new[]
        {
            CatAll, CatFavorites, "Weapons", "Firearms", "Craftplans", "Throwables",
            "Ammo & Bullets", "Potions & Boosters", "Mods & Charms", "Outfits & Gear",
            "Collectables", "Valuables", "Quest & Events", "Tower Raid", "Other"
        };

        public List<ItemEntry> AllItems { get; private set; }
        public List<ArmorSetGroup> ArmorSets { get; private set; }
        public Dictionary<string, int> CategoryCounts { get; private set; }
        public bool PakLoaded { get; private set; }
        public int PakMatchedCount { get; private set; }
        public string PakPath { get; private set; }
        public int LoadedIconsCount { get; private set; }

        private readonly HashSet<string> _favorites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly string _favoritesPath;

        public ItemDatabase()
        {
            AllItems = new List<ItemEntry>(15000);
            CategoryCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            _favoritesPath = ResolveFavoritesPath();
            LoadFavorites();
            LoadEmbeddedItems();
            ArmorSets = ItemMetadata.BuildArmorSets(AllItems);
            RecountCategories();
        }

        public void ApplyPakMetadata(PakLoadResult pak)
        {
            if (pak == null || !pak.Found || pak.Items == null) return;
            PakLoaded = true;
            PakPath = pak.PakPath;
            int matched = 0;

            foreach (ItemEntry item in AllItems)
            {
                PakItemMetadata pm;
                if (!pak.Items.TryGetValue(item.Name, out pm))
                    continue;

                item.HasPakData = true;
                matched++;

                if (pm.HasDamage) item.Damage = pm.Damage;
                if (pm.HasCondition) item.Condition = pm.Condition;
                if (pm.HasPrice) item.Price = pm.Price;
                if (pm.HasMaxStack) item.MaxStackCount = pm.MaxStackCount;
                if (pm.HasRank) item.Rank = pm.Rank;
                if (!string.IsNullOrEmpty(pm.HudIcon)) item.HudIcon = pm.HudIcon;

                // Use real color rarity if ID didn't already indicate Exotic/Legendary
                if (item.Rarity == ItemRarity.None && !string.IsNullOrEmpty(pm.ColorRaw))
                {
                    ItemRarity r = PakDataLoader.ParseColorToRarity(pm.ColorRaw);
                    if (r != ItemRarity.None) item.Rarity = r;
                }

                item.SearchBlob = (item.Name + " " + item.DisplayName + " " + item.SubType + " " + item.Category + " " + item.Rarity + " " + (item.HudIcon ?? "")).ToLowerInvariant();
            }

            PakMatchedCount = matched;
        }

        public void ApplyIcons(IconStore store)
        {
            if (store == null || store.FileCount == 0)
            {
                LoadedIconsCount = 0;
                return;
            }

            int matched = 0;
            foreach (ItemEntry item in AllItems)
            {
                ImageSource img = store.GetIcon(item.HudIcon, item.Name);
                item.IconImage = img;
                if (img != null) matched++;
            }

            // Pick a preview image for each armor set (prefer Torso, then Head, then first available)
            var byId = AllItems.ToDictionary(x => x.Name, x => x.IconImage, StringComparer.OrdinalIgnoreCase);
            foreach (ArmorSetGroup g in ArmorSets)
            {
                ImageSource preview = null;
                string[] preferredParts = { "Torso", "Head", "Gloves", "Legs", "Shoes" };
                foreach (string part in preferredParts)
                {
                    var piece = g.Pieces.FirstOrDefault(p => string.Equals(p.Part, part, StringComparison.OrdinalIgnoreCase));
                    if (piece != null && byId.TryGetValue(piece.ItemId, out preview) && preview != null)
                        break;
                }
                g.PreviewImage = preview;
            }

            LoadedIconsCount = matched;
        }

        private static string ResolveFavoritesPath()
        {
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
                string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DL2ItemSpawner");
                Directory.CreateDirectory(appData);
                return Path.Combine(appData, "dl2_favorites.txt");
            }
        }

        private void LoadFavorites()
        {
            try
            {
                if (!File.Exists(_favoritesPath)) return;
                foreach (string line in File.ReadAllLines(_favoritesPath))
                {
                    string t = line.Trim();
                    if (t.Length > 0) _favorites.Add(t);
                }
            }
            catch { }
        }

        private void SaveFavorites()
        {
            try { File.WriteAllLines(_favoritesPath, _favorites.OrderBy(x => x, StringComparer.OrdinalIgnoreCase)); }
            catch { }
        }

        public bool ToggleFavorite(ItemEntry entry)
        {
            if (entry == null) return false;
            if (_favorites.Contains(entry.Name)) { _favorites.Remove(entry.Name); entry.IsFavorite = false; }
            else { _favorites.Add(entry.Name); entry.IsFavorite = true; }
            RecountFavorites();
            SaveFavorites();
            return entry.IsFavorite;
        }

        private void LoadEmbeddedItems()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream raw = asm.GetManifestResourceStream("DL2ItemSpawner.items.txt.gz"))
            {
                if (raw == null) throw new InvalidOperationException("Embedded item database resource not found.");
                using (var gz = new GZipStream(raw, CompressionMode.Decompress))
                using (var sr = new StreamReader(gz))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        string name = line.Trim();
                        if (name.Length == 0) continue;
                        string cat = Categorize(name);
                        string sub = ItemMetadata.DetectSubType(name);
                        string display = ItemMetadata.BuildDisplayName(name);
                        ItemRarity rarity = ItemMetadata.DetectRarity(name);
                        int tier = ItemMetadata.DetectTier(name);
                        AllItems.Add(new ItemEntry
                        {
                            Name = name,
                            DisplayName = display,
                            SubType = sub,
                            Category = cat,
                            Rarity = rarity,
                            Tier = tier,
                            IsFavorite = _favorites.Contains(name),
                            SearchBlob = (name + " " + display + " " + sub + " " + cat + " " + rarity).ToLowerInvariant()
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
                if (!CategoryCounts.ContainsKey(c)) CategoryCounts[c] = 0;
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
                if (item.IsFavorite) count++;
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

        public List<ItemEntry> Filter(string category, ItemRarity? rarityFilter, string query, string sortMode, bool ascending = false)
        {
            bool allCat = string.IsNullOrEmpty(category) || category == CatAll;
            bool favCat = category == CatFavorites;

            string[] terms = null;
            if (!string.IsNullOrWhiteSpace(query))
                terms = query.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            var result = new List<ItemEntry>(terms == null && allCat && !rarityFilter.HasValue ? AllItems.Count : 512);
            for (int i = 0; i < AllItems.Count; i++)
            {
                ItemEntry item = AllItems[i];
                if (favCat && !item.IsFavorite) continue;
                if (!allCat && !favCat && item.Category != category) continue;
                if (rarityFilter.HasValue && item.Rarity != rarityFilter.Value) continue;
                if (terms != null)
                {
                    bool match = true;
                    for (int t = 0; t < terms.Length; t++)
                    {
                        if (item.SearchBlob.IndexOf(terms[t], StringComparison.Ordinal) < 0)
                        {
                            match = false;
                            break;
                        }
                    }
                    if (!match) continue;
                }
                result.Add(item);
            }

            int dir = ascending ? 1 : -1;
            if (sortMode == "Name")
                result.Sort((a, b) => dir * string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
            else if (sortMode == "Rarity")
                result.Sort((a, b) => { int c = ((int)a.Rarity).CompareTo((int)b.Rarity); return c != 0 ? dir * c : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase); });
            else if (sortMode == "Tier")
                result.Sort((a, b) => { int c = a.Tier.CompareTo(b.Tier); if (c != 0) return dir * c; c = ((int)a.Rarity).CompareTo((int)b.Rarity); return c != 0 ? dir * c : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase); });
            else if (sortMode == "Durability")
                result.Sort((a, b) => { int c = a.Condition.CompareTo(b.Condition); return c != 0 ? dir * c : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase); });
            else if (sortMode == "Price")
                result.Sort((a, b) => { int c = a.Price.CompareTo(b.Price); return c != 0 ? dir * c : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase); });
            else if (sortMode == "Stack")
                result.Sort((a, b) => { int c = a.MaxStackCount.CompareTo(b.MaxStackCount); return c != 0 ? dir * c : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase); });

            return result;
        }

        public List<ArmorSetGroup> FilterArmorSets(string query, ItemRarity? rarityFilter)
        {
            string[] terms = null;
            if (!string.IsNullOrWhiteSpace(query))
                terms = query.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            var result = new List<ArmorSetGroup>(ArmorSets.Count);
            foreach (var g in ArmorSets)
            {
                if (rarityFilter.HasValue && g.Rarity != rarityFilter.Value) continue;
                if (terms != null)
                {
                    bool match = true;
                    foreach (string t in terms)
                        if (g.SearchBlob.IndexOf(t, StringComparison.Ordinal) < 0) { match = false; break; }
                    if (!match) continue;
                }
                result.Add(g);
            }
            return result;
        }
    }
}
