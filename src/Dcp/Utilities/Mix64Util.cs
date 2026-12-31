using System;
using Dcp.Codecs;
using Int64Codec = Dcp.Codecs.Int64;

namespace Dcp.Utilities
{
    /// <summary>SplitMix64 helpers and exact unsigned 64-bit word operations.</summary>
    public static class Mix64Util
    {
        /// <summary>SplitMix64 increment constant 0x9E3779B97F4A7C15 as high and low words.</summary>
        public static readonly LongBits Gamma = new LongBits(0x9e3779b9U, 0x7f4a7c15U);

        private static readonly LongBits MixMultiplier1 = new LongBits(0xbf58476dU, 0x1ce4e5b9U);
        private static readonly LongBits MixMultiplier2 = new LongBits(0x94d049bbU, 0x133111ebU);

        /// <summary>Builds a 64-bit bit pattern from unsigned high and low words.</summary>
        public static LongBits LongBitsFromWords(uint hi, uint lo)
        {
            return new LongBits(hi, lo);
        }

        /// <summary>Normalizes a 64-bit word pair.</summary>
        public static LongBits ToLongBits(LongBits value)
        {
            return new LongBits(value.Hi, value.Lo);
        }

        /// <summary>Normalizes a nullable 64-bit word pair, rejecting null.</summary>
        public static LongBits ToLongBits(LongBits? value)
        {
            if (!value.HasValue)
            {
                throw new ArgumentException("Value must be a 64-bit LongBits value or a safe integer.", nameof(value));
            }

            return ToLongBits(value.Value);
        }

        /// <summary>Converts a safe integer into its 64-bit representation.</summary>
        public static LongBits ToLongBits(double value)
        {
            return Int64Codec.LongFromSafeInteger(value);
        }

        /// <summary>Converts a safe integer into its 64-bit representation.</summary>
        public static LongBits LongFromSafeInteger(double value)
        {
            return Int64Codec.LongFromSafeInteger(value);
        }

        /// <summary>Converts a 64-bit value into a JavaScript-style number.</summary>
        public static double LongBitsToNumber(LongBits value)
        {
            return Int64Codec.LongBitsToNumber(value);
        }

        /// <summary>Converts 64-bit words into a JavaScript-style number.</summary>
        public static double ToNumber(LongBits value)
        {
            return Int64Codec.LongBitsToNumber(value);
        }

        /// <summary>Adds two 64-bit values modulo 2^64.</summary>
        public static LongBits Add(LongBits first, LongBits second)
        {
            uint lo = unchecked(first.Lo + second.Lo);
            uint carry = lo < first.Lo ? 1U : 0U;
            uint hi = unchecked(first.Hi + second.Hi + carry);
            return new LongBits(hi, lo);
        }

        /// <summary>Subtracts the second 64-bit value from the first modulo 2^64.</summary>
        public static LongBits Subtract(LongBits first, LongBits second)
        {
            uint borrow = first.Lo < second.Lo ? 1U : 0U;
            uint lo = unchecked(first.Lo - second.Lo);
            uint hi = unchecked(first.Hi - second.Hi - borrow);
            return new LongBits(hi, lo);
        }

        /// <summary>XORs two 64-bit values.</summary>
        public static LongBits Xor(LongBits first, LongBits second)
        {
            return new LongBits(first.Hi ^ second.Hi, first.Lo ^ second.Lo);
        }

        /// <summary>ANDs two 64-bit values.</summary>
        public static LongBits And(LongBits first, LongBits second)
        {
            return new LongBits(first.Hi & second.Hi, first.Lo & second.Lo);
        }

        /// <summary>ORs two 64-bit values.</summary>
        public static LongBits Or(LongBits first, LongBits second)
        {
            return new LongBits(first.Hi | second.Hi, first.Lo | second.Lo);
        }

        /// <summary>Bitwise complements a 64-bit value.</summary>
        public static LongBits Not(LongBits value)
        {
            return new LongBits(~value.Hi, ~value.Lo);
        }

        /// <summary>Multiplies two 64-bit values modulo 2^64.</summary>
        public static LongBits Multiply(LongBits first, LongBits second)
        {
            ulong left = ((ulong)first.Hi << 32) | first.Lo;
            ulong right = ((ulong)second.Hi << 32) | second.Lo;
            ulong product = unchecked(left * right);
            return new LongBits((uint)(product >> 32), (uint)product);
        }

        /// <summary>Shifts a 64-bit value left modulo 2^64; the shift distance is taken modulo 64.</summary>
        public static LongBits ShiftLeft(LongBits value, int shift)
        {
            int amount = shift & 63;
            uint hi = value.Hi;
            uint lo = value.Lo;
            if (amount == 0)
            {
                return new LongBits(hi, lo);
            }

            if (amount < 32)
            {
                return new LongBits(unchecked((hi << amount) | (lo >> (32 - amount))), unchecked(lo << amount));
            }

            if (amount == 32)
            {
                return new LongBits(lo, 0U);
            }

            return new LongBits(unchecked(lo << (amount - 32)), 0U);
        }

