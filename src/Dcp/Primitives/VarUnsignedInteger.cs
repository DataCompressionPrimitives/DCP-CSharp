using System;
using Dcp.Bits;
using Dcp.IO;

namespace Dcp.Primitives
{
    /// <summary>Variable-width unsigned integer using continuation chunks.</summary>
    public sealed class VarUnsignedInteger : IBitStreamSerializable<VarUnsignedInteger>
    {
        private readonly UnsignedInteger unsignedValue;
        private readonly int sizeInBits;
        private readonly int chunkSizeInBits;
        private readonly int chunkValueBits;

        /// <summary>Creates a variable-width unsigned integer with a continuation chunk width.</summary>
        public VarUnsignedInteger(UnsignedInteger value, int chunkSizeInBits)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if (chunkSizeInBits < 2)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkSizeInBits), "Given ChunkSize is Lesser than Absolute Minimum: 2. ChunkSize: " + chunkSizeInBits);
            }

            if (chunkSizeInBits < 8)
            {
                throw new ArgumentOutOfRangeException(nameof(chunkSizeInBits), "Given ChunkSize is Lesser than Optimum: 8. Consider Fixed Length. ChunkSize: " + chunkSizeInBits);
            }

            sizeInBits = value.SizeInBits;
            if (chunkSizeInBits == sizeInBits)
            {
                throw new ArgumentException("Given ChunkSize is Equal to ValueSize: " + sizeInBits + ". Consider Fixed Length.", nameof(chunkSizeInBits));
            }

            if (chunkSizeInBits > sizeInBits)
            {
                throw new ArgumentException("Given ChunkSize is Greater Size: " + sizeInBits + ". ChunkSize: " + chunkSizeInBits, nameof(chunkSizeInBits));
            }

            this.chunkSizeInBits = chunkSizeInBits;
            chunkValueBits = chunkSizeInBits - 1;
            unsignedValue = value;
        }

        /// <summary>The underlying fixed-width unsigned value.</summary>
        public ulong Value
        {
            get { return unsignedValue.Value; }
        }

        /// <summary>The fixed value width in bits.</summary>
        public int SizeInBits
        {
            get { return sizeInBits; }
        }

        /// <summary>The total chunk width including the sentinel bit.</summary>
        public int ChunkSizeInBits
        {
            get { return chunkSizeInBits; }
        }

        /// <inheritdoc />
        public VarUnsignedInteger ReadFrom(IBitInputStream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int numberOfChunks = sizeInBits / chunkValueBits;
            int leftOverBits = sizeInBits % chunkValueBits;
            int paddedBits = leftOverBits == 0 ? 0 : chunkValueBits - leftOverBits;
            int totalNumberOfChunks = numberOfChunks + (paddedBits > 0 ? 1 : 0);
            int totalNumberOfBits = totalNumberOfChunks * chunkValueBits;
            bool[] totalBits = new bool[totalNumberOfBits];
            int readBits = 0;
            for (int chunkIndex = totalNumberOfChunks; chunkIndex-- > 0;)
            {
                bool sentinelBit = input.ReadBit().Value;
                if (chunkIndex == 0 && sentinelBit)
                {
                    throw new System.IO.InvalidDataException("Did not get End Sentinel in TotalChunks: " + totalNumberOfChunks + ". Size: " + sizeInBits);
                }

                Bit[] chunkBits = input.ReadBits(chunkValueBits);
                for (int index = 0; index < chunkBits.Length; index++)
                {
                    totalBits[readBits++] = chunkBits[index].Value;
                }

                if (!sentinelBit)
                {
                    break;
                }
            }

            bool[] readIntegerBits = new bool[sizeInBits];
            if (sizeInBits == readBits)
            {
                Array.Copy(totalBits, readIntegerBits, readBits);
            }
            else if (readBits < sizeInBits)
            {
                int bitsToPadLeft = sizeInBits - readBits;
                Array.Copy(totalBits, 0, readIntegerBits, bitsToPadLeft, readBits);
            }
            else
            {
                int bitsToUnpad = readBits - sizeInBits;
                Array.Copy(totalBits, bitsToUnpad, readIntegerBits, 0, sizeInBits);
            }

            Bit[] bits = new Bit[sizeInBits];
            for (int index = 0; index < sizeInBits; index++)
            {
                bits[index] = readIntegerBits[index] ? Bit.True : Bit.False;
            }

            return new VarUnsignedInteger(new UnsignedInteger(bits, sizeInBits), chunkSizeInBits);
        }

        /// <inheritdoc />
        public void WriteTo(IBitOutputStream output)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            int numberOfChunks = sizeInBits / chunkValueBits;
            int leftOverBits = sizeInBits % chunkValueBits;
            int paddedBits = leftOverBits == 0 ? 0 : chunkValueBits - leftOverBits;
            int totalNumberOfChunks = numberOfChunks + (paddedBits > 0 ? 1 : 0);
            bool[] totalBits = new bool[paddedBits + sizeInBits];
            Bit[] valueBits = unsignedValue.ToBits();
            for (int index = 0; index < valueBits.Length; index++)
            {
                totalBits[paddedBits + index] = valueBits[index].Value;
            }

            for (int currentChunk = 0; currentChunk < totalNumberOfChunks; currentChunk++)
            {
                int nextChunk = currentChunk + 1;
                int startIndex = currentChunk * chunkValueBits;
                int endIndex = nextChunk * chunkValueBits;
                output.WriteBit(nextChunk < totalNumberOfChunks ? Bit.True : Bit.False);
                for (int index = startIndex; index < endIndex; index++)
                {
                    output.WriteBit(totalBits[index] ? Bit.True : Bit.False);
                }
            }
        }
    }
}
