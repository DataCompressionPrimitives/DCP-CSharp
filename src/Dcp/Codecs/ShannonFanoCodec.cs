using System;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Codecs
{
    /// <summary>Shannon-Fano prefix codec for byte arrays using a serialized prefix tree.</summary>
    public sealed class ShannonFanoCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
        private readonly PrefixCodecSupport support = new PrefixCodecSupport();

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

            int length = CodecSupport.CheckedLength(hint, "ShannonFanoCodec");
            if (length == 0)
            {
                return;
            }

            byte[] bytes = CodecSupport.ReadBytes(input, length);
            support.EncodePrefixPayload(output, bytes, BuildTree(bytes));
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

            int length = CodecSupport.CheckedLength(hint, "ShannonFanoCodec");
            support.DecodePrefixPayload(input, output, length);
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

        private static PrefixNode BuildTree(byte[] input)
        {
            long[] frequencies = new long[DcpConstants.SymbolCount];
            for (int index = 0; index < input.Length; index++)
            {
                frequencies[input[index]]++;
            }

            List<SymbolFrequency> symbols = new List<SymbolFrequency>();
            for (int symbol = 0; symbol < DcpConstants.SymbolCount; symbol++)
            {
                if (frequencies[symbol] > 0)
                {
                    symbols.Add(new SymbolFrequency(symbol, frequencies[symbol]));
                }
            }

            symbols.Sort(delegate (SymbolFrequency first, SymbolFrequency second)
            {
                if (first.Frequency != second.Frequency)
                {
                    return second.Frequency > first.Frequency ? 1 : -1;
                }

                if (first.Symbol != second.Symbol)
                {
                    return first.Symbol < second.Symbol ? -1 : 1;
                }

                return 0;
            });
            return BuildSubtree(symbols, 0, symbols.Count);
        }

        private static PrefixNode BuildSubtree(List<SymbolFrequency> symbols, int startIndex, int endIndex)
        {
            if (endIndex - startIndex == 1)
            {
                SymbolFrequency symbol = symbols[startIndex];
                return PrefixNode.Leaf(symbol.Symbol, symbol.Frequency);
            }

            long totalFrequency = 0;
            for (int index = startIndex; index < endIndex; index++)
            {
                totalFrequency += symbols[index].Frequency;
            }

            long cumulativeFrequency = 0;
            long bestDifference = long.MaxValue;
            int bestSplit = startIndex + 1;
            for (int splitIndex = startIndex + 1; splitIndex < endIndex; splitIndex++)
            {
                cumulativeFrequency += symbols[splitIndex - 1].Frequency;
                long difference = Math.Abs(totalFrequency - (2L * cumulativeFrequency));
                if (difference < bestDifference)
                {
                    bestDifference = difference;
                    bestSplit = splitIndex;
                }
            }

            PrefixNode left = BuildSubtree(symbols, startIndex, bestSplit);
            PrefixNode right = BuildSubtree(symbols, bestSplit, endIndex);
            return PrefixNode.Internal(left, right);
        }

        private sealed class SymbolFrequency
        {
            public SymbolFrequency(int symbol, long frequency)
            {
                Symbol = symbol;
                Frequency = frequency;
            }

            public int Symbol { get; }

            public long Frequency { get; }
        }
    }
}
