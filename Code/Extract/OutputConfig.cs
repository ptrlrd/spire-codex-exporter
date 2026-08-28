using System;
using System.IO;

namespace SpireExtractor.Extract;

internal static class OutputConfig {
    private static string ConfigPath(string file) {
        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SpireExtractor");
        return Path.Combine(dir, file);
    }

    public static string Load() {
        try {
            string p = ConfigPath("output-dir.txt");
            if (!File.Exists(p)) return null;
            string val = File.ReadAllText(p).Trim();
            return string.IsNullOrWhiteSpace(val) ? null : val;
        } catch { return null; }
    }

    public static void Save(string path) {
        try {
            string p = ConfigPath("output-dir.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, path);
        } catch {  }
    }

    public static Dictionary<string, string> LoadSettings() {
        var map = new Dictionary<string, string>();
        try {
            string p = ConfigPath("settings.txt");
            if (!File.Exists(p)) return map;
            foreach (string line in File.ReadAllLines(p)) {
                int eq = line.IndexOf('=');
                if (eq > 0) map[line[..eq].Trim()] = line[(eq + 1)..].Trim();
            }
        } catch {  }
        return map;
    }

    public static void SaveSettings(Dictionary<string, string> map) {
        try {
            string p = ConfigPath("settings.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllLines(p, map.Select(kv => $"{kv.Key}={kv.Value}"));
        } catch {  }
    }
}
