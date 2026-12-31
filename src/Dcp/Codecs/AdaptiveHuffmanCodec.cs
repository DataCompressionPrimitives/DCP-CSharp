using System;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Codecs
{
    /// <summary>Symbol-adaptive canonical Huffman codec driven by deterministic frequency updates.</summary>
    public sealed class AdaptiveHuffmanCodec : IBitStreamCodec<long?>, IByteCodec
    {
        private const int SymbolCount = 256;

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

            int length = CodecSupport.CheckedLength(hint, "AdaptiveHuffmanCodec");
            if (length == 0)
            {
                return;
            }

            long[] weights = InitialWeights();
            int[] symbols = Symbols();
            for (int index = 0; index < length; index++)
            {
                int symbol = input.ReadByte();
                CanonicalHuffmanTable table = CanonicalHuffman.Build(symbols, weights, CanonicalHuffman.MaximumCodeBits);
                table.WriteSymbol(output, symbol);
                weights[symbol]++;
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

            int length = CodecSupport.CheckedLength(hint, "AdaptiveHuffmanCodec");
            if (length == 0)
            {
                return;
            }

            long[] weights = InitialWeights();
            int[] symbols = Symbols();
            for (int index = 0; index < length; index++)
            {
                CanonicalHuffmanTable table = CanonicalHuffman.Build(symbols, weights, CanonicalHuffman.MaximumCodeBits);
                int symbol = table.ReadSymbol(input);
                output.WriteByte((byte)symbol);
                weights[symbol]++;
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

        private static long[] InitialWeights()
        {
            long[] weights = new long[SymbolCount];
            for (int symbol = 0; symbol < SymbolCount; symbol++)
            {
                weights[symbol] = 1;
            }

            return weights;
        }

        private static int[] Symbols()
        {
            int[] symbols = new int[SymbolCount];
            for (int symbol = 0; symbol < SymbolCount; symbol++)
            {
                symbols[symbol] = symbol;
            }

            return symbols;
        }
    }
}
