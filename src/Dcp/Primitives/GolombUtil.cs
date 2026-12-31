using System;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Shared truncated-binary, gamma and range helpers for Golomb-family integer codes.
    /// </summary>
    public static class GolombUtil
    {
        /// <summary>The largest non-negative value accepted by variable-length integer primitives.</summary>
        public const ulong MaximumValue = long.MaxValue;

        /// <summary>Validates a non-negative variable-length integer value.</summary>
        public static void ValidateValue(ulong value)
        {
            if (value > MaximumValue)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value exceeds supported range " + MaximumValue + ". Value: " + value);
            }
        }

        /// <summary>Validates a Golomb parameter m >= 1.</summary>
        public static void ValidateParameter(ulong parameter, string name = "parameter")
        {
            if (parameter < 1 || parameter > MaximumValue)
            {
                throw new ArgumentOutOfRangeException(name, "Parameter must be in range 1-" + MaximumValue + ". Value: " + parameter);
            }
        }

        /// <summary>Returns the number of bits needed to represent a positive value.</summary>
        public static int BitLength(ulong value)
        {
            return EntropyUtil.FindSizeOfBitsToHold(value);
        }

        /// <summary>Returns ceil(log2(divisor)) for divisor >= 1.</summary>
        public static int CeilLog2(ulong divisor)
        {
            if (divisor < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(divisor), "Divisor must be >= 1. Divisor: " + divisor);
            }

            if (divisor == 1)
            {
                return 0;
            }

            return BitLength(divisor - 1);
        }

        /// <summary>Returns 2^bitCount - divisor, or zero for non-positive bit counts.</summary>
        public static ulong Threshold(int bitCount, ulong divisor)
        {
            if (bitCount <= 0)
            {
                return 0;
            }

            if (bitCount >= 64)
            {
                throw new ArgumentOutOfRangeException(nameof(bitCount));
            }

            return (1UL << bitCount) - divisor;
        }

        /// <summary>Returns the encoded size in bits of a truncated-binary remainder.</summary>
        public static int TruncatedBinarySizeInBits(ulong remainder, ulong divisor)
        {
            ValidateParameter(divisor, nameof(divisor));
            if (remainder >= divisor)
            {
                throw new ArgumentOutOfRangeException(nameof(remainder));
            }

            int bitCount = CeilLog2(divisor);
            if (bitCount == 0)
            {
                return 0;
            }

            ulong limit = Threshold(bitCount, divisor);
            return remainder < limit ? bitCount - 1 : bitCount;
        }

        /// <summary>Writes a truncated-binary remainder in [0, divisor).</summary>
        public static void WriteTruncatedBinary(IBitOutputStream output, ulong remainder, ulong divisor)
        {
            ValidateParameter(divisor, nameof(divisor));
            if (remainder >= divisor)
            {
                throw new ArgumentOutOfRangeException(nameof(remainder));
            }

            int bitCount = CeilLog2(divisor);
            if (bitCount == 0)
            {
                return;
            }

            ulong limit = Threshold(bitCount, divisor);
            if (remainder < limit)
            {
                BitUtil.WriteUnsigned(output, remainder, bitCount - 1);
            }
            else
            {
                BitUtil.WriteUnsigned(output, remainder + limit, bitCount);
            }
        }

        /// <summary>Reads a truncated-binary remainder in [0, divisor).</summary>
        public static ulong ReadTruncatedBinary(IBitInputStream input, ulong divisor)
        {
            ValidateParameter(divisor, nameof(divisor));
            int bitCount = CeilLog2(divisor);
            if (bitCount == 0)
            {
                return 0;
            }

            ulong limit = Threshold(bitCount, divisor);
            if (limit == 0)
            {
                return BitUtil.ReadUnsigned(input, bitCount);
            }

            ulong firstBits = BitUtil.ReadUnsigned(input, bitCount - 1);
            if (firstBits < limit)
            {
                return firstBits;
            }

            int extraBit = input.ReadBit().IntValue;
            return (firstBits * 2UL) + (ulong)extraBit - limit;
        }

        /// <summary>Computes quotient * divisor + remainder with overflow checks.</summary>
        public static ulong CheckedCombine(ulong quotient, ulong divisor, ulong remainder)
        {
            ValidateValue(quotient);
            ValidateParameter(divisor, nameof(divisor));
            ValidateValue(remainder);
            if (remainder >= divisor)
            {
                throw new ArgumentOutOfRangeException(nameof(remainder));
            }

            if (quotient > MaximumValue / divisor)
            {
                throw new OverflowException("Decoded value out of range.");
            }

            ulong product = quotient * divisor;
            if (product > MaximumValue - remainder)
            {
                throw new OverflowException("Decoded value out of range.");
            }

            return product + remainder;
        }

        /// <summary>Writes an Elias Gamma code for a non-negative value.</summary>
        public static void WriteGammaCode(IBitOutputStream output, ulong value)
        {
            ValidateValue(value);
            ulong shifted = value + 1UL;
            int bitLength = BitLength(shifted);
            for (int index = 0; index < bitLength - 1; index++)
            {
                output.WriteBit(Bit.False);
            }

            BitUtil.WriteUnsigned(output, shifted, bitLength);
        }

        /// <summary>Writes gamma(quotient) followed by the low parameter bits of value.</summary>
        public static void WriteGammaWithRawRemainder(IBitOutputStream output, ulong value, int parameter)
        {
            ValidateValue(value);
            if (parameter < 0 || parameter > 63)
            {
                throw new ArgumentOutOfRangeException(nameof(parameter), "Gamma parameter must be in range 0-63. Parameter: " + parameter);
            }

            ulong quotient = parameter >= 64 ? 0UL : value >> parameter;
            WriteGammaCode(output, quotient);
            if (parameter > 0)
            {
                BitUtil.WriteUnsigned(output, value & BitUtil.MaximumValue(parameter), parameter);
            }
        }
    }
}
