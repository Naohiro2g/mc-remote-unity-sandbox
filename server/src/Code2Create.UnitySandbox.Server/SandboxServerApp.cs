using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using Code2Create.UnitySandbox.Server.Lan;
using Code2Create.UnitySandbox.Server.Persistence;
using Code2Create.UnitySandbox.Server.Sync;
using Code2Create.UnitySandbox.Server.Tcp;
using Code2Create.UnitySandbox.World;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Code2Create.UnitySandbox.Server;

/// <summary>
/// Server-side connection, pairing, and frame-size resource limits aligned with McRemote (2026-10-07-02 / 2026-11-20-04).
/// </summary>
public sealed class SandboxConnectionLimits
{
    public int MaxTotalTcpConnections { get; init; } = 128;
    public int MaxPreHelloTcpConnections { get; init; } = 64;
    public int MaxPerIpTcpConnections { get; init; } = 64;
    public TimeSpan PreHelloIdleTimeout { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan PreHelloDeadline { get; init; } = TimeSpan.FromSeconds(180);
    public bool EnableTcpKeepAlive { get; init; } = true;
    public int TcpKeepAliveTimeSeconds { get; init; } = 60;
    public int TcpKeepAliveIntervalSeconds { get; init; } = 30;
    public int TcpKeepAliveRetryCount { get; init; } = 8;
    public int MaxPairBeginPerIpPerMinute { get; init; } = 60;
    public int MaxPairBeginGlobalPerSecond { get; init; } = 20;
    public int MaxPairBeginGlobalPerMinute { get; init; } = 180;
    public int MaxPendingPairCodes { get; init; } = 128;
    public TimeSpan ExpiredPairRetentionGrace { get; init; } = TimeSpan.FromSeconds(60);
    public int MaxTotalPairEntries { get; init; } = 256;
    public int MaxTcpLineBytes { get; init; } = 65_536;
    public int MaxWebSocketMessageBytes { get; init; } = 65_536;
    public IReadOnlySet<string> TrustedProxyIps { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    public bool IsTrustedProxyIp(string? ipKey)
    {
        if (string.IsNullOrWhiteSpace(ipKey) || TrustedProxyIps.Count == 0)
        {
            return false;
        }
        return TrustedProxyIps.Contains(ipKey);
    }

    public static IReadOnlySet<string> ParseTrustedProxyIps(string? raw)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return result;
        }

        string[] parts = raw.Split(new[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string part in parts)
        {
            string trimmed = part.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;
            if (IPAddress.TryParse(trimmed, out var ip))
            {
                if (ip.IsIPv4MappedToIPv6)
                {
                    ip = ip.MapToIPv4();
                }
                result.Add(ip.ToString());
            }
            else
            {
                result.Add(trimmed);
            }
        }
        return result;
    }

    public static SandboxConnectionLimits CreateLanDefault(IReadOnlySet<string>? trustedProxyIps = null) => new SandboxConnectionLimits
    {
        MaxTotalTcpConnections = 256,
        MaxPreHelloTcpConnections = 128,
        MaxPerIpTcpConnections = 128,
        MaxPairBeginPerIpPerMinute = 120,
        MaxPairBeginGlobalPerSecond = 60,
        MaxPairBeginGlobalPerMinute = 360,
        MaxPendingPairCodes = 256,
        MaxTotalPairEntries = 512,
        TrustedProxyIps = trustedProxyIps ?? new HashSet<string>(StringComparer.Ordinal)
    };
}

public sealed class SandboxServerOptions
{
    public string ListenUrl { get; init; } = "http://127.0.0.1:5080";
    public string? WebRootPath { get; init; }
    public Func<DateTimeOffset>? Clock { get; init; }
    public string TcpListenHost { get; init; } = "127.0.0.1";
    public int TcpListenPort { get; init; } = 0;
    public bool AuthEnforcement { get; init; } = true;
    public string ServerName { get; init; } = WorldConstants.DefaultServerName;
    public string ServerVersion { get; init; } = WorldConstants.ResolveServerVersion();
    public int BuildRange { get; init; } = WorldConstants.DefaultBuildRange;
    public int MaxSetBlocksVolume { get; init; } = WorldConstants.DefaultMaxSetBlocksVolume;
    public SandboxConnectionLimits Limits { get; init; } = new SandboxConnectionLimits();
    public bool EnableLauncher { get; init; } = false;
    public bool VerboseConsoleLogging { get; init; } = false;
    public LanLauncherController? LauncherController { get; init; }
    public SandboxWorld? SharedWorld { get; init; }
    public WorldPersistenceService? WorldPersistence { get; init; }
    public IViewerStreamBindingStore? SharedBindingStore { get; init; }
    public ISandboxTokenStore? SharedTokenStore { get; init; }
    public IPairingApprovalStore? SharedPairingStore { get; init; }
}

public static class SandboxServerApp
{
    public static WebApplication Build(SandboxServerOptions? options = null)
    {
        options ??= new SandboxServerOptions();
        SandboxConnectionLimits limits = options.Limits ?? new SandboxConnectionLimits();
        if (!IPAddress.TryParse(options.TcpListenHost, out var tcpAddress))
        {
            throw new ArgumentException($"Invalid TcpListenHost: '{options.TcpListenHost}'.", nameof(options));
        }

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls(options.ListenUrl);
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole();
        if (options.EnableLauncher && !options.VerboseConsoleLogging)
        {
            // Keep the LAN startup banner readable on the console by suppressing routine Info logs.
            builder.Services.Configure<Microsoft.Extensions.Hosting.ConsoleLifetimeOptions>(o => o.SuppressStatusMessages = true);
            builder.Logging.SetMinimumLevel(LogLevel.Warning);
            builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
            builder.Logging.AddFilter("System", LogLevel.Warning);
        }
        if (options.EnableLauncher)
        {
            builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(3));
        }

