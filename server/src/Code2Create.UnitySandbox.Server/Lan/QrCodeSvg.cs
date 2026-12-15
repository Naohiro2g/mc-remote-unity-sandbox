using System;
using System.Collections.Generic;
using System.Text;

namespace Code2Create.UnitySandbox.Server.Lan
{
    /// <summary>
    /// Pure C#, zero-dependency ISO/IEC 18004 QR Code SVG generator (Byte mode, ECC Level M, Versions 1..6).
    /// </summary>
    public static class QrCodeSvg
    {
        private readonly record struct VersionSpec(
            int Version,
            int TotalDataCodewords,
            int EcCodewordsPerBlock,
            int NumBlocks,
            int RemainderBits,
            int[] AlignmentCenters);

        // ECC Level M specs for Versions 1..6 (all blocks are equal length in Level M for V1..V6)
        private static readonly VersionSpec[] Specs =
        {
            new VersionSpec(1, 16, 10, 1, 0, Array.Empty<int>()),
            new VersionSpec(2, 28, 16, 1, 7, new[] { 6, 18 }),
            new VersionSpec(3, 44, 26, 1, 7, new[] { 6, 22 }),
            new VersionSpec(4, 64, 18, 2, 7, new[] { 6, 26 }),
            new VersionSpec(5, 86, 24, 2, 7, new[] { 6, 30 }),
            new VersionSpec(6, 108, 16, 4, 7, new[] { 6, 34 }),
        };

        private static readonly byte[] GfExp = new byte[512];
        private static readonly byte[] GfLog = new byte[256];

        static QrCodeSvg()
        {
            int x = 1;
            for (int i = 0; i < 255; i++)
            {
                GfExp[i] = (byte)x;
                GfLog[x] = (byte)i;
                x <<= 1;
                if ((x & 0x100) != 0)
                {
                    x ^= 0x11D;
                }
            }
            for (int i = 255; i < 512; i++)
            {
                GfExp[i] = GfExp[i - 255];
            }
        }

        public static bool[,] EncodeMatrix(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            byte[] payload = Encoding.UTF8.GetBytes(text);

            VersionSpec? chosen = null;
            for (int i = 0; i < Specs.Length; i++)
            {
                // Byte mode overhead: 4-bit mode + 8-bit count = 12 bits (2 bytes overhead max)
                int maxBytes = Specs[i].TotalDataCodewords - 2;
                if (payload.Length <= maxBytes)
                {
                    chosen = Specs[i];
                    break;
                }
            }

            if (chosen == null)
            {
                throw new ArgumentException($"QR payload too long ({payload.Length} bytes; max 106).", nameof(text));
            }

            VersionSpec spec = chosen.Value;
            byte[] dataCodewords = BuildDataCodewords(payload, spec.TotalDataCodewords);
            byte[] interleaved = BuildInterleavedCodewords(dataCodewords, spec);
            return BuildBestMatrix(spec, interleaved);
        }

        public static string GenerateSvg(string text, int quietZoneModules = 2)
        {
            if (quietZoneModules < 0) throw new ArgumentOutOfRangeException(nameof(quietZoneModules));
            bool[,] matrix = EncodeMatrix(text);
            int size = matrix.GetLength(0);
            int totalSize = size + quietZoneModules * 2;

            var path = new StringBuilder();
            for (int r = 0; r < size; r++)
            {
                int c = 0;
                while (c < size)
                {
                    if (!matrix[r, c])
                    {
                        c++;
                        continue;
                    }
                    int start = c;
                    while (c < size && matrix[r, c])
                    {
                        c++;
                    }
                    int run = c - start;
                    path.Append('M').Append(start + quietZoneModules).Append(',').Append(r + quietZoneModules)
                        .Append('h').Append(run).Append("v1h-").Append(run).Append('z');
                }
            }

            return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {totalSize} {totalSize}\" shape-rendering=\"crispEdges\" role=\"img\" aria-label=\"QRコード\">" +
                   $"<rect width=\"{totalSize}\" height=\"{totalSize}\" fill=\"#ffffff\"/>" +
                   $"<path fill=\"#000000\" d=\"{path}\"/></svg>";
        }

        private static byte[] BuildDataCodewords(byte[] payload, int totalDataCodewords)
        {
            var bits = new List<int>(totalDataCodewords * 8);
            AppendBits(bits, 0b0100, 4); // Byte mode
            AppendBits(bits, payload.Length, 8);
            for (int i = 0; i < payload.Length; i++)
            {
                AppendBits(bits, payload[i], 8);
            }

            int capacityBits = totalDataCodewords * 8;
            int terminator = Math.Min(4, capacityBits - bits.Count);
            AppendBits(bits, 0, terminator);

            while (bits.Count % 8 != 0)
            {
                bits.Add(0);
            }

            var result = new byte[totalDataCodewords];
            int byteCount = bits.Count / 8;
            for (int i = 0; i < byteCount; i++)
            {
                int val = 0;
                for (int b = 0; b < 8; b++)
                {
                    val = (val << 1) | bits[i * 8 + b];
                }
                result[i] = (byte)val;
            }

            byte[] padBytes = { 0xEC, 0x11 };
            for (int i = byteCount; i < totalDataCodewords; i++)
            {
                result[i] = padBytes[(i - byteCount) & 1];
            }

            return result;
        }

