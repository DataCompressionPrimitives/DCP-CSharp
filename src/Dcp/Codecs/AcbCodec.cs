using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Associative context coder (ACB style) for byte arrays.</summary>
    public sealed class AcbCodec : IBitStreamCodec<long?>, IByteCodec
    {
        private const int ContextOrder = 4;
        private const ulong ContextModulus = 4294967296UL;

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

            int length = CodecSupport.CheckedLength(hint, "ACB");
            if (length == 0)
            {
                return;
            }

            Dictionary<string, List<int>> contexts = new Dictionary<string, List<int>>();
            ulong history = 0;
            int historyLength = 0;
            for (int index = 0; index < length; index++)
            {
                int symbol = input.ReadByte();
                string key = ContextKey(history, historyLength);
                List<int> predictions;
                int position = -1;
                if (contexts.TryGetValue(key, out predictions))
                {
                    position = predictions.IndexOf(symbol);
                }

                if (position >= 0)
                {
                    output.WriteBit(Bit.True);
                    new UnaryInteger((ulong)position).WriteTo(output);
                    predictions.RemoveAt(position);
                    predictions.Insert(0, symbol);
                }
                else
                {
                    output.WriteBit(Bit.False);
                    BitUtil.WriteUnsigned(output, (ulong)symbol, 8);
                    if (predictions == null)
                    {
                        predictions = new List<int>();
                        contexts[key] = predictions;
                    }

                    if (!predictions.Contains(symbol))
                    {
                        predictions.Insert(0, symbol);
                    }
                }

                history = unchecked((history * 256UL) + (ulong)symbol) % ContextModulus;
                historyLength++;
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

            int length = CodecSupport.CheckedLength(hint, "ACB");
            if (length == 0)
            {
                return;
            }

            Dictionary<string, List<int>> contexts = new Dictionary<string, List<int>>();
            ulong history = 0;
            int historyLength = 0;
            for (int index = 0; index < length; index++)
            {
                string key = ContextKey(history, historyLength);
                List<int> predictions;
                contexts.TryGetValue(key, out predictions);
                int symbol;
                if (input.ReadBit().Value)
                {
                    if (predictions == null || predictions.Count == 0)
                    {
                        throw new InvalidDataException("ACB hit in empty prediction list.");
                    }

                    int position = (int)new UnaryInteger().ReadFrom(input).Value;
                    if (position < 0 || position >= predictions.Count)
                    {
                        throw new InvalidDataException("ACB index out of range. Index: " + position);
                    }

                    symbol = predictions[position];
                    predictions.RemoveAt(position);
                    predictions.Insert(0, symbol);
                }
                else
                {
                    symbol = (int)BitUtil.ReadUnsigned(input, 8);
                    if (predictions == null)
                    {
                        predictions = new List<int>();
                        contexts[key] = predictions;
                    }

                    if (!predictions.Contains(symbol))
                    {
                        predictions.Insert(0, symbol);
                    }
                }

                output.WriteByte((byte)symbol);
                history = unchecked((history * 256UL) + (ulong)symbol) % ContextModulus;
                historyLength++;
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

        private static string ContextKey(ulong history, int historyLength)
        {
            int boundedLength = Math.Min(ContextOrder, historyLength);
            return boundedLength + ":" + history;
        }
    }
}
