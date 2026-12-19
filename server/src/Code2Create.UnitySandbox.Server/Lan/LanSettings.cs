using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace Code2Create.UnitySandbox.Server.Lan
{
    public sealed class LanSettings
    {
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
                    LanOpen = loaded.LanOpen,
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
    }
}
