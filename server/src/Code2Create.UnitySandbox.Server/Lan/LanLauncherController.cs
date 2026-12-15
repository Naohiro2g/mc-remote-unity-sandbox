using System;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace Code2Create.UnitySandbox.Server.Lan
{
    public enum LauncherSignalKind
    {
        None = 0,
        Rebind = 1,
        Shutdown = 2
    }

    public readonly record struct LauncherControlSignal(LauncherSignalKind Kind, bool TargetLanOpen);

    public sealed class LanLauncherController
    {
        private readonly object gate = new object();
        private TaskCompletionSource<LauncherControlSignal> signalSource = CreateTcs();

        public bool LanOpen { get; private set; }
        public string BindHost => LanOpen ? "0.0.0.0" : "127.0.0.1";
        public int HttpPort { get; private set; }
        public int TcpPort { get; private set; }
        public int MaxSetBlocksVolume { get; private set; }
        public int BuildRange { get; private set; }
        public string? SettingsFilePath { get; }
        public string? LastError { get; private set; }
        public bool ShutdownRequested { get; private set; }

        public LanLauncherController(
            bool initialLanOpen = false,
            int httpPort = LanSettingsStore.DefaultHttpPort,
            int tcpPort = World.WorldConstants.DefaultTcpPort,
            string? settingsFilePath = null,
            int maxSetBlocksVolume = World.WorldConstants.DefaultMaxSetBlocksVolume,
            int buildRange = World.WorldConstants.DefaultBuildRange)
        {
            LanOpen = initialLanOpen;
            HttpPort = httpPort;
            TcpPort = tcpPort;
            SettingsFilePath = settingsFilePath;
            MaxSetBlocksVolume = maxSetBlocksVolume > 0 ? maxSetBlocksVolume : World.WorldConstants.DefaultMaxSetBlocksVolume;
            BuildRange = buildRange >= 0 ? buildRange : World.WorldConstants.DefaultBuildRange;
        }

        public void UpdateRuntimeState(bool lanOpen, int httpPort, int tcpPort, string? lastError = null)
        {
            lock (gate)
            {
                LanOpen = lanOpen;
                HttpPort = httpPort;
                TcpPort = tcpPort;
                LastError = lastError;
            }
        }

        public void UpdateLimits(int maxSetBlocksVolume, int buildRange)
        {
            lock (gate)
            {
                MaxSetBlocksVolume = maxSetBlocksVolume > 0 ? maxSetBlocksVolume : World.WorldConstants.DefaultMaxSetBlocksVolume;
                BuildRange = buildRange >= 0 ? buildRange : World.WorldConstants.DefaultBuildRange;
                SaveSettingsLocked(LanOpen);
            }
        }

        public void ClearLastError()
        {
            lock (gate)
            {
                LastError = null;
            }
        }

        public bool RequestLanMode(bool nextLanOpen)
        {
            lock (gate)
            {
                LastError = null;
                if (nextLanOpen == LanOpen)
                {
                    SaveSettingsLocked(nextLanOpen);
                    return false;
                }

                SaveSettingsLocked(nextLanOpen);
                signalSource.TrySetResult(new LauncherControlSignal(LauncherSignalKind.Rebind, nextLanOpen));
                return true;
            }
        }

        public void RequestShutdown()
        {
            lock (gate)
            {
                ShutdownRequested = true;
                signalSource.TrySetResult(new LauncherControlSignal(LauncherSignalKind.Shutdown, LanOpen));
            }
        }

        public Task<LauncherControlSignal> WaitForSignalAsync(CancellationToken cancellationToken)
        {
            Task<LauncherControlSignal> task;
            lock (gate)
            {
                task = signalSource.Task;
            }
            return task.WaitAsync(cancellationToken);
        }

        public void ResetSignalForNextLoop()
        {
            lock (gate)
            {
                if (signalSource.Task.IsCompleted)
                {
                    signalSource = CreateTcs();
                }
            }
        }

        public static bool IsLoopbackAddress(IPAddress? remote)
        {
            if (remote == null) return false;
            if (IPAddress.IsLoopback(remote)) return true;
            if (remote.IsIPv4MappedToIPv6)
            {
                return IPAddress.IsLoopback(remote.MapToIPv4());
            }
            return false;
        }

        private void SaveSettingsLocked(bool lanOpen)
        {
            if (string.IsNullOrWhiteSpace(SettingsFilePath)) return;
            LanSettingsStore.Save(SettingsFilePath, new LanSettings
            {
                LanOpen = lanOpen,
                HttpPort = HttpPort,
                TcpPort = TcpPort,
                MaxSetBlocksVolume = MaxSetBlocksVolume,
                BuildRange = BuildRange
            });
        }

        private static TaskCompletionSource<LauncherControlSignal> CreateTcs() =>
            new TaskCompletionSource<LauncherControlSignal>(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