        private static void AppendBits(List<int> bits, int value, int length)
        {
            for (int i = length - 1; i >= 0; i--)
            {
                bits.Add((value >> i) & 1);
            }
        }

        private static byte[] BuildInterleavedCodewords(byte[] dataCodewords, VersionSpec spec)
        {
            int blockSize = spec.TotalDataCodewords / spec.NumBlocks;
            byte[] generator = BuildRsGenerator(spec.EcCodewordsPerBlock);

            var dataBlocks = new byte[spec.NumBlocks][];
            var ecBlocks = new byte[spec.NumBlocks][];
            for (int b = 0; b < spec.NumBlocks; b++)
            {
                var db = new byte[blockSize];
                Array.Copy(dataCodewords, b * blockSize, db, 0, blockSize);
                dataBlocks[b] = db;
                ecBlocks[b] = ComputeRsRemainder(db, generator);
            }

            var result = new byte[spec.TotalDataCodewords + spec.NumBlocks * spec.EcCodewordsPerBlock];
            int idx = 0;
            for (int i = 0; i < blockSize; i++)
            {
                for (int b = 0; b < spec.NumBlocks; b++)
                {
                    result[idx++] = dataBlocks[b][i];
                }
            }
            for (int i = 0; i < spec.EcCodewordsPerBlock; i++)
            {
                for (int b = 0; b < spec.NumBlocks; b++)
                {
                    result[idx++] = ecBlocks[b][i];
                }
            }
            return result;
        }

        private static byte[] BuildRsGenerator(int ecLength)
        {
            var poly = new byte[ecLength];
            poly[ecLength - 1] = 1;
            int root = 1;
            for (int i = 0; i < ecLength; i++)
            {
                for (int j = 0; j < ecLength; j++)
                {
                    poly[j] = GfMultiply(poly[j], (byte)root);
                    if (j + 1 < ecLength)
                    {
                        poly[j] ^= poly[j + 1];
                    }
                }
                root = GfMultiply((byte)root, 2);
            }
            return poly;
        }

        private static byte[] ComputeRsRemainder(byte[] data, byte[] generator)
        {
            var rem = new byte[generator.Length];
            for (int i = 0; i < data.Length; i++)
            {
                byte factor = (byte)(data[i] ^ rem[0]);
                Array.Copy(rem, 1, rem, 0, rem.Length - 1);
                rem[rem.Length - 1] = 0;
                for (int j = 0; j < generator.Length; j++)
                {
                    rem[j] ^= GfMultiply(generator[j], factor);
                }
            }
            return rem;
        }

        private static byte GfMultiply(byte a, byte b)
        {
            if (a == 0 || b == 0) return 0;
            return GfExp[GfLog[a] + GfLog[b]];
        }

        private static bool[,] BuildBestMatrix(VersionSpec spec, byte[] codewords)
        {
            int size = spec.Version * 4 + 17;
            var isFunction = new bool[size, size];
            var baseModules = new bool[size, size];

            DrawFunctionPatterns(spec, size, baseModules, isFunction);
            PlaceDataBits(size, codewords, spec.RemainderBits, baseModules, isFunction);

            int bestPenalty = int.MaxValue;
            bool[,]? bestMatrix = null;

            for (int mask = 0; mask < 8; mask++)
            {
                var candidate = (bool[,])baseModules.Clone();
                ApplyMask(size, mask, candidate, isFunction);
                DrawFormatBits(size, ecLevelBits: 0b00, mask, candidate); // Level M = 00
                int penalty = ComputePenalty(size, candidate);
                if (penalty < bestPenalty)
                {
                    bestPenalty = penalty;
                    bestMatrix = candidate;
                }
            }

            return bestMatrix!;
        }

