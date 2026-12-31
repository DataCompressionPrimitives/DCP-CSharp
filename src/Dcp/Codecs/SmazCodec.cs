using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Smaz-style dictionary codec for short text strings.</summary>
    public sealed class SmazCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
        private const int LiteralEscape = 254;
        private const int MaximumLiteralRun = 255;
        private static readonly byte[][] Dictionary = BuildDictionary();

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

            int length = CodecSupport.CheckedLength(hint, "Smaz");
            byte[] bytes = CodecSupport.ReadBytes(input, length);
            int position = 0;
            while (position < bytes.Length)
            {
                int bestCode = -1;
                int bestLength = 0;
                for (int code = 0; code < Dictionary.Length; code++)
                {
                    byte[] entry = Dictionary[code];
                    if (entry.Length > bestLength && Matches(bytes, position, entry))
                    {
                        bestCode = code;
                        bestLength = entry.Length;
                    }
                }

                if (bestCode >= 0)
                {
                    BitUtil.WriteUnsigned(output, (ulong)bestCode, 8);
                    position += bestLength;
                }
                else
                {
                    int runStart = position;
                    int runLength = 0;
                    while (position < bytes.Length && runLength < MaximumLiteralRun)
                    {
                        bool dictionaryHit = false;
                        for (int entryIndex = 0; entryIndex < Dictionary.Length; entryIndex++)
                        {
                            if (Matches(bytes, position, Dictionary[entryIndex]))
                            {
                                dictionaryHit = true;
                                break;
                            }
                        }

                        if (dictionaryHit)
                        {
                            break;
                        }

                        position++;
                        runLength++;
                    }

                    if (runLength == 0)
                    {
                        runLength = 1;
                        position++;
                    }

                    BitUtil.WriteUnsigned(output, LiteralEscape, 8);
                    BitUtil.WriteUnsigned(output, (ulong)runLength, 8);
                    output.WriteBytes(bytes, runStart, runLength);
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

            int length = CodecSupport.CheckedLength(hint, "Smaz");
            int produced = 0;
            while (produced < length)
            {
                int code = (int)BitUtil.ReadUnsigned(input, 8);
                if (code < Dictionary.Length)
                {
                    byte[] entry = Dictionary[code];
                    if (entry.Length > length - produced)
                    {
                        throw new InvalidDataException("Smaz dictionary entry exceeds hinted output.");
                    }

                    output.WriteBytes(entry, 0, entry.Length);
                    produced += entry.Length;
                }
                else if (code == LiteralEscape)
                {
                    int literalLength = (int)BitUtil.ReadUnsigned(input, 8);
                    if (literalLength > length - produced)
                    {
                        throw new InvalidDataException("Smaz literal exceeds hinted output.");
                    }

                    byte[] literal = CodecSupport.ReadBytes(input, literalLength);
                    output.WriteBytes(literal, 0, literal.Length);
                    produced += literalLength;
                }
                else
                {
                    throw new InvalidDataException("Unknown Smaz code: " + code);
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

        private static bool Matches(byte[] input, int position, byte[] entry)
        {
            if (position + entry.Length > input.Length)
            {
                return false;
            }

            for (int index = 0; index < entry.Length; index++)
            {
                if (input[position + index] != entry[index])
                {
                    return false;
                }
            }

            return true;
        }

        private static byte[][] BuildDictionary()
        {
            string[] entries = new string[]
            {
                "the ", "and ", "ing", "ion", "tion", " that", " of", " to", " in", " a", " is", " for",
                " on", " with", " as", " by", " at", "this", "be", "or", "an", "er", "in", "re", "on",
                "at", "en", "nd", "ti", "es", "te", "al", "ar", "st", "it", "le", "is", "ou", "it",
                "he", "se", "ha", "as", "to", "of", "th", "e ", "s ", "d ", "n ", "r ", "t ", "y ",
                "data", "compress", "primitive", "string", "code", "common", "shared", "header"
            };
            byte[][] result = new byte[entries.Length][];
            for (int index = 0; index < entries.Length; index++)
            {
                result[index] = System.Text.Encoding.UTF8.GetBytes(entries[index]);
            }

            return result;
        }
    }
}
