using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Elias Delta coded non-negative integer; value v is encoded as gamma(floor(log2(v + 1))) plus the low bits of v + 1.
    /// </summary>
    public sealed class EliasDeltaInteger : NonNegativeInteger<EliasDeltaInteger>
    {
        /// <summary>Creates an Elias Delta integer (default zero).</summary>
        public EliasDeltaInteger(ulong value = 0)
            : base(value)
        {
        }

        /// <summary>Returns the encoded length of a value in bits.</summary>
        public static int SizeInBitsForValue(ulong value)
        {
            GolombUtil.ValidateValue(value);
            int bitLength = GolombUtil.BitLength(value + 1UL);
            int leadingZeroBits = bitLength - 1;
            return checked(EliasGammaInteger.SizeInBitsForValue((ulong)leadingZeroBits) + leadingZeroBits);
        }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get { return SizeInBitsForValue(Value); }
        }

        /// <inheritdoc />
        public override EliasDeltaInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong leadingZeroBits = new EliasGammaInteger().ReadFrom(input).Value;
            if (leadingZeroBits > 63)
            {
                throw new InvalidDataException("Elias Delta value out of range.");
            }

            if (leadingZeroBits == 63)
            {
                ulong remaining = BitUtil.ReadUnsigned(input, 63);
                if (remaining != 0)
                {
                    throw new InvalidDataException("Elias Delta value out of range.");
                }

                return new EliasDeltaInteger(GolombUtil.MaximumValue);
            }

            ulong lowBits = BitUtil.ReadUnsigned(input, (int)leadingZeroBits);
            ulong shifted = (1UL << (int)leadingZeroBits) + lowBits;
            if (shifted > GolombUtil.MaximumValue + 1UL)
            {
                throw new InvalidDataException("Elias Delta value out of range.");
            }

            return new EliasDeltaInteger(shifted - 1UL);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            ulong shifted = Value + 1UL;
            int bitLength = GolombUtil.BitLength(shifted);
            int leadingZeroBits = bitLength - 1;
            new EliasGammaInteger((ulong)leadingZeroBits).WriteTo(output);
            if (leadingZeroBits > 0)
            {
                BitUtil.WriteUnsigned(output, shifted & BitUtil.MaximumValue(leadingZeroBits), leadingZeroBits);
            }
        }
    }
}
