using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.Entropy;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Prediction by Partial Matching (PPM) codec for byte streams.</summary>
    public sealed class PpmCodec : IBitStreamCodec<long?>, IByteCodec
    {
        private const int MaximumOrder = 5;
        private const int RescaleThreshold = 16384;
        private const int SymbolCount = 256;
        private const ulong HistoryModulus = 1099511627776UL;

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

            int length = CodecSupport.CheckedLength(hint, "PPM");
            Dictionary<string, PpmContext> contexts = new Dictionary<string, PpmContext>();
            ArithmeticCodingEngine.Encoder encoder = new ArithmeticCodingEngine.Encoder(output);
            ulong history = 0;
            int historyLength = 0;
            for (int index = 0; index < length; index++)
            {
                int symbol = input.ReadByte();
                bool found = false;
                for (int order = Math.Min(MaximumOrder, historyLength); order >= 0; order--)
                {
                    PpmContext context;
                    if (!contexts.TryGetValue(ContextKey(history, order), out context))
                    {
                        continue;
                    }

                    int escapeWeight = context.Distinct;
                    int totalWeight = context.Total + escapeWeight;
                    int symbolCount = context.Counts[symbol];
                    if (symbolCount > 0)
                    {
                        int cumulative = 0;
                        for (int candidate = 0; candidate < symbol; candidate++)
                        {
                            cumulative += context.Counts[candidate];
                        }

                        encoder.Encode(cumulative, cumulative + symbolCount, totalWeight);
                        found = true;
                        break;
                    }

                    encoder.Encode(context.Total, totalWeight, totalWeight);
                }

                if (!found)
                {
                    encoder.Encode(symbol, symbol + 1, SymbolCount);
                }

                UpdateContexts(contexts, history, historyLength, symbol);
                history = unchecked(((history * 256UL) + (ulong)symbol) % HistoryModulus);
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

            int length = CodecSupport.CheckedLength(hint, "PPM");
            Dictionary<string, PpmContext> contexts = new Dictionary<string, PpmContext>();
            ArithmeticCodingEngine.Decoder decoder = new ArithmeticCodingEngine.Decoder(input);
            ulong history = 0;
            int historyLength = 0;
            for (int index = 0; index < length; index++)
            {
                int symbol = -1;
                for (int order = Math.Min(MaximumOrder, historyLength); order >= 0; order--)
                {
                    PpmContext context;
                    if (!contexts.TryGetValue(ContextKey(history, order), out context))
                    {
                        continue;
                    }

                    int escapeWeight = context.Distinct;
                    int totalWeight = context.Total + escapeWeight;
                    int value = decoder.Value(totalWeight);
                    if (value < context.Total)
                    {
                        int cumulative = 0;
                        for (int candidate = 0; candidate < SymbolCount; candidate++)
                        {
                            int next = cumulative + context.Counts[candidate];
                            if (value < next)
                            {
                                symbol = candidate;
                                decoder.Update(cumulative, next, totalWeight);
                                break;
                            }

                            cumulative = next;
                        }

                        if (symbol < 0)
                        {
                            throw new InvalidDataException("PPM context decoding failed.");
                        }

                        break;
                    }

                    decoder.Update(context.Total, totalWeight, totalWeight);
                }

                if (symbol < 0)
                {
                    int value = decoder.Value(SymbolCount);
                    if (value < 0 || value >= SymbolCount)
                    {
                        throw new InvalidDataException("PPM order -1 value out of range.");
                    }

                    symbol = value;
                    decoder.Update(symbol, symbol + 1, SymbolCount);
                }

                output.WriteByte((byte)symbol);
                UpdateContexts(contexts, history, historyLength, symbol);
                history = unchecked(((history * 256UL) + (ulong)symbol) % HistoryModulus);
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

        private static string ContextKey(ulong history, int order)
        {
            if (order == 0)
            {
                return "0";
            }

            ulong modulus = 1UL << (order * 8);
            return order + ":" + (history % modulus);
        }

        private static void UpdateContexts(Dictionary<string, PpmContext> contexts, ulong history, int historyLength, int symbol)
        {
            for (int order = 0; order <= Math.Min(MaximumOrder, historyLength); order++)
            {
                string key = ContextKey(history, order);
                PpmContext context;
                if (!contexts.TryGetValue(key, out context))
                {
                    context = new PpmContext();
                    contexts[key] = context;
                }

                context.Increment(symbol);
            }
        }

        private sealed class PpmContext
        {
            public readonly int[] Counts = new int[SymbolCount];
            public int Total;
            public int Distinct;

            public void Increment(int symbol)
            {
                if (Counts[symbol] == 0)
                {
                    Distinct++;
                }

                Counts[symbol]++;
                Total++;
                if (Total >= RescaleThreshold)
                {
                    Total = 0;
                    Distinct = 0;
                    for (int index = 0; index < SymbolCount; index++)
                    {
                        if (Counts[index] > 0)
                        {
                            Counts[index] = (Counts[index] + 1) / 2;
                            Total += Counts[index];
                            Distinct++;
                        }
                    }
                }
            }
        }
    }
}
