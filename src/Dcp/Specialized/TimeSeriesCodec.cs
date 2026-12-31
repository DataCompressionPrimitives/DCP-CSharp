using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Specialized
{
    /// <summary>Time-series primitives: delta-of-delta timestamp transforms and Gorilla-style XOR double coding.</summary>
    public static class TimeSeriesCodec
    {
        /// <summary>Computes the first and second differences of a timestamp sequence.</summary>
        public static long[] DeltaOfDelta(long[] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            if (values.Length == 0)
            {
                return new long[0];
            }

            long[] result = new long[values.Length];
            result[0] = values[0];
            if (values.Length == 1)
            {
                return result;
            }

            unchecked
            {
                result[1] = values[1] - values[0];
                long previousDelta = result[1];
                for (int index = 2; index < values.Length; index++)
                {
                    long delta = values[index] - values[index - 1];
                    result[index] = delta - previousDelta;
                    previousDelta = delta;
                }
            }

            return result;
        }

        /// <summary>Integrates delta-of-delta values back into the original timestamp sequence.</summary>
        public static long[] InverseDeltaOfDelta(long[] deltaOfDelta)
        {
            if (deltaOfDelta == null)
            {
                throw new ArgumentNullException(nameof(deltaOfDelta));
            }

            if (deltaOfDelta.Length == 0)
            {
                return new long[0];
            }

            long[] values = new long[deltaOfDelta.Length];
            values[0] = deltaOfDelta[0];
            if (deltaOfDelta.Length == 1)
            {
                return values;
            }

            unchecked
            {
                long delta = deltaOfDelta[1];
                values[1] = values[0] + delta;
                for (int index = 2; index < deltaOfDelta.Length; index++)
                {
                    delta += deltaOfDelta[index];
                    values[index] = values[index - 1] + delta;
                }
            }

            return values;
        }

        /// <summary>Writes delta-of-delta timestamp values using a 32-bit count and 64-bit ZigZag fields.</summary>
        public static void WriteDeltaOfDelta(IBitOutputStream output, long[] values)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            long[] encoded = DeltaOfDelta(values);
            BitUtil.WriteUnsigned(output, (ulong)encoded.Length, 32);
            for (int index = 0; index < encoded.Length; index++)
            {
                ulong bits = ZigZagUtil.ZigZagEncode(encoded[index]);
                BitUtil.WriteUnsigned(output, bits, 64);
            }
        }

        /// <summary>Reads delta-of-delta timestamp values and reconstructs the original timestamps.</summary>
        public static long[] ReadDeltaOfDelta(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong countRaw = BitUtil.ReadUnsigned(input, 32);
            if (countRaw > 2147483647UL)
            {
                throw new InvalidDataException("Time-series count out of range: " + countRaw);
            }

            int count = (int)countRaw;
            long[] encoded = new long[count];
            for (int index = 0; index < count; index++)
            {
                ulong bits = BitUtil.ReadUnsigned(input, 64);
                encoded[index] = ZigZagUtil.ZigZagDecode(bits);
            }

            return InverseDeltaOfDelta(encoded);
        }

        /// <summary>Writes doubles using a Gorilla-style XOR-with-previous raw bit encoding.</summary>
        public static void WriteXorDoubles(IBitOutputStream output, double[] values)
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
            if (values.Length == 0)
            {
                return;
            }

            ulong previous = DoubleToRawBits(values[0]);
            BitUtil.WriteUnsigned(output, previous, 64);
            for (int index = 1; index < values.Length; index++)
            {
                ulong bits = DoubleToRawBits(values[index]);
                ulong xor = bits ^ previous;
                if (xor == 0UL)
                {
                    output.WriteBit(Bit.False);
                }
                else
                {
                    output.WriteBit(Bit.True);
                    int leading = LeadingZeros64(xor);
                    int trailing = TrailingZeros64(xor);
                    int meaningful = 64 - leading - trailing;
                    BitUtil.WriteUnsigned(output, (ulong)leading, 6);
                    BitUtil.WriteUnsigned(output, (ulong)(meaningful - 1), 6);
                    ulong shifted = xor >> trailing;
                    BitUtil.WriteUnsigned(output, shifted, meaningful);
                }

                previous = bits;
            }
        }

        /// <summary>Reads doubles encoded with the Gorilla-style XOR-with-previous format.</summary>
        public static double[] ReadXorDoubles(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong countRaw = BitUtil.ReadUnsigned(input, 32);
            if (countRaw > 2147483647UL)
            {
                throw new InvalidDataException("Time-series count out of range: " + countRaw);
            }

            int count = (int)countRaw;
            double[] values = new double[count];
            if (count == 0)
            {
                return values;
            }

            ulong previous = BitUtil.ReadUnsigned(input, 64);
            values[0] = DoubleFromRawBits(previous);
            for (int index = 1; index < count; index++)
            {
                ulong bits;
                if (!input.ReadBit().Value)
                {
                    bits = previous;
                }
                else
                {
                    int leading = (int)BitUtil.ReadUnsigned(input, 6);
                    int meaningful = (int)BitUtil.ReadUnsigned(input, 6) + 1;
                    int trailing = 64 - leading - meaningful;
                    if (trailing < 0 || meaningful < 1 || meaningful > 64)
                    {
                        throw new InvalidDataException("Invalid XOR double window.");
                    }

                    ulong payload = BitUtil.ReadUnsigned(input, meaningful);
                    ulong xor = trailing == 0 ? payload : unchecked(payload << trailing);
                    bits = previous ^ xor;
                }

                values[index] = DoubleFromRawBits(bits);
                previous = bits;
            }

            return values;
        }

        private static ulong DoubleToRawBits(double value)
        {
            return unchecked((ulong)BitConverter.DoubleToInt64Bits(value));
        }

        private static double DoubleFromRawBits(ulong bits)
        {
            return BitConverter.Int64BitsToDouble(unchecked((long)bits));
        }

        private static int LeadingZeros64(ulong value)
        {
            int count = 0;
            for (int bit = 63; bit >= 0; bit--)
            {
                if (((value >> bit) & 1UL) != 0)
                {
                    break;
                }

                count++;
            }

            return count;
        }

        private static int TrailingZeros64(ulong value)
        {
            if (value == 0UL)
            {
                return 64;
            }

            int count = 0;
            while ((value & 1UL) == 0UL)
            {
                count++;
                value >>= 1;
            }

            return count;
        }
    }
}
