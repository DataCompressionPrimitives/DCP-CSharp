using System;
using System.IO;
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Lossy
{
    /// <summary>Bloom filter membership quantizer with SerDe of its bit table.</summary>
    public sealed class BloomFilterQuantizer
    {
        private static readonly LongBits MurmurMultiplier = new LongBits(0xff51afd7U, 0xed558ccdU);

        private readonly int bitCountValue;
        private readonly int hashCountValue;
        private readonly byte[] bitsValue;

        /// <summary>Creates a Bloom filter with the requested bit and hash counts.</summary>
        public BloomFilterQuantizer(int bitCount, int hashCount)
        {
            if (bitCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(bitCount), "Bit count must be positive: " + bitCount);
            }

            if (hashCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(hashCount), "Hash count must be positive: " + hashCount);
            }

            bitCountValue = bitCount;
            hashCountValue = hashCount;
            bitsValue = new byte[(int)(((long)bitCount + 7) / 8)];
        }

        private static int Position(LongBits value, int hashIter, int bitCount)
        {
            LongBits offset = LossySupport.MultiplyLongBits(LossySupport.Gamma, LossySupport.ToLongBits((long)hashIter + 1));
            LongBits mixed = LossySupport.AddLongBits(LossySupport.ToLongBits(value), offset);
            mixed = LossySupport.XorLongBits(mixed, LossySupport.ShiftRightUnsignedLongBits(mixed, 33));
            mixed = LossySupport.MultiplyLongBits(mixed, MurmurMultiplier);
            mixed = LossySupport.XorLongBits(mixed, LossySupport.ShiftRightUnsignedLongBits(mixed, 33));
            return LossySupport.UnsignedRemainderLongBits(mixed, bitCount);
        }

        /// <summary>Adds a 64-bit value to the filter.</summary>
        public void Add(LongBits value)
        {
            for (int hashIter = 0; hashIter < hashCountValue; hashIter++)
            {
                int position = Position(value, hashIter, bitCountValue);
                int index = position >> 3;
                bitsValue[index] = (byte)(bitsValue[index] | (1 << (position & 7)));
            }
        }

        /// <summary>Adds a safe integer value to the filter.</summary>
        public void Add(long value)
        {
            Add(LossySupport.ToLongBits(value));
        }

        /// <summary>Returns true when all hashed positions of the value are set.</summary>
        public bool MightContain(LongBits value)
        {
            for (int hashIter = 0; hashIter < hashCountValue; hashIter++)
            {
                int position = Position(value, hashIter, bitCountValue);
                if ((bitsValue[position >> 3] & (1 << (position & 7))) == 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Returns true when all hashed positions of the safe integer value are set.</summary>
        public bool MightContain(long value)
        {
            return MightContain(LossySupport.ToLongBits(value));
        }

        /// <summary>Writes the bit count, hash count and bit table.</summary>
        public void WriteTo(IBitOutputStream output)
        {
            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            BitUtil.WriteUnsigned(outStream, (ulong)(uint)bitCountValue, 32);
            BitUtil.WriteUnsigned(outStream, (ulong)(uint)hashCountValue, 32);
            for (int bitIndex = 0; bitIndex < bitCountValue; bitIndex++)
            {
                bool bitValue = (bitsValue[bitIndex >> 3] & (1 << (bitIndex & 7))) != 0;
                outStream.WriteBit(bitValue ? Bit.True : Bit.False);
            }
        }

        /// <summary>Reads a Bloom filter written by <see cref="WriteTo"/>.</summary>
        public static BloomFilterQuantizer ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            ulong bitCountLong = new UnsignedInteger(32).ReadFrom(source).Value;
            ulong hashCountLong = new UnsignedInteger(32).ReadFrom(source).Value;
            if (bitCountLong == 0UL || bitCountLong > 2147483647UL)
            {
                throw new InvalidDataException("Invalid Bloom filter bit count: " + bitCountLong);
            }

            if (hashCountLong == 0UL || hashCountLong > 2147483647UL)
            {
                throw new InvalidDataException("Invalid Bloom filter hash count: " + hashCountLong);
            }

            int bitCount = (int)bitCountLong;
            int hashCount = (int)hashCountLong;
            BloomFilterQuantizer decoded = new BloomFilterQuantizer(bitCount, hashCount);
            for (int bitIndex = 0; bitIndex < bitCount; bitIndex++)
            {
                if (source.ReadBit().Value)
                {
                    int index = bitIndex >> 3;
                    decoded.bitsValue[index] = (byte)(decoded.bitsValue[index] | (1 << (bitIndex & 7)));
                }
            }

            return decoded;
        }

        /// <summary>Returns a defensive copy of the bit table bytes.</summary>
        public byte[] Bits()
        {
            byte[] copy = new byte[bitsValue.Length];
            Array.Copy(bitsValue, copy, bitsValue.Length);
            return copy;
        }
    }
}
