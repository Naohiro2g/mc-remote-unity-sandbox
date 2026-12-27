using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Code2Create.UnitySandbox.World;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Code2Create.UnitySandbox.Server.Persistence;

public sealed record PersistedViewerPose(
    string PoseKey,
    string Dimension,
    double X,
    double Y,
    double Z,
    double Yaw,
    double Pitch,
    bool Flying,
    DateTimeOffset UpdatedAt);

/// <summary>
/// Persists SandboxWorld diffs and hashed viewer poses as uncompressed UTF-8 JSON (current.json / current.prev.json).
/// Uses debounced non-blocking background writes with temp-file fsync, .prev backup, atomic rename, and fail-closed load protection.
/// </summary>
public sealed class WorldPersistenceService : IDisposable
{
    public const string WorldFormatName = "mc-remote-world";
    public const int CurrentFormatVersion = 1;
    public const int MaxViewerPoses = 64;
    public static readonly TimeSpan QuietDebounce = TimeSpan.FromSeconds(2.5);
    public static readonly TimeSpan MaxCoalesceInterval = TimeSpan.FromSeconds(10.0);

    private static readonly Regex Sha256HexRegex = new Regex("^[0-9a-fA-F]{64}$", RegexOptions.Compiled);
    private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly SandboxWorld world;
    private readonly string serverVersion;
    private readonly Func<DateTimeOffset> clock;
    private readonly object poseGate = new object();
    private readonly Dictionary<string, PersistedViewerPose> viewerPoses = new Dictionary<string, PersistedViewerPose>(StringComparer.Ordinal);
    private readonly object scheduleGate = new object();
    private readonly object writeIoGate = new object();
    private readonly SemaphoreSlim wakeSignal = new SemaphoreSlim(0, 1);
    private readonly CancellationTokenSource workerCts = new CancellationTokenSource();
    private readonly Task workerTask;

    private long dirtyGeneration;
    private long savedGeneration;
    private DateTimeOffset firstDirtyUtc;
    private DateTimeOffset lastDirtyUtc;
    private volatile bool isWriteLocked;
    private volatile string? loadError;
    private int disposed;

    public string WorldDirectory { get; }
    public string CurrentFilePath { get; }
    public string PrevFilePath { get; }
    public string TempFilePath { get; }
    public bool IsWriteLocked => isWriteLocked;
    public string? LoadError => loadError;

    public WorldPersistenceService(
        string worldDirectory,
        SandboxWorld world,
        string serverVersion,
        Func<DateTimeOffset>? clock = null)
    {
        if (string.IsNullOrWhiteSpace(worldDirectory))
        {
            throw new ArgumentException("worldDirectory is required.", nameof(worldDirectory));
        }

        WorldDirectory = Path.GetFullPath(worldDirectory);
        CurrentFilePath = Path.Combine(WorldDirectory, "current.json");
        PrevFilePath = Path.Combine(WorldDirectory, "current.prev.json");
        TempFilePath = Path.Combine(WorldDirectory, "current.json.tmp");
        this.world = world ?? throw new ArgumentNullException(nameof(world));
        this.serverVersion = string.IsNullOrWhiteSpace(serverVersion) ? WorldConstants.DefaultServerVersion : serverVersion;
        this.clock = clock ?? (() => DateTimeOffset.UtcNow);

        this.world.BlockDeltaEmitted += OnWorldBlockDelta;
        this.world.WorldReset += OnWorldReset;
        workerTask = Task.Run(RunBackgroundWriterAsync);
    }

    /// <summary>
    /// Resolves the persistence directory according to the 3-tier contract in DEC 2026-12-27-05:
    /// (1) explicit --world-dir / env var (--no-save disables persistence),
    /// (2) LAN profile parent-folder guard resolving upstream mc-remote/worlds/dotnet-sandbox/ or ../worlds/dotnet-sandbox/,
    /// (3) LAN fallback ./world/. Non-LAN mode without explicit directory stays pure in-memory.
    /// </summary>
    public static string? ResolveWorldDirectory(
        string? explicitWorldDir,
        bool noSave,
        bool isLanProfile,
        string? currentDirectory = null,
        string? appBaseDirectory = null)
    {
        if (noSave)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(explicitWorldDir))
        {
            return Path.GetFullPath(explicitWorldDir.Trim());
        }