        private static void DrawFunctionPatterns(VersionSpec spec, int size, bool[,] modules, bool[,] isFunction)
        {
            // Timing patterns
            for (int i = 0; i < size; i++)
            {
                bool dark = (i & 1) == 0;
                SetFunctionModule(modules, isFunction, 6, i, dark);
                SetFunctionModule(modules, isFunction, i, 6, dark);
            }

            // Three finder patterns + 1-module white separators
            DrawFinderPattern(modules, isFunction, size, 0, 0);
            DrawFinderPattern(modules, isFunction, size, 0, size - 7);
            DrawFinderPattern(modules, isFunction, size, size - 7, 0);

            // Alignment patterns
            int[] centers = spec.AlignmentCenters;
            for (int i = 0; i < centers.Length; i++)
            {
                for (int j = 0; j < centers.Length; j++)
                {
                    int r = centers[i];
                    int c = centers[j];
                    if ((r <= 8 && c <= 8) ||
                        (r <= 8 && c >= size - 9) ||
                        (r >= size - 9 && c <= 8))
                    {
                        continue;
                    }
                    DrawAlignmentPattern(modules, isFunction, r, c);
                }
            }

            // Reserve format info coordinates (filled later per mask)
            for (int i = 0; i <= 8; i++)
            {
                if (i != 6)
                {
                    isFunction[8, i] = true;
                    isFunction[i, 8] = true;
                }
            }
            for (int i = size - 8; i < size; i++)
            {
                isFunction[8, i] = true;
                isFunction[i, 8] = true;
            }

            // Fixed dark module at (4*version + 9, 8)
            SetFunctionModule(modules, isFunction, size - 8, 8, true);
        }

        private static void DrawFinderPattern(bool[,] modules, bool[,] isFunction, int size, int top, int left)
        {
            for (int dr = -1; dr <= 7; dr++)
            {
                for (int dc = -1; dc <= 7; dc++)
                {
                    int r = top + dr;
                    int c = left + dc;
                    if (r < 0 || r >= size || c < 0 || c >= size) continue;
                    bool dark = (dr >= 0 && dr <= 6 && dc >= 0 && dc <= 6) &&
                                (dr == 0 || dr == 6 || dc == 0 || dc == 6 || (dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4));
                    SetFunctionModule(modules, isFunction, r, c, dark);
                }
            }
        }

        private static void DrawAlignmentPattern(bool[,] modules, bool[,] isFunction, int centerRow, int centerCol)
        {
            for (int dr = -2; dr <= 2; dr++)
            {
                for (int dc = -2; dc <= 2; dc++)
                {
                    int dist = Math.Max(Math.Abs(dr), Math.Abs(dc));
                    SetFunctionModule(modules, isFunction, centerRow + dr, centerCol + dc, dist != 1);
                }
            }
        }

        private static void SetFunctionModule(bool[,] modules, bool[,] isFunction, int r, int c, bool dark)
        {
            modules[r, c] = dark;
            isFunction[r, c] = true;
        }

        private static void PlaceDataBits(int size, byte[] codewords, int remainderBits, bool[,] modules, bool[,] isFunction)
        {
            int totalBits = codewords.Length * 8 + remainderBits;
            int bitIndex = 0;
            bool upward = true;

            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6)
                {
                    right = 5;
                }

                for (int vert = 0; vert < size; vert++)
                {
                    int r = upward ? size - 1 - vert : vert;
                    for (int j = 0; j < 2; j++)
                    {
                        int c = right - j;
                        if (isFunction[r, c]) continue;

                        bool dark = false;
                        if (bitIndex < codewords.Length * 8)
                        {
                            dark = ((codewords[bitIndex >> 3] >> (7 - (bitIndex & 7))) & 1) != 0;
                        }
                        modules[r, c] = dark;
                        bitIndex++;
                    }
                }
                upward = !upward;
            }

