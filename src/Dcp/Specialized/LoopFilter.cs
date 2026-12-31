using System;

namespace Dcp.Specialized
{
    /// <summary>Simple low-pass deblocking filter across block boundaries for grayscale frames.</summary>
    public static class LoopFilter
    {
        /// <summary>Smooths pixels across block edges whose difference is within the threshold.</summary>
        public static void Deblock(byte[] frame, int width, int height, int blockSize, double threshold)
        {
            if (frame == null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            if (width <= 0 || height <= 0 || frame.Length != width * height)
            {
                throw new ArgumentException("Invalid loop filter frame.");
            }

            if (blockSize < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(blockSize), "Block size must be positive.");
            }

            if (threshold <= 0)
            {
                return;
            }

            for (int y = 0; y < height; y++)
            {
                for (int x = blockSize; x < width; x += blockSize)
                {
                    int leftIndex = (y * width) + x - 1;
                    int rightIndex = (y * width) + x;
                    Smooth(frame, leftIndex, rightIndex, threshold);
                }
            }

            for (int y = blockSize; y < height; y += blockSize)
            {
                for (int x = 0; x < width; x++)
                {
                    int topIndex = ((y - 1) * width) + x;
                    int bottomIndex = (y * width) + x;
                    Smooth(frame, topIndex, bottomIndex, threshold);
                }
            }
        }

        private static void Smooth(byte[] frame, int firstIndex, int secondIndex, double threshold)
        {
            int first = frame[firstIndex];
            int second = frame[secondIndex];
            if (Math.Abs(first - second) <= threshold)
            {
                frame[firstIndex] = (byte)(((3 * first) + second + 2) / 4);
                frame[secondIndex] = (byte)(((3 * second) + first + 2) / 4);
            }
        }
    }
}
