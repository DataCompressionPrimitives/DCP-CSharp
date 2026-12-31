using System;

namespace Dcp.Graphics
{
    /// <summary>Immutable feature index for nearest-neighbour motion-matching queries.</summary>
    public sealed class MotionMatchingIndex
    {
        private readonly double[][] featureRows;
        private readonly int featureDimensions;

        /// <summary>Creates an index from non-empty equal-dimension finite feature rows.</summary>
        public MotionMatchingIndex(double[][] features)
        {
            if (features == null || features.Length == 0)
            {
                throw new ArgumentException("Features must not be null or empty.", nameof(features));
            }

            double[] firstRow = features[0];
            if (firstRow == null)
            {
                throw new ArgumentException("Feature rows must have equal dimensions.", nameof(features));
            }

            featureDimensions = firstRow.Length;
            if (featureDimensions <= 0)
            {
                throw new ArgumentException("Feature dimension must be positive.", nameof(features));
            }

            featureRows = new double[features.Length][];
            for (int row = 0; row < features.Length; row++)
            {
                double[] featureRow = features[row];
                if (featureRow == null || featureRow.Length != featureDimensions)
                {
                    throw new ArgumentException("Feature rows must have equal dimensions.", nameof(features));
                }

                double[] values = new double[featureDimensions];
                for (int column = 0; column < featureDimensions; column++)
                {
                    double value = GraphicsSupport.ToFloat32(featureRow[column]);
                    if (!GraphicsSupport.IsFiniteNumber(value))
                    {
                        throw new ArgumentException("Feature values must be finite.", nameof(features));
                    }

                    values[column] = value;
                }

                featureRows[row] = values;
            }
        }

        /// <summary>Returns the number of indexed feature rows.</summary>
        public int Size()
        {
            return featureRows.Length;
        }

        /// <summary>Returns the feature dimension.</summary>
        public int Dimensions()
        {
            return featureDimensions;
        }

        private static double Distance(double[] a, double[] b)
        {
            double squared = 0.0;
            for (int index = 0; index < a.Length; index++)
            {
                double difference = a[index] - b[index];
                squared += difference * difference;
            }

            return Math.Sqrt(squared);
        }

        /// <summary>Returns the nearest feature row and Euclidean distance for a query.</summary>
        public Match FindNearest(double[] query)
        {
            if (query == null || query.Length != featureDimensions)
            {
                throw new ArgumentException("Query must match the feature dimension.", nameof(query));
            }

            double[] queryValues = new double[query.Length];
            for (int index = 0; index < query.Length; index++)
            {
                double value = GraphicsSupport.ToFloat32(query[index]);
                if (!GraphicsSupport.IsFiniteNumber(value))
                {
                    throw new ArgumentException("Query values must be finite.", nameof(query));
                }

                queryValues[index] = value;
            }

            int best = 0;
            double bestDistance = Distance(featureRows[0], queryValues);
            for (int row = 1; row < featureRows.Length; row++)
            {
                double candidate = Distance(featureRows[row], queryValues);
                if (candidate < bestDistance)
                {
                    bestDistance = candidate;
                    best = row;
                }
            }

            return new Match(best, bestDistance);
        }

        /// <summary>Immutable nearest-neighbour match result.</summary>
        public sealed class Match
        {
            private readonly int matchIndex;
            private readonly double matchDistance;

            /// <summary>Creates a match result.</summary>
            public Match(int index, double distance)
            {
                matchIndex = index;
                matchDistance = distance;
            }

            /// <summary>Returns the matched feature row index.</summary>
            public int Index()
            {
                return matchIndex;
            }

            /// <summary>Returns the Euclidean match distance.</summary>
            public double Distance()
            {
                return matchDistance;
            }
        }
    }
}
