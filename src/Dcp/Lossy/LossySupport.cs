using System;
using System.IO;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.IO;
using Dcp.Primitives;
using Decimal = Dcp.Primitives.Decimal;
using Int64 = Dcp.Codecs.Int64;

namespace Dcp.Lossy
{
    /// <summary>
    /// Shared helpers for the lossy codecs: validation, fixed-width stream fields,
    /// batch double framing, float normalization and SplitMix64 arithmetic.
    /// </summary>
    public static class LossySupport
    {
        /// <summary>The SplitMix64 increment constant 0x9E3779B97F4A7C15.</summary>
        public static readonly LongBits Gamma = new LongBits(0x9e3779b9U, 0x7f4a7c15U);

        private const ulong GammaBits = 0x9e3779b97f4a7c15UL;
        private const ulong MixMultiplier1 = 0xbf58476d1ce4e5b9UL;
        private const ulong MixMultiplier2 = 0x94d049bb133111ebUL;

        /// <summary>Returns true for finite double values, excluding NaN and infinities.</summary>
        public static bool IsFiniteNumber(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>Returns true when the value is a finite integer.</summary>
        public static bool IsIntegralNumber(double value)
        {
            return IsFiniteNumber(value) && Math.Floor(value) == value;
        }

        /// <summary>Validates that a required reference argument is present.</summary>
        public static T RequireValue<T>(T value, string message)
            where T : class
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value), message);
            }

            return value;
        }

        /// <summary>Validates that an input stream argument is present.</summary>
        public static IBitInputStream RequireInput(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input), "Bit input stream must not be null.");
            }

            return input;
        }

        /// <summary>Validates that an output stream argument is present.</summary>
        public static IBitOutputStream RequireOutput(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output), "Bit output stream must not be null.");
            }

            return output;
        }

        /// <summary>Writes a signed 32-bit integer using sign-magnitude bit layout.</summary>
        public static void WriteInt32(IBitOutputStream output, int value)
        {
            RequireOutput(output);
            BitUtil.WriteSigned(output, value, 32);
        }

        /// <summary>Reads a signed 32-bit integer using sign-magnitude bit layout.</summary>
        public static int ReadInt32(IBitInputStream input)
        {
            RequireInput(input);
            return (int)BitUtil.ReadSigned(input, 32);
        }

        /// <summary>Writes an unsigned fixed-width field of 0 to 32 bits.</summary>
        public static void WriteUnsigned(IBitOutputStream output, ulong value, int sizeInBits)
        {
            RequireOutput(output);
            BitUtil.WriteUnsigned(output, value, sizeInBits);
        }

        /// <summary>Reads an unsigned fixed-width field of 0 to 32 bits.</summary>
        public static ulong ReadUnsigned(IBitInputStream input, int sizeInBits)
        {
            RequireInput(input);
            return BitUtil.ReadUnsigned(input, sizeInBits);
        }

        /// <summary>Counts leading zero bits of an unsigned 32-bit integer.</summary>
        public static int CountLeadingZeros32(int value)
        {
            uint current = unchecked((uint)value);
            if (current == 0U)
            {
                return 32;
            }

            int count = 0;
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

        /// <summary>Copies a numeric array with Java Arrays.copyOf semantics, zero-padding or truncating.</summary>
        public static double[] CopyOfNumbers(double[] source, int length)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (length < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(length), "Length must be non-negative.");
            }

            double[] result = new double[length];
            int copyLength = Math.Min(source.Length, length);
            Array.Copy(source, result, copyLength);
            return result;
        }

        /// <summary>Copies a numeric array into a fresh array.</summary>
        public static double[] CopyNumbers(double[] source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            double[] result = new double[source.Length];
            Array.Copy(source, result, source.Length);
            return result;
        }

        /// <summary>Copies an integer array with zero-padding or truncation to the requested length.</summary>
        public static int[] CopyOfIntNumbers(int[] source, int length)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (length < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(length), "Length must be non-negative.");
            }

            int[] result = new int[length];
            int copyLength = Math.Min(source.Length, length);
            Array.Copy(source, result, copyLength);
            return result;
        }

        /// <summary>Copies an integer array into a fresh array.</summary>
        public static int[] CopyIntNumbers(int[] source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            int[] result = new int[source.Length];
            Array.Copy(source, result, source.Length);
            return result;
        }

        /// <summary>Casts a double to IEEE-754 single precision and back to double.</summary>
        public static double ToFloat(double value)
        {
            return (double)(float)value;
        }

        /// <summary>Rounds a value to the nearest IEEE-754 single-precision value.</summary>
        public static double NormalizeFloat(double value)
        {
            return (double)(float)value;
        }

        /// <summary>Copies a numeric array and rounds each element to single precision.</summary>
        public static double[] CopyFloats(double[] source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            double[] result = new double[source.Length];
            for (int index = 0; index < source.Length; index++)
            {
                result[index] = NormalizeFloat(source[index]);
            }

            return result;
        }

        /// <summary>Rounds a double half-up like Java Math.round for finite values.</summary>
        public static double JavaRound(double value)
        {
            if (double.IsNaN(value))
            {
                return 0.0;
            }

            if (value >= 4503599627370496.0)
            {
                return value;
            }

            if (value <= -4503599627370496.0)
            {
                return value;
            }

            return Math.Floor(value + 0.5);
        }

        /// <summary>Round-like alias for <see cref="JavaRound"/>.</summary>
        public static double RoundLikeJava(double value)
        {
            return JavaRound(value);
        }

        /// <summary>Writes a double using the DCP Decimal primitive.</summary>
        public static void WriteDouble(IBitOutputStream output, double value)
        {
            RequireOutput(output);
            new Decimal(value).WriteTo(output);
        }

        /// <summary>Reads a double using the DCP Decimal primitive.</summary>
        public static double ReadDouble(IBitInputStream input)
        {
            RequireInput(input);
            return new Decimal().ReadFrom(input).DoubleValue();
        }

        /// <summary>Writes a framed array of doubles with a 32-bit count prefix.</summary>
        public static void WriteDoubles(IBitOutputStream output, double[] values)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            IBitOutputStream outStream = RequireOutput(output);
            WriteInt32(outStream, values.Length);
            for (int index = 0; index < values.Length; index++)
            {
                WriteDouble(outStream, values[index]);
            }
        }

        /// <summary>Reads a framed array of doubles with a 32-bit count prefix.</summary>
        public static double[] ReadDoubles(IBitInputStream input)
        {
            IBitInputStream source = RequireInput(input);
            int count = ReadInt32(source);
            if (count < 0)
            {
                throw new InvalidDataException("Negative value count: " + count);
            }

            double[] values = new double[count];
            for (int index = 0; index < count; index++)
            {
                values[index] = ReadDouble(source);
            }

            return values;
        }

        /// <summary>Converts a signed 64-bit value to its two's-complement bit pattern.</summary>
        public static LongBits ToLongBits(long value)
        {
            ulong bits = unchecked((ulong)value);
            return new LongBits((uint)(bits >> 32), (uint)bits);
        }

        /// <summary>Normalizes an existing 64-bit bit pattern.</summary>
        public static LongBits ToLongBits(LongBits value)
        {
            return value;
        }

        /// <summary>Converts a bit pattern to an unsigned 64-bit integer.</summary>
        public static ulong ToUInt64(LongBits value)
        {
            return ((ulong)value.Hi << 32) | value.Lo;
        }

        /// <summary>Creates a bit pattern from an unsigned 64-bit integer.</summary>
        public static LongBits FromUInt64(ulong value)
        {
            return new LongBits((uint)(value >> 32), (uint)value);
        }

        /// <summary>Converts a bit pattern to a number using the two's-complement interpretation.</summary>
        public static double LongBitsToNumber(LongBits value)
        {
            return Int64.LongBitsToNumber(value);
        }

        /// <summary>Converts a safe integer double to its 64-bit bit pattern.</summary>
        public static LongBits LongFromSafeInteger(double value)
        {
            return Int64.LongFromSafeInteger(value);
        }

        /// <summary>Adds two 64-bit values modulo 2^64.</summary>
        public static LongBits AddLongBits(LongBits first, LongBits second)
        {
            return unchecked(FromUInt64(ToUInt64(first) + ToUInt64(second)));
        }

        /// <summary>Subtracts the second 64-bit value from the first modulo 2^64.</summary>
        public static LongBits SubtractLongBits(LongBits first, LongBits second)
        {
            return unchecked(FromUInt64(ToUInt64(first) - ToUInt64(second)));
        }

        /// <summary>XORs two 64-bit values.</summary>
        public static LongBits XorLongBits(LongBits first, LongBits second)
        {
            return new LongBits(first.Hi ^ second.Hi, first.Lo ^ second.Lo);
        }

        /// <summary>Multiplies two 64-bit values modulo 2^64.</summary>
        public static LongBits MultiplyLongBits(LongBits first, LongBits second)
        {
            return unchecked(FromUInt64(ToUInt64(first) * ToUInt64(second)));
        }

        /// <summary>Shifts a 64-bit value left modulo 2^64; the shift distance is taken modulo 64.</summary>
        public static LongBits ShiftLeftLongBits(LongBits value, int shift)
        {
            int amount = shift & 63;
            return unchecked(FromUInt64(ToUInt64(value) << amount));
        }

        /// <summary>Unsigned right shift of a 64-bit value; the shift distance is taken modulo 64.</summary>
        public static LongBits ShiftRightUnsignedLongBits(LongBits value, int shift)
        {
            int amount = shift & 63;
            return FromUInt64(ToUInt64(value) >> amount);
        }

        /// <summary>Counts leading zero bits of a 64-bit value.</summary>
        public static int NumberOfLeadingZerosLongBits(LongBits value)
        {
            if (value.Hi != 0U)
            {
                return CountLeadingZeros32(unchecked((int)value.Hi));
            }

            return 32 + CountLeadingZeros32(unchecked((int)value.Lo));
        }

        /// <summary>Computes the unsigned remainder of a 64-bit value divided by a positive bound.</summary>
        public static int UnsignedRemainderLongBits(LongBits state, int bound)
        {
            if (bound <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(bound), "Bound must be positive. Bound: " + bound);
            }

            return (int)(ToUInt64(state) % (ulong)bound);
        }

        /// <summary>Returns an unsigned remainder in [0, bound) for a 64-bit state.</summary>
        public static int BoundedInt(LongBits state, int bound)
        {
            if (bound <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(bound), "Bound must be positive. Bound: " + bound);
            }

            return (int)(ToUInt64(state) % (ulong)bound);
        }

        /// <summary>Applies the SplitMix64 mixing step to a 64-bit value.</summary>
        public static LongBits Mix(LongBits value)
        {
            ulong mixed = unchecked(ToUInt64(value) + GammaBits);
            mixed = unchecked((mixed ^ (mixed >> 30)) * MixMultiplier1);
            mixed = unchecked((mixed ^ (mixed >> 27)) * MixMultiplier2);
            return FromUInt64(mixed ^ (mixed >> 31));
        }

        /// <summary>Converts the top 53 bits of a 64-bit state into a double in [0, 1).</summary>
        public static double UnitDouble(LongBits state)
        {
            double high = state.Hi >> 11;
            double low = ((state.Hi & 0x7ffU) * 2097152.0) + (state.Lo >> 11);
            return (high * 4294967296.0 + low) * Math.Pow(2.0, -53);
        }
    }
}
