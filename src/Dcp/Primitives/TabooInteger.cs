using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Block Taboo coded unsigned integer; an n-bit taboo pattern terminates the code and never appears as a digit.
    /// </summary>
    public sealed class TabooInteger : NonNegativeInteger<TabooInteger>
    {
        /// <summary>Creates a taboo-coded integer with the default pattern for base 2.</summary>
        public TabooInteger(ulong value)
            : this(value, new UnsignedInteger(2UL, EntropyUtil.FindSizeOfBitsToHold(2UL)))
        {
        }

        /// <summary>Creates a taboo-coded integer with the given taboo pattern.</summary>
        public TabooInteger(ulong value, UnsignedInteger tabooPattern)
            : base(value)
        {
            if (tabooPattern == null)
            {
                throw new ArgumentNullException(nameof(tabooPattern));
            }

            if (tabooPattern.SizeInBits < 1 || tabooPattern.SizeInBits > 63)
            {
                throw new ArgumentOutOfRangeException(nameof(tabooPattern), "Taboo pattern width must be in range 1-63. Size: " + tabooPattern.SizeInBits);
            }

            TabooPattern = tabooPattern;
        }

        /// <summary>Creates a taboo-coded integer using a numeric pattern value.</summary>
        public TabooInteger(ulong value, ulong patternOrBase)
            : this(value, new UnsignedInteger(patternOrBase, EntropyUtil.FindSizeOfBitsToHold(patternOrBase)))
        {
        }

        /// <summary>The taboo pattern.</summary>
        public UnsignedInteger TabooPattern { get; }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get
            {
                int n = TabooPattern.SizeInBits;
                if (Value == 0)
                {
                    return n;
                }

                if (n == 1)
                {
                    if (Value >= GolombUtil.MaximumValue)
                    {
                        throw new OverflowException("Size exceeds supported range.");
                    }

                    return checked((int)Value + 1);
                }

                int digits = NumberOfDigits();
                return checked((digits + 1) * n);
            }
        }

        /// <inheritdoc />
        public override TabooInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int n = TabooPattern.SizeInBits;
            ulong taboo = TabooPattern.Value;
            if (n == 1)
            {
                ulong count = 0;
                while ((ulong)input.ReadBit().IntValue != taboo)
                {
                    count++;
                    if (count > GolombUtil.MaximumValue)
                    {
                        throw new InvalidDataException("Value too large to decode.");
                    }
                }

                return new TabooInteger(count, TabooPattern);
            }

            ulong baseValue = (1UL << n) - 1UL;
            ulong value = 0;
            ulong baseVal = 0;
            ulong power = 1;
            while (true)
            {
                ulong chunk = BitUtil.ReadUnsigned(input, n);
                if (chunk == taboo)
                {
                    break;
                }

                ulong digit = chunk > taboo ? chunk - 1UL : chunk;
                if (value > (GolombUtil.MaximumValue - digit) / baseValue)
                {
                    throw new InvalidDataException("Value too large to decode.");
                }

                value = (value * baseValue) + digit;
                if (baseVal > GolombUtil.MaximumValue - power)
                {
                    throw new InvalidDataException("Value too large to decode.");
                }

                baseVal += power;
                if (power > GolombUtil.MaximumValue / baseValue)
                {
                    power = GolombUtil.MaximumValue;
                }
                else
                {
                    power *= baseValue;
                }
            }

            if (value > GolombUtil.MaximumValue - baseVal)
            {
                throw new InvalidDataException("Value too large to decode.");
            }

            return new TabooInteger(value + baseVal, TabooPattern);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            int n = TabooPattern.SizeInBits;
            ulong taboo = TabooPattern.Value;
            if (n == 1)
            {
                bool forbiddenBit = taboo == 1UL;
                for (ulong index = 0; index < Value; index++)
                {
                    output.WriteBit(forbiddenBit ? Bit.False : Bit.True);
                }

                output.WriteBit(forbiddenBit ? Bit.True : Bit.False);
                return;
            }

            if (Value == 0)
            {
                TabooPattern.WriteTo(output);
                return;
            }

            ulong baseValue = (1UL << n) - 1UL;
            int digits = NumberOfDigits();
            ulong baseVal = 1;
            ulong nextPow = baseValue;
            for (int index = 1; index < digits; index++)
            {
                baseVal = checked(baseVal + nextPow);
                if (index + 1 < digits)
                {
                    nextPow = checked(nextPow * baseValue);
                }
            }

            ulong remaining = Value - baseVal;
            ulong[] digitValues = new ulong[digits];
            for (int index = 0; index < digits; index++)
            {
                ulong remainder = remaining % baseValue;
                digitValues[index] = remainder;
                remaining /= baseValue;
            }

            for (int index = digits - 1; index >= 0; index--)
            {
                ulong code = digitValues[index];
                if (code >= taboo)
                {
                    code++;
                }

                BitUtil.WriteUnsigned(output, code, n);
            }

            TabooPattern.WriteTo(output);
        }

        private int NumberOfDigits()
        {
            if (Value == 0)
            {
                return 0;
            }

            ulong baseValue = (1UL << TabooPattern.SizeInBits) - 1UL;
            ulong baseVal = 1;
            ulong nextPow = baseValue;
            int digits = 1;
            while (true)
            {
                if (nextPow > GolombUtil.MaximumValue - baseVal)
                {
                    break;
                }

                if (Value < baseVal + nextPow)
                {
                    break;
                }

                baseVal += nextPow;
                digits++;
                if (nextPow > GolombUtil.MaximumValue / baseValue)
                {
                    break;
                }

                nextPow *= baseValue;
            }

            return digits;
        }
    }
}
