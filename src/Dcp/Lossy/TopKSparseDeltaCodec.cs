using System;

namespace Dcp.Lossy
{
    /// <summary>Immutable sparse update plus dense residual.</summary>
    public sealed class TopKSparseDeltaResult
    {
        private readonly int lengthValue;
        private readonly int[] indicesValue;
        private readonly double[] valuesValue;
        private readonly double[] residualValue;

        /// <summary>Creates an immutable top-k sparse delta result.</summary>
        public TopKSparseDeltaResult(int length, int[] indices, double[] values, double[] residual)
        {
            lengthValue = length;
            indicesValue = LossySupport.CopyIntNumbers(indices);
            valuesValue = LossySupport.CopyNumbers(values);
            residualValue = LossySupport.CopyNumbers(residual);
        }

        /// <summary>Returns the dense length.</summary>
        public int Length()
        {
            return lengthValue;
        }

        /// <summary>Returns a defensive copy of selected indices.</summary>
        public int[] Indices()
        {
            return LossySupport.CopyIntNumbers(indicesValue);
        }

        /// <summary>Returns a defensive copy of selected values.</summary>
        public double[] Values()
        {
            return LossySupport.CopyNumbers(valuesValue);
        }

        /// <summary>Returns a defensive copy of the dense error feedback residual.</summary>
        public double[] Residual()
        {
            return LossySupport.CopyNumbers(residualValue);
        }
    }

    /// <summary>Top-k sparse delta encoding with error feedback residual.</summary>
    public static class TopKSparseDeltaCodec
    {
        /// <summary>Selects the k largest-magnitude entries and returns sparse values plus dense residual.</summary>
        public static TopKSparseDeltaResult Encode(double[] gradient, int topK)
        {
            if (gradient == null)
            {
                throw new ArgumentNullException(nameof(gradient), "Gradient must not be null.");
            }

            if (topK < 0 || topK > gradient.Length)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(topK),
                    "Top-k out of range. k: " + topK + " Size: " + gradient.Length);
            }

            double[] source = LossySupport.CopyFloats(gradient);
            double[] residual = LossySupport.CopyNumbers(source);
            int[] indices = new int[topK];
            double[] values = new double[topK];
            bool[] selected = new bool[source.Length];
            for (int slot = 0; slot < topK; slot++)
            {
                int best = -1;
                double bestAbs = 0.0;
                for (int index = 0; index < source.Length; index++)
                {
                    if (selected[index])
                    {
                        continue;
                    }

                    double magnitude = Math.Abs(source[index]);
                    if (best < 0 || magnitude > bestAbs)
                    {
                        bestAbs = magnitude;
                        best = index;
                    }
                }

                if (best < 0)
                {
                    throw new InvalidOperationException("Top-k selection could not find an entry.");
                }

                selected[best] = true;
                indices[slot] = best;
                values[slot] = source[best];
                residual[best] = 0.0;
            }

            return new TopKSparseDeltaResult(source.Length, indices, values, residual);
        }

        /// <summary>Reconstructs the dense sparse update vector.</summary>
        public static double[] Decode(TopKSparseDeltaResult result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result), "Result must not be null.");
            }

            int length = result.Length();
            int[] indices = result.Indices();
            double[] values = result.Values();
            double[] dense = new double[length];
            for (int slot = 0; slot < indices.Length; slot++)
            {
                if (indices[slot] < 0 || indices[slot] >= length)
                {
                    throw new ArgumentOutOfRangeException(nameof(result), "Sparse index out of range: " + indices[slot]);
                }

                dense[indices[slot]] = values[slot];
            }

            return dense;
        }
    }
}
