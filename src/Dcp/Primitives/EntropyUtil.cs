using System;

namespace Dcp.Primitives
{
    /// <summary>
    /// Bit-width and digit-count helpers shared by integer and entropy primitives.
    /// </summary>
    public static class EntropyUtil
    {
        /// <summary>Returns the number of base-N digits needed to hold a value.</summary>
        public static int FindSizeOfDigitsToHold(ulong value, int radix)
        {
            if (radix <= 1)
            {
                throw new ArgumentOutOfRangeException(nameof(radix), "Base must be greater than 1.");
            }

            if (value == 0)
            {
                return 1;
            }

            int digits = 0;
            while (value > 0)
            {
                value /= (ulong)radix;
                digits++;
            }

            return digits;
        }

        /// <summary>Returns the minimum number of bits needed to hold a non-negative value.</summary>
        public static int FindSizeOfBitsToHold(ulong value)
        {
            int bits = 0;
            while (value != 0)
            {
                value >>= 1;
                bits++;
            }

            return bits;
        }

        /// <summary>Returns the minimum number of sign-magnitude bits needed to hold a signed value.</summary>
        public static int FindSizeOfBitsToHold(long value)
        {
            if (value < 0)
            {
                return FindSizeOfBitsToHold((ulong)(-value)) + 1;
            }

            return FindSizeOfBitsToHold((ulong)value);
        }

        /// <summary>Returns 2^bits - 1 for widths 0-63.</summary>
        public static ulong FindMaximumValueRepresentable(int bits)
        {
            if (bits < 0 || bits > 63)
            {
                throw new ArgumentOutOfRangeException(nameof(bits), "Size must be in range 0-63. Size: " + bits);
            }

            return bits == 0 ? 0UL : (1UL << bits) - 1UL;
        }
    }
}