        builder.Services.AddSingleton(limits);
        if (options.SharedWorld != null)
        {
            builder.Services.AddSingleton(options.SharedWorld);
        }
        else
        {
            builder.Services.AddSingleton<SandboxWorld>(_ => new SandboxWorld(
                maxSetBlocksVolume: options.MaxSetBlocksVolume,
                buildRange: options.BuildRange));
        }

        if (options.SharedBindingStore != null)
        {
            builder.Services.AddSingleton(options.SharedBindingStore);
        }
        else
        {
            builder.Services.AddSingleton<IViewerStreamBindingStore, InMemoryViewerStreamBindingStore>();
        }

        if (options.SharedTokenStore != null)
        {
            builder.Services.AddSingleton(options.SharedTokenStore);
        }
        else
        {
            builder.Services.AddSingleton<ISandboxTokenStore, InMemorySandboxTokenStore>();
        }

        if (options.SharedPairingStore != null)
        {
            builder.Services.AddSingleton(options.SharedPairingStore);
        }
        else
        {
            builder.Services.AddSingleton<IPairingApprovalStore>(_ => new InMemoryPairingApprovalStore(
                limits.MaxPendingPairCodes,
                limits.ExpiredPairRetentionGrace,
                limits.MaxTotalPairEntries));
        }

        builder.Services.AddSingleton(_ => new PairingRateLimiter());
        builder.Services.AddSingleton(_ => new PairBeginRateLimiter(
            limits.MaxPairBeginPerIpPerMinute,
            limits.MaxPairBeginGlobalPerSecond,
            limits.MaxPairBeginGlobalPerMinute,
            limits.TrustedProxyIps));
        builder.Services.AddSingleton(sp => new DisplaySyncHub(
            sp.GetRequiredService<SandboxWorld>(),
            sp.GetRequiredService<IViewerStreamBindingStore>(),
            sp.GetRequiredService<IPairingApprovalStore>(),
            sp.GetRequiredService<PairingRateLimiter>(),
            options.Clock,
            sp.GetRequiredService<ISandboxTokenStore>(),
            limits.MaxWebSocketMessageBytes,
            options.WorldPersistence));
        builder.Services.AddSingleton(sp => new TcpJsonRpcServer(
            sp.GetRequiredService<SandboxWorld>(),
            sp.GetRequiredService<IViewerStreamBindingStore>(),
            sp.GetRequiredService<IPairingApprovalStore>(),
            sp.GetRequiredService<ISandboxTokenStore>(),
            sp.GetRequiredService<DisplaySyncHub>(),
            tcpAddress,
            options.TcpListenPort,
            options.Clock,
            options.AuthEnforcement,
            options.ServerName,
            buildRange: options.SharedWorld != null ? options.SharedWorld.BuildRange : options.BuildRange,
            serverVersion: options.ServerVersion,
            limits: limits,
            pairBeginRateLimiter: sp.GetRequiredService<PairBeginRateLimiter>()));
        builder.Services.AddHostedService(sp => new TcpServerHostedService(
            sp.GetRequiredService<TcpJsonRpcServer>(),
            sp.GetRequiredService<DisplaySyncHub>(),
            options.WorldPersistence));

