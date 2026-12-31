using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Eigenvalue (PCA-style) sampler using iterative power iteration and deflation.</summary>
    public static class EigenvalueSampler
    {
        private const int PowerIterations = 64;

        private sealed class Projection
        {
            public int Rows;
            public int Dimension;
            public int Components;
            public double[] Mean;
            public double[][] Basis;
            public double[][] Projections;
        }

        private static double[] Multiply(double[][] matrix, double[] vector)
        {
            double[] result = new double[vector.Length];
            for (int row = 0; row < vector.Length; row++)
            {
                double sum = 0.0;
                for (int column = 0; column < vector.Length; column++)
                {
                    sum += matrix[row][column] * vector[column];
                }

                result[row] = sum;
            }

            return result;
        }

        private static double Dot(double[] first, double[] second)
        {
            double sum = 0.0;
            for (int index = 0; index < first.Length; index++)
            {
                sum += first[index] * second[index];
            }

            return sum;
        }

        private static double VectorNorm(double[] values)
        {
            return Math.Sqrt(Dot(values, values));
        }

        private static double[][] Reconstruct(
            int rows,
            int dimension,
            int components,
            double[] mean,
            double[][] basis,
            double[][] projections)
        {
            double[][] result = new double[rows][];
            for (int row = 0; row < rows; row++)
            {
                double[] reconstructed = LossySupport.CopyOfNumbers(mean, dimension);
                for (int component = 0; component < components; component++)
                {
                    for (int dim = 0; dim < dimension; dim++)
                    {
                        reconstructed[dim] += projections[row][component] * basis[component][dim];
                    }
                }

                result[row] = reconstructed;
            }

            return result;
        }

        private static Projection ComputeProjection(double[][] data, int components)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data), "Data must not be null.");
            }

            if (data.Length == 0)
            {
                return new Projection
                {
                    Rows = 0,
                    Dimension = 0,
                    Components = 0,
                    Mean = new double[0],
                    Basis = new double[0][],
                    Projections = new double[0][]
                };
            }

            if (data[0] == null)
            {
                throw new ArgumentException("Data row must not be null.", nameof(data));
            }

            int dimension = data[0].Length;
            if (dimension == 0)
            {
                throw new ArgumentException("Dimension must be positive.", nameof(data));
            }

            if (components < 0 || components > dimension)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(components),
                    "Components must be in range 0-" + dimension + ": " + components);
            }

            int rows = data.Length;
            double[] mean = new double[dimension];
            for (int row = 0; row < rows; row++)
            {
                double[] values = data[row];
                if (values == null)
                {
                    throw new ArgumentException("Data row must not be null.", nameof(data));
                }

                for (int dim = 0; dim < dimension; dim++)
                {
                    mean[dim] += values[dim];
                }
            }

            for (int dim = 0; dim < dimension; dim++)
            {
                mean[dim] /= rows;
            }

            double[][] covariance = new double[dimension][];
            for (int first = 0; first < dimension; first++)
            {
                covariance[first] = new double[dimension];
            }

            for (int row = 0; row < rows; row++)
            {
                double[] values = data[row];
                for (int first = 0; first < dimension; first++)
                {
                    double centeredFirst = values[first] - mean[first];
                    for (int second = first; second < dimension; second++)
                    {
                        covariance[first][second] += centeredFirst * (values[second] - mean[second]);
                    }
                }
            }

            for (int first = 0; first < dimension; first++)
            {
                for (int second = first; second < dimension; second++)
                {
                    covariance[first][second] /= rows;
                    covariance[second][first] = covariance[first][second];
                }
            }

            double[][] basis = new double[components][];
            for (int component = 0; component < components; component++)
            {
                double[] vector = new double[dimension];
                vector[component % dimension] = 1.0;
                for (int iteration = 0; iteration < PowerIterations; iteration++)
                {
                    double[] next = Multiply(covariance, vector);
                    double normValue = VectorNorm(next);
                    if (normValue < 1e-12)
                    {
                        vector = new double[dimension];
                        break;
                    }

                    for (int dim = 0; dim < dimension; dim++)
                    {
                        vector[dim] = next[dim] / normValue;
                    }
                }

                double eigenvalue = Dot(vector, Multiply(covariance, vector));
                basis[component] = vector;
                for (int first = 0; first < dimension; first++)
                {
                    for (int second = 0; second < dimension; second++)
                    {
                        covariance[first][second] -= eigenvalue * vector[first] * vector[second];
                    }
                }
            }

            double[][] projections = new double[rows][];
            for (int row = 0; row < rows; row++)
            {
                double[] rowProjections = new double[components];
                for (int component = 0; component < components; component++)
                {
                    double projection = 0.0;
                    for (int dim = 0; dim < dimension; dim++)
                    {
                        projection += (data[row][dim] - mean[dim]) * basis[component][dim];
                    }

                    rowProjections[component] = projection;
                }

                projections[row] = rowProjections;
            }

            return new Projection
            {
                Rows = rows,
                Dimension = dimension,
                Components = components,
                Mean = mean,
                Basis = basis,
                Projections = projections
            };
        }

        /// <summary>Projects the data onto principal components and reconstructs the approximation.</summary>
        public static double[][] Sample(double[][] data, int components)
        {
            Projection projection = ComputeProjection(data, components);
            return Reconstruct(
                projection.Rows,
                projection.Dimension,
                projection.Components,
                projection.Mean,
                projection.Basis,
                projection.Projections);
        }

        /// <summary>Writes the mean, basis vectors and projections.</summary>
        public static void WriteTo(IBitOutputStream output, double[][] data, int components)
        {
            Projection projection = ComputeProjection(data, components);
            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            LossySupport.WriteInt32(outStream, projection.Rows);
            LossySupport.WriteInt32(outStream, projection.Dimension);
            LossySupport.WriteInt32(outStream, projection.Components);
            if (projection.Rows == 0 && projection.Dimension == 0)
            {
                return;
            }

            LossySupport.WriteDoubles(outStream, projection.Mean);
            for (int component = 0; component < projection.Basis.Length; component++)
            {
                LossySupport.WriteDoubles(outStream, projection.Basis[component]);
            }

            for (int row = 0; row < projection.Projections.Length; row++)
            {
                LossySupport.WriteDoubles(outStream, projection.Projections[row]);
            }
        }

        /// <summary>Reads a projection and reconstructs the approximated data.</summary>
        public static double[][] ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int rows = LossySupport.ReadInt32(source);
            int dimension = LossySupport.ReadInt32(source);
            int components = LossySupport.ReadInt32(source);
            if (rows == 0 && dimension == 0)
            {
                return new double[0][];
            }

            if (rows < 0 || dimension < 1 || components < 0 || components > dimension)
            {
                throw new InvalidDataException("Invalid eigenvalue sampler header.");
            }

            double[] mean = LossySupport.ReadDoubles(source);
            if (mean.Length != dimension)
            {
                throw new InvalidDataException("Invalid mean dimension.");
            }

            double[][] basis = new double[components][];
            for (int component = 0; component < components; component++)
            {
                double[] vector = LossySupport.ReadDoubles(source);
                if (vector.Length != dimension)
                {
                    throw new InvalidDataException("Invalid basis vector dimension.");
                }

                basis[component] = vector;
            }

            double[][] projections = new double[rows][];
            for (int row = 0; row < rows; row++)
            {
                double[] rowProjection = LossySupport.ReadDoubles(source);
                if (rowProjection.Length != components)
                {
                    throw new InvalidDataException("Invalid projection dimension.");
                }

                projections[row] = rowProjection;
            }

            return Reconstruct(rows, dimension, components, mean, basis, projections);
        }
    }
}
