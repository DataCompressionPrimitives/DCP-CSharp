using System;
using System.IO;
using System.Numerics;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>Arbitrary precision signed integer with a fixed bit width in sign-magnitude form.</summary>
    public sealed class BigInteger : IBitStreamSerializable<BigInteger>, IEquatable<BigInteger>
    {
        private readonly bool isNegative;
        private readonly BigUnsignedInteger magnitude;
        private readonly int sizeInBits;

        /// <summary>Creates zero with the given total bit width.</summary>
        public BigInteger(int sizeInBits)
        {
            if (sizeInBits < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(sizeInBits), "Size must be at least 1. Size: " + sizeInBits);
            }

            this.sizeInBits = sizeInBits;
            magnitude = new BigUnsignedInteger(sizeInBits - 1);
        }

        /// <summary>Creates a signed value from a 64-bit integer.</summary>
        public BigInteger(long value, int sizeInBits)
            : this(new System.Numerics.BigInteger(value), sizeInBits)
        {
        }

        /// <summary>Creates a signed value from an arbitrary precision integer.</summary>
        public BigInteger(System.Numerics.BigInteger value, int sizeInBits)
        {
            if (sizeInBits < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(sizeInBits), "Size must be at least 1. Size: " + sizeInBits);
            }

            isNegative = value.Sign < 0;
            System.Numerics.BigInteger absolute = System.Numerics.BigInteger.Abs(value);
            magnitude = new BigUnsignedInteger(absolute, sizeInBits - 1);
            this.sizeInBits = sizeInBits;
        }

        /// <summary>Creates a signed value from a decimal string.</summary>
        public BigInteger(string value, int sizeInBits)
            : this(Parse(value), sizeInBits)
        {
        }

        /// <summary>The arbitrary precision signed value.</summary>
        public System.Numerics.BigInteger Value
        {
            get
            {
                System.Numerics.BigInteger absolute = magnitude.Value;
                return isNegative ? -absolute : absolute;
            }
        }

        /// <summary>The total width in bits, including the sign bit.</summary>
        public int SizeInBits
        {
            get { return sizeInBits; }
        }

        /// <summary>Returns -1, 0 or 1 according to the sign.</summary>
        public int Signum
        {
            get { return Value.Sign; }
        }

        /// <summary>Returns true when the value is negative and non-zero.</summary>
        public bool IsNegativeValue
        {
            get { return isNegative && !magnitude.Value.IsZero; }
        }

        /// <summary>The absolute magnitude.</summary>
        public BigUnsignedInteger Abs
        {
            get { return magnitude; }
        }

        /// <summary>Converts the value to <see cref="long"/> when it fits.</summary>
        public long ToInt64()
        {
            System.Numerics.BigInteger value = Value;
            if (value < long.MinValue || value > long.MaxValue)
            {
                throw new OverflowException("Value exceeds Int64 range.");
            }

            return (long)value;
        }

        /// <inheritdoc />
        public BigInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            bool negative = input.ReadBit().Value;
            BigUnsignedInteger decodedMagnitude = new BigUnsignedInteger(sizeInBits - 1).ReadFrom(input);
            System.Numerics.BigInteger value = decodedMagnitude.Value;
            if (negative && !value.IsZero)
            {
                value = -value;
            }

            return new BigInteger(value, sizeInBits);
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            output.WriteBit(IsNegativeValue ? Bit.True : Bit.False);
            magnitude.WriteTo(output);
        }

        /// <inheritdoc />
        public bool Equals(BigInteger other)
        {
            return !ReferenceEquals(other, null) && Value == other.Value;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as BigInteger);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return Value.GetHashCode();
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return Value.ToString();
        }

        private static System.Numerics.BigInteger Parse(string value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            System.Numerics.BigInteger result;
            if (!System.Numerics.BigInteger.TryParse(value, out result))
            {
                throw new FormatException("Invalid integer: " + value);
            }

            return result;
        }
    }
}
