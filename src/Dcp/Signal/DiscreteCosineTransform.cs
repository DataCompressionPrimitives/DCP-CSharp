using System;

namespace Dcp.Signal
{
    /// <summary>Orthonormal DCT-II and inverse DCT-II transforms for one- and two-dimensional blocks.</summary>
    public static class DiscreteCosineTransform
    {
        /// <summary>Computes the orthonormal DCT-II of a one-dimensional signal.</summary>
        public static double[] Forward(double[] input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            int size = input.Length;
            double[] output = new double[size];
            if (size == 0)
            {
                return output;
            }

            double zeroScale = Math.Sqrt(1.0 / size);
            double scale = Math.Sqrt(2.0 / size);
            for (int k = 0; k < size; k++)
            {
                double sum = 0.0;
                for (int n = 0; n < size; n++)
                {
                    sum += input[n] * Math.Cos((Math.PI * (n + 0.5) * k) / size);
                }

                output[k] = sum * (k == 0 ? zeroScale : scale);
            }

            return output;
        }

        /// <summary>Computes the orthonormal inverse DCT-II (DCT-III) of spectral coefficients.</summary>
        public static double[] Inverse(double[] coefficients)
        {
            if (coefficients == null)
            {
                throw new ArgumentNullException(nameof(coefficients));
            }

            int size = coefficients.Length;
            double[] output = new double[size];
            if (size == 0)
            {
                return output;
            }

            double zeroScale = Math.Sqrt(1.0 / size);
            double scale = Math.Sqrt(2.0 / size);
            for (int n = 0; n < size; n++)
            {
                double sum = coefficients[0] * zeroScale;
                for (int k = 1; k < size; k++)
                {
                    sum += coefficients[k] * scale * Math.Cos((Math.PI * (n + 0.5) * k) / size);
                }

                output[n] = sum;
            }

            return output;
        }

        /// <summary>Computes the separable two-dimensional DCT-II of a square block.</summary>
        public static double[] Forward2D(double[] block, int size)
        {
            ValidateBlock(block, size);
            double[] temp = new double[block.Length];
            double[] row = new double[size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    row[x] = block[(y * size) + x];
                }

                double[] transformedRow = Forward(row);
                for (int x = 0; x < size; x++)
                {
                    temp[(y * size) + x] = transformedRow[x];
                }
            }

            double[] result = new double[block.Length];
            double[] column = new double[size];
            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    column[y] = temp[(y * size) + x];
                }

                double[] transformedColumn = Forward(column);
                for (int y = 0; y < size; y++)
                {
                    result[(y * size) + x] = transformedColumn[y];
                }
            }

            return result;
        }

        /// <summary>Computes the separable two-dimensional inverse DCT-II of a square block.</summary>
        public static double[] Inverse2D(double[] coefficients, int size)
        {
            ValidateBlock(coefficients, size);
            double[] temp = new double[coefficients.Length];
            double[] row = new double[size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    row[x] = coefficients[(y * size) + x];
                }

                double[] inverseRow = Inverse(row);
                for (int x = 0; x < size; x++)
                {
                    temp[(y * size) + x] = inverseRow[x];
                }
            }

            double[] result = new double[coefficients.Length];
            double[] column = new double[size];
            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    column[y] = temp[(y * size) + x];
                }

                double[] inverseColumn = Inverse(column);
                for (int y = 0; y < size; y++)
                {
                    result[(y * size) + x] = inverseColumn[y];
                }
            }

            return result;
        }

        private static void ValidateBlock(double[] block, int size)
        {
            if (block == null)
            {
                throw new ArgumentNullException(nameof(block));
            }

            if (size < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(size), "Block size must be positive: " + size);
            }

            if (block.Length != size * size)
            {
                throw new ArgumentException("Invalid DCT block dimensions.", nameof(block));
            }
        }
    }
}
