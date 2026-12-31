using System;
using System.Collections.Generic;

namespace Dcp.Specialized
{
    /// <summary>Finds the dominant background byte and optional foreground positions in a frame.</summary>
    public static class BackgroundValueFinder
    {
        /// <summary>Returns the most frequent byte value, breaking ties toward the smaller value.</summary>
        public static int FindBackgroundValue(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (data.Length == 0)
            {
                throw new ArgumentException("Data must not be empty.", nameof(data));
            }

            int[] counts = new int[256];
            for (int index = 0; index < data.Length; index++)
            {
                counts[data[index]]++;
            }

            int bestValue = 0;
            for (int symbol = 1; symbol < 256; symbol++)
            {
                if (counts[symbol] > counts[bestValue])
                {
                    bestValue = symbol;
                }
            }

            return bestValue;
        }

        /// <summary>Counts bytes equal to the supplied background byte.</summary>
        public static int CountBackground(byte[] data, int background)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            int count = 0;
            byte target = (byte)(background & 0xff);
            for (int index = 0; index < data.Length; index++)
            {
                if (data[index] == target)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Returns the positions whose byte differs from the supplied background byte.</summary>
        public static int[] FindForegroundIndices(byte[] data, int background)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            byte target = (byte)(background & 0xff);
            List<int> indices = new List<int>();
            for (int index = 0; index < data.Length; index++)
            {
                if (data[index] != target)
                {
                    indices.Add(index);
                }
            }

            return indices.ToArray();
        }
    }
}
