using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Levenstein coded non-negative integer; zero is encoded as a single zero bit.
    /// </summary>
    public sealed class LevensteinInteger : NonNegativeInteger<LevensteinInteger>
    {
        /// <summary>Creates a Levenstein integer (default zero).</summary>
        public LevensteinInteger(ulong value = 0)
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

            List<Level> levels = EncodeLevels(value);
            int totalBits = checked(levels.Count + 2);
            for (int index = 0; index < levels.Count; index++)
            {
                totalBits = checked(totalBits + levels[index].Width);
            }

            return totalBits;
        }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get { return SizeInBitsForValue(Value); }
        }

        /// <inheritdoc />
        public override LevensteinInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int groupCount = 0;
            while (input.ReadBit().Value)
            {
                groupCount++;
                if (groupCount > 64)
                {
                    throw new InvalidDataException("Levenstein value out of range.");
                }
            }

            if (groupCount == 0)
            {
                return new LevensteinInteger(0);
            }

            ulong state = 1;
            for (int groupIter = 1; groupIter < groupCount; groupIter++)
            {
                if (state > 63)
                {
                    throw new InvalidDataException("Levenstein value out of range.");
                }

                int bitsToRead = (int)state;
                ulong nextBits = BitUtil.ReadUnsigned(input, bitsToRead);
                if (bitsToRead == 63)
                {
                    if (nextBits != 0)
                    {
                        throw new InvalidDataException("Levenstein value out of range.");
                    }

                    state = 1UL << 63;
                }
                else
                {
                    state = (1UL << bitsToRead) + nextBits;
                }

                if (state > GolombUtil.MaximumValue)
                {
                    throw new InvalidDataException("Levenstein value out of range.");
                }
            }

            return new LevensteinInteger(state);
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

            List<Level> levels = EncodeLevels(Value);
            int groupCount = levels.Count + 1;
            for (int index = 0; index < groupCount; index++)
            {
                output.WriteBit(Bit.True);
            }

            output.WriteBit(Bit.False);
            for (int index = levels.Count - 1; index >= 0; index--)
            {
                BitUtil.WriteUnsigned(output, levels[index].Value & BitUtil.MaximumValue(levels[index].Width), levels[index].Width);
            }
        }

        private static List<Level> EncodeLevels(ulong value)
        {
            List<Level> levels = new List<Level>();
            ulong current = value;
            while (current > 1UL)
            {
                int width = GolombUtil.BitLength(current) - 1;
                levels.Add(new Level(current, width));
                current = (ulong)width;
            }

            return levels;
        }

        private struct Level
        {
            public Level(ulong value, int width)
            {
                Value = value;
                Width = width;
            }

            public ulong Value { get; }

            public int Width { get; }
        }
    }
}
