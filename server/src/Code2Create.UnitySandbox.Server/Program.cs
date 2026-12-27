using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Code2Create.UnitySandbox.Server;
using Code2Create.UnitySandbox.Server.Lan;
using Code2Create.UnitySandbox.Server.Persistence;
using Code2Create.UnitySandbox.Server.Sync;
using Code2Create.UnitySandbox.World;
using Newtonsoft.Json.Linq;

string listenUrl = "http://127.0.0.1:5080";
bool explicitListenUrl = false;
string? webRoot = null;
string tcpHost = "127.0.0.1";
bool explicitTcpHost = false;
int tcpPort = WorldConstants.DefaultTcpPort;
bool explicitTcpPort = false;
string? explicitServerVersion = null;
string? profile = null;
int httpPort = LanSettingsStore.DefaultHttpPort;
bool explicitHttpPort = false;
string? settingsPath = null;
string? worldDirRaw = Environment.GetEnvironmentVariable("UNITY_SANDBOX_WORLD_DIR");
string? noSaveEnv = Environment.GetEnvironmentVariable("UNITY_SANDBOX_NO_SAVE");
bool noSave = string.Equals(noSaveEnv, "1", StringComparison.Ordinal) ||
              string.Equals(noSaveEnv, "true", StringComparison.OrdinalIgnoreCase);
bool openBrowser = false;
bool pauseOnError = false;
bool verboseLogs = string.Equals(Environment.GetEnvironmentVariable("UNITY_SANDBOX_VERBOSE_LOGS"), "1", StringComparison.Ordinal);
string? trustedProxyIpsRaw = Environment.GetEnvironmentVariable("UNITY_SANDBOX_TRUSTED_PROXY_IPS");
int? explicitMaxSetBlocks = int.TryParse(Environment.GetEnvironmentVariable("UNITY_SANDBOX_MAX_SETBLOCKS"), out int envMaxBlocks) && envMaxBlocks > 0
    ? envMaxBlocks
    : null;
int? explicitBuildRange = int.TryParse(Environment.GetEnvironmentVariable("UNITY_SANDBOX_BUILD_RANGE"), out int envBuildRange) && envBuildRange >= 0
    ? envBuildRange
    : null;

for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--url" && i + 1 < args.Length)
    {
        listenUrl = args[++i];
        explicitListenUrl = true;
    }
    else if (args[i] == "--web-root" && i + 1 < args.Length)
    {
        webRoot = args[++i];
    }
    else if (args[i] == "--tcp-host" && i + 1 < args.Length)
    {
        tcpHost = args[++i];
        explicitTcpHost = true;
    }
    else if (args[i] == "--tcp-port" && i + 1 < args.Length && int.TryParse(args[i + 1], out int parsedPort))
    {
        tcpPort = parsedPort;
        explicitTcpPort = true;
        i++;
    }
    else if (args[i] == "--server-version" && i + 1 < args.Length)
    {
        explicitServerVersion = args[++i];
    }
    else if (args[i] == "--profile" && i + 1 < args.Length)
    {
        profile = args[++i];
    }
    else if (args[i] == "--http-port" && i + 1 < args.Length && int.TryParse(args[i + 1], out int parsedHttpPort))
    {
        httpPort = parsedHttpPort;
        explicitHttpPort = true;
        i++;
    }
    else if (args[i] == "--settings" && i + 1 < args.Length)
    {
        settingsPath = args[++i];
    }
    else if (args[i] == "--world-dir" && i + 1 < args.Length)
    {
        worldDirRaw = args[++i];
    }
    else if (args[i] == "--no-save")
    {
        noSave = true;
    }
    else if (args[i] == "--trusted-proxy-ips" && i + 1 < args.Length)
    {
        trustedProxyIpsRaw = args[++i];
    }
    else if (args[i] == "--max-setblocks" && i + 1 < args.Length && int.TryParse(args[i + 1], out int parsedMaxBlocks) && parsedMaxBlocks > 0)
    {
        explicitMaxSetBlocks = parsedMaxBlocks;
        i++;
    }
    else if (args[i] == "--build-range" && i + 1 < args.Length && int.TryParse(args[i + 1], out int parsedBuildRange) && parsedBuildRange >= 0)
    {
        explicitBuildRange = parsedBuildRange;
        i++;
    }
    else if (args[i] == "--open-browser")
    {
        openBrowser = true;
    }
    else if (args[i] == "--pause-on-error")
    {
        pauseOnError = true;
    }
    else if (args[i] == "--verbose-logs")
    {
        verboseLogs = true;
    }
}

