using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using NumericBigInteger = System.Numerics.BigInteger;

namespace Dcp.Primitives
{
    /// <summary>Arbitrary precision unsigned integer with a fixed bit width.</summary>
    public sealed class BigUnsignedInteger : IBitStreamSerializable<BigUnsignedInteger>, IEquatable<BigUnsignedInteger>
    {
        private readonly NumericBigInteger magnitude;
        private readonly int sizeInBits;

        /// <summary>Creates a zero value with the given bit width.</summary>
        public BigUnsignedInteger(int sizeInBits)
        {
            ValidateWidth(sizeInBits);
            this.sizeInBits = sizeInBits;
            magnitude = NumericBigInteger.Zero;
        }

        /// <summary>Creates a value from an unsigned 64-bit value.</summary>
        public BigUnsignedInteger(ulong value, int sizeInBits)
            : this(new NumericBigInteger(value), sizeInBits)
        {
        }

        /// <summary>Creates a value from an arbitrary precision non-negative integer.</summary>
        public BigUnsignedInteger(NumericBigInteger value, int sizeInBits)
        {
            ValidateWidth(sizeInBits);
            if (value.Sign < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Unsigned numbers cannot be negative. Value: " + value);
            }

            if (sizeInBits < 64 && value >= (NumericBigInteger.One << sizeInBits))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value does not fit in given size. Value: " + value + " Size: " + sizeInBits);
            }

            if (sizeInBits == 64 && value > ulong.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value does not fit in given size. Value: " + value + " Size: " + sizeInBits);
            }

            this.sizeInBits = sizeInBits;
            magnitude = value;
        }

        /// <summary>Creates a value from a decimal string.</summary>
        public BigUnsignedInteger(string value, int sizeInBits)
            : this(Parse(value), sizeInBits)
        {
        }

        /// <summary>The arbitrary precision unsigned value.</summary>
        public NumericBigInteger Value
        {
            get { return magnitude; }
        }

        /// <summary>The configured bit width.</summary>
        public int SizeInBits
        {
            get { return sizeInBits; }
        }

        /// <summary>The minimum number of bits needed to hold the value.</summary>
        public int BitLength
        {
            get
            {
                NumericBigInteger current = magnitude;
                int bits = 0;
                while (current > NumericBigInteger.Zero)
                {
                    current >>= 1;
                    bits++;
                }

                return bits;
            }
        }

        /// <summary>Returns true when the given bit is set.</summary>
        public bool TestBit(int index)
        {
            if (index < 0)
            {
                return false;
            }

            return !((magnitude >> index) & NumericBigInteger.One).IsZero;
        }

        /// <summary>Converts the value to <see cref="ulong"/> when it fits.</summary>
        public ulong ToUInt64()
        {
            if (magnitude > ulong.MaxValue)
            {
                throw new OverflowException("Value exceeds UInt64 range.");
            }

            return (ulong)magnitude;
        }

        /// <inheritdoc />
        public BigUnsignedInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            NumericBigInteger value = NumericBigInteger.Zero;
            for (int index = 0; index < sizeInBits; index++)
            {
                value = (value << 1) + (input.ReadBit().Value ? NumericBigInteger.One : NumericBigInteger.Zero);
            }

            return new BigUnsignedInteger(value, sizeInBits);
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            for (int bitIndex = sizeInBits - 1; bitIndex >= 0; bitIndex--)
            {
                output.WriteBit(TestBit(bitIndex) ? Bit.True : Bit.False);
            }
        }

        /// <inheritdoc />
        public bool Equals(BigUnsignedInteger other)
        {
            return !ReferenceEquals(other, null) && magnitude == other.magnitude;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as BigUnsignedInteger);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return magnitude.GetHashCode();
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return magnitude.ToString();
        }

        private static NumericBigInteger Parse(string value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            NumericBigInteger result;
            if (!NumericBigInteger.TryParse(value, out result))
            {
                throw new FormatException("Invalid unsigned integer: " + value);
            }

            if (result.Sign < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Unsigned numbers cannot be negative. Value: " + value);
            }

            return result;
        }

        private static void ValidateWidth(int width)
        {
            if (width < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Size cannot be negative. Size: " + width);
            }
        }
    }
}
