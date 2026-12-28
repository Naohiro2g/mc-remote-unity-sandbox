using System;
using System.Collections.Generic;
using UnityEngine;

namespace Code2Create.UnitySandbox.LocalDemo
{
    internal sealed class DemoBlocks
    {
        private const int ChunkSize = 16;
        private const int ChunkCellCount = ChunkSize * ChunkSize * ChunkSize;

        private readonly Transform parent;
        private readonly DemoPalette palette;
        private readonly List<BoxEntry> terrainBoxes = new List<BoxEntry>();
        private readonly Dictionary<Vector3Int, CellEntry[]> nonTerrainChunks = new Dictionary<Vector3Int, CellEntry[]>();
        private readonly Dictionary<Vector3Int, List<BoxEntry>> chunkVisuals = new Dictionary<Vector3Int, List<BoxEntry>>();
        private readonly HashSet<Vector3Int> dirtyChunks = new HashSet<Vector3Int>();
        private readonly bool[] coalesceVisited = new bool[ChunkCellCount];
        private readonly HashSet<Vector3Int> revealedEggCenters = new HashSet<Vector3Int>();
        private readonly List<(float distSq, Vector3 unityPos)> luminousCandidates = new List<(float distSq, Vector3 unityPos)>();

        private const float HighlightDurationSeconds = 0.5f;

        private GameObject highlightCube;
        private float highlightRemaining;
        private bool highlightEnabled = true;

        internal int Count { get; private set; }
        internal Vector3Int? LastPlacedCell { get; private set; }
        internal bool IsHighlightActive => highlightCube != null && highlightCube.activeSelf;
        internal int NonTerrainBoxCount
        {
            get
            {
                int total = 0;
                foreach (var list in chunkVisuals.Values)
                {
                    total += list.Count;
                }
                return total;
            }
        }
        internal bool HighlightEnabled
        {
            get => highlightEnabled;
            set
            {
                highlightEnabled = value;
                if (!highlightEnabled)
                {
                    highlightRemaining = 0f;
                    if (highlightCube != null) highlightCube.SetActive(false);
                }
            }
        }

        internal DemoBlocks(Transform parent, DemoPalette palette)
        {
            this.parent = parent;
            this.palette = palette;
            RebuildInitialTerrain();
        }

        internal void RebuildInitialTerrain()
        {
            ClearAllBoxes();
            Count = 0;
            LastPlacedCell = null;
            revealedEggCenters.Clear();

            // 1.21.11準拠の初期地形: y=59..-64 石、y=61..60 土、各区画[-48..48]のy=62は草（区画間と外周はy=61の土を露出）
            terrainBoxes.Add(CreateBoxEntry(
                new Vector3Int(DemoCoordinates.WorldMinX, -64, DemoCoordinates.WorldMinZ),
                new Vector3Int(DemoCoordinates.WorldMaxX, 59, DemoCoordinates.WorldMaxZ),
                "minecraft:stone", false, false, true));
            terrainBoxes.Add(CreateBoxEntry(
                new Vector3Int(DemoCoordinates.WorldMinX, 60, DemoCoordinates.WorldMinZ),
                new Vector3Int(DemoCoordinates.WorldMaxX, 61, DemoCoordinates.WorldMaxZ),
                "minecraft:dirt", false, false, true));

            for (int plotIndex = 0; plotIndex < DemoCoordinates.PlotCount; plotIndex++)
            {
                var origin = DemoCoordinates.PlotOrigin(plotIndex);
                var plotMin = new Vector3Int(origin.x - 48, 62, origin.z - 48);
                var plotMax = new Vector3Int(origin.x + 48, 62, origin.z + 48);
                terrainBoxes.Add(CreateBoxEntry(plotMin, plotMax, "minecraft:grass_block", false, false, true));
            }
        }

        internal GameObject Put(Vector3Int cell, DemoMaterial kind)
        {
            string blockId = DemoPalette.BlockIdOf(kind);
            return ApplyBox(cell, cell, blockId, snowy: false, unstable: false, trackPlacement: false, countAsModified: true);
        }

