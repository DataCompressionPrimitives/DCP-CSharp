using System;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>
    /// Delta encoding transform and bit-stream serializer for sequences of signed integers.
    /// </summary>
    public static class DeltaCodec
    {
        /// <summary>Computes first differences from zero for a sequence of signed values.</summary>
        public static long[] Encode(long[] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            long[] deltas = new long[values.Length];
            long previous = 0;
            for (int index = 0; index < values.Length; index++)
            {
                deltas[index] = checked(values[index] - previous);
                previous = values[index];
            }

            return deltas;
        }

        /// <summary>Reconstructs values from first differences.</summary>
        public static long[] Decode(long[] deltas)
        {
            if (deltas == null)
            {
                throw new ArgumentNullException(nameof(deltas));
            }

            long[] values = new long[deltas.Length];
            long current = 0;
            for (int index = 0; index < deltas.Length; index++)
            {
                current = checked(current + deltas[index]);
                values[index] = current;
            }

            return values;
        }

        /// <summary>Writes the value count and sign-magnitude deltas using the supplied width.</summary>
        public static void WriteTo(IBitOutputStream output, long[] values, int deltaBits)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            ValidateDeltaBits(deltaBits);
            long[] deltas = Encode(values);
            BitUtil.WriteUnsigned(output, (ulong)values.Length, 32);
            for (int index = 0; index < deltas.Length; index++)
            {
                BitUtil.WriteSigned(output, deltas[index], deltaBits);
            }
        }

        /// <summary>Reads the value count and sign-magnitude deltas and reconstructs values.</summary>
        public static long[] ReadFrom(IBitInputStream input, int deltaBits)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ValidateDeltaBits(deltaBits);
            ulong countValue = BitUtil.ReadUnsigned(input, 32);
            if (countValue > int.MaxValue)
            {
                throw new System.IO.InvalidDataException("Delta count out of range. Count: " + countValue);
            }

            long[] deltas = new long[(int)countValue];
            for (int index = 0; index < deltas.Length; index++)
            {
                deltas[index] = BitUtil.ReadSigned(input, deltaBits);
            }

            return Decode(deltas);
        }

        private static void ValidateDeltaBits(int deltaBits)
        {
            if (deltaBits < 1 || deltaBits > 64)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaBits), "Delta width must be in range 1-64. Width: " + deltaBits);
            }
        }
    }
}
