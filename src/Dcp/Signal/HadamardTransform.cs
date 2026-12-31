using System;

namespace Dcp.Signal
{
    /// <summary>Orthonormal Walsh-Hadamard transform for power-of-two length signals.</summary>
    public static class HadamardTransform
    {
        /// <summary>Computes the orthonormal Walsh-Hadamard transform.</summary>
        public static double[] Forward(double[] input)
        {
            return Transform(input);
        }

        /// <summary>Computes the inverse transform (identical to the forward transform).</summary>
        public static double[] Inverse(double[] input)
        {
            return Transform(input);
        }

        private static double[] Transform(double[] input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int length = input.Length;
            if (length == 0)
            {
                return new double[0];
            }

            if ((length & (length - 1)) != 0)
            {
                throw new ArgumentException("Hadamard length must be a power of two: " + length, nameof(input));
            }

            double[] result = new double[length];
            for (int index = 0; index < length; index++)
            {
                result[index] = input[index];
            }

            for (int span = 1; span < length; span *= 2)
            {
                for (int offset = 0; offset < length; offset += span * 2)
                {
                    for (int index = 0; index < span; index++)
                    {
                        double first = result[offset + index];
                        double second = result[offset + index + span];
                        result[offset + index] = first + second;
                        result[offset + index + span] = first - second;
                    }
                }
            }

            double normalization = Math.Sqrt(1.0 / length);
            for (int index = 0; index < length; index++)
            {
                result[index] *= normalization;
            }

            return result;
        }
    }
}
