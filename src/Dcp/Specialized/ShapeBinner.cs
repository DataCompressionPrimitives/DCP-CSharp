using System;

namespace Dcp.Specialized
{
    /// <summary>Bins shape sizes or scalar measurements into fixed-width histogram bins.</summary>
    public static class ShapeBinner
    {
        /// <summary>Counts values into the requested number of uniform bins over [minimum, maximum].</summary>
        public static int[] Bin(double[] values, double minimum, double maximum, int binCount)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            if (binCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(binCount), "Bin count must be >= 1: " + binCount);
            }

            if (maximum < minimum)
            {
                throw new ArgumentException("Maximum must be >= minimum.");
            }

            double range = maximum - minimum + 1.0;
            int[] histogram = new int[binCount];
            for (int index = 0; index < values.Length; index++)
            {
                double clamped = Math.Max(minimum, Math.Min(maximum, values[index]));
                int binIndex = (int)Math.Floor(((clamped - minimum) * binCount) / range);
                if (binIndex >= binCount)
                {
                    binIndex = binCount - 1;
                }

                if (binIndex < 0)
                {
                    binIndex = 0;
                }

                histogram[binIndex]++;
            }

            return histogram;
        }
    }
}