string serverVersion = WorldConstants.ResolveServerVersion(explicitServerVersion);
var trustedProxyIps = SandboxConnectionLimits.ParseTrustedProxyIps(trustedProxyIpsRaw);

if (!string.Equals(profile, "lan", StringComparison.OrdinalIgnoreCase))
{
    string? resolvedWorldDir = WorldPersistenceService.ResolveWorldDirectory(worldDirRaw, noSave, isLanProfile: false);
    var world = new SandboxWorld(
        maxSetBlocksVolume: explicitMaxSetBlocks ?? WorldConstants.DefaultMaxSetBlocksVolume,
        buildRange: explicitBuildRange ?? WorldConstants.DefaultBuildRange);
    using var persistence = resolvedWorldDir != null
        ? new WorldPersistenceService(resolvedWorldDir, world, serverVersion)
        : null;
    persistence?.LoadInitialState();

    var app = SandboxServerApp.Build(new SandboxServerOptions
    {
        ListenUrl = listenUrl,
        WebRootPath = webRoot,
        TcpListenHost = tcpHost,
        TcpListenPort = tcpPort,
        ServerVersion = serverVersion,
        BuildRange = explicitBuildRange ?? WorldConstants.DefaultBuildRange,
        MaxSetBlocksVolume = explicitMaxSetBlocks ?? WorldConstants.DefaultMaxSetBlocksVolume,
        Limits = new SandboxConnectionLimits
        {
            TrustedProxyIps = trustedProxyIps
        },
        SharedWorld = world,
        WorldPersistence = persistence
    });

    await app.RunAsync();
    persistence?.FlushSync();
    return 0;
}

return await RunLanSupervisorAsync(
    serverVersion,
    webRoot,
    explicitListenUrl ? listenUrl : null,
    explicitTcpHost ? tcpHost : null,
    explicitHttpPort ? httpPort : null,
    explicitTcpPort ? tcpPort : null,
    settingsPath,
    worldDirRaw,
    noSave,
    openBrowser,
    pauseOnError,
    verboseLogs,
    trustedProxyIps,
    explicitMaxSetBlocks,
    explicitBuildRange);

