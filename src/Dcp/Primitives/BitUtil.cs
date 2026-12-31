using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Fixed-width bit field helpers shared by primitives and codecs.
    /// </summary>
    public static class BitUtil
    {
        /// <summary>Reads an unsigned field of 0 to 64 bits.</summary>
        public static ulong ReadUnsigned(IBitInputStream input, int sizeInBits)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ValidateWidth(sizeInBits);
            if (sizeInBits > 64)
            {
                for (int index = 0; index < sizeInBits - 64; index++)
                {
                    if (input.ReadBit().Value)
                    {
                        throw new InvalidDataException("Value does not fit in 64 bits. Width: " + sizeInBits);
                    }
                }

                sizeInBits = 64;
            }

            ulong value = 0;
            for (int index = 0; index < sizeInBits; index++)
            {
                value = (value << 1) | (input.ReadBit().Value ? 1UL : 0UL);
            }

            return value;
        }

        /// <summary>Writes an unsigned field of 0 to 128 bits, emitting leading zero bits above 64.</summary>
        public static void WriteUnsigned(IBitOutputStream output, ulong value, int sizeInBits)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            ValidateWidth(sizeInBits);
            if (sizeInBits < 64 && value > MaximumValue(sizeInBits))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value exceeds width. Value: " + value + ", Width: " + sizeInBits);
            }

            if (sizeInBits == 0 && value != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "A zero-width field can only hold zero.");
            }

            for (int index = 0; index < sizeInBits - 64; index++)
            {
                output.WriteBit(Bit.False);
            }

            int bitsToWrite = Math.Min(sizeInBits, 64);
            for (int bitIndex = bitsToWrite - 1; bitIndex >= 0; bitIndex--)
            {
                output.WriteBit(((value >> bitIndex) & 1UL) != 0 ? Bit.True : Bit.False);
            }
        }

        /// <summary>Reads a sign-magnitude signed field of 1 to 64 bits.</summary>
        public static long ReadSigned(IBitInputStream input, int sizeInBits)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (sizeInBits < 1 || sizeInBits > 64)
            {
                throw new ArgumentOutOfRangeException(nameof(sizeInBits), "Signed width must be in range 1-64. Width: " + sizeInBits);
            }

            bool negative = input.ReadBit().Value;
            ulong magnitude = ReadUnsigned(input, sizeInBits - 1);
            return negative ? -(long)magnitude : (long)magnitude;
        }

        /// <summary>Writes a sign-magnitude signed field of 1 to 64 bits.</summary>
        public static void WriteSigned(IBitOutputStream output, long value, int sizeInBits)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (sizeInBits < 1 || sizeInBits > 64)
            {
                throw new ArgumentOutOfRangeException(nameof(sizeInBits), "Signed width must be in range 1-64. Width: " + sizeInBits);
            }

            ulong magnitude = value < 0 ? (ulong)(-value) : (ulong)value;
            if (sizeInBits - 1 < 64 && magnitude > MaximumValue(sizeInBits - 1))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value does not fit in signed width. Value: " + value + ", Width: " + sizeInBits);
            }

            output.WriteBit(value < 0 ? Bit.True : Bit.False);
            WriteUnsigned(output, magnitude, sizeInBits - 1);
        }

        /// <summary>Reads a little-endian unsigned value from 0 to 7 bytes.</summary>
        public static ulong ReadLittleEndian(IBitInputStream input, int byteCount)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (byteCount < 0 || byteCount > 7)
            {
                throw new ArgumentOutOfRangeException(nameof(byteCount), "Byte count must be in range 0-7. Byte count: " + byteCount);
            }

            ulong value = 0;
            for (int index = 0; index < byteCount; index++)
            {
                value |= ((ulong)input.ReadByte()) << (index * 8);
            }

            return value;
        }

        /// <summary>Writes a little-endian unsigned value using 0 to 7 bytes.</summary>
        public static void WriteLittleEndian(IBitOutputStream output, ulong value, int byteCount)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (byteCount < 0 || byteCount > 7)
            {
                throw new ArgumentOutOfRangeException(nameof(byteCount), "Byte count must be in range 0-7. Byte count: " + byteCount);
            }

            if (byteCount < 7 && value > MaximumValue(byteCount * 8))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value exceeds byte count.");
            }

            for (int index = 0; index < byteCount; index++)
            {
                output.WriteByte((byte)((value >> (index * 8)) & 0xFFUL));
            }
        }

        /// <summary>Validates that a bit width is in range 0-64.</summary>
        public static void ValidateWidth(int sizeInBits)
        {
            if (sizeInBits < 0 || sizeInBits > 128)
            {
                throw new ArgumentOutOfRangeException(nameof(sizeInBits), "Size must be in range 0-128. Size: " + sizeInBits);
            }
        }

        /// <summary>Returns 2^width - 1 for widths 0-64; wider fields cap at <see cref="ulong.MaxValue"/>.</summary>
        public static ulong MaximumValue(int width)
        {
            ValidateWidth(width);
            if (width >= 64)
            {
                return ulong.MaxValue;
            }

            return width == 0 ? 0UL : (1UL << width) - 1UL;
        }
    }
}
