using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DL2ItemSpawner
{
    /// <summary>
    /// Loads real item PNG/JPG icons from a local "icons\" folder next to the executable.
    /// Users can populate this folder by extracting gui_common_pc.rpack with a community tool.
    /// </summary>
    public sealed class IconStore
    {
        private readonly Dictionary<string, string> _fileIndex = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ImageSource> _cache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private readonly object _lock = new object();

        public string IconsDirectory { get; private set; }
        public int FileCount { get { return _fileIndex.Count; } }

        public IconStore()
        {
            Reload();
        }

        public void Reload()
        {
            lock (_lock)
            {
                _fileIndex.Clear();
                _cache.Clear();
                IconsDirectory = FindIconsFolder();
                if (string.IsNullOrEmpty(IconsDirectory) || !Directory.Exists(IconsDirectory))
                    return;

                var exts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".bmp" };
                try
                {
                    foreach (string file in Directory.EnumerateFiles(IconsDirectory, "*.*", SearchOption.AllDirectories))
                    {
                        string ext = Path.GetExtension(file);
                        if (!exts.Contains(ext)) continue;

                        string key = Path.GetFileNameWithoutExtension(file);
                        if (!string.IsNullOrEmpty(key) && !_fileIndex.ContainsKey(key))
                            _fileIndex[key] = file;
                    }
                }
                catch { }
            }
        }

        private static string FindIconsFolder()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string local = Path.Combine(exeDir, "icons");
            if (Directory.Exists(local)) return local;

            string appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "DL2ItemSpawner",
                "icons");
            if (Directory.Exists(appData)) return appData;

            return null;
        }

        public ImageSource GetIcon(string hudIcon, string itemId)
        {
            if (_fileIndex.Count == 0) return null;

            string path = ResolvePath(hudIcon, itemId);
            if (path == null) return null;

            lock (_lock)
            {
                ImageSource cached;
                if (_cache.TryGetValue(path, out cached))
                    return cached;

                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(path, UriKind.Absolute);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.DecodePixelWidth = 96;
                    bmp.EndInit();
                    bmp.Freeze();
                    _cache[path] = bmp;
                    return bmp;
                }
                catch
                {
                    _cache[path] = null;
                    return null;
                }
            }
        }

        private string ResolvePath(string hudIcon, string itemId)
        {
            string path;
            if (!string.IsNullOrEmpty(hudIcon))
            {
                if (_fileIndex.TryGetValue(hudIcon, out path)) return path;
                if (_fileIndex.TryGetValue("ico_" + hudIcon, out path)) return path;
                if (_fileIndex.TryGetValue("icon_" + hudIcon, out path)) return path;
            }
            if (!string.IsNullOrEmpty(itemId))
            {
                if (_fileIndex.TryGetValue(itemId, out path)) return path;
                string lower = itemId.ToLowerInvariant();
                if (_fileIndex.TryGetValue(lower, out path)) return path;
            }
            return null;
        }
    }
}
