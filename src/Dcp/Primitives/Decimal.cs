using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>IEEE-style floating point format descriptor.</summary>
    public sealed class DecimalFormat
    {
        /// <summary>Creates a format descriptor.</summary>
        public DecimalFormat(string name, int signBits, int exponentBits, int mantissaBits)
        {
            Name = name;
            SignBits = signBits;
            ExponentBits = exponentBits;
            MantissaBits = mantissaBits;
            ExponentBias = (1L << (exponentBits - 1)) - 1L;
        }

        /// <summary>IEEE 754 binary16 format.</summary>
        public static readonly DecimalFormat Ieee754Half16 = new DecimalFormat("IEEE_754_HALF_16", 1, 5, 10);

        /// <summary>BFloat16 format.</summary>
        public static readonly DecimalFormat Bfloat16 = new DecimalFormat("BFLOAT_16", 1, 8, 7);

        /// <summary>IEEE 754 binary32 format.</summary>
        public static readonly DecimalFormat Ieee754Float32 = new DecimalFormat("IEEE_754_FLOAT_32", 1, 8, 23);

        /// <summary>IEEE 754 binary64 format.</summary>
        public static readonly DecimalFormat Ieee754Double64 = new DecimalFormat("IEEE_754_DOUBLE_64", 1, 11, 52);

        /// <summary>IEEE 754 binary128 format.</summary>
        public static readonly DecimalFormat Ieee754Quadruple128 = new DecimalFormat("IEEE_754_QUADRUPLE_128", 1, 15, 112);

        /// <summary>IEEE 754 binary256 format.</summary>
        public static readonly DecimalFormat Ieee754Octuple256 = new DecimalFormat("IEEE_754_OCTUPLE_256", 1, 19, 236);

        /// <summary>The format name.</summary>
        public string Name { get; }

        /// <summary>The number of sign bits.</summary>
        public int SignBits { get; }

        /// <summary>The number of exponent bits.</summary>
        public int ExponentBits { get; }

        /// <summary>The number of mantissa bits.</summary>
        public int MantissaBits { get; }

        /// <summary>The exponent bias.</summary>
        public long ExponentBias { get; }

        /// <inheritdoc />
        public override string ToString()
        {
            return Name + " SignBits: " + SignBits + " ExponentBits: " + ExponentBits + ", MantissaBits: " + MantissaBits;
        }
    }

    /// <summary>Raw sign/exponent/mantissa representation of a decimal format.</summary>
    public sealed class DecimalIntegral
    {
        /// <summary>Creates a zero double-format value.</summary>
        public DecimalIntegral()
            : this(false, 0, new BigUnsignedInteger(52), DecimalFormat.Ieee754Double64)
        {
        }

        /// <summary>Creates raw decimal fields.</summary>
        public DecimalIntegral(bool isNegative, ulong exponentValue, BigUnsignedInteger mantissaValue, DecimalFormat format)
        {
            IsNegative = isNegative;
            ExponentValue = exponentValue;
            MantissaValue = mantissaValue;
            Format = format;
        }

        /// <summary>Creates fields from a double value.</summary>
        public static DecimalIntegral FromDouble(double value)
        {
            ulong bits = unchecked((ulong)BitConverter.DoubleToInt64Bits(value));
            bool negative = (bits >> 63) != 0;
            ulong exponent = (bits >> 52) & 0x7ffUL;
            BigUnsignedInteger mantissa = new BigUnsignedInteger(bits & 0xfffffffffffffUL, 52);
            return new DecimalIntegral(negative, exponent, mantissa, DecimalFormat.Ieee754Double64);
        }

        /// <summary>Creates fields from a float value.</summary>
        public static DecimalIntegral FromFloat(float value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            uint raw = BitConverter.ToUInt32(bytes, 0);
            bool negative = (raw >> 31) != 0;
            ulong exponent = (raw >> 23) & 0xffUL;
            BigUnsignedInteger mantissa = new BigUnsignedInteger(raw & 0x7fffffU, 23);
            return new DecimalIntegral(negative, exponent, mantissa, DecimalFormat.Ieee754Float32);
        }

        /// <summary>Whether the value is negative.</summary>
        public bool IsNegative { get; }

        /// <summary>The raw exponent bits.</summary>
        public ulong ExponentValue { get; }

        /// <summary>The raw mantissa bits.</summary>
        public BigUnsignedInteger MantissaValue { get; }

        /// <summary>The format descriptor.</summary>
        public DecimalFormat Format { get; }

        /// <inheritdoc />
        public override string ToString()
        {
            return "Sign: " + (IsNegative ? "-" : "+") + " Exponent: " + ExponentValue + " Mantissa: " + MantissaValue + " Format: " + Format;
        }
    }

    /// <summary>IEEE-754 floating-point bit-stream primitive with explicit formats.</summary>
    public sealed class Decimal : IBitStreamSerializable<Decimal>
    {
        private readonly DecimalIntegral integral;

        /// <summary>Creates zero in double format.</summary>
        public Decimal()
            : this(0.0)
        {
        }

        /// <summary>Creates a value from a double.</summary>
        public Decimal(double value)
        {
            integral = DecimalIntegral.FromDouble(value);
        }

        /// <summary>Creates a value from raw decimal fields.</summary>
        public Decimal(DecimalIntegral integral)
        {
            if (integral == null)
            {
                throw new ArgumentNullException(nameof(integral));
            }

            this.integral = integral;
        }

        /// <summary>The format descriptor.</summary>
        public DecimalFormat Format
        {
            get { return integral.Format; }
        }

        /// <summary>The raw decimal fields.</summary>
        public DecimalIntegral Integral
        {
            get { return integral; }
        }

        /// <summary>Returns the decoded value as a double.</summary>
        public double DoubleValue()
        {
            if (integral.Format == DecimalFormat.Ieee754Double64)
            {
                ulong mantissa = integral.MantissaValue.ToUInt64();
                ulong bits = (integral.IsNegative ? 1UL << 63 : 0UL) | (integral.ExponentValue << 52) | mantissa;
                return BitConverter.Int64BitsToDouble(unchecked((long)bits));
            }

            if (integral.Format == DecimalFormat.Ieee754Float32)
            {
                uint mantissa = (uint)integral.MantissaValue.ToUInt64();
                uint bits = (integral.IsNegative ? 1U << 31 : 0U) | ((uint)integral.ExponentValue << 23) | mantissa;
                return BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
            }

            if (integral.Format == DecimalFormat.Ieee754Half16)
            {
                return HalfToDouble(integral.IsNegative, integral.ExponentValue, integral.MantissaValue.ToUInt64(), 1024.0, 15, -14, 31);
            }

            if (integral.Format == DecimalFormat.Bfloat16)
            {
                return HalfToDouble(integral.IsNegative, integral.ExponentValue, integral.MantissaValue.ToUInt64(), 128.0, 127, -126, 255);
            }

            throw new InvalidOperationException("Decoded decimal format does not have a double value.");
        }

        /// <inheritdoc />
        public Decimal ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            DecimalFormat format = integral.Format;
            bool negative = input.ReadBit().Value;
            ulong exponent = BitUtil.ReadUnsigned(input, format.ExponentBits);
            BigUnsignedInteger mantissa;
            if (format.MantissaBits <= 64)
            {
                mantissa = new BigUnsignedInteger(BitUtil.ReadUnsigned(input, format.MantissaBits), format.MantissaBits);
            }
            else
            {
                mantissa = new BigUnsignedInteger(format.MantissaBits).ReadFrom(input);
            }

            return new Decimal(new DecimalIntegral(negative, exponent, mantissa, format));
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            DecimalFormat format = integral.Format;
            output.WriteBit(integral.IsNegative ? Bit.True : Bit.False);
            BitUtil.WriteUnsigned(output, integral.ExponentValue, format.ExponentBits);
            if (format.MantissaBits <= 64)
            {
                BitUtil.WriteUnsigned(output, integral.MantissaValue.ToUInt64(), format.MantissaBits);
            }
            else
            {
                integral.MantissaValue.WriteTo(output);
            }
        }

        /// <inheritdoc />
        public override string ToString()
        {
            try
            {
                return DoubleValue().ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (InvalidOperationException)
            {
                return integral.ToString();
            }
        }

        private static double HalfToDouble(bool negative, ulong exponent, ulong mantissa, double scale, int normalBias, int subnormalPower, int infinityExponent)
        {
            double value;
            if (exponent == 0)
            {
                value = mantissa == 0 ? 0.0 : (mantissa / scale) * Math.Pow(2.0, subnormalPower);
            }
            else if (exponent == (ulong)infinityExponent)
            {
                value = mantissa == 0 ? double.PositiveInfinity : double.NaN;
            }
            else
            {
                value = (1.0 + (mantissa / scale)) * Math.Pow(2.0, (double)exponent - normalBias);
            }

            return negative ? -value : value;
        }
    }
}
