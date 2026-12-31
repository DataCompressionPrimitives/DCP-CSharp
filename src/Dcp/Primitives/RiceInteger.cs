using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Rice coded non-negative integer with parameter k in range 0-63.
    /// </summary>
    public sealed class RiceInteger : NonNegativeInteger<RiceInteger>
    {
        /// <summary>Creates a Rice integer with parameter k (default 0).</summary>
        public RiceInteger(ulong value, int parameter = 0)
            : base(value)
        {
            ValidateParameter(parameter);
            Parameter = parameter;
        }

        /// <summary>The Rice parameter k.</summary>
        public int Parameter { get; }

        /// <summary>Returns the encoded length of a value with the given parameter.</summary>
        public static int SizeInBitsForValue(ulong value, int parameter)
        {
            GolombUtil.ValidateValue(value);
            ValidateParameter(parameter);
            ulong quotient = value >> parameter;
            ulong total = checked(quotient + 1UL + (ulong)parameter);
            if (total > int.MaxValue)
            {
                throw new OverflowException("Encoded size exceeds Int32 range.");
            }

            return (int)total;
        }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get { return SizeInBitsForValue(Value, Parameter); }
        }

        /// <inheritdoc />
        public override RiceInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong quotient = new UnaryInteger().ReadFrom(input).Value;
            if (Parameter == 0)
            {
                return new RiceInteger(quotient, Parameter);
            }

            ulong remainder = BitUtil.ReadUnsigned(input, Parameter);
            ulong scale = 1UL << Parameter;
            if (quotient > GolombUtil.MaximumValue / scale)
            {
                throw new InvalidDataException("Rice decoded value out of range.");
            }

            ulong decoded = (quotient * scale) + remainder;
            if (decoded > GolombUtil.MaximumValue)
            {
                throw new InvalidDataException("Rice decoded value out of range.");
            }

            return new RiceInteger(decoded, Parameter);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            ulong quotient = Value >> Parameter;
            new UnaryInteger(quotient).WriteTo(output);
            if (Parameter > 0)
            {
                BitUtil.WriteUnsigned(output, Value & BitUtil.MaximumValue(Parameter), Parameter);
            }
        }

        private static void ValidateParameter(int parameter)
        {
            if (parameter < 0 || parameter > 63)
            {
                throw new ArgumentOutOfRangeException(nameof(parameter), "Rice parameter k must be in range 0-63. k: " + parameter);
            }
        }
    }
}
