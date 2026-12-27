using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Code2Create.UnitySandbox.Server.Sync;
using Code2Create.UnitySandbox.Server.Tcp;
using Code2Create.UnitySandbox.World;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Newtonsoft.Json.Linq;

namespace Code2Create.UnitySandbox.Server.Lan
{
    internal static class LanLauncherEndpoints
    {
        private const string RequiredHeaderName = "X-McRemote-Launcher";
        private const string RequiredHeaderValue = "1";

        private static readonly byte[] LauncherFaviconSvg = LoadEmbeddedAsset("Lan.launcher-favicon.svg");
        private static readonly byte[] LauncherFaviconIco = LoadEmbeddedAsset("Lan.launcher-favicon.ico");
        private static readonly byte[] LauncherAppleTouchIconPng = LoadEmbeddedAsset("Lan.launcher-apple-touch-icon.png");

        public static void Map(WebApplication app, SandboxServerOptions options, LanLauncherController controller)
        {
            MapLauncherIcon(app, "/launcher/favicon.svg", LauncherFaviconSvg, "image/svg+xml");
            MapLauncherIcon(app, "/launcher/favicon.ico", LauncherFaviconIco, "image/x-icon");
            MapLauncherIcon(app, "/launcher/apple-touch-icon.png", LauncherAppleTouchIconPng, "image/png");

            app.MapGet("/launcher", (HttpContext context) =>
            {
                if (!LanLauncherController.IsLoopbackAddress(context.Connection.RemoteIpAddress))
                {
                    return Results.Text(
                        "ランチャー画面はサーバーを起動したPC（127.0.0.1）からのみ操作できます。Unity Webアプリを開くにはトップページ / へアクセスしてください。",
                        "text/plain; charset=utf-8",
                        statusCode: StatusCodes.Status403Forbidden);
                }

                context.Response.Headers.CacheControl = "no-store";
                string html = LanLauncherPage.RenderHtml(
                    options.ServerVersion,
                    WorldConstants.ProtocolVersion,
                    controller.HttpPort,
                    controller.TcpPort);
                return Results.Content(html, "text/html; charset=utf-8");
            });

            app.MapGet("/api/launcher/status", (
                HttpContext context,
                SandboxWorld world,
                DisplaySyncHub hub,
                TcpJsonRpcServer tcp) =>
            {
                if (!LanLauncherController.IsLoopbackAddress(context.Connection.RemoteIpAddress))
                {
                    return Results.Json(new { error = "loopback_only" }, statusCode: StatusCodes.Status403Forbidden);
                }

                context.Response.Headers.CacheControl = "no-store";
                int httpPort = controller.HttpPort > 0
                    ? controller.HttpPort
                    : (context.Request.Host.Port ?? LanSettingsStore.DefaultHttpPort);
                int tcpPort = tcp.BoundPort > 0 ? tcp.BoundPort : controller.TcpPort;
                var candidates = LanNetworkDetector.DetectLanIpv4Candidates();

                return Results.Json(new
                {
                    version = options.ServerVersion,
                    protocol = WorldConstants.ProtocolVersion,
                    lanOpen = controller.LanOpen,
                    bindHost = controller.BindHost,
                    httpPort,
                    tcpPort,
                    localWebUrl = $"http://127.0.0.1:{httpPort}/",
                    localTcpTarget = $"127.0.0.1:{tcpPort}",
                    primaryLanIp = candidates.FirstOrDefault()?.Ip,
                    lanCandidates = candidates.Select(c =>
                    {
                        string webUrl = $"http://{c.Ip}:{httpPort}/";
                        return new
                        {
                            ip = c.Ip,
                            interfaceName = c.InterfaceName,
                            isVirtual = c.IsVirtual,
                            webUrl,
                            tcpTarget = $"{c.Ip}:{tcpPort}",
                            qrSvg = QrCodeSvg.GenerateSvg(webUrl)
                        };
                    }).ToArray(),
                    activeViewers = hub.ActiveConnectionCount,
                    activeTcpClients = tcp.ActiveClientCount,
                    worldEpoch = world.WorldEpoch,
                    seq = world.Seq,
                    modifiedBlocks = world.ModifiedCellCount,
                    maxSetBlocksVolume = world.MaxSetBlocksVolume,
                    buildRange = world.BuildRange,
                    worldSaveDir = options.WorldPersistence?.WorldDirectory,
                    worldSaveEnabled = options.WorldPersistence != null && !options.WorldPersistence.IsWriteLocked,
                    worldSaveFaulted = options.WorldPersistence?.IsWriteLocked ?? false,
                    lastError = options.WorldPersistence?.LoadError ?? controller.LastError
                });
            });

            app.MapPost("/api/launcher/lan-mode", async (HttpContext context) =>
            {
                IResult? guard = CheckMutationGuard(context);
                if (guard != null) return guard;

                bool? nextLanOpen = null;
                try
                {
                    using var reader = new StreamReader(context.Request.Body, Encoding.UTF8);
                    string body = await reader.ReadToEndAsync(context.RequestAborted).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(body))
                    {
                        var obj = JObject.Parse(body);
                        if (obj["lanOpen"] != null && obj["lanOpen"]!.Type == JTokenType.Boolean)
                        {
                            nextLanOpen = obj["lanOpen"]!.Value<bool>();
                        }
                    }
                }
                catch
                {
                    return Results.Json(new { error = "invalid_json" }, statusCode: StatusCodes.Status400BadRequest);
                }

                if (nextLanOpen == null)
                {
                    return Results.Json(new { error = "missing_lan_open" }, statusCode: StatusCodes.Status400BadRequest);
                }

                bool rebinding = controller.RequestLanMode(nextLanOpen.Value);
                return Results.Json(new
                {
                    ok = true,
                    lanOpen = nextLanOpen.Value,
                    rebinding
                });
            });

