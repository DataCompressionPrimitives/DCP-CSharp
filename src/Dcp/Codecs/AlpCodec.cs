using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>
    /// Educational Adaptive Lossless floating-Point (ALP) codec using an adaptive decimal
    /// exponent with raw IEEE-754 bit fallback.
    /// </summary>
    public static class AlpCodec
    {
        private const int MaximumDecimalExponent = 18;

        /// <summary>Writes doubles using an adaptive decimal exponent with raw-bit fallback.</summary>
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

            int exponent = ChooseExponentDoubles(values);
            double scale = Math.Pow(10.0, exponent);
            BitUtil.WriteUnsigned(output, (ulong)values.Length, 32);
            BitUtil.WriteUnsigned(output, (ulong)exponent, 8);
            for (int index = 0; index < values.Length; index++)
            {
                double value = values[index];
                bool fits = FitsDouble(value, scale);
                output.WriteBit(fits ? Bit.True : Bit.False);
                if (fits)
                {
                    double rawRounded = JsRound(value * scale);
                    double rounded = rawRounded == 0.0 ? 0.0 : rawRounded;
                    LongBits zigzag = Int64.ZigzagEncodeLongBits(Int64.IntegerDoubleToLongBits(rounded));
                    Int64.WriteLongBits(output, zigzag);
                }
                else
                {
                    Int64.WriteLongBits(output, Int64.DoubleToRawWords(value));
                }
            }
        }

        /// <summary>Reads doubles written by <see cref="WriteDoubles"/>.</summary>
        public static double[] ReadDoubles(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong countValue = BitUtil.ReadUnsigned(input, 32);
            if (countValue > int.MaxValue)
            {
                throw new InvalidDataException("Invalid ALP count.");
            }

            ulong exponentValue = BitUtil.ReadUnsigned(input, 8);
            if (exponentValue > MaximumDecimalExponent)
            {
                throw new InvalidDataException("ALP exponent out of range: " + exponentValue);
            }

            double scale = Math.Pow(10.0, (int)exponentValue);
            int count = (int)countValue;
            double[] values = new double[count];
            for (int index = 0; index < count; index++)
            {
                if (input.ReadBit().Value)
                {
                    LongBits scaled = Int64.ZigzagDecodeLongBits(Int64.ReadLongBits(input));
                    values[index] = Int64.LongBitsToNumber(scaled) / scale;
                }
                else
                {
                    LongBits raw = Int64.ReadLongBits(input);
                    values[index] = Int64.DoubleFromRawWords(raw.Hi, raw.Lo);
                }
            }

            return values;
        }

        /// <summary>Writes floats using an adaptive decimal exponent with raw-bit fallback.</summary>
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

            int exponent = ChooseExponentFloats(values);
            double scale = Math.Pow(10.0, exponent);
            BitUtil.WriteUnsigned(output, (ulong)values.Length, 32);
            BitUtil.WriteUnsigned(output, (ulong)exponent, 8);
            for (int index = 0; index < values.Length; index++)
            {
                float value = Int64.NormalizeFloat(values[index]);
                bool fits = FitsFloat(value, scale);
                output.WriteBit(fits ? Bit.True : Bit.False);
                if (fits)
                {
                    double rawRounded = JsRound((double)value * scale);
                    double rounded = rawRounded == 0.0 ? 0.0 : rawRounded;
                    LongBits zigzag = Int64.ZigzagEncodeLongBits(Int64.IntegerDoubleToLongBits(rounded));
                    Int64.WriteLongBits(output, zigzag);
                }
                else
                {
                    Int64.WriteUint32Bits(output, Int64.FloatToRaw32(value));
                }
            }
        }

        /// <summary>Reads floats written by <see cref="WriteFloats"/>.</summary>
        public static float[] ReadFloats(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong countValue = BitUtil.ReadUnsigned(input, 32);
            if (countValue > int.MaxValue)
            {
                throw new InvalidDataException("Invalid ALP count.");
            }

            ulong exponentValue = BitUtil.ReadUnsigned(input, 8);
            if (exponentValue > MaximumDecimalExponent)
            {
                throw new InvalidDataException("ALP exponent out of range: " + exponentValue);
            }

            double scale = Math.Pow(10.0, (int)exponentValue);
            int count = (int)countValue;
            float[] values = new float[count];
            for (int index = 0; index < count; index++)
            {
                if (input.ReadBit().Value)
                {
                    LongBits scaled = Int64.ZigzagDecodeLongBits(Int64.ReadLongBits(input));
                    double value = Int64.LongBitsToNumber(scaled) / scale;
                    values[index] = Int64.FloatFromRaw32(Int64.FloatToRaw32((float)value));
                }
                else
                {
                    values[index] = Int64.FloatFromRaw32(Int64.ReadUint32Bits(input));
                }
            }

            return values;
        }

        private static int ChooseExponentDoubles(double[] values)
        {
            int bestExponent = 0;
            int bestFits = -1;
            for (int exponent = 0; exponent <= MaximumDecimalExponent; exponent++)
            {
                double scale = Math.Pow(10.0, exponent);
                int fits = 0;
                for (int index = 0; index < values.Length; index++)
                {
                    if (FitsDouble(values[index], scale))
                    {
                        fits++;
                    }
                }

                if (fits > bestFits)
                {
                    bestFits = fits;
                    bestExponent = exponent;
                }
            }

            return bestExponent;
        }

        private static int ChooseExponentFloats(float[] values)
        {
            float[] normalized = new float[values.Length];
            for (int index = 0; index < values.Length; index++)
            {
                normalized[index] = Int64.NormalizeFloat(values[index]);
            }

            int bestExponent = 0;
            int bestFits = -1;
            for (int exponent = 0; exponent <= MaximumDecimalExponent; exponent++)
            {
                double scale = Math.Pow(10.0, exponent);
                int fits = 0;
                for (int index = 0; index < normalized.Length; index++)
                {
                    if (FitsFloat(normalized[index], scale))
                    {
                        fits++;
                    }
                }

                if (fits > bestFits)
                {
                    bestFits = fits;
                    bestExponent = exponent;
                }
            }

            return bestExponent;
        }

        private static bool FitsDouble(double value, double scale)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return false;
            }

            double scaled = value * scale;
            if (double.IsNaN(scaled) || double.IsInfinity(scaled) || Math.Abs(scaled) >= 9.0e18)
            {
                return false;
            }

            double rawRounded = JsRound(scaled);
            double rounded = rawRounded == 0.0 ? 0.0 : rawRounded;
            return Int64.DoubleBitsEqual(rounded / scale, value);
        }

        private static bool FitsFloat(float value, double scale)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return false;
            }

            double scaled = (double)value * scale;
            if (double.IsNaN(scaled) || double.IsInfinity(scaled) || Math.Abs(scaled) >= 9.0e18)
            {
                return false;
            }

            double rawRounded = JsRound(scaled);
            double rounded = rawRounded == 0.0 ? 0.0 : rawRounded;
            return Int64.FloatToRaw32((float)(rounded / scale)) == Int64.FloatToRaw32(value);
        }

        private static double JsRound(double value)
        {
            return Math.Floor(value + 0.5);
        }
    }
}
