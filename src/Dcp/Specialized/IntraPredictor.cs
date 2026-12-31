using System;

namespace Dcp.Specialized
{
    /// <summary>Simple intra prediction modes for square grayscale blocks.</summary>
    public static class IntraPredictor
    {
        /// <summary>DC prediction mode.</summary>
        public const int DC = 0;

        /// <summary>Planar prediction mode.</summary>
        public const int PLANAR = 1;

        /// <summary>Vertical prediction mode.</summary>
        public const int VERTICAL = 2;

        /// <summary>Horizontal prediction mode.</summary>
        public const int HORIZONTAL = 3;

        /// <summary>Number of supported prediction modes.</summary>
        public const int MODE_COUNT = 4;

        /// <summary>Predicts a square block using DC, Planar, Vertical or Horizontal intra prediction.</summary>
        public static byte[] Predict(byte[] frame, int width, int height, int x, int y, int blockSize, int mode, int fallback)
        {
            Validate(frame, width, height, x, y, blockSize, mode);
            byte[] prediction = new byte[blockSize * blockSize];
            int[] top = new int[blockSize];
            int[] left = new int[blockSize];
            bool hasTop = false;
            bool hasLeft = false;
            int sum = 0;
            int count = 0;
            if (y > 0)
            {
                hasTop = true;
                for (int index = 0; index < blockSize; index++)
                {
                    top[index] = frame[((y - 1) * width) + x + index];
                    sum += top[index];
                    count++;
                }
            }

            if (x > 0)
            {
                hasLeft = true;
                for (int index = 0; index < blockSize; index++)
                {
                    left[index] = frame[((y + index) * width) + x - 1];
                    sum += left[index];
                    count++;
                }
            }

            int dc = count == 0 ? fallback : (sum + (count / 2)) / count;
            for (int row = 0; row < blockSize; row++)
            {
                for (int column = 0; column < blockSize; column++)
                {
                    int value;
                    switch (mode)
                    {
                        case DC:
                            value = dc;
                            break;
                        case PLANAR:
                            if (hasTop && hasLeft)
                            {
                                value = (top[column] + left[row]) / 2;
                            }
                            else if (hasTop)
                            {
                                value = top[column];
                            }
                            else if (hasLeft)
                            {
                                value = left[row];
                            }
                            else
                            {
                                value = fallback;
                            }

                            break;
                        case VERTICAL:
                            value = hasTop ? top[column] : fallback;
                            break;
                        case HORIZONTAL:
                            value = hasLeft ? left[row] : fallback;
                            break;
                        default:
                            throw new ArgumentOutOfRangeException(nameof(mode), "Unknown intra prediction mode: " + mode);
                    }

                    if (value < 0)
                    {
                        value = 0;
                    }
                    else if (value > 255)
                    {
                        value = 255;
                    }

                    prediction[(row * blockSize) + column] = (byte)value;
                }
            }

            return prediction;
        }

        private static void Validate(byte[] frame, int width, int height, int x, int y, int blockSize, int mode)
        {
            if (frame == null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            if (width <= 0 || height <= 0 || frame.Length != width * height)
            {
                throw new ArgumentException("Invalid intra prediction frame.");
            }

            if (blockSize < 1 || x < 0 || y < 0 || x + blockSize > width || y + blockSize > height)
            {
                throw new ArgumentException("Invalid intra prediction block bounds.");
            }

            if (mode < 0 || mode >= MODE_COUNT)
            {
                throw new ArgumentOutOfRangeException(nameof(mode), "Unknown intra prediction mode: " + mode);
            }
        }
    }
}
