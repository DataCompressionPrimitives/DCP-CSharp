using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Byte-level Byte Pair Encoding (BPE) codec for byte arrays.</summary>
    public sealed class BpeCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
        private const int BaseTokenCount = DcpConstants.SymbolCount;
        private const int SmallTokenBits = DcpConstants.BitsInAByte;
        private const int LargeTokenBits = DcpConstants.BitsInAShort;
        private const int SmallTokenCapacity = 1 << SmallTokenBits;
        private const int LargeTokenCapacity = 1 << LargeTokenBits;
        private const int TunedMaximumMerges = 256;
        private const int MaximumMerges = TunedMaximumMerges < LargeTokenCapacity - BaseTokenCount
            ? TunedMaximumMerges
            : LargeTokenCapacity - BaseTokenCount;
        private const int MaximumExpansionBytes = 4 * 1024 * 1024;
        private const int PairBase = 65536;

        /// <inheritdoc />
        public bool IsBufferingCodec
        {
            get { return true; }
        }

        /// <inheritdoc />
        public void EncodeTo(IBitOutputStream output, IBitInputStream input, long? hint)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int length = CodecSupport.CheckedLength(hint, "BPE");
            if (length == 0)
            {
                BitUtil.WriteUnsigned(output, 0, 32);
                return;
            }

            byte[] bytes = CodecSupport.ReadBytes(input, length);
            int[] sequence = new int[bytes.Length];
            for (int index = 0; index < bytes.Length; index++)
            {
                sequence[index] = bytes[index];
            }

            List<int[]> merges = new List<int[]>();
            while (merges.Count < MaximumMerges)
            {
                Dictionary<long, int> pairCounts = new Dictionary<long, int>();
                long bestPairKey = -1;
                int bestCount = 0;
                for (int index = 0; index + 1 < sequence.Length; index++)
                {
                    long pairKey = ((long)sequence[index] * PairBase) + sequence[index + 1];
                    int count;
                    pairCounts.TryGetValue(pairKey, out count);
                    count++;
                    pairCounts[pairKey] = count;
                    if (count > bestCount || (count == bestCount && (bestPairKey == -1 || pairKey < bestPairKey)))
                    {
                        bestCount = count;
                        bestPairKey = pairKey;
                    }
                }

                if (bestCount < 2)
                {
                    break;
                }

                int left = (int)(bestPairKey / PairBase);
                int right = (int)(bestPairKey % PairBase);
                int newToken = BaseTokenCount + merges.Count;
                merges.Add(new int[] { left, right });
                List<int> nextSequence = new List<int>(sequence.Length);
                for (int index = 0; index < sequence.Length;)
                {
                    if (index + 1 < sequence.Length && sequence[index] == left && sequence[index + 1] == right)
                    {
                        nextSequence.Add(newToken);
                        index += 2;
                    }
                    else
                    {
                        nextSequence.Add(sequence[index]);
                        index++;
                    }
                }

                sequence = nextSequence.ToArray();
            }

            BitUtil.WriteUnsigned(output, (ulong)sequence.Length, 32);
            int tokenBits = BaseTokenCount + merges.Count > SmallTokenCapacity ? LargeTokenBits : SmallTokenBits;
            BitUtil.WriteUnsigned(output, (ulong)tokenBits, DcpConstants.BitsInAByte);
            BitUtil.WriteUnsigned(output, (ulong)merges.Count, DcpConstants.BitsInAShort);
            for (int index = 0; index < merges.Count; index++)
            {
                BitUtil.WriteUnsigned(output, (ulong)merges[index][0], DcpConstants.BitsInAShort);
                BitUtil.WriteUnsigned(output, (ulong)merges[index][1], DcpConstants.BitsInAShort);
            }

            for (int index = 0; index < sequence.Length; index++)
            {
                BitUtil.WriteUnsigned(output, (ulong)sequence[index], tokenBits);
            }
        }

        /// <inheritdoc />
        public void DecodeFrom(IBitInputStream input, IBitOutputStream output, long? hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            ulong tokenCountValue = BitUtil.ReadUnsigned(input, 32);
            if (tokenCountValue > int.MaxValue)
            {
                throw new InvalidDataException("Encoded token count out of range. Count: " + tokenCountValue);
            }

            int tokenCount = (int)tokenCountValue;
            if (tokenCount == 0)
            {
                return;
            }

            int tokenBits = (int)BitUtil.ReadUnsigned(input, DcpConstants.BitsInAByte);
            if (tokenBits != SmallTokenBits && tokenBits != LargeTokenBits)
            {
                throw new InvalidDataException("Unsupported token width: " + tokenBits);
            }

            int mergeCount = (int)BitUtil.ReadUnsigned(input, DcpConstants.BitsInAShort);
            int[][] merges = new int[mergeCount][];
            for (int mergeIndex = 0; mergeIndex < mergeCount; mergeIndex++)
            {
                int left = (int)BitUtil.ReadUnsigned(input, DcpConstants.BitsInAShort);
                int right = (int)BitUtil.ReadUnsigned(input, DcpConstants.BitsInAShort);
                merges[mergeIndex] = new int[] { left, right };
            }

            int totalTokens = BaseTokenCount + mergeCount;
            byte[][] expansions = new byte[totalTokens][];
            for (int symbol = 0; symbol < BaseTokenCount; symbol++)
            {
                expansions[symbol] = new byte[] { (byte)symbol };
            }

            for (int mergeIndex = 0; mergeIndex < mergeCount; mergeIndex++)
            {
                int leftToken = merges[mergeIndex][0];
                int rightToken = merges[mergeIndex][1];
                int newToken = BaseTokenCount + mergeIndex;
                if (leftToken < 0 || leftToken >= newToken || rightToken < 0 || rightToken >= newToken)
                {
                    throw new InvalidDataException("BPE merge references invalid token.");
                }

                byte[] left = expansions[leftToken];
                byte[] right = expansions[rightToken];
                if (left == null || right == null)
                {
                    throw new InvalidDataException("BPE merge references invalid token.");
                }

                byte[] combined = new byte[left.Length + right.Length];
                Buffer.BlockCopy(left, 0, combined, 0, left.Length);
                Buffer.BlockCopy(right, 0, combined, left.Length, right.Length);
                expansions[newToken] = combined;
                if (combined.Length > MaximumExpansionBytes)
                {
                    throw new InvalidDataException("BPE expansion too large.");
                }
            }

            long expandedSize = 0;
            for (int tokenIndex = 0; tokenIndex < tokenCount; tokenIndex++)
            {
                ulong tokenValue = BitUtil.ReadUnsigned(input, tokenBits);
                if (tokenValue >= (ulong)totalTokens)
                {
                    throw new InvalidDataException("Token out of range. Token: " + tokenValue);
                }

                byte[] expansion = expansions[(int)tokenValue];
                if (expansion == null)
                {
                    throw new InvalidDataException("Token has no BPE expansion.");
                }

                expandedSize += expansion.Length;
                if (expandedSize > int.MaxValue - 8)
                {
                    throw new InvalidDataException("BPE decoded output too large.");
                }

                output.WriteBytes(expansion, 0, expansion.Length);
            }
        }

        /// <inheritdoc />
        public byte[] Encode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            EncodeTo(output, new ByteArrayBitInputStream(data), hint ?? data.Length);
            return output.ToByteArray();
        }

        /// <inheritdoc />
        public byte[] Decode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            DecodeFrom(new ByteArrayBitInputStream(data), output, hint);
            return output.ToByteArray();
        }
    }
}
