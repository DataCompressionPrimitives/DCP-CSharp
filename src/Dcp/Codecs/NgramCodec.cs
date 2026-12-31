using System;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.Entropy;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Fixed-order N-gram (order-N Markov context) codec for byte streams.</summary>
    public sealed class NgramCodec : IBitStreamCodec<long?>, IByteCodec
    {
        private const int MaximumOrder = 6;
        private const int RescaleThreshold = 16384;
        private const int SymbolCount = 256;
        private readonly int contextOrder;

        /// <summary>Creates an N-gram codec with context order in range 1-6 (default 4).</summary>
        public NgramCodec(int order = 4)
        {
            if (order < 1 || order > MaximumOrder)
            {
                throw new ArgumentOutOfRangeException(nameof(order), "N-gram order must be in range 1-6. Order: " + order);
            }

            contextOrder = order;
        }

        /// <summary>The configured context order.</summary>
        public int Order
        {
            get { return contextOrder; }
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

            int length = CodecSupport.CheckedLength(hint, "N-gram");
            BitUtil.WriteUnsigned(output, (ulong)contextOrder, 8);
            Dictionary<string, NgramContext> contexts = new Dictionary<string, NgramContext>();
            ArithmeticCodingEngine.Encoder encoder = new ArithmeticCodingEngine.Encoder(output);
            ulong history = 0;
            int historyLength = 0;
            for (int index = 0; index < length; index++)
            {
                int symbol = input.ReadByte();
                string key = ContextKey(history, historyLength, contextOrder);
                NgramContext context;
                if (!contexts.TryGetValue(key, out context))
                {
                    context = new NgramContext();
                    contexts[key] = context;
                }

                int totalWeight = context.Total + SymbolCount;
                int cumulative = 0;
                for (int candidate = 0; candidate < symbol; candidate++)
                {
                    cumulative += context.Counts[candidate] + 1;
                }

                int weight = context.Counts[symbol] + 1;
                encoder.Encode(cumulative, cumulative + weight, totalWeight);
                context.Increment(symbol);
                history = ((history % 1099511627776UL) * 256UL) + (ulong)symbol;
                if (historyLength < MaximumOrder)
                {
                    historyLength++;
                }
            }

            encoder.Finish();
            BitUtil.WriteUnsigned(output, 0, 32);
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

            int length = CodecSupport.CheckedLength(hint, "N-gram");
            int decodedOrder = (int)BitUtil.ReadUnsigned(input, 8);
            if (decodedOrder < 1 || decodedOrder > MaximumOrder)
            {
                throw new System.IO.InvalidDataException("N-gram order out of range. Order: " + decodedOrder);
            }

            Dictionary<string, NgramContext> contexts = new Dictionary<string, NgramContext>();
            ArithmeticCodingEngine.Decoder decoder = new ArithmeticCodingEngine.Decoder(input);
            ulong history = 0;
            int historyLength = 0;
            for (int index = 0; index < length; index++)
            {
                string key = ContextKey(history, historyLength, decodedOrder);
                NgramContext context;
                if (!contexts.TryGetValue(key, out context))
                {
                    context = new NgramContext();
                    contexts[key] = context;
                }

                int totalWeight = context.Total + SymbolCount;
                int value = decoder.Value(totalWeight);
                int cumulative = 0;
                int symbol = -1;
                for (int candidate = 0; candidate < SymbolCount; candidate++)
                {
                    int weight = context.Counts[candidate] + 1;
                    if (value < cumulative + weight)
                    {
                        symbol = candidate;
                        decoder.Update(cumulative, cumulative + weight, totalWeight);
                        break;
                    }

                    cumulative += weight;
                }

                if (symbol < 0)
                {
                    throw new System.IO.InvalidDataException("N-gram decoded symbol out of range.");
                }

                context.Increment(symbol);
                output.WriteByte((byte)symbol);
                history = ((history % 1099511627776UL) * 256UL) + (ulong)symbol;
                if (historyLength < MaximumOrder)
                {
                    historyLength++;
                }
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

        private static string ContextKey(ulong history, int historyLength, int order)
        {
            int boundedLength = Math.Min(order, historyLength);
            if (boundedLength == 0)
            {
                return "0";
            }

            ulong modulus = 1UL << (boundedLength * 8);
            return boundedLength + ":" + (history % modulus);
        }

        private sealed class NgramContext
        {
            public readonly int[] Counts = new int[SymbolCount];
            public int Total;

            public void Increment(int symbol)
            {
                Counts[symbol]++;
                Total++;
                if (Total >= RescaleThreshold)
                {
                    Total = 0;
                    for (int index = 0; index < SymbolCount; index++)
                    {
                        Counts[index] = (Counts[index] + 1) / 2;
                        Total += Counts[index];
                    }
                }
            }
        }
    }
}
