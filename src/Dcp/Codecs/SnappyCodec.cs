using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Snappy block-format codec for byte streams.</summary>
    public sealed class SnappyCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
        private const int WindowSize = 1 << 16;
        private const int WindowMask = WindowSize - 1;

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

            int length = CodecSupport.CheckedLength(hint, "Snappy");
            byte[] bytes = CodecSupport.ReadBytes(input, length);
            WriteVarint(output, (ulong)bytes.Length);
            if (bytes.Length == 0)
            {
                return;
            }

            Lz77MatchFinder finder = new Lz77MatchFinder(bytes, 65535, 4, 256);
            int position = 0;
            int literalStart = 0;
            while (position < bytes.Length)
            {
                Lz77Match match = finder.FindLongestMatch(position);
                finder.Insert(position);
                if (match.Found)
                {
                    EmitLiteral(output, bytes, literalStart, position - literalStart);
                    EmitCopy(output, match.Distance, match.Length);
                    for (int offset = 1; offset < match.Length; offset++)
                    {
                        finder.Insert(position + offset);
                    }

                    position += match.Length;
                    literalStart = position;
                }
                else
                {
                    position++;
                }
            }

            EmitLiteral(output, bytes, literalStart, bytes.Length - literalStart);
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

            ulong uncompressedLengthValue = ReadVarint(input);
            if (uncompressedLengthValue > int.MaxValue)
            {
                throw new InvalidDataException("Snappy length out of range. Length: " + uncompressedLengthValue);
            }

            int uncompressedLength = (int)uncompressedLengthValue;
            if (uncompressedLength == 0)
            {
                return;
            }

            byte[] window = new byte[WindowSize];
            int outputPosition = 0;
            while (outputPosition < uncompressedLength)
            {
                byte tag = input.ReadByte();
                int type = tag & 3;
                if (type == 0)
                {
                    int code = tag >> 2;
                    int literalLength;
                    if (code < 60)
                    {
                        literalLength = code + 1;
                    }
                    else
                    {
                        int lengthBytes = code - 59;
                        ulong value = 0;
                        for (int byteIndex = 0; byteIndex < lengthBytes; byteIndex++)
                        {
                            value += (ulong)input.ReadByte() << (8 * byteIndex);
                        }

                        if (value >= int.MaxValue)
                        {
                            throw new InvalidDataException("Snappy literal length out of range.");
                        }

                        literalLength = (int)value + 1;
                    }

                    if (literalLength > uncompressedLength - outputPosition)
                    {
                        throw new InvalidDataException("Snappy literal length out of range.");
                    }

                    for (int index = 0; index < literalLength; index++)
                    {
                        byte value = input.ReadByte();
                        output.WriteByte(value);
                        window[outputPosition & WindowMask] = value;
                        outputPosition++;
                    }
                }
                else
                {
                    int copyLength;
                    int offset;
                    if (type == 1)
                    {
                        copyLength = 4 + ((tag >> 2) & 0x7);
                        offset = ((tag >> 5) & 0x7) << 8 | input.ReadByte();
                    }
                    else if (type == 2)
                    {
                        copyLength = 1 + (tag >> 2);
                        offset = input.ReadByte() | (input.ReadByte() << 8);
                    }
                    else
                    {
                        copyLength = 1 + (tag >> 2);
                        ulong offsetValue = BitUtil.ReadLittleEndian(input, 4);
                        if (offsetValue > int.MaxValue)
                        {
                            throw new InvalidDataException("Snappy copy offset invalid.");
                        }

                        offset = (int)offsetValue;
                    }

                    if (offset < 1 || offset > outputPosition || offset > WindowSize)
                    {
                        throw new InvalidDataException("Snappy copy offset invalid. Offset: " + offset + " Position: " + outputPosition);
                    }

                    if (copyLength > uncompressedLength - outputPosition)
                    {
                        throw new InvalidDataException("Snappy copy length exceeds output length.");
                    }

                    for (int index = 0; index < copyLength; index++)
                    {
                        byte value = window[(outputPosition - offset) & WindowMask];
                        output.WriteByte(value);
                        window[outputPosition & WindowMask] = value;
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

        private static void EmitLiteral(IBitOutputStream output, byte[] input, int start, int length)
        {
            if (length <= 0)
            {
                return;
            }

            int lengthMinusOne = length - 1;
            if (lengthMinusOne < 60)
            {
                output.WriteByte((byte)(lengthMinusOne << 2));
            }
            else
            {
                int lengthBytes;
                if (lengthMinusOne <= 0xff)
                {
                    lengthBytes = 1;
                }
                else if (lengthMinusOne <= 0xffff)
                {
                    lengthBytes = 2;
                }
                else if (lengthMinusOne <= 0xffffff)
                {
                    lengthBytes = 3;
                }
                else
                {
                    lengthBytes = 4;
                }

                output.WriteByte((byte)((59 + lengthBytes) << 2));
                for (int byteIndex = 0; byteIndex < lengthBytes; byteIndex++)
                {
                    output.WriteByte((byte)((lengthMinusOne >> (8 * byteIndex)) & 0xff));
                }
            }

            output.WriteBytes(input, start, length);
        }

        private static void EmitCopy(IBitOutputStream output, int offset, int length)
        {
            int remaining = length;
            while (remaining > 0)
            {
                int chunkLength = Math.Min(remaining, 64);
                output.WriteByte((byte)(((chunkLength - 1) << 2) | 2));
                output.WriteByte((byte)(offset & 0xff));
                output.WriteByte((byte)((offset >> 8) & 0xff));
                remaining -= chunkLength;
            }
        }

        private static void WriteVarint(IBitOutputStream output, ulong value)
        {
            ulong current = value;
            while ((current & ~0x7fUL) != 0)
            {
                output.WriteByte((byte)((current & 0x7fUL) | 0x80UL));
                current >>= 7;
            }

            output.WriteByte((byte)current);
        }

        private static ulong ReadVarint(IBitInputStream input)
        {
            ulong value = 0;
            int shift = 0;
            while (true)
            {
                byte currentByte = input.ReadByte();
                value |= (ulong)(currentByte & 0x7f) << shift;
                if ((currentByte & 0x80) == 0)
                {
                    return value;
                }

                shift += 7;
                if (shift > 35)
                {
                    throw new InvalidDataException("Snappy varint too long.");
                }
            }
        }
    }
}
