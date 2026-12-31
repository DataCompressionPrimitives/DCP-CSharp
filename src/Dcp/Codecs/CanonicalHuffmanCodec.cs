using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>
    /// Explicit canonical Huffman codec that serializes symbols and code lengths.
    /// </summary>
    public sealed class CanonicalHuffmanCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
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

            int length = CodecSupport.CheckedLength(hint, "Canonical Huffman");
            if (length == 0)
            {
                return;
            }

            byte[] bytes = CodecSupport.ReadBytes(input, length);
            long[] frequencies = new long[DcpConstants.SymbolCount];
            for (int index = 0; index < bytes.Length; index++)
            {
                frequencies[bytes[index]]++;
            }

            List<int> symbols = new List<int>();
            List<long> weights = new List<long>();
            for (int symbol = 0; symbol < DcpConstants.SymbolCount; symbol++)
            {
                if (frequencies[symbol] > 0)
                {
                    symbols.Add(symbol);
                    weights.Add(frequencies[symbol]);
                }
            }

            CanonicalHuffmanTable table = CanonicalHuffman.Build(symbols.ToArray(), weights.ToArray(), CanonicalHuffman.MaximumCodeBits);
            BitUtil.WriteUnsigned(output, (ulong)table.SymbolCount, 32);
            for (int entry = 0; entry < table.SymbolCount; entry++)
            {
                BitUtil.WriteUnsigned(output, (ulong)table.SymbolAt(entry), 8);
                BitUtil.WriteUnsigned(output, (ulong)table.LengthAt(entry), 16);
            }

            for (int index = 0; index < bytes.Length; index++)
            {
                table.WriteSymbol(output, bytes[index]);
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

            int length = CodecSupport.CheckedLength(hint, "Canonical Huffman");
            if (length == 0)
            {
                return;
            }

            ulong symbolCountValue = BitUtil.ReadUnsigned(input, 32);
            if (symbolCountValue < 1 || symbolCountValue > 256)
            {
                throw new InvalidDataException("Canonical Huffman symbol count out of range: " + symbolCountValue);
            }

            int symbolCount = (int)symbolCountValue;
            int[] symbols = new int[symbolCount];
            int[] lengths = new int[symbolCount];
            for (int index = 0; index < symbolCount; index++)
            {
                symbols[index] = (int)BitUtil.ReadUnsigned(input, 8);
                ulong codeLength = BitUtil.ReadUnsigned(input, 16);
                if (codeLength < 1 || codeLength > CanonicalHuffman.MaximumCodeBits)
                {
                    throw new InvalidDataException("Canonical Huffman code length out of range: " + codeLength);
                }

                lengths[index] = (int)codeLength;
            }

            CanonicalHuffmanTable table = CanonicalHuffman.FromCodeLengths(symbols, lengths);
            for (int index = 0; index < length; index++)
            {
                output.WriteByte((byte)table.ReadSymbol(input));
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
