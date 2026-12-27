using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Code2Create.UnitySandbox.World
{
    /// <summary>
    /// Thread-safe, UnityEngine-independent world model for the 800x800x384 Unity Sandbox.
    /// Stores only sparse 16x16x16 chunks that differ from InitialTerrain and coalesces snapshot regions into boxes.
    /// </summary>
    public sealed class SandboxWorld
    {
        private const int ChunkSize = 16;
        private const int ChunkCellCount = ChunkSize * ChunkSize * ChunkSize;

        private readonly object gate = new object();
        private readonly Dictionary<ChunkKey, BlockValue?[]> modifiedChunks = new Dictionary<ChunkKey, BlockValue?[]>();
        private volatile int maxSetBlocksVolume;
        private volatile int buildRange;

        public SandboxBlockRegistry Registry { get; }
        public InitialTerrain Terrain { get; private set; }
        public int MaxSetBlocksVolume => maxSetBlocksVolume;
        public int BuildRange => buildRange;

        public long WorldEpoch { get; private set; } = 1;
        public long Seq { get; private set; }

        public event Action<WorldBlockDeltaEvent>? BlockDeltaEmitted;
        public event Action<WorldChatEvent>? ChatEmitted;
        public event Action<WorldResetEvent>? WorldReset;

        public SandboxWorld(
            SandboxBlockRegistry? registry = null,
            EasterEggMode easterEggMode = EasterEggMode.PlotOriginColumnsAtTens,
            int maxSetBlocksVolume = WorldConstants.DefaultMaxSetBlocksVolume,
            int buildRange = WorldConstants.DefaultBuildRange)
        {
            Registry = registry ?? SandboxBlockRegistry.CreateBasic();
            Terrain = new InitialTerrain(Registry, easterEggMode);
            this.maxSetBlocksVolume = maxSetBlocksVolume > 0 ? maxSetBlocksVolume : throw new ArgumentOutOfRangeException(nameof(maxSetBlocksVolume));
            this.buildRange = buildRange >= 0 ? buildRange : throw new ArgumentOutOfRangeException(nameof(buildRange));
        }

        public void SetMaxSetBlocksVolume(int value)
        {
            if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
            maxSetBlocksVolume = value;
        }

        public void SetBuildRange(int value)
        {
            if (value < 0) throw new ArgumentOutOfRangeException(nameof(value));
            buildRange = value;
        }

        public int ModifiedCellCount
        {
            get
            {
                lock (gate)
                {
                    int count = 0;
                    foreach (var cells in modifiedChunks.Values)
                    {
                        for (int i = 0; i < cells.Length; i++)
                        {
                            if (cells[i] != null) count++;
                        }
                    }
                    return count;
                }
            }
        }

        public int ModifiedChunkCount
        {
            get
            {
                lock (gate)
                {
                    return modifiedChunks.Count;
                }
            }
        }

        public void SetBlock(StreamBuildContext context, int relX, int relY, int relZ, JToken blockSpecToken)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            var abs = context.Origin + new Int3(relX, relY, relZ);
            ValidateCoordinateBounds(abs);
            ValidateBuildRange(context.Origin, abs);
            var resolved = Registry.ResolveAndValidate(blockSpecToken, "params[3]");

            WorldBlockDeltaEvent? emitted;
            lock (gate)
            {
                SetCellInternal(abs.X, abs.Y, abs.Z, resolved);
                Seq++;
                emitted = new WorldBlockDeltaEvent(WorldEpoch, Seq, context.StreamId, WorldBox.SingleCell(abs), resolved);
            }

            BlockDeltaEmitted?.Invoke(emitted);
        }

        public BlockValue GetBlock(StreamBuildContext context, int relX, int relY, int relZ)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            var abs = context.Origin + new Int3(relX, relY, relZ);
            ValidateCoordinateBounds(abs);
            ValidateBuildRange(context.Origin, abs);

            lock (gate)
            {
                return GetCellInternal(abs.X, abs.Y, abs.Z);
            }
        }

        public void SetBlocks(StreamBuildContext context, int relX1, int relY1, int relZ1, int relX2, int relY2, int relZ2, JToken blockSpecToken)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            var abs1 = context.Origin + new Int3(relX1, relY1, relZ1);
            var abs2 = context.Origin + new Int3(relX2, relY2, relZ2);

            ValidateCoordinateBounds(abs1);
            ValidateCoordinateBounds(abs2);
            ValidateBuildRange(context.Origin, abs1);
            ValidateBuildRange(context.Origin, abs2);

            var box = WorldBox.FromEndpoints(abs1, abs2);
            int currentMaxSetBlocksVolume = maxSetBlocksVolume;
            if (box.Volume > currentMaxSetBlocksVolume)
            {
                throw new SandboxOperationException(SandboxProtocolError.BlockCountLimitExceeded(box.Volume, currentMaxSetBlocksVolume));
            }

            var resolved = Registry.ResolveAndValidate(blockSpecToken, "params[6]");

            WorldBlockDeltaEvent? emitted;
            lock (gate)
            {
                for (int x = box.Min.X; x <= box.Max.X; x++)
                for (int y = box.Min.Y; y <= box.Max.Y; y++)
                for (int z = box.Min.Z; z <= box.Max.Z; z++)
                {
                    SetCellInternal(x, y, z, resolved);
                }

                Seq++;
                emitted = new WorldBlockDeltaEvent(WorldEpoch, Seq, context.StreamId, box, resolved);
            }

            BlockDeltaEmitted?.Invoke(emitted);
        }

        public IReadOnlyList<BlockValue> GetBlocks(
            StreamBuildContext context,
            int relX1,
            int relY1,
            int relZ1,
            int relX2,
            int relY2,
            int relZ2)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            const int MaxAxisLength = 10;
            const int MaxBlocks = 1000;

            int minX = Math.Min(relX1, relX2);
            int maxX = Math.Max(relX1, relX2);
            int minY = Math.Min(relY1, relY2);
            int maxY = Math.Max(relY1, relY2);
            int minZ = Math.Min(relZ1, relZ2);
            int maxZ = Math.Max(relZ1, relZ2);

            long lenX = (long)maxX - minX + 1L;
            long lenY = (long)maxY - minY + 1L;
            long lenZ = (long)maxZ - minZ + 1L;
            if (lenX > MaxAxisLength || lenY > MaxAxisLength || lenZ > MaxAxisLength || lenX * lenY * lenZ > MaxBlocks)
            {
                throw new SandboxOperationException(SandboxProtocolError.WorkLimitExceeded());
            }

            Int3 absMin;
            Int3 absMax;
            try
            {
                checked
                {
                    absMin = new Int3(context.Origin.X + minX, context.Origin.Y + minY, context.Origin.Z + minZ);
                    absMax = new Int3(context.Origin.X + maxX, context.Origin.Y + maxY, context.Origin.Z + maxZ);
                }
            }
            catch (OverflowException)
            {
                throw new SandboxOperationException(SandboxProtocolError.InvalidParams("params"));
            }

            ValidateCoordinateBounds(absMin);
            ValidateCoordinateBounds(absMax);
            ValidateBuildRange(context.Origin, new Int3(absMin.X, context.Origin.Y, absMin.Z));
            ValidateBuildRange(context.Origin, new Int3(absMax.X, context.Origin.Y, absMax.Z));

            var result = new List<BlockValue>((int)(lenX * lenY * lenZ));
            lock (gate)
            {
                for (int x = absMin.X; x <= absMax.X; x++)
                for (int y = absMin.Y; y <= absMax.Y; y++)
                for (int z = absMin.Z; z <= absMax.Z; z++)
                {
                    result.Add(GetCellInternal(x, y, z));
                }
            }
            return result;
        }

        public int GetHeight(StreamBuildContext context, int relX, int relZ, int? relMaxY = null)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            int absX;
            int absZ;
            try
            {
                checked
                {
                    absX = context.Origin.X + relX;
                    absZ = context.Origin.Z + relZ;
                }
            }
            catch (OverflowException)
            {
                throw new SandboxOperationException(SandboxProtocolError.InvalidParams("params"));
            }

            if (!WorldConstants.IsInHorizontalBounds(absX, absZ))
            {
                throw new SandboxOperationException(
                    SandboxProtocolError.OutOfBounds(new Int3(absX, context.Origin.Y, absZ)));
            }
            ValidateBuildRange(context.Origin, new Int3(absX, context.Origin.Y, absZ));

            int startY = WorldConstants.YMax;
            if (relMaxY.HasValue)
            {
                long requested = (long)context.Origin.Y + relMaxY.Value;
                startY = requested > WorldConstants.YMax
                    ? WorldConstants.YMax
                    : requested < int.MinValue ? int.MinValue : (int)requested;
            }

            if (startY < WorldConstants.YMin)
            {
                throw new SandboxOperationException(SandboxProtocolError.HeightNotFound());
            }

            lock (gate)
            {
                bool aboveIsPassable = startY == WorldConstants.YMax || IsPassableInternal(absX, startY + 1, absZ);
                for (int y = startY; y >= WorldConstants.YMin; y--)
                {
                    bool currentIsPassable = IsPassableInternal(absX, y, absZ);
                    if (!currentIsPassable && aboveIsPassable)
                    {
                        return y - context.Origin.Y;
                    }
                    aboveIsPassable = currentIsPassable;
                }
            }

            throw new SandboxOperationException(SandboxProtocolError.HeightNotFound());
        }

        public void PostChat(StreamBuildContext context, string message)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (message == null)
            {
                throw new SandboxOperationException(SandboxProtocolError.InvalidParams("params[0]"));
            }

            WorldChatEvent emitted;
            lock (gate)
            {
                Seq++;
                emitted = new WorldChatEvent(WorldEpoch, Seq, context.StreamId, message);
            }

            ChatEmitted?.Invoke(emitted);
        }

        public WorldSnapshot Reset()
        {
            WorldResetEvent resetEvent;
            WorldSnapshot snapshot;
            lock (gate)
            {
                modifiedChunks.Clear();
                WorldEpoch++;
                Seq = 0;
                resetEvent = new WorldResetEvent(WorldEpoch, Seq);
                snapshot = new WorldSnapshot(WorldEpoch, Seq, Array.Empty<WorldBoxChange>());
            }

            WorldReset?.Invoke(resetEvent);
            return snapshot;
        }

        public WorldSnapshot LoadState(
            long worldEpoch,
            long seq,
            EasterEggMode easterEggMode,
            IReadOnlyList<WorldBoxChange> regions,
            bool emitReset = false)
        {
            if (worldEpoch < 1) throw new ArgumentOutOfRangeException(nameof(worldEpoch), "worldEpoch must be >= 1.");
            if (seq < 0) throw new ArgumentOutOfRangeException(nameof(seq), "seq must be >= 0.");
            if (!Enum.IsDefined(typeof(EasterEggMode), easterEggMode))
            {
                throw new ArgumentOutOfRangeException(nameof(easterEggMode), $"Unknown EasterEggMode: '{easterEggMode}'.");
            }
            if (regions == null) throw new ArgumentNullException(nameof(regions));

            for (int i = 0; i < regions.Count; i++)
            {
                var change = regions[i];
                if (change == null) throw new ArgumentException($"regions[{i}] must not be null.", nameof(regions));
                if (change.Block == null) throw new ArgumentException($"regions[{i}].Block must not be null.", nameof(regions));
                if (!WorldConstants.IsInBounds(change.Bounds.Min) || !WorldConstants.IsInBounds(change.Bounds.Max))
                {
                    throw new ArgumentOutOfRangeException(nameof(regions), $"regions[{i}] bounds are outside world limits.");
                }
            }

            WorldResetEvent? resetEvent = null;
            WorldSnapshot snapshot;
            lock (gate)
            {
                if (Terrain.EasterEggMode != easterEggMode)
                {
                    Terrain = new InitialTerrain(Registry, easterEggMode);
                }

                modifiedChunks.Clear();
                for (int i = 0; i < regions.Count; i++)
                {
                    var change = regions[i];
                    var box = change.Bounds;
                    var block = change.Block;
                    for (int x = box.Min.X; x <= box.Max.X; x++)
                    for (int y = box.Min.Y; y <= box.Max.Y; y++)
                    for (int z = box.Min.Z; z <= box.Max.Z; z++)
                    {
                        SetCellInternal(x, y, z, block);
                    }
                }

                WorldEpoch = worldEpoch;
                Seq = seq;
                if (emitReset)
                {
                    resetEvent = new WorldResetEvent(WorldEpoch, Seq);
                }
                snapshot = BuildSnapshotLocked();
            }

            if (resetEvent != null)
            {
                WorldReset?.Invoke(resetEvent);
            }
            return snapshot;
        }

        public WorldSnapshot GetSnapshot()
        {
            lock (gate)
            {
                return BuildSnapshotLocked();
            }
        }

        private WorldSnapshot BuildSnapshotLocked()
        {
            var keys = new List<ChunkKey>(modifiedChunks.Keys);
            keys.Sort(ChunkKeyComparer);
            var regions = new List<WorldBoxChange>();
            for (int i = 0; i < keys.Count; i++)
            {
                var key = keys[i];
                CoalesceChunkRegions(key, modifiedChunks[key], regions);
            }
            return new WorldSnapshot(WorldEpoch, Seq, regions);
        }

        private static readonly Comparer<ChunkKey> ChunkKeyComparer = Comparer<ChunkKey>.Create((a, b) =>
        {
            int cmp = a.Cx.CompareTo(b.Cx);
            if (cmp != 0) return cmp;
            cmp = a.Cy.CompareTo(b.Cy);
            if (cmp != 0) return cmp;
            return a.Cz.CompareTo(b.Cz);
        });

        private static void ValidateCoordinateBounds(Int3 abs)
        {
            if (!WorldConstants.IsInBounds(abs))
            {
                throw new SandboxOperationException(SandboxProtocolError.OutOfBounds(abs));
            }
        }

        private void ValidateBuildRange(Int3 origin, Int3 abs)
        {
            int range = buildRange;
            if (Math.Abs((long)abs.X - origin.X) > range || Math.Abs((long)abs.Z - origin.Z) > range)
            {
                throw new SandboxOperationException(SandboxProtocolError.BuildRangeExceeded(origin, range, abs));
            }
        }

        private bool IsPassableInternal(int absX, int absY, int absZ) =>
            Registry.IsPassable(GetCellInternal(absX, absY, absZ).BlockId);

        private BlockValue GetCellInternal(int absX, int absY, int absZ)
        {
            var (chunkKey, localIndex) = SplitCoordinates(absX, absY, absZ);
            if (modifiedChunks.TryGetValue(chunkKey, out var cells))
            {
                var overridden = cells[localIndex];
                if (overridden != null) return overridden;
            }
            return Terrain.GetBlock(absX, absY, absZ);
        }

        private void SetCellInternal(int absX, int absY, int absZ, BlockValue value)
        {
            var (chunkKey, localIndex) = SplitCoordinates(absX, absY, absZ);
            var baseline = Terrain.GetBlock(absX, absY, absZ);
            bool matchesBaseline = value.Equals(baseline);

            if (!modifiedChunks.TryGetValue(chunkKey, out var cells))
            {
                if (matchesBaseline) return;
                cells = new BlockValue?[ChunkCellCount];
                cells[localIndex] = value;
                modifiedChunks[chunkKey] = cells;
                return;
            }

            cells[localIndex] = matchesBaseline ? null : value;
            if (matchesBaseline)
            {
                bool anyRemaining = false;
                for (int i = 0; i < cells.Length; i++)
                {
                    if (cells[i] != null)
                    {
                        anyRemaining = true;
                        break;
                    }
                }
                if (!anyRemaining)
                {
                    modifiedChunks.Remove(chunkKey);
                }
            }
        }

        private static (ChunkKey key, int index) SplitCoordinates(int absX, int absY, int absZ)
        {
            int cx = FloorDiv(absX, ChunkSize);
            int cy = FloorDiv(absY, ChunkSize);
            int cz = FloorDiv(absZ, ChunkSize);
            int lx = absX - cx * ChunkSize;
            int ly = absY - cy * ChunkSize;
            int lz = absZ - cz * ChunkSize;
            return (new ChunkKey(cx, cy, cz), LocalIndex(lx, ly, lz));
        }

        private static int LocalIndex(int lx, int ly, int lz) => (lx * ChunkSize + ly) * ChunkSize + lz;

        private static int FloorDiv(int a, int b)
        {
            int q = a / b;
            int r = a % b;
            if (r != 0 && ((a ^ b) < 0)) q--;
            return q;
        }

        private static void CoalesceChunkRegions(ChunkKey key, BlockValue?[] cells, List<WorldBoxChange> output)
        {
            var visited = new bool[ChunkCellCount];
            int baseX = key.Cx * ChunkSize;
            int baseY = key.Cy * ChunkSize;
            int baseZ = key.Cz * ChunkSize;

            for (int x = 0; x < ChunkSize; x++)
            for (int y = 0; y < ChunkSize; y++)
            for (int z = 0; z < ChunkSize; z++)
            {
                int startIdx = LocalIndex(x, y, z);
                if (visited[startIdx]) continue;
                var block = cells[startIdx];
                if (block == null) continue;

                int maxZ = z;
                while (maxZ + 1 < ChunkSize)
                {
                    int idx = LocalIndex(x, y, maxZ + 1);
                    if (visited[idx] || !block.Equals(cells[idx])) break;
                    maxZ++;
                }

                int maxY = y;
                while (maxY + 1 < ChunkSize)
                {
                    bool rowMatches = true;
                    for (int iz = z; iz <= maxZ; iz++)
                    {
                        int idx = LocalIndex(x, maxY + 1, iz);
                        if (visited[idx] || !block.Equals(cells[idx]))
                        {
                            rowMatches = false;
                            break;
                        }
                    }
                    if (!rowMatches) break;
                    maxY++;
                }

                int maxX = x;
                while (maxX + 1 < ChunkSize)
                {
                    bool planeMatches = true;
                    for (int iy = y; iy <= maxY && planeMatches; iy++)
                    for (int iz = z; iz <= maxZ; iz++)
                    {
                        int idx = LocalIndex(maxX + 1, iy, iz);
                        if (visited[idx] || !block.Equals(cells[idx]))
                        {
                            planeMatches = false;
                            break;
                        }
                    }
                    if (!planeMatches) break;
                    maxX++;
                }

                for (int ix = x; ix <= maxX; ix++)
                for (int iy = y; iy <= maxY; iy++)
                for (int iz = z; iz <= maxZ; iz++)
                {
                    visited[LocalIndex(ix, iy, iz)] = true;
                }

                var min = new Int3(baseX + x, baseY + y, baseZ + z);
                var max = new Int3(baseX + maxX, baseY + maxY, baseZ + maxZ);
                output.Add(new WorldBoxChange(new WorldBox(min, max), block));
            }
        }

        private readonly struct ChunkKey : IEquatable<ChunkKey>
        {
            public int Cx { get; }
            public int Cy { get; }
            public int Cz { get; }

            public ChunkKey(int cx, int cy, int cz)
            {
                Cx = cx;
                Cy = cy;
                Cz = cz;
            }

            public bool Equals(ChunkKey other) => Cx == other.Cx && Cy == other.Cy && Cz == other.Cz;
            public override bool Equals(object? obj) => obj is ChunkKey other && Equals(other);
            public override int GetHashCode() => HashCode.Combine(Cx, Cy, Cz);
        }
    }
}
