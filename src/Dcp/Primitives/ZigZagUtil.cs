using System;

namespace Dcp.Primitives
{
    /// <summary>
    /// Shared ZigZag integer mappings and square scan-order permutation.
    /// </summary>
    public static class ZigZagUtil
    {
        /// <summary>Encodes a signed 32-bit integer with ZigZag.</summary>
        public static uint ZigZagEncode32(int value)
        {
            return unchecked((uint)((value << 1) ^ (value >> 31)));
        }

        /// <summary>Decodes a ZigZag-encoded 32-bit integer.</summary>
        public static int ZigZagDecode32(uint encoded)
        {
            return unchecked((int)((encoded >> 1) ^ (uint)-(int)(encoded & 1U)));
        }

        /// <summary>Encodes a signed 64-bit integer with ZigZag.</summary>
        public static ulong ZigZagEncode(long value)
        {
            return unchecked((ulong)((value << 1) ^ (value >> 63)));
        }

        /// <summary>Decodes a ZigZag-encoded 64-bit integer.</summary>
        public static long ZigZagDecode(ulong encoded)
        {
            return unchecked((long)((encoded >> 1) ^ (ulong)-(long)(encoded & 1UL)));
        }

        /// <summary>Returns row-major indices of a square matrix in diagonal ZigZag scan order.</summary>
        public static int[] ZigZagOrder(int size)
        {
            if (size < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(size), "Matrix size must be positive: " + size);
            }

            int[] order = new int[size * size];
            int position = 0;
            for (int diagonal = 0; diagonal <= 2 * (size - 1); diagonal++)
            {
                int low = Math.Max(0, diagonal - (size - 1));
                int high = Math.Min(diagonal, size - 1);
                if ((diagonal & 1) == 0)
                {
                    for (int x = low; x <= high; x++)
                    {
                        int y = diagonal - x;
                        order[position++] = (y * size) + x;
                    }
                }
                else
                {
                    for (int x = high; x >= low; x--)
                    {
                        int y = diagonal - x;
                        order[position++] = (y * size) + x;
                    }
                }
            }

            return order;
        }
    }
}