        internal GameObject ApplyBox(
            Vector3Int min,
            Vector3Int max,
            string blockId,
            bool snowy = false,
            bool unstable = false,
            bool trackPlacement = true,
            bool countAsModified = true,
            bool deferFlush = false)
        {
            NormalizeBounds(ref min, ref max);
            bool isAir = string.Equals(blockId, "minecraft:air", StringComparison.Ordinal);

            if (isAir && min.y <= 59)
            {
                RevealNearbyEasterEggs(min, max);
            }

            if (min.y <= 62)
            {
                var terrainMax = new Vector3Int(max.x, Mathf.Min(max.y, 62), max.z);
                CarveTerrainBox(min, terrainMax);
            }

            int minCx = FloorDiv(min.x, ChunkSize);
            int maxCx = FloorDiv(max.x, ChunkSize);
            int minCy = FloorDiv(min.y, ChunkSize);
            int maxCy = FloorDiv(max.y, ChunkSize);
            int minCz = FloorDiv(min.z, ChunkSize);
            int maxCz = FloorDiv(max.z, ChunkSize);

            for (int cx = minCx; cx <= maxCx; cx++)
            for (int cy = minCy; cy <= maxCy; cy++)
            for (int cz = minCz; cz <= maxCz; cz++)
            {
                var chunkKey = new Vector3Int(cx, cy, cz);
                int baseX = cx * ChunkSize;
                int baseY = cy * ChunkSize;
                int baseZ = cz * ChunkSize;

                int lx0 = Mathf.Max(0, min.x - baseX);
                int lx1 = Mathf.Min(ChunkSize - 1, max.x - baseX);
                int ly0 = Mathf.Max(0, min.y - baseY);
                int ly1 = Mathf.Min(ChunkSize - 1, max.y - baseY);
                int lz0 = Mathf.Max(0, min.z - baseZ);
                int lz1 = Mathf.Min(ChunkSize - 1, max.z - baseZ);

                if (isAir)
                {
                    if (!nonTerrainChunks.TryGetValue(chunkKey, out var cells))
                    {
                        continue;
                    }

                    bool changed = false;
                    for (int lx = lx0; lx <= lx1; lx++)
                    for (int ly = ly0; ly <= ly1; ly++)
                    for (int lz = lz0; lz <= lz1; lz++)
                    {
                        int idx = LocalIndex(lx, ly, lz);
                        if (!cells[idx].IsOccupied) continue;
                        if (cells[idx].Counted)
                        {
                            Count = Math.Max(0, Count - 1);
                        }
                        cells[idx] = default;
                        changed = true;
                    }

                    if (changed)
                    {
                        dirtyChunks.Add(chunkKey);
                        if (!HasAnyOccupiedCell(cells))
                        {
                            nonTerrainChunks.Remove(chunkKey);
                        }
                    }
                }
                else
                {
                    if (!nonTerrainChunks.TryGetValue(chunkKey, out var cells))
                    {
                        cells = new CellEntry[ChunkCellCount];
                        nonTerrainChunks[chunkKey] = cells;
                    }

                    bool changed = false;
                    for (int lx = lx0; lx <= lx1; lx++)
                    for (int ly = ly0; ly <= ly1; ly++)
                    for (int lz = lz0; lz <= lz1; lz++)
                    {
                        int idx = LocalIndex(lx, ly, lz);
                        var prev = cells[idx];
                        if (prev.IsOccupied && prev.Counted)
                        {
                            Count = Math.Max(0, Count - 1);
                        }
                        if (countAsModified)
                        {
                            Count++;
                        }

                        if (!prev.IsOccupied ||
                            !string.Equals(prev.BlockId, blockId, StringComparison.Ordinal) ||
                            prev.Snowy != snowy ||
                            prev.Unstable != unstable)
                        {
                            changed = true;
                        }

                        cells[idx] = new CellEntry(blockId, snowy, unstable, countAsModified);
                    }

                    if (changed)
                    {
                        dirtyChunks.Add(chunkKey);
                    }
                }
            }

            if (trackPlacement)
            {
                if (!isAir)
                {
                    LastPlacedCell = new Vector3Int(
                        (min.x + max.x) / 2,
                        max.y,
                        (min.z + max.z) / 2);
                    if (highlightEnabled)
                    {
                        ShowHighlight(min, max);
                    }
                }
                else
                {
                    LastPlacedCell = new Vector3Int(
                        (min.x + max.x) / 2,
                        min.y,
                        (min.z + max.z) / 2);
                }
            }

            if (deferFlush)
            {
                return null;
            }

            FlushDirtyChunks();
            return isAir ? null : FindChunkVisualContaining(min);
        }