        if (!isLanProfile)
        {
            return null;
        }

        string cwd = TrimTrailingSeparators(Path.GetFullPath(currentDirectory ?? Directory.GetCurrentDirectory()));
        string baseDir = TrimTrailingSeparators(Path.GetFullPath(appBaseDirectory ?? AppContext.BaseDirectory));
        string anchorDir = cwd;
        if (PathsEqual(cwd, baseDir) && File.Exists(Path.Combine(baseDir, "..", "identity.json")))
        {
            anchorDir = TrimTrailingSeparators(Path.GetFullPath(Path.Combine(baseDir, "..", "..")));
        }

        DirectoryInfo? parentDir = Directory.GetParent(anchorDir);
        if (parentDir != null && string.Equals(parentDir.Name, "mc-remote-dotnet-sandbox-LAN", StringComparison.OrdinalIgnoreCase))
        {
            DirectoryInfo? grandParent = parentDir.Parent;
            DirectoryInfo? greatGrandParent = grandParent?.Parent;
            if (greatGrandParent != null && string.Equals(greatGrandParent.Name, "mc-remote", StringComparison.OrdinalIgnoreCase))
            {
                return Path.Combine(greatGrandParent.FullName, "worlds", "dotnet-sandbox");
            }
            if (grandParent != null && string.Equals(grandParent.Name, "mc-remote", StringComparison.OrdinalIgnoreCase))
            {
                return Path.Combine(grandParent.FullName, "worlds", "dotnet-sandbox");
            }
            return Path.Combine(parentDir.FullName, "worlds", "dotnet-sandbox");
        }

        if (parentDir != null && Directory.Exists(Path.Combine(parentDir.FullName, "worlds")))
        {
            return Path.Combine(parentDir.FullName, "worlds", "dotnet-sandbox");
        }

