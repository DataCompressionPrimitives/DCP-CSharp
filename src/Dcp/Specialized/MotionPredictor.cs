using System;

namespace Dcp.Specialized
{
    /// <summary>Block translation motion predictor for 8-bit frames.</summary>
    public static class MotionPredictor
    {
        /// <summary>Finds the integer translation minimizing boundary-clipped sum of absolute differences.</summary>
        public static int[] FindBestTranslation(byte[] previous, byte[] current, int width, int height, int searchRadius)
        {
            ValidateFrames(previous, current, width, height);
            if (searchRadius < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(searchRadius), "Search radius cannot be negative: " + searchRadius);
            }

            int bestDx = 0;
            int bestDy = 0;
            long bestSad = long.MaxValue;
            for (int dy = -searchRadius; dy <= searchRadius; dy++)
            {
                for (int dx = -searchRadius; dx <= searchRadius; dx++)
                {
                    long sad = 0;
                    int compared = 0;
                    for (int y = 0; y < height; y++)
                    {
                        int sourceY = y - dy;
                        if (sourceY < 0 || sourceY >= height)
                        {
                            continue;
                        }

                        for (int x = 0; x < width; x++)
                        {
                            int sourceX = x - dx;
                            if (sourceX < 0 || sourceX >= width)
                            {
                                continue;
                            }

                            sad += Math.Abs(current[(y * width) + x] - previous[(sourceY * width) + sourceX]);
                            compared++;
                        }
                    }

                    if (compared > 0 && sad < bestSad)
                    {
                        bestSad = sad;
                        bestDx = dx;
                        bestDy = dy;
                    }
                }
            }

            return new int[] { bestDx, bestDy };
        }

        /// <summary>Builds a motion-compensated prediction with zero fill outside the frame.</summary>
        public static byte[] Predict(byte[] previous, int width, int height, int dx, int dy)
        {
            ValidateFrame(previous, width, height, nameof(previous));
            byte[] prediction = new byte[width * height];
            for (int y = 0; y < height; y++)
            {
                int sourceY = y - dy;
                if (sourceY < 0 || sourceY >= height)
                {
                    continue;
                }

                for (int x = 0; x < width; x++)
                {
                    int sourceX = x - dx;
                    if (sourceX < 0 || sourceX >= width)
                    {
                        continue;
                    }

                    prediction[(y * width) + x] = previous[(sourceY * width) + sourceX];
                }
            }

            return prediction;
        }

        /// <summary>Computes the modulo-256 residual between current and motion prediction.</summary>
        public static byte[] Residual(byte[] previous, byte[] current, int width, int height, int dx, int dy)
        {
            ValidateFrames(previous, current, width, height);
            byte[] prediction = Predict(previous, width, height, dx, dy);
            byte[] residual = new byte[current.Length];
            for (int index = 0; index < current.Length; index++)
            {
                residual[index] = (byte)((current[index] - prediction[index]) & 0xff);
            }

            return residual;
        }

        /// <summary>Reconstructs a frame by adding the modulo-256 residual to the motion prediction.</summary>
        public static byte[] Reconstruct(byte[] previous, byte[] residual, int width, int height, int dx, int dy)
        {
            ValidateFrames(previous, residual, width, height);
            byte[] prediction = Predict(previous, width, height, dx, dy);
            byte[] reconstructed = new byte[residual.Length];
            for (int index = 0; index < residual.Length; index++)
            {
                reconstructed[index] = (byte)((prediction[index] + residual[index]) & 0xff);
            }

            return reconstructed;
        }

        private static void ValidateFrame(byte[] frame, int width, int height, string parameterName)
        {
            if (frame == null)
            {
                throw new ArgumentNullException(parameterName);
            }

            if (width <= 0 || height <= 0 || frame.Length != width * height)
            {
                throw new ArgumentException("Invalid frame dimensions or length.", parameterName);
            }
        }

        private static void ValidateFrames(byte[] first, byte[] second, int width, int height)
        {
            ValidateFrame(first, width, height, nameof(first));
            ValidateFrame(second, width, height, nameof(second));
        }
    }
}
