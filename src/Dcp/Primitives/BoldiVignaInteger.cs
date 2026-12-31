using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Boldi-Vigna Zeta coded non-negative integer with parameter k in range 1-15.
    /// </summary>
    public sealed class BoldiVignaInteger : NonNegativeInteger<BoldiVignaInteger>
    {
        /// <summary>Creates a Boldi-Vigna integer with parameter k (default 1).</summary>
        public BoldiVignaInteger(ulong value, int parameter = 1)
            : base(value)
        {
            ValidateParameter(parameter);
            Parameter = parameter;
        }

        /// <summary>The Boldi-Vigna parameter k.</summary>
        public int Parameter { get; }

        /// <summary>Returns the encoded length of a value with parameter k in bits.</summary>
        public static int SizeInBitsForValue(ulong value, int parameter)
        {
            GolombUtil.ValidateValue(value);
            ValidateParameter(parameter);
            if (parameter == 1)
            {
                return EliasGammaInteger.SizeInBitsForValue(value);
            }

            int floorLog2 = FloorLog2OfShifted(value);
            int h = floorLog2 / parameter;
            int hk = h * parameter;
            int bitCount = hk + parameter;
            ulong shiftedValue = value + 1UL;
            ulong threshold = 1UL << hk;
            ulong remainder = shiftedValue - threshold;
            int remainderBits = remainder < threshold ? bitCount - 1 : bitCount;
            return checked(h + 1 + remainderBits);
        }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get { return SizeInBitsForValue(Value, Parameter); }
        }

        /// <inheritdoc />
        public override BoldiVignaInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (Parameter == 1)
            {
                ulong gammaValue = new EliasGammaInteger().ReadFrom(input).Value;
                return new BoldiVignaInteger(gammaValue, 1);
            }

            int h = 0;
            while (!input.ReadBit().Value)
            {
                h++;
                if (h > 64)
                {
                    throw new InvalidDataException("Boldi-Vigna value out of range.");
                }
            }

            int hk = h * Parameter;
            if (hk > 63)
            {
                throw new InvalidDataException("Boldi-Vigna value out of range.");
            }

            ulong threshold = 1UL << hk;
            int bitCount = hk + Parameter;
            ulong firstBits = BitUtil.ReadUnsigned(input, bitCount - 1);
            ulong remainder;
            if (firstBits < threshold)
            {
                remainder = firstBits;
            }
            else
            {
                int extraBit = input.ReadBit().IntValue;
                if (firstBits > (ulong.MaxValue - (ulong)extraBit) / 2UL)
                {
                    throw new InvalidDataException("Boldi-Vigna value out of range.");
                }

                remainder = (firstBits * 2UL) + (ulong)extraBit - threshold;
            }

            if (threshold > GolombUtil.MaximumValue + 1UL - remainder)
            {
                throw new InvalidDataException("Boldi-Vigna value out of range.");
            }

            ulong decoded = threshold + remainder - 1UL;
            if (decoded > GolombUtil.MaximumValue)
            {
                throw new InvalidDataException("Boldi-Vigna value out of range.");
            }

            return new BoldiVignaInteger(decoded, Parameter);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (Parameter == 1)
            {
                new EliasGammaInteger(Value).WriteTo(output);
                return;
            }

            int floorLog2 = FloorLog2OfShifted(Value);
            int h = floorLog2 / Parameter;
            int hk = h * Parameter;
            int bitCount = hk + Parameter;
            ulong shiftedValue = Value + 1UL;
            ulong threshold = 1UL << hk;
            ulong remainder = shiftedValue - threshold;
            for (int index = 0; index < h; index++)
            {
                output.WriteBit(Bit.False);
            }

            output.WriteBit(Bit.True);
            if (remainder < threshold)
            {
                BitUtil.WriteUnsigned(output, remainder, bitCount - 1);
            }
            else
            {
                BitUtil.WriteUnsigned(output, remainder + threshold, bitCount);
            }
        }

        private static int FloorLog2OfShifted(ulong value)
        {
            if (value == GolombUtil.MaximumValue)
            {
                return 63;
            }

            return GolombUtil.BitLength(value + 1UL) - 1;
        }

        private static void ValidateParameter(int parameter)
        {
            if (parameter < 1 || parameter > 15)
            {
                throw new ArgumentOutOfRangeException(nameof(parameter), "Boldi-Vigna parameter k must be in range 1-15. k: " + parameter);
            }
        }
    }
}
