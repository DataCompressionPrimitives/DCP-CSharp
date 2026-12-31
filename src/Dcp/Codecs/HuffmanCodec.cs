using System;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Codecs
{
    /// <summary>
    /// Huffman coding codec for byte arrays with a serialized prefix tree.
    /// </summary>
    public sealed class HuffmanCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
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

            int length = CodecSupport.CheckedLength(hint, "HuffmanCodec");
            if (length == 0)
            {
                return;
            }

            byte[] data = CodecSupport.ReadBytes(input, length);
            long[] frequencies = new long[DcpConstants.SymbolCount];
            for (int index = 0; index < data.Length; index++)
            {
                frequencies[data[index]]++;
            }

            PrefixNode root = PrefixCodecSupport.BuildTreeFromFrequencies(frequencies);
            support.EncodePrefixPayload(output, data, root);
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

            int length = CodecSupport.CheckedLength(hint, "HuffmanCodec");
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
    }
}
