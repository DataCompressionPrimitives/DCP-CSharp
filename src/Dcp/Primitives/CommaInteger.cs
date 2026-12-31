using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Comma coded non-negative integer using fixed chunkSizeInBits-bit chunks terminated by all ones.
    /// </summary>
    public sealed class CommaInteger : NonNegativeInteger<CommaInteger>
    {
        /// <summary>Creates a comma-coded integer with chunk width in range 1-63 (default 2).</summary>
        public CommaInteger(ulong value = 0, int chunkSizeInBits = 2)
            : base(value)
        {
            ValidateChunkSize(chunkSizeInBits);
            ChunkSizeInBits = chunkSizeInBits;
        }

        /// <summary>The chunk width in bits.</summary>
        public int ChunkSizeInBits { get; }

        /// <summary>Computes the encoded length of a value with the given chunk width.</summary>
        public static int SizeInBitsForValue(ulong value, int chunkSizeInBits)
        {
            GolombUtil.ValidateValue(value);
            ValidateChunkSize(chunkSizeInBits);
            if (chunkSizeInBits == 1)
            {
                if (value >= GolombUtil.MaximumValue)
                {
                    throw new OverflowException("Comma encoded size exceeds supported range.");
                }

                return checked((int)value + 1);
            }

            ulong baseValue = (1UL << chunkSizeInBits) - 1UL;
            int digits = 0;
            ulong remaining = value;
            while (remaining > 0)
            {
                remaining /= baseValue;
                digits++;
            }

            return checked((digits + 1) * chunkSizeInBits);
        }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get { return SizeInBitsForValue(Value, ChunkSizeInBits); }
        }

        /// <inheritdoc />
        public override CommaInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (ChunkSizeInBits == 1)
            {
                ulong count = 0;
                while (!input.ReadBit().Value)
                {
                    count++;
                    if (count > GolombUtil.MaximumValue)
                    {
                        throw new InvalidDataException("Comma decoded value out of range.");
                    }
                }

                return new CommaInteger(count, ChunkSizeInBits);
            }

            ulong comma = (1UL << ChunkSizeInBits) - 1UL;
            ulong baseValue = comma;
            ulong value = 0;
            while (true)
            {
                ulong chunk = BitUtil.ReadUnsigned(input, ChunkSizeInBits);
                if (chunk == comma)
                {
                    break;
                }

                if (value > (GolombUtil.MaximumValue - chunk) / baseValue)
                {
                    throw new InvalidDataException("Comma decoded value out of range.");
                }

                value = (value * baseValue) + chunk;
            }

            return new CommaInteger(value, ChunkSizeInBits);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (ChunkSizeInBits == 1)
            {
                for (ulong index = 0; index < Value; index++)
                {
                    output.WriteBit(Bit.False);
                }

                output.WriteBit(Bit.True);
                return;
            }

            ulong comma = (1UL << ChunkSizeInBits) - 1UL;
            ulong baseValue = comma;
            if (Value == 0)
            {
                BitUtil.WriteUnsigned(output, comma, ChunkSizeInBits);
                return;
            }

            ulong remaining = Value;
            int digitCount = 0;
            ulong probe = Value;
            while (probe > 0)
            {
                probe /= baseValue;
                digitCount++;
            }

            ulong[] digits = new ulong[digitCount];
            for (int index = 0; index < digitCount; index++)
            {
                ulong remainder = remaining % baseValue;
                digits[index] = remainder;
                remaining /= baseValue;
            }

            for (int index = digits.Length - 1; index >= 0; index--)
            {
                BitUtil.WriteUnsigned(output, digits[index], ChunkSizeInBits);
            }

            BitUtil.WriteUnsigned(output, comma, ChunkSizeInBits);
        }

        private static void ValidateChunkSize(int chunkSizeInBits)
        {
            if (chunkSizeInBits < 1 || chunkSizeInBits > 63)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkSizeInBits), "Chunk size must be in range 1-63. ChunkSize: " + chunkSizeInBits);
            }
        }
    }
}