static async Task<int> RunLanSupervisorAsync(
    string serverVersion,
    string? webRoot,
    string? explicitListenUrl,
    string? explicitTcpHost,
    int? explicitHttpPort,
    int? explicitTcpPort,
    string? settingsPath,
    string? worldDirRaw,
    bool noSave,
    bool openBrowser,
    bool pauseOnError,
    bool verboseLogs,
    System.Collections.Generic.IReadOnlySet<string> trustedProxyIps,
    int? explicitMaxSetBlocks,
    int? explicitBuildRange)
{
    string resolvedSettingsPath = string.IsNullOrWhiteSpace(settingsPath)
        ? Path.Combine(Directory.GetCurrentDirectory(), "settings.json")
        : Path.GetFullPath(settingsPath);

    var loadedSettings = LanSettingsStore.LoadOrDefault(
        resolvedSettingsPath,
        explicitHttpPort ?? LanSettingsStore.DefaultHttpPort,
        explicitTcpPort ?? WorldConstants.DefaultTcpPort);

    int httpPort = explicitHttpPort ?? loadedSettings.HttpPort;
    int tcpPort = explicitTcpPort ?? loadedSettings.TcpPort;
    bool lanOpen = loadedSettings.LanOpen;
    if (!string.IsNullOrWhiteSpace(explicitTcpHost))
    {
        lanOpen = string.Equals(explicitTcpHost, "0.0.0.0", StringComparison.Ordinal);
    }
    else if (!string.IsNullOrWhiteSpace(explicitListenUrl) && Uri.TryCreate(explicitListenUrl, UriKind.Absolute, out var explicitUri))
    {
        lanOpen = string.Equals(explicitUri.Host, "0.0.0.0", StringComparison.Ordinal);
        if (explicitUri.Port > 0 && !explicitHttpPort.HasValue)
        {
            httpPort = explicitUri.Port;
        }
    }

    string launcherUrl = $"http://127.0.0.1:{httpPort}/launcher";
    if (await IsExistingSandboxRunningAsync(httpPort))
    {
        Console.WriteLine();
        Console.WriteLine($"すでに .NET箱庭サーバーが起動しています（http://127.0.0.1:{httpPort}/）。");
        Console.WriteLine($"ランチャー画面を開きます: {launcherUrl}");
        if (openBrowser)
        {
            TryOpenBrowser(launcherUrl);
        }
        return 0;
    }

    string? resolvedWorldDir = WorldPersistenceService.ResolveWorldDirectory(worldDirRaw, noSave, isLanProfile: true);
    var limits = SandboxConnectionLimits.CreateLanDefault(trustedProxyIps);
    int maxSetBlocksVolume = explicitMaxSetBlocks ?? loadedSettings.MaxSetBlocksVolume;
    int buildRange = explicitBuildRange ?? loadedSettings.BuildRange;
    var sharedWorld = new SandboxWorld(maxSetBlocksVolume: maxSetBlocksVolume, buildRange: buildRange);
    using var persistence = resolvedWorldDir != null
        ? new WorldPersistenceService(resolvedWorldDir, sharedWorld, serverVersion)
        : null;
    persistence?.LoadInitialState();
    var sharedBindingStore = new InMemoryViewerStreamBindingStore();
    var sharedTokenStore = new InMemorySandboxTokenStore();
    var sharedPairingStore = new InMemoryPairingApprovalStore(
        limits.MaxPendingPairCodes,
        limits.ExpiredPairRetentionGrace,
        limits.MaxTotalPairEntries);

    var controller = new LanLauncherController(
        lanOpen,
        httpPort,
        tcpPort,
        resolvedSettingsPath,
        maxSetBlocksVolume,
        buildRange);

    using var shutdownCts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        controller.RequestShutdown();
        shutdownCts.Cancel();
    };
    using var sigTerm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx =>
    {
        ctx.Cancel = true;
        controller.RequestShutdown();
        shutdownCts.Cancel();
    });

    bool browserOpened = false;
    string? pendingBindError = null;

    while (!shutdownCts.IsCancellationRequested && !controller.ShutdownRequested)
    {
        controller.ResetSignalForNextLoop();
        controller.UpdateRuntimeState(lanOpen, httpPort, tcpPort, pendingBindError);
        pendingBindError = null;

        string bindHost = lanOpen ? "0.0.0.0" : "127.0.0.1";
        var app = SandboxServerApp.Build(new SandboxServerOptions
        {
            ListenUrl = $"http://{bindHost}:{httpPort}",
            WebRootPath = webRoot,
            TcpListenHost = bindHost,
            TcpListenPort = tcpPort,
            ServerVersion = serverVersion,
            Limits = limits,
            EnableLauncher = true,
            VerboseConsoleLogging = verboseLogs,
            LauncherController = controller,
            SharedWorld = sharedWorld,
            WorldPersistence = persistence,
            SharedBindingStore = sharedBindingStore,
            SharedTokenStore = sharedTokenStore,
            SharedPairingStore = sharedPairingStore
        });

        try
        {
            await app.StartAsync(shutdownCts.Token);
        }
        catch (OperationCanceledException) when (shutdownCts.IsCancellationRequested)
        {
            await app.DisposeAsync();
            break;
        }
        catch (Exception ex) when (IsPortOrBindException(ex))
        {
            try
            {
                using var stopCts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                await app.StopAsync(stopCts.Token);
            }
            catch
            {
            }
            await app.DisposeAsync();

            if (lanOpen && browserOpened)
            {
                pendingBindError = $"LANに公開 (0.0.0.0) への切り替えに失敗しました（ポート {httpPort} / {tcpPort} の競合または権限不足）: {ex.Message}";
                lanOpen = false;
                LanSettingsStore.Save(resolvedSettingsPath, new LanSettings
                {
                    LanOpen = false,
                    HttpPort = httpPort,
                    TcpPort = tcpPort,
                    MaxSetBlocksVolume = sharedWorld.MaxSetBlocksVolume,
                    BuildRange = sharedWorld.BuildRange
                });
                continue;
            }

            PrintPortConflictMessage(httpPort, tcpPort, ex);
            if (pauseOnError && !Console.IsInputRedirected)
            {
                Console.WriteLine();
                Console.Write("Enter キーを押すと終了します...");
                Console.ReadLine();
            }
            return 2;
        }

        PrintLanStartupBanner(serverVersion, lanOpen, httpPort, tcpPort, launcherUrl, persistence);

        if (openBrowser && !browserOpened)
        {
            browserOpened = true;
            TryOpenBrowser(launcherUrl);
        }

        LauncherControlSignal signal;
        try
        {
            signal = await controller.WaitForSignalAsync(shutdownCts.Token);
        }
        catch (OperationCanceledException)
        {
            signal = new LauncherControlSignal(LauncherSignalKind.Shutdown, lanOpen);
        }

        try
        {
            using var stopCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await app.StopAsync(stopCts.Token);
        }
        catch
        {
        }
        finally
        {
            await app.DisposeAsync();
        }
        persistence?.FlushSync();

        if (signal.Kind == LauncherSignalKind.Rebind)
        {
            lanOpen = signal.TargetLanOpen;
            continue;
        }

        break;
    }

    Console.WriteLine(".NET箱庭サーバーを終了しました。");
    return 0;
}

