using System;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Codecs
{
    /// <summary>Streaming byte delta encoder/decoder using modulo-256 differences.</summary>
    public sealed class StreamDeltaEncoder : IBitStreamCodec<long?>, IByteCodec
    {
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

            int length = CodecSupport.CheckedLength(hint, "Stream delta");
            int previous = 0;
            for (int index = 0; index < length; index++)
            {
                int current = input.ReadByte();
                output.WriteByte((byte)((current - previous) & 0xff));
                previous = current;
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

            int length = CodecSupport.CheckedLength(hint, "Stream delta");
            int previous = 0;
            for (int index = 0; index < length; index++)
            {
                previous = (previous + input.ReadByte()) & 0xff;
                output.WriteByte((byte)previous);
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
