using System;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Golomb coded non-negative integer with parameter m >= 1.
    /// </summary>
    public sealed class GolombInteger : NonNegativeInteger<GolombInteger>
    {
        /// <summary>Creates a Golomb integer with parameter m (default 1).</summary>
        public GolombInteger(ulong value, ulong parameter = 1)
            : base(value)
        {
            GolombUtil.ValidateParameter(parameter, nameof(parameter));
            Parameter = parameter;
        }

        /// <summary>The Golomb parameter m.</summary>
        public ulong Parameter { get; }

        /// <summary>Returns the encoded length of a value with the given parameter.</summary>
        public static int SizeInBitsForValue(ulong value, ulong parameter)
        {
            GolombUtil.ValidateValue(value);
            GolombUtil.ValidateParameter(parameter, nameof(parameter));
            ulong quotient = value / parameter;
            ulong remainder = value % parameter;
            ulong unarySize = checked(quotient + 1UL);
            ulong total = parameter == 1 ? unarySize : checked(unarySize + (ulong)GolombUtil.TruncatedBinarySizeInBits(remainder, parameter));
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
        public override GolombInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong quotient = new UnaryInteger().ReadFrom(input).Value;
            if (Parameter == 1)
            {
                return new GolombInteger(quotient, Parameter);
            }

            ulong remainder = GolombUtil.ReadTruncatedBinary(input, Parameter);
            return new GolombInteger(GolombUtil.CheckedCombine(quotient, Parameter, remainder), Parameter);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            ulong quotient = Value / Parameter;
            ulong remainder = Value % Parameter;
            new UnaryInteger(quotient).WriteTo(output);
            if (Parameter != 1)
            {
                GolombUtil.WriteTruncatedBinary(output, remainder, Parameter);
            }
        }
    }
}
