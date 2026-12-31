using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>Vector quantizer using k-means codebook training and index assignment.</summary>
    public static class VectorQuantizer
    {
        private static int Nearest(double[][] centroids, double[] vector)
        {
            int bestIndex = 0;
            double bestDistance = Distance(centroids[0], vector);
            for (int index = 1; index < centroids.Length; index++)
            {
                double currentDistance = Distance(centroids[index], vector);
                if (currentDistance < bestDistance)
                {
                    bestDistance = currentDistance;
                    bestIndex = index;
                }
            }

            return bestIndex;
        }

        private static double Distance(double[] first, double[] second)
        {
            double sum = 0.0;
            for (int dimension = 0; dimension < first.Length; dimension++)
            {
                double difference = first[dimension] - second[dimension];
                sum += difference * difference;
            }

            return sum;
        }

        /// <summary>Trains a codebook and writes centroids and assignments.</summary>
        public static void WriteTo(IBitOutputStream output, double[][] vectors, int codebookSize, int iterations)
        {
            if (vectors == null)
            {
                throw new ArgumentNullException(nameof(vectors), "Vectors must not be null.");
            }

            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            if (vectors.Length == 0)
            {
                LossySupport.WriteInt32(outStream, 0);
                LossySupport.WriteInt32(outStream, 0);
                LossySupport.WriteInt32(outStream, 1);
                return;
            }

            if (vectors[0] == null)
            {
                throw new ArgumentException("Vector row is null.", nameof(vectors));
            }

            int dimension = vectors[0].Length;
            if (dimension == 0)
            {
                throw new ArgumentException("Vector dimension must be positive.", nameof(vectors));
            }

            if (codebookSize < 1 || codebookSize > 256)
            {
                throw new ArgumentOutOfRangeException(nameof(codebookSize), "Codebook size must be 1-256: " + codebookSize);
            }

            if (iterations < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(iterations), "Iterations cannot be negative.");
            }

            int actualSize = Math.Min(codebookSize, vectors.Length);
            double[][] centroids = new double[actualSize][];
            for (int cluster = 0; cluster < actualSize; cluster++)
            {
                double[] row = vectors[cluster];
                if (row == null || row.Length < dimension)
                {
                    throw new ArgumentException("Vector dimension mismatch.", nameof(vectors));
                }

                centroids[cluster] = LossySupport.CopyOfNumbers(row, dimension);
            }

            int[] assignments = new int[vectors.Length];
            for (int iteration = 0; iteration < iterations; iteration++)
            {
                double[][] sums = new double[actualSize][];
                int[] counts = new int[actualSize];
                for (int cluster = 0; cluster < actualSize; cluster++)
                {
                    sums[cluster] = new double[dimension];
                }

                for (int index = 0; index < vectors.Length; index++)
                {
                    double[] row = vectors[index];
                    if (row == null || row.Length < dimension)
                    {
                        throw new ArgumentException("Vector dimension mismatch.", nameof(vectors));
                    }

                    int nearest = Nearest(centroids, row);
                    assignments[index] = nearest;
                    counts[nearest]++;
                    for (int dim = 0; dim < dimension; dim++)
                    {
                        sums[nearest][dim] += row[dim];
                    }
                }

                for (int cluster = 0; cluster < actualSize; cluster++)
                {
                    if (counts[cluster] > 0)
                    {
                        for (int dim = 0; dim < dimension; dim++)
                        {
                            centroids[cluster][dim] = sums[cluster][dim] / counts[cluster];
                        }
                    }
                }
            }

            for (int index = 0; index < vectors.Length; index++)
            {
                double[] row = vectors[index];
                if (row == null || row.Length < dimension)
                {
                    throw new ArgumentException("Vector dimension mismatch.", nameof(vectors));
                }

                assignments[index] = Nearest(centroids, row);
            }

            int bitsPerIndex = actualSize <= 1
                ? 1
                : 32 - LossySupport.CountLeadingZeros32(actualSize - 1);
            LossySupport.WriteInt32(outStream, vectors.Length);
            LossySupport.WriteInt32(outStream, dimension);
            LossySupport.WriteInt32(outStream, actualSize);
            LossySupport.WriteInt32(outStream, bitsPerIndex);
            for (int cluster = 0; cluster < centroids.Length; cluster++)
            {
                for (int dim = 0; dim < dimension; dim++)
                {
                    LossySupport.WriteDouble(outStream, centroids[cluster][dim]);
                }
            }

            for (int index = 0; index < vectors.Length; index++)
            {
                LossySupport.WriteUnsigned(outStream, (ulong)assignments[index], bitsPerIndex);
            }
        }

        /// <summary>Reads centroids and assignments and reconstructs quantized vectors.</summary>
        public static double[][] ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int vectorCount = LossySupport.ReadInt32(source);
            int dimension = LossySupport.ReadInt32(source);
            int codebookSize = LossySupport.ReadInt32(source);
            if (vectorCount == 0 && dimension == 0)
            {
                return new double[0][];
            }

            if (vectorCount < 0
                || dimension < 1
                || codebookSize < 1
                || codebookSize > 256)
            {
                throw new InvalidDataException("Invalid vector quantizer header.");
            }

            int bitsPerIndex = LossySupport.ReadInt32(source);
            if (bitsPerIndex < 1 || bitsPerIndex > 8)
            {
                throw new InvalidDataException("Invalid vector index width.");
            }

            double[][] centroids = new double[codebookSize][];
            for (int cluster = 0; cluster < codebookSize; cluster++)
            {
                double[] centroid = new double[dimension];
                for (int dim = 0; dim < dimension; dim++)
                {
                    centroid[dim] = LossySupport.ReadDouble(source);
                }

                centroids[cluster] = centroid;
            }

            double[][] result = new double[vectorCount][];
            for (int index = 0; index < vectorCount; index++)
            {
                ulong clusterValue = LossySupport.ReadUnsigned(source, bitsPerIndex);
                if (clusterValue >= (ulong)codebookSize)
                {
                    throw new InvalidDataException("Vector index out of range: " + clusterValue);
                }

                result[index] = LossySupport.CopyOfNumbers(centroids[(int)clusterValue], dimension);
            }

            return result;
        }
    }
}
