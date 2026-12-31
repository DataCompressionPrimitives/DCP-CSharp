using System;
using System.Collections.Generic;

namespace Dcp.Specialized
{
    /// <summary>Error-bounded keyframe decimation for scalar or vector animation samples.</summary>
    public static class KeyframeDecimator
    {
        /// <summary>Selects greedy farthest keyframes whose linear interpolation stays within maxError.</summary>
        public static int[] SelectKeyframes(double[] times, double[][] values, double maxError)
        {
            Validate(times, values, maxError);
            if (times.Length == 0)
            {
                return new int[0];
            }

            List<int> kept = new List<int>();
            kept.Add(0);
            int anchor = 0;
            while (anchor < times.Length - 1)
            {
                int farthest = anchor + 1;
                for (int candidate = anchor + 2; candidate < times.Length; candidate++)
                {
                    if (WithinError(times, values, anchor, candidate, maxError))
                    {
                        farthest = candidate;
                    }
                    else
                    {
                        break;
                    }
                }

                kept.Add(farthest);
                anchor = farthest;
            }

            return kept.ToArray();
        }

        /// <summary>Linearly reconstructs all sample rows from the selected keyframes.</summary>
        public static double[][] Reconstruct(double[] times, double[][] values, int[] keyframes)
        {
            if (times == null)
            {
                throw new ArgumentNullException(nameof(times));
            }

            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            if (keyframes == null)
            {
                throw new ArgumentNullException(nameof(keyframes));
            }

            Validate(times, values, 0.0);
            if (keyframes.Length == 0)
            {
                if (times.Length != 0)
                {
                    throw new ArgumentException("Keyframes must not be empty.", nameof(keyframes));
                }

                return new double[0][];
            }

            for (int index = 0; index < keyframes.Length; index++)
            {
                if (keyframes[index] < 0 || keyframes[index] >= times.Length ||
                    (index > 0 && keyframes[index] <= keyframes[index - 1]))
                {
                    throw new ArgumentException("Keyframe indices must be increasing and valid.", nameof(keyframes));
                }
            }

            double[][] result = new double[times.Length][];
            int segment = 0;
            for (int sample = 0; sample < times.Length; sample++)
            {
                while (segment + 2 < keyframes.Length && keyframes[segment + 1] < sample)
                {
                    segment++;
                }

                int left = keyframes[segment];
                int right = keyframes[Math.Min(segment + 1, keyframes.Length - 1)];
                if (left == right || sample == left)
                {
                    result[sample] = CopyRow(values[left]);
                }
                else if (sample == right)
                {
                    result[sample] = CopyRow(values[right]);
                }
                else
                {
                    double alpha = (times[sample] - times[left]) / (times[right] - times[left]);
                    double[] row = new double[values[left].Length];
                    for (int dimension = 0; dimension < values[left].Length; dimension++)
                    {
                        row[dimension] = values[left][dimension] +
                            (alpha * (values[right][dimension] - values[left][dimension]));
                    }

                    result[sample] = row;
                }
            }

            return result;
        }

        private static double[] CopyRow(double[] row)
        {
            double[] copy = new double[row.Length];
            Array.Copy(row, copy, row.Length);
            return copy;
        }

        private static bool WithinError(double[] times, double[][] values, int left, int right, double maxError)
        {
            double duration = times[right] - times[left];
            for (int sample = left + 1; sample < right; sample++)
            {
                double alpha = (times[sample] - times[left]) / duration;
                double squared = 0.0;
                for (int dimension = 0; dimension < values[left].Length; dimension++)
                {
                    double interpolated = values[left][dimension] +
                        (alpha * (values[right][dimension] - values[left][dimension]));
                    double error = values[sample][dimension] - interpolated;
                    squared += error * error;
                }

                if (Math.Sqrt(squared) > maxError)
                {
                    return false;
                }
            }

            return true;
        }

        private static void Validate(double[] times, double[][] values, double maxError)
        {
            if (times == null)
            {
                throw new ArgumentNullException(nameof(times));
            }

            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            if (times.Length != values.Length)
            {
                throw new ArgumentException("Times and values must have equal lengths.");
            }

            if (!(maxError >= 0.0) || double.IsNaN(maxError) || double.IsInfinity(maxError))
            {
                throw new ArgumentOutOfRangeException(nameof(maxError), "Max error must be non-negative and finite.");
            }

            if (values.Length == 0)
            {
                return;
            }

            if (values[0] == null)
            {
                throw new ArgumentException("Value rows must not be null.", nameof(values));
            }

            int dimensions = values[0].Length;
            for (int index = 0; index < times.Length; index++)
            {
                if (index > 0 && !(times[index] > times[index - 1]))
                {
                    throw new ArgumentException("Times must be strictly increasing.", nameof(times));
                }

                double[] row = values[index];
                if (row == null || row.Length != dimensions)
                {
                    throw new ArgumentException("Value rows must have equal dimensions.", nameof(values));
                }
            }
        }
    }
}
