using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DL2ItemSpawner
{
    public sealed class PakItemMetadata
    {
        public string Id { get; set; }
        public string ParentId { get; set; }
        public string CategoryType { get; set; }
        public string ColorRaw { get; set; }
        public string HudIcon { get; set; }
        public string ItemType { get; set; }
        public string DisplayNameKey { get; set; }
        public float Damage { get; set; }
        public int Condition { get; set; }
        public int Price { get; set; }
        public int MaxStackCount { get; set; }
        public int Rank { get; set; }
        public bool HasDamage { get; set; }
        public bool HasCondition { get; set; }
        public bool HasPrice { get; set; }
        public bool HasMaxStack { get; set; }
        public bool HasRank { get; set; }
    }

    public sealed class PakLoadResult
    {
        public bool Found { get; set; }
        public string PakPath { get; set; }
        public int ScrFilesParsed { get; set; }
        public Dictionary<string, PakItemMetadata> Items { get; set; }
        public string Error { get; set; }

        public PakLoadResult()
        {
            Items = new Dictionary<string, PakItemMetadata>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static class PakDataLoader
    {
        private static readonly Regex ItemHeaderRx = new Regex(
            @"Item\s*\(\s*""([^""]+)""\s*,\s*([A-Za-z0-9_]+)\s*\)\s*\{",
            RegexOptions.Compiled);

        private static readonly Regex UseRx = new Regex(@"\buse\s+([A-Za-z0-9_]+)\s*\(\s*\)", RegexOptions.Compiled);
        private static readonly Regex DamageRx = new Regex(@"\bDamage\s*\(\s*([0-9]+(?:\.[0-9]+)?)\s*\)", RegexOptions.Compiled);
        private static readonly Regex PriceRx = new Regex(@"\bPrice\s*\(\s*([0-9]+)\s*\)", RegexOptions.Compiled);
        private static readonly Regex CondRx = new Regex(@"\bCondition\s*\(\s*([0-9]+)\s*\)", RegexOptions.Compiled);
        private static readonly Regex StackRx = new Regex(@"\bMaxStackCount\s*\(\s*([0-9]+)\s*\)", RegexOptions.Compiled);
        private static readonly Regex RankRx = new Regex(@"\bRank\s*\(\s*([0-9]+)\s*\)", RegexOptions.Compiled);
        private static readonly Regex ColorRx = new Regex(@"\bColor\s*\(\s*([A-Za-z0-9_]+)\s*\)", RegexOptions.Compiled);
        private static readonly Regex HudIconRx = new Regex(@"\bHudIcon\s*\(\s*""([^""]+)""\s*\)", RegexOptions.Compiled);
        private static readonly Regex ItemTypeRx = new Regex(@"\bItemType\s*\(\s*([A-Za-z0-9_]+)\s*\)", RegexOptions.Compiled);
        private static readonly Regex NameRx = new Regex(@"\bName\s*\(\s*""([^""]+)""\s*\)", RegexOptions.Compiled);

        public static string AutoDetectDataPak()
        {
            var candidates = new List<string>();

            // 1. Check standard Steam / Epic paths
            candidates.Add(@"C:\Program Files (x86)\Steam\steamapps\common\Dying Light 2\ph\source\data0.pak");
            candidates.Add(@"C:\Program Files\Steam\steamapps\common\Dying Light 2\ph\source\data0.pak");
            candidates.Add(@"D:\SteamLibrary\steamapps\common\Dying Light 2\ph\source\data0.pak");
            candidates.Add(@"E:\SteamLibrary\steamapps\common\Dying Light 2\ph\source\data0.pak");
            candidates.Add(@"C:\Program Files\Epic Games\DyingLight2\ph\source\data0.pak");

            // 2. Check Steam registry + libraryfolders.vdf
            try
            {
                string steamPath = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (!string.IsNullOrEmpty(steamPath))
                {
                    steamPath = steamPath.Replace('/', '\\');
                    candidates.Add(Path.Combine(steamPath, @"steamapps\common\Dying Light 2\ph\source\data0.pak"));

                    string vdf = Path.Combine(steamPath, @"steamapps\libraryfolders.vdf");
                    if (File.Exists(vdf))
                    {
                        string content = File.ReadAllText(vdf);
                        foreach (Match m in Regex.Matches(content, "\"path\"\\s+\"([^\"]+)\""))
                        {
                            string lib = m.Groups[1].Value.Replace(@"\\", @"\");
                            candidates.Add(Path.Combine(lib, @"steamapps\common\Dying Light 2\ph\source\data0.pak"));
                        }
                    }
                }
            }
            catch { }

            // 3. Check running DL2 process path
            try
            {
                var procs = System.Diagnostics.Process.GetProcessesByName(SpawnerEngine.ProcessName);
                if (procs.Length > 0 && procs[0].MainModule != null)
                {
                    string exePath = procs[0].MainModule.FileName;
                    // Typically ...\Dying Light 2\ph\work\bin\x64\DyingLightGame_x64_rwdi.exe
                    DirectoryInfo di = new DirectoryInfo(Path.GetDirectoryName(exePath));
                    for (int i = 0; i < 6 && di != null; i++)
                    {
                        candidates.Add(Path.Combine(di.FullName, @"ph\source\data0.pak"));
                        candidates.Add(Path.Combine(di.FullName, @"source\data0.pak"));
                        di = di.Parent;
                    }
                }
            }
            catch { }

            foreach (string c in candidates)
            {
                if (!string.IsNullOrEmpty(c) && File.Exists(c))
                    return c;
            }
            return null;
        }

        public static PakLoadResult LoadFromPak(string pakPath, Action<int, int, string> onProgress)
        {
            var result = new PakLoadResult { PakPath = pakPath };
            if (string.IsNullOrEmpty(pakPath) || !File.Exists(pakPath))
            {
                result.Error = "data0.pak not found.";
                return result;
            }

            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(pakPath))
                {
                    var scrEntries = new List<ZipArchiveEntry>();
                    foreach (ZipArchiveEntry e in zip.Entries)
                    {
                        if (e.FullName.StartsWith("scripts/inventory/", StringComparison.OrdinalIgnoreCase) &&
                            e.FullName.EndsWith(".scr", StringComparison.OrdinalIgnoreCase))
                        {
                            scrEntries.Add(e);
                        }
                    }

                    int total = scrEntries.Count;
                    for (int i = 0; i < total; i++)
                    {
                        ZipArchiveEntry entry = scrEntries[i];
                        if (onProgress != null)
                            onProgress(i + 1, total, Path.GetFileName(entry.FullName));

                        string text;
                        using (Stream s = entry.Open())
                        using (var sr = new StreamReader(s))
                        {
                            text = sr.ReadToEnd();
                        }

                        ParseScrContent(text, result.Items);
                        result.ScrFilesParsed++;
                    }
                }

                // Second pass: resolve single/multi-level "use Parent()" inheritance
                ResolveInheritance(result.Items);

                result.Found = true;
                return result;
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                return result;
            }
        }

        private static void ParseScrContent(string text, Dictionary<string, PakItemMetadata> map)
        {
            MatchCollection headers = ItemHeaderRx.Matches(text);
            for (int i = 0; i < headers.Count; i++)
            {
                Match h = headers[i];
                string id = h.Groups[1].Value.Trim();
                string catType = h.Groups[2].Value.Trim();

                int blockStart = h.Index + h.Length;
                int depth = 1;
                int pos = blockStart;
                int len = text.Length;
                while (pos < len && depth > 0)
                {
                    char c = text[pos];
                    if (c == '{') depth++;
                    else if (c == '}') depth--;
                    pos++;
                }

                if (pos <= blockStart) continue;
                string body = text.Substring(blockStart, pos - blockStart - 1);

                PakItemMetadata meta;
                if (!map.TryGetValue(id, out meta))
                {
                    meta = new PakItemMetadata { Id = id, CategoryType = catType };
                    map[id] = meta;
                }
                else if (string.IsNullOrEmpty(meta.CategoryType))
                {
                    meta.CategoryType = catType;
                }

                Match m;
                if ((m = UseRx.Match(body)).Success && string.IsNullOrEmpty(meta.ParentId))
                    meta.ParentId = m.Groups[1].Value;

                if ((m = DamageRx.Match(body)).Success)
                {
                    float dmg;
                    if (float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out dmg))
                    {
                        meta.Damage = dmg;
                        meta.HasDamage = true;
                    }
                }
                if ((m = PriceRx.Match(body)).Success)
                {
                    int pr;
                    if (int.TryParse(m.Groups[1].Value, out pr))
                    {
                        meta.Price = pr;
                        meta.HasPrice = true;
                    }
                }
                if ((m = CondRx.Match(body)).Success)
                {
                    int cond;
                    if (int.TryParse(m.Groups[1].Value, out cond))
                    {
                        meta.Condition = cond;
                        meta.HasCondition = true;
                    }
                }
                if ((m = StackRx.Match(body)).Success)
                {
                    int stk;
                    if (int.TryParse(m.Groups[1].Value, out stk))
                    {
                        meta.MaxStackCount = stk;
                        meta.HasMaxStack = true;
                    }
                }
                if ((m = RankRx.Match(body)).Success)
                {
                    int rnk;
                    if (int.TryParse(m.Groups[1].Value, out rnk))
                    {
                        meta.Rank = rnk;
                        meta.HasRank = true;
                    }
                }
                if ((m = ColorRx.Match(body)).Success)
                    meta.ColorRaw = m.Groups[1].Value;
                if ((m = HudIconRx.Match(body)).Success)
                    meta.HudIcon = m.Groups[1].Value;
                if ((m = ItemTypeRx.Match(body)).Success)
                    meta.ItemType = m.Groups[1].Value;
                if ((m = NameRx.Match(body)).Success)
                    meta.DisplayNameKey = m.Groups[1].Value;
            }
        }

        private static void ResolveInheritance(Dictionary<string, PakItemMetadata> map)
        {
            foreach (PakItemMetadata item in map.Values)
            {
                string parentId = item.ParentId;
                int guard = 0;
                while (!string.IsNullOrEmpty(parentId) && guard < 6)
                {
                    PakItemMetadata parent;
                    if (!map.TryGetValue(parentId, out parent) || ReferenceEquals(parent, item))
                        break;

                    if (!item.HasDamage && parent.HasDamage) { item.Damage = parent.Damage; item.HasDamage = true; }
                    if (!item.HasPrice && parent.HasPrice) { item.Price = parent.Price; item.HasPrice = true; }
                    if (!item.HasCondition && parent.HasCondition) { item.Condition = parent.Condition; item.HasCondition = true; }
                    if (!item.HasMaxStack && parent.HasMaxStack) { item.MaxStackCount = parent.MaxStackCount; item.HasMaxStack = true; }
                    if (!item.HasRank && parent.HasRank) { item.Rank = parent.Rank; item.HasRank = true; }
                    if (string.IsNullOrEmpty(item.ColorRaw) && !string.IsNullOrEmpty(parent.ColorRaw)) item.ColorRaw = parent.ColorRaw;
                    if (string.IsNullOrEmpty(item.HudIcon) && !string.IsNullOrEmpty(parent.HudIcon)) item.HudIcon = parent.HudIcon;
                    if (string.IsNullOrEmpty(item.ItemType) && !string.IsNullOrEmpty(parent.ItemType)) item.ItemType = parent.ItemType;
                    if (string.IsNullOrEmpty(item.DisplayNameKey) && !string.IsNullOrEmpty(parent.DisplayNameKey)) item.DisplayNameKey = parent.DisplayNameKey;

                    parentId = parent.ParentId;
                    guard++;
                }
            }
        }

        public static ItemRarity ParseColorToRarity(string colorRaw)
        {
            if (string.IsNullOrEmpty(colorRaw)) return ItemRarity.None;
            string l = colorRaw.ToLowerInvariant();
            if (l.Contains("exotic") || l.Contains("red") || l.Contains("platinum")) return ItemRarity.Exotic;
            if (l.Contains("legend") || l.Contains("gold")) return ItemRarity.Legendary;
            if (l.Contains("orange") || l.Contains("artifact")) return ItemRarity.Artifact;
            if (l.Contains("violet") || l.Contains("purple") || l.Contains("unique")) return ItemRarity.Unique;
            if (l.Contains("blue") || l.Contains("rare")) return ItemRarity.Rare;
            if (l.Contains("green") || l.Contains("uncommon")) return ItemRarity.Uncommon;
            if (l.Contains("white") || l.Contains("common")) return ItemRarity.Common;
            return ItemRarity.None;
        }
    }
}
