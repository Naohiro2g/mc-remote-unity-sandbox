using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Code2Create.UnitySandbox.Server;
using Code2Create.UnitySandbox.Server.Lan;
using Code2Create.UnitySandbox.Server.Sync;
using Code2Create.UnitySandbox.Server.Tcp;
using Code2Create.UnitySandbox.World;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Code2Create.UnitySandbox.Tests;

public class LanLauncherTests
{
    private static async Task<JObject> ReceiveWsJsonAsync(ClientWebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[64 * 1024];
        using var ms = new MemoryStream();
        while (true)
        {
            var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                throw new WebSocketException("WebSocket closed.");
            }
            if (result.Count > 0)
            {
                ms.Write(buffer, 0, result.Count);
            }
            if (result.EndOfMessage)
            {
                return JObject.Parse(Encoding.UTF8.GetString(ms.ToArray()));
            }
        }
    }

    private static async Task SendWsJsonAsync(ClientWebSocket ws, JObject obj, CancellationToken ct)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(obj.ToString(Formatting.None));
        await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
    }

    private static async Task<JObject> CallTcpRpcAsync(
        StreamReader reader,
        StreamWriter writer,
        int id,
        string method,
        JToken paramsToken,
        CancellationToken ct)
    {
        var req = new JObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["method"] = method,
            ["params"] = paramsToken
        };
        await writer.WriteLineAsync(req.ToString(Formatting.None).AsMemory(), ct);
        await writer.FlushAsync(ct);
        string? line = await reader.ReadLineAsync(ct);
        Assert.NotNull(line);
        return JObject.Parse(line!);
    }

    [Fact]
    public async Task DefaultServerModeDoesNotExposeLauncherRoutes()
    {
        await using var app = SandboxServerApp.Build(new SandboxServerOptions
        {
            ListenUrl = "http://127.0.0.1:0"
        });
        await app.StartAsync();

        string baseUrl = app.Urls.First();
        using var http = new HttpClient();

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"{baseUrl}/launcher")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"{baseUrl}/api/launcher/status")).StatusCode);

        using var resetReq = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/launcher/reset");
        resetReq.Headers.Add("X-McRemote-Launcher", "1");
        Assert.Equal(HttpStatusCode.NotFound, (await http.SendAsync(resetReq)).StatusCode);

        using var shutdownReq = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/launcher/shutdown");
        shutdownReq.Headers.Add("X-McRemote-Launcher", "1");
        Assert.Equal(HttpStatusCode.NotFound, (await http.SendAsync(shutdownReq)).StatusCode);
    }

    [Fact]
    public async Task LanModeLauncherGuardsResetAndSyncBehavior()
    {
        var controller = new LanLauncherController(initialLanOpen: false, httpPort: 0, tcpPort: 0);
        await using var app = SandboxServerApp.Build(new SandboxServerOptions
        {
            ListenUrl = "http://127.0.0.1:0",
            Limits = SandboxConnectionLimits.CreateLanDefault(),
            EnableLauncher = true,
            LauncherController = controller
        });
        await app.StartAsync();

        string baseUrl = app.Urls.First();
        using var http = new HttpClient();

        var htmlRes = await http.GetAsync($"{baseUrl}/launcher");
        Assert.Equal(HttpStatusCode.OK, htmlRes.StatusCode);
        string html = await htmlRes.Content.ReadAsStringAsync();
        Assert.Contains(".NET箱庭", html);
        Assert.DoesNotContain("<script src=", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<link ", html, StringComparison.OrdinalIgnoreCase);

        // Missing required header -> 400 BadRequest
        using var noHeaderReset = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/launcher/reset");
        noHeaderReset.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        Assert.Equal(HttpStatusCode.BadRequest, (await http.SendAsync(noHeaderReset)).StatusCode);

        // Connect WebSocket viewer, pair with TCP client, place block
        var tcpPort = app.Services.GetRequiredService<TcpJsonRpcServer>().BoundPort;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var ws = new ClientWebSocket();
        await ws.ConnectAsync(new Uri(baseUrl.Replace("http://", "ws://", StringComparison.Ordinal) + "/ws/sync?viewerId=lan-viewer-1"), cts.Token);
        var initialSnap = await ReceiveWsJsonAsync(ws, cts.Token);
        Assert.Equal("snapshot", initialSnap["type"]!.Value<string>());

        using var tcp = new TcpClient();
        await tcp.ConnectAsync("127.0.0.1", tcpPort, cts.Token);
        var utf8 = new UTF8Encoding(false);
        using var reader = new StreamReader(tcp.GetStream(), utf8, false, 4096, leaveOpen: true);
        using var writer = new StreamWriter(tcp.GetStream(), utf8, 4096, leaveOpen: true) { NewLine = "\n", AutoFlush = true };

        var beginRes = await CallTcpRpcAsync(reader, writer, 1, "auth.pairBegin", new JObject { ["client_name"] = "SmokeTest" }, cts.Token);
        string pairCode = beginRes["result"]!["pair_code"]!.Value<string>()!;
        string pairingId = beginRes["result"]!["pairing_id"]!.Value<string>()!;

        await SendWsJsonAsync(ws, new JObject
        {
            ["type"] = "chat",
            ["viewerId"] = "lan-viewer-1",
            ["message"] = $"/mcremote pair {pairCode}"
        }, cts.Token);

        var pairResult = await ReceiveWsJsonAsync(ws, cts.Token);
        Assert.Equal("pairResult", pairResult["type"]!.Value<string>());
        Assert.True(pairResult["approved"]!.Value<bool>());
        var streamUpdated = await ReceiveWsJsonAsync(ws, cts.Token);
        Assert.Equal("streamUpdated", streamUpdated["type"]!.Value<string>());

        var pollRes = await CallTcpRpcAsync(reader, writer, 2, "auth.pairPoll", new JObject { ["pairing_id"] = pairingId }, cts.Token);
        string token = pollRes["result"]!["token"]!.Value<string>()!;

        var helloRes = await CallTcpRpcAsync(reader, writer, 3, "hello", new JObject
        {
            ["protocol"] = WorldConstants.ProtocolVersion,
            ["auth"] = new JObject { ["token"] = token }
        }, cts.Token);
        Assert.NotNull(helloRes["result"]);

        var setRes = await CallTcpRpcAsync(reader, writer, 4, "world.setBlock", new JArray(0, 64, 0, new JObject
        {
            ["block_id"] = "minecraft:gold_block",
            ["state"] = new JObject()
        }), cts.Token);
        Assert.Null(setRes["error"]);
        Assert.Equal(JTokenType.Null, setRes["result"]!.Type);
        JObject delta;
        while (true)
        {
            var msg = await ReceiveWsJsonAsync(ws, cts.Token);
            if (msg["type"]!.Value<string>() == "blockDelta")
            {
                delta = msg;
                break;
            }
        }
        Assert.Equal("blockDelta", delta["type"]!.Value<string>());

        var statusJson = JObject.Parse(await http.GetStringAsync($"{baseUrl}/api/launcher/status", cts.Token));
        Assert.Equal(1, statusJson["modifiedBlocks"]!.Value<int>());
        Assert.False(statusJson["lanOpen"]!.Value<bool>());
        Assert.Equal(1, statusJson["activeViewers"]!.Value<int>());
        Assert.NotNull(statusJson["lanCandidates"]);

        // Reset via launcher endpoint with header -> clears modifiedBlocks, increments epoch, keeps token
        using var resetReq = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/launcher/reset");
        resetReq.Headers.Add("X-McRemote-Launcher", "1");
        resetReq.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        var resetRes = await http.SendAsync(resetReq, cts.Token);
        Assert.Equal(HttpStatusCode.OK, resetRes.StatusCode);
        var resetBody = JObject.Parse(await resetRes.Content.ReadAsStringAsync(cts.Token));
        Assert.Equal(2, resetBody["worldEpoch"]!.Value<long>());

        var resetSnap = await ReceiveWsJsonAsync(ws, cts.Token);
        Assert.Equal("snapshot", resetSnap["type"]!.Value<string>());
        Assert.Equal(2, resetSnap["worldEpoch"]!.Value<long>());

        var statusAfter = JObject.Parse(await http.GetStringAsync($"{baseUrl}/api/launcher/status", cts.Token));
        Assert.Equal(0, statusAfter["modifiedBlocks"]!.Value<int>());

        // Existing token remains valid after reset
        var setAfterReset = await CallTcpRpcAsync(reader, writer, 5, "world.setBlock", new JArray(1, 64, 0, new JObject
        {
            ["block_id"] = "minecraft:stone",
            ["state"] = new JObject()
        }), cts.Token);
        Assert.Null(setAfterReset["error"]);
        Assert.Equal(JTokenType.Null, setAfterReset["result"]!.Type);
    }

    [Fact]
    public void LoopbackGuardAcceptsLoopbackAndRejectsLanOrNull()
    {
        Assert.True(LanLauncherController.IsLoopbackAddress(IPAddress.Loopback));
        Assert.True(LanLauncherController.IsLoopbackAddress(IPAddress.IPv6Loopback));
        Assert.True(LanLauncherController.IsLoopbackAddress(IPAddress.Parse("::ffff:127.0.0.1")));
        Assert.False(LanLauncherController.IsLoopbackAddress(IPAddress.Parse("192.168.1.50")));
        Assert.False(LanLauncherController.IsLoopbackAddress(IPAddress.Parse("10.0.0.5")));
        Assert.False(LanLauncherController.IsLoopbackAddress(null));
    }

    [Fact]
    public void QrCodeSvgProducesValidMatrixAndSvgMarkup()
    {
        string url = "http://192.168.1.10:8701/";
        bool[,] matrix = QrCodeSvg.EncodeMatrix(url);
        int size = matrix.GetLength(0);
        Assert.Equal(size, matrix.GetLength(1));
        Assert.True(size >= 21);

        // Verify 7x7 finder patterns at top-left, top-right, bottom-left
        AssertFinderPattern(matrix, 0, 0);
        AssertFinderPattern(matrix, 0, size - 7);
        AssertFinderPattern(matrix, size - 7, 0);

        // Verify alternating timing pattern at row 6 and col 6
        for (int i = 8; i < size - 8; i++)
        {
            bool expected = (i & 1) == 0;
            Assert.Equal(expected, matrix[6, i]);
            Assert.Equal(expected, matrix[i, 6]);
        }

        string svg = QrCodeSvg.GenerateSvg(url, quietZoneModules: 2);
        Assert.StartsWith("<svg ", svg, StringComparison.Ordinal);
        Assert.Contains($"viewBox=\"0 0 {size + 4} {size + 4}\"", svg, StringComparison.Ordinal);
        Assert.EndsWith("</svg>", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void LanSettingsStoreDoesNotCreateOnReadAndRoundtripsOnSave()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "mcremote-lan-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            string filePath = Path.Combine(tempDir, "settings.json");

            var defaults = LanSettingsStore.LoadOrDefault(filePath);
            Assert.False(defaults.LanOpen);
            Assert.Equal(8701, defaults.HttpPort);
            Assert.Equal(25585, defaults.TcpPort);
            Assert.False(File.Exists(filePath));

            LanSettingsStore.Save(filePath, new LanSettings
            {
                LanOpen = true,
                HttpPort = 8701,
                TcpPort = 25585
            });
            Assert.True(File.Exists(filePath));

            var reloaded = LanSettingsStore.LoadOrDefault(filePath);
            Assert.True(reloaded.LanOpen);
            Assert.Equal(8701, reloaded.HttpPort);
            Assert.Equal(25585, reloaded.TcpPort);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task SharedWorldAndTokensSurviveHotRebindWithActiveWebSocket()
    {
        var limits = SandboxConnectionLimits.CreateLanDefault();
        var sharedWorld = new SandboxWorld();
        var sharedBindingStore = new InMemoryViewerStreamBindingStore();
        var sharedTokenStore = new InMemorySandboxTokenStore();
        var sharedPairingStore = new InMemoryPairingApprovalStore(
            limits.MaxPendingPairCodes,
            limits.ExpiredPairRetentionGrace,
            limits.MaxTotalPairEntries);
        var controller = new LanLauncherController(initialLanOpen: false, httpPort: 0, tcpPort: 0);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        var app1 = SandboxServerApp.Build(new SandboxServerOptions
        {
            ListenUrl = "http://127.0.0.1:0",
            Limits = limits,
            EnableLauncher = true,
            LauncherController = controller,
            SharedWorld = sharedWorld,
            SharedBindingStore = sharedBindingStore,
            SharedTokenStore = sharedTokenStore,
            SharedPairingStore = sharedPairingStore
        });
        await app1.StartAsync(cts.Token);

        string url1 = app1.Urls.First();
        int tcpPort1 = app1.Services.GetRequiredService<TcpJsonRpcServer>().BoundPort;

        using var ws1 = new ClientWebSocket();
        await ws1.ConnectAsync(new Uri(url1.Replace("http://", "ws://", StringComparison.Ordinal) + "/ws/sync?viewerId=viewer-rebind"), cts.Token);
        await ReceiveWsJsonAsync(ws1, cts.Token); // initial snapshot

        string issuedToken;
        using (var tcp1 = new TcpClient())
        {
            await tcp1.ConnectAsync("127.0.0.1", tcpPort1, cts.Token);
            var utf8 = new UTF8Encoding(false);
            using var reader1 = new StreamReader(tcp1.GetStream(), utf8, false, 4096, leaveOpen: true);
            using var writer1 = new StreamWriter(tcp1.GetStream(), utf8, 4096, leaveOpen: true) { NewLine = "\n", AutoFlush = true };

            var begin = await CallTcpRpcAsync(reader1, writer1, 1, "auth.pairBegin", new JObject(), cts.Token);
            string code = begin["result"]!["pair_code"]!.Value<string>()!;
            string pairingId = begin["result"]!["pairing_id"]!.Value<string>()!;

            await SendWsJsonAsync(ws1, new JObject
            {
                ["type"] = "chat",
                ["viewerId"] = "viewer-rebind",
                ["message"] = $"/mcremote pair {code}"
            }, cts.Token);
            await ReceiveWsJsonAsync(ws1, cts.Token); // pairResult
            await ReceiveWsJsonAsync(ws1, cts.Token); // streamUpdated

            var poll = await CallTcpRpcAsync(reader1, writer1, 2, "auth.pairPoll", new JObject { ["pairing_id"] = pairingId }, cts.Token);
            issuedToken = poll["result"]!["token"]!.Value<string>()!;

            var hello1 = await CallTcpRpcAsync(reader1, writer1, 3, "hello", new JObject
            {
                ["protocol"] = WorldConstants.ProtocolVersion,
                ["auth"] = new JObject { ["token"] = issuedToken }
            }, cts.Token);
            Assert.NotNull(hello1["result"]);
            var set1 = await CallTcpRpcAsync(reader1, writer1, 4, "world.setBlock", new JArray(2, 64, 2, new JObject
            {
                ["block_id"] = "minecraft:diamond_block",
                ["state"] = new JObject()
            }), cts.Token);
            Assert.Null(set1["error"]);
            Assert.Equal(JTokenType.Null, set1["result"]!.Type);
        }

        // Stop app1 while ws1 is still open: must finish quickly (< 3 seconds)
        var sw = Stopwatch.StartNew();
        await app1.StopAsync(cts.Token);
        await app1.DisposeAsync();
        sw.Stop();
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(3), $"StopAsync took too long: {sw.Elapsed}");

        // Start app2 sharing the same world, bindings, and tokens
        controller.UpdateRuntimeState(lanOpen: true, httpPort: 0, tcpPort: 0);
        await using var app2 = SandboxServerApp.Build(new SandboxServerOptions
        {
            ListenUrl = "http://127.0.0.1:0",
            Limits = limits,
            EnableLauncher = true,
            LauncherController = controller,
            SharedWorld = sharedWorld,
            SharedBindingStore = sharedBindingStore,
            SharedTokenStore = sharedTokenStore,
            SharedPairingStore = sharedPairingStore
        });
        await app2.StartAsync(cts.Token);

        int tcpPort2 = app2.Services.GetRequiredService<TcpJsonRpcServer>().BoundPort;
        using var tcp2 = new TcpClient();
        await tcp2.ConnectAsync("127.0.0.1", tcpPort2, cts.Token);
        var utf8_2 = new UTF8Encoding(false);
        using var reader2 = new StreamReader(tcp2.GetStream(), utf8_2, false, 4096, leaveOpen: true);
        using var writer2 = new StreamWriter(tcp2.GetStream(), utf8_2, 4096, leaveOpen: true) { NewLine = "\n", AutoFlush = true };

        var hello2 = await CallTcpRpcAsync(reader2, writer2, 10, "hello", new JObject
        {
            ["protocol"] = WorldConstants.ProtocolVersion,
            ["auth"] = new JObject { ["token"] = issuedToken }
        }, cts.Token);
        Assert.NotNull(hello2["result"]);

        var getRes = await CallTcpRpcAsync(reader2, writer2, 11, "world.getBlock", new JArray(2, 64, 2), cts.Token);
        Assert.Equal("minecraft:diamond_block", getRes["result"]!["block_id"]!.Value<string>());
    }

    [Fact]
    public async Task LanLauncherLimitsEndpointUpdatesSetBlocksVolumeAndBuildRangeLive()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "mcremote-lan-limits-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            string settingsPath = Path.Combine(tempDir, "settings.json");

            var world = new SandboxWorld();
            var controller = new LanLauncherController(
                initialLanOpen: false,
                httpPort: 0,
                tcpPort: 0,
                settingsFilePath: settingsPath);

            await using var app = SandboxServerApp.Build(new SandboxServerOptions
            {
                ListenUrl = "http://127.0.0.1:0",
                TcpListenPort = 0,
                AuthEnforcement = false,
                Limits = SandboxConnectionLimits.CreateLanDefault(),
                EnableLauncher = true,
                LauncherController = controller,
                SharedWorld = world
            });
            await app.StartAsync();

            string baseUrl = app.Urls.First();
            int tcpPort = app.Services.GetRequiredService<TcpJsonRpcServer>().BoundPort;
            using var http = new HttpClient();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

            var initialStatus = JObject.Parse(await http.GetStringAsync($"{baseUrl}/api/launcher/status", cts.Token));
            Assert.Equal(32768, initialStatus["maxSetBlocksVolume"]!.Value<int>());
            Assert.Equal(1000, initialStatus["buildRange"]!.Value<int>());

            using var tcp = new TcpClient();
            await tcp.ConnectAsync("127.0.0.1", tcpPort, cts.Token);
            var utf8 = new UTF8Encoding(false);
            using var reader = new StreamReader(tcp.GetStream(), utf8, false, 4096, leaveOpen: true);
            using var writer = new StreamWriter(tcp.GetStream(), utf8, 4096, leaveOpen: true) { NewLine = "\n", AutoFlush = true };

            var hello = await CallTcpRpcAsync(reader, writer, 1, "hello", new JObject
            {
                ["protocol"] = WorldConstants.ProtocolVersion
            }, cts.Token);
            Assert.Equal("24.1.0", hello["result"]!["protocol"]!.Value<string>());

            var goldSpec = new JObject { ["block_id"] = "minecraft:gold_block", ["state"] = new JObject() };
            // 64 x 10 x 64 = 40,960 > default 32,768 -> rejected before live limit increase
            var rejected = await CallTcpRpcAsync(reader, writer, 2, "world.setBlocks", new JArray(0, 64, 0, 63, 73, 63, goldSpec), cts.Token);
            Assert.Equal("block_count_limit_exceeded", rejected["error"]!["data"]!["reason"]!.Value<string>());

            using var req = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/launcher/limits");
            req.Headers.Add("X-McRemote-Launcher", "1");
            req.Content = new StringContent(
                new JObject { ["maxSetBlocksVolume"] = 262144, ["buildRange"] = 800 }.ToString(Formatting.None),
                Encoding.UTF8,
                "application/json");
            var res = await http.SendAsync(req, cts.Token);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);

            var accepted = await CallTcpRpcAsync(reader, writer, 3, "world.setBlocks", new JArray(0, 64, 0, 63, 73, 63, goldSpec), cts.Token);
            Assert.Null(accepted["error"]);
            Assert.Equal(40960, world.ModifiedCellCount);

            var persisted = LanSettingsStore.LoadOrDefault(settingsPath);
            Assert.Equal(262144, persisted.MaxSetBlocksVolume);
            Assert.Equal(800, persisted.BuildRange);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static void AssertFinderPattern(bool[,] matrix, int top, int left)
    {
        for (int dr = 0; dr < 7; dr++)
        {
            for (int dc = 0; dc < 7; dc++)
            {
                bool expected = dr == 0 || dr == 6 || dc == 0 || dc == 6 || (dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4);
                Assert.Equal(expected, matrix[top + dr, left + dc]);
            }
        }
    }
}
