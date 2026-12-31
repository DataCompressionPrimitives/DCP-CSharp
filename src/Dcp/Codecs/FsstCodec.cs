using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Codecs
{
    /// <summary>
    /// Small educational FSST-style static symbol-table codec for byte columns.
    /// </summary>
    public sealed class FsstCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
        private const int MaximumSymbolLength = 4;
        private const int MaximumDictionarySize = 255;
        private const int EscapeCode = 255;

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

            int inputLength = CodecSupport.CheckedLength(hint, "FSST");
            if (inputLength == 0)
            {
                return;
            }

            byte[] bytes = CodecSupport.ReadBytes(input, inputLength);
            List<byte[]> dictionary = Train(bytes);
            Dictionary<ulong, int> codeBySymbol = new Dictionary<ulong, int>();
            output.WriteByte((byte)dictionary.Count);
            for (int code = 0; code < dictionary.Count; code++)
            {
                byte[] symbol = dictionary[code];
                codeBySymbol[SymbolKeyAt(symbol, 0, symbol.Length)] = code;
                output.WriteByte((byte)symbol.Length);
                output.WriteBytes(symbol, 0, symbol.Length);
            }

            int position = 0;
            while (position < bytes.Length)
            {
                int bestLength = 0;
                int bestCode = -1;
                int maximumLength = Math.Min(MaximumSymbolLength, bytes.Length - position);
                for (int length = maximumLength; length >= 1; length--)
                {
                    ulong key = SymbolKeyAt(bytes, position, length);
                    int code;
                    if (codeBySymbol.TryGetValue(key, out code))
                    {
                        bestLength = length;
                        bestCode = code;
                        break;
                    }
                }

                if (bestCode >= 0)
                {
                    output.WriteByte((byte)bestCode);
                    position += bestLength;
                }
                else
                {
                    output.WriteByte(EscapeCode);
                    output.WriteByte(bytes[position]);
                    position++;
                }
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

            int length = CodecSupport.CheckedLength(hint, "FSST");
            if (length == 0)
            {
                return;
            }

            int dictionarySize = input.ReadByte();
            List<byte[]> dictionary = new List<byte[]>();
            for (int code = 0; code < dictionarySize; code++)
            {
                int symbolLength = input.ReadByte();
                if (symbolLength < 1 || symbolLength > MaximumSymbolLength)
                {
                    throw new InvalidDataException("Invalid FSST symbol length: " + symbolLength);
                }

                byte[] symbol = new byte[symbolLength];
                input.ReadBytes(symbol, 0, symbolLength);
                dictionary.Add(symbol);
            }

            int produced = 0;
            while (produced < length)
            {
                int code = input.ReadByte();
                if (code == EscapeCode)
                {
                    byte literal = input.ReadByte();
                    output.WriteByte(literal);
                    produced++;
                }
                else if (code < dictionarySize)
                {
                    byte[] symbol = dictionary[code];
                    if (produced + symbol.Length > length)
                    {
                        throw new InvalidDataException("FSST symbol exceeds hinted output.");
                    }

                    output.WriteBytes(symbol, 0, symbol.Length);
                    produced += symbol.Length;
                }
                else
                {
                    throw new InvalidDataException("Invalid FSST symbol code: " + code);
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

            long? resolvedHint = hint ?? data.Length;
            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            EncodeTo(output, new ByteArrayBitInputStream(data), resolvedHint);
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

        private static List<byte[]> Train(byte[] input)
        {
            Dictionary<ulong, int> counts = new Dictionary<ulong, int>();
            for (int position = 0; position < input.Length; position++)
            {
                int maximumLength = Math.Min(MaximumSymbolLength, input.Length - position);
                for (int length = 1; length <= maximumLength; length++)
                {
                    ulong key = SymbolKeyAt(input, position, length);
                    int count;
                    counts.TryGetValue(key, out count);
                    counts[key] = count + 1;
                }
            }

            List<ulong> candidates = new List<ulong>(counts.Keys);
            candidates.Sort(delegate (ulong first, ulong second)
            {
                int firstCount = counts[first];
                int secondCount = counts[second];
                int firstLength = (int)(first >> 32);
                int secondLength = (int)(second >> 32);
                long firstScore = (long)firstCount * firstLength;
                long secondScore = (long)secondCount * secondLength;
                if (firstScore != secondScore)
                {
                    return secondScore.CompareTo(firstScore);
                }

                if (first != second)
                {
                    return second.CompareTo(first);
                }

                return 0;
            });

            int limit = Math.Min(MaximumDictionarySize, candidates.Count);
            List<byte[]> dictionary = new List<byte[]>();
            for (int index = 0; index < limit; index++)
            {
                dictionary.Add(SymbolForKey(candidates[index]));
            }

            return dictionary;
        }

        private static ulong SymbolKeyAt(IList<byte> input, int position, int length)
        {
            ulong value = 0UL;
            for (int index = 0; index < length; index++)
            {
                value = (value * 256UL) + input[position + index];
            }

            return ((ulong)length << 32) | value;
        }

        private static byte[] SymbolForKey(ulong key)
        {
            int length = (int)(key >> 32);
            uint value = (uint)(key & 0xffffffffUL);
            byte[] symbol = new byte[length];
            for (int index = length - 1; index >= 0; index--)
            {
                symbol[index] = (byte)(value & 0xffU);
                value >>= 8;
            }

            return symbol;
        }
    }
}
