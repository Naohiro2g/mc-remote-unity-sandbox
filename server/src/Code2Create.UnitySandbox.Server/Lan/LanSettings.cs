using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace Code2Create.UnitySandbox.Server.Lan
{
    public sealed class LanSettings
    {
        // Runtime-only bind toggle; never persisted so every restart begins on 127.0.0.1 (DEC 2026-12-20-01 / 2026-12-27-02).
        [JsonIgnore]
        public bool LanOpen { get; set; }
        public int HttpPort { get; set; } = LanSettingsStore.DefaultHttpPort;
        public int TcpPort { get; set; } = World.WorldConstants.DefaultTcpPort;
        public int MaxSetBlocksVolume { get; set; } = World.WorldConstants.DefaultMaxSetBlocksVolume;
        public int BuildRange { get; set; } = World.WorldConstants.DefaultBuildRange;
    }

    public static class LanSettingsStore
    {
        public const int DefaultHttpPort = 8701;

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            ContractResolver = new CamelCasePropertyNamesContractResolver()
        };

        public static string ResolveSettingsPath(
            string? explicitSettingsPath,
            out bool usesParentPath,
            out string anchorDirectory,
            string? currentDirectory = null,
            string? appBaseDirectory = null)
        {
            string cwd = TrimTrailingSeparators(Path.GetFullPath(currentDirectory ?? Directory.GetCurrentDirectory()));
            if (!string.IsNullOrWhiteSpace(explicitSettingsPath))
            {
                usesParentPath = false;
                anchorDirectory = cwd;
                return Path.GetFullPath(explicitSettingsPath.Trim());
            }

            string baseDir = TrimTrailingSeparators(Path.GetFullPath(appBaseDirectory ?? AppContext.BaseDirectory));
            anchorDirectory = cwd;
            if (PathsEqual(cwd, baseDir) && File.Exists(Path.Combine(baseDir, "..", "identity.json")))
            {
                anchorDirectory = TrimTrailingSeparators(Path.GetFullPath(Path.Combine(baseDir, "..", "..")));
            }

            DirectoryInfo? parentDir = Directory.GetParent(anchorDirectory);
            if (parentDir != null)
            {
                string parentSettings = Path.Combine(parentDir.FullName, "settings.json");
                if (string.Equals(parentDir.Name, "mc-remote-dotnet-sandbox-LAN", StringComparison.OrdinalIgnoreCase) ||
                    File.Exists(parentSettings))
                {
                    usesParentPath = true;
                    return parentSettings;
                }
            }

            usesParentPath = false;
            return Path.Combine(anchorDirectory, "settings.json");
        }

        public static LanSettings LoadWithMigration(
            string? explicitSettingsPath,
            out string resolvedSettingsPath,
            int defaultHttpPort = DefaultHttpPort,
            int defaultTcpPort = World.WorldConstants.DefaultTcpPort,
            int defaultMaxSetBlocksVolume = World.WorldConstants.DefaultMaxSetBlocksVolume,
            int defaultBuildRange = World.WorldConstants.DefaultBuildRange,
            string? currentDirectory = null,
            string? appBaseDirectory = null)
        {
            resolvedSettingsPath = ResolveSettingsPath(
                explicitSettingsPath,
                out bool usesParentPath,
                out string anchorDirectory,
                currentDirectory,
                appBaseDirectory);

            if (!usesParentPath || File.Exists(resolvedSettingsPath))
            {
                return LoadOrDefault(resolvedSettingsPath, defaultHttpPort, defaultTcpPort, defaultMaxSetBlocksVolume, defaultBuildRange);
            }

            string? legacyPath = FindLegacySettingsPath(anchorDirectory);
            if (legacyPath != null && IsValidJsonObjectFile(legacyPath))
            {
                LanSettings migrated = LoadOrDefault(legacyPath, defaultHttpPort, defaultTcpPort, defaultMaxSetBlocksVolume, defaultBuildRange);
                try
                {
                    Save(resolvedSettingsPath, migrated);
                }
                catch
                {
                }
                return migrated;
            }

            return LoadOrDefault(resolvedSettingsPath, defaultHttpPort, defaultTcpPort, defaultMaxSetBlocksVolume, defaultBuildRange);
        }

        public static LanSettings LoadOrDefault(
            string? filePath,
            int defaultHttpPort = DefaultHttpPort,
            int defaultTcpPort = World.WorldConstants.DefaultTcpPort,
            int defaultMaxSetBlocksVolume = World.WorldConstants.DefaultMaxSetBlocksVolume,
            int defaultBuildRange = World.WorldConstants.DefaultBuildRange)
        {
            var fallback = new LanSettings
            {
                LanOpen = false,
                HttpPort = defaultHttpPort,
                TcpPort = defaultTcpPort,
                MaxSetBlocksVolume = defaultMaxSetBlocksVolume,
                BuildRange = defaultBuildRange
            };

            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return fallback;
            }

            try
            {
                string raw = File.ReadAllText(filePath, Encoding.UTF8);
                var loaded = JsonConvert.DeserializeObject<LanSettings>(raw, JsonSettings);
                if (loaded == null)
                {
                    return fallback;
                }

                return new LanSettings
                {
                    LanOpen = false,
                    HttpPort = IsValidPort(loaded.HttpPort) ? loaded.HttpPort : defaultHttpPort,
                    TcpPort = IsValidPort(loaded.TcpPort) ? loaded.TcpPort : defaultTcpPort,
                    MaxSetBlocksVolume = loaded.MaxSetBlocksVolume > 0 ? loaded.MaxSetBlocksVolume : defaultMaxSetBlocksVolume,
                    BuildRange = loaded.BuildRange >= 0 ? loaded.BuildRange : defaultBuildRange
                };
            }
            catch
            {
                return fallback;
            }
        }

        public static void Save(string? filePath, LanSettings settings)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return;
            }
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            string fullPath = Path.GetFullPath(filePath);
            string? dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonConvert.SerializeObject(settings, JsonSettings) + "\n";
            string tempPath = fullPath + ".tmp." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(tempPath, json, Utf8NoBom);
                File.Move(tempPath, fullPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { }
                }
            }
        }

        private static bool IsValidPort(int port) => port > 0 && port <= 65535;

        private static string? FindLegacySettingsPath(string anchorDirectory)
        {
            string localSettings = Path.Combine(anchorDirectory, "settings.json");
            if (File.Exists(localSettings))
            {
                return localSettings;
            }

            DirectoryInfo? parentDir = Directory.GetParent(anchorDirectory);
            if (parentDir == null || !parentDir.Exists)
            {
                return null;
            }

            var candidates = new List<(int[] Version, DateTime LastWriteUtc, string Path)>();
            foreach (DirectoryInfo sibling in parentDir.EnumerateDirectories())
            {
                if (PathsEqual(TrimTrailingSeparators(sibling.FullName), anchorDirectory))
                {
                    continue;
                }
                string candidatePath = Path.Combine(sibling.FullName, "settings.json");
                if (!File.Exists(candidatePath))
                {
                    continue;
                }
                candidates.Add((ParseVersionKey(sibling.Name), File.GetLastWriteTimeUtc(candidatePath), candidatePath));
            }

            if (candidates.Count == 0)
            {
                return null;
            }

            candidates.Sort((a, b) =>
            {
                int cmp = CompareVersionKeysDescending(a.Version, b.Version);
                if (cmp != 0) return cmp;
                return b.LastWriteUtc.CompareTo(a.LastWriteUtc);
            });
            return candidates[0].Path;
        }

        private static int[] ParseVersionKey(string directoryName)
        {
            var segments = new List<int>();
            int i = 0;
            while (i < directoryName.Length && segments.Count < 4)
            {
                if (!char.IsAsciiDigit(directoryName[i]))
                {
                    if (segments.Count > 0) break;
                    return Array.Empty<int>();
                }
                int start = i;
                while (i < directoryName.Length && char.IsAsciiDigit(directoryName[i])) i++;
                if (int.TryParse(directoryName.AsSpan(start, i - start), out int value))
                {
                    segments.Add(value);
                }
                if (i < directoryName.Length && directoryName[i] == '.')
                {
                    i++;
                    continue;
                }
                break;
            }
            return segments.ToArray();
        }

        private static int CompareVersionKeysDescending(int[] left, int[] right)
        {
            if (left.Length == 0 && right.Length == 0) return 0;
            if (left.Length == 0) return 1;
            if (right.Length == 0) return -1;

            int len = Math.Max(left.Length, right.Length);
            for (int i = 0; i < len; i++)
            {
                int l = i < left.Length ? left[i] : 0;
                int r = i < right.Length ? right[i] : 0;
                int cmp = r.CompareTo(l);
                if (cmp != 0) return cmp;
            }
            return 0;
        }

        private static bool IsValidJsonObjectFile(string path)
        {
            try
            {
                string raw = File.ReadAllText(path, Encoding.UTF8);
                return JToken.Parse(raw) is JObject;
            }
            catch
            {
                return false;
            }
        }

        private static string TrimTrailingSeparators(string path) =>
            Path.TrimEndingDirectorySeparator(path);

        private static bool PathsEqual(string left, string right) =>
            string.Equals(
                left,
                right,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }
}
