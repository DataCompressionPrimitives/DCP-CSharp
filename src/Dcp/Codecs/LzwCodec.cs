using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Lempel-Ziv-Welch (LZW) codec for byte streams using fixed 12-bit codes.</summary>
    public sealed class LzwCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
        private const int CodeBits = 12;
        private const int ClearCode = 256;
        private const int EndCode = 257;
        private const int FirstCode = 258;
        private const int MaximumCode = 1 << CodeBits;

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

            int length = CodecSupport.CheckedLength(hint, "LZW");
            if (length == 0)
            {
                return;
            }

            byte[] bytes = CodecSupport.ReadBytes(input, length);
            List<Dictionary<byte, int>> children = new List<Dictionary<byte, int>>();
            List<int> codes = new List<int>();
            InitializeEncodeDictionary(children, codes);
            int nextCode = FirstCode;
            int currentNode = 0;
            for (int index = 0; index < bytes.Length; index++)
            {
                byte nextByte = bytes[index];
                int child;
                if (children[currentNode].TryGetValue(nextByte, out child))
                {
                    currentNode = child;
                    continue;
                }

                WriteCode(output, codes[currentNode]);
                if (nextCode < MaximumCode)
                {
                    children.Add(new Dictionary<byte, int>());
                    codes.Add(nextCode);
                    children[currentNode][nextByte] = children.Count - 1;
                    nextCode++;
                }
                else
                {
                    WriteCode(output, ClearCode);
                    children.Clear();
                    codes.Clear();
                    InitializeEncodeDictionary(children, codes);
                    nextCode = FirstCode;
                }

                currentNode = children[0][nextByte];
            }

            WriteCode(output, codes[currentNode]);
            WriteCode(output, EndCode);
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

            int length = CodecSupport.CheckedLength(hint, "LZW");
            if (length == 0)
            {
                return;
            }

            byte[][] dictionary = InitializeDecodeDictionary();
            int nextCode = FirstCode;
            int previousCode = -1;
            int produced = 0;
            while (true)
            {
                int code = (int)BitUtil.ReadUnsigned(input, CodeBits);
                if (code == ClearCode)
                {
                    dictionary = InitializeDecodeDictionary();
                    nextCode = FirstCode;
                    previousCode = -1;
                    continue;
                }

                if (code == EndCode)
                {
                    break;
                }

                if (code < 0 || code > nextCode)
                {
                    throw new InvalidDataException("Invalid LZW code: " + code);
                }

                byte[] entry;
                if (code < dictionary.Length && dictionary[code] != null)
                {
                    entry = dictionary[code];
                }
                else if (code == nextCode && previousCode >= 0)
                {
                    byte[] previousEntry = dictionary[previousCode];
                    if (previousEntry == null)
                    {
                        throw new InvalidDataException("Invalid LZW dictionary code: " + code);
                    }

                    entry = new byte[previousEntry.Length + 1];
                    Buffer.BlockCopy(previousEntry, 0, entry, 0, previousEntry.Length);
                    entry[previousEntry.Length] = previousEntry[0];
                }
                else
                {
                    throw new InvalidDataException("Invalid LZW dictionary code: " + code);
                }

                if (entry.Length > length - produced)
                {
                    throw new InvalidDataException("LZW output exceeds hinted length.");
                }

                output.WriteBytes(entry, 0, entry.Length);
                produced += entry.Length;
                if (previousCode >= 0 && nextCode < MaximumCode)
                {
                    byte[] previousEntry = dictionary[previousCode];
                    if (previousEntry == null)
                    {
                        throw new InvalidDataException("Invalid LZW dictionary code: " + code);
                    }

                    byte[] added = new byte[previousEntry.Length + 1];
                    Buffer.BlockCopy(previousEntry, 0, added, 0, previousEntry.Length);
                    added[previousEntry.Length] = entry[0];
                    dictionary[nextCode] = added;
                    nextCode++;
                }

                previousCode = code;
            }

            if (produced != length)
            {
                throw new InvalidDataException("LZW length mismatch. Hint: " + length + " Actual: " + produced);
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

        private static void InitializeEncodeDictionary(List<Dictionary<byte, int>> children, List<int> codes)
        {
            children.Add(new Dictionary<byte, int>());
            codes.Add(-1);
            for (int value = 0; value < DcpConstants.SymbolCount; value++)
            {
                children.Add(new Dictionary<byte, int>());
                codes.Add(value);
                children[0][(byte)value] = value + 1;
            }
        }

        private static byte[][] InitializeDecodeDictionary()
        {
            byte[][] dictionary = new byte[MaximumCode][];
            for (int value = 0; value < DcpConstants.SymbolCount; value++)
            {
                dictionary[value] = new byte[] { (byte)value };
            }

            return dictionary;
        }

        private static void WriteCode(IBitOutputStream output, int code)
        {
            BitUtil.WriteUnsigned(output, (ulong)code, CodeBits);
        }
    }
}
