using System;
using System.IO;
using Dcp.IO;

namespace Dcp.Lossy
{
    /// <summary>One-dimensional k-means clustering transformer storing centroids and cluster assignments.</summary>
    public static class ClusteringTransformer
    {
        private static int Nearest(double[] centroids, double value)
        {
            int bestIndex = 0;
            double bestDistance = Math.Abs(value - centroids[0]);
            for (int index = 1; index < centroids.Length; index++)
            {
                double distance = Math.Abs(value - centroids[index]);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestIndex = index;
                }
            }

            return bestIndex;
        }

        /// <summary>Trains up to clusterCount centroids and writes the assignments.</summary>
        public static void WriteTo(IBitOutputStream output, double[] values, int clusterCount, int iterations)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values), "Values must not be null.");
            }

            if (clusterCount < 1 || clusterCount > 256)
            {
                throw new ArgumentOutOfRangeException(nameof(clusterCount), "Cluster count must be 1-256: " + clusterCount);
            }

            if (iterations < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(iterations), "Iterations cannot be negative.");
            }

            IBitOutputStream outStream = LossySupport.RequireOutput(output);
            double minimum = double.PositiveInfinity;
            double maximum = double.NegativeInfinity;
            for (int index = 0; index < values.Length; index++)
            {
                minimum = Math.Min(minimum, values[index]);
                maximum = Math.Max(maximum, values[index]);
            }

            if (values.Length == 0)
            {
                minimum = 0.0;
                maximum = 0.0;
            }

            int actualClusters = Math.Max(1, Math.Min(clusterCount, values.Length));
            double[] centroids = new double[actualClusters];
            for (int index = 0; index < actualClusters; index++)
            {
                centroids[index] = actualClusters == 1
                    ? (minimum + maximum) / 2.0
                    : minimum + (((maximum - minimum) * index) / (actualClusters - 1));
            }

            int[] assignments = new int[values.Length];
            for (int iteration = 0; iteration < iterations; iteration++)
            {
                double[] sums = new double[actualClusters];
                int[] counts = new int[actualClusters];
                for (int index = 0; index < values.Length; index++)
                {
                    int assignment = Nearest(centroids, values[index]);
                    assignments[index] = assignment;
                    sums[assignment] += values[index];
                    counts[assignment]++;
                }

                for (int cluster = 0; cluster < actualClusters; cluster++)
                {
                    if (counts[cluster] > 0)
                    {
                        centroids[cluster] = sums[cluster] / counts[cluster];
                    }
                }
            }

            for (int index = 0; index < values.Length; index++)
            {
                assignments[index] = Nearest(centroids, values[index]);
            }

            int bitsPerCluster = actualClusters <= 1
                ? 1
                : 32 - LossySupport.CountLeadingZeros32(actualClusters - 1);
            LossySupport.WriteInt32(outStream, values.Length);
            LossySupport.WriteInt32(outStream, actualClusters);
            LossySupport.WriteInt32(outStream, bitsPerCluster);
            for (int index = 0; index < actualClusters; index++)
            {
                LossySupport.WriteDouble(outStream, centroids[index]);
            }

            for (int index = 0; index < values.Length; index++)
            {
                LossySupport.WriteUnsigned(outStream, (ulong)assignments[index], bitsPerCluster);
            }
        }

        /// <summary>Reads centroids and assignments and reconstructs values.</summary>
        public static double[] ReadFrom(IBitInputStream input)
        {
            IBitInputStream source = LossySupport.RequireInput(input);
            int count = LossySupport.ReadInt32(source);
            int clusterCount = LossySupport.ReadInt32(source);
            int bitsPerCluster = LossySupport.ReadInt32(source);
            if (count < 0
                || clusterCount < 1
                || clusterCount > 256
                || bitsPerCluster < 1
                || bitsPerCluster > 8)
            {
                throw new InvalidDataException("Invalid clustering header.");
            }

            double[] centroids = new double[clusterCount];
            for (int index = 0; index < clusterCount; index++)
            {
                centroids[index] = LossySupport.ReadDouble(source);
            }

            double[] result = new double[count];
            for (int index = 0; index < count; index++)
            {
                ulong clusterValue = LossySupport.ReadUnsigned(source, bitsPerCluster);
                if (clusterValue >= (ulong)clusterCount)
                {
                    throw new InvalidDataException("Cluster index out of range: " + clusterValue);
                }

                result[index] = centroids[(int)clusterValue];
            }

            return result;
        }
    }
}
