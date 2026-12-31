using System;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Unsigned 32-bit high and low words of a 64-bit value.</summary>
    public readonly struct LongBits : IEquatable<LongBits>
    {
        private readonly uint hi;
        private readonly uint lo;

        /// <summary>Creates a 64-bit value from its high and low 32-bit words.</summary>
        public LongBits(uint hi, uint lo)
        {
            this.hi = hi;
            this.lo = lo;
        }

        /// <summary>The unsigned high 32-bit word.</summary>
        public uint Hi
        {
            get { return hi; }
        }

        /// <summary>The unsigned low 32-bit word.</summary>
        public uint Lo
        {
            get { return lo; }
        }

        /// <inheritdoc />
        public bool Equals(LongBits other)
        {
            return hi == other.hi && lo == other.lo;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return obj is LongBits && Equals((LongBits)obj);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                return ((int)hi * 397) ^ (int)lo;
            }
        }

        /// <summary>Compares two long bit patterns for equality.</summary>
        public static bool operator ==(LongBits left, LongBits right)
        {
            return left.Equals(right);
        }

        /// <summary>Compares two long bit patterns for inequality.</summary>
        public static bool operator !=(LongBits left, LongBits right)
        {
            return !left.Equals(right);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return "hi=" + hi + ", lo=" + lo;
        }
    }

    /// <summary>
    /// Fixed-width 32-bit and 64-bit helpers matching the JavaScript reference bit patterns.
    /// </summary>
    public static class Int64
    {
        private const double MaximumSafeInteger = 9007199254740991.0;
        private const double TwoToThe32 = 4294967296.0;

        /// <summary>Returns raw IEEE-754 double bits as high and low 32-bit words.</summary>
        public static LongBits DoubleToRawWords(double value)
        {
            ulong raw = unchecked((ulong)BitConverter.DoubleToInt64Bits(value));
            return new LongBits((uint)(raw >> 32), (uint)raw);
        }

        /// <summary>Creates a double from raw IEEE-754 high and low 32-bit words.</summary>
        public static double DoubleFromRawWords(uint hi, uint lo)
        {
            ulong raw = ((ulong)hi << 32) | lo;
            return BitConverter.Int64BitsToDouble(unchecked((long)raw));
        }

        /// <summary>Creates a double from a raw 64-bit word pair.</summary>
        public static double DoubleFromRawWords(LongBits bits)
        {
            return DoubleFromRawWords(bits.Hi, bits.Lo);
        }

        /// <summary>Returns raw IEEE-754 float bits as an unsigned 32-bit integer.</summary>
        public static uint FloatToRaw32(float value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            if (BitConverter.IsLittleEndian)
            {
                return (uint)(bytes[0] | (bytes[1] << 8) | (bytes[2] << 16) | (bytes[3] << 24));
            }

            return (uint)((bytes[0] << 24) | (bytes[1] << 16) | (bytes[2] << 8) | bytes[3]);
        }

        /// <summary>Creates a float value from raw unsigned 32-bit IEEE-754 bits.</summary>
        public static float FloatFromRaw32(uint raw)
        {
            byte[] bytes = new byte[4];
            if (BitConverter.IsLittleEndian)
            {
                bytes[0] = (byte)(raw & 0xffU);
                bytes[1] = (byte)((raw >> 8) & 0xffU);
                bytes[2] = (byte)((raw >> 16) & 0xffU);
                bytes[3] = (byte)((raw >> 24) & 0xffU);
            }
            else
            {
                bytes[0] = (byte)((raw >> 24) & 0xffU);
                bytes[1] = (byte)((raw >> 16) & 0xffU);
                bytes[2] = (byte)((raw >> 8) & 0xffU);
                bytes[3] = (byte)(raw & 0xffU);
            }

            return BitConverter.ToSingle(bytes, 0);
        }

        /// <summary>Rounds a value to the nearest IEEE-754 single-precision value.</summary>
        public static float NormalizeFloat(float value)
        {
            return FloatFromRaw32(FloatToRaw32(value));
        }

        /// <summary>Converts a safe integer into its 64-bit two's-complement representation.</summary>
        public static LongBits LongFromSafeInteger(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) ||
                Math.Floor(value) != value || Math.Abs(value) > MaximumSafeInteger)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value must be a safe integer. Value: " + value);
            }

            if (value >= 0.0)
            {
                uint hi = (uint)Math.Floor(value / TwoToThe32);
                uint lo = (uint)(value % TwoToThe32);
                return new LongBits(hi, lo);
            }

            double magnitude = -value;
            uint magnitudeLo = (uint)(magnitude % TwoToThe32);
            uint magnitudeHi = (uint)Math.Floor(magnitude / TwoToThe32);
            return NegateWords(magnitudeHi, magnitudeLo);
        }

        /// <summary>Converts a 64-bit two's-complement value into a number.</summary>
        public static double LongBitsToNumber(LongBits bits)
        {
            uint hi = bits.Hi;
            uint lo = bits.Lo;
            double signedHi = hi >= 2147483648U ? hi - TwoToThe32 : hi;
            return signedHi * TwoToThe32 + lo;
        }

        /// <summary>Converts an integer-valued double into exact 64-bit two's-complement bits.</summary>
        public static LongBits IntegerDoubleToLongBits(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value must be finite. Value: " + value);
            }

            if (value == 0.0)
            {
                return new LongBits(0U, 0U);
            }

            bool negative = value < 0.0;
            double magnitude = Math.Abs(value);
            ulong raw = unchecked((ulong)BitConverter.DoubleToInt64Bits(magnitude));
            uint rawHi = (uint)(raw >> 32);
            uint rawLo = (uint)raw;
            int exponentBits = (int)((rawHi >> 20) & 0x7ffU);
            if (exponentBits == 0)
            {
                return new LongBits(0U, 0U);
            }

            int exponent = exponentBits - 1023;
            double fractionHigh = rawHi & 0xfffffU;
            double fraction = fractionHigh * TwoToThe32 + rawLo;
            double significand = 4503599627370496.0 + fraction;
            double magnitudeHi;
            double magnitudeLo;
            if (exponent >= 52)
            {
                int shift = exponent - 52;
                double significandLo = significand % TwoToThe32;
                double significandHi = Math.Floor(significand / TwoToThe32);
                double factor = Math.Pow(2.0, shift);
                double lowProduct = significandLo * factor;
                magnitudeLo = lowProduct % TwoToThe32;
                double carry = Math.Floor(lowProduct / TwoToThe32);
                magnitudeHi = (significandHi * factor + carry) % TwoToThe32;
            }
            else
            {
                int shift = 52 - exponent;
                double rounded = significand / Math.Pow(2.0, shift);
                magnitudeLo = rounded % TwoToThe32;
                magnitudeHi = Math.Floor(rounded / TwoToThe32);
            }

            uint hi = unchecked((uint)magnitudeHi);
            uint lo = unchecked((uint)magnitudeLo);
            if (!negative)
            {
                return new LongBits(hi, lo);
            }

            return NegateWords(hi, lo);
        }

        /// <summary>Applies 64-bit ZigZag encoding to a raw 64-bit value.</summary>
        public static LongBits ZigzagEncodeLongBits(LongBits bits)
        {
            uint hi = bits.Hi;
            uint lo = bits.Lo;
            uint shiftedLo = lo << 1;
            uint shiftedHi = (hi << 1) | (lo >> 31);
            uint mask = (hi & 0x80000000U) != 0U ? 0xffffffffU : 0U;
            return new LongBits(shiftedHi ^ mask, shiftedLo ^ mask);
        }

        /// <summary>Applies 64-bit ZigZag decoding to a raw 64-bit value.</summary>
        public static LongBits ZigzagDecodeLongBits(LongBits bits)
        {
            uint hi = bits.Hi;
            uint lo = bits.Lo;
            uint shiftedHi = hi >> 1;
            uint shiftedLo = (lo >> 1) | ((hi & 1U) << 31);
            uint mask = (lo & 1U) != 0U ? 0xffffffffU : 0U;
            return new LongBits(shiftedHi ^ mask, shiftedLo ^ mask);
        }

        /// <summary>Writes raw 64 bits (high word then low word) to the output stream.</summary>
        public static void WriteLongBits(IBitOutputStream output, LongBits bits)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            BitUtil.WriteUnsigned(output, bits.Hi, 32);
            BitUtil.WriteUnsigned(output, bits.Lo, 32);
        }

        /// <summary>Reads raw 64 bits (high word then low word) from the input stream.</summary>
        public static LongBits ReadLongBits(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            uint hi = (uint)BitUtil.ReadUnsigned(input, 32);
            uint lo = (uint)BitUtil.ReadUnsigned(input, 32);
            return new LongBits(hi, lo);
        }

        /// <summary>Writes an unsigned 32-bit value exactly.</summary>
        public static void WriteUint32Bits(IBitOutputStream output, uint value)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            BitUtil.WriteUnsigned(output, value, 32);
        }

        /// <summary>Reads an unsigned 32-bit value exactly.</summary>
        public static uint ReadUint32Bits(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            return (uint)BitUtil.ReadUnsigned(input, 32);
        }

        /// <summary>Reports whether two doubles have identical raw IEEE-754 bits.</summary>
        public static bool DoubleBitsEqual(double first, double second)
        {
            LongBits firstBits = DoubleToRawWords(first);
            LongBits secondBits = DoubleToRawWords(second);
            return firstBits.Hi == secondBits.Hi && firstBits.Lo == secondBits.Lo;
        }

        private static LongBits NegateWords(uint hi, uint lo)
        {
            uint shiftedLo = unchecked(0U - lo);
            uint carry = lo == 0U ? 1U : 0U;
            uint shiftedHi = unchecked(4294967295U - hi + carry);
            return new LongBits(shiftedHi, shiftedLo);
        }
    }
}