        internal bool FlushDirtyChunks()
        {
            if (dirtyChunks.Count == 0)
            {
                return false;
            }

            foreach (var chunkKey in dirtyChunks)
            {
                if (chunkVisuals.TryGetValue(chunkKey, out var existingList))
                {
                    ReleaseBoxList(existingList);
                    chunkVisuals.Remove(chunkKey);
                }

                if (!nonTerrainChunks.TryGetValue(chunkKey, out var cells))
                {
                    continue;
                }

                var rebuilt = CoalesceChunkBoxes(chunkKey, cells);
                if (rebuilt.Count > 0)
                {
                    chunkVisuals[chunkKey] = rebuilt;
                }
            }

            dirtyChunks.Clear();
            return true;
        }

        internal bool Remove(Vector3Int cell)
        {
            var chunkKey = new Vector3Int(
                FloorDiv(cell.x, ChunkSize),
                FloorDiv(cell.y, ChunkSize),
                FloorDiv(cell.z, ChunkSize));
            int lx = cell.x - chunkKey.x * ChunkSize;
            int ly = cell.y - chunkKey.y * ChunkSize;
            int lz = cell.z - chunkKey.z * ChunkSize;
            int idx = LocalIndex(lx, ly, lz);

            bool removedNonTerrain = nonTerrainChunks.TryGetValue(chunkKey, out var cells) && cells[idx].IsOccupied;
            bool removedTerrain = false;

            if (removedNonTerrain)
            {
                ApplyBox(cell, cell, "minecraft:air", trackPlacement: false, countAsModified: true, deferFlush: false);
            }
            else if (cell.y <= 62)
            {
                removedTerrain = CarveTerrainBox(cell, cell) > 0;
            }

            return removedNonTerrain || removedTerrain;
        }

        internal void Clear()
        {
            // 非地形ブロックだけを消去し、地形の穴は初期状態へ戻す。
            RebuildInitialTerrain();
        }

        internal void Dispose()
        {
            ClearAllBoxes();
            if (highlightCube != null)
            {
                DemoPalette.Release(highlightCube);
                highlightCube = null;
            }
        }

        internal void UpdateHighlight(float deltaTime)
        {
            if (highlightCube == null || highlightRemaining <= 0f) return;
            highlightRemaining -= deltaTime;
            if (highlightRemaining <= 0f)
            {
                highlightCube.SetActive(false);
            }
        }

