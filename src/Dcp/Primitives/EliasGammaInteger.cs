using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Elias Gamma coded non-negative integer; value v is encoded as gamma of v + 1.
    /// </summary>
    public sealed class EliasGammaInteger : NonNegativeInteger<EliasGammaInteger>
    {
        /// <summary>Creates an Elias Gamma integer (default zero).</summary>
        public EliasGammaInteger(ulong value = 0)
            : base(value)
        {
        }

        /// <summary>Returns the encoded length of a value in bits.</summary>
        public static int SizeInBitsForValue(ulong value)
        {
            GolombUtil.ValidateValue(value);
            ulong shifted = value + 1UL;
            int bitLength = GolombUtil.BitLength(shifted);
            return checked(((bitLength - 1) * 2) + 1);
        }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get { return SizeInBitsForValue(Value); }
        }

        /// <inheritdoc />
        public override EliasGammaInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int leadingZeroBits = 0;
            while (!input.ReadBit().Value)
            {
                leadingZeroBits++;
                if (leadingZeroBits > 63)
                {
                    throw new InvalidDataException("Elias Gamma value out of range.");
                }
            }

            ulong shifted;
            if (leadingZeroBits == 63)
            {
                ulong remaining = BitUtil.ReadUnsigned(input, 63);
                if (remaining != 0)
                {
                    throw new InvalidDataException("Elias Gamma value out of range.");
                }

                shifted = 1UL << 63;
            }
            else
            {
                ulong remaining = BitUtil.ReadUnsigned(input, leadingZeroBits);
                shifted = (1UL << leadingZeroBits) + remaining;
            }

            if (shifted > GolombUtil.MaximumValue + 1UL)
            {
                throw new InvalidDataException("Elias Gamma value out of range.");
            }

            return new EliasGammaInteger(shifted - 1UL);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            GolombUtil.WriteGammaCode(output, Value);
        }
    }
}
