using System;
using System.Collections.Generic;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Even-Rodeh coded non-negative integer.
    /// </summary>
    public sealed class EvenRodehInteger : NonNegativeInteger<EvenRodehInteger>
    {
        /// <summary>Creates an Even-Rodeh integer (default zero).</summary>
        public EvenRodehInteger(ulong value = 0)
            : base(value)
        {
        }

        /// <summary>Returns the encoded length of a value in bits.</summary>
        public static int SizeInBitsForValue(ulong value)
        {
            GolombUtil.ValidateValue(value);
            if (value <= 3UL)
            {
                return 3;
            }

            List<ulong> chain = EncodeChain(value);
            int totalBits = 4;
            for (int index = 0; index < chain.Count - 1; index++)
            {
                totalBits = checked(totalBits + GolombUtil.BitLength(chain[index]));
            }

            return totalBits;
        }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get { return SizeInBitsForValue(Value); }
        }

        /// <inheritdoc />
        public override EvenRodehInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong value = BitUtil.ReadUnsigned(input, 3);
            if (value > 3UL)
            {
                while (true)
                {
                    if (!input.ReadBit().Value)
                    {
                        break;
                    }

                    if (value > 63UL)
                    {
                        throw new InvalidDataException("Even-Rodeh value out of range.");
                    }

                    int bitsToRead = (int)value - 1;
                    if (bitsToRead > 62)
                    {
                        throw new InvalidDataException("Even-Rodeh value out of range.");
                    }

                    ulong nextBits = BitUtil.ReadUnsigned(input, bitsToRead);
                    value = (1UL << bitsToRead) + nextBits;
                    if (value > GolombUtil.MaximumValue)
                    {
                        throw new InvalidDataException("Even-Rodeh value out of range.");
                    }
                }
            }

            return new EvenRodehInteger(value);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (Value <= 3UL)
            {
                BitUtil.WriteUnsigned(output, Value, 3);
                return;
            }

            List<ulong> chain = EncodeChain(Value);
            ulong innerValue = chain[chain.Count - 1];
            chain.RemoveAt(chain.Count - 1);
            BitUtil.WriteUnsigned(output, innerValue, 3);
            for (int index = chain.Count - 1; index >= 0; index--)
            {
                ulong currentValue = chain[index];
                int bitsToWrite = GolombUtil.BitLength(currentValue) - 1;
                output.WriteBit(Bit.True);
                BitUtil.WriteUnsigned(output, currentValue & BitUtil.MaximumValue(bitsToWrite), bitsToWrite);
            }

            output.WriteBit(Bit.False);
        }

        private static List<ulong> EncodeChain(ulong value)
        {
            List<ulong> chain = new List<ulong>();
            ulong current = value;
            while (current > 3UL)
            {
                chain.Add(current);
                current = (ulong)GolombUtil.BitLength(current);
            }

            return chain;
        }
    }
}