        return Path.Combine(anchorDir, "world");
    }

    public void LoadInitialState()
    {
        if (!File.Exists(CurrentFilePath))
        {
            isWriteLocked = false;
            loadError = null;
            return;
        }

        try
        {
            string rawJson = File.ReadAllText(CurrentFilePath, Utf8NoBom);
            JObject root = ParseStrictObject(rawJson);

            string? format = GetRequiredString(root, "format");
            if (!string.Equals(format, WorldFormatName, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"不正な format 値です: '{format}'（期待値: '{WorldFormatName}'）。");
            }

            if (!root.TryGetValue("formatVersion", StringComparison.Ordinal, out JToken? versionToken) ||
                versionToken.Type != JTokenType.Integer)
            {
                throw new InvalidDataException("formatVersion が整数ではありません。");
            }

            int formatVersion = versionToken.Value<int>();
            if (formatVersion != CurrentFormatVersion)
            {
                throw new InvalidDataException($"未対応の formatVersion です: {formatVersion}（対応版: {CurrentFormatVersion}）。");
            }

            long worldEpoch = 1;
            if (root.TryGetValue("worldEpoch", StringComparison.Ordinal, out JToken? epochToken) && epochToken.Type != JTokenType.Null)
            {
                if (epochToken.Type != JTokenType.Integer)
                {
                    throw new InvalidDataException("worldEpoch が整数ではありません。");
                }
                worldEpoch = epochToken.Value<long>();
                if (worldEpoch < 1)
                {
                    throw new InvalidDataException($"worldEpoch が不正です: {worldEpoch}。");
                }
            }

            long seq = 0;
            if (root.TryGetValue("seq", StringComparison.Ordinal, out JToken? seqToken) && seqToken.Type != JTokenType.Null)
            {
                if (seqToken.Type != JTokenType.Integer)
                {
                    throw new InvalidDataException("seq が整数ではありません。");
                }
                seq = seqToken.Value<long>();
                if (seq < 0)
                {
                    throw new InvalidDataException($"seq が不正です: {seq}。");
                }
            }

            EasterEggMode easterEggMode = EasterEggMode.PlotOriginColumnsAtTens;
            if (root.TryGetValue("easterEggMode", StringComparison.Ordinal, out JToken? eggToken) && eggToken.Type != JTokenType.Null)
            {
                if (eggToken.Type != JTokenType.String)
                {
                    throw new InvalidDataException("easterEggMode が文字列ではありません。");
                }
                string eggRaw = eggToken.Value<string>()!;
                if (!Enum.TryParse(eggRaw, ignoreCase: false, out easterEggMode) ||
                    !Enum.IsDefined(typeof(EasterEggMode), easterEggMode))
                {
                    throw new InvalidDataException($"未知の easterEggMode です: '{eggRaw}'。");
                }
            }

            if (!root.TryGetValue("regions", StringComparison.Ordinal, out JToken? regionsToken) ||
                regionsToken is not JArray regionsArr)
            {
                throw new InvalidDataException("regions 配列が見つかりません。");
            }

            var regions = ParseRegions(regionsArr, world.Registry);
            var loadedPoses = ParseViewerPoses(root, clock());

            world.LoadState(worldEpoch, seq, easterEggMode, regions, emitReset: false);
            lock (poseGate)
            {
                viewerPoses.Clear();
                foreach (var pose in loadedPoses)
                {
                    viewerPoses[pose.PoseKey] = pose;
                }
            }

            isWriteLocked = false;
            loadError = null;
        }
        catch (Exception ex)
        {
            isWriteLocked = true;
            loadError = $"世界データ ({CurrentFilePath}) の読み込みに失敗したため、元ファイルを保護して自動保存を停止しました: {ex.Message}";
            Console.Error.WriteLine(loadError);
        }
    }

    public IReadOnlyList<PersistedViewerPose> GetViewerPoses()
    {
        lock (poseGate)
        {
            return viewerPoses.Values
                .OrderByDescending(p => p.UpdatedAt)
                .Take(MaxViewerPoses)
                .ToArray();
        }
    }

    public void RecordViewerPose(PersistedViewerPose pose)
    {
        if (pose == null || !Sha256HexRegex.IsMatch(pose.PoseKey))
        {
            return;
        }

        string normalizedKey = pose.PoseKey.ToLowerInvariant();
        var normalizedPose = pose.PoseKey == normalizedKey ? pose : pose with { PoseKey = normalizedKey };

        lock (poseGate)
        {
            viewerPoses[normalizedKey] = normalizedPose;
            TrimViewerPosesLocked();
        }

        MarkDirty();
    }

    public void MarkDirty()
    {
        if (isWriteLocked || Volatile.Read(ref disposed) != 0)
        {
            return;
        }

        DateTimeOffset nowUtc = DateTimeOffset.UtcNow;
        lock (scheduleGate)
        {
            if (dirtyGeneration == savedGeneration)
            {
                firstDirtyUtc = nowUtc;
            }
            lastDirtyUtc = nowUtc;
            dirtyGeneration++;
        }

        try
        {
            wakeSignal.Release();
        }
        catch (SemaphoreFullException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public void FlushSync()
    {
        if (isWriteLocked)
        {
            return;
        }

        lock (writeIoGate)
        {
            if (isWriteLocked)
            {
                return;
            }

            long genToSave;
            lock (scheduleGate)
            {
                if (dirtyGeneration == savedGeneration)
                {
                    return;
                }
                genToSave = dirtyGeneration;
            }

            try
            {
                WorldSnapshot snapshot = world.GetSnapshot();
                EasterEggMode easterEggMode = world.Terrain.EasterEggMode;
                IReadOnlyList<PersistedViewerPose> poses = GetViewerPoses();
                string json = SerializeWorldJson(snapshot, easterEggMode, poses, serverVersion, clock());
                byte[] utf8Bytes = Utf8NoBom.GetBytes(json);

                Directory.CreateDirectory(WorldDirectory);
                WriteFileWithFsync(TempFilePath, utf8Bytes);

                if (File.Exists(CurrentFilePath))
                {
                    byte[] prevBytes = File.ReadAllBytes(CurrentFilePath);
                    string prevTempPath = PrevFilePath + ".tmp";
                    WriteFileWithFsync(prevTempPath, prevBytes);
                    File.Move(prevTempPath, PrevFilePath, overwrite: true);
                }

                File.Move(TempFilePath, CurrentFilePath, overwrite: true);

                lock (scheduleGate)
                {
                    savedGeneration = genToSave;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"世界データ ({CurrentFilePath}) の保存に失敗しました: {ex.Message}");
            }
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        world.BlockDeltaEmitted -= OnWorldBlockDelta;
        world.WorldReset -= OnWorldReset;

        try
        {
            workerCts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        try
        {
            workerTask.Wait(TimeSpan.FromSeconds(2));
        }
        catch
        {
        }

        FlushSync();
        workerCts.Dispose();
        wakeSignal.Dispose();
    }

    private void OnWorldBlockDelta(WorldBlockDeltaEvent _) => MarkDirty();

    private void OnWorldReset(WorldResetEvent _) => MarkDirty();

    private async Task RunBackgroundWriterAsync()
    {
        CancellationToken ct = workerCts.Token;
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await wakeSignal.WaitAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            while (!ct.IsCancellationRequested)
            {
                TimeSpan delay;
                lock (scheduleGate)
                {
                    if (dirtyGeneration == savedGeneration)
                    {
                        break;
                    }
                    DateTimeOffset quietDue = lastDirtyUtc + QuietDebounce;
                    DateTimeOffset maxDue = firstDirtyUtc + MaxCoalesceInterval;
                    DateTimeOffset due = quietDue < maxDue ? quietDue : maxDue;
                    delay = due - DateTimeOffset.UtcNow;
                }

                if (delay > TimeSpan.Zero)
                {
                    try
                    {
                        await Task.Delay(delay, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                    continue;
                }

                FlushSync();
                break;
            }
        }
    }

    private void TrimViewerPosesLocked()
    {
        if (viewerPoses.Count <= MaxViewerPoses)
        {
            return;
        }

        var keysToRemove = viewerPoses.Values
            .OrderByDescending(p => p.UpdatedAt)
            .Skip(MaxViewerPoses)
            .Select(p => p.PoseKey)
            .ToArray();
        for (int i = 0; i < keysToRemove.Length; i++)
        {
            viewerPoses.Remove(keysToRemove[i]);
        }
    }

    private static JObject ParseStrictObject(string rawJson)
    {
        using var stringReader = new StringReader(rawJson);
        using var jsonReader = new JsonTextReader(stringReader)
        {
            DateParseHandling = DateParseHandling.None
        };
        var settings = new JsonLoadSettings
        {
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error,
            CommentHandling = CommentHandling.Ignore
        };
        JToken token = JToken.Load(jsonReader, settings);
        if (token is not JObject obj)
        {
            throw new InvalidDataException("ルート要素が JSON オブジェクトではありません。");
        }
        return obj;
    }

    private static List<WorldBoxChange> ParseRegions(JArray regionsArr, SandboxBlockRegistry registry)
    {
        var list = new List<WorldBoxChange>(regionsArr.Count);
        for (int i = 0; i < regionsArr.Count; i++)
        {
            if (regionsArr[i] is not JObject regionObj)
            {
                throw new InvalidDataException($"regions[{i}] がオブジェクトではありません。");
            }

            JObject boundsObj = regionObj;
            if (regionObj.TryGetValue("bounds", StringComparison.Ordinal, out JToken? nestedBounds))
            {
                if (nestedBounds is not JObject nestedBoundsObj)
                {
                    throw new InvalidDataException($"regions[{i}].bounds がオブジェクトではありません。");
                }
                boundsObj = nestedBoundsObj;
            }

            Int3 min = ParseRequiredInt3(boundsObj, "min", $"regions[{i}].min");
            Int3 max = ParseRequiredInt3(boundsObj, "max", $"regions[{i}].max");
            if (min.X > max.X || min.Y > max.Y || min.Z > max.Z)
            {
                throw new InvalidDataException($"regions[{i}] の min が max を超えています。");
            }
            if (!WorldConstants.IsInBounds(min) || !WorldConstants.IsInBounds(max))
            {
                throw new InvalidDataException($"regions[{i}] の座標が世界範囲外です。");
            }

            if (!regionObj.TryGetValue("block", StringComparison.Ordinal, out JToken? blockToken) ||
                blockToken is not JObject)
            {
                throw new InvalidDataException($"regions[{i}].block がオブジェクトではありません。");
            }

            BlockValue block = registry.ResolveAndValidate(blockToken, $"regions[{i}].block");
            list.Add(new WorldBoxChange(new WorldBox(min, max), block));
        }

        return list;
    }

    private static List<PersistedViewerPose> ParseViewerPoses(JObject root, DateTimeOffset fallbackNow)
    {
        var result = new List<PersistedViewerPose>();
        if (!root.TryGetValue("viewerPoses", StringComparison.Ordinal, out JToken? posesToken) ||
            posesToken.Type == JTokenType.Null)
        {
            return result;
        }

        if (posesToken is not JObject posesObj)
        {
            throw new InvalidDataException("viewerPoses がオブジェクトではありません。");
        }

        foreach (JProperty prop in posesObj.Properties())
        {
            if (!Sha256HexRegex.IsMatch(prop.Name))
            {
                throw new InvalidDataException($"viewerPoses のキーが SHA-256 16進形式（64文字）ではありません: '{prop.Name}'。");
            }
            if (prop.Value is not JObject entryObj)
            {
                throw new InvalidDataException($"viewerPoses['{prop.Name}'] がオブジェクトではありません。");
            }

            string dimension = WorldConstants.DefaultDimension;
            if (entryObj.TryGetValue("dimension", StringComparison.Ordinal, out JToken? dimToken) &&
                dimToken.Type != JTokenType.Null)
            {
                if (dimToken.Type != JTokenType.String)
                {
                    throw new InvalidDataException($"viewerPoses['{prop.Name}'].dimension が文字列ではありません。");
                }
                dimension = dimToken.Value<string>()!;
                if (!string.Equals(dimension, WorldConstants.DefaultDimension, StringComparison.Ordinal))
                {
                    throw new InvalidDataException($"未対応の dimension です: '{dimension}'。");
                }
            }

            if (!entryObj.TryGetValue("pos", StringComparison.Ordinal, out JToken? posToken) ||
                posToken is not JArray posArr || posArr.Count != 3 ||
                !TryReadFiniteDouble(posArr[0], out double x) ||
                !TryReadFiniteDouble(posArr[1], out double y) ||
                !TryReadFiniteDouble(posArr[2], out double z))
            {
                throw new InvalidDataException($"viewerPoses['{prop.Name}'].pos が不正です。");
            }

            if (!entryObj.TryGetValue("yaw", StringComparison.Ordinal, out JToken? yawToken) ||
                !TryReadFiniteDouble(yawToken, out double yaw))
            {
                throw new InvalidDataException($"viewerPoses['{prop.Name}'].yaw が不正です。");
            }

            if (!entryObj.TryGetValue("pitch", StringComparison.Ordinal, out JToken? pitchToken) ||
                !TryReadFiniteDouble(pitchToken, out double pitch))
            {
                throw new InvalidDataException($"viewerPoses['{prop.Name}'].pitch が不正です。");
            }

            bool flying = false;
            if (entryObj.TryGetValue("flying", StringComparison.Ordinal, out JToken? flyingToken) &&
                flyingToken.Type != JTokenType.Null)
            {
                if (flyingToken.Type != JTokenType.Boolean)
                {
                    throw new InvalidDataException($"viewerPoses['{prop.Name}'].flying が真偽値ではありません。");
                }
                flying = flyingToken.Value<bool>();
            }

            DateTimeOffset updatedAt = fallbackNow;
            if (entryObj.TryGetValue("updatedAt", StringComparison.Ordinal, out JToken? updatedToken) &&
                updatedToken.Type == JTokenType.String &&
                DateTimeOffset.TryParse(
                    updatedToken.Value<string>(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out DateTimeOffset parsedUpdatedAt))
            {
                updatedAt = parsedUpdatedAt;
            }

            result.Add(new PersistedViewerPose(
                prop.Name.ToLowerInvariant(),
                dimension,
                x,
                y,
                z,
                SandboxWireNumbers.NormalizeYaw(yaw),
                Math.Clamp(pitch, -90.0, 90.0),
                flying,
                updatedAt));
        }

        return result
            .OrderByDescending(p => p.UpdatedAt)
            .Take(MaxViewerPoses)
            .ToList();
    }

    private static string SerializeWorldJson(
        WorldSnapshot snapshot,
        EasterEggMode easterEggMode,
        IReadOnlyList<PersistedViewerPose> poses,
        string serverVersion,
        DateTimeOffset savedAt)
    {
        var regionsArr = new JArray();
        for (int i = 0; i < snapshot.Regions.Count; i++)
        {
            WorldBoxChange region = snapshot.Regions[i];
            regionsArr.Add(new JObject
            {
                ["min"] = new JArray(region.Bounds.Min.X, region.Bounds.Min.Y, region.Bounds.Min.Z),
                ["max"] = new JArray(region.Bounds.Max.X, region.Bounds.Max.Y, region.Bounds.Max.Z),
                ["block"] = region.Block.ToJson()
            });
        }

        var posesObj = new JObject();
        for (int i = 0; i < poses.Count; i++)
        {
            PersistedViewerPose pose = poses[i];
            posesObj[pose.PoseKey] = new JObject
            {
                ["dimension"] = pose.Dimension,
                ["pos"] = new JArray(
                    SandboxWireNumbers.Position(pose.X),
                    SandboxWireNumbers.Position(pose.Y),
                    SandboxWireNumbers.Position(pose.Z)),
                ["yaw"] = SandboxWireNumbers.Yaw(pose.Yaw),
                ["pitch"] = SandboxWireNumbers.Pitch(pose.Pitch),
                ["flying"] = pose.Flying,
                ["updatedAt"] = pose.UpdatedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)
            };
        }

        var root = new JObject
        {
            ["format"] = WorldFormatName,
            ["formatVersion"] = CurrentFormatVersion,
            ["savedAt"] = savedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            ["serverVersion"] = serverVersion,
            ["worldEpoch"] = snapshot.WorldEpoch,
            ["seq"] = snapshot.Seq,
            ["easterEggMode"] = easterEggMode.ToString(),
            ["regions"] = regionsArr,
            ["viewerPoses"] = posesObj
        };

        return root.ToString(Formatting.Indented) + "\n";
    }

    private static void WriteFileWithFsync(string path, byte[] bytes)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        fs.Write(bytes, 0, bytes.Length);
        fs.Flush(flushToDisk: true);
    }

    private static string GetRequiredString(JObject obj, string key)
    {
        if (!obj.TryGetValue(key, StringComparison.Ordinal, out JToken? token) || token.Type != JTokenType.String)
        {
            throw new InvalidDataException($"{key} が文字列ではありません。");
        }
        return token.Value<string>()!;
    }

    private static Int3 ParseRequiredInt3(JObject obj, string key, string label)
    {
        if (!obj.TryGetValue(key, StringComparison.Ordinal, out JToken? token) ||
            token is not JArray arr || arr.Count != 3 ||
            arr[0].Type != JTokenType.Integer ||
            arr[1].Type != JTokenType.Integer ||
            arr[2].Type != JTokenType.Integer)
        {
            throw new InvalidDataException($"{label} が 3 要素の整数配列ではありません。");
        }
        return new Int3(arr[0].Value<int>(), arr[1].Value<int>(), arr[2].Value<int>());
    }

    private static bool TryReadFiniteDouble(JToken token, out double value)
    {
        value = 0.0;
        if (token.Type != JTokenType.Integer && token.Type != JTokenType.Float)
        {
            return false;
        }
        try
        {
            value = token.Value<double>();
            return SandboxWireNumbers.IsFinite(value);
        }
        catch (OverflowException)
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
