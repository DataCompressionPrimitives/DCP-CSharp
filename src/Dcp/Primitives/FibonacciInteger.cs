using System;
using System.IO;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Fibonacci (C1, order 2) coded non-negative integer using Zeckendorf representation of v + 1.
    /// </summary>
    public sealed class FibonacciInteger : NonNegativeInteger<FibonacciInteger>
    {
        private static readonly ulong[] FibonacciNumbers = BuildFibonacciNumbers();

        /// <summary>Creates a Fibonacci-coded integer (default zero).</summary>
        public FibonacciInteger(ulong value = 0)
            : base(value)
        {
        }

        /// <summary>Returns the encoded length of a value in bits.</summary>
        public static int SizeInBitsForValue(ulong value)
        {
            GolombUtil.ValidateValue(value);
            ulong shifted = value + 1UL;
            int highest = HighestIndex(shifted);
            return checked(highest + 2);
        }

        /// <summary>The encoded length in bits.</summary>
        public override int SizeInBits
        {
            get { return SizeInBitsForValue(Value); }
        }

        /// <inheritdoc />
        public override FibonacciInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            ulong shifted = 0;
            bool previousBitSet = false;
            int fibonacciIndex = 0;
            while (true)
            {
                if (fibonacciIndex > FibonacciNumbers.Length + 1)
                {
                    throw new InvalidDataException("Fibonacci value out of range.");
                }

                bool currentBitSet = input.ReadBit().Value;
                if (currentBitSet)
                {
                    if (previousBitSet)
                    {
                        break;
                    }

                    if (fibonacciIndex >= FibonacciNumbers.Length)
                    {
                        throw new InvalidDataException("Fibonacci value out of range.");
                    }

                    ulong fib = FibonacciNumbers[fibonacciIndex];
                    if (shifted > (GolombUtil.MaximumValue + 1UL) - fib)
                    {
                        throw new InvalidDataException("Fibonacci value out of range.");
                    }

                    shifted += fib;
                    previousBitSet = true;
                }
                else
                {
                    previousBitSet = false;
                }

                fibonacciIndex++;
            }

            if (shifted == 0)
            {
                throw new InvalidDataException("Fibonacci value out of range.");
            }

            return new FibonacciInteger(shifted - 1UL);
        }

        /// <inheritdoc />
        public override void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            ulong shifted = Value + 1UL;
            int highest = HighestIndex(shifted);
            bool[] digits = new bool[highest + 1];
            ulong remaining = shifted;
            for (int index = highest; index >= 0; index--)
            {
                if (remaining >= FibonacciNumbers[index])
                {
                    digits[index] = true;
                    remaining -= FibonacciNumbers[index];
                }
            }

            for (int index = 0; index <= highest; index++)
            {
                output.WriteBit(digits[index] ? Bit.True : Bit.False);
            }

            output.WriteBit(Bit.True);
        }

        private static ulong[] BuildFibonacciNumbers()
        {
            List<ulong> numbers = new List<ulong> { 1UL, 2UL };
            while (true)
            {
                ulong last = numbers[numbers.Count - 1];
                ulong previous = numbers[numbers.Count - 2];
                if (last > (GolombUtil.MaximumValue + 1UL) - previous)
                {
                    break;
                }

                numbers.Add(last + previous);
            }

            return numbers.ToArray();
        }

        private static int HighestIndex(ulong shiftedValue)
        {
            for (int index = FibonacciNumbers.Length - 1; index >= 0; index--)
            {
                if (shiftedValue >= FibonacciNumbers[index])
                {
                    return index;
                }
            }

            return -1;
        }
    }
}
