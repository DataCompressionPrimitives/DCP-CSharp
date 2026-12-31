using System;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Signed sign-magnitude integer bit-stream primitive.
    /// </summary>
    public sealed class Integer : IBitStreamSerializable<Integer>, IEquatable<Integer>
    {
        private readonly bool isNegative;
        private readonly int sizeInBits;
        private readonly UnsignedInteger unsignedInteger;

        /// <summary>Creates zero with the given total width including the sign bit.</summary>
        public Integer(int sizeInBits)
            : this(0L, sizeInBits)
        {
        }

        /// <summary>Creates a signed value with the given total width including the sign bit.</summary>
        public Integer(long value, int sizeInBits)
        {
            if (sizeInBits < 1 || sizeInBits > 64)
            {
                throw new ArgumentOutOfRangeException(nameof(sizeInBits), "Integer width must be in range 1-64. Width: " + sizeInBits);
            }

            if (value == long.MinValue)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value cannot be Int64.MinValue in sign-magnitude form.");
            }

            isNegative = value < 0;
            ulong magnitude = isNegative ? (ulong)(-value) : (ulong)value;
            int unsignedWidth = sizeInBits - 1;
            int neededSize = EntropyUtil.FindSizeOfBitsToHold(magnitude);
            if (neededSize > unsignedWidth)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Size too small to hold value. NeededSize: " + neededSize + ", SizeUnsigned: " + unsignedWidth);
            }

            this.sizeInBits = sizeInBits;
            unsignedInteger = new UnsignedInteger(magnitude, unsignedWidth);
        }

        /// <summary>The signed value.</summary>
        public long Value
        {
            get
            {
                long magnitude = (long)unsignedInteger.Value;
                return isNegative ? -magnitude : magnitude;
            }
        }

        /// <summary>The total width in bits, including the sign bit.</summary>
        public int SizeInBits
        {
            get { return sizeInBits; }
        }

        /// <inheritdoc />
        public Integer ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            bool negative = input.ReadBit().Value;
            ulong magnitude = BitUtil.ReadUnsigned(input, sizeInBits - 1);
            return new Integer(negative ? -(long)magnitude : (long)magnitude, sizeInBits);
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            output.WriteBit(isNegative ? Bit.True : Bit.False);
            unsignedInteger.WriteTo(output);
        }

        /// <inheritdoc />
        public bool Equals(Integer other)
        {
            return !ReferenceEquals(other, null) && Value == other.Value;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as Integer);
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
    }
}