        var app = builder.Build();
        var syncHub = app.Services.GetRequiredService<DisplaySyncHub>();
        app.Lifetime.ApplicationStopping.Register(() =>
        {
            try
            {
                syncHub.CloseAllConnectionsAsync().GetAwaiter().GetResult();
            }
            catch
            {
            }
            try
            {
                options.WorldPersistence?.FlushSync();
            }
            catch
            {
            }
        });

        app.UseWebSockets(new WebSocketOptions
        {
            KeepAliveInterval = TimeSpan.FromSeconds(30)
        });

        app.MapGet("/healthz", (SandboxWorld world, DisplaySyncHub hub, TcpJsonRpcServer tcp) => Results.Json(new
        {
            status = "ok",
            version = options.ServerVersion,
            protocol = WorldConstants.ProtocolVersion,
            worldEpoch = world.WorldEpoch,
            seq = world.Seq,
            connections = hub.ActiveConnectionCount,
            tcpPort = tcp.BoundPort
        }));

        app.Map("/ws/sync", async (HttpContext context, DisplaySyncHub hub) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            string? viewerId = context.Request.Query["viewerId"].FirstOrDefault();
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            await hub.HandleWebSocketAsync(socket, context.RequestAborted, viewerId);
        });

        if (options.EnableLauncher)
        {
            var launcherController = options.LauncherController ?? new LanLauncherController(
                initialLanOpen: false,
                httpPort: TryParseUrlPort(options.ListenUrl, LanSettingsStore.DefaultHttpPort),
                tcpPort: options.TcpListenPort > 0 ? options.TcpListenPort : WorldConstants.DefaultTcpPort);
            LanLauncherEndpoints.Map(app, options, launcherController);
        }

        string? webRoot = ResolveWebRoot(options.WebRootPath);
        if (webRoot != null)
        {
            var provider = new PhysicalFileProvider(webRoot);
            var contentTypes = CreateWebGlContentTypeProvider();

            app.UseDefaultFiles(new DefaultFilesOptions
            {
                FileProvider = provider
            });

            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = provider,
                ContentTypeProvider = contentTypes,
                ServeUnknownFileTypes = true,
                OnPrepareResponse = ctx =>
                {
                    string name = ctx.File.Name;
                    if (name.EndsWith(".br", StringComparison.OrdinalIgnoreCase))
                    {
                        ctx.Context.Response.Headers["Content-Encoding"] = "br";
                    }
                    else if (name.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
                    {
                        ctx.Context.Response.Headers["Content-Encoding"] = "gzip";
                    }
                }
            });
        }

        return app;
    }

    private static string? ResolveWebRoot(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            string full = Path.GetFullPath(explicitPath);
            return Directory.Exists(full) ? full : null;
        }

        string defaultWwwroot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        if (Directory.Exists(defaultWwwroot))
        {
            return defaultWwwroot;
        }

        string lanWebApp = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "webapps", "unity-app"));
        return Directory.Exists(lanWebApp) ? lanWebApp : null;
    }

    private static int TryParseUrlPort(string url, int fallback)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Port > 0)
        {
            return uri.Port;
        }
        return fallback;
    }

    private static FileExtensionContentTypeProvider CreateWebGlContentTypeProvider()
    {
        var provider = new FileExtensionContentTypeProvider();
        provider.Mappings[".wasm"] = "application/wasm";
        provider.Mappings[".data"] = "application/octet-stream";
        provider.Mappings[".unityweb"] = "application/octet-stream";
        provider.Mappings[".wasm.br"] = "application/wasm";
        provider.Mappings[".wasm.gz"] = "application/wasm";
        provider.Mappings[".js.br"] = "application/javascript";
        provider.Mappings[".js.gz"] = "application/javascript";
        provider.Mappings[".data.br"] = "application/octet-stream";
        provider.Mappings[".data.gz"] = "application/octet-stream";
        return provider;
    }

    private sealed class TcpServerHostedService : IHostedService
    {
        private readonly TcpJsonRpcServer tcpServer;
        private readonly DisplaySyncHub syncHub;
        private readonly WorldPersistenceService? worldPersistence;

        public TcpServerHostedService(
            TcpJsonRpcServer tcpServer,
            DisplaySyncHub syncHub,
            WorldPersistenceService? worldPersistence)
        {
            this.tcpServer = tcpServer;
            this.syncHub = syncHub;
            this.worldPersistence = worldPersistence;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            tcpServer.Start();
            return Task.CompletedTask;
        }

        public async Task StopAsync(CancellationToken cancellationToken)
        {
            try
            {
                await syncHub.CloseAllConnectionsAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
            }
            await tcpServer.StopAsync().ConfigureAwait(false);
            try
            {
                worldPersistence?.FlushSync();
            }
            catch
            {
            }
        }
    }
}
