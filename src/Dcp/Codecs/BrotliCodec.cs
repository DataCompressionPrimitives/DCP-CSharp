using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Lightweight Brotli-style LZ77 codec for byte streams.</summary>
    public sealed class BrotliCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
        private const int WindowBits = 16;
        private const int WindowSize = 1 << WindowBits;
        private const int MaximumDistance = WindowSize - 1;
        private const int MinimumMatch = 3;
        private const int MatchLengthBits = 8;
        private const int MaximumMatch = MinimumMatch + (1 << MatchLengthBits) - 1;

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

            int length = CodecSupport.CheckedLength(hint, "Brotli");
            if (length == 0)
            {
                return;
            }

            byte[] bytes = CodecSupport.ReadBytes(input, length);
            Lz77MatchFinder finder = new Lz77MatchFinder(bytes, MaximumDistance, MinimumMatch, MaximumMatch);
            int position = 0;
            while (position < bytes.Length)
            {
                Lz77Match match = finder.FindLongestMatch(position);
                if (match.Found)
                {
                    output.WriteBit(Bit.True);
                    BitUtil.WriteUnsigned(output, (ulong)match.Distance, WindowBits);
                    BitUtil.WriteUnsigned(output, (ulong)(match.Length - MinimumMatch), MatchLengthBits);
                    for (int offset = 0; offset < match.Length; offset++)
                    {
                        finder.Insert(position + offset);
                    }

                    position += match.Length;
                }
                else
                {
                    output.WriteBit(Bit.False);
                    BitUtil.WriteUnsigned(output, bytes[position], DcpConstants.BitsInAByte);
                    finder.Insert(position);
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

            int length = CodecSupport.CheckedLength(hint, "Brotli");
            byte[] window = new byte[WindowSize];
            int outputPosition = 0;
            while (outputPosition < length)
            {
                bool isMatch = input.ReadBit().Value;
                if (!isMatch)
                {
                    byte literal = (byte)BitUtil.ReadUnsigned(input, DcpConstants.BitsInAByte);
                    window[outputPosition % WindowSize] = literal;
                    output.WriteByte(literal);
                    outputPosition++;
                }
                else
                {
                    int distance = (int)BitUtil.ReadUnsigned(input, WindowBits);
                    int matchLength = (int)BitUtil.ReadUnsigned(input, MatchLengthBits) + MinimumMatch;
                    if (distance < 1 || distance > outputPosition)
                    {
                        throw new InvalidDataException("Invalid Brotli distance. Distance: " + distance + " Position: " + outputPosition);
                    }

                    if (matchLength > length - outputPosition)
                    {
                        throw new InvalidDataException("Brotli match exceeds declared output length.");
                    }

                    for (int offset = 0; offset < matchLength; offset++)
                    {
                        byte value = window[(outputPosition - distance) % WindowSize];
                        window[outputPosition % WindowSize] = value;
                        output.WriteByte(value);
                        outputPosition++;
                    }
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
    }
}