            app.MapPost("/api/launcher/limits", async (HttpContext context, SandboxWorld world) =>
            {
                IResult? guard = CheckMutationGuard(context);
                if (guard != null) return guard;

                int? nextMaxSetBlocks = null;
                int? nextBuildRange = null;
                try
                {
                    using var reader = new StreamReader(context.Request.Body, Encoding.UTF8);
                    string body = await reader.ReadToEndAsync(context.RequestAborted).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(body))
                    {
                        var obj = JObject.Parse(body);
                        if (obj.TryGetValue("maxSetBlocksVolume", StringComparison.Ordinal, out var volToken) &&
                            volToken.Type != JTokenType.Null)
                        {
                            if (volToken.Type != JTokenType.Integer)
                            {
                                return Results.Json(new { error = "invalid_max_setblocks" }, statusCode: StatusCodes.Status400BadRequest);
                            }
                            int val = volToken.Value<int>();
                            if (val <= 0 || val > 16_777_216)
                            {
                                return Results.Json(new { error = "max_setblocks_out_of_range" }, statusCode: StatusCodes.Status400BadRequest);
                            }
                            nextMaxSetBlocks = val;
                        }

                        if (obj.TryGetValue("buildRange", StringComparison.Ordinal, out var rangeToken) &&
                            rangeToken.Type != JTokenType.Null)
                        {
                            if (rangeToken.Type != JTokenType.Integer)
                            {
                                return Results.Json(new { error = "invalid_build_range" }, statusCode: StatusCodes.Status400BadRequest);
                            }
                            int rangeVal = rangeToken.Value<int>();
                            if (rangeVal < 0 || rangeVal > 100_000)
                            {
                                return Results.Json(new { error = "build_range_out_of_range" }, statusCode: StatusCodes.Status400BadRequest);
                            }
                            nextBuildRange = rangeVal;
                        }
                    }
                }
                catch
                {
                    return Results.Json(new { error = "invalid_json" }, statusCode: StatusCodes.Status400BadRequest);
                }

                if (nextMaxSetBlocks == null && nextBuildRange == null)
                {
                    return Results.Json(new { error = "missing_limits" }, statusCode: StatusCodes.Status400BadRequest);
                }

                if (nextMaxSetBlocks.HasValue)
                {
                    world.SetMaxSetBlocksVolume(nextMaxSetBlocks.Value);
                }
                if (nextBuildRange.HasValue)
                {
                    world.SetBuildRange(nextBuildRange.Value);
                }
                controller.UpdateLimits(world.MaxSetBlocksVolume, world.BuildRange);

                return Results.Json(new
                {
                    ok = true,
                    maxSetBlocksVolume = world.MaxSetBlocksVolume,
                    buildRange = world.BuildRange
                });
            });

            app.MapPost("/api/launcher/reset", (HttpContext context, SandboxWorld world) =>
            {
                IResult? guard = CheckMutationGuard(context);
                if (guard != null) return guard;

                var snapshot = world.Reset();
                return Results.Json(new
                {
                    ok = true,
                    worldEpoch = snapshot.WorldEpoch,
                    seq = snapshot.Seq
                });
            });

            app.MapPost("/api/launcher/shutdown", (HttpContext context) =>
            {
                IResult? guard = CheckMutationGuard(context);
                if (guard != null) return guard;

                _ = Task.Run(async () =>
                {
                    await Task.Delay(150).ConfigureAwait(false);
                    controller.RequestShutdown();
                });

                return Results.Json(new { ok = true });
            });
        }

        private static void MapLauncherIcon(WebApplication app, string route, byte[] bytes, string contentType)
        {
            app.MapGet(route, (HttpContext context) =>
            {
                if (!LanLauncherController.IsLoopbackAddress(context.Connection.RemoteIpAddress))
                {
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                context.Response.Headers.CacheControl = "no-cache";
                return Results.Bytes(bytes, contentType);
            });
        }

        private static byte[] LoadEmbeddedAsset(string logicalName)
        {
            using Stream? stream = typeof(LanLauncherEndpoints).Assembly.GetManifestResourceStream(logicalName);
            if (stream == null)
            {
                throw new InvalidOperationException($"Missing embedded launcher icon resource: '{logicalName}'.");
            }
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return ms.ToArray();
        }

        private static IResult? CheckMutationGuard(HttpContext context)
        {
            if (!LanLauncherController.IsLoopbackAddress(context.Connection.RemoteIpAddress))
            {
                return Results.Json(new { error = "loopback_only" }, statusCode: StatusCodes.Status403Forbidden);
            }

            string? header = context.Request.Headers[RequiredHeaderName].FirstOrDefault();
            if (!string.Equals(header, RequiredHeaderValue, StringComparison.Ordinal))
            {
                return Results.Json(new { error = "missing_launcher_header" }, statusCode: StatusCodes.Status400BadRequest);
            }

            return null;
        }
    }
}
