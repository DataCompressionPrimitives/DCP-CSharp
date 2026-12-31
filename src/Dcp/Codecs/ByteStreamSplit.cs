using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>
    /// Byte Stream Split (Parquet/Arrow style) for IEEE-754 32-bit and 64-bit values.
    /// </summary>
    public static class ByteStreamSplit
    {
        /// <summary>Writes floats lane by lane into four byte streams.</summary>
        public static void WriteFloats(IBitOutputStream output, float[] values)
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
            for (int lane = 0; lane < 4; lane++)
            {
                int shift = lane * 8;
                for (int index = 0; index < values.Length; index++)
                {
                    uint raw = Int64.FloatToRaw32(values[index]);
                    output.WriteByte((byte)((raw >> shift) & 0xffU));
                }
            }
        }

        /// <summary>Reads floats from four lane-separated byte streams.</summary>
        public static float[] ReadFloats(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong countValue = BitUtil.ReadUnsigned(input, 32);
            if (countValue > int.MaxValue)
            {
                throw new InvalidDataException("Invalid byte-stream-split count.");
            }

            int count = (int)countValue;
            uint[] rawBits = new uint[count];
            for (int lane = 0; lane < 4; lane++)
            {
                int shift = lane * 8;
                for (int index = 0; index < count; index++)
                {
                    uint byteValue = input.ReadByte();
                    rawBits[index] |= byteValue << shift;
                }
            }

            float[] values = new float[count];
            for (int index = 0; index < count; index++)
            {
                values[index] = Int64.FloatFromRaw32(rawBits[index]);
            }

            return values;
        }

        /// <summary>Writes doubles lane by lane into eight byte streams.</summary>
        public static void WriteDoubles(IBitOutputStream output, double[] values)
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
            for (int lane = 0; lane < 8; lane++)
            {
                int shift = (lane & 3) * 8;
                for (int index = 0; index < values.Length; index++)
                {
                    LongBits words = Int64.DoubleToRawWords(values[index]);
                    uint word = lane < 4 ? words.Lo : words.Hi;
                    output.WriteByte((byte)((word >> shift) & 0xffU));
                }
            }
        }

        /// <summary>Reads doubles from eight lane-separated byte streams.</summary>
        public static double[] ReadDoubles(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong countValue = BitUtil.ReadUnsigned(input, 32);
            if (countValue > int.MaxValue)
            {
                throw new InvalidDataException("Invalid byte-stream-split count.");
            }

            int count = (int)countValue;
            uint[] lows = new uint[count];
            uint[] highs = new uint[count];
            for (int lane = 0; lane < 8; lane++)
            {
                int shift = (lane & 3) * 8;
                for (int index = 0; index < count; index++)
                {
                    uint byteValue = input.ReadByte();
                    if (lane < 4)
                    {
                        lows[index] |= byteValue << shift;
                    }
                    else
                    {
                        highs[index] |= byteValue << shift;
                    }
                }
            }

            double[] values = new double[count];
            for (int index = 0; index < count; index++)
            {
                values[index] = Int64.DoubleFromRawWords(highs[index], lows[index]);
            }

            return values;
        }
    }
}
