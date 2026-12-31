using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>
    /// Frame-of-Reference encoding with minimum-width bit packing, optionally in independent blocks.
    /// </summary>
    public static class FrameOfReference
    {
        private const int MaximumLongResidualBits = 63;

        /// <summary>Writes signed 32-bit integers with per-block reference and minimum-width residuals.</summary>
        public static void WriteInts(IBitOutputStream output, int[] values, int blockSize)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            BitUtil.WriteUnsigned(output, (ulong)values.Length, 32);
            BitUtil.WriteUnsigned(output, (ulong)Math.Max(0, blockSize), 32);
            if (values.Length == 0)
            {
                return;
            }

            int actualBlockSize = blockSize <= 0 ? values.Length : blockSize;
            int start = 0;
            while (start < values.Length)
            {
                int length = Math.Min(actualBlockSize, values.Length - start);
                int reference = values[start];
                int maximum = reference;
                for (int index = 1; index < length; index++)
                {
                    int value = values[start + index];
                    if (value < reference)
                    {
                        reference = value;
                    }

                    if (value > maximum)
                    {
                        maximum = value;
                    }
                }

                ulong maximumResidual = (ulong)((long)maximum - (long)reference);
                int width = maximumResidual == 0UL ? 0 : BitLengthOfNonNegative(maximumResidual);
                BitUtil.WriteUnsigned(output, unchecked((uint)reference), 32);
                BitUtil.WriteUnsigned(output, (ulong)width, 8);
                for (int index = 0; index < length; index++)
                {
                    ulong residual = (ulong)((long)values[start + index] - (long)reference);
                    BitUtil.WriteUnsigned(output, residual, width);
                }

                start += length;
            }
        }

        /// <summary>Reads signed 32-bit integers written by <see cref="WriteInts"/>.</summary>
        public static int[] ReadInts(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong countValue = BitUtil.ReadUnsigned(input, 32);
            ulong blockSizeValue = BitUtil.ReadUnsigned(input, 32);
            if (countValue > int.MaxValue || blockSizeValue > int.MaxValue)
            {
                throw new InvalidDataException("Invalid frame-of-reference header.");
            }

            int count = (int)countValue;
            int blockSize = (int)blockSizeValue;
            int[] values = new int[count];
            if (count == 0)
            {
                return values;
            }

            int actualBlockSize = blockSize == 0 ? count : blockSize;
            int start = 0;
            while (start < count)
            {
                int length = Math.Min(actualBlockSize, count - start);
                int reference = unchecked((int)(uint)BitUtil.ReadUnsigned(input, 32));
                ulong widthValue = BitUtil.ReadUnsigned(input, 8);
                if (widthValue > 32UL)
                {
                    throw new InvalidDataException("Invalid FOR bit width: " + widthValue);
                }

                int width = (int)widthValue;
                for (int index = 0; index < length; index++)
                {
                    ulong residual = width == 0 ? 0UL : BitUtil.ReadUnsigned(input, width);
                    values[start + index] = unchecked((int)(unchecked((uint)reference) + unchecked((uint)residual)));
                }

                start += length;
            }

            return values;
        }

        /// <summary>Writes signed 64-bit integers with per-block reference and minimum-width residuals.</summary>
        public static void WriteLongs(IBitOutputStream output, long[] values, int blockSize)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            BitUtil.WriteUnsigned(output, (ulong)values.Length, 32);
            BitUtil.WriteUnsigned(output, (ulong)Math.Max(0, blockSize), 32);
            if (values.Length == 0)
            {
                return;
            }

            int actualBlockSize = blockSize <= 0 ? values.Length : blockSize;
            int start = 0;
            while (start < values.Length)
            {
                int length = Math.Min(actualBlockSize, values.Length - start);
                long reference = values[start];
                long maximum = reference;
                for (int index = 1; index < length; index++)
                {
                    long value = values[start + index];
                    if (value < reference)
                    {
                        reference = value;
                    }

                    if (value > maximum)
                    {
                        maximum = value;
                    }
                }

                ulong maximumResidual = unchecked((ulong)maximum - (ulong)reference);
                int width = maximumResidual == 0UL ? 0 : BitLengthOfNonNegative(maximumResidual);
                if (width > MaximumLongResidualBits)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(values),
                        "FOR residual exceeds " + MaximumLongResidualBits + " bits.");
                }

                ulong referenceBits = unchecked((ulong)reference);
                Int64.WriteLongBits(output, new LongBits((uint)(referenceBits >> 32), (uint)referenceBits));
                BitUtil.WriteUnsigned(output, (ulong)width, 8);
                for (int index = 0; index < length; index++)
                {
                    ulong residual = unchecked((ulong)values[start + index] - (ulong)reference);
                    BitUtil.WriteUnsigned(output, residual, width);
                }

                start += length;
            }
        }

        /// <summary>Reads signed 64-bit integers written by <see cref="WriteLongs"/>.</summary>
        public static long[] ReadLongs(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong countValue = BitUtil.ReadUnsigned(input, 32);
            ulong blockSizeValue = BitUtil.ReadUnsigned(input, 32);
            if (countValue > int.MaxValue || blockSizeValue > int.MaxValue)
            {
                throw new InvalidDataException("Invalid frame-of-reference header.");
            }

            int count = (int)countValue;
            int blockSize = (int)blockSizeValue;
            long[] values = new long[count];
            if (count == 0)
            {
                return values;
            }

            int actualBlockSize = blockSize == 0 ? count : blockSize;
            int start = 0;
            while (start < count)
            {
                int length = Math.Min(actualBlockSize, count - start);
                LongBits referenceBits = Int64.ReadLongBits(input);
                long reference = unchecked((long)(((ulong)referenceBits.Hi << 32) | referenceBits.Lo));
                ulong widthValue = BitUtil.ReadUnsigned(input, 8);
                if (widthValue > MaximumLongResidualBits)
                {
                    throw new InvalidDataException("Invalid FOR bit width: " + widthValue);
                }

                int width = (int)widthValue;
                for (int index = 0; index < length; index++)
                {
                    ulong residual = width == 0 ? 0UL : BitUtil.ReadUnsigned(input, width);
                    decimal value = (decimal)reference + residual;
                    if (value > long.MaxValue || value < long.MinValue)
                    {
                        throw new InvalidDataException("FOR decoded value out of range.");
                    }

                    values[start + index] = (long)value;
                }

                start += length;
            }

            return values;
        }

        private static int BitLengthOfNonNegative(ulong value)
        {
            int bits = 0;
            ulong current = value;
            while (current > 0UL)
            {
                bits++;
                current >>= 1;
            }

            return bits;
        }
    }
}
