using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace Dcp.Bits
{
    /// <summary>
    /// Fixed-size bit buffer backed by 64-bit segments with big-endian bit addressing.
    /// </summary>
    public sealed class BitBuffer : IEnumerable<Bit>
    {
        private readonly ulong[] segments;
        private readonly int sizeInBits;

        /// <summary>Creates an all-zero buffer of the given bit length.</summary>
        public BitBuffer(int sizeInBits)
        {
            if (sizeInBits <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sizeInBits), "Size should be > 0. Size: " + sizeInBits);
            }

            this.sizeInBits = sizeInBits;
            segments = new ulong[GetSegmentCount(sizeInBits)];
        }

        /// <summary>Creates a buffer from an enumerable of bits.</summary>
        public BitBuffer(IEnumerable<Bit> bits, int sizeInBits)
            : this(sizeInBits)
        {
            if (bits == null)
            {
                throw new ArgumentNullException(nameof(bits));
            }

            int index = 0;
            foreach (Bit bit in bits)
            {
                if (index >= sizeInBits)
                {
                    break;
                }

                SetBit(index, bit);
                index++;
            }
        }

        /// <summary>Creates a buffer from a string of '0' and '1' characters.</summary>
        public BitBuffer(string bitString)
            : this(ParseBits(bitString), bitString == null ? 0 : bitString.Length)
        {
        }

        /// <summary>The number of bits in this buffer.</summary>
        public int SizeInBits
        {
            get { return sizeInBits; }
        }

        /// <summary>The number of 64-bit segments used by this buffer.</summary>
        public int SizeInSegments
        {
            get { return segments.Length; }
        }

        /// <summary>Gets or sets the bit at the given index.</summary>
        public Bit this[int index]
        {
            get { return GetBit(index); }
            set { SetBit(index, value); }
        }

        /// <summary>Gets the bit at the given index.</summary>
        public Bit GetBit(int index)
        {
            ValidateIndex(index);
            int segmentIndex = index / DcpConstants.BitsInASegment;
            int bitIndex = DcpConstants.BitsInASegment - 1 - (index % DcpConstants.BitsInASegment);
            return ((segments[segmentIndex] >> bitIndex) & 1UL) != 0 ? Bit.True : Bit.False;
        }

        /// <summary>Sets the bit at the given index.</summary>
        public void SetBit(int index, Bit value)
        {
            ValidateIndex(index);
            int segmentIndex = index / DcpConstants.BitsInASegment;
            int bitIndex = DcpConstants.BitsInASegment - 1 - (index % DcpConstants.BitsInASegment);
            ulong mask = 1UL << bitIndex;
            if (value.Value)
            {
                segments[segmentIndex] |= mask;
            }
            else
            {
                segments[segmentIndex] &= ~mask;
            }
        }

        /// <summary>Returns a new buffer containing the bits in the half-open range.</summary>
        public BitBuffer SubBuffer(int startIndex, int endIndexExclusive)
        {
            ValidateRange(startIndex, endIndexExclusive);
            int length = endIndexExclusive - startIndex;
            if (length <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(endIndexExclusive), "Sub-buffer must contain at least one bit.");
            }

            BitBuffer result = new BitBuffer(length);
            for (int index = 0; index < length; index++)
            {
                result.SetBit(index, GetBit(startIndex + index));
            }

            return result;
        }

        /// <summary>Returns a new buffer containing the bits in the half-open range.</summary>
        public BitBuffer SubBuffer(int startIndex)
        {
            return SubBuffer(startIndex, sizeInBits);
        }

        /// <summary>Returns a new buffer with the given bits appended.</summary>
        public BitBuffer Append(BitBuffer other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            return Append(other.ToArray(), other.sizeInBits);
        }

        /// <summary>Returns a new buffer with the given bits appended.</summary>
        public BitBuffer Append(IEnumerable<Bit> bits, int appendSizeInBits)
        {
            if (bits == null)
            {
                throw new ArgumentNullException(nameof(bits));
            }

            if (appendSizeInBits < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(appendSizeInBits));
            }

            List<Bit> source = new List<Bit>(bits);
            int count = Math.Min(appendSizeInBits, source.Count);
            BitBuffer result = new BitBuffer(sizeInBits + appendSizeInBits);
            for (int index = 0; index < sizeInBits; index++)
            {
                result.SetBit(index, GetBit(index));
            }

            for (int index = 0; index < count; index++)
            {
                result.SetBit(sizeInBits + index, source[index]);
            }

            return result;
        }

        /// <summary>Returns the bits as an array.</summary>
        public Bit[] ToArray()
        {
            Bit[] result = new Bit[sizeInBits];
            for (int index = 0; index < sizeInBits; index++)
            {
                result[index] = GetBit(index);
            }

            return result;
        }

        /// <inheritdoc />
        public IEnumerator<Bit> GetEnumerator()
        {
            for (int index = 0; index < sizeInBits; index++)
            {
                yield return GetBit(index);
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        /// <inheritdoc />
        public override string ToString()
        {
            StringBuilder builder = new StringBuilder(sizeInBits);
            for (int index = 0; index < sizeInBits; index++)
            {
                builder.Append(GetBit(index).Value ? '1' : '0');
            }

            return builder.ToString();
        }

        private static int GetSegmentCount(int sizeInBits)
        {
            return (sizeInBits + DcpConstants.BitsInASegment - 1) / DcpConstants.BitsInASegment;
        }

        private static IEnumerable<Bit> ParseBits(string bitString)
        {
            if (bitString == null)
            {
                throw new ArgumentNullException(nameof(bitString));
            }

            if (bitString.Length == 0)
            {
                throw new ArgumentException("Size should be > 0. Size: 0", nameof(bitString));
            }

            List<Bit> result = new List<Bit>(bitString.Length);
            for (int index = 0; index < bitString.Length; index++)
            {
                result.Add(Bit.Parse(bitString[index].ToString()));
            }

            return result;
        }

        private void ValidateIndex(int index)
        {
            if (index < 0 || index >= sizeInBits)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Index out of bounds. Index: " + index + ", Size: " + sizeInBits);
            }
        }

        private void ValidateRange(int startIndex, int endIndexExclusive)
        {
            if (startIndex < 0 || startIndex >= sizeInBits)
            {
                throw new ArgumentOutOfRangeException(nameof(startIndex), "Start index out of bounds. StartIndex: " + startIndex);
            }

            if (endIndexExclusive < 0 || endIndexExclusive > sizeInBits)
            {
                throw new ArgumentOutOfRangeException(nameof(endIndexExclusive), "End index out of bounds. EndIndex: " + endIndexExclusive);
            }

            if (endIndexExclusive < startIndex)
            {
                throw new ArgumentOutOfRangeException(nameof(endIndexExclusive), "End index must not precede start index.");
            }
        }
    }
}