        /// <summary>Unsigned right shift of a 64-bit value; the shift distance is taken modulo 64.</summary>
        public static LongBits ShiftRightUnsigned(LongBits value, int shift)
        {
            int amount = shift & 63;
            uint hi = value.Hi;
            uint lo = value.Lo;
            if (amount == 0)
            {
                return new LongBits(hi, lo);
            }

            if (amount < 32)
            {
                return new LongBits(hi >> amount, unchecked((lo >> amount) | (hi << (32 - amount))));
            }

            if (amount == 32)
            {
                return new LongBits(0U, hi);
            }

            return new LongBits(0U, hi >> (amount - 32));
        }

        /// <summary>Counts leading zero bits of an unsigned 32-bit integer.</summary>
        public static int NumberOfLeadingZeros32(uint value)
        {
            if (value == 0U)
            {
                return 32;
            }

            int count = 0;
            uint current = value;
            if ((current >> 16) == 0U)
            {
                count += 16;
                current <<= 16;
            }

            if ((current >> 24) == 0U)
            {
                count += 8;
                current <<= 8;
            }

            if ((current >> 28) == 0U)
            {
                count += 4;
                current <<= 4;
            }

            if ((current >> 30) == 0U)
            {
                count += 2;
                current <<= 2;
            }

            if ((current >> 31) == 0U)
            {
                count += 1;
            }

            return count;
        }

        /// <summary>Counts leading zero bits of a 64-bit value.</summary>
        public static int NumberOfLeadingZeros(LongBits value)
        {
            if (value.Hi != 0U)
            {
                return NumberOfLeadingZeros32(value.Hi);
            }

            return 32 + NumberOfLeadingZeros32(value.Lo);
        }

        /// <summary>Computes the unsigned remainder of a 64-bit value divided by a 32-bit bound.</summary>
        public static long UnsignedRemainderLongBits(LongBits state, double bound)
        {
            ValidateRemainderBound(bound);
            ulong modulus = (ulong)bound;
            ulong hi = state.Hi;
            ulong lo = state.Lo;
            ulong product = ((hi % modulus) * (4294967296UL % modulus)) + (lo % modulus);
            return (long)(product % modulus);
        }

        /// <summary>Computes the unsigned remainder of a safe integer state divided by a 32-bit bound.</summary>
        public static long UnsignedRemainderLongBits(double state, double bound)
        {
            return UnsignedRemainderLongBits(ToLongBits(state), bound);
        }

        /// <summary>Computes the unsigned remainder of a 64-bit value divided by a 32-bit bound.</summary>
        public static long RemainderUnsigned(LongBits state, double bound)
        {
            return UnsignedRemainderLongBits(state, bound);
        }

        /// <summary>Computes the unsigned remainder of a safe integer state divided by a 32-bit bound.</summary>
        public static long RemainderUnsigned(double state, double bound)
        {
            return UnsignedRemainderLongBits(ToLongBits(state), bound);
        }

        /// <summary>Returns an unsigned bounded integer in [0, bound) for a 64-bit state.</summary>
        public static int BoundedInt(LongBits state, double bound)
        {
            ValidateBoundedIntBound(bound);
            return (int)UnsignedRemainderLongBits(state, bound);
        }

        /// <summary>Returns an unsigned bounded integer in [0, bound) for a safe integer state.</summary>
        public static int BoundedInt(double state, double bound)
        {
            return BoundedInt(ToLongBits(state), bound);
        }

        /// <summary>Converts a 64-bit state into a double in [0, 1).</summary>
        public static double UnitDouble(LongBits state)
        {
            ulong word = ((ulong)state.Hi << 32) | state.Lo;
            return (double)(word >> 11) * (1.0 / 9007199254740992.0);
        }

        /// <summary>Converts a safe integer state into a double in [0, 1).</summary>
        public static double UnitDouble(double state)
        {
            return UnitDouble(ToLongBits(state));
        }

        /// <summary>Applies the SplitMix64 mixing step to a 64-bit value.</summary>
        public static LongBits Mix(LongBits value)
        {
            LongBits mixed = Add(ToLongBits(value), Gamma);
            mixed = Multiply(Xor(mixed, ShiftRightUnsigned(mixed, 30)), MixMultiplier1);
            mixed = Multiply(Xor(mixed, ShiftRightUnsigned(mixed, 27)), MixMultiplier2);
            return Xor(mixed, ShiftRightUnsigned(mixed, 31));
        }

        /// <summary>Applies the SplitMix64 mixing step to a safe integer value.</summary>
        public static LongBits Mix(double value)
        {
            return Mix(ToLongBits(value));
        }

        private static void ValidateRemainderBound(double bound)
        {
            if (double.IsNaN(bound) || double.IsInfinity(bound) || Math.Floor(bound) != bound ||
                bound <= 0.0 || bound > 4294967295.0)
            {
                throw new ArgumentOutOfRangeException(nameof(bound), "Bound must be a positive 32-bit integer. Bound: " + bound);
            }
        }

        private static void ValidateBoundedIntBound(double bound)
        {
            if (double.IsNaN(bound) || double.IsInfinity(bound) || Math.Floor(bound) != bound ||
                bound <= 0.0 || bound > 2147483647.0)
            {
                throw new ArgumentOutOfRangeException(nameof(bound), "Bound must be positive. Bound: " + bound);
            }
        }
    }
}
