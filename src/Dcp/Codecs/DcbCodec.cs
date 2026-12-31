using System;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Codecs
{
    /// <summary>RFC 9842 dcb Dictionary-Compressed Brotli framing codec.</summary>
    public sealed class DcbCodec : IBitStreamCodec<SharedDictionaryHint>, IBufferingBitStreamCodec
    {
        private static readonly byte[] Magic = new byte[] { 0xff, 0x44, 0x43, 0x42 };

        /// <inheritdoc />
        public bool IsBufferingCodec
        {
            get { return true; }
        }

        /// <inheritdoc />
        public void EncodeTo(IBitOutputStream output, IBitInputStream input, SharedDictionaryHint hint)
        {
            DictionaryCodecSupport.Encode(output, input, hint, new BrotliCodec(), Magic);
        }

        /// <inheritdoc />
        public void DecodeFrom(IBitInputStream input, IBitOutputStream output, SharedDictionaryHint hint)
        {
            DictionaryCodecSupport.Decode(input, output, hint, new BrotliCodec(), Magic);
        }

        /// <summary>Encodes bytes with a shared dictionary hint.</summary>
        public byte[] Encode(byte[] data, SharedDictionaryHint hint)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            EncodeTo(output, new ByteArrayBitInputStream(data), hint);
            return output.ToByteArray();
        }

        /// <summary>Decodes a dcb stream with a shared dictionary hint.</summary>
        public byte[] Decode(byte[] data, SharedDictionaryHint hint)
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
