using System;
using System.IO;
using Dcp.Bits;
using Dcp.IO;
using Dcp.Primitives;

namespace Dcp.Codecs
{
    /// <summary>Result of a forward Burrows-Wheeler transform.</summary>
    public sealed class BurrowsWheelerResult
    {
        /// <summary>Creates a transform result.</summary>
        public BurrowsWheelerResult(byte[] lastColumn, int primaryIndex)
        {
            LastColumn = lastColumn;
            PrimaryIndex = primaryIndex;
        }

        /// <summary>The last column of the sorted rotation matrix.</summary>
        public byte[] LastColumn { get; }

        /// <summary>The row index of the original rotation.</summary>
        public int PrimaryIndex { get; }
    }

    /// <summary>Burrows-Wheeler transform codec for byte arrays using cyclic rotations.</summary>
    public sealed class BurrowsWheelerCodec : IBitStreamCodec<long?>, IByteCodec, IBufferingBitStreamCodec
    {
        /// <inheritdoc />
        public bool IsBufferingCodec
        {
            get { return true; }
        }

        /// <inheritdoc />
        public void EncodeTo(IBitOutputStream output, IBitInputStream input, long? hint)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int length = CodecSupport.CheckedLength(hint, "BWT");
            byte[] bytes = CodecSupport.ReadBytes(input, length);
            BurrowsWheelerResult result = Forward(bytes);
            BitUtil.WriteUnsigned(output, (ulong)result.PrimaryIndex, 32);
            CodecSupport.WriteBytes(output, result.LastColumn);
        }

        /// <inheritdoc />
        public void DecodeFrom(IBitInputStream input, IBitOutputStream output, long? hint)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            int length = CodecSupport.CheckedLength(hint, "BWT");
            ulong primaryValue = BitUtil.ReadUnsigned(input, 32);
            if (primaryValue > int.MaxValue)
            {
                throw new InvalidDataException("BWT primary index out of range. Index: " + primaryValue);
            }

            byte[] lastColumn = CodecSupport.ReadBytes(input, length);
            byte[] decoded = Inverse(lastColumn, (int)primaryValue);
            CodecSupport.WriteBytes(output, decoded);
        }

        /// <inheritdoc />
        public byte[] Encode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            EncodeTo(output, new ByteArrayBitInputStream(data), hint ?? data.Length);
            return output.ToByteArray();
        }

        /// <inheritdoc />
        public byte[] Decode(byte[] data, long? hint = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
            DecodeFrom(new ByteArrayBitInputStream(data), output, hint);
            return output.ToByteArray();
        }

        /// <summary>Applies the forward Burrows-Wheeler transform to a byte array.</summary>
        public static BurrowsWheelerResult Forward(byte[] input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int length = input.Length;
            if (length == 0)
            {
                return new BurrowsWheelerResult(new byte[0], 0);
            }

            int[] order = SortedRotationStarts(input);
            byte[] lastColumn = new byte[length];
            int primaryIndex = 0;
            for (int row = 0; row < length; row++)
            {
                int start = order[row];
                lastColumn[row] = input[(start + length - 1) % length];
                if (start == 0)
                {
                    primaryIndex = row;
                }
            }

            return new BurrowsWheelerResult(lastColumn, primaryIndex);
        }

        /// <summary>Applies the inverse Burrows-Wheeler transform to a last column.</summary>
        public static byte[] Inverse(byte[] lastColumn, int primaryIndex)
        {
            if (lastColumn == null)
            {
                throw new ArgumentNullException(nameof(lastColumn));
            }

            int length = lastColumn.Length;
            if (length == 0)
            {
                return new byte[0];
            }

            if (primaryIndex < 0 || primaryIndex >= length)
            {
                throw new ArgumentOutOfRangeException(nameof(primaryIndex), "Primary index out of range. Index: " + primaryIndex + " Length: " + length);
            }

            int[] counts = new int[DcpConstants.SymbolCount];
            for (int index = 0; index < length; index++)
            {
                counts[lastColumn[index]]++;
            }

            int[] starts = new int[DcpConstants.SymbolCount];
            int cumulative = 0;
            for (int symbol = 0; symbol < DcpConstants.SymbolCount; symbol++)
            {
                starts[symbol] = cumulative;
                cumulative += counts[symbol];
            }

            int[] nextRow = new int[length];
            int[] occurrences = new int[DcpConstants.SymbolCount];
            for (int row = 0; row < length; row++)
            {
                int symbol = lastColumn[row];
                nextRow[row] = starts[symbol] + occurrences[symbol];
                occurrences[symbol]++;
            }

            byte[] result = new byte[length];
            int currentRow = primaryIndex;
            for (int position = length - 1; position >= 0; position--)
            {
                result[position] = lastColumn[currentRow];
                currentRow = nextRow[currentRow];
            }

            return result;
        }

        private static int[] SortedRotationStarts(byte[] input)
        {
            int length = input.Length;
            int[] order = new int[length];
            int[] classes = new int[length];
            int countLength = Math.Max(DcpConstants.SymbolCount, length);
            int[] counts = new int[countLength];
            for (int index = 0; index < length; index++)
            {
                counts[input[index]]++;
            }

            for (int symbol = 1; symbol < DcpConstants.SymbolCount; symbol++)
            {
                counts[symbol] += counts[symbol - 1];
            }

            for (int index = length - 1; index >= 0; index--)
            {
                int symbol = input[index];
                counts[symbol]--;
                order[counts[symbol]] = index;
            }

            int classCount = 1;
            classes[order[0]] = 0;
            for (int index = 1; index < length; index++)
            {
                if (input[order[index]] != input[order[index - 1]])
                {
                    classCount++;
                }

                classes[order[index]] = classCount - 1;
            }

            int shift = 1;
            while (shift < length && classCount < length)
            {
                int[] newOrder = new int[length];
                for (int index = 0; index < length; index++)
                {
                    int shifted = order[index] - shift;
                    if (shifted < 0)
                    {
                        shifted += length;
                    }

                    newOrder[index] = shifted;
                }

                int[] classCounts = new int[classCount];
                for (int index = 0; index < length; index++)
                {
                    classCounts[classes[newOrder[index]]]++;
                }

                for (int index = 1; index < classCount; index++)
                {
                    classCounts[index] += classCounts[index - 1];
                }

                for (int index = length - 1; index >= 0; index--)
                {
                    int start = newOrder[index];
                    int clazz = classes[start];
                    classCounts[clazz]--;
                    order[classCounts[clazz]] = start;
                }

                int[] newClasses = new int[length];
                int newClassCount = 1;
                newClasses[order[0]] = 0;
                for (int index = 1; index < length; index++)
                {
                    int current = order[index];
                    int previous = order[index - 1];
                    int currentPair1 = classes[current];
                    int currentPair2 = classes[(current + shift) % length];
                    int previousPair1 = classes[previous];
                    int previousPair2 = classes[(previous + shift) % length];
                    if (currentPair1 != previousPair1 || currentPair2 != previousPair2)
                    {
                        newClassCount++;
                    }

                    newClasses[current] = newClassCount - 1;
                }

                Array.Copy(newClasses, classes, length);
                classCount = newClassCount;
                shift *= 2;
            }

            return order;
        }
    }
}
