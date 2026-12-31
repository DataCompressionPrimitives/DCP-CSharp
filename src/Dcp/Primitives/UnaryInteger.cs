using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Unary-coded non-negative integer: n one-bits followed by a terminating zero bit.
    /// </summary>
    public sealed class UnaryInteger : NonNegativeInteger<UnaryInteger>
    {
        /// <summary>Upper bound guarding against accidental multi-gigabit unary expansion.</summary>
        public const int MaximumReasonableValue = DcpConstants.MaximumUnaryValue;

        /// <summary>Creates a unary integer with the given value (default zero).</summary>
        public UnaryInteger(ulong value = 0)
            : base(Validate(value))
        {
        }

        /// <summary>The encoded length in bits (value + 1).</summary>
        public override int SizeInBits
        {
            get { return checked((int)Value + 1); }
        }

        /// <inheritdoc />
        public override UnaryInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong count = 0;
            while (input.ReadBit().Value)
            {
                count++;
                if (count > MaximumReasonableValue)
                {
                    throw new InvalidDataException("Unary value exceeds reasonable limit " + MaximumReasonableValue + ".");
                }
            }

            return new UnaryInteger(count);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            for (ulong index = 0; index < Value; index++)
            {
                output.WriteBit(Bit.True);
            }

            output.WriteBit(Bit.False);
        }

        private static ulong Validate(ulong value)
        {
            GolombUtil.ValidateValue(value);
            if (value > MaximumReasonableValue)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Unary value exceeds reasonable limit " + MaximumReasonableValue + ". Value: " + value);
            }

            return value;
        }
    }
}
