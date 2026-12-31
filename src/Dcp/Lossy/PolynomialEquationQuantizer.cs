using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Fits a polynomial of a chosen degree to a signal using least squares.</summary>
    public static class PolynomialEquationQuantizer
    {
        private static double[] Solve(double[][] augmented)
        {
            int dimension = augmented.Length;
            double[][] matrix = new double[dimension][];
            for (int row = 0; row < dimension; row++)
            {
                matrix[row] = LossySupport.CopyOfNumbers(augmented[row], dimension + 1);
            }

            for (int column = 0; column < dimension; column++)
            {
                int pivot = column;
                for (int row = column + 1; row < dimension; row++)
                {
                    if (Math.Abs(matrix[row][column]) > Math.Abs(matrix[pivot][column]))
                    {
                        pivot = row;
                    }
                }

                if (Math.Abs(matrix[pivot][column]) < 1e-12)
                {
                    continue;
                }

                double[] swap = matrix[column];
                matrix[column] = matrix[pivot];
                matrix[pivot] = swap;
                double divisor = matrix[column][column];
                for (int entry = column; entry <= dimension; entry++)
                {
                    matrix[column][entry] /= divisor;
                }

                for (int row = 0; row < dimension; row++)
                {
                    if (row == column)
                    {
                        continue;
                    }

                    double factor = matrix[row][column];
                    if (factor == 0.0)
                    {
                        continue;
                    }

                    for (int entry = column; entry <= dimension; entry++)
                    {
                        matrix[row][entry] -= factor * matrix[column][entry];
                    }
                }
            }

            double[] solution = new double[dimension];
            for (int index = 0; index < dimension; index++)
            {
                solution[index] = matrix[index][dimension];
            }

            return solution;
        }

        /// <summary>Fits a polynomial of degree 0-8 and writes its coefficients.</summary>
        public static void WriteTo(IBitOutputStream output, double[] values, int degree)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            if (degree < 0 || degree > 8)
            {
                throw new ArgumentOutOfRangeException(nameof(degree), "Degree must be 0-8: " + degree);
            }

            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            double[] coefficients;
            if (degree == 1)
            {
                coefficients = RegressionTransformer.FitLinear(values);
            }
            else
            {
                int dimension = degree + 1;
                double[][] matrix = new double[dimension][];
                for (int row = 0; row < dimension; row++)
                {
                    double[] matrixRow = new double[dimension + 1];
                    for (int column = 0; column < dimension; column++)
                    {
                        double sum = 0.0;
                        for (int index = 0; index < values.Length; index++)
                        {
                            sum += Math.Pow(index, row + column);
                        }

                        matrixRow[column] = sum;
                    }

                    double rhs = 0.0;
                    for (int index = 0; index < values.Length; index++)
                    {
                        rhs += values[index] * Math.Pow(index, row);
                    }

                    matrixRow[dimension] = rhs;
                    matrix[row] = matrixRow;
                }

                coefficients = Solve(matrix);
            }

            LossySupport.WriteInt32(outStream, values.Length);
            LossySupport.WriteInt32(outStream, degree);
            LossySupport.WriteDoubles(outStream, coefficients);
        }

        /// <summary>Reads polynomial coefficients and evaluates them at integer indices.</summary>
        public static double[] ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int count = LossySupport.ReadInt32(source);
            int degree = LossySupport.ReadInt32(source);
            double[] coefficients = LossySupport.ReadDoubles(source);
            if (count < 0
                || degree < 0
                || degree > 8
                || coefficients.Length != degree + 1)
            {
                throw new InvalidDataException("Invalid polynomial header.");
            }

            double[] result = new double[count];
            for (int index = 0; index < count; index++)
            {
                double value = 0.0;
                double power = 1.0;
                for (int coefficientIndex = 0; coefficientIndex < coefficients.Length; coefficientIndex++)
                {
                    value += coefficients[coefficientIndex] * power;
                    power *= index;
                }

                result[index] = value;
            }

            return result;
        }
    }
}
