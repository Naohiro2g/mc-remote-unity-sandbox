using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Code2Create.UnitySandbox.Server.Persistence;
using Code2Create.UnitySandbox.World;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Code2Create.UnitySandbox.Server.Sync
{
    /// <summary>
    /// Manages WebSocket display sync connections (/ws/sync), sending snapshots, box-based blockDelta,
    /// chat messages, streamUpdated notifications, and handling /mcremote pair NNN-NNN approvals.
    /// Broadcast messages intentionally omit viewerId and wireScopeId.
    /// </summary>
    public sealed class DisplaySyncHub : IDisposable
    {
        private static readonly Regex PairCodeRegex = new Regex(@"^[0-9]{3}-[0-9]{3}$", RegexOptions.Compiled);

        private readonly SandboxWorld world;
        private readonly IViewerStreamBindingStore bindingStore;
        private readonly IPairingApprovalStore pairingStore;
        private readonly ISandboxTokenStore tokenStore;
        private readonly PairingRateLimiter rateLimiter;
        private readonly Func<DateTimeOffset> clock;
        private readonly int maxMessageBytes;
        private readonly WorldPersistenceService? worldPersistence;
        private readonly ConcurrentDictionary<string, SyncConnection> connections = new ConcurrentDictionary<string, SyncConnection>(StringComparer.Ordinal);
        private readonly CancellationTokenSource hubStoppingCts = new CancellationTokenSource();
        private readonly object poseGate = new object();
        private readonly Dictionary<string, ViewerPoseEntry> viewerPoses = new Dictionary<string, ViewerPoseEntry>(StringComparer.Ordinal);
        private readonly object chatListenerGate = new object();
        private readonly Dictionary<string, Dictionary<string, Action<string>>> viewerChatListeners =
            new Dictionary<string, Dictionary<string, Action<string>>>(StringComparer.Ordinal);

        public DisplaySyncHub(
            SandboxWorld world,
            IViewerStreamBindingStore bindingStore,
            IPairingApprovalStore pairingStore,
            PairingRateLimiter? rateLimiter = null,
            Func<DateTimeOffset>? clock = null,
            ISandboxTokenStore? tokenStore = null,
            int maxMessageBytes = 65_536,
            WorldPersistenceService? worldPersistence = null)
        {
            if (maxMessageBytes <= 0) throw new ArgumentOutOfRangeException(nameof(maxMessageBytes));
            this.world = world ?? throw new ArgumentNullException(nameof(world));
            this.bindingStore = bindingStore ?? throw new ArgumentNullException(nameof(bindingStore));
            this.pairingStore = pairingStore ?? throw new ArgumentNullException(nameof(pairingStore));
            this.rateLimiter = rateLimiter ?? new PairingRateLimiter();
            this.clock = clock ?? (() => DateTimeOffset.UtcNow);
            this.tokenStore = tokenStore ?? new InMemorySandboxTokenStore();
            this.maxMessageBytes = maxMessageBytes;
            this.worldPersistence = worldPersistence;

            if (this.worldPersistence != null)
            {
                foreach (PersistedViewerPose saved in this.worldPersistence.GetViewerPoses())
                {
                    viewerPoses[saved.PoseKey] = new ViewerPoseEntry
                    {
                        Dimension = saved.Dimension,
                        X = saved.X,
                        Y = saved.Y,
                        Z = saved.Z,
                        Yaw = saved.Yaw,
                        Pitch = saved.Pitch,
                        Flying = saved.Flying,
                        HasPose = true,
                        PoseSeq = 1,
                        UpdatedAt = saved.UpdatedAt
                    };
                }
            }

            this.world.BlockDeltaEmitted += OnBlockDeltaEmitted;
            this.world.ChatEmitted += OnChatEmitted;
            this.world.WorldReset += OnWorldReset;
        }

        public static string ComputeViewerPoseKey(string viewerId)
        {
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes("mcr-viewer-v1:" + viewerId.Trim()));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        public int ActiveConnectionCount => connections.Count;

        public bool IsViewerOnline(string viewerId)
        {
            if (string.IsNullOrEmpty(viewerId)) return false;
            foreach (var conn in connections.Values)
            {
                if (conn.IsOpen && string.Equals(conn.ViewerId, viewerId, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        public PlayerAccessStatus TryGetViewerPlayerState(string? viewerId, out SandboxPlayerState state)
        {
            state = default;
            if (string.IsNullOrEmpty(viewerId)) return PlayerAccessStatus.AuthRequired;
            if (!IsViewerOnline(viewerId)) return PlayerAccessStatus.PlayerOffline;

            string poseKey = ComputeViewerPoseKey(viewerId);
            lock (poseGate)
            {
                ViewerPoseEntry entry = GetOrCreatePoseEntryLocked(poseKey);
                state = entry.ToState();
                return PlayerAccessStatus.Ok;
            }
        }

        public PlayerAccessStatus TrySetViewerPosition(
            string? viewerId,
            string dimension,
            double absX,
            double absY,
            double absZ,
            out SandboxPlayerState updated) =>
            TryUpdateViewerPose(viewerId, true, dimension, absX, absY, absZ, false, 0.0, 0.0, out updated);

        public PlayerAccessStatus TrySetViewerPose(
            string? viewerId,
            string dimension,
            double absX,
            double absY,
            double absZ,
            double normalizedYaw,
            double pitch,
            out SandboxPlayerState updated) =>
            TryUpdateViewerPose(viewerId, true, dimension, absX, absY, absZ, true, normalizedYaw, pitch, out updated);

        public PlayerAccessStatus TrySetViewerRotation(
            string? viewerId,
            double normalizedYaw,
            double pitch,
            out SandboxPlayerState updated) =>
            TryUpdateViewerPose(viewerId, false, WorldConstants.DefaultDimension, 0.0, 0.0, 0.0, true, normalizedYaw, pitch, out updated);

        public void RegisterViewerChatListener(string viewerId, string listenerId, Action<string> onChatMessage)
        {
            if (string.IsNullOrEmpty(viewerId)) throw new ArgumentException("viewerId is required.", nameof(viewerId));
            if (string.IsNullOrEmpty(listenerId)) throw new ArgumentException("listenerId is required.", nameof(listenerId));
            if (onChatMessage == null) throw new ArgumentNullException(nameof(onChatMessage));

            lock (chatListenerGate)
            {
                if (!viewerChatListeners.TryGetValue(viewerId, out var map))
                {
                    map = new Dictionary<string, Action<string>>(StringComparer.Ordinal);
                    viewerChatListeners[viewerId] = map;
                }
                map[listenerId] = onChatMessage;
            }
        }

        public void UnregisterViewerChatListener(string viewerId, string listenerId)
        {
            if (string.IsNullOrEmpty(viewerId) || string.IsNullOrEmpty(listenerId)) return;
            lock (chatListenerGate)
            {
                if (viewerChatListeners.TryGetValue(viewerId, out var map))
                {
                    map.Remove(listenerId);
                    if (map.Count == 0)
                    {
                        viewerChatListeners.Remove(viewerId);
                    }
                }
            }
        }

        public async Task HandleWebSocketAsync(WebSocket socket, CancellationToken cancellationToken, string? initialViewerId = null)
        {
            var connId = Guid.NewGuid().ToString("N");
            var conn = new SyncConnection(connId, socket)
            {
                ViewerId = string.IsNullOrWhiteSpace(initialViewerId) ? null : initialViewerId.Trim()
            };
            connections[connId] = conn;
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, hubStoppingCts.Token);
            CancellationToken loopToken = linkedCts.Token;

            try
            {
                if (conn.ViewerId != null)
                {
                    bindingStore.GetOrCreatePlayerUuid(conn.ViewerId);
                }
                var initialSnapshot = world.GetSnapshot();
                var initialActive = conn.ViewerId != null ? bindingStore.GetActiveStreamForViewer(conn.ViewerId) : null;
                await conn.SendAsync(BuildSnapshotJson(initialSnapshot, initialActive), loopToken).ConfigureAwait(false);
                if (conn.ViewerId != null && TryBuildPersistedPoseJson(conn.ViewerId, out string initialPoseJson, out bool poseSeqBumped))
                {
                    await conn.SendAsync(initialPoseJson, loopToken).ConfigureAwait(false);
                    if (poseSeqBumped)
                    {
                        SendToViewerExcept(conn.ViewerId, conn.ConnectionId, initialPoseJson);
                    }
                }

                var buffer = new byte[16 * 1024];
                while (socket.State == WebSocketState.Open && !loopToken.IsCancellationRequested)
                {
                    string? message = await ReceiveTextMessageAsync(socket, buffer, maxMessageBytes, loopToken).ConfigureAwait(false);
                    if (message == null) break;
                    await HandleClientMessageAsync(conn, message, loopToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (loopToken.IsCancellationRequested)
            {
            }
            catch (WebSocketException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
            finally
            {
                connections.TryRemove(connId, out _);
                conn.Dispose();
            }
        }

        public void NotifyStreamOriginChanged(string streamId, string dimension, Int3 origin)
        {
            bindingStore.UpdateStreamOrigin(streamId, dimension, origin);
            var active = new ActiveStreamInfo(streamId, dimension, origin);
            var payload = BuildStreamUpdatedJson(active);
            var viewers = new HashSet<string>(bindingStore.GetViewersForStream(streamId), StringComparer.Ordinal);

            foreach (var conn in connections.Values)
            {
                if (conn.ViewerId != null && viewers.Contains(conn.ViewerId))
                {
                    _ = SendSafeAsync(conn, payload);
                }
            }
        }

        private async Task HandleClientMessageAsync(SyncConnection conn, string rawJson, CancellationToken cancellationToken)
        {
            JObject obj;
            try
            {
                var parsed = JToken.Parse(rawJson);
                if (parsed is not JObject parsedObj) return;
                obj = parsedObj;
            }
            catch (JsonException)
            {
                return;
            }

            string? type = obj.Value<string>("type");
            if (string.IsNullOrEmpty(type)) return;

            string? viewerId = obj.Value<string>("viewerId");
            if (!string.IsNullOrWhiteSpace(viewerId))
            {
                conn.ViewerId = viewerId.Trim();
                bindingStore.GetOrCreatePlayerUuid(conn.ViewerId);
            }

            switch (type)
            {
                case "resync":
                {
                    var snapshot = world.GetSnapshot();
                    var active = conn.ViewerId != null ? bindingStore.GetActiveStreamForViewer(conn.ViewerId) : null;
                    string payload = BuildSnapshotJson(snapshot, active);
                    await conn.SendAsync(payload, cancellationToken).ConfigureAwait(false);
                    if (conn.ViewerId != null && TryBuildPersistedPoseJson(conn.ViewerId, out string resyncPoseJson, out bool poseSeqBumped))
                    {
                        await conn.SendAsync(resyncPoseJson, cancellationToken).ConfigureAwait(false);
                        if (poseSeqBumped)
                        {
                            SendToViewerExcept(conn.ViewerId, conn.ConnectionId, resyncPoseJson);
                        }
                    }
                    break;
                }

                case "approvePair":
                {
                    string pairCode = (obj.Value<string>("pairCode") ?? string.Empty).Trim();
                    await HandleApprovePairAsync(conn, pairCode, cancellationToken).ConfigureAwait(false);
                    break;
                }

                case "chat":
                {
                    string text = (obj.Value<string>("message") ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(text)) break;
                    if (TryExtractPairCommandCode(text, out string extractedCode))
                    {
                        await HandleApprovePairAsync(conn, extractedCode, cancellationToken).ConfigureAwait(false);
                    }
                    else if (!text.StartsWith("/", StringComparison.Ordinal))
                    {
                        var active = conn.ViewerId != null ? bindingStore.GetActiveStreamForViewer(conn.ViewerId) : null;
                        if (active != null)
                        {
                            world.PostChat(new StreamBuildContext(active.StreamId), text);
                            if (!string.IsNullOrEmpty(conn.ViewerId))
                            {
                                NotifyViewerChatListeners(conn.ViewerId, text);
                            }
                        }
                        else
                        {
                            // Keep unpaired anonymous chat local to the sender screen so public classrooms/sandboxes are not spammed.
                            string localPayload = new JObject
                            {
                                ["type"] = "chat",
                                ["worldEpoch"] = world.WorldEpoch,
                                ["seq"] = world.Seq,
                                ["streamId"] = "local",
                                ["message"] = text
                            }.ToString(Formatting.None);
                            await conn.SendAsync(localPayload, cancellationToken).ConfigureAwait(false);
                        }
                    }
                    break;
                }

                case "playerPose":
                {
                    if (!string.IsNullOrEmpty(conn.ViewerId))
                    {
                        HandleViewerPoseReport(conn.ViewerId, obj);
                    }
                    break;
                }
            }
        }

        private static bool TryExtractPairCommandCode(string text, out string pairCode)
        {
            pairCode = string.Empty;
            if (!text.StartsWith("/mcremote pair", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            string remainder = text.Substring("/mcremote pair".Length).Trim();
            if (TryNormalizeAsciiPairDigits(remainder, out string normalizedFormatted))
            {
                pairCode = normalizedFormatted;
                return true;
            }
            pairCode = remainder;
            return true;
        }

        private static bool TryNormalizeAsciiPairDigits(string raw, out string formatted)
        {
            formatted = string.Empty;
            if (string.IsNullOrEmpty(raw)) return false;

            Span<char> digits = stackalloc char[6];
            int count = 0;
            foreach (char c in raw)
            {
                if (c >= '0' && c <= '9')
                {
                    if (count >= 6) return false;
                    digits[count++] = c;
                }
                else if (char.IsDigit(c))
                {
                    // Reject fullwidth or non-ASCII digits per wire-format-design_ja.md §6.5
                    return false;
                }
            }

            if (count != 6) return false;
            formatted = $"{new string(digits[..3])}-{new string(digits[3..])}";
            return true;
        }

        private async Task HandleApprovePairAsync(SyncConnection conn, string pairCode, CancellationToken cancellationToken)
        {
            DateTimeOffset now = clock();
            var limit = rateLimiter.CheckAllowed(conn.ConnectionId, conn.ViewerId, now);
            if (!limit.Allowed)
            {
                await conn.SendAsync(BuildPairResultJson(false, pairCode, "rate_limited", 0, null), cancellationToken)
                    .ConfigureAwait(false);
                return;
            }

            if (string.IsNullOrEmpty(conn.ViewerId))
            {
                int remaining = rateLimiter.RecordFailure(conn.ConnectionId, null, now);
                await conn.SendAsync(BuildPairResultJson(false, pairCode, "missing_viewer_id", remaining, null), cancellationToken)
                    .ConfigureAwait(false);
                return;
            }

            if (!PairCodeRegex.IsMatch(pairCode))
            {
                int remaining = rateLimiter.RecordFailure(conn.ConnectionId, conn.ViewerId, now);
                await conn.SendAsync(BuildPairResultJson(false, pairCode, "invalid_pair_code_format", remaining, null), cancellationToken)
                    .ConfigureAwait(false);
                return;
            }

            var outcome = pairingStore.TryApproveCode(pairCode, conn.ViewerId, bindingStore, tokenStore, now);
            if (!outcome.Approved || outcome.StreamId == null)
            {
                int remaining = rateLimiter.RecordFailure(conn.ConnectionId, conn.ViewerId, now);
                await conn.SendAsync(BuildPairResultJson(false, pairCode, outcome.Reason ?? "invalid_pair_code", remaining, null), cancellationToken)
                    .ConfigureAwait(false);
                return;
            }

            var active = bindingStore.GetActiveStreamForViewer(conn.ViewerId);

            await conn.SendAsync(BuildPairResultJson(true, pairCode, null, limit.RemainingAttempts, active), cancellationToken)
                .ConfigureAwait(false);

            if (active != null)
            {
                string streamPayload = BuildStreamUpdatedJson(active);
                foreach (var target in connections.Values)
                {
                    if (string.Equals(target.ViewerId, conn.ViewerId, StringComparison.Ordinal))
                    {
                        await target.SendAsync(streamPayload, cancellationToken).ConfigureAwait(false);
                    }
                }
            }
        }

        private void OnBlockDeltaEmitted(WorldBlockDeltaEvent ev)
        {
            string payload = new JObject
            {
                ["type"] = "blockDelta",
                ["worldEpoch"] = ev.WorldEpoch,
                ["seq"] = ev.Seq,
                ["streamId"] = ev.StreamId,
                ["bounds"] = new JObject
                {
                    ["min"] = new JArray(ev.Bounds.Min.ToArray()),
                    ["max"] = new JArray(ev.Bounds.Max.ToArray())
                },
                ["block"] = ev.Block.ToJson()
            }.ToString(Formatting.None);

            BroadcastRaw(payload);
        }

        private void OnChatEmitted(WorldChatEvent ev)
        {
            string payload = new JObject
            {
                ["type"] = "chat",
                ["worldEpoch"] = ev.WorldEpoch,
                ["seq"] = ev.Seq,
                ["streamId"] = ev.StreamId,
                ["message"] = ev.Message
            }.ToString(Formatting.None);

            BroadcastRaw(payload);
        }

        private void OnWorldReset(WorldResetEvent resetEvent)
        {
            var snapshot = world.GetSnapshot();
            foreach (var conn in connections.Values)
            {
                var active = conn.ViewerId != null ? bindingStore.GetActiveStreamForViewer(conn.ViewerId) : null;
                string payload = BuildSnapshotJson(snapshot, active);
                _ = SendSafeAsync(conn, payload);
            }
        }

        private void BroadcastRaw(string payload)
        {
            foreach (var conn in connections.Values)
            {
                _ = SendSafeAsync(conn, payload);
            }
        }

        private static async Task SendSafeAsync(SyncConnection conn, string payload)
        {
            try
            {
                await conn.SendAsync(payload, CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                // Connection cleanup is handled by the receive loop.
            }
        }

        private static string BuildSnapshotJson(WorldSnapshot snapshot, ActiveStreamInfo? active)
        {
            var regionsArr = new JArray();
            foreach (var region in snapshot.Regions)
            {
                regionsArr.Add(new JObject
                {
                    ["bounds"] = new JObject
                    {
                        ["min"] = new JArray(region.Bounds.Min.ToArray()),
                        ["max"] = new JArray(region.Bounds.Max.ToArray())
                    },
                    ["block"] = region.Block.ToJson()
                });
            }

            return new JObject
            {
                ["type"] = "snapshot",
                ["worldEpoch"] = snapshot.WorldEpoch,
                ["seq"] = snapshot.Seq,
                ["worldConstants"] = new JObject
                {
                    ["yMin"] = WorldConstants.YMin,
                    ["yMax"] = WorldConstants.YMax,
                    ["ySea"] = WorldConstants.YSea,
                    ["yGround"] = WorldConstants.YGround,
                    ["yCloud"] = WorldConstants.YCloud,
                    ["ySteveMin"] = WorldConstants.YSteveMin,
                    ["ySteveMax"] = WorldConstants.YSteveMax
                },
                ["regions"] = regionsArr,
                ["activeStream"] = SerializeActiveStream(active)
            }.ToString(Formatting.None);
        }

        private static string BuildStreamUpdatedJson(ActiveStreamInfo active)
        {
            return new JObject
            {
                ["type"] = "streamUpdated",
                ["activeStream"] = SerializeActiveStream(active)
            }.ToString(Formatting.None);
        }

        private static string BuildPairResultJson(
            bool approved,
            string pairCode,
            string? reason,
            int remainingAttempts,
            ActiveStreamInfo? active)
        {
            return new JObject
            {
                ["type"] = "pairResult",
                ["approved"] = approved,
                ["pairCode"] = pairCode,
                ["reason"] = reason == null ? JValue.CreateNull() : new JValue(reason),
                ["remainingAttempts"] = remainingAttempts,
                ["activeStream"] = SerializeActiveStream(active)
            }.ToString(Formatting.None);
        }

        private static JToken SerializeActiveStream(ActiveStreamInfo? active)
        {
            if (active == null) return JValue.CreateNull();
            return new JObject
            {
                ["streamId"] = active.StreamId,
                ["dimension"] = active.Dimension,
                ["origin"] = new JArray(active.Origin.ToArray())
            };
        }

        private static async Task<string?> ReceiveTextMessageAsync(
            WebSocket socket,
            byte[] buffer,
            int maxMessageBytes,
            CancellationToken cancellationToken)
        {
            using var ms = new System.IO.MemoryStream();
            while (true)
            {
                var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    if (socket.State == WebSocketState.CloseReceived)
                    {
                        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, string.Empty, cancellationToken)
                            .ConfigureAwait(false);
                    }
                    return null;
                }

                if (result.Count > maxMessageBytes - ms.Length)
                {
                    using var closeCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    closeCts.CancelAfter(TimeSpan.FromSeconds(2));
                    try
                    {
                        if (socket.State == WebSocketState.Open || socket.State == WebSocketState.CloseReceived)
                        {
                            await socket.CloseOutputAsync(WebSocketCloseStatus.MessageTooBig, "message too big", closeCts.Token)
                                .ConfigureAwait(false);
                        }
                    }
                    catch
                    {
                    }
                    return null;
                }

                if (result.Count > 0)
                {
                    ms.Write(buffer, 0, result.Count);
                }

                if (result.EndOfMessage)
                {
                    if (result.MessageType != WebSocketMessageType.Text) return string.Empty;
                    return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
                }
            }
        }

        public async Task CloseAllConnectionsAsync(CancellationToken cancellationToken = default)
        {
            var snapshot = connections.Values.ToArray();
            if (snapshot.Length > 0)
            {
                var tasks = new Task[snapshot.Length];
                for (int i = 0; i < snapshot.Length; i++)
                {
                    tasks[i] = snapshot[i].CloseSafeAsync(cancellationToken);
                }
                await Task.WhenAll(tasks).ConfigureAwait(false);
            }

            try
            {
                hubStoppingCts.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }

            for (int i = 0; i < snapshot.Length; i++)
            {
                snapshot[i].AbortSafe();
            }
        }

        public void Dispose()
        {
            world.BlockDeltaEmitted -= OnBlockDeltaEmitted;
            world.ChatEmitted -= OnChatEmitted;
            world.WorldReset -= OnWorldReset;
            try { hubStoppingCts.Cancel(); } catch (ObjectDisposedException) { }
            hubStoppingCts.Dispose();
        }

        private sealed class SyncConnection : IDisposable
        {
            private readonly WebSocket socket;
            private readonly SemaphoreSlim sendGate = new SemaphoreSlim(1, 1);

            public string ConnectionId { get; }
            public string? ViewerId { get; set; }
            public bool IsOpen => socket.State == WebSocketState.Open;

            public SyncConnection(string connectionId, WebSocket socket)
            {
                ConnectionId = connectionId;
                this.socket = socket;
            }

            public async Task SendAsync(string text, CancellationToken cancellationToken)
            {
                if (socket.State != WebSocketState.Open) return;
                byte[] bytes = Encoding.UTF8.GetBytes(text);
                await sendGate.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    if (socket.State == WebSocketState.Open)
                    {
                        await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cancellationToken)
                            .ConfigureAwait(false);
                    }
                }
                finally
                {
                    sendGate.Release();
                }
            }

            public async Task CloseSafeAsync(CancellationToken cancellationToken)
            {
                try
                {
                    if (socket.State != WebSocketState.Open && socket.State != WebSocketState.CloseReceived)
                    {
                        return;
                    }
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    cts.CancelAfter(TimeSpan.FromMilliseconds(150));
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Server stopping", cts.Token)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
                catch (WebSocketException)
                {
                }
                catch (ObjectDisposedException)
                {
                }
                catch (InvalidOperationException)
                {
                }
            }

            public void AbortSafe()
            {
                try
                {
                    if (socket.State != WebSocketState.Closed && socket.State != WebSocketState.Aborted)
                    {
                        socket.Abort();
                    }
                }
                catch
                {
                }
            }

            public void Dispose() => sendGate.Dispose();
        }

        private PlayerAccessStatus TryUpdateViewerPose(
            string? viewerId,
            bool hasPos,
            string dimension,
            double absX,
            double absY,
            double absZ,
            bool hasRotation,
            double normalizedYaw,
            double pitch,
            out SandboxPlayerState updated)
        {
            updated = default;
            if (string.IsNullOrEmpty(viewerId)) return PlayerAccessStatus.AuthRequired;
            if (!IsViewerOnline(viewerId)) return PlayerAccessStatus.PlayerOffline;

            string poseKey = ComputeViewerPoseKey(viewerId);
            DateTimeOffset now = clock();
            PersistedViewerPose? toPersist = null;
            string payload;
            lock (poseGate)
            {
                ViewerPoseEntry entry = GetOrCreatePoseEntryLocked(poseKey);
                if (hasPos)
                {
                    entry.Dimension = dimension;
                    entry.X = absX;
                    entry.Y = absY;
                    entry.Z = absZ;
                }
                if (hasRotation)
                {
                    entry.Yaw = SandboxWireNumbers.NormalizeYaw(normalizedYaw);
                    entry.Pitch = pitch;
                }
                entry.HasPose = true;
                entry.UpdatedAt = now;
                entry.PoseSeq++;
                TrimViewerPosesLocked();
                updated = entry.ToState();
                payload = BuildPlayerPoseJson(entry.PoseSeq, hasPos, updated, hasRotation, hasFlying: false, flying: false);
                if (worldPersistence != null)
                {
                    toPersist = entry.ToPersistedPose(poseKey);
                }
            }

            if (toPersist != null)
            {
                worldPersistence!.RecordViewerPose(toPersist);
            }

            SendToViewer(viewerId, payload);
            return PlayerAccessStatus.Ok;
        }

        private bool TryBuildPersistedPoseJson(string viewerId, out string payload, out bool poseSeqBumped)
        {
            poseSeqBumped = false;
            string poseKey = ComputeViewerPoseKey(viewerId);
            lock (poseGate)
            {
                if (viewerPoses.TryGetValue(poseKey, out var entry) && entry.HasPose)
                {
                    if (entry.PoseSeq < 1)
                    {
                        entry.PoseSeq = 1;
                        poseSeqBumped = true;
                    }
                    payload = BuildPlayerPoseJson(entry.PoseSeq, true, entry.ToState(), true, hasFlying: true, flying: entry.Flying);
                    return true;
                }
            }
            payload = string.Empty;
            return false;
        }

        private void HandleViewerPoseReport(string viewerId, JObject obj)
        {
            if (!obj.TryGetValue("pos", StringComparison.Ordinal, out var posToken) ||
                posToken is not JArray posArr ||
                posArr.Count != 3 ||
                !TryReadFiniteDouble(posArr[0], out double x) ||
                !TryReadFiniteDouble(posArr[1], out double y) ||
                !TryReadFiniteDouble(posArr[2], out double z) ||
                !obj.TryGetValue("yaw", StringComparison.Ordinal, out var yawToken) ||
                !TryReadFiniteDouble(yawToken, out double yaw) ||
                !obj.TryGetValue("pitch", StringComparison.Ordinal, out var pitchToken) ||
                !TryReadFiniteDouble(pitchToken, out double pitch))
            {
                return;
            }

            long clientPoseSeq = 0;
            if (obj.TryGetValue("poseSeq", StringComparison.Ordinal, out var seqToken) &&
                seqToken.Type == JTokenType.Integer)
            {
                clientPoseSeq = seqToken.Value<long>();
            }

            bool hasFlying = obj.TryGetValue("flying", StringComparison.Ordinal, out var flyingToken) &&
                             flyingToken.Type == JTokenType.Boolean;
            bool reportedFlying = hasFlying && flyingToken!.Value<bool>();

            double normalizedYaw = SandboxWireNumbers.NormalizeYaw(yaw);
            double clampedPitch = Math.Clamp(pitch, -90.0, 90.0);
            string poseKey = ComputeViewerPoseKey(viewerId);
            DateTimeOffset now = clock();
            PersistedViewerPose? toPersist = null;

            lock (poseGate)
            {
                ViewerPoseEntry entry = GetOrCreatePoseEntryLocked(poseKey);
                if (clientPoseSeq < entry.PoseSeq)
                {
                    return;
                }
                bool nextFlying = hasFlying ? reportedFlying : entry.Flying;
                bool changed = !entry.HasPose ||
                               entry.X != x ||
                               entry.Y != y ||
                               entry.Z != z ||
                               entry.Yaw != normalizedYaw ||
                               entry.Pitch != clampedPitch ||
                               entry.Flying != nextFlying;
                entry.X = x;
                entry.Y = y;
                entry.Z = z;
                entry.Yaw = normalizedYaw;
                entry.Pitch = clampedPitch;
                entry.Flying = nextFlying;
                entry.HasPose = true;
                entry.UpdatedAt = now;
                TrimViewerPosesLocked();
                if (changed && worldPersistence != null)
                {
                    toPersist = entry.ToPersistedPose(poseKey);
                }
            }

            if (toPersist != null)
            {
                worldPersistence!.RecordViewerPose(toPersist);
            }
        }

        private ViewerPoseEntry GetOrCreatePoseEntryLocked(string poseKey)
        {
            if (!viewerPoses.TryGetValue(poseKey, out var entry))
            {
                entry = new ViewerPoseEntry
                {
                    UpdatedAt = clock()
                };
                viewerPoses[poseKey] = entry;
            }
            return entry;
        }

        private void TrimViewerPosesLocked()
        {
            if (viewerPoses.Count <= WorldPersistenceService.MaxViewerPoses)
            {
                return;
            }

            var keysToRemove = viewerPoses
                .OrderByDescending(kv => kv.Value.UpdatedAt)
                .Skip(WorldPersistenceService.MaxViewerPoses)
                .Select(kv => kv.Key)
                .ToArray();
            for (int i = 0; i < keysToRemove.Length; i++)
            {
                viewerPoses.Remove(keysToRemove[i]);
            }
        }

        private void SendToViewer(string viewerId, string payload)
        {
            foreach (var conn in connections.Values)
            {
                if (conn.IsOpen && string.Equals(conn.ViewerId, viewerId, StringComparison.Ordinal))
                {
                    _ = SendSafeAsync(conn, payload);
                }
            }
        }

        private void SendToViewerExcept(string viewerId, string excludeConnectionId, string payload)
        {
            foreach (var conn in connections.Values)
            {
                if (conn.IsOpen &&
                    !string.Equals(conn.ConnectionId, excludeConnectionId, StringComparison.Ordinal) &&
                    string.Equals(conn.ViewerId, viewerId, StringComparison.Ordinal))
                {
                    _ = SendSafeAsync(conn, payload);
                }
            }
        }

        private void NotifyViewerChatListeners(string viewerId, string message)
        {
            Action<string>[] snapshot;
            lock (chatListenerGate)
            {
                if (!viewerChatListeners.TryGetValue(viewerId, out var map) || map.Count == 0)
                {
                    return;
                }
                snapshot = map.Values.ToArray();
            }

            for (int i = 0; i < snapshot.Length; i++)
            {
                snapshot[i](message);
            }
        }

        private static string BuildPlayerPoseJson(
            long poseSeq,
            bool hasPos,
            SandboxPlayerState state,
            bool hasRotation,
            bool hasFlying,
            bool flying)
        {
            var obj = new JObject
            {
                ["type"] = "playerPose",
                ["poseSeq"] = poseSeq,
                ["hasPos"] = hasPos,
                ["hasRotation"] = hasRotation
            };

            if (hasPos)
            {
                obj["pos"] = new JArray(
                    SandboxWireNumbers.Position(state.X),
                    SandboxWireNumbers.Position(state.Y),
                    SandboxWireNumbers.Position(state.Z));
            }
            if (hasRotation)
            {
                obj["yaw"] = SandboxWireNumbers.Yaw(state.Yaw);
                obj["pitch"] = SandboxWireNumbers.Pitch(state.Pitch);
            }
            if (hasFlying)
            {
                obj["flying"] = flying;
            }

            return obj.ToString(Formatting.None);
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

        private sealed class ViewerPoseEntry
        {
            public string Dimension { get; set; } = WorldConstants.DefaultDimension;
            public double X { get; set; } = WorldConstants.DefaultSpawnX;
            public double Y { get; set; } = WorldConstants.DefaultSpawnY;
            public double Z { get; set; } = WorldConstants.DefaultSpawnZ;
            public double Yaw { get; set; } = WorldConstants.DefaultSpawnYaw;
            public double Pitch { get; set; } = WorldConstants.DefaultSpawnPitch;
            public bool Flying { get; set; }
            public bool HasPose { get; set; }
            public long PoseSeq { get; set; }
            public DateTimeOffset UpdatedAt { get; set; }

            public SandboxPlayerState ToState() =>
                new SandboxPlayerState(Dimension, X, Y, Z, Yaw, Pitch);

            public PersistedViewerPose ToPersistedPose(string poseKey) =>
                new PersistedViewerPose(poseKey, Dimension, X, Y, Z, Yaw, Pitch, Flying, UpdatedAt);
        }
    }
}
