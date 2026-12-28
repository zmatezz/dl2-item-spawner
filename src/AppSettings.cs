using System;
using System.Collections.Generic;
using System.IO;

namespace DL2ItemSpawner
{
    public sealed class AppSettings
    {
        public string Language { get; set; }
        public bool OnboardingDone { get; set; }

        private readonly string _path;

        public AppSettings()
        {
            _path = ResolvePath();
            Load();
        }

        private static string ResolvePath()
        {
            try
            {
                string exeDir = AppDomain.CurrentDomain.BaseDirectory;
                string candidate = Path.Combine(exeDir, "dl2_settings.ini");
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
                return Path.Combine(appData, "dl2_settings.ini");
            }
        }

        public void Load()
        {
            Language = "";
            OnboardingDone = false;
            try
            {
                if (!File.Exists(_path)) return;
                foreach (string raw in File.ReadAllLines(_path))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string v = line.Substring(eq + 1).Trim();
                    if (k == "language") Language = v;
                    else if (k == "onboarding_done") OnboardingDone = (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                }
            }
            catch { }
        }

        public void Save()
        {
            try
            {
                var lines = new List<string>
                {
                    "language=" + (Language ?? ""),
                    "onboarding_done=" + (OnboardingDone ? "1" : "0")
                };
                File.WriteAllLines(_path, lines);
            }
            catch { }
        }
    }
}
