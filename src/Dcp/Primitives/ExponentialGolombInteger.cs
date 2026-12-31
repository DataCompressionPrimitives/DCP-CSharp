using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Exponential-Golomb coded non-negative integer with order k in range 0-63.
    /// </summary>
    public sealed class ExponentialGolombInteger : NonNegativeInteger<ExponentialGolombInteger>
    {
        /// <summary>Creates an Exponential-Golomb integer with order k (default 0).</summary>
        public ExponentialGolombInteger(ulong value, int parameter = 0)
            : base(value)
        {
            ValidateParameter(parameter);
            Parameter = parameter;
        }

        /// <summary>The Exponential-Golomb order k.</summary>
        public int Parameter { get; }

        /// <summary>Returns the encoded length of a value with the given order.</summary>
        public static int SizeInBitsForValue(ulong value, int parameter)
        {
            GolombUtil.ValidateValue(value);
            ValidateParameter(parameter);
            ulong quotient = value >> parameter;
            return checked(EliasGammaInteger.SizeInBitsForValue(quotient) + parameter);
        }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get { return SizeInBitsForValue(Value, Parameter); }
        }

        /// <inheritdoc />
        public override ExponentialGolombInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong quotient = new EliasGammaInteger().ReadFrom(input).Value;
            if (Parameter == 0)
            {
                return new ExponentialGolombInteger(quotient, Parameter);
            }

            ulong remainder = BitUtil.ReadUnsigned(input, Parameter);
            if (Parameter == 63)
            {
                if (quotient != 0)
                {
                    throw new InvalidDataException("Exponential-Golomb decoded value out of range.");
                }

                return new ExponentialGolombInteger(remainder, Parameter);
            }

            ulong scale = 1UL << Parameter;
            if (quotient > GolombUtil.MaximumValue / scale)
            {
                throw new InvalidDataException("Exponential-Golomb decoded value out of range.");
            }

            ulong decoded = (quotient * scale) + remainder;
            if (decoded > GolombUtil.MaximumValue)
            {
                throw new InvalidDataException("Exponential-Golomb decoded value out of range.");
            }

            return new ExponentialGolombInteger(decoded, Parameter);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            GolombUtil.WriteGammaWithRawRemainder(output, Value, Parameter);
        }

        private static void ValidateParameter(int parameter)
        {
            if (parameter < 0 || parameter > 63)
            {
                throw new ArgumentOutOfRangeException(nameof(parameter), "Exponential-Golomb order k must be in range 0-63. k: " + parameter);
            }
        }
    }
}