static async Task<bool> IsExistingSandboxRunningAsync(int httpPort)
{
    try
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromMilliseconds(1500) };
        using var response = await client.GetAsync($"http://127.0.0.1:{httpPort}/healthz");
        if (!response.IsSuccessStatusCode) return false;
        string body = await response.Content.ReadAsStringAsync();
        var obj = JObject.Parse(body);
        return string.Equals(obj.Value<string>("status"), "ok", StringComparison.OrdinalIgnoreCase);
    }
    catch
    {
        return false;
    }
}

static bool IsPortOrBindException(Exception ex)
{
    if (ex is AggregateException agg)
    {
        foreach (var inner in agg.Flatten().InnerExceptions)
        {
            if (IsPortOrBindException(inner))
            {
                return true;
            }
        }
        return false;
    }

    for (Exception? cur = ex; cur != null; cur = cur.InnerException)
    {
        if (cur is IOException || cur is SocketException)
        {
            return true;
        }
    }
    return false;
}

static void PrintPortConflictMessage(int httpPort, int tcpPort, Exception ex)
{
    Console.Error.WriteLine();
    Console.Error.WriteLine("============================================================");
    Console.Error.WriteLine("エラー: .NET箱庭サーバーを起動できませんでした。");
    Console.Error.WriteLine($"ポート {httpPort}（Web/ランチャー）または {tcpPort}（リモコンTCP）が");
    Console.Error.WriteLine("すでに別のプログラムで使われている可能性があります。");
    Console.Error.WriteLine();
    Console.Error.WriteLine("確認すること:");
    Console.Error.WriteLine("  1. 古い版の .NET箱庭サーバー や Docker コンテナが動いていれば終了してください。");
    Console.Error.WriteLine($"  2. すでに起動中なら http://127.0.0.1:{httpPort}/launcher をブラウザで開けます。");
    Console.Error.WriteLine();
    Console.Error.WriteLine($"詳細: {ex.Message}");
    Console.Error.WriteLine("============================================================");
}

static void PrintLanStartupBanner(
    string version,
    bool lanOpen,
    int httpPort,
    int tcpPort,
    string launcherUrl,
    WorldPersistenceService? persistence)
{
    Console.WriteLine();
    Console.WriteLine("============================================================");
    Console.WriteLine($"  .NET箱庭サーバー ＋ Unity Webアプリ (v{version})");
    Console.WriteLine($"  待ち受けモード: {(lanOpen ? "LANに公開中 (0.0.0.0)" : "このPCのみ (127.0.0.1)")}");
    Console.WriteLine($"  ランチャー画面: {launcherUrl}");
    Console.WriteLine($"  Unity Web (このPC): http://127.0.0.1:{httpPort}/");
    Console.WriteLine($"  リモコン TCP (このPC): 127.0.0.1:{tcpPort}");
    if (persistence == null)
    {
        Console.WriteLine("  世界データ保存: 無効 (--no-save / インメモリ)");
    }
    else if (persistence.IsWriteLocked)
    {
        Console.WriteLine($"  世界データ保存: 保護停止中（読込エラー） {persistence.CurrentFilePath}");
    }
    else
    {
        Console.WriteLine($"  世界データ保存: {persistence.CurrentFilePath}");
    }
    if (lanOpen)
    {
        var candidates = LanNetworkDetector.DetectLanIpv4Candidates();
        if (candidates.Count == 0)
        {
            Console.WriteLine("  LAN共有 URL: (LANのIPv4アドレスが見つかりませんでした)");
        }
        else
        {
            foreach (var c in candidates)
            {
                Console.WriteLine($"  LAN共有 URL ({c.InterfaceName}): http://{c.Ip}:{httpPort}/  | TCP: {c.Ip}:{tcpPort}");
            }
        }
    }
    Console.WriteLine("  ※ 遊んでいる間はこのウィンドウを閉じないでください。");
    Console.WriteLine("============================================================");
    Console.Out.Flush();
}

static void TryOpenBrowser(string url)
{
    try
    {
        if (OperatingSystem.IsWindows())
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        else if (OperatingSystem.IsMacOS())
        {
            Process.Start(new ProcessStartInfo("open", url) { UseShellExecute = false });
        }
        else
        {
            string? browser = Environment.GetEnvironmentVariable("BROWSER");
            if (!string.IsNullOrWhiteSpace(browser))
            {
                Process.Start(new ProcessStartInfo(browser, url) { UseShellExecute = false });
            }
            else
            {
                Process.Start(new ProcessStartInfo("xdg-open", url) { UseShellExecute = false });
            }
        }
    }
    catch
    {
    }
}
