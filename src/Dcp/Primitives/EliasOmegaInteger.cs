using System;
using System.IO;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Elias Omega coded non-negative integer; value v is encoded as omega of v + 1.
    /// </summary>
    public sealed class EliasOmegaInteger : NonNegativeInteger<EliasOmegaInteger>
    {
        /// <summary>Creates an Elias Omega integer (default zero).</summary>
        public EliasOmegaInteger(ulong value = 0)
            : base(value)
        {
        }

        /// <summary>Returns the encoded length of a value in bits.</summary>
        public static int SizeInBitsForValue(ulong value)
        {
            GolombUtil.ValidateValue(value);
            if (value == 0)
            {
                return 1;
            }

            List<int> widths = EncodeGroupWidths(value);
            int totalBits = 1;
            for (int index = 0; index < widths.Count; index++)
            {
                totalBits = checked(totalBits + widths[index]);
            }

            return totalBits;
        }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get { return SizeInBitsForValue(Value); }
        }

        /// <inheritdoc />
        public override EliasOmegaInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong state = 1;
            while (input.ReadBit().Value)
            {
                if (state < 1 || state > 63)
                {
                    throw new InvalidDataException("Elias Omega value out of range.");
                }

                int bitsToRead = (int)state;
                ulong nextBits = BitUtil.ReadUnsigned(input, bitsToRead);
                if (bitsToRead == 63)
                {
                    if (nextBits != 0)
                    {
                        throw new InvalidDataException("Elias Omega value out of range.");
                    }

                    state = 1UL << 63;
                }
                else
                {
                    state = (1UL << bitsToRead) + nextBits;
                    if (state > GolombUtil.MaximumValue + 1UL)
                    {
                        throw new InvalidDataException("Elias Omega value out of range.");
                    }
                }
            }

            if (state < 1)
            {
                throw new InvalidDataException("Elias Omega value out of range.");
            }

            return new EliasOmegaInteger(state - 1UL);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (Value == 0)
            {
                output.WriteBit(Bit.False);
                return;
            }

            List<Group> groups = EncodeGroups(Value);
            for (int index = groups.Count - 1; index >= 0; index--)
            {
                BitUtil.WriteUnsigned(output, groups[index].Value, groups[index].BitLength);
            }

            output.WriteBit(Bit.False);
        }

        private static List<int> EncodeGroupWidths(ulong value)
        {
            List<int> widths = new List<int>();
            ulong current = value + 1UL;
            int bitLength = GolombUtil.BitLength(current);
            while (current != 1UL)
            {
                widths.Add(bitLength);
                current = (ulong)(bitLength - 1);
                bitLength = GolombUtil.BitLength(current);
            }

            return widths;
        }

        private static List<Group> EncodeGroups(ulong value)
        {
            List<Group> groups = new List<Group>();
            ulong current = value + 1UL;
            int bitLength = GolombUtil.BitLength(current);
            while (current != 1UL)
            {
                groups.Add(new Group(current, bitLength));
                current = (ulong)(bitLength - 1);
                bitLength = GolombUtil.BitLength(current);
            }

            return groups;
        }

        private struct Group
        {
            public Group(ulong value, int bitLength)
            {
                Value = value;
                BitLength = bitLength;
            }

            public ulong Value { get; }

            public int BitLength { get; }
        }
    }
}