        internal void CollectNearbySeaLanternAnchors(
            Vector3 unityEyePos,
            float radius,
            List<Vector3> outUnityPositions,
            int maxCount)
        {
            outUnityPositions.Clear();
            if (maxCount <= 0 || radius <= 0f) return;

            Vector3 mcEye = DemoCoordinates.UnityToMcPos(unityEyePos);
            float radiusSq = radius * radius;
            luminousCandidates.Clear();

            for (int i = 0; i < terrainBoxes.Count; i++)
            {
                ConsiderSeaLanternBox(terrainBoxes[i], mcEye, radiusSq);
            }

            int rCeil = Mathf.CeilToInt(radius);
            int minCx = FloorDiv(Mathf.FloorToInt(mcEye.x) - rCeil, ChunkSize);
            int maxCx = FloorDiv(Mathf.FloorToInt(mcEye.x) + rCeil, ChunkSize);
            int minCy = FloorDiv(Mathf.FloorToInt(mcEye.y) - rCeil, ChunkSize);
            int maxCy = FloorDiv(Mathf.FloorToInt(mcEye.y) + rCeil, ChunkSize);
            int minCz = FloorDiv(Mathf.FloorToInt(mcEye.z) - rCeil, ChunkSize);
            int maxCz = FloorDiv(Mathf.FloorToInt(mcEye.z) + rCeil, ChunkSize);

            for (int cx = minCx; cx <= maxCx; cx++)
            for (int cy = minCy; cy <= maxCy; cy++)
            for (int cz = minCz; cz <= maxCz; cz++)
            {
                var key = new Vector3Int(cx, cy, cz);
                if (!chunkVisuals.TryGetValue(key, out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    ConsiderSeaLanternBox(list[i], mcEye, radiusSq);
                }
            }

            if (luminousCandidates.Count == 0) return;
            luminousCandidates.Sort((a, b) => a.distSq.CompareTo(b.distSq));
            int count = Mathf.Min(maxCount, luminousCandidates.Count);
            for (int i = 0; i < count; i++)
            {
                outUnityPositions.Add(luminousCandidates[i].unityPos);
            }
        }

        private void ConsiderSeaLanternBox(BoxEntry box, Vector3 mcEye, float radiusSq)
        {
            if (!string.Equals(box.BlockId, "minecraft:sea_lantern", StringComparison.Ordinal)) return;
            Vector3 nearestMc = new Vector3(
                Mathf.Clamp(mcEye.x, box.Min.x + 0.5f, box.Max.x + 0.5f),
                Mathf.Clamp(mcEye.y, box.Min.y + 0.5f, box.Max.y + 0.5f),
                Mathf.Clamp(mcEye.z, box.Min.z + 0.5f, box.Max.z + 0.5f));
            float distSq = (nearestMc - mcEye).sqrMagnitude;
            if (distSq <= radiusSq)
            {
                luminousCandidates.Add((distSq, DemoCoordinates.McToUnityPos(nearestMc)));
            }
        }

        private void ShowHighlight(Vector3Int min, Vector3Int max)
        {
            if (highlightCube == null)
            {
                highlightCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                highlightCube.name = "Placement highlight";
                highlightCube.transform.SetParent(parent, false);
                var col = highlightCube.GetComponent<Collider>();
                if (col != null) col.enabled = false;
                var r = highlightCube.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = palette.Highlight;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }

            DemoCoordinates.BoxCenterAndSize(min, max, out Vector3 center, out Vector3 rawSize);
            Vector3 size = rawSize + new Vector3(0.06f, 0.06f, 0.06f);

            highlightCube.transform.position = center;
            highlightCube.transform.localScale = size;
            highlightCube.SetActive(true);
            highlightRemaining = HighlightDurationSeconds;
        }

        private void RevealNearbyEasterEggs(Vector3Int cutMin, Vector3Int cutMax)
        {
            for (int plotIndex = 0; plotIndex < DemoCoordinates.PlotCount; plotIndex++)
            {
                var origin = DemoCoordinates.PlotOrigin(plotIndex);
                if (cutMax.x < origin.x - 4 || cutMin.x > origin.x + 4 ||
                    cutMax.z < origin.z - 4 || cutMin.z > origin.z + 4)
                {
                    continue;
                }

                for (int y = -60; y <= 50; y += 10)
                {
                    if (y < cutMin.y - 3 || y > cutMax.y + 3) continue;
                    var key = new Vector3Int(origin.x, y, origin.z);
                    if (!revealedEggCenters.Add(key)) continue;

                    string eggBlock = EasterEggBlockForY(y);
                    var plateMin = new Vector3Int(origin.x - 1, y, origin.z - 1);
                    var plateMax = new Vector3Int(origin.x + 1, y, origin.z + 1);
                    CarveTerrainBox(plateMin, plateMax);
                    terrainBoxes.Add(CreateBoxEntry(plateMin, plateMax, eggBlock, false, false, isTerrain: true));
                }
            }
        }

        private static string EasterEggBlockForY(int y)
        {
            switch (y)
            {
                case 50:
                case -10:
                    return "minecraft:iron_block";
                case 30:
                case -30:
                    return "minecraft:sea_lantern";
                case 20:
                    return "minecraft:glass";
                case 0:
                case -40:
                    return "minecraft:diamond_block";
                case -60:
                    return "minecraft:tnt";
                default:
                    return "minecraft:gold_block";
            }
        }

        private int CarveTerrainBox(Vector3Int cutMin, Vector3Int cutMax)
        {
            int removedCells = 0;
            for (int i = terrainBoxes.Count - 1; i >= 0; i--)
            {
                var existing = terrainBoxes[i];
                if (!Intersects(existing.Min, existing.Max, cutMin, cutMax, out var ixMin, out var ixMax))
                {
                    continue;
                }

                removedCells += BoxVolume(ixMin, ixMax);
                existing.Visual.SetActive(false);
                DemoPalette.Release(existing.Visual);
                terrainBoxes.RemoveAt(i);

                AddSplitTerrainRemains(existing, ixMin, ixMax);
            }
            return removedCells;
        }

        private void AddSplitTerrainRemains(BoxEntry orig, Vector3Int ixMin, Vector3Int ixMax)
        {
            Vector3Int min = orig.Min;
            Vector3Int max = orig.Max;

            if (min.x < ixMin.x)
                terrainBoxes.Add(CreateBoxEntry(new Vector3Int(min.x, min.y, min.z), new Vector3Int(ixMin.x - 1, max.y, max.z), orig.BlockId, orig.Snowy, orig.Unstable, orig.IsTerrain));
            if (ixMax.x < max.x)
                terrainBoxes.Add(CreateBoxEntry(new Vector3Int(ixMax.x + 1, min.y, min.z), new Vector3Int(max.x, max.y, max.z), orig.BlockId, orig.Snowy, orig.Unstable, orig.IsTerrain));
            if (min.y < ixMin.y)
                terrainBoxes.Add(CreateBoxEntry(new Vector3Int(ixMin.x, min.y, min.z), new Vector3Int(ixMax.x, ixMin.y - 1, max.z), orig.BlockId, orig.Snowy, orig.Unstable, orig.IsTerrain));
            if (ixMax.y < max.y)
                terrainBoxes.Add(CreateBoxEntry(new Vector3Int(ixMin.x, ixMax.y + 1, min.z), new Vector3Int(ixMax.x, max.y, max.z), orig.BlockId, orig.Snowy, orig.Unstable, orig.IsTerrain));
            if (min.z < ixMin.z)
                terrainBoxes.Add(CreateBoxEntry(new Vector3Int(ixMin.x, ixMin.y, min.z), new Vector3Int(ixMax.x, ixMax.y, ixMin.z - 1), orig.BlockId, orig.Snowy, orig.Unstable, orig.IsTerrain));
            if (ixMax.z < max.z)
                terrainBoxes.Add(CreateBoxEntry(new Vector3Int(ixMin.x, ixMin.y, ixMax.z + 1), new Vector3Int(ixMax.x, ixMax.y, max.z), orig.BlockId, orig.Snowy, orig.Unstable, orig.IsTerrain));
        }

        private List<BoxEntry> CoalesceChunkBoxes(Vector3Int chunkKey, CellEntry[] cells)
        {
            Array.Clear(coalesceVisited, 0, coalesceVisited.Length);
            var output = new List<BoxEntry>();
            int baseX = chunkKey.x * ChunkSize;
            int baseY = chunkKey.y * ChunkSize;
            int baseZ = chunkKey.z * ChunkSize;

            for (int x = 0; x < ChunkSize; x++)
            for (int y = 0; y < ChunkSize; y++)
            for (int z = 0; z < ChunkSize; z++)
            {
                int startIdx = LocalIndex(x, y, z);
                if (coalesceVisited[startIdx]) continue;
                var seed = cells[startIdx];
                if (!seed.IsOccupied) continue;

                int maxZ = z;
                while (maxZ + 1 < ChunkSize)
                {
                    int idx = LocalIndex(x, y, maxZ + 1);
                    if (coalesceVisited[idx] || !seed.VisualEquals(cells[idx])) break;
                    maxZ++;
                }

                int maxY = y;
                while (maxY + 1 < ChunkSize)
                {
                    bool rowMatches = true;
                    for (int iz = z; iz <= maxZ; iz++)
                    {
                        int idx = LocalIndex(x, maxY + 1, iz);
                        if (coalesceVisited[idx] || !seed.VisualEquals(cells[idx]))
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
                        if (coalesceVisited[idx] || !seed.VisualEquals(cells[idx]))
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
                    coalesceVisited[LocalIndex(ix, iy, iz)] = true;
                }

                var boxMin = new Vector3Int(baseX + x, baseY + y, baseZ + z);
                var boxMax = new Vector3Int(baseX + maxX, baseY + maxY, baseZ + maxZ);
                output.Add(CreateBoxEntry(boxMin, boxMax, seed.BlockId, seed.Snowy, seed.Unstable, isTerrain: false));
            }

            return output;
        }

        private GameObject FindChunkVisualContaining(Vector3Int cell)
        {
            var chunkKey = new Vector3Int(
                FloorDiv(cell.x, ChunkSize),
                FloorDiv(cell.y, ChunkSize),
                FloorDiv(cell.z, ChunkSize));
            if (!chunkVisuals.TryGetValue(chunkKey, out var list)) return null;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (cell.x >= b.Min.x && cell.x <= b.Max.x &&
                    cell.y >= b.Min.y && cell.y <= b.Max.y &&
                    cell.z >= b.Min.z && cell.z <= b.Max.z)
                {
                    return b.Visual;
                }
            }
            return null;
        }

        private static bool HasAnyOccupiedCell(CellEntry[] cells)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i].IsOccupied) return true;
            }
            return false;
        }

        private static int LocalIndex(int lx, int ly, int lz) => (lx * ChunkSize + ly) * ChunkSize + lz;

        private static int FloorDiv(int a, int b)
        {
            int q = a / b;
            int r = a % b;
            if (r != 0 && ((a ^ b) < 0)) q--;
            return q;
        }

        private BoxEntry CreateBoxEntry(Vector3Int min, Vector3Int max, string blockId, bool snowy, bool unstable, bool isTerrain)
        {
            DemoCoordinates.BoxCenterAndSize(min, max, out Vector3 center, out Vector3 size);

            bool isGrass = string.Equals(blockId, "minecraft:grass_block", StringComparison.Ordinal);

            Material mat = palette.MaterialFor(blockId, unstable);
            var go = Cube(blockId, parent, center, size, mat);

            if (!isTerrain && size != Vector3.one && mat.mainTexture != null)
            {
                ApplyRepeatedBlockUvs(go, size);
            }

            if (isGrass)
            {
                var topMat = snowy ? palette.SnowyGrassTop : palette.GrassTop;
                float topW = isTerrain ? size.x : Mathf.Max(0.98f, size.x - 0.02f);
                float topD = isTerrain ? size.z : Mathf.Max(0.98f, size.z - 0.02f);
                var top = Cube(
                    "Grass top",
                    go.transform,
                    new Vector3(center.x, max.y + 1.0f, center.z),
                    new Vector3(topW, 0.02f, topD),
                    topMat);
                // topはvisual専用。WorldScaleに影響されないようワールド座標基準に補正する。
                top.transform.localScale = new Vector3(
                    topW / size.x,
                    0.02f / size.y,
                    topD / size.z);
                top.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                var topRenderer = top.GetComponent<Renderer>();
                if (topRenderer != null)
                {
                    topRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                var col = top.GetComponent<Collider>();
                if (col != null) col.enabled = false;
            }

            return new BoxEntry(min, max, blockId, snowy, unstable, isTerrain, go);
        }

        private void ClearAllBoxes()
        {
            ReleaseBoxList(terrainBoxes);
            terrainBoxes.Clear();
            foreach (var list in chunkVisuals.Values)
            {
                ReleaseBoxList(list);
            }
            chunkVisuals.Clear();
            nonTerrainChunks.Clear();
            dirtyChunks.Clear();
        }

        private static void ReleaseBoxList(List<BoxEntry> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Visual != null)
                {
                    list[i].Visual.SetActive(false);
                    DemoPalette.Release(list[i].Visual);
                }
            }
        }

        private static bool Intersects(
            Vector3Int aMin, Vector3Int aMax,
            Vector3Int bMin, Vector3Int bMax,
            out Vector3Int ixMin, out Vector3Int ixMax)
        {
            ixMin = new Vector3Int(Mathf.Max(aMin.x, bMin.x), Mathf.Max(aMin.y, bMin.y), Mathf.Max(aMin.z, bMin.z));
            ixMax = new Vector3Int(Mathf.Min(aMax.x, bMax.x), Mathf.Min(aMax.y, bMax.y), Mathf.Min(aMax.z, bMax.z));
            return ixMin.x <= ixMax.x && ixMin.y <= ixMax.y && ixMin.z <= ixMax.z;
        }

        private static int BoxVolume(Vector3Int min, Vector3Int max)
        {
            return (max.x - min.x + 1) * (max.y - min.y + 1) * (max.z - min.z + 1);
        }

        private static void NormalizeBounds(ref Vector3Int min, ref Vector3Int max)
        {
            var lo = new Vector3Int(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Min(min.z, max.z));
            var hi = new Vector3Int(Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y), Mathf.Max(min.z, max.z));
            min = lo;
            max = hi;
        }

        internal static GameObject Cube(string name, Transform parent, Vector3 center, Vector3 size, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.position = center;
            cube.transform.localScale = size;
            // Ensure WebGL IL2CPP stripping preserves BoxCollider and Collider.
            var col = cube.GetComponent<BoxCollider>();
            if (col == null) col = cube.AddComponent<BoxCollider>();
            col.enabled = true;
            cube.GetComponent<Renderer>().sharedMaterial = material;
            return cube;
        }

        private static void ApplyRepeatedBlockUvs(GameObject cube, Vector3 size)
        {
            var mf = cube.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            var mesh = UnityEngine.Object.Instantiate(mf.sharedMesh);
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var uvs = new Vector2[vertices.Length];

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i];
                Vector3 n = normals[i];
                float ux = v.x + 0.5f;
                float uy = v.y + 0.5f;
                float uz = v.z + 0.5f;

                if (Mathf.Abs(n.y) > 0.5f)
                {
                    uvs[i] = new Vector2(ux * size.x, uz * size.z);
                }
                else if (Mathf.Abs(n.z) > 0.5f)
                {
                    uvs[i] = new Vector2(ux * size.x, uy * size.y);
                }
                else
                {
                    uvs[i] = new Vector2(uz * size.z, uy * size.y);
                }
            }

            mesh.uv = uvs;
            mf.sharedMesh = mesh;
            cube.AddComponent<DemoOwnedMesh>().Value = mesh;
        }

        private sealed class DemoOwnedMesh : MonoBehaviour
        {
            internal Mesh Value;
            private void OnDestroy() => DemoPalette.Release(Value);
        }

        private struct CellEntry
        {
            public readonly string BlockId;
            public readonly bool Snowy;
            public readonly bool Unstable;
            public readonly bool Counted;

            public bool IsOccupied => BlockId != null;

            public CellEntry(string blockId, bool snowy, bool unstable, bool counted)
            {
                BlockId = blockId;
                Snowy = snowy;
                Unstable = unstable;
                Counted = counted;
            }

            public bool VisualEquals(in CellEntry other)
            {
                return IsOccupied &&
                       other.IsOccupied &&
                       string.Equals(BlockId, other.BlockId, StringComparison.Ordinal) &&
                       Snowy == other.Snowy &&
                       Unstable == other.Unstable;
            }
        }

        private sealed class BoxEntry
        {
            public readonly Vector3Int Min;
            public readonly Vector3Int Max;
            public readonly string BlockId;
            public readonly bool Snowy;
            public readonly bool Unstable;
            public readonly bool IsTerrain;
            public readonly GameObject Visual;

            public BoxEntry(Vector3Int min, Vector3Int max, string blockId, bool snowy, bool unstable, bool isTerrain, GameObject visual)
            {
                Min = min;
                Max = max;
                BlockId = blockId;
                Snowy = snowy;
                Unstable = unstable;
                IsTerrain = isTerrain;
                Visual = visual;
            }
        }
    }
}
