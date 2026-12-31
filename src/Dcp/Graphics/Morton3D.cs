using System;

namespace Dcp.Graphics
{
    /// <summary>3D Morton (Z-order) encoding, decoding and stable sorting helper.</summary>
    public static class Morton3D
    {
        /// <summary>Number of bits allocated to each coordinate.</summary>
        public const int BitsPerCoordinate = 21;

        /// <summary>Maximum coordinate value representable per axis.</summary>
        public const int MaximumCoordinate = (1 << BitsPerCoordinate) - 1;

        private static void ValidateCoordinate(int coordinate)
        {
            if (coordinate < 0 || coordinate > MaximumCoordinate)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(coordinate),
                    "Morton coordinate out of range 0-" + MaximumCoordinate + ": " + coordinate);
            }
        }

        /// <summary>Encodes 21-bit coordinates into a Morton code.</summary>
        public static long Encode(int x, int y, int z)
        {
            ValidateCoordinate(x);
            ValidateCoordinate(y);
            ValidateCoordinate(z);
            ulong code = 0;
            for (int bit = 0; bit < BitsPerCoordinate; bit++)
            {
                int shift = bit * 3;
                code |= ((ulong)((x >> bit) & 1)) << shift;
                code |= ((ulong)((y >> bit) & 1)) << (shift + 1);
                code |= ((ulong)((z >> bit) & 1)) << (shift + 2);
            }

            return unchecked((long)code);
        }

        /// <summary>Decodes a Morton code into x, y and z coordinates.</summary>
        public static int[] Decode(long code)
        {
            if (code < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(code), "Morton code must be non-negative.");
            }

            uint high = (uint)(code >> 32);
            uint low = (uint)code;
            return DecodeWords(high, low);
        }

        /// <summary>Decodes a Morton code supplied as unsigned high and low 32-bit words.</summary>
        public static int[] Decode(uint high, uint low)
        {
            if ((high & 0x80000000U) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(high), "Morton code must be non-negative.");
            }

            return DecodeWords(high, low);
        }

        private static int[] DecodeWords(uint high, uint low)
        {
            int[] coordinates = new int[3];
            for (int bit = 0; bit < BitsPerCoordinate; bit++)
            {
                int baseShift = bit * 3;
                coordinates[0] |= ReadBit(high, low, baseShift) << bit;
                coordinates[1] |= ReadBit(high, low, baseShift + 1) << bit;
                coordinates[2] |= ReadBit(high, low, baseShift + 2) << bit;
            }

            return coordinates;
        }

        private static int ReadBit(uint high, uint low, int position)
        {
            if (position < 32)
            {
                return (int)((low >> position) & 1U);
            }

            return (int)((high >> (position - 32)) & 1U);
        }

        /// <summary>Returns indices sorted by Morton code, stable on equal codes, without mutating inputs.</summary>
        public static int[] SortOrder(int[] x, int[] y, int[] z)
        {
            if (x == null)
            {
                throw new ArgumentNullException(nameof(x));
            }

            if (y == null)
            {
                throw new ArgumentNullException(nameof(y));
            }

            if (z == null)
            {
                throw new ArgumentNullException(nameof(z));
            }

            if (x.Length != y.Length || x.Length != z.Length)
            {
                throw new ArgumentException("Coordinate arrays must have equal lengths.");
            }

            int length = x.Length;
            int[] order = new int[length];
            long[] keys = new long[length];
            for (int index = 0; index < length; index++)
            {
                order[index] = index;
                keys[index] = Encode(x[index], y[index], z[index]);
            }

            int[] tempOrder = new int[length];
            long[] tempKeys = new long[length];
            MergeSort(order, keys, tempOrder, tempKeys, 0, length);
            return order;
        }

        private static void MergeSort(
            int[] order,
            long[] keys,
            int[] tempOrder,
            long[] tempKeys,
            int start,
            int end)
        {
            if (end - start < 2)
            {
                return;
            }

            int middle = (start + end) >> 1;
            MergeSort(order, keys, tempOrder, tempKeys, start, middle);
            MergeSort(order, keys, tempOrder, tempKeys, middle, end);
            int left = start;
            int right = middle;
            int write = start;
            while (left < middle && right < end)
            {
                if (keys[left] <= keys[right])
                {
                    tempOrder[write] = order[left];
                    tempKeys[write] = keys[left];
                    write++;
                    left++;
                }
                else
                {
                    tempOrder[write] = order[right];
                    tempKeys[write] = keys[right];
                    write++;
                    right++;
                }
            }

            while (left < middle)
            {
                tempOrder[write] = order[left];
                tempKeys[write] = keys[left];
                write++;
                left++;
            }

            while (right < end)
            {
                tempOrder[write] = order[right];
                tempKeys[write] = keys[right];
                write++;
                right++;
            }

            for (int index = 0; index < end - start; index++)
            {
                order[start + index] = tempOrder[start + index];
                keys[start + index] = tempKeys[start + index];
            }
        }
    }
}