            if (bitIndex != totalBits)
            {
                throw new InvalidOperationException($"QR bit placement mismatch: placed {bitIndex}, expected {totalBits}.");
            }
        }

        private static void ApplyMask(int size, int mask, bool[,] modules, bool[,] isFunction)
        {
            for (int r = 0; r < size; r++)
            {
                for (int c = 0; c < size; c++)
                {
                    if (isFunction[r, c]) continue;
                    bool invert = mask switch
                    {
                        0 => ((r + c) & 1) == 0,
                        1 => (r & 1) == 0,
                        2 => c % 3 == 0,
                        3 => (r + c) % 3 == 0,
                        4 => ((r / 2 + c / 3) & 1) == 0,
                        5 => (r * c) % 2 + (r * c) % 3 == 0,
                        6 => (((r * c) % 2 + (r * c) % 3) & 1) == 0,
                        7 => (((r + c) % 2 + (r * c) % 3) & 1) == 0,
                        _ => false
                    };
                    if (invert)
                    {
                        modules[r, c] = !modules[r, c];
                    }
                }
            }
        }

        private static void DrawFormatBits(int size, int ecLevelBits, int mask, bool[,] modules)
        {
            int data = (ecLevelBits << 3) | mask;
            int rem = data;
            for (int i = 0; i < 10; i++)
            {
                rem = (rem << 1) ^ (((rem >> 9) & 1) * 0x537);
            }
            int bits = ((data << 10) | rem) ^ 0x5412;

            // Copy 1: top-left finder
            for (int i = 0; i <= 5; i++)
            {
                modules[8, i] = ((bits >> (14 - i)) & 1) != 0;
            }
            modules[8, 7] = ((bits >> 8) & 1) != 0;
            modules[8, 8] = ((bits >> 7) & 1) != 0;
            modules[7, 8] = ((bits >> 6) & 1) != 0;
            for (int i = 9; i < 15; i++)
            {
                modules[14 - i, 8] = ((bits >> (14 - i)) & 1) != 0;
            }

            // Copy 2: bottom-left & top-right
            for (int i = 0; i < 7; i++)
            {
                modules[size - 1 - i, 8] = ((bits >> (14 - i)) & 1) != 0;
            }
            for (int i = 7; i < 15; i++)
            {
                modules[8, size - 15 + i] = ((bits >> (14 - i)) & 1) != 0;
            }
            modules[size - 8, 8] = true;
        }

        private static int ComputePenalty(int size, bool[,] m)
        {
            int penalty = 0;

            // Rule 1: horizontal and vertical runs >= 5
            for (int r = 0; r < size; r++)
            {
                int runLen = 1;
                for (int c = 1; c < size; c++)
                {
                    if (m[r, c] == m[r, c - 1])
                    {
                        runLen++;
                        if (runLen == 5) penalty += 3;
                        else if (runLen > 5) penalty += 1;
                    }
                    else
                    {
                        runLen = 1;
                    }
                }
            }
            for (int c = 0; c < size; c++)
            {
                int runLen = 1;
                for (int r = 1; r < size; r++)
                {
                    if (m[r, c] == m[r - 1, c])
                    {
                        runLen++;
                        if (runLen == 5) penalty += 3;
                        else if (runLen > 5) penalty += 1;
                    }
                    else
                    {
                        runLen = 1;
                    }
                }
            }

            // Rule 2: 2x2 blocks
            for (int r = 0; r < size - 1; r++)
            {
                for (int c = 0; c < size - 1; c++)
                {
                    bool v = m[r, c];
                    if (m[r, c + 1] == v && m[r + 1, c] == v && m[r + 1, c + 1] == v)
                    {
                        penalty += 3;
                    }
                }
            }

            // Rule 3: finder-like 1:1:3:1:1 patterns
            for (int r = 0; r < size; r++)
            {
                for (int c = 0; c <= size - 11; c++)
                {
                    if (MatchesFinderLikeRow(m, r, c)) penalty += 40;
                }
            }
            for (int c = 0; c < size; c++)
            {
                for (int r = 0; r <= size - 11; r++)
                {
                    if (MatchesFinderLikeCol(m, r, c)) penalty += 40;
                }
            }

            // Rule 4: dark ratio deviation from 50%
            int darkCount = 0;
            for (int r = 0; r < size; r++)
            {
                for (int c = 0; c < size; c++)
                {
                    if (m[r, c]) darkCount++;
                }
            }
            int total = size * size;
            int k = Math.Abs(darkCount * 20 - total * 10) / total;
            penalty += k * 10;

            return penalty;
        }

        private static bool MatchesFinderLikeRow(bool[,] m, int r, int c)
        {
            // 10111010000 or 00001011101
            bool p1 = m[r, c] && !m[r, c + 1] && m[r, c + 2] && m[r, c + 3] && m[r, c + 4] && !m[r, c + 5] &&
                      m[r, c + 6] && !m[r, c + 7] && !m[r, c + 8] && !m[r, c + 9] && !m[r, c + 10];
            bool p2 = !m[r, c] && !m[r, c + 1] && !m[r, c + 2] && !m[r, c + 3] && m[r, c + 4] && !m[r, c + 5] &&
                      m[r, c + 6] && m[r, c + 7] && m[r, c + 8] && !m[r, c + 9] && m[r, c + 10];
            return p1 || p2;
        }

        private static bool MatchesFinderLikeCol(bool[,] m, int r, int c)
        {
            bool p1 = m[r, c] && !m[r + 1, c] && m[r + 2, c] && m[r + 3, c] && m[r + 4, c] && !m[r + 5, c] &&
                      m[r + 6, c] && !m[r + 7, c] && !m[r + 8, c] && !m[r + 9, c] && !m[r + 10, c];
            bool p2 = !m[r, c] && !m[r + 1, c] && !m[r + 2, c] && !m[r + 3, c] && m[r + 4, c] && !m[r + 5, c] &&
                      m[r + 6, c] && m[r + 7, c] && m[r + 8, c] && !m[r + 9, c] && m[r + 10, c];
            return p1 || p2;
        }
    }
}
