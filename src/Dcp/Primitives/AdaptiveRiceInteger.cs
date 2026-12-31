using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Adaptive Rice coded non-negative integer whose parameter k changes after each value.
    /// </summary>
    public sealed class AdaptiveRiceInteger : NonNegativeInteger<AdaptiveRiceInteger>
    {
        private const int QuotientLow = 0;
        private const int QuotientHigh = 7;
        private const int MaximumK = 60;

        /// <summary>Creates a zero value with the given parameter k in range 0-63.</summary>
        public AdaptiveRiceInteger(int parameter)
            : this(0UL, parameter)
        {
        }

        /// <summary>Creates an adaptive Rice integer with the given value and parameter k.</summary>
        public AdaptiveRiceInteger(ulong value, int parameter)
            : base(value)
        {
            ValidateParameter(parameter);
            Parameter = parameter;
            ulong quotient = value >> parameter;
            NextParameter = AdjustParameter(parameter, quotient);
        }

        /// <summary>The parameter used to encode this value.</summary>
        public int Parameter { get; }

        /// <summary>The adjusted parameter for the next value.</summary>
        public int NextParameter { get; }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get
            {
                ulong quotient = Value >> Parameter;
                return checked(EliasGammaInteger.SizeInBitsForValue(quotient) + Parameter);
            }
        }

        /// <inheritdoc />
        public override AdaptiveRiceInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int parameterUsed = Parameter;
            ulong quotient = new EliasGammaInteger().ReadFrom(input).Value;
            ulong decoded;
            if (parameterUsed == 0)
            {
                decoded = quotient;
            }
            else
            {
                ulong remainder = BitUtil.ReadUnsigned(input, parameterUsed);
                if (parameterUsed == 63)
                {
                    if (quotient != 0)
                    {
                        throw new InvalidDataException("Adaptive Rice decoded value out of range.");
                    }

                    decoded = remainder;
                }
                else
                {
                    ulong scale = 1UL << parameterUsed;
                    if (quotient > GolombUtil.MaximumValue / scale)
                    {
                        throw new InvalidDataException("Adaptive Rice decoded value out of range.");
                    }

                    decoded = (quotient * scale) + remainder;
                    if (decoded > GolombUtil.MaximumValue)
                    {
                        throw new InvalidDataException("Adaptive Rice decoded value out of range.");
                    }
                }
            }

            return new AdaptiveRiceInteger(decoded, parameterUsed);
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
                throw new ArgumentOutOfRangeException(nameof(parameter), "Adaptive Rice parameter k must be in range 0-63. k: " + parameter);
            }
        }

        private static int AdjustParameter(int parameter, ulong quotient)
        {
            if (quotient <= QuotientLow && parameter > 0)
            {
                return parameter - 1;
            }

            if (quotient >= QuotientHigh && parameter < MaximumK)
            {
                return parameter + 1;
            }

            return parameter;
        }
    }
}
