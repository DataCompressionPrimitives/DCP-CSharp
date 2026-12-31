using System;

namespace Dcp.Audio
{
    /// <summary>Immutable RVQ selection result.</summary>
    public sealed class FactorizedRvqResult
    {
        private readonly int[] indicesValue;
        private readonly double[] reconstructionValue;

        /// <summary>Creates a result from selected stage indices and reconstruction.</summary>
        public FactorizedRvqResult(int[] indices, double[] reconstruction)
        {
            if (indices == null)
            {
                throw new ArgumentNullException(nameof(indices));
            }

            if (reconstruction == null)
            {
                throw new ArgumentNullException(nameof(reconstruction));
            }

            indicesValue = new int[indices.Length];
            Array.Copy(indices, indicesValue, indices.Length);
            reconstructionValue = new double[reconstruction.Length];
            Array.Copy(reconstruction, reconstructionValue, reconstruction.Length);
        }

        /// <summary>Returns a copy of the selected codebook indices per stage.</summary>
        public int[] Indices()
        {
            int[] copy = new int[indicesValue.Length];
            Array.Copy(indicesValue, copy, indicesValue.Length);
            return copy;
        }

        /// <summary>Returns a copy of the reconstructed vector.</summary>
        public double[] Reconstruction()
        {
            double[] copy = new double[reconstructionValue.Length];
            Array.Copy(reconstructionValue, copy, reconstructionValue.Length);
            return copy;
        }
    }

    /// <summary>
    /// L2-normalized factorized residual vector quantization (RVQ).
    /// Codebooks contain unit-norm candidates; each stage selects the nearest candidate and subtracts
    /// it from the residual, or marks the stage as skipped when no candidate reduces the residual error.
    /// </summary>
    public static class FactorizedRvq
    {
        /// <summary>Stage index indicating that the residual was small enough to leave the stage unused.</summary>
        public const int Skip = -1;

        private static double ToFloat32(double value)
        {
            return (double)(float)value;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>Returns a unit-norm copy of the given vector.</summary>
        public static double[] Normalize(double[] vector)
        {
            if (vector == null)
            {
                throw new ArgumentNullException(nameof(vector));
            }

            double norm = 0.0;
            double[] values = new double[vector.Length];
            for (int index = 0; index < vector.Length; index++)
            {
                double value = ToFloat32(vector[index]);
                if (!IsFinite(value))
                {
                    throw new ArgumentException("Vector values must be finite.", nameof(vector));
                }

                values[index] = value;
                norm += value * value;
            }

            if (norm == 0.0)
            {
                throw new ArgumentException("Vector must have non-zero norm.", nameof(vector));
            }

            double length = Math.Sqrt(norm);
            double[] result = new double[values.Length];
            for (int index = 0; index < values.Length; index++)
            {
                result[index] = ToFloat32(values[index] / length);
            }

            return result;
        }

        /// <summary>Quantizes a vector over factorized codebook stages.</summary>
        public static FactorizedRvqResult Quantize(double[] vector, double[][][] codebooks)
        {
            if (vector == null)
            {
                throw new ArgumentNullException(nameof(vector));
            }

            if (codebooks == null || codebooks.Length == 0)
            {
                throw new ArgumentException("Codebooks must not be null or empty.", nameof(codebooks));
            }

            int dimension = vector.Length;
            if (dimension == 0)
            {
                throw new ArgumentException("Vector must not be empty.", nameof(vector));
            }

            double[] residual = new double[dimension];
            double[] reconstruction = new double[dimension];
            for (int axis = 0; axis < dimension; axis++)
            {
                double value = ToFloat32(vector[axis]);
                if (!IsFinite(value))
                {
                    throw new ArgumentException("Vector values must be finite.", nameof(vector));
                }

                residual[axis] = value;
                reconstruction[axis] = 0.0;
            }

            int[] indices = new int[codebooks.Length];
            for (int stage = 0; stage < codebooks.Length; stage++)
            {
                double[][] codebook = codebooks[stage];
                if (codebook == null || codebook.Length == 0)
                {
                    throw new ArgumentException("Codebook stage must not be empty.", nameof(codebooks));
                }

                double residualSquared = 0.0;
                for (int axis = 0; axis < dimension; axis++)
                {
                    residualSquared += residual[axis] * residual[axis];
                }

                int best = -1;
                double bestDistance = double.MaxValue;
                for (int entry = 0; entry < codebook.Length; entry++)
                {
                    double[] candidate = codebook[entry];
                    if (candidate == null || candidate.Length != dimension)
                    {
                        throw new ArgumentException("Codebook entry dimension mismatch.", nameof(codebooks));
                    }

                    double distance = 0.0;
                    for (int axis = 0; axis < dimension; axis++)
                    {
                        double candidateValue = ToFloat32(candidate[axis]);
                        if (!IsFinite(candidateValue))
                        {
                            throw new ArgumentException("Codebook values must be finite.", nameof(codebooks));
                        }

                        double difference = ToFloat32(residual[axis] - candidateValue);
                        distance += difference * difference;
                    }

                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = entry;
                    }
                }

                if (bestDistance >= residualSquared)
                {
                    indices[stage] = Skip;
                    continue;
                }

                indices[stage] = best;
                double[] bestEntry = codebook[best];
                for (int axis = 0; axis < dimension; axis++)
                {
                    double bestValue = ToFloat32(bestEntry[axis]);
                    residual[axis] = ToFloat32(residual[axis] - bestValue);
                    reconstruction[axis] = ToFloat32(reconstruction[axis] + bestValue);
                }
            }

            return new FactorizedRvqResult(indices, reconstruction);
        }

        /// <summary>Reconstructs a vector from per-stage codebook indices.</summary>
        public static double[] Reconstruct(int[] indices, double[][][] codebooks)
        {
            if (indices == null)
            {
                throw new ArgumentNullException(nameof(indices));
            }

            if (codebooks == null)
            {
                throw new ArgumentNullException(nameof(codebooks));
            }

            if (indices.Length != codebooks.Length || indices.Length == 0)
            {
                throw new ArgumentException("Indices and codebooks must match.");
            }

            double[][] firstCodebook = codebooks[0];
            double[] firstEntry = firstCodebook != null && firstCodebook.Length > 0
                ? firstCodebook[0]
                : null;
            int dimension = firstEntry != null ? firstEntry.Length : -1;
            if (dimension <= 0)
            {
                throw new ArgumentException("Invalid codebook dimensions.", nameof(codebooks));
            }

            double[] reconstruction = new double[dimension];
            for (int stage = 0; stage < codebooks.Length; stage++)
            {
                double[][] codebook = codebooks[stage];
                if (codebook == null)
                {
                    throw new ArgumentException("Invalid RVQ index or entry.", nameof(codebooks));
                }

                int index = indices[stage];
                if (index == Skip)
                {
                    continue;
                }

                if (index < 0
                    || index >= codebook.Length
                    || codebook[index] == null
                    || codebook[index].Length != dimension)
                {
                    throw new ArgumentException("Invalid RVQ index or entry.", nameof(codebooks));
                }

                double[] entry = codebook[index];
                for (int axis = 0; axis < dimension; axis++)
                {
                    reconstruction[axis] = ToFloat32(
                        reconstruction[axis] + ToFloat32(entry[axis]));
                }
            }

            return reconstruction;
        }
    }
}
