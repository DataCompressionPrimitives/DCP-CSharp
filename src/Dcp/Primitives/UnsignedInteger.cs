using System;
using System.Collections.Generic;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>
    /// Fixed-width unsigned integer bit-stream primitive supporting widths 0 to 64.
    /// </summary>
    public sealed class UnsignedInteger : IBitStreamSerializable<UnsignedInteger>, IEquatable<UnsignedInteger>
    {
        private readonly ulong integralValue;

        /// <summary>Creates a zero value with the given bit width.</summary>
        public UnsignedInteger(int sizeInBits)
        {
            ValidateWidth(sizeInBits);
            this.sizeInBits = sizeInBits;
            integralValue = 0;
        }

        /// <summary>Creates a value with the given bit width.</summary>
        public UnsignedInteger(ulong value, int sizeInBits)
        {
            ValidateWidth(sizeInBits);
            if (sizeInBits < 64 && value > BitUtil.MaximumValue(sizeInBits))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Value cannot be greater than Maximum: " + BitUtil.MaximumValue(sizeInBits) + ". Value: " + value);
            }

            if (sizeInBits == 0 && value != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "A zero-width integer can only hold zero.");
            }

            this.sizeInBits = sizeInBits;
            integralValue = value;
        }

        /// <summary>Creates a value from the leading bits in an enumerable.</summary>
        public UnsignedInteger(IEnumerable<Bit> bits, int sizeInBits)
        {
            if (bits == null)
            {
                throw new ArgumentNullException(nameof(bits));
            }

            ValidateWidth(sizeInBits);
            ulong value = 0;
            int index = 0;
            foreach (Bit bit in bits)
            {
                if (index >= sizeInBits)
                {
                    break;
                }

                value = (value << 1) | (bit.Value ? 1UL : 0UL);
                index++;
            }

            this.sizeInBits = sizeInBits;
            integralValue = value;
        }

        /// <summary>The unsigned value.</summary>
        public ulong Value
        {
            get { return integralValue; }
        }

        /// <summary>The configured width in bits.</summary>
        public int SizeInBits
        {
            get { return sizeInBits; }
        }

        private readonly int sizeInBits;

        /// <summary>Returns the value as big-endian bits.</summary>
        public Bit[] ToBits()
        {
            Bit[] result = new Bit[sizeInBits];
            for (int index = 0; index < sizeInBits; index++)
            {
                int shift = sizeInBits - 1 - index;
                result[index] = ((integralValue >> shift) & 1UL) != 0 ? Bit.True : Bit.False;
            }

            return result;
        }

        /// <inheritdoc />
        public UnsignedInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            return new UnsignedInteger(BitUtil.ReadUnsigned(input, sizeInBits), sizeInBits);
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            BitUtil.WriteUnsigned(output, integralValue, sizeInBits);
        }

        /// <inheritdoc />
        public bool Equals(UnsignedInteger other)
        {
            return !ReferenceEquals(other, null) && integralValue == other.integralValue;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as UnsignedInteger);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return integralValue.GetHashCode();
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return integralValue.ToString();
        }

        private static void ValidateWidth(int width)
        {
            if (width < 0 || width > 64)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Unsigned integer width must be in range 0-64. Width: " + width);
            }
        }
    }
}
