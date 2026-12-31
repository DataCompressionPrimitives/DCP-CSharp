using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Escape coded non-negative integer using a sequence of fixed-width blocks.
    /// </summary>
    public sealed class EscapeInteger : NonNegativeInteger<EscapeInteger>
    {
        private readonly int[] blockBits;

        /// <summary>Creates an escape-coded integer with one or more block widths.</summary>
        public EscapeInteger(ulong value, params int[] blockBits)
            : base(value)
        {
            this.blockBits = NormalizeBlocks(blockBits);
        }

        /// <summary>Returns a copy of the configured block widths.</summary>
        public int[] GetBlockBits()
        {
            int[] result = new int[blockBits.Length];
            Array.Copy(blockBits, result, blockBits.Length);
            return result;
        }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get { return SizeInBitsForValue(Value, blockBits); }
        }

        /// <summary>Returns the encoded length of a value for the configured block widths.</summary>
        public static int SizeInBitsForValue(ulong value, params int[] blockBits)
        {
            GolombUtil.ValidateValue(value);
            int[] blocks = NormalizeBlocks(blockBits);
            ulong remaining = value;
            int totalBits = 0;
            for (int blockIndex = 0; blockIndex < blocks.Length; blockIndex++)
            {
                int bits = blocks[blockIndex];
                ulong maxValue = (1UL << bits) - 1UL;
                bool lastBlock = blockIndex == blocks.Length - 1;
                ulong maxData = lastBlock ? maxValue : maxValue - 1UL;
                totalBits = checked(totalBits + bits);
                if (remaining <= maxData)
                {
                    return totalBits;
                }

                if (lastBlock)
                {
                    throw new ArgumentOutOfRangeException(nameof(value), "Value too large for configured Escape blocks.");
                }

                remaining -= maxValue;
            }

            throw new ArgumentOutOfRangeException(nameof(value), "Value too large for configured Escape blocks.");
        }

        /// <inheritdoc />
        public override EscapeInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong minimumValue = 0;
            for (int blockIndex = 0; blockIndex < blockBits.Length; blockIndex++)
            {
                int bits = blockBits[blockIndex];
                ulong maxValue = (1UL << bits) - 1UL;
                bool lastBlock = blockIndex == blockBits.Length - 1;
                ulong chunk = BitUtil.ReadUnsigned(input, bits);
                if (!lastBlock && chunk == maxValue)
                {
                    if (minimumValue > GolombUtil.MaximumValue - maxValue)
                    {
                        throw new InvalidDataException("Escape decoded value out of range.");
                    }

                    minimumValue += maxValue;
                    continue;
                }

                if (minimumValue > GolombUtil.MaximumValue - chunk)
                {
                    throw new InvalidDataException("Escape decoded value out of range.");
                }

                return new EscapeInteger(minimumValue + chunk, blockBits);
            }

            throw new InvalidDataException("Escape code did not terminate within configured blocks.");
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            ulong remaining = Value;
            for (int blockIndex = 0; blockIndex < blockBits.Length; blockIndex++)
            {
                int bits = blockBits[blockIndex];
                ulong maxValue = (1UL << bits) - 1UL;
                bool lastBlock = blockIndex == blockBits.Length - 1;
                ulong maxData = lastBlock ? maxValue : maxValue - 1UL;
                if (remaining <= maxData)
                {
                    BitUtil.WriteUnsigned(output, remaining, bits);
                    return;
                }

                BitUtil.WriteUnsigned(output, maxValue, bits);
                remaining -= maxValue;
            }

            throw new ArgumentOutOfRangeException(nameof(Value), "Value too large for configured Escape blocks.");
        }

        private static int[] NormalizeBlocks(int[] blockBits)
        {
            if (blockBits == null || blockBits.Length == 0)
            {
                throw new ArgumentException("At least one block width is required.", nameof(blockBits));
            }

            int[] result = new int[blockBits.Length];
            for (int index = 0; index < blockBits.Length; index++)
            {
                int bits = blockBits[index];
                if (bits < 1 || bits > 63)
                {
                    throw new ArgumentOutOfRangeException(nameof(blockBits), "Block width must be in range 1-63. Width: " + bits);
                }

                result[index] = bits;
            }

            return result;
        }
    }
}
